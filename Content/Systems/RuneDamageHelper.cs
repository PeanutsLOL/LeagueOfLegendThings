using System;
using Terraria;
using Terraria.ModLoader;

namespace LeagueOfLegendThings.Content.Systems
{
    /// <summary>
    /// 符文伤害计算的共享辅助。
    /// </summary>
    public static class RuneDamageHelper
    {
        /// <summary>
        /// 获取当前手持武器对应伤害类型的加成（含全伤害加成），即该武器换算后的 AD / AP 加成。
        /// 例：手持远程武器且有 12% 远程 + 8% 全伤 → 返回 0.20
        /// </summary>
        public static float GetHeldWeaponBonus(Player player)
        {
            Item held = player?.HeldItem;
            if (held == null || held.IsAir || held.damage <= 0) return 0f;
            var total = player.GetTotalDamage(held.DamageType);
            // 固定 AD/AP 点数按占武器基础伤害的比例并入，确保锻体的固定点数也能作用于符文伤害
            float flatRatio = total.Flat / Math.Max(1f, held.damage);
            return total.Additive + flatRatio;
        }

        /// <summary>手持武器的原始面板伤害</summary>
        public static int GetHeldWeaponDamage(Player player)
        {
            return player.HeldItem?.damage ?? 0;
        }

        /// <summary>
        /// 目标最大生命值的百分比伤害。上限 500（防秒Boss）。
        /// </summary>
        public static int GetPercentHPDamage(NPC target, float percent)
        {
            if (target == null || !target.active) return 0;
            int raw = (int)(target.lifeMax * percent);
            return Math.Min(raw, 500);
        }
    }
}
