using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace LeagueOfLegendThings.Content.Items.Equipment.Materials
{
    /// <summary>
    /// 斗魂棱彩：T4 终盘材料（月亮领主掉落 2–4 个/次）。
    /// 10 件棱彩装备每件消耗 1 个；Arena 专属传说与心之钢不消耗。
    /// </summary>
    public class ArenaPrism : ModItem
    {
        public override string Texture => "LeagueOfLegendThings/Content/Items/Equipment/Materials/ArenaPrism";

        public override void SetDefaults()
        {
            Item.width = 24;
            Item.height = 24;
            Item.maxStack = 999;
            Item.value = Item.sellPrice(gold: 2);
            Item.rare = ItemRarityID.Quest;
        }
    }
}
