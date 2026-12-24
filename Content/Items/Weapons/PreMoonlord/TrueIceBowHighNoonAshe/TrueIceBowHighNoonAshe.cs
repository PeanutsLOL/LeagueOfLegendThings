using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using QueenBow = LeagueOfLegendThings.Content.Items.Weapons.HM.TrueIceBowQueenAshe.TrueIceBowQueenAshe;

namespace LeagueOfLegendThings.Content.Items.Weapons.PreMoonlord.TrueIceBowHighNoonAshe
{
    /// <summary>
    /// 西部天使·臻冰之弓（月前/月柱阶段升级；西部天使艾希 High Noon Ashe 皮肤主题）。
    /// 太阳晶石化的冰晶与日耀光矢：更高面板、穿透 3 个目标并附加点燃与日耀灼烧。
    /// </summary>
    public class TrueIceBowHighNoonAshe : QueenBow
    {
        protected override int NormalUseTime => 26;
        protected override float ShootSpeed => 27f;
        protected override int TierDamage => 120;
        protected override int TierProjectileType => ModContent.ProjectileType<TrueIceBowHighNoonAsheProjectile>();

        protected override float RapidFireDamageMultiplier => 0.46f;
        protected override float RapidFireSpeedMultiplier => 1.12f;
        protected override float RapidFireVerticalSpacing => 20f;

        public override void SetDefaults()
        {
            base.SetDefaults();
            Item.knockBack = 6f;
            Item.crit = 10;
            Item.rare = ItemRarityID.Yellow;
            Item.value = Item.sellPrice(gold: 10);
        }

        public override void AddRecipes()
        {
            // 月前终盘：在远古操纵机用月柱日耀碎片与水晶碎块锻造（尚不需要月亮领主掉落的夜明锭）。
            CreateRecipe()
                .AddIngredient<QueenBow>(1)
                .AddIngredient(ItemID.FragmentSolar, 14)
                .AddIngredient(ItemID.CrystalShard, 15)
                .AddIngredient(ItemID.IceBlock, 50)
                .AddIngredient(ItemID.Sapphire, 12)
                .AddTile(TileID.LunarCraftingStation)
                .Register();
        }
    }
}
