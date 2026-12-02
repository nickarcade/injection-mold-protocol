using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppVampireSurvivors.Data;
using Il2CppVampireSurvivors.Graphics;
using Il2CppVampireSurvivors.Objects;
using Il2CppVampireSurvivors.Objects.Characters;
using Il2CppVampireSurvivors.Objects.Weapons;
using Il2CppVampireSurvivors.Tools;
using UnityEngine;

using CharacterController = Il2CppVampireSurvivors.Objects.Characters.CharacterController;
using Object = UnityEngine.Object;
using Math = System.Math;
using IntPtr = System.IntPtr;
using Random = UnityEngine.Random;

namespace InjectionMoldProtocol;

internal static class StatusEffectPatches
{
	private static float _lastImpactVfxTime = -10f;
	private static float _lastBloodPulseTime = -10f;
	private static float _lastStatusVfxTime = -10f;
	internal static int SuppressCameraShakeDepth = 0;
	internal static float SuppressCameraShakeUntil;

	private const int HeavyFlameWeaponId = 805306636;
	private const int ChainLanternWeaponId = 805306782;

	public static void SuppressShakeFor(float seconds)
	{
		float until = Time.unscaledTime + seconds;
		if (until > SuppressCameraShakeUntil)
		{
			SuppressCameraShakeUntil = until;
		}
	}

	internal static bool Shake_StartShake_Prefix()
	{
		return SuppressCameraShakeDepth <= 0 && Time.unscaledTime >= SuppressCameraShakeUntil;
	}

	internal static bool ProCamera2DShake_Shake_Prefix()
	{
		return SuppressCameraShakeDepth <= 0 && Time.unscaledTime >= SuppressCameraShakeUntil;
	}

	public static bool IsEnemyOiled(EnemyController enemy)
	{
		if ((Object)(object)enemy == (Object)null) return false;
		IntPtr ptr = ((Il2CppObjectBase)enemy).Pointer;
		return ModRuntimeState.OiledEnemies.TryGetValue(ptr, out float until) && Time.unscaledTime < until;
	}

	public static bool IsEnemyVulnerable(EnemyController enemy)
	{
		if ((Object)(object)enemy == (Object)null) return false;
		IntPtr ptr = ((Il2CppObjectBase)enemy).Pointer;
		return ModRuntimeState.VulnerableEnemies.TryGetValue(ptr, out float until) && Time.unscaledTime < until;
	}

	public static void ApplyBurn(Weapon source, EnemyController enemy, WeaponType wt, float tickDamage, bool chainExplosionOnDeath = false, string deathExplosionSprite = null)
	{
		if ((Object)(object)source == (Object)null || (Object)(object)enemy == (Object)null || enemy.IsUnitDead())
		{
			return;
		}
		try
		{
			ModContentCatalog.TryGetWeapon(wt, out WeaponDef wdef);
			bool isHeavyFlame = (int)wt == HeavyFlameWeaponId || (wdef != null && string.Equals(wdef.SpecialBehavior, "dual_nozzle_flame", StringComparison.OrdinalIgnoreCase));
			bool isChainLantern = (int)wt == ChainLanternWeaponId || (wdef != null && string.Equals(wdef.SpecialBehavior, "chain_burn_aura", StringComparison.OrdinalIgnoreCase));
			bool shouldChain = chainExplosionOnDeath || isHeavyFlame || isChainLantern;
			if (string.IsNullOrEmpty(deathExplosionSprite))
			{
				deathExplosionSprite = wdef?.GetVfx("deathExplosion", wdef?.ExplosionSprite) ?? "Flame1.png";
			}

			enemy.SlowEnemy(ModConstants.BurnSlowDurationSec, 1f, ModConstants.BurnSlowAmount);
			float baseDmg = Math.Max(1f, tickDamage);
			Vector3 initPos = ((Component)enemy).transform.position;
			SpawnStatusVisuals("Burning", new Vector2(initPos.x, initPos.y + 0.1f), 0.55f, new Color(1f, 0.55f, 0.12f, 0.9f), additive: true, fallbackVfx: "VFX_Hit_Fire_1.png");

			TimerHelper.RegisterMillis(ModConstants.BurnTickIntervalMs, (Il2CppSystem.Action)(System.Action)delegate
			{
				try
				{
					if ((Object)(object)enemy == (Object)null) return;
					Vector3 pos = ((Component)enemy).transform.position;
					if (!enemy.IsUnitDead())
					{
						float mul = IsEnemyOiled(enemy) ? 1.75f : 1.0f;
						if (IsEnemyVulnerable(enemy)) mul *= 1.35f;
						enemy.GetDamaged(baseDmg * mul, HitVfxType.Fire, 0f, wt, false);
						SpawnHitVfx("Flame1.png", new Vector2(pos.x, pos.y + 0.08f), 0.5f, new Color(1f, 0.6f, 0.15f, 0.85f), additive: true);
					}
					if (shouldChain && enemy.IsUnitDead() && (Object)(object)source != (Object)null)
					{
						TriggerBurningDeathChainExplosion(source, enemy, new Vector2(pos.x, pos.y), baseDmg * 2.5f, deathExplosionSprite, isHeavyFlame);
					}
				}
				catch
				{
				}
			}, (Il2CppSystem.Action<float>)null, false, false, (MonoBehaviour)(object)source, ModConstants.BurnRepeatCount + 1, false);
		}
		catch
		{
		}
	}

	public static void TriggerBurningDeathChainExplosion(Weapon source, EnemyController deadEnemy, Vector2 center, float explosionDmg, string explosionSprite, bool spawnFirePool)
	{
		if ((Object)(object)source == (Object)null || (Object)(object)deadEnemy == (Object)null)
		{
			return;
		}
		IntPtr ePtr = ((Il2CppObjectBase)deadEnemy).Pointer;
		if (!ModRuntimeState.ChainExplodedEnemies.Add(ePtr))
		{
			return;
		}
		try
		{
			WeaponType wt = ((Equipment)source)._equipmentType;
			ModContentCatalog.TryGetWeapon(wt, out WeaponDef wdef);
			float area = Math.Max(0.5f, source.PArea());
			float radius = 1.35f * area;
			SpawnTransientVfx(explosionSprite ?? wdef?.GetVfx("deathExplosion", wdef?.ExplosionSprite) ?? "Flame1.png", center, radius * 0.75f, tweenScale: true);
			if (spawnFirePool)
			{
				string poolSprite = wdef?.GetVfx("firePool", wdef?.ProjectileSprite) ?? "Flame1.png";
				SpawnGroundZone(source, center, radius * 0.8f, 1800f, Math.Max(2f, explosionDmg * 0.4f), HitVfxType.Fire, poolSprite, null, "BURNING");
			}
			float r2 = radius * radius;
			Il2CppArrayBase<EnemyController> enemies = ModRuntimeState.GetActiveEnemies();
			if (enemies == null) return;
			int chained = 0;
			foreach (EnemyController cand in enemies)
			{
				if (chained >= 6) break;
				if ((Object)(object)cand == (Object)null || (Object)(object)cand == (Object)(object)deadEnemy || cand.IsUnitDead()) continue;
				Vector3 cpos = ((Component)cand).transform.position;
				float dx = cpos.x - center.x;
				float dy = cpos.y - center.y;
				if (dx * dx + dy * dy <= r2)
				{
					cand.GetDamaged(explosionDmg, HitVfxType.Fire, 0.45f, wt, true);
					ApplyBurn(source, cand, wt, Math.Max(1.5f, explosionDmg * 0.35f), chainExplosionOnDeath: true, explosionSprite);
					chained++;
				}
			}
		}
		catch
		{
		}
	}

	public static void ApplyBleed(Weapon source, EnemyController enemy, WeaponType wt, float tickDamage)
	{
		if ((Object)(object)source == (Object)null || (Object)(object)enemy == (Object)null || enemy.IsUnitDead())
		{
			return;
		}
		try
		{
			enemy.SlowEnemy(2f, 1f, 0.25f);
			float dmg = Math.Max(1.5f, tickDamage);
			Vector3 initPos = ((Component)enemy).transform.position;
			SpawnStatusVisuals("Bleeding", new Vector2(initPos.x, initPos.y + 0.08f), 0.55f, new Color(0.95f, 0.12f, 0.15f, 0.9f), additive: false);
			TimerHelper.RegisterMillis(ModConstants.BleedTickIntervalMs, (Il2CppSystem.Action)(System.Action)delegate
			{
				if ((Object)(object)enemy != (Object)null && !enemy.IsUnitDead())
				{
					float mul = IsEnemyVulnerable(enemy) ? 1.35f : 1.0f;
					enemy.GetDamaged(dmg * mul, HitVfxType.Blood, 0f, wt, false);
					Vector3 pos = ((Component)enemy).transform.position;
					SpawnHitVfx("VFX_StatusEffect_Bleeding_1.png", new Vector2(pos.x, pos.y + 0.1f), 0.5f, new Color(1f, 0.18f, 0.18f, 0.85f), additive: false);
				}
			}, (Il2CppSystem.Action<float>)null, false, false, (MonoBehaviour)(object)source, ModConstants.BleedRepeatCount, false);
		}
		catch
		{
		}
	}

	// Clean-room archetype implementation
	public static void ApplyPoison(Weapon source, EnemyController enemy, WeaponType wt, float tickDamage, float durationSec = 2.5f)
	{
		if ((Object)(object)source == (Object)null || (Object)(object)enemy == (Object)null || enemy.IsUnitDead())
		{
			return;
		}
		try
		{
			enemy.SlowEnemy(Math.Max(1.5f, durationSec), 1f, 0.20f);
			float dmg = Math.Max(1.5f, tickDamage);
			Vector3 initPos = ((Component)enemy).transform.position;
			SpawnStatusVisuals("Poisoned", new Vector2(initPos.x, initPos.y + 0.08f), 0.55f, new Color(0.35f, 1f, 0.25f, 0.9f), additive: true, fallbackVfx: "VFX_Hit_Poison_1.png");
			TimerHelper.RegisterMillis(500f, (Il2CppSystem.Action)(System.Action)delegate
			{
				if ((Object)(object)enemy != (Object)null && !enemy.IsUnitDead())
				{
					float mul = IsEnemyVulnerable(enemy) ? 1.35f : 1.0f;
					enemy.GetDamaged(dmg * mul, HitVfxType.Default, 0f, wt, false);
					Vector3 pos = ((Component)enemy).transform.position;
					SpawnHitVfx("VFX_StatusEffect_Poisoned_1.png", new Vector2(pos.x, pos.y + 0.12f), 0.48f, new Color(0.4f, 0.95f, 0.3f, 0.85f), additive: true);
				}
			}, (Il2CppSystem.Action<float>)null, false, false, (MonoBehaviour)(object)source, 5, false);
		}
		catch
		{
		}
	}

	public static void ApplyOiled(Weapon source, EnemyController enemy, float durationSec = 4.0f)
	{
		if ((Object)(object)enemy == (Object)null || enemy.IsUnitDead())
		{
			return;
		}
		try
		{
			IntPtr ptr = ((Il2CppObjectBase)enemy).Pointer;
			ModRuntimeState.OiledEnemies[ptr] = Time.unscaledTime + Math.Max(2.5f, durationSec);
			enemy.SlowEnemy(Math.Max(2.0f, durationSec), 1f, 0.45f);
			Vector3 pos = ((Component)enemy).transform.position;
			SpawnStatusVisuals("Oiled", new Vector2(pos.x, pos.y + 0.05f), 0.55f, new Color(0.25f, 0.22f, 0.28f, 0.9f), additive: false);
		}
		catch
		{
		}
	}

	public static void ApplyVulnerable(Weapon source, EnemyController enemy, WeaponType wt, float baseDamage, float durationSec = 3.5f)
	{
		if ((Object)(object)enemy == (Object)null || enemy.IsUnitDead())
		{
			return;
		}
		try
		{
			IntPtr ptr = ((Il2CppObjectBase)enemy).Pointer;
			ModRuntimeState.VulnerableEnemies[ptr] = Time.unscaledTime + Math.Max(2.0f, durationSec);
			enemy.GetDamaged(Math.Max(1f, baseDamage * 0.30f), HitVfxType.Yellow, 0f, wt, false);
			Vector3 pos = ((Component)enemy).transform.position;
			SpawnStatusVisuals("Vulnerable", new Vector2(pos.x, pos.y + 0.15f), 0.55f, new Color(1f, 0.85f, 0.25f, 0.9f), additive: true);
		}
		catch
		{
		}
	}

	public static void ApplyBattleShocked(Weapon source, EnemyController enemy, float durationSec = 2.2f)
	{
		if ((Object)(object)enemy == (Object)null || enemy.IsUnitDead())
		{
			return;
		}
		try
		{
			enemy.SlowEnemy(durationSec, 1f, 0.35f);
			Vector3 epos = ((Component)enemy).transform.position;
			if ((Object)(object)source != (Object)null && (Object)(object)((Equipment)source).Owner != (Object)null)
			{
				Vector3 opos = ((Component)((Equipment)source).Owner).transform.position;
				Vector2 away = new Vector2(epos.x - opos.x, epos.y - opos.y);
				if (away.sqrMagnitude > 0.001f)
				{
					enemy.SetFixedDirection(away.normalized);
				}
			}
			SpawnStatusVisuals("Battle_Shocked", new Vector2(epos.x, epos.y + 0.22f), 0.55f, new Color(0.95f, 0.75f, 1f, 0.9f), additive: true);
		}
		catch
		{
		}
	}

	public static void ApplyHastened(Weapon source, float durationSec = 3.5f)
	{
		if ((Object)(object)source == (Object)null || (Object)(object)((Equipment)source).Owner == (Object)null)
		{
			return;
		}
		try
		{
			CharacterController owner = ((Equipment)source).Owner;
			IntPtr ptr = ((Il2CppObjectBase)owner).Pointer;
			float now = Time.unscaledTime;
			bool wasActive = ModRuntimeState.HastenedUntil.TryGetValue(ptr, out float prev) && now < prev;
			ModRuntimeState.HastenedUntil[ptr] = now + Math.Max(2.0f, durationSec);
			if (!wasActive)
			{
				Vector3 pos = ((Component)owner).transform.position;
				SpawnStatusVisuals("Hastened", new Vector2(pos.x, pos.y + 0.16f), 0.65f, new Color(0.45f, 0.95f, 1f, 0.85f), additive: true);
			}
		}
		catch
		{
		}
	}

	public static void ApplyBlessed(Weapon source, float durationSec = 4.0f)
	{
		if ((Object)(object)source == (Object)null || (Object)(object)((Equipment)source).Owner == (Object)null)
		{
			return;
		}
		try
		{
			CharacterController owner = ((Equipment)source).Owner;
			IntPtr ptr = ((Il2CppObjectBase)owner).Pointer;
			float now = Time.unscaledTime;
			bool wasActive = ModRuntimeState.BlessedUntil.TryGetValue(ptr, out float prev) && now < prev;
			ModRuntimeState.BlessedUntil[ptr] = now + Math.Max(2.5f, durationSec);
			if (!wasActive)
			{
				Vector3 pos = ((Component)owner).transform.position;
				SpawnStatusVisuals("Blessed", new Vector2(pos.x, pos.y + 0.22f), 0.70f, new Color(1f, 0.92f, 0.45f, 0.85f), additive: true, fallbackVfx: "HitStar1.png");
				if (!owner.IsDead && owner.CurrentHealth() < owner.MaxHp())
				{
					owner.SetHealth(Math.Min(owner.MaxHp(), owner.CurrentHealth() + 1.0f));
				}
			}
		}
		catch
		{
		}
	}

	public static void ApplyDisarmed(EnemyController enemy, float durationSec = 2.5f)
	{
		if ((Object)(object)enemy == (Object)null || enemy.IsUnitDead())
		{
			return;
		}
		try
		{
			enemy.DoDefang(Math.Max(1.5f, durationSec), 0xFF88CCFFu, false);
			enemy.SlowEnemy(Math.Max(1.5f, durationSec), 1f, 0.35f);
			Vector3 pos = ((Component)enemy).transform.position;
			SpawnStatusVisuals("Disarmed", new Vector2(pos.x, pos.y + 0.18f), 0.55f, new Color(0.8f, 0.9f, 1f, 0.9f), additive: false);
		}
		catch
		{
		}
	}

	public static void ApplyStunned(EnemyController enemy, float durationSec = 1.4f)
	{
		if ((Object)(object)enemy == (Object)null || enemy.IsUnitDead())
		{
			return;
		}
		try
		{
			enemy.SlowEnemy(Math.Max(1.0f, durationSec), 1f, 0.92f);
			Vector3 pos = ((Component)enemy).transform.position;
			SpawnStatusVisuals("Stunned", new Vector2(pos.x, pos.y + 0.2f), 0.55f, new Color(1f, 0.95f, 0.35f, 0.9f), additive: true, fallbackVfx: "HitStar1.png");
		}
		catch
		{
		}
	}

	public static void ApplyStasis(EnemyController enemy, float durationSec = 1.8f)
	{
		if ((Object)(object)enemy == (Object)null || enemy.IsUnitDead())
		{
			return;
		}
		try
		{
			enemy.Freeze(Math.Min(2.2f, Math.Max(0.8f, durationSec)), 1f, 0xFF66EEFFu);
			Vector3 pos = ((Component)enemy).transform.position;
			SpawnStatusVisuals("Stasis", new Vector2(pos.x, pos.y + 0.1f), 0.55f, new Color(0.55f, 0.95f, 1f, 0.9f), additive: true, fallbackVfx: "HitCrossImpact1.png");
		}
		catch
		{
		}
	}

	public static void ApplyCursed(EnemyController enemy, float durationSec = 3.5f)
	{
		if ((Object)(object)enemy == (Object)null || enemy.IsUnitDead()) return;
		try
		{
			IntPtr ptr = ((Il2CppObjectBase)enemy).Pointer;
			ModRuntimeState.CursedEnemies[ptr] = Time.unscaledTime + Math.Max(2.0f, durationSec);
			enemy.SlowEnemy(Math.Max(1.5f, durationSec), 1f, 0.25f);
			Vector3 pos = ((Component)enemy).transform.position;
			SpawnStatusVisuals("Cursed", new Vector2(pos.x, pos.y + 0.18f), 0.55f, new Color(0.75f, 0.35f, 1f, 0.9f), additive: true);
		}
		catch { }
	}

	public static void ApplySelfBuff(Weapon source, string statusKey, Dictionary<IntPtr, float> tracker, float durationSec, Color tint, bool healOne = false)
	{
		if ((Object)(object)source == (Object)null || (Object)(object)((Equipment)source).Owner == (Object)null) return;
		try
		{
			CharacterController owner = ((Equipment)source).Owner;
			IntPtr ptr = ((Il2CppObjectBase)owner).Pointer;
			float now = Time.unscaledTime;
			bool wasActive = tracker != null && tracker.TryGetValue(ptr, out float prev) && now < prev;
			if (tracker != null) tracker[ptr] = now + Math.Max(2.0f, durationSec);
			if (!wasActive)
			{
				Vector3 pos = ((Component)owner).transform.position;
				SpawnStatusVisuals(statusKey, new Vector2(pos.x, pos.y + 0.2f), 0.68f, tint, additive: true);
				if (healOne && !owner.IsDead && owner.CurrentHealth() < owner.MaxHp())
				{
					owner.SetHealth(Math.Min(owner.MaxHp(), owner.CurrentHealth() + 1.0f));
				}
			}
		}
		catch { }
	}

	public static void ApplyStatusByKind(Weapon source, EnemyController enemy, WeaponDef def, float baseDamage)
	{
		if (def == null || string.IsNullOrEmpty(def.StatusEffectKind) || (Object)(object)enemy == (Object)null || enemy.IsUnitDead())
		{
			return;
		}
		float chance = def.StatusChance > 0f ? def.StatusChance : 1f;
		if (Random.value > chance)
		{
			return;
		}
		WeaponType wt = (WeaponType)def.WeaponId;
		float dur = def.StatusDurationSec > 0f ? def.StatusDurationSec : 2.5f;
		switch (def.StatusEffectKind.ToLowerInvariant())
		{
			case "burning":
			case "burn":
				ApplyBurn(source, enemy, wt, Math.Max(1f, baseDamage * 0.28f),
					chainExplosionOnDeath: def.WeaponId == HeavyFlameWeaponId || def.WeaponId == ChainLanternWeaponId,
					deathExplosionSprite: def.GetVfx("deathExplosion", def.ExplosionSprite));
				break;
			case "bleeding":
			case "bleed":
				ApplyBleed(source, enemy, wt, Math.Max(1.5f, baseDamage * 0.26f));
				break;
			case "poisoned":
			case "poison":
				ApplyPoison(source, enemy, wt, Math.Max(1.5f, baseDamage * 0.24f), dur);
				break;
			case "oiled":
				ApplyOiled(source, enemy, dur);
				break;
			case "vulnerable":
				ApplyVulnerable(source, enemy, wt, baseDamage, dur);
				break;
			case "battle_shocked":
			case "battleshocked":
				ApplyBattleShocked(source, enemy, dur);
				break;
			case "hastened":
				ApplyHastened(source, dur);
				break;
			case "blessed":
				ApplyBlessed(source, dur);
				break;
			case "disarmed":
				ApplyDisarmed(enemy, dur);
				break;
			case "stunned":
				ApplyStunned(enemy, dur);
				break;
			case "stasis":
			case "frost":
			case "freeze":
				ApplyStasis(enemy, dur);
				break;
			case "slowed":
			case "slow":
				enemy.SlowEnemy(dur, 1f, 0.50f);
				SpawnStatusVisuals("Slowed", new Vector2(((Component)enemy).transform.position.x, ((Component)enemy).transform.position.y + 0.16f), 0.5f, new Color(0.55f, 0.78f, 1f, 0.85f), additive: false);
				break;
			case "cursed":
				ApplyCursed(enemy, dur);
				break;
			case "squashed":
				enemy.SlowEnemy(dur, 1f, 0.70f);
				SpawnStatusVisuals("Squashed", new Vector2(((Component)enemy).transform.position.x, ((Component)enemy).transform.position.y + 0.14f), 0.52f, new Color(0.95f, 0.75f, 0.45f, 0.9f), additive: false);
				break;
			case "berserk":
				ApplySelfBuff(source, "Berserk", ModRuntimeState.BerserkUntil, dur, new Color(1f, 0.22f, 0.18f, 0.9f));
				break;
			case "frenzied":
				ApplySelfBuff(source, "Frenzied", ModRuntimeState.FrenziedUntil, dur, new Color(1f, 0.42f, 0.12f, 0.9f));
				break;
			case "healing":
				ApplySelfBuff(source, "Healing", null, dur, new Color(0.35f, 1f, 0.55f, 0.9f), healOne: true);
				break;
			case "warded":
				ApplySelfBuff(source, "Warded", ModRuntimeState.WardedUntil, dur, new Color(0.65f, 0.92f, 1f, 0.9f));
				break;
		}
	}

	/// <summary>
	/// Renders status effect body VFX, optional floating icon, compiled shader material (shared/cached),
	/// and optional audio clip from local status_effects.json (throttled to avoid swarm frame hitches).
	/// </summary>
	public static void SpawnStatusVisuals(string statusKey, Vector2 center, float scale, Color tint, bool additive = true, string fallbackVfx = null)
	{
		float now = Time.unscaledTime;
		if (now - _lastStatusVfxTime < 0.06f)
		{
			return;
		}
		_lastStatusVfxTime = now;

		ModContentCatalog.TryGetStatusEffect(statusKey, out StatusEffectDef sdef);
		string vfxSprite = !string.IsNullOrEmpty(sdef?.VfxSprite) ? sdef.VfxSprite : $"VFX_StatusEffect_{statusKey}_1.png";
		string iconSprite = !string.IsNullOrEmpty(sdef?.IconSprite) ? sdef.IconSprite : $"Status_{statusKey}.png";
		string matName = sdef?.Material;

		if (!string.IsNullOrEmpty(sdef?.AudioClip))
		{
			SoundPatches.PlayWeaponClip(sdef.AudioClip, 0.55f);
		}

		// 1. Animated body VFX (falls back to fallbackVfx or icon if VFX sequence is absent)
		List<Sprite> bodyFrames = ModAssets.GetAnimationFrames(vfxSprite);
		if ((bodyFrames == null || bodyFrames.Count == 0) && !string.IsNullOrEmpty(fallbackVfx))
		{
			vfxSprite = fallbackVfx;
		}
		SpawnHitVfx(vfxSprite, center, scale, tint, additive, matName);

		// 2. Floating overhead status icon badge (if present in pack)
		if (!string.IsNullOrEmpty(iconSprite) && !string.Equals(iconSprite, vfxSprite, StringComparison.OrdinalIgnoreCase))
		{
			SpawnHitVfx(iconSprite, new Vector2(center.x, center.y + 0.24f), scale * 0.62f, Color.white, additive: false);
		}
	}

	public static void SpawnHitVfx(string spriteOrPrefix, Vector2 center, float scale, Color tint, bool additive = true, string bundleMaterialName = null)
	{
		if (string.IsNullOrEmpty(spriteOrPrefix))
		{
			return;
		}
		try
		{
			List<Sprite> frames = ModAssets.GetAnimationFrames(spriteOrPrefix);
			if (frames == null || frames.Count == 0)
			{
				return;
			}
			float normScale = ModAssets.GetNormalizedSpriteScale(frames, scale, 0.25f, 1.8f);
			GameObject go = new GameObject("IMP_HitVFX");
			go.transform.position = new Vector3(center.x, center.y, 0f);
			go.transform.localScale = new Vector3(normScale, normScale, 1f);
			SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
			sr.sprite = frames[0];
			Material fallbackMat = additive ? ModAssets.GetVfxMaterial(additive: true) : ModAssets.GetAlphaSpriteMaterial();
			Material mat = !string.IsNullOrEmpty(bundleMaterialName)
				? ModAssets.GetSharedBundleMaterial(bundleMaterialName, fallbackMat)
				: fallbackMat;
			if ((Object)(object)mat != (Object)null)
			{
				((Renderer)sr).sharedMaterial = mat;
			}
			((Renderer)sr).sortingOrder = 14;
			sr.color = tint;

			if (frames.Count > 1)
			{
				int idx = 0;
				int total = frames.Count;
				TimerHelper.RegisterMillis(33f, (Il2CppSystem.Action)(System.Action)delegate
				{
					try
					{
						if ((Object)(object)go == (Object)null || (Object)(object)sr == (Object)null) return;
						idx++;
						if (idx < total)
						{
							sr.sprite = frames[idx];
						}
						else
						{
							Object.Destroy((Object)(object)go);
						}
					}
					catch
					{
					}
				}, (Il2CppSystem.Action<float>)null, false, false, (MonoBehaviour)null, total, false);
			}
			Object.Destroy((Object)(object)go, Math.Max(0.16f, frames.Count * 0.036f + 0.05f));
		}
		catch
		{
		}
	}

	public static GameObject AttachGroundShadow(Transform parent, string shadowSprite, Vector3 localOffset, float scale, int sortingOrder = -2, float alpha = 0.55f)
	{
		if ((Object)(object)parent == (Object)null || string.IsNullOrEmpty(shadowSprite))
		{
			return null;
		}
		try
		{
			Sprite sp = ModAssets.GetCachedSprite(shadowSprite);
			if ((Object)(object)sp == (Object)null)
			{
				return null;
			}
			GameObject sgo = new GameObject("IMP_Shadow");
			sgo.transform.SetParent(parent, false);
			sgo.transform.localPosition = localOffset;
			sgo.transform.localScale = new Vector3(scale, scale, 1f);
			SpriteRenderer ssr = sgo.AddComponent<SpriteRenderer>();
			ssr.sprite = sp;
			Material mat = ModAssets.GetAlphaSpriteMaterial();
			if ((Object)(object)mat != (Object)null)
			{
				((Renderer)ssr).sharedMaterial = mat;
			}
			((Renderer)ssr).sortingOrder = sortingOrder;
			ssr.color = new Color(0f, 0f, 0f, alpha);
			return sgo;
		}
		catch
		{
			return null;
		}
	}

	public static void SpawnGroundZone(Weapon source, Vector2 center, float radiusWorld, float durationMs, float tickDamage, HitVfxType vfx, string zoneSprite, string underDecalSprite = null, string statusKind = null)
	{
		if ((Object)(object)source == (Object)null || durationMs <= 0f)
		{
			return;
		}
		try
		{
			WeaponType wt = ((Equipment)source)._equipmentType;
			ModContentCatalog.TryGetWeapon(wt, out WeaponDef wdef);
			string variant = wdef?.ZoneVariant ?? string.Empty;
			bool isMistCloud = string.Equals(variant, "mist", StringComparison.OrdinalIgnoreCase);
			bool isOilPool = string.Equals(variant, "oil", StringComparison.OrdinalIgnoreCase);
			bool isCrackedEarth = string.Equals(variant, "earth", StringComparison.OrdinalIgnoreCase);
			bool isPoisonPool = string.Equals(variant, "poison", StringComparison.OrdinalIgnoreCase)
				|| (!string.IsNullOrEmpty(zoneSprite) && zoneSprite.IndexOf("Poison", StringComparison.OrdinalIgnoreCase) >= 0);
			bool isWarningZone = string.Equals(variant, "warning", StringComparison.OrdinalIgnoreCase);

			GameObject zoneRoot = new GameObject("IMP_GroundZone");
			zoneRoot.transform.position = new Vector3(center.x, center.y, 0f);
			float desiredDiameter = Math.Max(0.75f, radiusWorld * 1.75f);
			zoneRoot.transform.localScale = Vector3.one;

			if (isMistCloud)
			{
				ModRuntimeState.ActiveGhostClouds.Add(zoneRoot.transform);
			}

			if (string.IsNullOrEmpty(underDecalSprite))
			{
				underDecalSprite = wdef?.GetVfx("underDecal");
			}

			if (!string.IsNullOrEmpty(underDecalSprite))
			{
				Sprite decalSp = ModAssets.GetCachedSprite(underDecalSprite);
				if ((Object)(object)decalSp != (Object)null)
				{
					GameObject dgo = new GameObject("IMP_ZoneDecal");
					dgo.transform.SetParent(zoneRoot.transform, false);
					float dScale = ModAssets.GetNormalizedSpriteScale(decalSp, desiredDiameter, 0.35f, 3.0f);
					dgo.transform.localScale = new Vector3(dScale, dScale, 1f);
					SpriteRenderer dsr = dgo.AddComponent<SpriteRenderer>();
					dsr.sprite = decalSp;
					string decalMatName = wdef?.GetMat("decal") ?? (isWarningZone ? "M_DamageZone_Circle" : null);
					Material dmat = !string.IsNullOrEmpty(decalMatName)
						? ModAssets.GetSharedBundleMaterial(decalMatName, ModAssets.GetAlphaSpriteMaterial())
						: ModAssets.GetAlphaSpriteMaterial();
					if ((Object)(object)dmat != (Object)null) ((Renderer)dsr).sharedMaterial = dmat;
					((Renderer)dsr).sortingOrder = -4;
					dsr.color = isOilPool ? new Color(0.15f, 0.14f, 0.18f, 0.75f) : new Color(1f, 1f, 1f, 0.65f);
				}
			}

			if (!string.IsNullOrEmpty(zoneSprite))
			{
				List<Sprite> frames = ModAssets.GetAnimationFrames(zoneSprite);
				if (frames != null && frames.Count > 0)
				{
					// Place the zone renderer on its own child GO so IMP_ZoneDecal and IMP_ZoneFx do NOT double-scale each other.
					GameObject fxGo = new GameObject("IMP_ZoneFx");
					fxGo.transform.SetParent(zoneRoot.transform, false);
					float zScale = ModAssets.GetNormalizedSpriteScale(frames, desiredDiameter, 0.35f, 2.4f);
					fxGo.transform.localScale = new Vector3(zScale, zScale, 1f);
					SpriteRenderer sr = fxGo.AddComponent<SpriteRenderer>();
					sr.sprite = frames[0];
					bool useAdd = !isOilPool && !isCrackedEarth && !isPoisonPool && !isMistCloud;
					Material fallbackMat = useAdd ? ModAssets.GetVfxMaterial(additive: true) : ModAssets.GetAlphaSpriteMaterial();
					string zoneMatName = wdef?.GetMat("zone");
					Material mat = string.IsNullOrEmpty(zoneMatName)
						? fallbackMat
						: (isCrackedEarth
							? ModAssets.CreateBundleMaterial(zoneMatName, fallbackMat)
							: ModAssets.GetSharedBundleMaterial(zoneMatName, fallbackMat));
					if ((Object)(object)mat != (Object)null) ((Renderer)sr).sharedMaterial = mat;
					((Renderer)sr).sortingOrder = -2;
					Color baseColor = isOilPool
						? new Color(0.22f, 0.20f, 0.25f, 0.82f)
						: (isPoisonPool
							? new Color(0.45f, 0.95f, 0.32f, 0.78f)
							: (isMistCloud
								? new Color(0.65f, 0.94f, 1.0f, 0.72f)
								: (isCrackedEarth
									? new Color(1f, 1f, 1f, 0.88f)
									: new Color(1f, 0.72f, 0.32f, 0.68f))));
					sr.color = baseColor;

					int totalSteps = Math.Max(2, (int)(durationMs / 55f));
					if (frames.Count > 1 || isCrackedEarth)
					{
						int fIdx = 0;
						TimerHelper.RegisterMillis(55f, (Il2CppSystem.Action)(System.Action)delegate
						{
							try
							{
								if ((Object)(object)zoneRoot == (Object)null || (Object)(object)sr == (Object)null) return;
								fIdx++;
								if (frames.Count > 1)
								{
									sr.sprite = frames[fIdx % frames.Count];
								}
								if (isCrackedEarth)
								{
									float prog = Mathf.Clamp01(fIdx / (float)totalSteps);
									sr.color = new Color(baseColor.r, baseColor.g, baseColor.b, baseColor.a * Mathf.Lerp(1.0f, 0.0f, prog * prog));
									if ((Object)(object)mat != (Object)null)
									{
										try
										{
											mat.SetFloat("_MaskFadeAngle", Mathf.Lerp(360f, 25f, prog));
											mat.SetFloat("_Alpha", Mathf.Lerp(1.0f, 0.0f, prog * prog));
										}
										catch
										{
										}
									}
								}
								if (isMistCloud)
								{
									Vector3 zp = zoneRoot.transform.position;
									zoneRoot.transform.position = new Vector3(zp.x + Mathf.Sin(Time.time * 2.5f) * 0.015f, zp.y + 0.012f, 0f);
								}
							}
							catch
							{
							}
						}, (Il2CppSystem.Action<float>)null, false, false, (MonoBehaviour)(object)source, totalSteps, false);
					}
				}
			}

			Object.Destroy((Object)(object)zoneRoot, durationMs / 1000f);

			int repeats = Math.Max(1, Math.Min(10, (int)(durationMs / 450f)));
			TimerHelper.RegisterMillis(450f, (Il2CppSystem.Action)(System.Action)delegate
			{
				try
				{
					Vector2 curCenter = ((Object)(object)zoneRoot != (Object)null)
						? new Vector2(zoneRoot.transform.position.x, zoneRoot.transform.position.y)
						: center;
					float r2 = radiusWorld * radiusWorld;
					Il2CppArrayBase<EnemyController> enemies = ModRuntimeState.GetActiveEnemies();
					if (enemies == null) return;
					foreach (EnemyController enemy in enemies)
					{
						if ((Object)(object)enemy == (Object)null || enemy.IsUnitDead()) continue;
						Vector3 pos = ((Component)enemy).transform.position;
						float dx = pos.x - curCenter.x;
						float dy = pos.y - curCenter.y;
						if (dx * dx + dy * dy <= r2)
						{
							enemy.GetDamaged(tickDamage, vfx, 0f, wt, false);
							if (!string.IsNullOrEmpty(statusKind) && wdef != null)
							{
								ApplyStatusByKind(source, enemy, wdef, tickDamage);
							}
							else if (wdef != null && !string.IsNullOrEmpty(wdef.StatusEffectKind))
							{
								ApplyStatusByKind(source, enemy, wdef, tickDamage);
							}
						}
					}
				}
				catch
				{
				}
			}, (Il2CppSystem.Action<float>)null, false, false, (MonoBehaviour)(object)source, repeats, false);
		}
		catch
		{
		}
	}

	public static void TriggerBloodAbsorptionPulse(Weapon wrath, CharacterController owner)
	{
		if ((Object)(object)wrath == (Object)null || (Object)(object)owner == (Object)null || owner.IsDead)
		{
			return;
		}
		float now = Time.unscaledTime;
		if (now - _lastBloodPulseTime < 0.45f)
		{
			return;
		}
		_lastBloodPulseTime = now;
		Vector3 pos = ((Component)owner).transform.position;
		Vector2 center = new Vector2(pos.x, pos.y + ModConstants.YOriginOffset);
		float radius = 1.45f * Math.Max(0.6f, wrath.PArea());
		float dmg = Math.Max(3f, wrath.PPower() * 10f);
		SuppressShakeFor(0.25f);
		try
		{
			VFXManager.SpawnImpactVFX(HitVfxType.Blood, center);
			ModContentCatalog.TryGetWeapon(ModConstants.EvolvedAuraWeaponId, out WeaponDef ewDef);
			string pulseVfx = ewDef?.GetVfx("auraTop", ewDef?.ExplosionSprite) ?? "Flame1.png";
			SpawnHitVfx(pulseVfx, center, radius * 0.55f, new Color(1f, 0.35f, 0.12f, 0.85f), additive: true);
			float r2 = radius * radius;
			Il2CppArrayBase<EnemyController> enemies = ModRuntimeState.GetActiveEnemies();
			if (enemies == null)
			{
				return;
			}
			foreach (EnemyController enemy in enemies)
			{
				if ((Object)(object)enemy == (Object)null || enemy.IsUnitDead())
				{
					continue;
				}
				Vector3 epos = ((Component)enemy).transform.position;
				float dx = epos.x - center.x;
				float dy = epos.y - center.y;
				if (dx * dx + dy * dy <= r2)
				{
					enemy.GetDamaged(dmg, HitVfxType.Blood, 0.35f, ModConstants.EvolvedAuraWeaponId, true);
				}
			}
		}
		catch
		{
		}
	}

	public static void SpawnTransientVfx(string spriteName, Vector2 center, float scale, bool tweenScale = false, int sortingOrder = 12, Color? customTint = null, bool additive = true)
	{
		if (string.IsNullOrEmpty(spriteName))
		{
			return;
		}
		try
		{
			List<Sprite> frames = ModAssets.GetAnimationFrames(spriteName);
			if (frames == null || frames.Count == 0)
			{
				return;
			}
			float targetScale = ModAssets.GetNormalizedSpriteScale(frames, scale, 0.35f, 1.8f);
			float startScale = tweenScale ? (targetScale * 0.35f) : targetScale;
			GameObject go = new GameObject("IMP_BurstVFX");
			go.transform.position = new Vector3(center.x, center.y, 0f);
			go.transform.localScale = new Vector3(startScale, startScale, 1f);
			SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
			sr.sprite = frames[0];
			Material mat = additive ? ModAssets.GetVfxMaterial(additive: true) : ModAssets.GetAlphaSpriteMaterial();
			if ((Object)(object)mat != (Object)null)
			{
				((Renderer)sr).sharedMaterial = mat;
			}
			((Renderer)sr).sortingOrder = sortingOrder;
			sr.color = customTint ?? new Color(1f, 0.88f, 0.65f, 0.92f);

			int totalFrames = Math.Max(frames.Count, tweenScale ? 4 : 1);
			if (totalFrames > 1)
			{
				int step = 0;
				TimerHelper.RegisterMillis(35f, (Il2CppSystem.Action)(System.Action)delegate
				{
					try
					{
						if ((Object)(object)go == (Object)null || (Object)(object)sr == (Object)null) return;
						step++;
						if (step < frames.Count)
						{
							sr.sprite = frames[step];
						}
						if (tweenScale)
						{
							// 120ms EaseOutQuad radius expansion tween
							float t = Mathf.Clamp01(step / 3.5f);
							float ease = 1f - (1f - t) * (1f - t);
							float curS = Mathf.Lerp(startScale, targetScale, ease);
							go.transform.localScale = new Vector3(curS, curS, 1f);
						}
						if (step >= totalFrames)
						{
							Object.Destroy((Object)(object)go);
						}
					}
					catch
					{
					}
				}, (Il2CppSystem.Action<float>)null, false, false, (MonoBehaviour)null, totalFrames, false);
			}
			Object.Destroy((Object)(object)go, Math.Max(0.24f, totalFrames * 0.038f + 0.06f));
		}
		catch
		{
		}
	}

	public static void SpawnRisingEmber(string spriteName, Vector2 center, float scale, Color tint)
	{
		try
		{
			List<Sprite> frames = ModAssets.GetAnimationFrames(spriteName);
			if (frames == null || frames.Count == 0)
			{
				return;
			}
			GameObject go = new GameObject("IMP_EmberVFX");
			go.transform.position = new Vector3(center.x, center.y, 0f);
			go.transform.localScale = new Vector3(scale, scale, 1f);
			SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
			sr.sprite = frames[0];
			Material mat = ModAssets.GetVfxMaterial(additive: true);
			if ((Object)(object)mat != (Object)null)
			{
				((Renderer)sr).sharedMaterial = mat;
			}
			((Renderer)sr).sortingOrder = 3;
			sr.color = tint;

			float vx = Random.Range(-0.18f, 0.18f);
			float vy = Random.Range(0.45f, 0.85f);
			int step = 0;
			TimerHelper.RegisterMillis(33f, (Il2CppSystem.Action)(System.Action)delegate
			{
				try
				{
					if ((Object)(object)go == (Object)null) return;
					step++;
					Vector3 p = go.transform.position;
					go.transform.position = new Vector3(p.x + vx * 0.03f, p.y + vy * 0.03f, 0f);
					if ((Object)(object)sr != (Object)null)
					{
						if (frames.Count > 1)
						{
							sr.sprite = frames[step % frames.Count];
						}
						Color c = sr.color;
						c.a = tint.a * Math.Max(0f, 1f - (step / 14f));
						sr.color = c;
					}
					if (step >= 14)
					{
						Object.Destroy((Object)(object)go);
					}
				}
				catch
				{
				}
			}, (Il2CppSystem.Action<float>)null, false, false, (MonoBehaviour)null, 14, false);
		}
		catch
		{
		}
	}

	public static void TriggerRadialBurstAt(Weapon source, Vector2 center, float radiusWorld, float damage, HitVfxType vfx, float knockback = 1f, string explosionSprite = null, string explosionClip = null, bool tweenScale = true)
	{
		if ((Object)(object)source == (Object)null)
		{
			return;
		}
		SuppressShakeFor(0.30f);
		float now = Time.unscaledTime;
		if (now - _lastImpactVfxTime >= 0.35f)
		{
			_lastImpactVfxTime = now;
			HitVfxType safeVfx = (vfx == HitVfxType.Explo || vfx == HitVfxType.Fire) ? HitVfxType.Yellow : vfx;
			VFXManager.SpawnImpactVFX(safeVfx, center);
		}
		if (!string.IsNullOrEmpty(explosionSprite))
		{
			SpawnTransientVfx(explosionSprite, center, radiusWorld * 0.65f, tweenScale: tweenScale);
		}
		if (!string.IsNullOrEmpty(explosionClip))
		{
			SoundPatches.PlayWeaponClip(explosionClip, 0.65f);
		}
		try
		{
			float r2 = radiusWorld * radiusWorld;
			Il2CppArrayBase<EnemyController> enemies = ModRuntimeState.GetActiveEnemies();
			if (enemies == null)
			{
				return;
			}
			WeaponType wt = ((Equipment)source)._equipmentType;
			HitVfxType dmgVfx = (vfx == HitVfxType.Blood) ? HitVfxType.Blood : HitVfxType.Default;
			foreach (EnemyController enemy in enemies)
			{
				if ((Object)(object)enemy == (Object)null || enemy.IsUnitDead())
				{
					continue;
				}
				Vector3 pos = ((Component)enemy).transform.position;
				float dx = pos.x - center.x;
				float dy = pos.y - center.y;
				if (dx * dx + dy * dy <= r2)
				{
					float mul = IsEnemyVulnerable(enemy) ? 1.35f : 1.0f;
					enemy.GetDamaged(damage * mul, dmgVfx, knockback, wt, true);
				}
			}
		}
		catch
		{
		}
	}
}
