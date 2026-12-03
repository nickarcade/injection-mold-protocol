using System;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppSystem;
using Il2CppSystem.Collections.Generic;
using Il2CppVampireSurvivors.Data;
using Il2CppVampireSurvivors.Framework;
using Il2CppVampireSurvivors.Objects;
using Il2CppVampireSurvivors.Objects.Characters;
using Il2CppVampireSurvivors.Objects.Pickups;
using MelonLoader;
using UnityEngine;

using CharacterController = Il2CppVampireSurvivors.Objects.Characters.CharacterController;
using Object = UnityEngine.Object;
using Math = System.Math;
using Exception = System.Exception;
using IntPtr = System.IntPtr;
using StringComparison = System.StringComparison;

namespace InjectionMoldProtocol;

[HarmonyPatch]
internal static class CharacterAndPassivePatches
{
	internal static void GameManager_InitializeGame_Prefix()
	{
		ModRuntimeState.ClearSceneRefs();
		WeaponEngine.ImpWeaponEngine.ResetScene();
	}

	[HarmonyPatch(typeof(CharacterFactory), "GetCharacterPrefab")]
	[HarmonyPrefix]
	private static bool CharacterFactory_GetCharacterPrefab_Prefix(CharacterFactory __instance, CharacterType characterType, ref CharacterController __result)
	{
		if (!ModContentCatalog.TryGetCharacter(characterType, out CharacterDef def))
		{
			return true;
		}
		int id = (int)characterType;
		if (ModRuntimeState.CachedCharacterPrefabs.TryGetValue(id, out CharacterController cached) && (Object)(object)cached != (Object)null)
		{
			__result = cached;
			return false;
		}
		ModAssets.EnsureAllSpritesRegistered();
		CharacterController template = null;
		if (__instance._characters != null && ((Dictionary<CharacterType, CharacterController>)(object)__instance._characters).ContainsKey((CharacterType)1))
		{
			template = ((Dictionary<CharacterType, CharacterController>)(object)__instance._characters)[(CharacterType)1];
		}
		if ((Object)(object)template == (Object)null)
		{
			template = __instance._defaultCharacterController;
		}
		if ((Object)(object)template == (Object)null)
		{
			return true;
		}
		CharacterController clone = Object.Instantiate<CharacterController>(template, ModRuntimeState.GetPrefabContainerTransform(), false);
		((Object)clone).name = def.Key;
		((Component)clone).gameObject.SetActive(true);
		ConfigureCharacterVisuals(clone, def);
		__instance.RegisterRuntimeCharacter(characterType, clone);
		ModRuntimeState.CachedCharacterPrefabs[id] = clone;
		__result = clone;
		return false;
	}

	[HarmonyPatch(typeof(CharacterController), "InitCharacter")]
	[HarmonyPostfix]
	private static void CharacterController_InitCharacter_Postfix(CharacterController __instance, CharacterType characterType)
	{
		if ((Object)(object)__instance == (Object)null)
		{
			return;
		}
		if (ModContentCatalog.TryGetCharacter(characterType, out CharacterDef def))
		{
			ConfigureCharacterVisuals(__instance, def);
			if (string.Equals(def.PassiveKind, "FollowerOnInit", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(def.PassiveStringParam))
			{
				SpawnInitialFollower(__instance, def.PassiveStringParam);
			}
		}
		try
		{
			IntPtr ownerPtr = ((Il2CppObjectBase)__instance).Pointer;
			Il2CppSystem.Action<float, float> onHpRecoveryCallback = __instance.OnHpRecoveryCallback;
			Il2CppSystem.Action<float, float> val = (Il2CppSystem.Action<float, float>)((System.Action<float, float>)delegate(float recovered, float _)
			{
				if (!(recovered <= 0f) && HasWeaponType(__instance, ModConstants.EvolvedAuraWeaponId))
				{
					ModRuntimeState.HealingPowerStacks.TryGetValue(ownerPtr, out float cur);
					float next = Math.Min(ModConstants.MaxHealingPowerBonus, cur + recovered * ModConstants.HealingPowerStep / ModConstants.HealingDivisor);
					ModRuntimeState.HealingPowerStacks[ownerPtr] = next;
					Il2CppVampireSurvivors.Objects.Weapons.Weapon wrathW = (__instance.WeaponsManager != null)
						? __instance.WeaponsManager.GetWeaponByTypeFromAnyCollection(ModConstants.EvolvedAuraWeaponId)
						: null;
					StatusEffectPatches.TriggerBloodAbsorptionPulse(wrathW, __instance);
				}
			});
			__instance.OnHpRecoveryCallback = (onHpRecoveryCallback != null)
				? Il2CppSystem.Delegate.Combine(onHpRecoveryCallback, val).Cast<Il2CppSystem.Action<float, float>>()
				: val;
		}
		catch
		{
		}
	}

	private static void SpawnInitialFollower(CharacterController owner, string followerCharKey)
	{
		try
		{
			if ((Object)(object)owner == (Object)null || owner.IsDead) return;
			IntPtr ptr = ((Il2CppObjectBase)owner).Pointer;
			if (ModRuntimeState.SpawnedFollowerPointers.Contains(ptr)) return;
			if (!ModContentCatalog.TryGetCharacterByKey(followerCharKey, out CharacterDef fdef)) return;
			GameManager gm = owner._gameManager;
			if ((Object)(object)gm == (Object)null) return;
			CharacterController follower = gm.AddFollower((CharacterType)fdef.FallbackCharId, owner, Il2CppVampireSurvivors.Objects.Algorithm.AIType.Conga, false, 0, false);
			if ((Object)(object)follower != (Object)null)
			{
				ModRuntimeState.SpawnedFollowerPointers.Add(((Il2CppObjectBase)follower).Pointer);
				if (!ModRuntimeState.ActiveSquadByOwner.TryGetValue(ptr, out System.Collections.Generic.Dictionary<string, CharacterController> squad))
				{
					squad = new System.Collections.Generic.Dictionary<string, CharacterController>(System.StringComparer.OrdinalIgnoreCase);
					ModRuntimeState.ActiveSquadByOwner[ptr] = squad;
				}
				squad[fdef.Key] = follower;
				if (fdef.StartingWeaponId != 0)
				{
					try { gm.AddWeapon((WeaponType)fdef.StartingWeaponId, follower); } catch { }
				}
			}
		}
		catch
		{
		}
	}

	[HarmonyPatch(typeof(Pickup), "InitPhysics")]
	[HarmonyPostfix]
	private static void Pickup_InitPhysics_Postfix(Pickup __instance)
	{
		if ((Object)(object)__instance == (Object)null)
		{
			return;
		}
		try
		{
			GameManager gm = __instance._gameManager;
			CharacterController owner = (Object)(object)gm != (Object)null ? gm.Player : null;
			if ((Object)(object)owner == (Object)null || owner.IsDead)
			{
				return;
			}
			int pType = (int)__instance.PickupType;
			if (pType == 18 && HasWeaponType(owner, ModConstants.EvolvedAuraWeaponId))
			{
				__instance.Vacuum(owner);
			}
			else if ((pType == 1 || pType == 12 || pType == 13) && HasWeaponType(owner, (WeaponType)805306705))
			{
				// Coin/gold pickup interaction: picking up coins grants stacking cooldown acceleration
				IntPtr oPtr = ((Il2CppObjectBase)owner).Pointer;
				ModRuntimeState.BonusCooldownStacks.TryGetValue(oPtr, out float curCd);
				ModRuntimeState.BonusCooldownStacks[oPtr] = Math.Min(0.25f, curCd + 0.005f);
			}
		}
		catch
		{
		}
	}

	[HarmonyPatch(typeof(CharacterController), "SetupAnimation")]
	[HarmonyPostfix]
	private static void CharacterController_SetupAnimation_Postfix(CharacterController __instance)
	{
		if ((Object)(object)__instance == (Object)null)
		{
			return;
		}
		if (ModContentCatalog.TryGetCharacter(__instance._characterType, out CharacterDef def))
		{
			if (def.AlwaysLoopWalk)
			{
				__instance._alwaysLoopWalkingAnimation = true;
			}
			SpriteRenderer sr = __instance._CharacterRenderer ?? ((Component)__instance).GetComponentInChildren<SpriteRenderer>(true);
			if ((Object)(object)sr != (Object)null)
			{
				float sc = def.Scale > 0f ? def.Scale : 1.0f;
				((Component)sr).transform.localPosition = Vector3.zero;
				((Component)sr).transform.localScale = new Vector3(sc, sc, 1f);
			}
			ApplyCustomWalkAnimation(__instance, def);
		}
	}

	// DoPostRevivalActions is a 4-byte ret stub on ARM64; PerformRevival (1704B) is the real revival body.
	[HarmonyPatch(typeof(CharacterController), "PerformRevival", new System.Type[] { typeof(float), typeof(bool) })]
	[HarmonyPostfix]
	private static void CharacterController_PerformRevival_Postfix(CharacterController __instance)
	{
		if ((Object)(object)__instance == (Object)null) return;
		if (!ModContentCatalog.TryGetCharacter(__instance._characterType, out CharacterDef def)) return;
		IntPtr ptr = ((Il2CppObjectBase)__instance).Pointer;
		ModRuntimeState.ReviveTriggers.TryGetValue(ptr, out int revs);
		ModRuntimeState.ReviveTriggers[ptr] = revs + 1;
		if (string.Equals(def.PassiveKind, "PostReviveBuff", StringComparison.OrdinalIgnoreCase))
		{
			ModRuntimeState.BonusPowerStacks.TryGetValue(ptr, out float curP);
			ModRuntimeState.BonusPowerStacks[ptr] = curP + (def.PassiveParam1 > 0f ? def.PassiveParam1 : 0.25f);
			ModRuntimeState.BonusAreaStacks.TryGetValue(ptr, out float curA);
			ModRuntimeState.BonusAreaStacks[ptr] = curA + def.PassiveParam2;
		}
	}

	[HarmonyPatch(typeof(CharacterController), "PLuck")]
	[HarmonyPostfix]
	private static void CharacterController_PLuck_Postfix(CharacterController __instance, ref float __result)
	{
		if ((Object)(object)__instance == (Object)null) return;
		if (!ModContentCatalog.TryGetCharacter(__instance._characterType, out CharacterDef def)) return;
		if (string.Equals(def.PassiveKind, "BelowHalfHpLuckBonus", StringComparison.OrdinalIgnoreCase) &&
			__instance.NormalizedHp < def.PassiveParam1)
		{
			__result += def.PassiveParam2;
		}
		else if (string.Equals(def.PassiveKind, "MoveSpeedAndLuck", StringComparison.OrdinalIgnoreCase))
		{
			__result += def.PassiveParam2;
		}
	}

	[HarmonyPatch(typeof(CharacterController), "PMoveSpeed")]
	[HarmonyPostfix]
	private static void CharacterController_PMoveSpeed_Postfix(CharacterController __instance, ref float __result)
	{
		if ((Object)(object)__instance == (Object)null) return;
		IntPtr ptr = ((Il2CppObjectBase)__instance).Pointer;
		if (ModRuntimeState.HastenedUntil.TryGetValue(ptr, out float hastUntil) && Time.unscaledTime < hastUntil)
		{
			__result += 0.25f;
		}
		if (!ModContentCatalog.TryGetCharacter(__instance._characterType, out CharacterDef def)) return;
		if (string.Equals(def.PassiveKind, "MoveSpeedAndLuck", StringComparison.OrdinalIgnoreCase) && def.PassiveParam1 != 0f)
		{
			__result += def.PassiveParam1;
		}
	}

	[HarmonyPatch(typeof(CharacterController), "PPower")]
	[HarmonyPostfix]
	private static void CharacterController_PPower_Postfix(CharacterController __instance, ref float __result)
	{
		if ((Object)(object)__instance == (Object)null) return;
		IntPtr ptr = ((Il2CppObjectBase)__instance).Pointer;
		float now = Time.unscaledTime;
		if (ModRuntimeState.BlessedUntil.TryGetValue(ptr, out float blessUntil) && now < blessUntil)
		{
			__result += 0.20f;
		}
		if (ModRuntimeState.BerserkUntil.TryGetValue(ptr, out float berserkUntil) && now < berserkUntil)
		{
			__result += 0.30f;
		}
		if (ModRuntimeState.FrenziedUntil.TryGetValue(ptr, out float frenziedUntil) && now < frenziedUntil)
		{
			__result += 0.20f;
		}
		if (!ModContentCatalog.TryGetCharacter(__instance._characterType, out CharacterDef def)) return;

		if (ModRuntimeState.BonusPowerStacks.TryGetValue(ptr, out float bonusP) && bonusP > 0f)
		{
			__result += bonusP;
		}

		if (string.Equals(def.PassiveKind, "PowerPerEquipment", StringComparison.OrdinalIgnoreCase) ||
			string.Equals(def.PassiveKind, "AreaAndPowerScaling", StringComparison.OrdinalIgnoreCase))
		{
			int count = 0;
			try
			{
				if ((Object)(object)__instance.WeaponsManager != (Object)null && __instance.WeaponsManager.ActiveEquipment != null)
					count += __instance.WeaponsManager.ActiveEquipment.Count;
				if ((Object)(object)__instance.AccessoriesManager != (Object)null && __instance.AccessoriesManager.ActiveEquipment != null)
					count += __instance.AccessoriesManager.ActiveEquipment.Count;
			}
			catch { }
			if (count > 0 && def.PassiveParam1 > 0f)
			{
				__result += count * def.PassiveParam1;
			}
		}
		else if (string.Equals(def.PassiveKind, "KillPowerRamp", StringComparison.OrdinalIgnoreCase))
		{
			if (ModRuntimeState.KillCounts.TryGetValue(ptr, out int kills) && kills > 0)
			{
				int stepKills = Math.Max(1, (int)(def.PassiveParam1 > 0f ? def.PassiveParam1 : 100f));
				float stepBonus = def.PassiveParam2 > 0f ? def.PassiveParam2 : 0.05f;
				float cap = def.PassiveParam3 > 0f ? def.PassiveParam3 : 1.0f;
				__result += Math.Min(cap, (kills / stepKills) * stepBonus);
			}
		}
		else if (string.Equals(def.PassiveKind, "GreedScaling", StringComparison.OrdinalIgnoreCase))
		{
			__result += Math.Max(0f, __instance.PGreed() - 1f) * (def.PassiveParam1 > 0f ? def.PassiveParam1 : 0.5f);
		}
		else if (string.Equals(def.PassiveKind, "PowerPerArmor", StringComparison.OrdinalIgnoreCase))
		{
			__result += Math.Max(0f, __instance.PArmor()) * (def.PassiveParam1 > 0f ? def.PassiveParam1 : 0.05f);
		}
		else if (string.Equals(def.PassiveKind, "LowHpPowerAndCooldown", StringComparison.OrdinalIgnoreCase) &&
			__instance.NormalizedHp <= (def.PassiveParam1 > 0f ? def.PassiveParam1 : 0.5f))
		{
			__result += (def.PassiveParam2 > 0f ? def.PassiveParam2 : 0.25f);
		}
		else if (string.Equals(def.PassiveKind, "StandStillPowerBonus", StringComparison.OrdinalIgnoreCase))
		{
			__result += (def.PassiveParam1 > 0f ? def.PassiveParam1 : 0.15f);
		}
		else if (string.Equals(def.PassiveKind, "PowerPerFollower", StringComparison.OrdinalIgnoreCase) ||
			string.Equals(def.PassiveKind, "SquadScaling", StringComparison.OrdinalIgnoreCase))
		{
			int squadCount = ModRuntimeState.GetSquadCount(ptr);
			if (squadCount > 0)
			{
				__result += squadCount * (def.PassiveParam1 > 0f ? def.PassiveParam1 : 0.10f);
			}
		}
	}

	[HarmonyPatch(typeof(CharacterController), "PArea")]
	[HarmonyPostfix]
	private static void CharacterController_PArea_Postfix(CharacterController __instance, ref float __result)
	{
		if ((Object)(object)__instance == (Object)null) return;
		if (!ModContentCatalog.TryGetCharacter(__instance._characterType, out CharacterDef def)) return;
		IntPtr ptr = ((Il2CppObjectBase)__instance).Pointer;
		if (ModRuntimeState.BonusAreaStacks.TryGetValue(ptr, out float bonusA) && bonusA > 0f)
		{
			__result += bonusA;
		}
		if (string.Equals(def.PassiveKind, "AreaAndPowerScaling", StringComparison.OrdinalIgnoreCase) && def.PassiveParam2 > 0f)
		{
			int steps = Math.Max(0, __instance.Level / 10);
			__result += Math.Min(0.5f, steps * def.PassiveParam2);
		}
	}

	[HarmonyPatch(typeof(CharacterController), "PAmount")]
	[HarmonyPostfix]
	private static void CharacterController_PAmount_Postfix(CharacterController __instance, ref float __result)
	{
		if ((Object)(object)__instance == (Object)null) return;
		if (!ModContentCatalog.TryGetCharacter(__instance._characterType, out CharacterDef def)) return;
		if (string.Equals(def.PassiveKind, "PermanentBonusAmount", StringComparison.OrdinalIgnoreCase))
		{
			__result += def.PassiveParam1;
		}
		else if (string.Equals(def.PassiveKind, "LevelContainsDigitAmount", StringComparison.OrdinalIgnoreCase))
		{
			int digit = (int)(def.PassiveParam1 > 0f ? def.PassiveParam1 : 3f);
			if (__instance.Level.ToString().Contains(digit.ToString()))
			{
				__result += (def.PassiveParam2 > 0f ? def.PassiveParam2 : 1f);
			}
		}
		else if (string.Equals(def.PassiveKind, "RevivalBonusAmount", StringComparison.OrdinalIgnoreCase))
		{
			IntPtr ptr = ((Il2CppObjectBase)__instance).Pointer;
			if (ModRuntimeState.ReviveTriggers.TryGetValue(ptr, out int revs) && revs > 0)
			{
				__result += revs * (def.PassiveParam1 > 0f ? def.PassiveParam1 : 1f);
			}
		}
	}

	[HarmonyPatch(typeof(CharacterController), "PCooldown")]
	[HarmonyPostfix]
	private static void CharacterController_PCooldown_Postfix(CharacterController __instance, ref float __result)
	{
		if ((Object)(object)__instance == (Object)null) return;
		IntPtr ptr = ((Il2CppObjectBase)__instance).Pointer;
		float now = Time.unscaledTime;
		if (ModRuntimeState.HastenedUntil.TryGetValue(ptr, out float hastUntil) && now < hastUntil)
		{
			__result = Math.Max(0.1f, __result - 0.15f);
		}
		if (ModRuntimeState.FrenziedUntil.TryGetValue(ptr, out float frenzUntil) && now < frenzUntil)
		{
			__result = Math.Max(0.1f, __result - 0.12f);
		}
		if (ModRuntimeState.BonusCooldownStacks.TryGetValue(ptr, out float cdBonus) && cdBonus > 0f)
		{
			__result = Math.Max(0.1f, __result - cdBonus);
		}
		if (!ModContentCatalog.TryGetCharacter(__instance._characterType, out CharacterDef def)) return;
		if (string.Equals(def.PassiveKind, "CooldownPer10Levels", StringComparison.OrdinalIgnoreCase))
		{
			int steps = Math.Max(0, __instance.Level / 10);
			float reduction = Math.Min(def.PassiveParam2, steps * def.PassiveParam1);
			if (reduction > 0f)
			{
				__result = Math.Max(0.1f, __result - reduction);
			}
		}
		else if (string.Equals(def.PassiveKind, "MissingHpCooldown", StringComparison.OrdinalIgnoreCase))
		{
			float missing = Math.Max(0f, 1f - __instance.NormalizedHp);
			float maxRed = def.PassiveParam1 > 0f ? def.PassiveParam1 : 0.30f;
			__result = Math.Max(0.1f, __result - missing * maxRed);
		}
		else if (string.Equals(def.PassiveKind, "LowHpPowerAndCooldown", StringComparison.OrdinalIgnoreCase) &&
			__instance.NormalizedHp <= (def.PassiveParam1 > 0f ? def.PassiveParam1 : 0.5f))
		{
			__result = Math.Max(0.1f, __result - (def.PassiveParam3 > 0f ? def.PassiveParam3 : 0.15f));
		}
	}

	[HarmonyPatch(typeof(CharacterController), "PArmor")]
	[HarmonyPostfix]
	private static void CharacterController_PArmor_Postfix(CharacterController __instance, ref float __result)
	{
		if ((Object)(object)__instance == (Object)null) return;
		IntPtr ptr = ((Il2CppObjectBase)__instance).Pointer;
		if (ModRuntimeState.WardedUntil.TryGetValue(ptr, out float wardUntil) && Time.unscaledTime < wardUntil)
		{
			__result += 3f;
		}
	}

	[HarmonyPatch(typeof(CharacterController), "PRegen")]
	[HarmonyPostfix]
	private static void CharacterController_PRegen_Postfix(CharacterController __instance, ref float __result)
	{
		if ((Object)(object)__instance == (Object)null) return;
		if (!ModContentCatalog.TryGetCharacter(__instance._characterType, out CharacterDef def)) return;
		if (string.Equals(def.PassiveKind, "LowHpRegenOrBurst", StringComparison.OrdinalIgnoreCase) &&
			__instance.NormalizedHp < (def.PassiveParam1 > 0f ? def.PassiveParam1 : 0.5f))
		{
			__result += (def.PassiveParam2 > 0f ? def.PassiveParam2 : 1.5f);
		}
		else if (string.Equals(def.PassiveKind, "KillRegenRamp", StringComparison.OrdinalIgnoreCase))
		{
			IntPtr ptr = ((Il2CppObjectBase)__instance).Pointer;
			if (ModRuntimeState.KillCounts.TryGetValue(ptr, out int kills) && kills > 0)
			{
				int step = Math.Max(1, (int)(def.PassiveParam1 > 0f ? def.PassiveParam1 : 500f));
				__result += (kills / step) * (def.PassiveParam2 > 0f ? def.PassiveParam2 : 0.2f);
			}
		}
	}

	[HarmonyPatch(typeof(CharacterController), "PCurse")]
	[HarmonyPostfix]
	private static void CharacterController_PCurse_Postfix(CharacterController __instance, ref float __result)
	{
		if ((Object)(object)__instance == (Object)null) return;
		if (!ModContentCatalog.TryGetCharacter(__instance._characterType, out CharacterDef def)) return;
		if (string.Equals(def.PassiveKind, "CurseScaling", StringComparison.OrdinalIgnoreCase))
		{
			int steps = Math.Max(0, __instance.Level / Math.Max(1, (int)(def.PassiveParam1 > 0f ? def.PassiveParam1 : 10f)));
			__result += steps * (def.PassiveParam2 > 0f ? def.PassiveParam2 : 0.1f);
		}
	}

	internal static void ConfigureCharacterVisuals(CharacterController cc, CharacterDef def)
	{
		if ((Object)(object)cc == (Object)null || def == null)
		{
			return;
		}
		ModAssets.EnsureAllSpritesRegistered();
		ModAssets.EnsureCharacterWalkFramesLoaded(def);
		Sprite cachedSprite = ModAssets.GetCachedSprite(def.SpriteName);
		SpriteRenderer sr = cc._CharacterRenderer ?? ((Component)cc).GetComponentInChildren<SpriteRenderer>(true);
		if ((Object)(object)sr != (Object)null)
		{
			Material baseCharMat = ModAssets.GetCharacterMaterial();
			if ((Object)(object)baseCharMat != (Object)null)
			{
				Material charMat = new Material(baseCharMat) { hideFlags = (HideFlags)32 };
				if ((Object)(object)cachedSprite != (Object)null && (Object)(object)cachedSprite.texture != (Object)null)
				{
					try { charMat.SetTexture("_MainTex", (Texture)(object)cachedSprite.texture); } catch { }
				}
				((Renderer)sr).sharedMaterial = charMat;
			}
			if ((Object)(object)cachedSprite != (Object)null)
			{
				sr.sprite = cachedSprite;
			}
			float sc = def.Scale > 0f ? def.Scale : 1.0f;
			((Component)sr).transform.localPosition = Vector3.zero;
			((Component)sr).transform.localScale = new Vector3(sc, sc, 1f);
			cc.BindRenderers(sr, cc._DeathNoHurtRenderer);
		}
		if (def.AlwaysLoopWalk)
		{
			cc._alwaysLoopWalkingAnimation = true;
		}
		ApplyCustomWalkAnimation(cc, def);
	}

	private static void ApplyCustomWalkAnimation(CharacterController cc, CharacterDef def)
	{
		if ((Object)(object)cc._spriteAnimation == (Object)null || def == null)
		{
			return;
		}
		try
		{
			if (def.WalkFrameOrder != null && def.WalkFrameOrder.Count >= 2)
			{
				var frameList = new Il2CppSystem.Collections.Generic.List<Sprite>();
				for (int i = 0; i < def.WalkFrameOrder.Count; i++)
				{
					int frameIdx = def.WalkFrameOrder[i];
					Sprite fsp = ModAssets.GetCachedSprite($"{def.AnimPrefix}{frameIdx:D2}.png");
					if ((Object)(object)fsp != (Object)null)
					{
						frameList.Add(fsp);
					}
				}
				if (frameList.Count >= 2)
				{
					cc._spriteAnimation.AddAnimation("Walk", frameList, Math.Max(1, def.WalkFrameRate), true, false, (Il2CppSystem.Action)null, true);
					cc._spriteAnimation.ForceInit();
					return;
				}
			}
			SpriteAnimationData anim = new SpriteAnimationData(def.AnimPrefix, 1, Math.Max(1, def.WalkingFrames), def.TextureName);
			cc._spriteAnimation.AddAnimation("Walk", anim, Math.Max(1, def.WalkFrameRate), true, false, (Il2CppSystem.Action)null, true);
			cc._spriteAnimation.ForceInit();
		}
		catch (Exception ex)
		{
			MelonLogger.Warning($"[IMP] SpriteAnimation bind warning ({def.Key}): {ex.Message}");
		}
	}

	internal static bool HasWeaponType(CharacterController cc, WeaponType wt)
	{
		if ((Object)(object)cc == (Object)null)
		{
			return false;
		}
		CharacterWeaponsManager weaponsManager = cc.WeaponsManager;
		if ((Object)(object)weaponsManager != (Object)null)
		{
			return (Object)(object)weaponsManager.GetWeaponByTypeFromAnyCollection(wt) != (Object)null;
		}
		return false;
	}
}
