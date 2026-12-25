#!/usr/bin/env python3
"""Batch-download original LoL item icons listed in manifest.json.

Source: Riot Games Data Dragon (official CDN), version pinned in manifest.json.
Wiki item pages are stored in the manifest as reference/attribution links.

Usage:
    python tools/equipment/fetch_icons.py            # download missing icons
    python tools/equipment/fetch_icons.py --force    # redownload everything
"""
from __future__ import annotations

import argparse
import json
import sys
import urllib.request
from pathlib import Path

from PIL import Image

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
MANIFEST = HERE / "manifest.json"
RAW_DIR = HERE / "cache" / "raw"
USER_AGENT = "Mozilla/5.0 (LeagueOfLegendThings equipment icon fetcher)"


def load_manifest() -> dict:
    with MANIFEST.open("r", encoding="utf-8") as f:
        return json.load(f)


def save_manifest(data: dict) -> None:
    with MANIFEST.open("w", encoding="utf-8", newline="\n") as f:
        json.dump(data, f, ensure_ascii=False, indent=2)
        f.write("\n")


def download(url: str, dest: Path, timeout: int = 30) -> tuple[int, int]:
    req = urllib.request.Request(url, headers={"User-Agent": USER_AGENT})
    with urllib.request.urlopen(req, timeout=timeout) as resp:
        data = resp.read()
        status = getattr(resp, "status", 200)
    dest.parent.mkdir(parents=True, exist_ok=True)
    dest.write_bytes(data)
    return status, len(data)


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--force", action="store_true", help="redownload existing raw icons")
    args = parser.parse_args()

    manifest = load_manifest()
    RAW_DIR.mkdir(parents=True, exist_ok=True)
    items = manifest["items"]
    ok = 0
    skipped = 0
    failed: list[tuple[str, str]] = []

    for item in items:
        item_id = item["id"]
        dest = RAW_DIR / f"{item_id}.png"
        if dest.exists() and not args.force:
            skipped += 1
        else:
            try:
                status, size = download(item["iconSource"], dest)
                if status != 200 or size < 500:
                    raise RuntimeError(f"unexpected response: HTTP {status}, {size} bytes")
                with Image.open(dest) as im:
                    im.verify()
                ok += 1
            except Exception as exc:  # noqa: BLE001 - report all failures at the end
                failed.append((item_id, str(exc)))
                if dest.exists():
                    dest.unlink()
                continue

        # Never downgrade an already processed/checked icon status when refetching raw data.
        if item.get("iconStatus") not in ("pixel", "checked", "pillow-checked", "comfy-checked", "comfy32-checked"):
            item["iconStatus"] = "raw"

    save_manifest(manifest)

    # Validate every raw file (including previously downloaded ones).
    valid = 0
    for item in items:
        dest = RAW_DIR / f"{item['id']}.png"
        if not dest.exists():
            failed.append((item["id"], "raw file missing after fetch"))
            continue
        try:
            with Image.open(dest) as im:
                if im.size != (64, 64):
                    failed.append((item["id"], f"unexpected raw size: {im.size}"))
                    continue
            valid += 1
        except Exception as exc:  # noqa: BLE001
            failed.append((item["id"], f"invalid image: {exc}"))

    print(f"raw dir : {RAW_DIR}")
    print(f"downloaded: {ok}, skipped(existing): {skipped}, valid: {valid}/{len(items)}")
    if failed:
        print("FAILED:")
        for item_id, err in failed:
            print(f"  - {item_id}: {err}")
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
