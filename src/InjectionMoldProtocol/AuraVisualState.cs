using System.Collections.Generic;
using Il2CppVampireSurvivors.Objects.Weapons;
using UnityEngine;

namespace InjectionMoldProtocol;

internal sealed class AuraVisualState
{
	public Weapon Weapon;
	public WeaponDef Def;
	public bool IsEvolved;
	public GameObject Root;
	public SpriteRenderer BackDisc;
	public SpriteRenderer GroundCircle;
	public SpriteRenderer GroundCracks;
	public SpriteRenderer BaseAura;
	public SpriteRenderer PulseAura;
	public SpriteRenderer CircleAura;
	public SpriteRenderer TopAnimLayer;
	public SpriteRenderer LightrayLayer;
	public SpriteRenderer PlayerShieldLayer;
	public readonly List<SpriteRenderer> OrbitingWards = new List<SpriteRenderer>();
	public readonly List<LineRenderer> TentacleLines = new List<LineRenderer>();
	public List<Sprite> BaseAnimFrames;
	public List<Sprite> TopAnimFrames;
	public List<Sprite> ShieldAnimFrames;
	public float AnimTimer;
	public float PulseTimer;
	public float FlareTimerMs;
	public float CircleAngle;
	public float WardOrbitAngle;
	public int ShieldCharges = 1;
	public float ShieldRechargeTimer;
	public float LastEmberTime;
}
