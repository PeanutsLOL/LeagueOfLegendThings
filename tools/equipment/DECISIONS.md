# 装备系统 · 已拍板决策记录

> 对应 `EQUIPMENT_SYSTEM_PLAN.md` §0.1 / §13.2。2026-12-25 由用户确认，全部采用计划推荐方案；实施中新增的本地化适配也记录在此。

## 用户确认事项（A–H / §13.2）

| 编号 | 决策 | 结论 |
|---|---|---|
| A | 装备载体 | **v1 饰品**（`Item.accessory = true`）；数据层与载体解耦，W4 再评估专用 6+1 面板 |
| B | 显示方式 | **显示本地折算值**（如 `+18.8% 攻击力`），不显示 LR 原值；LR 仅留在 `manifest.json` / `tools/equipment` 审计 |
| C | 首发规模/节奏 | 按 **W0 → W1 → W2 → W3** 逐波推进；本仓库最终覆盖全部 47 件 |
| D | AD/AP 改造权限 | **允许**加装备层 caps、ADAPt/EscAPADe 转换（0.80 系数）；**不改写现有增幅器/符文公式**；必要时只加统一软上限（目前未启用全局软上限，先观察） |
| E | 斗魂棱彩 | **接受** Moon Lord 掉落 2–4 个/次的新终盘材料；棱彩装备**最多 1 件**；Arena 专属传说**不消耗**棱彩 |
| F | 主动装备 | **W3 实装**；默认键位 **F**（`KeybindLoader` 可改键）；死亡/受控不可用；HUD 显示冷却 |
| G | 灾厄联动开关 | **Auto + 可覆盖**：`Auto`（检测到 CalamityMod 自动切灾厄）/ `Vanilla` / `Calamity`（未安装回退基础并告警一次） |
| H | 灾厄配方/数值范围 | T0 多兰 5 件保持基础配方；T1–T4 使用灾厄进度材料；T4 仍消耗斗魂棱彩；灾厄数值用独立 caps/倍率（不整套乘倍数）；只做数值+配方软联动，不修改灾厄本身 |

## 实施中确定的技术口径（计划允许的“简化方向”/本地适配）

### 数值层
- **护甲/魔抗统一折算为防御**（§5.6 v1 方案）；法穿/护甲穿透统一映射为 `ScalingArmorPenetration`；无真实伤害、无独立魔抗减伤管线。
- **暴击伤害倍率**：使用 tModLoader 1.4.4 `NPC.HitModifiers.CritDamage`（真实暴击倍率层），无需退化方案；装备层总上限 +0.40（Vanilla）/ +0.50（Calamity）。**Infinity Edge** 的暴击伤害就是纯属性 `critDamageBonus 0.15`（不另设“暴击终结”额外伤害），`passive = null`。
- **灭世者的死亡之帽**：核心新增 `EquipmentEffect.ApTotalMultiplier`（默认 1.0，Rabadon 1.30）；`EquipmentStatSystem.Aggregate` 先对所有装备 AP 求和再乘 1.30，最后受装备 AP 上限封顶（Vanilla 70% / Calamity 80%）。因此 HUD、ADAPt、EscAPADe 自动一致；物品自身属性行仍显示 `+20.8% 法术强度`。
- **Atma's Reckoning**：按总暴击率（含装备/武器/增益）转化 +防御（每 2% +1，最多 +20）与 +AD%（每 1% +0.15%，最多 +12%），转化值在 `UpdateEquips` 内按当前剩余装备层上限截断后注入，不绕过 caps。
- **Heartsteel**：`local +180`（Calamity 缩放为 216）+ 被动每层 +6、上限 +60（Calamity 上限 ×1.35=81）；合计 ≤ 对应 profile 的生命上限；死亡/离开世界/换世界清空（不跨世界持久化），不写存档。
- **Rabadon/Heartsteel 之外的固定值 proc**：Calamity 下统一 ×`ProcScale`(1.4)；护盾 ×`ShieldScale`(1.3)；治疗额外 ×`HealScale`(1.2) 且所有治疗都吃 `healShieldPct`（上限 25% / Calamity 32%）。

### 被动适配（Terraria 无对应原版机制时）
- **Randuin's Omen**（敌人不会暴击）：坚毅 = 单次直接/弹幕伤害的**基础伤害**（`npc.damage` / `proj.damage`）超过最大生命 15% 时，该次伤害 ×0.85；主动 = 10 格内减速 35% 2 秒（Boss 全额），CD 45s。
- **Frozen Heart**（敌人攻速无通用管线）：12 格光环使敌人移速 -20% 且**其攻击造成的伤害 -12%**（`EquipmentGlobalNPC.ApplySlow` + `ApplyChill`；Boss 移速 -10%、伤害 -6%）。
- **重伤**：非 Boss 生命回复降低 40%，Boss 完全抑制自然再生（`EquipmentGlobalNPC.ApplyGrievous`）；重复命中刷新不叠加。
- **Everfrost**：非 Boss 用 `ApplyFreeze` 定身 1.25s，随后 35% 减速 2s；Boss 改 35% 减速 2.5s + 易伤 10% 2.5s。
- **技能急速**：只作用于装备主动（`CDR = AH/(100+AH)`，封顶 40%）；不改增幅器/符文冷却。
- **韧性**：作用于 `EquipmentPlayer` 白名单内的负面减益时长（按 `tenacityPct` 累积加速计时）；不影响装备对敌人的减速。Boots of Swiftness 的“缓速抗性”由通用 `tenacityPct` 表达（同时缩短其他白名单减益）。
- **吸血**：装备 `vampPct` 走现有 `LeechPoolCollector`/`LeechPoolPlayer` 池；只由武器命中触发（装备 proc、增幅器飞弹、召唤物命中不触发）；`healShieldPct` 放大吸血池回血（消耗池量不变）。
- **DoT/百分比伤害**：`Liandry`（2%/s，Boss 1%，每跳 60/40）、`Demonic Embrace`（1.5%/s，Boss 0.75%，每跳 35/25）、`Black Hole`（1.5%/s，Boss 0.75%，每跳 35/30，总计 420/240）、`Divine Sunderer`（6% 最大生命，Boss 4%，上限 80/40）、`BotRK`（当前生命 4%，上限 60，Boss 2%/30）、`Night Harvester`（90 + 12% 最大生命，Boss 百分比上限 30）。全部走 `EquipmentDamage` 普通伤害结算（受防御），Calamity 下再由核心的相对上限（每次 ≤0.75% 最大生命，Boss ×0.65）拦截。
- **护盾**（Maw 15% / 5s / 45s；Sterak 20% / 5s / 60s；Gargoyle 28% / 4s / 60s）：吸收量在 `OnHurt`（扣血前）补回生命的方式实现；多个护盾共享同一剩余伤害，不会对同一次伤害重复吸收；可被打破；吃 `healShieldPct` 与 Calamity `ShieldScale`。
- **Guardian Angel**：`PreKill` 触发一次复活（40% 最大生命 + 2s 无敌），180s CD，每场 Boss 战至多一次；离开世界/新 Boss 战重置；死亡清除状态。
- **Zhonya**：2.5s 金身（免疫 + 禁止行动，`Player.SetCCed()`/`noItems` + 控制轴清零；`Player.CCed` 在 tModLoader 1.4.4.9 为只读属性），结束后 1.5s 减伤 30%，90s CD（受急速）。
- **Crown**：触发受击当次及随后 1.5s 受伤 -55%，28s CD。
- **Force of Nature**：受魔法/元素伤害叠 1 层（0.5s ICD，最多 5 层，每层 -3% 全伤害，8s 未触发清空）。
- **Trinity Force**：武器命中额外 60% 本次伤害的物理伤害，1.5s CD；`Galeforce` 导弹伤害 = 60 + 40% 手持武器伤害；`NightHarvester` 命中爆发半径 140；`Goredrinker` 220 半径、100 + 12% 自身最大生命物理、每命中回复 4% 最大生命（单次最多 12%）。
- **Boss 判定**：`target.boss` 或核心 `EquipmentDamage.IsBoss` 列出的多段 Boss 部件（Moon Lord 部位/世界吞噬者/毁灭者/双子/Plantera/Golem 等）。

### 载体/交互
- 只统计非社交饰品栏（`Player.armor[3..9]`）；同名先装备者生效；第二双靴子/第二件棱彩不生效（`IgnoredDefs` 可经 `/equipstats` 查看）。
- 工具提示：类型+阶段、本地属性行（按当前 profile 缩放后的本地值；不显示 LR）、被动/主动说明、唯一性行、Calamity 激活时的“灾厄联动配置”行、风味文本。
- 主动：同一按键按饰品栏顺序触发**第一件冷却就绪**的主动装备；HUD 在左下角显示主动图标/剩余秒数/就绪状态；冷却与可用性由核心统一处理。
- 开发者命令（`RuneConfig.DeveloperMode` 开启后）：`/equipstats`、`/equipgive <Id|all> [count]`。
- HUD：AD/AP 面板悬停提示追加“装备加成：AD +X% / AP +Y%”（Calamity 时带标记），数值为当前手持武器**实际吃到**的装备贡献（ADAPt/EscAPADe 转换后）。

### 灾厄 profile
- 软检测：`ModLoader.HasMod("CalamityMod")`；材料 `ModContent.TryFind<ModItem>("CalamityMod", ...)`；无编译期引用、无 `modReferences`。
- 配方：基础配方永远注册；检测到 Calamity 且该件有灾厄材料表时，同时注册灾厄配方，通过运行时 `Condition` 二选一（`Conditions.VanillaProfile` / `Conditions.CalamityProfile`）。灾厄材料缺失 → 告警并只保留基础配方。
- 数值：`EquipmentProfile` 独立倍率/caps：HP×1.2、防御×1.15、治疗护盾×1.3、ProcScale 1.4、ShieldScale 1.3、StackCapScale 1.35、CooldownScale 0.9；caps 见 §6.9.3。
- 详见 `tools/equipment/CALAMITY_PROFILE.md`。

## 审计后补充口径（2026-12-25 独立验收修复）

- **效果层附加属性计入 caps**：`EquipmentPlayer` 新增 `ReserveDefenseRoom / ReserveMoveSpeedRoom / ReserveAttackSpeedRoom / ReserveAdPctRoom`，每帧在效果 `UpdateEquips` 前重置；以下附加属性在“剩余装备层上限”内生效，不再突破 caps：
  - Phantom Dancer 暴击后的 +10% 移速 / +6% 攻速；
  - Night Harvester 触发后的 +15% 移速；
  - Demonic Embrace 的 +8 防御（与 Atma 共享剩余防御上限）；
  - Atma's Reckoning 转化 AD%（并走 ADAPt 的 0.80 转换；HUD 的装备加成含 Atma 转化部分）。
  - 说明：触发型 buff 若已达装备层上限则只生效剩余额度（工具提示仍写名义值）；原版/增幅器等非装备层移速攻速不在此 caps 内（计划 §5.2 只约束装备层）。
- **Atma's Reckoning 转化 AD 与 ADAPt**：按上一帧 `MayhemPlayer.ConvertedTypeTarget` 判定；ADAPt 生效时以 0.80 并入 Magic/Summon，其余情况并入物理类；武器切换的首帧可能存在 1 帧滞后。
- **Trinity Force 咒刃**：改为按 `player.GetWeaponDamage(held) × 60%` 计算（“60% 武器伤害”字面），不再用已暴击/已减防的本次命中伤害；持有非伤害物品时回退为 `damageDone × 60%`。
- **BotRK 与 Calamity**：Calamity profile 下加 0.5s 内置冷却（按玩家全局），避免高频命中让相对上限被动膨胀；Vanilla 仍为每次武器命中触发（上限 60 / Boss 2%·30）。`w1.json` 工具提示已补充“灾厄联动配置：内置冷却 0.5 秒”。
- **Heartsteel 热切换**：`UpdateEquips` 每帧把已累计 `BonusLife` clamp 到当前 profile 的 `round(60 × StackCapScale)`；Calamity → Vanilla 热切不会保留 61–81 的越界生命。
- **Black Hole 与 Calamity**：Calamity 下不叠加固定总上限 420/240，仅用相对上限（每跳 ≤0.75% 最大生命，Boss ×0.65）；Vanilla 保持 420/240 总上限。
- **T0 多兰在 Calamity 下**：配方保持基础（铁/铅、木材、红玉等）；数值仍按 Calamity 倍率缩放（HP×1.2、防御×1.15，如 DoranBlade 30→36 HP）；`calamity_local.json` 可逐件覆写，但当前无需。
- **Calamity caps 额外放宽（有意保留）**：HealShield cap 25→32、Pen 30→35、Tenacity 25→30，并额外 `HealScale=1.2`（另 `ShieldScale=1.3`、`MultHealShieldPct=1.3`），对应 §6.9.3 的“治疗/护盾 ×1.25–1.4”范围；当前装备最高 Pen 20 / Tenacity 20 / HealShield 15→19.5，放宽 caps 暂不会触顶，但整体治疗/护盾倍率约 1.35–1.55×，作为 Calamity 终盘强度预留并在 `CALAMITY_PROFILE.md` 记录。
- **重伤/韧性**：重伤在 `GlobalNPC.UpdateLifeRegen` 中处理（Boss 本次自然再生置 0、非 Boss 本次 lifeRegen ×(1−pct)；引擎每 tick 重建 lifeRegen，不残留）；Terraria 原版 NPC 较少使用正 lifeRegen，故“抑制再生”主要对确有自然回复的敌人生效。玩家韧性按 `x/(1−x)` 每 tick 额外扣减，使总减益时长缩短比例 = `tenacityPct`（25% → 缩短 25%）。
- **多人（未验证）**：装备 proc 伤害/DoT/护盾的权威性与同步未实现独立网络包，依赖 tModLoader 默认 `SimpleStrikeNPC` 与 ModPlayer 行为；`Profile` 依赖 tModLoader ServerSide 配置同步（已由静态/反编译核对，见 `CALAMITY_PROFILE.md` §9）。多人实机未验收，列在 `VERIFICATION.md` UNVERIFIED-RUNTIME。

## 2026-12-25 用户改版：直接 AD/AP + 40/60 加权 + 归一化武器面板曲线

> 本节取代前文与 `EQUIPMENT_SYSTEM_PLAN.md` 中“装备按百分比注入武器伤害（adPct/apPct）”的旧 AD/AP 模型；其余属性（生命/防御/攻速/暴击/暴伤/穿透/吸血/治疗护盾/移速/急速等）与配方/唯一性/灾厄联动不变。

### 用户给定

- “AD AP 的计算改为手持武器的 40% 加装备的 60%”：`最终AD = 0.4×手持武器面板 + 0.6×装备AD数值`（AP 同理）。
- `最终武器面板 = min(原始武器面板, y(x))`；`原始武器面板 W` = 未穿装备时的武器基础面板。
- `y(x) = (AD+AP)×0.9 + Δ×((x-1)/(N-1))^p`，`g(t)=t^p`，`p=0.75`；作为归一化幂公式，`x/N/Δ` 与具体平衡数值由实施者自定。
- “将所有装备调回直接显示 AD 与 AP 加成”：装备本地属性改为直接 AD/AP 点数并直接显示（不再显示 `% 攻击力/% 法术强度`）。

### 实施口径（具体平衡数值）

- **直接 AD/AP 数据**：`local.ad` / `local.ap` 取代 `adPct` / `apPct`，数值取各装备 LoL LR 原始 AD/AP（Data Dragon 16.24.1）。`SteraksGage` 的 16.24.1 LR 无基础 AD，沿用其旧版设计值 `ad: 40`（`lr` 不伪造，仅 `local.ad=40`）。`AtmasReckoning` 无基础 AD/AP，其被动按新模型改为直接 AD。工具提示显示当前 profile 实际生效值：`+60 攻击力` / `+80 法术强度`（Calamity 下 ×1.10）。
- **AD / AP 公式（按武器伤害类型归属，2026-12-25 修复）**：物理武器 → `AD = 0.4×W + 0.6×G_AD`、`AP = 0.6×G_AP`；魔法/召唤武器（Magic / Summon / MagicSummonHybrid / SummonMeleeSpeed）→ `AP = 0.4×W + 0.6×G_AP`、`AD = 0.6×G_AD`；异类装备属性仍计入对应 AD/AP。`W` = 未穿装备的原始武器面板（由 `ModifyWeaponDamage` 钩子在应用封顶前的 `StatModifier` 计算），`G_AD`/`G_AP` = 装备直接 AD/AP 合计（含 Rabadon 的 AP 总值 ×1.30；Calamity ×1.10）。因此 `AD+AP = 0.4×W + 0.6×(G_AD+G_AP)`；不再把武器 40% 同时加给 AD 与 AP。
- **归一化幂曲线**：
  - `N = 7`（3..9 共 7 个有效饰品栏），`x = clamp(有效装备件数, 1, 7)`（0 件按 1 处理；0 件与 1 件在件数项上同为 `t=0`，1 件另有 AD/AP 装备数值）。
  - `t = (x-1)/(N-1) ∈ [0,1]`，`g(t) = t^0.75`（前快后慢）。
  - `Δ = 0.10×(AD+AP)`，即 `y = (AD+AP)×(0.9 + 0.1×g(t))`：从 1 件的 90% 归一化增长到 7 件的 100%。
  - `最终武器面板 P = min(W, y)`，工程实现在 `EquipmentStatSystem.ComputeFinalWeaponPanel` + `EquipmentPlayer.ModifyWeaponDamage`（把本次 `StatModifier` 从 W 缩放到 P；`GetWeaponDamage` 及所有依赖它的装备效果/符文/普攻统一看到 P）。
  - 平衡示例（按类型归属后）：`W=100` 物理空装 `AD=40, AP=0` → `AD+AP=40`、`y=36`、`P=36`；空装法术 `AP=40, AD=0` → 同样 `P=36`。物理 `W=100` 装 1 件无尽之刃（+75 AD，`x=1`）→ `AD=85, AP=0`、`y=76.5`、`P=76.5`；2 件 AD（无尽+守护天使，+130，`x=2`）→ `AD=118`、`AD+AP=118`、`y=118×(0.9+0.1×0.2608)=109.3` → `P=100`；6 件 AD（+340，`x=6`）→ `AD=244`、`y=240.9` → `P=100`。`W=300`：空装 `P=108`；1 件无尽 → `AD=165`、`P=148.5`；2 件 AD → `AD=198`、`P=183.4`；3 件 AD（+185）→ `AD=231`、`P=217.5`；6 件 AD → `AD=324`、`P=300` 封顶。7 件纯防御装（无 AD/AP）：`AD+AP=0.4W`、`g=1` → `P=0.40W`（100→40，300→120）。注意：按类型归属后空装/纯防御装面板显著低于此前“双属性同加”版本（0.72W→0.36W / 0.80W→0.40W）；若要维持旧手感，可把 `PanelCurveBaseFactor` 0.9 调高（如 1.8）或提高装备权重，当前 PR 仅按用户要求修类型归属，不擅自改用户给定系数。
- **装备层上限**：`CapAd` Vanilla 400 / Calamity 450；`CapAp` Vanilla 700 / Calamity 800；`Aggregate` 对直接 AD/AP 合计封顶（Rabadon ×1.30 在 AP 封顶前生效）；`MultAd/MultAp` Calamity ×1.10。`AtmasReckoning` 每 1% 总暴击 +0.5 AD（最多 +40），经 `ReserveAdRoom` 计入装备 AD 合计与 CapAd，不再经由物理伤害类注入。
- **移除旧注入**：删除 `EquipmentStatSystem.ApplyOffense` 与 `GetEffectiveOffenseForHud`，`MayhemPlayer.PostUpdateEquips` 不再注入装备百分比；`ADAPt/EscAPADe` 的手持武器类型转换、固定点数转换与其它系统保持原样（不再叠加装备百分比转换）。`NashorsToothEffect` 改用新 `GetAp`（直接 AP）计算 15% 法术强度加成。
- **HUD / 开发命令**：左下角 HUD 显示 `AD`/`AP`（四舍五入整数；按当前武器类型分别由武器 40% + 装备 60% 得出，异类装备仍计入）；悬停显示 `AD = 0.4×物理武器面板 + 0.6×装备AD`（法术/召唤武器只计装备 AD）、`AP = 0.4×法术/召唤武器面板 + 0.6×装备AP`（物理武器只计装备 AP）、装备直接 AD/AP 贡献与 `武器面板 W→P（x 件数）`。`/equipstats` 打印直接 AD/AP、W、P、`x/N`、`g(t)`、`y(x)` 与装备合计，便于实机核对。


## 2026-12-25 AD/AP 增伤恢复：伤害类别 Additive 注入（用户确认口径）

> 用户反馈：“目前 AD/AP 的增伤未生效，只有吃 AD/AP 的装备才生效，这并非我想要的”；在确认选项中选定 **“恢复伤害类别注入”**：把 AD/AP 换算回伤害类别 Additive，让武器与吃 `GetPhysicalBonus/GetMagicalBonus` 的符文/增幅器生效，**装备固定 proc 仍不吃**。并授权提出更平衡的换算算法。

### 实现

- **递减换算公式**：`DamageBonusHalfPoint = 200f`；`ComputeDamageBonus(stat) = stat / (stat + 200)`（stat≤0 → 0）。
  - `AD → 物理类增伤`（`AdApHelper.AddAd`，Melee/Ranged/Throwing/Default）；`AP → 魔法/召唤类增伤`（`AdApHelper.AddAp`，Magic/Summon，Hybrid 继承抵消）；均以 Additive 百分比加到伤害类别。
  - 为什么用递减 `x/(x+K)` 而非直接 `x%` 或旧线性百分比：AD/AP 现在是直接点数（空装 40、满装物理 244 / 法术 460+），若直接当百分比使用会达到 +244%/+460% 的乘数爆炸；`x/(x+K)` 单调、凹性递减、天然封顶 100%，K=200 时：
    - AD=40（空装 W=100 物理）→ **+16.7%**；AD=85（1×IE）→ **+29.8%**；AD=118（2×AD）→ **+37.1%**；AD=244（6×AD）→ **+55.0%**；AD=324（6×AD W=300）→ **+61.8%**。
    - AP=40（空装法术 W=100）→ **+16.7%**；AP=460（6×AP+死亡之帽封顶）→ **+69.7%**；AP=540（W=300）→ **+73.0%**。
    - 与旧装备层上限（+60% 物理 / +70% 法术）量级基本一致，但不再线性爆炸，也不会在高 AD/AP 时突然失效。
- **面板与增伤的关系**：`P = min(W, y(x))` 仍是基础面板封顶值（不把增伤塞进 W 以免循环/重复封顶）；有效武器面板 `Effective = P × (1 + weaponBonus)`，武器按当前有效类型取 `PhysicalDamageBonus` 或 `MagicalDamageBonus`（ADAPt/EscAPADe 转换后自动取对应类型）。`ModifyWeaponDamage` 先把入参 `StatModifier` 的 `Additive` 减去本 tick 注入量还原未注入 W，再算出 `P`、增伤与 `target=P×(1+bonus)`，把最终 `StatModifier` 精确缩放到 target（可升可降；`ScaleWeaponDamageModifier` 支持 Flat 边界）。
- **注入时机与单次注入**：`MayhemPlayer.PostUpdateEquips` 在 `RestoreConvertedItemType → ApplyHeldWeaponConversion` **之后先调用 `EquipmentPlayer.RefreshOffenseFromHeldWeapon()`**，按转换后的有效武器类型重建 W/AD/AP/增伤归属缓存（修复 Copilot review PR #3：ADAPt 把物理武器临时转为 Magic/Summon、EscAPADe 把纯魔法武器转为物理类型后，不能沿用 `UpdateEquips` 时按旧类型缓存的 AD/AP 与注入类别），再调用 `EquipmentStatSystem.ApplyOffense(Player)`；记录注入 tick/数值（`EquipmentPlayer.RecordDamageInjection`），下一次 `UpdateEquips` 前引擎已重置伤害类别，避免重复滚动。`RefreshOffenseFromHeldWeapon` 在注入前以 `_skipPanelHook` 读原始 W；`EnsureOffenseCache` 同一 tick 复用缓存，避免注入后重算 W 造成循环。
- **生效范围**：武器命中（`GetWeaponDamage`/`ModifyWeaponDamage`）；`RuneDamageHelper.GetHeldWeaponBonus` 读取的 Additive 含注入增伤（符文生效）；读 `GetPhysicalBonus/GetMagicalBonus` 的增幅器（LightemUp、Zealot、WarlockJuicebox 等）也看到注入增伤；`GetWeaponDamage` 的装备效果（Trinity/Galeforce 等）同样按有效面板提升。**装备 proc（`EquipmentDamage.Deal/DealPercentHp` 的固定值/%生命）不经过伤害类别，仍不吃 AD/AP 增伤**（用户确认口径，后续如需可另开 PR）。
- **HUD/命令**：悬停新增 `AD/AP damage bonus: 物理 +X% / 法术 +Y%` 与增伤后有效面板；`/equipstats` 的 `[Panel]` 增加 `effectivePanel` 与 `AD/AP bonus`。

### 数值样例（对齐 §2026-12-25 类型归属版本）

| 场景 | AD/AP | 增伤 | P=min(W,y) | 有效面板（实际武器命中） |
|---|---|---|---|---|
| 物理空装 W=100 | AD=40, AP=0 | 物理 +16.7% | 36 | 42.0 |
| 物理 1×IE W=100 | AD=85, AP=0 | 物理 +29.8% | 76.5 | 99.3 |
| 物理 2×AD W=100 | AD=118, AP=0 | 物理 +37.1% | 100 | 137.1 |
| 物理 6×AD W=100 | AD=244, AP=0 | 物理 +55.0% | 100 | 155.0 |
| 物理 6×AD W=300 | AD=324, AP=0 | 物理 +61.8% | 300 | 485.5 |
| 法术 6×AP W=100 | AP=460 | 法术 +69.7% | 100 | 169.7 |
| 7 件纯防御 W=100 | AD=40, AP=0 | 物理 +16.7% | 40 | 46.7 |

> 平衡观察：空装/纯防御虽然面板 P 低（0.36W/0.40W），但 AD/AP 增伤提供 +16.7% 后裸装约 0.42W；1 件 IE 后约 0.99W，6 件 AD 约 1.55W（旧模型约 1.6W），法术满装约 1.70W（旧约 1.7W）。若希望提高裸装/纯防御下限，可把 `PanelCurveBaseFactor` 从 0.9 上调（如 1.4–1.8）或把 `DamageBonusHalfPoint` 调小（如 150）；当前保留用户给定曲线系数，仅提出建议。


## 2026-12-25 海克斯数值纳入最终 AD/AP（用户确认范围：锻造器 + 增幅器全部）

> 用户反馈：“海克斯给的数值不会体现在 AD/AP 上”。确认口径：**属性锻造器固定 AD/AP（含全伤/信仰子碎片）+ 银/金/棱彩增幅器提供的 AD/AP、适应之力、AP%、ADAPt/EscAPADe 转换全部计入最终 AD/AP**。

### 来源与提取

- **固定点**：`GetPhysicalFlat = max(Melee/Ranged/Throwing/Default 的 Flat − Generic)`、`GetMagicalFlat = max(Magic/Summon 的 Flat − Generic)`。覆盖 `_cachedAD/_cachedAP`（属性锻造器 AD/AP/全伤/ Faith 子碎片）、`ADAPt/EscAPADe` 的固定点转移（`ApplyHeldWeaponConversion`）。
- **百分比**：`GetPhysicalBonus/GetMagicalBonus` 扣除本 tick 由 `ApplyOffense` 注入的 AD/AP 增伤后，得到增幅器自身 Additive：BluntForce +20%、WitchfulThinking 5–20%、MasterofDuality 每层 1.5–4.5%、OminousPact 最多 30%、Goliath +15%、HandOfBaron +25% 适应之力、ADAPt/EscAPADe 的 +15% 与转换产生的 Additive 等。
- **折算**：`hexAD = physFlat + physPct × unitW`，`hexAP = magFlat + magPct × unitW`；`unitW` 由当次原始武器面板（已减 AD/AP 增伤注入）剥离**当前武器类型**对应类别的海克斯直接 Additive/Flat 得到：`unitW = (rawWeaponPanel - matchingFlat) / (1 + matchingPct)`。
- **最终公式**：`baseAD/AP = 类型归属公式(unitW, 装备)`；`FinalAD = baseAD + hexAD`，`FinalAP = baseAP + hexAP`。`P = min(rawWeaponPanel, y(FinalAD, FinalAP, x))`（rawWeaponPanel 含海克斯直接加成，仍符合 `P≤原始面板`）；有效面板 `P×(1+基础 AD/AP 增伤)`。AD/AP 增伤只按 `baseAD/baseAP` 计算，避免海克斯直接 Additive/Flat 再被 `stat/(stat+200)` 二次放大。
- **刷新时机**：`EquipmentPlayer.ComputeOffenseFromRaw` 在 UpdateEquips / ModifyWeaponDamage 路径统一结算；`MayhemPlayer.PostUpdateMiscEffects` 在全部 `ApplyPassive/ApplyLatePassive` 后调用 `EquipmentPlayer.RefreshOffenseAfterAugments()`（走一次 `GetWeaponDamage` 触发 `ModifyWeaponDamage` 重算），保证 HUD/命令在当前 tick 就能看到海克斯 AD/AP，无需等命中。

### 数值示例（W=100、x=0、无装备，物理/法术空装）

| 海克斯来源 | 原始面板 raw | unitW | FinalAD | FinalAP | P | 有效面板 |
|---|---|---|---|---|---|---|
| 属性锻造器 AD +30（物理） | 130 | 100 | 40+30=70 | 0 | 63 | 73.5 |
| BluntForce +20% AD（物理） | 120 | 100 | 40+20=60 | 0 | 54 | 63.0 |
| BluntForce +20% + AD 碎片 +30 | 150 | 100 | 40+50=90 | 0 | 81 | 94.5 |
| WitchfulThinking +20% AP（法术）+ AP 碎片 +30 | 150 | 100 | 0 | 40+50=90 | 81 | 94.5 |
| 异类：物理武器 + AP 碎片 +30 | 100 | 100 | 40 | 30 | 63 | 73.5 |
| 满 6 AD（G_AD=340）+ BluntForce + AD 碎片 +30 | 150 | 100 | 244+50=294 | 0 | 150 | 232.4 |

> 结论：固定碎片 / 20% 增幅器按 `+30 AD` / `+20 AD` 名义值完整体现在 FinalAD/FinalAP（不再只通过 0.4×W 的 40% 隐性折算）；异类属性的海克斯也进入对应 AD/AP；获得 AD/AP 的海克斯会同步提高 `y(x)` 与面板。ADAPt/EscAPADe 的转换由 `GetPhysicalFlat/GetMagicalFlat` + `GetPhysicalBonus/GetMagicalBonus` 自动捕获（固定点转移、+15% 与转换 Additive），但两者同时出现在 AD/AP 上属按现有转换语义保留，实机如觉异常可再单独调。
- **HUD/命令**：悬停新增 `海克斯加成：AD +X / AP +Y`；`/equipstats` 的 `[Panel]` 增加 `hexAD/hexAP`。


## 2026-12-25 护甲穿透与法术穿透分离（用户反馈“穿甲和法穿共同生效”）

### 问题

此前只有一个 `penPct`/`PenPct`/`CapPenPct` 与单一 `ApplyWeaponHitModifiers` 注入：所有装备（凡性的提醒护甲穿透 + 虚空之杖/影焰/法师之靴法术穿透）的数值先相加，再对**所有**命中统一加到 `ScalingArmorPenetration`——导致物理命中吃到了法术穿透装的法穿、魔法命中吃到了凡性的提醒的穿甲，两类还共享一个 30%/35% 上限。Erosion 的护甲穿透也错误作用于魔法命中。

### 修复

- **数据与上限**：`penPct` 拆为 `armorPenPct` / `magicPenPct`；`EquipmentProfile` 拆为 `CapArmorPenPct`、`CapMagicPenPct`（均 Vanilla 30 / Calamity 35，**各自独立封顶**）、`MultArmorPenPct`/`MultMagicPenPct`=1；`EquipmentDef.EquipStatField`、`EquipmentStats`、`EquipmentStatBlock`、`EffectiveStats/Aggregate`、`EquipmentCatalog.Generated.cs`、`balance_sheet.csv`、本地化、工具提示、`/equipstats` 同步拆分。
- **数据归属**：
  - `MortalReminder.armorPenPct = 15`（AD 穿甲装）；
  - `SorcerersShoes.magicPenPct = 8`、`VoidStaff.magicPenPct = 20`、`Shadowflame.magicPenPct = 8`（AP 法穿装）；
  - 其余装备无穿透字段；旧 `penPct` 无残留。
- **命中类型判定**：`AdApHelper.IsMagicalDamageClass(DamageClass)`（Magic/Summon/MagicSummonHybrid/SummonMeleeSpeed → 魔法，其余 → 物理），与 `IsMagicalWeapon`、`W1HitTypes.IsMagical` 一致。`EquipmentPlayer.ModifyHitNPCWithItem` 用 `item.DamageType`、`ModifyHitNPCWithProj` 用 `proj.DamageType` 求 `magicalHit` 并传给 `ApplyWeaponHitModifiers(..., magicalHit)`。
- **命中注入**：`typePenPct = magicalHit ? Stats.MagicPenPct : Stats.ArmorPenPct`；只把对应一类按 `min(typePen/100, 1-cur)` 加法并入 `ScalingArmorPenetration`（Terraria 敌人统一防御，不加真实伤害；同一命中不会同时叠加两类装备穿透）。
- **破甲**：`ApplyShredToHit`（Black Cleaver 等）只在 `!magicalHit` 时调用——护甲削减只折算到物理命中；魔法命中不借破甲。Black Cleaver 本身仍只由物理命中叠层（已有 `W1HitTypes.IsPhysical` 守卫）。
- **增幅器**：`MayhemPlayer` 的 `ModifyHitNPCWithItem/Proj` 计算 `magical` 并传给 `SilverAugments/GoldAugments.ModifyHitNPC(..., bool magicalHit)`：
  - `SilverAugments.Erosion`：护甲穿透只在 `!magicalHit` 时注入；侵蚀层数仍按任意伤害叠层（描述同步说明“护甲降低只对物理命中生效”）。
  - `GoldAugments.ThreadtheNeedle`：同时给 18% 护甲穿透与 18% 法术穿透；物理命中只结算护甲穿透、魔法/召唤命中只结算法术穿透（同一命中只有对应一项 18%，不叠成 36%）。
- **验证断言**：`verify_equipment.py` 更新 schema/字段/本地化/聚合上限/数据归属（4 件穿透装备映射）并新增分离断言：物理/魔法各取对应字段、破甲仅物理、Erosion 仅物理、ThreadtheNeedle 双 18%、旧 `PenPct/CapPenPct/StatPen` 无残留。

### 数值影响

- 全 AD 物伤 build 出凡性的提醒：仍 +15% 护甲穿透（与旧相同，不再额外混入 AP 装的法穿）。
- 全 AP 法伤 build 出虚空/影焰/法师之靴：分别 +20/+8/+8，合计 36 但各自受 30% cap（实际法穿=30%）；物理命中不再吃到这 30%。
- 混出 AD 穿甲装 + AP 法穿装：物理命中只吃 15% 护甲穿透，魔法命中只吃 30% 法术穿透（此前两类相加共享 30% 上限并同时作用于任意命中）。
- 纯固定装备 proc 不经过 `ApplyWeaponHitModifiers`（无暴击/穿透/增伤），维持既有口径。
