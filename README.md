# 🌀 League Of Legends Things
<img width="1919" height="984" alt="image" src="https://github.com/user-attachments/assets/e2762327-5b47-4199-a236-6f004faba874" />


> **STILL W.I.P (开发中)** > *LoL-inspired mod for tModLoader.*

一款为 tModLoader 设计的、灵感源自《英雄联盟》的杂项模组。
目前仅实现了部分符文，后面可能会实现一些boss或是武器等。


---

## 🌍 English

### Key Features
* **Rune System:** Includes Keystones and minor runes inspired by League of Legends.
* **Custom UI:** Dedicated interface for rune selection and detailed descriptions.
* **Immersive Experience:** Includes custom visual effects and SFX feedback when runes proc.
* **Upcoming*:** Bosses, weapons, etc.

### Notes
* **Compatibility:** Full support for both Single-player and Multiplayer(maybe).
* **Balancing:** Stats and mechanics are subject to change for better gameplay balance.
* **IT'S OP RIGHT NOW**

---

## 🏮 中文介绍

### 核心功能
* **符文系统：** 深度参考《英雄联盟》设计的基石符文与普通符文组合。
* **内置界面：** 拥有自定义的符文选择面板，包含详细的中文说明。
* **反馈效果：** 符文触发时带有专属的视觉特效与音效反馈。
* **大饼🫓：** Boss，武器等。

### 说明事项
* **模式支持：** 完美适配单人模式与多人联机（或许吧）。
* **持续更新：** 为了游戏体验，数值可能会在后续版本中持续调整。
* **现在很超模**

## 🏹 臻冰之弓 · 四阶升级线

按 Terraria 阶段配套艾希皮肤，臻冰之弓现在可以从困难模式前一路升级到月后终盘：

| 阶段 | 武器 | 艾希皮肤 | 核心特性 |
|---|---|---|---|
| 困难模式前 | **臻冰之弓** | 经典艾希 | 36 伤害，游侠专注 / Q 五连射 |
| 困难模式早期 | **女皇·臻冰之弓** | 女皇 艾希 | 64 伤害，穿透 2，霜火 + 减速 |
| 月亮领主前 | **西部天使·臻冰之弓** | 西部天使 艾希 | 120 伤害，穿透 3，点燃 + 日耀灼烧 |
| 月亮领主后 | **掠星女皇·臻冰之弓** | 掠星女皇 艾希 | 210 伤害，穿透 5 + 15 破甲，Q 七连星矢，星蚀 / 日耀 / 霜冻 |

四阶共用游侠专注与右键 Q 机制；贴图统一 50×80，握把对准手心。完整属性表、合成配方、阶段可达性与代码结构见 **[ASHE_TRUE_ICE_BOW_TIERS.md](./ASHE_TRUE_ICE_BOW_TIERS.md)**。

> **Q 反滥用（2026-12-22 深夜追加）**：单次实际受伤 **> 50** 或 **连续两轮 Q 齐射未命中** → 立即打断连射、清空专注并进入 **5 秒 Q 冷却**（轻伤仍断 Q 但不追加冷却；重击即使当时未开 Q 也会触发冷却）。判定口径、轮次追踪与验证状态见 **[ASHE_TRUE_ICE_BOW_TIERS.md](./ASHE_TRUE_ICE_BOW_TIERS.md)** 第 8 节。
> 冷却期间普攻可继续叠层，但**不会提前进入就绪/播放就绪音效**；冷却结束当帧若已保持 4 层才正式就绪并播放音效。

## ⚔️ 装备系统（Equipment）

以**饰品**为载体的 LoL 风格装备系统，共 **47 件**成品（数据驱动、可批量扩展）：

- **阶段**：T0 多兰 5 件（多兰之刃 / 弓 / 盔 / 戒 / 盾）→ T1（6 件传说 + 6 双靴子）→ T2（8 件）→ T3（9 件）→ T4（心之钢 + 10 件斗魂棱彩 + 2 件斗魂专属传说）。
- **数值（2026-12-25 直接 AD/AP 改版）**：装备直接提供 **AD / AP 点数**（如无尽之刃 `+75 攻击力`、`+25% 暴击率`、`+15% 暴击伤害`；死亡之帽 `+130 法术强度`），不再以 `% 武器伤害` 折算。**按武器伤害类型归属**：`最终AD = 0.4×物理武器原始面板 W + 0.6×装备AD合计`（魔法/召唤武器只计 `0.6×装备AD`）；`最终AP = 0.4×法术/召唤武器原始面板 W + 0.6×装备AP合计`（物理武器只计 `0.6×装备AP`）；异类装备属性仍计入对应 AD/AP。`最终武器面板 = min(W, y(x))`，`y(x) = (AD+AP)×(0.9 + 0.1×((x−1)/6)^0.75)`、`N=7`、`x=有效装备件数`；空装 `AD+AP = 0.4W` → `P = 0.36W`，7 件纯防御装 `0.40W`，AD/AP 装备可把面板拉回原始面板但不超过 W。装备 AD/AP 合计上限 Vanilla 400/700、Calamity 450/800（Calamity 直接值 ×1.10），生命/防御/攻速/暴击/暴伤/穿透等属性与上限沿用规划 §5；暴击伤害使用真实 `HitModifiers.CritDamage` 层，穿透映射为 `ScalingArmorPenetration`。**AD/AP 增伤（恢复伤害类别注入）**：最终 AD/AP 换算成对应伤害类别 Additive `bonus = stat/(stat+200)`（AD→物理类、AP→魔法/召唤类；经过 `GetPhysicalBonus/GetMagicalBonus` 的符文/增幅器与武器命中都吃到）；实际有效面板 = `P×(1+武器对应类型增伤)`，`P=min(W,y)` 仍是基础封顶值；装备固定 proc 独立结算不吃该增伤。**海克斯数值纳入 AD/AP**：属性锻造器固定 AD/AP/全伤（`GetPhysicalFlat/GetMagicalFlat`）与全部银/金/棱彩增幅器提供的 AD/AP 百分比、适应之力、AP%/ADAPt/EscAPADe 转换（`GetPhysicalBonus/GetMagicalBonus` 扣除增伤注入后的部分）按 `hex = flat + pct×unitW` 计入最终 AD/AP；HUD 悬停额外显示 `海克斯加成：AD +X / AP +Y`，`/equipstats` 输出 `hexAD/hexAP`。详见 [tools/equipment/DECISIONS.md](./tools/equipment/DECISIONS.md) 末节。
- **穿甲与法穿分离（2026-12-25 修复）**：`armorPenPct`（护甲穿透）与 `magicPenPct`（法术穿透）改为两个独立字段、各自累加并各自封顶（Vanilla 各 30% / Calamity 各 35%），装备工具提示与 `/equipstats` 分开显示。**物理命中只结算护甲穿透（含 Black Cleaver/Erosion 的破甲），魔法/召唤命中只结算法术穿透**；两者不会再像此前单一 `penPct` 那样合并相加后同时作用于所有命中。当前数据：凡性的提醒 `+15% 护甲穿透`；法师之靴 `+8%`、虚空之杖 `+20%`、影焰 `+8%` 法术穿透；`ThreadtheNeedle`（穿针引线）同时给 18% 护甲穿透与 18% 法术穿透（各自类型命中生效）；`Erosion` 的护甲降低只对物理命中生效。持续伤害/装备固定 proc 仍按各自伤害类型走 `ScalingArmorPenetration` 穿透结算，不加真实伤害。
- **唯一性**：同名唯一、靴子最多 1 双、棱彩最多 1 件（只统计有效饰品栏，不计时装/社交栏）。
- **获取**：全部可合成，只使用原版材料 + 终盘材料「斗魂棱彩」（月亮领主掉落 2–4 个）；配方不出现任何装备成品，铁/铅、秘银/山铜、任意木材使用 `RecipeGroup`。制作站：铁砧/铅砧 → 秘银砧/山铜砧 → 远古操纵机。
- **主动装备**（中娅沙漏、石像鬼石板甲、渴血战斧、永霜、狂风之力、黑洞护手、兰顿之兆）：默认 **F** 键触发（设置 → 按键绑定可改键），每件独立冷却并吃装备技能急速；左下角主动 HUD 显示图标与冷却。死亡/受控时不可用。
- **Boss 适配**：控制改为减速/易伤/减伤；百分比生命伤害有 Boss 系数与单次上限；装备 proc 不会再次触发装备/增幅器/符文的命中链，增幅器飞弹也不触发装备命中。
- **灾厄可选软联动**：`Auto`（检测到 CalamityMod 时自动切灾厄配方/数值）/ `Vanilla` / `Calamity`（未安装时回退基础并告警）。不引用 Calamity 程序集；T0 多兰保持基础配方，T1–T4 替换灾厄进度材料（T4 仍需斗魂棱彩）；灾厄材料缺失时自动回退基础配方。设置见 **设置 → 装备系统 → 灾厄联动配置**。
- **文档 / 工具**：设计见 [EQUIPMENT_SYSTEM_PLAN.md](./EQUIPMENT_SYSTEM_PLAN.md)；数据规范 [tools/equipment/data/SCHEMA.md](./tools/equipment/data/SCHEMA.md)；修改 `tools/equipment/data/w*.json` 后运行 `python tools\equipment\generate_equipment.py` 生成物品类、数据表、本地化与平衡表；验收记录见 [tools/equipment/VERIFICATION.md](./tools/equipment/VERIFICATION.md)。
- **开发者测试命令**（需先在 设置 → 符文配置 → 开发者模式 中开启）：`/equipstats` 打印装备聚合、直接 AD/AP、W/最终面板与 `x`/`y(x)` 明细；`/equipgive <Id|all>` 获取测试装备。

> **版权署名**：League of Legends item names and original icon artwork are property of Riot Games; pixelized/modified for this non-commercial fan project. 本模组与 Riot Games 无关联；装备图标为 32×32 衍生像素图（详见 [tools/equipment/README.md](./tools/equipment/README.md)）。

---

## 🛠️ Credits
> **tModLoader LeagueOfLegendThings** > **Developed By:** PeanutsLOL & GitHub Copilot
>
> **Thanks for Riot Games gave us such a game to play**
>
> League of Legends item names and original icon artwork are property of Riot Games; pixelized/modified for this non-commercial fan project.
