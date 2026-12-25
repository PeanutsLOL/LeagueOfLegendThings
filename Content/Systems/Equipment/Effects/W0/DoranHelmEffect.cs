using Terraria;
using Terraria.ModLoader;

namespace LeagueOfLegendThings.Content.Systems.Equipment.Effects.W0
{
    /// <summary>多兰之盔：对生命值低于 50% 的非 Boss 敌人造成 +5% 伤害（补刀）。</summary>
    public sealed class DoranHelmEffect : EquipmentEffect
    {
        public override string Id => "DoranHelm";

        public override void ModifyHitNPC(EquipmentPlayer ep, NPC target, ref NPC.HitModifiers modifiers, bool fromProjectile)
        {
            if (target == null || !target.active || target.boss) return;
            if (target.lifeMax > 0 && target.life > 0 && target.life < target.lifeMax * 0.5f)
                modifiers.FinalDamage *= 1.05f;
        }
    }
}
