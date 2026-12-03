using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace InjectionMoldProtocol;

internal sealed class RosterConfig
{
	public List<CharacterDef> Characters { get; set; } = new List<CharacterDef>();
}

internal sealed class CharacterDef
{
	public string SourceId { get; set; } = string.Empty;
	public string Key { get; set; } = string.Empty;
	public ulong WorkshopItemId { get; set; }
	public int FallbackCharId { get; set; }
	public int StartingWeaponId { get; set; }
	public string StartingWeaponKey { get; set; } = string.Empty;
	public string Prefix { get; set; } = string.Empty;
	public string CharName { get; set; } = string.Empty;
	public string Surname { get; set; } = string.Empty;
	public string Description { get; set; } = string.Empty;
	public string TextureName { get; set; } = string.Empty;
	public string SpriteName { get; set; } = string.Empty;
	public string AnimPrefix { get; set; } = string.Empty;
	public int WalkingFrames { get; set; } = 4;
	public int WalkFrameRate { get; set; } = 8;
	public string CharSelTexture { get; set; } = string.Empty;
	public string CharSelFrame { get; set; } = string.Empty;
	public float MaxHp { get; set; } = 100f;
	public float Armor { get; set; }
	public float Regen { get; set; }
	public float MoveSpeed { get; set; } = 1f;
	public float Power { get; set; } = 1f;
	public float Cooldown { get; set; } = 1f;
	public float Area { get; set; } = 1f;
	public float Speed { get; set; } = 1f;
	public float Duration { get; set; } = 1f;
	public int Amount { get; set; }
	public float Luck { get; set; } = 1f;
	public float Growth { get; set; } = 1f;
	public float Greed { get; set; } = 1f;
	public float Curse { get; set; } = 1f;
	public float Magnet { get; set; }
	public int Revivals { get; set; }
	public float Price { get; set; }
	public string PassiveKind { get; set; } = string.Empty;
	public float PassiveParam1 { get; set; }
	public float PassiveParam2 { get; set; }
	public float PassiveParam3 { get; set; }
	public string PassiveStringParam { get; set; } = string.Empty;
	public float Scale { get; set; } = 1.0f;
	public List<int> WalkFrameOrder { get; set; } = new List<int>();
	public bool AlwaysLoopWalk { get; set; }
	public List<string> WalkFiles { get; set; } = new List<string>();
	public JArray LevelUpCurve { get; set; }

	// Customello package directory relative to ModPack root
	public string PackageDir { get; set; } = string.Empty;
	public string CharSelRelPath { get; set; } = string.Empty;
	public string SpritesRelDir { get; set; } = string.Empty;

	// Clean-room Squad System keywords (extracted locally from donor character JSON)
	public List<string> Keywords { get; set; } = new List<string>();
	public List<string> FactionKeywords { get; set; } = new List<string>();
	public bool AlwaysHidden { get; set; }
}

internal sealed class WeaponsConfig
{
	public List<WeaponDef> Weapons { get; set; } = new List<WeaponDef>();
}

internal sealed class WeaponDef
{
	public string SourceId { get; set; } = string.Empty;
	public string Key { get; set; } = string.Empty;
	public int WeaponId { get; set; }
	public string Name { get; set; } = string.Empty;
	public string Description { get; set; } = string.Empty;
	public string Tips { get; set; } = string.Empty;
	public string Texture { get; set; } = "IMP_Items";
	public string FrameName { get; set; } = string.Empty;
	public string Archetype { get; set; } = "Projectile";
	public int TemplateWeaponId { get; set; } = 1;
	public bool IsEvolution { get; set; }
	public bool IsPassiveCatalyst { get; set; }
	public int EvoIntoId { get; set; }
	public int EvolvesFromId { get; set; }
	public int EvolvesFromLevelReq { get; set; } = 8;
	public int SynergyPassiveId { get; set; }
	public int HitVfxType { get; set; } = 1;
	public int SfxType { get; set; } = 1;
	public int BurnMinLevel { get; set; } = 99;
	public float BurnChanceLv6 { get; set; }
	public float BurnChanceLv8 { get; set; }
	public float BleedChance { get; set; }
	public float ExplosionChance { get; set; }
	public float ExplosionRadius { get; set; }
	public float CloseBonusMul { get; set; } = 1f;
	public float BossBonusMul { get; set; } = 1f;
	public string ProjectileSprite { get; set; } = string.Empty;
	public string ExplosionSprite { get; set; } = string.Empty;
	public string AudioClip { get; set; } = string.Empty;
	public string ExplosionAudioClip { get; set; } = string.Empty;
	public string AuraBaseSprite { get; set; } = string.Empty;
	public string AuraPulseSprite { get; set; } = string.Empty;
	public string AuraCircleSprite { get; set; } = string.Empty;

	// Extended data-driven archetype parameters (Batch 2+)
	public float ConeSpreadDeg { get; set; }
	public int ConePellets { get; set; }
	public float GroundZoneDurationMs { get; set; }
	public float GroundZoneRadius { get; set; }
	public int ChainTargets { get; set; }
	public float ChainRange { get; set; }
	public float OrbitRadius { get; set; }
	public bool BoomerangReturn { get; set; }
	public string StatusEffectKind { get; set; } = string.Empty;
	public float StatusChance { get; set; }
	public float StatusDurationSec { get; set; }
	public int MaxPAmount { get; set; }
	public List<int> SelectorChoices { get; set; } = new List<int>();
	public List<int> SpawnFollowerLevels { get; set; } = new List<int>();
	public string SpawnFollowerCharKey { get; set; } = string.Empty;

	// Clean-room Squad System keywords & optional explicit follower override
	public List<string> Keywords { get; set; } = new List<string>();
	public List<string> FactionKeywords { get; set; } = new List<string>();
	public string SquadFollowerCharKey { get; set; } = string.Empty;

	// Optional data-driven VFX, zone, shader-rig, and aura overrides (populated by local extractor)
	public string ZoneVariant { get; set; } = string.Empty;
	public string SpecialBehavior { get; set; } = string.Empty;
	public string Behavior { get; set; } = string.Empty;
	public Dictionary<string, string> Vfx { get; set; } = new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase);
	public Dictionary<string, string> Materials { get; set; } = new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase);

	public string GetVfx(string slot, string fallback = null)
	{
		if (Vfx != null && !string.IsNullOrEmpty(slot) && Vfx.TryGetValue(slot, out string val) && !string.IsNullOrEmpty(val))
		{
			return val;
		}
		return fallback;
	}

	public string GetMat(string slot, string fallback = null)
	{
		if (Materials != null && !string.IsNullOrEmpty(slot) && Materials.TryGetValue(slot, out string val) && !string.IsNullOrEmpty(val))
		{
			return val;
		}
		return fallback;
	}
	public List<string> VfxFrames { get; set; } = new List<string>();
	public List<WeaponLevelDef> Levels { get; set; } = new List<WeaponLevelDef>();
}

internal sealed class WeaponLevelDef
{
	public int Level { get; set; } = 1;
	public float Power { get; set; }
	public float SecondaryPower { get; set; }
	public float Interval { get; set; }
	public float Duration { get; set; } = -1f;
	public float RepeatInterval { get; set; }
	public float Area { get; set; }
	public float Speed { get; set; }
	public int Amount { get; set; }
	public float Knockback { get; set; } = -1f;
	public float Chance { get; set; }
	public int Rarity { get; set; }
	public int PoolLimit { get; set; } = 50;
	public float Price { get; set; } = 800f;
	public float CustomDesc { get; set; }
	public string Description { get; set; } = string.Empty;
}

internal sealed class StatusEffectsConfig
{
	public List<StatusEffectDef> StatusEffects { get; set; } = new List<StatusEffectDef>();
}

internal sealed class StatusEffectDef
{
	public string Kind { get; set; } = string.Empty;
	public string IconSprite { get; set; } = string.Empty;
	public string VfxSprite { get; set; } = string.Empty;
	public string Material { get; set; } = string.Empty;
	public string AudioClip { get; set; } = string.Empty;
}
