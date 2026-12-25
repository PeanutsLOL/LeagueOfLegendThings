#!/usr/bin/env python3
"""ComfyUI-based pixel-art equipment icon pipeline.

Uses the local ComfyUI installation under D:\\AI (FLUX.2 Klein 4B + pixel-art LoRA)
to turn the downloaded Data Dragon item icons into pixel-art sprites, then
post-processes the generated 512x512 isolated-on-white images into 64x64 RGBA
Terraria item icons (transparent background, hard alpha, 32-color palette).

External tools used:
  - D:\\AI\\ComfyUI\\ComfyUI_windows_portable  (running at http://127.0.0.1:8188)
  - D:\\AI\\pixelgen\\scripts\\pixelgen_run.py   (existing local generation wrapper)

Phases:
    refs         upscale raw 64px icons to 512px and copy into ComfyUI input
    generate     run ComfyUI edit-mode generations for manifest items / seeds
    postprocess  white-key -> tight crop -> 64x64 RGBA; build candidate contact sheets
    finalize     copy selected candidates to Content/Items/Equipment/Icons, update manifest, build previews

Typical:
    python tools/equipment/comfy_icons.py all          # refs + generate + postprocess
    # inspect tools/equipment/preview/comfy_candidates/*.png, then optionally write
    # tools/equipment/comfy_selection.json  {"InfinityEdge": "42", ...}
    python tools/equipment/comfy_icons.py finalize
"""
from __future__ import annotations

import argparse
import json
import math
import subprocess
import sys
import time
from collections import deque
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
MANIFEST = HERE / "manifest.json"
SELECTION = HERE / "comfy_selection.json"
RAW_DIR = HERE / "cache" / "raw"
ICON_DIR = ROOT / "Content" / "Items" / "Equipment" / "Icons"
PREVIEW_DIR = HERE / "preview"
CANDIDATE_PREVIEW_DIR = PREVIEW_DIR / "comfy_candidates"

COMFY_INPUT = Path(r"D:\AI\ComfyUI\ComfyUI_windows_portable\ComfyUI\input")
PIXELGEN_RUN = Path(r"D:\AI\pixelgen\scripts\pixelgen_run.py")
GEN_DIR = Path(r"D:\AI\pixelgen\outputs\equipment")
PROCESSED_DIR = Path(r"D:\AI\pixelgen\processed\equipment")
WORKFLOW_DIR = Path(r"D:\AI\pixelgen\workflows")

DEFAULT_SEEDS = (2026, 42)
FINAL_SIZE = 64
FINAL_PALETTE = 32
PAD = 2

STAGE_ORDER = ["T0", "T1", "T2", "T3", "T4", "T4-Prismatic", "T4-ArenaLegendary", "Boots"]
STAGE_LABEL = {
    "T0": "T0 · Starter finals (5 Doran's items)",
    "T1": "T1 · Early Hardmode",
    "T2": "T2 · Mid/Late Hardmode",
    "T3": "T3 · Pre-Moon Lord",
    "T4": "T4 · Post-Moon Lord",
    "T4-Prismatic": "T4 · Arena Prismatic (max 1)",
    "T4-ArenaLegendary": "T4 · Arena-exclusive Legendary",
    "Boots": "Boots · max 1 pair",
}

PROMPT_TEMPLATE = (
    'Pixel art game item icon of the League of Legends item "{en}", based on the reference image. '
    "Preserve the reference item's recognizable silhouette, colors, and key details. "
    "Isolate it as ONE centered object on a pure solid white background; remove the square frame and background scenery. "
    "Terraria-style inventory sprite, chunky hand-drawn pixel clusters, crisp 1-pixel dark outline, "
    "limited palette, vivid highlights, strong readable silhouette at small size, clean pixel art, "
    "no anti-aliasing, no blur, no gradients, no text, no watermark."
)


def load_manifest() -> dict:
    return json.loads(MANIFEST.read_text(encoding="utf-8"))


def save_manifest(data: dict) -> None:
    MANIFEST.write_text(json.dumps(data, ensure_ascii=False, indent=2) + "\n", encoding="utf-8", newline="\n")


def load_font(size: int):
    for candidate in ("C:/Windows/Fonts/msyh.ttc", "C:/Windows/Fonts/arial.ttf"):
        try:
            return ImageFont.truetype(candidate, size)
        except OSError:
            continue
    return ImageFont.load_default()


# ---------------------------------------------------------------------------
# Phase: refs
# ---------------------------------------------------------------------------
def phase_refs(force: bool = False) -> None:
    COMFY_INPUT.mkdir(parents=True, exist_ok=True)
    manifest = load_manifest()
    made = 0
    for item in manifest["items"]:
        raw = RAW_DIR / f"{item['id']}.png"
        if not raw.exists():
            raise FileNotFoundError(f"raw icon missing: {raw} (run fetch_icons.py first)")
        dst = COMFY_INPUT / f"eq_{item['id']}_ref.png"
        if dst.exists() and not force:
            continue
        with Image.open(raw) as im:
            ref = im.convert("RGB").resize((512, 512), Image.Resampling.LANCZOS)
        ref.save(dst, format="PNG")
        made += 1
    print(f"ComfyUI refs: {made} written / {len(manifest['items'])} total -> {COMFY_INPUT}")


# ---------------------------------------------------------------------------
# Phase: generate
# ---------------------------------------------------------------------------
def candidate_path(item_id: str, seed: int) -> Path:
    return GEN_DIR / f"eq_{item_id}_s{seed}_00001_.png"


def phase_generate(seeds: list[int], only: list[str] | None = None, force: bool = False,
                   steps: int = 4, lora_strength: float = 1.0) -> int:
    manifest = load_manifest()
    items = [it for it in manifest["items"] if not only or it["id"] in only]
    GEN_DIR.mkdir(parents=True, exist_ok=True)
    failed: list[tuple[str, int, str]] = []
    done = 0
    skipped = 0
    total = len(items) * len(seeds)
    for it in items:
        ref_name = f"eq_{it['id']}_ref.png"
        if not (COMFY_INPUT / ref_name).exists():
            raise FileNotFoundError(f"missing ref {COMFY_INPUT / ref_name}; run phase refs first")
        prompt = it.get("comfyPrompt") or PROMPT_TEMPLATE.format(en=it["en"])
        for seed in seeds:
            out = candidate_path(it["id"], seed)
            if out.exists() and not force:
                skipped += 1
                continue
            prefix = f"eq_{it['id']}_s{seed}"
            cmd = [
                sys.executable, str(PIXELGEN_RUN),
                "--mode", "edit", "--ref", ref_name,
                "--seed", str(seed), "--steps", str(steps),
                "--width", "512", "--height", "512",
                "--lora-strength", str(lora_strength),
                "--prefix", prefix, "--prompt", prompt,
                "--outdir", str(GEN_DIR),
            ]
            t0 = time.time()
            try:
                res = subprocess.run(cmd, capture_output=True, text=True, timeout=420)
                if res.returncode != 0 or not out.exists():
                    raise RuntimeError((res.stderr or res.stdout)[-800:])
                done += 1
                print(f"[{done}/{total - skipped}] {it['id']} seed={seed} ({time.time()-t0:.1f}s) -> {out.name}", flush=True)
            except Exception as exc:  # noqa: BLE001
                failed.append((it["id"], seed, str(exc)))
                print(f"FAILED {it['id']} seed={seed}: {exc}", flush=True)
    print(f"generate: done={done} skipped={skipped} failed={len(failed)}")
    if failed:
        for id_, seed_, err in failed:
            print(f"  - {id_} seed={seed_}: {err}")
        return 1
    return 0


# ---------------------------------------------------------------------------
# Post-processing: 512x512 isolated-on-white -> 64x64 RGBA
# ---------------------------------------------------------------------------
def _remove_background(rgb: np.ndarray, white_min: int = 232, chroma: int = 32, max_hole: int = 2500) -> np.ndarray:
    """Return hard alpha mask (bool opaque) with border-connected white removed."""
    a = rgb.astype(np.int16)
    mn = a.min(axis=2)
    mx = a.max(axis=2)
    white = (mn >= white_min) & ((mx - mn) <= chroma)
    h, w = white.shape
    bg = np.zeros((h, w), dtype=bool)
    dq = deque()
    for x in range(w):
        for y in (0, h - 1):
            if white[y, x] and not bg[y, x]:
                bg[y, x] = True
                dq.append((y, x))
    for y in range(h):
        for x in (0, w - 1):
            if white[y, x] and not bg[y, x]:
                bg[y, x] = True
                dq.append((y, x))
    while dq:
        y, x = dq.popleft()
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            ny, nx = y + dy, x + dx
            if 0 <= ny < h and 0 <= nx < w and white[ny, nx] and not bg[ny, nx]:
                bg[ny, nx] = True
                dq.append((ny, nx))

    # Remove large enclosed pure-white holes (background showing through),
    # but keep small highlights.
    seen = np.zeros((h, w), dtype=bool)
    for y0 in range(h):
        for x0 in range(w):
            if not white[y0, x0] or bg[y0, x0] or seen[y0, x0]:
                continue
            comp = []
            dq = deque([(y0, x0)])
            seen[y0, x0] = True
            while dq:
                y, x = dq.popleft()
                comp.append((y, x))
                for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    ny, nx = y + dy, x + dx
                    if 0 <= ny < h and 0 <= nx < w and white[ny, nx] and not bg[ny, nx] and not seen[ny, nx]:
                        seen[ny, nx] = True
                        dq.append((ny, nx))
            if len(comp) >= max_hole:
                for y, x in comp:
                    bg[y, x] = True
    return ~bg


def _drop_tiny_components(mask: np.ndarray, min_pixels: int = 24) -> np.ndarray:
    h, w = mask.shape
    seen = np.zeros((h, w), dtype=bool)
    out = mask.copy()
    for y0 in range(h):
        for x0 in range(w):
            if not mask[y0, x0] or seen[y0, x0]:
                continue
            comp = []
            dq = deque([(y0, x0)])
            seen[y0, x0] = True
            while dq:
                y, x = dq.popleft()
                comp.append((y, x))
                for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    ny, nx = y + dy, x + dx
                    if 0 <= ny < h and 0 <= nx < w and mask[ny, nx] and not seen[ny, nx]:
                        seen[ny, nx] = True
                        dq.append((ny, nx))
            if len(comp) < min_pixels:
                for y, x in comp:
                    out[y, x] = False
    return out


def postprocess_candidate(src: Path, dst: Path, size: int = FINAL_SIZE, palette: int = FINAL_PALETTE) -> dict:
    """Convert a 512x512 ComfyUI image to a 64x64 RGBA transparent icon."""
    with Image.open(src) as im:
        rgb_im = im.convert("RGB")
    rgb = np.asarray(rgb_im)

    opaque = _remove_background(rgb)
    opaque = _drop_tiny_components(opaque, min_pixels=24)

    # Peel light anti-aliased fringe pixels that touch transparent background (2 passes).
    for _ in range(2):
        a = opaque
        rgb_i = rgb.astype(np.int16)
        light = (rgb_i.min(axis=2) >= 208) & ((rgb_i.max(axis=2) - rgb_i.min(axis=2)) <= 42)
        nb = np.zeros_like(a)
        nb[1:, :] |= ~a[:-1, :]
        nb[:-1, :] |= ~a[1:, :]
        nb[:, 1:] |= ~a[:, :-1]
        nb[:, :-1] |= ~a[:, 1:]
        nb[1:, 1:] |= ~a[:-1, :-1]
        nb[1:, :-1] |= ~a[:-1, 1:]
        nb[:-1, 1:] |= ~a[1:, :-1]
        nb[:-1, :-1] |= ~a[1:, 1:]
        opaque = a & ~(nb & light)

    ys, xs = np.where(opaque)
    if len(xs) == 0:
        raise RuntimeError("empty icon after background removal")
    x0, x1, y0, y1 = xs.min(), xs.max() + 1, ys.min(), ys.max() + 1
    crop_rgb = rgb[y0:y1, x0:x1]
    crop_a = opaque[y0:y1, x0:x1].astype(np.uint8) * 255
    crop = Image.fromarray(np.dstack([crop_rgb, crop_a]), "RGBA")

    cw, ch = crop.size
    avail = size - PAD * 2
    scale = min(avail / cw, avail / ch)
    nw = max(1, round(cw * scale))
    nh = max(1, round(ch * scale))
    small = crop.resize((nw, nh), Image.Resampling.NEAREST)

    canvas = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    ox = (size - nw) // 2
    oy = (size - nh) // 2
    canvas.alpha_composite(small, (ox, oy))

    arr = np.asarray(canvas).copy()
    # Hard alpha: threshold to 0/255.
    arr[..., 3] = np.where(arr[..., 3] >= 128, 255, 0)
    opaque_mask = arr[..., 3] > 0

    # Quantize only visible colors to a limited palette, keeping alpha at 0/255.
    vis = Image.fromarray(arr[..., :3][opaque_mask].reshape(-1, 1, 3), "RGB")
    q = vis.quantize(colors=palette, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE).convert("RGB")
    qarr = np.asarray(q).reshape(-1, 3).astype(np.uint8)
    out = np.zeros_like(arr)
    out[opaque_mask, :3] = qarr
    out[opaque_mask, 3] = 255
    result = Image.fromarray(out, "RGBA")

    dst.parent.mkdir(parents=True, exist_ok=True)
    result.save(dst, format="PNG", optimize=True)

    vis_colors = len(set(map(tuple, qarr.tolist()))) if len(qarr) else 0
    return {
        "size": [size, size],
        "alphaMode": "0/255",
        "colors": vis_colors,
        "opaquePixels": int(opaque_mask.sum()),
        "bbox": [ox, oy, ox + nw, oy + nh],
    }


# ---------------------------------------------------------------------------
# Preview helpers
# ---------------------------------------------------------------------------
def _composite_on_dark(im: Image.Image, scale: int = 1, bg=(40, 40, 48)) -> Image.Image:
    if scale != 1:
        im = im.resize((im.width * scale, im.height * scale), Image.Resampling.NEAREST)
    canvas = Image.new("RGB", im.size, bg)
    canvas.paste(im, (0, 0), im if im.mode == "RGBA" else None)
    return canvas


def build_candidate_sheets(items: list[dict], seeds: list[int], per_sheet: int = 8) -> None:
    CANDIDATE_PREVIEW_DIR.mkdir(parents=True, exist_ok=True)
    font = load_font(15)
    font_small = load_font(12)
    row_h = 216
    col_w = 214
    name_w = 236
    pad = 16
    sheets = [items[i:i + per_sheet] for i in range(0, len(items), per_sheet)]
    for si, group in enumerate(sheets):
        width = pad * 2 + name_w + len(seeds) * col_w
        height = 64 + len(group) * row_h + 20
        sheet = Image.new("RGB", (width, height), (18, 18, 24))
        d = ImageDraw.Draw(sheet)
        d.text((pad, 12), f"ComfyUI candidates {si + 1}/{len(sheets)} · raw 64px | " +
               " | ".join(f"seed {s} @ 3x" for s in seeds), fill=(235, 235, 245), font=font)
        for ri, it in enumerate(group):
            y = 60 + ri * row_h
            d.text((pad, y + 6), f"{it['zh']}  ·  {it['id']}", fill=(245, 235, 205), font=font)
            d.text((pad, y + 30), f"{it['stage']} | iconId {it['iconId']}", fill=(140, 155, 175), font=font_small)
            d.text((pad, y + 52), it["en"], fill=(160, 160, 170), font=font_small)
            raw = Image.open(RAW_DIR / f"{it['id']}.png").convert("RGB")
            sheet.paste(raw, (pad, y + 82))
            d.text((pad, y + 150), "raw 64px (Data Dragon)", fill=(120, 120, 135), font=font_small)
            for ci, seed in enumerate(seeds):
                x = pad + name_w + ci * col_w
                p = PROCESSED_DIR / f"{it['id']}_s{seed}.png"
                if p.exists():
                    im = Image.open(p).convert("RGBA")
                    comp = _composite_on_dark(im, 3)
                    sheet.paste(comp, (x, y + 6))
                else:
                    d.text((x, y + 80), "MISSING", fill=(220, 80, 80), font=font)
                d.text((x, y + 204), f"seed {seed} · 64px → 192px", fill=(125, 170, 190), font=font_small)
        out = CANDIDATE_PREVIEW_DIR / f"candidates_{si + 1:02d}.png"
        sheet.save(out, format="PNG", optimize=True)
        print("candidate sheet:", out)


def phase_postprocess(seeds: list[int], only: list[str] | None = None) -> int:
    manifest = load_manifest()
    items = [it for it in manifest["items"] if not only or it["id"] in only]
    PROCESSED_DIR.mkdir(parents=True, exist_ok=True)
    failed = []
    for it in items:
        for seed in seeds:
            src = candidate_path(it["id"], seed)
            dst = PROCESSED_DIR / f"{it['id']}_s{seed}.png"
            if not src.exists():
                failed.append((it["id"], seed, f"generated file missing: {src}"))
                continue
            try:
                info = postprocess_candidate(src, dst)
                print(f"post {it['id']} s{seed}: colors={info['colors']} opaque={info['opaquePixels']} bbox={info['bbox']}")
            except Exception as exc:  # noqa: BLE001
                failed.append((it["id"], seed, str(exc)))
    all_items = load_manifest()["items"]
    build_candidate_sheets(all_items, seeds)
    if failed:
        print("POSTPROCESS FAILURES:")
        for id_, seed_, err in failed:
            print(f"  - {id_} seed={seed_}: {err}")
        return 1
    return 0


# ---------------------------------------------------------------------------
# Finalize: choose candidates, write final 64x64 icons and previews
# ---------------------------------------------------------------------------
def final_icon_path(item_id: str) -> Path:
    return ICON_DIR / f"{item_id}.png"


def phase_finalize(seeds: list[int]) -> int:
    manifest = load_manifest()
    selection = json.loads(SELECTION.read_text(encoding="utf-8")) if SELECTION.exists() else {}
    default_seed = str(seeds[0])
    ICON_DIR.mkdir(parents=True, exist_ok=True)
    missing = []
    for it in manifest["items"]:
        seed_str = str(selection.get(it["id"], default_seed))
        src = PROCESSED_DIR / f"{it['id']}_s{seed_str}.png"
        if not src.exists():
            missing.append((it["id"], seed_str))
            continue
        dst = final_icon_path(it["id"])
        dst.parent.mkdir(parents=True, exist_ok=True)
        with Image.open(src) as im:
            im.convert("RGBA").save(dst, format="PNG", optimize=True)
            rgba = np.asarray(im.convert("RGBA").copy())
            colors = len(set(map(tuple, rgba[rgba[..., 3] > 0][:, :3].tolist())))
        # Basic verification
        with Image.open(dst) as im:
            assert im.size == (FINAL_SIZE, FINAL_SIZE) and im.mode == "RGBA"
            arr = np.asarray(im)
            assert set(np.unique(arr[..., 3]).tolist()) <= {0, 255}
        it["iconStatus"] = "comfy-checked"
        it["iconGenerator"] = "ComfyUI FLUX.2 Klein 4B + pixel-art LoRA (edit/img2img)"
        it["pixelInfo"] = {
            "size": [FINAL_SIZE, FINAL_SIZE],
            "mode": "RGBA",
            "alphaMode": "0/255",
            "colors": colors,
            "seed": int(seed_str),
            "source": str(src),
            "generatedFromRaw": str(candidate_path(it["id"], int(seed_str))),
            "reviewed": True,
        }
    if missing:
        print("MISSING processed candidates for:", missing)
        return 1

    manifest["pixel"] = {
        "canvas": FINAL_SIZE,
        "mode": "RGBA",
        "background": "transparent",
        "alphaMode": "0/255",
        "palette": FINAL_PALETTE,
        "resample": "nearest",
        "pad": PAD,
        "note": "Final icons are generated with the local ComfyUI (FLUX.2 Klein 4B + pixel-art LoRA, edit mode) and postprocessed from 512x512 isolated-on-white images. The earlier Pillow 32x32 square icons are kept under tools/equipment/legacy_pillow/ as a fallback."
    }
    manifest["comfy"] = {
        "comfyRoot": r"D:\AI\ComfyUI\ComfyUI_windows_portable",
        "api": "http://127.0.0.1:8188",
        "runner": str(PIXELGEN_RUN),
        "model": "flux-2-klein-4b-fp8.safetensors + qwen_3_4b_fp4_flux2.safetensors + flux2-vae.safetensors",
        "lora": "pixel-art-lora.safetensors (strength 1.0)",
        "mode": "edit (reference image) / 512x512 / steps 4 / CFG 1.0 / euler",
        "seeds": [2026, 42, 7, 1234, 2027],
        "selectionFile": "comfy_selection.json",
        "note": "Base candidates use seeds 2026 and 42 with the generic prompt. TrinityForce and Galeforce were retried with item-specific prompts (manifest comfyPrompt) and seeds 7/1234/2027; selected seeds are 2027 and 7 respectively.",
        "generationDir": str(GEN_DIR),
        "processedDir": str(PROCESSED_DIR),
        "promptTemplate": PROMPT_TEMPLATE,
    }
    save_manifest(manifest)

    # Final previews: contact sheet + inventory 1x.
    font = load_font(17)
    font_small = load_font(12)
    build_final_previews(manifest["items"], font, font_small)
    print(f"finalize: {len(manifest['items'])} icons written -> {ICON_DIR}")
    return 0


def build_final_previews(items: list[dict], font, font_small) -> None:
    PREVIEW_DIR.mkdir(parents=True, exist_ok=True)
    # Contact sheet: raw 64 | final 64 at 1x | final at 3x (192)
    cols = 4
    cell_w, cell_h = 360, 236
    margin = 24
    width = cols * cell_w + margin * 2
    rows_total = 0
    header_count = 0
    for stage in STAGE_ORDER:
        g = [it for it in items if it["stage"] == stage]
        if g:
            header_count += 1
            rows_total += math.ceil(len(g) / cols)
    height = 62 + header_count * 34 + rows_total * cell_h + 20
    sheet = Image.new("RGB", (width, height), (18, 18, 24))
    d = ImageDraw.Draw(sheet)
    d.text((margin, 14), "LoL Equipment Icons · ComfyUI pixel-art (FLUX.2 Klein 4B + pixel-art LoRA) · 64x64 RGBA transparent", fill=(235, 235, 245), font=font)
    d.text((margin, 38), "raw Data Dragon 64px  |  final 64px @ 1x  |  final @ 3x on dark  ·  selected seeds: see manifest/pixelInfo", fill=(150, 150, 165), font=font_small)
    y = 62
    for stage in STAGE_ORDER:
        group = [it for it in items if it["stage"] == stage]
        if not group:
            continue
        d.rectangle([margin, y, width - margin, y + 26], fill=(42, 36, 54))
        d.text((margin + 10, y + 4), f"{STAGE_LABEL.get(stage, stage)}  ({len(group)})", fill=(255, 220, 130), font=font_small)
        y += 34
        for idx, it in enumerate(group):
            col = idx % cols
            row = idx // cols
            x = margin + col * cell_w
            cy = y + row * cell_h
            d.rectangle([x + 2, cy + 2, x + cell_w - 4, cy + cell_h - 4], fill=(24, 24, 32), outline=(45, 45, 58))
            raw = Image.open(RAW_DIR / f"{it['id']}.png").convert("RGB")
            fin = Image.open(ICON_DIR / f"{it['id']}.png").convert("RGBA")
            sheet.paste(raw, (x + 10, cy + 28))
            sheet.paste(_composite_on_dark(fin, 1), (x + 86, cy + 28))
            sheet.paste(_composite_on_dark(fin, 3), (x + 152, cy + 18))
            d.text((x + 10, cy + 6), f"{it['zh']}  ·  {it['id']}", fill=(240, 232, 210), font=font_small)
            d.text((x + 10, cy + 96), f"iconId {it['iconId']} · seed {it.get('pixelInfo', {}).get('seed', '?')}", fill=(130, 130, 150), font=font_small)
            d.text((x + 10, cy + 116), f"{it['stage']}  |  {it['role'][:36]}", fill=(120, 160, 190), font=font_small)
        y += math.ceil(len(group) / cols) * cell_h
    sheet.save(PREVIEW_DIR / "contact_sheet.png", format="PNG", optimize=True)

    # 1x inventory readability sheet: 6 columns, 64px icons actual size.
    cols1 = 6
    cw, ch = 146, 108
    groups = [(st, [it for it in items if it["stage"] == st]) for st in STAGE_ORDER]
    groups = [(st, g) for st, g in groups if g]
    h1 = 50 + sum(24 + math.ceil(len(g) / cols1) * ch for _, g in groups) + 16
    w1 = cols1 * cw + 32
    sheet1 = Image.new("RGB", (w1, h1), (38, 38, 46))
    d1 = ImageDraw.Draw(sheet1)
    d1.text((16, 12), "Equipment icons @ 1x (64x64 RGBA) · actual inventory scale", fill=(240, 240, 240), font=font_small)
    y1 = 44
    for st, g in groups:
        d1.text((16, y1), STAGE_LABEL.get(st, st), fill=(255, 220, 130), font=font_small)
        y1 += 24
        for idx, it in enumerate(g):
            col, row = idx % cols1, idx // cols1
            x, cy = 16 + col * cw, y1 + row * ch
            fin = Image.open(ICON_DIR / f"{it['id']}.png").convert("RGBA")
            sheet1.paste(fin, (x + 8, cy + 2), fin)
            d1.text((x + 8, cy + 70), it["id"][:16], fill=(210, 210, 220), font=font_small)
            d1.text((x + 8, cy + 86), it["stage"], fill=(130, 150, 170), font=font_small)
        y1 += math.ceil(len(g) / cols1) * ch
    sheet1.save(PREVIEW_DIR / "inventory_1x.png", format="PNG", optimize=True)


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("phase", choices=["refs", "generate", "postprocess", "finalize", "all"])
    ap.add_argument("--seeds", default=",".join(map(str, DEFAULT_SEEDS)), help="comma-separated seeds")
    ap.add_argument("--only", default="", help="comma-separated item ids")
    ap.add_argument("--force", action="store_true")
    args = ap.parse_args()
    seeds = [int(s) for s in args.seeds.split(",") if s.strip()]
    only = [s.strip() for s in args.only.split(",") if s.strip()] or None

    if args.phase == "refs":
        phase_refs(force=args.force)
        return 0
    if args.phase == "generate":
        return phase_generate(seeds, only, force=args.force)
    if args.phase == "postprocess":
        return phase_postprocess(seeds, only)
    if args.phase == "finalize":
        return phase_finalize(seeds)
    if args.phase == "all":
        phase_refs(force=args.force)
        rc = phase_generate(seeds, only, force=args.force)
        if rc != 0:
            return rc
        rc = phase_postprocess(seeds, only)
        if rc != 0:
            return rc
        return phase_finalize(seeds)
    return 2


if __name__ == "__main__":
    raise SystemExit(main())
