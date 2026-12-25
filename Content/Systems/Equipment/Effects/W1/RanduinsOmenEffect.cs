using Microsoft.Xna.Framework;
using Terraria;

namespace LeagueOfLegendThings.Content.Systems.Equipment.Effects.W1
{
    /// <summary>
    /// 兰顿之兆：
    /// - 坚毅（Terraria 本地适配，敌人没有暴击）：受到的单次直接/弹幕伤害若其基础伤害
    ///   （npc.damage / proj.damage）超过最大生命的 15%，该次伤害降低 15%（FinalDamage ×0.85）。
    /// - 主动 F（45 秒冷却，受技能急速影响）：使周围 10 格（160 像素）内敌人减速 35%，持续 2 秒；对 Boss 同样全额生效。
    /// </summary>
    public sealed class RanduinsOmenEffect : EquipmentEffect
    {
        public override string Id => "RanduinsOmen";

        private const float HeavyHitThresholdPct = 0.15f;
        private const float HeavyHitMultiplier = 0.85f;
        private const float ActiveRadius = 160f; // 10 tiles
        private const float ActiveSlowPercent = 0.35f;
        private const int ActiveSlowTicks = 120; // 2s

        public override int ActiveCooldownTicks => 45 * 60;

        public override void UseActive(EquipmentPlayer ep, Player player, Vector2 mouseWorld)
        {
            if (player == null) return;
            Vector2 center = player.Center;
            float radiusSquared = ActiveRadius * ActiveRadius;
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!EquipmentDamage.IsValidTarget(npc)) continue;
                if (Vector2.DistanceSquared(npc.Center, center) > radiusSquared) continue;
                EquipmentGlobalNPC.ApplySlow(npc, ActiveSlowPercent, ActiveSlowTicks, 1f); // Boss full strength
            }
        }

        public override void ModifyHitByNPC(EquipmentPlayer ep, NPC npc, ref Player.HurtModifiers modifiers)
        {
            if (npc == null || npc.damage <= 0) return;
            Player player = ep.Player;
            if (player == null) return;
            if (npc.damage > player.statLifeMax2 * HeavyHitThresholdPct)
                modifiers.FinalDamage *= HeavyHitMultiplier;
        }

        public override void ModifyHitByProjectile(EquipmentPlayer ep, Projectile proj, ref Player.HurtModifiers modifiers)
        {
            if (proj == null || proj.damage <= 0) return;
            Player player = ep.Player;
            if (player == null) return;
            if (proj.damage > player.statLifeMax2 * HeavyHitThresholdPct)
                modifiers.FinalDamage *= HeavyHitMultiplier;
        }
    }
}
