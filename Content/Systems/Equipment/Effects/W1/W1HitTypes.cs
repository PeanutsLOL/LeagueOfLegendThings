using Terraria;
using Terraria.ModLoader;

namespace LeagueOfLegendThings.Content.Systems.Equipment.Effects.W1
{
    /// <summary>
    /// W1 命中类型判定：魔法 / 召唤类伤害视为“魔法伤害”，其余武器伤害视为“物理伤害”。
    /// 与 AdApHelper.IsMagicalWeapon 的分类保持一致（Magic / Summon / MagicSummonHybrid / SummonMeleeSpeed）。
    /// </summary>
    internal static class W1HitTypes
    {
        public static bool IsMagical(NPC.HitInfo hit)
        {
            DamageClass type = hit.DamageType ?? DamageClass.Default;
            return type.CountsAsClass(DamageClass.Magic)
                || type.CountsAsClass(DamageClass.Summon)
                || type.CountsAsClass(DamageClass.MagicSummonHybrid)
                || type.CountsAsClass(DamageClass.SummonMeleeSpeed);
        }

        public static bool IsPhysical(NPC.HitInfo hit) => !IsMagical(hit);
    }
}
