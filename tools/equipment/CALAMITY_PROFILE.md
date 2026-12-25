# Calamity Profile · 灾厄联动配方材料档案

> 配套数据：`tools/equipment/data/calamity_recipes.json`（42 件非 T0 装备；T0 多兰 5 件保持基础配方）。
> 配套工具：`tools/equipment/verify_calamity.py`（静态验证，见 §9.7）、`tools/equipment/calamity_materials_2.2.4.json`（2.2.4 材料类型快照）。
> 验证日期：**2026-12-25**（Asia/Shanghai）；C# 集成/静态验证与 lead 运行时 smoke 同日追加于 **§9**。
> 结论：**调研与静态验证完成，未阻塞**。选用的 17 个灾厄材料均在本地 2.1.1 源码与已安装的 2.2.4 程序集中核实存在；T1–T3 不含任何月球领主后材料；`verify_calamity.py` **PASS 13/13**（`calRecipeObj` 重构后 §5 已更新）、`verify_equipment.py`（2026-12-25 12:04 直接 AD/AP 改版后）`--skip-build --skip-gen --strict` **PASS=70/FAIL=0/WARN=7/INFO=11**（完整含构建 72/0；详见 `VERIFICATION.md` §0/§9）；lead 加载级 smoke（旧模型 11:11:25 与改版最终构建 12:36/无灾厄 10:56）：**加载/注册 PASS**——已装 2.2.4 时 42/42 灾厄配方注册成功且无异常、无灾厄时基础 47/灾厄 0、正常启动；**游戏内玩法（客户端 UI/合成/数值/双端 MP）仍未实测**（§9.2/§9.8）。审查缺口已由 lead 修复/决策（§9.5：BotRK 0.5s ICD、Heartsteel 热切 clamp、黑洞 Calamity 相对上限、配方异常隔离/计数/告警名、死参数；T0 缩放与额外 caps 保留并记入 `DECISIONS.md`）。剩余：客户端游戏内/联机双端实测、MP 配置策略（R1/R2，可选）。

---

## 1. 本地环境与取证来源

### 1.1 Calamity 源码（用于进度带与获取方式取证）

| 项 | 值 |
|---|---|
| 源码路径 | `D:\Git\CalamityModPublic-1.4.4`（不是最初的 `C:\Users\30285\CalamityModPublic-1.4.4`，后者不存在） |
| 版本 | `build.txt` → `version = 2.1.1`；`modReferences = CalamityModMusic` |
| 快照时间 | 关键文件 `LastWriteTime` = 2026-02-21（目录创建 2026-02-23）；目录内**没有 `.git`**，无法给出提交号 |
| 材料类 | `Items\Materials\*.cs` 共 65 个类，命名空间 `CalamityMod.Items.Materials` |
| 进度顺序 | `ModSupport\WeakReferenceSupport.cs` L140–181 `BossChecklistProgressionValues`（Cryogen 8.5 → BrimstoneElemental 10.5 → CalamitasClone 11.7 → Leviathan 12.8 → AstrumAureus 12.81 → PlaguebringerGoliath 14.5 → Ravager 16.5 → AstrumDeus 17.5 → ProfanedGuardians 18.5 → Providence 19.0 → Polterghast 20.0 → DevourerofGods 21.0 → Yharon 22.0 → ExoMechs 22.99 → Calamitas 23.0） |

### 1.2 本机是否安装 / 启用 Calamity

**是：已安装且启用，实际加载的是 Workshop 的 2.2.4。**

- `C:\Users\30285\Documents\My Games\Terraria\tModLoader\Mods\enabled.json`（2026-12-24 22:22）包含 `"CalamityMod"`、`"CalamityModMusic"`。
- `...\tModLoader\LastLaunchedMods.txt`（2026-12-24 22:23）含 `CalamityMod 2.2.4`。
- `D:\SteamLibrary\steamapps\common\tModLoader\tModLoader-Logs\client.log`（2026-12-24）：
  - `Selected CalamityMod 2.2.4 for tML 2026.6.3.4 from Workshop.`
  - `[20:42:48.348] ... 加载程序集: CalamityMod (Calamity Mod) v2.2.4`
- 实际 Workshop 包：`D:\SteamLibrary\steamapps\workshop\content\1281930\2824688072\2026.6\CalamityMod.tmod`（120,256,123 字节，2026-10-28）。
- 注意：`...\Terraria\tModLoader\Mods\` 根目录当前只有 `ImproveGame`、`ModPacks`、`enabled.json`、`LeagueOfLegendThings.tmod`，**没有**直接放 Calamity 的 `.tmod`；2.2.4 由 Workshop 目录加载。`ModPacks\new\Mods\CalamityMod.tmod`（2026-02-27，解析 `Info` 得 **2.1.2**）与 `ModPacks\SaveData\Mods\CalamityMod.tmod`（2026-06-13，解析 `Info` 得 **2.2.1**）只是历史 modpack 副本，不是当前加载版本；当前 Workshop `2026.6` 包的 `Info` 为 **2.2.4**。
- `ModReader\CalamityMod\CalamityMod.dll` 是 2026-02-12 的旧缓存，未作为本次版本证据。

### 1.3 2.1.1 源码 vs 2.2.4 程序集：内部名交叉核对

为确认“源码 2.1.1 里有的名字在已安装 2.2.4 里仍在”，本次从 2.2.4 的 `.tmod` 中解出 `CalamityMod.dll`，用 `System.Reflection.Metadata` 枚举 `CalamityMod.Items.Materials` 的 TypeDef：

- 2.2.4：**62** 个材料类型；
- 2.1.1 源码：**65** 个材料 `.cs`；
- 2.1.1 有、2.2.4 已移除：**`MeldConstruct`**、**`BloodstoneCore`**、**`GalacticaSingularity`**；
- 2.2.4 中上述 3 个名字均不存在（本地化与类型枚举同时确认）；其余 62 个与 2.1.1 一一对应（`BeetleJuice` 只在 2.2.4 本地化中出现，不在 Materials 命名空间）。
- 本文件选用的 **17 个材料全部同时存在于 2.1.1 源码类与 2.2.4 程序集类型**（自动审计见 §6）。

> 版本口径：**获取/进度证据来自本地 2.1.1 源码**；**名字存活性已对 2.2.4 交叉验证**。2.2.4 的掉率/进度若与 2.1.1 有差异，本文件无法从源码直接证明；升级灾厄版本后请按 §7 重新核对。特别要避免照抄规划里已被删除的 “Meldiate / MeldConstruct”。

---

## 2. 设计规则

- T0 多兰 5 件不进入本表，继续用基础配方；其余 **42 件全覆盖**（T1 6、Boots 6、T2 8、T3 9、T4 13）。
- 只替换“阶段材料”，装备 ID、阶段、配方工作站、棱彩规则不变；工作站由生成器继承基础配方（T1/Boots/T2 = `MythrilAnvil`，T3/T4 = `AncientManipulator`）。
- 每件 **3–4 种材料**；主材料 8–14（T4 为 10–12），辅助材料 4–10。所有 `count` 均在生成器允许的 1–20 内。
- **T4 棱彩 10 件**：3 个灾厄材料 + **`ArenaPrism` ×1（必须是最后一项，且不带 `mod`/`group`）**，共 4 项；生成器会解析为本模组材料 `EquipmentMaterial.Mod(SELF_MOD, "ArenaPrism", 1)`。
- **Heartsteel 与 2 件 Arena 传说**：按基础配方**不消耗** `ArenaPrism`（生成器 `validate_materials` 会在非棱彩配 `ArenaPrism` 时报错）。
- 材料池刻意保持小：T1/Boots 共用 4 个，T2 4 个，T3 4 个（`SolarVeil` 跨 T2/T3 复用），T4 6 个。T4 因为覆盖 13 件且跨三个子类，材料数放宽到 6 个，按“DoG → Yharon → Exo Mechs → Supreme Calamitas”的后月顺序全部属于后月终盘。
- **T1–T3 零月球领主后材料**；T4 全部为后月材料。

| 阶段 | 材料池（内部名） | 池大小 | 进度类比 |
|---|---|---:|---|
| T1 + Boots | `CryonicBar` + `EssenceofEleum` / `EssenceofHavoc` / `EssenceofSunlight` | 4 | 对应基础 `HallowedBar` + 光/暗魂、寒霜核等困难模式早期材料 |
| T2 | `PerennialBar` + `ScoriaBar` + `SolarVeil` + `PlagueCellCanister` | 4 | 对应基础 `ChlorophyteBar` + `BeetleHusk` + 灵魂（Plantera → Golem） |
| T3 | `AstralBar` + `MeldBlob` + `LifeAlloy` + `SolarVeil` | 4 | 对应基础 `SpectreBar`/`ShroomiteBar` + 四柱碎片 + 灵魂（月亮领主前 / 四柱档） |
| T4 | `CosmiliteBar` + `AuricBar` + `ExoPrism` + `AscendantSpiritEssence` + `Bloodstone` + `ShadowspecBar` | 6 | 对应基础 `LunarBar` + 四柱碎片 + `ArenaPrism`，全部后月 |

---

## 3. 分阶段材料证据

> 路径均相对 `D:\Git\CalamityModPublic-1.4.4\`（2.1.1 源码）。行号为 2026-12-25 读取时行号。

### T1 / Boots（困难模式早期）

| 内部名（显示名） | 获取 / 来源证据 | 进度判断 | 用于 |
|---|---|---|---|
| `CryonicBar` (Cryonic Bar) | `Items\Materials\CryonicBar.cs` L13 类，L50–52：`CreateRecipe().AddIngredient<CryonicOre>(4).AddTile(TileID.AdamantiteForge)`。`NPCs\Cryogen\Cryogen.cs` L1410–1429：首次击败 Cryogen 时 `SpawnOre(CryonicOre, ...)`（雪/冰系图格），L1432 置 `downedCryogen`。`Tiles\Ores\CryonicOre.cs` `MinPick = 180`。 | Cryogen 是 Calamity 第一个困难模式 Boss（BossChecklist order 8.5，`WeakReferenceSupport.cs` L149）；Cryonic Ore 在 Cryogen 死后生成，冰晶锭需要 `AdamantiteForge`（与基础 T1 的神圣锭/机械 Boss 档对齐）。 | 全部 12 件 T1+Boots 的主材料（8–12） |
| `EssenceofEleum` (Essence of Eleum) | `Items\Materials\EssenceofEleum.cs` L10 类。`NPCs\CalamityGlobalNPCLoot.cs` L301–311：Icy Merman / Ice Elemental / Wolf（及 Ice Tortoise）100% 掉落；L379–384：Ice Golem 8–10（专家 10–12）；`Cryogen.cs` L1375：Cryogen 8–10。 | 困难模式冰系敌人即可刷；无任何 Boss 后置。 | T1 5 件 + Boots 4 件 |
| `EssenceofSunlight` (Essence of Sunlight) | `Items\Materials\EssenceofSunlight.cs` L11 类。`CalamityGlobalNPCLoot.cs` L107–110：Harpy 50%（`hardmode`，非雕像）；L115–116：Angry Nimbus 50%；L123–124：Wyvern 8–10；L1607：Golem 8–10（仅普通模式）。 | 困难模式天空敌人即可刷；Golem 只是额外来源。 | T1 4 件 + Boots 4 件 |
| `EssenceofHavoc` (Essence of Havoc) | `Items\Materials\EssenceofHavoc.cs` L11 类。`CalamityGlobalNPCLoot.cs` L659–666：Red Devil 50%；`NPCs\Crags\CalamityEye.cs` L104–106：`hardmode.Add(EssenceofHavoc, 2)`（Brimstone Crag 敌人）；`NPCs\CalClone\CalamitasClone.cs` L1060：CalClone 8–10。 | 困难模式 Crag / 地狱敌人即可刷；不依赖月球领主后内容。 | T1 5 件 + Boots 3 件 |

> 备选但未用（同样安全）：`AshesofCalamity`（CalClone 25–30，`CalamitasClone.cs` L1061）、`StarblightSoot`（困难模式开始即生成的 Astral 敌人掉落；`WorldgenManagementSystem.cs` L369–404 明确 “An Astral Meteor always falls at the beginning of Hardmode” 与 AstralMeteor pass）。保留为改名时的替换候选。

### T2（困难模式中后期：Plantera → Golem 邻接）

| 内部名（显示名） | 获取 / 来源证据 | 进度判断 | 用于 |
|---|---|---|---|
| `PerennialBar` (Perennial Bar) | `Items\Materials\PerennialBar.cs` L9 类，L26–28：`AddIngredient<PerennialOre>(4).AddTile(TileID.AdamantiteForge)`。`CalamityGlobalNPCLoot.cs` L2037–2054：`case NPCID.Plantera` 首次击杀后 `SpawnOre(PerennialOre, ...)`（`if (!NPC.downedPlantBoss)`）；`Tiles\Ores\PerennialOre.cs` `MinPick = 200`。 | 击败 **Plantera** 后才生成 → 中后期主材料；与基础 T2 的 `ChlorophyteBar` 位置对应。 | 全部 8 件 T2 的主材料（12–14） |
| `ScoriaBar` (Scoria Bar) | `Items\Materials\ScoriaBar.cs` L14 类，L51–53：`AddIngredient<ScoriaOre>(4).AddTile(TileID.AdamantiteForge)`。`World\Abyss.cs` L918–929：Abyss 世界生成时在岛屿中放 `ScoriaOre`；`Tiles\Ores\ScoriaOre.cs` `MinPick = 210`（Picksaw = Golem 掉落；更高镐为 Golem 后）；`NPCs\Abyss\DevilFish.cs` L313–315 与 `ChaoticPuffer.cs` L244：`NPC.downedGolemBoss` 后才掉 `ScoriaOre`。 | 实际门槛 **Golem 后**（210 镐 / Golem 后 Abyss 掉落）；基础 T2 本身需要 `BeetleHusk`（Golem），档位一致。 | T2 8 件中的 7 件（8–12） |
| `SolarVeil` (Solar Veil) | `Items\Materials\SolarVeil.cs` L7 类。`CalamityGlobalNPCLoot.cs` L803–823：Reaper / Psycho 与 Vampire / VampireBat，`postCal.Add(SolarVeil, 2, 2, 4)`（击败 Calamitas Clone 后 50% 掉 2–4）。日食敌人；`ILEditing\VanillaStupidityFixingILChanges.cs` L637–638 放宽 `SolarTablet` 使用条件为 `Main.hardMode` 即可（但 Solar Tablet/日食仍属困难模式事件）。 | 只要求 Calamitas Clone（order 11.7）+ 日食；**不要求月球领主后**。日食在 vanilla 是困难模式事件（通常 Plantera 后更稳定获得），用于 T2/T3 均安全。 | T2 7 件 + T3 7 件（4–10） |
| `PlagueCellCanister` (Plague Cell Canister) | `Items\Materials\PlagueCellCanister.cs` L8 类。`NPCs\PlagueEnemies\Melter.cs` L56–58：`!NPC.downedGolemBoss` 时不刷；L93：Plague 敌人 100% 掉 1–2；`NPCs\PlaguebringerGoliath\PlaguebringerGoliath.cs` L1352：PBG 掉 15–20；`CalamityGlobalNPCLoot.cs` L2073–2087：Golem 首次击杀后广播 “Plague” 事件。 | **Golem 后**的 Plague 敌人 / PBG 掉落；不涉及月球领主后。 | T2 7 件（6–10） |

### T3（月亮领主前 / 四柱档）

| 内部名（显示名） | 获取 / 来源证据 | 进度判断 | 用于 |
|---|---|---|---|
| `AstralBar` (Astral Bar) | `Items\Materials\AstralBar.cs` L10 类，L31–34：`CreateRecipe().AddIngredient<StarblightSoot>(3).AddIngredient<AstralOre>(2).AddTile(TileID.LunarCraftingStation)`。`WorldgenManagementSystem.cs` L369–404：Astral 陨石在困难模式开始时落下，Astral 生物群系/矿石早期困难模式即可获取；`Tiles\Ores\AstralOre.cs` `MinPick = 110`。 | 合成站 `TileID.LunarCraftingStation` = **远古操纵机**，需击败 **Lunatic Cultist**。属于“月前 / 四柱邻接”的合成锭；与基础 T3 的 `AncientManipulator` 工作站一致。**不是**月球领主后材料。 | T3 全部 9 件的主材料（10–12） |
| `MeldBlob` (Meld Blob) | `Items\Materials\MeldBlob.cs` L7 类。`CalamityGlobalNPCLoot.cs` L1022–1070：Celestial Pillars 敌人（Solar/Vortex/Nebula/Stardust 各敌），`ItemDropRule.NormalvsExpert(..., 5, 4)` = 普通 20% / 专家 25% 掉 1。 | 四柱敌人掉落 → **Lunar Events（Lunatic Cultist 后、Moon Lord 前）**；纯月前。 | T3 全部 9 件（4–10） |
| `LifeAlloy` (Life Alloy) | `Items\Materials\LifeAlloy.cs` L8 类，L27–31：`CreateRecipe().AddIngredient<CryonicBar>().AddIngredient<PerennialBar>().AddIngredient<ScoriaBar>().AddTile(TileID.MythrilAnvil)`。 | 三种锭 1:1:1 合成；含 `ScoriaBar` → 最晚 **Golem 后**；不需要月球领主后材料。 | T3 5 件（8–10） |
| `SolarVeil` (Solar Veil) | 同 T2。 | 同 T2；月前可刷。 | T3 7 件（4–10） |

> 备选但未用（安全）：`StarblightSoot`（早期困难模式 Astral 敌人）、`PerennialBar`/`ScoriaBar`（T2 已用）、`EssenceofSunlight` 等。T3 未采用任何 `UelibloomBar`（见 §4，实为 Providence 后）。

### T4（月球领主后终盘）

| 内部名（显示名） | 获取 / 来源证据 | 进度判断 | 用于 |
|---|---|---|---|
| `CosmiliteBar` (Cosmilite Bar) | `Items\Materials\CosmiliteBar.cs` L10 类。`NPCs\DevourerofGods\DevourerofGodsHead.cs` L2619–2620：`normalOnly.Add(DropHelper.PerPlayer(CosmiliteBar, 1, 65, 80))`。 | **Devourer of Gods**（order 21，后月）。 | T4 11 件（8–12，其中 7 件主材料 10–12） |
| `AuricBar` (Auric Bar) | `Items\Materials\AuricBar.cs` L15 类，L93–96：`CreateRecipe(5).AddIngredient<AuricOre>(50).AddIngredient<YharonSoulFragment>().AddTile(TileID.AdamantiteForge)`。`NPCs\Yharon\Yharon.cs` L3024–3032：首次击败 Yharon 后 `SpawnOre(AuricOre, ...)`；L2983：Yharon 掉 `YharonSoulFragment` 35–40；`Tiles\Ores\AuricOre.cs` `MinPick = 250`。 | **Yharon**（order 22，后月）。 | T4 7 件（10–12；其中 4 件主材料 12，另 3 件辅助 10） |
| `ExoPrism` (Exo Prism) | `Items\Materials\ExoPrism.cs` L11 类。`NPCs\ExoMechs\Ares\AresBody.cs` L1585 `DefineExoMechLoot`（Exo Mechs 共用掉落方法），L1632：普通模式 `Add(ExoPrism, 1, 25, 30)`；`DraedonsForge.cs` L26–33 也需要 ExoPrism 12。 | **Exo Mechs**（order 22.99，后月终盘）。 | T4 5 件（6–10） |
| `AscendantSpiritEssence` (Ascendant Spirit Essence) | `Items\Materials\AscendantSpiritEssence.cs` L12 类，L55–60：`CreateRecipe().AddIngredient<Necroplasm>(2).AddIngredient<NightmareFuel>(5).AddIngredient<EndothermicEnergy>(5).AddIngredient<DarksunFragment>(2).AddTile(TileID.MythrilAnvil)`。`Necroplasm`：`Polterghast.cs` L999 30–40 / `OverloadedSoldier.cs` L406–407 `PostML` / `PhantomSpirit.cs` L81；`NightmareFuel`：`CalamityGlobalNPCLoot.cs` L861–895 `postDoG`；`EndothermicEnergy`：L904–947 `postDoG`；`DarksunFragment`：L785–858 `postDoG`（`DropHelper.PostDoG` = `DownedDevourerOfGods`，`Utilities\DropHelper.cs` L886）。 | 最低门槛 **Devourer of Gods 后**（合成需要 Polterghast 的 Necroplasm + 三个 post-DoG 材料）；后月。 | T4 8 件（6–8） |
| `Bloodstone` (Bloodstone) | `Items\Materials\Bloodstone.cs` L8 类。`NPCs\Crags\CalamityEye.cs` L104–107：`postProv.Add(Bloodstone, 4)`（25% 掉 1）；`DespairStone.cs`、`InfernalCongealment.cs`、`RenegadeWarlock.cs`、`Scryllar.cs`、`SoulSlurper.cs` 同为 `postProv`；`DropHelper.cs` L880 `PostProv` = `DownedProvidence`。 | **Providence 后**（order 19，后月）Brimstone Crag 敌人。 | T4 7 件（8–12） |
| `ShadowspecBar` (Shadowspec Bar) | `Items\Materials\ShadowspecBar.cs` L14 类，L52–56：`CreateRecipe().AddIngredient<AuricBar>().AddIngredient<ExoPrism>().AddIngredient<AshesofAnnihilation>().AddTile<DraedonsForge>()`。`AshesofAnnihilation`：`NPCs\SupremeCalamitas\SupremeCalamitas.cs` L3560（25–30，普通模式；`CalamitasClone.cs` L1077 仅 GFB 秘密种子）；`DraedonsForge.cs` L26–33 配方需 AuricBar 15 + ExoPrism 12 + AscendantSpiritEssence 15 + CosmicAnvil 等。 | 需 **Exo Mechs 后**的 Draedon's Forge + **Supreme Calamitas** 的 Ashes of Annihilation → **最终终盘**（order 23）。只在 2 件“终极”棱彩上作 6 个辅助材料，不滥用。 | T4 2 件（`CrownOfTheShatteredQueen`、`BlackHoleGauntlet`，各 6） |

---

## 4. 明确**不采用** / 高风险材料清单

| 材料 | 不采用的原因（源码证据） |
|---|---|
| `MeldConstruct`（旧 `MeldiateBar`） | **2.2.4 已移除**（2.1.1 有：`Items\Materials\MeldConstruct.cs`，`[LegacyName("MeldiateBar")]`，由 `MeldBlob`×6 + `StarblightSoot`×3 在 Lunar Crafting Station 合成 ×3）。规划里的 “Meldiate 档” 不能照抄；T3 改用仍存在的 `MeldBlob`。 |
| `BloodstoneCore` | **2.2.4 已移除**（2.1.1 存在，且合成依赖 `Bloodstone`，即 Providence 后）。 |
| `GalacticaSingularity` | **2.2.4 已移除**（2.1.1 存在，`MiracleMatter` 的 2.1.1 配方需要它；因此 `MiracleMatter` 在 2.2.4 的配方稳定性无法由 2.1.1 源码确认，本次不用）。 |
| `UelibloomBar` / `UelibloomOre` | **Providence 后**：`NPCs\Providence\Providence.cs` L1993–2004 首次击败 Providence 才 `SpawnOre(UelibloomOre, ...)`；`UelibloomOre.cs` 的 `MinPick = 225`。所以它是后月材料（Providence 19），不能当 T2 的“Uelibloom 档”；若用只能进 T4。 |
| `Bloodstone`（用于 T1–T3 时） | 并非早期材料：Crag 敌人仅在 `postProv` 后掉（`CalamityEye.cs` L105–107 等）。本表仅用于 **T4**。 |
| `ReaperTooth` | `NPCs\Abyss\ReaperShark.cs` L725–726：`postPolter`（Polterghast 后，order 20）才掉 6–8。仅后月；未用。 |
| `Necroplasm` | `Polterghast.cs` L999（后月）/ `OverloadedSoldier.cs` L406–407 `PostML` / `PhantomSpirit.cs` L81；后月；未直接使用（只经 `AscendantSpiritEssence` 间接用于 T4）。 |
| `RuinousSoul` | `NPCs\Polterghast\Polterghast.cs` L998（order 20，后月）；未用。 |
| `DarkPlasma` | `NPCs\CeaselessVoid\CeaselessVoid.cs` L762（order 19.6，后月）；未用。 |
| `TwistingNether` | `NPCs\Signus\Signus.cs` L924（order 19.62，后月）；未用。 |
| `DarksunFragment` | `CalamityGlobalNPCLoot.cs` L785–858 全部 `postDoG`（DoG 后）；未直接使用（经 `AscendantSpiritEssence`）。 |
| `NightmareFuel` / `EndothermicEnergy` | `CalamityGlobalNPCLoot.cs` L861–895 / L904–947 全部 `postDoG`；未直接使用。 |
| `AuricBar` / `CosmiliteBar` / `ExoPrism` / `ShadowspecBar` / `AscendantSpiritEssence` | 全部后月终盘（Yharon 22 / DoG 21 / Exo Mechs 22.99 / Supreme Calamitas 23 / post-DoG）；**仅 T4**。 |
| `EffulgentFeather` | `Dragonfolly.cs` L1247（后月，order 18.6）；未用（T4 可选替代）。 |
| `DivineGeode` / `UnholyEssence` | `Providence.cs` L2071–2072（后月）；未用（T4 可选替代）。 |
| `ExodiumCluster` | 只在 Luminite planetoids 生成（`World\Planets\LuminitePlanet.cs` L67 / `LuminitePlanet2.cs` L34），而 planetoids 由 Moon Lord 击败后生成（`CalamityGlobalNPCLoot.cs` L2122–2144）；后月；未用。 |
| `TitanHeart` | 是 Astral Beacon 的 Boss 召唤/献祭物品（`Items\Materials\TitanHeart.cs` tooltip “Can be offered up at the Astral Beacon”；被 `TitanHeart` 护甲使用），不是通用阶段材料；未用。 |
| `MiracleMatter` | 2.1.1 配方依赖已移除的 `GalacticaSingularity` 且需要 Draedon's Forge；未用。 |
| `AshesofCalamity` | 来源安全（CalClone 25–30，`CalamitasClone.cs` L1061），但未选入池（T1 用三 Essence + CryonicBar）。可作 T1 备选。 |
| `StarblightSoot` | 早期困难模式安全（Astral 敌人/Astrum Deus），未选入池；可作 T1/T3 备选。 |
| `InfectedArmorPlating` | PBG 掉落（`PlaguebringerGoliath.cs` L1353，30–40），post-Golem；未选入池；可作 T2 备选。 |
| `DepthCells` / `Lumenyl` | 均为 `postLevi` 后 Abyss 掉落（`DevilFish.cs` L313–314、`EidolonWyrmHead.cs` L469–472、`EidolonWyrmHead.cs` L469–472 等）；虽属月前，但未选入池。可作 T2/T3 备选。 |

> 其他后月/终极材料（`CosmiliteBar` 等）已列在 T4 表中；任何未列出的后月 Boss 专属材料（如 `YharonSoulFragment`、`GrandScale`、`NightmareFuel` 等）都不要进入 T1–T3。

---

## 5. 配方映射总览

完整逐件数据见 `tools/equipment/data/calamity_recipes.json`。下表为审阅用摘要（`材料×数量`，按 JSON 顺序）。

### T1（6）

| 装备 | 灾厄材料 |
|---|---|
| PhantomDancer | CryonicBar×10, EssenceofSunlight×8, EssenceofHavoc×6, EssenceofEleum×4 |
| MawOfMalmortius | CryonicBar×12, EssenceofEleum×8, EssenceofHavoc×8 |
| RylaisCrystalScepter | CryonicBar×10, EssenceofEleum×10, EssenceofSunlight×6 |
| Morellonomicon | CryonicBar×10, EssenceofSunlight×8, EssenceofHavoc×8 |
| Thornmail | CryonicBar×12, EssenceofEleum×8, EssenceofHavoc×8 |
| SpiritVisage | CryonicBar×10, EssenceofEleum×10, EssenceofSunlight×8, EssenceofHavoc×4 |

### Boots（6，T1 材料池）

| 装备 | 灾厄材料 |
|---|---|
| BerserkersGreaves | CryonicBar×8, EssenceofHavoc×8, EssenceofSunlight×6 |
| IonianBootsOfLucidity | CryonicBar×8, EssenceofSunlight×8, EssenceofEleum×6 |
| SorcerersShoes | CryonicBar×8, EssenceofSunlight×8, EssenceofHavoc×6 |
| PlatedSteelcaps | CryonicBar×10, EssenceofEleum×8, EssenceofHavoc×6 |
| MercurysTreads | CryonicBar×8, EssenceofEleum×8, EssenceofSunlight×6 |
| BootsOfSwiftness | CryonicBar×8, EssenceofSunlight×10, EssenceofEleum×4 |

### T2（8）

| 装备 | 灾厄材料 |
|---|---|
| BlackCleaver | PerennialBar×14, ScoriaBar×10, PlagueCellCanister×8 |
| BladeOfTheRuinedKing | PerennialBar×12, SolarVeil×8, ScoriaBar×8 |
| LiandrysTorment | PerennialBar×12, ScoriaBar×12, SolarVeil×8, PlagueCellCanister×6 |
| NashorsTooth | PerennialBar×12, SolarVeil×10, PlagueCellCanister×6 |
| IcebornGauntlet | PerennialBar×12, ScoriaBar×8, SolarVeil×8, PlagueCellCanister×6 |
| SteraksGage | PerennialBar×12, ScoriaBar×10, PlagueCellCanister×8, SolarVeil×4 |
| RanduinsOmen | PerennialBar×12, ScoriaBar×10, SolarVeil×8, PlagueCellCanister×8 |
| MortalReminder | PerennialBar×12, PlagueCellCanister×10, ScoriaBar×8, SolarVeil×6 |

### T3（9）

| 装备 | 灾厄材料 |
|---|---|
| InfinityEdge | AstralBar×12, SolarVeil×10, MeldBlob×6 |
| RabadonsDeathcap | AstralBar×12, MeldBlob×10, SolarVeil×6 |
| ZhonyasHourglass | AstralBar×12, MeldBlob×8, LifeAlloy×8 |
| GuardianAngel | AstralBar×12, SolarVeil×8, LifeAlloy×8, MeldBlob×4 |
| VoidStaff | AstralBar×12, MeldBlob×10, SolarVeil×4 |
| TrinityForce | AstralBar×12, LifeAlloy×8, SolarVeil×8, MeldBlob×4 |
| Shadowflame | AstralBar×12, MeldBlob×10, SolarVeil×8 |
| FrozenHeart | AstralBar×12, LifeAlloy×10, MeldBlob×6 |
| ForceOfNature | AstralBar×10, LifeAlloy×10, SolarVeil×6, MeldBlob×4 |

### T4（13）

| 装备 | 子类 | 灾厄材料（**棱彩**末尾恒为 `ArenaPrism`×1） |
|---|---|---|
| Heartsteel | Legendary（不耗棱彩） | Bloodstone×12, AuricBar×10, CosmiliteBar×8 |
| GargoyleStoneplate | Prismatic | AuricBar×12, Bloodstone×10, CosmiliteBar×8, **ArenaPrism×1** |
| Goredrinker | Prismatic | Bloodstone×12, CosmiliteBar×10, AscendantSpiritEssence×6, **ArenaPrism×1** |
| DivineSunderer | Prismatic | AuricBar×12, CosmiliteBar×10, AscendantSpiritEssence×8, **ArenaPrism×1** |
| DemonicEmbrace | Prismatic | CosmiliteBar×12, Bloodstone×8, ExoPrism×6, **ArenaPrism×1** |
| NightHarvester | Prismatic | ExoPrism×10, CosmiliteBar×10, AscendantSpiritEssence×6, **ArenaPrism×1** |
| Everfrost | Prismatic | CosmiliteBar×10, ExoPrism×8, AscendantSpiritEssence×8, **ArenaPrism×1** |
| CrownOfTheShatteredQueen | Prismatic | CosmiliteBar×10, AscendantSpiritEssence×8, ShadowspecBar×6, **ArenaPrism×1** |
| Galeforce | Prismatic | AuricBar×12, ExoPrism×8, CosmiliteBar×8, **ArenaPrism×1** |
| WarmogsArmor | Prismatic | Bloodstone×12, AuricBar×10, AscendantSpiritEssence×8, **ArenaPrism×1** |
| BlackHoleGauntlet | Prismatic | CosmiliteBar×12, AscendantSpiritEssence×8, ShadowspecBar×6, **ArenaPrism×1** |
| AnathemaChains | ArenaLegendary（不耗棱彩） | Bloodstone×12, AuricBar×10, AscendantSpiritEssence×8 |
| AtmasReckoning | ArenaLegendary（不耗棱彩） | AuricBar×12, Bloodstone×10, CosmiliteBar×8, ExoPrism×6 |

> 与基础配方结构对齐：T4 棱彩基础是 `LunarBar×12 + 碎片×8 + 碎片×8 + ArenaPrism×1`，本方案是 `主材料×10–12 + 辅助×6–10 + 辅助×6–10 + ArenaPrism×1`，仍是 4 项且保留棱彩。Heartsteel（基础 3 项）与两件 Arena 传说（基础 3 项）保持 3–4 项且**不**含 `ArenaPrism`。

---

## 6. 本次验证记录（2026-12-25）

1. `python tools\equipment\generate_equipment.py --check` → `校验通过：47 件装备（47/47 全覆盖）`（含 `calamity_recipes.json` 校验；T0 未出现；42 件全覆盖；材料数、count 范围、T4 棱彩 `ArenaPrism` 规则均通过）。
2. 独立审计（脚本读取 `manifest.json` + 本 JSON + 2.1.1 源码类名 + 2.2.4 程序集类型）：
   - 非 T0 装备 42 件 = 灾厄配方 42 条，无缺失/多余/未知 ID；
   - 每件 3–4 个材料（含 `ArenaPrism`）；`count` 1–20；无重复材料；
   - 10 件 `T4-Prismatic` 全部以 `{ "item": "ArenaPrism", "count": 1 }` 结尾，且仅出现一次；`Heartsteel`、`AnathemaChains`、`AtmasReckoning` 不含 `ArenaPrism`；
   - 17 个 Calamity 名称：全部在 2.1.1 `Items\Materials\*.cs` 与 2.2.4 `CalamityMod.Items.Materials` TypeDef 中命中；无任何已移除材料（`MeldConstruct`/`BloodstoneCore`/`GalacticaSingularity`）或 T1–T3 后月材料；
   - 统计：T1+Boots 池 4；T2 池 4；T3 池 4（`SolarVeil` 与 T2 共享）；T4 池 6。
3. **续验（同日）**：`python tools\equipment\verify_calamity.py` 静态验证 **PASS（13/13 检查；§5 含 9 个回退子检查，已匹配 `calRecipeObj` 重构）**；lead 在本机 Calamity 2.2.4 + CalamityModMusic 2.1 隔离服务器做了启动级 smoke（最终构建 11:11:25：47 基础 / 42 灾厄配方全部注册、0 跳过、无异常；无灾厄构建 10:56：47 基础 / 0 灾厄、正常启动；均为 **加载/注册 PASS**）。审查缺口修复/决策状态、游戏内客户端待测项见 §9。

---

## 7. 缺失 / 改名时的回退方案

### 7.1 运行时（C#，软依赖，不编译期引用）

- 材料一律 `ModContent.TryFind<ModItem>("CalamityMod", "<内部名>", out var item)`（`PostAddRecipes` 等全部 mod 加载完成后解析），**不要** `using CalamityMod`、不要进 `modReferences`。
- 解析 `ArenaPrism` 时走本模组（生成器把 JSON 中不带 `mod` 的 `ArenaPrism` 写成 `EquipmentMaterial.FromMod("LeagueOfLegendThings", "ArenaPrism", 1)`；`EquipmentRecipes.AddMaterial` 专门用 `ModContent.ItemType<ArenaPrism>()` 处理），**不要**拿去 Calamity 里 `TryFind`。
- 每件装备独立解析：**任一材料缺失/null → 记录一次 warning（装备 id + 缺失材料内部名 `{missing}`），跳过该装备的灾厄配方**，该装备回到基础配方（基础入口仍可用）；不注册无法合成的死配方、不崩溃。
- 若 `ProfileMode=Vanilla` 或 Calamity 未安装/被禁用：直接走基础配方（不解析灾厄材料）；`ProfileMode=Calamity` 但未安装时回退基础 + warning。
- 配方工作站沿用 `EquipmentDef.Recipe.Station`（生成器里的 `CalamityRecipe` 已继承）；无需为灾厄配方单独改站。

### 7.2 数据级（若未来 Calamity 版本改名/移除某材料）

只改 `tools/equipment/data/calamity_recipes.json`，然后重跑：

```powershell
python tools\equipment\generate_equipment.py --check
python tools\equipment\generate_equipment.py
```

**不要**手改 `EquipmentCatalog.Generated.cs`。推荐替换（先按新版源码重核获取方式，再替换）：

| 失效材料 | 可替换（同档、当前已核实存在） | 备注 |
|---|---|---|
| `CryonicBar` | `AshesofCalamity` / `StarblightSoot` | 两者均为困难模式早期；`AshesofCalamity` 需 CalClone |
| `EssenceofEleum` / `EssenceofHavoc` / `EssenceofSunlight` | 另一 Essence / `AshesofCalamity` / `StarblightSoot` | 同属困难模式早期掉落 |
| `PerennialBar` | `ScoriaBar` / `LifeAlloy` | 均 post-Golem；替换后 T2 门槛上移 |
| `ScoriaBar` | `PerennialBar` / `LifeAlloy` | 同上 |
| `PlagueCellCanister` | `InfectedArmorPlating` | PBG 掉落（post-Golem）；掉率较低 |
| `SolarVeil` | `PlagueCellCanister` / `InfectedArmorPlating` / `StarblightSoot` | 若需保持 T3 月前主题，可用 `MeldBlob` |
| `AstralBar` | `StarblightSoot`（并调高 count）或 `PerennialBar` | `AstralBar` 本体依赖 Ancient Manipulator；替代会降低门槛 |
| `MeldBlob` | `SolarVeil` / `StarblightSoot` | 二者均月前，但失去“四柱”主题 |
| `LifeAlloy` | `PerennialBar` / `ScoriaBar` | 均 post-Plantera / post-Golem |
| `CosmiliteBar` | `AuricBar` / `RuinousSoul` | 均后月；`RuinousSoul` 仅 Polterghast 掉落 20–25/次 |
| `AuricBar` | `CosmiliteBar` / `YharonSoulFragment` | 均后月 |
| `ExoPrism` | `CosmiliteBar` / `DarkPlasma` | 降低 Exo Mechs 门槛 |
| `AscendantSpiritEssence` | `RuinousSoul` / `DarkPlasma` / `TwistingNether` | 均为后月 Boss 掉落 |
| `Bloodstone` | `RuinousSoul` / `UnholyEssence` | 均后月 |
| `ShadowspecBar` | `ExoPrism` / `AuricBar`（数量降到 4–6） | 会取消 Supreme Calamitas 终盘门槛 |

- 若不想逐项修补：把 `calamity_recipes.json` 中对应条目删除（生成器会 warning “尚缺 N 件”），运行时那些装备自动保持基础配方；**不要**保留一个包含缺失材料、运行时必然跳过的“空壳”条目来冒充可用配方。
- 若某版本大面积改名：优先保证“**所有保留条目都能全部解析**”，再做最小替换；无效条目宁可删除。
- 备选材料全部避开已移除的 `MeldConstruct`、`BloodstoneCore`、`GalacticaSingularity` 与 `MiracleMatter`（2.1.1 配方依赖 GalacticaSingularity）。

### 7.3 版本漂移复核清单（升级 Calamity 后）

1. 在源码 `Items\Materials\<Name>.cs` 搜 `class <Name> : ModItem` 与 `AddRecipes()`；在掉落源码（`NPCs\...` / `CalamityGlobalNPCLoot.cs`）搜 `<Name>`，确认获取未后移。
2. 确认 T1–T3 仍不含任何 `PostML` / `PostProv` / `PostPolter` / `PostDoG` / `PostYharon` / `PostExos` / `PostSCal` 门槛的材料。
3. 确认 T4 棱彩仍以 `ArenaPrism`×1 结尾、Heartsteel/Arena 传说仍不含 `ArenaPrism`。
4. 重跑生成器 `--check`、`verify_calamity.py`（先按 §9.7 更新 2.2.4 材料快照/哈希），并更新本文件顶部的“验证日期 / 源码版本 / 已安装版本”。
5. 若 Calamity 修改了 `T4` 装备的 `ArenaPrism` 需求（例如未来允许其他获取），以 `generate_equipment.py` 的 `validate_materials` 规则为准同步调整。

---

## 8. 风险与待办

- **版本差**：进度证据来自 2.1.1 源码；本机实际加载 2.2.4。17 个名字在 2.2.4 均存在；但 2.2.4 可能调整过个别掉率/门槛（尤其 `MeldBlob` 的掉落来源与 `AstralBar` 配方），升级后请按 §7.3 复核。若 `MeldBlob` 在 2.2.4 已不再由四柱掉落，建议按 §7.2 替换为 `SolarVeil` / `StarblightSoot`。
- **`SolarVeil` 跨 T2/T3**：只要求 CalClone + 日食（Calamity 允许困难模式使用 Solar Tablet，见 §3）；未要求月球领主后，安全；若未来配方把它后移，T2/T3 条目需同时替换。
- **T4 后月门槛**：T4 物品需要 DoG/Yharon/Exo Mechs 材料；`CrownOfTheShatteredQueen`、`BlackHoleGauntlet` 另需 `ShadowspecBar`（Supreme Calamitas）。这是“终盘”定位，符合 §6.9.4 的 Cosmilite/Shadowspec/Auric 档示例，但比基础 T4（仅 Moon Lord 后）更晚；若希望 T4 更早可把 `ShadowspecBar` 替换为 `ExoPrism`（见 §7.2）。
- **测试状态**：运行时 `TryFind`/注册已由 lead 做**服务器启动级 smoke（最终构建 11:11:25 + 无灾厄 10:56：加载/注册 PASS，无异常）**（2.2.4：42/42 名称解析、42 灾厄配方注册；无灾厄：基础 47/灾厄 0）；客户端 UI/合成/数值/MP 联机仍见 §9.2 的“未实测”项（§9.8）。
- **审查缺口处理**：BotRK 0.5s 内置冷却、Heartsteel 热切 clamp、黑洞 Calamity 相对上限、配方注册异常隔离/`skipped` 计数/缺材名告警、死参数删除均已由 lead 修复；T0 缩放与额外 caps 保留并记入 `DECISIONS.md`；详见 §9.5。仍开放：MP 配置策略（R1/R2，可选）、客户端/双端实机验收（最终构建 smoke 加载/注册 PASS，见 §9.8）。
- 本文件、`calamity_recipes.json`、`verify_calamity.py` 与 `calamity_materials_2.2.4.json` 属 `calamity` 写入范围；未修改任何 C#、`w*.json` 或其他文件（C# 由 lead/waves 维护）。

---

## 9. C# 集成与验证（2026-12-25 续）

> 本节记录 C# 集成映射、静态验证结果、lead 的运行时 smoke、tModLoader `ServerSide` 配置同步调研、游戏内测试步骤、`calamity_local.json` 决策与代码审查缺口的修复/决策状态。**calamity 未修改共享 C#**（`verify_calamity.py` §5 已按 lead 重构更新）。

### 9.1 集成映射（实现 → 需求）

| 需求（§6.9） | 实现位置 | 核实结果 |
|---|---|---|
| 三档配置 + 默认 Auto | `Content\Config\EquipmentConfig.cs`：`EquipmentProfileMode { Auto=0, Vanilla=1, Calamity=2 }`、`ProfileMode` 默认 `Auto`、`ConfigScope.ServerSide`、`[DefaultValue(Auto)]` | 静态通过；配置本地化键在 `Configs.EquipmentConfig.ProfileMode`（en/zh 齐全） |
| 检测/回退（Auto / 强制 / 缺失） | `Content\Systems\Equipment\EquipmentProfile.cs`：`CalamityInstalled => ModLoader.HasMod("CalamityMod")`；`Resolve()`：Auto → 已装?Calamity:Vanilla；Vanilla → Vanilla；Calamity → 已装?Calamity:（`WarnMissingCalamityOnce` + Vanilla） | 静态通过；`HasMod` 在本地 tModLoader 源码中为 `modsByName.ContainsKey(name)`（仅已加载 mod） |
| 数值 caps / 倍率 | `EquipmentProfile.cs` L24–75；`EquipmentStatSystem.EffectiveStats`/`Aggregate` | 与 §6.9.3 对齐（AS/Crit/HP/Def/%HP/护盾/冷却/叠层（2026-12-25 起 AD/AP 改为直接点数并按武器伤害类型归属 40% 武器项：Vanilla 400/700、Calamity 450/800，Calamity 直接值 ×1.10，见 DECISIONS.md 末节））；T0 亦按 Calamity 倍率缩放、额外 caps/HealScale 为已记录决策（§9.5 #7/#8；`DECISIONS.md` L71–72） |
| 基础配方 + 灾厄配方二选一 | `EquipmentRecipes.RegisterAll()`（`PostAddRecipes` 调用）：基础配方恒注册；`calamityInstalled && def.CalamityRecipe != null` 时 `ResolveModRecipe`；两者用互斥 `Condition`（`VanillaProfile` / `CalamityProfile`） | 静态通过（`verify_calamity.py` §5） |
| 软解析、无硬引用 | `ModContent.TryFind<ModItem>("CalamityMod", m.ModItem, out ...)`；全仓 194 个 `.cs` 无 `using CalamityMod` / 类型标识符 / `[ExtendsFromMod]`；`build.txt`/`.csproj` 无 Calamity 引用；`side` 未设=Both | 静态通过；`build.txt` 无 `modReferences` |
| 加载时机 | `EquipmentSystem.AddRecipeGroups → EquipmentRecipes.AddRecipeGroups`；`PostSetupContent → BindItemTypes/EffectRegistry`；`PostAddRecipes → EquipmentRecipes.RegisterAll` | 与 tModLoader 实际顺序一致：`Recipe.SetupRecipes`（本地 DLL 反编译 `Terraria.Recipe.cs` L14565–14573）依次 `AddRecipes → PostAddRecipes → OrderRecipes → UpdateWhichItemsAreMaterials → CreateRequiredItemQuickLookups → Shimmer`；`PostAddRecipes` 内注册的配方会被排序/查询/分解集纳入 |
| `ArenaPrism` | JSON 中不带 `mod`；生成器→`EquipmentMaterial.FromMod("LeagueOfLegendThings", "ArenaPrism", 1)`；`AddMaterial` 用 `ModContent.ItemType<ArenaPrism>()` | 42 条生成物与 JSON 逐项匹配；10 件棱彩末位 `ArenaPrism`×1；T4 非棱彩不含 |
| 缺失材料回退 | `ResolveModRecipe(..., out string missing)` 任一 Calamity 材料找不到 → `missing=m.ModItem; return null` → 告警（含 `{missing}`）；`calRecipeObj` 保持 null → 基础配方**无**条件（两 profile 可用）；不注册灾厄配方；先构造 `calRecipeObj` 再注册基础，整件包在 per-item `try/catch` | 静态通过（`verify_calamity.py` §5 的 9 子检查）；不产生死配方；单件异常不影响其他装备 |
| 提示/UI | `EquipmentItem.ModifyTooltips` 仅在 `profile.IsCalamity` 时追加底部 `ProfileCalamity` 行；HUD `AdApHudUIState` 用 `TooltipEquipCalamity`，基础用 `TooltipEquip`；`/equipstats` 打印当前 profile/caps | 本地化键 en/zh 均存在；未做客户端视觉实测 |
| 存档/唯一性/棱彩上限 | 物品 ID、`EquipmentStage`、`EquipmentKind`、`ArenaPrism` 规则不变；`EquipmentPlayer` 仍按原唯一性过滤 | 未改物品/ID/存档结构 |
| `calamity_local.json` | **未新增**（缺失=按倍率计算）；`EffectiveStats` 已支持 `def.CalamityLocal` 优先（L28–29）；生成器会校验该可选文件 | 决策见 §9.6 |

### 9.2 测试矩阵状态（§6.9.6）

> 证据类型：**静态** = `verify_calamity.py` / `verify_equipment.py` / 生成器 `--check` / 源码审查；**实机** = lead 在 2026-12-25 用本机安装副本做的专用服务器启动级 smoke（最终构建 11:11:25 + 无灾厄 10:56，**加载/注册 PASS**，见 §9.8）；**未实测** 需后续游戏内/联机验证。加载/注册 PASS 不等于客户端玩法/数值/MP 已验收。

| 场景 | 期望 | 当前状态 |
|---|---|---|
| 未安装 Calamity | 正常编译/加载；基础配方+数值；无 Calamity 异常 | **静态 PASS**（编译隔离、协议/构建 clean）；**lead 实机 smoke PASS（加载/注册）**：无灾厄 final-state 运行（构建 10:56）`profile=Vanilla`、`基础 47 / 灾厄 0`、`calamityInstalled=False`，正常启动且无异常（§9.8）；**客户端游戏内 UI/画面仍未实测** |
| Calamity 已安装但禁用 | 与未安装一致 | **静态**：`HasMod` 仅已加载 mod，禁用→false→仅基础；**未单独实机**（未在禁用状态启动一次） |
| 启用 + `ProfileMode=Auto` | 灾厄配方+数值；工具提示有“灾厄联动配置”行 | **静态 PASS**；**lead 实机 smoke PASS（加载/注册）**：最终构建 11:11:25，隔离服务器世界 `SmokeFinal2`，装载 2.2.4 + Music 2.1：`[11:09:16] 加载完成：装备 47 件，效果 37 个，profile=Calamity，校验问题 0 个`、`[11:09:17] 配方注册完成：基础 47 条，灾厄 42 条，跳过 0 条；calamityInstalled=True，activeProfile=Calamity`、stdout `Server started`、无异常 → **42 材料全部解析/注册**（§9.8）；**未实测（玩法）**：客户端打开合成栏是否只显示灾厄配方、实际合成、tooltip/HUD 文本、数值/相对上限手感 |
| 启用 + `ProfileMode=Vanilla` | 强制基础配方+数值；对照用 | **静态**：条件互斥/分支正确；**未实机**（改配置后开物品栏核对基础配方与 `/equipstats`） |
| `ProfileMode=Calamity` 但无灾厄 | 回退基础 + 一条 warning | **静态 PASS**（`WarnMissingCalamityOnce` + Vanilla）；**未实机**（预期日志含“ProfileMode=Calamity 但未检测到灾厄模组…已回退”） |
| 存档：基础 → 灾厄 → 基础 | 物品不丢、ID 不变；叠层/caps 截断；配方可重新合成 | **未实测**；Heartsteel 热切 clamp 已修（`UpdateEquips` 每帧 clamp 到 `round(60×StackCapScale)`；§9.5 #2 FIXED），待实机核对 |
| 灾厄材料改名/缺失 | 仅该件跳过灾厄配方 + 告警（含缺失材料名）；其余正常；不崩溃 | **静态 PASS**（`TryFind`→null→告警带 `{missing}`→基础无条件回退；无死配方；异常隔离已修 #4 FIXED）；**未做注入式实机**（可临时改测试副本验证）；回退注册基础不计入 `跳过`（见 §9.5 #5 口径） |
| 多人（相同 mod 集） | 服务器/客户端 profile 一致 | **源码级确认** ServerSide 配置随 mod sync 下发、客户端 join 前应用（§9.3）；角色/HUD 读取动态；**未做双客户端实测**；策略风险见 §9.3 |
| 终盘平衡 | 6 件套 vs 6 件灾厄常规饰品 0.85–1.15× | **未实测**（§6.9.3 已注明必须实测）；审查发现的 %HP 项已修（#1 BotRK 0.5s ICD、#3 黑洞 Calamity 相对上限，FIXED）；其余手感/数值仍待实机 |

### 9.3 `ServerSide` 配置同步调研（tModLoader 1.4.4.9 / 本机 2026-12-02 构建）

**结论：`ConfigScope.ServerSide` 配置会由服务器下发给客户端，且配方 `Condition` 在运行期动态求值，因此“客户端能按服务器 profile 显示/计算”是可靠的；无需额外自建同步包。** 但存在策略/生命周期残余风险（下文）。

证据（本机 `D:\SteamLibrary\steamapps\common\tModLoader\tModLoader.dll`，`ilspycmd 11.3.0` 反编译；tModLoader 官方 `stable` 源码交叉核对）：

1. **文档**：`ModConfig` 文档：“When joining a MP server, Client configs are kept but Server configs are synced from the server.”；`ConfigScope.ServerSide`：“shared between all clients and maintained by the server… ServerSide also covers single player as well.”（`tModLoader.xml` 与源码 `patches/tModLoader/Terraria/ModLoader/Config/ModConfig.cs`）。
2. **下发（join 握手）**：反编译 `Terraria.ModNet.SyncMods` L202–216：仅遍历 `Side == ModSide.Both` 的 mod，逐个 `SendServerConfigs`；`SendServerConfigs` L234–251：只序列化 `Mode == ConfigScope.ServerSide` 的 config，随同步包发送。本模组 `build.txt` 未设 `side`（=Both），满足前提。
3. **客户端应用（进入世界前）**：反编译 `Terraria.ModNet.SyncClientMods` L404–411：对 `pendingConfigs` 逐个 `JsonConvert.PopulateObject` 到活动 `ModConfig` 实例，并调用 `OnChanged()`；此分支在 `needsReload=false` 时返回 `true`（允许直接加入），即**世界开始前**已应用。
4. **游戏内改动**：`ConfigManager.HandleInGameChangeConfigPacket`（stable `ConfigManager.cs` L310–401）：服务器先检查 `NeedsReload`（我们未标 `[ReloadRequired]`→不触发）与 `AcceptClientChanges`（我们未覆写→默认 `true`），通过后保存、应用到服务器、再 `ModPacket(MessageID.InGameChangeConfig)` 广播给所有客户端（L381–389）；客户端收到后 `PopulateObject` + `OnChanged()`（L322–323）。
5. **Condition 求值时机**：反编译 `Terraria.Recipe.FindRecipes`（`Terraria.Recipe.cs` L484–525）每次重建可用配方列表时，对每个候选配方调用 `RecipeLoader.RecipeAvailable(recipe)`（L517）；`RecipeLoader.RecipeAvailable` = `recipe.Conditions.All(c => c.IsMet())`（`RecipeLoader.cs` L158–160）。我们的 `Condition` 闭包 `() => EquipmentProfileSystem.IsCalamityActive` 每次求值时读 `ModContent.GetInstance<EquipmentConfig>()`（配置由 `Mod.AddConfig` → `ContentInstance.Register(mc)` 注册，`Mod.cs` L177–185，故 `ModContent.GetInstance<T>` 可取到实例；`EquipmentProfileSystem` 不缓存 profile）。因此 join 同步完成后打开物品栏/重建配方即看到服务器 profile 的结果。
6. **单机**：`ServerSide` 覆盖单机；`Resolve()` 直接读本地配置，无网络延迟。

**残余风险 / 建议**：

- **R1（策略）任何人都能请求改 ServerSide 配置**：tModLoader 默认 `AcceptClientChanges => true`，而 `ProfileMode` 未加 `[ReloadRequired]`；MP 中任一已连接客户端在设置里改 `ProfileMode` 会被服务器接受并广播给所有人。若要求“仅主机/管理员可改”，在 `EquipmentConfig` 覆写 `AcceptClientChanges`，例如 `if (!NetMessage.DoesPlayerSlotCountAsAHost(whoAmI)) { message = NetworkText.FromKey("tModLoader.ModConfigRejectChangesNotHost"); return false; }`（ExampleMod `ModConfigShowcaseAcceptClientChanges` 的做法；注意专用服务器没有天然 host，需要时接入权限 mod）。这不是同步失败，而是权限策略缺口。
- **R2（生命周期）热切换 vs 下次加载生效**：计划 §6.9.5.9 建议“配置切换在下次世界加载/重载生效，不在战斗中途热切换”。当前未加 `[ReloadRequired]`，切换是**即时生效**：配方在下次 `Recipe.FindRecipes()` 刷新（配置包处理器不主动调用 `Recipe.FindRecipes`，通常开关物品栏/移动物品时触发），数值在下次 `UpdateEquips` 重算；已开始的主动冷却剩余 tick 不重算；Heartsteel 叠层 clamp 已修（§9.5 #2 FIXED），热切换的越界生命问题已消除。可选最小修复：给 `ProfileMode` 加 `[ReloadRequired]`（切换需 tModLoader 重载，MP join 时若服务器配置与本机加载期不同会走 reload 提示，天然对齐“下次加载”）；或者接受即时热切换并在文档注明，同时可在 `OnChanged` 中触发 `Recipe.FindRecipes()` 让物品栏立即刷新（客户端的 `OnChanged` 也会被调用）。
- **R3（信任模型）**客户端本地求值配方/数值：与 tModLoader 原版合成相同，服务器不逐条校验配方条件；这是 tModLoader 模型而非本模组新增问题。到达客户端的 ServerSide 配置是权威值；客户端用修改后的本地代码/内存不在防护范围。
- **R4（日志时点）**客户端在登录服务器前 `PostSetupContent`/`PostAddRecipes` 的日志反映本机配置（默认 Auto），不代表服务器最终 profile；join 后实际读取的是同步值。不造成功能问题。
- **R5（mod 集）**Auto 依赖 `HasMod`；两端 mod 集必须一致（tModLoader mod sync 会在 join 前禁用/下载并提示重载），重载后 `PostAddRecipes` 按新集合注册。若服务器无 Calamity、客户端有：会先提示重载/禁用再进，不会按灾厄 profile 运行。

### 9.4 游戏内测试步骤（待做/回归）

1. 前置：tModLoader 启用 Calamity 2.2.4 + CalamityModMusic 2.1（本机 Workshop `D:\SteamLibrary\steamapps\workshop\content\1281930\2824688072\2026.6`；隔离测试可只拷这两个 tmod 到独立 `Mods`）；构建本模组。
2. **Auto + 已安装**（默认）：启动 → 服务器日志应出现 `配方注册完成：基础 47 条，灾厄 42 条，跳过 0 条；calamityInstalled=True，activeProfile=Calamity` 与 `加载完成…profile=Calamity，校验问题 0 个`。开物品栏：T1→T4 每件只出现灾厄配方（例：PhantomDancer = `CryonicBar×10 + EssenceofSunlight×8 + EssenceofHavoc×6 + EssenceofEleum×4` @ Mythril Anvil；GargoyleStoneplate = `AuricBar×12 + Bloodstone×10 + CosmiliteBar×8 + ArenaPrism×1` @ Ancient Manipulator）；T0 多兰仍是铁/铅+基础材料。装备一件（`/equipgive <Id>`，需在 设置→符文配置 开开发者模式）：tooltip 底部有“灾厄联动配置”行；`/equipstats` 显示 `profile=Calamity` 与 Calamity caps；HUD 用“装备加成（灾厄）”。
3. **Vanilla 覆盖**：设置→模组配置→Equipment System→`Calamity Profile Mode = Vanilla`（ServerSide；单机直接保存；MP 由服务器改/广播，见 R1/R2）。重开物品栏：只出现基础配方（如 PhantomDancer = `HallowedBar×10 + SoulofLight×8 + Feather×8`）；`/equipstats` 显示 `profile=Vanilla`、caps 为基础值（AD 60/AP 70/AS 45/HP 250/Def 70）。可 `/clear` 或换测试角色对照。**Heartsteel 热切回归**（§9.5 #2 FIXED）：Calamity 下先叠出 >60 的 BonusLife（最多 +81），再切 Vanilla：`/equipstats` 的 HP 应即降回 60 叠层对应的数值，不再残留 61–81。
4. **强制 Calamity 但无灾厄**：在独立 `Mods` 去掉 CalamityMod/CalamityModMusic，配置 `ProfileMode=Calamity`，启动：日志应且仅应告警一次“ProfileMode=Calamity 但未检测到灾厄模组（CalamityMod），已回退到 Vanilla 基础配置”，随后 `profile=Vanilla`、基础 47 / 灾厄 0；物品/合成正常、不崩溃。再改回 `Auto` 确认无告警。
5. **缺失材料注入（可选、只在测试副本）**：把 `calamity_recipes.json` 中某材料临时改成不存在的内部名（生成器只校验 schema/数量/池规则，不联网核对 Calamity 内部名，因此仍会通过并生成测试构建）→ 启动应出现该件 `灾厄配方材料缺失（<缺失内部名>），已跳过灾厄配方并回退基础配方` 的 warning，`基础 47 / 灾厄 41`，该件在两 profile 都只有基础配方，无死配方；`跳过` 计数仅统计未注册任何配方的装备/异常（缺材回退仍注册基础，不计 `跳过`，见 §9.5 #5），因此此时 `跳过 0 条`、靠 warning 定位；测完还原数据并重新生成。
6. **静态回归**（无需启动游戏）：`python tools\equipment\generate_equipment.py --check`、`python tools\equipment\verify_calamity.py`（可 `--tmod <path>` 校验哈希）；详见 §9.7。

### 9.5 代码审查发现与处理状态（2026-12-25 修复后；lead 已修/已决策）

> 原审查（约 11:00 快照）的缺口已由 lead 修复或决策；以下为修复后复核状态，`calamity` 未改共享 C#。最终构建 smoke 的加载/注册 PASS（§9.8）；游戏内玩法未实测。

| # | 项 / 原严重度 | 状态 | 修复 / 决定（当前证据） |
|---|---|---|---|
| 1 | BotRK Calamity 缺内置 CD（**高·平衡**） | **FIXED** | `Effects\W1\BladeOfTheRuinedKingEffect.cs` L22–26：Calamity 下 `if (ep.GetCooldown("BladeOfTheRuinedKing.CalamityIcd") > 0) return; ep.SetCooldown("BladeOfTheRuinedKing.CalamityIcd", 30);`（**0.5s 全局 ICD**，按玩家），Vanilla 仍每次命中；`w1.json` 工具提示补“灾厄联动配置：内置冷却 0.5 秒”；`DECISIONS.md` L68。相对上限仍 0.4875%/次（Boss），0.5s CD 下理论上限约 ≤0.975%/s（按 tick 粒度），建议实机测 10 秒对高血 Boss 占比（属 §9.2 终盘平衡未实测项）。 |
| 2 | Heartsteel 热切换不 clamp（中·生命周期） | **FIXED** | `Effects\W2\HeartsteelEffect.cs` L50–52：`UpdateEquips` 每帧 `cap = Math.Max(1, round(60 × ep.Profile.StackCapScale)); if (state.BonusLife > cap) state.BonusLife = cap;` 后再注入；`Trigger` L115–119 使用同一 cap。Calamity→Vanilla 热切时 61–81 立即降到 60；`DECISIONS.md` L69。 |
| 3 | BlackHoleGauntlet 固定总上限架空相对上限（中·平衡） | **FIXED** | `Effects\W3\BlackHoleGauntletEffect.cs` L137–147：Calamity 下 `remaining = int.MaxValue`（**跳过** 420/240 固定总上限），只受每跳 `ComputePercentHpAmount` 相对上限（Boss 0.4875%/跳、普通 0.75%/跳；1s 1 跳、持续 3 跳）约束；Vanilla 保留 420/240 总上限；`DECISIONS.md` L70。轻量提示：Calamity 多目标不再有全局 420/240 总量限制，由“每目标每跳相对上限”约束（符合相对上限方向；属实机手感项）。 |
| 4 | EquipmentRecipes 异常隔离/基础锁定/告警无材料名（中低·健壮性） | **FIXED** | `EquipmentRecipes.cs` 重构：① 每件 `foreach` 主体包 `try/catch`（catch 记 error + `skipped++`，单件异常不影响后续/基础，§6.9.5.2）；② **先** `ResolveModRecipe(def.CalamityRecipe, out string missing)` 并在成功时 `calRecipeObj = Recipe.Create(def.ItemType)`，`AddMaterials(calRecipeObj, …)` 失败则 warning + `calRecipeObj = null`；③ 之后才构建/注册基础：`if (calRecipeObj != null) baseRecipe.AddCondition(VanillaProfile…)`，`baseRecipe.Register()` **无条件**；④ 仅 `if (calRecipeObj != null)` 时 `calRecipeObj.AddTile(StationTile(def.CalamityRecipe.Station))` + `AddCondition(CalamityProfile…)` + `Register()`；⑤ `ResolveModRecipe(…, out string missing)`：`TryFind` 失败 `missing = m.ModItem; return null;`，warning 现带 `{missing}`。任何失败→基础无条件可用，无死配方、无 profile 空洞。 |
| 5 | `skipped` 计数恒 0（低·可观测） | **FIXED** | 现有 3 处 `skipped++`：无效定义（null/`ItemType<=0`/无 Recipe）、基础材料 `AddMaterials` 失败、catch 异常。**口径**：`跳过` = 未注册任何配方的装备/异常；灾厄材料缺失或灾厄 `AddMaterials` 失败会回退注册基础配方，**不计入 `skipped`**（由 warning + `基础 47/灾厄 41` 反映；本次 42/42 正常解析时 `跳过 0` 正确）。若希望“跳过”也统计被跳过的灾厄配方条数，需在缺失/构建失败分支额外 `++`；当前 `verify_calamity.py` §5 按现状核对“无效定义/基础失败/catch 三处”。 |
| 6 | `bossDamageMultiplier` 死参数（低） | **FIXED（已删除）** | `EquipmentDamage.DealCurrentLifePercent` 现签名 `(ep, target, pctOfCurrentLife, damageClass, absoluteCap = 60, bossFactor = 0.5f, bossCap = 30)`（L143–144），无 `bossDamageMultiplier`；BotRK 调用一致。 |
| 7 | T0 多兰在 Calamity 下的数值（原·需确认） | **DECISION：保留缩放** | 保留 Calamity 数值倍率（HP×1.2、Def×1.15：DoranBlade 30→36 HP、DoranRing 25→30、DoranHelm Def 4→5 & HP 30→36、DoranShield Def 5→6 & HP 30→36）；T0 配方保持基础（铁/铅、木材、红玉等）且两 profile 共用；已记入 `DECISIONS.md` L71；非缺陷。 |
| 8 | 额外 caps 与 `HealScale`（原·需确认/文档） | **DECISION：保留并记录** | 保留并记录：HealShield cap 32（基础 25）、Pen 35（30）、Tenacity 30（25）、`HealScale=1.2`（另 `ShieldScale=1.3`、`MultHealShieldPct=1.3`；治疗/护盾综合约 1.35–1.55×）；`EquipmentProfile.cs` L35–37/L67；当前装备最高 Pen/Tenacity 20、HealShield 15→19.5，放宽 caps 暂不触顶，作为终盘强度预留；已记入 `DECISIONS.md` L72。 |

**仍开放 / 非阻塞**

- **MP 配置策略（原审查 #10 = 本文 §9.3 R1/R2）**：`AcceptClientChanges` 仍为默认 `true`、`ProfileMode` 仍未加 `[ReloadRequired]` → 任一客户端可请求热切并广播、即时生效（§9.3 R1/R2）。#2 修复后热切换不再残留 Heartsteel 越界生命，但冷却剩余 tick/配方刷新时点仍为热切换语义，与 §6.9.5.9“下次加载/重载生效”的建议不同。若需要仅主机/管理员可改或下次加载生效：覆写 `AcceptClientChanges`（`NetMessage.DoesPlayerSlotCountAsAHost` 或权限 mod）和/或加 `[ReloadRequired]`；否则在计划/说明中明确接受即时热切换。未改代码。
- **`skipped` 口径**：见 #5；若产品语义希望“跳过”包含缺材回退的灾厄配方，请在 `EquipmentRecipes.cs` 的 `calRecipe == null` 与灾厄 `AddMaterials` 失败分支补 `skipped++`（并同步更新 §9.7/脚本）；当前不阻塞。
- **最终 smoke/实机**：最终构建（11:11:25）与无灾厄 final-state（10:56）的**加载/注册 smoke PASS**（§9.8）；客户端 UI/合成/数值/双端 MP 仍为**未实测**（§9.2），不因静态 PASS/服务器启动 smoke 自动通过。

**已核对无问题的点**：`Recipe.Create(int,int=1)` / `AddIngredient(int,int)` / `AddIngredient(ModItem,int)` / `AddCondition(Condition)` / `Register()` 均为本机 tModLoader 1.4.4.9 实际 API；`Condition(string, Func<bool>)` 存在；`ModContent.GetInstance<EquipmentConfig>()` 可用（`Mod.AddConfig` 注册到 `ContentInstance`，ExampleMod 同用法）；`TileID.MythrilAnvil=134` 同时覆盖秘银砧与山铜砧（Terraria Wiki “Hardmode Anvils” 确认两者共用 Tile ID 134）；`TileID.LunarCraftingStation=412`；`RecipeGroup` 构造与 `RegisterGroup` 签名正确；抽查 13 个 Calamity Boss 源码（`Providence`/`DevourerofGodsHead`/`Yharon`/`SupremeCalamitas`/`Polterghast`/`CeaselessVoid`/`Signus`/`AresBody`/`StormWeaverHead`/`Dragonfolly`/`PlaguebringerGoliath`/`Cryogen`/`CalamitasClone`）均设 `NPC.boss = true`（`IsBoss` 可识别主 Boss）；`ModLoader.HasMod` 仅已加载 mod。

### 9.6 `calamity_local.json` 决策：**不新增（无逐件覆写）**

- 现有倍率/独立 caps 已覆盖 §6.9.3 的初版差异：HP/Def 走 `EffectiveStats`（HP×1.2→36/72/…；Def×1.15），治疗/护盾走 `HealScale`/`ShieldScale` + `HealShieldPct×1.3`，Proc ×1.4，Cooldown ×0.9，Heartsteel 叠层上限 ×1.35；AS/Crit 按计划基本不变；**AD/AP 于 2026-12-25 改为直接点数模型（不再按武器伤害百分比折算）**：Calamity 直接 AD/AP ×1.10，装备合计 caps 450/800（Vanilla 400/700），武器面板由 `min(W, y(x))` 统一封顶（`DECISIONS.md` 末节、`SCHEMA.md`）。
- 逐件审计（计算 `EffectiveStats`）未发现需要逐件覆写的冲突：当前没有装备的 Pen/Tenacity/HealShield 会撞新 caps（最高 20/20/19.5），T4 最高 HP `WarmogsArmor 288`、`Heartsteel` 216 + 叠层 81 = 297 均在 350 cap 内；`CalamityLocal` 为空时无覆盖。
- 保持 `calamity_local.json` **缺省**（更少维护面；缺失即“全部按倍率 + caps”）。若未来实测发现某件固定值/主动冷却/百分比需单独调整，再只加该件；格式为 `{ "items": { "<Id>": { "maxLife": ..., ... } } }`（`verify_calamity.py` 会校验 id/字段/非负数；生成器 `validate_local` 再校验 caps）。不要在 `calamity_local.json` 里放配方材料（那是 `calamity_recipes.json` 的职责）。

### 9.7 `verify_calamity.py` 与缓存

- 新增 `tools\equipment\verify_calamity.py`（**stdlib only**）：`python tools\equipment\verify_calamity.py [--tmod <CalamityMod.tmod>]` → 当前结果 **`RESULT: PASS (13/13 checks, 0 warning(s))`**（§5 聚合为 1 个检查并打印 9 个通过的子检查；重构前为 17 个独立检查）。
  - §1 配方：42/42 覆盖、T0 缺席、3–4 材料、count 1–20、按阶段材料池、T1–T3 零后月、10/10 棱彩 `ArenaPrism` 末位×1（无 mod）、非棱彩 T4 无 `ArenaPrism`；
  - §2 材料存在性：17/17 命中 2.2.4 快照；3 个已移除 2.1.1 材料未被使用；本机 tmod SHA-256 与缓存一致（不一致→WARN，提示重提缓存）；
  - §3 编译隔离：194 个 `.cs` 注释/字符串剥离后无 `CalamityMod` 标识符、无 `using CalamityMod`、无 `ExtendsFromMod`；`build.txt` 无 `modReferences=CalamityMod`；`side` 未设=Both；`.csproj` 洁净；
  - §4 软集成钩子：`HasMod("CalamityMod")`、`TryFind<ModItem>("CalamityMod", ...)`、`PostSetupContent` 绑定、`PostAddRecipes → RegisterAll`、`AddRecipeGroups`、`ConfigScope.ServerSide` + `Auto` 默认；
  - §5 回退逻辑（静态正则，去注释/规范化，**9 个子检查**，匹配 `calRecipeObj` + per-item try/catch 重构）：① per-item `try/catch` 包住灾厄解析+基础/灾厄注册，catch 记日志+`skipped++`+继续循环；② 灾厄配方**先** `ResolveModRecipe(def.CalamityRecipe, out string missing)` 并在成功时构造 `calRecipeObj`，再构建基础；`TryFind` 失败→null→warning 含 `{missing}`，`calRecipeObj` 为 null；灾厄 `AddMaterials` 失败→warning+`calRecipeObj=null`；③ 基础配方总被构建/注册（仅基础自身材料失败才 `skipped++`+continue）；④ `VanillaProfile` 条件仅在 `calRecipeObj != null` 时加到基础，`baseRecipe.Register()` 无条件→缺材/失败时基础双 profile 可用；⑤ 灾厄配方仅在 `calRecipeObj != null` 时注册、带 `CalamityProfile` 条件与 `StationTile(def.CalamityRecipe.Station)`，两条件互斥；⑥ `ResolveModRecipe(..., out string missing)`：`TryFind` 失败记 `missing=m.ModItem; return null`，成功 `EquipmentMaterial.Vanilla(modItem.Type, count)`；⑦ `skipped++` 出现在无效定义/基础材料失败/异常 catch（缺材回退不计，见 §9.5 #5）；⑧ `ArenaPrism` 走本模组 `ModContent.ItemType<ArenaPrism>()`，不经灾厄 `TryFind`；⑨ `Resolve()` 三分支与 `WarnMissingCalamityOnce` 不变；
  - §6 生成物：47 个 `EquipmentDef` 块，42 个 `CalamityRecipe` 与 JSON 材料/数量/顺序一致，T0=null，站与基础配方一致；`ArenaPrism` 为 `FromMod("LeagueOfLegendThings", ...)`；生成物比数据旧→WARN；
  - §7 本地化：en-US/zh-Hans 均含 `Conditions.VanillaProfile`/`CalamityProfile`；
  - §8 `calamity_local.json`：缺省→INFO；存在→校验 schema/字段/非负。
- 缓存快照：`tools\equipment\calamity_materials_2.2.4.json`（62 个 `CalamityMod.Items.Materials` 类型；tmod path/sha256 `d50fea9025f88ee2073c00e3482976ca1e6ea54d0b8770eb7810bb7b280397d6`/size 120,256,123；提取方法：tmod 原始 deflate 数据 → `CalamityMod.dll` → `System.Reflection.Metadata` TypeDefs；日期 2026-12-25；`removedSince211`: `BloodstoneCore`/`GalacticaSingularity`/`MeldConstruct`）。**升级 Calamity 后**：重新从新 tmod 提取类型列表覆盖缓存/哈希（`--tmod` 可指向新包），再跑脚本。
- 说明：脚本第 5 节依赖当前 `EquipmentRecipes.RegisterAll`/`ResolveModRecipe`/`AddMaterial` 与 `EquipmentProfileSystem.Resolve` 的代码形态（去注释+规范化空白后的正则，保留字符串字面量以核对条件键/告警 `{missing}`）；若再次重构这些函数，请同步更新脚本模式（它同时是“回退契约”回归测试）。未做：自动编译/运行 C#（`dotnet build`/游戏启动由 lead 执行）。

### 9.8 lead 运行时 smoke 与最终静态回归（2026-12-25，最终结果）

> 由 lead 报告；calamity 未独立复跑；作为“运行时 `TryFind`/注册 + 最终静态”证据记录。**结论：加载/注册 smoke PASS（最终构建 11:11:25 + 无灾厄 10:56）；游戏内玩法（客户端 UI、实际合成、数值手感、双端 MP）仍未实测**（§9.2），不因加载/注册 PASS 自动通过。

**A. 最终构建（tmod built 11:11:25）— 已装 Calamity 2.2.4 + CalamityModMusic 2.1，隔离服务器世界 `SmokeFinal2`：PASS（加载/注册）**

- 环境：本机安装 Calamity **2.2.4** + CalamityModMusic 2.1（从 Workshop 拷入隔离服务器 `Mods`）；最终构建 tmod 时间 11:11:25。
- `[11:09:16] [Equipment] 加载完成：装备 47 件，效果 37 个，profile=Calamity，校验问题 0 个`
- `[11:09:17] [Equipment] 配方注册完成：基础 47 条，灾厄 42 条，跳过 0 条；calamityInstalled=True，activeProfile=Calamity`
- stdout：`Server started`；**无异常 / exception**。
- 结论：42 条灾厄配方的材料在 2.2.4 全部实际解析成功（与 §9.7 第 2 项 17/17 静态快照一致），基础 47 条 + 灾厄 42 条注册完成、0 跳过，服务器正常启动。日志时间戳按 lead 提供原样记录（11:09:16–17；tmod 构建时间 11:11:25）。

**B. 更早无灾厄 final-state 运行（构建 10:56）：PASS（加载/注册）**

- `[Equipment] 加载完成：装备 47 件，效果 37 个，profile=Vanilla，校验问题 0 个`
- `[Equipment] 配方注册完成：基础 47 条，灾厄 0 条，跳过 0 条；calamityInstalled=False，activeProfile=Vanilla`
- 服务器正常启动、无异常。结论：未安装 Calamity 时基础 47 条配方正常注册、无灾厄条目、无 Calamity 相关异常（与 §9.2 首行一致）。

**C. 最终静态回归（lead 报告）**

- `verify_calamity.py` → **PASS 13/13**（含 §5 的 9 个回退子检查；§9.7）。
- `verify_equipment.py --skip-build --skip-gen` → **`PASS=70 FAIL=0 WARN=7 INFO=11`**（旧模型 11:13 时为 PASS=100；2026-12-25 12:04 直接 AD/AP 改版后以 `VERIFICATION.md` §0/§9 为准；改版最终构建 12:36 无头 smoke 加测：`47 件/37 效果/profile=Calamity/校验 0`、`基础 47/灾厄 42/跳过 0`、`Server started`）。
- `generate_equipment.py --check` → PASS 47/47；tmod 构建 11:11:25（同 A 最终构建）。

**D. 未被本次 smoke 覆盖（仍为未实测；详见 §9.2）**：客户端开物品栏是否只显示灾厄配方、实际合成链路、tooltip 底部“灾厄联动配置”行/HUD 文案、相对上限与数值手感（BotRK 0.5s ICD、黑洞相对上限、Heartsteel 热切 clamp 回归）、Vanilla 覆盖实机、`ProfileMode=Calamity` 无 mod 实机、缺材注入实机、双客户端 MP 同步、`verify_equipment` 的 5 个 WARN 内容复核。**smoke 只覆盖加载/注册阶段。**

> 口径备注：`skipped` 仅统计无效定义/基础材料失败/catch 异常，灾厄材料缺失/灾厄 AddMaterials 失败仍回退注册基础而不计 `skipped` —— 已与 lead 确认**接受该口径**（§9.5 #5 保持原样）。
