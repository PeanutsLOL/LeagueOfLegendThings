using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using LeagueOfLegendThings.Content.Systems.Equipment.Effects.W1;

namespace LeagueOfLegendThings.Content.Systems.Equipment.Effects.W3
{
    /// <summary>
    /// 石像鬼石板甲：主动 F（冷却 60 秒）获得相当于最大生命 28% 的护盾，持续 4 秒。
    /// 护盾量走 EquipmentDamage.ScaleShield（healShieldPct + Calamity ShieldScale），不叠加，仅刷新。
    /// 吸收复用 W1 的共享护盾机制（W1Shield）：ModifyHurt 通过 ModifyHurtInfo 取得本次最终伤害，
    /// OnHurt（扣血前）补回吸收量；多个护盾共享同一“本次剩余伤害”，不会重复吸收；耗尽即被打破。
    /// </summary>
    public sealed class GargoyleStoneplateEffect : EquipmentEffect
    {
        public override string Id => "GargoyleStoneplate";
        public override int ActiveCooldownTicks => 60 * 60;

        private const string ShieldKey = "GargoyleStoneplate.Shield";
        private const string ShieldTimeKey = "GargoyleStoneplate.ShieldTime";
        private const float ShieldPct = 0.28f;
        private const int DurationTicks = 4 * 60;

        public override void UseActive(EquipmentPlayer ep, Player player, Vector2 mouseWorld)
        {
            // 与 W1 护盾共用同一状态类型与吸收池（W1Shield）；只刷新，不叠加
            W1ShieldState shield = ep.GetState<W1ShieldState>(ShieldKey);
            int amount = (int)MathF.Round(EquipmentDamage.ScaleShield(ep, player.statLifeMax2 * ShieldPct));
            if (amount < 1) amount = 1;
            shield.Amount = amount;
            ep.SetTimer(ShieldTimeKey, DurationTicks);

            for (int i = 0; i < 26; i++)
            {
                float angle = MathHelper.TwoPi * i / 26f;
                Vector2 offset = new Vector2(1f, 0f).RotatedBy(angle) * (player.width * 0.9f + 10f);
                Dust d = Dust.NewDustPerfect(player.Center + offset, DustID.GoldCoin, offset * 0.04f, 100, default, 1.0f);
                d.noGravity = true;
            }
        }

        public override void PostUpdate(EquipmentPlayer ep, Player player)
        {
            W1ShieldState shield = ep.GetState<W1ShieldState>(ShieldKey);
            if (ep.GetTimer(ShieldTimeKey) <= 0 && shield.Amount > 0)
                shield.Amount = 0;
        }

        public override void ModifyHurt(EquipmentPlayer ep, ref Player.HurtModifiers modifiers)
        {
            W1ShieldState shield = ep.GetState<W1ShieldState>(ShieldKey);
            if (shield.Amount > 0 && ep.GetTimer(ShieldTimeKey) > 0)
                W1Shield.BeginHit(ep, ref modifiers);
        }

        public override void OnHurt(EquipmentPlayer ep, Player.HurtInfo info)
        {
            if (ep.GetTimer(ShieldTimeKey) <= 0) return;
            W1ShieldState shield = ep.GetState<W1ShieldState>(ShieldKey);
            int before = shield.Amount;
            W1Shield.Absorb(ep, shield, ep.Player);
            if (shield.Amount < before && ep.Player != null)
            {
                for (int i = 0; i < 6; i++)
                {
                    Vector2 offset = Main.rand.NextVector2Circular(26f, 26f);
                    Dust d = Dust.NewDustPerfect(ep.Player.Center + offset, DustID.GoldCoin, offset * 0.08f, 100, default, 0.9f);
                    d.noGravity = true;
                }
            }
            if (shield.Amount <= 0)
            {
                shield.Amount = 0;
                ep.ClearTimer(ShieldTimeKey); // 护盾被打破
            }
        }

        public override void OnDeath(EquipmentPlayer ep)
        {
            W1Shield.Clear(ep, ShieldKey);
            ep.ClearTimer(ShieldTimeKey);
        }

        public override void OnRespawn(EquipmentPlayer ep)
        {
            W1Shield.Clear(ep, ShieldKey);
            ep.ClearTimer(ShieldTimeKey);
        }
    }
}
