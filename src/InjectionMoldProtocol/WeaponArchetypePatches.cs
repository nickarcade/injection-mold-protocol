using System;
using System.Collections.Generic;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppVampireSurvivors.Data;
using Il2CppVampireSurvivors.Data.Weapons;
using Il2CppVampireSurvivors.Framework;
using Il2CppVampireSurvivors.Graphics;
using Il2CppVampireSurvivors.Interfaces;
using Il2CppVampireSurvivors.Objects;
using Il2CppVampireSurvivors.Objects.Algorithm;
using Il2CppVampireSurvivors.Objects.Characters;
using Il2CppVampireSurvivors.Objects.Pickups;
using Il2CppVampireSurvivors.Objects.Projectiles;
using Il2CppVampireSurvivors.Objects.Weapons;
using Il2CppVampireSurvivors.Tools;
using MelonLoader;
using UnityEngine;

using CharacterController = Il2CppVampireSurvivors.Objects.Characters.CharacterController;
using Object = UnityEngine.Object;
using Math = System.Math;
using IntPtr = System.IntPtr;
using Random = UnityEngine.Random;

namespace InjectionMoldProtocol;

[HarmonyPatch]
internal static class WeaponArchetypePatches
{
	private static int _emberFrameIdx;

	// =========================================================================
	// 1. Evolution Store & LevelUpFactory Integration
	// =========================================================================

	internal static void LevelUpFactory_InitializeWeaponStores_Postfix(LevelUpFactory __instance)
	{
		if (__instance == null) return;
		var specials = __instance.SpecialWeapons;
		if (specials == null) return;

		int added = 0;
		foreach (WeaponDef evo in ModContentCatalog.GetAllEvolutions())
		{
			WeaponType evoWt = (WeaponType)evo.WeaponId;
			if (!ModRuntimeState.EvolvedBaseWeaponIds.Contains(evo.EvolvesFromId) && !specials.Contains(evoWt))
			{
				specials.AddLast(evoWt);
				added++;
			}
		}
		MelonLogger.Msg($"[IMP] InitializeWeaponStores: ensured {added} custom evolutions in SpecialWeapons (total={specials.Count}).");
	}

	private static bool HasSynergyPassive(CharacterController character, WeaponType synWt)
	{
		if ((int)synWt == 0) return true;
		try
		{
			CharacterAccessoriesManager am = character.AccessoriesManager;
			if ((Object)(object)am != (Object)null && (Object)(object)am.GetAccessoryByType(synWt, true) != (Object)null)
			{
				return true;
			}
		}
		catch
		{
		}
		try
		{
			CharacterWeaponsManager wm = character.WeaponsManager;
			if ((Object)(object)wm != (Object)null && (Object)(object)wm.GetWeaponByTypeFromAnyCollection(synWt) != (Object)null)
			{
				return true;
			}
		}
		catch
		{
		}
		return false;
	}

	private static bool TryFindReadyCustomEvolution(CharacterController character, out Weapon readyBaseWeapon, out WeaponDef evoDef)
	{
		readyBaseWeapon = null;
		evoDef = null;
		if ((Object)(object)character == (Object)null) return false;

		CharacterWeaponsManager wm = character.WeaponsManager;
		if ((Object)(object)wm == (Object)null) return false;

		foreach (WeaponDef candidateEvo in ModContentCatalog.GetAllEvolutions())
		{
			WeaponType baseWt = (WeaponType)candidateEvo.EvolvesFromId;
			WeaponType evoWt = (WeaponType)candidateEvo.WeaponId;
			WeaponType synWt = (WeaponType)candidateEvo.SynergyPassiveId;

			if (ModRuntimeState.EvolvedBaseWeaponIds.Contains(candidateEvo.EvolvesFromId)) continue;
			if ((Object)(object)wm.GetWeaponByTypeFromAnyCollection(evoWt) != (Object)null) continue;

			Weapon baseW = wm.GetWeaponByTypeFromAnyCollection(baseWt);
			if ((Object)(object)baseW == (Object)null) continue;

			int reqLv = candidateEvo.EvolvesFromLevelReq > 0 ? candidateEvo.EvolvesFromLevelReq : 8;
			if (((Equipment)baseW).Level < reqLv) continue;
			if (!HasSynergyPassive(character, synWt)) continue;

			readyBaseWeapon = baseW;
			evoDef = candidateEvo;
			return true;
		}
		return false;
	}

	[HarmonyPatch(typeof(LevelUpFactory), "GetAvailableEquipmentForEvolution")]
	[HarmonyPostfix]
	private static void LevelUpFactory_GetAvailableEquipmentForEvolution_Postfix(
		[HarmonyArgument(0)] CharacterController character,
		ref Il2CppSystem.Collections.Generic.List<Equipment> __result)
	{
		try
		{
			if (__result != null)
			{
				for (int i = __result.Count - 1; i >= 0; i--)
				{
					Equipment eq = __result[i];
					if ((Object)(object)eq != (Object)null &&
						ModContentCatalog.TryGetWeapon(eq._equipmentType, out WeaponDef wdef) &&
						!wdef.IsEvolution)
					{
						int reqLv = (ModContentCatalog.TryGetEvolutionForBase(eq._equipmentType, out WeaponDef evoForBase) && evoForBase.EvolvesFromLevelReq > 0)
							? evoForBase.EvolvesFromLevelReq
							: 8;
						if (eq.Level < reqLv)
						{
							__result.RemoveAt(i);
						}
					}
				}
			}

			if (!TryFindReadyCustomEvolution(character, out Weapon baseW, out _)) return;
			if (__result == null)
			{
				__result = new Il2CppSystem.Collections.Generic.List<Equipment>();
			}
			WeaponType targetWt = ((Equipment)baseW)._equipmentType;
			for (int i = 0; i < __result.Count; i++)
			{
				Equipment eq = __result[i];
				if ((Object)(object)eq != (Object)null && eq._equipmentType == targetWt) return;
			}
			__result.Add((Equipment)baseW);
		}
		catch
		{
		}
	}

	[HarmonyPatch(typeof(LevelUpFactory), "HasPotentialEvolution")]
	[HarmonyPostfix]
	private static void LevelUpFactory_HasPotentialEvolution_Postfix(
		[HarmonyArgument(0)] CharacterController character,
		ref bool __result)
	{
		if (__result) return;
		try
		{
			if (TryFindReadyCustomEvolution(character, out _, out _))
			{
				__result = true;
			}
		}
		catch
		{
		}
	}

	internal static void LevelUpFactory_HasEvolutionRequirements_Postfix(
		[HarmonyArgument(0)] CharacterController character,
		[HarmonyArgument(1)] WeaponType weaponType,
		ref bool __result)
	{
		if (__result) return;
		try
		{
			if ((Object)(object)character == (Object)null) return;
			if (!ModContentCatalog.TryGetWeapon(weaponType, out WeaponDef evoDef) || !evoDef.IsEvolution || evoDef.EvolvesFromId == 0)
			{
				return;
			}
			if (ModRuntimeState.EvolvedBaseWeaponIds.Contains(evoDef.EvolvesFromId)) return;
			CharacterWeaponsManager wm = character.WeaponsManager;
			if ((Object)(object)wm == (Object)null) return;
			if ((Object)(object)wm.GetWeaponByTypeFromAnyCollection(weaponType) != (Object)null) return;

			Weapon baseW = wm.GetWeaponByTypeFromAnyCollection((WeaponType)evoDef.EvolvesFromId);
			if ((Object)(object)baseW == (Object)null) return;
			int reqLv = evoDef.EvolvesFromLevelReq > 0 ? evoDef.EvolvesFromLevelReq : 8;
			if (((Equipment)baseW).Level >= reqLv && HasSynergyPassive(character, (WeaponType)evoDef.SynergyPassiveId))
			{
				__result = true;
			}
		}
		catch
		{
		}
	}

	[HarmonyPatch(typeof(LevelUpFactory), "PullEvolution")]
	[HarmonyPostfix]
	private static void LevelUpFactory_PullEvolution_Postfix(
		[HarmonyArgument(0)] CharacterController character,
		ref WeaponType __result)
	{
		try
		{
			if (__result != (WeaponType)0 && ModContentCatalog.TryGetWeapon(__result, out WeaponDef existingEvo) && existingEvo.IsEvolution)
			{
				ModRuntimeState.EvolvedBaseWeaponIds.Add(existingEvo.EvolvesFromId);
				return;
			}
			if (__result == (WeaponType)0 && TryFindReadyCustomEvolution(character, out _, out WeaponDef evoDef))
			{
				__result = (WeaponType)evoDef.WeaponId;
				ModRuntimeState.EvolvedBaseWeaponIds.Add(evoDef.EvolvesFromId);
			}
		}
		catch
		{
		}
	}

	[HarmonyPatch(typeof(LevelUpFactory), "IsAvailableAsLevelUpOption")]
	[HarmonyPostfix]
	private static void LevelUpFactory_IsAvailableAsLevelUpOption_Postfix([HarmonyArgument(0)] WeaponType wt, ref bool __result)
	{
		if (ModContentCatalog.TryGetWeapon(wt, out WeaponDef def) && def.IsEvolution)
		{
			__result = false;
		}
	}

	[HarmonyPatch(typeof(LevelUpFactory), "DoesWeaponStoreContainWeaponType")]
	[HarmonyPostfix]
	private static void LevelUpFactory_DoesWeaponStoreContainWeaponType_Postfix([HarmonyArgument(0)] WeaponType wt, ref bool __result)
	{
		if (!__result && ModContentCatalog.TryGetWeapon(wt, out WeaponDef def) && !def.IsEvolution)
		{
			__result = true;
		}
	}

	// =========================================================================
	// 2. Weapon Prefab Cloning & Initialization
	// =========================================================================

	[HarmonyPatch(typeof(WeaponFactory), "GetWeaponPrefab")]
	[HarmonyPrefix]
	private static bool WeaponFactory_GetWeaponPrefab_Prefix(
		WeaponFactory __instance,
		WeaponType weaponType,
		ref WeaponType forcedWeaponType,
		ref Weapon __result)
	{
		if (!ModContentCatalog.TryGetWeapon(weaponType, out WeaponDef def))
		{
			return true;
		}
		forcedWeaponType = weaponType;
		int id = (int)weaponType;
		if (ModRuntimeState.CachedWeaponPrefabs.TryGetValue(id, out Weapon cached) && (Object)(object)cached != (Object)null)
		{
			__result = cached;
			return false;
		}
		WeaponType templateWt = def.TemplateWeaponId > 0 ? (WeaponType)def.TemplateWeaponId : (WeaponType)1;
		WeaponType outWt = templateWt;
		Weapon template = __instance.GetWeaponPrefab(templateWt, out outWt);
		if ((Object)(object)template == (Object)null && (int)templateWt != 1)
		{
			outWt = (WeaponType)1;
			template = __instance.GetWeaponPrefab((WeaponType)1, out outWt);
		}
		if ((Object)(object)template == (Object)null)
		{
			return true;
		}

		Weapon clone = Object.Instantiate<Weapon>(template, ModRuntimeState.GetPrefabContainerTransform(), false);
		((Object)clone).name = "IMP_" + def.Key;
		((Component)clone).gameObject.SetActive(true);
		ModRuntimeState.CachedWeaponPrefabs[id] = clone;
		__result = clone;
		return false;
	}

	internal static void Weapon_PAmount_Postfix(Weapon __instance, ref float __result)
	{
		if ((Object)(object)__instance == (Object)null) return;
		WeaponType wt = ((Equipment)__instance)._equipmentType;
		if (ModContentCatalog.TryGetWeapon(wt, out WeaponDef def) && def.MaxPAmount > 0 && __result > def.MaxPAmount)
		{
			__result = def.MaxPAmount;
		}
	}

	internal static void Weapon_InitWeapon_Postfix(Weapon __instance)
	{
		if ((Object)(object)__instance == (Object)null) return;
		WeaponEngine.ImpWeaponEngine.OnWeaponInit(__instance);
		if (WeaponEngine.ImpWeaponEngine.IsHandledWeapon((int)((Equipment)__instance)._equipmentType)) return;
		WeaponType wt = ((Equipment)__instance)._equipmentType;
		if (!ModContentCatalog.TryGetWeapon(wt, out WeaponDef def)) return;

		IntPtr wPtr = ((Il2CppObjectBase)__instance).Pointer;
		WeaponFiringState state = ModRuntimeState.GetOrCreateWeaponState(wPtr);
		state.ShieldCharges = string.Equals(def.SpecialBehavior, "shield_aura", StringComparison.OrdinalIgnoreCase) ? 3 : 0;

		// Pre-warm weapon sprites/VFX frames when added so first combat shot does not stall on PNG decode.
		ModAssets.PrewarmSprite(def.ProjectileSprite);
		ModAssets.PrewarmSprite(def.ExplosionSprite);
		ModAssets.PrewarmSprite(def.AuraBaseSprite);
		ModAssets.PrewarmSprite(def.AuraPulseSprite);
		ModAssets.PrewarmSprite(def.AuraCircleSprite);
		if (def.Vfx != null)
		{
			foreach (string vfxKey in def.Vfx.Values)
			{
				ModAssets.PrewarmSprite(vfxKey);
			}
		}

		if (string.Equals(def.Archetype, "WeaponSelector", StringComparison.OrdinalIgnoreCase))
		{
			HandleWeaponSelectorGrant(__instance, def);
		}
		else
		{
			// Keyword Squad System: automatically recruit a compatible follower if weapon keywords don't match the player.
			SquadSystemPatches.EnsureSquadFollowerForWeapon(__instance, def);
		}
	}

	private static void HandleWeaponSelectorGrant(Weapon weapon, WeaponDef def)
	{
		if (def.SelectorChoices == null || def.SelectorChoices.Count == 0) return;
		IntPtr wPtr = ((Il2CppObjectBase)weapon).Pointer;
		if (!ModRuntimeState.HandledSelectorWeapons.Add(wPtr)) return;

		CharacterController owner = ((Equipment)weapon).Owner;
		if ((Object)(object)owner == (Object)null || owner.IsDead) return;

		IntPtr ownerPtr = ((Il2CppObjectBase)owner).Pointer;
		ModRuntimeState.SelectorGrantsUsed.TryGetValue(ownerPtr, out int used);
		if (used >= 8) return;
		ModRuntimeState.SelectorGrantsUsed[ownerPtr] = used + 1;

		try
		{
			TimerHelper.RegisterMillis(100f, (Il2CppSystem.Action)(System.Action)delegate
			{
				try
				{
					if ((Object)(object)owner == (Object)null || owner.IsDead) return;
					GameManager gm = weapon._gameMan ?? owner._gameManager;
					CharacterWeaponsManager wm = owner.WeaponsManager;
					if ((Object)(object)gm == (Object)null || (Object)(object)wm == (Object)null) return;

					try
					{
						wm.RemoveEquipment((Equipment)weapon);
						weapon.SetVisible(false);
					}
					catch
					{
					}

					List<int> unowned = new List<int>();
					foreach (int choiceId in def.SelectorChoices)
					{
						if (choiceId != 0 && (Object)(object)wm.GetWeaponByTypeFromAnyCollection((WeaponType)choiceId) == (Object)null)
						{
							unowned.Add(choiceId);
						}
					}
					if (unowned.Count > 0)
					{
						int chosen = unowned[Random.Range(0, unowned.Count)];
						gm.AddWeapon((WeaponType)chosen, owner);
						MelonLogger.Msg($"[IMP] WeaponSelector ({def.Name}) granted weapon {chosen}.");
					}
				}
				catch
				{
				}
			}, (Il2CppSystem.Action<float>)null, false, false, (MonoBehaviour)(object)weapon, 0, false);
		}
		catch
		{
		}
	}

	// =========================================================================
	// 3. Per-Frame Weapon Update Driver (Slewed Aim, Dual Nozzle, Shields, Heat)
	// =========================================================================

	internal static void CharacterWeaponsManager_OnUpdate_Postfix(CharacterWeaponsManager __instance)
	{
		if ((Object)(object)__instance == (Object)null) return;
		WeaponEngine.ImpWeaponEngine.Tick(Time.deltaTime);
		try
		{
			float dt = Math.Min(0.1f, Math.Max(0.001f, Time.deltaTime));
			var active = __instance.ActiveEquipment;
			if (active != null)
			{
				for (int i = 0; i < active.Count; i++)
				{
					UpdateTrackedEquipment(active[i], dt);
				}
			}
			var hidden = __instance.HiddenEquipment;
			if (hidden != null)
			{
				for (int i = 0; i < hidden.Count; i++)
				{
					UpdateTrackedEquipment(hidden[i], dt);
				}
			}
		}
		catch
		{
		}
	}

	private static void UpdateTrackedEquipment(Equipment eq, float dt)
	{
		if ((Object)(object)eq == (Object)null) return;
		Weapon w = ((Il2CppObjectBase)eq).TryCast<Weapon>();
		if ((Object)(object)w == (Object)null) return;
		CharacterController owner = eq.Owner;
		if ((Object)(object)owner == (Object)null || owner.IsDead) return;
		if (WeaponEngine.ImpWeaponEngine.IsHandledWeapon((int)eq._equipmentType)) return;
		if (!ModContentCatalog.TryGetWeapon(eq._equipmentType, out WeaponDef def)) return;

		IntPtr wPtr = ((Il2CppObjectBase)w).Pointer;
		WeaponFiringState state = ModRuntimeState.GetOrCreateWeaponState(wPtr);
		string sb = def.SpecialBehavior ?? string.Empty;
		CharacterController wielder = SquadSystemPatches.TryGetWeaponOrigin(w, out Vector3 wPos, out CharacterController mappedWielder) ? mappedWielder : owner;

		if (string.Equals(sb, "slewed_aim", StringComparison.OrdinalIgnoreCase))
		{
			Vector2 aim = GetWeaponFacing(w);
			float targetAngle = Mathf.Atan2(aim.y, aim.x) * 57.29578f;
			state.FiringAngleDegrees = Mathf.MoveTowardsAngle(state.FiringAngleDegrees, targetAngle, 400f * dt);
		}
		else if (string.Equals(sb, "dual_nozzle_flame", StringComparison.OrdinalIgnoreCase))
		{
			UpdateDualNozzleRig(w, def, wielder, state, dt);
		}
		else if (string.Equals(sb, "directional_shield", StringComparison.OrdinalIgnoreCase))
		{
			UpdateDirectionalShieldRig(w, def, wielder, state);
		}
		else if (string.Equals(sb, "overheat_cannon", StringComparison.OrdinalIgnoreCase))
		{
			if (state.SpinHeat > 0f)
			{
				state.SpinHeat = Math.Max(0f, state.SpinHeat - dt * 0.25f);
				if (state.SpinHeat > 0.65f && Time.unscaledTime - state.LastSmokeTime > 0.25f)
				{
					state.LastSmokeTime = Time.unscaledTime;
					string smokeSp = def.GetVfx("smoke", "Flame1.png");
					StatusEffectPatches.SpawnHitVfx(smokeSp, new Vector2(wPos.x, wPos.y + 0.35f), 0.55f, new Color(0.85f, 0.85f, 0.88f, 0.55f), additive: false);
				}
			}
		}
	}

	private static void UpdateDualNozzleRig(Weapon weapon, WeaponDef def, CharacterController owner, WeaponFiringState state, float dt)
	{
		try
		{
			if ((Object)(object)state.NozzleRigRoot == (Object)null)
			{
				state.NozzleRigRoot = new GameObject("IMP_DualNozzleRig");
				state.NozzleRigRoot.transform.SetParent(((Component)owner).transform, false);
				state.NozzleRigRoot.transform.localPosition = new Vector3(0f, ModConstants.YOriginOffset, 0f);

				Material addMat = ModAssets.GetVfxMaterial(additive: true);
				Material alphaMat = ModAssets.GetAlphaSpriteMaterial();
				string flameSp = def.GetVfx("nozzleFlame", def.ProjectileSprite);
				string exhaustSp = def.GetVfx("nozzleExhaust");
				string glowSp = def.GetVfx("nozzleGlow");

				state.ContainerLeft = new GameObject("NozzleLeft").transform;
				state.ContainerLeft.SetParent(state.NozzleRigRoot.transform, false);
				state.ContainerRight = new GameObject("NozzleRight").transform;
				state.ContainerRight.SetParent(state.NozzleRigRoot.transform, false);

				BuildNozzleLayers(state.ContainerLeft, state.LeftRenderers, flameSp, exhaustSp, glowSp, addMat, alphaMat);
				BuildNozzleLayers(state.ContainerRight, state.RightRenderers, flameSp, exhaustSp, glowSp, addMat, alphaMat);
			}

			state.SweepTimer += dt * 4.2f;
			float sweep = Mathf.Sin(state.SweepTimer) * 32f;
			Vector2 facing = GetWeaponFacing(weapon);
			float baseAngle = Mathf.Atan2(facing.y, facing.x) * 57.29578f;
			if ((Object)(object)state.ContainerLeft != (Object)null)
			{
				state.ContainerLeft.localRotation = Quaternion.Euler(0f, 0f, baseAngle + sweep);
			}
			if ((Object)(object)state.ContainerRight != (Object)null)
			{
				state.ContainerRight.localRotation = Quaternion.Euler(0f, 0f, baseAngle + 180f - sweep);
			}

			int tick = (int)(Time.unscaledTime * 16f);
			AnimateNozzleList(state.LeftRenderers, def, tick);
			AnimateNozzleList(state.RightRenderers, def, tick + 1);
		}
		catch
		{
		}
	}

	private static void BuildNozzleLayers(Transform parent, List<SpriteRenderer> outList, string flameSp, string exhaustSp, string glowSp, Material addMat, Material alphaMat)
	{
		outList.Clear();
		outList.Add(MakeChildRenderer(parent, "Flame", flameSp, new Vector3(0.42f, 0f, 0f), 10, new Color(1f, 0.72f, 0.28f, 0.85f), addMat));
		if (!string.IsNullOrEmpty(exhaustSp))
		{
			outList.Add(MakeChildRenderer(parent, "Exhaust", exhaustSp, new Vector3(0.18f, 0f, 0f), 12, new Color(1f, 1f, 1f, 0.90f), alphaMat));
		}
		if (!string.IsNullOrEmpty(glowSp))
		{
			outList.Add(MakeChildRenderer(parent, "Glow", glowSp, new Vector3(0.32f, 0f, 0f), 13, new Color(1f, 0.68f, 0.22f, 0.45f), addMat));
		}
	}

	private static void AnimateNozzleList(List<SpriteRenderer> list, WeaponDef def, int tick)
	{
		if (list == null || list.Count == 0) return;
		SetAnimFrame(list[0], def.GetVfx("nozzleFlame", def.ProjectileSprite), tick);
		if (list.Count > 1) SetAnimFrame(list[1], def.GetVfx("nozzleExhaust"), tick);
		if (list.Count > 2) SetAnimFrame(list[2], def.GetVfx("nozzleGlow"), tick);
	}

	private static void UpdateDirectionalShieldRig(Weapon weapon, WeaponDef def, CharacterController owner, WeaponFiringState state)
	{
		try
		{
			if ((Object)(object)state.NozzleRigRoot == (Object)null)
			{
				string shieldSprite = def.GetVfx("shield");
				if (string.IsNullOrEmpty(shieldSprite)) return;
				Sprite sp = ModAssets.GetCachedSprite(shieldSprite);
				if ((Object)(object)sp == (Object)null) return;

				state.NozzleRigRoot = new GameObject("IMP_DirectionalShield");
				state.NozzleRigRoot.transform.SetParent(((Component)owner).transform, false);
				SpriteRenderer sr = state.NozzleRigRoot.AddComponent<SpriteRenderer>();
				sr.sprite = sp;
				Material m = ModAssets.GetAlphaSpriteMaterial();
				if ((Object)(object)m != (Object)null) ((Renderer)sr).sharedMaterial = m;
				((Renderer)sr).sortingOrder = 14;
				float s = ModAssets.GetNormalizedSpriteScale(sp, 0.65f, 0.35f, 1.4f);
				state.NozzleRigRoot.transform.localScale = new Vector3(s, s, 1f);
			}
			Vector2 aim = GetWeaponFacing(weapon);
			state.NozzleRigRoot.transform.localPosition = new Vector3(aim.x * 0.42f, ModConstants.YOriginOffset + aim.y * 0.42f, 0f);
		}
		catch
		{
		}
	}

	// =========================================================================
	// 4. Secondary Power, Squad Follower LevelUp, & Weapon Power Scaling
	// =========================================================================

	internal static void Weapon_SecondaryPPower_Postfix(Weapon __instance, ref float __result)
	{
		if ((Object)(object)__instance == (Object)null) return;
		CharacterController owner = ((Equipment)__instance).Owner;
		if ((Object)(object)owner == (Object)null) return;
		IntPtr ownerPtr = ((Il2CppObjectBase)owner).Pointer;
		if (ModRuntimeState.HealingPowerStacks.TryGetValue(ownerPtr, out float stacks) && stacks > 0f)
		{
			__result += stacks;
		}
	}

	[HarmonyPatch(typeof(Weapon), "PPower")]
	[HarmonyPostfix]
	private static void Weapon_PPower_Postfix(Weapon __instance, ref float __result)
	{
		if ((Object)(object)__instance == (Object)null) return;
		CharacterController owner = ((Equipment)__instance).Owner;
		if ((Object)(object)owner == (Object)null) return;
		IntPtr ownerPtr = ((Il2CppObjectBase)owner).Pointer;
		float now = Time.unscaledTime;
		if (ModRuntimeState.BlessedUntil.TryGetValue(ownerPtr, out float bUntil) && now < bUntil)
		{
			__result *= 1.25f;
		}
		if (ModRuntimeState.HealingPowerStacks.TryGetValue(ownerPtr, out float stacks) && stacks > 0f &&
			((Equipment)__instance)._equipmentType == ModConstants.EvolvedAuraWeaponId)
		{
			__result *= (1f + Math.Min(1.5f, stacks));
		}
	}

	internal static void Weapon_LevelUp_Postfix(Weapon __instance)
	{
		if ((Object)(object)__instance == (Object)null) return;
		WeaponType wt = ((Equipment)__instance)._equipmentType;
		if (!ModContentCatalog.TryGetWeapon(wt, out WeaponDef wdef)) return;
		if (wdef.SpawnFollowerLevels == null || wdef.SpawnFollowerLevels.Count == 0) return;

		int lv = ((Equipment)__instance).Level;
		if (!wdef.SpawnFollowerLevels.Contains(lv)) return;

		CharacterController owner = ((Equipment)__instance).Owner;
		if ((Object)(object)owner == (Object)null || owner.IsDead) return;
		IntPtr ownerPtr = ((Il2CppObjectBase)owner).Pointer;

		if (!ModRuntimeState.SquadSpawnedLevels.TryGetValue(ownerPtr, out HashSet<int> done))
		{
			done = new HashSet<int>();
			ModRuntimeState.SquadSpawnedLevels[ownerPtr] = done;
		}
		if (!done.Add(lv)) return;

		string followerKey = !string.IsNullOrEmpty(wdef.SpawnFollowerCharKey) ? wdef.SpawnFollowerCharKey : string.Empty;
		if (!string.IsNullOrEmpty(followerKey))
		{
			SpawnSquadFollower(__instance, owner, ownerPtr, lv, followerKey);
		}
	}

	private static void SpawnSquadFollower(Weapon rootWeapon, CharacterController owner, IntPtr ownerPtr, int level, string followerKey)
	{
		try
		{
			if ((Object)(object)rootWeapon == (Object)null || (Object)(object)owner == (Object)null || owner.IsDead) return;
			if (ModRuntimeState.SpawnedFollowerPointers.Contains(ownerPtr)) return;
			GameManager gm = rootWeapon._gameMan ?? owner._gameManager;
			if ((Object)(object)gm == (Object)null) return;
			if (!ModContentCatalog.TryGetCharacterByKey(followerKey, out CharacterDef cdef)) return;

			if (!ModRuntimeState.SquadFollowers.TryGetValue(ownerPtr, out List<CharacterController> realSquad))
			{
				realSquad = new List<CharacterController>();
				ModRuntimeState.SquadFollowers[ownerPtr] = realSquad;
			}
			if (realSquad.Count >= 4) return;

			// Prefer spawning a real invincible Conga follower so reinforcement units walk & animate natively.
			CharacterController follower = gm.AddFollower((CharacterType)cdef.FallbackCharId, owner, AIType.Conga, false, 0, false);
			if ((Object)(object)follower != (Object)null)
			{
				ModRuntimeState.SpawnedFollowerPointers.Add(((Il2CppObjectBase)follower).Pointer);
				realSquad.Add(follower);
				if (cdef.StartingWeaponId != 0)
				{
					try { gm.AddWeapon((WeaponType)cdef.StartingWeaponId, follower); } catch { }
				}
				MelonLogger.Msg($"[IMP] Squad Lv{level}: spawned invincible follower #{realSquad.Count} ({followerKey}).");
				return;
			}

			// Fallback sprite follower if AddFollower was unavailable.
			if (!ModRuntimeState.SquadFollowerTransforms.TryGetValue(ownerPtr, out List<Transform> squad))
			{
				squad = new List<Transform>();
				ModRuntimeState.SquadFollowerTransforms[ownerPtr] = squad;
			}
			if (squad.Count >= 4) return;

			GameObject fgo = new GameObject($"IMP_Follower_{squad.Count + 1}");
			Vector3 opos = ((Component)owner).transform.position;
			float angle = (squad.Count * 90f + 45f) * 0.017453292f;
			fgo.transform.position = new Vector3(opos.x + Mathf.Cos(angle) * 0.85f, opos.y + Mathf.Sin(angle) * 0.85f, 0f);

			SpriteRenderer sr = fgo.AddComponent<SpriteRenderer>();
			Sprite sp = ModAssets.GetCachedSprite(cdef.SpriteName);
			if ((Object)(object)sp != (Object)null)
			{
				sr.sprite = sp;
				float sc = ModAssets.GetNormalizedSpriteScale(sp, 0.75f, 0.35f, 1.5f);
				fgo.transform.localScale = new Vector3(sc, sc, 1f);
			}
			Material mat = ModAssets.GetAlphaSpriteMaterial();
			if ((Object)(object)mat != (Object)null) ((Renderer)sr).sharedMaterial = mat;
			((Renderer)sr).sortingOrder = 5;
			squad.Add(fgo.transform);
			MelonLogger.Msg($"[IMP] Squad Lv{level}: spawned fallback follower #{squad.Count} ({followerKey}).");
		}
		catch
		{
		}
	}

	// =========================================================================
	// 5. Weapon Fire & Projectile Styling Hooks
	// =========================================================================

	internal static bool Weapon_Fire_Bool_Prefix(Weapon __instance)
	{
		if ((Object)(object)__instance == (Object)null) return true;
		if (WeaponEngine.ImpWeaponEngine.TryHandleFirePrefix(__instance)) return false;
		WeaponType wt = ((Equipment)__instance)._equipmentType;
		if (!ModContentCatalog.TryGetWeapon(wt, out WeaponDef def)) return true;

		try
		{
			if (!string.IsNullOrEmpty(def.AudioClip))
			{
				SoundPatches.PlayWeaponClip(def.AudioClip, 0.72f);
			}

			IntPtr wPtr = ((Il2CppObjectBase)__instance).Pointer;
			WeaponFiringState state = ModRuntimeState.GetOrCreateWeaponState(wPtr);
			state.ComboStep = (state.ComboStep + 1) % 4;
			state.VolleyCount++;
			if (string.Equals(def.SpecialBehavior, "overheat_cannon", StringComparison.OrdinalIgnoreCase))
			{
				state.SpinHeat = Math.Min(1f, state.SpinHeat + 0.14f);
			}
		}
		catch
		{
		}
		return true;
	}

	internal static void Weapon_Fire_Bool_Postfix(Weapon __instance)
	{
		if ((Object)(object)__instance == (Object)null) return;
		WeaponType wt = ((Equipment)__instance)._equipmentType;
		if (!ModContentCatalog.TryGetWeapon(wt, out WeaponDef def)) return;

		CharacterController owner = ((Equipment)__instance).Owner;
		if ((Object)(object)owner == (Object)null || owner.IsDead) return;

		try
		{
			IntPtr wPtr = ((Il2CppObjectBase)__instance).Pointer;
			WeaponFiringState state = ModRuntimeState.GetOrCreateWeaponState(wPtr);
			Vector3 opos = SquadSystemPatches.TryGetWeaponOrigin(__instance, out Vector3 wielderPos, out _)
				? wielderPos
				: ((Component)owner).transform.position;
			Vector2 origin = new Vector2(opos.x, opos.y + ModConstants.YOriginOffset);
			Vector2 aim = GetWeaponFacing(__instance);
			float area = Math.Max(0.5f, __instance.PArea());
			float dmg = Math.Max(2f, __instance.PPower() * 8f);

			string muzzleSp = def.GetVfx("muzzleFlash");
			if (!string.IsNullOrEmpty(muzzleSp))
			{
				Vector2 mPos = origin + aim * (0.45f * area);
				StatusEffectPatches.SpawnHitVfx(muzzleSp, mPos, 0.7f * area, Color.white, additive: true);
			}

			string arch = def.Archetype ?? string.Empty;
			if (string.Equals(arch, "ChainLightning", StringComparison.OrdinalIgnoreCase))
			{
				FireChainLightning(__instance, def, origin, area, dmg);
			}
			else if (string.Equals(arch, "GroundZone", StringComparison.OrdinalIgnoreCase))
			{
				Vector2 targetPos = FindNearestEnemyPos(origin, 7.5f, origin + aim * 2.5f);
				float radius = (def.GroundZoneRadius > 0f ? def.GroundZoneRadius : 1.4f) * area;
				float durMs = def.GroundZoneDurationMs > 0f ? def.GroundZoneDurationMs : 2400f;
				string zoneSp = def.GetVfx("zoneFx", def.ProjectileSprite);
				StatusEffectPatches.SpawnGroundZone(__instance, targetPos, radius, durMs, dmg * 0.55f, (HitVfxType)def.HitVfxType, zoneSp, def.GetVfx("underDecal"), def.StatusEffectKind);
			}
			else if (string.Equals(arch, "DropStrike", StringComparison.OrdinalIgnoreCase))
			{
				FireDropStrike(__instance, def, origin, aim, area, dmg);
			}
			else if (string.Equals(arch, "AreaPulse", StringComparison.OrdinalIgnoreCase))
			{
				float radius = (def.GroundZoneRadius > 0f ? def.GroundZoneRadius : 2.1f) * area;
				StatusEffectPatches.TriggerRadialBurstAt(__instance, origin, radius, dmg, (HitVfxType)def.HitVfxType, 1.0f, def.ExplosionSprite, def.ExplosionAudioClip, tweenScale: true);
			}
			else if (string.Equals(arch, "Boomerang", StringComparison.OrdinalIgnoreCase) &&
					 string.Equals(def.SpecialBehavior, "tether_grapple", StringComparison.OrdinalIgnoreCase))
			{
				PullActiveMistZonesToward(origin, 4.5f * area);
			}
		}
		catch
		{
		}
	}

	private static void FireChainLightning(Weapon weapon, WeaponDef def, Vector2 origin, float area, float dmg)
	{
		int hops = Math.Max(2, def.ChainTargets > 0 ? def.ChainTargets : 4);
		float range = Math.Max(2.5f, def.ChainRange > 0f ? def.ChainRange : 5.5f) * area;
		float r2 = range * range;
		Il2CppArrayBase<EnemyController> enemies = ModRuntimeState.GetActiveEnemies();
		if (enemies == null || enemies.Length == 0) return;

		HashSet<IntPtr> hit = new HashSet<IntPtr>();
		Vector2 cur = origin;
		WeaponType wt = ((Equipment)weapon)._equipmentType;

		for (int h = 0; h < hops; h++)
		{
			EnemyController best = null;
			float bestD2 = r2;
			foreach (EnemyController e in enemies)
			{
				if ((Object)(object)e == (Object)null || e.IsUnitDead()) continue;
				if (hit.Contains(((Il2CppObjectBase)e).Pointer)) continue;
				Vector3 p = ((Component)e).transform.position;
				float dx = p.x - cur.x;
				float dy = p.y - cur.y;
				float d2 = dx * dx + dy * dy;
				if (d2 < bestD2)
				{
					bestD2 = d2;
					best = e;
				}
			}
			if ((Object)(object)best == (Object)null) break;
			hit.Add(((Il2CppObjectBase)best).Pointer);
			Vector3 bp = ((Component)best).transform.position;
			Vector2 next = new Vector2(bp.x, bp.y + 0.1f);
			SpawnLightningSegment(cur, next, def);
			best.GetDamaged(dmg, (HitVfxType)def.HitVfxType, 0.25f, wt, true);
			StatusEffectPatches.ApplyStatusByKind(weapon, best, def, dmg);
			cur = next;
		}
	}

	private static void SpawnLightningSegment(Vector2 a, Vector2 b, WeaponDef def)
	{
		try
		{
			GameObject go = new GameObject("IMP_LightningArc");
			LineRenderer lr = go.AddComponent<LineRenderer>();
			lr.positionCount = 4;
			lr.startWidth = 0.14f;
			lr.endWidth = 0.08f;
			Material mat = ModAssets.GetSharedBundleMaterial(def.GetMat("trail"), ModAssets.GetVfxMaterial(additive: true));
			if ((Object)(object)mat != (Object)null) ((Renderer)lr).sharedMaterial = mat;
			((Renderer)lr).sortingOrder = 14;
			lr.startColor = new Color(0.55f, 0.88f, 1f, 0.95f);
			lr.endColor = new Color(0.95f, 0.98f, 1f, 0.75f);

			Vector2 mid1 = Vector2.Lerp(a, b, 0.33f) + new Vector2(Random.Range(-0.18f, 0.18f), Random.Range(-0.18f, 0.18f));
			Vector2 mid2 = Vector2.Lerp(a, b, 0.66f) + new Vector2(Random.Range(-0.18f, 0.18f), Random.Range(-0.18f, 0.18f));
			lr.SetPosition(0, new Vector3(a.x, a.y, 0f));
			lr.SetPosition(1, new Vector3(mid1.x, mid1.y, 0f));
			lr.SetPosition(2, new Vector3(mid2.x, mid2.y, 0f));
			lr.SetPosition(3, new Vector3(b.x, b.y, 0f));
			Object.Destroy((Object)(object)go, 0.14f);
		}
		catch
		{
		}
	}

	private static void FireDropStrike(Weapon weapon, WeaponDef def, Vector2 origin, Vector2 aim, float area, float dmg)
	{
		Vector2 targetPos = FindNearestEnemyPos(origin, 8.5f, origin + aim * 3.0f);
		string reticleSp = def.GetVfx("reticle");
		if (!string.IsNullOrEmpty(reticleSp))
		{
			StatusEffectPatches.SpawnHitVfx(reticleSp, targetPos, 0.95f * area, new Color(1f, 0.28f, 0.22f, 0.9f), additive: true);
		}

		// Optional compiled shader charge/ray rig (driven purely by local weapons.json bindings)
		if (!string.IsNullOrEmpty(def.GetVfx("rigGlow")) || !string.IsNullOrEmpty(def.GetMat("rigGlow")))
		{
			SpawnShaderChargeRig(def, targetPos, area);
		}

		TimerHelper.RegisterMillis(280f, (Il2CppSystem.Action)(System.Action)delegate
		{
			try
			{
				if ((Object)(object)weapon == (Object)null) return;
				float radius = (def.ExplosionRadius > 0f ? def.ExplosionRadius : 1.8f) * area;
				StatusEffectPatches.TriggerRadialBurstAt(weapon, targetPos, radius, dmg * 1.5f, (HitVfxType)def.HitVfxType, 1.2f, def.ExplosionSprite, def.ExplosionAudioClip, tweenScale: true);

				string crackA = def.GetVfx("crackA");
				if (!string.IsNullOrEmpty(crackA))
				{
					StatusEffectPatches.SpawnGroundZone(weapon, targetPos, 1.5f * area, 2000f, Math.Max(4f, dmg * 0.5f), (HitVfxType)def.HitVfxType, crackA, def.GetVfx("underDecal"));
					string crackB = def.GetVfx("crackB");
					string crackC = def.GetVfx("crackC");
					if (!string.IsNullOrEmpty(crackB)) StatusEffectPatches.SpawnTransientVfx(crackB, new Vector2(targetPos.x + 0.55f * area, targetPos.y + 0.35f * area), 0.85f * area, tweenScale: false, sortingOrder: -1);
					if (!string.IsNullOrEmpty(crackC)) StatusEffectPatches.SpawnTransientVfx(crackC, new Vector2(targetPos.x - 0.55f * area, targetPos.y - 0.35f * area), 0.85f * area, tweenScale: false, sortingOrder: -1);
				}
			}
			catch
			{
			}
		}, (Il2CppSystem.Action<float>)null, false, false, (MonoBehaviour)(object)weapon, 0, false);
	}

	private static void SpawnShaderChargeRig(WeaponDef def, Vector2 targetPos, float area)
	{
		try
		{
			Sprite glowSp = ModAssets.GetCachedSprite(def.GetVfx("rigGlow"));
			Sprite beamSp = ModAssets.GetCachedSprite(def.GetVfx("rigBeam"));
			if ((Object)(object)glowSp == (Object)null && (Object)(object)beamSp == (Object)null) return;

			GameObject rig = new GameObject("IMP_ShaderChargeRig");
			rig.transform.position = new Vector3(targetPos.x, targetPos.y, 0f);
			Material fallbackAdd = ModAssets.GetVfxMaterial(additive: true);

			Material glowMat = ModAssets.CreateBundleMaterial(def.GetMat("rigGlow"), fallbackAdd);
			if ((Object)(object)glowSp != (Object)null)
			{
				GameObject ggo = new GameObject("ChargeGlow");
				ggo.transform.SetParent(rig.transform, false);
				float gs = ModAssets.GetNormalizedSpriteScale(glowSp, 1.6f * area, 0.4f, 2.8f);
				ggo.transform.localScale = new Vector3(gs, gs, 1f);
				SpriteRenderer gsr = ggo.AddComponent<SpriteRenderer>();
				gsr.sprite = glowSp;
				if ((Object)(object)glowMat != (Object)null) ((Renderer)gsr).sharedMaterial = glowMat;
				((Renderer)gsr).sortingOrder = 11;
			}

			List<Material> rayMats = new List<Material>();
			if ((Object)(object)beamSp != (Object)null)
			{
				for (int i = 0; i < 3; i++)
				{
					GameObject rgo = new GameObject($"Ray_{i}");
					rgo.transform.SetParent(rig.transform, false);
					rgo.transform.localRotation = Quaternion.Euler(0f, 0f, i * 60f);
					float rs = ModAssets.GetNormalizedSpriteScale(beamSp, 2.2f * area, 0.4f, 3.2f);
					rgo.transform.localScale = new Vector3(rs, rs, 1f);
					SpriteRenderer rsr = rgo.AddComponent<SpriteRenderer>();
					rsr.sprite = beamSp;
					Material rMat = ModAssets.CreateBundleMaterial(def.GetMat("rigRay"), fallbackAdd);
					if ((Object)(object)rMat != (Object)null)
					{
						((Renderer)rsr).sharedMaterial = rMat;
						try { rMat.SetFloat("_Index", i); } catch { }
						rayMats.Add(rMat);
					}
					((Renderer)rsr).sortingOrder = 12;
				}
			}

			int step = 0;
			TimerHelper.RegisterMillis(35f, (Il2CppSystem.Action)(System.Action)delegate
			{
				try
				{
					if ((Object)(object)rig == (Object)null) return;
					step++;
					float t = Mathf.Clamp01(step / 12f);
					rig.transform.Rotate(0f, 0f, 9f);
					if ((Object)(object)glowMat != (Object)null)
					{
						try { glowMat.SetFloat("_ChargeUp", t); } catch { }
					}
					foreach (Material rm in rayMats)
					{
						try { rm.SetFloat("_Alpha", 1f - t * 0.7f); } catch { }
					}
					if (step >= 12) Object.Destroy((Object)(object)rig);
				}
				catch
				{
				}
			}, (Il2CppSystem.Action<float>)null, false, false, (MonoBehaviour)null, 12, false);
			Object.Destroy((Object)(object)rig, 0.55f);
		}
		catch
		{
		}
	}

	private static void PullActiveMistZonesToward(Vector2 target, float radius)
	{
		float r2 = radius * radius;
		for (int i = ModRuntimeState.ActiveGhostClouds.Count - 1; i >= 0; i--)
		{
			Transform tr = ModRuntimeState.ActiveGhostClouds[i];
			if ((Object)(object)tr == (Object)null)
			{
				ModRuntimeState.ActiveGhostClouds.RemoveAt(i);
				continue;
			}
			Vector3 p = tr.position;
			float dx = target.x - p.x;
			float dy = target.y - p.y;
			if (dx * dx + dy * dy <= r2)
			{
				tr.position = new Vector3(Mathf.Lerp(p.x, target.x, 0.35f), Mathf.Lerp(p.y, target.y, 0.35f), p.z);
			}
		}
	}

	internal static void Proj_Init_Prefix()
	{
	}

	internal static void Proj_Init_Postfix(Projectile __instance)
	{
		if ((Object)(object)__instance == (Object)null) return;
		try
		{
			Weapon w = __instance.Weapon;
			if ((Object)(object)w == (Object)null) return;
			WeaponType wt = ((Equipment)w)._equipmentType;
			if (!ModContentCatalog.TryGetWeapon(wt, out WeaponDef def)) return;

			// Keyword Squad System: shift projectile spawn origin from the player to the assigned squad follower while preserving local offsets.
			if (SquadSystemPatches.TryGetMappedFollower(w, out CharacterController squadFollower))
			{
				Transform projTr = ((Component)__instance).transform;
				Vector3 followerPos = ((Component)squadFollower).transform.position;
				CharacterController wOwner = ((Equipment)w).Owner;
				if ((Object)(object)wOwner != (Object)null)
				{
					Vector3 delta = projTr.position - ((Component)wOwner).transform.position;
					projTr.position = followerPos + delta;
				}
				else
				{
					projTr.position = new Vector3(followerPos.x, followerPos.y + ModConstants.YOriginOffset, projTr.position.z);
				}
			}

			string spriteKey = def.ProjectileSprite;
			if (string.IsNullOrEmpty(spriteKey)) return;

			List<Sprite> frames = ModAssets.GetAnimationFrames(spriteKey);
			if (frames == null || frames.Count == 0) return;

			SpriteRenderer sr = ((Component)__instance).GetComponentInChildren<SpriteRenderer>();
			if ((Object)(object)sr == (Object)null) return;

			sr.sprite = frames[0];
			string arch = def.Archetype ?? string.Empty;
			bool isBeamOrFlame =
				string.Equals(arch, "ThermalBeam", StringComparison.OrdinalIgnoreCase) ||
				string.Equals(arch, "FlameStream", StringComparison.OrdinalIgnoreCase) ||
				string.Equals(arch, "LaserBeam", StringComparison.OrdinalIgnoreCase) ||
				string.Equals(arch, "ChainLightning", StringComparison.OrdinalIgnoreCase);

			Material mat = isBeamOrFlame ? ModAssets.GetVfxMaterial(additive: true) : ModAssets.GetAlphaSpriteMaterial();
			if ((Object)(object)mat != (Object)null) ((Renderer)sr).sharedMaterial = mat;

			float desiredWorldSize = string.Equals(arch, "MeleeSweep", StringComparison.OrdinalIgnoreCase)
				? 1.55f
				: (isBeamOrFlame ? 1.25f : 0.78f);
			float normScale = ModAssets.GetNormalizedSpriteScale(frames, desiredWorldSize, 0.35f, 2.2f);
			((Component)sr).transform.localScale = new Vector3(normScale, normScale, 1f);

			// Optional shader-backed projectile trail
			string trailMat = def.GetMat("trail");
			if (!string.IsNullOrEmpty(trailMat))
			{
				AttachProjectileTrail(((Component)__instance).gameObject, trailMat);
			}
		}
		catch
		{
		}
	}

	private static void AttachProjectileTrail(GameObject projGo, string trailMatName)
	{
		try
		{
			TrailRenderer tr = projGo.GetComponent<TrailRenderer>();
			if ((Object)(object)tr == (Object)null)
			{
				tr = projGo.AddComponent<TrailRenderer>();
				tr.time = 0.16f;
				tr.startWidth = 0.18f;
				tr.endWidth = 0.02f;
				((Renderer)tr).sortingOrder = 9;
			}
			Material mat = ModAssets.GetSharedBundleMaterial(trailMatName, ModAssets.GetVfxMaterial(additive: true));
			if ((Object)(object)mat != (Object)null) ((Renderer)tr).sharedMaterial = mat;
		}
		catch
		{
		}
	}

	// =========================================================================
	// 6. Aura Field Visual Rigs (GarlicWeapon Hooks)
	// =========================================================================

	[HarmonyPatch(typeof(GarlicWeapon), "InitWeapon")]
	[HarmonyPostfix]
	private static void GarlicWeapon_InitWeapon_Postfix(GarlicWeapon __instance)
	{
		if ((Object)(object)__instance == (Object)null) return;
		if (WeaponEngine.ImpWeaponEngine.IsHandledAura((int)((Equipment)__instance)._equipmentType))
		{
			if ((Object)(object)__instance._Renderer != (Object)null) ((Renderer)__instance._Renderer).enabled = false;
			return;
		}
		WeaponType wt = ((Equipment)__instance)._equipmentType;
		if (!ModContentCatalog.TryGetWeapon(wt, out WeaponDef def)) return;
		EnsureAuraVisualRig(__instance, def);
	}

	[HarmonyPatch(typeof(GarlicWeapon), "InternalUpdate")]
	[HarmonyPrefix]
	private static bool GarlicWeapon_InternalUpdate_Prefix(GarlicWeapon __instance)
	{
		if ((Object)(object)__instance != (Object)null && WeaponEngine.ImpWeaponEngine.IsHandledAura((int)((Equipment)__instance)._equipmentType)) return false;
		return true;
	}

	[HarmonyPatch(typeof(GarlicWeapon), "InternalUpdate")]
	[HarmonyPostfix]
	private static void GarlicWeapon_InternalUpdate_Postfix(GarlicWeapon __instance)
	{
		if ((Object)(object)__instance == (Object)null) return;
		WeaponType wt = ((Equipment)__instance)._equipmentType;
		if (!ModContentCatalog.TryGetWeapon(wt, out WeaponDef def)) return;

		IntPtr wPtr = ((Il2CppObjectBase)__instance).Pointer;
		if (!ModRuntimeState.AuraStates.TryGetValue(wPtr, out AuraVisualState state) || (Object)(object)state.Root == (Object)null)
		{
			state = EnsureAuraVisualRig(__instance, def);
		}
		if (state == null || (Object)(object)state.Root == (Object)null) return;

		try
		{
			if (!SquadSystemPatches.TryGetWeaponOrigin((Weapon)__instance, out Vector3 op, out _)) return;
			state.Root.transform.position = new Vector3(op.x, op.y + ModConstants.YOriginOffset, 0f);
			float area = Math.Max(0.5f, ((Weapon)__instance).PArea());
			state.Root.transform.localScale = new Vector3(area, area, 1f);

			float now = Time.unscaledTime;
			int tick = (int)(now * 10f);
			if (state.BaseAnimFrames != null && state.BaseAnimFrames.Count > 1 && (Object)(object)state.BaseAura != (Object)null)
			{
				state.BaseAura.sprite = state.BaseAnimFrames[tick % state.BaseAnimFrames.Count];
			}
			if (state.TopAnimFrames != null && state.TopAnimFrames.Count > 1 && (Object)(object)state.TopAnimLayer != (Object)null)
			{
				state.TopAnimLayer.sprite = state.TopAnimFrames[tick % state.TopAnimFrames.Count];
			}
			if (state.ShieldAnimFrames != null && state.ShieldAnimFrames.Count > 1 && (Object)(object)state.PlayerShieldLayer != (Object)null)
			{
				state.PlayerShieldLayer.sprite = state.ShieldAnimFrames[tick % state.ShieldAnimFrames.Count];
			}
			if ((Object)(object)state.CircleAura != (Object)null)
			{
				((Component)state.CircleAura).transform.Rotate(0f, 0f, 22f * Time.deltaTime);
			}
			if ((Object)(object)state.LightrayLayer != (Object)null)
			{
				((Component)state.LightrayLayer).transform.Rotate(0f, 0f, -15f * Time.deltaTime);
			}

			string emberSp = def.GetVfx("auraEmber");
			if (!string.IsNullOrEmpty(emberSp) && now - state.LastEmberTime >= 0.28f)
			{
				state.LastEmberTime = now;
				_emberFrameIdx = (_emberFrameIdx % 4) + 1;
				float ang = Random.Range(0f, 6.2831855f);
				float rad = Random.Range(0.25f, 1.1f) * area;
				Vector2 pos = new Vector2(op.x + Mathf.Cos(ang) * rad, op.y + Mathf.Sin(ang) * rad);
				StatusEffectPatches.SpawnRisingEmber(emberSp, pos, state.IsEvolved ? 0.95f : 0.75f, new Color(1f, 0.72f, 0.25f, 0.85f));
			}
		}
		catch
		{
		}
	}

	private static AuraVisualState EnsureAuraVisualRig(GarlicWeapon weapon, WeaponDef def)
	{
		IntPtr wPtr = ((Il2CppObjectBase)weapon).Pointer;
		try
		{
			GameObject root = new GameObject("IMP_AuraRoot");
			Material addMat = ModAssets.GetVfxMaterial(additive: true);
			Material alphaMat = ModAssets.GetAlphaSpriteMaterial();
			AuraVisualState state = new AuraVisualState
			{
				Weapon = weapon,
				Def = def,
				Root = root,
				IsEvolved = def.IsEvolution
			};

			string baseKey = !string.IsNullOrEmpty(def.AuraBaseSprite) ? def.AuraBaseSprite : def.ProjectileSprite;
			string pulseKey = def.AuraPulseSprite;
			string circleKey = def.AuraCircleSprite;

			if (!string.IsNullOrEmpty(baseKey))
			{
				state.BaseAura = MakeChildRenderer(root.transform, "BaseAura", baseKey, Vector3.zero, -1002, new Color(1f, 0.85f, 0.55f, 0.45f), addMat);
				state.BaseAnimFrames = ModAssets.GetAnimationFrames(baseKey);
			}
			if (!string.IsNullOrEmpty(pulseKey))
			{
				state.PulseAura = MakeChildRenderer(root.transform, "PulseRing", pulseKey, Vector3.zero, -1001, new Color(1f, 0.9f, 0.65f, 0.35f), addMat);
			}
			if (!string.IsNullOrEmpty(circleKey))
			{
				Material groundMat = ModAssets.GetSharedBundleMaterial(def.GetMat("auraGround"), addMat);
				state.CircleAura = MakeChildRenderer(root.transform, "CircleRing", circleKey, Vector3.zero, -1004, new Color(1f, 0.72f, 0.28f, 0.38f), groundMat);
			}
			string backKey = def.GetVfx("auraBack");
			if (!string.IsNullOrEmpty(backKey))
			{
				state.BackDisc = MakeChildRenderer(root.transform, "BackDisc", backKey, Vector3.zero, -1005, new Color(0f, 0f, 0f, 0.24f), alphaMat);
			}
			string topKey = def.GetVfx("auraTop");
			if (!string.IsNullOrEmpty(topKey))
			{
				state.TopAnimLayer = MakeChildRenderer(root.transform, "TopAnim", topKey, Vector3.zero, 11, new Color(1f, 0.75f, 0.32f, 0.48f), addMat);
				state.TopAnimFrames = ModAssets.GetAnimationFrames(topKey);
			}
			string rayKey = def.GetVfx("auraLightray");
			if (!string.IsNullOrEmpty(rayKey))
			{
				state.LightrayLayer = MakeChildRenderer(root.transform, "Lightrays", rayKey, Vector3.zero, 12, new Color(1f, 0.85f, 0.42f, 0.35f), addMat);
			}
			string shieldKey = def.GetVfx("playerShield");
			if (!string.IsNullOrEmpty(shieldKey))
			{
				state.PlayerShieldLayer = MakeChildRenderer(root.transform, "PlayerShield", shieldKey, Vector3.zero, 13, new Color(0.85f, 0.95f, 1f, 0.72f), addMat);
				state.ShieldAnimFrames = ModAssets.GetAnimationFrames(shieldKey);
			}

			ModRuntimeState.AuraStates[wPtr] = state;
			return state;
		}
		catch
		{
			return null;
		}
	}

	// =========================================================================
	// 7. On-Hit Damage Modifiers, Explosions, Status Effects & Retaliation
	// =========================================================================

	[HarmonyPatch(typeof(Weapon), "DealDamage", new Type[] { typeof(IDamageable), typeof(float) })]
	[HarmonyPostfix]
	private static void Weapon_DealDamage_Postfix(Weapon __instance, [HarmonyArgument(0)] IDamageable target, [HarmonyArgument(1)] float damage)
	{
		if ((Object)(object)__instance == (Object)null || target == null) return;
		WeaponType wt = ((Equipment)__instance)._equipmentType;
		if (!ModContentCatalog.TryGetWeapon(wt, out WeaponDef def)) return;

		try
		{
			EnemyController enemy = target.TryCast<EnemyController>();
			if ((Object)(object)enemy == (Object)null) return;

			CharacterController owner = ((Equipment)__instance).Owner;
			Vector3 ePos = ((Component)enemy).transform.position;
			Vector2 hitPos = new Vector2(ePos.x, ePos.y);
			float area = Math.Max(0.5f, __instance.PArea());

			// Close-range / boss bonus damage (measured from the follower wielding the weapon if squad-assigned)
			if (def.CloseBonusMul > 1.01f && SquadSystemPatches.TryGetWeaponOrigin(__instance, out Vector3 wielderPos, out _))
			{
				float dist = Vector2.Distance(wielderPos, ePos);
				if (dist <= 2.4f && !enemy.IsUnitDead())
				{
					enemy.GetDamaged(damage * (def.CloseBonusMul - 1f), HitVfxType.Yellow, 0f, wt, true);
				}
			}

			// Status effect application
			StatusEffectPatches.ApplyStatusByKind(__instance, enemy, def, damage);

			// Bleed & burn chances
			if (def.BleedChance > 0f && Random.value <= def.BleedChance)
			{
				StatusEffectPatches.ApplyBleed(__instance, enemy, wt, Math.Max(1.5f, damage * 0.25f));
			}
			int lv = ((Equipment)__instance).Level;
			if (lv >= def.BurnMinLevel)
			{
				float bChance = lv >= 8 ? def.BurnChanceLv8 : def.BurnChanceLv6;
				if (bChance > 0f && Random.value <= bChance)
				{
					StatusEffectPatches.ApplyBurn(__instance, enemy, wt, Math.Max(1f, damage * 0.25f), deathExplosionSprite: def.GetVfx("deathExplosion", def.ExplosionSprite));
				}
			}

			// Impact VFX
			string impactSp = def.GetVfx("impact");
			if (!string.IsNullOrEmpty(impactSp))
			{
				StatusEffectPatches.SpawnHitVfx(impactSp, hitPos, 0.72f * area, Color.white, additive: true);
			}

			// Explosive hit burst
			if (def.ExplosionChance > 0f && Random.value <= def.ExplosionChance)
			{
				float rad = (def.ExplosionRadius > 0f ? def.ExplosionRadius : 1.15f) * area;
				StatusEffectPatches.TriggerRadialBurstAt(__instance, hitPos, rad, Math.Max(2f, damage * 0.65f), (HitVfxType)def.HitVfxType, 0.5f, def.ExplosionSprite, def.ExplosionAudioClip, tweenScale: true);
			}

			// On-kill tracking
			if (enemy.IsUnitDead() && (Object)(object)owner != (Object)null)
			{
				IntPtr ownerPtr = ((Il2CppObjectBase)owner).Pointer;
				ModRuntimeState.KillCounts.TryGetValue(ownerPtr, out int kc);
				ModRuntimeState.KillCounts[ownerPtr] = kc + 1;
			}
		}
		catch
		{
		}
	}

	[HarmonyPatch(typeof(CharacterController), "GetDamaged", new Type[] { typeof(float) })]
	[HarmonyPostfix]
	private static void CharacterController_GetDamaged_Postfix(CharacterController __instance, [HarmonyArgument(0)] float damageAmount, bool __result)
	{
		if (!__result || damageAmount <= 0f || (Object)(object)__instance == (Object)null || __instance.IsDead) return;
		WeaponEngine.ImpWeaponEngine.OnOwnerDamaged(__instance, damageAmount);
		try
		{
			CharacterWeaponsManager wm = __instance.WeaponsManager;
			if ((Object)(object)wm == (Object)null) return;

			Weapon wrath = wm.GetWeaponByTypeFromAnyCollection(ModConstants.EvolvedAuraWeaponId);
			if ((Object)(object)wrath != (Object)null)
			{
				StatusEffectPatches.TriggerBloodAbsorptionPulse(wrath, __instance);
			}
		}
		catch
		{
		}
	}

	// =========================================================================
	// 8. Helpers
	// =========================================================================

	private static SpriteRenderer MakeChildRenderer(Transform parent, string name, string spriteKey, Vector3 localPos, int sortingOrder, Color tint, Material mat)
	{
		if (string.IsNullOrEmpty(spriteKey)) return null;
		List<Sprite> frames = ModAssets.GetAnimationFrames(spriteKey);
		if (frames == null || frames.Count == 0) return null;

		GameObject go = new GameObject(name);
		go.transform.SetParent(parent, false);
		go.transform.localPosition = localPos;
		float sc = ModAssets.GetNormalizedSpriteScale(frames, 1.35f, 0.35f, 2.6f);
		go.transform.localScale = new Vector3(sc, sc, 1f);
		SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
		sr.sprite = frames[0];
		if ((Object)(object)mat != (Object)null) ((Renderer)sr).sharedMaterial = mat;
		((Renderer)sr).sortingOrder = sortingOrder;
		sr.color = tint;
		return sr;
	}

	private static void SetAnimFrame(SpriteRenderer sr, string spriteKey, int tick)
	{
		if ((Object)(object)sr == (Object)null || string.IsNullOrEmpty(spriteKey)) return;
		List<Sprite> frames = ModAssets.GetAnimationFrames(spriteKey);
		if (frames != null && frames.Count > 1)
		{
			sr.sprite = frames[tick % frames.Count];
		}
	}

	private static Vector2 GetWeaponFacing(Weapon weapon)
	{
		try
		{
			if ((Object)(object)weapon != (Object)null)
			{
				Vector2 dir = weapon.GetPlayerCurrentDirection();
				if (dir.sqrMagnitude > 0.001f) return dir.normalized;
			}
		}
		catch
		{
		}
		return Vector2.right;
	}

	private static Vector2 FindNearestEnemyPos(Vector2 origin, float maxRange, Vector2 fallback)
	{
		float bestD2 = maxRange * maxRange;
		Vector2 best = fallback;
		Il2CppArrayBase<EnemyController> enemies = ModRuntimeState.GetActiveEnemies();
		if (enemies == null) return best;
		foreach (EnemyController e in enemies)
		{
			if ((Object)(object)e == (Object)null || e.IsUnitDead()) continue;
			Vector3 p = ((Component)e).transform.position;
			float dx = p.x - origin.x;
			float dy = p.y - origin.y;
			float d2 = dx * dx + dy * dy;
			if (d2 < bestD2)
			{
				bestD2 = d2;
				best = new Vector2(p.x, p.y);
			}
		}
		return best;
	}
}
