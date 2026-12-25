using System;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;
using LeagueOfLegendThings.Content.Buffs.Mayhem;

namespace LeagueOfLegendThings.Content.Systems
{
    /// <summary>
    /// 配合 ADAPt / EscAPADe 的手持武器伤害类型转换：
    /// 武器在本帧被临时改成了目标 DamageType 后，由该物品使用产生的弹幕也同步为同一类型，
    /// 确保弹幕命中按转换后的类型结算。
    /// </summary>
    public class DamageConversionGlobalProjectile : GlobalProjectile
    {
        public override void OnSpawn(Projectile projectile, IEntitySource source)
        {
            if (!projectile.friendly || projectile.owner < 0 || projectile.owner >= Main.maxPlayers)
                return;
            if (source is not IEntitySource_WithStatsFromItem itemSource)
                return;

            Player player = itemSource.Player;
            if (player == null || player.whoAmI != projectile.owner)
                return;

            MayhemPlayer mp = player.GetModPlayer<MayhemPlayer>();
            if (mp.ConvertedTypeItem == null || mp.ConvertedTypeTarget == null)
                return;
            if (!ReferenceEquals(itemSource.Item, mp.ConvertedTypeItem)
                && !ReferenceEquals(itemSource.Item, player.HeldItem))
                return;

            projectile.DamageType = mp.ConvertedTypeTarget;
        }
    }
}
