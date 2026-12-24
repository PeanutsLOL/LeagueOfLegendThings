# 臻冰之弓 · 四阶升级线（Ashe True Ice Bow Tiers）

> 2026-12-22 实装：按 Terraria 游戏阶段选择艾希对应皮肤，把原本单一的 `TrueIceBowAshe`（PreHM）扩展为四阶可升级武器系列。  
> 四把武器共用同一套 **游侠专注 / Q 快速连射** 玩法，贴图统一为 **50×80**、握把宝石中心在 **(25,40)**；通过 `HoldoutOffset() => (-10, 0)` 让握把仍落在原版旧弓的持握位置（详见第 7 节实机反馈修复）。Q 反滥用规则（重击 >50 或连续两轮齐射未命中 → 打断并进入 5 秒 Q 冷却）见第 8 节。

## 1. 阶段、皮肤与武器

| 阶段 | 目录 / 物品 | 主题皮肤 | 定位 |
|---|---|---|---|
| 困难模式前（原版） | `PreHM/TrueIceBowAshe` · **臻冰之弓** | 经典艾希（Classic Ashe） | 原版 36 伤害基础弓，本次保留并作为升级链起点 |
| 困难模式早期 | `HM/TrueIceBowQueenAshe` · **女皇·臻冰之弓** | 女皇 艾希（Queen Ashe） | 蓝宝石 / 冰白 + 黄金纹饰，霜冻穿透箭与冰系控制 |
| 月亮领主前（月柱终盘） | `PreMoonlord/TrueIceBowHighNoonAshe` · **西部天使·臻冰之弓** | 西部天使 艾希（High Noon Ashe） | 琥珀 / 日耀金晶体，太阳光矢、点燃与日耀灼烧 |
| 月亮领主后（终盘） | `PostMoonlord/TrueIceBowCosmicQueenAshe` · **掠星女皇·臻冰之弓** | 掠星女皇 艾希（Cosmic Queen Ashe） | 紫红 / 星辉晶体 + 金饰，七连星矢、破甲与星蚀 |

设计理由：颜色与材质按阶段递进（冰蓝 → 皇家蓝金 → 日耀琥珀 → 星界紫金），外观保持同一把弓的轮廓、顶部晶簇、下段晶刃与翼甲握把，只更换皮肤主题材质与饰件；机制从基础冰箭 → 冰系控制 → 日耀灼烧 → 星蚀破甲 + 七连射，逐阶增加功能而不只是堆数值。

## 2. 属性总表

> 帧数按 60 FPS 折算；DPS 为不计暴击、防御、减益与穿透的单目标名义值，用于对比档位，不代表实际战斗精确值。  
> Q 循环帧数 = `RapidUseTime*(RapidFireShots-1) + (NormalUseTime-5)`；Q 每箭倍率相对当前武器面板伤害。

| 属性 | 经典·臻冰之弓 | 女皇·臻冰之弓 | 西部天使·臻冰之弓 | 掠星女皇·臻冰之弓 |
|---|---|---|---|---|
| 物品类 | `TrueIceBowAshe` | `TrueIceBowQueenAshe` | `TrueIceBowHighNoonAshe` | `TrueIceBowCosmicQueenAshe` |
| 面板伤害 | 36 | **64** | **120** | **210** |
| 使用时间 / 动画 | 32 / 32 帧 | 28 / 28 帧 | 26 / 26 帧 | 24 / 24 帧 |
| 弹速 `shootSpeed` | 24 | 25 | 27 | 29 |
| 暴击率 `crit` | 原值（未改动） | 8% | 10% | 15% |
| 击退 `knockBack` | 原值（未改动） | 4.5 | 6.0 | 7.0 |
| 稀有度 / 售价 | Blue / 7 银 | Pink / 3 金 | Yellow / 10 金 | Purple / 25 金 |
| 普通射击名义 DPS | 67.5 | 137.1 | 276.9 | 525.0 |
| Q 冷却/持续 | 4 层触发，持续 5 秒；惩罚性 Q 冷却 5 秒 | 同左 | 同左 | 同左 |
| Q 连发数 × 每箭倍率 | 5 × 33% | **5 × 40%** | **5 × 46%** | **7 × 38%** |
| Q 扇面间距 | 18px | 18px | 20px | 16px |
| Q 循环帧 / 爆发 / 名义 DPS | 35f / 59.4 / 101.8 | 31f / 128.0 / 247.7 | 29f / 276.0 / 571.0 | 31f / 558.6 / 1081.2 |
| Q 相对普攻 DPS 倍率 | 1.51× | 1.81× | 2.06× | 2.06× |
| 弹体（统一 **32×5**，原版轮廓主题换色） | `TrueIceBowAsheProjectile`（原版青蓝） | `TrueIceBowQueenAsheProjectile`（冰蓝 / 皇家蓝 + 金尖） | `TrueIceBowHighNoonAsheProjectile`（琥珀橙 / 金 + 白金尖） | `TrueIceBowCosmicQueenAsheProjectile`（紫 / 品红 + 青绿尖） |
| 穿透（`penetrate`，最多命中敌人数） | 1 | **2** | **3** | **5** |
| 护甲穿透 `ArmorPenetration` | 0 | 0 | **6** | **15** |
| 拖尾缓存长度 | 6 | 8 | 10 | 12 |
| 命中减益 | 无（原版逻辑） | 霜火 `Frostburn` 4 秒 + 减速 `Slow` 3 秒 | 地狱火 `OnFire3` 5 秒 + 日耀灼烧 `Daybreak` 5 秒 | 星蚀 `BetsysCurse` 5 秒 + 日耀灼烧 `Daybreak` 5 秒 + 霜冻 `Frostburn2` 4 秒 |

### 通用机制（四阶共享）

- **游侠专注**：手持任意一阶臻冰之弓时，冰箭命中敌人叠加 1 层（最多 4 层）；约 2 秒未命中则清空；受击立即清空。单次实际受伤 **> 50** 时额外触发 5 秒 Q 冷却（第 8 节）。
- **Q 技能（右键）**：专注叠满 4 层后右键激活，进入 5 秒快速连射；期间使用时间为 2 帧、单次动作连发 N 箭（一轮齐射），命中刷新持续时间，到期、受击或惩罚结束。叠满前右键/冷却期间右键无效。右键只负责开关，不发射。
- **Q 反滥用**：单次实际受伤 **> 50**，或**连续两轮 Q 齐射零命中**，立即打断连射、清空专注，并让 Q 进入 **5 秒冷却**（期间右键无法开启连射，但可继续普攻重新叠层）。详见第 8 节。
- **减速/灼烧/破甲**：均为原版 `BuffID`；重复命中刷新持续时间。`penetrate` 表示最多可命中的敌人数。
- **持握**：四张贴图统一 50×80、握把中心 (25,40)；`TrueIceBowAshe.HoldoutOffset()` 返回 **`(-10, 0)`**，所有升级版继承。绘制位置公式为 `基准点 + offsetX + 贴图 x`，所以握把渲染在基准点前方 `-10+25=15px`，与原版 15×64 旧弓（默认 `offsetX=10`、握把 x≈5 → 约 +15px）一致；旋转枢轴到握把的力臂也一致。纵向仍为贴图中心 y=40。
- **基础伤害类型**：`DamageClass.Ranged`；不消耗弹药；`autoReuse=true`。

## 3. 合成配方与阶段可达性

| 成品 | 配方（按消耗顺序） | 制作站 | 最早可达阶段 |
|---|---|---|---|
| 臻冰之弓（原有） | 恶魔弓 ×1 + 冰块 ×50 + 寒颤棘 ×3 + 蓝玉 ×8；或 肌腱弓 ×1 + 冰块 ×50 + 寒颤棘 ×3 + 蓝玉 ×8 | 铁砧/铅砧 | 困难模式前（世界邪恶 Boss 后） |
| **女皇·臻冰之弓** | 臻冰之弓 ×1 + 神圣锭 ×12 + 冰霜核心 ×2 + 光明之魂 ×10 + 冰块 ×40 + 蓝玉 ×12 | 秘银砧 / 山铜砧 | 困难模式早期：任意机械 Boss（神圣锭）+ 冰雪巨人（冰霜核心）后 |
| **西部天使·臻冰之弓** | 女皇·臻冰之弓 ×1 + 日耀碎片 ×14 + 水晶碎块 ×15 + 冰块 ×50 + 蓝玉 ×12 | 远古操纵机 | 月亮领主前终盘：击败石巨人→狂信徒→四柱中的日耀柱后（不需要月亮领主掉落） |
| **掠星女皇·臻冰之弓** | 西部天使·臻冰之弓 ×1 + 夜明锭 ×12 + 日耀碎片 ×8 + 星旋碎片 ×8 + 星云碎片 ×8 + 星尘碎片 ×8 + 水晶碎块 ×20 | 远古操纵机 | 月亮领主后：用夜明矿烧制的夜明锭 + 四柱碎片强化 |

说明：
- 所有配方都是**线性升级**（消耗上一阶成品），避免跳阶或同时持有多把；材料均为原版物品（ID 已编译校验）：`HallowedBar`、`FrostCore`、`SoulofLight`、`IceBlock`、`Sapphire`、`FragmentSolar`、`CrystalShard`、`LunarBar`（夜明锭）、`FragmentVortex`、`FragmentNebula`、`FragmentStardust`、`MythrilAnvil`、`LunarCraftingStation`。
- 女皇弓需要机械 Boss 的神圣锭，因此属于**困难模式早期偏后**（第一只机械 Boss 之后），不是刚过肉山即可制作；若希望更早，可将神圣锭换成只依赖冰雪巨人的材料。
- 西部天使弓使用日耀柱碎片，属于**月亮领主前终盘**；掠星女皇弓使用月亮领主后的夜明锭与四柱碎片，是真正月后终盘。
- 配方提示文本会自动出现在游戏内制作界面；中文/英文名称、描述、提示均写入 `Localization/zh-Hans_...hjson` 与 `en-US_...hjson`。

## 4. 代码结构与实现

```
Content/Items/Weapons/
├── AsheTrueIceBowFamily.cs                      # 四阶物品类型判定，供游侠专注/Q 系统识别手持
├── PreHM/TrueIceBowAshe/
│   ├── TrueIceBowAshe.cs                        # 基类：改为 protected virtual 数值/弹道属性；Q 系统兼容 5/7 发
│   ├── TrueIceBowAsheProjectile.cs              # 经典冰箭基类（AI/拖尾/锁 Y），升级弹体继承
│   └── RangersFocusPlayer.cs                    # 改用 AsheTrueIceBowFamily.IsHoldingTrueIceBow 判定四阶
├── HM/TrueIceBowQueenAshe/
│   ├── TrueIceBowQueenAshe.cs                   # 女皇弓：属性覆盖 + 配方
│   └── TrueIceBowQueenAsheProjectile.cs         # 穿透 2 + Frostburn + Slow
├── PreMoonlord/TrueIceBowHighNoonAshe/
│   ├── TrueIceBowHighNoonAshe.cs                # 继承女皇弓（代码复用）再覆盖；配方
│   └── TrueIceBowHighNoonAsheProjectile.cs      # 穿透 3 + AP 6 + OnFire3 + Daybreak
└── PostMoonlord/TrueIceBowCosmicQueenAshe/
    ├── TrueIceBowCosmicQueenAshe.cs             # 七连射属性 + 配方
    └── TrueIceBowCosmicQueenAsheProjectile.cs   # 穿透 5 + AP 15 + BetsysCurse + Daybreak + Frostburn2
```

### 关键改动

1. **基类参数化**：`TrueIceBowAshe` 的 `NormalUseTime / RapidFireShotOrder / RapidFireShots / RapidUseTime / RapidBurstGap / RapidUseAnimation / RapidFireDamageMultiplier / RapidFireSpeedMultiplier / ShootSpeed / RapidFireVerticalSpacing / RemoteAimDistance` 改为 `protected virtual`，新增 `TierDamage`、`TierProjectileType`；基类默认值与原版完全一致，原有经典弓行为不变（含 5 发 Q、0.33× 倍率）。
2. **Q 扇面中心泛化**：`ApplyRapidFireShotPattern` 由固定 `(verticalSlot - 2)` 改为 `(verticalSlot - (RapidFireShots - 1) / 2f)`；5 发时仍是 -2..+2，7 发时中心槽为 3，动态适配。
3. **四阶识别**：新增 `AsheTrueIceBowFamily.IsHoldingTrueIceBow(player)`；原 `RangersFocusPlayer.AddStack/ActivateRapidFire` 只认经典弓，现识别全部四阶，Q/专注系统对升级版生效。Four-tier exact type check（不按继承 `is` 判断），避免误认。
4. **弹体继承**：三把升级弹体继承 `TrueIceBowAsheProjectile`，复用锁 Y、旋转、拖尾绘制与音效；各自覆盖 `Texture`、拖尾长度、`penetrate`、光照、护甲穿透与 `OnHitNPC` 减益。**宽度/高度与碰撞盒直接继承基类 32×5**（不再覆盖为 36×9 / 40×9；初版自制粗箭矢已按反馈撤回）。`Shoot` 仍由基类在命中时写入 `IsFromTrueIceBow` 全局标记，因此专注叠层、锁 Y 自动工作。
5. **持握代码**：`HoldoutOffset() => (-10f, 0f)`（第 7 节由 `+25` 修正而来）；四张贴图同一画布/握把中心，全部继承该设置。未改射速/伤害/弹幕/音效系统之外的旧逻辑；经典弓数值/配方未改。
6. **无新增依赖/资产管线**：新皮肤贴图由 `D:\AI\pixelgen` 的 FLUX.2 Klein 编辑管线基于经典 v3 冰弓重着色生成，50×80 像素化；新弹体直接沿用原版 `TrueIceBowProjectile.png` 的 **32×5 像素布局与透明轮廓**，仅把五档青色像素替换为主题色（女皇：冰蓝/皇家蓝+金尖；西部天使：琥珀橙/金+白金尖；掠星女皇：紫/品红+青绿尖）。细节记录见 `D:\AI\pixelgen\README.md` 第 10 节。

### 新增/修改文件清单

- 修改：`PreHM/TrueIceBowAshe/TrueIceBowAshe.cs`、`PreHM/TrueIceBowAshe/RangersFocusPlayer.cs`、`Localization/zh-Hans_...hjson`、`Localization/en-US_...hjson`、`README.md`。
- 新增：`AsheTrueIceBowFamily.cs`；`HM/TrueIceBowQueenAshe/`（2 cs + 2 png）；`PreMoonlord/TrueIceBowHighNoonAshe/`（2 cs + 2 png）；`PostMoonlord/TrueIceBowCosmicQueenAshe/`（2 cs + 2 png）；本文件。
- 修改装备贴图：`PreHM/TrueIceBowAshe/TrueIceBowAshe.png` 保持上一轮 50×80 版本（未再改）。

## 5. 验证记录（2026-12-22）

- `dotnet build LeagueOfLegendThings.csproj -c Debug`：**0 错误**，3 个原有 warning（`LethalTempo.cs:181`、`SummonAery.cs:33/278`）；**修复前**成功打包 `.tmod` 2,304,611 bytes（191 entries）。第 7 节晚间修复时用户正在游戏内，`.tmod` 被占用未重新打包；详见 7.3 当前状态。
- `TmodFile` 逐项验证：
  - 4 把武器 rawimg 均为 `[1,50,80]`、16012 bytes；透明/可见像素与源 PNG 逐字节一致（opaque：base 817、Queen 824、HighNoon 812、Cosmic 813）。
  - 3 张新弹体 rawimg 均为 `[1,32,5]`、652 bytes，像素与源 PNG 逐字节一致（opaque 各 97；5 色/枚；形状/透明像素与基类 `TrueIceBowProjectile` 逐点一致，仅颜色不同）。
  - `LeagueOfLegendThings.dll` 含全部 13 个新增/相关类型（基类、3 升级物品、3 升级弹体、辅助类等）；IL 检查确认每阶 `SetDefaults`/`OnHitNPC`/`Texture`/配方调用与设计一致。
  - 中英文 hjson 解析成功，全部 6 个新增名称键（3 武器 + 3 弹体）存在。
- 验证脚本/产物：`D:\AI\pixelgen\outputs\packed_ashe_upgrades\`、`D:\AI\pixelgen\scripts\verify_ashe_upgrades.ps1`（见下）、`D:\AI\pixelgen\outputs\dotnet_build_ashe_upgrades.log`。
- 弹体改版记录：初版三张 40×9 自制粗箭矢因“投射物太粗”被撤回；最终版本为 32×5 原版轮廓换主题色（`D:\AI\pixelgen\processed\bow_skins\*Arrow_32x5.png`，旧 `*Arrow_40x9.png` 仅留作历史存档，不再被模组引用）。
- **未做**：未启动 Terraria 实机逐项试射/合成测试；数值为静态设计与名义 DPS 计算。首次进游戏应重点确认：① 四阶 Q 技能切换/按键；② 穿透箭的减益叠加；③ 远古操纵机/秘银砧配方显示；④ 新贴图握把位置。

## 6. 可选后续

- 为 High Noon / Cosmic 增加专属命中特效（日耀爆炸、星雨分裂弹）或独立音效；当前升级主要靠面板、连发数、穿透与减益区分。
- 若希望 HM 阶段更平滑，可在 Queen 与 High Noon 之间加入中段（如 Coven Ashe 魔女紫绿）或在 HM 后期加入 Amethyst Ashe 紫晶。
- 若希望更早拿到女皇弓，可把 `HallowedBar` 换成 `FrostCore` + `SoulofNight/Light` 等困难模式早期材料。

## 7. 实机反馈修复（2026-12-22 晚间）

用户实机截图反馈两点：① 持握“有点歪”；② 除经典臻冰之弓外，升级弓开启右键 Q 连射时伤害反而比不开更低，怀疑“骗伤”。两处均已定位并修复。

### 7.1 持握偏移：`+25` → `-10`

- 原实现误把 `HoldoutOffset` 当成“旋转枢轴坐标”。按 tModLoader IL 复核，朝右时绘制位置/旋转实际为：
  - `origin = (-offsetX, 贴图高/2)`，`Position = ItemLocation (基准点)`；
  - 贴图像素 x 在屏幕上的位置 = `基准点 x + offsetX + 贴图 x`；
  - 旋转枢轴固定在基准点，握把离基准点越远，瞄准旋转时力臂越长、看起来越前伸/歪斜。
- 原版 15×64 弓：默认 `offsetX=10`，握把约在贴图像素 `x≈5` → 屏幕约 `+15px`。
- 改版初版 `+25`：新贴图握把 x=25 → 屏幕约 `+50px`；**整把弓比旧弓前移约 35px，旋转力臂也长 35px**，所以实机看起来前伸且“有点歪”。
- 修正为 **`HoldoutOffset() => new Vector2(-10f, 0f)`**：`-10 + 25 = +15px`，握把屏幕位置与旋转力臂均回到原版旧弓水平；四阶共用（基础弓定义、升级版继承）。纵向仍为 `H/2=40`。

### 7.2 右键连射伤害反低：穿透箭共享无敌帧

- 三把升级弹体的 `penetrate` 分别为 2/3/5（经典弓为 1）。在 tModLoader 中，`penetrate > 1` 的穿透弹默认没有开启独立本地免疫，同类型多支箭同时命中同一 NPC 时会受到共享无敌帧限制：右键扇面 5/7 支箭几乎同帧到达，只有 1 支结算伤害，其余被吞；单支伤害又被 Q 倍率压到 33–46%，于是 Q 一轮伤害反而低于普通一箭。单发穿透箭重复贴脸命中同一目标也可能产生异常多段结算。
- 按 `tModLoader.xml` 对 `usesLocalNPCImmunity` / `localNPCHitCooldown` 的说明，在三把升级弹体的 `SetDefaults()` 中统一加入：
  ```csharp
  Projectile.usesLocalNPCImmunity = true;
  Projectile.localNPCHitCooldown = -1; // -1 = 每支弹体对同一 NPC 只结算一次
  ```
- 效果：
  - 每支扇面箭矢各自管理 NPC 免疫计时，**5/7 支箭都能各自结算一次伤害**（右键 Q 恢复设计倍率：女王 5×40%、西部天使 5×46%、掠星女皇 7×38%）；
  - 单支穿透箭对同一 NPC 只结算一次（`-1`），不会靠停留/大判定重复伤害；同时保留对后续不同 NPC 的穿透（2/3/5 个目标）；
  - 经典弓 `penetrate=1`、原本无此问题，未加本地免疫、未改行为。
- 其它属性（面板、穿透数、破甲、减益、暴击、连发数/间距）均未改变；名义 DPS 表从本轮起与实际扇面结算一致。

### 7.3 验证与限制

- 修复后的 `LeagueOfLegendThings.dll`（`bin\Debug\net8.0`，2026-12-22 18:13:07）已**编译成功**（0 个编译错误；仅打包阶段因 tmod 被占用报 TML003），并用 Mono.Cecil 检查 IL 确认：
  - `TrueIceBowAshe.HoldoutOffset()` 返回 `(-10f, 0f)`；
  - 三把升级弹体 `SetDefaults()` 均写入 `usesLocalNPCImmunity = true`、`localNPCHitCooldown = -1`（Queen/HighNoon/Cosmic 分别保留 penetrate 2/3/5、光源、时间、AP 等原值）。
- **当前状态：源码与已编译 DLL 已修复；`.tmod` 尚未重新打包。** 用户选择“先不打包，只交付源码”，因此没有关闭正在运行的游戏 / 强制结束进程；截至 2026-12-22 18:58，`Mods\LeagueOfLegendThings.tmod` 仍是旧包（2,281,362 bytes，18:25:02），其中的 `HoldoutOffset` 仍为 `+25`、升级弹体仍无本地免疫，也不含第 8 节的 Q 惩罚。**直接继续用当前 `.tmod` 不会生效。**
- 生效步骤（关闭游戏后即可执行）：退出 tModLoader（释放 tmod 文件锁）→ 在模组源码目录运行 `dotnet build .\LeagueOfLegendThings.csproj -c Debug` → 运行 `D:\AI\pixelgen\scripts\verify_ashe_upgrades.ps1` 复验 → 重新进入游戏测试。重新打包后应把本节/第 5 节的 tmod 大小更新为新值。
- 未做修复后的游戏内定量射速/DPS 复测；免疫行为依据 tModLoader 官方字段文档与用户实机反馈的扇面吞伤现象；持握修正依据旧包 IL 公式与实机截图对照，需重新打包后由用户复测确认手感。

## 8. Q 反滥用：重击与连续未命中惩罚（2026-12-22 深夜追加）

> 用户反馈：“这把武器太过强力；单次受伤超过 50 血、以及连续两轮射击未命中，都应直接打断右键并进入 5 秒 CD。”已按此实现，并按下列口径收紧了边界判定，避免误伤远距离命中/误判未命中。

### 8.1 规则总览

| 触发条件 | 判定口径 | 结果 |
|---|---|---|
| **重击**：单次实际受伤 **> 50** | `Player.HurtInfo.Damage`（经过防御/减伤后的实际掉血；**恰好 50 不触发**） | 立即清空专注、退出 Q 连射、移除连射轮次，并设置 **300 ticks（5 秒）Q 冷却**；即使当时没有开启 Q，也会进入冷却 |
| **轻伤**：单次实际受伤 ≤ 50 | 保留原有规则 | 仍然立即清空专注并打断当前 Q 连射，但**不追加** Q 冷却 |
| **连续两轮 Q 齐射未命中** | “一轮” = 一次完整 Q 齐射（经典/女皇/西部天使 5 箭；掠星女皇 7 箭）。该轮**任意一箭命中任意敌人**即算命中轮；整轮所有箭都未命中才算未命中轮 | 第 1 个未命中轮令连败 = 1；紧接着第 2 个未命中轮结算时，立即打断连射、清空专注，并设置 **5 秒 Q 冷却** |
| 命中轮 | 任意一箭命中敌人 | 刷新 Q 持续时间（原规则），并将“连续未命中轮数”清零；之后重新从 0 计 |
| 自然到期 | 连续 5 秒没有任何 Q 箭命中，Q 到时自动结束 | 只按原规则清空专注/退出；**不再追加** 5 秒冷却（玩家已经 5 秒没命中） |

### 8.2 轮次追踪与判定窗口（避免“骗伤”式误判）

- 每支 Q 箭在 `Shoot` 生成时由 `RangersFocusPlayer.RegisterRapidShot(player, RapidFireShots)` 分配当前轮次 ID，并写入 `TrueIceBowAsheGlobalProjectile.RapidRoundId`；普通左键箭头该 ID 为 0，不参与追踪。
- 每轮记录：`TotalShots`、`ShotsFired`、`PendingArrows`（该轮尚在飞行的箭数）、`FiringDone`、`Hit`、`FallbackTicksLeft`。
- **命中**：箭矢 `OnHitNPC`（基类 `TrueIceBowAsheProjectile.OnHitNPC` 以及 `RangersFocusPlayer.OnHitNPCWithProj` 两处都会通知）把该轮 `Hit = true`；不会把 A 轮的命中算到 B 轮头上。
- **未命中结算**：
  - 箭矢结束时在基类 `TrueIceBowAsheProjectile.OnKill` 里通知 `PendingArrows--`（穿透箭在穿透耗尽/撞地形时结束；普通箭撞地/撞墙也会立刻结束）；
  - 某轮射完（`ShotsFired >= TotalShots`）且全部箭已结束、`PendingArrows == 0`、仍没有任何命中 → **立刻**记为未命中轮（近中距离打空通常在 0.2–0.5 秒内结算，不会拖到后续多轮齐射打完）；
  - 若箭矢仍在空中（例如对空射击直到超时），单轮设 **90 ticks（1.5 秒）兜底上限**；超过后仍未命中则按未命中轮结算。90 ticks 内任意一箭命中仍算命中轮（按基础箭速 24–29px/t，约可覆盖 135–160 格飞行距离，远大于屏幕内常规交战距离）。
- 各轮严格按开火顺序结算：先结算队首；命中轮清除“连续未命中”计数，未命中轮累加；累计到 **2** 立即触发惩罚（`TriggerRapidPenalty` → 设置冷却 300 → `ResetStacks()`），后续尚未结算的轮次一并清空。
- 惩罚只结束模式/清层，**不销毁已在飞行的箭**：这些箭仍能正常命中造成伤害（若在惩罚后命中，因 `RapidFireMode` 已为 false，只会按普攻命中给 1 层专注，不会刷新 Q 或撤销冷却）。

### 8.3 5 秒 Q 冷却的行为

- 冷却字段：`RapidCooldownTimer`（tick 递减，`PostUpdateMiscEffects` 每 tick 递减 1，独立于是否连射/是否叠层）；`300 ticks = 5 秒`。
- 冷却期间：
  - 右键无法开启 Q（`CanUseItem` 的右键分支与 `ActivateRapidFire` 双重检查 `IsRapidCooldownActive`）；右键不会进入连射，也不会误改 `useTime/useAnimation`；
  - 普攻照常可用；普攻命中仍可叠加游侠专注（最多 4 层、约 2 秒未命中清空），所以冷却结束前可以重新叠满层数；
  - **冷却期间即使已叠到 4 层，也不会进入 `IsReady` 就绪状态、不播放就绪音效**（避免“听起来 Q 好了但右键还锁着”的误导）；此时持续命中只维持层数与 2 秒衰减计时，不触发就绪；
  - 冷却归零的同一帧：若仍保持 4 层（衰减计时 >0），才转为 `IsReady = true` 并播放一次就绪音效，此后右键可立即开启 Q；若冷却结束时层数已掉光/不足 4 层，则需重新叠满并正常就绪；
  - 冷却期间再次受到 >50 重击会重置冷却为 300 ticks；轻伤不延长冷却，但仍会清空已叠层数。
- 冷却期间不新增 HUD 数字/图标（项目目前没有自绘 Q HUD）；规则写入四阶武器 Description 与本文件。若后续需要可观 CD 条，应另做 UI，不在本轮范围。

### 8.4 本轮代码改动

| 文件 | 改动 |
|---|---|
| `Content/Items/Weapons/PreHM/TrueIceBowAshe/TrueIceBowAshe.cs` | `Shoot` 生成 Q 箭前调用 `RegisterRapidShot(player, RapidFireShots)` 并把返回的轮次 ID 写入 global tag；`CanUseItem` 右键分支追加 `&& !focusPlayer.IsRapidCooldownActive` |
| `Content/Items/Weapons/PreHM/TrueIceBowAshe/RangersFocusPlayer.cs` | 新增 `RapidCooldownTimer` / `IsRapidCooldownActive`、重击阈值 50、冷却 300、90 tick 兜底；新增 `RegisterRapidShot`、`NotifyRapidArrowHit`、`NotifyRapidArrowEnded`、`RapidRoundState`、`UpdateRapidRounds`、`TriggerRapidPenalty`；`OnHurt` 区分重击/轻伤；`ResetStacks` 清空轮次但不触碰冷却计时；`ActivateRapidFire` 受冷却拦截并重置轮次连败；就绪检查加 `!IsRapidCooldownActive`，冷却结束后才 `IsReady`/播放就绪音效 |
| `Content/Items/Weapons/PreHM/TrueIceBowAshe/TrueIceBowAsheGlobalProjectile.cs` | 新增 `public int RapidRoundId`（0 = 普通射击） |
| `Content/Items/Weapons/PreHM/TrueIceBowAshe/TrueIceBowAsheProjectile.cs` | 新增 `OnHitNPC`（标记对应 Q 轮命中）与 `OnKill` 中的 `NotifyRapidArrowEnded` 通知；原有死亡音效保留 |
| `Localization/zh-Hans_…hjson` / `en-US_…hjson` | 四阶武器 Description 更新：补全实际 Q 机制，并写明“单次实际受伤 >50 或连续两轮 Q 齐射未命中 → 打断连射并进入 5 秒冷却；重击即使未开 Q 也会触发冷却”；顺手修正经典弓原先不准确的“几率冰霜箭”旧描述 |

### 8.5 可调参数与验证状态

- 调参入口（均在 `RangersFocusPlayer.cs` 顶部常量）：`HeavyHitDamageThreshold = 50`（严格 `>`）、`RapidCooldownDuration = 5 * 60`、`RapidRoundHardDeadlineTicks = 90`、`ConsecutiveMissedRoundsToPenalty = 2`。若想把“恰好 50”也纳入重击，把比较符改成 `>=`；若冷却期间完全不允许叠层，在 `AddStack` 增加 `IsRapidCooldownActive` 拦截即可（当前设计：冷却只锁 Q，不锁普攻叠层）。
- **编译**：`bin\Debug\net8.0\LeagueOfLegendThings.dll` 于 **2026-12-22 18:57:58** 编译成功（242,176 bytes；仅 3 个既有 warning，无 CS 错误）。通过 Mono.Cecil 检查 IL 确认：`OnHurt` 读取 `HurtInfo.Damage` 与 50 比较并写入 300；`RegisterRapidShot` 写入 90 tick 兜底；`Shoot` 传入 `RapidFireShots` 并写 `RapidRoundId`；基类弹体 `OnHitNPC`/`OnKill` 调用通知；`ActivateRapidFire` 检查 `IsRapidCooldownActive`。
- **打包/重载状态**：18:57:58 编译后，运行中的游戏于 **19:02:38** 重载了 tMod（`.tmod` 2,282,961 bytes），用户实测进入冷却并复现“冷却期间提前播就绪音效”的问题（见 8.6）。19:05:29 重新编译后，游戏于 **19:07:07** 再次重载（`.tmod` 2,282,968 bytes）；解包校验确认该包 DLL 已包含 8.6 的 `IsRapidCooldownActive` 就绪门控。随后完成 **0.3.44 发布收尾**（`build.txt`、`description_workshop.txt`、`ROADMAP.md` 当前版本号）；游戏关闭后成功重新打包（`.tmod` 头部版本 **0.3.44**，已收录新版创意工坊描述）；四阶武器/弹体贴图与本地化校验 `ALL PACKED ASSET CHECKS: True`。仓库现已迁至 `D:\Git\LeagueOfLegendThings`；旧 `ModSources\LeagueOfLegendThings` 不再整库联接，改为**仅 8 个入口的最简目录**（`Content`/`Localization` 目录联接 + `build.txt`、`description.txt`、`description_workshop.txt`、`icon.png`、`LeagueOfLegendThings.cs`、`LeagueOfLegendThings.csproj` 文件符号链接，无 `.git`/文档/工具/构建缓存），通过该最简入口重新构建与打包验证通过（最终 `.tmod` 2,306,346 bytes，19:34:07）。
- **未系统实机复测**：主体规则经过源码逻辑与 IL 静态验证，并由用户实机反馈确认“重击/未命中→冷却→冷却中重新叠层”链路已能被触发；重击阈值边界（恰好 50）、轻伤 ≤50 断 Q 不锁 Q、远距离命中不被误判、5 秒精确时长等仍建议按下列项目实测：① 轻伤 ≤50 会断 Q 但不锁 Q；② 重击 >50 立即断 Q 且 5 秒内右键无效（未开 Q 时也生效）；③ 连续两轮全部箭矢落空/撞地 → 第 2 轮结算即断 Q 并进入冷却；④ 每轮只要有一箭命中就不断连、并清空连败；⑤ 远距离单轮命中不被误判为未命中。

### 8.6 实机反馈修正：冷却期间不再提前播放就绪音效

- **反馈**：进入 5 秒 Q 冷却后，普攻再次命中足够次数（叠到 4 层）会播放就绪音效，但实际右键仍无法开启 Q，因为冷却尚未结束——“听起来好了但点不出来”。
- **原因**：`PostUpdateMiscEffects` 的就绪分支只判断 `FocusStacks >= 4 && !IsReady`，没有检查 `IsRapidCooldownActive`；冷却期间允许叠层本意是让玩家提前准备，但 `IsReady` 与就绪音效被提前触发。
- **修正**：就绪条件改为 `!IsRapidCooldownActive && FocusStacks >= FocusReadyStacks && !IsReady`。冷却期间 4 层只保持层数/衰减计时，不进入 `IsReady`、不播就绪音；冷却归零当帧若仍满足 4 层且未衰减，才就绪并播放一次就绪音；之后右键立即有效。若冷却结束时层数已不足，则按正常叠满触发就绪。
- 说明：冷却结束前不会再有“就绪”音效或状态；层数仍可提前叠好，CD 结束即用。源码已更新并重新编译（见下方验证）；当前运行中的 `.tmod` 仍需重新构建/重载后才包含此项。
- **验证**：`bin\Debug\net8.0\LeagueOfLegendThings.dll` 于 **2026-12-22 19:05:29** 编译成功（242,176 bytes；0 个 CS 错误，仅 3 个既有 warning）。IL 已确认就绪分支在 `IL_00b9` 先调用 `get_IsRapidCooldownActive()`，为 true 时直接跳过 `IsReady=true` 与 `RMBATKReady` 播放（`IL_00ba` 起）；冷却归零后的下一次检查才会进入就绪/播音。该修正已被 **19:07:07** 重载的 `.tmod` 收录（解包 DLL 已核验）；0.3.44 版本号与创意工坊公告随后完成，并在 19:27:38 重建的 `.tmod` 中确认（头部 `0.3.44`，含 8.6 门控与新版 `description_workshop.txt`）。
