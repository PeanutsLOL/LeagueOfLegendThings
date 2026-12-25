using Terraria;
using Terraria.ModLoader;

namespace LeagueOfLegendThings.Content.Systems.Equipment.Effects.W2
{
    /// <summary>
    /// 影焰 · Cinderbloom：对生命值低于 40% 的敌人，魔法/召唤伤害提高 15%（Boss 同效）。
    /// 在命中前按目标“当前生命 / 最大生命”判定；只放大本次命中的 FinalDamage，不改变伤害类型/穿透。
    /// </summary>
    public sealed class ShadowflameEffect : EquipmentEffect
    {
        public override string Id => "Shadowflame";

        private const float HealthThreshold = 0.40f;
        private const float DamageMultiplier = 1.15f;

        public override void ModifyHitNPC(EquipmentPlayer ep, NPC target, ref NPC.HitModifiers modifiers, bool fromProjectile)
        {
            if (target == null || !target.active || target.friendly || target.lifeMax <= 5 || target.life <= 0) return;
            // 严格低于 40% 才生效（命中前目标当前生命）。
            if (target.life >= target.lifeMax * HealthThreshold) return;

            DamageClass type = modifiers.DamageType;
            if (type == null) return;
            if (!type.CountsAsClass(DamageClass.Magic) && !type.CountsAsClass(DamageClass.Summon)) return;

            modifiers.FinalDamage *= DamageMultiplier;
        }
    }
}
