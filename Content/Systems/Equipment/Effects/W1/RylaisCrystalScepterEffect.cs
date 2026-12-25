using Terraria;

namespace LeagueOfLegendThings.Content.Systems.Equipment.Effects.W1
{
    /// <summary>
    /// 瑞莱的冰晶节杖：魔法伤害命中使敌人减速 20%，持续 1.5 秒；对 Boss 减半为 10%。
    /// 减速由 EquipmentGlobalNPC 统一取最高值，不叠加；重复命中刷新持续时间。
    /// </summary>
    public sealed class RylaisCrystalScepterEffect : EquipmentEffect
    {
        public override string Id => "RylaisCrystalScepter";

        private const float SlowPercent = 0.20f;
        private const int SlowTicks = 90; // 1.5s
        private const float BossMultiplier = 0.5f;

        public override void OnHitNPC(EquipmentPlayer ep, NPC target, NPC.HitInfo hit, int damageDone, bool fromProjectile)
        {
            if (!W1HitTypes.IsMagical(hit)) return;
            EquipmentGlobalNPC.ApplySlow(target, SlowPercent, SlowTicks, BossMultiplier);
        }
    }
}
