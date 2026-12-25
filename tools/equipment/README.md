# Equipment Icons · Pillow 32×32 降分辨率像素图标

英雄联盟装备系统（见仓库根目录 `EQUIPMENT_SYSTEM_PLAN.md`）的图标素材。当前主交付是 **Pillow 确定性降分辨率版**：**47 件首发候选装备**的 **32×32 RGB 方形像素图标**（含 2026 版本全部 5 件多兰出门装、10 件斗魂棱彩、2 件 Arena 专属传说与 6 双靴子）。

> 用户最终选择：**用回最初使用 Pillow 降分辨率的那版**。之前两版 ComfyUI 尝试（64×64 高清版、32×32 Terraria 原版风格版）都已归档，不在当前交付中。
>
> 当前成品：`Content/Items/Equipment/Icons/<id>.png`（47 张，32×32、RGB、不透明方形，24 色 MEDIANCUT 无抖动 + 1px `#121018` 边框）。
>
> 归档：`legacy_comfy64/`（64×64 RGBA 高清 ComfyUI 版）、`legacy_comfy32/`（32×32 Terraria 风格 ComfyUI 版）。

## 目录

```text
tools/equipment/
├─ manifest.json               # 47 件：Data Dragon ID、来源、中文名、阶段、状态、像素信息
├─ fetch_icons.py              # 批量下载 64×64 原始图标（Data Dragon）
├─ pixelize_icons.py           # 当前流水线：64→32 BOX、24 色、去抖动、1px 边框
├─ preview/
│  ├─ contact_sheet.png        # 原图 64 / 成品 32 1× / 成品 32 3×（按阶段分组，四列）
│  └─ inventory_1x.png         # 32×32 实际物品栏尺寸（1×）总览
├─ legacy_comfy64/             # 归档：64×64 RGBA ComfyUI 版（图标/预览/脚本/旧 manifest）
├─ legacy_comfy32/             # 归档：32×32 Terraria 风格 ComfyUI 版（图标/候选/预览/脚本/旧 manifest）
└─ cache/
   └─ raw/<id>.png             # 原始 64×64 下载图（.gitignore，可重下）
```

最终成品：

```text
Content/Items/Equipment/Icons/<id>.png     # 47 张，32×32 RGB，全不透明方形图标
```

## 当前像素规格

| 项 | 当前值 |
|---|---|
| 画布 | **32×32**，RGB，全不透明（无 alpha 通道） |
| 原始图 | Data Dragon 64×64 RGB |
| 降采样 | `PIL.Image.Resampling.BOX` → 32×32 |
| 调色板 | **24 色**，`Image.Quantize.MEDIANCUT` 自适应量化，**关闭抖动** |
| 边框 | 1px，颜色 `#121018`（RGB 18,16,24），四边描边 |
| 唯一可见色 | 约 25 个（24 个量化色 + 边框色） |
| 后处理 | 无 AI；纯确定性缩放 + 量化 + 描边 |
| 预览 | `contact_sheet.png`（raw 64 / 成品 1× / 成品 3×）、`inventory_1x.png`（32×32 原尺寸） |
| 校验 | 47/47 均 32×32 RGB、`pillow-checked`；与归档前 Pillow 版逐文件 SHA-256 一致 |

**为什么保留方形背景**：LoL 原图是带背景的方形插画；Pillow 版直接保留方形构图并在外包 1px 深色描边，能在 32×32 下保留最高辨识度、制作完全可复现，不需要 AI 生成或人工修图。若之后想要透明底物件轮廓，可再评估；当前不做。

## 数据源：Riot Data Dragon 16.24.1

- 2026-12-25 从 `wiki.leagueoflegends.com` 的图片地址直连被 Cloudflare 403；改用 **Riot 官方 Data Dragon**（同一套游戏物品图标，版本锁定 `16.24.1`）。
- `manifest.json` 每件保留 `iconId`、`iconSource`、`wikiPage`；中文名为常用译名暂定，`zhStatus: reference; verify against CN client`，实施本地化前需在国服客户端逐项核对。
- **版本选图**：
  - 常规装备/靴子/多兰：经典 SR ID；
  - Arena 终盘：Arena ID（如 `663193` Gargoyle Stoneplate、`447122` Black Hole Gauntlet、`773083` Warmog's Armor）；
  - 多兰 5 件：`1055` 多兰之刃、`1086` 多兰之弓、`1120` 多兰之盔、`1056` 多兰之戒、`1054` 多兰之盾（当前版本没有额外第六件；多兰之刃即“剑”）。

## 用法 / 复现

在仓库根目录执行（Windows，Python 3 + Pillow）：

```powershell
# 1) 下载 manifest 里全部 64×64 原图到 cache/raw/（已存在跳过；--force 重下）
python tools\equipment\fetch_icons.py

# 2) 生成 47 张 32×32 Pillow 像素图标 + 重建预览 + 更新 manifest
python tools\equipment\pixelize_icons.py
```

- `fetch_icons.py` 只联网下载原图；失败会列出 id + 原因并返回非零退出码；不会在运行时联网。
- `pixelize_icons.py` 处理全部 item，写 `Content/Items/Equipment/Icons/<Id>.png`，更新 manifest 的 `pixel` / 归档说明 / `pixelInfo`（含 SHA-256、颜色数、尺寸、原始来源）与 `iconStatus = pillow-checked`，并重建 `preview/contact_sheet.png`、`preview/inventory_1x.png`。
- 当前 manifest 的 `pixel` 段记录最终参数：`canvas 32 / mode RGB / palette 24 / resample box / dither none / border #121018`。
- 重跑结果可重复：当前 47 张与之前 Pillow 版逐文件 SHA-256 完全一致。

## 归档（非当前交付）

| 目录 | 内容 | 为什么归档 |
|---|---|---|
| `legacy_comfy64/` | ComfyUI FLUX.2 Klein 4B + pixel-art LoRA 生成的 64×64 RGBA、32 色透明底图标（47 张）+ 预览/候选/旧脚本/旧 manifest | 用户反馈“太高清”，改回低分辨率后归档 |
| `legacy_comfy32/` | 同一 ComfyUI 模型按 Terraria 原版配饰风格重做的 32×32 RGBA、14 色 + 1px 描边透明底图标（47 张）+ 候选/旧脚本/旧 manifest + Terraria 风格对照图 | 用户最终选择 Pillow 降分辨率版，归档保留 |

- 两个归档目录里的脚本**不参与当前构建**，仅作历史参照；不要直接运行后覆盖 `Content/Items/Equipment/Icons/`。
- 归档的 ComfyUI 版本依赖本机 `D:\AI\ComfyUI`；Pillow 当前版不依赖 ComfyUI，可离线复现。

## 新增 / 修改装备图标

1. 在 `manifest.json` 的 `items` 增加条目：`id`、`en`、`zh`、`stage`、`role`、`iconId`、`iconSource`、`wikiPage`、`iconStatus: "todo"`。
2. 运行 `fetch_icons.py` → `pixelize_icons.py`。
3. 查看 `preview/contact_sheet.png` 与 `inventory_1x.png`：32×32 与 1× 下能否认出原装备、同系列是否混淆、`iconId` 与中英文名是否对应。
4. 脚本会自动将状态更新为 `pillow-checked`，并附带 `pixelInfo.sha256`。

## 已知事项

- 当前版是 **LoL 原图缩到 32×32 的方形像素图标**：保留原图构图、主色与主要轮廓，不是透明底物件剪影；高细节原图（如无尽之刃符文）在 32×32 下会简化成色块，这是预期效果。
- 中文名仍为常用译名暂定，需在国服客户端核对（尤其 Arena 新装备 `黑洞护手`、`阿塔玛的清算`、`厌恨锁链`）。
- 若 Data Dragon 更新版本，先核对 `manifest.json` 的 `iconId`/`en`，再 `fetch_icons.py --force` + `pixelize_icons.py`。
- 多兰 5 件与 2026 Data Dragon/16.24.1 对齐；没有额外第六件多兰。

## 版权 / 署名

- League of Legends item names and original icon artwork are property of **Riot Games**; this is a non-commercial fan project. Icons here are downscaled/pixelized derivatives for Terraria item icons.
- Wiki 页面仅作参考/署名链接；Data Dragon 资产版权归 Riot Games 所有。保留 mod Credits/README 署名；不要把 Riot 原始高清素材作为独立素材包发布。
- 归档的 ComfyUI 版本使用本机模型与 `pixel-art-lora`；对应许可归其作者；Terraria 原版配饰参考图（仅 `legacy_comfy32` 内本地归档）版权归 Re-Logic。

## 与「灾厄可选配置」的关系

- 图标/名称/ID 与灾厄 profile 无关；启用/停用灾厄不切换图标。
- 灾厄软联动只切换**数值 profile** 与**合成配方 profile**，共用这 47 张图标；设计见 `EQUIPMENT_SYSTEM_PLAN.md` §6.9；当前实现与验证见 `CALAMITY_PROFILE.md`。

---

# 装备数据 · 代码生成流水线

> 数据规范：[`data/SCHEMA.md`](data/SCHEMA.md)（字段、单位、上限、配方阶段、tooltip 约定）
> 平衡审计：[`balance_sheet.csv`](balance_sheet.csv)（生成器输出）；`manifest.json` 的 `lr`/`ep` 也由生成器回写。

```text
tools/equipment/
├─ data/
│  ├─ SCHEMA.md              # 数据 schema（唯一规范）
│  ├─ w0.json                # W0：多兰 5 + 法师之靴/铁板靴 + 荆棘/振奋/幻影（10）
│  ├─ w1.json                # W1：其余 T1 + 4 双靴 + T2 8 件（15）
│  ├─ w2.json                # W2：T3 9 件 + 心之钢（10）
│  ├─ w3.json                # W3：T4 棱彩 10 + 斗魂传说 2（12）
│  ├─ calamity_recipes.json  # 灾厄 profile 材料替换（42 件非 T0）
│  └─ calamity_local.json    # （可选）灾厄 profile 逐件数值覆写
├─ generate_equipment.py     # 校验 + 生成（见下）
├─ verify_equipment.py       # 静态验收脚本（独立 verifier）
├─ verify_calamity.py        # 灾厄材料名/软依赖静态验收
├─ make_material_icon.py     # 斗魂棱彩材料图标（32×32 RGBA 确定性像素画）
├─ CALAMITY_PROFILE.md       # 灾厄 profile 材料调研、来源、回退与测试矩阵
├─ VERIFICATION.md           # 独立验收记录（合规矩阵 / 缺陷 / 未运行时验证项）
└─ preview/, legacy_comfy*/  # 图标预览与归档（见上文）
```

## 用法

```powershell
# 只校验（不写文件）；--strict 把缺失波次/未覆盖装备也视为错误
python tools\equipment\generate_equipment.py --check --strict

# 校验并生成：
#   Content/Systems/Equipment/EquipmentCatalog.Generated.cs
#   Content/Items/Equipment/T0..T4/<Id>.cs（每件一个轻量 EquipmentItem 子类）
#   Localization/{zh-Hans,en-US}_Mods.LeagueOfLegendThings.hjson 的 Items / Configs / Equipment 段
#   tools/equipment/balance_sheet.csv、manifest.json 的 lr/ep
python tools\equipment\generate_equipment.py

# 构建 + 打包 .tmod
pwsh -NoProfile -File .\tools\build_tml.ps1
```

## 新增 / 修改装备

1. 在 `manifest.json` 增加条目（id/en/zh/stage/role）并放好 `Content/Items/Equipment/Icons/<Id>.png`（图标流水线见上文）。
2. 在对应波次的 `data/w*.json` 增加/修改条目（按 `SCHEMA.md`；本地属性用显示单位；非纯属性装 `passive = id`）。
3. 运行生成器；生成后的 Item 类、数据表、本地化不要手改。
4. 若 `passive != null`，在 `Content/Systems/Equipment/Effects/<W>/` 新增 `XxxEffect : EquipmentEffect`（`Id => "<Id>"`），反射自动注册；在 `EquipmentDef.Passive` 绑定。
5. 修改 tooltip 必须同步效果常量（验收脚本会抽样核对）；改完跑 `generate_equipment.py --check --strict` + `verify_equipment.py` + 构建。

## 运行时接入（代码侧）

- 核心：`Content/Systems/Equipment/` — `EquipmentDef/Profile/Catalog/Player/StatSystem/Effect/EffectRegistry/Damage/GlobalNPC/GlobalProjectile/Recipes/System/Keybinds`。
- 物品基类：`Content/Items/Equipment/EquipmentItem.cs`（饰品；`Item.accessory = true`；工具提示由数据+本地化动态拼装，不显示 LR 原值）；材料：`Content/Items/Equipment/Materials/ArenaPrism.cs`。
- AD/AP（2026-12-25 直接 AD/AP 改版）：装备直接提供 AD/AP 点数；`EquipmentStatSystem` 按武器伤害类型计算：物理武器 `AD = 0.4×W + 0.6×G_AD`、`AP = 0.6×G_AP`；魔法/召唤武器 `AP = 0.4×W + 0.6×G_AP`、`AD = 0.6×G_AD`；`P = min(W, y(x))`（`y=(AD+AP)×(0.9+0.1×((x-1)/6)^0.75)`，`x=有效装备件数`），由 `EquipmentPlayer.ModifyWeaponDamage` 应用到武器面板；**并恢复 AD/AP 增伤注入**：`EquipmentStatSystem.ApplyOffense` 在 `MayhemPlayer.PostUpdateEquips` 末尾把最终 AD/AP 换算为物理/魔法类别 Additive 增伤 `stat/(stat+200)`（`K=DamageBonusHalfPoint=200`），`ModifyWeaponDamage` 减去本 tick 注入量还原未注入 W 并把有效面板缩放到 `P×(1+对应类型增伤)`。HUD 悬停显示装备直接 AD/AP、W→P、有效面板与增伤百分比；海克斯（锻造器固定点 + 增幅器 AD/AP/适应之力/AP%/转换）经 `EquipmentPlayer.ComputeOffenseFromRaw` 的 `flat + pct×unitW` 计入 `HexAd/HexAp` 并加到最终 AD/AP，`RefreshOffenseAfterAugments` 在 `MayhemPlayer.PostUpdateMiscEffects` 收尾刷新；`/equipstats` 输出 `hexAD/hexAP`。
- 穿透：`armorPenPct`/`magicPenPct` 独立字段（数据/Profile/Aggregate/工具提示/`/equipstats` 全部拆分；cap 30/35% 各自独立）；`EquipmentPlayer.ApplyWeaponHitModifiers(..., magicalHit)` 按命中类型二选一：物理只加 `ArmorPenPct` + 破甲（`if (!magicalHit)` 才 `ApplyShredToHit`），魔法/召唤只加 `MagicPenPct`；`MayhemPlayer` 按 `item/proj.DamageType` 把 `magical` 传给 Silver/Gold ModifyHitNPC（Erosion 护甲穿透仅物理；ThreadtheNeedle 双 18%）；`AdApHelper.IsMagicalDamageClass` 为统一分类。旧 `PenPct`/`CapPenPct`/`StatPen` 已移除。
- 吸血：装备 `vampPct` 进 `LeechPoolCollector.TotalLeechPercent`，仅武器命中经 `EquipmentPlayer.OnHitNPCWithItem/Proj` → `LeechPoolPlayer.TryConsume`；装备 proc 不触发。
- 主动：`EquipmentKeybinds`（默认 F，可改键）→ `EquipmentPlayer.ProcessTriggers` → `TryUseFirstReadyActive`（按饰品栏顺序触发第一件冷却就绪的主动；CD 吃装备技能急速与 Calamity 冷却缩放）；HUD：`Content/UI/EquipmentActiveHudSystem.cs`。
- 开发者命令：`Content/Commands/EquipmentDevCommand.cs`（`/equipstats`、`/equipgive`，需开发者模式）。
- 兼容：`LeechPoolPlayer.TryConsume` 与 `MayhemPlayer.HealFromAugment` 已接入 `healShieldPct`；AD/AP HUD 悬停提示显示装备加成与灾厄标记。

## 版权 / 署名

- League of Legends item names and original icon artwork are property of **Riot Games**; pixelized/modified for this non-commercial fan project. 不随模组分发 Riot 原始高清素材。
- 材料图标 `ArenaPrism.png` 为本项目原创确定性像素画（`make_material_icon.py`）。
