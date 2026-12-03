using System;
using Il2CppI2.Loc;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppNewtonsoft.Json.Linq;
using Il2CppSystem;
using Il2CppSystem.Collections.Generic;
using Il2CppVampireSurvivors.Data;
using Il2CppVampireSurvivors.Data.Characters;
using Il2CppVampireSurvivors.Data.Weapons;
using Il2CppVampireSurvivors.Framework.DLC;
using Il2CppVampireSurvivors.Framework.RuntimeContent;
using Il2CppVampireSurvivors.Objects;
using MelonLoader;
using UnityEngine;

using Exception = System.Exception;
using StringComparer = System.StringComparer;
using UnityObject = UnityEngine.Object;

namespace InjectionMoldProtocol;

internal static class ModRegistryAndLocalization
{
	private static bool _locInjected;
	private static DlcData _packDlcData;
	private static BundleManifestData _packManifest;

	public static void EnsureRegistered(DataManager dm)
	{
		if (dm == null)
		{
			return;
		}
		ModContentCatalog.EnsureLoaded();
		ModAssets.EnsureAllSpritesRegistered();
		EnsurePackDlcRegistered();
		AllocateAllCharacterSlots();
		RegisterWeaponsData(dm);
		RegisterAllCharactersData(dm);
		UnlockInPlayerOptions(dm._playerOptions);
		InjectLocalization();
	}

	public static void EnsurePackDlcRegistered()
	{
		try
		{
			List<ContentGroupType> sorted = ContentGroupSorting.SortedContentGroupTypes;
			if (sorted != null && !sorted.Contains(ModConstants.PackContentGroup))
			{
				int wsIdx = sorted.IndexOf(ContentGroupType.WORKSHOP);
				if (wsIdx >= 0)
				{
					sorted.Insert(wsIdx, ModConstants.PackContentGroup);
				}
				else
				{
					sorted.Add(ModConstants.PackContentGroup);
				}
			}

			DlcCatalog catalog = DlcSystem.DlcCatalog;
			if (catalog != null && catalog._DlcData != null)
			{
				if ((UnityObject)(object)_packDlcData == (UnityObject)null)
				{
					_packDlcData = ScriptableObject.CreateInstance<DlcData>();
					if ((UnityObject)(object)_packDlcData != (UnityObject)null)
					{
						UnityObject.DontDestroyOnLoad((UnityObject)(object)_packDlcData);
						((UnityObject)_packDlcData).name = "InjectionMoldProtocol";
						_packDlcData._Title = ModConstants.PackDlcTitle;
						_packDlcData._TitleLocKey = ModConstants.PackDlcLocKey;
						_packDlcData._DlcType = ModConstants.PackDlcType;
						_packDlcData._ContentGroupType = ModConstants.PackContentGroup;
						_packDlcData._HasBeenReleased = true;
						_packDlcData._DoNotBuild = false;
						_packDlcData.DoNotAutoActivate = false;
						Sprite icon = ModAssets.GetPackIconSprite();
						if ((UnityObject)(object)icon != (UnityObject)null)
						{
							_packDlcData._DlcIcon = icon;
						}
					}
				}
				if ((UnityObject)(object)_packDlcData != (UnityObject)null && !catalog._DlcData.ContainsKey(ModConstants.PackDlcType))
				{
					catalog._DlcData[ModConstants.PackDlcType] = _packDlcData;
					MelonLogger.Msg($"[IMP] Registered synthetic DlcData '{ModConstants.PackDlcTitle}' (DlcType={(int)ModConstants.PackDlcType}, ContentGroup={(int)ModConstants.PackContentGroup}).");
				}
			}

			Dictionary<DlcType, BundleManifestData> loadedDlc = DlcSystem.LoadedDlc;
			if (loadedDlc != null)
			{
				if ((UnityObject)(object)_packManifest == (UnityObject)null)
				{
					_packManifest = ScriptableObject.CreateInstance<BundleManifestData>();
					if ((UnityObject)(object)_packManifest != (UnityObject)null)
					{
						UnityObject.DontDestroyOnLoad((UnityObject)(object)_packManifest);
						((UnityObject)_packManifest).name = "InjectionMoldProtocolManifest";
						_packManifest._Version = "3.2.0";
					}
				}
				if ((UnityObject)(object)_packManifest != (UnityObject)null && !loadedDlc.ContainsKey(ModConstants.PackDlcType))
				{
					loadedDlc[ModConstants.PackDlcType] = _packManifest;
				}
			}
		}
		catch (Exception ex)
		{
			MelonLogger.Warning("[IMP] EnsurePackDlcRegistered warning: " + ex.Message);
		}
	}

	private static void AllocateAllCharacterSlots()
	{
		if (ModConstants.CharactersAllocated)
		{
			return;
		}
		try
		{
			RuntimeCharacterRegistry workshop = RuntimeCharacters.Workshop;
			if (workshop != null)
			{
				List<ulong> ids = new List<ulong>();
				foreach (CharacterDef c in ModContentCatalog.Characters)
				{
					if (c.WorkshopItemId != 0)
					{
						ids.Add(c.WorkshopItemId);
					}
				}
				if (ids.Count > 0)
				{
					workshop.Allocate(((Il2CppObjectBase)ids).Cast<IEnumerable<ulong>>());
					foreach (CharacterDef c in ModContentCatalog.Characters)
					{
						if (c.WorkshopItemId != 0 && workshop.TryGetCharacterType(c.WorkshopItemId, out CharacterType allocated))
						{
							ModContentCatalog.BindAllocatedCharacterType(c, allocated);
							workshop.SetController(allocated, c.Key);
							MelonLogger.Msg($"[IMP] Allocated {c.Key} CharacterType = 0x{(int)allocated:X}");
						}
					}
				}
			}
		}
		catch (Exception ex)
		{
			MelonLogger.Warning("[IMP] Workshop slot allocation fallback: " + ex.Message);
		}
		ModConstants.CharactersAllocated = true;
	}

	private static void RegisterAllCharactersData(DataManager dm)
	{
		foreach (CharacterDef c in ModContentCatalog.Characters)
		{
			RegisterSingleCharacterData(dm, c);
		}
	}

	private static void RegisterSingleCharacterData(DataManager dm, CharacterDef c)
	{
		try
		{
			CharacterType ct = (CharacterType)c.FallbackCharId;
			if (c.LevelUpCurve != null && c.LevelUpCurve.Count > 0)
			{
				var cloned = (Newtonsoft.Json.Linq.JArray)c.LevelUpCurve.DeepClone();
				if (cloned[0] is Newtonsoft.Json.Linq.JObject lv0)
				{
					List<string> internalKeys = new List<string>();
					foreach (Newtonsoft.Json.Linq.JProperty prop in lv0.Properties())
					{
						if (prop.Name.StartsWith("_", System.StringComparison.Ordinal))
						{
							internalKeys.Add(prop.Name);
						}
					}
					foreach (string ik in internalKeys)
					{
						lv0.Remove(ik);
					}
					lv0.Remove("placeholder");
					lv0.Remove("showcase");
					lv0.Remove("skins");
					if (c.StartingWeaponId != 0)
					{
						lv0["startingWeapon"] = c.StartingWeaponId;
					}
					lv0["hidden"] = false;
					lv0["alwaysHidden"] = false;
					lv0["secret"] = false;
					lv0["isBought"] = true;
					lv0["contentGroup"] = (int)ModConstants.PackContentGroup;
				}
				JArray il2cppCurve = JArray.Parse(cloned.ToString(Newtonsoft.Json.Formatting.None));
				dm.RegisterWorkshopCharacter(ct, il2cppCurve);
			}

			Dictionary<CharacterType, List<CharacterData>> characterData = dm._characterData;
			if (characterData != null && characterData.ContainsKey(ct))
			{
				List<CharacterData> list = characterData[ct];
				if (list != null && list.Count > 0)
				{
					CharacterData d = list[0];
					d.hidden = false;
					d.alwaysHidden = false;
					d.secret = false;
					d.startingWeapon = new Il2CppSystem.Nullable<WeaponType>((WeaponType)c.StartingWeaponId);
					d.textureName = c.TextureName;
					d.spriteName = c.SpriteName;
					d.charSelTexture = c.CharSelTexture;
					d.charSelFrame = c.CharSelFrame;
					d.walkingFrames = c.WalkingFrames;
					d.walkFrameRate = new Il2CppSystem.Nullable<int>(c.WalkFrameRate);
					d.frameRate = new Il2CppSystem.Nullable<int>(c.WalkFrameRate);
					d.maxHp = c.MaxHp;
					d.armor = c.Armor;
					d.regen = c.Regen;
					d.moveSpeed = c.MoveSpeed;
					d.power = c.Power;
					d.cooldown = c.Cooldown;
					d.area = c.Area;
					d.speed = c.Speed;
					d.duration = c.Duration;
					d.amount = c.Amount;
					d.luck = c.Luck;
					d.growth = c.Growth;
					d.greed = c.Greed;
					d.curse = c.Curse;
					d.magnet = c.Magnet;
					d.revivals = c.Revivals;
					d.price = c.Price;
					d.charName = c.CharName;
					d.surname = c.Surname;
					d.prefix = c.Prefix;
					d.description = c.Description;
					d.contentGroup = new Il2CppSystem.Nullable<ContentGroupType>(ModConstants.PackContentGroup);
				}
			}
			else
			{
				MelonLogger.Warning($"[IMP] charMap missing {c.Key} (0x{(int)ct:X}) after RegisterWorkshopCharacter");
			}
		}
		catch (Exception ex)
		{
			MelonLogger.Error($"[IMP] RegisterSingleCharacterData({c.Key}) error: {ex}");
		}
	}

	public static void RegisterWeaponsData(DataManager dm)
	{
		if (dm == null)
		{
			return;
		}
		ModContentCatalog.EnsureLoaded();
		try
		{
			Dictionary<WeaponType, JArray> allWeaponData = dm.AllWeaponData;
			Dictionary<WeaponType, List<WeaponData>> weaponData = dm._weaponData;

			foreach (WeaponDef w in ModContentCatalog.Weapons)
			{
				WeaponType wt = (WeaponType)w.WeaponId;
				bool hasData = weaponData != null && weaponData.ContainsKey(wt);
				bool hasJson = allWeaponData == null || allWeaponData.ContainsKey(wt);
				if (hasData && hasJson)
				{
					continue;
				}
				InjectSingleWeapon(allWeaponData, weaponData, wt, w, BuildWeaponLevels(w));
			}
		}
		catch (Exception ex)
		{
			MelonLogger.Error($"[IMP] RegisterWeaponsData error: {ex}");
		}
	}

	private static void InjectSingleWeapon(
		Dictionary<WeaponType, JArray> jsonMap,
		Dictionary<WeaponType, List<WeaponData>> dataMap,
		WeaponType wt,
		WeaponDef def,
		List<WeaponData> levels)
	{
		if (dataMap != null)
		{
			dataMap[wt] = levels;
		}
		if (jsonMap == null)
		{
			return;
		}
		var managedArr = new Newtonsoft.Json.Linq.JArray();
		int levelCount = levels.Count;
		int levelIdx = 0;
		var enumerator = levels.GetEnumerator();
		while (enumerator.MoveNext())
		{
			WeaponData current = enumerator.Current;
			var itemObj = new Newtonsoft.Json.Linq.JObject
			{
				["level"] = current.level,
				["bulletType"] = (int)current.bulletType,
				["name"] = current.name ?? string.Empty,
				["description"] = current.description ?? string.Empty,
				["texture"] = current.texture ?? "IMP_Items",
				["frameName"] = current.frameName ?? string.Empty,
				["collectionFrame"] = current.collectionFrame ?? string.Empty,
				["isUnlocked"] = current.isUnlocked,
				["seen"] = current.seen,
				["isEvolution"] = current.isEvolution,
				["sealable"] = current.sealable,
				["power"] = current.power,
				["secondaryPower"] = current.secondaryPower,
				["area"] = current.area,
				["speed"] = current.speed,
				["amount"] = current.amount,
				["interval"] = current.interval,
				["repeatInterval"] = current.repeatInterval,
				["rarity"] = current.rarity,
				["chance"] = current.chance,
				["hitsWalls"] = current.hitsWalls,
				["evoInto"] = current.evoInto ?? string.Empty,
				["contentGroup"] = (int)ModConstants.PackContentGroup
			};
			if (current.evoSynergy != null && ((Il2CppArrayBase<WeaponType>)(object)current.evoSynergy).Length > 0)
			{
				var synArr = new Newtonsoft.Json.Linq.JArray();
				foreach (WeaponType item in (Il2CppArrayBase<WeaponType>)(object)current.evoSynergy)
				{
					synArr.Add((int)item);
				}
				itemObj["evoSynergy"] = synArr;
			}
			if (current.evolvesFrom != null && current.evolvesFrom.Count > 0)
			{
				var fromArr = new Newtonsoft.Json.Linq.JArray();
				var e = current.evolvesFrom.GetEnumerator();
				while (e.MoveNext())
				{
					fromArr.Add((int)e.Current);
				}
				itemObj["evolvesFrom"] = fromArr;
				if (def != null && def.EvolvesFromId != 0) itemObj["excludeWeapon"] = def.EvolvesFromId;
			}
			if (current.requires != null && current.requires.Count > 0)
			{
				var reqArr = new Newtonsoft.Json.Linq.JArray();
				var e = current.requires.GetEnumerator();
				while (e.MoveNext())
				{
					reqArr.Add((int)e.Current);
				}
				itemObj["requires"] = reqArr;
			}
			if (current.evolutionLine != null && current.evolutionLine.Count > 0)
			{
				var lineArr = new Newtonsoft.Json.Linq.JArray();
				var e = current.evolutionLine.GetEnumerator();
				while (e.MoveNext())
				{
					lineArr.Add((int)e.Current);
				}
				itemObj["evolutionLine"] = lineArr;
			}
			if (def != null && !def.IsEvolution && def.EvoIntoId != 0 && levelIdx == levelCount - 1)
			{
				itemObj["addEvolvedWeapon"] = def.EvoIntoId;
			}
			managedArr.Add(itemObj);
			levelIdx++;
		}
		jsonMap[wt] = JArray.Parse(managedArr.ToString(Newtonsoft.Json.Formatting.None));
	}

	private static List<WeaponData> BuildWeaponLevels(WeaponDef def)
	{
		List<WeaponData> list = new List<WeaponData>();
		int count = (def.Levels != null && def.Levels.Count > 0) ? def.Levels.Count : 1;

		Il2CppStructArray<WeaponType> synArr = null;
		if (!def.IsEvolution && def.SynergyPassiveId != 0)
		{
			synArr = new Il2CppStructArray<WeaponType>(1L);
			((Il2CppArrayBase<WeaponType>)(object)synArr)[0] = (WeaponType)def.SynergyPassiveId;
		}

		List<WeaponType> evolvesFromList = null;
		if (def.IsEvolution && def.EvolvesFromId != 0)
		{
			evolvesFromList = new List<WeaponType>();
			evolvesFromList.Add((WeaponType)def.EvolvesFromId);
		}

		List<WeaponType> requiresList = null;
		if (def.IsEvolution && def.SynergyPassiveId != 0)
		{
			requiresList = new List<WeaponType>();
			requiresList.Add((WeaponType)def.SynergyPassiveId);
		}

		List<WeaponType> evolutionLineList = null;
		if (!def.IsEvolution && def.EvoIntoId != 0)
		{
			evolutionLineList = new List<WeaponType>();
			evolutionLineList.Add((WeaponType)def.WeaponId);
			evolutionLineList.Add((WeaponType)def.EvoIntoId);
		}
		else if (def.IsEvolution && def.EvolvesFromId != 0)
		{
			evolutionLineList = new List<WeaponType>();
			evolutionLineList.Add((WeaponType)def.EvolvesFromId);
			evolutionLineList.Add((WeaponType)def.WeaponId);
		}

		for (int i = 0; i < count; i++)
		{
			WeaponLevelDef lv = (def.Levels != null && i < def.Levels.Count) ? def.Levels[i] : new WeaponLevelDef { Level = i + 1 };
			WeaponData wd = new WeaponData();
			wd.level = lv.Level > 0 ? lv.Level : (i + 1);
			wd.bulletType = (WeaponType)def.WeaponId;
			wd.isUnlocked = true;
			wd.seen = true;
			wd.sealable = true;
			wd.isEvolution = def.IsEvolution;
			wd.contentGroup = ModConstants.PackContentGroup;
			wd.hitVFX = (HitVfxType)def.HitVfxType;
			wd.price = new Il2CppSystem.Nullable<float>(lv.Price > 0f ? lv.Price : 800f);
			wd.name = def.Name;
			wd.description = !string.IsNullOrEmpty(lv.Description) ? lv.Description : (i == 0 ? def.Description : BuildLevelUpDeltaDesc(def, lv));
			wd.tips = def.Tips ?? string.Empty;
			wd.texture = string.IsNullOrEmpty(def.Texture) ? "IMP_Items" : def.Texture;
			wd.frameName = def.FrameName ?? string.Empty;
			wd.collectionFrame = def.FrameName ?? string.Empty;

			if (evolutionLineList != null)
			{
				wd.evolutionLine = evolutionLineList;
			}
			if (!def.IsEvolution && def.EvoIntoId != 0)
			{
				wd.evoInto = def.EvoIntoId.ToString();
				if (synArr != null)
				{
					wd.evoSynergy = synArr;
				}
				if (i == count - 1)
				{
					wd.addEvolvedWeapon = new Il2CppSystem.Nullable<WeaponType>((WeaponType)def.EvoIntoId);
				}
			}
			if (def.IsEvolution)
			{
				if (evolvesFromList != null)
				{
					wd.evolvesFrom = evolvesFromList;
					wd.excludeWeapon = new Il2CppSystem.Nullable<WeaponType>((WeaponType)def.EvolvesFromId);
				}
				if (requiresList != null) wd.requires = requiresList;
			}

			wd.poolLimit = new Il2CppSystem.Nullable<int>(lv.PoolLimit > 0 ? lv.PoolLimit : 50);
			wd.rarity = lv.Rarity > 0 ? lv.Rarity : (i == 0 ? (def.IsEvolution ? 1 : 70) : 0);
			wd.interval = lv.Interval;
			if (lv.Duration >= 0f)
			{
				wd.duration = new Il2CppSystem.Nullable<float>(lv.Duration);
			}
			wd.repeatInterval = lv.RepeatInterval;
			wd.power = lv.Power;
			wd.secondaryPower = lv.SecondaryPower;
			wd.area = lv.Area;
			wd.speed = lv.Speed;
			wd.amount = lv.Amount;
			if (lv.Knockback >= 0f)
			{
				wd.knockback = new Il2CppSystem.Nullable<float>(lv.Knockback);
			}
			wd.chance = lv.Chance;
			wd.hitsWalls = false;
			if (lv.CustomDesc > 0f)
			{
				wd.customDesc = new Il2CppSystem.Nullable<float>(lv.CustomDesc);
			}
			list.Add(wd);
		}
		return list;
	}

	private static string BuildLevelUpDeltaDesc(WeaponDef def, WeaponLevelDef lv)
	{
		var parts = new System.Collections.Generic.List<string>();
		if (lv.Amount > 0) parts.Add($"Fires +{lv.Amount} more projectile.");
		if (lv.Power > 0f) parts.Add($"Base damage up by {lv.Power * 10f:0.#}.");
		if (lv.Area > 0f) parts.Add($"Base area up by {lv.Area * 100f:0}%");
		if (lv.Speed > 0f) parts.Add($"Base speed up by {lv.Speed * 100f:0}%");
		if (lv.Interval < 0f) parts.Add($"Cooldown reduced by {System.Math.Abs(lv.Interval) / 1000f:0.##}s.");
		if (lv.Knockback > 0f) parts.Add($"Knockback increased.");
		if (lv.Chance > 0f && def.BurnMinLevel <= lv.Level) parts.Add($"{(lv.CustomDesc > 0f ? lv.CustomDesc : lv.Chance * 100f):0}% chance to inflict burn.");
		return parts.Count > 0 ? string.Join(" ", parts) : def.Description;
	}

	public static void UnlockInPlayerOptions(PlayerOptions po)
	{
		if (po == null)
		{
			return;
		}
		try
		{
			PlayerOptionsData config = po.Config;
			if (config == null)
			{
				return;
			}
			foreach (CharacterDef c in ModContentCatalog.Characters)
			{
				CharacterType ct = (CharacterType)c.FallbackCharId;
				if (config.BoughtCharacters != null && !config.BoughtCharacters.Contains(ct))
				{
					config.BoughtCharacters.Add(ct);
				}
				if (config.UnlockedCharacters != null && !config.UnlockedCharacters.Contains(ct))
				{
					config.UnlockedCharacters.Add(ct);
				}
			}
			foreach (WeaponDef w in ModContentCatalog.Weapons)
			{
				WeaponType wt = (WeaponType)w.WeaponId;
				if (config.UnlockedWeapons != null && !config.UnlockedWeapons.Contains(wt))
				{
					config.UnlockedWeapons.Add(wt);
				}
				if (config.CollectedWeapons != null && !config.CollectedWeapons.Contains(wt))
				{
					config.CollectedWeapons.Add(wt);
				}
			}
		}
		catch (Exception ex)
		{
			MelonLogger.Warning("[IMP] UnlockInPlayerOptions error: " + ex.Message);
		}
	}

	public static void WeaponData_GetLocalizedDescriptionForLevel_Postfix(WeaponData __instance, WeaponData levelData, WeaponType weaponType, ref string __result)
	{
		if (__instance == null)
		{
			return;
		}
		int wid = (int)weaponType != 0 ? (int)weaponType : (int)__instance.bulletType;
		if (!ModContentCatalog.TryGetWeapon((WeaponType)wid, out WeaponDef def) || def == null)
		{
			return;
		}
		int lvNum = (levelData != null && levelData.level > 0) ? levelData.level : (__instance.level > 0 ? __instance.level : 1);
		if (def.Levels != null)
		{
			foreach (var lv in def.Levels)
			{
				if (lv != null && lv.Level == lvNum && !string.IsNullOrEmpty(lv.Description))
				{
					__result = lv.Description;
					return;
				}
			}
		}
		if (levelData != null && !string.IsNullOrEmpty(levelData.description))
		{
			__result = levelData.description;
		}
		else if (!string.IsNullOrEmpty(__instance.description))
		{
			__result = __instance.description;
		}
	}

	public static void InjectLocalization()
	{
		try
		{
			List<LanguageSourceData> sources = LocalizationManager.Sources;
			if (sources == null || sources.Count == 0)
			{
				return;
			}
			ModContentCatalog.EnsureLoaded();
			var dictionary = new System.Collections.Generic.Dictionary<string, string>(StringComparer.Ordinal);
			dictionary[ModConstants.PackDlcLocKey] = ModConstants.PackDlcTitle;
			dictionary["lang/injection_mold_protocol"] = ModConstants.PackDlcTitle;

			foreach (CharacterDef c in ModContentCatalog.Characters)
			{
				CharacterType ct = (CharacterType)c.FallbackCharId;
				string ctKey = ct.ToString();
				dictionary[$"characterLang/{{{ctKey}}}charName"] = c.CharName;
				dictionary[$"characterLang/{{{ctKey}}}surname"] = c.Surname;
				dictionary[$"characterLang/{{{ctKey}}}prefix"] = c.Prefix;
				dictionary[$"characterLang/{{{ctKey}}}description"] = c.Description;
				dictionary[$"characterLang/{{{c.Key}}}charName"] = c.CharName;
				dictionary[$"characterLang/{{{c.Key}}}surname"] = c.Surname;
				dictionary[$"characterLang/{{{c.Key}}}prefix"] = c.Prefix;
				dictionary[$"characterLang/{{{c.Key}}}description"] = c.Description;
			}

			foreach (WeaponDef w in ModContentCatalog.Weapons)
			{
				dictionary[$"weaponLang/{{{w.WeaponId}}}name"] = w.Name;
				dictionary[$"weaponLang/{{{w.WeaponId}}}description"] = w.Description;
				dictionary[$"weaponLang/{{{w.WeaponId}}}tips"] = w.Tips ?? string.Empty;
				dictionary[$"weaponLang/{{{w.Key}}}name"] = w.Name;
				dictionary[$"weaponLang/{{{w.Key}}}description"] = w.Description;
				dictionary[$"weaponLang/{{{w.Key}}}tips"] = w.Tips ?? string.Empty;
			}

			LanguageSourceData src = sources[0];
			int langCount = (src.mLanguages == null || src.mLanguages.Count < 1) ? 1 : src.mLanguages.Count;
			foreach (var kv in dictionary)
			{
				TermData td = src.AddTerm(kv.Key, (eTermType)0, false);
				if (td != null)
				{
					for (int i = 0; i < langCount; i++)
					{
						td.SetTranslation(i, kv.Value, null);
					}
				}
			}
			src.UpdateDictionary(true);
			_locInjected = true;
		}
		catch (Exception ex)
		{
			if (!_locInjected)
			{
				MelonLogger.Warning("[IMP] Localization inject deferred: " + ex.Message);
			}
		}
	}
}
