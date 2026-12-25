using System;
using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using LeagueOfLegendThings.Content.Items.Equipment.Materials;

namespace LeagueOfLegendThings.Content.Systems.Equipment
{
    /// <summary>
    /// 装备配方注册（§4 / §6.9）：
    /// - 基础 profile 配方永远存在；
    /// - 检测到灾厄模组时，同时为有灾厄材料表的装备注册灾厄配方，并用 Condition 按运行时 profile 二选一；
    /// - 灾厄材料通过 ModContent.TryFind 动态解析，缺失则告警并仅保留基础配方（不产生死配方、不崩溃）。
    /// </summary>
    public static class EquipmentRecipes
    {
        public const string GroupIronLead = "LeagueOfLegendThings:IronLeadBar";
        public const string GroupMythrilOrichalcum = "LeagueOfLegendThings:MythrilOrichalcumBar";
        public const string GroupAnyWood = "LeagueOfLegendThings:AnyWood";

        public static void AddRecipeGroups()
        {
            RecipeGroup.RegisterGroup(GroupIronLead, new RecipeGroup(
                () => Language.GetTextValue("Mods.LeagueOfLegendThings.Equipment.Common.RecipeGroupIronLead"),
                ItemID.IronBar, ItemID.LeadBar));

            RecipeGroup.RegisterGroup(GroupMythrilOrichalcum, new RecipeGroup(
                () => Language.GetTextValue("Mods.LeagueOfLegendThings.Equipment.Common.RecipeGroupMythril"),
                ItemID.MythrilBar, ItemID.OrichalcumBar));

            RecipeGroup.RegisterGroup(GroupAnyWood, new RecipeGroup(
                () => Language.GetTextValue("Mods.LeagueOfLegendThings.Equipment.Common.RecipeGroupAnyWood"),
                ItemID.Wood, ItemID.RichMahogany, ItemID.Ebonwood, ItemID.Shadewood, ItemID.Pearlwood,
                ItemID.BorealWood, ItemID.PalmWood, ItemID.DynastyWood));
        }

        public static int StationTile(EquipmentStation station)
        {
            return station switch
            {
                EquipmentStation.IronAnvil => TileID.Anvils,
                EquipmentStation.MythrilAnvil => TileID.MythrilAnvil,
                EquipmentStation.AncientManipulator => TileID.LunarCraftingStation,
                _ => TileID.Anvils,
            };
        }

        private static string GroupKey(string group)
        {
            return group switch
            {
                "IronLeadBar" => GroupIronLead,
                "MythrilOrichalcumBar" => GroupMythrilOrichalcum,
                "AnyWood" => GroupAnyWood,
                _ => group,
            };
        }

        public static void RegisterAll()
        {
            Mod mod = ModLoader.GetMod("LeagueOfLegendThings");
            bool calamityInstalled = EquipmentProfileSystem.CalamityInstalled;
            int baseCount = 0;
            int calamityCount = 0;
            int skipped = 0;

            foreach (EquipmentDef def in EquipmentCatalog.All)
            {
                if (def == null || def.ItemType <= 0 || def.Recipe == null || def.Recipe.Materials == null)
                {
                    skipped++;
                    continue;
                }

                // 每件装备独立 try/catch：单件异常只影响该装备，不影响后续装备的基础配方（§6.9.5.2）。
                try
                {
                    // ---------- 先解析并构造灾厄配方（可选）；失败则完整回退基础配方 ----------
                    Recipe calRecipeObj = null;
                    if (calamityInstalled && def.CalamityRecipe != null && def.CalamityRecipe.Materials != null)
                    {
                        EquipmentRecipe calRecipe = ResolveModRecipe(def.CalamityRecipe, out string missing);
                        if (calRecipe == null)
                        {
                            mod?.Logger.Warn($"[Equipment] {def.Id}: 灾厄配方材料缺失（{missing}），已跳过灾厄配方并回退基础配方。");
                        }
                        else
                        {
                            calRecipeObj = Recipe.Create(def.ItemType);
                            if (!AddMaterials(calRecipeObj, calRecipe.Materials))
                            {
                                mod?.Logger.Warn($"[Equipment] {def.Id}: 灾厄配方材料无法解析，已跳过灾厄配方并回退基础配方。");
                                calRecipeObj = null;
                            }
                        }
                    }

                    // ---------- 基础配方 ----------
                    Recipe baseRecipe = Recipe.Create(def.ItemType);
                    if (!AddMaterials(baseRecipe, def.Recipe.Materials))
                    {
                        mod?.Logger.Error($"[Equipment] {def.Id}: 基础配方材料无法解析，已跳过注册。");
                        skipped++;
                        continue;
                    }
                    baseRecipe.AddTile(StationTile(def.Recipe.Station));

                    // 灾厄配方已成功构造时才给基础配方加条件；否则基础配方在两个 profile 下均可用（回退）。
                    if (calRecipeObj != null)
                    {
                        baseRecipe.AddCondition(new Condition("Mods.LeagueOfLegendThings.Conditions.VanillaProfile",
                            () => !EquipmentProfileSystem.IsCalamityActive));
                    }
                    baseRecipe.Register();
                    baseCount++;

                    if (calRecipeObj != null)
                    {
                        calRecipeObj.AddTile(StationTile(def.CalamityRecipe.Station));
                        calRecipeObj.AddCondition(new Condition("Mods.LeagueOfLegendThings.Conditions.CalamityProfile",
                            () => EquipmentProfileSystem.IsCalamityActive));
                        calRecipeObj.Register();
                        calamityCount++;
                    }
                }
                catch (Exception e)
                {
                    skipped++;
                    mod?.Logger.Error($"[Equipment] {def.Id}: 注册配方时发生异常，已跳过（不影响其他装备）：{e}");
                }
            }

            mod?.Logger.Info($"[Equipment] 配方注册完成：基础 {baseCount} 条，灾厄 {calamityCount} 条，跳过 {skipped} 条；calamityInstalled={calamityInstalled}，activeProfile={(EquipmentProfileSystem.IsCalamityActive ? "Calamity" : "Vanilla")}。");
        }

        /// <summary>解析灾厄配方：CalamityMod 物品 → 绑定到具体 item type；ArenaPrism/组/原版材料保留。失败时返回 null 并给出缺失材料名。</summary>
        private static EquipmentRecipe ResolveModRecipe(EquipmentRecipe source, out string missing)
        {
            missing = null;
            var resolved = new EquipmentMaterial[source.Materials.Length];
            for (int i = 0; i < source.Materials.Length; i++)
            {
                EquipmentMaterial m = source.Materials[i];
                if (m.IsModItem && m.Mod == "CalamityMod")
                {
                    if (!ModContent.TryFind<ModItem>("CalamityMod", m.ModItem, out ModItem modItem) || modItem == null)
                    {
                        missing = m.ModItem;
                        return null;
                    }
                    resolved[i] = EquipmentMaterial.Vanilla(modItem.Type, m.Count);
                }
                else
                {
                    resolved[i] = m;
                }
            }
            return new EquipmentRecipe { Station = source.Station, Materials = resolved };
        }

        private static bool AddMaterials(Recipe recipe, EquipmentMaterial[] materials)
        {
            if (materials == null) return false;
            foreach (EquipmentMaterial m in materials)
            {
                if (!AddMaterial(recipe, m)) return false;
            }
            return true;
        }

        private static bool AddMaterial(Recipe recipe, EquipmentMaterial m)
        {
            if (m.IsGroup)
            {
                recipe.AddRecipeGroup(GroupKey(m.Group), m.Count);
                return true;
            }
            if (m.ItemId >= 0)
            {
                recipe.AddIngredient(m.ItemId, m.Count);
                return true;
            }
            if (m.IsModItem)
            {
                if (m.Mod == "LeagueOfLegendThings")
                {
                    if (m.ModItem == "ArenaPrism")
                    {
                        recipe.AddIngredient(ModContent.ItemType<ArenaPrism>(), m.Count);
                        return true;
                    }
                    if (ModContent.TryFind<ModItem>("LeagueOfLegendThings", m.ModItem, out ModItem own) && own != null)
                    {
                        recipe.AddIngredient(own, m.Count);
                        return true;
                    }
                    return false;
                }
                if (ModContent.TryFind<ModItem>(m.Mod, m.ModItem, out ModItem modItem) && modItem != null)
                {
                    recipe.AddIngredient(modItem, m.Count);
                    return true;
                }
                return false;
            }
            return false;
        }
    }
}
