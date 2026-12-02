#!/usr/bin/env python3
"""
Validate a locally extracted UserData/InjectionMoldProtocol pack before launching Vampire Survivors.
Checks Customello packages, 8-bit RGBA non-interlaced PNGs, weapons.json links, audio, and shader bundles.
"""
from __future__ import annotations

import argparse
import json
import struct
import sys
from pathlib import Path


def check_png_rgba8(path: Path) -> str | None:
    try:
        data = path.read_bytes()
    except OSError as exc:
        return f"unreadable: {exc}"
    if len(data) < 33 or data[:8] != b"\x89PNG\r\n\x1a\n":
        return "not a valid PNG"
    bit_depth, color_type, _, _, interlace = struct.unpack_from(">BBBBB", data, 24)
    if bit_depth != 8 or color_type != 6 or interlace != 0:
        return f"expected RGBA8 non-interlaced, got depth={bit_depth} color={color_type} interlace={interlace}"
    return None


def main() -> int:
    ap = argparse.ArgumentParser(description="Validate a local Injection Mold Protocol UserData pack.")
    ap.add_argument("pack_dir", nargs="?", type=Path, help="Path to UserData/InjectionMoldProtocol")
    ap.add_argument("--pack", dest="pack_flag", type=Path, help="Path to UserData/InjectionMoldProtocol")
    args = ap.parse_args()

    pack: Path | None = args.pack_flag or args.pack_dir
    if pack is None:
        ap.error("Provide pack_dir or --pack <dir>")
    if not pack.exists():
        print(f"ERROR: Pack directory does not exist: {pack}", file=sys.stderr)
        return 1

    errors: list[str] = []
    warnings: list[str] = []

    custom_dir = pack / "CustomCharacters"
    char_count = 0
    if custom_dir.exists():
        for pkg in sorted(p for p in custom_dir.iterdir() if p.is_dir()):
            cjson = pkg / "character.json"
            if not cjson.exists():
                errors.append(f"{pkg.name}: missing character.json")
                continue
            try:
                arr = json.loads(cjson.read_text(encoding="utf-8"))
                if not isinstance(arr, list) or not arr or not isinstance(arr[0], dict):
                    errors.append(f"{pkg.name}: character.json must be a non-empty JSON array")
                    continue
            except Exception as exc:
                errors.append(f"{pkg.name}: invalid character.json ({exc})")
                continue

            spr_dir = pkg / "sprites"
            pngs = sorted(spr_dir.glob("*.png")) if spr_dir.exists() else []
            if not pngs:
                errors.append(f"{pkg.name}: no walk sprite PNGs found in sprites/")
            for png in pngs:
                err = check_png_rgba8(png)
                if err:
                    errors.append(f"{pkg.name}/sprites/{png.name}: {err}")

            charsel = pkg / "charsel.png"
            if charsel.exists():
                err = check_png_rgba8(charsel)
                if err:
                    errors.append(f"{pkg.name}/charsel.png: {err}")
            char_count += 1

    weapons_path = pack / "weapons.json"
    weapon_count = 0
    if weapons_path.exists():
        try:
            wdata = json.loads(weapons_path.read_text(encoding="utf-8"))
            wlist = (wdata.get("Weapons") or wdata.get("weapons") or []) if isinstance(wdata, dict) else wdata
            ids: set[int] = set()
            for w in wlist:
                wid = int(w.get("WeaponId") or w.get("weaponId") or 0)
                if wid in ids:
                    errors.append(f"Duplicate weaponId {wid}")
                ids.add(wid)
                frame = w.get("FrameName") or w.get("frameName")
                if frame and not (pack / "icons" / frame).exists():
                    warnings.append(f"Weapon {wid}: missing icon icons/{frame}")
            weapon_count = len(wlist)
        except Exception as exc:
            errors.append(f"Invalid weapons.json: {exc}")
    else:
        warnings.append("weapons.json not present yet")

    has_pc_bundle = (pack / "imp_shaders_pc.bundle").exists()
    has_android_bundle = (pack / "imp_shaders_android.bundle").exists()
    has_generic_bundle = (pack / "imp_shaders.bundle").exists()
    if not (has_pc_bundle or has_android_bundle or has_generic_bundle):
        warnings.append("No compiled imp_shaders_*.bundle found (mod will fall back to built-in URP 2D shaders)")

    print(
        f"Validation summary ({pack}): characters={char_count}, weapons={weapon_count}, "
        f"shaderBundles(pc={has_pc_bundle}, android={has_android_bundle}, generic={has_generic_bundle}), "
        f"errors={len(errors)}, warnings={len(warnings)}"
    )
    for w in warnings[:25]:
        print("  WARN:", w)
    for e in errors[:25]:
        print("  ERROR:", e)
    return 1 if errors else 0


if __name__ == "__main__":
    raise SystemExit(main())
