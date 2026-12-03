using System;
using HarmonyLib;
using Il2CppSystem.Collections.Generic;
using Il2CppVampireSurvivors.Data;
using Il2CppVampireSurvivors.Data.Weapons;
using Il2CppVampireSurvivors.Framework.DLC;
using Il2CppVampireSurvivors.Objects;
using Il2CppVampireSurvivors.UI;
using MelonLoader;
using UnityEngine;

using Object = UnityEngine.Object;

namespace InjectionMoldProtocol;

[HarmonyPatch]
internal static class DataAndUnlockPatches
{
	private static int SyncPackGroupAndVisibility(CharacterSelectionPage page, bool applySort)
	{
		if ((Object)(object)page == (Object)null || page._characterItemUIs == null)
		{
			return 0;
		}
		CharacterSelectFilterPanel panel = page._characterSelectFilterPanel
			?? page._landscapeCharacterSelectFilterPanel
			?? page._portraitCharacterSelectFilterPanel;
		bool groupHidden = (Object)(object)panel != (Object)null
			&& panel._hiddenContentGroups != null
			&& panel._hiddenContentGroups.Contains(ModConstants.PackContentGroup);

		int activeCount = 0;
		foreach (CharacterDef c in ModContentCatalog.Characters)
		{
			try
			{
				CharacterType ct = (CharacterType)c.FallbackCharId;
				if (!page._characterItemUIs.ContainsKey(ct))
				{
					continue;
				}
				CharacterItemUI ui = page._characterItemUIs[ct];
				if ((Object)(object)ui == (Object)null)
				{
					continue;
				}
				ui.ContentGroupType = ModConstants.PackContentGroup;
				ui.SetActive(!groupHidden);
				try
				{
					ui.UpdateVisualState();
				}
				catch
				{
				}
				if (((Component)ui).gameObject.activeSelf)
				{
					activeCount++;
				}
			}
			catch (Exception ex)
			{
				MelonLogger.Warning($"[IMP] SyncPackGroup({c.Key}) warning: {ex.Message}");
			}
		}
		if (applySort && activeCount > 0)
		{
			try
			{
				if ((Object)(object)page._sortingController != (Object)null)
				{
					page._sortingController.ApplySortToTransforms();
				}
			}
			catch
			{
			}
		}
		return activeCount;
	}

	[HarmonyPatch(typeof(DataManager), "Initialize")]
	[HarmonyPostfix]
	private static void DataManager_Initialize_Postfix(DataManager __instance)
	{
		ModRegistryAndLocalization.EnsureRegistered(__instance);
	}

	[HarmonyPatch(typeof(DataManager), "ReloadAllData")]
	[HarmonyPostfix]
	private static void DataManager_ReloadAllData_Postfix(DataManager __instance)
	{
		ModRegistryAndLocalization.EnsureRegistered(__instance);
	}

	[HarmonyPatch(typeof(DataManager), "GetConvertedWeapons")]
	[HarmonyPostfix]
	private static void DataManager_GetConvertedWeapons_Postfix(DataManager __instance, ref Dictionary<WeaponType, List<WeaponData>> __result)
	{
		ModRegistryAndLocalization.RegisterWeaponsData(__instance);
	}

	[HarmonyPatch(typeof(PlayerOptions), "IsUnlocked", new Type[] { typeof(CharacterType) })]
	[HarmonyPostfix]
	private static void PlayerOptions_IsUnlocked_Postfix(CharacterType characterType, ref bool __result)
	{
		if (ModContentCatalog.IsCustomCharacter(characterType))
		{
			__result = true;
		}
	}

	[HarmonyPatch(typeof(PlayerOptions), "IsBought", new Type[]
	{
		typeof(CharacterType),
		typeof(bool)
	})]
	[HarmonyPostfix]
	private static void PlayerOptions_IsBought_Postfix(CharacterType characterType, ref bool __result)
	{
		if (ModContentCatalog.IsCustomCharacter(characterType))
		{
			__result = true;
		}
	}

	[HarmonyPatch(typeof(CharacterSelectFilterPanel), "PopulateFilters")]
	[HarmonyPrefix]
	private static void CharacterSelectFilterPanel_PopulateFilters_Prefix(Dictionary<CharacterType, CharacterItemUI> characterItemUIs)
	{
		ModRegistryAndLocalization.EnsurePackDlcRegistered();
		if (characterItemUIs == null)
		{
			return;
		}
		foreach (CharacterDef c in ModContentCatalog.Characters)
		{
			try
			{
				CharacterType ct = (CharacterType)c.FallbackCharId;
				if (characterItemUIs.ContainsKey(ct))
				{
					CharacterItemUI ui = characterItemUIs[ct];
					if ((Object)(object)ui != (Object)null)
					{
						ui.ContentGroupType = ModConstants.PackContentGroup;
					}
				}
			}
			catch
			{
			}
		}
	}

	[HarmonyPatch(typeof(CharacterSelectionPage), "Populate")]
	[HarmonyPrefix]
	private static void CharacterSelectionPage_Populate_Prefix(CharacterSelectionPage __instance)
	{
		if (!((Object)(object)__instance == (Object)null))
		{
			ModRegistryAndLocalization.EnsureRegistered(__instance._dataManager);
			ModRegistryAndLocalization.UnlockInPlayerOptions(__instance._playerOptions);
		}
	}

	[HarmonyPatch(typeof(CharacterSelectionPage), "Populate")]
	[HarmonyPostfix]
	private static void CharacterSelectionPage_Populate_Postfix(CharacterSelectionPage __instance)
	{
		if ((Object)(object)__instance == (Object)null)
		{
			return;
		}
		try
		{
			int active = SyncPackGroupAndVisibility(__instance, applySort: true);
			MelonLogger.Msg($"[IMP] CharSelect.Populate: customActive={active}/{ModContentCatalog.Characters.Count} (group={ModConstants.PackDlcTitle})");
		}
		catch (Exception ex)
		{
			MelonLogger.Warning("[IMP] CharSelect.Populate diag error: " + ex.Message);
		}
	}

	[HarmonyPatch(typeof(CharacterSelectionPage), "OnCharacterFiltersUpdated")]
	[HarmonyPostfix]
	private static void CharacterSelectionPage_OnCharacterFiltersUpdated_Postfix(CharacterSelectionPage __instance)
	{
		if ((Object)(object)__instance == (Object)null)
		{
			return;
		}
		try
		{
			SyncPackGroupAndVisibility(__instance, applySort: true);
		}
		catch (Exception ex)
		{
			MelonLogger.Warning("[IMP] OnCharacterFiltersUpdated post error: " + ex.Message);
		}
	}

	[HarmonyPatch(typeof(CollectionsPage), "Populate")]
	[HarmonyPrefix]
	private static void CollectionsPage_Populate_Prefix(CollectionsPage __instance)
	{
		if (!((Object)(object)__instance == (Object)null))
		{
			ModRegistryAndLocalization.EnsureRegistered(__instance._data);
			ModRegistryAndLocalization.EnsurePackDlcRegistered();
			ModRegistryAndLocalization.UnlockInPlayerOptions(__instance._playerOptions);
		}
	}
}

[HarmonyPatch]
internal static class PackDlcPatches
{
	private static void EnsurePackDlcEntry(List<DlcType> list)
	{
		if (list != null && !list.Contains(ModConstants.PackDlcType))
		{
			list.Add(ModConstants.PackDlcType);
		}
	}

	[HarmonyPatch(typeof(DlcSystem), "get_OwnedDlc")]
	[HarmonyPostfix]
	private static void DlcSystem_get_OwnedDlc_Postfix(ref List<DlcType> __result)
	{
		EnsurePackDlcEntry(__result);
	}

	[HarmonyPatch(typeof(DlcSystem), "get_IncludedDlc")]
	[HarmonyPostfix]
	private static void DlcSystem_get_IncludedDlc_Postfix(ref List<DlcType> __result)
	{
		EnsurePackDlcEntry(__result);
	}

	internal static void DlcSystem_Init_Postfix()
	{
		ModRegistryAndLocalization.EnsurePackDlcRegistered();
	}

	internal static void DlcSystem_GetMissingDlc_Postfix(ref List<DlcType> __result)
	{
		if (__result != null && __result.Contains(ModConstants.PackDlcType))
		{
			__result.Remove(ModConstants.PackDlcType);
		}
	}

	internal static void DlcSystem_GetDlcTypesToLoad_Postfix(ref List<DlcType> __result)
	{
		if (__result != null && __result.Contains(ModConstants.PackDlcType))
		{
			__result.Remove(ModConstants.PackDlcType);
		}
	}

	internal static bool ContentGroupMethods_IsLoaded_Prefix(ContentGroupType content, ref bool __result)
	{
		if (content == ModConstants.PackContentGroup)
		{
			__result = true;
			return false;
		}
		return true;
	}

	internal static bool ContentGroupMethods_IsDlcLoadedForContentGroup_Prefix(ContentGroupType contentGroupType, ref bool __result)
	{
		if (contentGroupType == ModConstants.PackContentGroup)
		{
			__result = true;
			return false;
		}
		return true;
	}

	internal static bool ContentGroupMethods_GetLocalizedName_Prefix(ContentGroupType content, ref string __result)
	{
		if (content == ModConstants.PackContentGroup)
		{
			__result = ModConstants.PackDlcTitle;
			return false;
		}
		return true;
	}

	internal static bool ContentGroupMethods_GetLocKeyForDlcContentGroup_Prefix(ContentGroupType contentGroupType, ref string __result)
	{
		if (contentGroupType == ModConstants.PackContentGroup)
		{
			__result = ModConstants.PackDlcLocKey;
			return false;
		}
		return true;
	}

	private static void ApplySealTitleOverride(DLCSealItem item)
	{
		if ((Object)(object)item != (Object)null && item._type == ModConstants.PackContentGroup && (Object)(object)item._Name != (Object)null)
		{
			item._Name.text = ModConstants.PackDlcTitle;
		}
	}

	internal static void DLCSealItem_RefreshText_Postfix(DLCSealItem __instance)
	{
		ApplySealTitleOverride(__instance);
	}

	internal static void MegaSealPanel_Start_Postfix(MegaSealPanel __instance)
	{
		if ((Object)(object)__instance == (Object)null)
		{
			return;
		}
		try
		{
			ModRegistryAndLocalization.EnsurePackDlcRegistered();
			ModRegistryAndLocalization.InjectLocalization();
			bool found = false;
			if (__instance._dlcSealItems != null)
			{
				for (int i = 0; i < __instance._dlcSealItems.Count; i++)
				{
					DLCSealItem item = __instance._dlcSealItems[i];
					if ((Object)(object)item != (Object)null && item._type == ModConstants.PackContentGroup)
					{
						ApplySealTitleOverride(item);
						found = true;
					}
				}
			}
			if (!found)
			{
				__instance.SpawnDLC(ModConstants.PackContentGroup);
				if (__instance._dlcSealItems != null)
				{
					for (int i = 0; i < __instance._dlcSealItems.Count; i++)
					{
						ApplySealTitleOverride(__instance._dlcSealItems[i]);
					}
				}
			}
		}
		catch (Exception ex)
		{
			MelonLogger.Warning("[IMP] MegaSealPanel.Start post warning: " + ex.Message);
		}
	}
}
