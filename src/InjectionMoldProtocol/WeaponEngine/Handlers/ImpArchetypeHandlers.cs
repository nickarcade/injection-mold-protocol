using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppVampireSurvivors.Objects;
using Il2CppVampireSurvivors.Objects.Characters;
using Il2CppVampireSurvivors.Objects.Pickups;
using Il2CppVampireSurvivors.Objects.Weapons;
using UnityEngine;

using CharacterController = Il2CppVampireSurvivors.Objects.Characters.CharacterController;
using Object = UnityEngine.Object;
using Math = System.Math;
using Random = UnityEngine.Random;
using IntPtr = System.IntPtr;

namespace InjectionMoldProtocol.WeaponEngine.Handlers;

/// <summary>
/// Clean-room, fully data-driven handlers for all generic ImpBehaviorKind primitives.
/// Reads sprites, audio clips, status effects, and shader material keys dynamically from
/// WeaponDef (weapons.json) and ImpWeaponParams (imp_weapon_params.json).
/// </summary>
internal static class ImpArchetypeHandlers
{
	private static readonly ImpBehaviorKind[] AllCombatBehaviors = new ImpBehaviorKind[]
	{
		ImpBehaviorKind.ExplosiveBolt,
		ImpBehaviorKind.RangedLaser,
		ImpBehaviorKind.ShotgunCone,
		ImpBehaviorKind.FlameStream,
		ImpBehaviorKind.ContinuousBeam,
		ImpBehaviorKind.ChainLightning,
		ImpBehaviorKind.MeleeSweep,
		ImpBehaviorKind.DirectionalThrust,
		ImpBehaviorKind.DualClamp,
		ImpBehaviorKind.SpinningAxe,
		ImpBehaviorKind.MortarZone,
		ImpBehaviorKind.OrbitalStrike,
		ImpBehaviorKind.SlidingShaderZone,
		ImpBehaviorKind.LayeredAura,
		ImpBehaviorKind.ShieldAura,
		ImpBehaviorKind.BouncingOrbital,
		ImpBehaviorKind.Boomerang,
		ImpBehaviorKind.TetherHarpoon,
		ImpBehaviorKind.AutonomousFamiliar,
	};

	public static void RegisterAll()
	{
		ImpWeaponEngine.RegisterHandler(new GenericBehaviorHandler(), AllCombatBehaviors);
	}

	private sealed class LiveProjectile
	{
		public ImpBehaviorKind Behavior;
		public Weapon Weapon;
		public CharacterController Owner;
		public WeaponDef Def;
		public ImpWeaponParams Params;
		public ImpProjectileActor Actor;
		public ImpProjectileActor SecondaryActor;
		public ImpLineActor TetherLine;

		public Vector2 Pos;
		public Vector2 Vel;
		public Vector2 TargetPos;
		public float BaseSpeed;
		public float Radius;
		public float Area;
		public float Damage;
		public float SecondaryDamage;
		public float Knockback;
		public int HitVfx;
		public bool IsFire;
		public int RemainingHits = 1;
		public int RemainingBounces;
		public float Elapsed;
		public float Duration;
		public float FlipTime;
		public bool Returning;
		public bool ExplodeOnHit;
		public float ExplosionRadius;
		public string ExplosionSprite;
		public string ExplosionAudio;
		public bool SpawnZoneOnImpact;
		public bool IsParabolic;
		public float ZHeight;
		public float ZVel;
		public float Gravity = 16f;
		public bool ScreenEdgeBounce;
		public bool DragEnemies;
		public float OrbitRadius;
		public float OrbitAngle;
		public float AngularVel;
		public float AngularAccel;
		public float TickTimer;
		public ImpStatusType Status;
		public float StatusChance;
		public float StatusDuration;
		public readonly HashSet<IntPtr> HitOnce = new HashSet<IntPtr>();
		public readonly Dictionary<IntPtr, float> HitCooldowns = new Dictionary<IntPtr, float>(8);
		public readonly List<EnemyController> HookedEnemies = new List<EnemyController>(6);
		public readonly List<Transform> HookedClouds = new List<Transform>(4);
	}

	private sealed class LiveBeam
	{
		public Weapon Weapon;
		public CharacterController Owner;
		public WeaponDef Def;
		public ImpProjectileActor BeamSprite;
		public ImpLineActor CoreLine;
		public EnemyController LockedTarget;
		public float AngleDeg;
		public float Range;
		public float Width;
		public float Area;
		public float Damage;
		public float Elapsed;
		public float Duration;
		public float TickTimer;
		public int HitVfx;
		public bool IsFire;
		public ImpStatusType Status;
		public float StatusDuration;
	}

	private sealed class LiveGroundZone
	{
		public Weapon Weapon;
		public WeaponDef Def;
		public ImpZoneActor Actor;
		public Vector2 Center;
		public Vector2 MoveDir;
		public float MoveSpeed;
		public float Radius;
		public float BaseScale;
		public float EndScale;
		public float TickDamage;
		public float Elapsed;
		public float Duration;
		public float TickTimer;
		public float TickInterval;
		public int HitVfx;
		public bool IsFire;
		public bool DriveDissolveShader;
		public bool IsMistCloud;
		public ImpStatusType Status;
		public float StatusDuration;
	}

	private sealed class LiveAuraRig
	{
		public Weapon Weapon;
		public CharacterController Owner;
		public WeaponDef Def;
		public ImpBehaviorKind Behavior;
		public ImpProjectileActor BaseLayer;
		public ImpProjectileActor PulseLayer;
		public ImpProjectileActor CircleLayer;
		public ImpProjectileActor ShieldLayer;
		public float PulseTimer;
		public float TickTimer;
		public float CircleAngle;
		public int ShieldCharges;
		public int MaxCharges;
		public float ShieldRechargeTimer;
	}

	private sealed class GenericBehaviorHandler : ImpWeaponHandlerBase
	{
		private static readonly HashSet<ImpBehaviorKind> _set = new HashSet<ImpBehaviorKind>(AllCombatBehaviors);
		private readonly List<LiveProjectile> _projectiles = new List<LiveProjectile>(128);
		private readonly List<LiveBeam> _beams = new List<LiveBeam>(16);
		private readonly List<LiveGroundZone> _zones = new List<LiveGroundZone>(64);
		private readonly Dictionary<IntPtr, LiveAuraRig> _auras = new Dictionary<IntPtr, LiveAuraRig>(12);
		private readonly Dictionary<IntPtr, int> _comboCounters = new Dictionary<IntPtr, int>(16);
		private readonly List<EnemyController> _queryBuf = new List<EnemyController>(64);
		private readonly List<IntPtr> _cdKeys = new List<IntPtr>(16);
		private readonly HashSet<IntPtr> _chainVisited = new HashSet<IntPtr>();
		private int _lastGlobalTickFrame = -1;

		public override bool HandlesBehavior(ImpBehaviorKind behavior) => _set.Contains(behavior);

		public override void OnInit(Weapon weapon, CharacterController owner, WeaponDef def, ImpWeaponParams p, ImpBehaviorKind behavior)
		{
			if ((Object)(object)weapon == (Object)null || def == null) return;
			if (!string.IsNullOrEmpty(def.ProjectileSprite)) ModAssets.PrewarmSprite(def.ProjectileSprite);
			if (!string.IsNullOrEmpty(def.ExplosionSprite)) ModAssets.PrewarmSprite(def.ExplosionSprite);
			if (!string.IsNullOrEmpty(def.AuraBaseSprite)) ModAssets.PrewarmSprite(def.AuraBaseSprite);

			if (behavior == ImpBehaviorKind.LayeredAura || behavior == ImpBehaviorKind.ShieldAura)
			{
				EnsureAuraRig(weapon, owner, def, p, behavior);
			}
		}

		private LiveAuraRig EnsureAuraRig(Weapon weapon, CharacterController owner, WeaponDef def, ImpWeaponParams p, ImpBehaviorKind behavior)
		{
			IntPtr wPtr = ((Il2CppObjectBase)weapon).Pointer;
			if (_auras.TryGetValue(wPtr, out LiveAuraRig existing) && (Object)(object)existing.Weapon != (Object)null)
			{
				existing.Owner = owner ?? existing.Owner;
				return existing;
			}

			ImpWeaponEngine.GetWeaponOrigin(weapon, out Vector2 origin, out _);
			float area = Math.Max(0.6f, weapon.PArea());
			int maxCharges = behavior == ImpBehaviorKind.ShieldAura ? Math.Max(1, p?.GetInt("_maxCharges", 1) ?? 1) : 0;

			LiveAuraRig rig = new LiveAuraRig
			{
				Weapon = weapon,
				Owner = owner,
				Def = def,
				Behavior = behavior,
				MaxCharges = maxCharges,
				ShieldCharges = maxCharges,
			};

			string baseKey = !string.IsNullOrEmpty(def.AuraBaseSprite) ? def.AuraBaseSprite : def.GetVfx("aura_base", def.ProjectileSprite);
			string pulseKey = !string.IsNullOrEmpty(def.AuraPulseSprite) ? def.AuraPulseSprite : def.GetVfx("aura_pulse");
			string circleKey = !string.IsNullOrEmpty(def.AuraCircleSprite) ? def.AuraCircleSprite : def.GetVfx("aura_circle");
			string shieldKey = def.GetVfx("player_shield");

			if (!string.IsNullOrEmpty(baseKey)) rig.BaseLayer = CreateLayeredActor(origin, baseKey, 1.28f * area, -2, 1, new Color(1f, 1f, 1f, 0.50f));
			if (!string.IsNullOrEmpty(circleKey)) rig.CircleLayer = CreateLayeredActor(origin, circleKey, 1.18f * area, -3, 1, new Color(1f, 1f, 1f, 0.42f));
			if (!string.IsNullOrEmpty(pulseKey)) rig.PulseLayer = CreateLayeredActor(origin, pulseKey, 0.32f * area, 1, 1, new Color(1f, 1f, 1f, 0.40f));
			if (!string.IsNullOrEmpty(shieldKey)) rig.ShieldLayer = CreateLayeredActor(origin, shieldKey, 0.72f * area, 16, 1, new Color(1f, 1f, 1f, 0.78f));

			_auras[wPtr] = rig;
			return rig;
		}

		public override void OnFire(Weapon weapon, CharacterController owner, Vector2 origin, Vector2 facing, WeaponDef def, ImpWeaponParams p, ImpBehaviorKind behavior)
		{
			if ((Object)(object)weapon == (Object)null || (Object)(object)owner == (Object)null || def == null) return;
			if (facing.sqrMagnitude < 0.0001f) facing = Vector2.right;
			facing.Normalize();

			float area = Math.Max(0.55f, weapon.PArea());
			float speed = Math.Max(0.55f, weapon.PSpeed());
			int amount = Math.Max(1, (int)Math.Round(weapon.PAmount()));
			float baseDmg = Math.Max(2.5f, weapon.PPower() * 10f);
			float secDmg = Math.Max(1.5f, weapon.SecondaryPPower() * 6f);
			ImpStatusType status = ImpParamCatalog.ParseStatus(!string.IsNullOrEmpty(p?.StatusEffectKind) ? p.StatusEffectKind : def.StatusEffectKind);
			float statusChance = p?.StatusChance ?? (def.StatusChance > 0f ? def.StatusChance : 1f);
			float statusDur = def.StatusDurationSec > 0f ? def.StatusDurationSec : 2.5f;
			bool isFire = status == ImpStatusType.Burning || def.HitVfxType == 3;

			switch (behavior)
			{
				case ImpBehaviorKind.ExplosiveBolt:
				case ImpBehaviorKind.RangedLaser:
				case ImpBehaviorKind.ShotgunCone:
					FireBallistic(weapon, owner, origin, facing, def, p, behavior, area, speed, amount, baseDmg, isFire, status, statusChance, statusDur);
					break;
				case ImpBehaviorKind.FlameStream:
					FireFlameStream(weapon, owner, origin, facing, def, p, area, speed, amount, baseDmg, secDmg, status, statusDur);
					break;
				case ImpBehaviorKind.ContinuousBeam:
					FireBeam(weapon, owner, origin, facing, def, p, area, baseDmg, isFire, status, statusDur);
					break;
				case ImpBehaviorKind.ChainLightning:
					FireChainLightning(weapon, origin, def, area, amount, baseDmg, status, statusDur);
					break;
				case ImpBehaviorKind.MeleeSweep:
				case ImpBehaviorKind.DirectionalThrust:
				case ImpBehaviorKind.DualClamp:
					FireMelee(weapon, owner, origin, facing, def, p, behavior, area, amount, baseDmg, isFire, status, statusChance, statusDur);
					break;
				case ImpBehaviorKind.SpinningAxe:
					FireSpinningAxe(weapon, owner, origin, facing, def, area, speed, amount, baseDmg, isFire, status, statusDur);
					break;
				case ImpBehaviorKind.MortarZone:
				case ImpBehaviorKind.OrbitalStrike:
				case ImpBehaviorKind.SlidingShaderZone:
					FireMortarOrStrike(weapon, owner, origin, facing, def, p, behavior, area, speed, amount, baseDmg, secDmg, isFire, status, statusDur);
					break;
				case ImpBehaviorKind.LayeredAura:
				case ImpBehaviorKind.ShieldAura:
					LiveAuraRig rig = EnsureAuraRig(weapon, owner, def, p, behavior);
					PulseAura(rig, origin, area, baseDmg, secDmg, isFire, status, statusDur);
					break;
				case ImpBehaviorKind.BouncingOrbital:
					FireBouncingOrbital(weapon, owner, origin, facing, def, area, speed, amount, baseDmg, isFire, status, statusDur);
					break;
				case ImpBehaviorKind.Boomerang:
					FireBoomerang(weapon, owner, origin, facing, def, area, speed, amount, baseDmg, status, statusDur);
					break;
				case ImpBehaviorKind.TetherHarpoon:
					FireTetherHarpoon(weapon, owner, origin, facing, def, area, speed, amount, baseDmg);
					break;
				case ImpBehaviorKind.AutonomousFamiliar:
					FireFamiliar(weapon, owner, origin, def, area, speed, amount, baseDmg, isFire, status, statusDur);
					break;
			}
		}

		// =========================================================================
		// Fire Implementations
		// =========================================================================

		private void FireBallistic(Weapon w, CharacterController owner, Vector2 origin, Vector2 facing, WeaponDef def, ImpWeaponParams p, ImpBehaviorKind behavior, float area, float speed, int amount, float baseDmg, bool isFire, ImpStatusType status, float statusChance, float statusDur)
		{
			EnemyController closest = ImpSpatialGrid.FindClosest(origin, 10.5f);
			Vector2 aim = facing;
			if ((Object)(object)closest != (Object)null)
			{
				Vector3 ep = ((Component)closest).transform.position;
				Vector2 d = new Vector2(ep.x - origin.x, ep.y - origin.y);
				if (d.sqrMagnitude > 0.01f) aim = d.normalized;
			}

			int count = behavior == ImpBehaviorKind.ShotgunCone
				? Math.Clamp(def.ConePellets > 0 ? def.ConePellets + amount - 1 : amount + 4, 3, 12)
				: Math.Clamp(amount, 1, 8);
			float spreadDeg = behavior == ImpBehaviorKind.ShotgunCone
				? (def.ConeSpreadDeg > 0f ? def.ConeSpreadDeg : 32f)
				: (count > 1 ? 14f : 0f);
			float projSpeed = (behavior == ImpBehaviorKind.RangedLaser ? 16.5f : 13.0f) * speed;

			for (int i = 0; i < count; i++)
			{
				float frac = count > 1 ? ((float)i / (count - 1) - 0.5f) : 0f;
				Vector2 dir = RotateVec(aim, frac * spreadDeg);
				float ang = Mathf.Atan2(dir.y, dir.x) * 57.29578f;
				ImpProjectileActor actor = CreateLayeredActor(origin + dir * 0.35f, def.ProjectileSprite, 0.95f * area, 12, isFire ? 1 : 0, Color.white);
				actor.Transform.rotation = Quaternion.Euler(0f, 0f, ang);

				string trailMat = def.GetMat("trail");
				if (!string.IsNullOrEmpty(trailMat) || behavior == ImpBehaviorKind.RangedLaser)
				{
					actor.ConfigureTrail(true, 0.14f, 0.14f * area, 0.02f, Color.white, new Color(1f, 1f, 1f, 0f), trailMat, true);
				}

				_projectiles.Add(new LiveProjectile
				{
					Behavior = behavior,
					Weapon = w,
					Owner = owner,
					Def = def,
					Params = p,
					Actor = actor,
					Pos = origin + dir * 0.35f,
					Vel = dir * projSpeed,
					BaseSpeed = projSpeed,
					Radius = 0.18f * area,
					Area = area,
					Damage = baseDmg,
					Knockback = behavior == ImpBehaviorKind.ShotgunCone ? 1.8f : 0.45f,
					HitVfx = def.HitVfxType,
					IsFire = isFire,
					RemainingHits = behavior == ImpBehaviorKind.RangedLaser ? 3 : 1,
					RemainingBounces = def.SpecialBehavior != null && def.SpecialBehavior.IndexOf("ricochet", StringComparison.OrdinalIgnoreCase) >= 0 ? 3 : 0,
					Duration = behavior == ImpBehaviorKind.ShotgunCone ? 0.65f : 1.65f,
					ExplodeOnHit = behavior == ImpBehaviorKind.ExplosiveBolt || def.ExplosionRadius > 0f,
					ExplosionRadius = Math.Max(0.20f, def.ExplosionRadius > 0f ? def.ExplosionRadius * 0.44f : 0.25f) * area,
					ExplosionSprite = def.ExplosionSprite,
					ExplosionAudio = def.ExplosionAudioClip,
					Status = status,
					StatusChance = statusChance,
					StatusDuration = statusDur,
				});
			}
		}

		private void FireFlameStream(Weapon w, CharacterController owner, Vector2 origin, Vector2 facing, WeaponDef def, ImpWeaponParams p, float area, float speed, int amount, float baseDmg, float secDmg, ImpStatusType status, float statusDur)
		{
			int puffs = Math.Clamp(amount + 2, 4, 10);
			for (int i = 0; i < puffs; i++)
			{
				float frac = (float)i / Math.Max(1, puffs - 1) - 0.5f;
				Vector2 dir = RotateVec(facing, frac * 34f);
				float ang = Mathf.Atan2(dir.y, dir.x) * 57.29578f;
				ImpProjectileActor actor = CreateLayeredActor(origin + dir * 0.3f, def.ProjectileSprite, 0.45f * area, 12, 1, new Color(1f, 0.85f, 0.5f, 0.9f));
				actor.Transform.rotation = Quaternion.Euler(0f, 0f, ang);

				_projectiles.Add(new LiveProjectile
				{
					Behavior = ImpBehaviorKind.FlameStream,
					Weapon = w,
					Owner = owner,
					Def = def,
					Params = p,
					Actor = actor,
					Pos = origin + dir * 0.3f,
					Vel = dir * (6.2f * speed),
					Radius = 0.28f * area,
					Area = area,
					Damage = baseDmg * 0.75f,
					SecondaryDamage = secDmg,
					Knockback = 0.25f,
					HitVfx = 3,
					IsFire = true,
					RemainingHits = 8,
					Duration = 0.75f,
					Status = status != ImpStatusType.None ? status : ImpStatusType.Burning,
					StatusChance = 1f,
					StatusDuration = statusDur,
				});
			}
		}

		private void FireBeam(Weapon w, CharacterController owner, Vector2 origin, Vector2 facing, WeaponDef def, ImpWeaponParams p, float area, float baseDmg, bool isFire, ImpStatusType status, float statusDur)
		{
			float range = 3.4f * Math.Max(0.8f, area);
			EnemyController target = ImpSpatialGrid.FindStrongest(origin, range * 1.4f) ?? ImpSpatialGrid.FindClosest(origin, range * 1.4f);
			Vector2 dir = facing;
			if ((Object)(object)target != (Object)null)
			{
				Vector3 ep = ((Component)target).transform.position;
				Vector2 d = new Vector2(ep.x - origin.x, ep.y - origin.y);
				if (d.sqrMagnitude > 0.01f) dir = d.normalized;
			}
			float ang = Mathf.Atan2(dir.y, dir.x) * 57.29578f;

			ImpProjectileActor spr = !string.IsNullOrEmpty(def.ProjectileSprite)
				? CreateLayeredActor(origin + dir * (range * 0.5f), def.ProjectileSprite, 0.9f * area, 14, 1, Color.white)
				: null;
			ImpLineActor line = ImpObjectPools.RentLine(origin, origin + dir * range, 0.28f * area, isFire ? new Color(1f, 0.65f, 0.15f, 0.92f) : new Color(0.55f, 0.88f, 1f, 0.95f), 13, null, true);

			_beams.Add(new LiveBeam
			{
				Weapon = w,
				Owner = owner,
				Def = def,
				BeamSprite = spr,
				CoreLine = line,
				LockedTarget = target,
				AngleDeg = ang,
				Range = range,
				Width = 0.26f * area,
				Area = area,
				Damage = baseDmg * 0.6f,
				Duration = 1.6f,
				HitVfx = def.HitVfxType,
				IsFire = isFire,
				Status = status,
				StatusDuration = statusDur,
			});
		}

		private void FireChainLightning(Weapon w, Vector2 origin, WeaponDef def, float area, int amount, float baseDmg, ImpStatusType status, float statusDur)
		{
			int hops = Math.Clamp(def.ChainTargets > 0 ? def.ChainTargets : amount + 2, 2, 10);
			float hopRange = def.ChainRange > 0f ? def.ChainRange : 5.2f * area;
			_chainVisited.Clear();
			Vector2 cur = origin;
			EnemyController prev = null;

			for (int i = 0; i < hops; i++)
			{
				EnemyController next = ImpSpatialGrid.FindClosest(cur, i == 0 ? 10f : hopRange, exclude: prev);
				if ((Object)(object)next == (Object)null || !_chainVisited.Add(((Il2CppObjectBase)next).Pointer)) break;
				Vector3 np3 = ((Component)next).transform.position;
				Vector2 np = new Vector2(np3.x, np3.y);

				ImpLineActor arc = ImpObjectPools.RentLine(cur, np, 0.18f * area, new Color(0.65f, 0.88f, 1f, 0.95f), 17, null, true);
				ImpWeaponEngine.SchedulePoolReturn(arc, 0.22f);
				if (ImpWeaponEngine.DealWeaponDamage(w, next, baseDmg, def.HitVfxType > 0 ? def.HitVfxType : 10, 0.5f))
				{
					if (status != ImpStatusType.None) ImpStatusEngine.Apply(next, w, status, statusDur, Math.Max(2f, baseDmg * 0.35f));
				}
				cur = np;
				prev = next;
			}
		}

		private void FireMelee(Weapon w, CharacterController owner, Vector2 origin, Vector2 facing, WeaponDef def, ImpWeaponParams p, ImpBehaviorKind behavior, float area, int amount, float baseDmg, bool isFire, ImpStatusType status, float statusChance, float statusDur)
		{
			IntPtr wPtr = ((Il2CppObjectBase)w).Pointer;
			_comboCounters.TryGetValue(wPtr, out int combo);
			combo = (combo + 1) % 4;
			_comboCounters[wPtr] = combo;

			bool finisher = behavior == ImpBehaviorKind.MeleeSweep && combo == 0;
			float ang = Mathf.Atan2(facing.y, facing.x) * 57.29578f;
			float range = (finisher ? 1.32f : 1.08f) * area;
			Vector2 fxPos = finisher ? origin : origin + facing * (0.95f * area);

			string vfxKey = finisher && !string.IsNullOrEmpty(def.ExplosionSprite) ? def.ExplosionSprite : def.ProjectileSprite;
			if (!string.IsNullOrEmpty(vfxKey))
			{
				ImpProjectileActor fx = CreateLayeredActor(fxPos, vfxKey, (finisher ? 1.45f : 1.15f) * area, 15, isFire ? 1 : 0, Color.white);
				fx.Transform.rotation = Quaternion.Euler(0f, 0f, ang);
				ImpWeaponEngine.SchedulePoolReturn(fx, 0.35f);
			}

			if (finisher || behavior == ImpBehaviorKind.DualClamp)
			{
				ImpSpatialGrid.QueryCircle(fxPos, range, _queryBuf);
			}
			else if (behavior == ImpBehaviorKind.DirectionalThrust)
			{
				ImpSpatialGrid.QueryCapsule(origin, origin + facing * range, 0.26f * area, _queryBuf);
			}
			else
			{
				ImpSpatialGrid.QueryCone(origin, facing, range, 70f, _queryBuf);
			}

			float dmg = finisher ? baseDmg * 1.6f : baseDmg * 1.15f;
			for (int i = 0; i < _queryBuf.Count; i++)
			{
				if (ImpWeaponEngine.DealWeaponDamage(w, _queryBuf[i], dmg, def.HitVfxType, finisher ? 2.0f : 0.9f, isFire))
				{
					if (status != ImpStatusType.None && Random.value <= statusChance)
						ImpStatusEngine.Apply(_queryBuf[i], w, status, statusDur, Math.Max(2f, baseDmg * 0.4f));
				}
			}
		}

		private void FireSpinningAxe(Weapon w, CharacterController owner, Vector2 origin, Vector2 facing, WeaponDef def, float area, float speed, int amount, float baseDmg, bool isFire, ImpStatusType status, float statusDur)
		{
			int count = Math.Clamp(amount, 1, 4);
			float orbitR = (def.OrbitRadius > 0f ? def.OrbitRadius * 0.46f : 0.85f) * area;
			float startBase = Mathf.Atan2(facing.y, facing.x) * 57.29578f;

			for (int i = 0; i < count; i++)
			{
				float a = startBase + i * (360f / count);
				Vector2 pos = origin + AngleToDir(a) * orbitR;
				ImpProjectileActor actor = CreateLayeredActor(pos, def.ProjectileSprite, 1.15f * area, 15, 0, Color.white);
				_projectiles.Add(new LiveProjectile
				{
					Behavior = ImpBehaviorKind.SpinningAxe,
					Weapon = w,
					Owner = owner,
					Def = def,
					Actor = actor,
					Pos = pos,
					OrbitRadius = orbitR,
					OrbitAngle = a,
					AngularVel = 220f * speed,
					AngularAccel = 190f * speed,
					Radius = 0.38f * area,
					Area = area,
					Damage = baseDmg * 0.9f,
					Knockback = 1.0f,
					HitVfx = def.HitVfxType,
					IsFire = isFire,
					Duration = 3.2f,
					RemainingHits = 999,
					Status = status,
					StatusChance = 1f,
					StatusDuration = statusDur,
				});
			}
		}

		private void FireMortarOrStrike(Weapon w, CharacterController owner, Vector2 origin, Vector2 facing, WeaponDef def, ImpWeaponParams p, ImpBehaviorKind behavior, float area, float speed, int amount, float baseDmg, float secDmg, bool isFire, ImpStatusType status, float statusDur)
		{
			int count = Math.Clamp(amount, 1, 5);
			for (int i = 0; i < count; i++)
			{
				Vector2 target;
				if (i == 0 && ImpSpatialGrid.FindDensestCluster(origin, 9.0f, out Vector2 cluster))
				{
					target = cluster;
				}
				else
				{
					EnemyController rnd = ImpSpatialGrid.FindRandomInCircle(origin, 9.0f);
					target = (Object)(object)rnd != (Object)null
						? new Vector2(((Component)rnd).transform.position.x, ((Component)rnd).transform.position.y)
						: origin + RotateVec(facing, (i - (count - 1) * 0.5f) * 35f) * 3.5f;
				}

				Vector2 start = behavior == ImpBehaviorKind.OrbitalStrike ? target + new Vector2(0f, 8.5f) : origin;
				ImpProjectileActor actor = CreateLayeredActor(start, def.ProjectileSprite, 1.0f * area, 16, 0, Color.white);
				if (!string.IsNullOrEmpty(p?.ShadowSprite))
				{
					actor.SetShadow(ModAssets.GetCachedSprite(p.ShadowSprite), 1.0f * area, Vector2.zero, -60, 0.55f);
				}

				_projectiles.Add(new LiveProjectile
				{
					Behavior = behavior,
					Weapon = w,
					Owner = owner,
					Def = def,
					Params = p,
					Actor = actor,
					Pos = start,
					TargetPos = target,
					Vel = (target - start) / Math.Clamp(0.55f / speed, 0.30f, 0.80f),
					Radius = 0.6f * area,
					Area = area,
					Damage = baseDmg * 1.35f,
					SecondaryDamage = secDmg,
					Knockback = 1.6f,
					HitVfx = def.HitVfxType,
					IsFire = isFire,
					Duration = Math.Clamp(0.55f / speed, 0.30f, 0.80f),
					IsParabolic = behavior != ImpBehaviorKind.OrbitalStrike,
					ExplodeOnHit = true,
					ExplosionRadius = Math.Max(0.60f, def.GroundZoneRadius > 0f ? def.GroundZoneRadius * 0.46f : 0.68f) * area,
					ExplosionSprite = def.ExplosionSprite,
					ExplosionAudio = def.ExplosionAudioClip,
					SpawnZoneOnImpact = true,
					Status = status,
					StatusChance = 1f,
					StatusDuration = statusDur,
				});
			}
		}

		private void FireBouncingOrbital(Weapon w, CharacterController owner, Vector2 origin, Vector2 facing, WeaponDef def, float area, float speed, int amount, float baseDmg, bool isFire, ImpStatusType status, float statusDur)
		{
			int count = Math.Clamp(amount, 1, 7);
			for (int i = 0; i < count; i++)
			{
				Vector2 dir = AngleToDir(i * (360f / count) + Random.Range(-15f, 15f));
				ImpProjectileActor actor = CreateLayeredActor(origin, def.ProjectileSprite, 1.05f * area, 14, 0, Color.white);
				actor.ConfigureTrail(true, 0.20f, 0.14f * area, 0.02f, Color.white, new Color(1f, 1f, 1f, 0f), def.GetMat("trail"), true);

				_projectiles.Add(new LiveProjectile
				{
					Behavior = ImpBehaviorKind.BouncingOrbital,
					Weapon = w,
					Owner = owner,
					Def = def,
					Actor = actor,
					Pos = origin,
					Vel = dir * (10.0f * speed),
					BaseSpeed = 10.0f * speed,
					Radius = 0.34f * area,
					Area = area,
					Damage = baseDmg,
					Knockback = 0.4f,
					HitVfx = def.HitVfxType,
					IsFire = isFire,
					RemainingHits = 999,
					Duration = 3.0f,
					ScreenEdgeBounce = true,
					Status = status,
					StatusChance = 1f,
					StatusDuration = statusDur,
				});
			}
		}

		private void FireBoomerang(Weapon w, CharacterController owner, Vector2 origin, Vector2 facing, WeaponDef def, float area, float speed, int amount, float baseDmg, ImpStatusType status, float statusDur)
		{
			int count = Math.Clamp(amount, 1, 5);
			for (int i = 0; i < count; i++)
			{
				Vector2 dir = RotateVec(facing, (i - (count - 1) * 0.5f) * 26f);
				ImpProjectileActor actor = CreateLayeredActor(origin, def.ProjectileSprite, 1.1f * area, 15, 1, Color.white);
				_projectiles.Add(new LiveProjectile
				{
					Behavior = ImpBehaviorKind.Boomerang,
					Weapon = w,
					Owner = owner,
					Def = def,
					Actor = actor,
					Pos = origin,
					Vel = dir * (11.5f * speed),
					BaseSpeed = 11.5f * speed,
					Radius = 0.36f * area,
					Area = area,
					Damage = baseDmg * 1.2f,
					Knockback = 0.5f,
					HitVfx = def.HitVfxType,
					RemainingHits = 999,
					FlipTime = 0.90f,
					Duration = 3.5f,
					Status = status,
					StatusChance = 1f,
					StatusDuration = statusDur,
				});
			}
		}

		private void FireTetherHarpoon(Weapon w, CharacterController owner, Vector2 origin, Vector2 facing, WeaponDef def, float area, float speed, int amount, float baseDmg)
		{
			int hooks = Math.Clamp(amount, 1, 4);
			for (int i = 0; i < hooks; i++)
			{
				Vector2 dir = RotateVec(facing, (i - (hooks - 1) * 0.5f) * 30f);
				float ang = Mathf.Atan2(dir.y, dir.x) * 57.29578f;
				ImpProjectileActor hook = CreateLayeredActor(origin, def.ProjectileSprite, 1.0f * area, 15, 0, Color.white);
				hook.Transform.rotation = Quaternion.Euler(0f, 0f, ang);
				ImpLineActor rope = ImpObjectPools.RentLine(origin, origin, 0.14f * area, Color.white, 13, def.GetMat("rope"), false);

				_projectiles.Add(new LiveProjectile
				{
					Behavior = ImpBehaviorKind.TetherHarpoon,
					Weapon = w,
					Owner = owner,
					Def = def,
					Actor = hook,
					TetherLine = rope,
					Pos = origin,
					Vel = dir * (14.5f * speed),
					BaseSpeed = 14.5f * speed,
					Radius = 0.30f * area,
					Area = area,
					Damage = baseDmg,
					HitVfx = def.HitVfxType,
					RemainingHits = 999,
					FlipTime = 0.38f,
					Duration = 2.0f,
					DragEnemies = true,
				});
			}
		}

		private void FireFamiliar(Weapon w, CharacterController owner, Vector2 origin, WeaponDef def, float area, float speed, int amount, float baseDmg, bool isFire, ImpStatusType status, float statusDur)
		{
			int count = Math.Clamp(amount, 1, 4);
			for (int i = 0; i < count; i++)
			{
				Vector2 pos = origin + AngleToDir(i * (360f / count)) * 0.5f;
				ImpProjectileActor actor = CreateLayeredActor(pos, def.ProjectileSprite, 1.1f * area, 14, 0, Color.white);
				_projectiles.Add(new LiveProjectile
				{
					Behavior = ImpBehaviorKind.AutonomousFamiliar,
					Weapon = w,
					Owner = owner,
					Def = def,
					Actor = actor,
					Pos = pos,
					BaseSpeed = 8.8f * speed,
					Radius = 0.42f * area,
					Area = area,
					Damage = baseDmg * 1.15f,
					HitVfx = def.HitVfxType,
					IsFire = isFire,
					RemainingHits = 999,
					Duration = 3.6f,
					ExplosionSprite = def.ExplosionSprite,
					ExplosionAudio = def.ExplosionAudioClip,
					Status = status,
					StatusChance = 1f,
					StatusDuration = statusDur,
				});
			}
		}

		private void PulseAura(LiveAuraRig rig, Vector2 origin, float area, float baseDmg, float secDmg, bool isFire, ImpStatusType status, float statusDur)
		{
			rig.PulseTimer = 0f;
			if (rig.Behavior == ImpBehaviorKind.ShieldAura)
			{
				if (rig.ShieldCharges < rig.MaxCharges)
				{
					rig.ShieldCharges++;
					rig.ShieldRechargeTimer = 0f;
				}
				return;
			}

			ImpSpatialGrid.QueryCircle(origin, 0.64f * area, _queryBuf);
			for (int i = 0; i < _queryBuf.Count; i++)
			{
				if (ImpWeaponEngine.DealWeaponDamage(rig.Weapon, _queryBuf[i], baseDmg, rig.Def.HitVfxType, 0.8f, isFire))
				{
					if (status != ImpStatusType.None)
						ImpStatusEngine.Apply(_queryBuf[i], rig.Weapon, status, statusDur, Math.Max(2f, secDmg));
				}
			}
		}

		public override bool TryAbsorbOwnerDamage(Weapon weapon, CharacterController owner, WeaponDef def, ImpWeaponParams p, ImpBehaviorKind behavior)
		{
			if (behavior != ImpBehaviorKind.ShieldAura) return false;
			LiveAuraRig rig = EnsureAuraRig(weapon, owner, def, p, behavior);
			if (rig.ShieldCharges <= 0) return false;

			rig.ShieldCharges--;
			rig.ShieldRechargeTimer = 0f;
			ImpWeaponEngine.GetWeaponOrigin(weapon, out Vector2 origin, out _);
			float area = Math.Max(0.7f, weapon.PArea());
			float dmg = Math.Max(8f, weapon.PPower() * 14f);

			if (!string.IsNullOrEmpty(def.ExplosionAudioClip)) SoundPatches.PlayWeaponClip(def.ExplosionAudioClip);
			SpawnOneShotVfx(def.ExplosionSprite, origin, 1.70f * area, 22f, 1);
			ImpSpatialGrid.QueryCircle(origin, 0.85f * area, _queryBuf);
			for (int i = 0; i < _queryBuf.Count; i++)
			{
				ImpWeaponEngine.DealWeaponDamage(weapon, _queryBuf[i], dmg, def.HitVfxType, 2.2f);
			}
			return true;
		}

		// =========================================================================
		// Per-Frame Update
		// =========================================================================

		public override void OnUpdate(Weapon weapon, CharacterController owner, float dt, WeaponDef def, ImpWeaponParams p, ImpBehaviorKind behavior)
		{
			if ((behavior == ImpBehaviorKind.LayeredAura || behavior == ImpBehaviorKind.ShieldAura) && (Object)(object)weapon != (Object)null && (Object)(object)owner != (Object)null)
			{
				LiveAuraRig rig = EnsureAuraRig(weapon, owner, def, p, behavior);
				TickAuraRig(rig, dt);
			}

			int frame = Time.frameCount;
			if (frame == _lastGlobalTickFrame) return;
			_lastGlobalTickFrame = frame;

			TickProjectiles(dt);
			TickBeams(dt);
			TickZones(dt);
		}

		private void TickAuraRig(LiveAuraRig rig, float dt)
		{
			try { if (rig.Owner.IsDead) return; } catch { return; }
			ImpWeaponEngine.GetWeaponOrigin(rig.Weapon, out Vector2 origin, out _);
			float area = Math.Max(0.6f, rig.Weapon.PArea());
			float scale = 1.28f * area;

			SyncActor(rig.BaseLayer, origin, scale);
			SyncActor(rig.CircleLayer, origin, scale * 0.92f);
			SyncActor(rig.ShieldLayer, origin, 0.72f * area);

			if (rig.CircleLayer != null && (Object)(object)rig.CircleLayer.Transform != (Object)null)
			{
				rig.CircleAngle = (rig.CircleAngle + 28f * dt) % 360f;
				rig.CircleLayer.Transform.rotation = Quaternion.Euler(0f, 0f, rig.CircleAngle);
			}

			if (rig.PulseLayer != null && (Object)(object)rig.PulseLayer.Transform != (Object)null)
			{
				rig.PulseTimer += dt;
				float t = Math.Clamp(rig.PulseTimer / 0.65f, 0f, 1f);
				float s = Mathf.Lerp(0.22f, 1.04f, t) * scale;
				rig.PulseLayer.Transform.position = new Vector3(origin.x, origin.y, 0f);
				rig.PulseLayer.SetWorldDiameter(s);
				if ((Object)(object)rig.PulseLayer.SpriteRenderer != (Object)null)
				{
					Color c = rig.PulseLayer.SpriteRenderer.color;
					rig.PulseLayer.SpriteRenderer.color = new Color(c.r, c.g, c.b, (1f - t) * 0.42f);
				}
			}

			if (rig.Behavior == ImpBehaviorKind.ShieldAura)
			{
				if (rig.ShieldCharges < rig.MaxCharges)
				{
					rig.ShieldRechargeTimer += dt;
					if (rig.ShieldRechargeTimer >= 7.5f) { rig.ShieldRechargeTimer = 0f; rig.ShieldCharges++; }
				}
				if (rig.ShieldLayer != null && (Object)(object)rig.ShieldLayer.SpriteRenderer != (Object)null)
					((Renderer)rig.ShieldLayer.SpriteRenderer).enabled = rig.ShieldCharges > 0;
			}
			else
			{
				rig.TickTimer -= dt;
				if (rig.TickTimer <= 0f)
				{
					rig.TickTimer = 0.95f;
					ImpStatusType st = ImpParamCatalog.ParseStatus(rig.Def?.StatusEffectKind);
					bool isFire = st == ImpStatusType.Burning || (rig.Def?.HitVfxType ?? 0) == 3;
					PulseAura(rig, origin, area, Math.Max(2.5f, rig.Weapon.PPower() * 10f), Math.Max(1.5f, rig.Weapon.SecondaryPPower() * 6f), isFire, st, 2.5f);
				}
			}
		}

		private void TickProjectiles(float dt)
		{
			Camera cam = Camera.main;
			Vector3 camPos = (Object)(object)cam != (Object)null ? cam.transform.position : Vector3.zero;
			float halfH = (Object)(object)cam != (Object)null ? cam.orthographicSize - 0.35f : 5.0f;
			float halfW = halfH * ((Object)(object)cam != (Object)null ? cam.aspect : 1.7778f) - 0.35f;

			for (int i = _projectiles.Count - 1; i >= 0; i--)
			{
				LiveProjectile p = _projectiles[i];
				p.Elapsed += dt;

				if (p.Actor == null || !p.Actor.Active || p.RemainingHits <= 0 || p.Elapsed >= p.Duration)
				{
					if (p.SpawnZoneOnImpact && p.Elapsed >= p.Duration) DetonateProjectile(p);
					ReturnProj(p);
					_projectiles.RemoveAt(i);
					continue;
				}

				if (p.HitCooldowns.Count > 0)
				{
					_cdKeys.Clear();
					foreach (var kv in p.HitCooldowns) _cdKeys.Add(kv.Key);
					for (int k = 0; k < _cdKeys.Count; k++)
					{
						float rem = p.HitCooldowns[_cdKeys[k]] - dt;
						if (rem <= 0f) p.HitCooldowns.Remove(_cdKeys[k]);
						else p.HitCooldowns[_cdKeys[k]] = rem;
					}
				}

				if (p.Behavior == ImpBehaviorKind.SpinningAxe)
				{
					ImpWeaponEngine.GetWeaponOrigin(p.Weapon, out Vector2 ownPos, out _);
					p.AngularVel = Math.Min(920f, p.AngularVel + p.AngularAccel * dt);
					p.OrbitAngle = (p.OrbitAngle + p.AngularVel * dt) % 360f;
					p.Pos = ownPos + AngleToDir(p.OrbitAngle) * p.OrbitRadius;
					p.Actor.Transform.position = new Vector3(p.Pos.x, p.Pos.y, 0f);
					p.Actor.Transform.rotation = Quaternion.Euler(0f, 0f, p.OrbitAngle + 90f);
				}
				else if (p.Behavior == ImpBehaviorKind.Boomerang)
				{
					ImpWeaponEngine.GetWeaponOrigin(p.Weapon, out Vector2 ownPos, out _);
					if (!p.Returning && p.Elapsed >= p.FlipTime) p.Returning = true;
					if (p.Returning)
					{
						Vector2 toOwn = ownPos - p.Pos;
						float dist = toOwn.magnitude;
						if (dist <= 0.55f) { ReturnProj(p); _projectiles.RemoveAt(i); continue; }
						p.Vel = Vector2.Lerp(p.Vel, (toOwn / dist) * (p.BaseSpeed * 1.3f), Math.Clamp(dt * 6f, 0f, 1f));
					}
					p.Pos += p.Vel * dt;
					p.Actor.Transform.position = new Vector3(p.Pos.x, p.Pos.y, 0f);
					p.Actor.Transform.Rotate(0f, 0f, 720f * dt);
				}
				else if (p.Behavior == ImpBehaviorKind.TetherHarpoon)
				{
					ImpWeaponEngine.GetWeaponOrigin(p.Weapon, out Vector2 ownPos, out _);
					if (!p.Returning && p.Elapsed >= p.FlipTime) p.Returning = true;
					if (!p.Returning)
					{
						p.Pos += p.Vel * dt;
						for (int c = ModRuntimeState.ActiveGhostClouds.Count - 1; c >= 0; c--)
						{
							Transform ct = ModRuntimeState.ActiveGhostClouds[c];
							if ((Object)(object)ct == (Object)null) { ModRuntimeState.ActiveGhostClouds.RemoveAt(c); continue; }
							if (Vector2.Distance(p.Pos, new Vector2(ct.position.x, ct.position.y)) <= 1.25f * p.Area && !p.HookedClouds.Contains(ct))
								p.HookedClouds.Add(ct);
						}
					}
					else
					{
						Vector2 toOwn = ownPos - p.Pos;
						float dist = toOwn.magnitude;
						if (dist <= 0.50f) { ReturnProj(p); _projectiles.RemoveAt(i); continue; }
						p.Pos += (toOwn / dist) * (p.BaseSpeed * 1.25f * dt);
						for (int h = 0; h < p.HookedEnemies.Count; h++)
						{
							EnemyController ec = p.HookedEnemies[h];
							if ((Object)(object)ec == (Object)null) continue;
							try
							{
								if (!ec.IsUnitDead() && !ec.IsBoss)
								{
									Transform et = ((Component)ec).transform;
									Vector2 pulled = Vector2.Lerp(new Vector2(et.position.x, et.position.y), p.Pos, 0.75f);
									et.position = new Vector3(pulled.x, pulled.y, et.position.z);
								}
							}
							catch { }
						}
						for (int c = 0; c < p.HookedClouds.Count; c++)
						{
							if ((Object)(object)p.HookedClouds[c] != (Object)null)
								p.HookedClouds[c].position = new Vector3(p.Pos.x, p.Pos.y, p.HookedClouds[c].position.z);
						}
					}
					p.Actor.Transform.position = new Vector3(p.Pos.x, p.Pos.y, 0f);
					if (p.TetherLine != null) p.TetherLine.SetPoints(ownPos, p.Pos);
				}
				else if (p.Behavior == ImpBehaviorKind.AutonomousFamiliar)
				{
					ImpWeaponEngine.GetWeaponOrigin(p.Weapon, out Vector2 ownPos, out _);
					EnemyController nearE = ImpSpatialGrid.FindClosest(p.Pos, 7.0f);
					Vector2 goal = (Object)(object)nearE != (Object)null
						? new Vector2(((Component)nearE).transform.position.x, ((Component)nearE).transform.position.y)
						: ownPos + AngleToDir(p.Elapsed * 140f) * 1.8f;
					p.Pos = Vector2.MoveTowards(p.Pos, goal, p.BaseSpeed * dt);
					p.Actor.Transform.position = new Vector3(p.Pos.x, p.Pos.y, 0f);
					if ((Object)(object)p.Actor.SpriteRenderer != (Object)null) p.Actor.SpriteRenderer.flipX = goal.x < p.Pos.x;
				}
				else
				{
					p.Pos += p.Vel * dt;
					if (p.ScreenEdgeBounce)
					{
						if (p.Pos.x < camPos.x - halfW && p.Vel.x < 0f) p.Vel.x = -p.Vel.x;
						else if (p.Pos.x > camPos.x + halfW && p.Vel.x > 0f) p.Vel.x = -p.Vel.x;
						if (p.Pos.y < camPos.y - halfH && p.Vel.y < 0f) p.Vel.y = -p.Vel.y;
						else if (p.Pos.y > camPos.y + halfH && p.Vel.y > 0f) p.Vel.y = -p.Vel.y;
					}
					float arcY = p.IsParabolic ? Mathf.Sin(Math.Clamp(p.Elapsed / Math.Max(0.05f, p.Duration), 0f, 1f) * 3.1415927f) * 2.0f : 0f;
					p.Actor.Transform.position = new Vector3(p.Pos.x, p.Pos.y + arcY, 0f);
					if (p.Behavior == ImpBehaviorKind.FlameStream)
					{
						float sc = Mathf.Lerp(0.4f, 1.15f, p.Elapsed / p.Duration) * p.Area;
						p.Actor.Transform.localScale = new Vector3(sc, sc, 1f);
					}
				}

				if (p.SpawnZoneOnImpact) continue;

				// Collision check
				ImpSpatialGrid.QueryCircle(p.Pos, p.Radius, _queryBuf);
				for (int h = 0; h < _queryBuf.Count && p.RemainingHits > 0; h++)
				{
					EnemyController ec = _queryBuf[h];
					IntPtr ePtr = ((Il2CppObjectBase)ec).Pointer;
					if (p.RemainingHits > 10)
					{
						if (p.HitCooldowns.ContainsKey(ePtr)) continue;
						p.HitCooldowns[ePtr] = 0.35f;
					}
					else if (!p.HitOnce.Add(ePtr)) continue;

					if (ImpWeaponEngine.DealWeaponDamage(p.Weapon, ec, p.Damage, p.HitVfx, p.Knockback, p.IsFire))
					{
						if (p.Status != ImpStatusType.None && Random.value <= p.StatusChance)
							ImpStatusEngine.Apply(ec, p.Weapon, p.Status, p.StatusDuration, Math.Max(2f, p.Damage * 0.35f));

						if (p.DragEnemies && !p.HookedEnemies.Contains(ec)) p.HookedEnemies.Add(ec);

						if (p.ExplodeOnHit)
						{
							DetonateProjectile(p);
							p.RemainingHits = 0;
							break;
						}

						if (p.RemainingBounces > 0)
						{
							p.RemainingBounces--;
							EnemyController next = ImpSpatialGrid.FindClosest(p.Pos, 6.5f, exclude: ec);
							if ((Object)(object)next != (Object)null)
							{
								Vector3 np = ((Component)next).transform.position;
								Vector2 nd = new Vector2(np.x - p.Pos.x, np.y - p.Pos.y);
								if (nd.sqrMagnitude > 0.01f) p.Vel = nd.normalized * p.BaseSpeed;
							}
						}
						else if (p.RemainingHits < 100)
						{
							p.RemainingHits--;
						}
					}
				}
			}
		}

		private void DetonateProjectile(LiveProjectile p)
		{
			if (!string.IsNullOrEmpty(p.ExplosionAudio)) SoundPatches.PlayWeaponClip(p.ExplosionAudio);
			SpawnOneShotVfx(p.ExplosionSprite, p.Pos, Math.Max(0.28f, p.ExplosionRadius * 2.10f), 22f, 1);

			ImpSpatialGrid.QueryCircle(p.Pos, p.ExplosionRadius, _queryBuf);
			for (int i = 0; i < _queryBuf.Count; i++)
			{
				if (ImpWeaponEngine.DealWeaponDamage(p.Weapon, _queryBuf[i], p.Damage, p.HitVfx, p.Knockback, p.IsFire))
				{
					if (p.Status != ImpStatusType.None)
						ImpStatusEngine.Apply(_queryBuf[i], p.Weapon, p.Status, p.StatusDuration, Math.Max(2f, p.SecondaryDamage));
				}
			}

			if (p.SpawnZoneOnImpact)
			{
				string zoneKey = p.Def?.GetVfx("zone", p.ExplosionSprite);
				List<Sprite> frames = !string.IsNullOrEmpty(zoneKey) ? ModAssets.GetAnimationFrames(zoneKey) : null;
				Sprite decal = !string.IsNullOrEmpty(p.Def?.GetVfx("decal")) ? ModAssets.GetCachedSprite(p.Def.GetVfx("decal")) : null;
				float durSec = p.Def != null && p.Def.GroundZoneDurationMs > 0f ? p.Def.GroundZoneDurationMs * 0.001f : 2.6f;

				ImpZoneActor za = ImpObjectPools.RentZone(p.Pos, frames, 16f, decal, Math.Max(0.85f, p.ExplosionRadius * 2.0f), topOrder: 2, decalOrder: -90, blendMode: p.IsFire ? 1 : 0);
				bool isShaderSlide = p.Behavior == ImpBehaviorKind.SlidingShaderZone;
				if (isShaderSlide && !string.IsNullOrEmpty(p.Def?.GetMat("zone")))
				{
					za.GetOrCreateInstanceMaterial(p.Def.GetMat("zone"), false);
				}

				bool isMist = p.Def != null && string.Equals(p.Def.ZoneVariant, "mist", StringComparison.OrdinalIgnoreCase);
				if (isMist && (Object)(object)za.Transform != (Object)null) ModRuntimeState.ActiveGhostClouds.Add(za.Transform);

				_zones.Add(new LiveGroundZone
				{
					Weapon = p.Weapon,
					Def = p.Def,
					Actor = za,
					Center = p.Pos,
					MoveDir = isShaderSlide ? AngleToDir(Random.Range(0f, 360f)) : Vector2.zero,
					MoveSpeed = isShaderSlide ? 1.5f : 0f,
					Radius = p.ExplosionRadius,
					BaseScale = 1.25f * p.Area,
					EndScale = isShaderSlide ? 2.0f * p.Area : 1.25f * p.Area,
					TickDamage = Math.Max(2f, p.SecondaryDamage > 0f ? p.SecondaryDamage : p.Damage * 0.35f),
					Duration = durSec,
					TickInterval = 0.38f,
					HitVfx = p.HitVfx,
					IsFire = p.IsFire,
					DriveDissolveShader = isShaderSlide,
					IsMistCloud = isMist,
					Status = p.Status,
					StatusDuration = p.StatusDuration,
				});
			}
		}

		private void TickBeams(float dt)
		{
			for (int i = _beams.Count - 1; i >= 0; i--)
			{
				LiveBeam b = _beams[i];
				b.Elapsed += dt;
				if (b.Elapsed >= b.Duration || (Object)(object)b.Weapon == (Object)null)
				{
					if (b.BeamSprite != null) ImpObjectPools.ReturnProjectile(b.BeamSprite);
					if (b.CoreLine != null) ImpObjectPools.ReturnLine(b.CoreLine);
					_beams.RemoveAt(i);
					continue;
				}

				ImpWeaponEngine.GetWeaponOrigin(b.Weapon, out Vector2 origin, out _);
				bool alive = (Object)(object)b.LockedTarget != (Object)null;
				if (alive) { try { alive = !b.LockedTarget.IsUnitDead(); } catch { alive = false; } }
				if (!alive) b.LockedTarget = ImpSpatialGrid.FindStrongest(origin, b.Range * 1.4f) ?? ImpSpatialGrid.FindClosest(origin, b.Range * 1.4f);

				if ((Object)(object)b.LockedTarget != (Object)null)
				{
					Vector3 tp = ((Component)b.LockedTarget).transform.position;
					float desired = Mathf.Atan2(tp.y - origin.y, tp.x - origin.x) * 57.29578f;
					b.AngleDeg = Mathf.MoveTowardsAngle(b.AngleDeg, desired, 180f * dt);
				}

				Vector2 dir = AngleToDir(b.AngleDeg);
				Vector2 end = origin + dir * b.Range;
				if (b.CoreLine != null) b.CoreLine.SetPoints(origin, end);
				if (b.BeamSprite != null && (Object)(object)b.BeamSprite.Transform != (Object)null)
				{
					Vector2 mid = (origin + end) * 0.5f;
					b.BeamSprite.Transform.position = new Vector3(mid.x, mid.y, 0f);
					b.BeamSprite.Transform.rotation = Quaternion.Euler(0f, 0f, b.AngleDeg);
				}

				b.TickTimer -= dt;
				if (b.TickTimer <= 0f)
				{
					b.TickTimer = 0.10f;
					ImpSpatialGrid.QueryCapsule(origin, end, b.Width, _queryBuf);
					for (int h = 0; h < _queryBuf.Count; h++)
					{
						if (ImpWeaponEngine.DealWeaponDamage(b.Weapon, _queryBuf[h], b.Damage, b.HitVfx, 0.2f, b.IsFire))
						{
							if (b.Status != ImpStatusType.None) ImpStatusEngine.Apply(_queryBuf[h], b.Weapon, b.Status, b.StatusDuration, Math.Max(2f, b.Damage * 0.5f));
						}
					}
				}
			}
		}

		private void TickZones(float dt)
		{
			for (int i = _zones.Count - 1; i >= 0; i--)
			{
				LiveGroundZone z = _zones[i];
				z.Elapsed += dt;
				if (z.Elapsed >= z.Duration || z.Actor == null || !z.Actor.Active)
				{
					if (z.IsMistCloud && z.Actor != null && (Object)(object)z.Actor.Transform != (Object)null)
						ModRuntimeState.ActiveGhostClouds.Remove(z.Actor.Transform);
					if (z.Actor != null) ImpObjectPools.ReturnZone(z.Actor);
					_zones.RemoveAt(i);
					continue;
				}

				if (z.IsMistCloud && (Object)(object)z.Actor.Transform != (Object)null)
				{
					Vector3 tp = z.Actor.Transform.position;
					z.Center = new Vector2(tp.x, tp.y);
				}

				if (z.DriveDissolveShader)
				{
					float prog = Math.Clamp(z.Elapsed / Math.Max(0.1f, z.Duration), 0f, 1f);
					z.Center += z.MoveDir * (z.MoveSpeed * dt);
					float sc = Mathf.Lerp(z.BaseScale, z.EndScale, prog);
					z.Actor.Transform.position = new Vector3(z.Center.x, z.Center.y, 0f);
					z.Actor.Transform.localScale = new Vector3(sc, sc, 1f);
					if ((Object)(object)z.Actor.InstanceMaterial != (Object)null)
					{
						try
						{
							z.Actor.InstanceMaterial.SetFloat("_MaskFadeAngle", Mathf.Lerp(360f, 25f, prog));
							z.Actor.InstanceMaterial.SetFloat("_Alpha", Mathf.Lerp(1f, 0f, prog * prog));
						}
						catch { }
					}
				}

				z.TickTimer -= dt;
				if (z.TickTimer <= 0f)
				{
					z.TickTimer = z.TickInterval;
					ImpSpatialGrid.QueryCircle(z.Center, z.Radius, _queryBuf);
					for (int h = 0; h < _queryBuf.Count; h++)
					{
						if (ImpWeaponEngine.DealWeaponDamage(z.Weapon, _queryBuf[h], z.TickDamage, z.HitVfx, 0f, z.IsFire))
						{
							if (z.Status != ImpStatusType.None) ImpStatusEngine.Apply(_queryBuf[h], z.Weapon, z.Status, z.StatusDuration, Math.Max(2f, z.TickDamage));
						}
					}
				}
			}
		}

		private static void ReturnProj(LiveProjectile p)
		{
			if (p.Actor != null) ImpObjectPools.ReturnProjectile(p.Actor);
			if (p.SecondaryActor != null) ImpObjectPools.ReturnProjectile(p.SecondaryActor);
			if (p.TetherLine != null) ImpObjectPools.ReturnLine(p.TetherLine);
		}

		private static ImpProjectileActor CreateLayeredActor(Vector2 pos, string key, float worldDiameter, int sortOrder, int blendMode, Color color)
		{
			ImpProjectileActor a = ImpObjectPools.RentProjectile(pos, 0f, 1f, sortOrder, blendMode);
			if (!string.IsNullOrEmpty(key))
			{
				List<Sprite> frames = ModAssets.GetAnimationFrames(key);
				if (frames != null && frames.Count > 1) a.ConfigureAnimation(frames, 18f, loop: true);
				else
				{
					Sprite sp = (frames != null && frames.Count == 1) ? frames[0] : ModAssets.GetCachedSprite(key);
					if ((Object)(object)sp != (Object)null && (Object)(object)a.SpriteRenderer != (Object)null) a.SpriteRenderer.sprite = sp;
				}
			}
			if ((Object)(object)a.SpriteRenderer != (Object)null) a.SpriteRenderer.color = color;
			a.SetWorldDiameter(worldDiameter);
			return a;
		}

		private static void SyncActor(ImpProjectileActor a, Vector2 pos, float worldDiameter)
		{
			if (a == null || (Object)(object)a.Transform == (Object)null) return;
			a.Transform.position = new Vector3(pos.x, pos.y, 0f);
			a.SetWorldDiameter(worldDiameter);
		}

		private static void SpawnOneShotVfx(string spriteOrPrefix, Vector2 pos, float worldDiameter, float fps, int blendMode)
		{
			if (string.IsNullOrEmpty(spriteOrPrefix)) return;
			List<Sprite> frames = ModAssets.GetAnimationFrames(spriteOrPrefix);
			if (frames == null || frames.Count == 0) return;
			ImpProjectileActor fx = ImpObjectPools.RentProjectile(pos, 0f, 1f, 18, blendMode);
			fx.ConfigureAnimation(frames, fps, loop: false, hideOnComplete: true);
			fx.SetWorldDiameter(worldDiameter);
			ImpWeaponEngine.SchedulePoolReturn(fx, Math.Max(0.14f, frames.Count / fps));
		}

		private static Vector2 AngleToDir(float deg)
		{
			float rad = deg * 0.017453292f;
			return new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
		}

		private static Vector2 RotateVec(Vector2 v, float deg)
		{
			float rad = deg * 0.017453292f;
			float c = Mathf.Cos(rad), s = Mathf.Sin(rad);
			return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
		}

		public override void ResetScene()
		{
			_projectiles.Clear();
			_beams.Clear();
			_zones.Clear();
			_auras.Clear();
			_comboCounters.Clear();
			_queryBuf.Clear();
			_cdKeys.Clear();
			_chainVisited.Clear();
			_lastGlobalTickFrame = -1;
		}
	}
}
