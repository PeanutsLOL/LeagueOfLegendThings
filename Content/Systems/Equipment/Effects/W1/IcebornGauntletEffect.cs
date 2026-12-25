using Microsoft.Xna.Framework;
using Terraria;

namespace LeagueOfLegendThings.Content.Systems.Equipment.Effects.W1
{
    /// <summary>
    /// 冰脉护手：武器命中时，使目标周围半径 6 格（96 像素）内的敌人减速 30%，持续 2 秒；
    /// 对 Boss 减半为 15%；触发冷却 1.5 秒（内置，不显示）。减速取最高值，不叠加。
    /// </summary>
    public sealed class IcebornGauntletEffect : EquipmentEffect
    {
        public override string Id => "IcebornGauntlet";

        private const string CooldownKey = "IcebornGauntlet.Icd";
        private const int CooldownTicks = 90; // 1.5s
        private const float Radius = 96f; // 6 tiles
        private const float SlowPercent = 0.30f;
        private const int SlowTicks = 120; // 2s
        private const float BossMultiplier = 0.5f;

        public override void OnHitNPC(EquipmentPlayer ep, NPC target, NPC.HitInfo hit, int damageDone, bool fromProjectile)
        {
            if (ep.GetTimer(CooldownKey) > 0) return;
            if (target == null) return;

            Vector2 center = target.Center;
            ep.SetTimer(CooldownKey, CooldownTicks);

            float radiusSquared = Radius * Radius;
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!EquipmentDamage.IsValidTarget(npc)) continue;
                if (Vector2.DistanceSquared(npc.Center, center) > radiusSquared) continue;
                EquipmentGlobalNPC.ApplySlow(npc, SlowPercent, SlowTicks, BossMultiplier);
            }
        }
    }
}
