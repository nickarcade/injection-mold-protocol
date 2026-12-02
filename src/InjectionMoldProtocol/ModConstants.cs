using Il2CppVampireSurvivors.Data;

namespace InjectionMoldProtocol;

internal static class ModConstants
{
	public const string PackFolderName = "InjectionMoldProtocol";

	public const ContentGroupType PackContentGroup = (ContentGroupType)12;

	public const DlcType PackDlcType = (DlcType)8;

	public const string PackDlcTitle = "Injection Mold Protocol";

	public const string PackDlcLocKey = "lang/injection_mold_protocol";

	public const ulong WorkshopSeedId = 6289334261649395542uL;

	public const WeaponType BaseAuraWeaponId = (WeaponType)805306625;

	public const WeaponType EvolvedAuraWeaponId = (WeaponType)805306626;

	public const WeaponType AuraFlareWeaponId = (WeaponType)805306627;

	public const WeaponType AuraRetaliationWeaponId = (WeaponType)805306628;

	public const float AuraRadiusPx = 119f;

	public const float PulseDurationSec = 0.5f;

	public const float AuraScaleFactor = 0.5f;

	public const float YOriginOffset = 0.16f;

	public const float AlphaDefault = 0.65f;

	public const float BurnSlowDurationSec = 1.5f;

	public const float BurnSlowAmount = 0.5f;

	public const float BurnTickIntervalMs = 500f;

	public const int BurnRepeatCount = 3;

	public const float BleedTickIntervalMs = 500f;

	public const int BleedRepeatCount = 4;

	public const float HealingPowerStep = 0.1f;

	public const float HealingDivisor = 60f;

	public const float MaxHealingPowerBonus = 6f;

	public const float FlareIntervalMs = 5000f;

	public const float FlareRadiusWorld = 1.19f;

	public const float FlarePowerMul = 1f;

	public const float LittleHeartDropChance = 0.05f;

	public const float RetaliationCooldownMs = 500f;

	public const float RetaliationRadiusWorld = 1.5f;

	public const float RetaliationPowerFactor = 0.05f;

	public static CharacterType PrimaryCharacterType { get; set; } = (CharacterType)1073742081;

	public static bool CharactersAllocated { get; set; }

	public static bool IsCustomAuraWeapon(WeaponType t) => ModContentCatalog.IsCustomAuraWeapon(t);

	public static bool IsCustomWeapon(WeaponType t) => ModContentCatalog.IsCustomWeapon(t);
}
