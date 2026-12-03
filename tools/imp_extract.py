#!/usr/bin/env python3
"""
Injection Mold Protocol — Clean-Room Local Asset Extractor (AssetRipper Premium).

Extracts character packages (Customello layout), weapon data, localized strings,
sprites, icons, VFX, .ogg audio, and decompiled shaders directly from the user's
own legally purchased local copy of the donor game.

Requires:
  - Python 3.10+, Pillow (`pip install pillow`), optional `requests` (only for
    auto-driving AssetRipper Premium headless HTTP API).
  - AssetRipper Premium (for full decompiled shaders; Option 2 shader workflow).
"""
from __future__ import annotations

import argparse
import json
import os
import platform
import re
import shutil
import subprocess
import sys
import time
import urllib.request
from pathlib import Path
from typing import Any

try:
    from PIL import Image
except ImportError:
    print("ERROR: Pillow is required. Install with: pip install pillow", file=sys.stderr)
    sys.exit(1)

RECT_RE = re.compile(
    r"m_Rect:\s*\n\s*serializedVersion:\s*\d+\s*\n\s*x:\s*([0-9.-]+)\s*\n\s*y:\s*([0-9.-]+)\s*\n\s*width:\s*([0-9.-]+)\s*\n\s*height:\s*([0-9.-]+)",
    re.M,
)
TEX_GUID_RE = re.compile(r"m_RD:.*?texture:\s*\{[^}]*guid:\s*([0-9a-f]{32})", re.S)
META_GUID_RE = re.compile(r"^guid:\s*([0-9a-f]{32})", re.M)

# AssetRipper Premium recommended settings for decompiled ShaderLab / ShaderGraph export
ASSETRIPPER_PREMIUM_SETTINGS = {
    "Import": {
        "ScriptContentLevel": 2,
        "StreamingAssetsMode": 1,
        "DefaultVersion": "0.0.0a0",
        "TargetVersion": "0.0.0a0",
    },
    "Processing": {
        "EnablePrefabOutlining": False,
        "EnableStaticMeshSeparation": False,
        "EnableAssetDeduplication": False,
        "BundledAssetsExportMode": 0,
    },
    "Export": {
        "AudioExportFormat": 2,      # Ogg/PreferWav
        "ImageExportFormat": 4,      # PNG
        "ScriptExportMode": 2,       # Decompiled / Stubs
        "ShaderExportMode": 2,       # Decompile (requires AssetRipper Premium)
        "SpriteExportMode": 2,       # Texture2D + Sprite YAML
        "TextExportMode": 2,         # Parse
        "ExportUnreadableAssets": True,
        "SaveSettingsToDisk": True,
    },
}


def detect_vs_userdata_dir() -> Path | None:
    """Auto-detect Vampire Survivors MelonLoader UserData directory across PC storefronts."""
    candidates: list[Path] = []
    if platform.system() == "Windows":
        candidates.extend([
            Path(r"C:\Program Files (x86)\Steam\steamapps\common\Vampire Survivors\UserData"),
            Path(r"C:\Program Files\Epic Games\VampireSurvivors\UserData"),
            Path(r"C:\XboxGames\Vampire Survivors\Content\UserData"),
        ])
    else:
        home = Path.home()
        candidates.extend([
            home / ".local/share/Steam/steamapps/common/Vampire Survivors/UserData",
            home / ".steam/steam/steamapps/common/Vampire Survivors/UserData",
        ])
    for c in candidates:
        if c.parent.exists():
            return c / "InjectionMoldProtocol"
    return None


def drive_assetripper_headless(ripper_exe: Path, game_dir: Path, out_export_dir: Path, port: int = 56636) -> Path:
    """Launch the user's local AssetRipper Premium executable headlessly and export the Unity project."""
    if not ripper_exe.exists():
        raise FileNotFoundError(f"AssetRipper executable not found: {ripper_exe}")
    if not game_dir.exists():
        raise FileNotFoundError(f"Donor game directory not found: {game_dir}")

    settings_path = ripper_exe.parent / "AssetRipper.Settings.json"
    backup_path = ripper_exe.parent / "AssetRipper.Settings.imp_backup.json"
    if settings_path.exists() and not backup_path.exists():
        shutil.copy2(settings_path, backup_path)
    settings_path.write_text(json.dumps(ASSETRIPPER_PREMIUM_SETTINGS, indent=2), encoding="utf-8")

    base_url = f"http://127.0.0.1:{port}"
    proc = subprocess.Popen([str(ripper_exe), "--port", str(port), "--headless"])
    try:
        ready = False
        for _ in range(30):
            try:
                urllib.request.urlopen(base_url, timeout=2).read()
                ready = True
                break
            except Exception:
                time.sleep(1)
        if not ready:
            raise RuntimeError(f"Timed out waiting for AssetRipper HTTP server on {base_url}")

        def post_form(endpoint: str, form: dict[str, str]) -> None:
            body = "&".join(f"{k}={urllib.request.quote(v)}" for k, v in form.items()).encode("utf-8")
            req = urllib.request.Request(
                f"{base_url}/{endpoint}",
                data=body,
                headers={"Content-Type": "application/x-www-form-urlencoded"},
                method="POST",
            )
            urllib.request.urlopen(req, timeout=1800).read()

        print(f"[IMP] Loading donor game folder into AssetRipper Premium: {game_dir}")
        post_form("LoadFolder", {"Path": str(game_dir)})
        out_export_dir.mkdir(parents=True, exist_ok=True)
        print(f"[IMP] Exporting UnityProject (including decompiled shaders) to: {out_export_dir}")
        post_form("Export/UnityProject", {"Path": str(out_export_dir)})
        post_form("Reset", {})
    finally:
        proc.terminate()
        try:
            proc.wait(timeout=10)
        except subprocess.TimeoutExpired:
            proc.kill()

    exported = out_export_dir / "ExportedProject"
    return exported if exported.exists() else out_export_dir


def save_rgba8_png(img: Image.Image, dest: Path) -> None:
    """Save a guaranteed 8-bit RGBA non-interlaced PNG compatible with InjectionMoldProtocol."""
    dest.parent.mkdir(parents=True, exist_ok=True)
    rgba = img.convert("RGBA")
    rgba.save(dest, format="PNG", interlace=0)


def build_guid_index(assets_dir: Path) -> dict[str, Path]:
    """Index .meta files -> asset paths for fast Texture2D GUID resolution."""
    index: dict[str, Path] = {}
    for meta in assets_dir.rglob("*.png.meta"):
        try:
            m = META_GUID_RE.search(meta.read_text(encoding="utf-8", errors="ignore"))
            if m:
                asset_path = meta.with_suffix("")
                if asset_path.exists():
                    index[m.group(1)] = asset_path
        except OSError:
            continue
    return index


def crop_sprite_asset(sprite_asset: Path, guid_map: dict[str, Path], tex_cache: dict[Path, Image.Image]) -> Image.Image | None:
    """Slice an exported Unity .asset Sprite out of its source Texture2D atlas."""
    txt = sprite_asset.read_text(encoding="utf-8", errors="ignore")
    rm = RECT_RE.search(txt)
    tm = TEX_GUID_RE.search(txt)
    if not rm or not tm:
        return None
    tex_path = guid_map.get(tm.group(1))
    if not tex_path or not tex_path.exists():
        return None
    if tex_path not in tex_cache:
        tex_cache[tex_path] = Image.open(tex_path).convert("RGBA")
    atlas = tex_cache[tex_path]
    x, y, w, h = (float(rm.group(i)) for i in range(1, 5))
    if w <= 0 or h <= 0:
        return None
    # Unity Sprite m_Rect origin is bottom-left; PIL origin is top-left
    left = int(round(x))
    top = int(round(atlas.height - (y + h)))
    right = int(round(x + w))
    bottom = int(round(atlas.height - y))
    return atlas.crop((max(0, left), max(0, top), min(atlas.width, right), min(atlas.height, bottom)))


def verify_donor_export(exported_project: Path) -> Path:
    """Verify the user has a valid locally exported Unity project from their owned donor game."""
    assets_dir = exported_project / "Assets" if (exported_project / "Assets").exists() else exported_project
    if not assets_dir.exists():
        raise FileNotFoundError(
            f"ExportedProject Assets folder not found at {assets_dir}. "
            "Export your legally owned donor game with AssetRipper Premium first."
        )
    has_sprites = any(assets_dir.rglob("*.png"))
    has_data = any(assets_dir.rglob("*.json")) or any(assets_dir.rglob("*.bytes")) or any(assets_dir.rglob("*.asset"))
    if not has_sprites or not has_data:
        raise RuntimeError(
            f"Incomplete donor game export at {assets_dir} (sprites={has_sprites}, data={has_data}). "
            "Verify your local donor game installation and re-run AssetRipper Premium."
        )
    return assets_dir


def stage_decompiled_shaders(assets_dir: Path, shader_project_dir: Path) -> dict[str, int]:
    """Copy AssetRipper Premium decompiled shaders, shadergraphs, and materials into the Unity 6 bundle builder."""
    target_shaders = shader_project_dir / "Assets" / "imp_bundle" / "shaders"
    target_mats = shader_project_dir / "Assets" / "imp_bundle" / "materials"
    target_shaders.mkdir(parents=True, exist_ok=True)
    target_mats.mkdir(parents=True, exist_ok=True)

    counts = {"shaders": 0, "shadergraphs": 0, "materials": 0}
    for src_shader in assets_dir.rglob("*.shader"):
        txt = src_shader.read_text(encoding="utf-8", errors="ignore")
        # Skip AssetRipper Free dummy stubs; accept genuine decompiled ShaderLab/HLSL
        if "DummyShader" in txt or "HLSLPROGRAM" not in txt and "CGPROGRAM" not in txt:
            continue
        shutil.copy2(src_shader, target_shaders / src_shader.name)
        counts["shaders"] += 1

    for src_sg in assets_dir.rglob("*.shadergraph"):
        shutil.copy2(src_sg, target_shaders / src_sg.name)
        counts["shadergraphs"] += 1

    for src_mat in assets_dir.rglob("*.mat"):
        shutil.copy2(src_mat, target_mats / src_mat.name)
        counts["materials"] += 1

    return counts


def _extract_token_fields(entry: dict[str, Any], fields: tuple[str, ...]) -> list[str]:
    """Extract normalized unique string tokens from a local donor JSON entry."""
    found: list[str] = []
    seen: set[str] = set()
    for field in fields:
        val = entry.get(field)
        if not val:
            continue
        items = val if isinstance(val, list) else ([v.strip() for v in val.split(",")] if isinstance(val, str) else [val])
        for item in items:
            tok = ""
            if isinstance(item, str):
                tok = item.strip()
            elif isinstance(item, dict):
                tok = str(item.get("id") or item.get("name") or item.get("key") or "").strip()
            if tok and tok.lower() not in seen:
                seen.add(tok.lower())
                found.append(tok)
    return found


def extract_keywords(entry: dict[str, Any]) -> list[str]:
    """Extract normalized keyword/tag tokens from a local donor JSON entry."""
    return _extract_token_fields(
        entry,
        ("keywords", "tags", "characterKeywords", "requiredKeywords", "weaponKeywords"),
    )


def extract_faction_keywords(entry: dict[str, Any]) -> list[str]:
    """Extract normalized faction tokens from a local donor JSON entry."""
    return _extract_token_fields(entry, ("factionKeywords", "factions", "faction"))



MONOBEHAVIOUR_SKIP_KEYS = {
    "m_ObjectHideFlags", "m_CorrespondingSourceObject", "m_PrefabInstance",
    "m_PrefabAsset", "m_GameObject", "m_Enabled", "m_EditorHideFlags",
    "m_Script", "m_Name", "m_EditorClassIdentifier",
}
SCALAR_FIELD_RE = re.compile(r"^  ([A-Za-z_][A-Za-z0-9_]*):\s*([^\n{][^\n]*)$", re.M)
VEC2_FIELD_RE = re.compile(
    r"^  ([A-Za-z_][A-Za-z0-9_]*):\s*\{x:\s*([0-9eE.+\-]+),\s*y:\s*([0-9eE.+\-]+)(?:,\s*z:\s*([0-9eE.+\-]+))?\}",
    re.M,
)


def _parse_yaml_scalar(raw: str) -> Any:
    s = raw.strip()
    if s in ("true", "True"):
        return True
    if s in ("false", "False"):
        return False
    try:
        if "." in s or "e" in s.lower():
            return float(s)
        return int(s)
    except ValueError:
        return s.strip("\"'")


def extract_prefab_weapon_params(
    assets_dir: Path,
    weapon_entries: list[dict[str, Any]],
    out_vfx: Path,
) -> dict[str, Any]:
    """
    Generic Unity .prefab YAML parameter extractor.
    Matches donor weapon/projectile .prefab files to extracted weapon entries by normalized token,
    extracts MonoBehaviour serialized scalar/vector fields, and indexes discovered VFX sprite families.
    """
    prefabs: list[tuple[str, Path]] = []
    for pf in assets_dir.rglob("*.prefab"):
        if pf.is_symlink():
            continue
        tok = re.sub(r"[^a-z0-9]", "", pf.stem.lower())
        if tok:
            prefabs.append((tok, pf))

    # Index multi-frame VFX families from extracted PNGs (e.g., VFX_Foo_1.png .. VFX_Foo_N.png)
    vfx_families_all: dict[str, int] = {}
    for img in out_vfx.glob("*.png"):
        stem = img.stem
        m = re.match(r"^(.+)_(\d+)$", stem)
        base = m.group(1) if m else stem
        vfx_families_all[base] = vfx_families_all.get(base, 0) + 1

    weapons_out: dict[str, Any] = {}
    for w in weapon_entries:
        wid = int(w.get("WeaponId", 0))
        if wid == 0:
            continue
        name_tok = re.sub(r"[^a-z0-9]", "", str(w.get("Name") or w.get("Key") or "").lower())
        fields: dict[str, Any] = {}

        if len(name_tok) >= 4:
            for ptok, pf in prefabs:
                if name_tok in ptok:
                    try:
                        yaml_txt = pf.read_text(encoding="utf-8", errors="ignore")
                    except OSError:
                        continue
                    for block in yaml_txt.split("--- !u!114 ")[1:]:
                        for m in VEC2_FIELD_RE.finditer(block):
                            k = m.group(1)
                            if k in MONOBEHAVIOUR_SKIP_KEYS:
                                continue
                            vec = [float(m.group(2)), float(m.group(3))]
                            if m.group(4) is not None:
                                vec.append(float(m.group(4)))
                            fields.setdefault(k, vec)
                        for m in SCALAR_FIELD_RE.finditer(block):
                            k, v = m.group(1), m.group(2).strip()
                            if k in MONOBEHAVIOUR_SKIP_KEYS or not v or v.startswith("{"):
                                continue
                            val = _parse_yaml_scalar(v)
                            if isinstance(val, (int, float, bool)):
                                fields.setdefault(k, val)

        matched_fams: dict[str, dict[str, Any]] = {}
        if len(name_tok) >= 4:
            for fam, cnt in vfx_families_all.items():
                if name_tok in re.sub(r"[^a-z0-9]", "", fam.lower()):
                    matched_fams[fam] = {
                        "prefix": fam,
                        "frameCount": cnt,
                        "fps": 24.0 if cnt >= 10 else 18.0,
                        "blendMode": 0,
                    }

        weapons_out[str(wid)] = {
            "weaponId": wid,
            "sourceId": str(w.get("SourceId") or ""),
            "name": str(w.get("Name") or ""),
            "archetype": str(w.get("Archetype") or "Projectile"),
            "behavior": str(w.get("Behavior") or ""),
            "hitVfx": int(w.get("HitVfxType", 1)),
            "statusEffectKind": str(w.get("StatusEffectKind") or ""),
            "projectileSprite": str(w.get("ProjectileSprite") or ""),
            "explosionSprite": str(w.get("ExplosionSprite") or ""),
            "audioClip": str(w.get("AudioClip") or ""),
            "explosionAudioClip": str(w.get("ExplosionAudioClip") or ""),
            "serializedFields": fields,
            "vfxFamilies": matched_fams,
        }

    return {"weapons": weapons_out, "hitVfx": {}}


def extract_all(assets_dir: Path, out_pack_dir: Path, shader_project_dir: Path | None) -> None:
    """Extract characters (Customello), weapons, icons, VFX, audio, and shaders from local AssetRipper export."""
    out_chars = out_pack_dir / "CustomCharacters"
    out_icons = out_pack_dir / "icons"
    out_vfx = out_pack_dir / "vfx"
    out_audio = out_pack_dir / "audio"
    for d in (out_chars, out_icons, out_vfx, out_audio):
        d.mkdir(parents=True, exist_ok=True)

    print("[IMP] Indexing Texture2D GUIDs...")
    guid_map = build_guid_index(assets_dir)
    tex_cache: dict[Path, Image.Image] = {}

    # 1. Extract weapon/passive icons, status icons & VFX sprites (sliced from Sprite .assets or loose .pngs)
    icon_count = 0
    vfx_count = 0
    status_vfx_prefixes = ("VFX_", "Status_", "Flame", "Hit", "Shockwave", "FlareCircle", "ProjectileFlame")
    sprite_by_stem: dict[str, Path] = {}
    for sp in assets_dir.rglob("*.asset"):
        stem = sp.stem
        if stem.startswith(("W_", "Passive_", "Pickup_", "Arcana_", "C_", "Portrait_")) or stem.startswith(status_vfx_prefixes):
            sprite_by_stem[stem] = sp

    for stem, sp in sorted(sprite_by_stem.items()):
        if stem.startswith(("W_", "Passive_", "Pickup_", "Arcana_")):
            img = crop_sprite_asset(sp, guid_map, tex_cache)
            if img is not None:
                save_rgba8_png(img, out_icons / f"{stem}.png")
                icon_count += 1
        elif stem.startswith(status_vfx_prefixes):
            img = crop_sprite_asset(sp, guid_map, tex_cache)
            if img is not None:
                save_rgba8_png(img, out_vfx / f"{stem}.png")
                vfx_count += 1

    # 2. Extract character sprites & portraits grouped by Customello folders from donor Character JSON data
    char_json_candidates = [p for p in assets_dir.rglob("*character*.json") if p.stat().st_size > 1000]
    char_count = 0
    for cjson in char_json_candidates:
        try:
            raw = json.loads(cjson.read_text(encoding="utf-8", errors="ignore"))
        except Exception:
            continue
        if not isinstance(raw, dict):
            continue
        for cid, entries in raw.items():
            if not isinstance(entries, list) or not entries or not isinstance(entries[0], dict):
                continue
            if "DEBUG" in cid.upper():
                continue
            if not cid or cid in (".", "..") or "/" in cid or "\\" in cid or Path(cid).is_absolute():
                continue
            lv0 = dict(entries[0])
            sprite_name = str(lv0.get("spriteName") or "")
            if not sprite_name:
                continue
            prefix = re.sub(r"\d+\.png$", "", sprite_name, flags=re.I)
            pkg_dir = (out_chars / cid).resolve()
            if not pkg_dir.is_relative_to(out_chars.resolve()):
                continue
            spr_dir = pkg_dir / "sprites"

            frames_written = 0
            for idx in range(1, int(lv0.get("walkingFrames") or 4) + 1):
                stem = f"{prefix}{idx:02d}"
                sp_path = sprite_by_stem.get(stem)
                if sp_path:
                    img = crop_sprite_asset(sp_path, guid_map, tex_cache)
                    if img is not None:
                        save_rgba8_png(img, spr_dir / f"{stem}.png")
                        frames_written += 1

            if frames_written == 0:
                continue

            # Portrait -> charsel.png (fall back to frame 01 per Customello spec)
            portrait_name = Path(str(lv0.get("charSelFrame") or "")).stem
            p_sp = sprite_by_stem.get(portrait_name) if portrait_name else None
            p_img = crop_sprite_asset(p_sp, guid_map, tex_cache) if p_sp else None
            if p_img is not None:
                save_rgba8_png(p_img, pkg_dir / "charsel.png")
            else:
                first_frame = spr_dir / f"{prefix}01.png"
                if first_frame.exists():
                    shutil.copy2(first_frame, pkg_dir / "charsel.png")

            # Strip incompatible donor-only keys and persist Customello character.json + localization.json
            for drop_key in ("placeholder", "showcase", "skins"):
                lv0.pop(drop_key, None)
            lv0["hidden"] = False
            lv0["alwaysHidden"] = False
            lv0["secret"] = False
            lv0["isBought"] = True
            char_keywords = extract_keywords(lv0)
            char_factions = extract_faction_keywords(lv0)
            imp_meta: dict[str, Any] = {"sourceId": cid, "key": cid}
            if char_keywords:
                imp_meta["keywords"] = char_keywords
            if char_factions:
                imp_meta["factionKeywords"] = char_factions
            lv0["_impMeta"] = imp_meta

            pkg_dir.mkdir(parents=True, exist_ok=True)
            (pkg_dir / "character.json").write_text(
                json.dumps([lv0, *entries[1:]], indent=2, ensure_ascii=False),
                encoding="utf-8",
            )
            loc_payload = {
                "en": {
                    "prefix": str(lv0.get("prefix") or ""),
                    "charName": str(lv0.get("charName") or cid),
                    "surname": str(lv0.get("surname") or ""),
                    "description": str(lv0.get("description") or ""),
                }
            }
            (pkg_dir / "localization.json").write_text(
                json.dumps(loc_payload, indent=2, ensure_ascii=False),
                encoding="utf-8",
            )
            char_count += 1

    # 3. Extract weapon catalog (names, descriptions, levels, icons, and local VFX/material bindings)
    vfx_names = [p.name for p in sorted(out_vfx.glob("*.png"))]
    mat_names = [p.stem for p in sorted(assets_dir.rglob("*.mat"))]
    weapon_entries: list[dict] = []
    wpn_json_candidates = [p for p in assets_dir.rglob("*weapon*.json") if p.stat().st_size > 1000]
    next_wpn_id = 805306629
    seen_wpns: set[str] = set()
    for wjson in wpn_json_candidates:
        try:
            raw = json.loads(wjson.read_text(encoding="utf-8", errors="ignore"))
        except Exception:
            continue
        if not isinstance(raw, dict):
            continue
        for wid_key, levels in raw.items():
            if wid_key in seen_wpns or not isinstance(levels, list) or not levels or not isinstance(levels[0], dict):
                continue
            if "DEBUG" in wid_key.upper():
                continue
            seen_wpns.add(wid_key)
            lv0 = levels[0]
            stem_token = re.sub(r"[^A-Za-z0-9]", "", str(lv0.get("name") or wid_key)).lower()
            vfx_map: dict[str, str] = {}
            mat_map: dict[str, str] = {}
            if len(stem_token) >= 4:
                for vf in vfx_names:
                    vlow = re.sub(r"[^A-Za-z0-9]", "", vf).lower()
                    if stem_token not in vlow:
                        continue
                    if "muzzle" in vlow and "muzzleFlash" not in vfx_map:
                        vfx_map["muzzleFlash"] = vf
                    elif "explosion" in vlow and "deathExplosion" not in vfx_map:
                        vfx_map["deathExplosion"] = vf
                    elif "impact" in vlow and "impact" not in vfx_map:
                        vfx_map["impact"] = vf
                    elif "decal" in vlow and "underDecal" not in vfx_map:
                        vfx_map["underDecal"] = vf
                    elif "shield" in vlow and "playerShield" not in vfx_map:
                        vfx_map["playerShield"] = vf
                    elif "glow" in vlow and "rigGlow" not in vfx_map:
                        vfx_map["rigGlow"] = vf
                    elif "beam" in vlow and "rigBeam" not in vfx_map:
                        vfx_map["rigBeam"] = vf
                for mn in mat_names:
                    mlow = re.sub(r"[^A-Za-z0-9]", "", mn).lower()
                    if stem_token not in mlow:
                        continue
                    if "trail" in mlow and "trail" not in mat_map:
                        mat_map["trail"] = mn
                    elif "glow" in mlow and "rigGlow" not in mat_map:
                        mat_map["rigGlow"] = mn
                    elif "ray" in mlow and "rigRay" not in mat_map:
                        mat_map["rigRay"] = mn
                    elif "zone" not in mat_map:
                        mat_map["zone"] = mn

            weapon_entries.append({
                "SourceId": wid_key,
                "Key": wid_key,
                "WeaponId": next_wpn_id,
                "Name": str(lv0.get("name") or wid_key),
                "Description": str(lv0.get("description") or ""),
                "Tips": str(lv0.get("tips") or ""),
                "Texture": "IMP_Items",
                "FrameName": str(lv0.get("frameName") or ""),
                "Archetype": "Projectile",
                "IsEvolution": bool(lv0.get("isEvolution", False)),
                "Keywords": extract_keywords(lv0),
                "FactionKeywords": extract_faction_keywords(lv0),
                "Vfx": vfx_map,
                "Materials": mat_map,
            })
            next_wpn_id += 1

    if weapon_entries:
        (out_pack_dir / "weapons.json").write_text(
            json.dumps({"Weapons": weapon_entries}, indent=2, ensure_ascii=False),
            encoding="utf-8",
        )
        imp_params = extract_prefab_weapon_params(assets_dir, weapon_entries, out_vfx)
        (out_pack_dir / "imp_weapon_params.json").write_text(
            json.dumps(imp_params, indent=2, ensure_ascii=False),
            encoding="utf-8",
        )

    # 4. Extract weapon & status effect .ogg / .wav audio clips
    audio_count = 0
    audio_names: list[str] = []
    for ext in ("*.ogg", "*.wav"):
        for clip in assets_dir.rglob(ext):
            if clip.is_symlink():
                continue
            if clip.stem.startswith(("WPN_", "SFX_", "UI_", "SE_", "STAT_", "Status")):
                shutil.copy2(clip, out_audio / clip.name)
                audio_names.append(clip.name)
                audio_count += 1

    # 4b. Auto-generate status_effects.json from locally extracted Status_* icons, VFX_StatusEffect_* animations, shaders, and audio
    status_entries: list[dict] = []
    discovered_statuses: set[str] = set()
    for p in out_vfx.glob("Status_*.png"):
        discovered_statuses.add(p.stem[len("Status_"):])
    for p in out_vfx.glob("VFX_StatusEffect_*.png"):
        base = re.sub(r"_\d+$", "", p.stem[len("VFX_StatusEffect_"):])
        if base:
            discovered_statuses.add(base)

    for st_name in sorted(discovered_statuses):
        st_tok = re.sub(r"[^a-z0-9]", "", st_name.lower())
        icon_file = f"Status_{st_name}.png" if (out_vfx / f"Status_{st_name}.png").exists() else ""
        vfx_file = f"VFX_StatusEffect_{st_name}_1.png" if (out_vfx / f"VFX_StatusEffect_{st_name}_1.png").exists() else ""
        matched_mat = next((m for m in mat_names if st_tok and st_tok in re.sub(r"[^a-z0-9]", "", m.lower()) and "status" in m.lower()), "")
        matched_sfx = next((a for a in sorted(audio_names) if st_tok and st_tok in re.sub(r"[^a-z0-9]", "", a.lower())), "")
        status_entries.append({
            "Kind": st_name.lower(),
            "IconSprite": icon_file,
            "VfxSprite": vfx_file,
            "Material": matched_mat,
            "AudioClip": matched_sfx,
        })

    if status_entries:
        (out_pack_dir / "status_effects.json").write_text(
            json.dumps({"StatusEffects": status_entries}, indent=2, ensure_ascii=False),
            encoding="utf-8",
        )

    print(
        f"[IMP] Extracted pack to {out_pack_dir}: "
        f"characters={char_count}, weapons={len(weapon_entries)}, status_effects={len(status_entries)}, "
        f"icons={icon_count}, vfx={vfx_count}, audio={audio_count}"
    )

    # 5. Stage decompiled shaders, SpriteAtlas inputs, and audio into tools/shader_bundle/
    if shader_project_dir is not None:
        sc = stage_decompiled_shaders(assets_dir, shader_project_dir)
        staged_sprites_icons = shader_project_dir / "Assets" / "imp_bundle" / "sprites" / "icons"
        staged_sprites_vfx = shader_project_dir / "Assets" / "imp_bundle" / "sprites" / "vfx"
        staged_audio = shader_project_dir / "Assets" / "imp_bundle" / "audio"
        for d in (staged_sprites_icons, staged_sprites_vfx, staged_audio):
            d.mkdir(parents=True, exist_ok=True)
        for p in out_icons.glob("*.png"):
            if not p.is_symlink():
                shutil.copy2(p, staged_sprites_icons / p.name)
        for p in out_vfx.glob("*.png"):
            if not p.is_symlink():
                shutil.copy2(p, staged_sprites_vfx / p.name)
        for p in out_audio.glob("*"):
            if p.is_file() and not p.is_symlink():
                shutil.copy2(p, staged_audio / p.name)
        print(
            f"[IMP] Staged bundle inputs into {shader_project_dir}: "
            f"shaders={sc['shaders']}, shadergraphs={sc['shadergraphs']}, materials={sc['materials']}, "
            f"icons={icon_count}, vfx={vfx_count}, audio={audio_count}"
        )
        if sc["shaders"] == 0 and sc["shadergraphs"] == 0:
            print(
                "[IMP] WARNING: 0 decompiled shaders found. Ensure you exported with AssetRipper Premium "
                "(ShaderExportMode=Decompile) before running Unity 6 BuildImpShaderBundle.",
                file=sys.stderr,
            )


def main() -> int:
    ap = argparse.ArgumentParser(
        description="Clean-room local asset extractor for Injection Mold Protocol (requires owned donor game + AssetRipper Premium)."
    )
    ap.add_argument("--exported-project", type=Path, help="Path to existing AssetRipper Premium ExportedProject directory.")
    ap.add_argument("--game-dir", type=Path, help="Path to locally installed donor game folder (Steam / Epic / unpacked APK).")
    ap.add_argument("--assetripper", type=Path, help="Path to local AssetRipper Premium executable (used with --game-dir).")
    ap.add_argument("--work-dir", type=Path, default=Path("./imp_rip_work"), help="Temporary directory for AssetRipper export.")
    ap.add_argument("--output", "--out", dest="output", type=Path, help="Output UserData/InjectionMoldProtocol directory (auto-detected on PC if omitted).")
    ap.add_argument(
        "--shader-project",
        "--stage-shaders",
        dest="shader_project",
        type=Path,
        default=Path(__file__).resolve().parent / "shader_bundle",
        help="Unity 6 shader bundle project directory for staging AssetRipper Premium shaders.",
    )
    args = ap.parse_args()

    out_dir = args.output or detect_vs_userdata_dir()
    if out_dir is None:
        print("ERROR: Could not auto-detect Vampire Survivors UserData directory. Specify --output.", file=sys.stderr)
        return 2

    if args.exported_project:
        exported = args.exported_project
    elif args.game_dir and args.assetripper:
        exported = drive_assetripper_headless(args.assetripper, args.game_dir, args.work_dir)
    else:
        print("ERROR: Provide either --exported-project <dir> OR both --game-dir <dir> and --assetripper <exe>.", file=sys.stderr)
        return 2

    assets_dir = verify_donor_export(exported)
    extract_all(assets_dir, out_dir, args.shader_project)
    print("[IMP] Next step: Open tools/shader_bundle in Unity 6 (6000.0.62f1) and build imp_shaders_pc.bundle / imp_shaders_android.bundle.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
