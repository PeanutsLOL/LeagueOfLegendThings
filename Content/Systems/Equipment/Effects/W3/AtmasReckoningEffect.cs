using System;
using Terraria;
using Terraria.ModLoader;

namespace LeagueOfLegendThings.Content.Systems.Equipment.Effects.W3
{
    /// <summary>
    /// 阿塔玛的清算：将总暴击率转化为额外防御与直接攻击力，转化所得计入装备层上限。
    /// - 每 2% 总暴击率 +1 防御（向下取整，最多 +20），再受剩余防御上限约束；
    /// - 每 1% 总暴击率 +0.5 攻击力（最多 +40 AD），再受剩余装备 AD 上限约束（ReserveAdRoom）。
    /// 总暴击率 = max(玩家通用暴击率（含装备/增益）, 手持武器总暴击率（含武器本身暴击）)。
    /// </summary>
    public sealed class AtmasReckoningEffect : EquipmentEffect
    {
        public override string Id => "AtmasReckoning";

        private const int MaxExtraDefense = 20;
        private const float AdPerCrit = 0.50f;
        private const float MaxExtraAd = 40f;

        public override void UpdateEquips(EquipmentPlayer ep, Player player)
        {
            float totalCrit = player.GetCritChance(DamageClass.Generic);
            Item held = player.HeldItem;
            if (held != null && !held.IsAir && held.damage > 0)
                totalCrit = Math.Max(totalCrit, player.GetWeaponCrit(held));
            if (totalCrit <= 0f) return;

            // 防御：每 2% 总暴击率 +1，最多 +20；不超过装备防御上限
            int extraDefense = Math.Min(MaxExtraDefense, (int)MathF.Floor(totalCrit / 2f));
            extraDefense = Math.Min(extraDefense, Math.Max(0, ep.Profile.CapDefense - ep.Stats.Defense));
            extraDefense = ep.ReserveDefenseRoom(extraDefense);
            if (extraDefense > 0)
                player.statDefense += extraDefense;

            // 攻击力：每 1% 总暴击率 +0.5 AD，最多 +40；计入装备 AD 合计（随后参与 0.4W/0.6G 的最终 AD 与 y(x) 面板曲线）
            float extraAd = Math.Min(MaxExtraAd, totalCrit * AdPerCrit);
            ep.ReserveAdRoom(extraAd);
        }
    }
}
