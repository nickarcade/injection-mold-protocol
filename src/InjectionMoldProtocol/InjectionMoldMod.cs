using System;
using System.Reflection;
using HarmonyLib;
using Il2CppVampireSurvivors.Data;
using Il2CppVampireSurvivors.Data.Weapons;
using Il2CppVampireSurvivors.Framework;
using Il2CppVampireSurvivors.Framework.DLC;
using Il2CppVampireSurvivors.Objects;
using Il2CppVampireSurvivors.Objects.Characters;
using Il2CppVampireSurvivors.Objects.Projectiles;
using Il2CppVampireSurvivors.Objects.Weapons;
using Il2CppVampireSurvivors.UI;
using MelonLoader;

using CharacterController = Il2CppVampireSurvivors.Objects.Characters.CharacterController;

namespace InjectionMoldProtocol;

public class InjectionMoldMod : MelonMod
{
	public override void OnInitializeMelon()
	{
		var log = ((MelonBase)this).LoggerInstance;
		string platform = OperatingSystem.IsAndroid() ? "Android (LemonGX)" : (OperatingSystem.IsWindows() ? "PC/Windows (MelonLoader)" : "PC/Unix (MelonLoader)");
		log.Msg($"Initializing {ModConstants.PackDlcTitle} v3.2.0 ({platform} / Unity 6)...");
		ModContentCatalog.EnsureLoaded();
		WeaponEngine.ImpWeaponEngine.Initialize();

		var h = ((MelonBase)this).HarmonyInstance;

		ApplyExplicitPatch(h, log, "GameManager.InitializeGame",
			AccessTools.Method(typeof(GameManager), "InitializeGame"),
			AccessTools.Method(typeof(CharacterAndPassivePatches), nameof(CharacterAndPassivePatches.GameManager_InitializeGame_Prefix)),
			null);

		ApplyExplicitPatch(h, log, "Weapon.LevelUp()",
			AccessTools.Method(typeof(Weapon), "LevelUp", new Type[0]),
			null,
			AccessTools.Method(typeof(WeaponArchetypePatches), nameof(WeaponArchetypePatches.Weapon_LevelUp_Postfix)));

		ApplyExplicitPatch(h, log, "Weapon.InitWeapon(CharacterController, WeaponType)",
			AccessTools.Method(typeof(Weapon), "InitWeapon", new Type[] { typeof(CharacterController), typeof(WeaponType) }),
			null,
			AccessTools.Method(typeof(WeaponArchetypePatches), nameof(WeaponArchetypePatches.Weapon_InitWeapon_Postfix)));

		ApplyExplicitPatch(h, log, "CharacterWeaponsManager.OnUpdate()",
			AccessTools.Method(typeof(CharacterWeaponsManager), "OnUpdate", new Type[0]),
			null,
			AccessTools.Method(typeof(WeaponArchetypePatches), nameof(WeaponArchetypePatches.CharacterWeaponsManager_OnUpdate_Postfix)));

		ApplyExplicitPatch(h, log, "Weapon.PAmount()",
			AccessTools.Method(typeof(Weapon), "PAmount", new Type[0]),
			null,
			AccessTools.Method(typeof(WeaponArchetypePatches), nameof(WeaponArchetypePatches.Weapon_PAmount_Postfix)));

		ApplyExplicitPatch(h, log, "Weapon.SecondaryPPower()",
			AccessTools.Method(typeof(Weapon), "SecondaryPPower", new Type[0]),
			null,
			AccessTools.Method(typeof(WeaponArchetypePatches), nameof(WeaponArchetypePatches.Weapon_SecondaryPPower_Postfix)));

		ApplyExplicitPatch(h, log, "WeaponData.GetLocalizedDescriptionForLevel",
			AccessTools.Method(typeof(WeaponData), "GetLocalizedDescriptionForLevel"),
			null,
			AccessTools.Method(typeof(ModRegistryAndLocalization), nameof(ModRegistryAndLocalization.WeaponData_GetLocalizedDescriptionForLevel_Postfix)));

		ApplyExplicitPatch(h, log, "LevelUpFactory.InitializeWeaponStores",
			AccessTools.Method(typeof(LevelUpFactory), "InitializeWeaponStores"),
			null,
			AccessTools.Method(typeof(WeaponArchetypePatches), nameof(WeaponArchetypePatches.LevelUpFactory_InitializeWeaponStores_Postfix)));

		ApplyExplicitPatch(h, log, "LevelUpFactory.HasEvolutionRequirements",
			AccessTools.Method(typeof(LevelUpFactory), "HasEvolutionRequirements"),
			null,
			AccessTools.Method(typeof(WeaponArchetypePatches), nameof(WeaponArchetypePatches.LevelUpFactory_HasEvolutionRequirements_Postfix)));

		ApplyExplicitPatch(h, log, "Weapon.Fire(bool)",
			AccessTools.Method(typeof(Weapon), "Fire", new Type[] { typeof(bool) }),
			AccessTools.Method(typeof(WeaponArchetypePatches), nameof(WeaponArchetypePatches.Weapon_Fire_Bool_Prefix)),
			AccessTools.Method(typeof(WeaponArchetypePatches), nameof(WeaponArchetypePatches.Weapon_Fire_Bool_Postfix)));

		var projPre = AccessTools.Method(typeof(WeaponArchetypePatches), nameof(WeaponArchetypePatches.Proj_Init_Prefix));
		var projPost = AccessTools.Method(typeof(WeaponArchetypePatches), nameof(WeaponArchetypePatches.Proj_Init_Postfix));
		ApplyExplicitPatch(h, log, "WhipProjectile.InitProjectile", AccessTools.Method(typeof(WhipProjectile), "InitProjectile"), projPre, projPost);
		ApplyExplicitPatch(h, log, "KnifeProjectile.InitProjectile", AccessTools.Method(typeof(KnifeProjectile), "InitProjectile"), projPre, projPost);
		ApplyExplicitPatch(h, log, "MagicMissileProjectile.InitProjectile", AccessTools.Method(typeof(MagicMissileProjectile), "InitProjectile"), projPre, projPost);
		ApplyExplicitPatch(h, log, "FireballProjectile.InitProjectile", AccessTools.Method(typeof(FireballProjectile), "InitProjectile"), projPre, projPost);
		ApplyExplicitPatch(h, log, "AxeProjectile.InitProjectile", AccessTools.Method(typeof(AxeProjectile), "InitProjectile"), projPre, projPost);
		ApplyExplicitPatch(h, log, "CrossProjectile.InitProjectile", AccessTools.Method(typeof(CrossProjectile), "InitProjectile"), projPre, projPost);
		ApplyExplicitPatch(h, log, "HolyBookProjectile.InitProjectile", AccessTools.Method(typeof(HolyBookProjectile), "InitProjectile"), projPre, projPost);
		ApplyExplicitPatch(h, log, "HolyWaterProjectile.InitProjectile", AccessTools.Method(typeof(HolyWaterProjectile), "InitProjectile"), projPre, projPost);
		ApplyExplicitPatch(h, log, "LightningProjectile.InitProjectile", AccessTools.Method(typeof(LightningProjectile), "InitProjectile"), projPre, projPost);

		// Avoid hooking Shake / ProCamera2DShake during OnInitializeMelon to maintain ARM64 libcoreclr compatibility.
		ApplyExplicitPatch(h, log, "SoundManager.GetSoundGroupFromType",
			AccessTools.Method(typeof(SoundManager), "GetSoundGroupFromType"),
			AccessTools.Method(typeof(SoundPatches), nameof(SoundPatches.SoundManager_GetSoundGroupFromType_Prefix)),
			null);

		ApplyExplicitPatch(h, log, "DlcSystem.Init",
			AccessTools.Method(typeof(DlcSystem), "Init"),
			null,
			AccessTools.Method(typeof(PackDlcPatches), nameof(PackDlcPatches.DlcSystem_Init_Postfix)));

		ApplyExplicitPatch(h, log, "DlcSystem.GetMissingDlc",
			AccessTools.Method(typeof(DlcSystem), "GetMissingDlc"),
			null,
			AccessTools.Method(typeof(PackDlcPatches), nameof(PackDlcPatches.DlcSystem_GetMissingDlc_Postfix)));

		ApplyExplicitPatch(h, log, "DlcSystem.GetDlcTypesToLoad",
			AccessTools.Method(typeof(DlcSystem), "GetDlcTypesToLoad"),
			null,
			AccessTools.Method(typeof(PackDlcPatches), nameof(PackDlcPatches.DlcSystem_GetDlcTypesToLoad_Postfix)));

		ApplyExplicitPatch(h, log, "ContentGroupMethods.IsLoaded",
			AccessTools.Method(typeof(ContentGroupMethods), "IsLoaded"),
			AccessTools.Method(typeof(PackDlcPatches), nameof(PackDlcPatches.ContentGroupMethods_IsLoaded_Prefix)),
			null);

		ApplyExplicitPatch(h, log, "ContentGroupMethods.IsDlcLoadedForContentGroup",
			AccessTools.Method(typeof(ContentGroupMethods), "IsDlcLoadedForContentGroup"),
			AccessTools.Method(typeof(PackDlcPatches), nameof(PackDlcPatches.ContentGroupMethods_IsDlcLoadedForContentGroup_Prefix)),
			null);

		ApplyExplicitPatch(h, log, "ContentGroupMethods.GetLocalizedName",
			AccessTools.Method(typeof(ContentGroupMethods), "GetLocalizedName"),
			AccessTools.Method(typeof(PackDlcPatches), nameof(PackDlcPatches.ContentGroupMethods_GetLocalizedName_Prefix)),
			null);

		ApplyExplicitPatch(h, log, "ContentGroupMethods.GetLocKeyForDlcContentGroup",
			AccessTools.Method(typeof(ContentGroupMethods), "GetLocKeyForDlcContentGroup"),
			AccessTools.Method(typeof(PackDlcPatches), nameof(PackDlcPatches.ContentGroupMethods_GetLocKeyForDlcContentGroup_Prefix)),
			null);

		ApplyExplicitPatch(h, log, "MegaSealPanel.Start",
			AccessTools.Method(typeof(MegaSealPanel), "Start"),
			null,
			AccessTools.Method(typeof(PackDlcPatches), nameof(PackDlcPatches.MegaSealPanel_Start_Postfix)));

		ApplyExplicitPatch(h, log, "DLCSealItem.RefreshText",
			AccessTools.Method(typeof(DLCSealItem), "RefreshText"),
			null,
			AccessTools.Method(typeof(PackDlcPatches), nameof(PackDlcPatches.DLCSealItem_RefreshText_Postfix)));

		log.Msg($"All {ModConstants.PackDlcTitle} v3.2.0 explicit Harmony patches applied cleanly.");
	}

	public override void OnUpdate()
	{
		WeaponEngine.Handlers.ImpWeaponSelectorUI.TickUnscaled();
	}

	private static void ApplyExplicitPatch(HarmonyLib.Harmony h, MelonLogger.Instance log, string label, MethodInfo target, MethodInfo pre, MethodInfo post)
	{
		if (target == null)
		{
			log.Warning($"[IMP] Target missing for {label}");
			return;
		}
		try
		{
			log.Msg($"[IMP] Patching {label}...");
			h.Patch(target,
				pre != null ? new HarmonyMethod(pre) : null,
				post != null ? new HarmonyMethod(post) : null);
		}
		catch (Exception ex)
		{
			log.Error($"[IMP] Failed patch {label}: {ex}");
		}
	}
}
