using System;
using System.Collections.Generic;
using System.IO;
using Il2CppVampireSurvivors.Data;
using MelonLoader;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace InjectionMoldProtocol;

internal static class ModContentCatalog
{
	private static bool _initialized;

	public static List<CharacterDef> Characters { get; } = new List<CharacterDef>();
	public static List<WeaponDef> Weapons { get; } = new List<WeaponDef>();

	private static readonly Dictionary<int, CharacterDef> _charByRuntimeId = new Dictionary<int, CharacterDef>();
	private static readonly Dictionary<string, CharacterDef> _charByKey = new Dictionary<string, CharacterDef>(StringComparer.OrdinalIgnoreCase);
	private static readonly Dictionary<string, CharacterDef> _charBySourceId = new Dictionary<string, CharacterDef>(StringComparer.OrdinalIgnoreCase);
	private static readonly Dictionary<int, WeaponDef> _weaponById = new Dictionary<int, WeaponDef>();
	private static readonly Dictionary<string, WeaponDef> _weaponBySourceOrKey = new Dictionary<string, WeaponDef>(StringComparer.OrdinalIgnoreCase);
	private static readonly Dictionary<int, WeaponDef> _evoByBaseWeaponId = new Dictionary<int, WeaponDef>();
	private static readonly Dictionary<string, StatusEffectDef> _statusByKind = new Dictionary<string, StatusEffectDef>(StringComparer.OrdinalIgnoreCase);
	private static readonly HashSet<string> _customTextures = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
	{
		"IMP_Items"
	};

	public static void EnsureLoaded()
	{
		if (_initialized)
		{
			return;
		}
		_initialized = true;
		Characters.Clear();
		Weapons.Clear();
		_charByRuntimeId.Clear();
		_charByKey.Clear();
		_charBySourceId.Clear();
		_weaponById.Clear();
		_weaponBySourceOrKey.Clear();
		_evoByBaseWeaponId.Clear();
		_statusByKind.Clear();

		// 1. Load weapons first so Customello character.json string startingWeapon keys resolve immediately.
		try
		{
			string weaponsJson = ModAssets.ReadPackText("weapons.json");
			if (!string.IsNullOrEmpty(weaponsJson))
			{
				WeaponsConfig cfg = JsonConvert.DeserializeObject<WeaponsConfig>(weaponsJson);
				if (cfg?.Weapons != null)
				{
					foreach (WeaponDef w in cfg.Weapons)
					{
						if (w == null || w.WeaponId == 0)
						{
							continue;
						}
						Weapons.Add(w);
						_weaponById[w.WeaponId] = w;
						if (!string.IsNullOrEmpty(w.SourceId))
						{
							_weaponBySourceOrKey[w.SourceId] = w;
						}
						if (!string.IsNullOrEmpty(w.Key))
						{
							_weaponBySourceOrKey[w.Key] = w;
						}
						if (!string.IsNullOrEmpty(w.Texture))
						{
							_customTextures.Add(w.Texture);
						}
					}
					foreach (WeaponDef w in Weapons)
					{
						if (w.IsEvolution && w.EvolvesFromId != 0)
						{
							_evoByBaseWeaponId[w.EvolvesFromId] = w;
						}
					}
				}
			}
		}
		catch (Exception ex)
		{
			MelonLogger.Error("[IMP] Failed to load weapons.json: " + ex);
		}

		// 2. Load legacy/Batch 1 roster.json entries.
		try
		{
			string rosterJson = ModAssets.ReadPackText("roster.json");
			if (!string.IsNullOrEmpty(rosterJson))
			{
				RosterConfig cfg = JsonConvert.DeserializeObject<RosterConfig>(rosterJson);
				if (cfg?.Characters != null)
				{
					foreach (CharacterDef c in cfg.Characters)
					{
						RegisterCharacterDef(c);
					}
				}
			}
		}
		catch (Exception ex)
		{
			MelonLogger.Error("[IMP] Failed to load roster.json: " + ex);
		}

		// 3. Load Customello character packages from external ModPack/CustomCharacters/<id>/ folders.
		LoadCustomelloPackages();

		// 4. Load optional status_effects.json (icons, animated VFX, compiled shader materials, and audio clips).
		try
		{
			string statusJson = ModAssets.ReadPackText("status_effects.json");
			if (!string.IsNullOrEmpty(statusJson))
			{
				StatusEffectsConfig scfg = JsonConvert.DeserializeObject<StatusEffectsConfig>(statusJson);
				if (scfg?.StatusEffects != null)
				{
					foreach (StatusEffectDef s in scfg.StatusEffects)
					{
						if (s != null && !string.IsNullOrEmpty(s.Kind))
						{
							_statusByKind[s.Kind] = s;
						}
					}
				}
			}
		}
		catch (Exception ex)
		{
			MelonLogger.Warning("[IMP] Optional status_effects.json load warning: " + ex.Message);
		}

		MelonLogger.Msg($"[IMP] Catalog loaded: {Characters.Count} characters, {Weapons.Count} weapons ({_evoByBaseWeaponId.Count} evolutions), {_statusByKind.Count} status definitions.");
	}

	public static bool TryGetStatusEffect(string kind, out StatusEffectDef def)
	{
		EnsureLoaded();
		if (string.IsNullOrEmpty(kind))
		{
			def = null;
			return false;
		}
		return _statusByKind.TryGetValue(kind, out def);
	}

	private static void GetEffectiveWeaponKeywords(WeaponDef weapon, out List<string> factionKeywords, out List<string> keywords)
	{
		factionKeywords = weapon.FactionKeywords ??= new List<string>();
		keywords = weapon.Keywords ??= new List<string>();
		if (factionKeywords.Count > 0 || keywords.Count > 0) return;

		if (WeaponEngine.ImpParamCatalog.TryGet(weapon.WeaponId, out WeaponEngine.ImpWeaponParams wp))
		{
			if (wp.FactionKeywords != null && wp.FactionKeywords.Count > 0)
			{
				factionKeywords.AddRange(wp.FactionKeywords);
			}
			if (wp.Keywords != null && wp.Keywords.Count > 0)
			{
				keywords.AddRange(wp.Keywords);
			}
		}
	}

	private static bool HasAnyOverlap(List<string> a, List<string> b)
	{
		if (a == null || b == null || a.Count == 0 || b.Count == 0) return false;
		for (int i = 0; i < a.Count; i++)
		{
			string ai = a[i];
			if (string.IsNullOrEmpty(ai)) continue;
			for (int j = 0; j < b.Count; j++)
			{
				if (string.Equals(ai, b[j], StringComparison.OrdinalIgnoreCase)) return true;
			}
		}
		return false;
	}

	private static int CountOverlap(List<string> a, List<string> b)
	{
		if (a == null || b == null || a.Count == 0 || b.Count == 0) return 0;
		int count = 0;
		for (int i = 0; i < a.Count; i++)
		{
			string ai = a[i];
			if (string.IsNullOrEmpty(ai)) continue;
			for (int j = 0; j < b.Count; j++)
			{
				if (string.Equals(ai, b[j], StringComparison.OrdinalIgnoreCase))
				{
					count++;
					break;
				}
			}
		}
		return count;
	}

	internal static bool MatchesWeaponKeywords(CharacterDef charDef, List<string> weaponFactions, List<string> weaponKeywords)
	{
		if (charDef == null) return false;
		if (weaponFactions != null && weaponFactions.Count > 0)
		{
			if (!HasAnyOverlap(charDef.FactionKeywords, weaponFactions)) return false;
		}
		if (weaponKeywords != null && weaponKeywords.Count > 0)
		{
			if (!HasAnyOverlap(charDef.Keywords, weaponKeywords)) return false;
		}
		return true;
	}

	/// <summary>
	/// Resolves whether a newly equipped weapon has a faction/keyword mismatch against the active player character
	/// and returns an active or newly recruited compatible Squad System follower CharacterDef (or null if the player matches).
	/// </summary>
	public static CharacterDef FindSquadFollowerForWeapon(WeaponDef weapon, CharacterDef playerChar, IEnumerable<CharacterDef> activeFollowers = null)
	{
		EnsureLoaded();
		if (weapon == null) return null;

		if (!string.IsNullOrEmpty(weapon.SquadFollowerCharKey) &&
			TryGetCharacterByKey(weapon.SquadFollowerCharKey, out CharacterDef explicitDef))
		{
			if (playerChar == null || !string.Equals(explicitDef.Key, playerChar.Key, StringComparison.OrdinalIgnoreCase))
			{
				return explicitDef;
			}
			return null;
		}

		GetEffectiveWeaponKeywords(weapon, out List<string> wf, out List<string> wk);
		if (wf.Count == 0 && wk.Count == 0) return null;

		if (playerChar != null)
		{
			if (playerChar.StartingWeaponId != 0 &&
				(playerChar.StartingWeaponId == weapon.WeaponId || playerChar.StartingWeaponId == weapon.EvolvesFromId))
			{
				return null;
			}
			if (MatchesWeaponKeywords(playerChar, wf, wk)) return null;
		}

		// Reuse an already-active compatible squad follower before recruiting a new one.
		if (activeFollowers != null)
		{
			foreach (CharacterDef af in activeFollowers)
			{
				if (af == null) continue;
				if ((af.StartingWeaponId != 0 && (af.StartingWeaponId == weapon.WeaponId || af.StartingWeaponId == weapon.EvolvesFromId)) ||
					MatchesWeaponKeywords(af, wf, wk))
				{
					return af;
				}
			}
		}

		List<CharacterDef> bestCandidates = new List<CharacterDef>();
		int bestScore = int.MinValue;

		foreach (CharacterDef cand in Characters)
		{
			if (cand == null) continue;
			if (playerChar != null && string.Equals(cand.Key, playerChar.Key, StringComparison.OrdinalIgnoreCase)) continue;
			bool isSignature = cand.StartingWeaponId != 0 &&
				(cand.StartingWeaponId == weapon.WeaponId || cand.StartingWeaponId == weapon.EvolvesFromId);
			if (cand.AlwaysHidden && !isSignature) continue;
			if (!MatchesWeaponKeywords(cand, wf, wk)) continue;

			int score = 0;
			if (playerChar != null)
			{
				score += CountOverlap(cand.FactionKeywords, playerChar.FactionKeywords) * 10;
				score += CountOverlap(cand.Keywords, playerChar.Keywords) * 2;
			}
			if (isSignature)
			{
				score += 10;
			}

			if (score > bestScore)
			{
				bestScore = score;
				bestCandidates.Clear();
				bestCandidates.Add(cand);
			}
			else if (score == bestScore)
			{
				bestCandidates.Add(cand);
			}
		}

		if (bestCandidates.Count > 0)
		{
			if (bestCandidates.Count == 1) return bestCandidates[0];
			return bestCandidates[UnityEngine.Random.Range(0, bestCandidates.Count)];
		}

		// Fallback for packages without keyword arrays: match the character owning this weapon or its base evolution.
		foreach (CharacterDef cand in Characters)
		{
			if (cand == null) continue;
			if (playerChar != null && string.Equals(cand.Key, playerChar.Key, StringComparison.OrdinalIgnoreCase)) continue;
			if (cand.StartingWeaponId != 0 && (cand.StartingWeaponId == weapon.WeaponId || cand.StartingWeaponId == weapon.EvolvesFromId))
			{
				return cand;
			}
		}

		return null;
	}

	private static void RegisterCharacterDef(CharacterDef c)
	{
		if (c == null || string.IsNullOrEmpty(c.Key))
		{
			return;
		}
		if (!string.IsNullOrEmpty(c.SourceId) && _charBySourceId.ContainsKey(c.SourceId))
		{
			return;
		}
		if (_charByKey.ContainsKey(c.Key))
		{
			return;
		}
		if (c.StartingWeaponId == 0 && !string.IsNullOrEmpty(c.StartingWeaponKey) &&
			_weaponBySourceOrKey.TryGetValue(c.StartingWeaponKey, out WeaponDef startW))
		{
			c.StartingWeaponId = startW.WeaponId;
		}
		Characters.Add(c);
		_charByKey[c.Key] = c;
		if (!string.IsNullOrEmpty(c.SourceId))
		{
			_charBySourceId[c.SourceId] = c;
		}
		_charByRuntimeId[c.FallbackCharId] = c;
		if (!string.IsNullOrEmpty(c.TextureName))
		{
			_customTextures.Add(c.TextureName);
			_customTextures.Add(c.TextureName + "_death");
		}
		if (!string.IsNullOrEmpty(c.CharSelTexture))
		{
			_customTextures.Add(c.CharSelTexture);
		}
	}

	private static void LoadCustomelloPackages()
	{
		string packDir = ModAssets.DiscoverModPackDirectory();
		if (string.IsNullOrEmpty(packDir))
		{
			return;
		}
		string customRoot = Path.Combine(packDir, "CustomCharacters");
		if (!Directory.Exists(customRoot))
		{
			return;
		}

		string[] dirs = Directory.GetDirectories(customRoot);
		Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);
		int loadedCount = 0;
		int nextFallbackId = 1073742200;

		foreach (string dir in dirs)
		{
			string charJsonPath = Path.Combine(dir, "character.json");
			if (!File.Exists(charJsonPath))
			{
				continue;
			}
			try
			{
				string folderName = Path.GetFileName(dir);
				JArray curve = JArray.Parse(File.ReadAllText(charJsonPath));
				if (curve == null || curve.Count == 0 || curve[0] is not JObject lv0)
				{
					continue;
				}

				JObject meta = lv0["_impMeta"] as JObject;
				if (meta == null)
				{
					foreach (JProperty prop in lv0.Properties())
					{
						if (prop.Name.StartsWith("_", StringComparison.Ordinal) && prop.Value is JObject cand && (cand["sourceId"] != null || cand["key"] != null))
						{
							meta = cand;
							break;
						}
					}
				}
				string sourceId = meta?.Value<string>("sourceId") ?? folderName;
				string key = meta?.Value<string>("key") ?? sourceId;
				if (_charBySourceId.ContainsKey(sourceId) || _charByKey.ContainsKey(key))
				{
					continue;
				}

				// Optional Customello localization.json (en fallback)
				string locPath = Path.Combine(dir, "localization.json");
				JObject enLoc = null;
				if (File.Exists(locPath))
				{
					try
					{
						JObject locRoot = JObject.Parse(File.ReadAllText(locPath));
						enLoc = locRoot["en"] as JObject;
					}
					catch
					{
					}
				}

				string spriteName = lv0.Value<string>("spriteName") ?? string.Empty;
				string animPrefix = meta?.Value<string>("animPrefix") ?? DeriveAnimPrefix(spriteName);
				int walkFrames = lv0.Value<int?>("walkingFrames") ?? 4;
				int walkRate = lv0.Value<int?>("walkFrameRate") ?? 8;
				string texName = lv0.Value<string>("textureName") ?? ("character_" + sourceId.ToLowerInvariant());

				string relPkgDir = "CustomCharacters/" + folderName;
				string charSelFile = Path.Combine(dir, "charsel.png");
				string charSelFrame = File.Exists(charSelFile) ? ($"CharSel_{sourceId}.png") : spriteName;
				string charSelRelPath = File.Exists(charSelFile) ? (relPkgDir + "/charsel.png") : (relPkgDir + "/sprites/" + spriteName);

				int startWpnId = 0;
				string startWpnKey = string.Empty;
				JToken swTok = lv0["startingWeapon"];
				if (swTok != null)
				{
					if (swTok.Type == JTokenType.Integer)
					{
						startWpnId = swTok.Value<int>();
					}
					else if (swTok.Type == JTokenType.String)
					{
						startWpnKey = swTok.Value<string>() ?? string.Empty;
						if (_weaponBySourceOrKey.TryGetValue(startWpnKey, out WeaponDef wdef))
						{
							startWpnId = wdef.WeaponId;
						}
						else if (Enum.TryParse<WeaponType>(startWpnKey, true, out WeaponType vanillaWt))
						{
							startWpnId = (int)vanillaWt;
						}
					}
				}
				if (startWpnId == 0 && meta != null)
				{
					startWpnId = meta.Value<int?>("startingWeaponId") ?? 0;
				}

				ulong workshopId = meta?.Value<ulong?>("workshopItemId") ?? ComputeStableWorkshopId(sourceId);
				int fallbackId = meta?.Value<int?>("fallbackCharId") ?? nextFallbackId++;
				while (_charByRuntimeId.ContainsKey(fallbackId))
				{
					fallbackId = nextFallbackId++;
				}

				var c = new CharacterDef
				{
					SourceId = sourceId,
					Key = key,
					WorkshopItemId = workshopId,
					FallbackCharId = fallbackId,
					StartingWeaponId = startWpnId,
					StartingWeaponKey = startWpnKey,
					Prefix = enLoc?.Value<string>("prefix") ?? lv0.Value<string>("prefix") ?? string.Empty,
					CharName = enLoc?.Value<string>("charName") ?? lv0.Value<string>("charName") ?? sourceId,
					Surname = enLoc?.Value<string>("surname") ?? lv0.Value<string>("surname") ?? string.Empty,
					Description = enLoc?.Value<string>("description") ?? lv0.Value<string>("description") ?? string.Empty,
					TextureName = texName,
					SpriteName = spriteName,
					AnimPrefix = animPrefix,
					WalkingFrames = walkFrames,
					WalkFrameRate = walkRate,
					CharSelTexture = texName,
					CharSelFrame = charSelFrame,
					MaxHp = lv0.Value<float?>("maxHp") ?? 100f,
					Armor = lv0.Value<float?>("armor") ?? 0f,
					Regen = lv0.Value<float?>("regen") ?? 0f,
					MoveSpeed = lv0.Value<float?>("moveSpeed") ?? 1f,
					Power = lv0.Value<float?>("power") ?? 1f,
					Cooldown = lv0.Value<float?>("cooldown") ?? 1f,
					Area = lv0.Value<float?>("area") ?? 1f,
					Speed = lv0.Value<float?>("speed") ?? 1f,
					Duration = lv0.Value<float?>("duration") ?? 1f,
					Amount = lv0.Value<int?>("amount") ?? 0,
					Luck = lv0.Value<float?>("luck") ?? 1f,
					Growth = lv0.Value<float?>("growth") ?? 1f,
					Greed = lv0.Value<float?>("greed") ?? 1f,
					Curse = lv0.Value<float?>("curse") ?? 1f,
					Magnet = lv0.Value<float?>("magnet") ?? 0f,
					Revivals = lv0.Value<int?>("revivals") ?? 0,
					Price = lv0.Value<float?>("price") ?? 0f,
					PassiveKind = meta?.Value<string>("passiveKind") ?? string.Empty,
					PassiveParam1 = meta?.Value<float?>("passiveParam1") ?? 0f,
					PassiveParam2 = meta?.Value<float?>("passiveParam2") ?? 0f,
					PassiveParam3 = meta?.Value<float?>("passiveParam3") ?? 0f,
					PassiveStringParam = meta?.Value<string>("passiveStringParam") ?? string.Empty,
					Scale = meta?.Value<float?>("scale") ?? 1.0f,
					AlwaysLoopWalk = meta?.Value<bool?>("alwaysLoopWalk") ?? false,
					LevelUpCurve = curve,
					PackageDir = relPkgDir,
					CharSelRelPath = charSelRelPath,
					SpritesRelDir = relPkgDir + "/sprites"
				};

				JArray walkOrderArr = (meta?["walkFrameOrder"] as JArray) ?? (lv0["walkFrameOrder"] as JArray);
				if (walkOrderArr != null)
				{
					foreach (JToken tok in walkOrderArr)
					{
						int idx = tok.Value<int>();
						if (idx >= 1)
						{
							c.WalkFrameOrder.Add(idx);
						}
					}
				}
				else if (meta?.Value<bool?>("pingPongWalk") == true)
				{
					c.WalkFrameOrder.AddRange(new[] { 1, 2, 3, 4, 3, 2 });
				}

				for (int i = 1; i <= Math.Max(1, walkFrames); i++)
				{
					c.WalkFiles.Add($"{animPrefix}{i:D2}.png");
				}

				c.AlwaysHidden = lv0["alwaysHidden"]?.Value<bool>() ?? false;
				JArray kwArr = (meta?["keywords"] as JArray) ?? (lv0["keywords"] as JArray) ?? (lv0["tags"] as JArray);
				if (kwArr != null)
				{
					foreach (JToken ktok in kwArr)
					{
						string kw = ktok?.ToString()?.Trim();
						if (!string.IsNullOrEmpty(kw))
						{
							c.Keywords.Add(kw);
						}
					}
				}
				JArray fkwArr = (meta?["factionKeywords"] as JArray) ?? (lv0["factionKeywords"] as JArray) ?? (lv0["factions"] as JArray);
				if (fkwArr != null)
				{
					foreach (JToken ftok in fkwArr)
					{
						string fkw = ftok?.ToString()?.Trim();
						if (!string.IsNullOrEmpty(fkw))
						{
							c.FactionKeywords.Add(fkw);
						}
					}
				}

				RegisterCharacterDef(c);
				loadedCount++;
			}
			catch (Exception ex)
			{
				MelonLogger.Warning($"[IMP] Failed to load Customello package {dir}: {ex.Message}");
			}
		}

		if (loadedCount > 0)
		{
			MelonLogger.Msg($"[IMP] Loaded {loadedCount} Customello character packages from {customRoot}.");
		}
	}

	private static string DeriveAnimPrefix(string spriteName)
	{
		if (string.IsNullOrEmpty(spriteName))
		{
			return string.Empty;
		}
		if (spriteName.EndsWith("01.png", StringComparison.OrdinalIgnoreCase))
		{
			return spriteName.Substring(0, spriteName.Length - 6);
		}
		if (spriteName.EndsWith("1.png", StringComparison.OrdinalIgnoreCase))
		{
			return spriteName.Substring(0, spriteName.Length - 5);
		}
		return Path.GetFileNameWithoutExtension(spriteName);
	}

	private static ulong ComputeStableWorkshopId(string sourceId)
	{
		unchecked
		{
			ulong hash = 14695981039346656037uL;
			foreach (char ch in sourceId)
			{
				hash ^= ch;
				hash *= 1099511628211uL;
			}
			return 6289334261649400000uL + (hash % 100000000uL);
		}
	}

	public static void BindAllocatedCharacterType(CharacterDef def, CharacterType allocated)
	{
		if (def == null)
		{
			return;
		}
		def.FallbackCharId = (int)allocated;
		_charByRuntimeId[(int)allocated] = def;
		if (ModConstants.PrimaryCharacterType == (CharacterType)0)
		{
			ModConstants.PrimaryCharacterType = allocated;
		}
	}

	public static bool TryGetCharacter(CharacterType ct, out CharacterDef def)
	{
		EnsureLoaded();
		return _charByRuntimeId.TryGetValue((int)ct, out def);
	}

	public static bool TryGetCharacterByKey(string key, out CharacterDef def)
	{
		EnsureLoaded();
		if (string.IsNullOrEmpty(key))
		{
			def = null;
			return false;
		}
		return _charByKey.TryGetValue(key, out def) || _charBySourceId.TryGetValue(key, out def);
	}

	public static bool IsCustomCharacter(CharacterType ct)
	{
		EnsureLoaded();
		return _charByRuntimeId.ContainsKey((int)ct);
	}

	public static bool TryGetWeapon(WeaponType wt, out WeaponDef def)
	{
		EnsureLoaded();
		return _weaponById.TryGetValue((int)wt, out def);
	}

	public static bool TryGetWeaponByKey(string key, out WeaponDef def)
	{
		EnsureLoaded();
		if (string.IsNullOrEmpty(key))
		{
			def = null;
			return false;
		}
		return _weaponBySourceOrKey.TryGetValue(key, out def);
	}

	public static bool IsCustomWeapon(WeaponType wt)
	{
		EnsureLoaded();
		return _weaponById.ContainsKey((int)wt);
	}

	public static bool IsCustomAuraWeapon(WeaponType wt)
	{
		EnsureLoaded();
		return _weaponById.TryGetValue((int)wt, out WeaponDef def)
			&& string.Equals(def.Archetype, "Aura", StringComparison.OrdinalIgnoreCase);
	}

	public static bool TryGetEvolutionForBase(WeaponType baseWt, out WeaponDef evoDef)
	{
		EnsureLoaded();
		return _evoByBaseWeaponId.TryGetValue((int)baseWt, out evoDef);
	}

	public static IEnumerable<WeaponDef> GetAllEvolutions()
	{
		EnsureLoaded();
		return _evoByBaseWeaponId.Values;
	}

	public static bool IsCustomTexture(string textureName)
	{
		if (string.IsNullOrEmpty(textureName))
		{
			return false;
		}
		EnsureLoaded();
		return _customTextures.Contains(textureName)
			|| (textureName.StartsWith("character_", StringComparison.OrdinalIgnoreCase) && _customTextures.Contains(textureName));
	}
}
