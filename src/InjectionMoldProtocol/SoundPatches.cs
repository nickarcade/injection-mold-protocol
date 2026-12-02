using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppVampireSurvivors.Data;
using Il2CppVampireSurvivors.Framework;
using MelonLoader;
using MelonLoader.Utils;
using UnityEngine;

using Object = UnityEngine.Object;

namespace InjectionMoldProtocol;

internal static class SoundPatches
{
	private const int MaxLoadedSoundPoolClips = 24;
	private const int AudioSourcePoolSize = 10;

	// Cross-platform Unity AssetBundle AudioClip cache (PC & Android)
	private static AssetBundle _audioBundle;
	private static readonly Dictionary<string, AudioClip> _bundleClips = new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);
	private static readonly AudioSource[] _audioSources = new AudioSource[AudioSourcePoolSize];
	private static GameObject _audioHost;
	private static int _nextSourceIdx;

	// AndroidJNI SoundPool backend (resolved via reflection so PC builds do not require UnityEngine.AndroidJNIModule.dll)
	private static Type _androidJniType;
	private static Type _jvalueType;
	private static MethodInfo _findClassMethod;
	private static MethodInfo _getMethodIdMethod;
	private static MethodInfo _newObjectMethod;
	private static MethodInfo _newGlobalRefMethod;
	private static MethodInfo _deleteLocalRefMethod;
	private static MethodInfo _exceptionOccurredMethod;
	private static MethodInfo _exceptionClearMethod;
	private static MethodInfo _newStringUtfMethod;
	private static MethodInfo _callIntMethod;
	private static MethodInfo _callBooleanMethod;
	private static FieldInfo _jvalueIntField;
	private static FieldInfo _jvalueFloatField;
	private static FieldInfo _jvalueObjField;

	private static IntPtr _soundPoolRef = IntPtr.Zero;
	private static IntPtr _loadMethodId = IntPtr.Zero;
	private static IntPtr _unloadMethodId = IntPtr.Zero;
	private static IntPtr _playMethodId = IntPtr.Zero;

	private static bool _initAttempted;
	private static string _resolvedAudioDir;
	private static readonly Dictionary<string, int> _soundIds = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
	private static readonly List<string> _lruClips = new List<string>();
	private static readonly Dictionary<string, float> _lastPlayTime = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);

	internal static int SuppressVanillaSfxDepth;

	[DllImport("winmm.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern bool PlaySoundW(string pszSound, IntPtr hmod, uint fdwSound);

	private const uint SND_ASYNC = 0x0001;
	private const uint SND_NODEFAULT = 0x0002;
	private const uint SND_FILENAME = 0x00020000;

	internal static bool SoundManager_GetSoundGroupFromType_Prefix(ref string __result)
	{
		if (SuppressVanillaSfxDepth > 0)
		{
			__result = string.Empty;
			return false;
		}
		return true;
	}

	public static void EnsureInitialized()
	{
		if (_initAttempted)
		{
			return;
		}
		_initAttempted = true;
		try
		{
			_resolvedAudioDir = ResolveAudioDir();
			TryLoadAudioAssetBundle();

			if (OperatingSystem.IsAndroid())
			{
				TryInitAndroidSoundPool();
			}
			else if (_bundleClips.Count == 0 && !string.IsNullOrEmpty(_resolvedAudioDir) && Directory.Exists(_resolvedAudioDir))
			{
				MelonLogger.Msg($"[IMP] PC audio initialized (loose .wav WinMM fallback / optional imp_audio bundle) from {_resolvedAudioDir}.");
			}
		}
		catch (Exception ex)
		{
			MelonLogger.Warning("[IMP] Audio init fallback: " + ex.Message);
		}
	}

	private static string ResolveAudioDir()
	{
		string packDir = ModAssets.DiscoverModPackDirectory();
		if (!string.IsNullOrEmpty(packDir))
		{
			return Path.Combine(packDir, "audio");
		}
		string ud = MelonEnvironment.UserDataDirectory;
		return !string.IsNullOrEmpty(ud) ? Path.Combine(ud, ModConstants.PackFolderName, "audio") : string.Empty;
	}

	private static void TryLoadAudioAssetBundle()
	{
		try
		{
			string packDir = ModAssets.DiscoverModPackDirectory();
			if (string.IsNullOrEmpty(packDir))
			{
				return;
			}
			string platBundle = OperatingSystem.IsAndroid() ? "imp_audio_android.bundle" : "imp_audio_pc.bundle";
			string[] candidates = new[]
			{
				Path.Combine(packDir, platBundle),
				Path.Combine(packDir, "imp_audio.bundle")
			};
			string found = null;
			foreach (string c in candidates)
			{
				if (File.Exists(c))
				{
					found = c;
					break;
				}
			}
			if (string.IsNullOrEmpty(found))
			{
				return;
			}
			_audioBundle = AssetBundle.LoadFromFile(found);
			if ((Object)(object)_audioBundle == (Object)null)
			{
				return;
			}
			AssetBundleRequest req = _audioBundle.LoadAllAssetsAsync(Il2CppType.Of<AudioClip>());
			Il2CppReferenceArray<Object> assets = req != null ? req.allAssets : null;
			if (assets != null)
			{
				for (int i = 0; i < assets.Length; i++)
				{
					Object o = assets[i];
					AudioClip clip = (Object)(object)o != (Object)null ? o.TryCast<AudioClip>() : null;
					if ((Object)(object)clip != (Object)null)
					{
						((Object)clip).hideFlags = (HideFlags)32;
						string n = ((Object)clip).name;
						if (!string.IsNullOrEmpty(n))
						{
							_bundleClips[n] = clip;
							_bundleClips[n + ".ogg"] = clip;
							_bundleClips[n + ".wav"] = clip;
						}
					}
				}
			}
			if (_bundleClips.Count > 0)
			{
				EnsureAudioSourcePool();
				MelonLogger.Msg($"[IMP] Loaded cross-platform audio bundle ({_bundleClips.Count / 3} clips) from {Path.GetFileName(found)}.");
			}
		}
		catch (Exception ex)
		{
			MelonLogger.Warning("[IMP] Audio AssetBundle load warning: " + ex.Message);
		}
	}

	private static void EnsureAudioSourcePool()
	{
		if ((Object)(object)_audioHost != (Object)null)
		{
			return;
		}
		_audioHost = new GameObject("IMP_AudioHost");
		Object.DontDestroyOnLoad(_audioHost);
		for (int i = 0; i < AudioSourcePoolSize; i++)
		{
			AudioSource src = _audioHost.AddComponent<AudioSource>();
			src.loop = false;
			_audioSources[i] = src;
		}
	}

	private static bool TryPlayBundleClip(string clipName, float volume)
	{
		if (_bundleClips.Count == 0)
		{
			return false;
		}
		string noExt = Path.GetFileNameWithoutExtension(clipName);
		if (!_bundleClips.TryGetValue(clipName, out AudioClip clip) &&
			(string.IsNullOrEmpty(noExt) || !_bundleClips.TryGetValue(noExt, out clip)))
		{
			return false;
		}
		if ((Object)(object)clip == (Object)null)
		{
			return false;
		}
		EnsureAudioSourcePool();
		AudioSource src = _audioSources[_nextSourceIdx % AudioSourcePoolSize];
		_nextSourceIdx = (_nextSourceIdx + 1) % AudioSourcePoolSize;
		if ((Object)(object)src == (Object)null)
		{
			return false;
		}
		src.clip = clip;
		src.volume = Mathf.Clamp01(volume);
		src.Play();
		return true;
	}

	private static void TryInitAndroidSoundPool()
	{
		if (string.IsNullOrEmpty(_resolvedAudioDir) || !Directory.Exists(_resolvedAudioDir))
		{
			return;
		}
		try
		{
			_androidJniType = Type.GetType("UnityEngine.AndroidJNI, UnityEngine.AndroidJNIModule");
			_jvalueType = Type.GetType("UnityEngine.jvalue, UnityEngine.AndroidJNIModule");
			if (_androidJniType == null || _jvalueType == null)
			{
				return;
			}
			Type jvalueArrayType = typeof(Il2CppStructArray<>).MakeGenericType(_jvalueType);
			_findClassMethod = _androidJniType.GetMethod("FindClass", new[] { typeof(string) });
			_getMethodIdMethod = _androidJniType.GetMethod("GetMethodID", new[] { typeof(IntPtr), typeof(string), typeof(string) });
			_newObjectMethod = _androidJniType.GetMethod("NewObject", new[] { typeof(IntPtr), typeof(IntPtr), jvalueArrayType });
			_newGlobalRefMethod = _androidJniType.GetMethod("NewGlobalRef", new[] { typeof(IntPtr) });
			_deleteLocalRefMethod = _androidJniType.GetMethod("DeleteLocalRef", new[] { typeof(IntPtr) });
			_exceptionOccurredMethod = _androidJniType.GetMethod("ExceptionOccurred", Type.EmptyTypes);
			_exceptionClearMethod = _androidJniType.GetMethod("ExceptionClear", Type.EmptyTypes);
			_newStringUtfMethod = _androidJniType.GetMethod("NewStringUTF", new[] { typeof(string) });
			_callIntMethod = _androidJniType.GetMethod("CallIntMethod", new[] { typeof(IntPtr), typeof(IntPtr), jvalueArrayType });
			_callBooleanMethod = _androidJniType.GetMethod("CallBooleanMethod", new[] { typeof(IntPtr), typeof(IntPtr), jvalueArrayType });
			_jvalueIntField = _jvalueType.GetField("i");
			_jvalueFloatField = _jvalueType.GetField("f");
			_jvalueObjField = _jvalueType.GetField("l");

			if (_findClassMethod == null || _getMethodIdMethod == null || _newObjectMethod == null || _callIntMethod == null)
			{
				return;
			}

			IntPtr cls = (IntPtr)_findClassMethod.Invoke(null, new object[] { "android/media/SoundPool" });
			if (cls == IntPtr.Zero)
			{
				ClearJniException();
				return;
			}
			try
			{
				IntPtr ctor = (IntPtr)_getMethodIdMethod.Invoke(null, new object[] { cls, "<init>", "(III)V" });
				_loadMethodId = (IntPtr)_getMethodIdMethod.Invoke(null, new object[] { cls, "load", "(Ljava/lang/String;I)I" });
				_unloadMethodId = (IntPtr)_getMethodIdMethod.Invoke(null, new object[] { cls, "unload", "(I)Z" });
				_playMethodId = (IntPtr)_getMethodIdMethod.Invoke(null, new object[] { cls, "play", "(IFFIIF)I" });
				if (ctor == IntPtr.Zero || _loadMethodId == IntPtr.Zero || _playMethodId == IntPtr.Zero)
				{
					ClearJniException();
					return;
				}
				object ctorArgs = CreateJValueArray(new (string, object)[] { ("i", 12), ("i", 3), ("i", 0) });
				IntPtr localPool = (IntPtr)_newObjectMethod.Invoke(null, new object[] { cls, ctor, ctorArgs });
				if (localPool == IntPtr.Zero || ClearJniException())
				{
					return;
				}
				_soundPoolRef = (IntPtr)_newGlobalRefMethod.Invoke(null, new object[] { localPool });
				_deleteLocalRefMethod.Invoke(null, new object[] { localPool });
			}
			finally
			{
				_deleteLocalRefMethod?.Invoke(null, new object[] { cls });
			}
			MelonLogger.Msg($"[IMP] Android SoundPool initialized (LRU cap={MaxLoadedSoundPoolClips}).");
		}
		catch (Exception ex)
		{
			MelonLogger.Warning("[IMP] Android SoundPool init fallback: " + ex.Message);
			_soundPoolRef = IntPtr.Zero;
		}
	}

	private static object CreateJValueArray((string field, object val)[] items)
	{
		Type arrType = typeof(Il2CppStructArray<>).MakeGenericType(_jvalueType);
		object arr = Activator.CreateInstance(arrType, new object[] { (long)items.Length });
		PropertyInfo indexer = arrType.GetProperty("Item");
		for (int i = 0; i < items.Length; i++)
		{
			object jv = Activator.CreateInstance(_jvalueType);
			if (items[i].field == "i") _jvalueIntField?.SetValue(jv, items[i].val);
			else if (items[i].field == "f") _jvalueFloatField?.SetValue(jv, items[i].val);
			else if (items[i].field == "l") _jvalueObjField?.SetValue(jv, items[i].val);
			indexer?.SetValue(arr, jv, new object[] { i });
		}
		return arr;
	}

	private static bool ClearJniException()
	{
		if (_exceptionOccurredMethod == null) return false;
		IntPtr exc = (IntPtr)_exceptionOccurredMethod.Invoke(null, null);
		if (exc != IntPtr.Zero)
		{
			_exceptionClearMethod?.Invoke(null, null);
			_deleteLocalRefMethod?.Invoke(null, new object[] { exc });
			return true;
		}
		return false;
	}

	private static int LoadClipJni(string filePath)
	{
		if (_soundPoolRef == IntPtr.Zero || _loadMethodId == IntPtr.Zero || string.IsNullOrEmpty(filePath)) return 0;
		IntPtr jstr = (IntPtr)_newStringUtfMethod.Invoke(null, new object[] { filePath });
		if (jstr == IntPtr.Zero) { ClearJniException(); return 0; }
		try
		{
			object args = CreateJValueArray(new (string, object)[] { ("l", jstr), ("i", 1) });
			int sid = (int)_callIntMethod.Invoke(null, new object[] { _soundPoolRef, _loadMethodId, args });
			return ClearJniException() ? 0 : sid;
		}
		finally
		{
			_deleteLocalRefMethod?.Invoke(null, new object[] { jstr });
		}
	}

	private static void UnloadClipJni(int sid)
	{
		if (_soundPoolRef == IntPtr.Zero || _unloadMethodId == IntPtr.Zero || sid <= 0) return;
		try
		{
			object args = CreateJValueArray(new (string, object)[] { ("i", sid) });
			_callBooleanMethod?.Invoke(null, new object[] { _soundPoolRef, _unloadMethodId, args });
			ClearJniException();
		}
		catch
		{
		}
	}

	private static void TouchLru(string clipName)
	{
		_lruClips.RemoveAll(x => string.Equals(x, clipName, StringComparison.OrdinalIgnoreCase));
		_lruClips.Add(clipName);
	}

	private static void EvictIfFull()
	{
		while (_soundIds.Count >= MaxLoadedSoundPoolClips && _lruClips.Count > 0)
		{
			string oldest = _lruClips[0];
			_lruClips.RemoveAt(0);
			if (_soundIds.TryGetValue(oldest, out int oldSid))
			{
				_soundIds.Remove(oldest);
				UnloadClipJni(oldSid);
			}
		}
	}

	public static void PlayWeaponClip(string clipName, float volume = 0.85f)
	{
		if (string.IsNullOrEmpty(clipName))
		{
			return;
		}
		EnsureInitialized();
		try
		{
			float now = Time.unscaledTime;
			if (_lastPlayTime.TryGetValue(clipName, out float last) && (now - last) < 0.065f)
			{
				return;
			}
			_lastPlayTime[clipName] = now;

			// 1. Cross-platform Unity AudioClip AssetBundle (works identically on Steam/Xbox/Epic PC & Android)
			if (TryPlayBundleClip(clipName, volume))
			{
				return;
			}

			// 2. Android loose .ogg via SoundPool
			if (OperatingSystem.IsAndroid() && _soundPoolRef != IntPtr.Zero && _playMethodId != IntPtr.Zero)
			{
				if (!_soundIds.TryGetValue(clipName, out int sid))
				{
					string full = ResolveContainedAudioPath(clipName);
					if (!string.IsNullOrEmpty(full) && File.Exists(full))
					{
						EvictIfFull();
						sid = LoadClipJni(full);
						if (sid > 0) _soundIds[clipName] = sid;
					}
				}
				if (sid > 0)
				{
					TouchLru(clipName);
					object args = CreateJValueArray(new (string, object)[]
					{
						("i", sid), ("f", volume), ("f", volume), ("i", 1), ("i", 0), ("f", 1.0f)
					});
					_callIntMethod.Invoke(null, new object[] { _soundPoolRef, _playMethodId, args });
					ClearJniException();
				}
				return;
			}

			// 3. Windows PC loose .wav fallback via WinMM
			if (OperatingSystem.IsWindows() && !string.IsNullOrEmpty(_resolvedAudioDir))
			{
				string wavPath = ResolveContainedAudioPath(clipName, ".wav");
				if (!string.IsNullOrEmpty(wavPath) && File.Exists(wavPath))
				{
					PlaySoundW(wavPath, IntPtr.Zero, SND_FILENAME | SND_ASYNC | SND_NODEFAULT);
				}
			}
		}
		catch
		{
		}
	}

	private static string ResolveContainedAudioPath(string clipName, string forceExtension = null)
	{
		if (string.IsNullOrWhiteSpace(_resolvedAudioDir) || string.IsNullOrWhiteSpace(clipName))
		{
			return string.Empty;
		}
		string normalized = clipName.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
		if (Path.IsPathRooted(normalized) || normalized.StartsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal))
		{
			return string.Empty;
		}
		if (!string.IsNullOrEmpty(forceExtension))
		{
			normalized = Path.ChangeExtension(normalized, forceExtension);
		}
		string baseFull = Path.GetFullPath(_resolvedAudioDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
		string basePrefix = baseFull + Path.DirectorySeparatorChar;
		string fullPath = Path.GetFullPath(Path.Combine(baseFull, normalized));
		StringComparison cmp = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
		return fullPath.StartsWith(basePrefix, cmp) ? fullPath : string.Empty;
	}

	public static void PlayWeaponSfx(int sfxId)
	{
		try
		{
			if (sfxId > 0)
			{
				SoundManager.PlaySound((SfxType)sfxId, null, 0f, 10, 0f);
			}
		}
		catch
		{
		}
	}
}
