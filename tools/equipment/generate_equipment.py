#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""LeagueOfLegendThings · 装备数据生成器

读取 tools/equipment/data/w*.json + manifest.json，校验并生成：
  - Content/Systems/Equipment/EquipmentCatalog.Generated.cs
  - Content/Items/Equipment/<Stage>/<Id>.cs
  - Localization/{zh-Hans,en-US}_Mods.LeagueOfLegendThings.hjson 的 Items/Configs 片段与 Equipment 段
  - tools/equipment/balance_sheet.csv
  - tools/equipment/manifest.json 的 lr 字段

用法：
  python tools/equipment/generate_equipment.py            # 校验并写入生成物
  python tools/equipment/generate_equipment.py --check    # 只校验，不写文件
  python tools/equipment/generate_equipment.py --strict   # 缺失波次/未覆盖装备视为错误
"""
from __future__ import annotations

import argparse
import csv
import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
TOOLS = ROOT / "tools" / "equipment"
DATA = TOOLS / "data"
MANIFEST_PATH = TOOLS / "manifest.json"
LOC_DIR = ROOT / "Localization"
CATALOG_PATH = ROOT / "Content" / "Systems" / "Equipment" / "EquipmentCatalog.Generated.cs"
ITEMS_DIR = ROOT / "Content" / "Items" / "Equipment"
BALANCE_PATH = TOOLS / "balance_sheet.csv"

SELF_MOD = "LeagueOfLegendThings"
PRISM_MATERIAL = "ArenaPrism"

WAVES = ["w0", "w1", "w2", "w3"]
EXPECTED_IDS = {
    "w0": {
        "DoranBlade", "DoranBow", "DoranHelm", "DoranRing", "DoranShield",
        "SorcerersShoes", "PlatedSteelcaps", "Thornmail", "SpiritVisage", "PhantomDancer",
    },
    "w1": {
        "MawOfMalmortius", "RylaisCrystalScepter", "Morellonomicon",
        "BerserkersGreaves", "IonianBootsOfLucidity", "MercurysTreads", "BootsOfSwiftness",
        "BlackCleaver", "BladeOfTheRuinedKing", "LiandrysTorment", "NashorsTooth",
        "IcebornGauntlet", "SteraksGage", "RanduinsOmen", "MortalReminder",
    },
    "w2": {
        "InfinityEdge", "RabadonsDeathcap", "ZhonyasHourglass", "GuardianAngel", "VoidStaff",
        "TrinityForce", "Shadowflame", "FrozenHeart", "ForceOfNature", "Heartsteel",
    },
    "w3": {
        "GargoyleStoneplate", "Goredrinker", "DivineSunderer", "DemonicEmbrace", "NightHarvester",
        "Everfrost", "CrownOfTheShatteredQueen", "Galeforce", "WarmogsArmor", "BlackHoleGauntlet",
        "AnathemaChains", "AtmasReckoning",
    },
}

# 纯属性装：passive 必须为 null；其余装备 passive 必须等于 id。
PURE_STAT_IDS = {
    "DoranBlade", "DoranBow", "SpiritVisage", "SorcerersShoes",
    "BerserkersGreaves", "IonianBootsOfLucidity", "MercurysTreads", "BootsOfSwiftness",
    "VoidStaff", "InfinityEdge",
}
OPTIONAL_PASSIVE_IDS = {"WarmogsArmor"}  # 可为 null 或自身 id

STATIONS = {"IronAnvil", "MythrilAnvil", "AncientManipulator"}
KINDS = {"Starter", "Legendary", "Boots", "Prismatic", "ArenaLegendary"}
STAGES = {"T0", "T1", "T2", "T3", "T4"}

# 字段 -> (类型, 上限, 中文名)
LOCAL_FIELDS = {
    # 2026-12-25 改版：装备直接提供 AD/AP 点数（不再用 % 武器伤害），见 EquipmentStatSystem 的 40/60 与归一化曲线。
    "ad": ("float", 100.0),
    "ap": ("float", 150.0),
    "attackSpeedPct": ("float", 45.0),
    "critChancePct": ("float", 75.0),
    "critDamageBonus": ("float", 0.40),
    "maxLife": ("int", 250),
    "defense": ("int", 70),
    "mana": ("int", 150),
    "manaRegen": ("float", 3.0),
    "moveSpeedPct": ("float", 20.0),
    "vampPct": ("float", 12.0),
    "healShieldPct": ("float", 25.0),
    "armorPenPct": ("float", 30.0),
    "magicPenPct": ("float", 30.0),
    "tenacityPct": ("float", 25.0),
    "haste": ("float", 66.0),
}

GROUPS = {"IronLeadBar", "MythrilOrichalcumBar", "AnyWood"}

# 原版 ItemID 字段名（允许出现在配方里的材料）
VANILLA_ITEMS = {
    "IronBar", "LeadBar", "GoldBar", "PlatinumBar", "DemoniteBar", "CrimtaneBar",
    "MeteoriteBar", "HellstoneBar", "HallowedBar", "MythrilBar", "OrichalcumBar",
    "AdamantiteBar", "TitaniumBar", "ChlorophyteBar", "TurtleShell", "BeetleHusk",
    "SpectreBar", "ShroomiteBar", "LunarBar", "Ectoplasm", "SoulofLight", "SoulofNight",
    "SoulofMight", "SoulofSight", "SoulofFright", "FrostCore", "Feather", "FallenStar",
    "Ruby", "Sapphire", "Topaz", "Amethyst", "Diamond", "Emerald", "Wood", "StoneBlock",
    "Gel", "Bone", "CrystalShard", "PixieDust", "UnicornHorn",
    "FragmentSolar", "FragmentVortex", "FragmentNebula", "FragmentStardust",
}

# 每阶段允许的材料 token（含 PRISM_MATERIAL / 组）
_STAGE_MATERIALS = {
    "T0": {"IronBar", "LeadBar", "Wood", "StoneBlock", "FallenStar", "Ruby", "IronLeadBar", "AnyWood"},
    "Boots": {"HallowedBar", "SoulofLight", "SoulofNight", "SoulofMight", "FrostCore", "Feather", "FallenStar", "PixieDust", "IronLeadBar"},
    "T1": {"HallowedBar", "SoulofLight", "SoulofNight", "SoulofMight", "FrostCore", "Feather", "PixieDust", "UnicornHorn", "CrystalShard", "IronLeadBar", "MythrilOrichalcumBar", "MythrilBar", "OrichalcumBar"},
    "T2": {"ChlorophyteBar", "BeetleHusk", "TurtleShell", "SoulofLight", "SoulofNight", "SoulofMight", "SoulofSight", "SoulofFright", "FrostCore", "Feather", "Ectoplasm", "MythrilOrichalcumBar", "HallowedBar"},
    "T3": {"SpectreBar", "ShroomiteBar", "FragmentSolar", "FragmentVortex", "FragmentNebula", "FragmentStardust", "SoulofMight", "SoulofSight", "SoulofFright", "SoulofLight", "SoulofNight", "Ectoplasm", "FrostCore", "HallowedBar", "ChlorophyteBar", "BeetleHusk", "Feather", "MythrilOrichalcumBar"},
    "T4": {"LunarBar", "FragmentSolar", "FragmentVortex", "FragmentNebula", "FragmentStardust", "PRISM"},
}

STAGE_ORDER = {"T0": 0, "T1": 1, "T2": 2, "T3": 3, "T4": 4}

# 本地化通用文本
COMMON = {
    "zh-Hans": {
        "TypeStarter": "入门成品",
        "TypeLegendary": "传说装备",
        "TypeBoots": "靴子",
        "TypePrismatic": "棱彩装备",
        "TypeArenaLegendary": "斗魂传说",
        "UniqueNormal": "唯一：同名装备只生效 1 件",
        "UniqueBoots": "唯一：只能生效 1 双靴子",
        "UniquePrismatic": "唯一：只能生效 1 件棱彩装备",
        "UniqueArenaLegendary": "唯一：同名装备只生效 1 件",
        "StageT0": "T0 · 困难模式前",
        "StageT1": "T1 · 困难模式初期",
        "StageT2": "T2 · 困难模式中后期",
        "StageT3": "T3 · 月亮领主前",
        "StageT4": "T4 · 月亮领主后",
        "StatAd": "+{0} 攻击力",
        "StatAp": "+{0} 法术强度",
        "StatAttackSpeed": "+{0}% 攻击速度",
        "StatAttackSpeedMagic": "+{0}% 攻击速度（法术）",
        "StatCritChance": "+{0}% 暴击率",
        "StatCritDamage": "+{0}% 暴击伤害",
        "StatMaxLife": "+{0} 最大生命",
        "StatDefense": "+{0} 防御",
        "StatMana": "+{0} 最大法力",
        "StatManaRegen": "+{0} 法力回复/秒",
        "StatMoveSpeed": "+{0}% 移动速度",
        "StatVamp": "+{0}% 生命偷取",
        "StatHealShield": "+{0}% 治疗与护盾强度",
        "StatArmorPen": "+{0}% 护甲穿透",
        "StatMagicPen": "+{0}% 法术穿透",
        "StatTenacity": "+{0}% 韧性（减益时长缩短）",
        "StatHaste": "+{0} 技能急速",
        "ProfileCalamity": "灾厄联动配置",
        "ProfileVanilla": "标准配置",
        "ActiveKeyHint": "主动：按 {0} 键触发",
        "FallenBack": "（未检测到灾厄模组，已回退标准配置）",
        "NotInstalled": "未检测到灾厄模组",
        "ArenaPrismName": "斗魂棱彩",
        "ArenaPrismTooltip": "斗魂竞技场的终盘结晶。由月亮领主掉落，也可与夜明锭、四柱碎片一起在远古操纵机合成棱彩装备。",
        "RecipeGroupIronLead": "铁锭 / 铅锭",
        "RecipeGroupMythril": "秘银锭 / 山铜锭",
        "RecipeGroupAnyWood": "任意木材",
        "ConditionVanillaProfile": "标准配置（未启用灾厄联动）",
        "ConditionCalamityProfile": "灾厄联动配置（已启用灾厄模组）",
        "KeybindActive": "装备主动",
        "IgnoredWarning": "唯一性冲突：{0} 未生效（同名装备 / 靴子 / 棱彩各只能生效 1 件）",
    },
    "en-US": {
        "TypeStarter": "Starter Item",
        "TypeLegendary": "Legendary Equipment",
        "TypeBoots": "Boots",
        "TypePrismatic": "Prismatic Equipment",
        "TypeArenaLegendary": "Arena Legendary",
        "UniqueNormal": "Unique: only one copy of this equipment takes effect",
        "UniqueBoots": "Unique: only one pair of boots can take effect",
        "UniquePrismatic": "Unique: only one Prismatic item can take effect",
        "UniqueArenaLegendary": "Unique: only one copy of this equipment takes effect",
        "StageT0": "T0 · Pre-Hardmode",
        "StageT1": "T1 · Early Hardmode",
        "StageT2": "T2 · Mid/Late Hardmode",
        "StageT3": "T3 · Pre-Moon Lord",
        "StageT4": "T4 · Post-Moon Lord",
        "StatAd": "+{0} Attack Damage",
        "StatAp": "+{0} Ability Power",
        "StatAttackSpeed": "+{0}% Attack Speed",
        "StatAttackSpeedMagic": "+{0}% Attack Speed (magic)",
        "StatCritChance": "+{0}% Critical Strike Chance",
        "StatCritDamage": "+{0}% Critical Strike Damage",
        "StatMaxLife": "+{0} Max Life",
        "StatDefense": "+{0} Defense",
        "StatMana": "+{0} Max Mana",
        "StatManaRegen": "+{0} Mana Regen/sec",
        "StatMoveSpeed": "+{0}% Movement Speed",
        "StatVamp": "+{0}% Life Steal",
        "StatHealShield": "+{0}% Heal & Shield Power",
        "StatArmorPen": "+{0}% Armor Penetration",
        "StatMagicPen": "+{0}% Magic Penetration",
        "StatTenacity": "+{0}% Tenacity (shorter debuffs)",
        "StatHaste": "+{0} Ability Haste",
        "ProfileCalamity": "Calamity Profile",
        "ProfileVanilla": "Standard Profile",
        "ActiveKeyHint": "Active: press {0}",
        "FallenBack": "(Calamity Mod not found, fell back to the Standard profile)",
        "NotInstalled": "Calamity Mod not installed",
        "ArenaPrismName": "Arena Prism",
        "ArenaPrismTooltip": "The endgame crystal of the Arena. Dropped by the Moon Lord; combined with Luminite Bars and Lunar Fragments at the Ancient Manipulator to craft Prismatic equipment.",
        "RecipeGroupIronLead": "Iron / Lead Bars",
        "RecipeGroupMythril": "Mythril / Orichalcum Bars",
        "RecipeGroupAnyWood": "Any Wood",
        "ConditionVanillaProfile": "Standard Profile (Calamity profile disabled)",
        "ConditionCalamityProfile": "Calamity Profile (Calamity Mod enabled)",
        "KeybindActive": "Equipment Active",
        "IgnoredWarning": "Uniqueness conflict: {0} has no effect (only one copy of an item, one pair of boots and one Prismatic item can take effect).",
    },
}

CONFIG_LOC = {
    "zh-Hans": {
        "DisplayName": "装备系统",
        "ProfileMode": {
            "Label": "灾厄联动配置",
            "Tooltip": "Auto：检测到灾厄模组时自动使用灾厄配方与数值；Vanilla：始终使用基础方案；Calamity：强制灾厄方案（未安装时回退基础并给出警告）。",
            "Auto": "自动（Auto）",
            "Vanilla": "基础方案（Vanilla）",
            "Calamity": "灾厄联动（Calamity）",
        },
    },
    "en-US": {
        "DisplayName": "Equipment System",
        "ProfileMode": {
            "Label": "Calamity Profile Mode",
            "Tooltip": "Auto: use the Calamity recipes/stats when Calamity Mod is enabled; Vanilla: always use the base profile; Calamity: force the Calamity profile (falls back to the base profile with a warning when Calamity is absent).",
            "Auto": "Auto",
            "Vanilla": "Vanilla",
            "Calamity": "Calamity",
        },
    },
}

errors: list[str] = []
warnings: list[str] = []


def err(msg: str) -> None:
    errors.append(msg)


def warn(msg: str) -> None:
    warnings.append(msg)


def load_json(path: Path):
    with path.open("r", encoding="utf-8") as f:
        return json.load(f)


def fmt_float(v: float) -> str:
    s = f"{float(v):.6f}".rstrip("0").rstrip(".")
    if s in ("", "-0"):
        s = "0"
    return s + "f"


def fmt_num(v) -> str:
    s = f"{float(v):.4f}".rstrip("0").rstrip(".")
    return s if s not in ("", "-0") else "0"


def emit_stats(local: dict, indent: str) -> str:
    """Return `new EquipmentStats { ... }` (or `null` when effectively empty)."""
    parts: list[str] = []
    for key, (typ, _cap) in LOCAL_FIELDS.items():
        if key not in local:
            continue
        v = local[key]
        if typ == "int":
            if int(v) == 0:
                continue
            parts.append(f"{_pascal(key)} = {int(v)}")
        else:
            if float(v) == 0:
                continue
            parts.append(f"{_pascal(key)} = {fmt_float(v)}")
    target = local.get("attackSpeedTarget")
    if target and target != "Physical":
        parts.append(f"AttackSpeedTarget = AttackSpeedTarget.{target}")
    if not parts:
        return "null"
    return "new EquipmentStats { " + ", ".join(parts) + " }"


def _pascal(key: str) -> str:
    return key[0].upper() + key[1:]


def emit_materials(materials: list, indent: str) -> str:
    lines = ["new EquipmentMaterial[]", indent + "{"]
    for m in materials:
        count = int(m["count"])
        if "group" in m:
            lines.append(f'{indent}\tEquipmentMaterial.FromGroup("{m["group"]}", {count}),')
        elif "mod" in m:
            lines.append(f'{indent}\tEquipmentMaterial.FromMod("{m["mod"]}", "{m["item"]}", {count}),')
        else:
            item = m["item"]
            if item == PRISM_MATERIAL:
                lines.append(f'{indent}\tEquipmentMaterial.FromMod("{SELF_MOD}", "{PRISM_MATERIAL}", {count}),')
            else:
                lines.append(f"{indent}\tEquipmentMaterial.Vanilla(ItemID.{item}, {count}),")
    lines.append(indent + "},")
    return "\n".join(lines)


def emit_recipe(recipe: dict, indent: str) -> str:
    mats = emit_materials(recipe["materials"], indent + "\t")
    return (
        "new EquipmentRecipe\n" + indent + "{\n"
        + f"{indent}\tStation = EquipmentStation.{recipe['station']},\n"
        + f"{indent}\tMaterials = {mats}\n"
        + indent + "}"
    )


def derive_stage_kind(manifest_stage: str, data: dict, item_id: str):
    kind = data.get("kind")
    stage = data.get("stage")
    if kind not in KINDS:
        err(f"{item_id}: kind 非法: {kind!r}")
        return None, None
    if stage not in STAGES:
        err(f"{item_id}: stage 非法: {stage!r}")
        return None, None
    if manifest_stage == "Boots":
        if kind != "Boots" or stage != "T1":
            err(f"{item_id}: manifest 为 Boots，要求 kind=Boots 且 stage=T1（实际 {kind}/{stage}）")
    elif manifest_stage == "T4-Prismatic":
        if kind != "Prismatic" or stage != "T4":
            err(f"{item_id}: manifest 为 T4-Prismatic，要求 kind=Prismatic 且 stage=T4（实际 {kind}/{stage}）")
    elif manifest_stage == "T4-ArenaLegendary":
        if kind != "ArenaLegendary" or stage != "T4":
            err(f"{item_id}: manifest 为 T4-ArenaLegendary，要求 kind=ArenaLegendary 且 stage=T4（实际 {kind}/{stage}）")
    elif manifest_stage in ("T0", "T1", "T2", "T3"):
        if stage != manifest_stage:
            err(f"{item_id}: stage 应为 {manifest_stage}（实际 {stage}）")
        if manifest_stage == "T0":
            if kind not in ("Starter", "Legendary"):
                err(f"{item_id}: T0 装备 kind 应为 Starter（或 Legendary）")
        elif kind not in ("Legendary",):
            err(f"{item_id}: {manifest_stage} 装备 kind 应为 Legendary（实际 {kind}）")
    return stage, kind


def validate_local(local, item_id: str, where: str):
    if not isinstance(local, dict):
        err(f"{item_id}: {where} 必须是对象")
        return
    for key, v in local.items():
        if key == "attackSpeedTarget":
            if v not in ("Physical", "Magic", "All"):
                err(f"{item_id}: {where}.attackSpeedTarget 非法: {v!r}")
            continue
        if key not in LOCAL_FIELDS:
            err(f"{item_id}: {where} 含未知字段 {key!r}（允许: {', '.join(LOCAL_FIELDS)}）")
            continue
        typ, cap = LOCAL_FIELDS[key]
        if isinstance(v, bool) or not isinstance(v, (int, float)):
            err(f"{item_id}: {where}.{key} 必须是数字")
            continue
        if v < 0:
            err(f"{item_id}: {where}.{key} 不能为负: {v}")
        if v > cap + 1e-9:
            err(f"{item_id}: {where}.{key}={v} 超过装备层上限 {cap}")
        if typ == "int" and abs(v - round(v)) > 1e-9:
            err(f"{item_id}: {where}.{key} 必须是整数")


def validate_materials(materials, item_id: str, where: str, stage: str, kind: str, manifest_stage: str, calamity: bool = False):
    if not isinstance(materials, list) or not (2 <= len(materials) <= 4):
        err(f"{item_id}: {where} 需 2–4 种材料（实际 {len(materials) if isinstance(materials, list) else type(materials).__name__}）")
        return
    seen = set()
    has_prism = False
    for m in materials:
        if not isinstance(m, dict):
            err(f"{item_id}: {where} 材料项必须是对象")
            continue
        count = m.get("count")
        if isinstance(count, bool) or not isinstance(count, int) or not (1 <= count <= 20):
            err(f"{item_id}: {where} count 必须为 1–20 的整数: {m}")
            continue
        if "group" in m:
            if m["group"] not in GROUPS:
                err(f"{item_id}: {where} 未知配方组 {m['group']!r}")
            if "item" in m or "mod" in m:
                err(f"{item_id}: {where} 材料不能同时含 group/mod/item")
            token = m["group"]
        elif "mod" in m:
            if not isinstance(m.get("item"), str) or not m["item"]:
                err(f"{item_id}: {where} mod 材料缺少 item 名")
                continue
            if m["mod"] != "CalamityMod":
                err(f"{item_id}: {where} 只允许 mod=CalamityMod（实际 {m['mod']!r}）")
            token = f"{m['mod']}:{m['item']}"
        elif "item" in m:
            item = m["item"]
            if item == PRISM_MATERIAL:
                has_prism = True
                token = PRISM_MATERIAL
            elif item in VANILLA_ITEMS:
                token = item
            else:
                err(f"{item_id}: {where} 未知原版材料 ItemID.{item}（若是灾厄材料请用 mod/item 形式）")
                token = item
        else:
            err(f"{item_id}: {where} 材料缺少 item/group/mod: {m}")
            continue
        if token in seen:
            err(f"{item_id}: {where} 重复材料 {token}")
        seen.add(token)

        if calamity:
            if "mod" not in m and m.get("item") != PRISM_MATERIAL and "group" not in m:
                err(f"{item_id}: {where} 灾厄配方材料应为 CalamityMod 物品或 ArenaPrism: {m}")
            continue

        stage_key = {"T4-Prismatic": "T4", "T4-ArenaLegendary": "T4"}.get(manifest_stage, manifest_stage)
        allowed = _STAGE_MATERIALS.get(stage_key, set())
        token_allowed = token if not token.startswith("CalamityMod:") else token
        if "group" in m and m["group"] in allowed:
            pass
        elif "item" in m and m["item"] == PRISM_MATERIAL and "PRISM" in allowed:
            pass
        elif token_allowed not in allowed:
            err(f"{item_id}: {where} 材料 {token} 与阶段 {manifest_stage} 不匹配（允许: {', '.join(sorted(allowed))}）")

    if manifest_stage == "T4-Prismatic":
        if not has_prism:
            err(f"{item_id}: 棱彩装备配方必须包含 {PRISM_MATERIAL} ×1")
        else:
            prism_count = sum(int(m.get("count", 0)) for m in materials if m.get("item") == PRISM_MATERIAL and "mod" not in m)
            if prism_count != 1:
                err(f"{item_id}: {PRISM_MATERIAL} 数量必须为 1（实际 {prism_count}）")
    elif manifest_stage in ("T4-ArenaLegendary", "T4") or item_id == "Heartsteel":
        if has_prism:
            err(f"{item_id}: 非棱彩装备不得消耗 {PRISM_MATERIAL}")


def validate_item(item: dict, manifest_item: dict):
    item_id = item.get("id")
    if not isinstance(item_id, str) or item_id != manifest_item["id"]:
        err(f"数据项 id 与 manifest 不一致: {item.get('id')!r} vs {manifest_item['id']!r}")
        return
    manifest_stage = manifest_item["stage"]
    stage, kind = derive_stage_kind(manifest_stage, item, item_id)
    ep = item.get("ep")
    if not isinstance(ep, int) or isinstance(ep, bool) or ep <= 0:
        err(f"{item_id}: ep 必须是正整数")
    else:
        expected_ep = {"Starter": 35, "Boots": 60, "Legendary": 100, "Prismatic": 150, "ArenaLegendary": 100}.get(kind)
        if expected_ep is not None and ep != expected_ep:
            err(f"{item_id}: kind={kind} 的 EP 应为 {expected_ep}（实际 {ep}）")
    tags = item.get("tags")
    if not isinstance(tags, list) or not (1 <= len(tags) <= 5) or not all(isinstance(t, str) and t for t in tags):
        err(f"{item_id}: tags 需为 1–5 个非空字符串")
    lr = item.get("lr")
    if not isinstance(lr, dict) or not lr:
        err(f"{item_id}: 缺少 lr 审计对象")
    local = item.get("local", {})
    validate_local(local, item_id, "local")
    if not local:
        err(f"{item_id}: local 不能为空（纯被动装也应有至少一项本地属性或由效果承载）")

    passive = item.get("passive", "__missing__")
    if item_id in PURE_STAT_IDS:
        if passive is not None:
            err(f"{item_id}: 纯属性装 passive 必须为 null（实际 {passive!r}）")
    elif item_id in OPTIONAL_PASSIVE_IDS:
        if passive not in (None, item_id):
            err(f"{item_id}: passive 只能为 null 或 {item_id!r}")
    else:
        if passive != item_id:
            err(f"{item_id}: 需要效果实现的装备 passive 必须等于 id {item_id!r}（实际 {passive!r}）")

    tooltip = item.get("tooltip")
    if not isinstance(tooltip, dict) or set(tooltip.keys()) != {"zh", "en"}:
        err(f"{item_id}: tooltip 需为 {{'zh': [...], 'en': [...]}}")
    else:
        for lang in ("zh", "en"):
            lines = tooltip[lang]
            if not isinstance(lines, list) or not all(isinstance(s, str) for s in lines):
                err(f"{item_id}: tooltip.{lang} 必须是字符串数组")
        if passive is not None and (not tooltip["zh"] or not tooltip["en"]):
            err(f"{item_id}: 非纯属性装必须提供中英 tooltip 行")
        if passive is None and (tooltip["zh"] or tooltip["en"]):
            err(f"{item_id}: passive=null 的纯属性装 tooltip 应为空数组")
        for lang in ("zh", "en"):
            for line in tooltip.get(lang, []):
                if len(line) > 220:
                    warn(f"{item_id}: tooltip.{lang} 单行较长（{len(line)} 字符），考虑分行")
    flavor = item.get("flavor")
    if flavor is not None:
        if not isinstance(flavor, dict) or not all(isinstance(flavor.get(k, ""), str) for k in ("zh", "en")):
            err(f"{item_id}: flavor 需为 {{'zh': str, 'en': str}}")

    recipe = item.get("recipe")
    if not isinstance(recipe, dict):
        err(f"{item_id}: 缺少 recipe")
        return
    station = recipe.get("station")
    if station not in STATIONS:
        err(f"{item_id}: 未知工作站 {station!r}")
    else:
        want = {"T0": "IronAnvil", "Boots": "MythrilAnvil", "T1": "MythrilAnvil", "T2": "MythrilAnvil", "T3": "AncientManipulator", "T4": "AncientManipulator"}.get(manifest_stage)
        if want and station != want:
            err(f"{item_id}: 阶段 {manifest_stage} 的工作站应为 {want}（实际 {station}）")
    validate_materials(recipe.get("materials"), item_id, "recipe.materials", stage, kind, manifest_stage)


def validate_calamity(cat: dict, manifest_by_id: dict, defs: dict):
    """Validate calamity_recipes.json / calamity_local.json."""
    cr_path = DATA / "calamity_recipes.json"
    cl_path = DATA / "calamity_local.json"
    recipes = {}
    if cr_path.exists():
        raw = load_json(cr_path)
        recipes = raw.get("items", raw) if isinstance(raw, dict) else {}
        if not isinstance(recipes, dict):
            err("calamity_recipes.json: items 必须是对象")
            recipes = {}
    locals_ = {}
    if cl_path.exists():
        raw = load_json(cl_path)
        locals_ = raw.get("items", raw) if isinstance(raw, dict) else {}
        if not isinstance(locals_, dict):
            err("calamity_local.json: items 必须是对象")
            locals_ = {}
    for item_id, mats in recipes.items():
        if item_id not in manifest_by_id:
            err(f"calamity_recipes.json: 未知装备 id {item_id!r}")
            continue
        if item_id in ("DoranBlade", "DoranBow", "DoranHelm", "DoranRing", "DoranShield"):
            err(f"calamity_recipes.json: T0 多兰保持基础配方，不应出现在灾厄配方中: {item_id}")
            continue
        if not isinstance(mats, list):
            err(f"calamity_recipes.json: {item_id} 的材料必须是数组")
            continue
        manifest_stage = manifest_by_id[item_id]["stage"]
        validate_materials(mats, item_id, "calamity_recipes", "", "", manifest_stage, calamity=True)
    for item_id, local in locals_.items():
        if item_id not in manifest_by_id:
            err(f"calamity_local.json: 未知装备 id {item_id!r}")
            continue
        validate_local(local, item_id, "calamity.local")
    missing = [i for i in manifest_by_id if i not in recipes and i not in ("DoranBlade", "DoranBow", "DoranHelm", "DoranRing", "DoranShield")]
    if cr_path.exists() and missing:
        warn(f"calamity_recipes.json 尚缺 {len(missing)} 件装备的灾厄配方: {', '.join(missing)}")
    return recipes, locals_


def collect(strict: bool):
    manifest = load_json(MANIFEST_PATH)
    manifest_items = manifest["items"]
    manifest_by_id = {m["id"]: m for m in manifest_items}
    defs: dict[str, dict] = {}
    for wave in WAVES:
        path = DATA / f"{wave}.json"
        if not path.exists():
            msg = f"缺少数据文件 {path.name}（{len(EXPECTED_IDS[wave])} 件未提供）"
            if strict:
                err(msg)
            else:
                warn(msg)
            continue
        raw = load_json(path)
        items = raw.get("items")
        if not isinstance(items, list):
            err(f"{path.name}: 缺少 items 数组")
            continue
        got = [it.get("id") for it in items]
        for item in items:
            item_id = item.get("id")
            if item_id not in manifest_by_id:
                err(f"{path.name}: 未知 id {item_id!r}（不在 manifest.json）")
                continue
            if item_id in defs:
                err(f"{path.name}: id {item_id} 重复（已由其他波次定义）")
                continue
            validate_item(item, manifest_by_id[item_id])
            defs[item_id] = item
        missing = EXPECTED_IDS[wave] - set(got)
        extra = set(got) - EXPECTED_IDS[wave]
        if missing:
            msg = f"{path.name}: 缺少本波次装备: {', '.join(sorted(missing))}"
            if strict:
                err(msg)
            else:
                warn(msg)
        if extra:
            err(f"{path.name}: 不属于本波次的装备: {', '.join(sorted(extra))}")
    if strict:
        missing_all = [i for i in manifest_by_id if i not in defs]
        if missing_all:
            err(f"未覆盖 manifest 装备 {len(missing_all)} 件: {', '.join(missing_all)}")
    recipes, locals_ = validate_calamity(None, manifest_by_id, defs)
    return manifest, manifest_items, manifest_by_id, defs, recipes, locals_


def ordered_defs(manifest_items, defs):
    return [(m, defs[m["id"]]) for m in manifest_items if m["id"] in defs]


def generate_catalog(manifest_items, defs, recipes, locals_) -> str:
    out = []
    out.append("// <auto-generated>")
    out.append("// 本文件由 tools/equipment/generate_equipment.py 根据 tools/equipment/data/w*.json 生成。")
    out.append("// 不要手动编辑；改数据后重新运行生成器。")
    out.append("// </auto-generated>")
    out.append("using System.Collections.Generic;")
    out.append("using Terraria.ID;")
    out.append("using Terraria.ModLoader;")
    out.append("")
    out.append("namespace LeagueOfLegendThings.Content.Systems.Equipment")
    out.append("{")
    out.append("    internal static class EquipmentCatalogGenerated")
    out.append("    {")
    out.append("        public static EquipmentDef[] Build() => new EquipmentDef[]")
    out.append("        {")
    for m, d in ordered_defs(manifest_items, defs):
        item_id = d["id"]
        out.append("            new EquipmentDef")
        out.append("            {")
        out.append(f'                Id = "{item_id}",')
        out.append(f"                Stage = EquipmentStage.{d['stage']},")
        out.append(f"                Kind = EquipmentKind.{d['kind']},")
        out.append(f"                Ep = {d['ep']},")
        tags = ", ".join(f'"{t}"' for t in d["tags"])
        out.append(f"                Tags = new[] {{ {tags} }},")
        passive = d.get("passive")
        out.append(f'                Passive = {("null" if passive is None else chr(34) + passive + chr(34))},')
        has_flavor = isinstance(d.get("flavor"), dict) and bool(d["flavor"].get("zh") or d["flavor"].get("en"))
        out.append(f"                HasFlavor = {('true' if has_flavor else 'false')},")
        out.append(f"                Local = {emit_stats(d.get('local', {}), '                ')},")
        cal_local = locals_.get(item_id)
        if cal_local is None:
            out.append("                CalamityLocal = null,")
        else:
            out.append(f"                CalamityLocal = {emit_stats(cal_local, '                ')},")
        out.append("                Recipe = " + emit_recipe(d["recipe"], "                ") + ",")
        cal_mats = recipes.get(item_id)
        if cal_mats is None:
            out.append("                CalamityRecipe = null,")
        else:
            cal_recipe = {
                "station": d["recipe"]["station"],
                "materials": cal_mats,
            }
            out.append("                CalamityRecipe = " + emit_recipe(cal_recipe, "                ") + ",")
        out.append("            },")
    out.append("        };")
    out.append("")
    out.append("        public static void BindItemTypes()")
    out.append("        {")
    for m, d in ordered_defs(manifest_items, defs):
        item_id = d["id"]
        ns = f"global::LeagueOfLegendThings.Content.Items.Equipment.{d['stage']}.{item_id}"
        out.append(f'            EquipmentCatalog.BindItemType("{item_id}", ModContent.ItemType<{ns}>());')
    out.append("        }")
    out.append("    }")
    out.append("}")
    out.append("")
    return "\n".join(out)


def generate_item_class(item_id: str, stage: str) -> str:
    # tModLoader 默认本地化键使用类名；类名即 id。
    return "\n".join([
        "using LeagueOfLegendThings.Content.Systems.Equipment;",
        "",
        f"namespace LeagueOfLegendThings.Content.Items.Equipment.{stage}",
        "{",
        f"    public class {item_id} : EquipmentItem",
        "    {",
        f'        public override string EquipmentId => "{item_id}";',
        "    }",
        "}",
        "",
    ])


def _esc(text: str) -> str:
    return json.dumps(text, ensure_ascii=False)


def _newline_of(text: str) -> str:
    return "\r\n" if "\r\n" in text else "\n"


def replace_marker_block(text: str, begin_marker: str, end_marker: str, block: str | None) -> str:
    """Replace existing marker block, or return text unchanged when no block & no existing markers."""
    nl = _newline_of(text)
    b_idx = text.find(begin_marker)
    if b_idx != -1:
        line_start = text.rfind("\n", 0, b_idx) + 1
        e_idx = text.find(end_marker, b_idx)
        if e_idx == -1:
            raise ValueError(f"marker begin without end: {begin_marker}")
        e_line_end = text.find("\n", e_idx)
        if e_line_end == -1:
            e_line_end = len(text)
        else:
            e_line_end += 1
        if block is None:
            return text[:line_start] + text[e_line_end:]
        block = block.replace("\r\n", "\n").replace("\n", nl)
        return text[:line_start] + block + text[e_line_end:]
    if block is None:
        return text
    block = block.replace("\r\n", "\n").replace("\n", nl)
    raise ValueError(f"marker not found: {begin_marker}")


def generate_localization(culture: str, manifest_items, defs) -> str:
    nl = "\r\n"
    common = COMMON[culture]
    lang = "zh" if culture.startswith("zh") else "en"
    lines = []
    lines.append("\t// BEGIN equipment-generated (auto; do not edit by hand)")
    for m, d in ordered_defs(manifest_items, defs):
        item_id = d["id"]
        name = m[culture.split("-")[0]] if culture.split("-")[0] in m else m["zh"]
        lines.append(f"\t\t{item_id}: {{")
        lines.append(f"\t\t\tDisplayName: {_esc(name)}")
        lines.append("\t\t}")
        lines.append("")
    lines.append("\t\tArenaPrism: {")
    lines.append(f"\t\t\tDisplayName: {_esc(common['ArenaPrismName'])}")
    lines.append(f"\t\t\tTooltip: {_esc(common['ArenaPrismTooltip'])}")
    lines.append("\t\t}")
    lines.append("")
    lines.append("\t// END equipment-generated")
    items_block = "\n".join(lines) + "\n"

    # top-level Equipment block
    eq = []
    eq.append("// BEGIN equipment-generated (auto; do not edit by hand)")
    eq.append("Equipment: {")
    for m, d in ordered_defs(manifest_items, defs):
        item_id = d["id"]
        eq.append(f"\t{item_id}: {{")
        passive = d.get("passive")
        tooltip = d.get("tooltip", {})
        tips = tooltip.get(lang, [])
        if passive is not None and tips:
            eq.append(f"\t\tPassive: {_esc(chr(10).join(tips))}")
        flavor = d.get("flavor")
        if isinstance(flavor, dict) and flavor.get(lang):
            eq.append(f"\t\tFlavor: {_esc(flavor[lang])}")
        eq.append("\t}")
        eq.append("")
    eq.append("\tCommon: {")
    for k, v in common.items():
        eq.append(f"\t\t{k}: {_esc(v)}")
    eq.append("\t}")
    eq.append("}")
    eq.append("")
    eq.append("Conditions: {")
    eq.append(f"\tVanillaProfile: {_esc(common['ConditionVanillaProfile'])}")
    eq.append(f"\tCalamityProfile: {_esc(common['ConditionCalamityProfile'])}")
    eq.append("}")
    eq.append("")
    eq.append("Keybinds: {")
    eq.append("\tEquipmentActive: {")
    eq.append(f"\t\t$parentVal: {_esc(common['KeybindActive'])}")
    eq.append(f"\t\tDisplayName: {_esc(common['KeybindActive'])}")
    eq.append("\t}")
    eq.append("}")
    eq.append("// END equipment-generated")
    eq.append("")
    equipment_block = "\n".join(eq) + "\n"

    # Configs insertion
    cfg_lines = ["\t// BEGIN equipment-generated (auto; do not edit by hand)", "\tEquipmentConfig: {", f"\t\tDisplayName: {_esc(CONFIG_LOC[culture]['DisplayName'])}", "\t\tProfileMode: {"]
    for k, v in CONFIG_LOC[culture]["ProfileMode"].items():
        cfg_lines.append(f"\t\t\t{k}: {_esc(v)}")
    cfg_lines += ["\t\t}", "\t}", "\t// END equipment-generated"]
    cfg_block = "\n".join(cfg_lines) + "\n"
    return items_block, equipment_block, cfg_block


def update_localization_file(path: Path, culture: str, manifest_items, defs):
    nl = "\r\n"
    with path.open("r", encoding="utf-8", newline="") as f:
        text = f.read()
    items_block, eq_block, cfg_block = generate_localization(culture, manifest_items, defs)
    items_block = items_block.replace("\r\n", "\n").replace("\n", nl)
    eq_block = eq_block.replace("\r\n", "\n").replace("\n", nl)
    cfg_block = cfg_block.replace("\r\n", "\n").replace("\n", nl)

    begin = "\t// BEGIN equipment-generated (auto; do not edit by hand)"
    end = "\t// END equipment-generated"

    # 0) 先移除旧的全部生成块（保证幂等，不依赖块顺序；兼容带/不带前导缩进的旧标记）
    begin_any = "// BEGIN equipment-generated (auto; do not edit by hand)"
    end_any = "// END equipment-generated"
    while True:
        b_idx = text.find(begin_any)
        if b_idx == -1:
            break
        line_start = text.rfind("\n", 0, b_idx) + 1
        e_idx = text.find(end_any, b_idx)
        if e_idx == -1:
            # tModLoader 在改写本地化文件时可能丢掉文件末尾的 END 注释；
            # 我们的顶层 Equipment/Conditions/Keybinds 块总是追加在文件末尾，因此从 BEGIN 到 EOF 整段视为旧生成块。
            text = text[:line_start]
            break
        e_line_end = text.find("\n", e_idx)
        if e_line_end == -1:
            e_line_end = len(text)
        else:
            e_line_end += 1
        text = text[:line_start] + text[e_line_end:]

    # 0.5) tModLoader 在加载/构建时可能重写本地化文件：它会去掉注释标记，并把顶层
    #      Equipment / Conditions / Keybinds 块按自己的排版重排。这里按花括号配对移除这些顶层块，
    #      避免重复插入同名顶层键（gen 会重新生成它们）。
    def _strip_top_level_block(src: str, name: str) -> str:
        import re as _re
        # 按行移除顶层块：起始行 `Name: {`，结束于列首独立的 `}`。
        # 不能用花括号计数：tModLoader 重写后的 hjson 会把含 `{0}` 的本地化字符串输出为未加引号形式，
        # 其花括号会干扰计数；而列首 `}` 只可能是顶层块结束。
        lines = src.splitlines(keepends=True)
        out = []
        i = 0
        open_re = _re.compile(r"^" + _re.escape(name) + r":[ \t]*\{")
        close_re = _re.compile(r"^\}[ \t]*\r?\n?$")
        while i < len(lines):
            if open_re.match(lines[i]):
                i += 1
                while i < len(lines):
                    if close_re.match(lines[i]):
                        i += 1
                        break
                    i += 1
                continue
            out.append(lines[i])
            i += 1
        return "".join(out)

    for _name in ("Equipment", "Conditions", "Keybinds"):
        text = _strip_top_level_block(text, _name)
    import re as _re2
    text = _re2.sub(r"(?m)^[ \t]*// (?:BEGIN|END) equipment-generated[^\r\n]*\r?\n?", "", text)
    # 移除旧版花括号计数误删后可能残留的列首孤立 `}`（不在任何顶层块内）
    _lines = text.splitlines(keepends=True)
    _cleaned = []
    _in_block = False
    _open_top = _re2.compile(r"^[A-Za-z_][A-Za-z0-9_.]*:[ \t]*\{")
    _close_top = _re2.compile(r"^\}[ \t]*\r?\n?$")
    _scalar_top = _re2.compile(r"^[A-Za-z_][A-Za-z0-9_.]*:[ \t]*\S")
    for _line in _lines:
        if not _in_block:
            if _close_top.match(_line):
                continue  # 孤立根闭合
            if _open_top.match(_line):
                _in_block = True
                _cleaned.append(_line)
            elif _line.strip() == "" or _line.lstrip().startswith(("//", "#")) or _scalar_top.match(_line):
                _cleaned.append(_line)
            else:
                continue  # 旧版误删留下的孤行（缩进内容 / 非顶层键）
        else:
            _cleaned.append(_line)
            if _close_top.match(_line):
                _in_block = False
    text = "".join(_cleaned)
    # 移除因删除顶层块留下的多余空行（保留文件末尾单个换行）
    text = _re2.sub(r"(?:\r?\n){3,}", nl + nl, text)

    # 1) Items block: insert right after "Items: {" line
    m_items = nl + "Items: {" + nl
    idx = text.find(m_items)
    if idx == -1:
        raise ValueError(f"{path.name}: 找不到 `Items: {{` 块")
    insert_at = idx + len(m_items)
    text = text[:insert_at] + items_block + text[insert_at:]

    # 2) Configs block: insert right after "Configs: {" line
    m_cfg = nl + "Configs: {" + nl
    idx = text.find(m_cfg)
    if idx == -1:
        raise ValueError(f"{path.name}: 找不到 `Configs: {{` 块")
    insert_at = idx + len(m_cfg)
    text = text[:insert_at] + cfg_block + text[insert_at:]

    # 3) top-level Equipment / Conditions / Keybinds block: append at end
    while text.endswith(nl + nl):
        text = text[:-len(nl)]
    if not text.endswith(nl):
        text += nl
    text += nl + eq_block
    with path.open("w", encoding="utf-8", newline="") as f:
        f.write(text)


def write_balance_sheet(manifest_items, defs, recipes=None):
    fields = ["id", "zh", "stage", "kind", "ep", "passive"] + list(LOCAL_FIELDS.keys()) + [
        "attackSpeedTarget", "recipe_station", "recipe", "calamity_recipe", "tooltip_zh"]
    rows = []
    for m, d in ordered_defs(manifest_items, defs):
        local = d.get("local", {})
        mats = []
        for mat in d["recipe"]["materials"]:
            if "group" in mat:
                mats.append(f'{mat["group"]} x{mat["count"]}')
            elif "mod" in mat:
                mats.append(f'{mat["mod"]}:{mat["item"]} x{mat["count"]}')
            else:
                mats.append(f'{mat["item"]} x{mat["count"]}')
        cal_mats = (recipes or {}).get(d["id"])
        cal_text = ""
        if cal_mats:
            parts = []
            for mat in cal_mats:
                if "group" in mat:
                    parts.append(f'{mat["group"]} x{mat["count"]}')
                elif "mod" in mat:
                    parts.append(f'{mat["mod"]}:{mat["item"]} x{mat["count"]}')
                else:
                    parts.append(f'{mat["item"]} x{mat["count"]}')
            cal_text = "; ".join(parts)
        row = {
            "id": d["id"], "zh": m["zh"], "stage": d["stage"], "kind": d["kind"], "ep": d["ep"],
            "passive": d.get("passive") or "",
            "attackSpeedTarget": local.get("attackSpeedTarget", "Physical"),
            "recipe_station": d["recipe"]["station"], "recipe": "; ".join(mats),
            "calamity_recipe": cal_text,
            "tooltip_zh": " | ".join(d.get("tooltip", {}).get("zh", [])),
        }
        for k in LOCAL_FIELDS:
            row[k] = local.get(k, "")
        rows.append(row)
    with BALANCE_PATH.open("w", encoding="utf-8-sig", newline="") as f:
        w = csv.DictWriter(f, fieldnames=fields)
        w.writeheader()
        w.writerows(rows)


def update_manifest(manifest, defs):
    changed = False
    for m in manifest["items"]:
        d = defs.get(m["id"])
        if d is None:
            continue
        new_lr = d.get("lr")
        if m.get("lr") != new_lr:
            m["lr"] = new_lr
            changed = True
        if m.get("ep") != d.get("ep"):
            m["ep"] = d.get("ep")
            changed = True
    if changed:
        with MANIFEST_PATH.open("w", encoding="utf-8", newline="\n") as f:
            json.dump(manifest, f, ensure_ascii=False, indent=2)
            f.write("\n")


def main():
    try:
        sys.stdout.reconfigure(encoding="utf-8")
        sys.stderr.reconfigure(encoding="utf-8")
    except Exception:
        pass
    ap = argparse.ArgumentParser()
    ap.add_argument("--check", action="store_true", help="只校验，不写文件")
    ap.add_argument("--strict", action="store_true", help="缺失波次/未覆盖装备视为错误")
    args = ap.parse_args()

    manifest, manifest_items, manifest_by_id, defs, recipes, locals_ = collect(args.strict)

    if errors:
        print(f"[generate_equipment] 校验失败：{len(errors)} 个错误", file=sys.stderr)
        for e in errors:
            print("  ERROR: " + e, file=sys.stderr)
        for w in warnings:
            print("  WARN : " + w, file=sys.stderr)
        return 1

    print(f"[generate_equipment] 校验通过：{len(defs)} 件装备"
          + ("（部分波次尚未提供）" if len(defs) < len(manifest_items) else "（47/47 全覆盖）"))
    for w in warnings:
        print("  WARN : " + w)

    if args.check:
        return 0

    # 1) catalog
    CATALOG_PATH.parent.mkdir(parents=True, exist_ok=True)
    CATALOG_PATH.write_text(generate_catalog(manifest_items, defs, recipes, locals_), encoding="utf-8", newline="\n")

    # 2) item classes
    written = 0
    for m, d in ordered_defs(manifest_items, defs):
        stage_dir = ITEMS_DIR / d["stage"]
        stage_dir.mkdir(parents=True, exist_ok=True)
        path = stage_dir / f"{d['id']}.cs"
        content = generate_item_class(d["id"], d["stage"])
        if not path.exists() or path.read_text(encoding="utf-8") != content:
            path.write_text(content, encoding="utf-8", newline="\n")
            written += 1

    # 3) localization
    update_localization_file(LOC_DIR / "zh-Hans_Mods.LeagueOfLegendThings.hjson", "zh-Hans", manifest_items, defs)
    update_localization_file(LOC_DIR / "en-US_Mods.LeagueOfLegendThings.hjson", "en-US", manifest_items, defs)

    # 4) balance sheet
    write_balance_sheet(manifest_items, defs, recipes)

    # 5) manifest lr
    update_manifest(manifest, defs)

    print(f"[generate_equipment] 已生成：{CATALOG_PATH.relative_to(ROOT)}、{written} 个新 Item 类、本地化、balance_sheet.csv、manifest.lr")
    return 0


if __name__ == "__main__":
    sys.exit(main())
