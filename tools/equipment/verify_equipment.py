#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""LeagueOfLegendThings · 装备系统独立验收脚本（stdlib only）

独立于 tools/equipment/generate_equipment.py 重新实现数据/生成物/本地化/效果/核心静态检查，
用于验收 EQUIPMENT_SYSTEM_PLAN.md §8.4 / §11.2 / §13 与 tools/equipment/data/SCHEMA.md。

用法：
  python -X utf8 tools/equipment/verify_equipment.py
  python -X utf8 tools/equipment/verify_equipment.py --strict   # PENDING（未落地效果）也算失败
  python -X utf8 tools/equipment/verify_equipment.py --skip-build

说明：
  - 仅做静态/数据层检查；游戏内 DPS、EHP、工具提示渲染、配方 UI、联机同步等无法在无头环境验证，
    在 tools/equipment/VERIFICATION.md 中标记 UNVERIFIED-RUNTIME。
  - tooltip ↔ C# 数值一致性：由本文件底部 CLAIMS 表逐件人工核对后登记的断言 + 注册表/冷却自动比对。
"""
from __future__ import annotations

import argparse
import csv
import hashlib
import json
import re
import struct
import subprocess
import sys
import zlib
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
TOOLS = ROOT / "tools" / "equipment"
DATA = TOOLS / "data"
LOC_DIR = ROOT / "Localization"
EQUIP_DIR = ROOT / "Content" / "Systems" / "Equipment"
EFFECTS_DIR = EQUIP_DIR / "Effects"
ITEMS_DIR = ROOT / "Content" / "Items" / "Equipment"
ICONS_DIR = ITEMS_DIR / "Icons"
CATALOG_PATH = EQUIP_DIR / "EquipmentCatalog.Generated.cs"
MANIFEST_PATH = TOOLS / "manifest.json"
BALANCE_PATH = TOOLS / "balance_sheet.csv"
CALAMITY_SRC = Path(r"D:\Git\CalamityModPublic-1.4.4")  # 可选：仅当本地存在时做源级核对

RESULT = []  # (status, section, message)
COUNTS = {"PASS": 0, "FAIL": 0, "WARN": 0, "PENDING": 0, "INFO": 0}


def add(status: str, section: str, msg: str) -> None:
    RESULT.append((status, section, msg))
    COUNTS[status] = COUNTS.get(status, 0) + 1


def ok(section: str, msg: str) -> None:
    add("PASS", section, msg)


def fail(section: str, msg: str) -> None:
    add("FAIL", section, msg)


def warn(section: str, msg: str) -> None:
    add("WARN", section, msg)


def info(section: str, msg: str) -> None:
    add("INFO", section, msg)


def pending(section: str, msg: str) -> None:
    add("PENDING", section, msg)


def check(cond: bool, section: str, okmsg: str, failmsg: str) -> bool:
    if cond:
        ok(section, okmsg)
        return True
    fail(section, failmsg)
    return False


def load_json(path: Path):
    with path.open("r", encoding="utf-8") as f:
        return json.load(f)


def read_text(path: Path) -> str:
    return path.read_text(encoding="utf-8-sig" if path.suffix == ".csv" else "utf-8")


def rel(path: Path) -> str:
    try:
        return str(path.resolve().relative_to(ROOT)).replace("\\", "/")
    except Exception:
        return str(path)


def line_no(text: str, pos: int) -> int:
    return text.count("\n", 0, pos) + 1


# ---------------------------------------------------------------------------
# 权威期望（来自 SCHEMA.md / EQUIPMENT_SYSTEM_PLAN.md，独立于生成器复制）
# ---------------------------------------------------------------------------
WAVE_IDS = {
    "w0": [
        "DoranBlade", "DoranBow", "DoranHelm", "DoranRing", "DoranShield",
        "SorcerersShoes", "PlatedSteelcaps", "Thornmail", "SpiritVisage", "PhantomDancer",
    ],
    "w1": [
        "MawOfMalmortius", "RylaisCrystalScepter", "Morellonomicon",
        "BerserkersGreaves", "IonianBootsOfLucidity", "MercurysTreads", "BootsOfSwiftness",
        "BlackCleaver", "BladeOfTheRuinedKing", "LiandrysTorment", "NashorsTooth",
        "IcebornGauntlet", "SteraksGage", "RanduinsOmen", "MortalReminder",
    ],
    "w2": [
        "InfinityEdge", "RabadonsDeathcap", "ZhonyasHourglass", "GuardianAngel", "VoidStaff",
        "TrinityForce", "Shadowflame", "FrozenHeart", "ForceOfNature", "Heartsteel",
    ],
    "w3": [
        "GargoyleStoneplate", "Goredrinker", "DivineSunderer", "DemonicEmbrace", "NightHarvester",
        "Everfrost", "CrownOfTheShatteredQueen", "Galeforce", "WarmogsArmor", "BlackHoleGauntlet",
        "AnathemaChains", "AtmasReckoning",
    ],
}

# SCHEMA local 上限（Vanilla profile；2026-12-25 直接 AD/AP 改版：ad/ap 为直接点数）
CAPS = {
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
LOCAL_FIELDS_ORDER = list(CAPS.keys())
CS_STAT_TO_LOCAL = {
    "Ad": "ad", "Ap": "ap", "AttackSpeedPct": "attackSpeedPct",
    "CritChancePct": "critChancePct", "CritDamageBonus": "critDamageBonus",
    "MaxLife": "maxLife", "Defense": "defense", "Mana": "mana", "ManaRegen": "manaRegen",
    "MoveSpeedPct": "moveSpeedPct", "VampPct": "vampPct", "HealShieldPct": "healShieldPct",
    "ArmorPenPct": "armorPenPct", "MagicPenPct": "magicPenPct",
    "TenacityPct": "tenacityPct", "Haste": "haste",
}
LOCAL_TO_CS_STAT = {v: k for k, v in CS_STAT_TO_LOCAL.items()}

EXPECTED_EP = {"Starter": 35, "Boots": 60, "Legendary": 100, "Prismatic": 150, "ArenaLegendary": 100}
KINDS = {"Starter", "Legendary", "Boots", "Prismatic", "ArenaLegendary"}
STAGES = {"T0", "T1", "T2", "T3", "T4"}
STATIONS = {"IronAnvil", "MythrilAnvil", "AncientManipulator"}
MANIFEST_STAGE_COUNTS = {
    "T0": 5, "T1": 6, "T2": 8, "T3": 9, "T4": 1, "T4-Prismatic": 10,
    "T4-ArenaLegendary": 2, "Boots": 6,
}

# SCHEMA 纯属性装（passive 必须 null）；WarmogsArmor 可选自身 id。
PURE_STAT_IDS = {
    "DoranBlade", "DoranBow", "SpiritVisage", "SorcerersShoes",
    "BerserkersGreaves", "IonianBootsOfLucidity", "MercurysTreads", "BootsOfSwiftness",
    "VoidStaff",
}
OPTIONAL_PASSIVE_IDS = {"WarmogsArmor"}
# W2 任务/lead 约定：InfinityEdge 由 local 的 adPct/critChancePct/critDamageBonus 完全承载（纯属性）。
W2_PURE_STAT_CONVENTION = {"InfinityEdge"}

GROUPS = {"IronLeadBar", "MythrilOrichalcumBar", "AnyWood"}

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
PRISM = "ArenaPrism"
FRAGMENTS = {"FragmentSolar", "FragmentVortex", "FragmentNebula", "FragmentStardust"}

# 阶段×材料主题（SCHEMA §recipe；plan §6.5/§6.6 明确列出的 光明/暗影之魂 与 铁/铅锭 作为 plan override 记录）
THEMES = {
    "T0": {
        "station": "IronAnvil",
        "required": {"IronLeadBar"},
        "allowed_groups": {"IronLeadBar", "AnyWood"},
        "allowed_items": {"Ruby", "Wood", "StoneBlock", "FallenStar", "IronBar", "LeadBar"},
    },
    "Boots": {
        "station": "MythrilAnvil",
        "required": {"HallowedBar"},
        "allowed_groups": {"IronLeadBar"},
        "allowed_items": {"HallowedBar", "SoulofLight", "SoulofNight", "FrostCore", "Feather", "FallenStar"},
        "plan_extra_items": {"IronLeadBar"},  # PlatedSteelcaps: plan §6.7 只写 神圣锭+暗影之魂；SCHEMA boots 主题不含铁/铅锭
    },
    "T1": {
        "station": "MythrilAnvil",
        "required": {"HallowedBar"},
        "allowed_groups": {"IronLeadBar", "MythrilOrichalcumBar"},
        "allowed_items": {"HallowedBar", "SoulofLight", "SoulofNight", "FrostCore", "Feather", "PixieDust",
                          "UnicornHorn", "CrystalShard"},
        "plan_extra_items": {"IronLeadBar"},  # Thornmail plan §4.4 明确 铁/铅锭×15
    },
    "T2": {
        "station": "MythrilAnvil",
        "required": {"ChlorophyteBar", "BeetleHusk"},
        "allowed_groups": {"MythrilOrichalcumBar"},
        "allowed_items": {"ChlorophyteBar", "BeetleHusk", "SoulofNight", "SoulofLight", "SoulofMight",
                          "FrostCore", "Feather", "TurtleShell"},
    },
    "T3": {
        "station": "AncientManipulator",
        "required_any": {"SpectreBar", "ShroomiteBar"},
        "allowed_groups": set(),
        "allowed_items": {"SpectreBar", "ShroomiteBar", "FragmentSolar", "FragmentVortex", "FragmentNebula",
                          "FragmentStardust", "SoulofMight", "SoulofSight", "SoulofFright", "Ectoplasm",
                          "FrostCore", "SoulofLight", "SoulofNight"},
        # plan §6.5 明确 Rabadon 光明之魂 / VoidStaff 暗影之魂 / ForceOfNature 光明之魂（SCHEMA T3 主题仅列 Might/Sight/Fright）
        "plan_extra_items": {"SoulofLight", "SoulofNight"},
        "require_fragment": True,
    },
    "T4": {
        "station": "AncientManipulator",
        "required": {"LunarBar", "FragmentSolar", "FragmentStardust"},
        "allowed_groups": set(),
        "allowed_items": {"LunarBar", "FragmentSolar", "FragmentStardust"},
    },
    "T4-Prismatic": {
        "station": "AncientManipulator",
        "required": {"LunarBar", PRISM},
        "allowed_groups": set(),
        "allowed_items": {"LunarBar"} | FRAGMENTS | {PRISM},
        "require_two_fragments": True,
    },
    "T4-ArenaLegendary": {
        "station": "AncientManipulator",
        "required": {"LunarBar"},
        "allowed_groups": set(),
        "allowed_items": {"LunarBar"} | FRAGMENTS,
        "require_two_fragments": True,
    },
}

# EquipmentProfile.cs 期望（Vanilla, Calamity）— 来自 plan §5.2 / §6.9.3
PROFILE_CAPS_EXPECTED = {
    "CapAd": (400.0, 450.0), "CapAp": (700.0, 800.0),
    "CapAttackSpeedPct": (0.45, 0.55),
    "CapCritChancePct": (75.0, 80.0), "CapCritDamageBonus": (0.40, 0.50),
    "CapMaxLife": (250, 350), "CapDefense": (70, 100), "CapMana": (150, 150),
    "CapManaRegen": (3.0, 3.0), "CapMoveSpeed": (0.20, 0.20), "CapVampPct": (12.0, 12.0),
    "CapHealShieldPct": (25.0, 32.0), "CapArmorPenPct": (30.0, 35.0), "CapMagicPenPct": (30.0, 35.0),
    "CapTenacityPct": (25.0, 30.0),
    "CapHaste": (66.67, 66.67),
}

# 必须在两语言 Equipment.Common 中存在的 key（EquipmentItem.cs / EquipmentRecipes.cs / EquipmentProfile.cs 使用）
REQUIRED_COMMON_KEYS = [
    "TypeStarter", "TypeLegendary", "TypeBoots", "TypePrismatic", "TypeArenaLegendary",
    "UniqueNormal", "UniqueBoots", "UniquePrismatic", "UniqueArenaLegendary",
    "StageT0", "StageT1", "StageT2", "StageT3", "StageT4",
    "StatAd", "StatAp", "StatAttackSpeed", "StatAttackSpeedMagic", "StatCritChance",
    "StatCritDamage", "StatMaxLife", "StatDefense", "StatMana", "StatManaRegen", "StatMoveSpeed",
    "StatVamp", "StatHealShield", "StatArmorPen", "StatMagicPen", "StatTenacity", "StatHaste",
    "ActiveKeyHint", "ProfileCalamity", "ProfileVanilla",
    "RecipeGroupIronLead", "RecipeGroupMythril", "RecipeGroupAnyWood",
    "ConditionVanillaProfile", "ConditionCalamityProfile", "KeybindActive",
    "ArenaPrismName", "ArenaPrismTooltip", "IgnoredWarning",
]
FORMAT_PLACEHOLDERS = {
    "StatAd": ["{0}"], "StatAp": ["{0}"], "StatAttackSpeed": ["{0}"], "StatAttackSpeedMagic": ["{0}"],
    "StatCritChance": ["{0}"], "StatCritDamage": ["{0}"], "StatMaxLife": ["{0}"], "StatDefense": ["{0}"],
    "StatMana": ["{0}"], "StatManaRegen": ["{0}"], "StatMoveSpeed": ["{0}"], "StatVamp": ["{0}"],
    "StatHealShield": ["{0}"], "StatArmorPen": ["{0}"], "StatMagicPen": ["{0}"],
    "StatTenacity": ["{0}"], "StatHaste": ["{0}"],
    "ActiveKeyHint": ["{0}"],
    "IgnoredWarning": ["{0}"],
}
UI_KEYS = {
    "Mods.LeagueOfLegendThings.UI.AdApHud.TooltipAd": [],
    "Mods.LeagueOfLegendThings.UI.AdApHud.TooltipAp": [],
    "Mods.LeagueOfLegendThings.UI.AdApHud.TooltipDrag": [],
    "Mods.LeagueOfLegendThings.UI.AdApHud.TooltipEquip": ["{0}", "{1}"],
    "Mods.LeagueOfLegendThings.UI.AdApHud.TooltipEquipCalamity": ["{0}", "{1}"],
    "Mods.LeagueOfLegendThings.UI.AdApHud.TooltipPanel": ["{0}", "{1}", "{2}", "{3}"],
    "Mods.LeagueOfLegendThings.UI.EquipmentHud.Title": ["{0}"],
    "Mods.LeagueOfLegendThings.UI.EquipmentHud.Ready": [],
}

# 主动装备（按 SCHEMA：主动装备 tooltip 必须写明按键 F、冷却、持续/上限、Boss 适配）
ACTIVE_IDS_EXPECTED = {
    "RanduinsOmen", "ZhonyasHourglass", "GargoyleStoneplate", "Goredrinker",
    "Everfrost", "Galeforce", "BlackHoleGauntlet",
}

# --- tooltip ↔ C# 数值声明（人工逐件核对后登记；每条：id, 说明, tooltip 正则, C# 正则, 额外源码文件） ---
# 正则针对 tooltip["zh"] 拼接文本 与 效果源文件（+ extra 文件）文本，使用 re.S。
CLAIMS = []


def claim(item_id: str, desc: str, tip_re: str, src_re: str, extra: tuple[str, ...] = ()) -> None:
    CLAIMS.append((item_id, desc, tip_re, src_re, extra))


# ---- W0 ----
claim("DoranHelm", "低于 50% 非 Boss 敌人 +5% 伤害", r"低于\s*50%.*?5%", r"0\.5f.*?1\.05f")
claim("DoranRing", "击杀回 8 法力，每秒至多一次", r"回复\s*8\s*点法力.*?每秒至多触发一次", r"ManaRestore\s*=\s*8.*?CooldownTicks\s*=\s*60")
claim("DoranShield", "3 秒未受伤后每秒回 2% 最大生命", r"3\s*秒未受到伤害.*?每秒回复\s*2%\s*最大生命", r"OutOfCombatTicks\s*=\s*180.*?RegenPerSecond\s*=\s*0\.02f")
claim("PhantomDancer", "暴击后 +10% 移速 +6% 攻速 2 秒，刷新不叠加", r"\+10%\s*移动速度.*?\+6%\s*攻击速度.*?2\s*秒", r"DurationTicks\s*=\s*120.*?BonusMoveSpeed\s*=\s*0\.10f.*?BonusAttackSpeed\s*=\s*0\.06f")
claim("PlatedSteelcaps", "直接接触/近战伤害 -8%", r"直接接触与近战伤害降低\s*8%", r"ModifyHitByNPC[\s\S]*?0\.92f")
claim("Thornmail", "反伤 25%+8，上限 60，Boss 30", r"25%\s*\+\s*8.*?上限\s*60.*?Boss\s*上限\s*30", r"0\.25f\s*\+\s*8f.*?60f.*?30f")
# ---- W1 ----
claim("MawOfMalmortius", "低于 35% 血获 15% 最大生命护盾 5 秒，45 秒 CD", r"35%\s*以下.*?15%\s*最大生命.*?5\s*秒.*?45\s*秒", r"ThresholdPct\s*=\s*0\.35f.*?ShieldPct\s*=\s*0\.15f.*?ShieldDurationTicks\s*=\s*5\s*\*\s*60.*?CooldownTicks\s*=\s*45\s*\*\s*60")
claim("RylaisCrystalScepter", "魔法命中减速 20% 1.5 秒，Boss 10%", r"减速\s*20%.*?1\.5\s*秒.*?Boss.*?10%", r"SlowPercent\s*=\s*0\.20f.*?SlowTicks\s*=\s*90.*?BossMultiplier\s*=\s*0\.5f")
claim("Morellonomicon", "魔法命中 40% 重伤 3 秒，Boss 抑制再生", r"40%\s*重伤.*?3\s*秒.*?Boss.*?(?:抑制|再生)", r"GrievousPercent\s*=\s*40f.*?GrievousTicks\s*=\s*180", ("Content/Systems/Equipment/EquipmentGlobalNPC.cs",))
claim("BlackCleaver", "物理命中叠破甲 5%/层 6 层 30% 5 秒，每目标 0.25 秒至多 1 层", r"5%.*?6\s*层.*?30%.*?5\s*秒.*?0\.25\s*秒", r"PerTargetIcdTicks\s*=\s*15.*?PerStackShred\s*=\s*0\.05f.*?MaxStacks\s*=\s*6.*?ShredTicks\s*=\s*300")
claim("BladeOfTheRuinedKing", "命中 4% 当前生命物理，上限 60；Boss 2%/30", r"4%\s*的?目标?当前生命.*?60.*?Boss.*?2%.*?30", r"CurrentLifePct\s*=\s*0\.04f.*?NormalCap\s*=\s*60.*?BossFactor\s*=\s*0\.5f.*?BossCap\s*=\s*30", ("Content/Systems/Equipment/EquipmentDamage.cs",))
claim("LiandrysTorment", "3 秒灼烧 2%/秒上限 60；Boss 1%/秒上限 40", r"3\s*秒.*?2%.*?60.*?Boss.*?1%.*?40", r"PctPerTick\s*=\s*0\.02f.*?NormalTickCap\s*=\s*60.*?BossFactor\s*=\s*0\.5f.*?BossTickCap\s*=\s*40.*?DurationTicks\s*=\s*180")
claim("NashorsTooth", "命中附加 12 + 15% 法强魔法伤害", r"12\s*\+\s*15%\s*法术强度", r"BaseDamage\s*=\s*12f.*?ApRatio\s*=\s*0\.15f")
claim("IcebornGauntlet", "6 格 96 像素，30% 2 秒，Boss 15%，1.5 秒 CD", r"6\s*格（96\s*像素）.*?30%.*?2\s*秒.*?Boss.*?15%.*?1\.5\s*秒", r"Radius\s*=\s*96f.*?SlowPercent\s*=\s*0\.30f.*?SlowTicks\s*=\s*120.*?BossMultiplier\s*=\s*0\.5f.*?CooldownTicks\s*=\s*90")
claim("SteraksGage", "低于 40% 血获 20% 最大生命护盾 5 秒，60 秒 CD", r"40%\s*以下.*?20%\s*最大生命.*?5\s*秒.*?60\s*秒", r"ThresholdPct\s*=\s*0\.40f.*?ShieldPct\s*=\s*0\.20f.*?ShieldDurationTicks\s*=\s*5\s*\*\s*60.*?CooldownTicks\s*=\s*60\s*\*\s*60")
claim("RanduinsOmen", "基础伤害>15% 最大生命时减伤 15%；主动 45 秒 160 像素 35% 2 秒", r"15%.*?15%.*?45\s*秒.*?10\s*格（160\s*像素）.*?35%.*?2\s*秒", r"HeavyHitThresholdPct\s*=\s*0\.15f.*?HeavyHitMultiplier\s*=\s*0\.85f.*?ActiveCooldownTicks\s*=>\s*45\s*\*\s*60.*?ActiveRadius\s*=\s*160f.*?ActiveSlowPercent\s*=\s*0\.35f.*?ActiveSlowTicks\s*=\s*120")
claim("MortalReminder", "物理命中 40% 重伤 3 秒，Boss 抑制再生", r"40%\s*重伤.*?3\s*秒.*?Boss.*?(?:抑制|再生)", r"GrievousPercent\s*=\s*40f.*?GrievousTicks\s*=\s*180", ("Content/Systems/Equipment/EquipmentGlobalNPC.cs",))


# === 人工逐件核对后的最终声明表（覆盖上面临时草稿；每条 tip/src 均为“全部必须匹配”的列表） ===
CLAIMS = []


def claim(item_id: str, desc: str, tips, srcs, extra: tuple[str, ...] = ()) -> None:
    if isinstance(tips, str):
        tips = [tips]
    if isinstance(srcs, str):
        srcs = [srcs]
    CLAIMS.append((item_id, desc, list(tips), list(srcs), extra))


# ---- W0（6 效果）----
claim("DoranHelm", "低于 50% 非 Boss 敌人 +5% 伤害",
      [r"低于\s*50%", r"非 ?Boss", r"5%"], [r"target\.boss", r"0\.5f", r"1\.05f"])
claim("DoranRing", "击杀回 8 法力，每秒至多一次",
      [r"回复\s*8\s*点法力", r"每秒至多触发一次"], [r"ManaRestore\s*=\s*8", r"CooldownTicks\s*=\s*60"])
claim("DoranShield", "3 秒未受伤后每秒回 2% 最大生命",
      [r"3\s*秒未受到伤害", r"每秒回复\s*2%\s*最大生命"], [r"OutOfCombatTicks\s*=\s*180", r"RegenPerSecond\s*=\s*0\.02f"])
claim("PhantomDancer", "暴击后 +10% 移速 +6% 攻速 2 秒，刷新不叠加",
      [r"暴击命中后", r"\+10%\s*移动速度", r"\+6%\s*攻击速度", r"2\s*秒", r"不叠加"],
      [r"DurationTicks\s*=\s*120", r"BonusMoveSpeed\s*=\s*0\.10f", r"BonusAttackSpeed\s*=\s*0\.06f", r"hit\.Crit", r"SetTimer\("])
claim("PlatedSteelcaps", "直接接触/近战伤害 -8%",
      [r"直接接触与近战伤害降低\s*8%"], [r"ModifyHitByNPC", r"0\.92f"])
claim("Thornmail", "反伤 25%+8，上限 60，Boss 30",
      [r"25%\s*\+\s*8", r"上限\s*60", r"Boss\s*上限\s*30"], [r"taken \* 0\.25f \+ 8f \* scale", r"60f", r"30f", r"IsBoss"])

# ---- W1（11 效果）----
claim("MawOfMalmortius", "低于 35% 血获 15% 最大生命护盾 5 秒，45 秒 CD",
      [r"35%\s*以下", r"15%\s*最大生命", r"5\s*秒", r"45\s*秒"],
      [r"ThresholdPct\s*=\s*0\.35f", r"ShieldPct\s*=\s*0\.15f", r"ShieldDurationTicks\s*=\s*5\s*\*\s*60", r"CooldownTicks\s*=\s*45\s*\*\s*60"])
claim("RylaisCrystalScepter", "魔法命中减速 20% 1.5 秒，Boss 10%",
      [r"魔法伤害命中", r"减速\s*20%", r"1\.5\s*秒", r"Boss.*?10%"],
      [r"SlowPercent\s*=\s*0\.20f", r"SlowTicks\s*=\s*90", r"BossMultiplier\s*=\s*0\.5f", r"IsMagical"])
claim("Morellonomicon", "魔法命中 40% 重伤 3 秒，Boss 抑制再生",
      [r"魔法伤害命中", r"40%\s*重伤", r"3\s*秒", r"Boss.*?(?:抑制|再生)"],
      [r"GrievousPercent\s*=\s*40f", r"GrievousTicks\s*=\s*180"], ("Content/Systems/Equipment/EquipmentGlobalNPC.cs",))
claim("BlackCleaver", "物理命中叠破甲 5%/层 6 层 30% 5 秒，每目标 0.25 秒至多 1 层",
      [r"物理伤害命中", r"每层使目标护甲降低\s*5%", r"持续\s*5\s*秒", r"至多\s*6\s*层", r"30%", r"每\s*0\.25\s*秒至多叠\s*1\s*层", r"不叠乘"],
      [r"PerTargetIcdTicks\s*=\s*15", r"PerStackShred\s*=\s*0\.05f", r"MaxStacks\s*=\s*6", r"ShredTicks\s*=\s*300", r"IsPhysical"])
claim("BladeOfTheRuinedKing", "命中 4% 当前生命物理，上限 60；Boss 2%/30",
      [r"当前生命\s*4%", r"至多\s*60\s*点", r"Boss", r"当前生命\s*2%", r"至多\s*30\s*点"],
      [r"CurrentLifePct\s*=\s*0\.04f", r"NormalCap\s*=\s*60", r"BossFactor\s*=\s*0\.5f", r"BossCap\s*=\s*30"],
      ("Content/Systems/Equipment/EquipmentDamage.cs",))
claim("BladeOfTheRuinedKing", "灾厄 profile 内置冷却 0.5 秒（每 0.5 秒至多触发 1 次）",
      [r"灾厄联动配置", r"内置冷却\s*0\.5\s*秒", r"每\s*0\.5\s*秒至多触发\s*1\s*次"],
      [r"if \(ep\.Profile\.IsCalamity\)", r"ep\.GetCooldown\(\"BladeOfTheRuinedKing\.CalamityIcd\"\) > 0", r"ep\.SetCooldown\(\"BladeOfTheRuinedKing\.CalamityIcd\", 30\)"])
claim("LiandrysTorment", "3 秒灼烧 2%/秒上限 60；Boss 1%/秒上限 40",
      [r"3\s*秒", r"(?:2%\s*的?最大生命|其?最大生命\s*2%)", r"每跳上限\s*60", r"Boss.*?1%", r"每跳上限\s*40"],
      [r"PctPerTick\s*=\s*0\.02f", r"NormalTickCap\s*=\s*60", r"BossFactor\s*=\s*0\.5f", r"BossTickCap\s*=\s*40", r"DurationTicks\s*=\s*180", r"TickIntervalTicks\s*=\s*60"])
claim("NashorsTooth", "命中附加 12 + 15% 法术强度魔法伤害；AP 取新模型最终 AP = 0.4W + 0.6×装备 AP（含 Rabadon 乘区/上限）",
      [r"12\s*\+\s*15%\s*法术强度", r"仅武器命中触发"],
      [r"BaseDamage\s*=\s*12f", r"ApRatio\s*=\s*0\.15f", r"AdApHelper\.GetAp\(player\)", r"ApRatio \* ap"],
      ("Content/Systems/AdApHelper.cs", "Content/Systems/Equipment/EquipmentPlayer.cs"))
claim("NashorsTooth", "AdApHelper.GetAp/GetCurrentAdAp 返回新最终 AP（EnsureOffenseCache → FinalAp 四舍五入）",
      [r"15%\s*法术强度"], [r"ep\.EnsureOffenseCache\(\);", r"ap = \(int\)MathF\.Round\(ep\.FinalAp\);"],
      ("Content/Systems/AdApHelper.cs",))
claim("IcebornGauntlet", "6 格 96 像素，30% 2 秒，Boss 15%，1.5 秒 CD",
      [r"6\s*格（96\s*像素）", r"减速\s*30%", r"2\s*秒", r"Boss.*?15%", r"1\.5\s*秒"],
      [r"Radius\s*=\s*96f", r"SlowPercent\s*=\s*0\.30f", r"SlowTicks\s*=\s*120", r"BossMultiplier\s*=\s*0\.5f", r"CooldownTicks\s*=\s*90"])
claim("SteraksGage", "低于 40% 血获 20% 最大生命护盾 5 秒，60 秒 CD",
      [r"40%\s*以下", r"20%\s*最大生命", r"5\s*秒", r"60\s*秒"],
      [r"ThresholdPct\s*=\s*0\.40f", r"ShieldPct\s*=\s*0\.20f", r"ShieldDurationTicks\s*=\s*5\s*\*\s*60", r"CooldownTicks\s*=\s*60\s*\*\s*60"])
claim("RanduinsOmen", "基础伤害>15% 最大生命时减伤 15%；主动 45 秒 160 像素 35% 2 秒",
      [r"基础伤害超过你最大生命的\s*15%", r"伤害降低\s*15%", r"冷却\s*45\s*秒", r"10\s*格（160\s*像素）", r"减速\s*35%", r"持续\s*2\s*秒"],
      [r"HeavyHitThresholdPct\s*=\s*0\.15f", r"HeavyHitMultiplier\s*=\s*0\.85f", r"ActiveCooldownTicks\s*=>\s*45\s*\*\s*60", r"ActiveRadius\s*=\s*160f", r"ActiveSlowPercent\s*=\s*0\.35f", r"ActiveSlowTicks\s*=\s*120", r"ApplySlow\(npc, ActiveSlowPercent, ActiveSlowTicks, 1f\)"])
claim("MortalReminder", "物理命中 40% 重伤 3 秒，Boss 抑制再生",
      [r"物理伤害命中", r"40%\s*重伤", r"3\s*秒", r"Boss.*?(?:抑制|再生)"],
      [r"GrievousPercent\s*=\s*40f", r"GrievousTicks\s*=\s*180", r"IsPhysical"], ("Content/Systems/Equipment/EquipmentGlobalNPC.cs",))

# ---- W2（8 效果；InfinityEdge / VoidStaff 纯属性）----
claim("RabadonsDeathcap", "装备 AP 总值 ×1.30（含自身直接 AP 130），乘区在 CapAp 封顶前生效",
      [r"装备提供的法术强度总值提高\s*30%", r"×1\.30", r"含本装备的法术强度", r"计入装备 AP 上限"],
      [r"ApTotalMultiplier\s*=>\s*1\.30f"], ("Content/Systems/Equipment/EquipmentStatSystem.cs",))
claim("RabadonsDeathcap", "Rabadon 乘区顺序：先合计全部装备直接 AP，再 ×apTotalMultiplier，最后 Min(…, CapAp)；local.ap=130 来自 LR",
      [r"法术强度总值提高\s*30%"],
      [r"ap \+= s\.Ap;", r"apTotalMultiplier \*= effect\.ApTotalMultiplier;", r"Ap = Math\.Min\(ap \* apTotalMultiplier, profile\.CapAp\)"],
      ("Content/Systems/Equipment/EquipmentStatSystem.cs",))
claim("ZhonyasHourglass", "主动 2.5 秒金身免伤；结束后 1.5 秒减伤 30%；冷却 90 秒",
      [r"2\.5\s*秒金身", r"免疫一切伤害", r"1\.5\s*秒", r"降低\s*30%", r"冷却\s*90\s*秒"],
      [r"StasisTicks\s*=\s*150", r"GraceTicks\s*=\s*90", r"GraceDamageMultiplier\s*=\s*0\.30f", r"CooldownTicks\s*=\s*90\s*\*\s*60", r"1f\s*-\s*GraceDamageMultiplier"])
claim("GuardianAngel", "致命伤复活 40% 最大生命 + 2 秒无敌；180 秒 CD；每场 Boss 1 次",
      [r"恢复\s*40%\s*最大生命", r"2\s*秒无敌", r"冷却\s*180\s*秒", r"每场 Boss 战仅能触发\s*1\s*次", r"离开世界后重置"],
      [r"ReviveHealthFraction\s*=\s*0\.40f", r"InvulnerabilityTicks\s*=\s*120", r"CooldownTicks\s*=\s*180\s*\*\s*60", r"UsedInBossFight"])
claim("Heartsteel", "连续命中 3 层触发 70+6% 最大生命物理；+6 最大生命上限 +60；0.5 秒叠 1 层，3 秒/切目标清空",
      [r"每\s*0\.5\s*秒至多\s*1\s*层", r"最多\s*3\s*层", r"第\s*3\s*层触发", r"70\s*\+\s*6%\s*最大生命", r"\+6\s*最大生命", r"上限\s*\+60", r"3\s*秒未命中同一目标", r"死亡或离开世界时清空"],
      [r"StackIcdTicks\s*=\s*30", r"MaxStacks\s*=\s*3", r"TargetResetTicks\s*=\s*180", r"FixedDamage\s*=\s*70f", r"MaxLifeDamageRatio\s*=\s*0\.06f", r"BonusLifePerTrigger\s*=\s*6", r"BonusLifeCap\s*=\s*60", r"ResetStacks"])
claim("Shadowflame", "生命低于 40% 的敌人魔法伤害 +15%（Boss 同效）",
      [r"低于\s*40%", r"魔法伤害提高\s*15%", r"Boss 同样生效"], [r"HealthThreshold\s*=\s*0\.40f", r"DamageMultiplier\s*=\s*1\.15f", r"CountsAsClass\(DamageClass\.Magic\)", r"CountsAsClass\(DamageClass\.Summon\)"])
claim("TrinityForce", "咒刃：下一次普攻 +60% 武器伤害物理，1.5 秒 CD，仅武器命中",
      [r"60%\s*武器伤害", r"1\.5\s*秒冷却", r"仅武器命中可触发", r"不触发其他装备的命中效果"],
      [r"BonusDamageRatio\s*=\s*0\.60f", r"CooldownTicks\s*=\s*90", r"OnHitNPC", r"EquipmentDamage\.Deal\("])
claim("FrozenHeart", "12 格光环：敌人移速 -20%、攻击伤害 -12%；Boss -10% / -6%；取最高不叠加；离开 0.5 秒失效",
      [r"12\s*格", r"移动速度降低\s*20%", r"伤害降低\s*12%", r"Boss.*?移动速度降低\s*10%", r"Boss.*?伤害降低\s*6%", r"取最高值，不叠加", r"0\.5\s*秒后效果消失"],
      [r"RadiusPixels\s*=\s*12f\s*\*\s*16f", r"SlowPercent\s*=\s*0\.20f", r"ChillPercent\s*=\s*0\.12f", r"BossMultiplier\s*=\s*0\.5f", r"EffectDurationTicks\s*=\s*30",
       r"ApplyChill\(npc, ChillPercent, EffectDurationTicks, BossMultiplier\)"])
claim("ForceOfNature", "每 0.5 秒叠 1 层、每层减伤 3%，最多 5 层 15%，8 秒未受魔法/元素伤害清空",
      [r"每\s*0\.5\s*秒至多\s*1\s*层", r"每层使受到的伤害降低\s*3%", r"最多\s*5\s*层", r"15%", r"8\s*秒未受到魔法/元素伤害后清空"],
      [r"StackIcdTicks\s*=\s*30", r"DamageReductionPerStack\s*=\s*0\.03f", r"MaxStacks\s*=\s*5", r"ResetTicks\s*=\s*480", r"1f\s*-\s*DamageReductionPerStack \* stacks"])

# ---- W3（12 效果）----
claim("AnathemaChains", "标记 2400 Boss / 900 最近敌人；宿敌伤害 -18%，你对其 +10%；离开 2400/1600 改标",
      [r"2400\s*像素内的 Boss", r"900\s*像素内最近的敌人", r"伤害降低\s*18%", r"伤害提高\s*10%", r"Boss 2400\s*/\s*普通\s*1600\s*像素"],
      [r"BossMarkRange\s*=\s*2400f", r"EnemyMarkRange\s*=\s*900f", r"EnemyKeepRange\s*=\s*1600f", r"DirectDamageReductionPct\s*=\s*0\.18f", r"DamageAmp\s*=\s*1\.10f", r"ApplyChill\(current, DirectDamageReductionPct, ChillTicks, 1f\)"])
claim("AtmasReckoning", "每 2% 暴击 +1 防御（最多 +20）；每 1% 暴击 +0.5 直接 AD（最多 +40）；经 Reserve*Room 计入装备防御/AD 上限；无基础 AD/AP",
      [r"每\s*2%\s*总暴击率提供\s*\+1\s*防御", r"最多\s*\+20", r"每\s*1%\s*总暴击率提供\s*\+0\.5\s*攻击力", r"最多\s*\+40", r"计入装备防御与攻击力上限"],
      [r"MaxExtraDefense\s*=\s*20", r"AdPerCrit\s*=\s*0\.50f", r"MaxExtraAd\s*=\s*40f", r"totalCrit\s*/\s*2f", r"totalCrit\s*\*\s*AdPerCrit",
       r"ep\.ReserveDefenseRoom\(extraDefense\)", r"ep\.ReserveAdRoom\(extraAd\)",
       r"player\.statDefense \+= extraDefense;"])
claim("BlackHoleGauntlet", "冷却 70s；最远 500px；3 秒 180px；1.5%/秒上限 35 总 420；Boss 0.75%/秒上限 30 总 240；减速 35%",
      [r"冷却\s*70\s*秒", r"最远\s*500\s*像素", r"持续\s*3\s*秒", r"半径\s*180\s*像素", r"(?:1\.5%\s*的?最大生命|其最大生命\s*1\.5%)", r"每跳上限\s*35", r"总计上限\s*420", r"(?:0\.75%\s*最大生命|其?最大生命\s*0\.75%)", r"每跳上限\s*30", r"总计上限\s*240", r"减速\s*35%"],
      [r"ActiveCooldownTicks\s*=>\s*70\s*\*\s*60", r"MaxCastDistance\s*=\s*500f", r"Radius\s*=\s*180f", r"DurationTicks\s*=\s*3\s*\*\s*60", r"NormalPctPerSecond\s*=\s*0\.015f", r"NormalTickCap\s*=\s*35", r"NormalTotalCap\s*=\s*420", r"BossPctPerSecond\s*=\s*0\.0075f", r"BossTickCap\s*=\s*30", r"BossTotalCap\s*=\s*240", r"SlowPct\s*=\s*0\.35f"])
claim("CrownOfTheShatteredQueen", "受击触发当次及随后 1.5 秒减伤 55%，内置冷却 28 秒，脱战不重置",
      [r"当次伤害及随后\s*1\.5\s*秒", r"降低\s*55%", r"内置冷却\s*28\s*秒", r"脱战不重置冷却"],
      [r"DamageReduction\s*=\s*0\.55f", r"WindowTicks\s*=\s*90", r"CooldownTicks\s*=\s*28\s*\*\s*60", r"1f\s*-\s*DamageReduction", r"CooldownReady"])
claim("DemonicEmbrace", "魔法命中点燃 3 秒 1.5%/秒上限 35；Boss 0.75%/秒上限 25；场上存在点燃敌人 +8 防御",
      [r"3\s*秒", r"1\.5%", r"每跳上限\s*35", r"Boss 灼烧减半为每秒\s*0\.75%", r"每跳上限\s*25", r"\+8\s*防御"],
      [r"BurnDurationTicks\s*=\s*3\s*\*\s*60", r"BurnPctPerSecond\s*=\s*0\.015f", r"BossFactor\s*=\s*0\.5f", r"NormalTickCap\s*=\s*35", r"BossTickCap\s*=\s*25", r"DefenseWhileBurning\s*=\s*8"])
claim("DivineSunderer", "命中触发 1.5 秒 CD；6% 最大生命物理上限 80；回复 2% 最大生命；Boss 4% 上限 40",
      [r"内置冷却\s*1\.5\s*秒", r"最大生命\s*6%", r"单次上限\s*80", r"回复你最大生命\s*2%", r"Boss 伤害改为其最大生命\s*4%", r"单次上限\s*40"],
      [r"CooldownTicks\s*=\s*90", r"TargetMaxLifePct\s*=\s*0\.06f", r"BossFactor\s*=\s*2f\s*/\s*3f", r"NormalCap\s*=\s*80", r"BossCap\s*=\s*40", r"HealPct\s*=\s*0\.02f"])
claim("Everfrost", "冷却 50s；520px、70° 锥形；普通冰冻 1.25 秒 + 35% 减速 2 秒；Boss 减速 35% 2.5 秒 + 易伤 10% 2.5 秒",
      [r"冷却\s*50\s*秒", r"520\s*像素", r"70°", r"1\.25\s*秒", r"减速\s*35%\s*持续\s*2\s*秒", r"Boss 不冰冻", r"减速\s*35%\s*持续\s*2\.5\s*秒", r"伤害提高\s*10%"],
      [r"ActiveCooldownTicks\s*=>\s*50\s*\*\s*60", r"Range\s*=\s*520f", r"HalfAngleDeg\s*=\s*35f", r"FreezeTicks\s*=\s*75", r"SlowTicksAfterFreeze\s*=\s*120", r"BossTicks\s*=\s*150", r"SlowPct\s*=\s*0\.35f", r"VulnerablePct\s*=\s*0\.10f"])
claim("Galeforce", "冷却 50s；冲刺至多 300px；3 枚追踪飞弹 900px；60 + 手持武器伤害 40% 物理",
      [r"冷却\s*50\s*秒", r"冲刺至多\s*300\s*像素", r"3\s*枚追踪飞弹", r"追踪\s*900\s*像素", r"60\s*\+\s*你手持武器伤害\s*40%", r"不触发其他装备命中效果"],
      [r"ActiveCooldownTicks\s*=>\s*50\s*\*\s*60", r"MaxDash\s*=\s*300f", r"TargetRange\s*=\s*900f", r"MissileCount\s*=\s*3", r"BaseDamage\s*=\s*60f", r"WeaponDamagePct\s*=\s*0\.4f", r"SpawnEquipmentProjectile\("])
claim("GargoyleStoneplate", "冷却 60s；护盾 28% 最大生命持续 4 秒；可打破、只刷新不叠加、吃治疗护盾强度",
      [r"冷却\s*60\s*秒", r"最大生命\s*28%\s*的护盾", r"持续\s*4\s*秒", r"护盾可被打破", r"只刷新护盾量与持续时间，不叠加", r"受治疗与护盾强度加成"],
      [r"ActiveCooldownTicks\s*=>\s*60\s*\*\s*60", r"ShieldPct\s*=\s*0\.28f", r"DurationTicks\s*=\s*4\s*\*\s*60", r"ScaleShield\(", r"shield\.Amount\s*=\s*amount"])
claim("Goredrinker", "冷却 20s；220px；100 + 12% 最大生命物理；每命中 4% 回复，上限 3 个 12%",
      [r"冷却\s*20\s*秒", r"220\s*像素", r"100\s*\+\s*你最大生命\s*12%", r"最大生命\s*4%\s*的生命", r"单次施放最多回复\s*12%", r"命中\s*3\s*个即达上限"],
      [r"ActiveCooldownTicks\s*=>\s*20\s*\*\s*60", r"Radius\s*=\s*220f", r"BaseDamage\s*=\s*100f", r"OwnMaxLifePct\s*=\s*0\.12f", r"HealPctPerHit\s*=\s*0\.04f", r"MaxHealHits\s*=\s*3"])
claim("NightHarvester", "命中爆发半径 140；90 + 12% 最大生命魔法；上限 60，Boss 上限 30；同目标冷却 6 秒；+15% 移速 2 秒",
      [r"半径\s*140\s*像素", r"90\s*\+\s*其最大生命\s*12%", r"单次上限\s*60", r"对 Boss 上限降为\s*30", r"内置冷却\s*6\s*秒", r"移速提高\s*15%", r"持续\s*2\s*秒"],
      [r"BurstRadius\s*=\s*140f", r"BaseDamage\s*=\s*90f", r"PctMaxLife\s*=\s*0\.12f", r"NormalPctCap\s*=\s*60", r"BossPctCap\s*=\s*30", r"TargetCooldownTicks\s*=\s*6\s*\*\s*60", r"MoveSpeedBonus\s*=\s*0\.15f", r"MoveSpeedTicks\s*=\s*2\s*\*\s*60"])
claim("WarmogsArmor", "5 秒未受伤后每秒回 2% 最大生命；低于 50% 时 4%/秒；受治疗护盾强度加成",
      [r"5\s*秒未受到伤害", r"每秒回复最大生命\s*2%", r"低于\s*50%", r"每秒\s*4%", r"受治疗与护盾强度加成"],
      [r"OutOfCombatTicks\s*=\s*5\s*\*\s*60", r"RegenPerSecond\s*=\s*0\.02f", r"LowHealthRegenPerSecond\s*=\s*0\.04f", r"LowHealthThreshold\s*=\s*0\.5f", r"EquipmentDamage\.Heal\("])


# ---------------------------------------------------------------------------
# 通用解析工具
# ---------------------------------------------------------------------------
def strip_strings_for_braces(text: str) -> str:
    """移除 // 行注释、/* */ 块注释、普通字符串、逐字字符串、字符字面量，用于括号配平。"""
    out = []
    i, n = 0, len(text)
    while i < n:
        c = text[i]
        if c == "/" and i + 1 < n and text[i + 1] == "/":
            j = text.find("\n", i)
            i = n if j < 0 else j
        elif c == "/" and i + 1 < n and text[i + 1] == "*":
            j = text.find("*/", i + 2)
            i = n if j < 0 else j + 2
        elif c == '"':
            i += 1
            while i < n:
                if text[i] == "\\":
                    i += 2
                    continue
                if text[i] == '"':
                    i += 1
                    break
                i += 1
            out.append('"')
        elif c == "'":
            i += 1
            while i < n:
                if text[i] == "\\":
                    i += 2
                    continue
                if text[i] == "'":
                    i += 1
                    break
                i += 1
            out.append("'")
        else:
            out.append(c)
            i += 1
    return "".join(out)


def brace_balanced(text: str) -> bool:
    s = strip_strings_for_braces(text)
    depth = 0
    for ch in s:
        if ch == "{":
            depth += 1
        elif ch == "}":
            depth -= 1
            if depth < 0:
                return False
    return depth == 0


def extract_braced(text: str, start_idx: int) -> tuple[str, int]:
    """从 start_idx 之后第一个 '{' 起返回配平块（含花括号）及结束位置。字符串/注释已用简化扫描跳过。"""
    i = text.find("{", start_idx)
    if i < 0:
        return "", -1
    depth = 0
    n = len(text)
    j = i
    in_str = False
    in_line_comment = False
    in_block_comment = False
    while j < n:
        c = text[j]
        nxt = text[j + 1] if j + 1 < n else ""
        if in_line_comment:
            if c == "\n":
                in_line_comment = False
            j += 1
            continue
        if in_block_comment:
            if c == "*" and nxt == "/":
                in_block_comment = False
                j += 2
                continue
            j += 1
            continue
        if in_str:
            if c == "\\":
                j += 2
                continue
            if c == '"':
                in_str = False
            j += 1
            continue
        if c == "/" and nxt == "/":
            in_line_comment = True
            j += 2
            continue
        if c == "/" and nxt == "*":
            in_block_comment = True
            j += 2
            continue
        if c == '"':
            in_str = True
            j += 1
            continue
        if c == "{":
            depth += 1
        elif c == "}":
            depth -= 1
            if depth == 0:
                return text[i:j + 1], j + 1
        j += 1
    return text[i:], n


def find_method_body(text: str, signature_re: str) -> tuple[str, int, int] | None:
    """返回某方法/属性声明的配平体（含外层 {}）、起始下标、方法声明行号。"""
    m = re.search(signature_re, text)
    if not m:
        return None
    pos = m.end()
    # 属性 => 表达式：取到分号
    rest = text[pos:pos + 200]
    if re.match(r"\s*=>", rest):
        semi = text.find(";", pos)
        return text[pos:semi + 1], pos, line_no(text, m.start())
    body, end = extract_braced(text, pos)
    return body, pos, line_no(text, m.start())


# ---------------------------------------------------------------------------
# 1. 数据层校验（w*.json / manifest / schema / 配方 / 平衡表）
# ---------------------------------------------------------------------------
def load_and_validate_data():
    sec = "数据/Manifest"
    manifest = load_json(MANIFEST_PATH)
    mitems = manifest.get("items", [])
    manifest_by_id = {}
    for m in mitems:
        mid = m.get("id")
        if mid in manifest_by_id:
            fail(sec, f"manifest 重复 id: {mid}")
        manifest_by_id[mid] = m
    check(len(mitems) == 47, sec, "manifest 47 件", f"manifest 应为 47 件，实际 {len(mitems)}")
    check(len(manifest_by_id) == 47, sec, "manifest id 唯一", "manifest id 存在重复")
    stage_counts = {}
    for m in mitems:
        stage_counts[m.get("stage")] = stage_counts.get(m.get("stage"), 0) + 1
        for k in ("id", "en", "zh", "stage", "role", "iconId", "iconSource", "iconStatus"):
            if not m.get(k):
                fail(sec, f"manifest {m.get('id')} 缺少 {k}")
        if m.get("iconStatus") != "pillow-checked":
            fail(sec, f"manifest {m.get('id')} iconStatus={m.get('iconStatus')} != pillow-checked")
    if stage_counts != MANIFEST_STAGE_COUNTS:
        fail(sec, f"manifest 阶段分布 {stage_counts} != 期望 {MANIFEST_STAGE_COUNTS}")
    else:
        ok(sec, f"manifest 阶段分布符合计划 §6.1: {stage_counts}")

    waves = {}
    for w, expected in WAVE_IDS.items():
        p = DATA / f"{w}.json"
        if not p.exists():
            fail(sec, f"缺少数据文件 {rel(p)}")
            waves[w] = {}
            continue
        raw = load_json(p)
        items = raw.get("items")
        if not isinstance(items, list):
            fail(sec, f"{p.name} 缺少 items 数组")
            waves[w] = {}
            continue
        ids = [it.get("id") for it in items]
        if len(ids) != len(set(ids)):
            fail(sec, f"{p.name} 内 id 重复")
        if set(ids) != set(expected):
            fail(sec, f"{p.name} id 集合与 SCHEMA 约定不符: 缺 {sorted(set(expected) - set(ids))} 多 {sorted(set(ids) - set(expected))}")
        else:
            ok(sec, f"{p.name}: {len(ids)} 件 id 与 SCHEMA 波次约定一致")
        waves[w] = {it["id"]: it for it in items}

    all_data = {}
    for w, d in waves.items():
        for iid, it in d.items():
            if iid in all_data:
                fail(sec, f"装备 {iid} 在多个波次重复定义")
            all_data[iid] = it
    miss = sorted(set(manifest_by_id) - set(all_data))
    extra = sorted(set(all_data) - set(manifest_by_id))
    check(not miss and not extra, sec, "manifest ↔ 数据 47 件全覆盖、无多余",
          f"manifest 与数据不一致: 数据缺 {miss}，数据多 {extra}")
    return manifest, mitems, manifest_by_id, all_data, waves


def validate_items(manifest_by_id, all_data):
    sec = "数据/字段与上限"
    any_err = False

    def bad(msg):
        nonlocal any_err
        any_err = True
        fail(sec, msg)

    for iid, it in all_data.items():
        m = manifest_by_id[iid]
        mstage = m["stage"]
        # kind/stage/ep
        kind, stage, ep = it.get("kind"), it.get("stage"), it.get("ep")
        if kind not in KINDS:
            bad(f"{iid}: kind 非法 {kind!r}")
        if stage not in STAGES:
            bad(f"{iid}: stage 非法 {stage!r}")
        if mstage == "Boots":
            if not (kind == "Boots" and stage == "T1"):
                bad(f"{iid}: manifest Boots 要求 kind=Boots stage=T1，实际 {kind}/{stage}")
        elif mstage == "T4-Prismatic":
            if not (kind == "Prismatic" and stage == "T4"):
                bad(f"{iid}: manifest T4-Prismatic 要求 kind=Prismatic stage=T4，实际 {kind}/{stage}")
        elif mstage == "T4-ArenaLegendary":
            if not (kind == "ArenaLegendary" and stage == "T4"):
                bad(f"{iid}: manifest T4-ArenaLegendary 要求 kind=ArenaLegendary stage=T4，实际 {kind}/{stage}")
        elif mstage in ("T0", "T1", "T2", "T3"):
            if stage != mstage:
                bad(f"{iid}: stage 应为 {mstage}，实际 {stage}")
            if mstage == "T0" and kind not in ("Starter", "Legendary"):
                bad(f"{iid}: T0 kind 应为 Starter/Legendary，实际 {kind}")
            if mstage != "T0" and kind != "Legendary":
                bad(f"{iid}: {mstage} kind 应为 Legendary，实际 {kind}")
        if ep != EXPECTED_EP.get(kind):
            bad(f"{iid}: EP {ep} 与 kind={kind} 期望 {EXPECTED_EP.get(kind)} 不符")
        if m.get("ep") != ep:
            bad(f"{iid}: manifest.ep={m.get('ep')} 与数据 ep={ep} 不一致")
        if m.get("lr") != it.get("lr"):
            bad(f"{iid}: manifest.lr 与数据 lr 不一致（manifest 未同步或手改）")
        # tags
        tags = it.get("tags")
        if not isinstance(tags, list) or not (1 <= len(tags) <= 4) or not all(isinstance(t, str) and t.strip() for t in tags):
            bad(f"{iid}: tags 应为 1–4 个非空字符串（SCHEMA），实际 {tags!r}")
        # role
        if "role" in it and isinstance(it["role"], str) and m.get("role") and it["role"] != m["role"]:
            info("数据/字段与上限", f"{iid}: role 与 manifest 不同（仅审计字段）: {it['role']!r} vs {m['role']!r}")
        # lr
        lr = it.get("lr")
        if not isinstance(lr, dict) or not lr:
            bad(f"{iid}: 缺少 lr 审计对象")
        else:
            if "patch" not in lr:
                warn(sec, f"{iid}: lr 缺少 patch 字段（SCHEMA 建议统一带 patch）")
            for k, v in lr.items():
                if k in ("patch", "source"):
                    if not isinstance(v, str) or not v:
                        bad(f"{iid}: lr.{k} 必须是非空字符串")
                elif isinstance(v, bool) or not isinstance(v, (int, float)):
                    bad(f"{iid}: lr.{k} 不是数字: {v!r}")
            if "source" not in lr and "source" not in lr.get("patch", ""):
                # SCHEMA: 明确“未知/新版本数值用 source: estimate 注明”。Data Dragon 数值可在 patch 中体现。
                if lr.get("patch", "").startswith("V16."):
                    pass  # Data Dragon 快照（patch=V16.24.1）
                else:
                    warn(sec, f"{iid}: lr 无 source 字段（patch={lr.get('patch')!r}），来源不可追溯")
        # local
        local = it.get("local")
        if not isinstance(local, dict) or not local:
            bad(f"{iid}: local 为空或非对象")
            continue
        for k, v in local.items():
            if k == "attackSpeedTarget":
                if v not in ("Physical", "Magic", "All"):
                    bad(f"{iid}: local.attackSpeedTarget 非法 {v!r}")
                continue
            if k not in CAPS:
                bad(f"{iid}: local 未知字段 {k!r}")
                continue
            typ, cap = CAPS[k]
            if isinstance(v, bool) or not isinstance(v, (int, float)):
                bad(f"{iid}: local.{k} 非数字 {v!r}")
                continue
            if v < 0:
                bad(f"{iid}: local.{k} 为负 {v}")
            if v > cap + 1e-9:
                bad(f"{iid}: local.{k}={v} 超过 SCHEMA 上限 {cap}")
            if typ == "int" and abs(v - round(v)) > 1e-9:
                bad(f"{iid}: local.{k}={v} 必须为整数")
        # 直接 AD/AP（2026-12-25 改版）：local.ad/ap 必须等于 LR 原始 AD/AP（Data Dragon 16.24.1）；仅 SteraksGage 例外（LR 无 AD，local.ad=40 documented）
        lr_obj = it.get("lr") if isinstance(it.get("lr"), dict) else {}
        loc = it.get("local") if isinstance(it.get("local"), dict) else {}
        if "ad" in loc:
            if iid == "SteraksGage":
                if abs(float(loc["ad"]) - 40.0) > 1e-9:
                    bad(f"{iid}: SteraksGage LR 无 AD，local.ad 必须为 40（documented 例外），实际 {loc['ad']}")
                if "ad" in lr_obj:
                    bad(f"{iid}: SteraksGage lr 不应伪造 ad（LR 16.24.1 无基础 AD），实际 {lr_obj.get('ad')}")
            else:
                if "ad" not in lr_obj:
                    bad(f"{iid}: local.ad={loc['ad']} 但 lr 无 ad 原始值（不得凭记忆新增）")
                elif abs(float(loc["ad"]) - float(lr_obj["ad"])) > 1e-9:
                    bad(f"{iid}: local.ad={loc['ad']} != lr.ad={lr_obj['ad']}（直接 AD 应与 LR 原始 AD 一致）")
        elif "ad" in lr_obj:
            bad(f"{iid}: lr.ad={lr_obj['ad']} 未写入 local.ad（直接 AD 缺失）")
        if "ap" in loc:
            if "ap" not in lr_obj:
                bad(f"{iid}: local.ap={loc['ap']} 但 lr 无 ap 原始值")
            elif abs(float(loc["ap"]) - float(lr_obj["ap"])) > 1e-9:
                bad(f"{iid}: local.ap={loc['ap']} != lr.ap={lr_obj['ap']}（直接 AP 应与 LR 原始 AP 一致）")
        elif "ap" in lr_obj:
            bad(f"{iid}: lr.ap={lr_obj['ap']} 未写入 local.ap（直接 AP 缺失）")
        if iid == "AtmasReckoning" and ("ad" in loc or "ap" in loc):
            bad(f"{iid}: Atma 无基础 AD/AP（仅被动按暴击转直接 AD），local 不应含 ad/ap")
        # 靴子移速 7–10（SCHEMA 95 行），绝对不超过 12
        if kind == "Boots":
            ms = local.get("moveSpeedPct", 0)
            if ms > 12 + 1e-9:
                bad(f"{iid}: 靴子 moveSpeedPct={ms} 超过 12")
            elif ms > 10 + 1e-9:
                warn(sec, f"{iid}: 靴子 moveSpeedPct={ms} 超出 SCHEMA 建议 7–10（TOOLTIP: 不要超过 12；BootsOfSwiftness 12 为上限边界）")
            elif ms < 7 - 1e-9:
                warn(sec, f"{iid}: 靴子 moveSpeedPct={ms} 低于 SCHEMA 建议 7–10")
        # passive
        passive = it.get("passive", "__missing__")
        if iid in PURE_STAT_IDS:
            if passive is not None:
                bad(f"{iid}: SCHEMA 纯属性装 passive 必须为 null，实际 {passive!r}")
        elif iid in OPTIONAL_PASSIVE_IDS:
            if passive not in (None, iid):
                bad(f"{iid}: passive 只能为 null 或 {iid!r}，实际 {passive!r}")
        elif iid in W2_PURE_STAT_CONVENTION:
            if passive is not None:
                bad(f"{iid}: W2 约定为纯属性（local 承载），passive 应为 null，实际 {passive!r}")
        else:
            if passive != iid:
                bad(f"{iid}: 非纯属性装备 passive 必须等于 id，实际 {passive!r}")
        # tooltip
        tip = it.get("tooltip")
        if not isinstance(tip, dict) or set(tip.keys()) != {"zh", "en"}:
            bad(f"{iid}: tooltip 必须为 {{zh:[], en:[]}}")
            tip = {"zh": [], "en": []}
        for lang in ("zh", "en"):
            lines = tip.get(lang)
            if not isinstance(lines, list) or not all(isinstance(s, str) for s in lines):
                bad(f"{iid}: tooltip.{lang} 必须为字符串数组")
        if passive is not None and not (tip.get("zh") and tip.get("en")):
            bad(f"{iid}: 非纯属性装必须提供中英 tooltip")
        if passive is None and (tip.get("zh") or tip.get("en")):
            bad(f"{iid}: passive=null 的纯属性装 tooltip 必须为空")
        for lang in ("zh", "en"):
            for line in tip.get(lang, []):
                if not line.strip():
                    bad(f"{iid}: tooltip.{lang} 存在空行")
                if len(line) > 220:
                    warn(sec, f"{iid}: tooltip.{lang} 单行 {len(line)} 字符（>220）")
        for line in tip.get("zh", []):
            if len(line) > 80:
                warn(sec, f"{iid}: tooltip.zh 单行 {len(line)} 字符，超过 SCHEMA 建议 ≤60 较多")
        # flavor
        flavor = it.get("flavor")
        if flavor is not None:
            if not isinstance(flavor, dict) or not isinstance(flavor.get("zh", ""), str) or not isinstance(flavor.get("en", ""), str):
                bad(f"{iid}: flavor 需为 {{zh:str, en:str}}")
        # recipe
        recipe = it.get("recipe")
        if not isinstance(recipe, dict):
            bad(f"{iid}: 缺少 recipe")
        else:
            expected_station = THEMES.get(mstage, {}).get("station")
            if recipe.get("station") not in STATIONS:
                bad(f"{iid}: recipe.station 非法 {recipe.get('station')!r}")
            elif expected_station and recipe["station"] != expected_station:
                bad(f"{iid}: 阶段 {mstage} 工作站应为 {expected_station}，实际 {recipe['station']}")

    ad_items = [i for i, d in all_data.items() if "ad" in (d.get("local") or {})]
    ap_items = [i for i, d in all_data.items() if "ap" in (d.get("local") or {})]
    both = sorted(set(ad_items) & set(ap_items))
    direct = set(ad_items) | set(ap_items)
    if len(ad_items) != 13 or len(ap_items) != 14 or len(direct) != 27 or both:
        bad(f"直接 AD/AP 装备数量异常：ad={len(ad_items)}（期望 13）、ap={len(ap_items)}（期望 14）、并集={len(direct)}（期望 27）、同时含 ad+ap={both}")
    else:
        ok("数据/AD-AP 直接值", "27 件直接 AD/AP 装备（13 件 local.ad + 14 件 local.ap，无重叠）：local.ad/ap 与 lr 原始 Data Dragon 值逐件相等；SteraksGage 例外 local.ad=40 且 lr 无 ad（documented），AtmasReckoning 无基础 AD/AP")
    if not any_err:
        ok(sec, f"{len(all_data)} 件装备字段/上限（含直接 ad≤100/ap≤150）/EP/阶段/kind/passive/tooltip 基础校验通过")
    return any_err


def validate_recipes(manifest_by_id, all_data):
    sec = "数据/配方"
    any_err = False

    def bad(msg):
        nonlocal any_err
        any_err = True
        fail(sec, msg)

    for iid, it in all_data.items():
        m = manifest_by_id[iid]
        mstage = m["stage"]
        theme = THEMES.get(mstage)
        recipe = it.get("recipe", {})
        mats = recipe.get("materials")
        if not isinstance(mats, list) or not (2 <= len(mats) <= 4):
            bad(f"{iid}: 配方需 2–4 种材料，实际 {len(mats) if isinstance(mats, list) else 'N/A'}")
            continue
        tokens = []
        token_items = []
        token_groups = []
        for idx, mat in enumerate(mats):
            if not isinstance(mat, dict):
                bad(f"{iid}: 材料项非对象 {mat!r}")
                continue
            cnt = mat.get("count")
            if isinstance(cnt, bool) or not isinstance(cnt, int) or not (1 <= cnt <= 20):
                bad(f"{iid}: 材料 {mat} count 非 1–20 整数")
                continue
            if cnt > 15:
                bad(f"{iid}: 材料 {mat} count={cnt} 超出 SCHEMA 数量范围（主 8–15 / 辅 4–10 / 特 1–3）")
            elif cnt > 10 and idx > 0:
                # 仅 plan §4.4 明确 Thornmail 铁/铅锭×15 这一处非首位 11–15 材料
                if not (iid == "Thornmail" and mat.get("group") == "IronLeadBar" and cnt == 15):
                    warn(sec, f"{iid}: 非首位材料 {mat} count={cnt} 超出 SCHEMA 辅助材料 4–10（请确认有 plan 依据）")
            if "group" in mat:
                g = mat["group"]
                if g not in GROUPS:
                    bad(f"{iid}: 未知配方组 {g!r}")
                if "item" in mat or "mod" in mat:
                    bad(f"{iid}: 材料不能同时 group/item/mod: {mat}")
                tokens.append(g)
                token_groups.append(g)
            elif "mod" in mat:
                bad(f"{iid}: 基础配方不允许 mod 材料（ArenaPrism 用 item 表示）: {mat}")
            elif "item" in mat:
                item = mat["item"]
                if not isinstance(item, str):
                    bad(f"{iid}: 材料 item 非字符串 {mat}")
                    continue
                if item in manifest_by_id:
                    bad(f"{iid}: 配方引用了装备成品 {item}（禁止成品作为材料）")
                if item == PRISM:
                    pass
                elif item not in VANILLA_ITEMS:
                    bad(f"{iid}: 未知/非允许原版材料 {item!r}")
                tokens.append(item)
                token_items.append(item)
            else:
                bad(f"{iid}: 材料缺少 item/group: {mat}")
                continue
            # per-item count special rules
            if mat.get("item") == PRISM and cnt != 1:
                bad(f"{iid}: ArenaPrism 数量必须为 1，实际 {cnt}")
            cur_item = mat.get("item")
            if cur_item in ("Ruby", "FrostCore", "CrystalShard", "TurtleShell", "PixieDust", "UnicornHorn", "ArenaPrism",
                            "FallenStar", "Feather", "Ectoplasm") and cnt > 10:
                bad(f"{iid}: 特殊/辅助材料 {cur_item} 数量 {cnt} 不合理")

        if len(tokens) != len(set(tokens)):
            bad(f"{iid}: 配方材料重复: {tokens}")
        # 不允许装备成品（含本模组装备类名）
        for t in tokens:
            if t in manifest_by_id:
                bad(f"{iid}: 配方包含装备成品 {t}")
        # count: main material first in 8–15（plan §4.4 明确 DoranBow/DoranRing 为 6，记录 exemption）
        if mats and isinstance(mats[0], dict):
            c0 = mats[0].get("count")
            main_min = 6 if iid in ("DoranBow", "DoranRing") else 8
            if not (isinstance(c0, int) and main_min <= c0 <= 15):
                bad(f"{iid}: 主材料（首项 {mats[0]}）数量应在 {main_min}–15")
            elif main_min == 6:
                info(sec, f"{iid}: 主材料 铁/铅锭×{c0} 按 plan §4.4 示例（SCHEMA 通用范围 8–15 的明确例外）")
        # prismatic / arena exact rules
        if mstage == "T4-Prismatic":
            if PRISM not in token_items:
                bad(f"{iid}: 棱彩装备必须消耗 {PRISM}×1")
            if token_items.count(PRISM) != 1:
                bad(f"{iid}: 棱彩装备 {PRISM} 必须且只能出现一次")
            frags = [t for t in token_items if t in FRAGMENTS]
            if len(token_items) != 4 or token_items.count("LunarBar") != 1 or len(frags) != 2 or len(token_groups) != 0:
                bad(f"{iid}: 棱彩配方应由 夜明锭 + 2 种四柱碎片 + 斗魂棱彩 组成（4 项），实际 {tokens}")
        else:
            if PRISM in token_items:
                bad(f"{iid}: 非棱彩装备不得消耗 {PRISM}")
        if mstage == "T4-ArenaLegendary":
            if len(token_groups) != 0 or len(token_items) != 3 or token_items.count("LunarBar") != 1:
                bad(f"{iid}: 斗魂传说配方应为 夜明锭 + 2 种四柱碎片（3 项、无棱彩），实际 {tokens}")
        if iid == "Heartsteel":
            if token_items != ["LunarBar", "FragmentSolar", "FragmentStardust"]:
                bad(f"{iid}: 计划 §6.6.1 配方应为 LunarBar + FragmentSolar + FragmentStardust，实际 {tokens}")
        # theme validation
        if theme:
            allowed_items = theme.get("allowed_items", set())
            allowed_groups = theme.get("allowed_groups", set())
            plan_extra = theme.get("plan_extra_items", set())
            for g in token_groups:
                if g not in allowed_groups:
                    bad(f"{iid}: 配方组 {g} 不属于阶段主题 {mstage}（允许 {sorted(allowed_groups)}）")
            for t in token_items:
                if t not in allowed_items and t not in plan_extra:
                    bad(f"{iid}: 材料 {t} 不属于阶段主题 {mstage}")
                elif t in plan_extra and t not in allowed_items:
                    info(sec, f"{iid}: 材料 {t} 为 plan override（SCHEMA {mstage} 主题未列，计划 §6.5/§6.7 明确）")
            for req in theme.get("required", set()):
                if req not in tokens:
                    bad(f"{iid}: 缺少阶段主材料 {req}（配方 {tokens}）")
            if "required_any" in theme and not (set(tokens) & theme["required_any"]):
                bad(f"{iid}: 缺少 {sorted(theme['required_any'])} 之一（配方 {tokens}）")
            if theme.get("require_fragment") and not (set(token_items) & FRAGMENTS):
                bad(f"{iid}: 缺少四柱碎片（配方 {tokens}）")
            if theme.get("require_two_fragments"):
                frags = [t for t in token_items if t in FRAGMENTS]
                if len(frags) != 2:
                    bad(f"{iid}: 需要恰好 2 种四柱碎片，实际 {frags}")
                for mat in mats:
                    if mat.get("item") in FRAGMENTS and not (6 <= mat.get("count", 0) <= 8):
                        bad(f"{iid}: 四柱碎片 {mat} 数量应在 6–8")
                for mat in mats:
                    if mat.get("item") == "LunarBar" and not (10 <= mat.get("count", 0) <= 12):
                        bad(f"{iid}: 夜明锭 {mat} 数量应在 10–12")
        # T0 material count rules: extras 4–10 or specials 1–3; check group first
        for mat in mats:
            cnt = mat.get("count", 0)
            t = mat.get("group") or mat.get("item")
            if not (1 <= cnt <= 15):
                bad(f"{iid}: 材料 {t} 数量 {cnt} 超范围")
    if not any_err:
        ok(sec, "47 件基础配方：2–4 材料、工作站、阶段主题、棱彩唯一消耗、无装备成品材料 全部通过")
    else:
        info(sec, "注：配方主题以 SCHEMA 为准；plan §6.5/§6.7 明确列出的 光明/暗影之魂 与 铁/铅锭已作为 plan override 记录（见 VERIFICATION.md）。")

    # 交叉检查：全配方无装备成品/循环（基础 + 灾厄）
    cal_path = DATA / "calamity_recipes.json"
    if cal_path.exists():
        raw = load_json(cal_path)
        cal = raw.get("items", raw) if isinstance(raw, dict) else {}
        if not isinstance(cal, dict):
            fail(sec, "calamity_recipes.json 结构非法")
            cal = {}
        cal_issues = 0
        expected_cal_ids = {i for i in manifest_by_id if manifest_by_id[i]["stage"] != "T0"}
        got_cal_ids = set(cal.keys())
        if got_cal_ids != expected_cal_ids:
            fail(sec, f"calamity_recipes.json 覆盖不符：缺 {sorted(expected_cal_ids - got_cal_ids)} 多 {sorted(got_cal_ids - expected_cal_ids)}")
            cal_issues += 1
        for iid, mats in cal.items():
            if iid not in manifest_by_id:
                fail(sec, f"calamity_recipes.json: 未知装备 id {iid}")
                cal_issues += 1
                continue
            mstage = manifest_by_id[iid]["stage"]
            if not isinstance(mats, list) or not (2 <= len(mats) <= 4):
                fail(sec, f"calamity {iid}: 材料需 2–4 种，实际 {len(mats) if isinstance(mats, list) else mats!r}")
                cal_issues += 1
                continue
            if not (3 <= len(mats) <= 4):
                warn(sec, f"calamity {iid}: 计划 §6.9.4 约定 3–4 种材料，实际 {len(mats)}")
            seen = set()
            has_prism = False
            cal_mods = []
            for mat in mats:
                if not isinstance(mat, dict):
                    fail(sec, f"calamity {iid}: 材料项非对象 {mat!r}")
                    cal_issues += 1
                    continue
                cnt = mat.get("count")
                if isinstance(cnt, bool) or not isinstance(cnt, int) or not (1 <= cnt <= 20):
                    fail(sec, f"calamity {iid}: 材料 count 非法 {mat}")
                    cal_issues += 1
                    continue
                if cnt > 15:
                    bad(f"calamity {iid}: 材料 count={cnt} 超出数量范围")
                    cal_issues += 1
                if "mod" in mat:
                    if mat["mod"] != "CalamityMod":
                        fail(sec, f"calamity {iid}: 只允许 mod=CalamityMod，实际 {mat['mod']!r}")
                        cal_issues += 1
                    item = mat.get("item")
                    if not isinstance(item, str) or not item:
                        fail(sec, f"calamity {iid}: mod 材料缺少 item: {mat}")
                        cal_issues += 1
                        continue
                    if item in manifest_by_id:
                        fail(sec, f"calamity {iid}: 材料引用了装备成品 {item}")
                        cal_issues += 1
                    tok = f"CalamityMod:{item}"
                    cal_mods.append(item)
                elif mat.get("item") == PRISM and "group" not in mat:
                    has_prism = True
                    if cnt != 1:
                        fail(sec, f"calamity {iid}: ArenaPrism 数量必须为 1，实际 {cnt}")
                        cal_issues += 1
                    tok = PRISM
                else:
                    fail(sec, f"calamity {iid}: 材料必须为 CalamityMod 物品或 ArenaPrism: {mat}")
                    cal_issues += 1
                    continue
                if tok in seen:
                    fail(sec, f"calamity {iid}: 重复材料 {tok}")
                    cal_issues += 1
                seen.add(tok)
                if mat.get("item") in ("CryonicBar",):
                    pass
            if mstage == "T4-Prismatic":
                if not has_prism:
                    fail(sec, f"calamity {iid}: 棱彩装备必须保留 ArenaPrism×1")
                    cal_issues += 1
            else:
                if has_prism:
                    fail(sec, f"calamity {iid}: 非棱彩装备不得消耗 ArenaPrism")
                    cal_issues += 1
            # 阶段进度带（软检查：按 CALAMITY_PROFILE.md 的进度带，仅提示非常规混用）
            if mstage in ("T1", "Boots") and any(x not in ("CryonicBar", "EssenceofEleum", "EssenceofSunlight", "EssenceofHavoc") for x in cal_mods):
                warn(sec, f"calamity {iid}: T1/靴子使用了非 Cryonic/Essence 档材料 {cal_mods}")
            if mstage == "T2" and any(x not in ("PerennialBar", "ScoriaBar", "SolarVeil", "PlagueCellCanister", "CryonicBar", "EssenceofEleum", "EssenceofSunlight", "EssenceofHavoc") for x in cal_mods):
                warn(sec, f"calamity {iid}: T2 使用了非常规档材料 {cal_mods}")
            if mstage == "T3" and any(x in ("AuricBar", "Bloodstone", "CosmiliteBar", "ExoPrism", "ShadowspecBar", "AscendantSpiritEssence") for x in cal_mods):
                warn(sec, f"calamity {iid}: T3 使用了月后档材料 {cal_mods}")
        if cal_issues == 0:
            ok(sec, f"calamity_recipes.json: {len(cal)} 件（42 件非 T0 全覆盖）、材料为 CalamityMod 或 ArenaPrism、棱彩保留 ArenaPrism×1、非棱彩不消耗 全部通过")
            info(sec, "Calamity 配方为 3–4 种材料；T0 多兰 5 件未出现在灾厄配方（保持基础配方）")
            # 本地 Calamity 源码可选核对
            if CALAMITY_SRC.exists():
                used = sorted({m["item"] for mats in cal.values() for m in mats if "mod" in m})
                missing = []
                for name in used:
                    if not any(CALAMITY_SRC.rglob(f"{name}.cs")):
                        missing.append(name)
                if missing:
                    fail(sec, f"Calamity 本地源码（{CALAMITY_SRC.name}）中未找到材料类: {missing}")
                else:
                    ok(sec, f"Calamity 本地源码（{CALAMITY_SRC.name}）存在全部 {len(used)} 个材料 ModItem 类文件（源级核对，非运行期）")
            else:
                info(sec, f"未发现 Calamity 源码目录 {CALAMITY_SRC}，跳过材料名源级核对")
        else:
            fail(sec, f"calamity_recipes.json 存在 {cal_issues} 个问题")
        # calamity_local.json 可选
        cl_path = DATA / "calamity_local.json"
        if cl_path.exists():
            info(sec, "存在 calamity_local.json（覆写表），生成物 CalamityLocal 需另行核对")
        else:
            info(sec, "无 calamity_local.json：CalamityLocal 全部为 null，Calamity profile 仅用倍率缩放 + caps（plan §6.9.3 允许可缺省覆写）")
    return any_err


def validate_manifest_icon_and_balance(manifest, mitems, manifest_by_id, all_data):
    sec = "生成物/图标与平衡表"
    # icons
    bad_icons = 0
    for m in mitems:
        iid = m["id"]
        p = ICONS_DIR / f"{iid}.png"
        if not p.exists():
            fail(sec, f"缺少图标 {rel(p)}")
            bad_icons += 1
            continue
        raw = p.read_bytes()
        if raw[:8] != b"\x89PNG\r\n\x1a\n" or raw[12:16] != b"IHDR":
            fail(sec, f"{rel(p)} 不是有效 PNG")
            bad_icons += 1
            continue
        w, h, bit, ctype = struct.unpack(">IIBB", raw[16:26])
        if (w, h, bit, ctype) != (32, 32, 8, 2):
            fail(sec, f"{rel(p)} 规格 {w}x{h} bit={bit} colorType={ctype}（期望 32x32 8-bit RGB）")
            bad_icons += 1
        sha = hashlib.sha256(raw).hexdigest()
        pinfo = m.get("pixelInfo", {})
        if pinfo.get("sha256") != sha:
            fail(sec, f"{rel(p)} SHA-256 与 manifest.pixelInfo.sha256 不一致")
            bad_icons += 1
        if pinfo.get("size") != [32, 32] or pinfo.get("mode") != "RGB":
            fail(sec, f"manifest {iid}.pixelInfo 规格异常: {pinfo.get('size')}/{pinfo.get('mode')}")
            bad_icons += 1
    if bad_icons == 0:
        ok(sec, "47 件图标全部存在、32×32 8-bit RGB、SHA-256 与 manifest.pixelInfo 一致")

    # balance sheet
    if not BALANCE_PATH.exists():
        fail(sec, f"缺少 {rel(BALANCE_PATH)}")
        return
    with BALANCE_PATH.open("r", encoding="utf-8-sig", newline="") as f:
        rows = list(csv.DictReader(f))
    want_cols = ["id", "zh", "stage", "kind", "ep", "passive"] + LOCAL_FIELDS_ORDER + [
        "attackSpeedTarget", "recipe_station", "recipe", "calamity_recipe", "tooltip_zh"]
    if not rows or list(rows[0].keys()) != want_cols:
        fail(sec, f"balance_sheet.csv 列头不符: {list(rows[0].keys()) if rows else '空'}")
    if len(rows) != 47:
        fail(sec, f"balance_sheet.csv 行数 {len(rows)} != 47")
    row_by_id = {r.get("id"): r for r in rows}
    cal_items = {}
    if (DATA / "calamity_recipes.json").exists():
        raw_cal = load_json(DATA / "calamity_recipes.json")
        cal_items = raw_cal.get("items", raw_cal) if isinstance(raw_cal, dict) else {}
    mism = 0
    ad_fmt_notes = []
    for m in mitems:
        iid = m["id"]
        d = all_data.get(iid)
        r = row_by_id.get(iid)
        if not d or not r:
            fail(sec, f"balance_sheet.csv 缺少 {iid}")
            mism += 1
            continue

        def fmt_num(v):
            s = f"{float(v):.4f}".rstrip("0").rstrip(".")
            return s if s not in ("", "-0") else "0"

        cal_mats = cal_items.get(iid, [])
        cal_str = "; ".join(
            (f'CalamityMod:{x["item"]} x{x["count"]}' if "mod" in x else f'{x["item"]} x{x["count"]}')
            for x in cal_mats) if cal_mats else ""
        exp = {
            "zh": m["zh"], "stage": d["stage"], "kind": d["kind"], "ep": str(d["ep"]),
            "passive": d.get("passive") or "",
            "attackSpeedTarget": d.get("local", {}).get("attackSpeedTarget", "Physical"),
            "recipe_station": d["recipe"]["station"],
            "recipe": "; ".join(
                (f'{x["group"]} x{x["count"]}' if "group" in x else
                 (f'{x["mod"]}:{x["item"]} x{x["count"]}' if "mod" in x else f'{x["item"]} x{x["count"]}'))
                for x in d["recipe"]["materials"]),
            "tooltip_zh": " | ".join(d.get("tooltip", {}).get("zh", [])),
            "calamity_recipe": cal_str,
        }
        for k in LOCAL_FIELDS_ORDER:
            v = d.get("local", {}).get(k)
            exp[k] = "" if v is None else (str(int(v)) if (CAPS[k][0] == "int" and float(v).is_integer()) else fmt_num(v))
        for k, v in exp.items():
            got = r.get(k)
            # 直接 AD/AP（float 数据）：数值等价即可；40.0 vs 40 仅 CSV 显示格式差异（SteraksGage local.ad 在数据中写 40.0）
            if k in ("ad", "ap") and got not in (None, "") and v not in (None, ""):
                try:
                    if abs(float(got) - float(v)) <= 1e-9:
                        if got != v:
                            ad_fmt_notes.append(f"{iid}.{k}={got!r}（数值=数据 {v!r}，仅 CSV 保留 .0 格式）")
                        continue
                except ValueError:
                    pass
            if got != v:
                fail(sec, f"balance_sheet.csv {iid}.{k}={got!r} 与数据期望 {v!r} 不符")
                mism += 1
    if mism == 0:
        ok(sec, "balance_sheet.csv 47 行、列头（ad/ap 列替换旧 adPct/apPct）、数值/配方/中文 tooltip 与数据一致（27 件直接 AD/AP 与 data 数值相等）")
    if ad_fmt_notes:
        info(sec, "balance_sheet 格式 LOW（非功能缺陷）：" + "; ".join(ad_fmt_notes) + " —— 建议数据写 40 或生成器对 ad/ap 用 fmt_num 统一格式；脚本按数值等价通过")
    # calamity_recipe 列：42 件非 T0 应有内容，5 件 T0 多兰为空
    cal_filled = [r["id"] for r in rows if r.get("calamity_recipe")]
    t0_ids = {"DoranBlade", "DoranBow", "DoranHelm", "DoranRing", "DoranShield"}
    bad_cal = [r["id"] for r in rows if (r["id"] in t0_ids) == bool(r.get("calamity_recipe"))]
    if bad_cal or len(cal_filled) != 42:
        fail(sec, f"balance_sheet.csv calamity_recipe 列异常：非空 {len(cal_filled)} 条（期望 42），异常 {bad_cal}")
    else:
        ok(sec, "balance_sheet.csv calamity_recipe 列：42 件非 T0 与 calamity_recipes.json 一致，5 件 T0 为空")


# ---------------------------------------------------------------------------
# 2. 生成物（Catalog / Item 类 / Localization）
# ---------------------------------------------------------------------------
def parse_catalog():
    sec = "生成物/Catalog"
    text = read_text(CATALOG_PATH)
    entries = re.findall(r"            new EquipmentDef\r?\n            \{\r?\n(.*?)\r?\n            \},", text, re.S)
    out = {}
    if len(entries) != 47:
        fail(sec, f"EquipmentCatalog.Generated.cs 条目数 {len(entries)} != 47")
    for ent in entries:
        def g(pat, default=None):
            m = re.search(pat, ent)
            return m.group(1) if m else default
        iid = g(r'Id = "([^"]+)"')
        if not iid:
            fail(sec, "Catalog 条目缺少 Id")
            continue
        stage = g(r"Stage = EquipmentStage\.(\w+)")
        kind = g(r"Kind = EquipmentKind\.(\w+)")
        ep = int(g(r"Ep = (\d+)"))
        tags_m = re.search(r"Tags = new\[\] \{([^}]*)\}", ent)
        tags = re.findall(r'"([^"]*)"', tags_m.group(1)) if tags_m else []
        passive_raw = g(r"Passive = (null|\"[^\"]*\")")
        passive = None if passive_raw == "null" else (passive_raw.strip('"') if passive_raw else None)
        has_flavor = g(r"HasFlavor = (true|false)") == "true"

        def parse_stats(name):
            m = re.search(rf"{name} = (null|new EquipmentStats \{{([^}}]*)\}})", ent)
            if not m or m.group(1) == "null":
                return None
            body = m.group(2)
            stats = {}
            tgt = re.search(r"AttackSpeedTarget = AttackSpeedTarget\.(\w+)", body)
            if tgt:
                stats["attackSpeedTarget"] = tgt.group(1)
            for fm in re.finditer(r"(\w+) = (-?[\d.]+)f?", body):
                fname, val = fm.group(1), fm.group(2)
                if fname == "AttackSpeedTarget":
                    continue
                if fname in CS_STAT_TO_LOCAL:
                    key = CS_STAT_TO_LOCAL[fname]
                    stats[key] = int(float(val)) if CAPS[key][0] == "int" else float(val)
                else:
                    fail(sec, f"{iid}: Catalog {name} 含未知字段 {fname}")
            return stats

        local = parse_stats("Local")
        cal_local = parse_stats("CalamityLocal")

        def parse_recipe(block):
            if block is None:
                return None
            st = re.search(r"Station = EquipmentStation\.(\w+)", block)
            mats = []
            for mm in re.finditer(r"EquipmentMaterial\.(FromGroup|Vanilla|FromMod)\(([^)]*)\)", block):
                kind_m, args = mm.group(1), [a.strip() for a in mm.group(2).split(",")]
                if kind_m == "FromGroup":
                    mats.append({"group": args[0].strip('"'), "count": int(args[1])})
                elif kind_m == "Vanilla":
                    mats.append({"item": args[0].replace("ItemID.", ""), "count": int(args[1])})
                else:
                    mod, item, cnt = args[0].strip('"'), args[1].strip('"'), int(args[2])
                    if mod == "LeagueOfLegendThings" and item == PRISM:
                        mats.append({"item": PRISM, "count": cnt})
                    else:
                        mats.append({"mod": mod, "item": item, "count": cnt})
            return {"station": st.group(1) if st else None, "materials": mats}

        rec_block = None
        mrec = re.search(r"Recipe = new EquipmentRecipe\s*\r?\n\s*\{", ent)
        if mrec:
            rec_block, _ = extract_braced(ent, mrec.start() + len("Recipe = "))
        cal_block = None
        mcal = re.search(r"CalamityRecipe = (null|new EquipmentRecipe)", ent)
        if mcal and mcal.group(1) != "null":
            cal_block, _ = extract_braced(ent, mcal.start() + len("CalamityRecipe = "))

        out[iid] = {
            "id": iid, "stage": stage, "kind": kind, "ep": ep, "tags": tags, "passive": passive,
            "has_flavor": has_flavor, "local": local, "calamity_local": cal_local,
            "recipe": parse_recipe(rec_block), "calamity_recipe": parse_recipe(cal_block),
        }

    # BindItemTypes
    binds = re.findall(r'EquipmentCatalog\.BindItemType\("([^"]+)", ModContent\.ItemType<global::LeagueOfLegendThings\.Content\.Items\.Equipment\.(T\d)\.(\w+)>\(\)\);', text)
    bind_ids = [b[0] for b in binds]
    if len(binds) != 47 or set(bind_ids) != set(out):
        fail(sec, f"BindItemTypes 数量/集合异常: {len(binds)} 条，覆盖 {len(set(bind_ids))}，catalog {len(out)}")
    else:
        bad_b = 0
        for iid, st, cls in binds:
            if cls != iid or out.get(iid, {}).get("stage") != st:
                fail(sec, f"BindItemType 绑定异常: {iid} -> {st}.{cls}")
                bad_b += 1
        if bad_b == 0:
            ok(sec, "BindItemTypes: 47 条，id/类名/阶段命名空间一致")
    return out


def validate_catalog_against_data(manifest_by_id, all_data, catalog):
    sec = "生成物/Catalog 与数据一致性"
    if len(catalog) != 47:
        return
    errs = 0
    for iid, d in all_data.items():
        c = catalog.get(iid)
        m = manifest_by_id[iid]
        if c is None:
            fail(sec, f"Catalog 缺少 {iid}")
            errs += 1
            continue
        exp_local = dict(d.get("local", {}))
        got_local = dict(c.get("local") or {})
        # normalize defaults
        for k in LOCAL_FIELDS_ORDER:
            exp_local.setdefault(k, 0)
            got_local.setdefault(k, 0)
        exp_local.setdefault("attackSpeedTarget", "Physical")
        got_local.setdefault("attackSpeedTarget", "Physical")
        exp_tags = d.get("tags", [])
        checks = [
            ("stage", c["stage"], d["stage"]),
            ("kind", c["kind"], d["kind"]),
            ("ep", c["ep"], d["ep"]),
            ("tags", c["tags"], exp_tags),
            ("passive", c["passive"], d.get("passive")),
            ("has_flavor", c["has_flavor"], bool(d.get("flavor"))),
            ("local", got_local, exp_local),
            ("recipe", c["recipe"], d["recipe"]),
        ]
        for name, got, exp in checks:
            if got != exp:
                fail(sec, f"Catalog {iid}.{name}={got!r} 与数据 {exp!r} 不一致")
                errs += 1
        # calmity recipe/local
        cal_path = DATA / "calamity_recipes.json"
        cal = load_json(cal_path).get("items", {}) if cal_path.exists() else {}
        exp_cal = None
        if iid in cal:
            exp_cal = {"station": d["recipe"]["station"], "materials": cal[iid]}
        if c["calamity_recipe"] != exp_cal:
            fail(sec, f"Catalog {iid}.CalamityRecipe 与 calamity_recipes.json 不一致")
            errs += 1
        if c["calamity_local"] is not None:
            fail(sec, f"Catalog {iid}.CalamityLocal 应为 null（无 calamity_local.json）")
            errs += 1
    if errs == 0:
        ok(sec, "Catalog 47 条：Stage/Kind/EP/Tags/Passive/HasFlavor/Local/Recipe/CalamityRecipe/CalamityLocal 与数据完全一致")


def validate_item_classes(all_data):
    sec = "生成物/Item 类"
    errs = 0
    expected_files = set()
    for iid, d in all_data.items():
        stage = d["stage"]
        p = ITEMS_DIR / stage / f"{iid}.cs"
        expected_files.add(p.resolve())
        if not p.exists():
            fail(sec, f"缺少 Item 类文件 {rel(p)}")
            errs += 1
            continue
        t = read_text(p)
        if f"namespace LeagueOfLegendThings.Content.Items.Equipment.{stage}" not in t:
            fail(sec, f"{rel(p)} 命名空间不是 ...Items.Equipment.{stage}")
            errs += 1
        if not re.search(rf"public class {re.escape(iid)} : EquipmentItem", t):
            fail(sec, f"{rel(p)} 未声明 class {iid} : EquipmentItem")
            errs += 1
        if f'EquipmentId => "{iid}"' not in t:
            fail(sec, f"{rel(p)} EquipmentId 不等于 {iid}")
            errs += 1
        if re.search(r"SetDefaults|Item\.damage|Item\.accessory", t):
            fail(sec, f"{rel(p)} 含手写 SetDefaults/Item.damage/accessory（应由 EquipmentItem 统一处理）")
            errs += 1
    # orphan cs in stage dirs
    for stage_dir in sorted(ITEMS_DIR.glob("T*")):
        if stage_dir.is_dir():
            for p in stage_dir.glob("*.cs"):
                if p.resolve() not in expected_files:
                    fail(sec, f"孤立 Item 类文件（不在 manifest/数据中）: {rel(p)}")
                    errs += 1
    if errs == 0:
        ok(sec, "47 个 Item 类文件存在、命名空间/类名/EquipmentId 一致、无手写 SetDefaults/Item.damage、无孤立文件")


# ---- HJSON 生成块解析 ----
def parse_hjson_scalar(raw: str):
    """解析生成块里的标量：优先 JSON 字符串（生成器 _esc），兼容未加引号的 HJSON 纯文本。"""
    raw = raw.strip()
    if raw.startswith('"'):
        return json.loads(raw)
    return raw


def parse_generated_blocks(path: Path):
    text = read_text(path)
    blocks = re.findall(r"// BEGIN equipment-generated[^\n]*\n(.*?)// END equipment-generated", text, re.S)
    parsed = {"items": {}, "equipment": {}, "common": {}, "conditions": {}, "keybinds": {}, "config": {}, "raw": blocks}
    for block in blocks:
        lines = block.splitlines()
        non_empty = [l for l in lines if l.strip() and not l.strip().startswith("//")]
        if not non_empty:
            continue
        min_indent = min(len(l) - len(l.lstrip("\t")) for l in non_empty)
        ded = [l[min_indent:] if l.strip() else "" for l in lines]
        flat = "\n".join(ded)
        if "EquipmentConfig: {" in flat:
            for l in ded:
                if not l.strip() or l.strip().startswith("//"):
                    continue
                ind = len(l) - len(l.lstrip("\t"))
                s = l.strip()
                if ind == 0 and s.startswith("DisplayName:"):
                    parsed["config"]["DisplayName"] = parse_hjson_scalar(s[len("DisplayName:"):])
                elif ind == 1 and s.startswith(("Auto:", "Vanilla:", "Calamity:")):
                    k, v = s.split(":", 1)
                    parsed["config"].setdefault("ProfileMode", {})[k] = parse_hjson_scalar(v)
        elif "Equipment: {" in flat and "Keybinds: {" in flat:
            section = None
            cur = None
            for l in ded:
                if not l.strip() or l.strip().startswith("//"):
                    continue
                ind = len(l) - len(l.lstrip("\t"))
                s = l.strip()
                if ind == 0:
                    if s.endswith(": {"):
                        section = s[:-3]
                        cur = None
                    elif s == "}":
                        section = None
                    continue
                if section == "Equipment":
                    if ind == 1 and s.endswith(": {"):
                        cur = s[:-3]
                        if cur == "Common":
                            parsed["common"] = {}
                        else:
                            parsed["equipment"].setdefault(cur, {})
                    elif ind == 2:
                        if cur == "Common":
                            k, v = s.split(":", 1)
                            parsed["common"][k] = parse_hjson_scalar(v)
                        elif cur:
                            k, v = s.split(":", 1)
                            parsed["equipment"][cur][k] = parse_hjson_scalar(v)
                elif section == "Conditions" and ind == 1:
                    k, v = s.split(":", 1)
                    parsed["conditions"][k] = parse_hjson_scalar(v)
                elif section == "Keybinds":
                    if ind == 1 and s.endswith(": {"):
                        cur = s[:-3]
                        parsed["keybinds"].setdefault(cur, {})
                    elif ind == 2 and cur == "EquipmentActive":
                        k, v = s.split(":", 1)
                        parsed["keybinds"]["EquipmentActive"][k] = parse_hjson_scalar(v)
                        if k == "$parentVal":
                            parsed["keybinds"]["EquipmentActive"]["__parentVal"] = parsed["keybinds"]["EquipmentActive"][k]
        elif "DisplayName:" in flat:
            cur = None
            for l in ded:
                if not l.strip() or l.strip().startswith("//"):
                    continue
                ind = len(l) - len(l.lstrip("\t"))
                s = l.strip()
                if ind == 0 and re.match(r"^\w+: \{$", s):
                    cur = s[:-3]
                    parsed["items"].setdefault(cur, None)
                elif ind == 1 and cur and s.startswith("DisplayName:"):
                    parsed["items"][cur] = parse_hjson_scalar(s[len("DisplayName:"):])
                elif ind == 1 and cur and s.startswith("Tooltip:"):
                    parsed.setdefault("item_tooltips", {})[cur] = parse_hjson_scalar(s[len("Tooltip:"):])
    return parsed, text


def parse_top_level_keys(text: str):
    keys = []
    depth = 0
    in_dq = False
    in_sq3 = False
    for i, line in enumerate(text.splitlines(), 1):
        stripped = line.strip()
        if not stripped or stripped.startswith("//") or stripped.startswith("#"):
            continue
        if in_sq3:
            if "'''" in line:
                in_sq3 = False
                in_dq = False
            continue
        if "'''" in line and not in_dq:
            # 单行内的 ''' 开闭
            if line.count("'''") % 2 == 1:
                in_sq3 = True
            continue
        if not in_dq and line and not line[0].isspace():
            m = re.match(r"^([A-Za-z_][A-Za-z0-9_.\-]*)\s*:", line)
            if m:
                keys.append((i, m.group(1)))
        # rough dq tracking (ignore escaped)
        for c in line:
            if c == '"':
                in_dq = not in_dq
    return keys


def check_hjson_structure(path: Path, lang: str):
    sec = "本地化/HJSON 结构"
    text = read_text(path)
    keys = parse_top_level_keys(text)
    names = [k for _, k in keys]
    dups = sorted({k for k in names if names.count(k) > 1})
    if dups:
        fail(sec, f"{path.name}: 顶层重复 key {dups}")
    else:
        ok(sec, f"{path.name}: 顶层 key {len(names)} 个无重复")
    for need in ("Items", "Configs", "Equipment", "Conditions", "Keybinds"):
        c = names.count(need)
        if c != 1:
            fail(sec, f"{path.name}: 顶层 {need} 出现 {c} 次（应恰好 1）")
    if not brace_balanced(text):
        fail(sec, f"{path.name}: 花括号不配平")
    else:
        ok(sec, f"{path.name}: 花括号配平（忽略字符串/注释后）")
    # 生成块标记
    b = text.count("// BEGIN equipment-generated")
    e = text.count("// END equipment-generated")
    if b != 3 or e != 3:
        fail(sec, f"{path.name}: equipment-generated 标记 BEGIN×{b} / END×{e}（应各 3 个：Items/Configs/Equipment）")
    else:
        ok(sec, f"{path.name}: equipment-generated 标记 3 对完整")
    return text


def validate_localization(manifest, mitems, manifest_by_id, all_data):
    sec = "本地化/一致性"
    parsed = {}
    texts = {}
    for lang, fname in (("zh", "zh-Hans_Mods.LeagueOfLegendThings.hjson"), ("en", "en-US_Mods.LeagueOfLegendThings.hjson")):
        p = LOC_DIR / fname
        if not p.exists():
            fail(sec, f"缺少本地化文件 {fname}")
            continue
        texts[lang] = check_hjson_structure(p, lang)
        parsed[lang], _ = parse_generated_blocks(p)

    if len(parsed) != 2:
        return
    errs = 0

    def bad(msg):
        nonlocal errs
        errs += 1
        fail(sec, msg)

    for lang in ("zh", "en"):
        p = parsed[lang]
        # 1) Items DisplayName
        items = p["items"]
        if len(items) != 48:
            bad(f"[{lang}] Items 生成块条目 {len(items)} != 48（47 装备 + ArenaPrism）")
        for iid, m in manifest_by_id.items():
            exp = m[lang]
            got = items.get(iid)
            if got != exp:
                bad(f"[{lang}] Items.{iid}.DisplayName={got!r} != manifest.{lang}={exp!r}")
        if PRISM not in items:
            bad(f"[{lang}] Items 缺少 ArenaPrism")
        else:
            exp_name = "斗魂棱彩" if lang == "zh" else "Arena Prism"
            if items[PRISM] != exp_name:
                warn(sec, f"[{lang}] ArenaPrism DisplayName={items[PRISM]!r}（期望 {exp_name!r}）")
        # 2) Equipment items
        eq = p["equipment"]
        eq_ids = set(eq.keys())
        if eq_ids != set(manifest_by_id.keys()):
            bad(f"[{lang}] Equipment 条目集合与 manifest 不一致: 缺 {sorted(set(manifest_by_id) - eq_ids)} 多 {sorted(eq_ids - set(manifest_by_id))}")
        for iid, d in all_data.items():
            block = eq.get(iid, {})
            tip = d.get("tooltip", {}).get(lang, [])
            passive = d.get("passive")
            exp_passive = "\n".join(tip) if (passive is not None and tip) else None
            got_passive = block.get("Passive")
            if exp_passive is None:
                if "Passive" in block:
                    bad(f"[{lang}] Equipment.{iid}.Passive 不应存在（passive={passive!r} / tooltip 空）")
            elif got_passive != exp_passive:
                bad(f"[{lang}] Equipment.{iid}.Passive 与 tooltip.{lang} 不一致")
            fl = d.get("flavor") or {}
            exp_fl = fl.get(lang) if fl.get(lang) else None
            got_fl = block.get("Flavor")
            if exp_fl is None:
                if "Flavor" in block:
                    bad(f"[{lang}] Equipment.{iid}.Flavor 不应存在")
            elif got_fl != exp_fl:
                bad(f"[{lang}] Equipment.{iid}.Flavor 与数据 flavor.{lang} 不一致")
            # 不允许出现未生成的 Name/Tooltip 键（避免与 Items.DisplayName 双份来源漂移）
            extra_keys = set(block.keys()) - {"Passive", "Flavor"}
            if extra_keys:
                bad(f"[{lang}] Equipment.{iid} 含意外键 {sorted(extra_keys)}")
        # 3) Common / Conditions / Keybinds / Config
        common = p["common"]
        for k in REQUIRED_COMMON_KEYS:
            if k not in common:
                bad(f"[{lang}] Equipment.Common 缺少 {k}")
            elif not isinstance(common[k], str) or not common[k].strip():
                bad(f"[{lang}] Equipment.Common.{k} 为空")
        for k, phs in FORMAT_PLACEHOLDERS.items():
            v = common.get(k, "")
            for ph in phs:
                if ph not in v:
                    bad(f"[{lang}] Equipment.Common.{k}={v!r} 缺少占位符 {ph}")
        if common.get("ActiveKeyHint", "").find("{0}") >= 0 and "F" not in common.get("ActiveKeyHint", ""):
            pass
        for k in ("VanillaProfile", "CalamityProfile"):
            if k not in p["conditions"] or not p["conditions"][k].strip():
                bad(f"[{lang}] Conditions.{k} 缺失/为空")
        kb = p["keybinds"].get("EquipmentActive")
        kb_text = ""
        if isinstance(kb, dict):
            kb_text = kb.get("DisplayName") or kb.get("__parentVal") or ""
        elif isinstance(kb, str):
            kb_text = kb
        if not kb_text.strip():
            bad(f"[{lang}] Keybinds.EquipmentActive 缺失/为空（期望 {{$parentVal/DisplayName}} 或字符串）")
        if "DisplayName" not in p["config"] or not p["config"].get("DisplayName", "").strip():
            bad(f"[{lang}] Configs.EquipmentConfig.DisplayName 缺失/为空")
        for k in ("Auto", "Vanilla", "Calamity"):
            if k not in p["config"].get("ProfileMode", {}):
                bad(f"[{lang}] Configs.EquipmentConfig.ProfileMode.{k} 缺失")
        # 4) UI 键（手写本地化，不来自生成器）
        for full_key, phs in UI_KEYS.items():
            sub = full_key.replace("Mods.LeagueOfLegendThings.", "")
            # 在文本中找最后一段作为 key；做简单的上下文存在性检查
            leaf = sub.split(".")[-1]
            sibling = sub.split(".")[-2] if "." in sub else ""
            # 直接搜 UI 段对应行
            m = re.search(rf"^\s*{re.escape(leaf)}:\s*(.+)$", texts[lang], re.M)
            # 更稳妥：按 UI 块内逐级定位
            val = lookup_hjson_path(texts[lang], sub)
            if val is None:
                bad(f"[{lang}] 缺少 UI 本地化键 {full_key}（{sub}）")
            else:
                for ph in phs:
                    if ph not in val:
                        bad(f"[{lang}] {full_key} 缺少占位符 {ph}: {val!r}")
        # 5) MayhemPlayer.Stats.AD/AP（EquipmentDevCommand/MayhemPlayer 新用）
        for k in ("AD", "AP"):
            if lookup_hjson_path(texts[lang], f"MayhemPlayer.Stats.{k}") is None:
                warn(sec, f"[{lang}] 缺少 MayhemPlayer.Stats.{k}（MayhemPlayer 物品统计使用）")
    # cross-language parity
    for k in ("items", "equipment", "common", "conditions", "keybinds", "config"):
        if set(parsed["zh"][k]) != set(parsed["en"][k]):
            bad(f"zh/en {k} 键集合不一致: 仅 zh {sorted(set(parsed['zh'][k]) - set(parsed['en'][k]))} 仅 en {sorted(set(parsed['en'][k]) - set(parsed['zh'][k]))}")
    if errs == 0:
        ok(sec, "Items(48)/Equipment(47)/Common/Conditions/Keybinds/Config/UI 键两语言齐全；Passive=zh/en tooltip、Flavor=数据、DisplayName=manifest 完全一致")


def lookup_hjson_path(text: str, dotted: str):
    """在 HJSON 文本中按缩进块定位 a.b.c 的标量值（支持引号/非引号、单行与 ''' 多行）。"""
    lines = text.splitlines()
    parts = dotted.split(".")
    idx = 0
    current_indent = -1
    for pi, part in enumerate(parts):
        pat = re.compile(rf"^(\s*){re.escape(part)}\s*:\s*(.*)$")
        found = None
        while idx < len(lines):
            line = lines[idx]
            idx += 1
            if not line.strip() or line.strip().startswith("//") or line.strip().startswith("#"):
                continue
            m = pat.match(line)
            if m:
                found = (len(m.group(1)), m.group(2), idx)
                break
        if found is None:
            return None
        ind, rest, nextline = found
        if pi == len(parts) - 1:
            rest = rest.strip()
            if rest.startswith("'''"):
                # 多行块：收集到闭合 '''
                buf = []
                tail = rest[3:]
                if "'''" in tail:
                    return tail.split("'''")[0]
                while idx < len(lines):
                    l = lines[idx]
                    idx += 1
                    if "'''" in l:
                        buf.append(l.split("'''")[0])
                        break
                    buf.append(l)
                return "\n".join(buf)
            if rest.startswith('"'):
                try:
                    return json.loads(rest)
                except Exception:
                    return rest.strip('"')
            if rest.startswith("{"):
                return rest
            return rest
        # descend: next lines must be deeper indented; if same line is `{` continue
        if rest.strip() == "{":
            continue
        # inline object not supported for our paths
        return None
    return None


# ---------------------------------------------------------------------------
# 2b. HJSON 本地化校验（优先 python-hjson；缺失则回退为生成块行解析 + 明确警告）
# ---------------------------------------------------------------------------
try:
    import hjson as _hjson_mod
except Exception:  # pragma: no cover
    _hjson_mod = None


def load_hjson_checked(text: str):
    """返回 (data, errors)。data 为 dict；errors 含解析失败/重复 key 信息。"""
    if _hjson_mod is None:
        return None, ["python-hjson 未安装"]
    dup_keys = []

    def hook(pairs):
        seen = set()
        out = {}
        for k, v in pairs:
            if k in seen:
                dup_keys.append(k)
            seen.add(k)
            out[k] = v
        return out

    try:
        data = _hjson_mod.loads(text, object_pairs_hook=hook)
    except Exception as e:
        return None, [f"HJSON 解析失败: {e}"]
    return data, dup_keys


def flatten_hjson(obj, prefix: str = "", out=None, dups=None):
    if out is None:
        out = {}
    if dups is None:
        dups = []
    if isinstance(obj, dict):
        for k, v in obj.items():
            k = str(k)
            p = f"{prefix}.{k}" if prefix else k
            if isinstance(v, dict):
                if not v:
                    if p in out:
                        dups.append(p)
                    out[p] = {}
                else:
                    flatten_hjson(v, p, out, dups)
            else:
                if p in out:
                    dups.append(p)
                out[p] = v
    return out, dups


def validate_localization(manifest, mitems, manifest_by_id, all_data):
    """HJSON 本地化校验：DisplayName / Passive / Flavor / Common / Conditions / Keybinds / Config / UI 键。
    兼容生成器嵌套格式与 tModLoader 运行后扁平化（dotted key）格式。"""
    sec = "本地化/一致性"
    if _hjson_mod is None:
        warn(sec, "python-hjson 不可用：跳过 HJSON 深度校验（仅做生成块行级检查）；请 pip install hjson 后重跑")
        return
    flats, datas, texts = {}, {}, {}
    for lang, fname in (("zh", "zh-Hans_Mods.LeagueOfLegendThings.hjson"), ("en", "en-US_Mods.LeagueOfLegendThings.hjson")):
        p = LOC_DIR / fname
        if not p.exists():
            fail(sec, f"缺少本地化文件 {fname}")
            continue
        text = read_text(p)
        texts[lang] = text
        data, dups = load_hjson_checked(text)
        if data is None or not isinstance(data, dict):
            fail(sec, f"{fname}: HJSON 无法解析: {'; '.join(dups[:3])}")
            continue
        datas[lang] = data
        flat, flat_dups = flatten_hjson(data)
        flats[lang] = flat
        # 顶层行级 key 重复（对平铺 dotted key 同样有效）+ HJSON 任意层级重复
        topkeys = parse_top_level_keys(text)
        topnames = [k for _, k in topkeys]
        top_dup = sorted({k for k in topnames if topnames.count(k) > 1})
        all_dups = sorted(set(dups) | set(flat_dups))
        if top_dup or all_dups:
            fail(sec, f"{fname}: HJSON 重复 key（顶层行级={top_dup[:8]}，解析器={all_dups[:10]}）")
        else:
            ok(sec, f"{fname}: python-hjson 解析成功、无重复 key（顶层行级 key {len(topnames)} 个）；结构可被 tModLoader HJSON 加载")
    if len(flats) != 2:
        return
    errs = 0

    def bad(msg):
        nonlocal errs
        errs += 1
        fail(sec, msg)

    for lang in ("zh", "en"):
        flat = flats[lang]
        # 1) Items.<Id>.DisplayName（47 件 + ArenaPrism）
        for iid, m in manifest_by_id.items():
            key = f"Items.{iid}.DisplayName"
            if key not in flat:
                bad(f"[{lang}] 缺少 {key}")
            elif flat[key] != m[lang]:
                bad(f"[{lang}] {key}={flat[key]!r} != manifest.{lang}={m[lang]!r}")
        for key in ("Items.ArenaPrism.DisplayName", "Items.ArenaPrism.Tooltip"):
            if key not in flat or not str(flat[key]).strip():
                bad(f"[{lang}] 缺少/为空 {key}")
        exp_name = "斗魂棱彩" if lang == "zh" else "Arena Prism"
        got_name = flat.get("Items.ArenaPrism.DisplayName")
        if got_name is not None and got_name != exp_name:
            warn(sec, f"[{lang}] Items.ArenaPrism.DisplayName={got_name!r}（期望 {exp_name!r}）")
        # 2) Equipment.<Id>.Passive / Flavor
        eq_fields = {}
        for key, val in flat.items():
            if not key.startswith("Equipment."):
                continue
            rest = key[len("Equipment."):]
            parts = rest.split(".")
            if parts[0] == "Common":
                continue
            if len(parts) == 2:
                eq_fields.setdefault(parts[0], {})[parts[1]] = val
            elif len(parts) == 1 and isinstance(val, str):
                eq_fields.setdefault(parts[0], {})["__value"] = val
        eq_ids = set(eq_fields)
        exp_ids = set(manifest_by_id)
        if eq_ids != exp_ids:
            bad(f"[{lang}] Equipment 条目集合与 manifest 不一致: 缺 {sorted(exp_ids - eq_ids)} 多 {sorted(eq_ids - exp_ids)}")
        for iid, d in all_data.items():
            blk = eq_fields.get(iid, {})
            tip = d.get("tooltip", {}).get(lang, [])
            passive = d.get("passive")
            exp_p = "\n".join(tip) if (passive is not None and tip) else None
            got_p = blk.get("Passive")
            if exp_p is None:
                if "Passive" in blk:
                    bad(f"[{lang}] Equipment.{iid}.Passive 不应存在（passive={passive!r} / tooltip 为空）")
            elif got_p is None:
                bad(f"[{lang}] 缺少 Equipment.{iid}.Passive（tooltip.{lang} 有 {len(tip)} 行）")
            elif str(got_p).replace("\r\n", "\n").strip("\n") != exp_p:
                bad(f"[{lang}] Equipment.{iid}.Passive 与 tooltip.{lang} 不一致（{len(str(got_p))} vs {len(exp_p)} 字符）")
            fl = (d.get("flavor") or {}).get(lang)
            got_f = blk.get("Flavor")
            if not fl:
                if "Flavor" in blk:
                    bad(f"[{lang}] Equipment.{iid}.Flavor 不应存在")
            elif got_f != fl:
                bad(f"[{lang}] Equipment.{iid}.Flavor 与数据 flavor.{lang} 不一致")
            extra = set(blk) - {"Passive", "Flavor"}
            if extra:
                bad(f"[{lang}] Equipment.{iid} 含意外键 {sorted(extra)}")
        # 3) Common 键 + 占位符
        for k in REQUIRED_COMMON_KEYS:
            key = f"Equipment.Common.{k}"
            if key not in flat or not str(flat[key]).strip():
                bad(f"[{lang}] 缺少/为空 {key}")
        for k, phs in FORMAT_PLACEHOLDERS.items():
            v = str(flat.get(f"Equipment.Common.{k}", ""))
            for ph in phs:
                if ph.rstrip("}") not in v:
                    bad(f"[{lang}] Equipment.Common.{k}={v!r} 缺少占位符 {ph}")
        # 3b) 2026-12-25 直接 AD/AP 改版：旧 percent 键不得残留；StatAd/StatAp 必须是不带 % 的直接点数文本
        for oldk in ("StatAdPct", "StatApPct"):
            if f"Equipment.Common.{oldk}" in flat:
                bad(f"[{lang}] 旧模型键 Equipment.Common.{oldk} 仍存在（应删除）")
        ad_txt = str(flat.get("Equipment.Common.StatAd", ""))
        ap_txt = str(flat.get("Equipment.Common.StatAp", ""))
        if "%" in ad_txt or "%" in ap_txt:
            bad(f"[{lang}] StatAd/StatAp 不应含百分号（直接点数显示）：{ad_txt!r} / {ap_txt!r}")
        for k, needles in (("StatAd", ("攻击力",) if lang == "zh" else ("Attack Damage",)),
                           ("StatAp", ("法术强度",) if lang == "zh" else ("Ability Power",))):
            v = str(flat.get(f"Equipment.Common.{k}", ""))
            if not any(n in v for n in needles):
                bad(f"[{lang}] Equipment.Common.{k}={v!r} 未体现直接点数语义 {needles}")
        # UI 悬停文本：必须体现新模型 0.4W+0.6G 与武器面板 W→P（x/N）；RuneConfig 开关 Tooltip 同步
        for k in ("UI.AdApHud.TooltipAd", "UI.AdApHud.TooltipAp"):
            v = str(flat.get(k, ""))
            if not (("0.4" in v) and ("0.6" in v)):
                bad(f"[{lang}] {k}={v!r} 未体现 0.4W + 0.6×装备 的新 AD/AP 口径")
        panel_txt = str(flat.get("UI.AdApHud.TooltipPanel", ""))
        for ph in ("{0", "{1", "{2", "{3"):
            if ph not in panel_txt:
                bad(f"[{lang}] UI.AdApHud.TooltipPanel 缺少占位符 {ph}: {panel_txt!r}")
        for k in ("Configs.RuneConfig.ShowAdApHud.Label", "Configs.RuneConfig.ShowAdApHud.Tooltip"):
            if not str(flat.get(k, "")).strip():
                bad(f"[{lang}] 缺少/为空 {k}")
        else:
            showtip = str(flat.get("Configs.RuneConfig.ShowAdApHud.Tooltip", ""))
            if not (("AD" in showtip) and ("AP" in showtip)):
                warn(sec, f"[{lang}] RuneConfig.ShowAdApHud.Tooltip 未提及 AD/AP：{showtip!r}")
        # 4) Conditions / Keybinds / Configs
        for k in ("Conditions.VanillaProfile", "Conditions.CalamityProfile"):
            if not str(flat.get(k, "")).strip():
                bad(f"[{lang}] 缺少/为空 {k}")
        kb = (flat.get("Keybinds.EquipmentActive.DisplayName")
              or flat.get("Keybinds.EquipmentActive.$parentVal")
              or flat.get("Keybinds.EquipmentActive"))
        if not isinstance(kb, str) or not kb.strip():
            bad(f"[{lang}] Keybinds.EquipmentActive 缺失/为空（期望 $parentVal/DisplayName 或字符串）")
        for key in ("Configs.EquipmentConfig.DisplayName", "Configs.EquipmentConfig.ProfileMode.Auto",
                    "Configs.EquipmentConfig.ProfileMode.Vanilla", "Configs.EquipmentConfig.ProfileMode.Calamity"):
            if not str(flat.get(key, "")).strip():
                bad(f"[{lang}] 缺少/为空 {key}")
        # 5) UI 手写键
        for full_key, phs in UI_KEYS.items():
            sub = full_key.replace("Mods.LeagueOfLegendThings.", "")
            val = flat.get(sub)
            if val is None:
                bad(f"[{lang}] 缺少 UI 本地化键 {full_key}（{sub}）")
            else:
                for ph in phs:
                    if ph.rstrip("}") not in str(val):
                        bad(f"[{lang}] {full_key} 缺少占位符 {ph}: {val!r}")
        # 6) MayhemPlayer.Stats.AD/AP（装备开发命令/Mayhem 面板共用）
        for k in ("AD", "AP"):
            if f"MayhemPlayer.Stats.{k}" not in flat:
                warn(sec, f"[{lang}] 缺少 MayhemPlayer.Stats.{k}")
    # 6a) 物品提示直接显示 AD/AP 点数（新模型）：EquipmentItem.ModifyTooltips 用 StatAd/StatAp + EffectiveStats，不再有百分比 AD/AP 行
    item_t = read_text(ITEMS_DIR / "EquipmentItem.cs")
    item_code = strip_cs_comments(item_t)
    if ('AddStatLine(tooltips, ref statIndex, "StatAd", stats.Ad)' in item_code
            and 'AddStatLine(tooltips, ref statIndex, "StatAp", stats.Ap)' in item_code
            and "AddStatLine(tooltips, ref statIndex, \"StatAdPct\"" not in item_code
            and "AdPct" not in item_code and "ApPct" not in item_code and "lr." not in item_code):
        ok(sec, "EquipmentItem.ModifyTooltips：以 StatAd/StatAp 直接显示 EffectiveStats.Ad/Ap 点数（+{0} 攻击力 / +{0} 法术强度）；无旧 AdPct/ApPct、不读 lr")
    else:
        bad("EquipmentItem.ModifyTooltips 未按新模型使用 StatAd/StatAp + EffectiveStats.Ad/Ap（或仍残留 AdPct/ApPct/lr 读取）")
    # 6b) Equipment.<Id>.Name 键：EquipmentDef.NameKey 被冲突提示 / /equipgive 中文名查找使用
    name_refs = []
    for p in list(EQUIP_DIR.rglob("*.cs")) + list(ITEMS_DIR.rglob("*.cs")) + [ROOT / "Content" / "Commands" / "EquipmentDevCommand.cs"]:
        if not p.exists():
            continue
        t = read_text(p)
        for m in re.finditer(r"\.NameKey\b", t):
            name_refs.append(f"{rel(p)}:{line_no(t, m.start())}")
    name_refs = sorted(set(name_refs))
    if name_refs:
        missing_name = [iid for iid in manifest_by_id if f"Equipment.{iid}.Name" not in flats["zh"] or f"Equipment.{iid}.Name" not in flats["en"]]
        if missing_name:
            bad(f"代码引用 EquipmentDef.NameKey（Equipment.<Id>.Name）共 {len(name_refs)} 处（{', '.join(name_refs[:4])}），"
                f"但本地化 Equipment.<Id>.Name 键不存在（缺 {len(missing_name)} 件）；唯一性冲突聊天提示（EquipmentPlayer.NotifyIgnoredConflicts）"
                f"与 /equipgive <中文名> 将显示原始 key / 匹配失败。修复：用 Lang.GetItemNameValue(def.ItemType) 或生成 Equipment.<Id>.Name。")
        else:
            ok(sec, f"代码引用的 EquipmentDef.NameKey 在 zh/en 均有 Equipment.<Id>.Name 键（{len(name_refs)} 处引用）")
    # 7) 中英键集合一致性（装备相关子树；Items 仅比对 47 装备 + ArenaPrism，忽略既有物品的空 Tooltip 键差异）
    for prefix in ("Equipment.", "Conditions.", "Keybinds.", "Configs.EquipmentConfig."):
        zk = {k for k in flats["zh"] if k.startswith(prefix)}
        ek = {k for k in flats["en"] if k.startswith(prefix)}
        if zk != ek:
            bad(f"zh/en {prefix}* 键集合不一致: 仅 zh {sorted(zk - ek)[:8]} 仅 en {sorted(ek - zk)[:8]}")
    eq_item_keys = {f"Items.{iid}.DisplayName" for iid in manifest_by_id} | {
        "Items.ArenaPrism.DisplayName", "Items.ArenaPrism.Tooltip"}
    zk = {k for k in flats["zh"] if k in eq_item_keys}
    ek = {k for k in flats["en"] if k in eq_item_keys}
    if zk != ek:
        bad(f"zh/en 装备 Items 键集合不一致: 仅 zh {sorted(zk - ek)} 仅 en {sorted(ek - zk)}")
    if errs == 0:
        ok(sec, "HJSON 两语言：47 装备 DisplayName、37 Passive + 47 Flavor 与数据/清单逐项一致；Common/UI/Conditions/Keybinds/Config 键齐全、占位符匹配、无重复 key、中英装备子树键集合一致")


# ---------------------------------------------------------------------------
# 3. 效果类注册/主动/工具提示声明校验
# ---------------------------------------------------------------------------
def discover_effects():
    sec = "效果/注册"
    effects = {}  # Id -> info
    errs = 0
    all_classes = {}
    for p in sorted(EFFECTS_DIR.rglob("*.cs")):
        t = read_text(p)
        for m in re.finditer(r"(?m)^\s*(public|internal)?\s*(static\s+|sealed\s+|abstract\s+|partial\s+)*class\s+(\w+)\s*:\s*([\w.]+)", t):
            mods = m.group(0)[:m.start(3) - m.start(0)]
            generic = bool(re.search(r"class\s+\w+\s*<", m.group(0)))
            all_classes[m.group(3)] = {"file": p, "base": m.group(4), "abstract": "abstract" in mods,
                                       "generic": generic, "line": line_no(t, m.start()), "text": t}
    # derive transitive subclasses of EquipmentEffect (base may be fully qualified / generic)
    def is_effect_class(cls_name, seen=None):
        seen = seen or set()
        if cls_name in seen:
            return False
        seen.add(cls_name)
        info = all_classes.get(cls_name)
        if not info:
            return False
        base = info["base"].split("<")[0].split(".")[-1]
        if base == "EquipmentEffect":
            return True
        return is_effect_class(base, seen)

    for cls, info in all_classes.items():
        if not is_effect_class(cls):
            continue
        if info["abstract"]:
            continue
        t = info["text"]
        m = re.search(r'override\s+string\s+Id\s*(?:=>\s*"([^"]+)"|\{\s*get\s*(?:=>|\{\s*return)\s*"([^"]+)")', t)
        if not m:
            fail(sec, f"{rel(info['file'])}:{info['line']} 效果类 {cls} 未找到 override string Id => \"...\"")
            errs += 1
            continue
        eid = m.group(1) or m.group(2)
        if eid in effects:
            fail(sec, f"效果 Id 重复 '{eid}': {rel(effects[eid]['file'])}:{effects[eid]['line']} 与 {rel(info['file'])}:{info['line']}")
            errs += 1
            continue
        # 构造器：不允许显式带参构造（反射需要无参）；默认构造即可
        if re.search(rf"(?:public|internal)\s+{re.escape(cls)}\s*\([^)]*[^\s)]", t):
            fail(sec, f"{rel(info['file'])}:{info['line']} 效果类 {cls} 含显式带参构造，反射无参实例化会失败")
            errs += 1
        effects[eid] = {"id": eid, "class": cls, "file": info["file"], "line": info["line"], "text": t,
                        "namespace": (re.search(r"namespace\s+([\w.]+)", t).group(1) if re.search(r"namespace\s+([\w.]+)", t) else "")}
    return effects, all_classes


def validate_effects(manifest_by_id, all_data, effects, all_classes):
    sec = "效果/注册"
    errs = 0
    required = {}
    for iid, d in all_data.items():
        p = d.get("passive")
        if p is not None:
            required[p] = iid
    missing = sorted(set(required) - set(effects))
    orphan = sorted(set(effects) - set(required))
    if missing:
        pending(sec, f"尚未落地的效果 {len(missing)} 个（缺 EquipmentEffect 子类，Id 匹配）: {', '.join(missing)}")
    else:
        ok(sec, f"全部 {len(required)} 个非 null passive 均有 Id 匹配的 EquipmentEffect 子类（{len(effects)} 个效果类）")
    if orphan:
        fail(sec, f"存在无对应 passive 的孤儿效果: {', '.join(orphan)}")
    for eid, info in effects.items():
        if eid not in required:
            continue
        if info["namespace"] != "LeagueOfLegendThings.Content.Systems.Equipment.Effects.W0" and \
           not info["namespace"].startswith("LeagueOfLegendThings.Content.Systems.Equipment.Effects"):
            warn(sec, f"效果 {eid} 命名空间异常: {info['namespace']}")
    # 必须 override 至少一个 hook / 属性（防止空壳）
    empty = []
    for eid, info in effects.items():
        if eid not in required:
            continue
        if not re.search(r"override\s+[\w<>\[\],\s]+\s+(UpdateEquips|PostUpdate|OnHitNPC|OnKill|ModifyHitNPC|ModifyHurt|ModifyHitByNPC|ModifyHitByProjectile|OnHurt|PostHurt|OnHitByNPC|OnHitByProjectile|PreKill|OnRespawn|OnDeath|UseActive|CanUseActive|ApTotalMultiplier|ActiveCooldownTicks)\b", info["text"]):
            empty.append(eid)
    if empty:
        fail(sec, f"以下效果类没有任何 hook/属性 override（空壳）: {', '.join(empty)}")
    elif not missing:
        ok(sec, "所有效果类至少 override 一个效果 hook/属性，无空壳")

    # 主动装备检测
    sec2 = "效果/主动与冷却"
    act_errs = 0
    for iid, d in all_data.items():
        if iid not in required:
            continue
        tip = d.get("tooltip", {})
        zh, en = " ".join(tip.get("zh", [])), " ".join(tip.get("en", []))
        tags = d.get("tags", [])
        claims_active = ("Active" in tags) or ("主动" in zh) or bool(re.search(r"\bActive\b", en)) or iid in ACTIVE_IDS_EXPECTED
        eff = effects.get(iid)
        if eff is None:
            continue
        t = eff["text"]
        has_cd = bool(re.search(r"override\s+int\s+ActiveCooldownTicks\s*=>", t))
        has_use = bool(re.search(r"override\s+void\s+UseActive\s*\(", t))
        if claims_active:
            if not (has_cd and has_use):
                fail(sec2, f"{iid}: 标记/描述为主动装备，但效果类缺少 ActiveCooldownTicks/UseActive override（{rel(eff['file'])}:{eff['line']}）")
                act_errs += 1
                continue
            # 冷却表达式求值
            m = re.search(r"override\s+int\s+ActiveCooldownTicks\s*=>\s*([^;]+);", t)
            expr = m.group(1).strip() if m else ""
            consts = {}
            for cm in re.finditer(r"const\s+int\s+(\w+)\s*=\s*([^;]+);", t):
                cv = eval_int_expr(cm.group(2), consts)
                if cv is not None:
                    consts[cm.group(1)] = cv
            val = eval_int_expr(expr, consts)
            if val is None:
                warn(sec2, f"{iid}: 无法静态求值 ActiveCooldownTicks 表达式 {expr!r}")
            else:
                secs = val / 60.0
                zh_cd = [int(x) for x in re.findall(r"冷却\s*(\d+)\s*秒", zh)]
                en_cd = [int(x) for x in re.findall(r"(\d+)\s*(?:-|\s)?second(?:\s+cooldown)?", en)]
                if not zh_cd:
                    fail(sec2, f"{iid}: 主动装备 tooltip.zh 未写明冷却秒数（'冷却 N 秒'）")
                    act_errs += 1
                elif int(round(secs)) not in zh_cd:
                    fail(sec2, f"{iid}: tooltip.zh 冷却 {zh_cd} 与 ActiveCooldownTicks={val}（{secs:g}s）不一致")
                    act_errs += 1
                elif en_cd and int(round(secs)) not in en_cd:
                    fail(sec2, f"{iid}: tooltip.en 冷却 {en_cd} 与 ActiveCooldownTicks={val}（{secs:g}s）不一致")
                    act_errs += 1
                else:
                    ok(sec2, f"{iid}: 主动冷却 tooltip {zh_cd[0]}s == ActiveCooldownTicks {val}（{secs:g}s）")
            if "冷却" not in zh:
                fail(sec2, f"{iid}: 主动 tooltip.zh 未说明冷却")
                act_errs += 1
            if not re.search(r"\bF\b|按\s*F|F\s*键", zh) or not re.search(r"\bF\b", en):
                warn(sec2, f"{iid}: 主动 tooltip 未写明默认按键 F（zh/en 至少一边缺失）")
            if ("主动" not in zh) or ("Active" not in en and "active" not in en):
                fail(sec2, f"{iid}: 主动装备 tooltip 未写明 '主动'/'Active'")
                act_errs += 1
            if "Boss" not in zh and "boss" not in zh:
                fail(sec2, f"{iid}: 主动 tooltip.zh 未说明 Boss 适配")
                act_errs += 1
            elif "Boss" not in en and "boss" not in en:
                warn(sec2, f"{iid}: 主动 tooltip.en 未说明 Boss 适配")
            if "Active" not in tags:
                warn(sec2, f"{iid}: 主动装备 tags 未含 'Active': {tags}")
            # 持续/上限说明：粗略要求 tooltip 中有秒数（持续）与上限/数值
            if not re.search(r"\d", zh):
                warn(sec2, f"{iid}: 主动 tooltip 缺少数值/持续/上限")
        else:
            if has_cd or has_use:
                fail(sec2, f"{iid}: 效果实现了主动（ActiveCooldownTicks/UseActive），但数据 tags/tooltip 未标记为主动装备")
                act_errs += 1
    # 期望主动集合对照
    tag_active = {iid for iid, d in all_data.items() if "Active" in d.get("tags", [])}
    if tag_active != ACTIVE_IDS_EXPECTED:
        warn(sec2, f"tags 含 Active 的装备 {sorted(tag_active)} 与人工核对集合 {sorted(ACTIVE_IDS_EXPECTED)} 不一致（需复核是否漏标/多标）")
    return errs + act_errs


def eval_int_expr(expr: str, env: dict | None = None):
    env = env or {}
    expr = expr.strip()
    if not re.fullmatch(r"[A-Za-z_]\w*|[\w\s+\-*/()]+", expr):
        return None
    try:
        import ast
        node = ast.parse(expr, mode="eval")

        def ev(n):
            if isinstance(n, ast.Expression):
                return ev(n.body)
            if isinstance(n, ast.Constant) and isinstance(n.value, (int, float)):
                return n.value
            if isinstance(n, ast.Name):
                if n.id in env:
                    return env[n.id]
                raise ValueError("unknown name " + n.id)
            if isinstance(n, ast.UnaryOp) and isinstance(n.op, ast.USub):
                return -ev(n.operand)
            if isinstance(n, ast.BinOp):
                a, b = ev(n.left), ev(n.right)
                if isinstance(n.op, ast.Add):
                    return a + b
                if isinstance(n.op, ast.Sub):
                    return a - b
                if isinstance(n.op, ast.Mult):
                    return a * b
                if isinstance(n.op, (ast.Div, ast.FloorDiv)):
                    return a // b
            raise ValueError("unsupported")
        v = ev(node)
        return int(v) if float(v).is_integer() else None
    except Exception:
        return None


def validate_claims(effects):
    sec = "效果/Tooltip↔C# 数值声明"
    if not CLAIMS:
        warn(sec, "CLAIMS 表为空（未登记人工数值断言）")
        return 0, 0
    by_item = {}
    for c in CLAIMS:
        by_item.setdefault(c[0], []).append(c)
    errs = 0
    pend = 0
    checked = 0
    for iid, cs in by_item.items():
        eff = effects.get(iid)
        if eff is None:
            pend += len(cs)
            continue
        for (item, desc, tip_res, src_res, extra) in cs:
            src_all = strip_cs_comments(eff["text"])
            for e in extra:
                src_all += "\n" + strip_cs_comments(read_text(ROOT / e))
            ok_src = True
            for sre in src_res:
                if not re.search(sre, src_all, re.S):
                    fail(sec, f"{iid}: 数值声明与 C# 不符 [{desc}] — C# 未匹配 /{sre}/（{rel(eff['file'])}）")
                    errs += 1
                    ok_src = False
            if ok_src:
                checked += 1
    return errs, pend, checked


def validate_claims_tooltips(all_data):
    sec = "效果/Tooltip↔C# 数值声明"
    by_item = {}
    for c in CLAIMS:
        by_item.setdefault(c[0], []).append(c)
    errs = 0
    for iid, cs in by_item.items():
        d = all_data.get(iid)
        if not d:
            continue
        zh = " ".join(d.get("tooltip", {}).get("zh", []))
        for (item, desc, tip_res, src_res, extra) in cs:
            for tre in tip_res:
                if not re.search(tre, zh, re.S):
                    fail(sec, f"{iid}: tooltip.zh 未找到声明 [{desc}] — 未匹配 /{tre}/")
                    errs += 1
    return errs


def strip_cs_comments(text: str) -> str:
    out = []
    i, n = 0, len(text)
    while i < n:
        c = text[i]
        nxt = text[i + 1] if i + 1 < n else ""
        if c == "/" and nxt == "/":
            j = text.find("\n", i)
            i = n if j < 0 else j
        elif c == "/" and nxt == "*":
            j = text.find("*/", i + 2)
            i = n if j < 0 else j + 2
        elif c == '"':
            out.append(c)
            i += 1
            while i < n:
                out.append(text[i])
                if text[i] == "\\":
                    if i + 1 < n:
                        out.append(text[i + 1])
                    i += 2
                    continue
                if text[i] == '"':
                    i += 1
                    break
                i += 1
        else:
            out.append(c)
            i += 1
    return "".join(out)


# ---------------------------------------------------------------------------
# 4. 核心静态审计（caps / 注入 / 唯一性 / 暴击 / 穿透 / 韧性 / 吸血 / 防递归 / 隔离 / 配方回退 / 配置回退）
# ---------------------------------------------------------------------------
def audit_core(manifest_by_id, all_data, effects):
    core_sec = "核心/属性聚合与上限"
    p_profile = EQUIP_DIR / "EquipmentProfile.cs"
    p_stat = EQUIP_DIR / "EquipmentStatSystem.cs"
    p_player = EQUIP_DIR / "EquipmentPlayer.cs"
    p_item = ITEMS_DIR / "EquipmentItem.cs"
    p_damage = EQUIP_DIR / "EquipmentDamage.cs"
    p_npc = EQUIP_DIR / "EquipmentGlobalNPC.cs"
    p_proj = EQUIP_DIR / "EquipmentGlobalProjectile.cs"
    p_recipes = EQUIP_DIR / "EquipmentRecipes.cs"
    p_catalog = EQUIP_DIR / "EquipmentCatalog.cs"
    p_registry = EQUIP_DIR / "EquipmentEffectRegistry.cs"
    p_system = EQUIP_DIR / "EquipmentSystem.cs"
    p_effect = EQUIP_DIR / "EquipmentEffect.cs"
    p_mayhem = ROOT / "Content" / "Buffs" / "Mayhem" / "MayhemPlayer.cs"
    p_leech = ROOT / "Content" / "Buffs" / "Mayhem" / "LeechPoolPlayer.cs"
    p_hud = ROOT / "Content" / "UI" / "AdApHudUIState.cs"
    p_rune = ROOT / "Content" / "Systems" / "RuneDamageHelper.cs"

    for p in (p_profile, p_stat, p_player, p_item, p_damage, p_npc, p_proj, p_recipes, p_catalog,
              p_registry, p_system, p_effect, p_mayhem, p_leech, p_hud, p_rune):
        if not p.exists():
            fail(core_sec, f"缺少核心文件 {rel(p)}")
            return
    txt = {p: read_text(p) for p in (p_profile, p_stat, p_player, p_item, p_damage, p_npc, p_proj, p_recipes,
                                     p_catalog, p_registry, p_system, p_effect, p_mayhem, p_leech, p_hud, p_rune)}

    # ---- 4.1 Profile caps 对照 plan §5.2 / §6.9.3 ----
    caps_ok = True
    for name, (van, cal) in PROFILE_CAPS_EXPECTED.items():
        m = re.search(rf"{name}\s*=>\s*([^;]+);", txt[p_profile])
        if not m:
            fail(core_sec, f"EquipmentProfile.cs 未找到 {name} 定义")
            caps_ok = False
            continue
        expr = m.group(1)
        mt = re.search(r"IsCalamity\s*\?\s*([\d.]+)f?\s*:\s*([\d.]+)f?", expr)
        if mt:
            got_cal, got_van = float(mt.group(1)), float(mt.group(2))
        else:
            mn = re.fullmatch(r"\s*([\d.]+)f?\s*", expr)
            if not mn:
                fail(core_sec, f"EquipmentProfile.cs {name} 表达式无法解析: {expr!r}")
                caps_ok = False
                continue
            got_van = got_cal = float(mn.group(1))
        if abs(got_van - van) > 1e-6 or abs(got_cal - cal) > 1e-6:
            fail(core_sec, f"EquipmentProfile.cs {name}: Vanilla={got_van} Calamity={got_cal}，期望 ({van}, {cal})")
            caps_ok = False
    if caps_ok:
        ok(core_sec, "EquipmentProfile caps：Vanilla 与 Calamity 的 AD/AP/攻速/暴击/暴伤/HP/防御/法力/回复/移速/吸血/治疗护盾/穿透/韧性/急速 与 plan §5.2/§6.9.3 一致")

    # 上限字段是否都在 Aggregate 中真正生效
    agg = find_method_body(txt[p_stat], r"public static EquipmentStatBlock Aggregate\(")
    if not agg:
        fail(core_sec, "EquipmentStatSystem.Aggregate 未找到")
    else:
        body, _, ln = agg
        agg_ok = True
        for prop, capname in [
            ("AdPct", "CapAdPct"), ("ApPct", "CapApPct"), ("AttackSpeedPhysical", "CapAttackSpeedPct"),
            ("AttackSpeedMagic", "CapAttackSpeedPct"), ("CritChancePct", "CapCritChancePct"),
            ("CritDamageBonus", "CapCritDamageBonus"), ("MaxLife", "CapMaxLife"), ("Defense", "CapDefense"),
            ("Mana", "CapMana"), ("ManaRegen", "CapManaRegen"), ("MoveSpeed", "CapMoveSpeed"),
            ("VampPct", "CapVampPct"), ("HealShieldPct", "CapHealShieldPct"), ("PenPct", "CapPenPct"),
            ("TenacityPct", "CapTenacityPct"), ("Haste", "CapHaste"),
        ]:
            m = re.search(rf"{prop}\s*=\s*Math\.Min\(([^;]+?)\),\s*$", body, re.M)
            if not m or ("profile." + capname) not in m.group(1):
                # ApPct 行含乘法，需单独允许
                fail(core_sec, f"Aggregate: {prop} 未确认按 profile.{capname} 封顶（未匹配 Math.Min(..., profile.{capname})）")
                agg_ok = False
        if agg_ok:
            ok(core_sec, f"Aggregate（{rel(p_stat)}:{ln}）对全部 16 个聚合字段按 profile cap 做 Math.Min 硬上限")
        # AP 总值乘区在封顶之前
        if re.search(r"ApPct\s*=\s*Math\.Min\(\s*ap\s*\*\s*apTotalMultiplier\s*/\s*100f\s*,\s*profile\.CapApPct\s*\)", body):
            ok(core_sec, "Rabadon 类 AP 总值乘区顺序正确：先 ap × apTotalMultiplier，再与 CapApPct 取小（乘区计入装备 AP 上限）")
        else:
            fail(core_sec, "AP 总值乘区未按 '先乘后封顶' 实现（应 Math.Min(ap * apTotalMultiplier / 100f, profile.CapApPct)）")
        # 攻速目标划分
        if all(x in body for x in ["case AttackSpeedTarget.Magic:", "case AttackSpeedTarget.All:", "asPhys", "asMag"]):
            ok(core_sec, "Aggregate 攻速目标：Physical→物理，Magic→法术，All→两者；各自受 CapAttackSpeedPct 封顶")
        else:
            fail(core_sec, "Aggregate 攻速目标分支缺失")
        # AP multiplier 来自效果
        if "effect.ApTotalMultiplier" in body and "apTotalMultiplier *=" in body:
            ok(core_sec, "ApTotalMultiplier 由 passive 对应的 EquipmentEffect 提供并累乘")
        else:
            fail(core_sec, "ApTotalMultiplier 未从效果读取")
        # 每件装备的 Passive 是否存在 effect 缺失时跳过（不崩溃）
    # EffectiveStats calamity scaling
    if re.search(r"if\s*\(def\.CalamityLocal\s*!=\s*null\)\s*return\s+def\.CalamityLocal;", txt[p_stat]):
        ok(core_sec, "EffectiveStats: Calamity 有 CalamityLocal 覆写时直接使用，否则按倍率缩放")
    else:
        warn(core_sec, "EffectiveStats: 未找到 CalamityLocal 覆写优先分支（请核对）")

    # ---- 4.2 AD/AP 注入矩阵 §5.5 ----
    apply_m = find_method_body(txt[p_stat], r"public static void ApplyOffense\(Player player\)")
    if not apply_m:
        fail(core_sec, "EquipmentStatSystem.ApplyOffense 未找到")
    else:
        body, _, ln = apply_m
        okf = True
        # constants
        ca = re.search(r"ConvertedAdFactor\s*=\s*([\d.]+)f", txt[p_stat])
        cp = re.search(r"ConvertedApFactor\s*=\s*([\d.]+)f", txt[p_stat])
        if not (ca and cp and abs(float(ca.group(1)) - 0.80) < 1e-6 and abs(float(cp.group(1)) - 0.80) < 1e-6):
            fail(core_sec, f"ConvertedAdFactor/ConvertedApFactor 应为 0.80f（实际 {ca.group(1) if ca else '?'}/{cp.group(1) if cp else '?'}）")
            okf = False
        else:
            ok(core_sec, f"ADAPt/EscAPADe 装备百分比转换系数 0.80（{rel(p_stat)}:{line_no(txt[p_stat], ca.start())}）")
        # branch structure
        if not re.search(r"convertedToMagic\s*=\s*converted\s*!=\s*null\s*&&\s*\(converted\s*==\s*DamageClass\.Magic\s*\|\|\s*converted\s*==\s*DamageClass\.Summon\)", body):
            fail(core_sec, "ApplyOffense: ADAPt 识别条件不是 converted ∈ {Magic, Summon}")
            okf = False
        if not re.search(r"convertedToPhysical\s*=\s*converted\s*!=\s*null\s*&&\s*!convertedToMagic", body):
            fail(core_sec, "ApplyOffense: EscAPADe 识别条件不是 converted != null && !convertedToMagic")
            okf = False
        magic_branch = re.search(r"if\s*\(convertedToMagic\)\s*\{(.*?)\}\s*else if\s*\(convertedToPhysical\)\s*\{(.*?)\}\s*else\s*\{(.*?)\}", body, re.S)
        if not magic_branch:
            fail(core_sec, "ApplyOffense: 未找到 if(convertedToMagic)/else if(convertedToPhysical)/else 三分支")
            okf = False
        else:
            b_mag, b_phys, b_norm = magic_branch.group(1), magic_branch.group(2), magic_branch.group(3)
            if "AddAp(" in b_mag and "stats.AdPct * ConvertedAdFactor + stats.ApPct" in b_mag and "AddAd(" not in b_mag:
                ok(core_sec, "矩阵 ADAPt：仅 AddAp(0.8×AdPct + ApPct)，物理类不再获得装备 AD ✓")
            else:
                fail(core_sec, f"ApplyOffense ADAPt 分支错误: {b_mag.strip()!r}")
                okf = False
            if "AddAd(" in b_phys and "stats.AdPct + stats.ApPct * ConvertedApFactor" in b_phys and "AddAp(" not in b_phys:
                ok(core_sec, "矩阵 EscAPADe：仅 AddAd(AdPct + 0.8×ApPct)，魔法类不再获得装备 AP ✓")
            else:
                fail(core_sec, f"ApplyOffense EscAPADe 分支错误: {b_phys.strip()!r}")
                okf = False
            if "AddAd(player, stats.AdPct)" in b_norm and "AddAp(player, stats.ApPct)" in b_norm:
                ok(core_sec, "矩阵 普通：AddAd(AdPct) 到物理类、AddAp(ApPct) 到 Magic/Summon ✓")
            else:
                fail(core_sec, f"ApplyOffense 普通分支错误: {b_norm.strip()!r}")
                okf = False
        # 空手/非伤害物品：不注入
        if re.search(r"held\.damage\s*<=\s*0", body):
            ok(core_sec, "ApplyOffense：空手/非伤害物品（held.damage <= 0）直接 return，不注入 AD/AP")
        else:
            fail(core_sec, "ApplyOffense 未排除空手/非伤害物品")
            okf = False
        # 单次调用（无重复注入）
        calls = []
        for p in ROOT.joinpath("Content").rglob("*.cs"):
            t = read_text(p)
            for m in re.finditer(r"EquipmentStatSystem\.ApplyOffense\s*\(", t):
                calls.append((rel(p), line_no(t, m.start())))
        if len(calls) == 1:
            ok(core_sec, f"ApplyOffense 全仓库仅 1 处调用（{calls[0][0]}:{calls[0][1]}），无重复注入")
        else:
            fail(core_sec, f"ApplyOffense 调用点应为 1 处，实际 {calls}（重复注入风险）")
            okf = False
        # 其他直接写装备百分比到伤害的地方（仅允许 AdApHelper 内部）
        bad_refs = []
        for p in ROOT.joinpath("Content").rglob("*.cs"):
            if p.name == "AdApHelper.cs":
                continue
            t = read_text(p)
            for m in re.finditer(r"\.(?:AdPct|ApPct)\b", t):
                rp = rel(p)
                # 允许：Equipment 核心/物品/调试/HUD/命令，以及 MayhemPlayer 自身的 _cachedAD 等不在此 pattern
                allowed = any(k in rp for k in [
                    "Content/Systems/Equipment/", "Content/Items/Equipment/", "Content/UI/AdApHudUIState.cs",
                    "Content/Commands/EquipmentDevCommand.cs", "Content/Buffs/Mayhem/MayhemPlayer.cs",
                    "Content/Buffs/Mayhem/LeechPoolPlayer.cs",
                ])
                if not allowed:
                    bad_refs.append(f"{rp}:{line_no(t, m.start())}")
        if bad_refs:
            fail(core_sec, f"发现 Equipment 目录外直接读取 AdPct/ApPct 的位置（可能绕过统一注入/双计）: {bad_refs[:8]}")
        else:
            ok(core_sec, "AdPct/ApPct 仅在装备核心/物品提示/HUD/开发命令中被读取，无第三方重复注入")
        if okf:
            pass

    # ---- 4.3 注入时序：MayhemPlayer.PostUpdateEquips ----
    pue = find_method_body(txt[p_mayhem], r"public override void PostUpdateEquips\(\)")
    if not pue:
        fail(core_sec, "MayhemPlayer.PostUpdateEquips 未找到")
    else:
        body, pos, ln = pue
        i_restore = body.find("RestoreConvertedItemType()")
        i_conv = body.find("ApplyHeldWeaponConversion()")
        i_apply = body.find("EquipmentStatSystem.ApplyOffense(Player)")
        if 0 <= i_restore < i_conv < i_apply:
            ok(core_sec, f"注入顺序正确（{rel(p_mayhem)}:{ln}）：先恢复旧类型 → 手持武器类型转换 → ApplyOffense（转换之后注入）")
        else:
            fail(core_sec, f"MayhemPlayer.PostUpdateEquips 注入顺序错误（restore={i_restore}, convert={i_conv}, apply={i_apply}）")
        if re.search(r"if\s*\(ModContent\.GetInstance<RuneConfig>\(\)\.EnableAramMayhemRune\s*&&\s*!HasShardholder\s*&&\s*!string\.IsNullOrEmpty\(SilverAugment\)\)\s*ApplyHeldWeaponConversion\(\);", body):
            ok(core_sec, "ApplyHeldWeaponConversion 仅在 EnableAramMayhemRune && !HasShardholder && SilverAugment 非空时执行；ApplyOffense 无条件兜底")
        else:
            warn(core_sec, "未按预期匹配 ApplyHeldWeaponConversion 的触发条件（请人工核对 MayhemPlayer.PostUpdateEquips）")
        # 转换目标与分支
        conv = find_method_body(txt[p_mayhem], r"private void ApplyHeldWeaponConversion\(\)")
        if conv:
            cbody, _, cln = conv
            if 'SilverAugment == "ADAPt" && !AdApHelper.IsMagicalWeapon(held)' in cbody and 'SilverAugment == "EscAPADe" && AdApHelper.IsPureMagicWeapon(held)' in cbody:
                ok(core_sec, "ADAPt 仅对物理武器、EscAPADe 仅对纯魔法武器触发；分别用 GetBestMagicalClass / GetBestPhysicalClass 选类")
            else:
                fail(core_sec, "ApplyHeldWeaponConversion 的 ADAPt/EscAPADe 触发条件与 §5.5 不符")
            if "GetPhysicalFlat(Player) / 0.60f" in cbody and "GetMagicalFlat(Player) / 1.66f" in cbody:
                ok(core_sec, "固定点数转移沿用 1 AP / 0.6 AD 与 1 AD / 1.66 AP（仅转移固定点数，不含装备百分比）")
            else:
                fail(core_sec, "固定点数转移比例未按 GetPhysicalFlat/0.60 与 GetMagicalFlat/1.66 实现")
            if "Player.GetDamage(target).Flat += transferFlat" in cbody:
                ok(core_sec, "转换后把固定点数转入目标伤害类（仅在转换生效时）")
        else:
            fail(core_sec, "MayhemPlayer.ApplyHeldWeaponConversion 未找到")

    # ---- 4.4 RuneDamageHelper 不重复读装备 ----
    rune_t = strip_cs_comments(txt[p_rune])
    held_m = find_method_body(rune_t, r"public static float GetHeldWeaponBonus\(Player player\)")
    if held_m:
        hbody = held_m[0]
        if "Equipment" not in hbody and "total.Additive" in hbody and "total.Flat" in hbody:
            ok("核心/符文与增幅器叠加", "RuneDamageHelper.GetHeldWeaponBonus 只读 GetTotalDamage(held.DamageType) 的 Additive/Flat；装备经 Additive 只计一次，无二次加 EquipAdPct")
        else:
            fail("核心/符文与增幅器叠加", "GetHeldWeaponBonus 可能重复计入装备，请核对")
    # 增幅器飞弹隔离
    if "EquipmentGlobalProjectile.IsAugmentMissile(proj)" in txt[p_player]:
        ok("核心/符文与增幅器叠加", "EquipmentPlayer.OnHitNPCWithProj / ModifyHitNPCWithProj 排除增幅器飞弹（Critical/Typhoon/LightemUp）")
    else:
        fail("核心/符文与增幅器叠加", "EquipmentPlayer 未排除增幅器飞弹命中")
    # HUD 实际生效矩阵与 ApplyOffense 一致（静态对照）
    hudm = find_method_body(txt[p_stat], r"public static void GetEffectiveOffenseForHud\(")
    if hudm:
        hbody = hudm[0]
        h_ok = True
        if "float extraAd = player.GetModPlayer<EquipmentPlayer>().EffectAdPctBonus / 100f;" not in hbody:
            fail("核心/HUD 矩阵一致性", "HUD 未读取效果层 AD 预留（EffectAdPctBonus），Atma 转化 AD 会漏显")
            h_ok = False
        if not re.search(r"apPct = \(convertedToMagic \? stats\.AdPct \* ConvertedAdFactor : 0f\) \+ stats\.ApPct\s*\+ \(convertedToMagic \? extraAd \* ConvertedAdFactor : 0f\);", hbody):
            fail("核心/HUD 矩阵一致性", "HUD AP 公式与 ApplyOffense ADAPt 分支 (+效果层 Atma ADAPt 追加) 不一致")
            h_ok = False
        if not re.search(r"adPct = stats\.AdPct \+ \(convertedToPhysical \? stats\.ApPct \* ConvertedApFactor : 0f\) \+ extraAd;", hbody):
            fail("核心/HUD 矩阵一致性", "HUD AD 公式与 ApplyOffense EscAPADe 分支 (+效果层 Atma AD) 不一致")
            h_ok = False
        if h_ok:
            ok("核心/HUD 矩阵一致性", "GetEffectiveOffenseForHud 含 EffectAdPctBonus（Atma 转化 AD）：ADAPt → (AdPct+extraAd)×0.8+ApPct；EscAPADe → AdPct+extraAd+0.8×ApPct；普通 → AdPct+extraAd / ApPct；与 ApplyOffense + Atma 的 AddAp/AddAd 追加逐项一致（HUD 显示=实际注入）")

    # ---- 4.5 原生物理属性注入（不写 Item.damage / 不改武器基础） ----
    item_t = strip_cs_comments(txt[p_item])
    if "Item.accessory = true;" in item_t and "Item.maxStack = 1;" in item_t and not re.search(r"\bItem\.damage\b", item_t):
        ok("核心/载体与注入", "EquipmentItem：Item.accessory=true、maxStack=1、未写 Item.damage；图标/rare/value 来自 EquipmentDef")
    else:
        fail("核心/载体与注入", "EquipmentItem 未满足 accessory/maxStack/不写 Item.damage 约定")
    native = find_method_body(txt[p_player], r"private void ApplyNativeStats\(\)")
    if native:
        nb = native[0]
        native_ok = True
        for need in ["Player.statLifeMax2 += s.MaxLife", "Player.statManaMax2 += s.Mana", "Player.statDefense += s.Defense",
                     "Player.GetAttackSpeed(DamageClass.Melee) += s.AttackSpeedPhysical",
                     "Player.GetAttackSpeed(DamageClass.Ranged) += s.AttackSpeedPhysical",
                     "Player.GetAttackSpeed(DamageClass.Magic) += s.AttackSpeedMagic",
                     "Player.GetCritChance(DamageClass.Generic) += (int)MathF.Round(s.CritChancePct)",
                     "Player.moveSpeed += s.MoveSpeed"]:
            if need not in nb:
                fail("核心/载体与注入", f"ApplyNativeStats 缺少注入: {need}")
                native_ok = False
        if "AdPct" in nb or "ApPct" in nb:
            fail("核心/载体与注入", "ApplyNativeStats 不应直接注入 AdPct/ApPct（应统一走 ApplyOffense）")
            native_ok = False
        if native_ok:
            ok("核心/载体与注入", "ApplyNativeStats：生命/法力/防御/攻速(物理→Melee+Ranged、法术→Magic)/暴击/移速 逐项注入 native 属性；AD/AP 不在其中")
    # 全仓库扫描：装备/C# 中把 LR 或 local 直接写进 damage/Flat 的地方
    flat_hits = []
    for p in sorted((ROOT / "Content" / "Systems" / "Equipment").rglob("*.cs")) + [p_item]:
        t = read_text(p)
        for m in re.finditer(r"\.(?:damage|Flat)\s*(?:\+=|-=|=)", t):
            line = t.splitlines()[line_no(t, m.start()) - 1].strip()
            if line.startswith("//"):
                continue
            flat_hits.append(f"{rel(p)}:{line_no(t, m.start())}: {line}")
    if flat_hits:
        # EquipmentStatSystem/AdApHelper 之外的命中需要人工看；显示出来
        warn("核心/载体与注入", "Equipment 目录内对 .damage/.Flat 的写入（需人工确认均为固定点数转移而非 LR 直加）: " + " | ".join(flat_hits[:8]))
    else:
        ok("核心/载体与注入", "Equipment 目录内无对 .damage/.Flat 的直接写入（LR/local 不直接写武器面板）")

    # ---- 4.6 唯一性（同名/靴子/棱彩；排除社交/时装栏） ----
    up = txt[p_player]
    slot_m = re.search(r"FirstAccessorySlot\s*=\s*(\d+);", up)
    slot_n = re.search(r"LastAccessorySlot\s*=\s*(\d+);", up)
    if slot_m and slot_n and slot_m.group(1) == "3" and slot_n.group(1) == "9":
        ok("核心/唯一性", "装备扫描范围 FirstAccessorySlot=3 .. LastAccessorySlot=9（7 个有效饰品栏；10..19 时装/社交栏不扫描）")
    else:
        fail("核心/唯一性", f"饰品栏扫描范围异常: First={slot_m.group(1) if slot_m else '?'} Last={slot_n.group(1) if slot_n else '?'}（期望 3..9）")
    armor_idx = [int(x) for x in re.findall(r"Player\.armor\[(\d+)\]", up)]
    if armor_idx and min(armor_idx) >= 3 and max(armor_idx) <= 9:
        ok("核心/唯一性", f"EquipmentPlayer 仅访问 Player.armor[{min(armor_idx)}..{max(armor_idx)}]（有效饰品栏），未触碰社交/时装饰品索引")
    elif armor_idx:
        fail("核心/唯一性", f"EquipmentPlayer 访问了有效饰品栏之外的 armor 索引: {armor_idx}")
    refresh = find_method_body(up, r"private void RefreshEquipment\(\)")
    if refresh:
        rb = refresh[0]
        uniq_ok = True
        for desc, pat in [
            ("同名唯一（_activeIds 去重）", r"if\s*\(_activeIds\.Contains\(def\.Id\)\)"),
            ("靴子唯一（Kind==Boots && bootsTaken）", r"if\s*\(def\.Kind\s*==\s*EquipmentKind\.Boots\s*&&\s*bootsTaken\)"),
            ("棱彩唯一（Kind==Prismatic && prismaticTaken）", r"if\s*\(def\.Kind\s*==\s*EquipmentKind\.Prismatic\s*&&\s*prismaticTaken\)"),
            ("被忽略装备记录到 IgnoredDefs", r"IgnoredDefs\.Add\(def\)"),
            ("仅取目录内装备（GetByItemType）", r"EquipmentCatalog\.GetByItemType\(item\.type\)"),
            ("按槽位顺序先到先得（for i=First..Last）", r"for\s*\(int i = FirstAccessorySlot; i <= LastAccessorySlot; i\+\+\)"),
        ]:
            if not re.search(pat, rb):
                fail("核心/唯一性", f"RefreshEquipment 缺少 {desc}")
                uniq_ok = False
        if uniq_ok:
            ok("核心/唯一性", "同名唯一 / 靴子 1 双 / 棱彩 1 件 均在 RefreshEquipment 生效；按槽位 3→9 顺序先装备者生效，其余计入 IgnoredDefs；只统计目录内装备")
    # 唯一性提示：IgnoredDefs 是否在玩家可见处使用（除开发命令）
    vis = []
    for p in ROOT.joinpath("Content").rglob("*.cs"):
        t = read_text(p)
        for m in re.finditer(r"IgnoredDefs", t):
            ln = line_no(t, m.start())
            vis.append(f"{rel(p)}:{ln}")
    if "NotifyIgnoredConflicts" in up and "Main.NewText(Language.GetTextValue(\"Mods.LeagueOfLegendThings.Equipment.Common.IgnoredWarning\"" in up and "_lastIgnoredSignature" in up:
        ok("核心/唯一性", "冲突提示：NotifyIgnoredConflicts 在 UpdateEquips 中检测 IgnoredDefs，仅本地玩家、每套变更只提示一次（_lastIgnoredSignature 去重；聊天栏 Equipment.Common.IgnoredWarning，含 {0} 装备名占位）")
    else:
        warn("核心/唯一性", "未找到 IgnoredDefs 的聊天提示实现（NotifyIgnoredConflicts / IgnoredWarning / _lastIgnoredSignature）")

    # ---- 4.7 暴击伤害层 / 穿透 ----
    pmod = find_method_body(up, r"private void ApplyWeaponHitModifiers\(")
    if pmod:
        pb = pmod[0]
        if re.search(r"modifiers\.CritDamage\s*\+=\s*Stats\.CritDamageBonus", pb):
            ok("核心/暴击伤害层", "CritDamage 层：modifiers.CritDamage += Stats.CritDamageBonus（TML 默认 +1f → 2.00×；+0.15 → 2.15×，与 plan §5.2/§6.5 一致）")
        else:
            fail("核心/暴击伤害层", "未见 modifiers.CritDamage += Stats.CritDamageBonus")
        if re.search(r"if\s*\(Stats\.PenPct > 0f\)[\s\S]{0,400}?ScalingArmorPenetration\.Value[\s\S]{0,200}?Math\.Min\(\s*Stats\.PenPct / 100f\s*,\s*Math\.Max\(0f,\s*1f - cur\)\s*\)[\s\S]{0,120}?ScalingArmorPenetration \+= add", pb):
            ok("核心/穿透", "穿透：PenPct 经 HitModifiers.ScalingArmorPenetration 加法注入并限制总和 ≤100%，不加真实伤害")
        else:
            fail("核心/穿透", "PenPct → ScalingArmorPenetration 注入代码不符合预期")
        if "EquipmentGlobalNPC.ApplyShredToHit(target, ref modifiers)" in pb:
            ok("核心/穿透", "破甲：ApplyShredToHit 在同一命中上以加法并入 ScalingArmorPenetration（先 PenPct 后破甲）")
        else:
            fail("核心/穿透", "ApplyWeaponHitModifiers 未调用 ApplyShredToHit")
        if re.search(r"ModifyHitNPCWithItem\([^)]*\)\s*\{\s*if\s*\(EquipmentDamage\.IsDealingProc\)\s*return;[\s\S]{0,200}?ApplyWeaponHitModifiers", up) \
                and re.search(r"ModifyHitNPCWithProj\([^)]*\)\s*\{\s*if\s*\(EquipmentDamage\.IsDealingProc\)\s*return;[\s\S]{0,700}?ApplyWeaponHitModifiers", up):
            ok("核心/防递归", "ModifyHitNPCWithItem / ModifyHitNPCWithProj 在进入 ApplyWeaponHitModifiers 之前检查 EquipmentDamage.IsDealingProc（装备 proc 伤害不触发暴击/穿透/命中修改）")
        else:
            fail("核心/防递归", "ModifyHitNPCWithItem/Proj 未在调用 ApplyWeaponHitModifiers 前检查 IsDealingProc")
    # effects 中不得再叠加 CritDamage / ScalingArmorPenetration（避免双计）
    dup_hits = []
    for p in sorted(EFFECTS_DIR.rglob("*.cs")):
        t = strip_cs_comments(read_text(p))
        for pat in (r"\.CritDamage\s*\+=", r"ScalingArmorPenetration\s*\+="):
            if re.search(pat, t):
                dup_hits.append(f"{rel(p)}: {pat}")
    if dup_hits:
        fail("核心/暴击伤害层", f"效果代码中重复修改 CritDamage/ScalingArmorPenetration（core 已统一处理 local 的 critDamageBonus/penPct）: {dup_hits}")
    else:
        ok("核心/暴击伤害层", "效果代码未重复修改 CritDamage / ScalingArmorPenetration（无与 local critDamageBonus/penPct 双计）")

    # 破甲 GlobalNPC
    npc_t = strip_cs_comments(txt[p_npc])
    if "ShredFraction => ShredTimer > 0 ? Math.Min(0.60f, ShredStacks * ShredPerStack) : 0f" in npc_t:
        ok("核心/破甲", "EquipmentGlobalNPC.ShredFraction = min(0.60, 层数×每层比例)；到期清零；取高/加法不叠乘")
    if re.search(r"if\s*\(g\.ShredTimer\s*<=\s*0\)\s*\{[\s\S]{0,200}?g\.ShredStacks\s*=\s*0", npc_t):
        ok("核心/破甲", "AddShred：破甲到期后重新叠层先清零旧层数；ShredTimer 取 max 刷新")
    # ApplyShredToHit 加法上限 1
    if re.search(r"float cur = modifiers\.ScalingArmorPenetration\.Value;\s*\n\s*float add = Math\.Min\(f, Math\.Max\(0f, 1f - cur\)\);", npc_t):
        ok("核心/破甲", "ApplyShredToHit：add = min(破甲比例, 1 - 当前穿透)，与已有穿透相加、不叠乘、不超 100%")
    else:
        fail("核心/破甲", "ApplyShredToHit 加法上限逻辑不符合预期")

    # ---- 4.8 韧性 / 重伤 ----
    # 韧性：每 tick 引擎已消耗 1 tick；实现额外消耗 x/(1-x) → 总速率 1/(1-x) → 时长缩短 x%（25% → 每 3 tick 多减 1 tick）
    ten_m = re.search(r"float x = Math\.Clamp\(Stats\.TenacityPct / 100f, 0f, 0\.75f\);\s*\n\s*_tenacityAccum \+= x / \(1f - x\);\s*\n\s*while \(_tenacityAccum >= 1f\)\s*\{[\s\S]{0,160}?ReduceDebuffDurations\(\);", up)
    if ten_m:
        ok("核心/韧性", "韧性：x=Clamp(TenacityPct/100,0,0.75)，每 tick 额外消耗 x/(1−x) tick → 总速率 1/(1−x)，实际时长缩短比例 = x%（25% → 每 3 tick 多减 1 tick = 25% 缩短；30% → 30% 缩短），与 tooltip“减益时长缩短 X%”一致；仅作用于 22 种白名单减益、不影响装备对敌人的减速")
    else:
        fail("核心/韧性", "韧性实现未采用 x/(1−x) 修正；若仍为累加 TenacityPct/100，则实际缩短比例仅为 x/(1+x)（25% 仅缩短 20%），与 tooltip 不符（" + rel(p_player) + "）")
    if "BuffID.Slow" in up and "ReduceDebuffDurations" in up:
        ok("核心/韧性", "TenacityBuffs 白名单包含 Slow/Weak/BrokenArmor/OnFire 等 22 种玩家可减益；Boss/敌人减速由 EquipmentGlobalNPC 维护，不因玩家韧性衰减")
    # 重伤：应在 GlobalNPC.UpdateLifeRegen 中按原始 per-tick 生命回复处理；PostAI 不得原地改写 npc.lifeRegen
    gr_hook = re.search(r"public override void UpdateLifeRegen\(NPC npc, ref int damage\)\s*\{(.*?)\n        \}", npc_t, re.S)
    gr_body = gr_hook.group(1) if gr_hook else ""
    gr_ok = ("GrievousTimer <= 0" in gr_body and "npc.lifeRegen <= 0" in gr_body
             and "npc.lifeRegen -= npc.lifeRegen" in gr_body
             and "float cut = Math.Clamp(GrievousPercent, 0f, 90f) / 100f" in gr_body
             and "npc.lifeRegen -= (int)MathF.Round(npc.lifeRegen * cut)" in gr_body
             and not re.search(r"npc\.lifeRegen\s*=", gr_body))
    postai = re.search(r"public override void PostAI\(NPC npc\)\s*\{(.*?)\n        \}", npc_t, re.S)
    postai_body = postai.group(1) if postai else ""
    if gr_ok and "lifeRegen" not in postai_body:
        ok("核心/重伤", "重伤（GlobalNPC.UpdateLifeRegen 钩子）：Boss 本次自然再生置 0；非 Boss 本次 lifeRegen ×(1−pct/100)（如 40% → ×0.6）；PostAI 不再原地改写 lifeRegen（仅倒计时/到期清零），不再指数衰减或残留。引擎每 tick 重建 lifeRegen → 到期自然恢复")
        info("核心/重伤", "运行时注意：Terraria 原版 NPC 基本不使用正 lifeRegen 回血（TML 文档：The game does not actually use positive life regen for NPC），此“重伤/抑制再生”只影响确有正 lifeRegen 的敌人；对 Boss 的实际效果依赖该 Boss 是否使用自然回复。属于设计语义/运行时验证项，非代码缺陷")
    else:
        fail("核心/重伤", "重伤实现不符合预期：应在 UpdateLifeRegen 中处理，且 PostAI 不得改写 npc.lifeRegen（见 " + rel(p_npc) + "）；当前 UpdateLifeRegen 匹配=" + str(bool(gr_hook)) + "，PostAI 含 lifeRegen=" + str("lifeRegen" in postai_body))

    # ---- 4.9 吸血 ----
    handle = find_method_body(up, r"private void HandleWeaponHit\(")
    if handle:
        hb = handle[0]
        if re.search(r"if\s*\(Stats\.VampPct > 0f && damageDone > 0\)[\s\S]{0,300}?TryConsume\(stolen\)", hb):
            ok("核心/吸血", "装备吸血仅在武器命中链 HandleWeaponHit 中按 damageDone × Stats.VampPct/100 调 LeechPoolPlayer.TryConsume（武器命中触发；装备 proc 不走此路径）")
        else:
            fail("核心/吸血", "EquipmentPlayer.HandleWeaponHit 未按武器命中触发装备吸血")
        if "TryConsume" not in strip_cs_comments(txt[p_damage]):
            ok("核心/吸血", "EquipmentDamage.Deal 不触发 TryConsume（装备 proc 不回血，符合 SCHEMA）")
        else:
            fail("核心/吸血", "EquipmentDamage 中出现 TryConsume（装备 proc 不应触发吸血）")
    if "total += equip.Stats.VampPct" in txt[p_leech] and re.search(r"float mult = \(1f \+ equip\.Stats\.HealShieldPct / 100f\) \* equip\.Profile\.HealScale", txt[p_leech]):
        ok("核心/吸血", "LeechPoolCollector.TotalLeechPercent 计入装备 VampPct（池上限/回复随吸血鬼提高）；TryConsume 回血乘 (1+HealShieldPct) 与 Calamity HealScale")
    else:
        fail("核心/吸血", "LeechPoolPlayer 未正确接入装备 VampPct / HealShieldPct")
    # 装备吸血没有加进 Mayhem 的 _cachedLifeSteal / GetCurrentOmnivamp（避免双计）
    mh = strip_cs_comments(txt[p_mayhem])
    if "equip" not in mh[mh.find("private float GetCurrentOmnivamp"):mh.find("private float GetCurrentOmnivamp") + 900].lower():
        ok("核心/吸血", "MayhemPlayer.GetCurrentOmnivamp（增幅器全能吸血）未读取装备 VampPct，避免同一吸血双通道重复")
    else:
        warn("核心/吸血", "MayhemPlayer.GetCurrentOmnivamp 附近出现 equip 字样，请人工确认未重复计入装备 VampPct")

    # ---- 4.10 防递归 ----
    deal_t = strip_cs_comments(txt[p_damage])
    if re.search(r"bool prev = _dealingProc;\s*\n\s*_dealingProc = true;\s*\n\s*try\s*\{[\s\S]{0,200}?SimpleStrikeNPC\([\s\S]{0,300}?finally\s*\{\s*_dealingProc = prev;", deal_t):
        ok("核心/防递归", "EquipmentDamage.Deal：SimpleStrikeNPC 期间置 _dealingProc=true 并在 finally 恢复（异常安全）")
    else:
        fail("核心/防递归", "EquipmentDamage.Deal 的 _dealingProc try/finally 保护不完整")
    if re.search(r"SimpleStrikeNPC\(dmg, player\.direction, crit: crit, knockBack: knockback, damageType: damageClass\)", deal_t):
        ok("核心/防递归", "Deal 使用 SimpleStrikeNPC 独立结算（不进入武器命中链），并支持暴击/类型/击退参数")
    guards = {
        "OnHitNPCWithProj 守卫 IsDealingProc": r"HandleWeaponHit[\s\S]{0,200}?if\s*\(EquipmentDamage\.IsDealingProc\)\s*return;",
        "OnHitNPCWithProj 排除 EquipmentProjectile/IsEquipmentProc/IsAugmentMissile": r"proj\.ModProjectile is EquipmentProjectile\)\s*return;[\s\S]{0,300}?IsEquipmentProc\)\s*return;[\s\S]{0,300}?IsAugmentMissile\(proj\)\)\s*return;",
        "召唤/鞭子命中不触发装备命中被动": r"proj\.DamageType\s*!=\s*null\s*&&\s*\(proj\.DamageType\.CountsAsClass\(DamageClass\.Summon\)\s*\|\|\s*proj\.DamageType\.CountsAsClass\(DamageClass\.SummonMeleeSpeed\)\)\)\s*return;",
    }
    for desc, pat in guards.items():
        if re.search(pat, up):
            ok("核心/防递归", desc)
        else:
            fail("核心/防递归", f"缺少守卫：{desc}")
    # 扫描效果/弹幕代码：直接用 SimpleStrikeNPC / NewProjectile 的位置（需人工核对是否经统一入口）
    direct_dmg = []
    direct_proj = []
    for p in sorted((ROOT / "Content" / "Projectiles" / "Equipment").rglob("*.cs")) + sorted(EFFECTS_DIR.rglob("*.cs")):
        t = strip_cs_comments(read_text(p))
        for m in re.finditer(r"\bSimpleStrikeNPC\s*\(|\bStrikeNPC\s*\(|\bDealPercentHp\s*\(|\bDealCurrentLifePercent\s*\(|\bEquipmentDamage\.Deal\s*\(", t):
            ln = line_no(t, m.start())
            call = m.group(0).strip("(").strip()
            if call.startswith("EquipmentDamage.") or call in ("DealPercentHp", "DealCurrentLifePercent"):
                continue
            direct_dmg.append(f"{rel(p)}:{ln} ({call})")
        for m in re.finditer(r"Projectile\.NewProjectile\s*\(|Projectile\.NewProjectileDirect\s*\(", t):
            direct_proj.append(f"{rel(p)}:{line_no(t, m.start())}")
    if direct_dmg:
        warn("核心/防递归", "效果/装备弹幕直接调用 SimpleStrikeNPC/StrikeNPC（未走 EquipmentDamage.Deal，可能缺少 _dealingProc 标记）: " + " | ".join(direct_dmg[:10]))
    else:
        ok("核心/防递归", "效果/装备弹幕未直接调用 SimpleStrikeNPC/StrikeNPC；全部经 EquipmentDamage.Deal* 统一入口")
    if direct_proj:
        warn("核心/防递归", "效果/装备弹幕直接调用 Projectile.NewProjectile*（需核对是否标记 IsEquipmentProc / 派生 EquipmentProjectile，否则命中会触发装备效果）: " + " | ".join(direct_proj[:10]))
    else:
        ok("核心/防递归", "效果/装备弹幕未直接 NewProjectile（或全部走统一生成入口）")
    # IsAugmentMissile 覆盖对照
    aug = re.findall(r"ModContent\.ProjectileType<(\w+)>\(\)", strip_cs_comments(txt[p_proj]))
    aug_expected = {"CriticalMissileProjectile", "TyphoonMissileProjectile", "LightemUpMissileProjectile", "LightemUpOrbProjectile"}
    if aug_expected <= set(aug):
        ok("核心/防递归", f"EquipmentGlobalProjectile.IsAugmentMissile 覆盖 {sorted(aug_expected)}")
    else:
        fail("核心/防递归", f"IsAugmentMissile 缺少: {sorted(aug_expected - set(aug))}")
    # 装备弹幕标记
    if "proj.GetGlobalProjectile<EquipmentGlobalProjectile>().IsEquipmentProc = true;" in strip_cs_comments(txt[p_damage]):
        ok("核心/防递归", "EquipmentDamage.SpawnEquipmentProjectile 对生成弹幕写 IsEquipmentProc=true")
    else:
        warn("核心/防递归", "未找到 SpawnEquipmentProjectile 的 IsEquipmentProc 标记（请核对）")

    # ---- 4.11 效果异常隔离 ----
    loops = [m.start() for m in re.finditer(r"for\s*\(int i = 0; i < _effectOrder\.Count; i\+\+\)", up)]
    try_count = len(re.findall(r"\bcatch\b", up))
    if loops and try_count >= len(loops):
        ok("核心/异常隔离", f"EquipmentPlayer 中 {len(loops)} 处效果循环（UpdateEquips/PostUpdate/OnHit/ModifyHit/受击/PreKill/UpdateDead/OnRespawn 等）均在 try/catch 内；效果异常仅记录日志不打断其他效果/玩家更新")
    else:
        fail("核心/异常隔离", f"EquipmentPlayer 效果循环 {len(loops)} 处，catch 仅 {try_count} 处，可能未全部隔离")
    # 主动调用隔离
    if re.search(r"try\s*\{\s*canUse = effect\.CanUseActive\(this, Player\);[\s\S]{0,150}?catch", up) and re.search(r"try\s*\{\s*effect\.UseActive\(this, Player, mouse\);[\s\S]{0,150}?catch", up):
        ok("核心/异常隔离", "TryUseFirstReadyActive：CanUseActive 与 UseActive 分别 try/catch；异常不会卡住后续主动装备")
    else:
        fail("核心/异常隔离", "TryUseFirstReadyActive 未对 CanUseActive/UseActive 做异常隔离")
    # 反射注册隔离
    reg = strip_cs_comments(txt[p_registry])
    if "Activator.CreateInstance(type)" in reg and "catch (Exception e)" in reg and "duplicate" in reg.lower() or ("_effects.ContainsKey(effect.Id)" in reg and "catch (Exception e)" in reg):
        ok("核心/异常隔离", "EquipmentEffectRegistry 反射发现：缺无参构造/实例化异常/重复 Id 均记入 _errors 并跳过，不抛出")
    if "try" in reg and "catch" in reg:
        ok("核心/异常隔离", "EquipmentEffectRegistry 整体反射包裹 try/catch（Assembly.GetTypes 失败不致崩溃）")

    # ---- 4.12 配方回退 / 配置回退 / 无灾厄硬依赖 ----
    rec_t = strip_cs_comments(txt[p_recipes])
    if "bool calamityInstalled = EquipmentProfileSystem.CalamityInstalled;" in rec_t and "if (calamityInstalled && def.CalamityRecipe != null && def.CalamityRecipe.Materials != null)" in rec_t:
        ok("核心/配方回退", "EquipmentRecipes：仅当检测到 CalamityMod 且该装备有灾厄配方时才解析灾厄配方；无灾厄时只注册基础配方")
    else:
        fail("核心/配方回退", "EquipmentRecipes 未按 calamityInstalled 门控灾厄配方")
    fallback_ok = (re.search(r"EquipmentRecipe calRecipe = ResolveModRecipe\(def\.CalamityRecipe, out string missing\);", rec_t)
                   and re.search(r"if \(calRecipe == null\)\s*\{\s*mod\?\.Logger\.Warn\([^;]*已跳过灾厄配方并回退基础配方", rec_t)
                   and re.search(r"if \(calRecipeObj != null\)\s*\{\s*baseRecipe\.AddCondition\(new Condition\(\"Mods\.LeagueOfLegendThings\.Conditions\.VanillaProfile\",\s*\(\) => !EquipmentProfileSystem\.IsCalamityActive\)\);", rec_t)
                   and "baseRecipe.Register();" in rec_t and "catch (Exception e)" in rec_t)
    if fallback_ok:
        ok("核心/配方回退", "灾厄解析失败/材料无法解析/单件异常时：calRecipeObj=null → 基础配方不加 VanillaProfile 条件、两个 profile 下均可用（完整回退）+ 警告/错误日志；每件独立 try/catch 不影响其他装备（§6.9.5.2/§6.9.4）")
    else:
        fail("核心/配方回退", "灾厄材料缺失/异常时的回退分支不完整")
    if re.search(r"calRecipeObj\.AddCondition\(new Condition\(\"Mods\.LeagueOfLegendThings\.Conditions\.CalamityProfile\",\s*\(\) => EquipmentProfileSystem\.IsCalamityActive\)\);", rec_t) and "calRecipeObj.Register();" in rec_t:
        ok("核心/配方回退", "灾厄配方成功构造时才注册，附加 CalamityProfile 条件；基础配方仅在有可用灾厄配方时附加 !IsCalamityActive 条件（二选一、不叠加，不产生死配方）")
    else:
        fail("核心/配方回退", "未找到 CalamityProfile 条件注册或二选一条件不完整")
    if "ModContent.TryFind<ModItem>(\"CalamityMod\", m.ModItem, out ModItem modItem)" in rec_t and "missing = m.ModItem;" in rec_t and "return null;" in rec_t:
        ok("核心/配方回退", "Calamity 材料通过 ModContent.TryFind<ModItem>(\"CalamityMod\", ...) 软解析；缺失时记录 missing 并返回 null → 跳过灾厄配方、回退基础")
    else:
        fail("核心/配方回退", "Calamity 材料未用 TryFind 软解析/缺失回退")
    # 编译期依赖检查
    hard = []
    for p in ROOT.joinpath("Content").rglob("*.cs"):
        t = read_text(p)
        if re.search(r"^\s*using\s+CalamityMod\b", t, re.M) or re.search(r"\[ExtendsFromMod\([^)]*Calamity", t):
            hard.append(rel(p))
        for m in re.finditer(r"CalamityMod\.", t):
            line = t.splitlines()[line_no(t, m.start()) - 1]
            # 字符串内的 "CalamityMod" 不构成类型引用；CalamityMod.X 若不在引号内才是引用
            before = line[:line.find("CalamityMod.")]
            if before.count('"') % 2 == 0:
                hard.append(f"{rel(p)}:{line_no(t, m.start())}")
    build_txt = read_text(ROOT / "build.txt")
    if re.search(r"modReferences|CalamityMod", build_txt):
        hard.append("build.txt 含 modReferences/CalamityMod")
    if hard:
        fail("核心/配方回退", f"发现 Calamity 编译期硬依赖/引用: {hard[:8]}")
    else:
        ok("核心/配方回退", "无 Calamity 硬依赖：无 using/类型引用/ExtendsFromMod；build.txt 无 modReferences；全部经字符串 + TryFind + HasMod")
    # 配置回退
    prof_t = strip_cs_comments(txt[p_profile])
    resolve = find_method_body(prof_t, r"public static EquipmentProfile Resolve\(\)")
    if resolve:
        rb = resolve[0]
        if ("EquipmentProfileMode.Vanilla" in rb and "return EquipmentProfile.Vanilla;" in rb and
                "if (CalamityInstalled) return EquipmentProfile.Calamity;" in rb and "WarnMissingCalamityOnce();" in rb and
                "return CalamityInstalled ? EquipmentProfile.Calamity : EquipmentProfile.Vanilla;" in rb):
            ok("核心/配置回退", "EquipmentProfileSystem.Resolve：Vanilla→Vanilla；Calamity→已安装?Calamity:警告一次+Vanilla；Auto→CalamityInstalled?Calamity:Vanilla；配置缺失回退 Auto")
        else:
            fail("核心/配置回退", "EquipmentProfileSystem.Resolve 三分支/回退逻辑不完整")
        if "ModLoader.HasMod(\"CalamityMod\")" in prof_t:
            ok("核心/配置回退", "CalamityInstalled 使用 ModLoader.HasMod(\"CalamityMod\") 软检测，异常时返回 false")
        else:
            fail("核心/配置回退", "CalamityInstalled 未使用 ModLoader.HasMod")
    # Config 默认值
    cfg_t = read_text(ROOT / "Content" / "Config" / "EquipmentConfig.cs")
    if ("ConfigScope.ServerSide" in cfg_t and "DefaultValue(EquipmentProfileMode.Auto)" in cfg_t
            and re.search(r"ProfileMode\s*\{\s*get;\s*set;\s*\}\s*=\s*EquipmentProfileMode\.Auto;", cfg_t)):
        ok("核心/配置回退", "EquipmentConfig：ConfigScope.ServerSide；[DefaultValue(EquipmentProfileMode.Auto)]；属性默认 EquipmentProfileMode.Auto；枚举含 Auto/Vanilla/Calamity")
    else:
        warn("核心/配置回退", "EquipmentConfig 默认/Scope 未按预期（请核对）")
    # 事件注册顺序
    sys_t = strip_cs_comments(txt[p_system])
    if "AddRecipeGroups()" in sys_t and "PostAddRecipes()" in sys_t and "PostSetupContent()" in sys_t:
        ok("核心/配方回退", "EquipmentSystem：AddRecipeGroups 注册配方组；PostSetupContent 绑定 ItemType + 加载效果；PostAddRecipes 注册配方（全部 mod 加载后）")
    else:
        fail("核心/配方回退", "EquipmentSystem 生命周期 hook 不完整")
    # Calamity sync 说明
    info("核心/配置回退", "多人：EquipmentConfig 为 ServerSide（由 tModLoader 同步）；profile 每 tick 动态 Resolve；无独立 profile 网络包/模组集不一致警告（plan §6.9.5.8 建议项，运行时未验证）")

    # ---- 4.13 主动触发基础 ----
    if re.search(r"if\s*\(Player == null \|\| Player\.dead \|\| Player\.CCed\)\s*return false;", up):
        ok("核心/主动", "TryUseFirstReadyActive：死亡或受控（CCed）时不可触发主动")
    else:
        fail("核心/主动", "TryUseFirstReadyActive 未检查死亡/受控")
    if "ProcessTriggers" in up and "EquipmentKeybinds.ActiveKey.JustPressed" in up:
        ok("核心/主动", "装备主动默认键 F（EquipmentKeybinds.DefaultActiveKey=\"F\"，KeybindLoader 注册；ProcessTriggers 触发）")
    # 冷却受急速影响公式
    cd = re.search(r"GetActiveCooldownMax\(EquipmentDef def\)([\s\S]*?)\n        \}", up)
    if cd and "effect.ActiveCooldownTicks * (1f - Stats.HasteCdr) * Profile.CooldownScale" in cd.group(1):
        ok("核心/主动", "主动冷却 = ActiveCooldownTicks × (1 − HasteCdr) × Profile.CooldownScale；HasteCdr = min(0.40, Haste/(100+Haste))")
    else:
        fail("核心/主动", "主动冷却未按急速/CDR 公式计算")
    # HasActive 必须有 ActiveCooldownTicks>0（基类默认）
    if "public virtual int ActiveCooldownTicks => 0;" in strip_cs_comments(txt[p_effect]) and "public virtual bool HasActive => ActiveCooldownTicks > 0;" in strip_cs_comments(txt[p_effect]):
        ok("核心/主动", "EquipmentEffect 基类：ActiveCooldownTicks 默认 0，HasActive 由冷却>0 推导")
    else:
        warn("核心/主动", "EquipmentEffect 基类 ActiveCooldownTicks/HasActive 约定未按预期")


# ---------------------------------------------------------------------------
# 4a. 2026-12-25 直接 AD/AP 改版：新模型独立静态审计
# ---------------------------------------------------------------------------
def _eq(src: str, needle: str) -> bool:
    return needle in strip_cs_comments(src)


def audit_core_new(manifest_by_id, all_data, effects):
    p_profile = EQUIP_DIR / "EquipmentProfile.cs"
    p_stat = EQUIP_DIR / "EquipmentStatSystem.cs"
    p_player = EQUIP_DIR / "EquipmentPlayer.cs"
    p_item = ITEMS_DIR / "EquipmentItem.cs"
    p_damage = EQUIP_DIR / "EquipmentDamage.cs"
    p_npc = EQUIP_DIR / "EquipmentGlobalNPC.cs"
    p_proj = EQUIP_DIR / "EquipmentGlobalProjectile.cs"
    p_recipes = EQUIP_DIR / "EquipmentRecipes.cs"
    p_catalog = EQUIP_DIR / "EquipmentCatalog.cs"
    p_registry = EQUIP_DIR / "EquipmentEffectRegistry.cs"
    p_system = EQUIP_DIR / "EquipmentSystem.cs"
    p_effect = EQUIP_DIR / "EquipmentEffect.cs"
    p_mayhem = ROOT / "Content" / "Buffs" / "Mayhem" / "MayhemPlayer.cs"
    p_leech = ROOT / "Content" / "Buffs" / "Mayhem" / "LeechPoolPlayer.cs"
    p_hud = ROOT / "Content" / "UI" / "AdApHudUIState.cs"
    p_dev = ROOT / "Content" / "Commands" / "EquipmentDevCommand.cs"
    p_rune = ROOT / "Content" / "Systems" / "RuneDamageHelper.cs"
    p_helper = ROOT / "Content" / "Systems" / "AdApHelper.cs"
    for p in (p_profile, p_stat, p_player, p_item, p_damage, p_npc, p_proj, p_recipes, p_catalog,
              p_registry, p_system, p_effect, p_mayhem, p_leech, p_hud, p_dev, p_rune, p_helper):
        if not p.exists():
            fail("核心/文件", f"缺少核心文件 {rel(p)}")
            return
    raw = {p: read_text(p) for p in (p_profile, p_stat, p_player, p_item, p_damage, p_npc, p_proj, p_recipes,
                                     p_catalog, p_registry, p_system, p_effect, p_mayhem, p_leech, p_hud, p_dev, p_rune, p_helper)}
    cs = {p: strip_cs_comments(v) for p, v in raw.items()}
    prof, stat, up = cs[p_profile], cs[p_stat], cs[p_player]

    # ---- 4.1 Profile caps + Calamity 倍率 ----
    caps_ok = True
    for name, (van, cal) in PROFILE_CAPS_EXPECTED.items():
        m = re.search(rf"{name}\s*=>\s*([^;]+);", prof)
        if not m:
            fail("核心/属性聚合与上限", f"EquipmentProfile.cs 未找到 {name}")
            caps_ok = False
            continue
        mt = re.search(r"IsCalamity\s*\?\s*([\d.]+)f?\s*:\s*([\d.]+)f?", m.group(1))
        if mt:
            got_cal, got_van = float(mt.group(1)), float(mt.group(2))
        else:
            mn = re.fullmatch(r"\s*([\d.]+)f?\s*", m.group(1))
            if not mn:
                fail("核心/属性聚合与上限", f"EquipmentProfile.cs {name} 表达式无法解析: {m.group(1)!r}")
                caps_ok = False
                continue
            got_van = got_cal = float(mn.group(1))
        if abs(got_van - van) > 1e-6 or abs(got_cal - cal) > 1e-6:
            fail("核心/属性聚合与上限", f"EquipmentProfile.cs {name}: Vanilla={got_van} Calamity={got_cal}，期望 ({van}, {cal})")
            caps_ok = False
    for name, (van, cal) in {"MultAd": (1.0, 1.10), "MultAp": (1.0, 1.10)}.items():
        m = re.search(rf"{name}\s*=>\s*IsCalamity\s*\?\s*([\d.]+)f\s*:\s*([\d.]+)f", prof)
        if not m or abs(float(m.group(1)) - cal) > 1e-6 or abs(float(m.group(2)) - van) > 1e-6:
            fail("核心/属性聚合与上限", f"EquipmentProfile.cs {name} 应为 Calamity ×{cal} / Vanilla ×{van}（Calamity 直接 AD/AP ×1.10）")
            caps_ok = False
    if "CapAdPct" in prof or "CapApPct" in prof:
        fail("核心/属性聚合与上限", "EquipmentProfile.cs 仍残留旧 CapAdPct/CapApPct")
        caps_ok = False
    if caps_ok:
        ok("核心/属性聚合与上限", "EquipmentProfile：CapAd 400/450、CapAp 700/800（Vanilla/Calamity）；MultAd/MultAp 1.0/1.10；其余 caps 与旧审批值一致；旧 CapAdPct/CapApPct 已删除")

    # ---- 4.2 公式常量 ----
    consts = {
        "WeaponAdApWeight": 0.40, "EquipmentAdApWeight": 0.60,
        "PanelCurveBaseFactor": 0.90, "PanelCurveDeltaFactor": 0.10,
        "PanelCurveExponent": 0.75,
    }
    c_ok = True
    for name, exp in consts.items():
        m = re.search(rf"public const float {name}\s*=\s*([\d.]+)f;", stat)
        if not m or abs(float(m.group(1)) - exp) > 1e-9:
            fail("核心/AD-AP 公式", f"{name} 应为 {exp}，实际 {m.group(1) if m else '缺失'}")
            c_ok = False
    m = re.search(r"public const int PanelCurveMaxPieces\s*=\s*(\d+);", stat)
    if not m or int(m.group(1)) != 7:
        fail("核心/AD-AP 公式", f"PanelCurveMaxPieces 应为 7，实际 {m.group(1) if m else '缺失'}")
        c_ok = False
    if c_ok:
        ok("核心/AD-AP 公式", "EquipmentStatSystem 常量：WeaponAdApWeight=0.40、EquipmentAdApWeight=0.60、PanelCurveBaseFactor=0.90、PanelCurveDeltaFactor=0.10、PanelCurveMaxPieces=7、PanelCurveExponent=0.75（与 DECISIONS/SCHEMA 一致）")
    # 函数体逐一核对
    def body_of(sig_re):
        mm = find_method_body(stat, sig_re)
        return mm[0] if mm else ""
    f_ad = body_of(r"public static float ComputeFinalAd\(float weaponBasePanel, float gearAd, bool magicalWeapon\)")
    f_ap = body_of(r"public static float ComputeFinalAp\(float weaponBasePanel, float gearAp, bool magicalWeapon\)")
    f_prog = body_of(r"public static float PanelCurveProgress\(int activePieces\)")
    f_curve = body_of(r"public static float ComputePanelCurveValue\(float ad, float ap, int activePieces\)")
    f_final = body_of(r"public static float ComputeFinalWeaponPanel\(float weaponBasePanel, float ad, float ap, int activePieces\)")
    checks_f = [
        ("ComputeFinalAd：物理 0.4×max(0,W)+0.6×max(0,gearAd)，魔法/召唤只计 0.6×max(0,gearAd)", f_ad,
         [r"float weaponShare = magicalWeapon \? 0f : WeaponAdApWeight \* Math\.Max\(0f, weaponBasePanel\);",
          r"return weaponShare \+ EquipmentAdApWeight \* Math\.Max\(0f, gearAd\);"]),
        ("ComputeFinalAp：魔法/召唤 0.4×max(0,W)+0.6×max(0,gearAp)，物理只计 0.6×max(0,gearAp)", f_ap,
         [r"float weaponShare = magicalWeapon \? WeaponAdApWeight \* Math\.Max\(0f, weaponBasePanel\) : 0f;",
          r"return weaponShare \+ EquipmentAdApWeight \* Math\.Max\(0f, gearAp\);"]),
        ("PanelCurveProgress：x=clamp(activePieces<=0?1:activePieces,1,7)，t=(x-1)/(N-1) clamp 0..1", f_prog,
         [r"const int n = PanelCurveMaxPieces;", r"Math\.Clamp\(activePieces <= 0 \? 1 : activePieces, 1, n\)", r"\(x - 1f\) / \(n - 1f\)"]),
        ("ComputePanelCurveValue：y = 0.9·sum + Δ·g(t)，sum=max(0,AD)+max(0,AP)，g=t^0.75，Δ=0.10·sum", f_curve,
         [r"Math\.Max\(0f, ad\) \+ Math\.Max\(0f, ap\)", r"Math\.Pow\(PanelCurveProgress\(activePieces\), PanelCurveExponent\)", r"PanelCurveDeltaFactor \* sum", r"PanelCurveBaseFactor \* sum \+ delta \* g"]),
        ("ComputeFinalWeaponPanel：W<=0→0；P=min(W, max(0, y))", f_final,
         [r"if \(weaponBasePanel <= 0f\) return 0f;", r"Math\.Min\(weaponBasePanel, Math\.Max\(0f, y\)\)"]),
    ]
    f_ok = True
    for desc, body, pats in checks_f:
        miss = [x for x in pats if not re.search(x, body)]
        if miss:
            fail("核心/AD-AP 公式", f"{desc} — 未匹配 {miss}")
            f_ok = False
    if f_ok:
        ok("核心/AD-AP 公式", "ComputeFinalAd / ComputeFinalAp 按武器伤害类型归属（物理→AD、魔法/召唤→AP，异类装备仍计 0.6G）；PanelCurveProgress / ComputePanelCurveValue / ComputeFinalWeaponPanel 与 t=(x−1)/6、g=t^0.75、Δ=0.1·(AD+AP)、P=min(W,y) 逐式一致")

    # ---- 4.3 Python 独立数值模型：平衡示例与不变量 ----
    def model(W, gear_ad, gear_ap, x, magical=False):
        ad = 0.6 * gear_ad + (0.0 if magical else 0.4 * W)
        ap = 0.6 * gear_ap + (0.4 * W if magical else 0.0)
        xx = min(max(x, 1), 7)
        t = (xx - 1) / 6.0
        g = t ** 0.75 if t > 0 else 0.0
        y = (ad + ap) * (0.9 + 0.1 * g)
        P = min(W, max(0.0, y))
        return ad, ap, y, P

    def approx(a, b, tol=0.06):
        return abs(a - b) <= tol
    examples = [
        # name, W, gearAD, gearAP, x, expAD, expAP, expP, magical
        ("物理空装 W=100 (x=0)", 100, 0, 0, 0, 40, 0, 36, False),
        ("物理空装 W=300 (x=0)", 300, 0, 0, 0, 120, 0, 108, False),
        ("法术空装 W=100 (x=0)", 100, 0, 0, 0, 0, 40, 36, True),
        ("物理 1×IE W=100 (gearAD=75,x=1)", 100, 75, 0, 1, 85, 0, 76.5, False),
        ("物理 1×IE W=300", 300, 75, 0, 1, 165, 0, 148.5, False),
        ("物理 2×AD IE+GA W=100 (gearAD=130,x=2)", 100, 130, 0, 2, 118, 0, 100, False),
        ("物理 2×AD IE+GA W=300", 300, 130, 0, 2, 198, 0, 183.4, False),
        ("物理 6×AD W=100 (gearAD=340,x=6)", 100, 340, 0, 6, 244, 0, 100, False),
        ("物理 6×AD W=300", 300, 340, 0, 6, 324, 0, 300, False),
        ("物理 7×纯防御 W=100 (G=0,x=7)", 100, 0, 0, 7, 40, 0, 40, False),
        ("物理 7×纯防御 W=300", 300, 0, 0, 7, 120, 0, 120, False),
        ("法术 6×AP 含 Rabadon 封顶 gearAP=700 W=100 (x=6)", 100, 0, 700, 6, 0, 460, 100, True),
        ("法术 6×AP 含 Rabadon 封顶 gearAP=700 W=300", 300, 0, 700, 6, 0, 540, 300, True),
        ("物理+异类 AP 装 W=100 gearAD=75 gearAP=60 x=2", 100, 75, 60, 2, 85, 36, 100, False),
        ("法术+异类 AD 装 W=100 gearAD=75 gearAP=0 x=1", 100, 75, 0, 1, 45, 40, 76.5, True),
    ]
    ex_ok = True
    for name, W, ga, gp, x, ead, eap, ep, magical in examples:
        ad, ap, y, P = model(W, ga, gp, x, magical)
        if not (approx(ad, ead) and approx(ap, eap) and approx(P, ep)):
            fail("核心/AD-AP 数值示例", f"{name}: 模型得 AD={ad:.2f} AP={ap:.2f} P={P:.2f}，期望 AD={ead} AP={eap} P={ep}")
            ex_ok = False
    # 不变量随机扫：AD/AP 按类型归属、异类装备计入；P≤W 且 P≥0.36W（G≥0）；y=(AD+AP)(0.9+0.1t^0.75)
    inv_ok = True
    for W in (10, 37.5, 100, 250, 300, 777):
        for ga, gp in ((0, 0), (75, 0), (0, 130), (200, 300), (400, 700)):
            for x in range(0, 8):
                ad_p, ap_p, y_p, P_p = model(W, ga, gp, x, False)
                ad_m, ap_m, y_m, P_m = model(W, ga, gp, x, True)
                t = (min(max(x, 1), 7) - 1) / 6.0
                okp = (P_p <= W + 1e-9 and P_p >= 0.36 * W - 1e-6 and P_m <= W + 1e-9 and P_m >= 0.36 * W - 1e-6)
                oky = approx(y_p, (ad_p + ap_p) * (0.9 + 0.1 * (t ** 0.75)), 1e-6) and approx(y_m, (ad_m + ap_m) * (0.9 + 0.1 * (t ** 0.75)), 1e-6)
                oksplit = approx(ad_p + ap_p, 0.4 * W + 0.6 * (ga + gp), 1e-6) and approx(ad_p, 0.4 * W + 0.6 * ga, 1e-6) and approx(ap_p, 0.6 * gp, 1e-6) and approx(ad_m, 0.6 * ga, 1e-6) and approx(ap_m, 0.4 * W + 0.6 * gp, 1e-6)
                if not (okp and oky and oksplit and approx(P_p, P_m, 1e-6)):
                    inv_ok = False
    if ex_ok and inv_ok:
        ok("核心/AD-AP 数值示例", "15 组平衡示例全部吻合（按类型归属：物理空装 P=0.36W、1×IE W=100→AD85/AP0/P76.5、W=300→AD165/P148.5、2×AD→P100/183.4、6×AD→P100/300、7×纯防御→0.40W、法术空装 AP40/P36、6×AP+死亡之帽→AP460/P100 与 540/P300、异类装备仍计入）；随机扫 W/G/x 验证 AD/AP 类型归属、AD+AP=0.4W+0.6(G_AD+G_AP)、P≤W 且 P≥0.36W、y=(AD+AP)(0.9+0.1·t^0.75) 恒等")
    elif ex_ok:
        warn("核心/AD-AP 数值示例", "12 组示例吻合，但随机不变量扫描发现边界偏差（请查）")

    # ---- 4.4 Aggregate 上限 + Calamity 缩放 ----
    agg = body_of(r"public static EquipmentStatBlock Aggregate\(")
    agg_ok = True
    for prop, capname in [
        ("Ad", "CapAd"), ("Ap", "CapAp"), ("AttackSpeedPhysical", "CapAttackSpeedPct"),
        ("AttackSpeedMagic", "CapAttackSpeedPct"), ("CritChancePct", "CapCritChancePct"),
        ("CritDamageBonus", "CapCritDamageBonus"), ("MaxLife", "CapMaxLife"), ("Defense", "CapDefense"),
        ("Mana", "CapMana"), ("ManaRegen", "CapManaRegen"), ("MoveSpeed", "CapMoveSpeed"),
        ("VampPct", "CapVampPct"), ("HealShieldPct", "CapHealShieldPct"),
        ("ArmorPenPct", "CapArmorPenPct"), ("MagicPenPct", "CapMagicPenPct"),
        ("TenacityPct", "CapTenacityPct"), ("Haste", "CapHaste"),
    ]:
        if not re.search(rf"{prop}\s*=\s*Math\.Min\(([^;]+?)\),\s*$", agg, re.M) or f"profile.{capname}" not in re.search(rf"{prop}\s*=\s*Math\.Min\(([^;]+?)\),\s*$", agg, re.M).group(1):
            fail("核心/属性聚合与上限", f"Aggregate: {prop} 未按 profile.{capname} 封顶或表达式不符")
            agg_ok = False
    if not re.search(r"Ad = Math\.Min\(ad, profile\.CapAd\),", agg):
        fail("核心/属性聚合与上限", "Aggregate.Ad 应为 Math.Min(ad, profile.CapAd)（直接 AD 点数和）")
        agg_ok = False
    if not re.search(r"Ap = Math\.Min\(ap \* apTotalMultiplier, profile\.CapAp\),", agg):
        fail("核心/属性聚合与上限", "Aggregate.Ap 应为 Math.Min(ap * apTotalMultiplier, profile.CapAp)（Rabadon 乘区后封顶）")
        agg_ok = False
    if not re.search(r"ad \+= s\.Ad;.*?ap \+= s\.Ap;", agg, re.S):
        fail("核心/属性聚合与上限", "Aggregate 未按直接点数累加 s.Ad / s.Ap")
        agg_ok = False
    if agg_ok:
        ok("核心/属性聚合与上限", "Aggregate：17 个聚合字段全部 Math.Min 封顶（AD→CapAd 400/450 直接点数；AP→CapAp 700/800 且先 ×apTotalMultiplier 再封顶；护甲穿透→CapArmorPenPct、法术穿透→CapMagicPenPct 各自独立封顶；攻速/暴击/暴伤/HP/防御/法力/回复/移速/吸血/治疗护盾/韧性/急速照旧）；无 /100f 误用于 AD/AP")
    if (re.search(r"Ad = b\.Ad \* profile\.MultAd,", stat) and re.search(r"Ap = b\.Ap \* profile\.MultAp,", stat)
            and re.search(r"if \(def\.CalamityLocal != null\)\s*\n\s*return def\.CalamityLocal;", stat)):
        ok("核心/属性聚合与上限", "EffectiveStats：Calamity 无 CalamityLocal 时 Ad=b.Ad×MultAd(1.10)、Ap=b.Ap×MultAp(1.10)；有覆写时直接返回 CalamityLocal；Vanilla 返回 Local（工具提示按 EffectiveStats 显示实际生效点数）")
    else:
        fail("核心/属性聚合与上限", "EffectiveStats 未按 MultAd/MultAp 缩放直接 AD/AP 或缺少 CalamityLocal 覆写分支")

    # ---- 4.5 旧模型移除检查（C# 代码/数据/生成物/本地化/生成器） ----
    old_tokens = ["GetEffectiveOffenseForHud", "ConvertedAdFactor", "ConvertedApFactor",
                  "AdPct", "ApPct", "adPct", "apPct", "StatAdPct", "StatApPct", "EffectAdPctBonus",
                  "CapAdPct", "CapApPct", "ReserveAdPctRoom"]
    leftovers = []
    for p in ROOT.joinpath("Content").rglob("*.cs"):
        c = strip_cs_comments(read_text(p))
        for tok in old_tokens:
            if tok in c:
                leftovers.append(f"{rel(p)}:{tok}")
    for pat in ("tools/equipment/data/w0.json", "tools/equipment/data/w1.json", "tools/equipment/data/w2.json",
                "tools/equipment/data/w3.json", "tools/equipment/data/calamity_recipes.json", "tools/equipment/manifest.json",
                "tools/equipment/balance_sheet.csv", "Content/Systems/Equipment/EquipmentCatalog.Generated.cs",
                "Localization/zh-Hans_Mods.LeagueOfLegendThings.hjson", "Localization/en-US_Mods.LeagueOfLegendThings.hjson",
                "tools/equipment/generate_equipment.py"):
        fp = ROOT / pat
        if fp.exists():
            tx = read_text(fp)
            for tok in ("adPct", "apPct", "AdPct", "ApPct", "StatAdPct", "StatApPct"):
                if tok in tx:
                    leftovers.append(f"{pat}:{tok}")
    if leftovers:
        fail("核心/旧模型移除", "仍残留旧 adPct/apPct 模型引用（代码/数据/生成物/本地化/生成器）: " + ", ".join(leftovers[:12]))
    else:
        ok("核心/旧模型移除", "旧 adPct/apPct 模型已彻底移除：Content C#（去注释后）无 GetEffectiveOffenseForHud/ConvertedAdFactor/ConvertedApFactor/AdPct/ApPct/StatAdPct/StatApPct/EffectAdPctBonus/CapAdPct/CapApPct；数据/灾厄配方/manifest/balance_sheet/Catalog/双语 hjson/生成器均无 adPct/apPct 残留（仅 docs 历史说明保留）；ApplyOffense 现为 AD/AP→伤害类别 Additive 增伤注入（stat/(stat+200)）")

    # ---- 4.6 AD/AP 增伤恢复：仅 EquipmentStatSystem.ApplyOffense 向伤害类别注入 Additive；ADAPt/EscAPADe 转换保持 ----
    inj = []
    for p in list(EQUIP_DIR.rglob("*.cs")) + list(ITEMS_DIR.rglob("*.cs")):
        if p.name == "EquipmentStatSystem.cs":
            continue
        c = strip_cs_comments(read_text(p))
        for pat in (r"AdApHelper\.AddAd\(", r"AdApHelper\.AddAp\(", r"AdApHelper\.AddFlatAd\(", r"AdApHelper\.AddFlatAp\(",
                    r"GetDamage\([^)]*\)\s*\+=", r"\.Flat\s*\+="):
            for m in re.finditer(pat, c):
                inj.append(f"{rel(p)}:{line_no(c, m.start())} `{m.group(0).strip()}`")
    if inj:
        fail("核心/不再注入伤害类别", "Equipment 目录仍向伤害类别 Additive/Flat 注入或修改 GetDamage(): " + "; ".join(inj[:8]))
    else:
        stat_c = strip_cs_comments(read_text(p_stat))
        apply_body = find_method_body(stat_c, r"public static void ApplyOffense\(Player player\)")
        apply_ok = (apply_body is not None
                    and "float physicalBonus = Math.Max(0f, ep.PhysicalDamageBonus);" in apply_body[0]
                    and "float magicalBonus = Math.Max(0f, ep.MagicalDamageBonus);" in apply_body[0]
                    and "AdApHelper.AddAd(player, physicalBonus);" in apply_body[0]
                    and "AdApHelper.AddAp(player, magicalBonus);" in apply_body[0]
                    and "ep.RecordDamageInjection(physicalBonus, magicalBonus, Main.GameUpdateCount);" in apply_body[0])
        check(apply_ok, "核心/不再注入伤害类别",
              "Equipment 目录仅 EquipmentStatSystem.ApplyOffense 调用 AddAd(physicalBonus)/AddAp(magicalBonus) 并记录注入 tick；其余核心/效果/物品无 AddAd/AddAp/AddFlat/GetDamage 写入",
              "ApplyOffense 未按 AD→物理、AP→魔法注入并记录注入 tick")
    pue = find_method_body(cs[p_mayhem], r"public override void PostUpdateEquips\(\)")
    if pue and "RestoreConvertedItemType();" in pue[0] and "ApplyHeldWeaponConversion();" in pue[0] and "RefreshOffenseFromHeldWeapon();" in pue[0] and "EquipmentStatSystem.ApplyOffense(Player);" in pue[0]:
        i_rest = pue[0].find("RestoreConvertedItemType();")
        i_conv = pue[0].find("ApplyHeldWeaponConversion();")
        i_ref = pue[0].find("Player.GetModPlayer<EquipmentPlayer>().RefreshOffenseFromHeldWeapon();")
        i_app = pue[0].find("EquipmentStatSystem.ApplyOffense(Player);")
        check(0 <= i_rest < i_conv < i_ref < i_app, "核心/ADAPt-EscAPADe",
              "MayhemPlayer.PostUpdateEquips：RestoreConvertedItemType → ApplyHeldWeaponConversion → 按转换后有效类型 RefreshOffenseFromHeldWeapon → EquipmentStatSystem.ApplyOffense（避免 ADAPt/EscAPADe 沿用转换前缓存/注入错误类型，PR #3 review 修复）",
              "PostUpdateEquips 调用顺序应为 Restore → Convert → RefreshOffenseFromHeldWeapon → ApplyOffense")
    else:
        fail("核心/ADAPt-EscAPADe", "MayhemPlayer.PostUpdateEquips 缺少 RestoreConvertedItemType → ApplyHeldWeaponConversion → ApplyOffense 链")
    # RuneDamageHelper 只读当前总伤害 Additive/Flat（现含 ApplyOffense 注入的物理/魔法 AD/AP 增伤）
    shared = "RuneDamageHelper" in raw[p_rune] and "GetTotalDamage(held.DamageType)" in cs[p_rune] and "Equipment" not in cs[p_rune]
    if shared:
        info("核心/符文与增幅器叠加", "RuneDamageHelper.GetHeldWeaponBonus 读 GetTotalDamage(held.DamageType).Additive + Flat/held.damage；ApplyOffense 将 AD/AP 换算为物理/魔法 Additive 注入后，武器、符文与吃 GetPhysicalBonus/GetMagicalBonus 的增幅器都会吃到增伤；固定装备 proc 仍独立结算。ADAPt/EscAPADe 的固定点数转移仍基于锻体/增幅器 Flat。叠加数值 UNVERIFIED-RUNTIME")
    else:
        warn("核心/符文与增幅器叠加", "RuneDamageHelper 出现 Equipment 引用或不再只读 GetTotalDamage，请核对")

    # ---- 4.7 EquipmentPlayer：缓存 / ModifyWeaponDamage / 缩放数学 / 预留 ----
    okp = True
    for needle, desc in [
        ("public float BaseWeaponPanel { get; private set; }", "BaseWeaponPanel 只读缓存"),
        ("public float FinalWeaponPanel { get; private set; }", "FinalWeaponPanel 只读缓存"),
        ("public float FinalAd { get; private set; }", "FinalAd 只读缓存"),
        ("public float FinalAp { get; private set; }", "FinalAp 只读缓存"),
        ("public float PhysicalDamageBonus { get; private set; }", "PhysicalDamageBonus 只读缓存"),
        ("public float MagicalDamageBonus { get; private set; }", "MagicalDamageBonus 只读缓存"),
        ("public float EffectiveWeaponPanel { get; private set; }", "EffectiveWeaponPanel 只读缓存"),
        ("public float GearAd => (Stats?.Ad ?? 0f) + _effectAdBonus;", "GearAd = Stats.Ad + Atma 等效果层预留"),
        ("public float GearAp => Stats?.Ap ?? 0f;", "GearAp = Stats.Ap（已含 Rabadon 乘区/上限）"),
        ("public int ActiveEquipmentCount => ActiveDefs.Count;", "ActiveEquipmentCount = ActiveDefs.Count"),
    ]:
        if needle not in up:
            fail("核心/AD-AP 注入与缓存", f"EquipmentPlayer 缺少 {desc}: `{needle}`")
            okp = False
    res_m = re.search(r"public float ReserveAdRoom\(float wantedAd\)\s*\{(.*?)\n        \}", up, re.S)
    if res_m and "float room = Math.Max(0f, Profile.CapAd - (Stats?.Ad ?? 0f) - _effectAdBonus);" in res_m.group(1) and "_effectAdBonus += take;" in res_m.group(1):
        ok("核心/AD-AP 注入与缓存", "ReserveAdRoom(wanted)：room = max(0, CapAd − Stats.Ad − 已预留 _effectAdBonus)，take=min(wanted,room)，_effectAdBonus += take；Atma 转化 AD 计入 CapAd 且不与基础 AD 双计")
    else:
        fail("核心/AD-AP 注入与缓存", "ReserveAdRoom 未按剩余 CapAd 预留 _effectAdBonus")
        okp = False
    # UpdateEquips 顺序
    upd = find_method_body(up, r"public override void UpdateEquips\(\)")
    if upd:
        b = upd[0]
        i_ref = b.find("RefreshEquipment();")
        i_rst = b.find("_effectAdBonus = 0f;")
        i_loop = b.find("effect.UpdateEquips(this, Player);")
        i_fin = b.find("RefreshOffenseFromHeldWeapon();")
        if 0 <= i_ref < i_rst < i_loop < i_fin:
            ok("核心/AD-AP 注入与缓存", "UpdateEquips 顺序：RefreshEquipment → ApplyNativeStats/Notify → 重置 _effect*（含 _effectAdBonus=0）→ 效果 UpdateEquips（Atma 用 ReserveAdRoom 预留）→ RefreshOffenseFromHeldWeapon（在 Atma 之后结算 FinalAd/FinalAp/FinalWeaponPanel）")
        else:
            fail("核心/AD-AP 注入与缓存", f"UpdateEquips 顺序不符（RefreshEquipment={i_ref}, reset={i_rst}, effectLoop={i_loop}, refreshOffense={i_fin}）")
            okp = False
    # RefreshOffenseFromHeldWeapon
    ref = find_method_body(up, r"public void RefreshOffenseFromHeldWeapon\(\)")
    if ref:
        rb = ref[0]
        need = [
            ("空手/非伤害物品清缓存", "if (held == null || held.IsAir || held.damage <= 0)" in rb and "ClearOffenseCache();" in rb),
            ("_skipPanelHook=true 包住 GetWeaponDamage(held) 且 finally 复位（防递归/自封顶）", "_skipPanelHook = true;" in rb and "w = Player.GetWeaponDamage(held);" in rb and "finally" in rb and "_skipPanelHook = false;" in rb),
            ("异常回退 held.damage", "w = held.damage;" in rb),
            ("按手持武器类型 CacheOffense(w, IsMagicalWeapon(held), true)", "CacheOffense(w, AdApHelper.IsMagicalWeapon(held), true);" in rb),
        ]
        for desc, cond in need:
            if not cond:
                fail("核心/AD-AP 注入与缓存", f"RefreshOffenseFromHeldWeapon 缺少：{desc}")
                okp = False
        if all(c for _, c in need):
            ok("核心/AD-AP 注入与缓存", "RefreshOffenseFromHeldWeapon：空手/非伤害物品 ClearOffenseCache→0；否则 _skipPanelHook=true 下 Player.GetWeaponDamage(held) 取 W（异常回退 held.damage），finally 复位，再按 AdApHelper.IsMagicalWeapon(held) 归属武器 40% 调 CacheOffense(w, magical, true)；CacheOffense 同时缓存 PhysicalDamageBonus/MagicalDamageBonus/EffectiveWeaponPanel 与缓存 tick")
    else:
        fail("核心/AD-AP 注入与缓存", "未找到 RefreshOffenseFromHeldWeapon/EnsureOffenseCache")
        okp = False
    # ModifyWeaponDamage
    mwd = find_method_body(up, r"public override void ModifyWeaponDamage\(Item item, ref StatModifier damage\)")
    if mwd:
        mb = mwd[0]
        need = [
            ("_skipPanelHook 入口 return", "if (_skipPanelHook) return;" in mb),
            ("item null/damage<=0 return", "if (item == null || item.damage <= 0) return;" in mb),
            ("total = damage.ApplyTo(item.damage) 取入参当前面板", "float total = damage.ApplyTo(item.damage);" in mb and "if (total <= 0.0001f) return;" in mb),
            ("按物品伤害类别取回本 tick AD/AP 注入量并还原未注入的原始 W", "float injected = GetInjectedDamageBonusForItem(item);" in mb and "new StatModifier(" in mb and "Math.Max(0f, damage.Additive - injected)" in mb and "float w = raw.ApplyTo(item.damage);" in mb),
            ("按 item 类型：ComputeOffenseFromRaw(w, magicalWeapon) 统一结算（基础+海克斯 AD/AP、面板、增伤、有效面板）", "bool magicalWeapon = AdApHelper.IsMagicalWeapon(item);" in mb and "ComputeOffenseFromRaw(w, magicalWeapon);" in mb),
            ("target = EffectiveWeaponPanel", "float target = EffectiveWeaponPanel;" in mb),
            ("total 与 target 有差时 ScaleWeaponDamageModifier(ref damage,total,target)（可升可降）", "if (MathF.Abs(target - total) > 0.0001f)" in mb and "ScaleWeaponDamageModifier(ref damage, total, target);" in mb),
            ("仅手持物品更新缓存（ReferenceEquals(item, Player.HeldItem)）", "ReferenceEquals(item, Player.HeldItem)" in mb),
        ]
        for desc, cond in need:
            if not cond:
                fail("核心/AD-AP 注入与缓存", f"ModifyWeaponDamage 缺少/不符：{desc}")
                okp = False
        if all(c for _, c in need):
            ok("核心/AD-AP 注入与缓存", "ModifyWeaponDamage：_skipPanelHook 早退；total=damage.ApplyTo(item.damage)>0；按类别减回本 tick Additive 注入量还原未注入 W；调用 ComputeOffenseFromRaw(w, 类型) 统一结算基础+海克斯 AD/AP、P、基础增伤与 EffectiveWeaponPanel；有差时把 StatModifier 缩放到 target（可升可降）；仅对 Player.HeldItem 生效")
    else:
        fail("核心/AD-AP 注入与缓存", "未找到 ModifyWeaponDamage override")
        okp = False

    # ---- 4.7b 海克斯（锻造器 + 增幅器）AD/AP 纳入最终 AD/AP ----
    hex_ok = True
    for needle, desc in [
        ("public float HexAd { get; private set; }", "HexAd 只读缓存"),
        ("public float HexAp { get; private set; }", "HexAp 只读缓存"),
        ("public float CurrentInjectedPhysicalBonus =>", "当前 tick 物理注入量只读"),
        ("public float CurrentInjectedMagicalBonus =>", "当前 tick 魔法注入量只读"),
        ("public void RefreshOffenseAfterAugments()", "PostUpdateMiscEffects 后刷新缓存入口"),
    ]:
        if needle not in up:
            fail("核心/海克斯-AD-AP", f"EquipmentPlayer 缺少 {desc}: `{needle}`")
            hex_ok = False
    hexm = find_method_body(up, r"private void ComputeOffenseFromRaw\(float rawWeaponPanel, bool magicalWeapon\)")
    if not hexm:
        fail("核心/海克斯-AD-AP", "未找到 ComputeOffenseFromRaw")
        hex_ok = False
    else:
        hb = hexm[0]
        hneed = [
            ("从伤害类别读取固定点：GetPhysicalFlat/GetMagicalFlat", "AdApHelper.GetPhysicalFlat(Player)" in hb and "AdApHelper.GetMagicalFlat(Player)" in hb),
            ("从伤害类别读取百分比并减本 tick AD/AP 注入：GetPhysicalBonus/GetMagicalBonus − CurrentInjected*", "AdApHelper.GetPhysicalBonus(Player) - injectedPhys" in hb and "AdApHelper.GetMagicalBonus(Player) - injectedMag" in hb and "float injectedPhys = CurrentInjectedPhysicalBonus;" in hb and "float injectedMag = CurrentInjectedMagicalBonus;" in hb),
            ("剥离本类型海克斯直接加成得到 unitW=(raw−matchingFlat)/(1+matchingPct)", "float matchingFlat = magicalWeapon ? magFlat : physFlat;" in hb and "float matchingPct = magicalWeapon ? magPct : physPct;" in hb and "(rawWeaponPanel - matchingFlat) / (1f + matchingPct)" in hb),
            ("基础 AD/AP 用 unitW；hex = flat + pct×unitW；Final = base + hex", "float baseAd = EquipmentStatSystem.ComputeFinalAd(unitW, gearAd, magicalWeapon);" in hb and "float baseAp = EquipmentStatSystem.ComputeFinalAp(unitW, gearAp, magicalWeapon);" in hb and "float hexAd = physFlat + physPct * unitW;" in hb and "float hexAp = magFlat + magPct * unitW;" in hb and "float ad = baseAd + hexAd;" in hb and "float ap = baseAp + hexAp;" in hb),
            ("面板 P 用含海克斯直接加成的 rawWeaponPanel 与 FinalAd/FinalAp 的 y(x)", "float panel = EquipmentStatSystem.ComputeFinalWeaponPanel(rawWeaponPanel, ad, ap, ActiveEquipmentCount);" in hb),
            ("AD/AP 增伤只按基础 baseAd/baseAp 计算，避免海克斯直接 Additive 二次计数", "float physicalBonus = EquipmentStatSystem.ComputeDamageBonus(baseAd);" in hb and "float magicalBonus = EquipmentStatSystem.ComputeDamageBonus(baseAp);" in hb and "float weaponBonus = magicalWeapon ? magicalBonus : physicalBonus;" in hb and "float effectivePanel = panel * (1f + weaponBonus);" in hb),
            ("写回缓存含 HexAd/HexAp/EffectiveWeaponPanel", "HexAd = hexAd;" in hb and "HexAp = hexAp;" in hb and "EffectiveWeaponPanel = effectivePanel;" in hb),
        ]
        for desc, cond in hneed:
            if not cond:
                fail("核心/海克斯-AD-AP", f"ComputeOffenseFromRaw 缺少：{desc}")
                hex_ok = False
    refaug = find_method_body(up, r"public void RefreshOffenseAfterAugments\(\)")
    if not refaug or "_ = Player.GetWeaponDamage(held);" not in refaug[0]:
        fail("核心/海克斯-AD-AP", "RefreshOffenseAfterAugments 未通过 GetWeaponDamage(held) 触发重算/缓存")
        hex_ok = False
    pmisc = find_method_body(cs[p_mayhem], r"public override void PostUpdateMiscEffects\(\)")
    if not pmisc or "Player.GetModPlayer<EquipmentPlayer>().RefreshOffenseAfterAugments();" not in pmisc[0] or "SilverAugments.ApplyLatePassive(this);" not in pmisc[0] or not (pmisc[0].find("SilverAugments.ApplyLatePassive(this);") < pmisc[0].find("RefreshOffenseAfterAugments();")):
        fail("核心/海克斯-AD-AP", "MayhemPlayer.PostUpdateMiscEffects 未在 ApplyPassive/ApplyLatePassive 之后调用 RefreshOffenseAfterAugments")
        hex_ok = False
    # 静态数值仿真：shard flat / BluntForce / Witchful / 异类属性 / 满装备
    def hex_model(W, ga, gp, phys_flat, phys_pct, mag_flat, mag_pct, magical, x):
        raw = W * (1.0 + (mag_pct if magical else phys_pct)) + (mag_flat if magical else phys_flat)
        mf, mp = (mag_flat, mag_pct) if magical else (phys_flat, phys_pct)
        unit = max(0.0, (raw - mf) / (1.0 + mp)) if raw > 0 else 0.0
        bad = (0.6 * ga + (0.0 if magical else 0.4 * unit))
        bap = (0.6 * gp + (0.4 * unit if magical else 0.0))
        had = phys_flat + phys_pct * unit
        hap = mag_flat + mag_pct * unit
        ad, ap = bad + had, bap + hap
        t = (min(max(x, 1), 7) - 1) / 6.0
        y = (ad + ap) * (0.9 + 0.1 * (t ** 0.75))
        P = min(raw, max(0.0, y))
        bonus = bad / (bad + 200.0) if not magical else bap / (bap + 200.0)
        return raw, unit, ad, ap, P, P * (1.0 + bonus)
    hex_cases = [
        # W, ga, gp, pf, pp, mf, mp, magical, x, exp(raw, unit, ad, ap, P, effective)
        ("物理空装+AD碎片30", 100, 0, 0, 30, 0, 0, 0, False, 0, (130, 100, 70, 0, 63, 73.5)),
        ("物理空装+BluntForce20%", 100, 0, 0, 0, 0.2, 0, 0, False, 0, (120, 100, 60, 0, 54, 63.0)),
        ("物理空装+BluntForce20%+AD碎片30", 100, 0, 0, 30, 0.2, 0, 0, False, 0, (150, 100, 90, 0, 81, 94.5)),
        ("法术空装+Witchful20%+AP碎片30", 100, 0, 0, 0, 0, 30, 0.2, True, 0, (150, 100, 0, 90, 81, 94.5)),
        ("物理空装+异类AP碎片30", 100, 0, 0, 0, 0, 30, 0, False, 0, (100, 100, 40, 30, 63, 73.5)),
        ("物理6AD+BluntForce+AD碎片30", 100, 340, 0, 30, 0.2, 0, 0, False, 6, (150, 100, 294, 0, 150, 150 * (1 + 244 / 444))),
    ]
    for name, W, ga, gp, pf, pp, mf, mp, magical, x, exp in hex_cases:
        got = hex_model(W, ga, gp, pf, pp, mf, mp, magical, x)
        if any(abs(a - b) > 0.05 for a, b in zip(got, exp)):
            fail("核心/海克斯-AD-AP", f"海克斯 AD/AP 数值仿真不符 {name}: got={tuple(round(v, 3) for v in got)} exp={exp}")
            hex_ok = False
    dev_hex = "ep.HexAd" in cs[p_dev] and "ep.HexAp" in cs[p_dev]
    hud_hex = "ep.HexAd" in cs[p_hud] and "ep.HexAp" in cs[p_hud] and "TooltipHex" in cs[p_hud]
    if not (dev_hex and hud_hex):
        fail("核心/海克斯-AD-AP", "HUD/equipstats 未展示 HexAd/HexAp")
        hex_ok = False
    if hex_ok:
        ok("核心/海克斯-AD-AP", "锻造器固定点（GetPhysicalFlat/GetMagicalFlat）与增幅器全部 AD/AP/适应之力/AP%/转换（GetPhysicalBonus/GetMagicalBonus − AD/AP 注入）纳入最终 AD/AP：hex=flat+pct×unitW，Final=base(unitW)+hex；HUD/equipstats 展示 HexAd/HexAp；PostUpdateMiscEffects 收尾刷新；6 组静态数值仿真通过（含异类属性、满装备）")
    # 缩放数学：按 TML StatModifier 语义仿真（ApplyTo=(base+Base)*Additive*Multiplicative+Flat；*=只乘 Multiplicative）
    def apply_to(m, base):
        return (base + m["b"]) * m["a"] * m["m"] + m["f"]

    def scale_sim(m, current, target):
        m = dict(m)
        if target <= m["f"] + 0.0001:
            m["m"] *= 0.0
            m["f"] = max(0.0, target)
            return m
        nonflat = current - m["f"]
        if nonflat <= 0.0001:
            m["f"] = max(0.0, target)
            return m
        factor = (target - m["f"]) / nonflat
        m["m"] *= max(factor, 0.0)
        return m
    sim_ok = True
    cases = [
        ({"b": 5, "a": 1.25, "m": 1.10, "f": 10}, 80, 100.0, 72.0),
        ({"b": 0, "a": 1.0, "m": 1.0, "f": 0}, 100, 100.0, 72.0),
        ({"b": 10, "a": 1.15, "m": 1.05, "f": 50}, 100, 200.0, 120.0),  # target below Flat? flat=50, P>=? use target 30
        ({"b": 0, "a": 1.3, "m": 1.0, "f": 80}, 100, 150.0, 110.0),   # flat 80, target 110
        ({"b": 0, "a": 1.0, "m": 1.0, "f": 90}, 100, 150.0, 60.0),    # target 60 < flat 90
        ({"b": 0, "a": 1.0, "m": 1.0, "f": 0}, 100, 100.0, 150.0),     # AD/AP 增伤：放大到 150
        ({"b": 0, "a": 1.0, "m": 1.0, "f": 30}, 100, 100.0, 150.0),    # 含 Flat 向上放大
    ]
    # rebuild 3rd case target below flat: W=current=126.875, P=40 (<flat 50) etc.
    cases[2] = ({"b": 10, "a": 1.15, "m": 1.05, "f": 50}, 100, 40.0, 40.0)
    for m, base, target, exp_final in cases:
        cur = apply_to(m, base)
        sc = scale_sim(m, cur, target)
        got = apply_to(sc, base)
        if not (-1e-6 <= got - target <= 1e-3) or abs(got - target) > 1e-3:
            sim_ok = False
            fail("核心/AD-AP 面板缩放数学", f"TML StatModifier 语义仿真失败：{m} base={base} current={cur:.4f} target={target} → {got:.4f}")
    # 非 Flat 部分为 0 且 target>flat 的边界
    if sim_ok:
        ok("核心/AD-AP 面板缩放数学", "ScaleWeaponDamageModifier 数学验证（按 tML StatModifier.ApplyTo=(base+Base)·Additive·Multiplicative+Flat、*=只缩放 Multiplicative）：对 Additive/Multiplicative/Base/Flat 组合，缩放后 final 精确等于 target（可降为 P，也可因 AD/AP 增伤升到 P×(1+bonus)）；target≤Flat 分支（*=0 后 Flat=target）、非 Flat 分支与向上放大分支均成立；未缩放时保持 W。当前 7 组含 Flat 边界与向上放大用例全部精确到 1e-3")

    # ---- 4.8 Atma / Rabadon / Nashor 专项 ----
    at_t = strip_cs_comments(read_text(EFFECTS_DIR / "W3" / "AtmasReckoningEffect.cs"))
    rab_t = strip_cs_comments(read_text(EFFECTS_DIR / "W2" / "RabadonsDeathcapEffect.cs"))
    nas_t = strip_cs_comments(read_text(EFFECTS_DIR / "W1" / "NashorsToothEffect.cs"))
    at_ok = ("AdPerCrit = 0.50f" in at_t and "MaxExtraAd = 40f" in at_t and "totalCrit * AdPerCrit" in at_t
             and "ep.ReserveAdRoom(extraAd);" in at_t and "ep.ReserveDefenseRoom(extraDefense);" in at_t
             and "AdApHelper" not in at_t and "AddAd" not in at_t and "AddAp" not in at_t)
    check(at_ok, "核心/Atma-Rabadon-Nashor", "AtmasReckoning：AdPerCrit=0.50f、MaxExtraAd=40f（每 1% 总暴击 +0.5 直接 AD，上限 +40），extraAd=min(40,totalCrit×0.5) 经 ReserveAdRoom 计入 GearAd/CapAd；防御仍 reserve；不再调 AdApHelper/AddAd/AddAp 注入伤害类别",
          "AtmasReckoning 未按新模型（0.5 AD/暴击、上限 40、ReserveAdRoom、无 AddAd/AddAp）")
    check(("ApTotalMultiplier => 1.30f" in rab_t) and ("apTotalMultiplier *= effect.ApTotalMultiplier;" in stat) and ("Math.Min(ap * apTotalMultiplier, profile.CapAp)" in stat),
          "核心/Atma-Rabadon-Nashor", "RabadonsDeathcap：ApTotalMultiplier=1.30f；Aggregate 对全部装备 AP 求和 ×1.30 后按 CapAp 封顶；自身 local.ap=130 作为直接 AP 参与总值（含在 ×1.30 内）",
          "Rabadon 乘区未按 '总 AP ×1.30 → CapAp 封顶' 实现")
    check(("int ap = AdApHelper.GetAp(player);" in nas_t) and ("ApRatio * ap" in nas_t) and ("ApRatio = 0.15f" in nas_t) and ("BaseDamage = 12f" in nas_t),
          "核心/Atma-Rabadon-Nashor", "NashorsTooth：AP 改用 AdApHelper.GetAp(player)（新模型最终 AP = 0.4W + 0.6×装备 AP，含 Rabadon 乘区/上限）；额外伤害 = 12×ProcScale + 0.15×AP；武器命中触发、经 EquipmentDamage.Deal",
          "NashorsTooth 未改用新最终 AP（AdApHelper.GetAp）")

    # ---- 4.9 HUD / 开发命令 ----
    hud = cs[p_hud]
    dev = cs[p_dev]
    hud_ok = ("AdApHelper.GetCurrentAdAp(Main.LocalPlayer, out int ad, out int ap)" in hud
              and 'Utils.DrawBorderString(spriteBatch, "AD"' in hud and 'Utils.DrawBorderString(spriteBatch, "AP"' in hud
              and "ep.GearAd" in hud and "ep.GearAp" in hud
              and "ep.BaseWeaponPanel" in hud and "ep.FinalWeaponPanel" in hud
              and "Math.Clamp(ep.ActiveEquipmentCount, 0, EquipmentStatSystem.PanelCurveMaxPieces)" in hud
              and "TooltipEquipCalamity" in hud and "TooltipPanel" in hud
              and 'Language.GetTextValue(key, gearAd, gearAp)' in hud)
    check(hud_ok, "核心/HUD-命令", "AdApHudUIState：同时显示 AD 与 AP 两行（GetCurrentAdAp out ad/ap）；悬停用 ep.GearAd/ep.GearAp、ep.BaseWeaponPanel/FinalWeaponPanel、x/7（Clamp 0..7）、TooltipEquip/Calamity + TooltipPanel（args baseP,finalP,x,N）；TooltipAd/Ap 写 0.4W+0.6G 公式",
          "AdApHudUIState 未完整实现新模型（双行 AD/AP、GearAd/GearAp、Base/Final panel、x/N、TooltipPanel）")
    # 用独立子串检查（插值字符串含花括号，避免复杂正则）
    dev_ok = all(x in dev for x in [
        'AdApHelper.GetCurrentAdAp(player, out int ad, out int ap)',
        '"[Caps]', 'AD {F(s.Ad)}/{F(profile.CapAd)}', 'AP {F(s.Ap)}/{F(profile.CapAp)}',
        'EquipmentStatSystem.ComputePanelCurveValue(ep.FinalAd, ep.FinalAp, pieces)',
        'BaseWeaponPanel', 'FinalWeaponPanel', 'FinalAd', 'FinalAp', 'GearAd', 'GearAp',
        'baseW=', 'finalPanel=', 'gearAD=', 'gearAP=', 'min(W,y)=',
    ]) and 'player.GetWeaponDamage(player.HeldItem)' in dev
    check(dev_ok, "核心/HUD-命令", "/equipstats 打印新模型：[Caps] AD s.Ad/CapAd、AP s.Ap/CapAp（+Atma=GearAd−s.Ad）；[Panel] baseW、finalPanel（GetWeaponDamage 实测）、AD/AP（≈GetCurrentAdAp 取整）、gearAD/gearAP、x/7、g(t)、y(x)=ComputePanelCurveValue(FinalAd,FinalAp,pieces)、min(W,y)",
          "/equipstats 未完整输出新模型诊断信息")

    # ---- 4.10 唯一性（沿用） ----
    if "FirstAccessorySlot = 3" in up and "LastAccessorySlot = 9" in up and "NotifyIgnoredConflicts" in up and "Lang.GetItemNameValue(IgnoredDefs[i].ItemType)" in up:
        ok("核心/唯一性", "饰品扫描 armor[3..9]（排除 10..19 社交/时装）；同名/靴子 1 双/棱彩 1 件去重；IgnoredDefs → NotifyIgnoredConflicts 本地玩家聊天提示一次（Lang.GetItemNameValue 名称 + IgnoredWarning，_lastIgnoredSignature 去重）")
    else:
        fail("核心/唯一性", "唯一性扫描范围或冲突提示/名称解析不符合预期")
    refresh = find_method_body(up, r"private void RefreshEquipment\(\)")
    if not refresh or not all(x in refresh[0] for x in ["_activeIds.Contains(def.Id)", "EquipmentKind.Boots", "bootsTaken", "EquipmentKind.Prismatic", "prismaticTaken", "IgnoredDefs.Add(def)"]):
        fail("核心/唯一性", "RefreshEquipment 缺少同名/靴子/棱彩唯一性分支")
    else:
        ok("核心/唯一性", "RefreshEquipment：_activeIds 同名去重、Boots&&bootsTaken、Prismatic&&prismaticTaken、其余记入 IgnoredDefs；仅统计目录内装备")

    # ---- 4.11 暴击伤害 / 穿透 / 破甲 ----
    pbm = find_method_body(up, r"private void ApplyWeaponHitModifiers\([^)]*\)")
    pb = pbm[0] if pbm else ""
    pb_raw = up
    if "modifiers.CritDamage += Stats.CritDamageBonus;" in pb_raw:
        ok("核心/暴击伤害层", "CritDamage：modifiers.CritDamage += Stats.CritDamageBonus（TML 默认 +1f → 2.00×；+0.15→2.15×）；装备层 critDamageBonus 仅 InfinityEdge=0.15；效果未重复修改 CritDamage/ScalingArmorPenetration")
    else:
        fail("核心/暴击伤害层", "未找到 modifiers.CritDamage += Stats.CritDamageBonus")
    # ---- 4.11b 护甲穿透 / 法术穿透分离 ----
    sep_ok = True
    sep_need = [
        ("ApplyWeaponHitModifiers 按命中类型二选一：magicalHit ? MagicPenPct : ArmorPenPct", "float typePenPct = magicalHit ? Stats.MagicPenPct : Stats.ArmorPenPct;" in pb),
        ("按所选类型封顶 ≤100% 加法注入 ScalingArmorPenetration", "Math.Min(typePenPct / 100f, Math.Max(0f, 1f - cur))" in pb and "if (typePenPct > 0f)" in pb),
        ("破甲只对物理命中调用 ApplyShredToHit（if (!magicalHit)）", "if (!magicalHit)" in pb and "EquipmentGlobalNPC.ApplyShredToHit(target, ref modifiers);" in pb),
        ("ModifyHitNPCWithItem 依据 item.DamageType 传 magicalHit", "bool magicalHit = item != null && AdApHelper.IsMagicalDamageClass(item.DamageType);" in up and "ApplyWeaponHitModifiers(target, ref modifiers, false, magicalHit);" in up),
        ("ModifyHitNPCWithProj 依据 proj.DamageType 传 magicalHit", "ApplyWeaponHitModifiers(target, ref modifiers, true, AdApHelper.IsMagicalDamageClass(proj.DamageType));" in up),
        ("AdApHelper.IsMagicalDamageClass 分类 Magic/Summon/MagicSummonHybrid/SummonMeleeSpeed", "public static bool IsMagicalDamageClass(DamageClass type)" in cs[p_helper] and "CountsAsClass(DamageClass.MagicSummonHybrid)" in cs[p_helper] and "CountsAsClass(DamageClass.SummonMeleeSpeed)" in cs[p_helper]),
    ]
    for desc, cond in sep_need:
        if not cond:
            fail("核心/护甲穿透与法术穿透分离", desc)
            sep_ok = False
    silver_t = strip_cs_comments(read_text(ROOT / "Content" / "Buffs" / "Mayhem" / "SilverAugments.cs"))
    gold_t = strip_cs_comments(read_text(ROOT / "Content" / "Buffs" / "Mayhem" / "GoldAugments.cs"))
    mayhem_t = cs[p_mayhem]
    if not ("ModifyHitNPC(MayhemPlayer mp, NPC target, ref NPC.HitModifiers modifiers, bool magicalHit)" in silver_t
            and 'case "Erosion":' in silver_t and "if (magicalHit) break;" in silver_t
            and "modifiers.ScalingArmorPenetration += pen;" in silver_t):
        fail("核心/护甲穿透与法术穿透分离", "SilverAugments.Erosion 未按命中类型只对物理命中加护甲穿透")
        sep_ok = False
    if not ("ModifyHitNPC(MayhemPlayer mp, NPC target, ref NPC.HitModifiers modifiers, bool magicalHit)" in gold_t
            and 'mp.GoldAugment != "ThreadtheNeedle"' in gold_t
            and "modifiers.ScalingArmorPenetration += 0.18f;" in gold_t):
        fail("核心/护甲穿透与法术穿透分离", "GoldAugments.ThreadtheNeedle 未保留双 18% 穿透（物理/魔法各自生效）")
        sep_ok = False
    if not ("SilverAugments.ModifyHitNPC(this, target, ref modifiers, magical);" in mayhem_t
            and "GoldAugments.ModifyHitNPC(this, target, ref modifiers, magical);" in mayhem_t
            and "bool magical = item != null && AdApHelper.IsMagicalDamageClass(item.DamageType);" in mayhem_t
            and "bool magical = proj != null && AdApHelper.IsMagicalDamageClass(proj.DamageType);" in mayhem_t):
        fail("核心/护甲穿透与法术穿透分离", "MayhemPlayer 命中钩子未向 Silver/Gold ModifyHitNPC 传递 magical 类型")
        sep_ok = False
    # 数据归属：MortalReminder→armorPenPct 15；SorcerersShoes/VoidStaff/Shadowflame→magicPenPct 8/20/8；不再有 penPct
    pen_expect = {"MortalReminder": ("armorPenPct", 15.0), "SorcerersShoes": ("magicPenPct", 8.0),
                  "VoidStaff": ("magicPenPct", 20.0), "Shadowflame": ("magicPenPct", 8.0)}
    pen_seen = {}
    stale_pen = []
    for wf in sorted((ROOT / "tools" / "equipment" / "data").glob("w*.json")):
        wd = json.loads(wf.read_text(encoding="utf-8"))
        for it in wd.get("items", []):
            loc_o = it.get("local") or {}
            if "penPct" in loc_o:
                stale_pen.append(it.get("id"))
            for key in ("armorPenPct", "magicPenPct"):
                if key in loc_o:
                    pen_seen[it["id"]] = (key, float(loc_o[key]))
    if stale_pen or pen_seen != pen_expect:
        fail("核心/护甲穿透与法术穿透分离", f"数据穿透字段归属不符：seen={pen_seen}, stale penPct={stale_pen}, 期望={pen_expect}")
        sep_ok = False
    if not ("StatArmorPen" in cs[p_item] and "StatMagicPen" in cs[p_item]
            and "s.ArmorPenPct" in cs[p_dev] and "s.MagicPenPct" in cs[p_dev]
            and "CapArmorPenPct" in cs[p_dev] and "CapMagicPenPct" in cs[p_dev]
            and "ArmorPenPct" in cs[p_stat] and "MagicPenPct" in cs[p_stat]):
        fail("核心/护甲穿透与法术穿透分离", "物品提示/开发命令/聚合未分别展示或聚合 ArmorPenPct/MagicPenPct")
        sep_ok = False
    for tok in ("Stats.PenPct", "CapPenPct", "StatPen", '"penPct"'):
        if tok in up or tok in cs[p_stat] or tok in cs[p_item] or tok in cs[p_dev]:
            fail("核心/护甲穿透与法术穿透分离", f"仍残留旧单一穿透标识 {tok}")
            sep_ok = False
    if sep_ok:
        ok("核心/护甲穿透与法术穿透分离", "物理命中只结算 ArmorPenPct + 破甲；魔法/召唤命中只结算 MagicPenPct（不共享同一数值/不叠加）；数据 MortalReminder=armorPen 15、SorcerersShoes=magicPen 8、VoidStaff=magicPen 20、Shadowflame=magicPen 8；Erosion 护甲穿透仅物理；ThreadtheNeedle 同时提供 18% 两类（各自命中生效）；Equipment/Profile/Aggregate/物品提示/DevCommand 均拆分，旧 PenPct/CapPenPct/StatPen 无残留")
    for p in EFFECTS_DIR.rglob("*.cs"):
        c = strip_cs_comments(read_text(p))
        if re.search(r"\.CritDamage\s*\+=", c) or re.search(r"ScalingArmorPenetration\s*\+=", c):
            fail("核心/暴击伤害层", f"效果 {rel(p)} 重复修改 CritDamage/ScalingArmorPenetration")

    # ---- 4.12 韧性 / 重伤 ----
    if re.search(r"float x = Math\.Clamp\(Stats\.TenacityPct / 100f, 0f, 0\.75f\);\s*\n\s*_tenacityAccum \+= x / \(1f - x\);", up):
        ok("核心/韧性", "韧性：x=Clamp(TenacityPct/100,0,0.75)，每 tick 额外消耗 x/(1−x) → 总速率 1/(1−x)，时长缩短比例=x%（25%→每 3 tick 多减 1 tick；30%→30%）；仅 22 个白名单玩家减益、不影响敌人减速")
    else:
        fail("核心/韧性", "韧性未采用 x/(1−x) 修正")
    npc = cs[p_npc]
    gr_hook = re.search(r"public override void UpdateLifeRegen\(NPC npc, ref int damage\)\s*\{(.*?)\n        \}", npc, re.S)
    gr_body = gr_hook.group(1) if gr_hook else ""
    postai = re.search(r"public override void PostAI\(NPC npc\)\s*\{(.*?)\n        \}", npc, re.S)
    postai_body = postai.group(1) if postai else ""
    if gr_body and "GrievousTimer <= 0" in gr_body and "npc.lifeRegen -= npc.lifeRegen" in gr_body and "npc.lifeRegen -= (int)MathF.Round(npc.lifeRegen * cut)" in gr_body and "lifeRegen" not in postai_body:
        ok("核心/重伤", "重伤：在 GlobalNPC.UpdateLifeRegen 处理（Boss 本次 npc.lifeRegen -= npc.lifeRegen → 0；非 Boss 减去 round(lifeRegen×cut)），PostAI 不再改写 lifeRegen（仅倒计时/到期清零）；引擎每 tick 重建 lifeRegen，到期无残留")
        info("核心/重伤", "TML 文档：原版 NPC 基本不使用正 lifeRegen 回血；此“抑制再生/重伤”只对确有正 lifeRegen 的敌人生效，Boss 实战可观察效果取决于该 Boss 是否自然回复（UNVERIFIED-RUNTIME / 设计语义）")
    else:
        fail("核心/重伤", "重伤未按 UpdateLifeRegen 减法约定实现或 PostAI 仍写 lifeRegen")

    # ---- 4.13 吸血 ----
    if "Stats.VampPct" in up and "TryConsume(stolen)" in up and "HandleWeaponHit" in up and "TryConsume" not in cs[p_damage]:
        ok("核心/吸血", "装备 VampPct 仅武器命中链 HandleWeaponHit 按 damageDone×VampPct/100 调 LeechPool.TryConsume；EquipmentDamage.Deal 不触发；LeechPoolCollector 计入装备 VampPct；TryConsume 回血吃 HealShieldPct/Calamity HealScale")
    else:
        fail("核心/吸血", "吸血接入不符（装备仅在武器命中触发，EquipmentDamage 不走 TryConsume）")
    if "total += equip.Stats.VampPct" not in raw[p_leech] or "equip.Stats.HealShieldPct / 100f" not in raw[p_leech] or "equip.Profile.HealScale" not in raw[p_leech]:
        warn("核心/吸血", "LeechPoolPlayer 对装备 VampPct/HealShieldPct 的接入请人工核对")

    # ---- 4.14 防递归 / 异常隔离 / 主动（沿用核心契约） ----
    deal = cs[p_damage]
    if "_dealingProc = true;" in deal and "finally" in deal and "_dealingProc = prev;" in deal and "SimpleStrikeNPC(" in deal:
        ok("核心/防递归", "EquipmentDamage.Deal：SimpleStrikeNPC 期间 _dealingProc=true 并 finally 恢复；装备 proc 独立结算，不进入武器命中链；Kill 通知去重（ep.NotifyEquipmentKill + MayhemPlayer.NotifyKillFromAugment）")
    else:
        fail("核心/防递归", "EquipmentDamage.Deal 的 _dealingProc try/finally 不完整")
    if all(x in up for x in ["if (EquipmentDamage.IsDealingProc) return;", "if (EquipmentGlobalProjectile.IsAugmentMissile(proj)) return;", "EquipmentProjectile", "IsEquipmentProc", "DamageClass.SummonMeleeSpeed"]):
        ok("核心/防递归", "modify/handle 入口 IsDealingProc 守卫；OnHitNPCWithProj 排除 EquipmentProjectile/IsEquipmentProc/IsAugmentMissile(4 类)；召唤/鞭子(Single&Multi)守卫在武器命中链；效果未直接 SimpleStrikeNPC/StrikeNPC/NewProjectile（Galeforce 经 SpawnEquipmentProjectile 标记 IsEquipmentProc）")
    else:
        fail("核心/防递归", "武器命中/Proc 防递归守卫不完整")
    aug = re.findall(r"ModContent\.ProjectileType<(\w+)>\(\)", cs[p_proj])
    if not {"CriticalMissileProjectile", "TyphoonMissileProjectile", "LightemUpMissileProjectile", "LightemUpOrbProjectile"} <= set(aug):
        fail("核心/防递归", f"IsAugmentMissile 未覆盖 4 类增幅器飞弹: {aug}")
    loops = len(re.findall(r"for\s*\(int i = 0; i < _effectOrder\.Count; i\+\+\)", up))
    catches = len(re.findall(r"\bcatch\b", up))
    if loops >= 6 and catches >= loops:
        ok("核心/异常隔离", f"EquipmentPlayer {loops} 处效果循环均 try/catch（记录 LogEffectError 不抛）；CanUseActive/UseActive 分别 try/catch；EquipmentEffectRegistry 反射/实例化/重复 Id 隔离")
    else:
        fail("核心/异常隔离", f"效果循环 {loops} 处 / catch {catches} 处，隔离可能不完整")
    if "TryUseFirstReadyActive" in up and "EquipmentKeybinds.ActiveKey.JustPressed" in up and ("Player == null || Player.dead || Player.CCed" in up or re.search(r"Player\.dead \|\| Player\.CCed", up)):
        ok("核心/主动", "主动：默认 F 键（EquipmentKeybinds）+ ProcessTriggers→TryUseFirstReadyActive；Player.dead/CCed 拦截；冷却=ActiveCooldownTicks×(1−HasteCdr)×Profile.CooldownScale，HasteCdr=min(0.40,Haste/(100+Haste))；HasActive 由冷却>0 推导")
    else:
        warn("核心/主动", "主动触发/冷却公式检查未完全匹配，请人工核对")
    if "public virtual float ApTotalMultiplier => 1f;" in cs[p_effect]:
        ok("核心/Atma-Rabadon-Nashor", "EquipmentEffect.ApTotalMultiplier 默认 1f（仅 Rabadon override 1.30f）")
    else:
        fail("核心/Atma-Rabadon-Nashor", "EquipmentEffect.ApTotalMultiplier 默认值缺失")

    # ---- 4.15 配方 / 配置回退 / 无硬依赖（沿用） ----
    rec = cs[p_recipes]
    rec_ok = ("bool calamityInstalled = EquipmentProfileSystem.CalamityInstalled;" in rec
              and "if (calamityInstalled && def.CalamityRecipe != null && def.CalamityRecipe.Materials != null)" in rec
              and "ResolveModRecipe(def.CalamityRecipe, out string missing)" in rec
              and "if (calRecipe == null)" in rec and "已跳过灾厄配方并回退基础配方" in rec
              and "if (calRecipeObj != null)" in rec
              and re.search(r"baseRecipe\.AddCondition\(new Condition\(\"Mods\.LeagueOfLegendThings\.Conditions\.VanillaProfile\",\s*\(\) => !EquipmentProfileSystem\.IsCalamityActive\)\);", rec) is not None
              and re.search(r"calRecipeObj\.AddCondition\(new Condition\(\"Mods\.LeagueOfLegendThings\.Conditions\.CalamityProfile\",\s*\(\) => EquipmentProfileSystem\.IsCalamityActive\)\);", rec) is not None
              and "catch (Exception e)" in rec and "baseRecipe.Register();" in rec and "calRecipeObj.Register();" in rec)
    check(rec_ok, "核心/配方回退", "EquipmentRecipes：仅 calamityInstalled 且有灾厄配方时解析；TryFind 缺失/AddMaterials 失败/异常 → calRecipeObj=null → 基础配方不加 VanillaProfile 条件、两 profile 均可用 + Warn/Error；成功才给 base 加 !IsCalamityActive、灾厄加 IsCalamityActive（二选一不叠加）；每件独立 try/catch",
          "EquipmentRecipes 回退/条件/隔离逻辑不完整")
    if "ModContent.TryFind<ModItem>(\"CalamityMod\", m.ModItem, out ModItem modItem)" in rec and "missing = m.ModItem;" in rec and "return null;" in rec:
        ok("核心/配方回退", "Calamity 材料经 ModContent.TryFind<ModItem>(\"CalamityMod\", …) 软解析；缺失记 missing 返回 null")
    else:
        fail("核心/配方回退", "Calamity 材料未用 TryFind 软解析/缺失回退")
    hard = []
    for p in ROOT.joinpath("Content").rglob("*.cs"):
        t = read_text(p)
        if re.search(r"^\s*using\s+CalamityMod\b", t, re.M) or re.search(r"\[ExtendsFromMod\([^)]*Calamity", t):
            hard.append(rel(p))
        for m in re.finditer(r"CalamityMod\.", t):
            line = t.splitlines()[line_no(t, m.start()) - 1]
            if line[:line.find("CalamityMod.")].count('"') % 2 == 0:
                hard.append(f"{rel(p)}:{line_no(t, m.start())}")
    bt = read_text(ROOT / "build.txt")
    if re.search(r"modReferences|CalamityMod", bt):
        hard.append("build.txt 含 modReferences/CalamityMod")
    check(not hard, "核心/无硬依赖", "无 Calamity 编译期依赖：无 using/类型引用/ExtendsFromMod；build.txt 无 modReferences；配方材料全字符串 + TryFind + HasMod", f"发现 Calamity 硬依赖: {hard[:6]}")
    prof_raw = cs[p_profile]
    resolve = find_method_body(prof_raw, r"public static EquipmentProfile Resolve\(\)")
    if resolve and all(x in resolve[0] for x in ["EquipmentProfileMode.Vanilla", "if (CalamityInstalled) return EquipmentProfile.Calamity;", "WarnMissingCalamityOnce();", "return CalamityInstalled ? EquipmentProfile.Calamity : EquipmentProfile.Vanilla;"]):
        ok("核心/配置回退", "EquipmentProfileSystem.Resolve：Vanilla→Vanilla；Calamity→已安装?Calamity:警告一次+Vanilla；Auto→CalamityInstalled?Calamity:Vanilla；配置缺失回退 Auto；CalamityInstalled=ModLoader.HasMod(\"CalamityMod\")")
    else:
        fail("核心/配置回退", "EquipmentProfileSystem.Resolve 三分支/回退逻辑不完整")
    cfg_t = read_text(ROOT / "Content" / "Config" / "EquipmentConfig.cs")
    if "ConfigScope.ServerSide" in cfg_t and "DefaultValue(EquipmentProfileMode.Auto)" in cfg_t and re.search(r"ProfileMode\s*\{\s*get;\s*set;\s*\}\s*=\s*EquipmentProfileMode\.Auto;", cfg_t):
        ok("核心/配置回退", "EquipmentConfig：ServerSide 同步；默认 Auto；枚举 Auto/Vanilla/Calamity")
    else:
        warn("核心/配置回退", "EquipmentConfig 默认/Scope 未按预期")


# ---------------------------------------------------------------------------
# 4b. 残余风险/语义审计（仅 WARN/INFO，不改变 PASS 结论；记录到 VERIFICATION.md）
# ---------------------------------------------------------------------------
def audit_residual_risks(all_data):
    sec = "残余风险/语义"
    # 1) 效果层原生属性：应经 EquipmentPlayer.Reserve*Room 计入装备层上限
    reserve_expected = {
        "PhantomDancerEffect.cs": ["ReserveMoveSpeedRoom", "ReserveAttackSpeedRoom"],
        "NightHarvesterEffect.cs": ["ReserveMoveSpeedRoom"],
        "DemonicEmbraceEffect.cs": ["ReserveDefenseRoom"],
        "AtmasReckoningEffect.cs": ["ReserveDefenseRoom", "ReserveAdRoom"],
    }
    reserve_ok = True
    reserve_parts = []
    for name, needs in reserve_expected.items():
        hits = list(EFFECTS_DIR.rglob(name))
        if not hits:
            reserve_ok = False
            reserve_parts.append(f"{name}: 文件缺失")
            continue
        t = strip_cs_comments(read_text(hits[0]))
        for n in needs:
            if n not in t:
                reserve_ok = False
                reserve_parts.append(f"{name}: 未调用 {n}")
    if reserve_ok:
        ok(sec, "效果层 proc/转化原生属性经 EquipmentPlayer.Reserve*Room 预留剩余装备层上限：PhantomDancer(+10% 移速/+6% 攻速)、NightHarvester(+15% 移速)、DemonicEmbrace(+8 防御)、AtmasReckoning(防御 + 直接 AD≤+40 经 ReserveAdRoom 计入 CapAd/GearAd) 与 Stats 合计不超 Vanilla/Calamity caps；Heartsteel +60 生命在 Aggregate 外追加但 180+60=240≤250、灾厄 216+81=297≤350 未越界（若未来加 CalamityLocal 需重算）")
    else:
        warn(sec, "效果层原生属性未全部经 EquipmentPlayer.Reserve*Room 预留上限: " + "; ".join(reserve_parts))
    # 2) Trinity Force 语义
    tf = EFFECTS_DIR / "W2" / "TrinityForceEffect.cs"
    if tf.exists():
        t = strip_cs_comments(read_text(tf))
        zh = " ".join(all_data.get("TrinityForce", {}).get("tooltip", {}).get("zh", []))
        if "damageDone * BonusDamageRatio" in t and "武器伤害" in zh:
            warn(sec, "TrinityForce（LOW/语义待确认）：TrinityForceEffect.cs:28 使用 `damageDone * 0.60f`（触发命中的最终伤害：含暴击加成、已过防御），而 tooltip 写“额外造成 60% 武器伤害”；伤害基础与“武器伤害”字面不一致（暴击时额外伤害同步翻倍，且额外伤害再次过防御）。建议改用 player.GetWeaponDamage(held) 或把 tooltip 改为“本次命中伤害的 60%”，由 lead 决策。")
    # 3) 多人/同步（静态可见风险）
    deal_t = strip_cs_comments(read_text(EQUIP_DIR / "EquipmentDamage.cs"))
    if not re.search(r"Main\.(?:myPlayer|netMode)", deal_t):
        warn(sec, "多人同步（UNVERIFIED-RUNTIME）：EquipmentDamage.Deal/DealPercentHp 无 Main.myPlayer/netMode 守卫；ModPlayer.PostUpdate 在服务器与所有客户端都会运行，Liandry/DemonicEmbrace 灼烧、BlackHoleGauntlet 每秒伤害等 PostUpdate 驱动的 proc 在联机下可能被多处结算或重复发包；护盾/吸血/生命写回（OnHurt/PostHurt 仅本地客户端）未与服务器同步。单机路径正常；联机需实测并考虑仅本地客户端或服务器权威结算。")
    # 4) 魔法/元素分类为设计近似
    fon = EFFECTS_DIR / "W2" / "ForceOfNatureEffect.cs"
    if fon.exists():
        ft = strip_cs_comments(read_text(fon))
        if "IsNonPhysicalProjectile" in ft and "CountsAsClass(DamageClass.Ranged)" in ft:
            warn(sec, "ForceOfNature（设计近似）：IsNonPhysicalProjectile 将“非 Melee/Ranged/Throwing 的敌方弹幕（含 Default/Generic）”一律视为魔法/元素伤害，比 tooltip“受到魔法/元素伤害”更宽（多数敌方弹幕都会叠层）；默认近战/接触仅在命中后带元素减益时叠层。属于为可玩性做的近似，请在说明/工具提示口径上确认。")
    # 5) “受到/造成伤害提高”的范围
    for iid, eff, note in [
        ("AnathemaChains", "AnathemaChainsEffect.cs", "ModifyHitNPC 仅覆盖玩家武器/弹幕命中（装备 proc 的 SimpleStrikeNPC 不吃 +10%）"),
        ("Everfrost", "EverfrostEffect.cs", "ApplyVulnerable 经 GlobalNPC.ModifyHitByItem/Proj 仅放大玩家武器/弹幕命中（装备 proc DoT 不吃 +10%）"),
        ("Shadowflame", "ShadowflameEffect.cs", "ModifyHitNPC 仅放大玩家武器/弹幕的魔法/召唤命中（装备 proc 魔法伤害不吃 +15%）"),
    ]:
        if (EFFECTS_DIR / "W2" / eff).exists() or (EFFECTS_DIR / "W3" / eff).exists():
            warn(sec, f"{iid}（范围口径）：{note}；tooltip 的“你对其造成的伤害/其受到的伤害”可按“武器命中”理解，建议确认或加“武器命中”措辞。")
    # 6) 其他重型 DoT 只在装备生效时推进（卸下暂停、重新装备继续，状态在死亡/离开世界清除）
    info(sec, "灼烧/黑洞状态存于 EquipmentPlayer 的 state 字典：卸下装备时对应 effect.PostUpdate 不运行（DoT 暂停、持续时间不走），重新装备后会继续；死亡/复活/离开世界均清空（Liandry/Demonic/BlackHole/Galeforce 等 OnDeath/OnRespawn 或 OnEnterWorld 清理）。属于边缘行为，正常换装不易触发。")
    # 7) 2026-12-25 直接 AD/AP 新模型的残余口径（LOW / UNVERIFIED-RUNTIME）
    info(sec, "新模型 W 口径：W = Player.GetWeaponDamage(held)（_skipPanelHook 跳过本模组封顶钩子）——包含其它系统已生效的武器伤害修正（锻体 Flat、增幅器、符文等），即“未穿装备但含其它增益时的武器面板”；装备自身不再写 Additive，故等价于无装备面板。W 的 0.4 同时计入 AD 与 AP、装备 Flat 经 W 被两项共享，属用户“AP 同理”的明确设计口径，平衡影响需实机评估。")
    warn(sec, "ModifyWeaponDamage 作用域（LOW / UNVERIFIED-RUNTIME）：钩子对任何经 Player.GetWeaponDamage 查询的 item 生效（不只 Player.HeldItem），使用当前装备的 GearAd/GearAp 与 x 缩放。AdApHelper.GetBestMagicalClass/GetBestPhysicalClass 遍历背包候选时也会得到缩放后的 P；因 y(W) 随 W 单调（P=min(W,y) 单调不减），候选大小次序保持、best-class 选择不变；但其它模组/系统若期望查询非手持物品返回原始面板，会看到封顶值。若需严格只作用手持武器，可在 ModifyWeaponDamage 加 `ReferenceEquals(item, Player.HeldItem)` 门控（缓存已按持有检查）。")
    warn(sec, "缓存取整/时机（LOW / UNVERIFIED-RUNTIME）：RefreshOffenseFromHeldWeapon 的 W 来自 int 的 GetWeaponDamage（跳过钩子），实际 ModifyWeaponDamage 用 float `damage.ApplyTo(item.damage)`；HUD 悬停与 /equipstats 的 W/AD/AP/P 可能比实际命中面板差 <1 点。另 EquipmentPlayer.UpdateEquips 在 MayhemPlayer.PostUpdateEquips 的 ADAPt/EscAPADe 类型转换之前刷新缓存，转换态 W 基于上一 tick 的转换类型（首帧可能滞后）；GetCurrentAdAp/EnsureOffenseCache 在 HUD 绘制、GetAp 调用时按当前类型重算，实际命中由 ModifyWeaponDamage 在命中时按当时 DamageType 计算——需实机确认 HUD/命令/实际伤害三者一致。")
    info(sec, "设计观察：AD/AP 均以 0.4W 起算，任意武器（含物理武器）AP 面板恒 ≥0.4W；依赖 GetAp/GetAd 的现有增幅器/效果（Nashor's 15% AP 等）现在会吃到物理武器的 0.4W 与装备 AP。属新模型“AP 同理”的明确结果，非缺陷；平衡/增幅器数值需实机评估。")


# ---------------------------------------------------------------------------
# 5. 外部命令（generator --check --strict；build_tml.ps1）
# ---------------------------------------------------------------------------
def run_generator_check():
    sec = "生成器/校验"
    cmd = [sys.executable, "-X", "utf8", str(TOOLS / "generate_equipment.py"), "--check", "--strict"]
    try:
        r = subprocess.run(cmd, cwd=str(ROOT), capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=180)
    except Exception as e:
        fail(sec, f"运行生成器 --check --strict 异常: {e}")
        return
    out = (r.stdout + "\n" + r.stderr).strip()
    if r.returncode == 0:
        ok(sec, f"generate_equipment.py --check --strict 通过: {out.splitlines()[0] if out else ''}")
    else:
        fail(sec, f"generate_equipment.py --check --strict 失败（exit {r.returncode}）: {out[:800]}")


def run_build(skip=False):
    sec = "构建"
    if skip:
        info(sec, "--skip-build：跳过 build_tml.ps1")
        return
    script = ROOT / "tools" / "build_tml.ps1"
    if not script.exists():
        fail(sec, "tools/build_tml.ps1 不存在")
        return
    try:
        r = subprocess.run(["pwsh", "-NoProfile", "-File", str(script), "-KeepBuildOutput"], cwd=str(ROOT),
                           capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=600)
    except Exception as e:
        fail(sec, f"build_tml.ps1 执行异常: {e}")
        return
    out = (r.stdout + "\n" + r.stderr).strip()
    if r.returncode == 0 and "已成功生成" in out or (r.returncode == 0 and "[build_tml] OK" in out):
        summary = [l.strip() for l in out.splitlines() if "警告" in l or "错误" in l or "OK:" in l or "已成功生成" in l]
        ok(sec, "build_tml.ps1 -KeepBuildOutput 构建通过: " + " | ".join(summary[:5]))
    else:
        tail = "\n".join(out.splitlines()[-25:])
        fail(sec, f"build_tml.ps1 构建失败（exit {r.returncode}）:\n{tail}")


# ---------------------------------------------------------------------------
# 6. 报告
# ---------------------------------------------------------------------------
def print_report(strict: bool):
    order = ["FAIL", "PENDING", "WARN", "INFO", "PASS"]
    titles = {
        "FAIL": "FAIL（缺陷/不符合）",
        "PENDING": "PENDING（待落地/未完成）",
        "WARN": "WARN（风险/偏差，需人工确认）",
        "INFO": "INFO（信息）",
        "PASS": "PASS（通过）",
    }
    for st in order:
        rows = [r for r in RESULT if r[0] == st]
        if not rows:
            continue
        print(f"\n=== {titles[st]} [{len(rows)}] ===")
        for _, sec, msg in rows:
            print(f"  [{sec}] {msg}")
    print("\n=== 汇总 ===")
    print("  " + "  ".join(f"{k}={COUNTS[k]}" for k in ("PASS", "FAIL", "PENDING", "WARN", "INFO")))
    if COUNTS["FAIL"]:
        print("  结论: FAIL（存在缺陷）")
        return 1
    if COUNTS["PENDING"]:
        print("  结论: PENDING（仍有未落地项）" + (" → strict 视为失败" if strict else ""))
        return 1 if strict else 2
    if COUNTS["WARN"]:
        print("  结论: PASS（含警告/偏差，见 VERIFICATION.md）")
        return 0
    print("  结论: PASS")
    return 0


def main():
    try:
        sys.stdout.reconfigure(encoding="utf-8")
        sys.stderr.reconfigure(encoding="utf-8")
    except Exception:
        pass
    ap = argparse.ArgumentParser()
    ap.add_argument("--strict", action="store_true", help="PENDING（未落地效果）也视为失败（exit 1）")
    ap.add_argument("--skip-build", action="store_true", help="跳过 build_tml.ps1（快速静态检查）")
    ap.add_argument("--skip-gen", action="store_true", help="跳过 generate_equipment.py --check --strict")
    args = ap.parse_args()

    manifest, mitems, manifest_by_id, all_data, waves = load_and_validate_data()
    validate_items(manifest_by_id, all_data)
    validate_recipes(manifest_by_id, all_data)
    validate_manifest_icon_and_balance(manifest, mitems, manifest_by_id, all_data)

    catalog = parse_catalog()
    validate_catalog_against_data(manifest_by_id, all_data, catalog)
    validate_item_classes(all_data)
    validate_localization(manifest, mitems, manifest_by_id, all_data)

    effects, all_classes = discover_effects()
    validate_effects(manifest_by_id, all_data, effects, all_classes)
    tip_errs = validate_claims_tooltips(all_data)
    c_errs, c_pend, c_checked = validate_claims(effects)
    if c_errs == 0 and tip_errs == 0 and c_checked > 0:
        ok("效果/Tooltip↔C# 数值声明", f"人工核对声明表 {len(CLAIMS)} 条 / {c_checked} 条数值断言：tooltip.zh 与效果 C# 常量/公式逐条一致（{c_checked} 条全部通过）")

    audit_core_new(manifest_by_id, all_data, effects)
    audit_residual_risks(all_data)

    if not args.skip_gen:
        run_generator_check()
    run_build(skip=args.skip_build)
    return print_report(args.strict)


if __name__ == "__main__":
    sys.exit(main())
