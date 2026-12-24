using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using BaseBow = LeagueOfLegendThings.Content.Items.Weapons.PreHM.TrueIceBowAshe.TrueIceBowAshe;

namespace LeagueOfLegendThings.Content.Items.Weapons.HM.TrueIceBowQueenAshe
{
    /// <summary>
    /// 女皇·臻冰之弓（困难模式第一阶段升级；女皇艾希 Queen Ashe 皮肤主题）。
    /// 继承经典臻冰之弓的游侠专注/Q 五连射机制，提升面板并让箭矢穿透与施加霜冻。
    /// </summary>
    public class TrueIceBowQueenAshe : BaseBow
    {
        protected override int NormalUseTime => 28;
        protected override float ShootSpeed => 25f;
        protected override int TierDamage => 64;
        protected override int TierProjectileType => ModContent.ProjectileType<TrueIceBowQueenAsheProjectile>();

        protected override float RapidFireDamageMultiplier => 0.40f;
        protected override float RapidFireSpeedMultiplier => 1.10f;

        public override void SetDefaults()
        {
            base.SetDefaults();
            Item.knockBack = 4.5f;
            Item.crit = 8;
            Item.rare = ItemRarityID.Pink;
            Item.value = Item.sellPrice(gold: 3);
        }

        public override void AddRecipes()
        {
            // 困难模式早期：需先击败任意机械 Boss（神圣锭）并取得冰霜核心。
            CreateRecipe()
                .AddIngredient<BaseBow>(1)
                .AddIngredient(ItemID.HallowedBar, 12)
                .AddIngredient(ItemID.FrostCore, 2)
                .AddIngredient(ItemID.SoulofLight, 10)
                .AddIngredient(ItemID.IceBlock, 40)
                .AddIngredient(ItemID.Sapphire, 12)
                .AddTile(TileID.MythrilAnvil)
                .Register();
        }
    }
}
