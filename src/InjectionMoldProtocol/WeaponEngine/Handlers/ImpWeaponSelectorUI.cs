using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppTMPro;
using Il2CppVampireSurvivors.Data;
using Il2CppVampireSurvivors.Framework;
using Il2CppVampireSurvivors.Objects;
using Il2CppVampireSurvivors.Objects.Characters;
using Il2CppVampireSurvivors.Objects.Weapons;
using MelonLoader;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

using CharacterController = Il2CppVampireSurvivors.Objects.Characters.CharacterController;
using Object = UnityEngine.Object;
using Math = System.Math;
using Random = UnityEngine.Random;
using IntPtr = System.IntPtr;

namespace InjectionMoldProtocol.WeaponEngine.Handlers;

/// <summary>
/// Generic interactive Unity uGUI weapon draft modal for WeaponSelector items.
/// Pauses Time.timeScale during selection, supports touch, mouse, keyboard (1-4), and gamepad,
/// removes the selector placeholder item, grants the chosen weapon, and resumes gameplay cleanly.
/// </summary>
internal static class ImpWeaponSelectorUI
{
	private sealed class PendingDraft
	{
		public Weapon SelectorWeapon;
		public CharacterController Owner;
		public WeaponDef SelectorDef;
		public float ReadyDelay = 0.25f;
	}

	private static readonly Queue<PendingDraft> _queue = new Queue<PendingDraft>();
	private static PendingDraft _activeDraft;
	private static GameObject _modalRoot;
	private static readonly List<WeaponDef> _activeChoices = new List<WeaponDef>(4);
	private static readonly List<RectTransform> _cardRects = new List<RectTransform>(4);
	private static float _savedTimeScale = 1f;
	private static bool _isModalOpen;

	public static void RegisterAll()
	{
		ImpWeaponEngine.RegisterHandler(new SelectorHandler(), ImpBehaviorKind.WeaponSelector);
	}

	public static void EnqueueDraft(Weapon selectorWeapon, CharacterController owner, WeaponDef def)
	{
		if ((Object)(object)selectorWeapon == (Object)null || (Object)(object)owner == (Object)null || def == null) return;
		if (!ModRuntimeState.HandledSelectorWeapons.Add(((Il2CppObjectBase)selectorWeapon).Pointer)) return;

		IntPtr ownerPtr = ((Il2CppObjectBase)owner).Pointer;
		ModRuntimeState.SelectorGrantsUsed.TryGetValue(ownerPtr, out int used);
		if (used >= 12) return;
		ModRuntimeState.SelectorGrantsUsed[ownerPtr] = used + 1;

		_queue.Enqueue(new PendingDraft { SelectorWeapon = selectorWeapon, Owner = owner, SelectorDef = def, ReadyDelay = 0.25f });
	}

	public static void TickUnscaled()
	{
		try
		{
			if (_isModalOpen)
			{
				if ((Object)(object)_modalRoot == (Object)null || _activeDraft == null || (Object)(object)_activeDraft.Owner == (Object)null)
				{
					CloseModalAndRestore();
					return;
				}
				HandleFallbackInput();
				return;
			}

			if (_queue.Count == 0 || Time.timeScale <= 0.05f) return;

			PendingDraft next = _queue.Peek();
			next.ReadyDelay -= Time.unscaledDeltaTime;
			if (next.ReadyDelay > 0f) return;

			_queue.Dequeue();
			if ((Object)(object)next.SelectorWeapon == (Object)null || (Object)(object)next.Owner == (Object)null) return;
			try { if (next.Owner.IsDead) return; } catch { return; }

			OpenDraftModal(next);
		}
		catch (Exception ex)
		{
			MelonLogger.Warning($"[IMP-Selector] TickUnscaled warning: {ex.Message}");
			CloseModalAndRestore();
		}
	}

	private static void OpenDraftModal(PendingDraft draft)
	{
		CharacterWeaponsManager wm = draft.Owner.WeaponsManager;
		GameManager gm = draft.SelectorWeapon._gameMan ?? draft.Owner._gameManager;
		if ((Object)(object)wm == (Object)null || (Object)(object)gm == (Object)null) return;

		bool wantEvo = draft.SelectorDef.IsEvolution ||
			string.Equals(draft.SelectorDef.SpecialBehavior, "selector_evo", StringComparison.OrdinalIgnoreCase);

		List<WeaponDef> pool = new List<WeaponDef>(64);
		if (draft.SelectorDef.SelectorChoices != null && draft.SelectorDef.SelectorChoices.Count > 0)
		{
			for (int i = 0; i < draft.SelectorDef.SelectorChoices.Count; i++)
			{
				int cid = draft.SelectorDef.SelectorChoices[i];
				if (cid == 0) continue;
				if ((Object)(object)wm.GetWeaponByTypeFromAnyCollection((WeaponType)cid) != (Object)null) continue;
				if (ModContentCatalog.TryGetWeapon((WeaponType)cid, out WeaponDef cand) && cand != null &&
					!string.Equals(cand.Archetype, "WeaponSelector", StringComparison.OrdinalIgnoreCase))
				{
					pool.Add(cand);
				}
			}
		}

		if (pool.Count == 0)
		{
			foreach (WeaponDef w in ModContentCatalog.Weapons)
			{
				if (w == null || w.WeaponId == 0) continue;
				if (string.Equals(w.Archetype, "WeaponSelector", StringComparison.OrdinalIgnoreCase)) continue;
				if (w.IsEvolution != wantEvo) continue;
				if ((Object)(object)wm.GetWeaponByTypeFromAnyCollection((WeaponType)w.WeaponId) != (Object)null) continue;
				pool.Add(w);
			}
		}

		if (pool.Count == 0) { RemoveSelectorItem(draft); return; }

		_activeChoices.Clear();
		int pickCount = Math.Min(4, pool.Count);
		for (int i = 0; i < pickCount; i++)
		{
			int idx = Random.Range(0, pool.Count);
			_activeChoices.Add(pool[idx]);
			pool.RemoveAt(idx);
		}

		if (_activeChoices.Count == 1)
		{
			GrantChoiceAndFinish(draft, _activeChoices[0]);
			return;
		}

		_activeDraft = draft;
		_savedTimeScale = Time.timeScale > 0.05f ? Time.timeScale : 1f;
		Time.timeScale = 0f;
		_isModalOpen = true;

		if (!string.IsNullOrEmpty(draft.SelectorDef.AudioClip)) SoundPatches.PlayWeaponClip(draft.SelectorDef.AudioClip);
		BuildModalCanvas(draft.SelectorDef.Name ?? "Weapon Draft", wantEvo);
	}

	private static void BuildModalCanvas(string title, bool isEvo)
	{
		_cardRects.Clear();
		_modalRoot = new GameObject("IMP_WeaponSelectorCanvas");
		Canvas canvas = _modalRoot.AddComponent<Canvas>();
		canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		canvas.sortingOrder = 500;

		CanvasScaler scaler = _modalRoot.AddComponent<CanvasScaler>();
		scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		scaler.referenceResolution = new Vector2(1920f, 1080f);
		scaler.matchWidthOrHeight = 0.5f;
		_modalRoot.AddComponent<GraphicRaycaster>();

		GameObject backdrop = CreateUiObject("Backdrop", _modalRoot.transform);
		RectTransform bdRt = backdrop.GetComponent<RectTransform>();
		bdRt.anchorMin = Vector2.zero;
		bdRt.anchorMax = Vector2.one;
		bdRt.offsetMin = Vector2.zero;
		bdRt.offsetMax = Vector2.zero;
		backdrop.AddComponent<Image>().color = new Color(0.03f, 0.03f, 0.05f, 0.80f);

		GameObject panel = CreateUiObject("Panel", backdrop.transform);
		RectTransform pRt = panel.GetComponent<RectTransform>();
		pRt.anchorMin = new Vector2(0.5f, 0.5f);
		pRt.anchorMax = new Vector2(0.5f, 0.5f);
		pRt.sizeDelta = new Vector2(1540f, 680f);
		panel.AddComponent<Image>().color = isEvo ? new Color(0.14f, 0.08f, 0.04f, 0.96f) : new Color(0.08f, 0.10f, 0.14f, 0.96f);

		TMP_FontAsset font = FindSceneTmpFont();
		string sub = isEvo ? "CHOOSE AN EVOLVED WEAPON" : "CHOOSE A CUSTOM WEAPON";
		CreateLabel("Title", panel.transform, $"{title.ToUpperInvariant()}  -  {sub}", font, 38f,
			isEvo ? new Color(1f, 0.84f, 0.35f, 1f) : new Color(0.88f, 0.94f, 1f, 1f),
			new Vector2(0f, 275f), new Vector2(1460f, 70f), TextAlignmentOptions.Center);

		int n = _activeChoices.Count;
		float cardW = n <= 3 ? 420f : 345f;
		float gap = 28f;
		float startX = -(n * cardW + (n - 1) * gap) * 0.5f + cardW * 0.5f;
		Button firstBtn = null;

		for (int i = 0; i < n; i++)
		{
			WeaponDef choice = _activeChoices[i];
			int capturedIdx = i;
			GameObject card = CreateUiObject($"Card_{i}", panel.transform);
			RectTransform cRt = card.GetComponent<RectTransform>();
			cRt.anchorMin = new Vector2(0.5f, 0.5f);
			cRt.anchorMax = new Vector2(0.5f, 0.5f);
			cRt.anchoredPosition = new Vector2(startX + i * (cardW + gap), -25f);
			cRt.sizeDelta = new Vector2(cardW, 480f);
			_cardRects.Add(cRt);

			Image cImg = card.AddComponent<Image>();
			cImg.color = isEvo ? new Color(0.24f, 0.15f, 0.07f, 0.98f) : new Color(0.14f, 0.18f, 0.25f, 0.98f);

			Button btn = card.AddComponent<Button>();
			btn.targetGraphic = cImg;
			btn.onClick.AddListener((UnityEngine.Events.UnityAction)(System.Action)delegate { SelectChoiceByIndex(capturedIdx); });
			if (firstBtn == null) firstBtn = btn;

			GameObject iconGo = CreateUiObject("Icon", card.transform);
			RectTransform iRt = iconGo.GetComponent<RectTransform>();
			iRt.anchorMin = new Vector2(0.5f, 0.5f);
			iRt.anchorMax = new Vector2(0.5f, 0.5f);
			iRt.anchoredPosition = new Vector2(0f, 130f);
			iRt.sizeDelta = new Vector2(136f, 136f);
			Image iImg = iconGo.AddComponent<Image>();
			Sprite iconSp = ModAssets.GetCachedSprite(choice.FrameName) ?? ModAssets.GetCachedSprite(choice.ProjectileSprite);
			if ((Object)(object)iconSp != (Object)null) { iImg.sprite = iconSp; iImg.preserveAspect = true; }
			else iImg.color = new Color(0.95f, 0.78f, 0.28f, 0.85f);

			CreateLabel("Name", card.transform, choice.Name ?? $"Weapon {choice.WeaponId}", font, 28f,
				Color.white, new Vector2(0f, 18f), new Vector2(cardW - 30f, 64f), TextAlignmentOptions.Center);

			string desc = !string.IsNullOrEmpty(choice.Description) ? choice.Description : $"Archetype: {choice.Archetype}";
			if (desc.Length > 130) desc = desc.Substring(0, 127) + "...";
			CreateLabel("Desc", card.transform, desc, font, 20f,
				new Color(0.82f, 0.86f, 0.92f, 1f), new Vector2(0f, -102f), new Vector2(cardW - 36f, 145f), TextAlignmentOptions.Center);

			CreateLabel("Hint", card.transform, $"[ {i + 1} ]  SELECT", font, 19f,
				isEvo ? new Color(1f, 0.85f, 0.35f, 1f) : new Color(0.55f, 0.88f, 1f, 1f),
				new Vector2(0f, -205f), new Vector2(cardW - 30f, 40f), TextAlignmentOptions.Center);
		}

		try
		{
			if ((Object)(object)EventSystem.current != (Object)null && (Object)(object)firstBtn != (Object)null)
				EventSystem.current.SetSelectedGameObject(((Component)firstBtn).gameObject);
		}
		catch { }
	}

	private static void HandleFallbackInput()
	{
		try
		{
			if (Input.GetKeyDown(KeyCode.Alpha1) && _activeChoices.Count >= 1) { SelectChoiceByIndex(0); return; }
			if (Input.GetKeyDown(KeyCode.Alpha2) && _activeChoices.Count >= 2) { SelectChoiceByIndex(1); return; }
			if (Input.GetKeyDown(KeyCode.Alpha3) && _activeChoices.Count >= 3) { SelectChoiceByIndex(2); return; }
			if (Input.GetKeyDown(KeyCode.Alpha4) && _activeChoices.Count >= 4) { SelectChoiceByIndex(3); return; }

			bool down = false;
			Vector2 screenPos = Vector2.zero;
			if (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began) { down = true; screenPos = Input.GetTouch(0).position; }
			else if (Input.GetMouseButtonDown(0)) { down = true; screenPos = new Vector2(Input.mousePosition.x, Input.mousePosition.y); }

			if (down)
			{
				for (int i = 0; i < _cardRects.Count; i++)
				{
					if ((Object)(object)_cardRects[i] != (Object)null && RectTransformUtility.RectangleContainsScreenPoint(_cardRects[i], screenPos, null))
					{
						SelectChoiceByIndex(i);
						return;
					}
				}
			}
		}
		catch { }
	}

	private static void SelectChoiceByIndex(int index)
	{
		if (!_isModalOpen || _activeDraft == null || index < 0 || index >= _activeChoices.Count) return;
		PendingDraft draft = _activeDraft;
		WeaponDef chosen = _activeChoices[index];
		CloseModalAndRestore();
		GrantChoiceAndFinish(draft, chosen);
	}

	private static void GrantChoiceAndFinish(PendingDraft draft, WeaponDef chosen)
	{
		try
		{
			RemoveSelectorItem(draft);
			GameManager gm = draft.SelectorWeapon?._gameMan ?? draft.Owner?._gameManager;
			if ((Object)(object)gm != (Object)null && (Object)(object)draft.Owner != (Object)null && chosen != null)
			{
				gm.AddWeapon((WeaponType)chosen.WeaponId, draft.Owner);
				MelonLogger.Msg($"[IMP-Selector] Drafted '{chosen.Name}' (id={chosen.WeaponId}).");
			}
		}
		catch (Exception ex) { MelonLogger.Warning($"[IMP-Selector] GrantChoice warning: {ex.Message}"); }
	}

	private static void RemoveSelectorItem(PendingDraft draft)
	{
		try
		{
			CharacterWeaponsManager wm = draft?.Owner?.WeaponsManager;
			if ((Object)(object)wm != (Object)null && (Object)(object)draft.SelectorWeapon != (Object)null)
			{
				wm.RemoveEquipment((Equipment)draft.SelectorWeapon);
				draft.SelectorWeapon.SetVisible(false);
			}
		}
		catch { }
	}

	private static void CloseModalAndRestore()
	{
		if ((Object)(object)_modalRoot != (Object)null)
		{
			try { Object.Destroy(_modalRoot); } catch { }
			_modalRoot = null;
		}
		_cardRects.Clear();
		_activeChoices.Clear();
		_activeDraft = null;
		if (_isModalOpen)
		{
			_isModalOpen = false;
			Time.timeScale = _savedTimeScale > 0.05f ? _savedTimeScale : 1f;
		}
	}

	private static GameObject CreateUiObject(string name, Transform parent)
	{
		GameObject go = new GameObject(name);
		go.AddComponent<RectTransform>();
		go.transform.SetParent(parent, false);
		return go;
	}

	private static TMP_FontAsset FindSceneTmpFont()
	{
		try
		{
			TextMeshProUGUI existing = Object.FindObjectOfType<TextMeshProUGUI>();
			if ((Object)(object)existing != (Object)null && (Object)(object)existing.font != (Object)null) return existing.font;
		}
		catch { }
		return null;
	}

	private static void CreateLabel(string name, Transform parent, string text, TMP_FontAsset font, float size, Color color, Vector2 pos, Vector2 sizeDelta, TextAlignmentOptions align)
	{
		GameObject go = CreateUiObject(name, parent);
		RectTransform rt = go.GetComponent<RectTransform>();
		rt.anchorMin = new Vector2(0.5f, 0.5f);
		rt.anchorMax = new Vector2(0.5f, 0.5f);
		rt.anchoredPosition = pos;
		rt.sizeDelta = sizeDelta;

		if ((Object)(object)font != (Object)null)
		{
			TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
			tmp.font = font;
			tmp.text = text;
			tmp.fontSize = size;
			tmp.color = color;
			tmp.alignment = align;
			tmp.enableWordWrapping = true;
			tmp.raycastTarget = false;
		}
		else
		{
			Text legacy = go.AddComponent<Text>();
			try { legacy.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { }
			legacy.text = text;
			legacy.fontSize = (int)size;
			legacy.color = color;
			legacy.alignment = TextAnchor.MiddleCenter;
			legacy.raycastTarget = false;
		}
	}

	public static void ResetScene()
	{
		_queue.Clear();
		CloseModalAndRestore();
	}

	private sealed class SelectorHandler : ImpWeaponHandlerBase
	{
		public override bool HandlesBehavior(ImpBehaviorKind behavior) => behavior == ImpBehaviorKind.WeaponSelector;

		public override void OnInit(Weapon weapon, CharacterController owner, WeaponDef def, ImpWeaponParams p, ImpBehaviorKind behavior)
		{
			EnqueueDraft(weapon, owner, def);
		}

		public override void ResetScene() => ImpWeaponSelectorUI.ResetScene();
	}
}
