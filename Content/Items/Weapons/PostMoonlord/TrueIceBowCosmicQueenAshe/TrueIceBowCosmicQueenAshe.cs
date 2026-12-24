using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using BaseBow = LeagueOfLegendThings.Content.Items.Weapons.PreHM.TrueIceBowAshe.TrueIceBowAshe;
using HighNoonBow = LeagueOfLegendThings.Content.Items.Weapons.PreMoonlord.TrueIceBowHighNoonAshe.TrueIceBowHighNoonAshe;

namespace LeagueOfLegendThings.Content.Items.Weapons.PostMoonlord.TrueIceBowCosmicQueenAshe
{
    /// <summary>
    /// 掠星女皇·臻冰之弓（月亮领主后终盘升级；掠星女皇艾希 Cosmic Queen Ashe 皮肤主题）。
    /// 七连星矢 Q 爆发、穿透 5 个目标、高破甲，并附加星蚀、日耀灼烧与霜冻。
    /// </summary>
    public class TrueIceBowCosmicQueenAshe : BaseBow
    {
        protected override int NormalUseTime => 24;
        protected override float ShootSpeed => 29f;
        protected override int TierDamage => 210;
        protected override int TierProjectileType => ModContent.ProjectileType<TrueIceBowCosmicQueenAsheProjectile>();

        // 七连星矢：3,2,4,1,5,0,6 —— 从中心槽向两侧交错展开。
        private static readonly int[] CosmicRapidFireOrder = { 3, 2, 4, 1, 5, 0, 6 };
        protected override int[] RapidFireShotOrder => CosmicRapidFireOrder;
        protected override float RapidFireDamageMultiplier => 0.38f;
        protected override float RapidFireSpeedMultiplier => 1.15f;
        protected override float RapidFireVerticalSpacing => 16f;

        public override void SetDefaults()
        {
            base.SetDefaults();
            Item.knockBack = 7f;
            Item.crit = 15;
            Item.rare = ItemRarityID.Purple;
            Item.value = Item.sellPrice(gold: 25);
        }

        public override void AddRecipes()
        {
            // 月后终盘：夜明锭 + 四柱碎片 + 水晶碎块，在远古操纵机锻造。
            CreateRecipe()
                .AddIngredient<HighNoonBow>(1)
                .AddIngredient(ItemID.LunarBar, 12)
                .AddIngredient(ItemID.FragmentSolar, 8)
                .AddIngredient(ItemID.FragmentVortex, 8)
                .AddIngredient(ItemID.FragmentNebula, 8)
                .AddIngredient(ItemID.FragmentStardust, 8)
                .AddIngredient(ItemID.CrystalShard, 20)
                .AddTile(TileID.LunarCraftingStation)
                .Register();
        }
    }
}
