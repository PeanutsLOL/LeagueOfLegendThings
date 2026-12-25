using Terraria;

namespace LeagueOfLegendThings.Content.Systems.Equipment.Effects.W1
{
    /// <summary>
    /// 黑色切割者：物理伤害命中施加 1 层破甲，每层 5% 护甲削减，持续 5 秒，至多 6 层（30%）。
    /// 同一目标每 0.25 秒至多叠 1 层（每目标独立计时，键为 target.whoAmI）；重复命中刷新持续时间。
    /// 层数由 EquipmentGlobalNPC.AddShred 维护，物理命中时由核心 ApplyShredToHit 折算为护甲穿透（与其它护甲穿透相加，不参与法术穿透）。
    /// </summary>
    public sealed class BlackCleaverEffect : EquipmentEffect
    {
        public override string Id => "BlackCleaver";

        private const string IcdPrefix = "BlackCleaver.Icd.";
        private const int PerTargetIcdTicks = 15; // 0.25s
        private const float PerStackShred = 0.05f;
        private const int MaxStacks = 6;
        private const int ShredTicks = 300; // 5s

        public override void OnHitNPC(EquipmentPlayer ep, NPC target, NPC.HitInfo hit, int damageDone, bool fromProjectile)
        {
            if (!W1HitTypes.IsPhysical(hit)) return;
            if (target == null) return;

            // 每目标 0.25 秒内置冷却：使用 EquipmentPlayer 的计时器（自动递减、自动过期，不会累积死目标条目）
            string icdKey = IcdPrefix + target.whoAmI;
            if (ep.GetTimer(icdKey) > 0) return;
            ep.SetTimer(icdKey, PerTargetIcdTicks);

            EquipmentGlobalNPC.AddShred(target, 1, PerStackShred, MaxStacks, ShredTicks);
        }
    }
}
