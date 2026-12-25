using Terraria.ModLoader;

namespace LeagueOfLegendThings.Content.Systems.Equipment
{
    /// <summary>装备系统生命周期：绑定物品类型、加载效果表、注册配方组与配方。</summary>
    public class EquipmentSystem : ModSystem
    {
        public override void Load()
        {
            EquipmentProfileSystem.ResetWarnings();
            EquipmentCatalog.ResetBindings();
        }

        public override void PostSetupContent()
        {
            EquipmentCatalog.BindItemTypes();
            EquipmentEffectRegistry.EnsureLoaded();

            var errors = EquipmentCatalog.Validate();
            foreach (string error in errors)
                Mod.Logger.Warn("[Equipment] 数据校验: " + error);

            foreach (string error in EquipmentEffectRegistry.LoadErrors)
                Mod.Logger.Warn("[Equipment] 效果注册: " + error);

            Mod.Logger.Info($"[Equipment] 加载完成：装备 {EquipmentCatalog.All.Count} 件，效果 {EquipmentEffectRegistry.All.Count} 个，profile={(EquipmentProfileSystem.IsCalamityActive ? "Calamity" : "Vanilla")}，校验问题 {errors.Count} 个。");
        }

        public override void AddRecipeGroups()
        {
            EquipmentRecipes.AddRecipeGroups();
        }

        public override void PostAddRecipes()
        {
            EquipmentRecipes.RegisterAll();
        }

        public override void Unload()
        {
            EquipmentCatalog.ResetBindings();
            EquipmentEffectRegistry.Reset();
        }
    }
}
