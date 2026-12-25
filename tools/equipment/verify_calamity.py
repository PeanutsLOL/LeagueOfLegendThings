#!/usr/bin/env python3
"""Static verification for the Calamity profile integration (stdlib only).

Checks, in order:
  1. tools/equipment/data/calamity_recipes.json: coverage, 3-4 materials, counts,
     tier material pools (no post-Moon-Lord materials in T1-T3), ArenaPrism rules.
  2. Every material exists in the cached Calamity 2.2.4 type list
     (tools/equipment/calamity_materials_2.2.4.json); optionally re-hash the local tmod.
  3. C# compile-time isolation: no `using CalamityMod`, no Calamity type references,
     no [ExtendsFromMod], no build.txt/csproj Calamity reference, mod side stays Both.
  4. Soft integration hooks: HasMod / TryFind / PostAddRecipes / recipe conditions /
     config modes / generated catalog CalamityRecipe entries.
  5. Fallback logic paths (static): missing material skips only the Calamity recipe,
     base recipe stays registered; Calamity fails only under the Calamity condition;
     ArenaPrism is resolved as our own item, never via Calamity.
  6. Localization keys for the two recipe conditions exist in en-US and zh-Hans.
  7. calamity_local.json (optional): absent is expected; if present, basic schema check.

Exit code 0 = PASS, 1 = FAIL. Warnings do not fail the run.

Usage:
  python tools/equipment/verify_calamity.py
  python tools/equipment/verify_calamity.py --tmod <path-to-CalamityMod.tmod>
"""
from __future__ import annotations

import argparse
import hashlib
import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
DATA = ROOT / "tools" / "equipment" / "data"
CACHE = ROOT / "tools" / "equipment" / "calamity_materials_2.2.4.json"
MANIFEST = ROOT / "tools" / "equipment" / "manifest.json"
RECIPES = DATA / "calamity_recipes.json"
CAL_LOCAL = DATA / "calamity_local.json"
GEN = ROOT / "Content" / "Systems" / "Equipment" / "EquipmentCatalog.Generated.cs"
RECIPES_CS = ROOT / "Content" / "Systems" / "Equipment" / "EquipmentRecipes.cs"
PROFILE_CS = ROOT / "Content" / "Systems" / "Equipment" / "EquipmentProfile.cs"
SYSTEM_CS = ROOT / "Content" / "Systems" / "Equipment" / "EquipmentSystem.cs"
CONFIG_CS = ROOT / "Content" / "Config" / "EquipmentConfig.cs"
BUILD_TXT = ROOT / "build.txt"
CSPROJ = ROOT / "LeagueOfLegendThings.csproj"
LOC_EN = ROOT / "Localization" / "en-US_Mods.LeagueOfLegendThings.hjson"
LOC_ZH = ROOT / "Localization" / "zh-Hans_Mods.LeagueOfLegendThings.hjson"

T0_IDS = ("DoranBlade", "DoranBow", "DoranHelm", "DoranRing", "DoranShield")

# Designed per-tier pools (see tools/equipment/CALAMITY_PROFILE.md). Keep in sync with the doc.
TIER_POOLS = {
    "T1": {"CryonicBar", "EssenceofEleum", "EssenceofHavoc", "EssenceofSunlight"},
    "T2": {"PerennialBar", "ScoriaBar", "SolarVeil", "PlagueCellCanister"},
    "T3": {"AstralBar", "MeldBlob", "LifeAlloy", "SolarVeil"},
    "T4": {"CosmiliteBar", "AuricBar", "ExoPrism", "AscendantSpiritEssence", "Bloodstone", "ShadowspecBar"},
}

# Materials whose acquisition is post-Moon-Lord (or final endgame) per the 2.1.1 source evidence
# recorded in CALAMITY_PROFILE.md. T1-T3 must never use any of these.
POST_ML_MATERIALS = {
    "CosmiliteBar", "AuricBar", "ExoPrism", "AscendantSpiritEssence", "Bloodstone", "ShadowspecBar",
    "YharonSoulFragment", "RuinousSoul", "DarkPlasma", "TwistingNether", "Necroplasm", "NightmareFuel",
    "EndothermicEnergy", "DarksunFragment", "DivineGeode", "UnholyEssence", "EffulgentFeather", "ReaperTooth",
    "UelibloomBar", "ExodiumCluster",
}

ALLOWED_LOCAL_KEYS = {
    "ad", "ap", "attackSpeedPct", "attackSpeedTarget", "critChancePct", "critDamageBonus", "maxLife",
    "defense", "mana", "manaRegen", "moveSpeedPct", "vampPct", "healShieldPct", "armorPenPct", "magicPenPct", "tenacityPct", "haste",
}

STATION_BY_MANIFEST_STAGE = {
    "T0": "IronAnvil", "Boots": "MythrilAnvil", "T1": "MythrilAnvil", "T2": "MythrilAnvil",
    "T3": "AncientManipulator", "T4": "AncientManipulator", "T4-Prismatic": "AncientManipulator",
    "T4-ArenaLegendary": "AncientManipulator",
}


class Report:
    def __init__(self) -> None:
        self.fails: list[str] = []
        self.warns: list[str] = []
        self.checks = 0

    def ok(self, label: str, detail: str = "") -> None:
        self.checks += 1
        print(f"[PASS] {label}" + (f" - {detail}" if detail else ""))

    def fail(self, label: str, detail: str = "") -> None:
        self.checks += 1
        self.fails.append(label + (f" ({detail})" if detail else ""))
        print(f"[FAIL] {label}" + (f" - {detail}" if detail else ""))

    def warn(self, label: str, detail: str = "") -> None:
        self.warns.append(label + (f" ({detail})" if detail else ""))
        print(f"[WARN] {label}" + (f" - {detail}" if detail else ""))

    def info(self, label: str, detail: str = "") -> None:
        print(f"[INFO] {label}" + (f" - {detail}" if detail else ""))

    def section(self, title: str) -> None:
        print(f"\n== {title} ==")


def load_json(path: Path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def norm(text: str) -> str:
    """Collapse whitespace so regex checks survive formatting changes."""
    return re.sub(r"\s+", " ", text)


def strip_cs(src: str) -> str:
    """Blank comments and string/char literals (keep newlines) for identifier scans."""
    out = []
    i = 0
    n = len(src)

    def blank(start: int, end: int) -> None:
        out.append("".join("\n" if ch == "\n" else " " for ch in src[start:end]))

    while i < n:
        if src.startswith("//", i):
            j = src.find("\n", i + 2)
            j = n if j < 0 else j
            blank(i, j)
            i = j
            continue
        if src.startswith("/*", i):
            j = src.find("*/", i + 2)
            j = n if j < 0 else j + 2
            blank(i, j)
            i = j
            continue
        for prefix, verbatim in (('$@"', True), ('@$"', True), ('@"', True), ('$"', False), ('"', False)):
            if not src.startswith(prefix, i):
                continue
            j = i + len(prefix)
            while j < n:
                ch = src[j]
                if not verbatim and ch == "\\":
                    j += 2
                    continue
                if ch == '"':
                    if verbatim and j + 1 < n and src[j + 1] == '"':
                        j += 2
                        continue
                    j += 1
                    break
                j += 1
            blank(i, j)
            i = j
            break
        else:
            if src[i] == "'":
                j = i + 1
                while j < n:
                    if src[j] == "\\":
                        j += 2
                        continue
                    if src[j] == "'":
                        j += 1
                        break
                    j += 1
                blank(i, j)
                i = j
            else:
                out.append(src[i])
                i += 1
            continue
    return "".join(out)


def parse_generated(text: str) -> dict[str, dict]:
    """Parse top-level EquipmentDef blocks from EquipmentCatalog.Generated.cs."""
    starts = [m.start() for m in re.finditer(r"new EquipmentDef\r?\n\s*\{", text)]
    defs: dict[str, dict] = {}
    for idx, start in enumerate(starts):
        end = starts[idx + 1] if idx + 1 < len(starts) else len(text)
        block = text[start:end]
        mid_m = re.search(r'Id = "([^"]+)"', block)
        if not mid_m:
            continue
        mid = mid_m.group(1)
        base_m = re.search(r"Recipe = new EquipmentRecipe\s*\r?\n\s*\{", block)
        cal_m = re.search(r"CalamityRecipe = new EquipmentRecipe\s*\r?\n\s*\{", block)

        def parse_recipe(seg: str):
            st_m = re.search(r"Station = EquipmentStation\.(\w+)", seg)
            mats = []
            mm = re.search(r"Materials = new EquipmentMaterial\[\]\s*\r?\n\s*\{(.*?)\r?\n\s*\}", seg, re.S)
            if mm:
                for line in mm.group(1).splitlines():
                    line = line.strip()
                    if not line:
                        continue
                    m = re.match(r'EquipmentMaterial\.FromMod\("([^"]+)",\s*"([^"]+)",\s*(\d+)\),', line)
                    if m:
                        mats.append(("FromMod", m.group(1), m.group(2), int(m.group(3))))
                        continue
                    m = re.match(r"EquipmentMaterial\.Vanilla\(ItemID\.(\w+),\s*(\d+)\),", line)
                    if m:
                        mats.append(("Vanilla", None, m.group(1), int(m.group(2))))
                        continue
                    m = re.match(r'EquipmentMaterial\.FromGroup\("([^"]+)",\s*(\d+)\),', line)
                    if m:
                        mats.append(("FromGroup", None, m.group(1), int(m.group(2))))
                        continue
                    mats.append(("UNKNOWN", None, line, 0))
            return (st_m.group(1) if st_m else None), mats

        if base_m and cal_m and cal_m.start() > base_m.start():
            base_seg = block[base_m.start():cal_m.start()]
        else:
            base_seg = block[base_m.start():] if base_m else ""
        base_station, base_mats = parse_recipe(base_seg)
        if cal_m:
            cal_station, cal_mats = parse_recipe(block[cal_m.start():])
        else:
            cal_station, cal_mats = None, None
        defs[mid] = {
            "base_station": base_station,
            "base_mats": base_mats,
            "cal_station": cal_station,
            "cal_mats": cal_mats,
            "cal_null": ("CalamityRecipe = null" in block) and not cal_m,
        }
    return defs


def main() -> int:
    ap = argparse.ArgumentParser(description="Static verification for the Calamity profile integration.")
    ap.add_argument("--tmod", default=None, help="optional path to CalamityMod.tmod to hash-check against the cache")
    args = ap.parse_args()
    rep = Report()

    # ------------------------------------------------------------------ load
    try:
        manifest = load_json(MANIFEST)
        manifest_items = manifest["items"]
        manifest_by_id = {m["id"]: m for m in manifest_items}
        recipes = load_json(RECIPES)
        if not isinstance(recipes, dict) or not isinstance(recipes.get("items"), dict):
            raise ValueError("calamity_recipes.json must be {\"items\": {...}}")
        items = recipes["items"]
        cache = load_json(CACHE)
    except Exception as exc:  # noqa: BLE001
        print(f"[FAIL] cannot load inputs: {exc}")
        return 1

    non_t0 = [m["id"] for m in manifest_items if m["stage"] != "T0"]
    t0 = [m["id"] for m in manifest_items if m["stage"] == "T0"]

    # ---------------------------------------------------- 1. recipes schema
    rep.section("1. calamity_recipes.json - coverage, counts, tier pools, ArenaPrism")
    issues: list[str] = []
    missing = sorted(set(non_t0) - set(items))
    extra = sorted(set(items) - set(non_t0))
    if missing:
        issues.append("missing ids: " + ", ".join(missing))
    if extra:
        issues.append("unexpected/T0 ids: " + ", ".join(extra))
    if len(items) != 42 or len(non_t0) != 42:
        issues.append(f"expected 42 entries, got {len(items)} (non-T0 manifest: {len(non_t0)})")

    prism_count = 0
    used_calamity: set[str] = set()
    for iid in sorted(items):
        mats = items[iid]
        stage = manifest_by_id.get(iid, {}).get("stage", "?")
        if not isinstance(mats, list):
            issues.append(f"{iid}: materials must be a list")
            continue
        if not 3 <= len(mats) <= 4:
            issues.append(f"{iid}: {len(mats)} materials (need 3-4)")
        seen: set[str] = set()
        arena_positions: list[int] = []
        for pos, m in enumerate(mats):
            if not isinstance(m, dict):
                issues.append(f"{iid}: material #{pos} is not an object")
                continue
            tok = None
            count = m.get("count")
            if isinstance(count, bool) or not isinstance(count, int) or not 1 <= count <= 20:
                issues.append(f"{iid}: bad count {count!r}")
            if "group" in m:
                issues.append(f"{iid}: group materials are not allowed in Calamity recipes")
                continue
            if "mod" in m:
                if m.get("mod") != "CalamityMod":
                    issues.append(f"{iid}: bad mod {m.get('mod')!r}")
                if not isinstance(m.get("item"), str) or not m["item"]:
                    issues.append(f"{iid}: mod material missing item name")
                    continue
                tok = m["item"]
                used_calamity.add(tok)
                if tok == "ArenaPrism":
                    issues.append(f"{iid}: ArenaPrism must not carry a mod")
            elif "item" in m:
                if m["item"] != "ArenaPrism":
                    issues.append(f"{iid}: only ArenaPrism may omit mod (got {m['item']!r})")
                tok = "ArenaPrism"
                arena_positions.append(pos)
            else:
                issues.append(f"{iid}: material lacks item/mod: {m}")
                continue
            if tok in seen:
                issues.append(f"{iid}: duplicate material {tok}")
            seen.add(tok)

        tier = {"T1": "T1", "Boots": "T1", "T2": "T2", "T3": "T3",
                "T4": "T4", "T4-Prismatic": "T4", "T4-ArenaLegendary": "T4"}.get(stage)
        if tier is None:
            issues.append(f"{iid}: unexpected stage {stage}")
            continue
        cal_names = {n for n in seen if n != "ArenaPrism"}
        not_in_pool = sorted(cal_names - TIER_POOLS[tier])
        if not_in_pool:
            issues.append(f"{iid}: materials outside {tier} pool: {', '.join(not_in_pool)}")
        if tier != "T4" and (cal_names & POST_ML_MATERIALS):
            issues.append(f"{iid}: post-Moon-Lord material used in {stage}: {', '.join(sorted(cal_names & POST_ML_MATERIALS))}")

        if stage == "T4-Prismatic":
            prism_count += 1
            arena = [m for m in mats if isinstance(m, dict) and m.get("item") == "ArenaPrism"]
            if not (len(arena) == 1 and arena[0].get("count") == 1 and "mod" not in arena[0] and arena_positions == [len(mats) - 1]):
                issues.append(f"{iid}: prismatic recipe must end with {{item: ArenaPrism, count: 1}} and only once")
            if len(cal_names) != 3:
                issues.append(f"{iid}: prismatic recipe must be 3 Calamity materials + ArenaPrism")
        elif stage in ("T4", "T4-ArenaLegendary"):
            if arena_positions:
                issues.append(f"{iid}: non-prismatic T4 recipe must not contain ArenaPrism")
        elif arena_positions:
            issues.append(f"{iid}: ArenaPrism outside T4-Prismatic")

    if prism_count != 10:
        issues.append(f"expected 10 T4-Prismatic entries, got {prism_count}")
    if issues:
        rep.fail("recipes schema/coverage/pools", "; ".join(issues[:8]) + ("; ..." if len(issues) > 8 else ""))
    else:
        rep.ok("recipes schema/coverage", "42/42 non-T0 covered; T0 absent; 3-4 materials each; counts 1-20")
        rep.ok("ArenaPrism rules", "10/10 T4-Prismatic end with ArenaPrism x1 (no mod); Heartsteel + 2 Arena legendaries have none")
        rep.ok("tier pools", "T1/Boots 4; T2 4; T3 4; T4 6; no post-Moon-Lord material in T1-T3")
    rep.info("distinct Calamity materials used", f"{len(used_calamity)}: {', '.join(sorted(used_calamity))}")

    # -------------------------------------------- 2. Calamity 2.2.4 snapshot
    rep.section("2. Calamity 2.2.4 material type snapshot")
    snap = set(cache.get("materialTypes", []))
    removed = set(cache.get("removedSince211", []))
    missing_snap = sorted(used_calamity - snap)
    hit_removed = sorted(used_calamity & removed)
    if len(snap) != 62:
        rep.fail("2.2.4 snapshot size", f"expected 62 material types, got {len(snap)}")
    elif missing_snap or hit_removed:
        rep.fail("all chosen materials exist in 2.2.4", f"missing={missing_snap}; removed={hit_removed}")
    else:
        rep.ok("all chosen materials exist in Calamity 2.2.4", f"{len(used_calamity)}/{len(used_calamity)} in {cache.get('calamityVersion')} snapshot (namespace {cache.get('source', {}).get('typeNamespace')})")
        rep.ok("removed 2.1.1 materials are not used", ", ".join(sorted(removed)))

    tmod_path = Path(args.tmod) if args.tmod else Path(cache.get("source", {}).get("path", ""))
    want_hash = cache.get("source", {}).get("sha256", "")
    if tmod_path.is_file():
        h = hashlib.sha256(tmod_path.read_bytes()).hexdigest()
        if h == want_hash:
            rep.ok("local tmod hash matches cache", f"{tmod_path.name} sha256={h[:16]}...")
        else:
            rep.warn("local tmod differs from 2.2.4 snapshot", f"sha256={h[:16]}... cached={want_hash[:16]}...; re-extract cache list before trusting names")
    else:
        rep.info("local tmod not found at cached path", str(tmod_path))

    # ------------------------------------------------ 3. compile isolation
    rep.section("3. C# compile-time isolation")
    cs_files = sorted(p for p in ROOT.glob("**/*.cs") if not any(part in ("bin", "obj", ".git") for part in p.parts))
    bad_using: list[str] = []
    bad_ident: list[str] = []
    bad_attr: list[str] = []
    for path in cs_files:
        raw = path.read_text(encoding="utf-8-sig", errors="replace")
        if "ExtendsFromMod" in raw:
            for ln, line in enumerate(raw.splitlines(), 1):
                if "ExtendsFromMod" in line:
                    bad_attr.append(f"{path.relative_to(ROOT)}:{ln}")
        stripped = strip_cs(raw)
        for ln, line in enumerate(stripped.splitlines(), 1):
            if re.search(r"\busing\s+(static\s+)?CalamityMod\b", line):
                bad_using.append(f"{path.relative_to(ROOT)}:{ln}")
        for m in re.finditer(r"\bCalamityMod\b", stripped):
            ln = stripped.count("\n", 0, m.start()) + 1
            bad_ident.append(f"{path.relative_to(ROOT)}:{ln}")
    # build.txt
    build_txt = BUILD_TXT.read_text(encoding="utf-8-sig") if BUILD_TXT.is_file() else ""
    bad_build = []
    side = None
    for ln, line in enumerate(build_txt.splitlines(), 1):
        s = line.strip()
        if s.startswith("modReferences") and "CalamityMod" in s:
            bad_build.append(f"build.txt:{ln} modReferences includes CalamityMod")
        m = re.match(r"side\s*=\s*(\w+)", s, re.I)
        if m:
            side = m.group(1)
    csproj_txt = CSPROJ.read_text(encoding="utf-8-sig") if CSPROJ.is_file() else ""
    if "CalamityMod" in csproj_txt:
        bad_build.append("LeagueOfLegendThings.csproj mentions CalamityMod")
    if side is not None and side.lower() != "both":
        bad_build.append(f"build.txt side={side} (ServerSide config sync requires ModSide.Both; see CALAMITY_PROFILE.md §C#)")
    if bad_using or bad_ident or bad_attr or bad_build:
        detail = "; ".join((bad_using + bad_ident + bad_attr + bad_build)[:8])
        rep.fail("compile-time Calamity isolation", detail)
    else:
        rep.ok("no compile-time Calamity references", f"{len(cs_files)} C# files: 0 using/type identifiers; no ExtendsFromMod; csproj/build.txt clean")
        rep.ok("mod side is Both (default)", f"side={side or 'unset (defaults to Both)'}")

    # ----------------------------------------------- 4. soft integration
    rep.section("4. Soft integration hooks")
    for path in (RECIPES_CS, PROFILE_CS, SYSTEM_CS, CONFIG_CS, GEN):
        if not path.is_file():
            rep.fail("missing integration file", str(path.relative_to(ROOT)))
    recipes_cs = RECIPES_CS.read_text(encoding="utf-8-sig") if RECIPES_CS.is_file() else ""
    profile_cs = PROFILE_CS.read_text(encoding="utf-8-sig") if PROFILE_CS.is_file() else ""
    system_cs = SYSTEM_CS.read_text(encoding="utf-8-sig") if SYSTEM_CS.is_file() else ""
    config_cs = CONFIG_CS.read_text(encoding="utf-8-sig") if CONFIG_CS.is_file() else ""
    soft_issues: list[str] = []
    nr = norm(recipes_cs)
    npr = norm(profile_cs)
    nsi = norm(system_cs)
    ncfg = norm(config_cs)
    if not re.search(r'ModLoader\.HasMod\("CalamityMod"\)', npr):
        soft_issues.append("EquipmentProfile: ModLoader.HasMod(\"CalamityMod\") not found")
    if not re.search(r'ModContent\.TryFind<ModItem>\("CalamityMod",\s*m\.ModItem,\s*out ModItem modItem\)', nr):
        soft_issues.append("EquipmentRecipes: ModContent.TryFind<ModItem>(\"CalamityMod\", ...) not found")
    if not re.search(r'public override void PostAddRecipes\(\)\s*\{\s*EquipmentRecipes\.RegisterAll\(\);', nsi):
        soft_issues.append("EquipmentSystem.PostAddRecipes does not call EquipmentRecipes.RegisterAll")
    if not re.search(r'public override void AddRecipeGroups\(\)\s*\{\s*EquipmentRecipes\.AddRecipeGroups\(\);', nsi):
        soft_issues.append("EquipmentSystem.AddRecipeGroups does not call EquipmentRecipes.AddRecipeGroups")
    if not re.search(r'public override void PostSetupContent\(\)\s*\{[^}]*EquipmentCatalog\.BindItemTypes\(\)', nsi):
        soft_issues.append("EquipmentSystem.PostSetupContent does not bind item types before PostAddRecipes")
    if "ConfigScope.ServerSide" not in ncfg:
        soft_issues.append("EquipmentConfig is not ServerSide")
    if not re.search(r"enum EquipmentProfileMode\s*\{\s*Auto\s*=\s*0,\s*Vanilla\s*=\s*1,\s*Calamity\s*=\s*2,?\s*\}", ncfg):
        soft_issues.append("EquipmentProfileMode enum mismatch (Auto=0/Vanilla=1/Calamity=2)")
    if not re.search(r"DefaultValue\(EquipmentProfileMode\.Auto\)", ncfg):
        soft_issues.append("ProfileMode default Auto attribute missing")
    if not re.search(r"EquipmentProfileSystem\.CalamityInstalled", nr):
        soft_issues.append("EquipmentRecipes does not read EquipmentProfileSystem.CalamityInstalled")
    if not re.search(r"class EquipmentProfileSystem", npr):
        soft_issues.append("EquipmentProfileSystem missing")
    if soft_issues:
        rep.fail("soft integration hooks", "; ".join(soft_issues))
    else:
        rep.ok("soft integration hooks", "HasMod (profile) + TryFind (recipes) + PostSetupContent bind + PostAddRecipes register + AddRecipeGroups + ServerSide config Auto default")

    # --------------------------------------- 5. fallback logic (static)
    rep.section("5. Fallback logic paths (static)")

    # Match against comment-stripped, whitespace-normalized C# (string literals kept: condition keys and
    # warning payloads are part of the contract). The refactored RegisterAll builds/resolves the Calamity
    # recipe (calRecipeObj) inside a per-item try/catch BEFORE registering the base recipe.
    def clean_code(src: str) -> str:
        src = re.sub(r"/\*.*?\*/", " ", src, flags=re.S)
        src = re.sub(r"//[^\n]*", " ", src)
        return norm(src)

    nr_clean = clean_code(recipes_cs)
    npr_clean = clean_code(profile_cs)
    fb: list[str] = []
    verified: list[str] = []

    def expect(cond: bool, name: str) -> None:
        (verified if cond else fb).append(name)

    # 1) Per-item try/catch: any exception in resolve/build/register only skips that item, logs + skipped++, loop continues.
    expect(
        bool(re.search(
            r"\} catch \(Exception e\) \{ skipped\+\+; mod\?\.Logger\.Error\(\$\"\[Equipment\] \{def\.Id\}: [^\"]*\{e\}\"\); \} \} mod\?\.Logger\.Info\(",
            nr_clean,
        )),
        "per-item try/catch wraps Calamity resolution + base/calamity registration; catch logs + skipped++ + continues loop",
    )
    # 2) Calamity recipe resolved AND constructed before base: TryFind failure -> calRecipe null -> warning includes
    #    {missing}; calRecipeObj stays null; Calamity AddMaterials failure warns and nulls calRecipeObj; then base is built.
    expect(
        bool(re.search(
            r"foreach \(EquipmentDef def in EquipmentCatalog\.All\) \{ if \(def == null \|\| def\.ItemType <= 0 \|\| def\.Recipe == null \|\| def\.Recipe\.Materials == null\) \{ skipped\+\+; continue; \} try \{ Recipe calRecipeObj = null; if \(calamityInstalled && def\.CalamityRecipe != null && def\.CalamityRecipe\.Materials != null\) \{ EquipmentRecipe calRecipe = ResolveModRecipe\(def\.CalamityRecipe, out string missing\); if \(calRecipe == null\) \{ mod\?\.Logger\.Warn\(\$\"\[Equipment\] \{def\.Id\}: [^\"]*\{missing\}[^\"]*\"\); \} else \{ calRecipeObj = Recipe\.Create\(def\.ItemType\); if \(!AddMaterials\(calRecipeObj, calRecipe\.Materials\)\) \{ mod\?\.Logger\.Warn\(\$\"\[Equipment\] \{def\.Id\}: [^\"]*\"\); calRecipeObj = null; \} \} \} Recipe baseRecipe = Recipe\.Create\(def\.ItemType\);",
            nr_clean,
        )),
        "Calamity recipe resolved+constructed BEFORE base; TryFind failure -> null -> warn with {missing}, calRecipeObj null; Calamity AddMaterials failure -> warn + calRecipeObj=null",
    )
    # 3) Base recipe always built/registered except when its own materials fail; base AddTile happens before Register.
    expect(
        bool(re.search(
            r"Recipe baseRecipe = Recipe\.Create\(def\.ItemType\); if \(!AddMaterials\(baseRecipe, def\.Recipe\.Materials\)\) \{ mod\?\.Logger\.Error\(\$\"[^\"]*\"\); skipped\+\+; continue; \} baseRecipe\.AddTile\(StationTile\(def\.Recipe\.Station\)\);",
            nr_clean,
        )),
        "base recipe always built/registered except base-material failure (log + skipped++ + continue)",
    )
    # 4) VanillaProfile condition only when calRecipeObj != null (Calamity recipe successfully constructed);
    #    base.Register() unconditional, so missing/failed Calamity recipe leaves base available in both profiles.
    expect(
        bool(re.search(
            r"if \(calRecipeObj != null\) \{ baseRecipe\.AddCondition\(new Condition\(\"Mods\.LeagueOfLegendThings\.Conditions\.VanillaProfile\", \(\) => !EquipmentProfileSystem\.IsCalamityActive\)\); \} baseRecipe\.Register\(\); baseCount\+\+;",
            nr_clean,
        )),
        "base VanillaProfile condition gated by calRecipeObj != null; base.Register() unconditional -> missing-material fallback keeps base in both profiles",
    )
    # 5) Calamity recipe registered only when constructed, with CalamityProfile condition + matching station.
    expect(
        bool(re.search(
            r"if \(calRecipeObj != null\) \{ calRecipeObj\.AddTile\(StationTile\(def\.CalamityRecipe\.Station\)\); calRecipeObj\.AddCondition\(new Condition\(\"Mods\.LeagueOfLegendThings\.Conditions\.CalamityProfile\", \(\) => EquipmentProfileSystem\.IsCalamityActive\)\); calRecipeObj\.Register\(\); calamityCount\+\+; \}",
            nr_clean,
        )),
        "calamity recipe registers only when calRecipeObj != null, with CalamityProfile condition and matching station; conditions mutually exclusive",
    )
    # 6) ResolveModRecipe: TryFind failure reports missing name and returns null; success binds modItem.Type.
    expect(
        bool(re.search(
            r"private static EquipmentRecipe ResolveModRecipe\(EquipmentRecipe source, out string missing\) \{ missing = null; var resolved = new EquipmentMaterial\[source\.Materials\.Length\]; for \(int i = 0; i < source\.Materials\.Length; i\+\+\) \{ EquipmentMaterial m = source\.Materials\[i\]; if \(m\.IsModItem && m\.Mod == \"CalamityMod\"\) \{ if \(!ModContent\.TryFind<ModItem>\(\"CalamityMod\", m\.ModItem, out ModItem modItem\) \|\| modItem == null\) \{ missing = m\.ModItem; return null; \} resolved\[i\] = EquipmentMaterial\.Vanilla\(modItem\.Type, m\.Count\); \} else \{ resolved\[i\] = m; \} \} return new EquipmentRecipe \{ Station = source\.Station, Materials = resolved \}; \}",
            nr_clean,
        )),
        "ResolveModRecipe: TryFind failure -> missing = material name, return null; success -> EquipmentMaterial.Vanilla(modItem.Type, count)",
    )
    # 7) Skip counter increments on invalid def, base-material failure, and exception catch.
    #    (Missing Calamity materials fall back to a registered base recipe, so that path is not counted as skipped.)
    expect(
        nr_clean.count("skipped++") >= 3
        and bool(re.search(r"if \(def == null \|\| def\.ItemType <= 0 \|\| def\.Recipe == null \|\| def\.Recipe\.Materials == null\) \{ skipped\+\+; continue; \}", nr_clean))
        and bool(re.search(r"if \(!AddMaterials\(baseRecipe, def\.Recipe\.Materials\)\) \{ mod\?\.Logger\.Error\(\$\"[^\"]*\"\); skipped\+\+; continue; \}", nr_clean))
        and bool(re.search(r"\} catch \(Exception e\) \{ skipped\+\+;", nr_clean)),
        "skipped++ on invalid def / base-material failure / exception catch",
    )
    # 8) ArenaPrism resolved as our own item, never via Calamity TryFind.
    expect(
        bool(re.search(
            r"if \(m\.IsModItem\) \{ if \(m\.Mod == \"LeagueOfLegendThings\"\) \{ if \(m\.ModItem == \"ArenaPrism\"\) \{ recipe\.AddIngredient\(ModContent\.ItemType<ArenaPrism>\(\), m\.Count\); return true; \}",
            nr_clean,
        )),
        "ArenaPrism resolved as own-mod item via ModContent.ItemType<ArenaPrism>(), never via Calamity TryFind",
    )
    # 9) Profile fallback branches remain intact.
    expect(
        bool(re.search(
            r"case EquipmentProfileMode\.Vanilla: return EquipmentProfile\.Vanilla; case EquipmentProfileMode\.Calamity: if \(CalamityInstalled\) return EquipmentProfile\.Calamity; WarnMissingCalamityOnce\(\); return EquipmentProfile\.Vanilla; default: return CalamityInstalled \? EquipmentProfile\.Calamity : EquipmentProfile\.Vanilla;",
            npr_clean,
        ))
        and bool(re.search(r"private static void WarnMissingCalamityOnce\(\)", npr_clean)),
        "profile Resolve: Auto -> installed ? Calamity : Vanilla; Vanilla -> Vanilla; Calamity forced -> installed ? Calamity : warn + Vanilla",
    )
    if fb:
        rep.fail("fallback logic paths", "failed sub-check(s): " + "; ".join(fb))
    else:
        rep.ok("fallback logic paths", f"{len(verified)} static sub-checks passed")
        for v in verified:
            rep.info("  verified", v)

    # ------------------------------------ 6. generated catalog consistency
    rep.section("6. Generated catalog (CalamityRecipe entries)")
    gen_issues: list[str] = []
    if not GEN.is_file():
        gen_issues.append("generated catalog missing")
        defs = {}
    else:
        defs = parse_generated(GEN.read_text(encoding="utf-8-sig"))
        if len(defs) != 47:
            gen_issues.append(f"expected 47 EquipmentDef blocks, parsed {len(defs)}")
        for mid in t0:
            d = defs.get(mid)
            if d is None:
                gen_issues.append(f"{mid}: block missing")
            elif d["cal_mats"] is not None or not d["cal_null"]:
                gen_issues.append(f"{mid}: T0 must have CalamityRecipe = null")
        for iid in non_t0:
            d = defs.get(iid)
            if d is None:
                gen_issues.append(f"{iid}: block missing")
                continue
            if d["cal_mats"] is None:
                gen_issues.append(f"{iid}: CalamityRecipe missing")
                continue
            want_station = STATION_BY_MANIFEST_STAGE.get(manifest_by_id[iid]["stage"])
            if d["cal_station"] != want_station:
                gen_issues.append(f"{iid}: CalamityRecipe station {d['cal_station']} != {want_station}")
            if d["base_station"] != d["cal_station"]:
                gen_issues.append(f"{iid}: Calamity station differs from base station")
            exp = items.get(iid, [])
            got = []
            for kind, mod, name, count in d["cal_mats"]:
                if kind == "FromMod" and mod == "CalamityMod":
                    got.append(("CalamityMod", name, count))
                elif kind == "FromMod" and mod == "LeagueOfLegendThings" and name == "ArenaPrism":
                    got.append(("ArenaPrism", name, count))
                else:
                    gen_issues.append(f"{iid}: unexpected generated material {kind} {mod or ''} {name} {count}")
            want = []
            for m in exp:
                if "mod" in m:
                    want.append(("CalamityMod", m["item"], m["count"]))
                elif m.get("item") == "ArenaPrism":
                    want.append(("ArenaPrism", "ArenaPrism", m["count"]))
            if got != want:
                gen_issues.append(f"{iid}: generated materials differ from JSON (got {got}; want {want})")
    if gen_issues:
        rep.fail("generated catalog CalamityRecipe", "; ".join(gen_issues[:8]))
    else:
        rep.ok("generated catalog CalamityRecipe", "42/42 non-T0 entries present, materials/counts/stations match JSON; T0 = null")
        rep.ok("ArenaPrism generated as own-mod material", 'EquipmentMaterial.FromMod("LeagueOfLegendThings", "ArenaPrism", 1)')
    try:
        newest_data = max(p.stat().st_mtime for p in list(DATA.glob("w*.json")) + [RECIPES])
        if GEN.is_file() and GEN.stat().st_mtime + 1 < newest_data:
            rep.warn("generated catalog older than data", "rerun python tools/equipment/generate_equipment.py")
    except OSError:
        pass

    # ------------------------------------------------ 7. localization keys
    rep.section("7. Localization keys for conditions")
    loc_issues: list[str] = []
    for path in (LOC_EN, LOC_ZH):
        if not path.is_file():
            loc_issues.append(f"missing {path.relative_to(ROOT)}")
            continue
        raw = path.read_text(encoding="utf-8-sig")
        block = re.search(r"Conditions:\s*\{(.*?)\}", raw, re.S)
        body = block.group(1) if block else ""
        for key in ("VanillaProfile", "CalamityProfile"):
            if not re.search(rf"^\s*{key}\s*:", body, re.M):
                loc_issues.append(f"{path.relative_to(ROOT)}: Conditions.{key} missing")
    if loc_issues:
        rep.fail("condition localization", "; ".join(loc_issues))
    else:
        rep.ok("condition localization", "Conditions.VanillaProfile + Conditions.CalamityProfile in en-US and zh-Hans")

    # ------------------------------------------ 8. optional calamity_local
    rep.section("8. calamity_local.json (optional overrides)")
    if not CAL_LOCAL.is_file():
        rep.info("calamity_local.json absent", "no per-item Calamity numeric overrides (by design; see CALAMITY_PROFILE.md)")
    else:
        try:
            cl = load_json(CAL_LOCAL)
            cl_items = cl.get("items", cl) if isinstance(cl, dict) else None
            if not isinstance(cl_items, dict):
                raise ValueError("items must be an object")
            bad = []
            for iid, stats in cl_items.items():
                if iid not in manifest_by_id:
                    bad.append(f"unknown id {iid}")
                    continue
                if not isinstance(stats, dict):
                    bad.append(f"{iid}: stats must be an object")
                    continue
                for k, v in stats.items():
                    if k not in ALLOWED_LOCAL_KEYS:
                        bad.append(f"{iid}: unknown local field {k}")
                    elif isinstance(v, bool) or not isinstance(v, (int, float)) or v < 0:
                        bad.append(f"{iid}.{k}: must be a non-negative number")
            if bad:
                rep.fail("calamity_local.json schema", "; ".join(bad[:6]))
            else:
                rep.ok("calamity_local.json schema", f"{len(cl_items)} override item(s); fields valid")
        except Exception as exc:  # noqa: BLE001
            rep.fail("calamity_local.json unreadable", str(exc))

    # ---------------------------------------------------------- summary
    print("\n" + "=" * 64)
    print(f"RESULT: {'PASS' if not rep.fails else 'FAIL'}  ({rep.checks - len(rep.fails)}/{rep.checks} checks, {len(rep.warns)} warning(s))")
    if rep.warns:
        for w in rep.warns:
            print("  WARN: " + w)
    if rep.fails:
        for f in rep.fails:
            print("  FAIL: " + f)
    return 0 if not rep.fails else 1


if __name__ == "__main__":
    sys.exit(main())
