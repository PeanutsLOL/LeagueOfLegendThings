using Terraria;
using Terraria.ModLoader;
using BaseBow = LeagueOfLegendThings.Content.Items.Weapons.PreHM.TrueIceBowAshe.TrueIceBowAshe;
using QueenBow = LeagueOfLegendThings.Content.Items.Weapons.HM.TrueIceBowQueenAshe.TrueIceBowQueenAshe;
using HighNoonBow = LeagueOfLegendThings.Content.Items.Weapons.PreMoonlord.TrueIceBowHighNoonAshe.TrueIceBowHighNoonAshe;
using CosmicQueenBow = LeagueOfLegendThings.Content.Items.Weapons.PostMoonlord.TrueIceBowCosmicQueenAshe.TrueIceBowCosmicQueenAshe;

namespace LeagueOfLegendThings.Content.Items.Weapons
{
    /// <summary>
    /// 艾希「臻冰之弓」系列四阶武器（经典 → 女皇 → 西部天使 → 掠星女皇）的共享判定。
    /// 游侠专注 / Q 快速连射系统通过这里识别玩家当前手持的是哪一阶冰弓。
    /// </summary>
    public static class AsheTrueIceBowFamily
    {
        public static bool IsAnyTier(int itemType)
        {
            return itemType == ModContent.ItemType<BaseBow>()
                || itemType == ModContent.ItemType<QueenBow>()
                || itemType == ModContent.ItemType<HighNoonBow>()
                || itemType == ModContent.ItemType<CosmicQueenBow>();
        }

        public static bool IsHoldingTrueIceBow(Player player)
        {
            if (player == null || player.inventory == null)
                return false;

            int slot = player.selectedItem;
            if (slot < 0 || slot >= player.inventory.Length)
                return false;

            Item heldItem = player.inventory[slot];
            return heldItem != null && IsAnyTier(heldItem.type);
        }
    }
}
