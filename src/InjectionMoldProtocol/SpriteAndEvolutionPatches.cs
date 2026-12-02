using HarmonyLib;
using Il2CppVampireSurvivors.Data;
using Il2CppVampireSurvivors.Framework;
using Il2CppVampireSurvivors.Graphics;
using UnityEngine;

using Object = UnityEngine.Object;

namespace InjectionMoldProtocol;

[HarmonyPatch]
internal static class SpriteAndEvolutionPatches
{
	[HarmonyPatch(typeof(LevelUpFactory), "Initialize")]
	[HarmonyPostfix]
	private static void LevelUpFactory_Initialize_Postfix(LevelUpFactory __instance)
	{
		if (__instance == null)
		{
			return;
		}
		var specials = __instance.SpecialWeapons;
		if (specials == null)
		{
			return;
		}
		foreach (WeaponDef evo in ModContentCatalog.GetAllEvolutions())
		{
			WeaponType evoWt = (WeaponType)evo.WeaponId;
			if (!specials.Contains(evoWt))
			{
				specials.AddLast(evoWt);
			}
		}
	}

	[HarmonyPatch(typeof(LevelUpFactory), "GetSpecialWeapon")]
	[HarmonyPostfix]
	private static void LevelUpFactory_GetSpecialWeapon_Postfix(WeaponType weapon, ref WeaponType __result)
	{
		if ((int)__result == 0 && ModContentCatalog.TryGetEvolutionForBase(weapon, out WeaponDef evo))
		{
			__result = (WeaponType)evo.WeaponId;
		}
	}

	[HarmonyPatch(typeof(SpriteManager), "IsTextureReferenceLoaded", new System.Type[] { typeof(string) })]
	[HarmonyPostfix]
	private static void SpriteManager_IsTextureReferenceLoaded_Postfix(string textureName, ref bool __result)
	{
		if (!__result && ModContentCatalog.IsCustomTexture(textureName))
		{
			ModAssets.EnsureAllSpritesRegistered();
			__result = true;
		}
	}

	[HarmonyPatch(typeof(SpriteManager), "TextureExists", new System.Type[] { typeof(string) })]
	[HarmonyPostfix]
	private static void SpriteManager_TextureExists_Postfix(string textureName, ref bool __result)
	{
		if (!__result && ModContentCatalog.IsCustomTexture(textureName))
		{
			ModAssets.EnsureAllSpritesRegistered();
			__result = true;
		}
	}

	[HarmonyPatch(typeof(SpriteManager), "DoesSpriteExistInTexture", new System.Type[] { typeof(string), typeof(string), typeof(bool) })]
	[HarmonyPostfix]
	private static void SpriteManager_DoesSpriteExistInTexture_Postfix(string spriteName, string textureName, ref bool __result)
	{
		if (!__result && !string.IsNullOrEmpty(spriteName))
		{
			Sprite sp = ModAssets.GetCachedSprite(spriteName);
			if ((Object)(object)sp != (Object)null)
			{
				__result = true;
			}
		}
	}

	[HarmonyPatch(typeof(SpriteManager), "GetSprite", new System.Type[] { typeof(string), typeof(bool) })]
	[HarmonyPostfix]
	private static void SpriteManager_GetSprite_2_Postfix(string spriteName, ref Sprite __result)
	{
		if ((Object)(object)__result == (Object)null && !string.IsNullOrEmpty(spriteName))
		{
			__result = ModAssets.GetCachedSprite(spriteName);
		}
	}

	[HarmonyPatch(typeof(SpriteManager), "GetSprite", new System.Type[] { typeof(string), typeof(string), typeof(bool) })]
	[HarmonyPostfix]
	private static void SpriteManager_GetSprite_3_Postfix(string spriteName, string textureName, ref Sprite __result)
	{
		if ((Object)(object)__result == (Object)null && !string.IsNullOrEmpty(spriteName))
		{
			__result = ModAssets.GetCachedSprite(spriteName);
		}
	}

	[HarmonyPatch(typeof(SpriteManager), "GetSpriteFast", new System.Type[] { typeof(string), typeof(string) })]
	[HarmonyPostfix]
	private static void SpriteManager_GetSpriteFast_Postfix(string spriteName, string textureName, ref Sprite __result)
	{
		if ((Object)(object)__result == (Object)null && !string.IsNullOrEmpty(spriteName))
		{
			__result = ModAssets.GetCachedSprite(spriteName);
		}
	}
}
