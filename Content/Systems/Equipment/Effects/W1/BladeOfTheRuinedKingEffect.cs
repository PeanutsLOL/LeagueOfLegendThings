using Terraria;
using Terraria.ModLoader;

namespace LeagueOfLegendThings.Content.Systems.Equipment.Effects.W1
{
    /// <summary>
    /// 破败王者之刃：武器命中额外造成目标当前生命 4% 的物理伤害，每次至多 60 点；
    /// 对 Boss 伤害与上限减半（2% / 30）。Calamity profile 下走核心的相对上限。
    /// </summary>
    public sealed class BladeOfTheRuinedKingEffect : EquipmentEffect
    {
        public override string Id => "BladeOfTheRuinedKing";

        private const float CurrentLifePct = 0.04f;
        private const int NormalCap = 60;
        private const float BossFactor = 0.5f;
        private const int BossCap = 30;

        public override void OnHitNPC(EquipmentPlayer ep, NPC target, NPC.HitInfo hit, int damageDone, bool fromProjectile)
        {
            // 灾厄 profile：百分比生命伤害使用相对上限，必须配合内置冷却（0.5s）避免高频命中的 Boss 百分比膨胀（§6.9.3）。
            if (ep.Profile.IsCalamity)
            {
                if (ep.GetCooldown("BladeOfTheRuinedKing.CalamityIcd") > 0) return;
                ep.SetCooldown("BladeOfTheRuinedKing.CalamityIcd", 30);
            }
            EquipmentDamage.DealCurrentLifePercent(
                ep, target, CurrentLifePct, DamageClass.Melee,
                absoluteCap: NormalCap, bossFactor: BossFactor, bossCap: BossCap);
        }
    }
}
