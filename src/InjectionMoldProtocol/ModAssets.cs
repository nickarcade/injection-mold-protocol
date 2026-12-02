using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppVampireSurvivors.Graphics;
using MelonLoader;
using MelonLoader.Utils;
using UnityEngine;

using Object = UnityEngine.Object;

namespace InjectionMoldProtocol;

internal static class ModAssets
{
	private sealed class LazySpriteEntry
	{
		public string PrimaryName;
		public string PackRelPath;
		public bool PointFilter;
		public float Ppu;
		public string[] Aliases;
		public string AtlasName;
	}

	private static readonly Dictionary<string, Sprite> _spriteCache = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
	private static readonly Dictionary<string, LazySpriteEntry> _lazySources = new Dictionary<string, LazySpriteEntry>(StringComparer.OrdinalIgnoreCase);
	private static readonly Dictionary<string, Texture2D> _texCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
	private static readonly Dictionary<string, List<Sprite>> _animSequenceCache = new Dictionary<string, List<Sprite>>(StringComparer.OrdinalIgnoreCase);

	private static readonly Dictionary<string, Shader> _bundleShaders = new Dictionary<string, Shader>(StringComparer.OrdinalIgnoreCase);
	private static readonly Dictionary<string, Material> _bundleMaterials = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
	private static readonly Dictionary<string, Material> _sharedBundleMaterials = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
	private static AssetBundle _shaderBundle;
	private static bool _shaderBundleAttempted;
	private static AssetBundle _spriteBundle;
	private static bool _spriteBundleAttempted;

	private static bool _loaded;
	private static Material _defaultCharacterMaterial;
	private static Material _defaultVfxMaterial;
	private static Material _additiveVfxMaterial;
	private static Material _alphaSpriteMaterial;
	private static readonly Dictionary<string, Material> _trailMaterialCache = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);

	public static string ResolvedModPackDir { get; private set; }

	public static string DiscoverModPackDirectory()
	{
		if (!string.IsNullOrEmpty(ResolvedModPackDir) && Directory.Exists(ResolvedModPackDir))
		{
			return ResolvedModPackDir;
		}
		string asmDir = Path.GetDirectoryName(typeof(ModAssets).Assembly.Location) ?? string.Empty;
		string userData = MelonEnvironment.UserDataDirectory ?? string.Empty;
		string modsDir = MelonEnvironment.ModsDirectory ?? string.Empty;
		string[] candidates = new string[]
		{
			Path.Combine(userData, ModConstants.PackFolderName),
			Path.Combine(modsDir, ModConstants.PackFolderName),
			Path.Combine(asmDir, ModConstants.PackFolderName),
			Path.Combine(userData, "ModPack"),
			Path.Combine(modsDir, "ModPack")
		};
		foreach (string text in candidates)
		{
			if (!string.IsNullOrEmpty(text) && Directory.Exists(text) &&
				(File.Exists(Path.Combine(text, "roster.json")) ||
				 File.Exists(Path.Combine(text, "weapons.json")) ||
				 Directory.Exists(Path.Combine(text, "CustomCharacters"))))
			{
				ResolvedModPackDir = text;
				return text;
			}
		}
		return null;
	}

	public static Sprite GetPackIconSprite()
	{
		if (!_loaded) EnsureAllSpritesRegistered();
		string[] preferred = new[] { "pack_icon.png", "pack_icon", "Passive_Save.png" };
		foreach (string key in preferred)
		{
			Sprite sp = GetCachedSprite(key);
			if ((Object)(object)sp != (Object)null)
			{
				return sp;
			}
		}
		foreach (var kv in _spriteCache)
		{
			if ((Object)(object)kv.Value != (Object)null)
			{
				return kv.Value;
			}
		}
		return null;
	}

	public static void EnsureShaderBundleLoaded()
	{
		if (_shaderBundleAttempted)
		{
			return;
		}
		_shaderBundleAttempted = true;
		try
		{
			string packDir = DiscoverModPackDirectory();
			string modsDir = MelonEnvironment.ModsDirectory ?? string.Empty;
			string platBundle = OperatingSystem.IsAndroid() ? "imp_shaders_android.bundle" : "imp_shaders_pc.bundle";
			string[] candidates = new string[]
			{
				!string.IsNullOrEmpty(packDir) ? Path.Combine(packDir, platBundle) : string.Empty,
				!string.IsNullOrEmpty(packDir) ? Path.Combine(packDir, "imp_shaders.bundle") : string.Empty,
				!string.IsNullOrEmpty(modsDir) ? Path.Combine(modsDir, platBundle) : string.Empty,
				!string.IsNullOrEmpty(modsDir) ? Path.Combine(modsDir, "imp_shaders.bundle") : string.Empty
			};
			string foundPath = null;
			foreach (string c in candidates)
			{
				if (!string.IsNullOrEmpty(c) && File.Exists(c))
				{
					foundPath = c;
					break;
				}
			}
			if (string.IsNullOrEmpty(foundPath))
			{
				MelonLogger.Msg($"[IMP] {platBundle} / imp_shaders.bundle not present; using Vampire Survivors built-in URP 2D shaders & C# material fallbacks.");
				return;
			}
			_shaderBundle = AssetBundle.LoadFromFile(foundPath);
			if ((Object)(object)_shaderBundle == (Object)null)
			{
				MelonLogger.Warning("[IMP] AssetBundle.LoadFromFile returned null for " + foundPath);
				return;
			}

			var shaderType = Il2CppInterop.Runtime.Il2CppType.Of<Shader>();
			var matType = Il2CppInterop.Runtime.Il2CppType.Of<Material>();

			AssetBundleRequest shReq = _shaderBundle.LoadAllAssetsAsync(shaderType);
			Il2CppReferenceArray<Object> shAssets = (shReq != null) ? shReq.allAssets : null;
			if (shAssets != null)
			{
				for (int i = 0; i < shAssets.Length; i++)
				{
					Object loaded = shAssets[i];
					Shader sh = (loaded != (Object)null) ? loaded.TryCast<Shader>() : null;
					if ((Object)(object)sh != (Object)null && !string.IsNullOrEmpty(((Object)sh).name))
					{
						((Object)sh).hideFlags = (HideFlags)32;
						_bundleShaders[((Object)sh).name] = sh;
					}
				}
			}

			AssetBundleRequest matReq = _shaderBundle.LoadAllAssetsAsync(matType);
			Il2CppReferenceArray<Object> matAssets = (matReq != null) ? matReq.allAssets : null;
			if (matAssets != null)
			{
				for (int i = 0; i < matAssets.Length; i++)
				{
					Object loaded = matAssets[i];
					Material m = (loaded != (Object)null) ? loaded.TryCast<Material>() : null;
					if ((Object)(object)m != (Object)null && !string.IsNullOrEmpty(((Object)m).name))
					{
						((Object)m).hideFlags = (HideFlags)32;
						_bundleMaterials[((Object)m).name] = m;
					}
				}
			}

			MelonLogger.Msg($"[IMP] Loaded {Path.GetFileName(foundPath)} ({_bundleShaders.Count} shaders, {_bundleMaterials.Count} materials).");
		}
		catch (Exception ex)
		{
			MelonLogger.Warning("[IMP] EnsureShaderBundleLoaded warning: " + ex.Message);
		}
	}

	public static Shader GetBundleShader(string shaderName)
	{
		if (string.IsNullOrEmpty(shaderName)) return null;
		if (!_shaderBundleAttempted) EnsureShaderBundleLoaded();
		if (_bundleShaders.TryGetValue(shaderName, out Shader sh) && (Object)(object)sh != (Object)null)
		{
			return sh;
		}
		return Shader.Find(shaderName);
	}

	/// <summary>
	/// Returns a shared cached Material instance when callers do not mutate per-instance shader properties,
	/// preserving dynamic batching and preventing native Material allocations per projectile or ground zone.
	/// </summary>
	public static Material GetSharedBundleMaterial(string materialOrShaderName, Material fallback = null)
	{
		if (string.IsNullOrEmpty(materialOrShaderName))
		{
			return fallback;
		}
		if (_sharedBundleMaterials.TryGetValue(materialOrShaderName, out Material cached) && (Object)(object)cached != (Object)null)
		{
			return cached;
		}
		Material created = CreateBundleMaterial(materialOrShaderName, null);
		if ((Object)(object)created != (Object)null)
		{
			_sharedBundleMaterials[materialOrShaderName] = created;
			return created;
		}
		return fallback;
	}

	public static void PrewarmSprite(string key)
	{
		if (!string.IsNullOrEmpty(key))
		{
			GetAnimationFrames(key);
		}
	}

	public static void EnsureSpriteBundleLoaded()
	{
		if (_spriteBundleAttempted) return;
		_spriteBundleAttempted = true;
		try
		{
			string packDir = DiscoverModPackDirectory();
			string modsDir = MelonEnvironment.ModsDirectory ?? string.Empty;
			string platBundle = OperatingSystem.IsAndroid() ? "imp_sprites_android.bundle" : "imp_sprites_pc.bundle";
			string[] candidates = new string[]
			{
				!string.IsNullOrEmpty(packDir) ? Path.Combine(packDir, platBundle) : string.Empty,
				!string.IsNullOrEmpty(packDir) ? Path.Combine(packDir, "imp_sprites.bundle") : string.Empty,
				!string.IsNullOrEmpty(modsDir) ? Path.Combine(modsDir, platBundle) : string.Empty,
				!string.IsNullOrEmpty(modsDir) ? Path.Combine(modsDir, "imp_sprites.bundle") : string.Empty
			};
			string foundPath = null;
			foreach (string c in candidates)
			{
				if (!string.IsNullOrEmpty(c) && File.Exists(c))
				{
					foundPath = c;
					break;
				}
			}
			if (string.IsNullOrEmpty(foundPath)) return;

			_spriteBundle = AssetBundle.LoadFromFile(foundPath);
			if ((Object)(object)_spriteBundle == (Object)null) return;

			AssetBundleRequest spReq = _spriteBundle.LoadAllAssetsAsync(Il2CppInterop.Runtime.Il2CppType.Of<Sprite>());
			Il2CppReferenceArray<Object> spAssets = (spReq != null) ? spReq.allAssets : null;
			int loadedCount = 0;
			if (spAssets != null)
			{
				for (int i = 0; i < spAssets.Length; i++)
				{
					Object loaded = spAssets[i];
					Sprite sp = (loaded != (Object)null) ? loaded.TryCast<Sprite>() : null;
					if ((Object)(object)sp == (Object)null || string.IsNullOrEmpty(((Object)sp).name)) continue;
					string spName = ((Object)sp).name;
					_spriteCache[spName] = sp;
					_spriteCache[spName + ".png"] = sp;
					if ((Object)(object)sp.texture != (Object)null)
					{
						_texCache[spName] = sp.texture;
					}
					RegisterIntoSpriteManagerAtlas("IMP_Items", sp, spName);
					loadedCount++;
				}
			}
			if (loadedCount > 0)
			{
				MelonLogger.Msg($"[IMP] Loaded {loadedCount} packed sprites from {Path.GetFileName(foundPath)} (bypassing runtime PNG decode).");
			}
		}
		catch (Exception ex)
		{
			MelonLogger.Warning("[IMP] EnsureSpriteBundleLoaded warning: " + ex.Message);
		}
	}

	public static Material CreateBundleMaterial(string materialOrShaderName, Material fallback = null)
	{
		if (string.IsNullOrEmpty(materialOrShaderName))
		{
			if ((Object)(object)fallback != (Object)null)
		{
			Material fbInst = new Material(fallback);
			((Object)fbInst).hideFlags = (HideFlags)32;
			return fbInst;
		}
		return null;
		}
		if (!_shaderBundleAttempted) EnsureShaderBundleLoaded();
		if (_bundleMaterials.TryGetValue(materialOrShaderName, out Material protoMat) && (Object)(object)protoMat != (Object)null)
		{
			Material inst = new Material(protoMat);
			((Object)inst).hideFlags = (HideFlags)32;
			return inst;
		}
		Shader sh = GetBundleShader(materialOrShaderName);
		if ((Object)(object)sh != (Object)null)
		{
			Material inst = new Material(sh);
			((Object)inst).hideFlags = (HideFlags)32;
			return inst;
		}
		if ((Object)(object)fallback != (Object)null)
		{
			Material fbInst = new Material(fallback);
			((Object)fbInst).hideFlags = (HideFlags)32;
			return fbInst;
		}
		return null;
	}

	public static float GetNormalizedSpriteScale(Sprite sp, float desiredWorldSize, float minScale = 0.35f, float maxScale = 1.35f)
	{
		if ((Object)(object)sp == (Object)null)
		{
			return Math.Clamp(desiredWorldSize, minScale, maxScale);
		}
		float ppu = sp.pixelsPerUnit > 1f ? sp.pixelsPerUnit : 100f;
		float nativeMax = Math.Max(sp.rect.width, sp.rect.height) / ppu;
		if (nativeMax <= 0.05f)
		{
			return Math.Clamp(desiredWorldSize, minScale, maxScale);
		}
		return Math.Clamp(desiredWorldSize / nativeMax, minScale, maxScale);
	}

	public static float GetNormalizedSpriteScale(IList<Sprite> frames, float desiredWorldSize, float minScale = 0.35f, float maxScale = 1.35f)
	{
		if (frames == null || frames.Count == 0)
		{
			return Math.Clamp(desiredWorldSize, minScale, maxScale);
		}
		float maxNative = 0f;
		for (int i = 0; i < frames.Count; i++)
		{
			Sprite f = frames[i];
			if ((Object)(object)f == (Object)null) continue;
			float ppu = f.pixelsPerUnit > 1f ? f.pixelsPerUnit : 100f;
			float sz = Math.Max(f.rect.width, f.rect.height) / ppu;
			if (sz > maxNative) maxNative = sz;
		}
		if (maxNative <= 0.05f)
		{
			return Math.Clamp(desiredWorldSize, minScale, maxScale);
		}
		return Math.Clamp(desiredWorldSize / maxNative, minScale, maxScale);
	}

	public static byte[] ReadPackBytes(string relativePath)
	{
		if (string.IsNullOrWhiteSpace(relativePath))
		{
			return null;
		}
		string normalized = relativePath.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
		if (Path.IsPathRooted(normalized) || normalized.StartsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal))
		{
			return null;
		}
		string text = DiscoverModPackDirectory();
		if (!string.IsNullOrEmpty(text))
		{
			string baseFull = Path.GetFullPath(text).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
			string basePrefix = baseFull + Path.DirectorySeparatorChar;
			string fullPath = Path.GetFullPath(Path.Combine(baseFull, normalized));
			StringComparison cmp = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
			if (fullPath.StartsWith(basePrefix, cmp) && File.Exists(fullPath))
			{
				return File.ReadAllBytes(fullPath);
			}
		}
		string name = "ModPack." + relativePath.Replace('/', '.').Replace('\\', '.');
		using Stream stream = typeof(ModAssets).Assembly.GetManifestResourceStream(name);
		if (stream == null)
		{
			return null;
		}
		using MemoryStream memoryStream = new MemoryStream();
		stream.CopyTo(memoryStream);
		return memoryStream.ToArray();
	}

	public static string ReadPackText(string relativePath)
	{
		byte[] array = ReadPackBytes(relativePath);
		if (array == null)
		{
			return null;
		}
		return Encoding.UTF8.GetString(array);
	}

	private static Material SanitizeSpriteMaterial(Material mat, bool clearKeywords = true, bool clearMainTex = false)
	{
		if ((Object)(object)mat == (Object)null)
		{
			return null;
		}
		((Object)mat).hideFlags = (HideFlags)32;
		if (clearKeywords)
		{
			try { mat.shaderKeywords = System.Array.Empty<string>(); } catch { }
		}
		try { mat.color = Color.white; } catch { }
		try { if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white); } catch { }
		try { if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white); } catch { }
		try { if (mat.HasProperty("_RendererColor")) mat.SetColor("_RendererColor", Color.white); } catch { }
		try { if (mat.HasProperty("_ApplyTint")) mat.SetFloat("_ApplyTint", 0f); } catch { }
		try { if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", Color.clear); } catch { }
		try { if (mat.HasProperty("_ApplyTintFill")) mat.SetFloat("_ApplyTintFill", 0f); } catch { }
		try { if (mat.HasProperty("_TintFillColor")) mat.SetColor("_TintFillColor", new Color(1f, 1f, 1f, 0f)); } catch { }
		try { if (mat.HasProperty("_TintFillAmount")) mat.SetFloat("_TintFillAmount", 0f); } catch { }
		try { if (mat.HasProperty("_TintFillMultiplier")) mat.SetFloat("_TintFillMultiplier", 0f); } catch { }
		try { if (mat.HasProperty("_ApplyOutline")) mat.SetFloat("_ApplyOutline", 0f); } catch { }
		try { if (mat.HasProperty("_OutlineColor")) mat.SetColor("_OutlineColor", Color.clear); } catch { }
		try { if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.clear); } catch { }
		if (clearMainTex)
		{
			try { if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", null); } catch { }
		}
		return mat;
	}

	private static Material FindExactLoadedMaterial(string exactMaterialName, string exactShaderName)
	{
		Material shaderMatch = null;
		foreach (Material item in Resources.FindObjectsOfTypeAll<Material>())
		{
			if ((Object)(object)item == (Object)null) continue;
			string mn = ((Object)item).name ?? string.Empty;
			if (!string.IsNullOrEmpty(exactMaterialName) && string.Equals(mn, exactMaterialName, StringComparison.OrdinalIgnoreCase))
			{
				return item;
			}
			if ((Object)(object)shaderMatch == (Object)null && !string.IsNullOrEmpty(exactShaderName) && (Object)(object)item.shader != (Object)null)
			{
				string sn = ((Object)item.shader).name ?? string.Empty;
				if (string.Equals(sn, exactShaderName, StringComparison.OrdinalIgnoreCase))
				{
					shaderMatch = item;
				}
			}
		}
		return shaderMatch;
	}

	public static Material GetCharacterMaterial()
	{
		if ((Object)(object)_defaultCharacterMaterial != (Object)null)
		{
			return _defaultCharacterMaterial;
		}
		Material proto = FindExactLoadedMaterial("DefaultCharacterSprite", "Shader Graphs/BaseSpriteShader");
		if ((Object)(object)proto != (Object)null)
		{
			_defaultCharacterMaterial = SanitizeSpriteMaterial(new Material(proto));
			MelonLogger.Msg($"[IMP] CharacterMaterial: cloned '{((Object)proto).name}' (shader='{((Object)_defaultCharacterMaterial.shader)?.name}').");
			return _defaultCharacterMaterial;
		}
		Shader val = Shader.Find("Shader Graphs/BaseSpriteShader") ?? Shader.Find("Sprites/Default");
		if ((Object)(object)val != (Object)null)
		{
			_defaultCharacterMaterial = SanitizeSpriteMaterial(new Material(val));
			MelonLogger.Msg($"[IMP] CharacterMaterial: created from shader '{((Object)val).name}'.");
		}
		return _defaultCharacterMaterial;
	}

	public static Material GetAlphaSpriteMaterial()
	{
		if ((Object)(object)_alphaSpriteMaterial != (Object)null)
		{
			return _alphaSpriteMaterial;
		}
		if (!_shaderBundleAttempted) EnsureShaderBundleLoaded();
		foreach (KeyValuePair<string, Material> kv in _bundleMaterials)
		{
			if (kv.Key.EndsWith("BaseSprite", StringComparison.OrdinalIgnoreCase) && (Object)(object)kv.Value != (Object)null)
			{
				_alphaSpriteMaterial = SanitizeSpriteMaterial(new Material(kv.Value));
				MelonLogger.Msg($"[IMP] AlphaSpriteMaterial: cloned bundle '{kv.Key}'.");
				return _alphaSpriteMaterial;
			}
		}
		Material baseChar = GetCharacterMaterial();
		if ((Object)(object)baseChar != (Object)null)
		{
			_alphaSpriteMaterial = SanitizeSpriteMaterial(new Material(baseChar));
			MelonLogger.Msg($"[IMP] AlphaSpriteMaterial: isolated clone from CharacterMaterial (shader='{((Object)_alphaSpriteMaterial.shader)?.name}').");
			return _alphaSpriteMaterial;
		}
		Shader sh = Shader.Find("Shader Graphs/BaseSpriteShader") ?? Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default") ?? Shader.Find("Sprites/Default");
		if ((Object)(object)sh != (Object)null)
		{
			_alphaSpriteMaterial = SanitizeSpriteMaterial(new Material(sh));
			MelonLogger.Msg($"[IMP] AlphaSpriteMaterial: created from shader '{((Object)sh).name}'.");
		}
		return _alphaSpriteMaterial;
	}

	public static Material GetVfxMaterial(bool additive)
	{
		if (additive && (Object)(object)_additiveVfxMaterial != (Object)null)
		{
			return _additiveVfxMaterial;
		}
		if (!additive && (Object)(object)_defaultVfxMaterial != (Object)null)
		{
			return _defaultVfxMaterial;
		}
		if (!additive)
		{
			_defaultVfxMaterial = GetAlphaSpriteMaterial();
			return _defaultVfxMaterial;
		}
		Material proto = FindExactLoadedMaterial("BaseAdditiveSpriteShader", "Shader Graphs/BaseAdditiveSpriteShader");
		if ((Object)(object)proto != (Object)null)
		{
			_additiveVfxMaterial = SanitizeSpriteMaterial(new Material(proto));
			MelonLogger.Msg($"[IMP] AdditiveVfxMaterial: cloned '{((Object)proto).name}' (shader='{((Object)_additiveVfxMaterial.shader)?.name}').");
			return _additiveVfxMaterial;
		}
		Shader sh = Shader.Find("Shader Graphs/BaseAdditiveSpriteShader") ?? Shader.Find("Custom/2D/Sprite-Unlit-Default-Additive") ?? Shader.Find("Custom/VFXSpriteAdditive") ?? Shader.Find("Sprites/Default");
		if ((Object)(object)sh != (Object)null)
		{
			_additiveVfxMaterial = SanitizeSpriteMaterial(new Material(sh));
			MelonLogger.Msg($"[IMP] AdditiveVfxMaterial: created from shader '{((Object)sh).name}'.");
		}
		return _additiveVfxMaterial;
	}

	private static void RegisterIntoSpriteManagerAtlas(string atlasName, Sprite sprite, string spriteKey)
	{
		if (string.IsNullOrEmpty(atlasName) || (Object)(object)sprite == (Object)null)
		{
			return;
		}
		try
		{
			if (SpriteManager.SpriteTextureCache != null)
			{
				Il2CppSystem.Collections.Generic.Dictionary<string, Sprite> dict;
				if (!SpriteManager.SpriteTextureCache.ContainsKey(atlasName))
				{
					dict = new Il2CppSystem.Collections.Generic.Dictionary<string, Sprite>();
					SpriteManager.SpriteTextureCache[atlasName] = dict;
				}
				else
				{
					dict = SpriteManager.SpriteTextureCache[atlasName];
				}
				if (dict != null)
				{
					dict[spriteKey] = sprite;
					string noExt = Path.GetFileNameWithoutExtension(spriteKey);
					if (!string.IsNullOrEmpty(noExt))
					{
						dict[noExt] = sprite;
					}
				}
			}
		}
		catch
		{
		}
	}

	private static bool ShouldUsePointFilter(string vfxName)
	{
		if (string.IsNullOrEmpty(vfxName))
		{
			return false;
		}
		if (vfxName.IndexOf("Aura", StringComparison.OrdinalIgnoreCase) >= 0 ||
			vfxName.IndexOf("Circle", StringComparison.OrdinalIgnoreCase) >= 0 ||
			vfxName.IndexOf("Glow", StringComparison.OrdinalIgnoreCase) >= 0 ||
			vfxName.IndexOf("Fog", StringComparison.OrdinalIgnoreCase) >= 0)
		{
			return false;
		}
		return true;
	}

	private static void IndexLazySprite(string primaryName, string packRelPath, bool pointFilter, float ppu, string[] aliases, string atlasName)
	{
		if (string.IsNullOrEmpty(primaryName) || string.IsNullOrEmpty(packRelPath))
		{
			return;
		}
		var entry = new LazySpriteEntry
		{
			PrimaryName = primaryName,
			PackRelPath = packRelPath,
			PointFilter = pointFilter,
			Ppu = ppu,
			Aliases = aliases,
			AtlasName = atlasName
		};
		_lazySources[primaryName] = entry;
		string noExt = Path.GetFileNameWithoutExtension(primaryName);
		if (!string.IsNullOrEmpty(noExt))
		{
			_lazySources[noExt] = entry;
		}
		if (aliases != null)
		{
			foreach (string a in aliases)
			{
				if (!string.IsNullOrEmpty(a))
				{
					_lazySources[a] = entry;
				}
			}
		}
	}

	public static void EnsureCharacterWalkFramesLoaded(CharacterDef c)
	{
		if (c == null)
		{
			return;
		}
		int frames = Math.Max(1, c.WalkingFrames);
		for (int i = 1; i <= frames; i++)
		{
			string fn = $"{c.AnimPrefix}{i:D2}.png";
			GetCachedSprite(fn);
		}
	}

	public static void EnsureAllSpritesRegistered()
	{
		if (_loaded)
		{
			return;
		}
		_loaded = true;
		EnsureShaderBundleLoaded();
		EnsureSpriteBundleLoaded();
		ModContentCatalog.EnsureLoaded();
		int eagerCount = 0;
		int lazyCount = 0;

		foreach (CharacterDef c in ModContentCatalog.Characters)
		{
			string atlas = !string.IsNullOrEmpty(c.TextureName) ? c.TextureName : "character_custom";
			string spritesDir = !string.IsNullOrEmpty(c.SpritesRelDir) ? c.SpritesRelDir : "sprites";

			if (!string.IsNullOrEmpty(c.CharSelFrame))
			{
				string noExt = Path.GetFileNameWithoutExtension(c.CharSelFrame);
				string charSelPath = !string.IsNullOrEmpty(c.CharSelRelPath) ? c.CharSelRelPath : ("sprites/" + c.CharSelFrame);
				Sprite sp = LoadSpriteAsset(c.CharSelFrame, charSelPath, pointFilter: true, 100f, new string[] { noExt }, atlas);
				if (sp != null)
				{
					eagerCount++;
				}
			}

			int frames = Math.Max(1, c.WalkingFrames);
			for (int i = 1; i <= frames; i++)
			{
				string fn = $"{c.AnimPrefix}{i:D2}.png";
				string noExt = Path.GetFileNameWithoutExtension(fn);
				string relPath = spritesDir + "/" + fn;
				string[] aliases = new string[]
				{
					noExt,
					$"{c.AnimPrefix}{i}",
					$"{c.AnimPrefix}{i}.png"
				};
				if (i == 1)
				{
					if (LoadSpriteAsset(fn, relPath, pointFilter: true, 100f, aliases, atlas) != null)
					{
						eagerCount++;
					}
				}
				else
				{
					IndexLazySprite(fn, relPath, pointFilter: true, 100f, aliases, atlas);
					lazyCount++;
				}
			}
		}

		foreach (WeaponDef w in ModContentCatalog.Weapons)
		{
			string atlas = !string.IsNullOrEmpty(w.Texture) ? w.Texture : "40K_Items";
			if (!string.IsNullOrEmpty(w.FrameName))
			{
				string noExt = Path.GetFileNameWithoutExtension(w.FrameName);
				if (LoadSpriteAsset(w.FrameName, "icons/" + w.FrameName, pointFilter: true, 100f, new string[] { noExt }, atlas) != null)
				{
					eagerCount++;
				}
			}

			IndexOptionalVfx(w.ProjectileSprite, atlas, ref lazyCount);
			IndexOptionalVfx(w.ExplosionSprite, atlas, ref lazyCount);
			IndexOptionalVfx(w.AuraBaseSprite, atlas, ref lazyCount);
			IndexOptionalVfx(w.AuraPulseSprite, atlas, ref lazyCount);
			IndexOptionalVfx(w.AuraCircleSprite, atlas, ref lazyCount);
			if (w.VfxFrames != null)
			{
				foreach (string vf in w.VfxFrames)
				{
					IndexOptionalVfx(vf, atlas, ref lazyCount);
				}
			}
		}

		string packDir = DiscoverModPackDirectory();
		if (!string.IsNullOrEmpty(packDir))
		{
			string vfxDir = Path.Combine(packDir, "vfx");
			if (Directory.Exists(vfxDir))
			{
				foreach (string full in Directory.GetFiles(vfxDir, "*.png"))
				{
					string fn = Path.GetFileName(full);
					IndexOptionalVfx(fn, "40K_Items", ref lazyCount);
				}
			}
		}

		MelonLogger.Msg($"[IMP] ModAssets initialized: {eagerCount} eager UI sprites, {lazyCount} lazy walk/VFX sprites indexed ({_spriteCache.Count} cached keys).");
	}

	private static void IndexOptionalVfx(string vfxName, string atlas, ref int count)
	{
		if (string.IsNullOrEmpty(vfxName) || _spriteCache.ContainsKey(vfxName) || _lazySources.ContainsKey(vfxName))
		{
			return;
		}
		string noExt = Path.GetFileNameWithoutExtension(vfxName);
		bool point = ShouldUsePointFilter(vfxName);
		IndexLazySprite(vfxName, "vfx/" + vfxName, pointFilter: point, 100f, new string[] { noExt }, atlas);
		count++;
	}

	public static Sprite GetCachedSprite(string key)
	{
		if (string.IsNullOrEmpty(key))
		{
			return null;
		}
		if (!_loaded)
		{
			EnsureAllSpritesRegistered();
		}
		if (_spriteCache.TryGetValue(key, out Sprite value))
		{
			return value;
		}
		string withPng = key.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? key : (key + ".png");
		if (_spriteCache.TryGetValue(withPng, out value))
		{
			return value;
		}
		string stripped = Path.GetFileNameWithoutExtension(key);
		if (!string.IsNullOrEmpty(stripped) && _spriteCache.TryGetValue(stripped, out value))
		{
			return value;
		}

		if (_lazySources.TryGetValue(key, out LazySpriteEntry lazy) ||
			_lazySources.TryGetValue(withPng, out lazy) ||
			(!string.IsNullOrEmpty(stripped) && _lazySources.TryGetValue(stripped, out lazy)))
		{
			return LoadSpriteAsset(lazy.PrimaryName, lazy.PackRelPath, lazy.PointFilter, lazy.Ppu, lazy.Aliases, lazy.AtlasName);
		}

		// Fallback: if *_1.png is requested but sequence starts at _0 or _2.._9, resolve first available frame
		if (!string.IsNullOrEmpty(stripped) && stripped.EndsWith("_1", StringComparison.Ordinal))
		{
			string stem = stripped.Substring(0, stripped.Length - 2);
			for (int idx = 0; idx <= 12; idx++)
			{
				if (idx == 1) continue;
				string alt = $"{stem}_{idx}.png";
				if (_lazySources.TryGetValue(alt, out lazy))
				{
					return LoadSpriteAsset(lazy.PrimaryName, lazy.PackRelPath, lazy.PointFilter, lazy.Ppu, lazy.Aliases, lazy.AtlasName);
				}
			}
		}
		return null;
	}

	public static Texture2D GetCachedTexture(string key)
	{
		if (string.IsNullOrEmpty(key))
		{
			return null;
		}
		if (!_loaded)
		{
			EnsureAllSpritesRegistered();
		}
		if (_texCache.TryGetValue(key, out Texture2D value))
		{
			return value;
		}
		Sprite sp = GetCachedSprite(key);
		return ((Object)(object)sp != (Object)null) ? sp.texture : null;
	}

	public static Material GetTrailMaterial(bool additive, string textureKey = null, string bundleMaterialName = null)
	{
		string cacheKey = (bundleMaterialName ?? string.Empty) + "|" + (additive ? "ADD:" : "ALPHA:") + (textureKey ?? string.Empty);
		if (_trailMaterialCache.TryGetValue(cacheKey, out Material cached) && (Object)(object)cached != (Object)null)
		{
			return cached;
		}
		Material baseMat = !string.IsNullOrEmpty(bundleMaterialName)
			? CreateBundleMaterial(bundleMaterialName, null)
			: null;
		if ((Object)(object)baseMat == (Object)null)
		{
			// Search Vampire Survivors built-in trail materials / shaders first (Trails/SpriteAdditive / Trails/Sprite / AtlasRectTrail*)
			string targetTrail = additive ? "SpriteTrailAdditive" : "SpriteTrail";
			string altTrail = additive ? "AtlasRectTrailAdditiveMat" : "AtlasRectTrailMat";
			foreach (Material item in Resources.FindObjectsOfTypeAll<Material>())
			{
				if ((Object)(object)item == (Object)null) continue;
				string mn = ((Object)item).name ?? string.Empty;
				if (string.Equals(mn, targetTrail, StringComparison.OrdinalIgnoreCase) ||
					string.Equals(mn, altTrail, StringComparison.OrdinalIgnoreCase))
				{
					baseMat = item;
					break;
				}
			}
			if ((Object)(object)baseMat == (Object)null)
			{
				Shader trSh = Shader.Find(additive ? "Trails/SpriteAdditive" : "Trails/Sprite")
					?? Shader.Find(additive ? "Custom/AtlasRectTrailAdditive" : "Custom/AtlasRectTrail")
					?? Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default")
					?? Shader.Find("Sprites/Default");
				if ((Object)(object)trSh != (Object)null)
				{
					baseMat = new Material(trSh) { hideFlags = (HideFlags)32 };
				}
			}
		}
		if ((Object)(object)baseMat == (Object)null)
		{
			baseMat = additive ? GetVfxMaterial(additive: true) : GetAlphaSpriteMaterial();
		}
		Material mat = ((Object)(object)baseMat != (Object)null)
			? SanitizeSpriteMaterial(new Material(baseMat), clearKeywords: false)
			: SanitizeSpriteMaterial(new Material(Shader.Find("Sprites/Default")), clearKeywords: false);
		if (!string.IsNullOrEmpty(textureKey))
		{
			Texture2D tex = GetCachedTexture(textureKey);
			if ((Object)(object)tex != (Object)null)
			{
				((Texture)tex).wrapMode = (TextureWrapMode)0;
				try { mat.mainTexture = (Texture)(object)tex; } catch { }
				try { mat.SetTexture("_MainTex", (Texture)(object)tex); } catch { }
			}
		}
		_trailMaterialCache[cacheKey] = mat;
		return mat;
	}

	public static bool HasSpriteOrLazy(string key)
	{
		if (string.IsNullOrEmpty(key))
		{
			return false;
		}
		if (!_loaded)
		{
			EnsureAllSpritesRegistered();
		}
		if (_spriteCache.ContainsKey(key) || _lazySources.ContainsKey(key))
		{
			return true;
		}
		string withPng = key.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? key : (key + ".png");
		if (_spriteCache.ContainsKey(withPng) || _lazySources.ContainsKey(withPng))
		{
			return true;
		}
		string stripped = Path.GetFileNameWithoutExtension(key);
		return !string.IsNullOrEmpty(stripped) && (_spriteCache.ContainsKey(stripped) || _lazySources.ContainsKey(stripped));
	}

	public static List<Sprite> GetAnimationFrames(string spriteNameOrPrefix)
	{
		if (string.IsNullOrEmpty(spriteNameOrPrefix))
		{
			return null;
		}
		if (!_loaded)
		{
			EnsureAllSpritesRegistered();
		}
		if (_animSequenceCache.TryGetValue(spriteNameOrPrefix, out List<Sprite> cached))
		{
			return cached;
		}

		string stem = Path.GetFileNameWithoutExtension(spriteNameOrPrefix);
		List<Sprite> result = new List<Sprite>();

		string baseStem = stem;
		bool hasIsoIdx = false;
		int lastUnderscore = stem.LastIndexOf('_');
		if (lastUnderscore > 0 && lastUnderscore < stem.Length - 1)
		{
			string suffix = stem.Substring(lastUnderscore + 1);
			if (suffix.Length >= 2 && (suffix[0] == 'i' || suffix[0] == 'I') && int.TryParse(suffix.Substring(1), out _))
			{
				baseStem = stem.Substring(0, lastUnderscore);
				hasIsoIdx = true;
			}
			else if (int.TryParse(suffix, out _))
			{
				baseStem = stem.Substring(0, lastUnderscore);
			}
		}

		if (hasIsoIdx)
		{
			for (int i = 0; i <= 24; i++)
			{
				string cand = $"{baseStem}_i{i:D2}.png";
				string cand0 = $"{baseStem}_i{i:D2}_0.png";
				string hit = HasSpriteOrLazy(cand) ? cand : (HasSpriteOrLazy(cand0) ? cand0 : null);
				if (hit != null)
				{
					Sprite sp = GetCachedSprite(hit);
					if ((Object)(object)sp != (Object)null) result.Add(sp);
				}
			}
		}

		if (result.Count == 0)
		{
			for (int i = 0; i <= 32; i++)
			{
				string cand1 = $"{baseStem}_{i}.png";
				string cand2 = $"{baseStem}_{i:D2}.png";
				string cand0 = $"{baseStem}_{i}_0.png";
				string hit = HasSpriteOrLazy(cand1) ? cand1 : (HasSpriteOrLazy(cand2) ? cand2 : (HasSpriteOrLazy(cand0) ? cand0 : null));
				if (hit != null)
				{
					Sprite sp = GetCachedSprite(hit);
					if ((Object)(object)sp != (Object)null) result.Add(sp);
				}
				else if (result.Count > 0 && i > 2)
				{
					break;
				}
			}
		}

		if (result.Count <= 1)
		{
			int digitStart = stem.Length;
			while (digitStart > 0 && char.IsDigit(stem[digitStart - 1]))
			{
				digitStart--;
			}
			string prefixNoDigit = (digitStart > 0 && digitStart < stem.Length) ? stem.Substring(0, digitStart) : (HasSpriteOrLazy(stem + "0000.png") ? stem : null);
			int digitWidth = (digitStart > 0 && digitStart < stem.Length) ? (stem.Length - digitStart) : 4;
			if (!string.IsNullOrEmpty(prefixNoDigit))
			{
				List<Sprite> directList = new List<Sprite>();
				for (int i = 0; i <= 16; i++)
				{
					string cand = prefixNoDigit + i.ToString("D" + digitWidth) + ".png";
					if (HasSpriteOrLazy(cand))
					{
						Sprite sp = GetCachedSprite(cand);
						if ((Object)(object)sp != (Object)null) directList.Add(sp);
					}
					else if (directList.Count > 0 && i > 2)
					{
						break;
					}
				}
				if (directList.Count > result.Count)
				{
					result = directList;
				}
			}
		}

		if (result.Count == 0)
		{
			Sprite single = GetCachedSprite(spriteNameOrPrefix);
			if ((Object)(object)single != (Object)null)
			{
				result.Add(single);
			}
		}

		_animSequenceCache[spriteNameOrPrefix] = result;
		return result;
	}

	private static Sprite LoadSpriteAsset(string primaryName, string packRelPath, bool pointFilter, float ppu, string[] aliases, string atlasName)
	{
		if (_spriteCache.TryGetValue(primaryName, out Sprite existing))
		{
			RegisterIntoSpriteManagerAtlas(atlasName, existing, primaryName);
			return existing;
		}
		byte[] array = ReadPackBytes(packRelPath);
		if (array == null)
		{
			MelonLogger.Warning("[IMP] Missing asset " + packRelPath);
			return null;
		}
		return LoadSpriteBytes(primaryName, array, pointFilter, ppu, aliases, atlasName);
	}

	private static byte[] DecodePngRgba32BottomUp(byte[] png, out int width, out int height)
	{
		width = 0;
		height = 0;
		if (png == null || png.Length < 33)
		{
			return null;
		}
		if (png[0] != 137 || png[1] != 80 || png[2] != 78 || png[3] != 71 || png[4] != 13 || png[5] != 10 || png[6] != 26 || png[7] != 10)
		{
			return null;
		}
		int num = 8;
		byte b2 = 0;
		byte b3 = 0;
		byte b4 = 0;
		byte[] array = null;
		byte[] array2 = null;
		using (MemoryStream memoryStream = new MemoryStream())
		{
			int num2;
			int num3;
			for (; num + 12 <= png.Length; num = num3 + num2 + 4)
			{
				num2 = ReadBE32(png, num);
				string @string = Encoding.ASCII.GetString(png, num + 4, 4);
				num3 = num + 8;
				if (num2 < 0 || num3 > png.Length - 4 || num2 > png.Length - 4 - num3)
				{
					break;
				}
				if (@string == "IHDR" && num2 >= 13)
				{
					width = ReadBE32(png, num3);
					height = ReadBE32(png, num3 + 4);
					b2 = png[num3 + 8];
					b3 = png[num3 + 9];
					b4 = png[num3 + 12];
					continue;
				}
				switch (@string)
				{
				case "PLTE":
					array = new byte[num2];
					Buffer.BlockCopy(png, num3, array, 0, num2);
					continue;
				case "tRNS":
					array2 = new byte[num2];
					Buffer.BlockCopy(png, num3, array2, 0, num2);
					continue;
				case "IDAT":
					memoryStream.Write(png, num3, num2);
					continue;
				default:
					continue;
				case "IEND":
					break;
				}
				break;
			}
			if (width <= 0 || height <= 0 || width > 8192 || height > 8192 || b2 != 8 || b4 != 0)
			{
				return null;
			}
			int num4 = b3 switch
			{
				0 => 1,
				2 => 3,
				3 => 1,
				4 => 2,
				6 => 4,
				_ => 0,
			};
			if (num4 == 0)
			{
				return null;
			}
			long strideLong = (long)width * num4;
			long expectedRawLong = (long)height * (strideLong + 1L);
			long expectedRgbaLong = (long)width * height * 4L;
			const long MaxDecodedBytes = 256L * 1024L * 1024L;
			if (strideLong <= 0 || expectedRawLong <= 0 || expectedRawLong > MaxDecodedBytes || expectedRgbaLong <= 0 || expectedRgbaLong > MaxDecodedBytes)
			{
				return null;
			}
			int num5 = (int)strideLong;
			int expectedRaw = (int)expectedRawLong;
			memoryStream.Position = 0L;
			byte[] array3;
			using (ZLibStream zLibStream = new ZLibStream(memoryStream, CompressionMode.Decompress))
			{
				using MemoryStream memoryStream2 = new MemoryStream(expectedRaw);
				byte[] chunkBuf = new byte[16384];
				long totalRead = 0;
				int read;
				while ((read = zLibStream.Read(chunkBuf, 0, chunkBuf.Length)) > 0)
				{
					totalRead += read;
					if (totalRead > MaxDecodedBytes)
					{
						return null;
					}
					memoryStream2.Write(chunkBuf, 0, read);
				}
				array3 = memoryStream2.ToArray();
			}
			if (array3.Length < expectedRaw)
			{
				return null;
			}
			byte[] array4 = new byte[num5];
			byte[] array5 = new byte[num5];
			byte[] array6 = new byte[(int)expectedRgbaLong];
			for (int i = 0; i < height; i++)
			{
				int num6 = i * (num5 + 1);
				byte b5 = array3[num6];
				for (int j = 0; j < num5; j++)
				{
					byte b6 = array3[num6 + 1 + j];
					byte b7 = (byte)((j >= num4) ? array5[j - num4] : 0);
					byte b8 = array4[j];
					byte c2 = (byte)((j >= num4) ? array4[j - num4] : 0);
					array5[j] = b5 switch
					{
						0 => b6,
						1 => (byte)(b6 + b7),
						2 => (byte)(b6 + b8),
						3 => (byte)(b6 + (b7 + b8 >> 1)),
						4 => (byte)(b6 + Paeth(b7, b8, c2)),
						_ => b6,
					};
				}
				int num8 = (height - 1 - i) * width * 4;
				for (int k = 0; k < width; k++)
				{
					int num9 = num8 + k * 4;
					switch (b3)
					{
					case 6:
						array6[num9] = array5[k * 4];
						array6[num9 + 1] = array5[k * 4 + 1];
						array6[num9 + 2] = array5[k * 4 + 2];
						array6[num9 + 3] = array5[k * 4 + 3];
						break;
					case 2:
						array6[num9] = array5[k * 3];
						array6[num9 + 1] = array5[k * 3 + 1];
						array6[num9 + 2] = array5[k * 3 + 2];
						array6[num9 + 3] = byte.MaxValue;
						break;
					case 4:
						array6[num9] = (array6[num9 + 1] = (array6[num9 + 2] = array5[k * 2]));
						array6[num9 + 3] = array5[k * 2 + 1];
						break;
					case 0:
						array6[num9] = (array6[num9 + 1] = (array6[num9 + 2] = array5[k]));
						array6[num9 + 3] = byte.MaxValue;
						break;
					case 3:
					{
						int num10 = array5[k];
						if (array != null && num10 * 3 + 2 < array.Length)
						{
							array6[num9] = array[num10 * 3];
							array6[num9 + 1] = array[num10 * 3 + 1];
							array6[num9 + 2] = array[num10 * 3 + 2];
						}
						array6[num9 + 3] = ((array2 != null && num10 < array2.Length) ? array2[num10] : byte.MaxValue);
						break;
					}
					}
				}
				Buffer.BlockCopy(array5, 0, array4, 0, num5);
			}
			return array6;
		}
		static byte Paeth(byte a, byte b, byte c)
		{
			int num11 = a + b - c;
			int num12 = Math.Abs(num11 - a);
			int num13 = Math.Abs(num11 - b);
			int num14 = Math.Abs(num11 - c);
			if (num12 <= num13 && num12 <= num14) return a;
			if (num13 > num14) return c;
			return b;
		}
		static int ReadBE32(byte[] b, int o)
		{
			return (b[o] << 24) | (b[o + 1] << 16) | (b[o + 2] << 8) | b[o + 3];
		}
	}

	private static Sprite LoadSpriteBytes(string primaryName, byte[] pngBytes, bool pointFilter, float ppu, string[] aliases, string atlasName)
	{
		byte[] array = DecodePngRgba32BottomUp(pngBytes, out int width, out int height);
		if (array == null)
		{
			MelonLogger.Error("[IMP] Pure-C# PNG decode failed for " + primaryName);
			return null;
		}
		Texture2D val = new Texture2D(width, height, (TextureFormat)4, false);
		((Object)val).hideFlags = (HideFlags)32;
		((Texture)val).filterMode = (FilterMode)(pointFilter ? 0 : 1);
		((Texture)val).wrapMode = (TextureWrapMode)1;
		Il2CppStructArray<byte> val2 = new Il2CppStructArray<byte>((long)array.Length);
		for (int i = 0; i < array.Length; i++)
		{
			((Il2CppArrayBase<byte>)(object)val2)[i] = array[i];
		}
		val.LoadRawTextureData(val2);
		val.Apply(false, false);
		((Object)val).name = primaryName;
		_texCache[primaryName] = val;
		Vector2 pivot = new Vector2(0.5f, 0.5f);
		Sprite val4 = Sprite.Create(val, new Rect(0f, 0f, (float)((Texture)val).width, (float)((Texture)val).height), pivot, ppu);
		((Object)val4).hideFlags = (HideFlags)32;
		((Object)val4).name = primaryName;
		_spriteCache[primaryName] = val4;
		RegisterIntoSpriteManagerAtlas(atlasName, val4, primaryName);
		try
		{
			SpriteManager.RegisterSprite(val4);
		}
		catch
		{
		}
		if (aliases != null)
		{
			foreach (string text in aliases)
			{
				if (!string.IsNullOrEmpty(text) && !string.Equals(text, primaryName, StringComparison.OrdinalIgnoreCase))
				{
					_spriteCache[text] = val4;
					try
					{
						Sprite aliasSprite = Sprite.Create(val, new Rect(0f, 0f, (float)((Texture)val).width, (float)((Texture)val).height), pivot, ppu);
						((Object)aliasSprite).hideFlags = (HideFlags)32;
						((Object)aliasSprite).name = text;
						SpriteManager.RegisterSprite(aliasSprite);
					}
					catch
					{
					}
				}
			}
		}
		return val4;
	}
}
