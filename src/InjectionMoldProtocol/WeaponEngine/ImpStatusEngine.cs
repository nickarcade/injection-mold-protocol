using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppVampireSurvivors.Objects;
using Il2CppVampireSurvivors.Objects.Characters;
using Il2CppVampireSurvivors.Objects.Weapons;
using UnityEngine;

using CharacterController = Il2CppVampireSurvivors.Objects.Characters.CharacterController;
using Object = UnityEngine.Object;
using Math = System.Math;
using IntPtr = System.IntPtr;

namespace InjectionMoldProtocol.WeaponEngine;

/// <summary>
/// Generic data-driven 12-type status effect and player buff engine.
/// Reads status visuals dynamically from StatusEffectDef (status_effects.json).
/// </summary>
internal static class ImpStatusEngine
{
	private sealed class ActiveStatus
	{
		public EnemyController Enemy;
		public IntPtr EnemyPtr;
		public Weapon SourceWeapon;
		public ImpStatusType Type;
		public float Remaining;
		public float TickTimer;
		public float TickInterval;
		public float Param1;
		public float Param2;
		public Action<EnemyController, Weapon> OnDeathCallback;
		public bool DeathTriggered;
	}

	private sealed class PlayerBuffState
	{
		public float BlessedUntil;
		public float BlessedMag;
		public float HastenedUntil;
		public float HastenedMag;
		public float BerserkUntil;
		public float FrenziedUntil;
		public float WardedUntil;
	}

	private static readonly List<ActiveStatus> _active = new List<ActiveStatus>(256);
	private static readonly Dictionary<IntPtr, PlayerBuffState> _playerBuffs = new Dictionary<IntPtr, PlayerBuffState>(8);
	private static readonly Dictionary<IntPtr, float> _lastVfxByEnemy = new Dictionary<IntPtr, float>(128);
	private static readonly HashSet<IntPtr> _disarmedEnemies = new HashSet<IntPtr>();
	private static readonly Dictionary<IntPtr, float> _oiledMult = new Dictionary<IntPtr, float>(128);
	private static readonly Dictionary<IntPtr, float> _vulnerableMult = new Dictionary<IntPtr, float>(128);

	private const float VfxThrottleSec = 0.35f;

	public static int ActiveStatusCount => _active.Count;

	public static void Apply(
		EnemyController target,
		Weapon source,
		ImpStatusType type,
		float duration,
		float param1 = 0f,
		float param2 = 0f,
		Action<EnemyController, Weapon> onDeathCallback = null)
	{
		if ((Object)(object)target == (Object)null || type == ImpStatusType.None || duration <= 0f) return;
		try { if (target.IsUnitDead()) return; } catch { return; }

		IntPtr ePtr = ((Il2CppObjectBase)target).Pointer;

		for (int i = 0; i < _active.Count; i++)
		{
			ActiveStatus existing = _active[i];
			if (existing.EnemyPtr == ePtr && existing.Type == type)
			{
				existing.Remaining = Math.Max(existing.Remaining, duration);
				if (param1 > existing.Param1) existing.Param1 = param1;
				if (onDeathCallback != null) existing.OnDeathCallback = onDeathCallback;
				existing.SourceWeapon = source ?? existing.SourceWeapon;
				ApplyImmediateControl(target, type, duration, param1, param2);
				return;
			}
		}

		float tickInterval = type switch
		{
			ImpStatusType.Burning => 0.45f,
			ImpStatusType.Bleeding => 0.50f,
			ImpStatusType.Poisoned => 0.55f,
			ImpStatusType.PanicScatter => 0.10f,
			_ => 999f,
		};

		_active.Add(new ActiveStatus
		{
			Enemy = target,
			EnemyPtr = ePtr,
			SourceWeapon = source,
			Type = type,
			Remaining = duration,
			TickTimer = tickInterval,
			TickInterval = tickInterval,
			Param1 = param1,
			Param2 = param2,
			OnDeathCallback = onDeathCallback,
		});

		if (type == ImpStatusType.Oiled)
		{
			_oiledMult[ePtr] = param1 > 1f ? param1 : 1.55f;
			ModRuntimeState.OiledEnemies[ePtr] = Time.unscaledTime + duration;
		}
		else if (type == ImpStatusType.Vulnerable)
		{
			_vulnerableMult[ePtr] = param1 > 1f ? param1 : 1.35f;
			ModRuntimeState.VulnerableEnemies[ePtr] = Time.unscaledTime + duration;
		}
		else if (type == ImpStatusType.Disarmed)
		{
			_disarmedEnemies.Add(ePtr);
		}

		ApplyImmediateControl(target, type, duration, param1, param2);
		TrySpawnStatusVfx(target, ePtr, type);
	}

	private static void ApplyImmediateControl(EnemyController target, ImpStatusType type, float duration, float param1, float param2)
	{
		try
		{
			switch (type)
			{
				case ImpStatusType.Poisoned:
					target.SlowEnemy(Math.Max(1.0f, duration), 1f, param2 > 0f ? param2 : 0.20f);
					break;
				case ImpStatusType.Slowed:
					target.SlowEnemy(Math.Max(0.8f, duration), 1f, param1 > 0f ? Math.Clamp(param1, 0.1f, 0.85f) : 0.45f);
					break;
				case ImpStatusType.Oiled:
					target.SlowEnemy(Math.Max(1.0f, duration), 1f, 0.30f);
					break;
				case ImpStatusType.Stunned:
					target.SlowEnemy(Math.Max(0.4f, duration), 1f, 0.94f);
					break;
				case ImpStatusType.Stasis:
					target.SlowEnemy(Math.Max(0.5f, duration), 1f, 0.98f);
					break;
				case ImpStatusType.Disarmed:
					target.SlowEnemy(Math.Max(0.8f, duration), 1f, 0.25f);
					break;
			}
		}
		catch { }
	}

	private static void TrySpawnStatusVfx(EnemyController target, IntPtr ePtr, ImpStatusType type)
	{
		float now = Time.unscaledTime;
		if (_lastVfxByEnemy.TryGetValue(ePtr, out float last) && now - last < VfxThrottleSec) return;
		_lastVfxByEnemy[ePtr] = now;

		string statusKey = type.ToString();
		string spriteKey = null;
		if (ModContentCatalog.TryGetStatusEffect(statusKey, out StatusEffectDef sdef) && sdef != null && !string.IsNullOrEmpty(sdef.VfxSprite))
		{
			spriteKey = sdef.VfxSprite;
		}
		if (string.IsNullOrEmpty(spriteKey)) return;

		List<Sprite> frames = ModAssets.GetAnimationFrames(spriteKey);
		if (frames == null || frames.Count == 0) return;

		try
		{
			Vector3 p = ((Component)target).transform.position;
			ImpProjectileActor fx = ImpObjectPools.RentProjectile(new Vector2(p.x, p.y + 0.25f), 0f, 0.65f, 20, 1);
			fx.ConfigureAnimation(frames, 20f, loop: false, hideOnComplete: true);
			ImpWeaponEngine.SchedulePoolReturn(fx, Math.Min(0.55f, frames.Count / 20f));
		}
		catch { }
	}

	public static void ApplyPlayerBuff(CharacterController player, ImpStatusType type, float duration, float magnitude = 0.20f)
	{
		if ((Object)(object)player == (Object)null || duration <= 0f) return;
		IntPtr ptr = ((Il2CppObjectBase)player).Pointer;
		if (!_playerBuffs.TryGetValue(ptr, out PlayerBuffState state))
		{
			state = new PlayerBuffState();
			_playerBuffs[ptr] = state;
		}

		float until = Time.unscaledTime + duration;
		switch (type)
		{
			case ImpStatusType.Blessed:
				state.BlessedUntil = Math.Max(state.BlessedUntil, until);
				state.BlessedMag = Math.Max(state.BlessedMag, magnitude);
				ModRuntimeState.BlessedUntil[ptr] = state.BlessedUntil;
				break;
			case ImpStatusType.Hastened:
				state.HastenedUntil = Math.Max(state.HastenedUntil, until);
				state.HastenedMag = Math.Max(state.HastenedMag, magnitude);
				ModRuntimeState.HastenedUntil[ptr] = state.HastenedUntil;
				break;
			case ImpStatusType.Berserk:
				state.BerserkUntil = Math.Max(state.BerserkUntil, until);
				break;
			case ImpStatusType.Frenzied:
				state.FrenziedUntil = Math.Max(state.FrenziedUntil, until);
				break;
			case ImpStatusType.Warded:
				state.WardedUntil = Math.Max(state.WardedUntil, until);
				break;
		}
	}

	public static float GetDamageMultiplier(EnemyController target, bool isFireDamage)
	{
		if ((Object)(object)target == (Object)null) return 1f;
		IntPtr ptr = ((Il2CppObjectBase)target).Pointer;
		float mul = 1f;
		if (isFireDamage)
		{
			if (_oiledMult.TryGetValue(ptr, out float om)) mul *= om;
			else if (StatusEffectPatches.IsEnemyOiled(target)) mul *= 1.55f;
		}
		if (_vulnerableMult.TryGetValue(ptr, out float vm)) mul *= vm;
		else if (StatusEffectPatches.IsEnemyVulnerable(target)) mul *= 1.35f;
		return mul;
	}

	public static void NotifyEnemyMaybeDied(EnemyController target, Weapon killerWeapon)
	{
		if ((Object)(object)target == (Object)null) return;
		bool dead = false;
		try { dead = target.IsUnitDead(); } catch { dead = true; }
		if (!dead) return;

		IntPtr ePtr = ((Il2CppObjectBase)target).Pointer;
		for (int i = _active.Count - 1; i >= 0; i--)
		{
			ActiveStatus st = _active[i];
			if (st.EnemyPtr != ePtr) continue;
			if (!st.DeathTriggered && st.OnDeathCallback != null)
			{
				st.DeathTriggered = true;
				try { st.OnDeathCallback(target, st.SourceWeapon ?? killerWeapon); } catch { }
			}
		}
	}

	public static void Tick(float dt)
	{
		if (_active.Count == 0) return;
		for (int i = _active.Count - 1; i >= 0; i--)
		{
			ActiveStatus st = _active[i];
			bool deadOrNull = (Object)(object)st.Enemy == (Object)null;
			if (!deadOrNull) { try { deadOrNull = st.Enemy.IsUnitDead(); } catch { deadOrNull = true; } }

			if (deadOrNull)
			{
				if (!st.DeathTriggered && st.OnDeathCallback != null && (Object)(object)st.Enemy != (Object)null)
				{
					st.DeathTriggered = true;
					try { st.OnDeathCallback(st.Enemy, st.SourceWeapon); } catch { }
				}
				RemoveAtIndex(i);
				continue;
			}

			st.Remaining -= dt;
			if (st.Remaining <= 0f) { RemoveAtIndex(i); continue; }

			if (st.Type == ImpStatusType.PanicScatter)
			{
				try
				{
					CharacterController owner = ((Object)(object)st.SourceWeapon != (Object)null) ? ((Equipment)st.SourceWeapon).Owner : null;
					if ((Object)(object)owner != (Object)null)
					{
						Transform etr = ((Component)st.Enemy).transform;
						Vector3 epos = etr.position;
						Vector3 opos = ((Component)owner).transform.position;
						Vector2 away = new Vector2(epos.x - opos.x, epos.y - opos.y);
						float len = away.magnitude;
						if (len > 0.01f)
						{
							away /= len;
							float spd = st.Param1 > 0f ? st.Param1 : 2.1f;
							etr.position = new Vector3(epos.x + away.x * spd * dt, epos.y + away.y * spd * dt, epos.z);
						}
					}
				}
				catch { }
				continue;
			}

			if (st.Type == ImpStatusType.Burning || st.Type == ImpStatusType.Bleeding || st.Type == ImpStatusType.Poisoned)
			{
				st.TickTimer -= dt;
				if (st.TickTimer <= 0f)
				{
					st.TickTimer += st.TickInterval;
					float dmg = Math.Max(1f, st.Param1);
					bool isFire = st.Type == ImpStatusType.Burning;
					int hitVfx = st.Type == ImpStatusType.Burning ? 3 : (st.Type == ImpStatusType.Bleeding ? 13 : 12);
					ImpWeaponEngine.DealWeaponDamage(st.SourceWeapon, st.Enemy, dmg, hitVfx, 0f, isFire: isFire, canCrit: false);
				}
			}
		}
	}

	private static void RemoveAtIndex(int idx)
	{
		ActiveStatus st = _active[idx];
		_active.RemoveAt(idx);
		if (st.Type == ImpStatusType.Oiled) _oiledMult.Remove(st.EnemyPtr);
		else if (st.Type == ImpStatusType.Vulnerable) _vulnerableMult.Remove(st.EnemyPtr);
		else if (st.Type == ImpStatusType.Disarmed) _disarmedEnemies.Remove(st.EnemyPtr);
	}

	public static void ResetAll()
	{
		_active.Clear();
		_playerBuffs.Clear();
		_lastVfxByEnemy.Clear();
		_disarmedEnemies.Clear();
		_oiledMult.Clear();
		_vulnerableMult.Clear();
	}
}
