using System;
using System.Collections.Generic;
using MelonLoader;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace InjectionMoldProtocol.WeaponEngine;

/// <summary>
/// Generic status effect kinds supported by ImpStatusEngine.
/// </summary>
internal enum ImpStatusType
{
	None = 0,
	Blessed = 1,
	Bleeding = 6,
	Poisoned = 7,
	Burning = 8,
	Oiled = 9,
	Vulnerable = 10,
	PanicScatter = 11,
	Hastened = 12,
	Slowed = 13,
	Disarmed = 14,
	Stunned = 16,
	Stasis = 17,
	Berserk = 101,
	Frenzied = 102,
	Warded = 103,
}

/// <summary>
/// Data-driven weapon behavior categories resolved from WeaponDef.Behavior / WeaponDef.Archetype.
/// </summary>
internal enum ImpBehaviorKind
{
	None = 0,
	ExplosiveBolt = 1,
	RangedLaser = 2,
	ShotgunCone = 3,
	FlameStream = 4,
	ContinuousBeam = 5,
	ChainLightning = 6,
	MeleeSweep = 7,
	DirectionalThrust = 8,
	DualClamp = 9,
	SpinningAxe = 10,
	MortarZone = 11,
	OrbitalStrike = 12,
	SlidingShaderZone = 13,
	LayeredAura = 14,
	ShieldAura = 15,
	BouncingOrbital = 16,
	Boomerang = 17,
	TetherHarpoon = 18,
	AutonomousFamiliar = 19,
	WeaponSelector = 20,
}

internal sealed class ImpVfxFamilyDef
{
	[JsonProperty("prefix")] public string Prefix { get; set; } = string.Empty;
	[JsonProperty("frameCount")] public int FrameCount { get; set; } = 1;
	[JsonProperty("fps")] public float Fps { get; set; } = 18f;
	[JsonProperty("blendMode")] public int BlendMode { get; set; }
}

internal sealed class ImpHitVfxDef
{
	[JsonProperty("id")] public int Id { get; set; }
	[JsonProperty("name")] public string Name { get; set; } = string.Empty;
	[JsonProperty("spritePrefix")] public string SpritePrefix { get; set; } = string.Empty;
	[JsonProperty("impactPrefix")] public string ImpactPrefix { get; set; } = string.Empty;
	[JsonProperty("blendMode")] public int BlendMode { get; set; } = 1;
	[JsonProperty("tintHex")] public string TintHex { get; set; } = "#FFFFFF";
	[JsonProperty("scale")] public float Scale { get; set; } = 0.75f;
}

internal sealed class ImpWeaponParams
{
	[JsonProperty("weaponId")] public int WeaponId { get; set; }
	[JsonProperty("sourceId")] public string SourceId { get; set; } = string.Empty;
	[JsonProperty("name")] public string Name { get; set; } = string.Empty;
	[JsonProperty("archetype")] public string Archetype { get; set; } = string.Empty;
	[JsonProperty("behavior")] public string Behavior { get; set; } = string.Empty;
	[JsonProperty("hitVfx")] public int HitVfx { get; set; } = 1;
	[JsonProperty("statusEffectKind")] public string StatusEffectKind { get; set; } = string.Empty;
	[JsonProperty("statusChance")] public float? StatusChance { get; set; }
	[JsonProperty("projectileSprite")] public string ProjectileSprite { get; set; } = string.Empty;
	[JsonProperty("explosionSprite")] public string ExplosionSprite { get; set; } = string.Empty;
	[JsonProperty("shadowSprite")] public string ShadowSprite { get; set; } = string.Empty;
	[JsonProperty("audioClip")] public string AudioClip { get; set; } = string.Empty;
	[JsonProperty("explosionAudioClip")] public string ExplosionAudioClip { get; set; } = string.Empty;
	[JsonProperty("keywords")] public List<string> Keywords { get; set; } = new List<string>();
	[JsonProperty("factionKeywords")] public List<string> FactionKeywords { get; set; } = new List<string>();
	[JsonProperty("serializedFields")] public Dictionary<string, JToken> SerializedFields { get; set; } = new Dictionary<string, JToken>(StringComparer.OrdinalIgnoreCase);
	[JsonProperty("vfxFamilies")] public Dictionary<string, ImpVfxFamilyDef> VfxFamilies { get; set; } = new Dictionary<string, ImpVfxFamilyDef>(StringComparer.OrdinalIgnoreCase);

	public float GetFloat(string key, float fallback = 0f)
	{
		if (SerializedFields != null && SerializedFields.TryGetValue(key, out JToken tok) && tok != null)
		{
			if (tok.Type == JTokenType.Float || tok.Type == JTokenType.Integer)
			{
				return tok.Value<float>();
			}
			if (float.TryParse(tok.ToString(), out float parsed))
			{
				return parsed;
			}
		}
		return fallback;
	}

	public int GetInt(string key, int fallback = 0)
	{
		if (SerializedFields != null && SerializedFields.TryGetValue(key, out JToken tok) && tok != null)
		{
			if (tok.Type == JTokenType.Integer) return tok.Value<int>();
			if (tok.Type == JTokenType.Float) return (int)Math.Round(tok.Value<double>());
			if (int.TryParse(tok.ToString(), out int parsed)) return parsed;
		}
		return fallback;
	}

	public bool GetBool(string key, bool fallback = false)
	{
		if (SerializedFields != null && SerializedFields.TryGetValue(key, out JToken tok) && tok != null)
		{
			if (tok.Type == JTokenType.Boolean) return tok.Value<bool>();
			if (tok.Type == JTokenType.Integer) return tok.Value<int>() != 0;
			if (bool.TryParse(tok.ToString(), out bool parsed)) return parsed;
		}
		return fallback;
	}

	public Vector2 GetVector2(string key, Vector2 fallback)
	{
		if (SerializedFields != null && SerializedFields.TryGetValue(key, out JToken tok) && tok is JArray arr && arr.Count >= 2)
		{
			try { return new Vector2(arr[0].Value<float>(), arr[1].Value<float>()); } catch { }
		}
		return fallback;
	}
}

internal sealed class ImpWeaponParamsFile
{
	[JsonProperty("weapons")] public Dictionary<string, ImpWeaponParams> Weapons { get; set; } = new Dictionary<string, ImpWeaponParams>();
	[JsonProperty("hitVfx")] public Dictionary<string, ImpHitVfxDef> HitVfx { get; set; } = new Dictionary<string, ImpHitVfxDef>();
}

internal static class ImpParamCatalog
{
	private static bool _loaded;
	private static readonly Dictionary<int, ImpWeaponParams> _byWeaponId = new Dictionary<int, ImpWeaponParams>(96);
	private static readonly Dictionary<int, ImpHitVfxDef> _hitVfx = new Dictionary<int, ImpHitVfxDef>(24);

	public static int WeaponCount => _byWeaponId.Count;
	public static int HitVfxCount => _hitVfx.Count;
	public static IEnumerable<ImpWeaponParams> AllWeapons => _byWeaponId.Values;

	public static void EnsureLoaded()
	{
		if (_loaded) return;
		_loaded = true;
		_byWeaponId.Clear();
		_hitVfx.Clear();

		try
		{
			string json = ModAssets.ReadPackText("imp_weapon_params.json");
			if (!string.IsNullOrEmpty(json))
			{
				var settings = new JsonSerializerSettings { NullValueHandling = NullValueHandling.Ignore };
				ImpWeaponParamsFile file = JsonConvert.DeserializeObject<ImpWeaponParamsFile>(json, settings);
				if (file?.Weapons != null)
				{
					foreach (ImpWeaponParams wp in file.Weapons.Values)
					{
						if (wp != null && wp.WeaponId != 0) _byWeaponId[wp.WeaponId] = wp;
					}
				}
				if (file?.HitVfx != null)
				{
					foreach (var kv in file.HitVfx)
					{
						if (kv.Value != null) _hitVfx[kv.Value.Id] = kv.Value;
					}
				}
				MelonLogger.Msg($"[IMP-Engine] Loaded imp_weapon_params.json: {_byWeaponId.Count} weapons, {_hitVfx.Count} hitVfx.");
			}
		}
		catch (Exception ex)
		{
			MelonLogger.Warning($"[IMP-Engine] Failed reading imp_weapon_params.json: {ex.Message}");
		}

		// Synthesize fallback entries from ModContentCatalog.Weapons for packs that only ship weapons.json
		ModContentCatalog.EnsureLoaded();
		foreach (WeaponDef def in ModContentCatalog.Weapons)
		{
			if (def == null || def.WeaponId == 0 || _byWeaponId.ContainsKey(def.WeaponId)) continue;
			_byWeaponId[def.WeaponId] = new ImpWeaponParams
			{
				WeaponId = def.WeaponId,
				SourceId = def.SourceId,
				Name = def.Name,
				Archetype = def.Archetype,
				Behavior = !string.IsNullOrEmpty(def.Behavior) ? def.Behavior : def.SpecialBehavior,
				HitVfx = def.HitVfxType,
				StatusEffectKind = def.StatusEffectKind,
				StatusChance = def.StatusChance > 0f ? def.StatusChance : null,
				ProjectileSprite = def.ProjectileSprite,
				ExplosionSprite = def.ExplosionSprite,
				AudioClip = def.AudioClip,
				ExplosionAudioClip = def.ExplosionAudioClip,
				Keywords = def.Keywords != null ? new List<string>(def.Keywords) : new List<string>(),
				FactionKeywords = def.FactionKeywords != null ? new List<string>(def.FactionKeywords) : new List<string>(),
			};
		}
	}

	public static bool TryGet(int weaponId, out ImpWeaponParams p)
	{
		EnsureLoaded();
		return _byWeaponId.TryGetValue(weaponId, out p);
	}

	public static bool TryGetHitVfx(int id, out ImpHitVfxDef def)
	{
		EnsureLoaded();
		return _hitVfx.TryGetValue(id, out def);
	}

	public static ImpStatusType ParseStatus(string kind)
	{
		if (string.IsNullOrEmpty(kind)) return ImpStatusType.None;
		return kind.Trim().ToLowerInvariant() switch
		{
			"blessed" => ImpStatusType.Blessed,
			"bleeding" or "bleed" => ImpStatusType.Bleeding,
			"poisoned" or "poison" => ImpStatusType.Poisoned,
			"burning" or "burn" or "fire" => ImpStatusType.Burning,
			"oiled" or "oil" => ImpStatusType.Oiled,
			"vulnerable" => ImpStatusType.Vulnerable,
			"panic" or "panic_scatter" or "fear" or "battle_shocked" or "battleshocked" => ImpStatusType.PanicScatter,
			"hastened" or "haste" => ImpStatusType.Hastened,
			"slowed" or "slow" => ImpStatusType.Slowed,
			"disarmed" or "disarm" => ImpStatusType.Disarmed,
			"stunned" or "stun" => ImpStatusType.Stunned,
			"stasis" or "freeze" or "frozen" => ImpStatusType.Stasis,
			"berserk" => ImpStatusType.Berserk,
			"frenzied" => ImpStatusType.Frenzied,
			"warded" => ImpStatusType.Warded,
			_ => ImpStatusType.None,
		};
	}

	public static ImpBehaviorKind ResolveBehavior(WeaponDef def, ImpWeaponParams p)
	{
		string raw = !string.IsNullOrEmpty(def?.Behavior) ? def.Behavior
			: (!string.IsNullOrEmpty(p?.Behavior) ? p.Behavior
			: (!string.IsNullOrEmpty(def?.SpecialBehavior) ? def.SpecialBehavior : string.Empty));

		if (!string.IsNullOrEmpty(raw))
		{
			switch (raw.Trim().ToLowerInvariant())
			{
				case "explosive_bolt": case "explosivebolt": case "bounce_dice": return ImpBehaviorKind.ExplosiveBolt;
				case "ranged_laser": case "rangedlaser": case "ricochet": return ImpBehaviorKind.RangedLaser;
				case "shotgun_cone": case "shotguncone": case "spreadshot": return ImpBehaviorKind.ShotgunCone;
				case "flame_stream": case "flamestream": case "dual_nozzle": return ImpBehaviorKind.FlameStream;
				case "continuous_beam": case "continuousbeam": case "thermalbeam": case "meltabeam": return ImpBehaviorKind.ContinuousBeam;
				case "chain_lightning": case "chainlightning": return ImpBehaviorKind.ChainLightning;
				case "melee_sweep": case "meleesweep": case "meleeslash": case "combo_cleave": return ImpBehaviorKind.MeleeSweep;
				case "directional_thrust": case "directionalthrust": return ImpBehaviorKind.DirectionalThrust;
				case "dual_clamp": case "dualclamp": return ImpBehaviorKind.DualClamp;
				case "spinning_axe": case "spinningaxe": return ImpBehaviorKind.SpinningAxe;
				case "mortar_zone": case "mortarzone": case "groundzone": return ImpBehaviorKind.MortarZone;
				case "orbital_strike": case "orbitalstrike": case "dropstrike": return ImpBehaviorKind.OrbitalStrike;
				case "sliding_shader_zone": case "slidingshaderzone": return ImpBehaviorKind.SlidingShaderZone;
				case "layered_aura": case "layeredaura": case "aurafield": return ImpBehaviorKind.LayeredAura;
				case "shield_aura": case "shieldaura": return ImpBehaviorKind.ShieldAura;
				case "bouncing_orbital": case "bouncingorbital": case "orbitweapon": return ImpBehaviorKind.BouncingOrbital;
				case "boomerang": return ImpBehaviorKind.Boomerang;
				case "tether_harpoon": case "tetherharpoon": case "grapnel": return ImpBehaviorKind.TetherHarpoon;
				case "autonomous_familiar": case "autonomousfamiliar": case "familiar": return ImpBehaviorKind.AutonomousFamiliar;
				case "weapon_selector": case "weaponselector": return ImpBehaviorKind.WeaponSelector;
			}
		}

		string arch = !string.IsNullOrEmpty(def?.Archetype) ? def.Archetype : (p?.Archetype ?? string.Empty);
		return arch.Trim().ToLowerInvariant() switch
		{
			"explosivebolt" => ImpBehaviorKind.ExplosiveBolt,
			"rangedlaser" or "laserbeam" or "projectile" => ImpBehaviorKind.RangedLaser,
			"shotguncone" or "spreadshot" => ImpBehaviorKind.ShotgunCone,
			"flamestream" => ImpBehaviorKind.FlameStream,
			"thermalbeam" or "meltabeam" => ImpBehaviorKind.ContinuousBeam,
			"chainlightning" => ImpBehaviorKind.ChainLightning,
			"meleesweep" or "meleeslash" => ImpBehaviorKind.MeleeSweep,
			"mortarzone" or "groundzone" => ImpBehaviorKind.MortarZone,
			"dropstrike" or "orbitalstrike" => ImpBehaviorKind.OrbitalStrike,
			"aura" or "aurafield" or "areapulse" => ImpBehaviorKind.LayeredAura,
			"orbitalblade" or "orbitweapon" => ImpBehaviorKind.BouncingOrbital,
			"boomerang" => ImpBehaviorKind.Boomerang,
			"weaponselector" => ImpBehaviorKind.WeaponSelector,
			_ => ImpBehaviorKind.None,
		};
	}
}
