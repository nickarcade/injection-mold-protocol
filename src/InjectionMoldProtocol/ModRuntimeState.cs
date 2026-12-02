using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppVampireSurvivors.Objects.Characters;
using Il2CppVampireSurvivors.Objects.Weapons;
using UnityEngine;

using CharacterController = Il2CppVampireSurvivors.Objects.Characters.CharacterController;
using Object = UnityEngine.Object;

namespace InjectionMoldProtocol;

internal sealed class WeaponFiringState
{
	public float FiringAngleDegrees;
	public bool IsUp;
	public int VolleyCount;
	public int ComboStep;
	public float SpinHeat;
	public float LastSmokeTime;
	public float SweepTimer;
	public int ShieldCharges;
	public GameObject NozzleRigRoot;
	public Transform ContainerLeft;
	public Transform ContainerRight;
	public readonly List<SpriteRenderer> LeftRenderers = new List<SpriteRenderer>();
	public readonly List<SpriteRenderer> RightRenderers = new List<SpriteRenderer>();
}

internal static class ModRuntimeState
{
	public static readonly Dictionary<IntPtr, AuraVisualState> AuraStates = new Dictionary<IntPtr, AuraVisualState>();

	public static readonly Dictionary<IntPtr, WeaponFiringState> WeaponStates = new Dictionary<IntPtr, WeaponFiringState>();

	public static readonly Dictionary<IntPtr, float> HealingPowerStacks = new Dictionary<IntPtr, float>();

	public static readonly Dictionary<IntPtr, float> LastRetaliationTime = new Dictionary<IntPtr, float>();

	public static readonly Dictionary<IntPtr, List<CharacterController>> SquadFollowers = new Dictionary<IntPtr, List<CharacterController>>();

	public static readonly Dictionary<IntPtr, Dictionary<string, CharacterController>> ActiveSquadByOwner = new Dictionary<IntPtr, Dictionary<string, CharacterController>>();

	public static readonly Dictionary<IntPtr, CharacterController> WeaponFollowerMap = new Dictionary<IntPtr, CharacterController>();

	public static readonly Dictionary<IntPtr, List<Transform>> SquadFollowerTransforms = new Dictionary<IntPtr, List<Transform>>();

	public static readonly Dictionary<IntPtr, HashSet<int>> SquadSpawnedLevels = new Dictionary<IntPtr, HashSet<int>>();

	public static readonly HashSet<IntPtr> SpawnedFollowerPointers = new HashSet<IntPtr>();

	public static readonly HashSet<int> EvolvedBaseWeaponIds = new HashSet<int>();

	public static readonly Dictionary<IntPtr, int> KillCounts = new Dictionary<IntPtr, int>();

	public static readonly Dictionary<IntPtr, int> ReviveTriggers = new Dictionary<IntPtr, int>();

	public static readonly Dictionary<IntPtr, float> BonusPowerStacks = new Dictionary<IntPtr, float>();

	public static readonly Dictionary<IntPtr, float> BonusAreaStacks = new Dictionary<IntPtr, float>();

	public static readonly Dictionary<IntPtr, float> BonusSpeedStacks = new Dictionary<IntPtr, float>();

	public static readonly Dictionary<IntPtr, float> BonusCooldownStacks = new Dictionary<IntPtr, float>();

	public static readonly Dictionary<IntPtr, float> LastCritHpTriggerTime = new Dictionary<IntPtr, float>();

	public static readonly Dictionary<IntPtr, int> SelectorGrantsUsed = new Dictionary<IntPtr, int>();

	public static readonly HashSet<IntPtr> HandledSelectorWeapons = new HashSet<IntPtr>();

	public static readonly Dictionary<IntPtr, float> GroundZoneLastTick = new Dictionary<IntPtr, float>();

	// Custom Status Effect Runtime Trackers
	public static readonly Dictionary<IntPtr, float> OiledEnemies = new Dictionary<IntPtr, float>();
	public static readonly Dictionary<IntPtr, float> VulnerableEnemies = new Dictionary<IntPtr, float>();
	public static readonly Dictionary<IntPtr, float> CursedEnemies = new Dictionary<IntPtr, float>();
	public static readonly HashSet<IntPtr> ChainExplodedEnemies = new HashSet<IntPtr>();
	public static readonly Dictionary<IntPtr, float> HastenedUntil = new Dictionary<IntPtr, float>();
	public static readonly Dictionary<IntPtr, float> BlessedUntil = new Dictionary<IntPtr, float>();
	public static readonly Dictionary<IntPtr, float> BerserkUntil = new Dictionary<IntPtr, float>();
	public static readonly Dictionary<IntPtr, float> FrenziedUntil = new Dictionary<IntPtr, float>();
	public static readonly Dictionary<IntPtr, float> WardedUntil = new Dictionary<IntPtr, float>();

	// Active drifting mist zones (pulled by grapple hooks) & active returning blades
	public static readonly List<Transform> ActiveGhostClouds = new List<Transform>();
	public static readonly List<Transform> ActiveCycloneSwords = new List<Transform>();

	public static readonly Dictionary<int, CharacterController> CachedCharacterPrefabs = new Dictionary<int, CharacterController>();

	public static readonly Dictionary<int, Weapon> CachedWeaponPrefabs = new Dictionary<int, Weapon>();

	public static GameObject PrefabContainer;

	public static WeaponFiringState GetOrCreateWeaponState(IntPtr weaponPtr)
	{
		if (!WeaponStates.TryGetValue(weaponPtr, out WeaponFiringState state))
		{
			state = new WeaponFiringState();
			WeaponStates[weaponPtr] = state;
		}
		return state;
	}

	public static Transform GetPrefabContainerTransform()
	{
		if ((Object)(object)PrefabContainer == (Object)null)
		{
			PrefabContainer = new GameObject("IMP_PrefabContainer");
			Object.DontDestroyOnLoad((Object)(object)PrefabContainer);
			PrefabContainer.SetActive(false);
		}
		return PrefabContainer.transform;
	}

	private static Il2CppArrayBase<EnemyController> _cachedEnemies;
	private static float _lastEnemyScanTime = -10f;

	// Avoid repeated scene-wide FindObjectsOfType scans when dozens of projectiles/zones tick in the same frame.
	public static Il2CppArrayBase<EnemyController> GetActiveEnemies()
	{
		float now = Time.unscaledTime;
		if (_cachedEnemies == null || now - _lastEnemyScanTime >= 0.05f)
		{
			_cachedEnemies = Object.FindObjectsOfType<EnemyController>();
			_lastEnemyScanTime = now;
		}
		return _cachedEnemies;
	}

	public static int GetSquadCount(IntPtr ownerPtr)
	{
		int total = 0;
		if (ActiveSquadByOwner.TryGetValue(ownerPtr, out Dictionary<string, CharacterController> kwSquad))
		{
			foreach (CharacterController f in kwSquad.Values)
			{
				if ((Object)(object)f != (Object)null) total++;
			}
		}
		if (SquadFollowers.TryGetValue(ownerPtr, out List<CharacterController> extra))
		{
			for (int i = 0; i < extra.Count; i++)
			{
				if ((Object)(object)extra[i] != (Object)null) total++;
			}
		}
		if (SquadFollowerTransforms.TryGetValue(ownerPtr, out List<Transform> fallbackTr))
		{
			for (int i = 0; i < fallbackTr.Count; i++)
			{
				if ((Object)(object)fallbackTr[i] != (Object)null) total++;
			}
		}
		return total;
	}

	public static void ClearSceneRefs()
	{
		_cachedEnemies = null;
		_lastEnemyScanTime = -10f;
		AuraStates.Clear();
		WeaponStates.Clear();
		HealingPowerStacks.Clear();
		LastRetaliationTime.Clear();
		SquadFollowers.Clear();
		ActiveSquadByOwner.Clear();
		WeaponFollowerMap.Clear();
		SquadFollowerTransforms.Clear();
		SquadSpawnedLevels.Clear();
		SpawnedFollowerPointers.Clear();
		EvolvedBaseWeaponIds.Clear();
		KillCounts.Clear();
		ReviveTriggers.Clear();
		BonusPowerStacks.Clear();
		BonusAreaStacks.Clear();
		BonusSpeedStacks.Clear();
		BonusCooldownStacks.Clear();
		LastCritHpTriggerTime.Clear();
		SelectorGrantsUsed.Clear();
		HandledSelectorWeapons.Clear();
		GroundZoneLastTick.Clear();
		OiledEnemies.Clear();
		VulnerableEnemies.Clear();
		CursedEnemies.Clear();
		ChainExplodedEnemies.Clear();
		HastenedUntil.Clear();
		BlessedUntil.Clear();
		BerserkUntil.Clear();
		FrenziedUntil.Clear();
		WardedUntil.Clear();
		ActiveGhostClouds.Clear();
		ActiveCycloneSwords.Clear();
	}
}
