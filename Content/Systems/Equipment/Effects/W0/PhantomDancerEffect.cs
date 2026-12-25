using Terraria;
using Terraria.ModLoader;

namespace LeagueOfLegendThings.Content.Systems.Equipment.Effects.W0
{
    /// <summary>幻影之舞：暴击命中后获得 +10% 移速与 +6% 攻速，持续 2 秒（可刷新，不叠加）。</summary>
    public sealed class PhantomDancerEffect : EquipmentEffect
    {
        public override string Id => "PhantomDancer";

        private const int DurationTicks = 120;
        private const float BonusMoveSpeed = 0.10f;
        private const float BonusAttackSpeed = 0.06f;

        public override void OnHitNPC(EquipmentPlayer ep, NPC target, NPC.HitInfo hit, int damageDone, bool fromProjectile)
        {
            if (!hit.Crit) return;
            ep.SetTimer("PhantomDancer.Speed", DurationTicks);
        }

        public override void UpdateEquips(EquipmentPlayer ep, Player player)
        {
            if (ep.GetTimer("PhantomDancer.Speed") <= 0) return;
            // 触发型加速同样计入装备层移速/攻速上限（剩余额度内生效，不突破 caps）
            float move = ep.ReserveMoveSpeedRoom(BonusMoveSpeed);
            if (move > 0f) player.moveSpeed += move;
            float asPhys = ep.ReserveAttackSpeedRoom(false, BonusAttackSpeed);
            if (asPhys > 0f)
            {
                player.GetAttackSpeed(DamageClass.Melee) += asPhys;
                player.GetAttackSpeed(DamageClass.Ranged) += asPhys;
            }
            float asMag = ep.ReserveAttackSpeedRoom(true, BonusAttackSpeed);
            if (asMag > 0f) player.GetAttackSpeed(DamageClass.Magic) += asMag;
        }
    }
}
