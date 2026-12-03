using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppVampireSurvivors.Data;
using Il2CppVampireSurvivors.Objects;
using Il2CppVampireSurvivors.Objects.Characters;
using Il2CppVampireSurvivors.Objects.Weapons;
using MelonLoader;
using UnityEngine;

using CharacterController = Il2CppVampireSurvivors.Objects.Characters.CharacterController;
using Object = UnityEngine.Object;
using Math = System.Math;
using Random = UnityEngine.Random;
using IntPtr = System.IntPtr;

namespace InjectionMoldProtocol.WeaponEngine;

internal interface IImpWeaponHandler
{
	bool HandlesBehavior(ImpBehaviorKind behavior);
	void OnInit(Weapon weapon, CharacterController owner, WeaponDef def, ImpWeaponParams p, ImpBehaviorKind behavior);
	void OnFire(Weapon weapon, CharacterController owner, Vector2 origin, Vector2 facing, WeaponDef def, ImpWeaponParams p, ImpBehaviorKind behavior);
	void OnUpdate(Weapon weapon, CharacterController owner, float dt, WeaponDef def, ImpWeaponParams p, ImpBehaviorKind behavior);
	void OnLevelUp(Weapon weapon, CharacterController owner, int level, WeaponDef def, ImpWeaponParams p, ImpBehaviorKind behavior);
	void OnOwnerDamaged(Weapon weapon, CharacterController owner, float damage, WeaponDef def, ImpWeaponParams p, ImpBehaviorKind behavior);
	bool TryAbsorbOwnerDamage(Weapon weapon, CharacterController owner, WeaponDef def, ImpWeaponParams p, ImpBehaviorKind behavior);
	void ResetScene();
}

internal abstract class ImpWeaponHandlerBase : IImpWeaponHandler
{
	public abstract bool HandlesBehavior(ImpBehaviorKind behavior);
	public virtual void OnInit(Weapon weapon, CharacterController owner, WeaponDef def, ImpWeaponParams p, ImpBehaviorKind behavior) { }
	public virtual void OnFire(Weapon weapon, CharacterController owner, Vector2 origin, Vector2 facing, WeaponDef def, ImpWeaponParams p, ImpBehaviorKind behavior) { }
	public virtual void OnUpdate(Weapon weapon, CharacterController owner, float dt, WeaponDef def, ImpWeaponParams p, ImpBehaviorKind behavior) { }
	public virtual void OnLevelUp(Weapon weapon, CharacterController owner, int level, WeaponDef def, ImpWeaponParams p, ImpBehaviorKind behavior) { }
	public virtual void OnOwnerDamaged(Weapon weapon, CharacterController owner, float damage, WeaponDef def, ImpWeaponParams p, ImpBehaviorKind behavior) { }
	public virtual bool TryAbsorbOwnerDamage(Weapon weapon, CharacterController owner, WeaponDef def, ImpWeaponParams p, ImpBehaviorKind behavior) => false;
	public virtual void ResetScene() { }
}

/// <summary>
/// Data-driven native C# weapon engine for Injection Mold Protocol.
/// Routes custom weapons by ImpBehaviorKind (from weapons.json / imp_weapon_params.json),
/// integrates with SquadSystemPatches follower origins, ImpSpatialGrid, ImpObjectPools, and ImpStatusEngine.
/// </summary>
internal static class ImpWeaponEngine
{
	private sealed class TimedProjReturn { public ImpProjectileActor Actor; public float Remaining; }
	private sealed class TimedLineReturn { public ImpLineActor Actor; public float Remaining; }
	private sealed class TimedZoneReturn { public ImpZoneActor Actor; public float Remaining; }

	private static readonly List<IImpWeaponHandler> _handlers = new List<IImpWeaponHandler>(8);
	private static readonly Dictionary<ImpBehaviorKind, IImpWeaponHandler> _byBehavior = new Dictionary<ImpBehaviorKind, IImpWeaponHandler>(24);
	private static readonly Dictionary<IntPtr, Weapon> _activeWeapons = new Dictionary<IntPtr, Weapon>(32);
	private static readonly List<IntPtr> _staleWeaponPtrs = new List<IntPtr>(16);

	private static readonly List<TimedProjReturn> _timedProj = new List<TimedProjReturn>(64);
	private static readonly List<TimedLineReturn> _timedLines = new List<TimedLineReturn>(32);
	private static readonly List<TimedZoneReturn> _timedZones = new List<TimedZoneReturn>(32);

	private static int _lastTickFrame = -1;
	private static bool _initialized;

	public static int SuppressedVanillaFireCount { get; private set; }
	public static int TotalCustomDamageCalls { get; private set; }

	public static void Initialize()
	{
		if (_initialized) return;
		_initialized = true;
		ImpParamCatalog.EnsureLoaded();
		Handlers.ImpArchetypeHandlers.RegisterAll();
		Handlers.ImpWeaponSelectorUI.RegisterAll();
		VerifyCoverage();
	}

	public static void RegisterHandler(IImpWeaponHandler handler, params ImpBehaviorKind[] behaviors)
	{
		if (handler == null) return;
		if (!_handlers.Contains(handler)) _handlers.Add(handler);
		if (behaviors != null)
		{
			for (int i = 0; i < behaviors.Length; i++)
			{
				_byBehavior[behaviors[i]] = handler;
			}
		}
	}

	public static bool TryResolve(int weaponId, out WeaponDef def, out ImpWeaponParams p, out ImpBehaviorKind behavior, out IImpWeaponHandler handler)
	{
		def = null;
		p = null;
		behavior = ImpBehaviorKind.None;
		handler = null;

		if (!ModContentCatalog.TryGetWeapon((WeaponType)weaponId, out def) || def == null) return false;
		ImpParamCatalog.TryGet(weaponId, out p);
		behavior = ImpParamCatalog.ResolveBehavior(def, p);
		if (behavior == ImpBehaviorKind.None) return false;
		return _byBehavior.TryGetValue(behavior, out handler);
	}

	public static bool IsHandledWeapon(int weaponId)
	{
		return TryResolve(weaponId, out _, out _, out _, out _);
	}

	public static bool IsHandledAura(int weaponId)
	{
		return TryResolve(weaponId, out _, out _, out ImpBehaviorKind b, out _) &&
			(b == ImpBehaviorKind.LayeredAura || b == ImpBehaviorKind.ShieldAura);
	}

	public static void VerifyCoverage()
	{
		ModContentCatalog.EnsureLoaded();
		int total = ModContentCatalog.Weapons.Count;
		int covered = 0;
		for (int i = 0; i < total; i++)
		{
			WeaponDef w = ModContentCatalog.Weapons[i];
			if (w != null && IsHandledWeapon(w.WeaponId)) covered++;
		}
		MelonLogger.Msg($"[IMP-Engine] Ready: {covered}/{total} pack weapons handled natively ({Math.Max(0, total - covered)} fallback).");
	}

	public static void OnWeaponInit(Weapon weapon)
	{
		if ((Object)(object)weapon == (Object)null) return;
		Initialize();

		int wid = (int)((Equipment)weapon)._equipmentType;
		if (!TryResolve(wid, out WeaponDef def, out ImpWeaponParams p, out ImpBehaviorKind behavior, out IImpWeaponHandler handler)) return;

		if (behavior != ImpBehaviorKind.WeaponSelector)
		{
			SquadSystemPatches.EnsureSquadFollowerForWeapon(weapon, def);
		}

		_activeWeapons[((Il2CppObjectBase)weapon).Pointer] = weapon;
		try { handler.OnInit(weapon, ((Equipment)weapon).Owner, def, p, behavior); }
		catch (Exception ex) { MelonLogger.Warning($"[IMP-Engine] OnInit error for id={wid}: {ex.Message}"); }
	}

	public static void OnWeaponLevelUp(Weapon weapon, int newLevel)
	{
		if ((Object)(object)weapon == (Object)null) return;
		int wid = (int)((Equipment)weapon)._equipmentType;
		if (!TryResolve(wid, out WeaponDef def, out ImpWeaponParams p, out ImpBehaviorKind behavior, out IImpWeaponHandler handler)) return;
		try { handler.OnLevelUp(weapon, ((Equipment)weapon).Owner, newLevel, def, p, behavior); }
		catch (Exception ex) { MelonLogger.Warning($"[IMP-Engine] OnLevelUp error for id={wid}: {ex.Message}"); }
	}

	public static bool TryHandleFirePrefix(Weapon weapon)
	{
		if ((Object)(object)weapon == (Object)null) return false;
		int wid = (int)((Equipment)weapon)._equipmentType;
		if (!TryResolve(wid, out WeaponDef def, out ImpWeaponParams p, out ImpBehaviorKind behavior, out IImpWeaponHandler handler)) return false;

		_activeWeapons[((Il2CppObjectBase)weapon).Pointer] = weapon;
		SuppressedVanillaFireCount++;

		string clip = !string.IsNullOrEmpty(p?.AudioClip) ? p.AudioClip : def.AudioClip;
		if (!string.IsNullOrEmpty(clip)) SoundPatches.PlayWeaponClip(clip);

		GetWeaponOrigin(weapon, out Vector2 origin, out CharacterController wielder);
		CharacterController owner = ((Equipment)weapon).Owner;
		Vector2 facing = GetFacingVector(wielder ?? owner);

		try { handler.OnFire(weapon, owner, origin, facing, def, p, behavior); }
		catch (Exception ex) { MelonLogger.Warning($"[IMP-Engine] OnFire error for id={wid}: {ex.Message}"); }
		return true;
	}

	public static void OnOwnerDamaged(CharacterController owner, float damage)
	{
		if ((Object)(object)owner == (Object)null || _activeWeapons.Count == 0) return;
		IntPtr ownerPtr = ((Il2CppObjectBase)owner).Pointer;

		foreach (var kv in _activeWeapons)
		{
			Weapon w = kv.Value;
			if ((Object)(object)w == (Object)null) continue;
			CharacterController wo = ((Equipment)w).Owner;
			if ((Object)(object)wo == (Object)null || ((Il2CppObjectBase)wo).Pointer != ownerPtr) continue;

			int wid = (int)((Equipment)w)._equipmentType;
			if (TryResolve(wid, out WeaponDef def, out ImpWeaponParams p, out ImpBehaviorKind behavior, out IImpWeaponHandler handler))
			{
				try { handler.OnOwnerDamaged(w, owner, damage, def, p, behavior); } catch { }
			}
		}
	}

	public static bool TryAbsorbOwnerDamage(CharacterController owner)
	{
		if ((Object)(object)owner == (Object)null || _activeWeapons.Count == 0) return false;
		IntPtr ownerPtr = ((Il2CppObjectBase)owner).Pointer;

		foreach (var kv in _activeWeapons)
		{
			Weapon w = kv.Value;
			if ((Object)(object)w == (Object)null) continue;
			CharacterController wo = ((Equipment)w).Owner;
			if ((Object)(object)wo == (Object)null || ((Il2CppObjectBase)wo).Pointer != ownerPtr) continue;

			int wid = (int)((Equipment)w)._equipmentType;
			if (TryResolve(wid, out WeaponDef def, out ImpWeaponParams p, out ImpBehaviorKind behavior, out IImpWeaponHandler handler))
			{
				try { if (handler.TryAbsorbOwnerDamage(w, owner, def, p, behavior)) return true; } catch { }
			}
		}
		return false;
	}

	public static void GetWeaponOrigin(Weapon weapon, out Vector2 origin, out CharacterController wielder)
	{
		if (SquadSystemPatches.TryGetWeaponOrigin(weapon, out Vector3 worldPos, out wielder))
		{
			origin = new Vector2(worldPos.x, worldPos.y + ModConstants.YOriginOffset);
			return;
		}
		origin = Vector2.zero;
		wielder = null;
	}

	public static Vector2 GetFacingVector(CharacterController wielder)
	{
		if ((Object)(object)wielder == (Object)null) return Vector2.right;
		try
		{
			Vector2 v = wielder.LastMovementDirection;
			if (v.sqrMagnitude > 0.0001f) return v.normalized;
		}
		catch { }
		try
		{
			SpriteRenderer sr = ((Component)wielder).GetComponentInChildren<SpriteRenderer>();
			if ((Object)(object)sr != (Object)null && sr.flipX) return Vector2.left;
		}
		catch { }
		return Vector2.right;
	}

	public static bool DealWeaponDamage(
		Weapon weapon,
		EnemyController target,
		float baseDamage,
		int hitVfxIndex = 1,
		float knockback = 0f,
		bool isFire = false,
		bool forceCrit = false,
		float critMul = 2f,
		bool canCrit = true)
	{
		if ((Object)(object)target == (Object)null || baseDamage <= 0f) return false;
		try { if (target.IsUnitDead()) return false; } catch { return false; }

		float mult = ImpStatusEngine.GetDamageMultiplier(target, isFire);
		bool isCrit = forceCrit;
		if (!isCrit && canCrit && (Object)(object)weapon != (Object)null)
		{
			try
			{
				CharacterController owner = ((Equipment)weapon).Owner;
				float luck = (Object)(object)owner != (Object)null ? Math.Max(0f, owner.PLuck()) : 1f;
				if (Random.value < Math.Clamp(0.05f * luck, 0.02f, 0.45f)) isCrit = true;
			}
			catch { }
		}

		float finalDamage = Math.Max(1f, baseDamage * mult * (isCrit ? Math.Max(1.25f, critMul) : 1f));
		WeaponType wt = (Object)(object)weapon != (Object)null ? ((Equipment)weapon)._equipmentType : (WeaponType)0;
		HitVfxType vsHitVfx = (HitVfxType)Math.Clamp(hitVfxIndex, 0, 15);

		try
		{
			target.GetDamaged(finalDamage, vsHitVfx, knockback, wt, isCrit);
			TotalCustomDamageCalls++;

			Transform etr = ((Component)target).transform;
			if ((Object)(object)etr != (Object)null && hitVfxIndex > 0)
			{
				Vector3 ep = etr.position;
				ImpObjectPools.PlayHitVfx(hitVfxIndex, new Vector2(ep.x, ep.y + 0.15f));
			}

			bool nowDead = false;
			try { nowDead = target.IsUnitDead(); } catch { nowDead = true; }
			if (nowDead)
			{
				if ((Object)(object)weapon != (Object)null)
				{
					CharacterController owner = ((Equipment)weapon).Owner;
					if ((Object)(object)owner != (Object)null)
					{
						IntPtr ownerPtr = ((Il2CppObjectBase)owner).Pointer;
						ModRuntimeState.KillCounts.TryGetValue(ownerPtr, out int kills);
						ModRuntimeState.KillCounts[ownerPtr] = kills + 1;
					}
				}
				ImpStatusEngine.NotifyEnemyMaybeDied(target, weapon);
			}
			return true;
		}
		catch
		{
			return false;
		}
	}

	public static void SchedulePoolReturn(ImpProjectileActor actor, float seconds)
	{
		if (actor != null) _timedProj.Add(new TimedProjReturn { Actor = actor, Remaining = Math.Max(0.02f, seconds) });
	}

	public static void SchedulePoolReturn(ImpLineActor actor, float seconds)
	{
		if (actor != null) _timedLines.Add(new TimedLineReturn { Actor = actor, Remaining = Math.Max(0.02f, seconds) });
	}

	public static void SchedulePoolReturn(ImpZoneActor actor, float seconds)
	{
		if (actor != null) _timedZones.Add(new TimedZoneReturn { Actor = actor, Remaining = Math.Max(0.02f, seconds) });
	}

	public static void Tick(float dt)
	{
		int frame = Time.frameCount;
		if (frame == _lastTickFrame) return;
		_lastTickFrame = frame;

		if (dt <= 0f || Time.timeScale <= 0f) return;
		if (dt > 0.1f) dt = 0.1f;

		Initialize();
		ImpSpatialGrid.Refresh(dt);
		ImpStatusEngine.Tick(dt);
		ImpObjectPools.TickAnimations(dt);

		for (int i = _timedProj.Count - 1; i >= 0; i--)
		{
			_timedProj[i].Remaining -= dt;
			if (_timedProj[i].Remaining <= 0f) { ImpObjectPools.ReturnProjectile(_timedProj[i].Actor); _timedProj.RemoveAt(i); }
		}
		for (int i = _timedLines.Count - 1; i >= 0; i--)
		{
			_timedLines[i].Remaining -= dt;
			if (_timedLines[i].Remaining <= 0f) { ImpObjectPools.ReturnLine(_timedLines[i].Actor); _timedLines.RemoveAt(i); }
		}
		for (int i = _timedZones.Count - 1; i >= 0; i--)
		{
			_timedZones[i].Remaining -= dt;
			if (_timedZones[i].Remaining <= 0f) { ImpObjectPools.ReturnZone(_timedZones[i].Actor); _timedZones.RemoveAt(i); }
		}

		if (_activeWeapons.Count > 0)
		{
			_staleWeaponPtrs.Clear();
			foreach (var kv in _activeWeapons)
			{
				Weapon w = kv.Value;
				if ((Object)(object)w == (Object)null) { _staleWeaponPtrs.Add(kv.Key); continue; }
				int wid = (int)((Equipment)w)._equipmentType;
				if (TryResolve(wid, out WeaponDef def, out ImpWeaponParams p, out ImpBehaviorKind behavior, out IImpWeaponHandler handler))
				{
					try { handler.OnUpdate(w, ((Equipment)w).Owner, dt, def, p, behavior); } catch { }
				}
			}
			for (int i = 0; i < _staleWeaponPtrs.Count; i++) _activeWeapons.Remove(_staleWeaponPtrs[i]);
		}
	}

	public static void ResetScene()
	{
		for (int i = 0; i < _handlers.Count; i++)
		{
			try { _handlers[i].ResetScene(); } catch { }
		}
		_activeWeapons.Clear();
		_staleWeaponPtrs.Clear();
		_timedProj.Clear();
		_timedLines.Clear();
		_timedZones.Clear();
		_lastTickFrame = -1;
		SuppressedVanillaFireCount = 0;
		TotalCustomDamageCalls = 0;

		ImpStatusEngine.ResetAll();
		ImpObjectPools.ResetAll();
		ImpSpatialGrid.Reset();
		MelonLogger.Msg("[IMP-Engine] Scene reset complete.");
	}
}
