using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppVampireSurvivors.Objects.Characters;
using UnityEngine;

using Object = UnityEngine.Object;
using Math = System.Math;
using IntPtr = System.IntPtr;

namespace InjectionMoldProtocol.WeaponEngine;

internal sealed class ImpProjectileActor
{
	public GameObject Root;
	public Transform Transform;
	public SpriteRenderer SpriteRenderer;
	public GameObject ShadowObj;
	public SpriteRenderer ShadowRenderer;
	public TrailRenderer Trail;

	public List<Sprite> Frames;
	public float Fps = 18f;
	public float AnimTimer;
	public int FrameIndex;
	public bool Loop = true;
	public bool HideOnComplete;
	public bool Active;
	public float SpawnTime;

	public Material InstanceMaterial;
	public string InstanceMaterialKey;

	public void ConfigureAnimation(List<Sprite> frames, float fps = 18f, bool loop = true, bool hideOnComplete = false)
	{
		Frames = frames;
		Fps = fps > 0.1f ? fps : 18f;
		AnimTimer = 0f;
		FrameIndex = 0;
		Loop = loop;
		HideOnComplete = hideOnComplete;
		if ((Object)(object)SpriteRenderer != (Object)null && frames != null && frames.Count > 0)
		{
			SpriteRenderer.sprite = frames[0];
			((Renderer)SpriteRenderer).enabled = true;
		}
	}

	public void SetWorldDiameter(float worldDiameter, float minScale = 0.12f, float maxScale = 4.5f)
	{
		if ((Object)(object)Transform == (Object)null) return;
		float s = (Frames != null && Frames.Count > 0)
			? ModAssets.GetNormalizedSpriteScale(Frames, worldDiameter, minScale, maxScale)
			: ModAssets.GetNormalizedSpriteScale((Object)(object)SpriteRenderer != (Object)null ? SpriteRenderer.sprite : null, worldDiameter, minScale, maxScale);
		Transform.localScale = new Vector3(s, s, 1f);
	}

	public void SetSortingOrder(int order)
	{
		if ((Object)(object)SpriteRenderer != (Object)null) ((Renderer)SpriteRenderer).sortingOrder = order;
	}

	public void ApplyBlendMode(int blendMode) => ImpObjectPools.ApplyBlendMode(SpriteRenderer, blendMode);

	public void SetShadow(Sprite shadowSprite, float scale, Vector2 localOffset, int sortingOrder = -60, float alpha = 0.55f)
	{
		if ((Object)(object)ShadowObj == (Object)null || (Object)(object)ShadowRenderer == (Object)null) return;
		if ((Object)(object)shadowSprite == (Object)null) { ShadowObj.SetActive(false); return; }
		ShadowRenderer.sprite = shadowSprite;
		ShadowRenderer.color = new Color(0f, 0f, 0f, alpha);
		((Renderer)ShadowRenderer).sortingOrder = sortingOrder;
		ShadowObj.transform.localPosition = new Vector3(localOffset.x, localOffset.y, 0f);
		ShadowObj.transform.localScale = new Vector3(scale, scale, 1f);
		ShadowObj.SetActive(true);
	}

	public void ClearShadow()
	{
		if ((Object)(object)ShadowObj != (Object)null) ShadowObj.SetActive(false);
	}

	public void ConfigureTrail(bool enable, float time = 0.18f, float startWidth = 0.12f, float endWidth = 0.01f, Color? startColor = null, Color? endColor = null, string bundleMaterialName = null, bool additive = true)
	{
		if ((Object)(object)Trail == (Object)null) return;
		if (!enable)
		{
			Trail.emitting = false;
			((Renderer)Trail).enabled = false;
			Trail.Clear();
			return;
		}
		Trail.Clear();
		Trail.time = time;
		Trail.startWidth = startWidth;
		Trail.endWidth = endWidth;
		if (startColor.HasValue) Trail.startColor = startColor.Value;
		if (endColor.HasValue) Trail.endColor = endColor.Value;
		Material mat = !string.IsNullOrEmpty(bundleMaterialName)
			? ModAssets.GetSharedBundleMaterial(bundleMaterialName, ModAssets.GetTrailMaterial(additive))
			: ModAssets.GetTrailMaterial(additive);
		if ((Object)(object)mat != (Object)null) ((Renderer)Trail).sharedMaterial = mat;
		((Renderer)Trail).sortingOrder = (Object)(object)SpriteRenderer != (Object)null ? ((Renderer)SpriteRenderer).sortingOrder - 1 : -1;
		((Renderer)Trail).enabled = true;
		Trail.emitting = true;
	}

	public Material GetOrCreateInstanceMaterial(string materialOrShaderName, Material fallback = null)
	{
		if ((Object)(object)InstanceMaterial != (Object)null &&
			string.Equals(InstanceMaterialKey, materialOrShaderName, StringComparison.OrdinalIgnoreCase))
		{
			return InstanceMaterial;
		}
		if ((Object)(object)InstanceMaterial != (Object)null)
		{
			Object.Destroy((Object)(object)InstanceMaterial);
			InstanceMaterial = null;
		}
		InstanceMaterial = ModAssets.CreateBundleMaterial(materialOrShaderName, fallback ?? ModAssets.GetVfxMaterial(false));
		InstanceMaterialKey = materialOrShaderName;
		if ((Object)(object)SpriteRenderer != (Object)null && (Object)(object)InstanceMaterial != (Object)null)
		{
			((Renderer)SpriteRenderer).sharedMaterial = InstanceMaterial;
		}
		return InstanceMaterial;
	}
}

internal sealed class ImpLineActor
{
	public GameObject Root;
	public Transform Transform;
	public LineRenderer Line;
	public Material InstanceMaterial;
	public string InstanceMaterialKey;
	public bool Active;
	public float SpawnTime;

	public void SetPoints(Vector2 a, Vector2 b)
	{
		if ((Object)(object)Line == (Object)null) return;
		Line.positionCount = 2;
		Line.SetPosition(0, new Vector3(a.x, a.y, 0f));
		Line.SetPosition(1, new Vector3(b.x, b.y, 0f));
	}

	public void SetStyle(float startWidth, float endWidth, Color startColor, Color endColor, int sortingOrder = 5, string bundleMaterialName = null, bool additive = true)
	{
		if ((Object)(object)Line == (Object)null) return;
		Line.startWidth = startWidth;
		Line.endWidth = endWidth;
		Line.startColor = startColor;
		Line.endColor = endColor;
		((Renderer)Line).sortingOrder = sortingOrder;
		Material mat = !string.IsNullOrEmpty(bundleMaterialName)
			? ModAssets.GetSharedBundleMaterial(bundleMaterialName, ModAssets.GetVfxMaterial(additive))
			: ModAssets.GetVfxMaterial(additive);
		if ((Object)(object)mat != (Object)null) ((Renderer)Line).sharedMaterial = mat;
	}
}

internal sealed class ImpZoneActor
{
	public GameObject Root;
	public Transform Transform;
	public SpriteRenderer TopRenderer;
	public GameObject DecalObj;
	public SpriteRenderer DecalRenderer;
	public Material InstanceMaterial;
	public string InstanceMaterialKey;

	public List<Sprite> Frames;
	public float Fps = 18f;
	public float AnimTimer;
	public int FrameIndex;
	public bool Loop = true;
	public bool Active;
	public float SpawnTime;

	public void Configure(List<Sprite> topFrames, float fps, Sprite decalSprite, float worldScale, int topOrder = 1, int decalOrder = -100, int blendMode = 0)
	{
		Frames = topFrames;
		Fps = fps > 0.1f ? fps : 18f;
		AnimTimer = 0f;
		FrameIndex = 0;
		Loop = true;

		SetWorldDiameter(worldScale);
		if ((Object)(object)TopRenderer != (Object)null)
		{
			TopRenderer.sprite = (topFrames != null && topFrames.Count > 0) ? topFrames[0] : null;
			((Renderer)TopRenderer).enabled = (Object)(object)TopRenderer.sprite != (Object)null;
			((Renderer)TopRenderer).sortingOrder = topOrder;
			TopRenderer.color = Color.white;
			ImpObjectPools.ApplyBlendMode(TopRenderer, blendMode);
		}
		if ((Object)(object)DecalObj != (Object)null && (Object)(object)DecalRenderer != (Object)null)
		{
			if ((Object)(object)decalSprite != (Object)null)
			{
				DecalRenderer.sprite = decalSprite;
				DecalRenderer.color = Color.white;
				((Renderer)DecalRenderer).sortingOrder = decalOrder;
				DecalObj.SetActive(true);
			}
			else
			{
				DecalObj.SetActive(false);
			}
		}
	}

	public void SetWorldDiameter(float worldDiameter, float minScale = 0.12f, float maxScale = 4.5f)
	{
		if ((Object)(object)Transform == (Object)null) return;
		Sprite refSp = (Object)(object)TopRenderer != (Object)null ? TopRenderer.sprite : null;
		float rootScale = (Frames != null && Frames.Count > 0)
			? ModAssets.GetNormalizedSpriteScale(Frames, worldDiameter, minScale, maxScale)
			: ((Object)(object)refSp != (Object)null
				? ModAssets.GetNormalizedSpriteScale(refSp, worldDiameter, minScale, maxScale)
				: ((Object)(object)DecalRenderer != (Object)null && (Object)(object)DecalRenderer.sprite != (Object)null
					? ModAssets.GetNormalizedSpriteScale(DecalRenderer.sprite, worldDiameter, minScale, maxScale)
					: Math.Clamp(worldDiameter, minScale, maxScale)));
		Transform.localScale = new Vector3(rootScale, rootScale, 1f);
	}

	public Material GetOrCreateInstanceMaterial(string materialOrShaderName, bool additive = false)
	{
		if ((Object)(object)InstanceMaterial != (Object)null &&
			string.Equals(InstanceMaterialKey, materialOrShaderName, StringComparison.OrdinalIgnoreCase))
		{
			return InstanceMaterial;
		}
		if ((Object)(object)InstanceMaterial != (Object)null)
		{
			Object.Destroy((Object)(object)InstanceMaterial);
			InstanceMaterial = null;
		}
		InstanceMaterial = ModAssets.CreateBundleMaterial(materialOrShaderName, ModAssets.GetVfxMaterial(additive));
		InstanceMaterialKey = materialOrShaderName;
		if ((Object)(object)TopRenderer != (Object)null && (Object)(object)InstanceMaterial != (Object)null)
		{
			((Renderer)TopRenderer).sharedMaterial = InstanceMaterial;
		}
		return InstanceMaterial;
	}
}

internal static class ImpObjectPools
{
	public const int MaxProjectiles = 256;
	public const int MaxLines = 64;
	public const int MaxZones = 64;

	private static GameObject _poolRoot;
	private static readonly Stack<ImpProjectileActor> _freeProj = new Stack<ImpProjectileActor>(MaxProjectiles);
	private static readonly List<ImpProjectileActor> _activeProj = new List<ImpProjectileActor>(MaxProjectiles);

	private static readonly Stack<ImpLineActor> _freeLines = new Stack<ImpLineActor>(MaxLines);
	private static readonly List<ImpLineActor> _activeLines = new List<ImpLineActor>(MaxLines);

	private static readonly Stack<ImpZoneActor> _freeZones = new Stack<ImpZoneActor>(MaxZones);
	private static readonly List<ImpZoneActor> _activeZones = new List<ImpZoneActor>(MaxZones);

	public static int PoolOverflowRecycles { get; private set; }
	public static int ActiveProjectileCount => _activeProj.Count;
	public static int ActiveLineCount => _activeLines.Count;
	public static int ActiveZoneCount => _activeZones.Count;

	private static Transform EnsurePoolRoot()
	{
		if ((Object)(object)_poolRoot == (Object)null) _poolRoot = new GameObject("ImpObjectPools_Root");
		return _poolRoot.transform;
	}

	public static void ApplyBlendMode(SpriteRenderer sr, int blendMode)
	{
		if ((Object)(object)sr == (Object)null) return;
		Material mat = (blendMode == 1 || blendMode == 2)
			? ModAssets.GetVfxMaterial(true)
			: (ModAssets.GetAlphaSpriteMaterial() ?? ModAssets.GetVfxMaterial(false));
		if ((Object)(object)mat != (Object)null) ((Renderer)sr).sharedMaterial = mat;
	}

	public static ImpProjectileActor RentProjectile(Vector2 pos, float rotationDeg = 0f, float scale = 1f, int sortingOrder = 5, int blendMode = 0)
	{
		ImpProjectileActor actor = null;
		while (_freeProj.Count > 0 && actor == null)
		{
			ImpProjectileActor cand = _freeProj.Pop();
			if (cand != null && (Object)(object)cand.Root != (Object)null) actor = cand;
		}

		if (actor == null)
		{
			if (_activeProj.Count >= MaxProjectiles)
			{
				actor = _activeProj[0];
				_activeProj.RemoveAt(0);
				PoolOverflowRecycles++;
			}
			else
			{
				GameObject go = new GameObject("ImpProj");
				go.transform.SetParent(EnsurePoolRoot(), false);
				SpriteRenderer sr = go.AddComponent<SpriteRenderer>();

				GameObject sh = new GameObject("Shadow");
				sh.transform.SetParent(go.transform, false);
				SpriteRenderer shSr = sh.AddComponent<SpriteRenderer>();
				sh.SetActive(false);

				TrailRenderer tr = go.AddComponent<TrailRenderer>();
				tr.emitting = false;
				((Renderer)tr).enabled = false;

				actor = new ImpProjectileActor
				{
					Root = go,
					Transform = go.transform,
					SpriteRenderer = sr,
					ShadowObj = sh,
					ShadowRenderer = shSr,
					Trail = tr,
				};
			}
		}

		actor.Active = true;
		actor.SpawnTime = Time.unscaledTime;
		actor.Frames = null;
		actor.AnimTimer = 0f;
		actor.FrameIndex = 0;
		actor.Loop = true;
		actor.HideOnComplete = false;
		actor.Transform.position = new Vector3(pos.x, pos.y, 0f);
		actor.Transform.rotation = Quaternion.Euler(0f, 0f, rotationDeg);
		actor.Transform.localScale = new Vector3(scale, scale, 1f);
		actor.SpriteRenderer.color = Color.white;
		actor.SpriteRenderer.flipX = false;
		actor.SpriteRenderer.flipY = false;
		((Renderer)actor.SpriteRenderer).enabled = true;
		((Renderer)actor.SpriteRenderer).sortingOrder = sortingOrder;
		ApplyBlendMode(actor.SpriteRenderer, blendMode);
		actor.ClearShadow();
		actor.ConfigureTrail(false);
		actor.Root.SetActive(true);
		_activeProj.Add(actor);
		return actor;
	}

	public static void ReturnProjectile(ImpProjectileActor actor)
	{
		if (actor == null) return;
		actor.Active = false;
		_activeProj.Remove(actor);
		if ((Object)(object)actor.Root == (Object)null) return;
		actor.ConfigureTrail(false);
		actor.ClearShadow();
		actor.Frames = null;
		actor.Root.SetActive(false);
		_freeProj.Push(actor);
	}

	public static ImpLineActor RentLine(Vector2 a, Vector2 b, float width = 0.14f, Color? color = null, int sortingOrder = 5, string bundleMaterialName = null, bool additive = true)
	{
		ImpLineActor actor = null;
		while (_freeLines.Count > 0 && actor == null)
		{
			ImpLineActor cand = _freeLines.Pop();
			if (cand != null && (Object)(object)cand.Root != (Object)null) actor = cand;
		}
		if (actor == null)
		{
			if (_activeLines.Count >= MaxLines)
			{
				actor = _activeLines[0];
				_activeLines.RemoveAt(0);
				PoolOverflowRecycles++;
			}
			else
			{
				GameObject go = new GameObject("ImpLine");
				go.transform.SetParent(EnsurePoolRoot(), false);
				LineRenderer lr = go.AddComponent<LineRenderer>();
				lr.positionCount = 2;
				actor = new ImpLineActor { Root = go, Transform = go.transform, Line = lr };
			}
		}

		actor.Active = true;
		actor.SpawnTime = Time.unscaledTime;
		Color c = color ?? Color.white;
		actor.SetStyle(width, width * 0.8f, c, c, sortingOrder, bundleMaterialName, additive);
		actor.SetPoints(a, b);
		((Renderer)actor.Line).enabled = true;
		actor.Root.SetActive(true);
		_activeLines.Add(actor);
		return actor;
	}

	public static void ReturnLine(ImpLineActor actor)
	{
		if (actor == null) return;
		actor.Active = false;
		_activeLines.Remove(actor);
		if ((Object)(object)actor.Root == (Object)null) return;
		actor.Root.SetActive(false);
		_freeLines.Push(actor);
	}

	public static ImpZoneActor RentZone(Vector2 pos, List<Sprite> topFrames, float fps = 18f, Sprite decalSprite = null, float worldScale = 1f, int topOrder = 1, int decalOrder = -100, int blendMode = 0)
	{
		ImpZoneActor actor = null;
		while (_freeZones.Count > 0 && actor == null)
		{
			ImpZoneActor cand = _freeZones.Pop();
			if (cand != null && (Object)(object)cand.Root != (Object)null) actor = cand;
		}
		if (actor == null)
		{
			if (_activeZones.Count >= MaxZones)
			{
				actor = _activeZones[0];
				_activeZones.RemoveAt(0);
				PoolOverflowRecycles++;
			}
			else
			{
				GameObject go = new GameObject("ImpZone");
				go.transform.SetParent(EnsurePoolRoot(), false);
				SpriteRenderer topSr = go.AddComponent<SpriteRenderer>();

				GameObject dec = new GameObject("Decal");
				dec.transform.SetParent(go.transform, false);
				SpriteRenderer decSr = dec.AddComponent<SpriteRenderer>();
				dec.SetActive(false);

				actor = new ImpZoneActor
				{
					Root = go,
					Transform = go.transform,
					TopRenderer = topSr,
					DecalObj = dec,
					DecalRenderer = decSr,
				};
			}
		}

		actor.Active = true;
		actor.SpawnTime = Time.unscaledTime;
		actor.Transform.position = new Vector3(pos.x, pos.y, 0f);
		actor.Transform.rotation = Quaternion.identity;
		actor.Configure(topFrames, fps, decalSprite, worldScale, topOrder, decalOrder, blendMode);
		actor.Root.SetActive(true);
		_activeZones.Add(actor);
		return actor;
	}

	public static void ReturnZone(ImpZoneActor actor)
	{
		if (actor == null) return;
		actor.Active = false;
		_activeZones.Remove(actor);
		if ((Object)(object)actor.Root == (Object)null) return;
		actor.Frames = null;
		actor.Root.SetActive(false);
		_freeZones.Push(actor);
	}

	public static void PlayHitVfx(int hitVfxId, Vector2 pos)
	{
		if (hitVfxId <= 0 || !ImpParamCatalog.TryGetHitVfx(hitVfxId, out ImpHitVfxDef def) || def == null) return;
		if (string.IsNullOrEmpty(def.SpritePrefix)) return;
		List<Sprite> frames = ModAssets.GetAnimationFrames(def.SpritePrefix);
		if (frames == null || frames.Count == 0) return;

		ImpProjectileActor fx = RentProjectile(pos, 0f, 1f, 20, def.BlendMode);
		fx.ConfigureAnimation(frames, 22f, loop: false, hideOnComplete: true);
		fx.SetWorldDiameter(def.Scale > 0.1f ? def.Scale * 0.55f : 0.42f);
		ImpWeaponEngine.SchedulePoolReturn(fx, Math.Max(0.12f, frames.Count / 22f));
	}

	public static void TickAnimations(float dt)
	{
		for (int i = _activeProj.Count - 1; i >= 0; i--)
		{
			ImpProjectileActor a = _activeProj[i];
			if (!a.Active || a.Frames == null || a.Frames.Count <= 1 || (Object)(object)a.SpriteRenderer == (Object)null) continue;
			a.AnimTimer += dt * a.Fps;
			int idx = (int)a.AnimTimer;
			if (a.Loop) idx %= a.Frames.Count;
			else if (idx >= a.Frames.Count)
			{
				idx = a.Frames.Count - 1;
				if (a.HideOnComplete) ((Renderer)a.SpriteRenderer).enabled = false;
			}
			if (idx != a.FrameIndex)
			{
				a.FrameIndex = idx;
				a.SpriteRenderer.sprite = a.Frames[idx];
			}
		}

		for (int i = _activeZones.Count - 1; i >= 0; i--)
		{
			ImpZoneActor z = _activeZones[i];
			if (!z.Active || z.Frames == null || z.Frames.Count <= 1 || (Object)(object)z.TopRenderer == (Object)null) continue;
			z.AnimTimer += dt * z.Fps;
			int idx = ((int)z.AnimTimer) % z.Frames.Count;
			if (idx != z.FrameIndex)
			{
				z.FrameIndex = idx;
				z.TopRenderer.sprite = z.Frames[idx];
			}
		}
	}

	public static void ResetAll()
	{
		_activeProj.Clear();
		_freeProj.Clear();
		_activeLines.Clear();
		_freeLines.Clear();
		_activeZones.Clear();
		_freeZones.Clear();
		PoolOverflowRecycles = 0;
		if ((Object)(object)_poolRoot != (Object)null)
		{
			try { Object.Destroy(_poolRoot); } catch { }
			_poolRoot = null;
		}
	}
}
