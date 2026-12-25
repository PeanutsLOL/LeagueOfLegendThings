# 装备数据（Equipment Data）Schema · v1

> 本文件是 `tools/equipment/data/w*.json` 的唯一规范。装备数据由
> `tools/equipment/generate_equipment.py` 生成：
> - `Content/Systems/Equipment/EquipmentCatalog.Generated.cs`（运行时数据表）
> - `Content/Items/Equipment/<Stage>/<Id>.cs`（轻量 ModItem 类）
> - `Localization/*_Mods.LeagueOfLegendThings.hjson` 中的 `Equipment` 段与 `Items` 名称
> - `tools/equipment/balance_sheet.csv`、`tools/equipment/manifest.json` 的 `lr`
>
> **不要手写**生成物；只改本目录下的 JSON，然后运行生成器。

## 文件与归属

| 文件 | 内容 | 负责人 |
|---|---|---|
| `w0.json` | T0 多兰 5 件 + 法师之靴 + 铁板靴 + 荆棘之甲 + 振奋盔甲 + 幻影之舞（10 件） | lead |
| `w1.json` | 其余 T1（玛莫提乌斯、瑞莱、莫雷洛、狂战士胫甲、明朗之靴、水银之靴、轻灵之靴）+ T2 8 件（15 件） | w1 |
| `w2.json` | T3 9 件 + 心之钢（10 件） | w2 |
| `w3.json` | T4 棱彩 10 件 + 斗魂专属传说 2 件（12 件） | w3 |
| `calamity_recipes.json` / `calamity_local.json` | 灾厄 profile 的材料替换与数值覆写（可缺省） | calamity |

`items` 数组里每个对象必须且只能对应 `manifest.json` 中的一件装备（47 件全覆盖，不重不漏）。
`id` 必须与 manifest 一致；`zh`/`en` 名称从 manifest 读取，数据里不要再写名字。
`stage` 规则（生成器校验）：
- manifest 的 `stage` 为 `T0` / `T1` / `T2` / `T3`：数据 `stage` 相同；`kind` 为 `Starter`（仅 T0）或 `Legendary`。
- manifest 的 `stage` 为 `Boots`：数据 `stage` 为 `T1`，`kind` 为 `Boots`。
- manifest 的 `stage` 为 `T4-Prismatic`：数据 `stage` 为 `T4`，`kind` 为 `Prismatic`。
- manifest 的 `stage` 为 `T4-ArenaLegendary`：数据 `stage` 为 `T4`，`kind` 为 `ArenaLegendary`。

## 单件结构

```json
{
  "id": "DoranBlade",
  "kind": "Starter",
  "stage": "T0",
  "ep": 35,
  "tags": ["AD", "Sustain"],
  "role": "Starter AD / sustain",
  "lr": { "ad": 10, "hp": 150, "lifesteal": 2.5, "patch": "V26.x" },
 "local": { "ad": 10, "maxLife": 30, "vampPct": 2 },
  "passive": null,
  "tooltip": { "zh": [], "en": [] },
  "flavor": { "zh": "……", "en": "..." },
  "recipe": {
    "station": "IronAnvil",
    "materials": [
      { "group": "IronLeadBar", "count": 8 },
      { "item": "Ruby", "count": 1 }
    ]
  }
}
```

### 顶层字段

| 字段 | 类型 | 必填 | 说明 |
|---|---|---|---|
| `id` | string | 是 | 与 manifest 的 `id`、图标文件名、Item 类名一致（PascalCase） |
| `kind` | string | 是 | `Starter` / `Legendary` / `Boots` / `Prismatic` / `ArenaLegendary` |
| `stage` | string | 是 | `T0` `T1` `T2` `T3` `T4`（规则见上） |
| `ep` | int | 是 | 装备点数：T0 35 / Boots 60 / Legendary 100 / Prismatic 150 / ArenaLegendary 100 |
| `tags` | string[] | 是 | 1–4 个英文定位标签，如 `AD` `AP` `Crit` `Tank` `Sustain` `Active` `OnHit` `Spellblade` `AoE` |
| `role` | string | 否 | manifest 的 role，可照抄，仅审计用 |
| `lr` | object | 是 | LoL 原始数值（审计/平衡表用；不直接生效）。键自选但请统一：`ad` `ap` `hp` `armor` `mr` `attackSpeed` `critChance` `critDamage` `abilityHaste` `mana` `manaRegen` `moveSpeed` `lifesteal` `omnivamp` `healShieldPower` `armorPen` `magicPen` `lethality` `tenacity` + `patch`。**有 Data Dragon 实测值时用实测值（`source: "Data Dragon 16.24.1"`, `patch: "V16.24.1"`）；只有被计划刻意调整/无法对应时才用 `source: "estimate"`** |
| `local` | object | 是 | 实际生效的本地属性（见下表）。纯被动/主动数值不写进 `local`，写进效果代码与 `tooltip` |
| `passive` | string\|null | 是 | 非纯属性效果的 id；与装备 `id` 相同；**纯属性装写 `null`**。非 `null` 时必须在 `Content/Systems/Equipment/Effects/` 有对应 `EquipmentEffect` 子类（`Id == passive`） |
| `tooltip` | object | 是 | `{ "zh": [行...], "en": [行...] }`：唯一被动/主动/特殊机制的说明，**不要重复 `local` 属性行**；无效果时为 `[]`。每行尽量 ≤ 60 个中文字符；主动装备必须写明按键（默认 F）、冷却、持续/上限、Boss 适配 |
| `flavor` | object | 否 | `{ "zh": "...", "en": "..." }` 一行风味文本；可省略 |
| `recipe` | object | 是 | 见下 |

### `local` 字段（全部可省略，默认 0；单位=工具提示显示单位）

| 字段 | 单位 | 上限（Vanilla profile） | 说明 |
|---|---|---|---|
| `ad` | 点（`60` = +60 攻击力） | 100 | **直接 AD**（2026-12-25 改版）：参与 `最终AD = 0.4×物理W + 0.6×装备AD合计`、面板曲线，并经 `ApplyOffense` 换算为物理伤害类别 Additive 增伤 `AD/(AD+200)`；工具提示直接显示 `+{0} 攻击力` |
| `ap` | 点（`80` = +80 法术强度） | 150 | **直接 AP**：法术/召唤武器 `最终AP = 0.4×W + 0.6×装备AP合计`；并换算为魔法/召唤伤害类别 Additive 增伤 `AP/(AP+200)`；Rabadon 的 `ApTotalMultiplier ×1.30` 对装备 AP 合计生效后再封顶 |
| `attackSpeedPct` | 百分点（`12` = +12%） | 45 | 加法攻速 |
| `attackSpeedTarget` | 字符串 | — | `Physical`（默认，近战+远程）/ `Magic` / `All` |
| `critChancePct` | 百分点（`25` = +25%） | 75 | 总暴击率可超过 100%，装备层只封顶 +75 |
| `critDamageBonus` | 倍率（`0.15` = +15% 暴击伤害，2.00→2.15） | 0.40 | 真实暴击倍率层 |
| `maxLife` | 点 | 250 | 最大生命 |
| `defense` | 点 | 70 | 护甲/魔抗按 §5.2 统一折算后的防御值 |
| `mana` | 点 | 150 | 最大法力 |
| `manaRegen` | 点/秒 | 3 | 装备提供的额外法力回复（直接回复，非战斗外） |
| `moveSpeedPct` | 百分点（`8` = +8% 移速） | 20 | 加法移速（`Player.moveSpeed += pct/100`） |
| `vampPct` | 百分点（`4` = 4% 生命偷取） | 12 | 走 LeechPool；仅武器命中触发，装备 proc 不触发 |
| `healShieldPct` | 百分点（`15` = +15%） | 25 | 治疗与护盾强度（作用于装备/增幅器治疗与护盾，以及吸血池回血） |
| `armorPenPct` | 百分点（`15` = 15% 护甲穿透） | 30（Vanilla；Calamity 35） | **护甲穿透**：只在物理命中经 `ScalingArmorPenetration` 加法注入（≤100%），不加真实伤害；与破甲相加 |
| `magicPenPct` | 百分点（`20` = 20% 法术穿透） | 30（Vanilla；Calamity 35） | **法术穿透**：只在魔法/召唤命中经 `ScalingArmorPenetration` 加法注入（≤100%），不加真实伤害；不与护甲穿透/破甲叠到同一命中 |
| `tenacityPct` | 百分点（`25` = 25%） | 25 | 减益时长缩短；装备的减速对敌人不因此衰减 |
| `haste` | 技能急速点 | CDR 封顶 40%（AH≈66.7） | 只作用于装备主动冷却：`CDR = AH/(100+AH)` |

> **AD/AP 模型（2026-12-25 用户改版，取代原 `adPct/apPct` 百分比模型）**：
> - **武器 40% 按武器伤害类型归属**：物理武器（Melee/Ranged/Throwing/Default）→ `最终AD = 0.4 × W + 0.6 × 装备AD合计`，`最终AP = 0.6 × 装备AP合计`；魔法/召唤武器（Magic/Summon/MagicSummonHybrid/SummonMeleeSpeed）→ `最终AP = 0.4 × W + 0.6 × 装备AP合计`，`最终AD = 0.6 × 装备AD合计`；`W` = 未穿装备时的手持武器原始面板。异类装备属性（物理武器上的 AP 装、法术武器上的 AD 装）仍计入对应属性。
> - `最终武器面板 = min(W, y(x))`；`y(x) = (AD+AP)×0.9 + Δ×g((x-1)/(N-1))`，`g(t)=t^p`，`p=0.75`，`Δ = 0.10×(AD+AP)`，`N=7`，`x = clamp(有效装备件数, 1, 7)`。等价于 `y = (AD+AP)×(0.9 + 0.1×t^0.75)`，其中 `AD+AP = 0.4×W + 0.6×(装备AD+装备AP)`。空装时 `P=0.36×W`，7 件纯防御装 `P=0.40×W`，AD/AP 装备按曲线把面板拉回 `W` 且不会超过 `W`。
> - `最终AD/AP` 与 `最终武器面板` 由 `EquipmentStatSystem` 计算、`EquipmentPlayer.ModifyWeaponDamage` 应用；**AD/AP 增伤（恢复伤害类别注入）**：`ApplyOffense` 将 `AD→物理类别`、`AP→魔法/召唤类别` 按递减公式 `bonus = stat/(stat+200)` 注入 Additive（`K=200`）；武器命中、吃 `GetPhysicalBonus/GetMagicalBonus` 的符文/增幅器均生效。基础面板仍 `P=min(W,y)`，有效武器面板为 `P×(1+武器类型增伤)`；装备固定 proc 仍走独立固定值/百分比结算，不吃该增伤。HUD 同时显示 AD/AP、面板变化与两条增伤百分比。
> - 装备 AD/AP 合计上限：Vanilla AD 400 / AP 700；Calamity AD 450 / AP 800；Calamity 下直接 AD/AP 基础值 ×1.10。Atma 的暴击转 AD（每 1% 暴击 +0.5 AD，最多 +40）计入装备 AD 合计并受上限约束。
> - **穿甲与法穿分离（2026-12-25 修复）**：`armorPenPct` 与 `magicPenPct` 独立累加、独立上限（Vanilla 各 30 / Calamity 各 35；`MultArmorPenPct/MultMagicPenPct=1`）；物理命中只结算 `ArmorPenPct` + 破甲，魔法/召唤命中只结算 `MagicPenPct`。当前数据：`MortalReminder.armorPenPct=15`；`SorcerersShoes.magicPenPct=8`、`VoidStaff.magicPenPct=20`、`Shadowflame.magicPenPct=8`；不再有单一 `penPct`。`Erosion` 的护甲穿透只在物理命中生效；`ThreadtheNeedle` 同时给 18% 护甲穿透与 18% 法术穿透（分别作用于对应命中）；`EquipmentItem`/`/equipstats` 分开展示两类穿透。
> - **海克斯 AD/AP（锻造器 + 增幅器全部）**：最终 AD/AP 还包含 `HexAd/HexAp = flat + pct × unitW`：`flat = GetPhysicalFlat/GetMagicalFlat`（属性锻造器 AD/AP/全伤固定点与 ADAPt/EscAPADe 固定点转换）；`pct = GetPhysicalBonus/GetMagicalBonus − 本 tick AD/AP 增伤注入`（BluntForce、WitchfulThinking、MasterofDuality、OminousPact、Goliath、HandOfBaron 适应之力、ADAPt/EscAPADe +15% 及转换结果等）；`unitW` 为剥离本类型海克斯直接 Additive/Flat 后的武器原始面板。`FinalAd/Ap = 类型基础贡献(unitW) + 装备 60% + HexAd/HexAp`；HUD 悬停显示两条增伤与 `HexAd/HexAp`，`/equipstats` 输出 `hexAD/hexAP`。海克斯不会因此被 AD/AP 增伤二次计算（增伤只按基础部分 `baseAd/baseAp`）。
> - **AD/AP 取值**：采用 `lr.ad` / `lr.ap`（Data Dragon 16.24.1 原始值）作为直接点数；`SteraksGage` 的 16.24.1 快照无基础 AD 词条，沿用其旧版 40 AD 作为 `local.ad: 40`（LR 保持原样，不伪造）。其余属性（攻速/暴击/生命/防御/法力/移速/吸血/治疗护盾/穿透/韧性/急速）仍按 §5.2 折算。
> - 其他属性折算参考（§5.2）：攻速 `LR×0.30`、暴击率 `×1.0`、暴击伤害 `LR×0.50`（百分点→倍率）、生命 `LR×0.20`、护甲 `×0.35`+魔抗 `×0.25`→防御、法力 `LR×0.25`、移速 `LR×0.25`、吸血 `×0.50`、治疗护盾 `×0.40`、穿透 `×0.50`、韧性 `×0.35`、技能急速 `CDR=AH/(100+AH)`。
> **计划 §6 已给明确数值的（如多兰、幻影之舞、无尽、死亡之帽、心之钢等）以计划为准**；未给出的按 EP 预算与阶段强度取整设计。
> 靴子固定移速通常 `moveSpeedPct: 7–10`（即 +0.07~+0.10 加法移速）；不要超过 12。

### `recipe`

```json
"recipe": {
  "station": "MythrilAnvil",
  "materials": [
    { "group": "IronLeadBar", "count": 15 },
    { "item": "HallowedBar", "count": 10 },
    { "item": "SoulofNight", "count": 8 }
  ]
}
```

- `station`：`IronAnvil`（铁砧/铅砧）、`MythrilAnvil`（秘银砧/山铜砧）、`AncientManipulator`（远古操纵机）。
- 每件 2–4 种材料；不要出现任何装备成品（包括本模组装备 id），不要引用 `ArenaPrism` 之外的模组物品。
- 材料可用 `"item"`（原版 `ItemID` 字段名）或 `"group"`（配方组）。允许的组：`IronLeadBar`、`MythrilOrichalcumBar`、`AnyWood`。
- 阶段 × 材料主题（与计划 §4.2/§4.4 一致）：
  - T0：`IronAnvil`；`IronLeadBar` + `Ruby` / `Wood` / `StoneBlock` / `FallenStar`。
  - Boots：`MythrilAnvil`；`HallowedBar` + `SoulofLight`/`SoulofNight` / `FrostCore` / `Feather` / `FallenStar`。
  - T1：`MythrilAnvil`；`HallowedBar` + `SoulofLight`/`SoulofNight` + `FrostCore` / `Feather` / `PixieDust` / `UnicornHorn` / `CrystalShard`。
  - T2：`MythrilAnvil`；`ChlorophyteBar` + `BeetleHusk` + `SoulofNight`/`SoulofLight`/`SoulofMight` + `FrostCore` / `Feather` / `TurtleShell`。
  - T3：`AncientManipulator`；`SpectreBar` / `ShroomiteBar` + `FragmentSolar`/`FragmentVortex`/`FragmentNebula`/`FragmentStardust` + `SoulofMight`/`SoulofSight`/`SoulofFright` + `Ectoplasm` / `FrostCore`。
  - T4 心之钢：`AncientManipulator`；`LunarBar` + `FragmentSolar` + `FragmentStardust`（不耗 `ArenaPrism`）。
  - T4 棱彩：`AncientManipulator`；`LunarBar` ×10–12 + 主题碎片 ×6–8 + `ArenaPrism` ×1（`ArenaPrism` 是斗魂棱彩材料，生成器会解析为 `ModContent.ItemType<ArenaPrism>()`；**每件棱彩必须消耗 1 个**）。
  - T4 斗魂传说：`AncientManipulator`；`LunarBar` ×10–12 + 主题碎片 ×6–10（**不耗 `ArenaPrism`**）。
- 四种碎片 `ItemID` 名：`FragmentSolar`（日耀）、`FragmentVortex`（星旋）、`FragmentNebula`（星云）、`FragmentStardust`（星尘）。
- 可直接引用 §4.4 示例配方（数量照抄即可）。
- 数量范围：主材料 8–15，辅助材料 4–10，特殊材料 1–3。避免一次性稀有物品（生命果、泰拉刃、天界徽章等）。

## 各波次物品与被动 id 约定

`passive` 一律填装备 `id`（非纯属性装），效果实现者按此 id 注册 `EquipmentEffect` 子类。
纯属性装（`passive: null`）：DoranBlade、DoranBow、SpiritVisage、SorcerersShoes、BerserkersGreaves、IonianBootsOfLucidity、MercurysTreads、BootsOfSwiftness、VoidStaff（法穿走 `magicPenPct`）、InfinityEdge（暴击伤害是核心 `critDamageBonus` 属性，不另做被动）；WarmogsArmor 可仅靠 `local`+普通回血效果（若做脱战回复则 `passive: "WarmogsArmor"`）。其余需要效果的按下表。

- **W1（15）**：MawOfMalmortius、RylaisCrystalScepter、Morellonomicon、BerserkersGreaves、IonianBootsOfLucidity、MercurysTreads、BootsOfSwiftness、BlackCleaver、BladeOfTheRuinedKing、LiandrysTorment、NashorsTooth、IcebornGauntlet、SteraksGage、RanduinsOmen、MortalReminder。
- **W2（10）**：InfinityEdge、RabadonsDeathcap、ZhonyasHourglass、GuardianAngel、VoidStaff、TrinityForce、Shadowflame、FrozenHeart、ForceOfNature、Heartsteel。
- **W3（12）**：GargoyleStoneplate、Goredrinker、DivineSunderer、DemonicEmbrace、NightHarvester、Everfrost、CrownOfTheShatteredQueen、Galeforce、WarmogsArmor、BlackHoleGauntlet、AnathemaChains、AtmasReckoning。

效果实现约定（供 tooltip 写作对齐）：
- 减速/重伤/破甲以 `EquipmentGlobalNPC` 取高/取最大，不叠乘；Boss 控制改为减速/易伤（工具提示写明）。
- 百分比生命伤害沿用 `GetPercentHPDamage`（500 上限）+ Boss 减半/单次上限；不加真实伤害。
- 主动装备默认键 `F`（可改键）；每件独立冷却，受 `haste` 影响；死亡/受控/阶段切换禁用；CD 需写进 tooltip。
- 治疗/护盾量吃 `healShieldPct`；`vampPct` 只由武器命中触发。
- 装备 proc 不再触发任何装备/增幅器/符文的命中链（实现层已保护，无需你处理）。
- 所有随机触发必须有内置冷却/上限；叠层有层数上限、持续时间与重置规则。

## 校验

```powershell
python tools\equipment\generate_equipment.py --check   # 只校验不写文件
python tools\equipment\generate_equipment.py           # 校验并生成
```

生成器会检查：manifest 全覆盖、字段合法、上限（超过 cap 报错）、recipe 材料/数量/阶段主题、纯属性/被动 id 一致性、tooltip 中英双语齐全、`calamity_*` 引用的 id 存在。
