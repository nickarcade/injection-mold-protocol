using System;
using System.Collections.Generic;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppVampireSurvivors.Data;
using Il2CppVampireSurvivors.Framework;
using Il2CppVampireSurvivors.Objects;
using Il2CppVampireSurvivors.Objects.Algorithm;
using Il2CppVampireSurvivors.Objects.Characters;
using Il2CppVampireSurvivors.Objects.Weapons;
using MelonLoader;
using UnityEngine;

using CharacterController = Il2CppVampireSurvivors.Objects.Characters.CharacterController;
using Object = UnityEngine.Object;
using IntPtr = System.IntPtr;

namespace InjectionMoldProtocol;

/// <summary>
/// Data-driven Keyword Squad System:
/// When the player equips a custom weapon whose Keywords do not match the active champion's Keywords,
/// a compatible invincible NPC follower is automatically recruited in Conga formation to wield it.
/// The weapon stays in the player's inventory (preserving HUD, level-ups, and chest evolutions),
/// while its projectiles, auras, ground zones, and visual rigs fire from the assigned follower's position.
/// </summary>
[HarmonyPatch]
internal static class SquadSystemPatches
{
	private const int MaxSquadFollowers = 6;

	internal static void EnsureSquadFollowerForWeapon(Weapon weapon, WeaponDef def)
	{
		try
		{
			if ((Object)(object)weapon == (Object)null || def == null) return;
			CharacterController owner = ((Equipment)weapon).Owner;
			if ((Object)(object)owner == (Object)null || owner.IsDead) return;

			IntPtr ownerPtr = ((Il2CppObjectBase)owner).Pointer;
			// Prevent followers themselves from recursively recruiting additional followers.
			if (ModRuntimeState.SpawnedFollowerPointers.Contains(ownerPtr)) return;

			ModContentCatalog.TryGetCharacter(owner._characterType, out CharacterDef ownerDef);
			List<CharacterDef> activeFollowers = null;
			if (ModRuntimeState.ActiveSquadByOwner.TryGetValue(ownerPtr, out Dictionary<string, CharacterController> existingSquad) && existingSquad.Count > 0)
			{
				activeFollowers = new List<CharacterDef>();
				foreach (CharacterController af in existingSquad.Values)
				{
					if ((Object)(object)af != (Object)null && !af.IsDead &&
						ModContentCatalog.TryGetCharacter(af._characterType, out CharacterDef afDef))
					{
						activeFollowers.Add(afDef);
					}
				}
			}
			CharacterDef followerDef = ModContentCatalog.FindSquadFollowerForWeapon(def, ownerDef, activeFollowers);
			if (followerDef == null) return;

			CharacterController follower = GetOrSpawnSquadFollower(weapon, owner, ownerPtr, followerDef);
			if ((Object)(object)follower == (Object)null) return;

			IntPtr wPtr = ((Il2CppObjectBase)weapon).Pointer;
			ModRuntimeState.WeaponFollowerMap[wPtr] = follower;
			MelonLogger.Msg($"[IMP] Squad: assigned weapon '{def.Name}' to follower '{followerDef.CharName}' ({followerDef.SourceId}).");
		}
		catch (Exception ex)
		{
			MelonLogger.Warning($"[IMP] Squad recruitment warning: {ex.Message}");
		}
	}

	internal static CharacterController GetOrSpawnSquadFollower(
		Weapon sourceWeapon,
		CharacterController owner,
		IntPtr ownerPtr,
		CharacterDef followerDef)
	{
		if ((Object)(object)owner == (Object)null || followerDef == null) return null;

		if (!ModRuntimeState.ActiveSquadByOwner.TryGetValue(ownerPtr, out Dictionary<string, CharacterController> squad))
		{
			squad = new Dictionary<string, CharacterController>(StringComparer.OrdinalIgnoreCase);
			ModRuntimeState.ActiveSquadByOwner[ownerPtr] = squad;
		}

		if (squad.TryGetValue(followerDef.Key, out CharacterController existing) && (Object)(object)existing != (Object)null && !existing.IsDead)
		{
			return existing;
		}

		if (ModRuntimeState.GetSquadCount(ownerPtr) >= MaxSquadFollowers)
		{
			// At squad cap: reuse an existing active follower if one is available so attacks still originate from the squad.
			foreach (CharacterController active in squad.Values)
			{
				if ((Object)(object)active != (Object)null && !active.IsDead) return active;
			}
			return null;
		}

		GameManager gm = ((Object)(object)sourceWeapon != (Object)null ? sourceWeapon._gameMan : null) ?? owner._gameManager;
		if ((Object)(object)gm == (Object)null) return null;

		CharacterController followTarget = owner;
		foreach (CharacterController existingF in squad.Values)
		{
			if ((Object)(object)existingF != (Object)null && !existingF.IsDead)
			{
				followTarget = existingF;
			}
		}

		// Spawn a native Vampire Survivors Conga follower (no pickup collection / independent movement).
		CharacterController follower = gm.AddFollower(
			(CharacterType)followerDef.FallbackCharId,
			followTarget,
			AIType.Conga,
			false,
			0,
			false);

		if ((Object)(object)follower == (Object)null)
		{
			MelonLogger.Warning($"[IMP] Squad: gm.AddFollower returned null for '{followerDef.CharName}' ({followerDef.SourceId}, charId={followerDef.FallbackCharId}).");
			return null;
		}

		try
		{
			follower.IsFollower = true;
			follower.PickupMode = PickupMode.IgnoreAll;
			follower.PermanentInvulnerability = true;
			CharacterAndPassivePatches.ConfigureCharacterVisuals(follower, followerDef);
		}
		catch (Exception ex)
		{
			MelonLogger.Warning($"[IMP] Squad: follower setup warning ({followerDef.SourceId}): {ex.Message}");
		}

		ModRuntimeState.SpawnedFollowerPointers.Add(((Il2CppObjectBase)follower).Pointer);
		squad[followerDef.Key] = follower;
		MelonLogger.Msg($"[IMP] Squad: recruited invincible follower '{followerDef.CharName}' ({followerDef.SourceId}, charId={followerDef.FallbackCharId}, active squad: {ModRuntimeState.GetSquadCount(ownerPtr)}).");
		return follower;
	}

	internal static bool TryGetWeaponOrigin(Weapon weapon, out Vector3 worldPos, out CharacterController wielder)
	{
		worldPos = Vector3.zero;
		wielder = null;
		if ((Object)(object)weapon == (Object)null) return false;

		IntPtr wPtr = ((Il2CppObjectBase)weapon).Pointer;
		if (ModRuntimeState.WeaponFollowerMap.TryGetValue(wPtr, out CharacterController follower) && (Object)(object)follower != (Object)null)
		{
			worldPos = ((Component)follower).transform.position;
			wielder = follower;
			return true;
		}

		CharacterController owner = ((Equipment)weapon).Owner;
		if ((Object)(object)owner != (Object)null)
		{
			worldPos = ((Component)owner).transform.position;
			wielder = owner;
			return true;
		}

		return false;
	}

	internal static bool TryGetMappedFollower(Weapon weapon, out CharacterController follower)
	{
		follower = null;
		if ((Object)(object)weapon == (Object)null) return false;
		IntPtr wPtr = ((Il2CppObjectBase)weapon).Pointer;
		return ModRuntimeState.WeaponFollowerMap.TryGetValue(wPtr, out follower) && (Object)(object)follower != (Object)null;
	}

	// Squad followers are invincible: cancel incoming damage before HP or hit flash is applied.
	[HarmonyPatch(typeof(CharacterController), "GetDamaged", new Type[] { typeof(float) })]
	[HarmonyPrefix]
	private static bool CharacterController_GetDamaged_Prefix(CharacterController __instance, ref bool __result)
	{
		if ((Object)(object)__instance != (Object)null &&
			ModRuntimeState.SpawnedFollowerPointers.Contains(((Il2CppObjectBase)__instance).Pointer))
		{
			__result = false;
			return false;
		}
		if ((Object)(object)__instance != (Object)null && WeaponEngine.ImpWeaponEngine.TryAbsorbOwnerDamage(__instance))
		{
			__result = false;
			return false;
		}
		return true;
	}
}
