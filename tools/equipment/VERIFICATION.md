# 装备系统独立验收报告 · VERIFICATION

> 验收人：独立验证 `verify`（不参与核心/效果/数据实现；仅写 `tools/equipment/verify_*.py` 与 `tools/equipment/VERIFICATION.md`，不修改 mod C#/JSON）
> 本文件当前描述 **2026-12-25 12:04 用户改版后的“直接 AD/AP + 40/60 加权 + 归一化武器面板”模型**；11:13 的旧“adPct/apPct 百分比注入”验收记录见 §8 历史摘要。
> 当前快照（2026-12-25 12:30–12:33）：`DECISIONS.md` 12:17:48、`SCHEMA.md` 12:17:21、`EquipmentStatSystem.cs` 12:14:32、`EquipmentPlayer.cs` 12:14:52、`EquipmentProfile.cs` 12:14:10、`EquipmentDef.cs` 12:14:04、`AdApHelper.cs` 12:15:11、`MayhemPlayer.cs` 12:15:11、`AtmasReckoningEffect/RabadonsDeathcapEffect/NashorsToothEffect.cs` 12:15:03、`AdApHudUIState.cs` 12:23:42、`EquipmentDevCommand.cs` 12:23:36；12:30 重新运行 `generate_equipment.py` canonical 化后为数据/生成物/本地化最终快照；`verify_equipment.py` 最后修改 12:32:25，完整 `--strict` 运行于 12:32:51（在上述所有文件之后）。
> 计划基准：`EQUIPMENT_SYSTEM_PLAN.md`（§8.4/§11.2/§13，旧 AD/AP 部分已被改版取代）；新模型口径：`tools/equipment/DECISIONS.md` 末尾“2026-12-25 用户改版”+ `tools/equipment/data/SCHEMA.md` + `README.md`。
> **12:37 收尾补丁（lead 应用、独立复核者收尾后）**：`EquipmentPlayer.ModifyWeaponDamage` 入口增加 `ReferenceEquals(item, Player.HeldItem)` 门控（仅手持武器封顶并写缓存；非手持查询返回原始面板）；`w2.json` 的 `SteraksGage.ad` 由 `40.0` 改整数 `40`（CSV 输出 `40`）；重新 `generate_equipment.py` + `build_tml.ps1`（0 错误 / 3 既有警告）；lead 复跑 `verify_equipment.py --skip-build --skip-gen --strict` → **PASS 70 / FAIL 0 / WARN 7 / INFO 11**、`verify_calamity.py` → **PASS 13/13**；最终 Calamity 2.2.4 无头 smoke（`SmokeAdAp2`，12:36）→ `Server started`、`装备 47 件，效果 37 个，profile=Calamity，校验问题 0 个`、`基础 47 条，灾厄 42 条，跳过 0 条`。下方 12:32 验收快照中的两项 LOW（CSV 40.0 格式、`ModifyWeaponDamage` 非手持作用域）已由本补丁关闭；其余仍有效。

## 0. 最终结论（新模型）

| 项目 | 结果 |
|---|---|
| 独立验证脚本 `python -X utf8 tools\equipment\verify_equipment.py --strict`（12:32:51 完整运行） | **PASS 72 / FAIL 0 / PENDING 0 / WARN 7 / INFO 10**，exit 0 |
| 静态快跑 `--skip-build --skip-gen`（12:32 前） | PASS 70 / FAIL 0 / WARN 7 / INFO 11（含“跳过构建”INFO、无构建 PASS） |
| `generate_equipment.py --check --strict` | **PASS**：47 件装备（47/47 全覆盖）；新数据 `local.ad/ap` 字段/上限/CSV/本地化均通过 |
| `build_tml.ps1 -KeepBuildOutput`（验收人 12:32 运行） | **PASS**：已成功生成，**0 个错误 / 3 个警告**（既有 Mayhem 等工程告警，不在装备路径）；`.tmod` 打包成功 |
| 新模型无头服务器冒烟（**lead 回传：build+server smoke 通过**；验收人未启动服务器） | 仅作加载级证据；**未**证明游戏内武器面板/HUD/实际伤害行为 |
| 新模型 FAIL 级产品缺陷 | **0 个**（详见 §4 LOW/cosmetic 项与 §6 残余 WARN） |
| 游戏内运行期（实际武器面板、AD/AP HUD、ModifyWeaponDamage 钩子顺序、实际命中伤害、Atma/Rabadon/Nashor 行为、平衡） | **UNVERIFIED-RUNTIME**（见 §5） |

复现：

```powershell
python -X utf8 tools\equipment\generate_equipment.py            # canonical 化（tML 运行/构建后会重写 hjson；先跑本命令）
python -X utf8 tools\equipment\verify_equipment.py --strict     # 静态 + 生成器 --check --strict + build_tml.ps1
python -X utf8 tools\equipment\verify_equipment.py --skip-build --skip-gen   # 仅静态（约 2s）
```

验证脚本 stdlib-only；本地化语义解析可选 `python-hjson`（本环境 3.1.0；缺失时降级并 WARN）。脚本不写任何 mod 文件；验收人未启动游戏/服务器。

## 1. 新模型口径（验收基准）

1. **数据**：`local.ad` / `local.ap` 直接点数取代 `adPct`/`apPct`；27 件（13 件 `local.ad` + 14 件 `local.ap`，无重叠）。`local.ad/ap` = `lr.ad/ap` 原始 Data Dragon 值（26 件）；唯一例外 `SteraksGage` LR 无基础 AD → `local.ad=40`（`lr` 不伪造，`SCHEMA.md`/`DECISIONS.md` 明示）；`AtmasReckoning` 无基础 AD/AP。工具提示 `+{0} 攻击力` / `+{0} 法术强度`（`Equipment.Common.StatAd/StatAp`；旧 `StatAdPct/StatApPct` 已删），按 `EffectiveStats` 显示当前 profile 生效点数（Calamity 无覆写时 ×1.10）。
2. **最终 AD/AP**：`AD = 0.4×W + 0.6×G_AD`，`AP = 0.4×W + 0.6×G_AP`。`W` = 手持武器原始面板（`Player.GetWeaponDamage(held)`，用 `_skipPanelHook` 跳过本模组封顶钩子，含其它系统已生效的锻体/增幅器/符文等非装备修正）；`G_AD = Stats.Ad + _effectAdBonus`（Atma 预留），`G_AP = Stats.Ap`（含 Rabadon ×1.30 乘区）；**AD 与 AP 都从武器 40% 起算**。
3. **归一化面板曲线**：`x = clamp(有效装备件数, 1, 7)`（0 件按 1 处理），`N=7`，`t=(x−1)/(N−1)`，`g(t)=t^p`，`p=0.75`，`Δ=0.10×(AD+AP)`，`y(x)=(AD+AP)×0.9 + Δ×g(t) = (AD+AP)×(0.9+0.1×t^0.75)`，`P = min(W, y(x))`。`EquipmentPlayer.ModifyWeaponDamage` 把本次 `StatModifier` 从 `W` 缩放到 `P`；`GetWeaponDamage` 及依赖它的装备效果/普攻统一看到 `P`；`BaseWeaponPanel/FinalWeaponPanel/FinalAd/FinalAp` 缓存供 HUD/命令/`AdApHelper` 读取。
4. **上限**：`CapAd` Vanilla 400 / Calamity 450；`CapAp` Vanilla 700 / Calamity 800；`MultAd/MultAp` Calamity 1.10；`Aggregate` 对 `ad` 直接 `Min(…, CapAd)`，对 `ap` 先合计、再 `×apTotalMultiplier`（Rabadon 1.30）、再 `Min(…, CapAp)`；`CapAdPct/CapApPct/MultAdPct/MultApPct` 与 `adPct/apPct` 已删除。Atma：每 1% 总暴击 +0.5 直接 AD（上限 +40）经 `ReserveAdRoom` 计入 `GearAd` 与 `CapAd`；防御不变。
5. **不再注入伤害类别**：`EquipmentStatSystem.ApplyOffense`、`GetEffectiveOffenseForHud`、`AdApHelper` 的装备百分比注入移除；`MayhemPlayer.PostUpdateEquips` 仅保留 `RestoreConvertedItemType` → ADAPt/EscAPADe 的 `ApplyHeldWeaponConversion`（类型转换 + 固定点数转移，基于锻体 Flat）。装备 AD/AP 只经 `GearAd/GearAp → FinalAd/FinalAp` 与武器面板缩放生效；`TrinityForce`/`Galeforce` 的 `GetWeaponDamage(held)` 现在得到 `P`；`NashorsTooth` 的 15% 法术强度改用 `AdApHelper.GetAp`（新最终 AP）。
6. **HUD/命令/本地化**：`AdApHudUIState` 同时显示 `AD`/`AP` 两行，悬停显示 `0.4W+0.6G` 公式、`GearAd/GearAp`、`BaseWeaponPanel→FinalWeaponPanel`、`x/7`；`/equipstats` 打印 `[Caps] AD/AP`、`[Panel] baseW/finalPanel/AD≈/AP≈/gearAD/gearAP/x/7/g(t)/y(x)/min(W,y)`；`UI.AdApHud.TooltipAd/Ap/Drag/Equip/EquipCalamity/Panel` 双语齐全；`RuneConfig.ShowAdApHud.Tooltip` 已改述。

## 2. 新模型独立数值复核（PASS）

Python 独立模型（`verify_equipment.py` 内 `model(W, gear_ad, gear_ap, x)`）与 12 组平衡示例、随机不变量全部吻合：

| 场景 | W | 装备直接 AD/AP | x | 最终 AD | 最终 AP | y(x) / P |
|---|---|---|---|---|---|---|
| 空装 | 100 | 0 / 0 | 0 | 40 | 40 | 72 / **72**（0.72W） |
| 空装 | 300 | 0 / 0 | 0 | 120 | 120 | 216 / **216**（0.72W） |
| 1×IE | 100 | 75 / 0 | 1 | 85 | 40 | 112.5 / **100** |
| 1×IE | 300 | 75 / 0 | 1 | 165 | 120 | 256.5 / **256.5** |
| 2×AD（IE+GA） | 100 | 130 / 0 | 2 | 118 | 40 | 146.32 / **100** |
| 2×AD（IE+GA） | 300 | 130 / 0 | 2 | 198 | 120 | 294.49 / **294.5** |
| 6×AD（IE+GA+Goredrinker+Galeforce+Maw+BC） | 100 | 340 / 0 | 6 | 244 | 40 | 280.37 / **100** |
| 6×AD（同上） | 300 | 340 / 0 | 6 | 324 | 120 | 438.32 / **300** |
| 7×纯防御 | 100 | 0 / 0 | 7 | 40 | 40 | 80 / **80**（0.80W） |
| 7×纯防御 | 300 | 0 / 0 | 7 | 120 | 120 | 240 / **240**（0.80W） |
| 6×AP 含 Rabadon 封顶 gearAP=700 | 100 | 0 / 700 | 6 | 40 | 460 | 493.61 / **100** |
| 6×AP 含 Rabadon 封顶 gearAP=700 | 300 | 0 / 700 | 6 | 120 | 540 | 651.57 / **300** |

- 随机扫 `W∈{10,37.5,100,250,300,777}` × `(G_AD,G_AP)∈{0,75/130/200/300/400/700}` × `x=0..7`：恒 `0.72W ≤ P ≤ W`、`y ≡ (AD+AP)(0.9+0.1·t^0.75)`；`x=0` 与 `x=1` 件数项相同，`x=7` 满曲线 `g=1`。
- C# 实现逐式核对：`ComputeFinalAd/Ap`（0.4/0.6 权重、对 W 与 G 取 `max(0,·)`）、`PanelCurveProgress`（`x = Clamp(activePieces<=0?1:activePieces,1,n)`，`n<=1?1:(x−1)/(n−1)`）、`ComputePanelCurveValue`（`sum=max(0,ad)+max(0,ap)`，`g=Pow(progress, 0.75)`，`delta=0.10*sum`，`0.90*sum+delta*g`）、`ComputeFinalWeaponPanel`（`W<=0→0; y=…; return Min(W, Max(0,y))`）与常量 `WeaponAdApWeight=0.40f / EquipmentAdApWeight=0.60f / PanelCurveBaseFactor=0.90f / PanelCurveDeltaFactor=0.10f / PanelCurveMaxPieces=7 / PanelCurveExponent=0.75f` 全部一致。
- **面板缩放数学**：`ScaleWeaponDamageModifier` 按 tML `StatModifier` 语义核验（已对照 tModLoader 1.4.4 源：`ApplyTo=(base+Base)·Additive·Multiplicative+Flat`；`*=` 只缩放 `Multiplicative`）。`nonFlat=current−Flat; factor=(target−Flat)/nonFlat; damage*=Clamp(factor,0,1)` ⇒ 新 final `= nonFlat·factor+Flat = target`；`target≤Flat+ε` 分支 `damage*=0; Flat=max(0,target)` ⇒ final=target；`nonFlat≤ε` 分支直接设 `Flat=target`。脚本对含 `Base/Additive/Multiplicative/Flat` 的 5 组用例（含 target<Flat、Flat=0、双乘区）仿真，缩放后 final 均精确等于目标 `P`（误差 <1e-3）。
- `ModifyWeaponDamage`：`_skipPanelHook` 早退；`item==null || item.damage<=0` 早退；`w=damage.ApplyTo(item.damage)`（tML 文档：入参 `StatModifier` 是应用于 `item.damage` 的全部修正总和）；`w<=1e-4` 早退；`ad/ap/panel` 用 `GearAd/GearAp/ActiveEquipmentCount`；仅 `panel < w−1e-4` 时缩放；12:37 收尾补丁：入口增加 `if (Player == null || !ReferenceEquals(item, Player.HeldItem)) return;` 门控，仅手持武器封顶并写回四项缓存（非手持查询返回原始面板）。
- `RefreshOffenseFromHeldWeapon`：空手/空气/`damage<=0` → `ClearOffenseCache()`（四项归零）；否则 `_skipPanelHook=true` → `try GetWeaponDamage(held)`（异常回退 `held.damage`）→ `finally false` → `CacheOffense(w,true)`；`EnsureOffenseCache` 同一路径。`UpdateEquips` 顺序：`RefreshEquipment → ApplyNativeStats → NotifyIgnoredConflicts → 重置 _effectDefense/MoveSpeed/AttackSpeed*/AdBonus=0 → 效果循环(Atma 等 Reserve) → RefreshOffenseFromHeldWeapon`（Atma 预留先于缓存结算）。

## 3. 当前静态检查清单与结果（PASS 72）

| 范畴 | 结论/证据 |
|---|---|
| 数据/Manifest/配方/图标/Catalog/Item 类 | 与上一轮一致全部 PASS：47 件全覆盖；47 基础配方（2–4 材料/工作站/阶段主题/棱镜仅 `ArenaPrism×1`/无装备成品）；灾厄 42 件（17 个 Calamity 材料类文件源级核对）；47 图标 32×32 RGB + SHA-256；Catalog 47 条逐字段（Ad/Ap 映射已更新，Local 全字段与数据一致）；47 个 Item 类无手写 `item.damage` |
| **直接 AD/AP 数据** | 27 件（13 `local.ad` + 14 `local.ap`，无重叠）：`local.ad == lr.ad`、`local.ap == lr.ap` 逐件相等；`SteraksGage` `lr` 无 ad 且 `local.ad=40`（documented 例外）；`AtmasReckoning` 无 `local.ad/ap`；无任何 `local.ad>100` / `local.ap>150`（实际最大 75 / 130）；数据集/灾厄配方/manifest/balance_sheet/CSV/Catalog/双语 hjson/生成器中**无 `adPct/apPct` 残留**（仅 docs 历史说明保留） |
| balance_sheet.csv | 列头 `… passive,ad,ap,attackSpeedPct,…`；47 行；27 件 ad/ap 与数据数值相等；其余字段/配方/中文 tooltip 一致；`calamity_recipe` 42 件非 T0 + 5 件 T0 空。**原 LOW 格式项已修（12:37）**：`SteraksGage.ad` 数据改整数 `40`，CSV 现输出 `40`；重跑通过 |
| 本地化（两语言 hjson 语义解析） | 47 DisplayName、37 Passive + 47 Flavor 与数据一致；`Equipment.Common.StatAd="+{0} 攻击力"` / `StatAp="+{0} 法术强度"`（不含 `%`），旧 `StatAdPct/StatApPct` 不存在；`UI.AdApHud.TooltipAd/Ap` 均含 `0.4`/`0.6`；`TooltipEquip/EquipCalamity` 含 `{0:0.#}/{1:0.#}`；`TooltipPanel` 含 `{0:0.#}→{1:0.#}` 与 `{2}/{3}` 四占位符；`ShowAdApHud.Label/Tooltip` 双语存在且 Tooltip 提及 AD/AP；无重复 key、占位符数量匹配、中英 Equipment 子树键集合一致 |
| 物品提示直接显示 | `EquipmentItem.ModifyTooltips` 用 `AddStatLine(…,"StatAd",stats.Ad)` / `"StatAp",stats.Ap`（`EffectiveStats`，Calamity ×1.10 生效值）；去注释后无 `AdPct/ApPct`、不读 `lr`；`StatAd/StatAp` 文本直接点数；无 AD/AP 时不显示空行（`AddStatLine` 对 ≤0 跳过） |
| 效果注册/主动/数值断言 | 37 个非 null passive → 37 个效果类 Id 匹配、无空壳；7 个主动冷却 tooltip 与 `ActiveCooldownTicks` 一致（45/90/60/20/50/50/70s）；**40/40 条 tooltip↔C# 数值断言**（原 38 条中 Rabadon/Atma/Nashor 更新为新数值，另增 Atma/Rabadon 2 条新模型声明）：Rabadon `×1.30` 总值含自身 AP、在 CapAp 前；Atma 每 2% 暴击 +1 防御（≤20）、每 1% 暴击 +0.5 AD（≤40）、Reserve*Room；Nashor 12+15% 最终 AP（`GetAp`）；其余 34 条沿用并复核 |
| 旧模型移除 | Content 去注释后无 `ApplyOffense / GetEffectiveOffenseForHud / ConvertedAdFactor / ConvertedApFactor / AdPct / ApPct / StatAdPct / StatApPct / EffectAdPctBonus / CapAdPct / CapApPct / ReserveAdPctRoom`；`MayhemPlayer.PostUpdateEquips` 无装备注入（仅类型转换 + 定时转移）；Equipment 核心/效果/物品无 `AdApHelper.AddAd/AddAp/AddFlat*`、无 `GetDamage(…)+=` / `.Flat+=`；`EquipmentEffect.ApTotalMultiplier` 默认 1f，仅 Rabadon override 1.30f |
| Profile/聚合/EffectiveStats | `EquipmentProfile`：`CapAd 400/450`、`CapAp 700/800`、`MultAd/MultAp 1.0/1.10`；其余 caps 与旧审批一致；`Aggregate` 16 字段全部 `Math.Min`：`Ad=Math.Min(ad,CapAd)`、`Ap=Math.Min(ap*apTotalMultiplier,CapAp)`、攻速/暴击/暴伤/HP/防御/法力/回复/移速/吸血/治疗护盾/穿透/韧性/急速逐项封顶；`EffectiveStats`：Calamity 无覆写时 `Ad=b.Ad*MultAd(1.10)`、`Ap=b.Ap*MultAp(1.10)`；有 `CalamityLocal` 直接返回覆写；Vanilla 返回 `Local` |
| EquipmentPlayer/缓存/Atma | 缓存属性/`GearAd=Stats.Ad+_effectAdBonus`/`GearAp=Stats.Ap`/`ActiveEquipmentCount`；`ReserveAdRoom` 公式与 `_effectAdBonus`；`RefreshOffenseFromHeldWeapon`/`ModifyWeaponDamage`/`ScaleWeaponDamageModifier` 见 §2；Atma `AdPerCrit=0.50f`、`MaxExtraAd=40f`、`ReserveAdRoom(extraAd)`、防御 `ReserveDefenseRoom`、无 AddAd/AddAp；Rabadon 乘区在 `Aggregate` 循环后 `×`、再封顶；Nashor `GetAp` + `0.15×ap` |
| HUD / `/equipstats` | `AdApHudUIState` 两行 `AD`/`AP`（`GetCurrentAdAp` out ad/ap）+ 悬停 `GearAd/GearAp`、`BaseWeaponPanel/FinalWeaponPanel`、`Clamp(ActiveEquipmentCount,0,7)`、`TooltipEquip/EquipCalamity/Panel`；`/equipstats` 打印 `[Caps] AD/AP`、`+Atma=GearAd−s.Ad`、`[Panel] baseW/finalPanel(GetWeaponDamage)/AD≈/AP≈/gearAD/gearAP/x/7/g(t)/y(x)=ComputePanelCurveValue(FinalAd,FinalAp)/min(W,y)` |
| 保留的核心契约（回归） | 唯一性（armor[3..9]、同名/靴子/棱彩去重、`IgnoredDefs`、`NotifyIgnoredConflicts` 用 `Lang.GetItemNameValue` + `_lastIgnoredSignature`）；暴击 `modifiers.CritDamage += Stats.CritDamageBonus`（+0.15→2.15×）；穿透/破甲加法并入 `ScalingArmorPenetration`（≤100%）；韧性 `x/(1−x)`（≤0.75 防除零）；重伤在 `GlobalNPC.UpdateLifeRegen` 减去/置零（PostAI 不写 lifeRegen）；吸血仅武器命中 `LeechPool.TryConsume`，回血吃 HealShieldPct/HealScale；防递归 `_dealingProc` try/finally + 入口守卫 + 4 类增幅器飞弹 + 装备弹幕标记（效果无直接 SimpleStrikeNPC/NewProjectile，Galeforce 经 SpawnEquipmentProjectile）；16 处效果循环 try/catch；主动 F 键/冷却公式/死亡受控拦截；配方回退（TryFind→缺失 null→基础无条件，成功二选一条件）；配置回退（Vanilla/Calamity/Auto + 缺省 Auto）；无 Calamity 硬依赖（build.txt 无 modReferences） |

## 4. 真实缺陷 / 发现项

**新模型 FAIL 级产品缺陷：0 个。** 验收中脚本自身误报 2 项（已修正脚本，非产品问题）：
- `EffectiveStats` 断言原要求单行 `if (def.CalamityLocal != null) return def.CalamityLocal;`，实际为两行；改正则后 PASS。
- ~~`balance_sheet.csv SteraksGage.ad='40.0'` vs 期望 `'40'`~~（**12:37 已修**：`w2.json` 的 `SteraksGage.local.ad` 改为整数 `40`；CSV 输出 `40`；生成器/校验重跑通过。原审计把文件误记为 w1.json，实际在 w2.json。）

新模型带来的观察（非缺陷，已接受口径，见 §6）：
1. `ModifyWeaponDamage` 对所有经 `GetWeaponDamage` 查询的 item 生效（不只手持）；`W` 含其它系统已生效的武器修正；装备 Flat 经 `0.4W` 同时进入 AD 与 AP。
2. 缓存 `W` 来自 `int` 的 `GetWeaponDamage`，实际钩子用 float `damage.ApplyTo(item.damage)`；HUD/命令可能差 <1 点。`UpdateEquips` 的缓存刷新早于 `MayhemPlayer.PostUpdateEquips` 的 ADAPt/EscAPADe 转换。
3. 任意武器（含物理武器）AP 面板恒 ≥ `0.4W`；依赖 `GetAp` 的 Nashor's 等会吃到物理武器的 0.4W 与装备 AP。

## 5. UNVERIFIED-RUNTIME（必须在实机/联机验证；本次仅静态 + 构建，服务器冒烟为 lead 回传）

1. **实际武器面板/hit damage**：`ModifyWeaponDamage` 是否按 tML 调用顺序实际把 `GetWeaponDamage`/弹幕/召唤伤害从 `W` 缩放到 `P`；空装 `0.72W`、1×IE W=100→P=100、W=300→256.5、2×AD→294.5、6×AD→100/300、7×防御→80/240、6×AP+死亡之帽→100/300 的实机伤害数字；tML 与其他 mod 的 `ModifyWeaponDamage` 叠加顺序；`StatModifier.Flat`/多乘区下缩放误差；`item.damage<=0`、空手、非伤害手持、工具/召唤物/哨兵等非普通武器行为。
2. **HUD/命令**：`AdApHudUIState` 两行 AD/AP 实际渲染/位置/缩放/拖动/显隐；悬停文本与 `TooltipPanel` 占位符渲染；`/equipstats` 实际输出与 HUD 一致性；`GetCurrentAdAp` 在 HUD 绘制时重算缓存是否导致闪烁/偏差；缓存取整差异。
3. **Atma/Rabadon/Nashor 实机**：Atma 每 1% 总暴击 +0.5 AD（≤40）与暴击率含武器/增益的实测；`ReserveAdRoom` 与基础 AD 合计到 CapAd（400/450）时的截断；Rabadon ×1.30 后 AP 总值到 CapAp（700/800）的截断与 HUD 显示；Nashor 12+15% 最终 AP 的伤害；Atma 的 `totalCrit` 百分比单位（`GetCritChance` 返回百分点，×0.5 得直接 AD 点）在 0–100% 区间与上限 40 的对应关系。
4. **ADAPt/EscAPADe 新交互**：装备不再注入百分比后，类型转换与固定点数转移是否仍符合预期；`UpdateEquips` 缓存先于转换（首帧滞后）是否可观察；HUD/命令/实际命中在转换态是否一致；`RuneDamageHelper.GetHeldWeaponBonus` 与增幅器/符文/锻体 Flat 在新 `W` 下叠加数值。
5. **平衡**：0/1/3/6 件 DPS/EHP/击杀时间/棱彩统治力（§11 旧目标基于旧模型，需按新直接 AD/AP 模型重新实测）；“AD/AP 装备回到 100% 面板”的节奏与空装 72% 手感；灾厄 ×1.10/×1.20/×1.30 等倍率体验。旧数值结论不可直接沿用。
6. **其它**：多人同步/权威性（同旧：`EquipmentDamage.Deal/DealPercentHp` 无 `myPlayer/netMode` 守卫；PostUpdate DoT/黑洞/护盾/吸血本地客户端导致重复或不同步）；ForceOfNature 弹幕分类；AnathemaChains/Everfrost/Shadowflame 仅放大武器/弹幕命中（装备 proc 不吃）；重伤口径（原版 NPC 少用正 lifeRegen）；卸下装备时 DoT 暂停；灾厄/标准 profile 回退运行期；物品提示/HUD 视觉、主动手感、DoT/护盾/复活等运行期行为（同上一轮，未变）。
7. **冒烟证据**：lead 回传新模型 build + server smoke 通过（加载/注册级）；验收人未自行启动服务器/游戏，不能据此声称游戏内行为已验证。

## 6. 残余风险 / WARN（7 条，脚本输出；已接受/待实测）

1. **多人同步（UNVERIFIED-RUNTIME）**：装备 proc/DoT/护盾/吸血在联机下可能重复结算或不同步（`EquipmentDamage` 无 `myPlayer/netMode` 守卫；PostUpdate 在服务器与客户端均运行；无独立网络包）；`EquipmentConfig` ServerSide、profile 每 tick 动态 Resolve、无模组集不一致警告。
2. **ForceOfNature 分类**：`IsNonPhysicalProjectile` 将非 Melee/Ranged/Throwing 的敌方弹幕一律视为魔法/元素，比 tooltip 宽；接触/近战仅在带元素减益后叠层。
3. **AnathemaChains 范围**：+10% 仅 `ModifyHitNPC`（武器/弹幕命中），装备 proc `SimpleStrikeNPC` 不吃。
4. **Everfrost 范围**：+10% 易伤仅放大 `ModifyHitByItem/Proj` 武器/弹幕命中，装备 proc 不吃。
5. **Shadowflame 范围**：+15% 仅放大 `ModifyHitNPC` 魔法/召唤武器/弹幕命中，装备 proc 不吃。
6. ~~**ModifyWeaponDamage 作用域（LOW/新模型）**~~（**12:37 已修**）：`ModifyWeaponDamage` 入口现在仅对 `ReferenceEquals(item, Player.HeldItem)` 生效；非手持物品/背包候选查询返回其原始 `GetWeaponDamage`（`AdApHelper.GetBestMagicalClass/GetBestPhysicalClass` 的候选临时切换仍为手持引用，保持单调、次序不变）。
7. **缓存取整/时机（LOW/新模型）**：`RefreshOffenseFromHeldWeapon` 的 `W` 来自 int 的 `GetWeaponDamage`（跳过钩子），实际 `ModifyWeaponDamage` 用 float `damage.ApplyTo(item.damage)`；HUD 悬停与 `/equipstats` 的 W/AD/AP/P 可能比实际命中面板差 <1 点。`EquipmentPlayer.UpdateEquips` 在 `MayhemPlayer.PostUpdateEquips` 类型转换之前刷新缓存，转换态 W 基于上一 tick 的 DamageType（首帧可能滞后）；`GetCurrentAdAp/EnsureOffenseCache` 在 HUD 绘制、`GetAp` 调用时按当前类型重算，实际命中由 `ModifyWeaponDamage` 在命中时按当时 DamageType 计算——需实机确认 HUD/命令/实际伤害一致。

INFO（10 条，非缺陷）：
- ~~balance_sheet `SteraksGage.ad='40.0'`~~（12:37 已修为 `40`）。
- 新模型 W 口径：`W=GetWeaponDamage(held)` 含其它系统已生效修正（锻体 Flat/增幅器/符文等），即“未穿装备但含其它增益面板”；装备自身不写 Additive；`0.4W` 同时计入 AD/AP、装备 Flat 经 W 共享——属用户“AP 同理”的明确设计，平衡需实机评估。
- 设计观察：任意武器 AP 恒 ≥0.4W；依赖 `GetAp/GetAd` 的现有增幅器/效果（Nashor's）会吃物理武器 0.4W 与装备 AP。
- `RuneDamageHelper.GetHeldWeaponBonus` 仍读 `GetTotalDamage(held.DamageType).Additive + Flat/held.damage`；装备不再写 Additive；叠加数值 UNVERIFIED-RUNTIME。
- 重伤语义：TML 文档注明原版 NPC 基本不使用正 lifeRegen 回血；只对确有正 lifeRegen 的敌人生效，Boss 实战取决于其自然回复机制。
- 灼烧/黑洞 state 存于 `EquipmentPlayer`：卸下装备暂停、重装继续；死亡/复活/离开世界清空（边缘行为）。
- DoranBow/DoranRing 主材料×6 为 plan §4.4 明确例外；无 `calamity_local.json`（CalamityLocal 全 null，仅倍率 + caps）；Calamity 配方 3–4 材料、T0 保持基础配方。

## 7. 新模型变更/检查更新清单（相对 11:13 版 verifier）

- 常量/规则：`CAPS` 换 `ad≤100 / ap≤150`（删 `adPct≤60/apPct≤70`）；`CS_STAT_TO_LOCAL` 改 `Ad→ad, Ap→ap`；`REQUIRED_COMMON_KEYS`/`FORMAT_PLACEHOLDERS` 换 `StatAd/StatAp`；`UI_KEYS` 增加 `TooltipPanel`；`PROFILE_CAPS_EXPECTED` 换 `CapAd 400/450`、`CapAp 700/800`（删 CapAdPct/CapApPct）。
- 数据：新增 27 件直接 AD/AP 计数（13 AD + 14 AP）与 `local==lr` 逐件断言（SteraksGage 例外 40、Atma 无基础值）；旧 `adPct` 字段检查自动转为未知字段 FAIL。
- 生成物：CSV 列头期望 `ad,ap`；ad/ap 数值等价比较（SteraksGage 40.0 格式 INFO）。
- 本地化：`StatAd/StatAp` 语义（攻击力/法术强度、无 `%`）、旧键不存在；`UI.AdApHud.TooltipAd/Ap` 含 `0.4`+`0.6`；`TooltipPanel` 四占位符；`ShowAdApHud.Tooltip` 提 AD/AP；`EquipmentItem` 直接点数显示检查。
- 效果断言：Rabadon 改“总值 ×1.30（含自身 AP）→ CapAp 前”；Atma 改“0.5 直接 AD/暴击、≤40、ReserveAdRoom、无 AddAd/AddAp/基础 ad/ap”；Nashor 改“`GetAp` 新最终 AP、0.15×ap”；其余断言保留。
- 核心审计：旧 `audit_core`（ApplyOffense/GetEffectiveOffenseForHud/ADAPt 0.8 矩阵/HUD 旧公式/effect-layer AdPct 预留）停用，替换为 `audit_core_new`：Profile caps/倍率、公式常量、函数逐式、12 组数值示例 + 随机不变量、Aggregate 16 字段与 AP 乘区顺序、EffectiveStats、旧模型全仓残留扫描、不再注入伤害类别、ADAPt/EscAPADe 保留（PostUpdateEquips）、缓存/`ModifyWeaponDamage`/`ReserveAdRoom`/`RefreshOffenseFromHeldWeapon`、StatModifier 缩放数学仿真、Atma/Rabadon/Nashor、HUD/`/equipstats`；保留唯一性/暴击/穿透/韧性/重伤/吸血/防递归/隔离/主动/配方/配置/硬依赖回归。
- `audit_residual_risks`：Atma 预留需求由 `ReserveAdPctRoom` 改 `ReserveAdRoom`；新增新模型 W 口径、ModifyWeaponDamage 作用域、缓存取整/时机 INFO/WARN；旧 `ReserveAdPctRoom` 文本更新。
- 结果：旧版 PASS 102/FAIL 0（11:13）→ 新版完整运行 **PASS 72/FAIL 0/WARN 7/INFO 10**（12:32）；PASS 数量下降是因为核心审计由旧的 102 项细查整合为 70 项更聚焦新模型的检查，并非覆盖缩水。

## 8. 历史摘要（2026-12-25 11:13，旧 adPct/apPct 模型；已被本次改版取代）

旧模型（`local.adPct/apPct` 百分比注入武器伤害 + ADAPt/EscAPADe 0.8 转换 + `ApplyOffense` + 旧 HUD/Atma 0.15% AD/12%/Rabadon +20.8%/70% 等）在 11:13 快照通过静态验收 PASS 102/FAIL 0/WARN 5/INFO 7（`generate --check --strict` 47/47、`build_tml.ps1` 0 错 3 警、38/38 数值断言；无头服务器无灾厄/灾厄 2.2.4 冒烟 47 件/37 效果/47+42 配方 0 跳过），期间发现并修复 Grievous 衰减/不恢复、韧性 x/(1+x)、FrozenHeart Boss 6%、NameKey、冲突聊天提示、Atma 转化丢失/防御预留、效果层 caps 绕过（Reserve*Room）、Trinity 伤害基数、Zhonya 文案/冷却、配方回退、BOTRK 灾厄 0.5s ICD、balance_sheet `calamity_recipe`、Boots 移速、roles、`ApplyWeaponHitModifiers` 入口守卫、Heartsteel/BlackHole 灾厄上限等。**上述旧 AD/AP 数值口径/断言已被 12:04 用户直接 AD/AP 改版取代，不应再作为当前验收依据**；保留的唯一性/暴击/穿透/韧性/重伤/吸血/防递归/隔离/配方与配置回退/硬依赖/图标/配方/本地化等契约已在新模型中回归通过（§3）。旧验收的多人/范围/重伤口径等运行期风险仍在 §6。


## 10. 修复记录：武器 40% 按伤害类型归属（2026-12-25 17:xx，分支 `fix/adap-weapon-type`）

- **改动**：`EquipmentStatSystem.ComputeFinalAd/Ap` 增加 `bool magicalWeapon`：物理武器只把 `0.4×W` 计入 AD（`AP=0.6×G_AP`）；魔法/召唤武器只把 `0.4×W` 计入 AP（`AD=0.6×G_AD`）；异类装备属性仍计入对应 AD/AP；`AD+AP = 0.4W + 0.6(G_AD+G_AP)` 不变，因此 `y(x)`/`P=min(W,y)` 仅通过总和无变化（但空装/纯防御面板降至 `0.36W`/`0.40W`）。`EquipmentPlayer` 在 `RefreshOffenseFromHeldWeapon`（`AdApHelper.IsMagicalWeapon(held)`）与 `ModifyWeaponDamage`（`IsMagicalWeapon(item)`）按当前有效类型传入；HUD 悬停双语说明与 `SCHEMA.md`/`DECISIONS.md`/README 已更新。
- **验证**：`verify_equipment.py --skip-build --skip-gen --strict` → **PASS 70 / FAIL 0 / WARN 7 / INFO 11**（脚本公式/示例/不变量/缓存断言已更新为类型归属：15 组示例 + 随机不变量、异类装备、按类型 split）；`dotnet build -p:BuildMod=false` 编译 0 错误 / 3 既有警告（用户当时运行游戏占用 `.tmod`，未重新打包/冒烟）。
- **平衡提示**：见 DECISIONS 示例；空装/7 件纯防御面板为此前双属性同加版本的 36%/40%（原来 72%/80%）；如需维持旧裸装手感，可调 `PanelCurveBaseFactor`（0.9→更高）或装备权重，待用户确认。

## 11. 修复记录：恢复 AD/AP 伤害类别增伤注入（2026-12-25 17:xx，分支 `fix/adap-damage-injection`，依赖 #2）

- **改动**：`EquipmentStatSystem.ComputeDamageBonus / DamageBonusHalfPoint=200 / ApplyOffense`：`bonus=stat/(stat+200)`，AD→物理类、AP→魔法/召唤类别 Additive；`MayhemPlayer.PostUpdateEquips` 在类型转换后单次注入；`EquipmentPlayer` 新增 `PhysicalDamageBonus/MagicalDamageBonus/EffectiveWeaponPanel`、注入 tick 记录、`GetInjectedDamageBonusForItem`；`RefreshOffenseFromHeldWeapon` 缓存/`EnsureOffenseCache` 同 tick 复用；`ModifyWeaponDamage` 从入参减去本 tick 注入、按当前类型算 `P` 与 `target=P×(1+武器增伤)`，生成 `StatModifier` 缩放支持向上（增伤）与向下（封顶）；HUD/`/equipstats` 展示增伤与有效面板；README/SCHEMA/DECISIONS/tools README 同步。
- **口径**：武器命中、`GetWeaponDamage` 装备效果、吃 `GetPhysicalBonus/GetMagicalBonus` 的符文/增幅器（LightemUp/Zealot/Warlock 等）与 `RuneDamageHelper` Additive 生效；固定装备 proc 不吃（用户确认）。平衡公式解释见 `DECISIONS.md` 末节。
- **验证**：`verify_equipment.py --skip-build --skip-gen --strict` → **PASS 70 / FAIL 0 / WARN 7 / INFO 11**（新增 ApplyOffense/Modify/缩放数学/反向放大/HUD 断言）；`dotnet build ... -p:BuildMod=false` → 0 错误 / 3 既有无关警告。运行时（实际命中/增伤是否与面板一致、注入后无重复叠层）待打包冒烟或实机确认（用户当时在运行游戏占用 `.tmod`）。
- **Copilot review 修复（PR #3）**：`MayhemPlayer.PostUpdateEquips` 在 `ApplyHeldWeaponConversion()` 之后、`ApplyOffense(Player)` 之前新增 `Player.GetModPlayer<EquipmentPlayer>().RefreshOffenseFromHeldWeapon()`，按转换后的有效类型（ADAPt→Magic/Summon，EscAPADe→物理）重建武器面板/AD/AP/增伤缓存，再注入对应类别；`EnsureOffenseCache` 同 tick 复用该刷新结果。验证脚本的 ADAPt 断言已要求 `Restore → Convert → RefreshOffenseFromHeldWeapon → ApplyOffense`；复跑 PASS 70 / FAIL 0。
- **未验证/风险**：`ScaleWeaponDamageModifier` 依赖 tML `StatModifier.ApplyTo` 语义（已有数学仿真）；注入从 `damage.Additive` 减去一次依赖 `AddAd/AddAp` 对相应伤害类别“只加一次”（Melee/Ranged/Throwing/Default 与 Magic/Summon/Hybrid 按继承关系）；若游戏内发现武器伤害/符文增伤偏差或异常，先核对 `GetInjectedDamageBonusForItem` 与 Additive 的对应关系。平衡数值为建议值（K=200），可按实机调参。

## 12. 修复记录：海克斯数值纳入最终 AD/AP（2026-12-25 17:xx，分支 `fix/hex-augment-adap`，依赖 #3/#2）

- **改动**：`EquipmentPlayer` 新增 `HexAd/HexAp`、`CurrentInjectedPhysicalBonus/MagicalBonus`、`ComputeOffenseFromRaw`、`RefreshOffenseAfterAugments`；从伤害类别读取锻造器固定点（`GetPhysicalFlat/GetMagicalFlat`）与增幅器百分比（`GetPhysicalBonus/GetMagicalBonus` 减本 tick AD/AP 注入）；`hex = flat + pct×unitW`，`Final = base(unitW) + gear + hex`；`P=min(rawWeaponPanel, y(FinalAd,FinalAp,x))`，基础增伤只按 base 计算；`ModifyWeaponDamage` 统一走 `ComputeOffenseFromRaw`；`MayhemPlayer.PostUpdateMiscEffects` 末尾刷新；HUD 新增 `TooltipHex` 行、`/equipstats` 输出 `hexAD/hexAP`；README/SCHEMA/DECISIONS/tools README 同步。
- **覆盖海克斯**：属性锻造器 AD/AP/全伤（`_cachedAD/_cachedAP`、Faith 子碎片）、BluntForce、WitchfulThinking、MasterofDuality、OminousPact、Goliath/HandOfBaron 适应之力、ADAPt/EscAPADe +15% 与转换、固定点转移。
- **验证**：`verify_equipment.py --skip-build --skip-gen --strict` → **PASS 71 / FAIL 0 / WARN 7 / INFO 11**（新增海克斯字段/提取/公式/刷新时机/HUD 展示断言 + 6 组静态数值仿真：AD+30、BluntForce、组合、Witchful+AP碎片、异类AP、满装备；均吻合）；`dotnet build ... -p:BuildMod=false` → 0 错误 / 3 既有无关警告（用户仍在运行游戏占用 `.tmod`，未打包）。
- **未验证/风险**：实际游戏中增幅器/碎片通过 `GetTotalDamage` 的继承行为与静态仿真是否逐点一致（尤其 MagicSummonHybrid/SummonMeleeSpeed、ADAPt/EscADAPe 同时改变类型与 Flat/Additive 的边界）；`RefreshOffenseAfterAugments` 通过一次 `GetWeaponDamage` 触发重算，需实机确认无副作用；联机/多人未验证。

## 13. 修复记录：护甲穿透与法术穿透分离（2026-12-25 17:xx，分支 `fix/separate-penetration`）

- **改动**：数据 `penPct` → `armorPenPct`/`magicPenPct`（MortalReminder=15 护甲；SorcerersShoes=8、VoidStaff=20、Shadowflame=8 法术）；`EquipmentDef/Profile/StatSystem/Catalog/balance_sheet/本地化/EquipmentItem/EquipmentDevCommand` 拆分两字段、两 caps（Vanilla 30/Calamity 35 各自独立）与展示；`AdApHelper.IsMagicalDamageClass`；`EquipmentPlayer` 按 item/proj DamageType 传 `magicalHit`，`ApplyWeaponHitModifiers` 只加对应类型穿透、破甲仅物理；`MayhemPlayer` 把 `magical` 传给 Silver/Gold `ModifyHitNPC`（Erosion 护甲穿透仅物理；ThreadtheNeedle 双 18% 各自命中）；生成器/SCHEMA/README/DECISIONS/本地化（Erosion/ThreadtheNeedle 描述）同步；`verify_calamity.py` 字段清单更新。
- **验证**：`verify_equipment.py --skip-build --skip-gen --strict` → **PASS 71 / FAIL 0 / WARN 7 / INFO 11**（新增护甲/法术穿透分离断言：命中二选一、破甲仅物理、Erosion 仅物理、ThreadtheNeedle 双 18%、数据 4 件归属、旧 PenPct/CapPenPct/StatPen 无残留；更新 schema/本地化/聚合断言）；`verify_calamity.py` → **PASS 13/13**；`dotnet build ... -p:BuildMod=false` → 0 错误 / 3 既有无关警告；`generate_equipment.py` 47/47 校验通过并生成最新 Catalog/balance_sheet/本地化。
- **未验证/风险**：用户仍在运行游戏占用 `.tmod`，未打包/进游戏；实际物理/魔法命中穿透与非暴击/暴击/破甲/ThreadtheNeedle/Erosion 的实机数值需冒烟或实机确认（尤其 tModLoader `ScalingArmorPenetration` 对魔法伤害的防御结算是否与物理一致——按引擎统一防御实现，静态/逻辑层已按对应类型注入）。多人同步未验证。

## 9. Lead 收尾补丁记录（12:37，新模型验收后）

- **仅手持封顶**：`EquipmentPlayer.ModifyWeaponDamage` 入口加入 `if (Player == null || !ReferenceEquals(item, Player.HeldItem)) return;`；非手持 `GetWeaponDamage` 查询不再受当前装备封顶影响，缓存写回只在手持时发生。已重跑 `verify_equipment.py --skip-build --skip-gen --strict` → **PASS 70 / FAIL 0 / WARN 7 / INFO 11**（脚本对入口门控/缓存路径检查均通过）；`generate_equipment.py --check --strict` 47/47；`build_tml.ps1` 0 错误 / 3 既有警告；`verify_calamity.py` 13/13。
- **CSV 格式**：`tools/equipment/data/w2.json` 中 `SteraksGage.local.ad` 改为整数 `40`；重生成后 `balance_sheet.csv` 该列输出 `40`。
- **最终无头 smoke**（隔离目录 `%TEMP%\tml_smoke_adap2`，CalamityMod 2.2.4 + Music 2.1，latest `.tmod`）：12:36:23 日志 `[Equipment] 加载完成：装备 47 件，效果 37 个，profile=Calamity，校验问题 0 个`；`[Equipment] 配方注册完成：基础 47 条，灾厄 42 条，跳过 0 条；calamityInstalled=True，activeProfile=Calamity`；stdout 出现 `Server started`。仅证明加载/注册；**不证明**游戏内面板/伤害/HUD 行为。
- 收尾时 canonical hjson 已重新生成（3 个生成块标记齐全，zh/en 可被 python-hjson 语义解析）。
