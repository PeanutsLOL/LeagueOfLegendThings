#!/usr/bin/env python3
"""Turn raw Data Dragon item icons into 32x32 Pillow-downscaled pixel icons.

Current active icon pipeline (restored by user preference over the archived
ComfyUI versions). Deterministic, no AI:
  64x64 RGB original -> BOX downscale to 32x32 -> 24-color MEDIANCUT (no dither)
  -> 1px #121018 square border -> 32x32 RGB opaque PNG.

Pipeline per icon:
  1. read raw 64x64 RGB (tools/equipment/cache/raw/<Id>.png)
  2. BOX downscale to 32x32
  3. adaptive palette quantization (24 colors, no dithering)
  4. 1px dark border around the tile
  5. write Content/Items/Equipment/Icons/<Id>.png
  6. update manifest (pixel spec + pixelInfo + status) and rebuild preview/

Run fetch_icons.py first.

Usage:
    python tools/equipment/pixelize_icons.py
"""
from __future__ import annotations

import hashlib
import json
import math
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
MANIFEST = HERE / "manifest.json"
RAW_DIR = HERE / "cache" / "raw"
ICON_DIR = ROOT / "Content" / "Items" / "Equipment" / "Icons"
PREVIEW_DIR = HERE / "preview"

STAGE_ORDER = ["T0", "T1", "T2", "T3", "T4", "T4-Prismatic", "T4-ArenaLegendary", "Boots"]
STAGE_LABEL = {
    "T0": "T0 · Starter finals",
    "T1": "T1 · Early Hardmode",
    "T2": "T2 · Mid/Late Hardmode",
    "T3": "T3 · Pre-Moon Lord",
    "T4": "T4 · Post-Moon Lord",
    "T4-Prismatic": "T4 · Arena Prismatic (max 1)",
    "T4-ArenaLegendary": "T4 · Arena-exclusive Legendary",
    "Boots": "Boots · max 1 pair",
}


def hex_to_rgb(value: str) -> tuple[int, int, int]:
    value = value.lstrip("#")
    return tuple(int(value[i : i + 2], 16) for i in (0, 2, 4))


def load_font(size: int) -> ImageFont.ImageFont:
    for candidate in ("C:/Windows/Fonts/msyh.ttc", "C:/Windows/Fonts/msyhbd.ttc", "C:/Windows/Fonts/arial.ttf"):
        try:
            return ImageFont.truetype(candidate, size)
        except OSError:
            continue
    return ImageFont.load_default()


def process_one(raw_path: Path, out_path: Path, palette: int, border: tuple[int, int, int], border_width: int) -> dict:
    with Image.open(raw_path) as im:
        rgb = im.convert("RGB")
    if rgb.size != (64, 64):
        rgb = rgb.resize((64, 64), Image.Resampling.LANCZOS)

    small = rgb.resize((32, 32), Image.Resampling.BOX)
    quantized = small.quantize(colors=palette, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE).convert("RGB")
    if border_width > 0:
        draw = ImageDraw.Draw(quantized)
        w = border_width
        draw.rectangle([0, 0, 31, w - 1], fill=border)
        draw.rectangle([0, 32 - w, 31, 31], fill=border)
        draw.rectangle([0, 0, w - 1, 31], fill=border)
        draw.rectangle([32 - w, 0, 31, 31], fill=border)

    out_path.parent.mkdir(parents=True, exist_ok=True)
    quantized.save(out_path, format="PNG", optimize=True)
    colors = len(quantized.getcolors(maxcolors=4096) or [])
    return {
        "sha256": hashlib.sha256(out_path.read_bytes()).hexdigest(),
        "colors": colors,
        "size": [32, 32],
    }


def draw_section_header(draw: ImageDraw.ImageDraw, x: int, y: int, width: int, stage: str, count: int, font) -> None:
    draw.rectangle([x, y, x + width, y + 26], fill=(42, 36, 54))
    draw.text((x + 10, y + 4), f"{STAGE_LABEL.get(stage, stage)}  ({count})", fill=(255, 220, 130), font=font)


def build_contact_sheet(items: list[dict], font, font_small) -> None:
    cols = 4
    cell_w, cell_h = 250, 154
    margin = 24
    width = cols * cell_w + margin * 2

    # Pre-compute layout height
    total_h = 62
    for stage in STAGE_ORDER:
        group = [it for it in items if it["stage"] == stage]
        if not group:
            continue
        rows = math.ceil(len(group) / cols)
        total_h += 34 + rows * cell_h
    total_h += 24

    sheet = Image.new("RGB", (width, total_h), (18, 18, 24))
    draw = ImageDraw.Draw(sheet)
    draw.text((margin, 14), "LoL Equipment Icons · raw 64px  |  pixel 32px 1x  |  pixel 32px 3x  (Data Dragon 16.24.1)", fill=(235, 235, 245), font=font)
    draw.text((margin, 38), "32x32 · 24-color median-cut · 1px dark border · no dithering", fill=(150, 150, 165), font=font_small)

    y = 62
    for stage in STAGE_ORDER:
        group = [it for it in items if it["stage"] == stage]
        if not group:
            continue
        draw_section_header(draw, margin, y, width - margin * 2, stage, len(group), font_small)
        y += 34
        for idx, it in enumerate(group):
            col = idx % cols
            row = idx // cols
            x = margin + col * cell_w
            cy = y + row * cell_h
            draw.rectangle([x + 2, cy + 2, x + cell_w - 4, cy + cell_h - 4], fill=(24, 24, 32), outline=(45, 45, 58))

            raw = Image.open(RAW_DIR / f"{it['id']}.png").convert("RGB")
            px = Image.open(ICON_DIR / f"{it['id']}.png").convert("RGB")
            sheet.paste(raw, (x + 10, cy + 22))
            sheet.paste(px, (x + 84, cy + 38))
            sheet.paste(px.resize((96, 96), Image.Resampling.NEAREST), (x + 132, cy + 16))

            draw.text((x + 10, cy + 4), f"{it['zh']}  ·  {it['id']}", fill=(240, 232, 210), font=font_small)
            draw.text((x + 10, cy + 90), f"iconId {it['iconId']}.png", fill=(130, 130, 150), font=font_small)
            draw.text((x + 10, cy + 110), f"{it['stage']}  |  {it['role'][:34]}", fill=(120, 160, 190), font=font_small)
        y += math.ceil(len(group) / cols) * cell_h

    sheet.save(PREVIEW_DIR / "contact_sheet.png", format="PNG", optimize=True)

    # 1x sheet for judging real inventory readability (6 columns, 32px icons, no scaling)
    cols1 = 6
    cw, ch = 150, 76
    groups = [(stage, [it for it in items if it["stage"] == stage]) for stage in STAGE_ORDER]
    groups = [(st, g) for st, g in groups if g]
    h1 = 50 + sum(24 + math.ceil(len(g) / cols1) * ch for _, g in groups) + 16
    w1 = cols1 * cw + 32
    sheet1 = Image.new("RGB", (w1, h1), (38, 38, 46))
    d1 = ImageDraw.Draw(sheet1)
    d1.text((16, 12), "Equipment icons @ 1x (32x32) · actual inventory scale", fill=(240, 240, 240), font=font_small)
    y1 = 44
    for st, g in groups:
        d1.text((16, y1), STAGE_LABEL.get(st, st), fill=(255, 220, 130), font=font_small)
        y1 += 24
        for idx, it in enumerate(g):
            col, row = idx % cols1, idx // cols1
            x, cy = 16 + col * cw, y1 + row * ch
            px = Image.open(ICON_DIR / f"{it['id']}.png").convert("RGB")
            sheet1.paste(px, (x + 8, cy + 4))
            d1.text((x + 44, cy + 4), it["id"][:15], fill=(210, 210, 220), font=font_small)
            d1.text((x + 44, cy + 22), it["stage"], fill=(130, 150, 170), font=font_small)
        y1 += math.ceil(len(g) / cols1) * ch
    sheet1.save(PREVIEW_DIR / "inventory_1x.png", format="PNG", optimize=True)


def main() -> int:
    manifest = json.loads(MANIFEST.read_text(encoding="utf-8"))
    # Pillow spec (the archived ComfyUI variants had different configs).
    palette = 24
    border = hex_to_rgb("#121018")
    border_width = 1

    ICON_DIR.mkdir(parents=True, exist_ok=True)
    PREVIEW_DIR.mkdir(parents=True, exist_ok=True)

    items = manifest["items"]
    errors: list[tuple[str, str]] = []
    processed = 0
    for item in items:
        raw_path = RAW_DIR / f"{item['id']}.png"
        if not raw_path.exists():
            errors.append((item["id"], "raw missing — run fetch_icons.py first"))
            continue
        try:
            info = process_one(raw_path, ICON_DIR / f"{item['id']}.png", palette, border, border_width)
            item["iconStatus"] = "pillow-checked"
            item["iconGenerator"] = "Pillow 32x32 square downscale (BOX, 24-color MEDIANCUT, 1px #121018 border)"
            item.pop("comfyPrompt", None)
            item["pixelInfo"] = {
                "size": [32, 32],
                "mode": "RGB",
                "colors": info["colors"],
                "palette": palette,
                "border": "#121018",
                "resample": "box",
                "dither": "none",
                "sha256": info["sha256"],
                "rawSource": str(raw_path),
                "reviewed": True,
            }
            processed += 1
        except Exception as exc:  # noqa: BLE001
            errors.append((item["id"], str(exc)))

    if processed:
        font = load_font(17)
        font_small = load_font(12)
        items_ok = [it for it in items if (ICON_DIR / f"{it['id']}.png").exists()]
        build_contact_sheet(items_ok, font, font_small)
        manifest["pixel"] = {
            "canvas": 32,
            "mode": "RGB",
            "background": "opaque",
            "palette": palette,
            "dither": "none",
            "resample": "box",
            "border": "#121018",
            "borderWidth": border_width,
            "note": "Current final icons: Pillow deterministic 32x32 square tiles downscaled from Data Dragon 64px originals (BOX), 24-color MEDIANCUT without dithering, 1px #121018 border, opaque RGB. Restored by user preference after two ComfyUI variants (64x64 RGBA and 32x32 Terraria-style RGBA).",
            "lastRun": "pixelize_icons.py",
        }
        manifest.pop("comfy", None)
        manifest["archive"] = {
            "comfy64": "tools/equipment/legacy_comfy64/ (earlier 64x64 RGBA ComfyUI version; archived)",
            "comfy32": "tools/equipment/legacy_comfy32/ (earlier 32x32 Terraria-style ComfyUI version; archived)",
        }
        MANIFEST.write_text(json.dumps(manifest, ensure_ascii=False, indent=2) + "\n", encoding="utf-8", newline="\n")

    print(f"icons dir : {ICON_DIR}")
    print(f"preview   : {PREVIEW_DIR}")
    print(f"processed : {processed}/{len(items)}  (Pillow current: palette={palette}, border=#121018)")
    if errors:
        print("FAILED:")
        for item_id, err in errors:
            print(f"  - {item_id}: {err}")
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
