using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace LeagueOfLegendThings.Content.Systems.Equipment.Effects.W3
{
    /// <summary>
    /// 狂徒铠甲：5 秒未受伤后每秒回复 2% 最大生命；生命低于 50% 时提升为每秒 4%。
    /// 回复走 EquipmentDamage.Heal（吃 healShieldPct / Calamity HealScale）。
    /// </summary>
    public sealed class WarmogsArmorEffect : EquipmentEffect
    {
        public override string Id => "WarmogsArmor";

        private const string StateKey = "WarmogsArmor.Regen";
        private const int OutOfCombatTicks = 5 * 60;
        private const float RegenPerSecond = 0.02f;
        private const float LowHealthRegenPerSecond = 0.04f;
        private const float LowHealthThreshold = 0.5f;

        private sealed class RegenState
        {
            public float Buffer;
        }

        public override void PostUpdate(EquipmentPlayer ep, Player player)
        {
            if (player.dead) return;
            RegenState state = ep.GetState<RegenState>(StateKey);
            if (ep.TicksSinceHurt < OutOfCombatTicks || player.statLife >= player.statLifeMax2)
            {
                state.Buffer = 0f;
                return;
            }

            float rate = player.statLife < player.statLifeMax2 * LowHealthThreshold ? LowHealthRegenPerSecond : RegenPerSecond;
            state.Buffer += player.statLifeMax2 * rate / 60f;
            if (state.Buffer >= 1f)
            {
                float amount = state.Buffer;
                state.Buffer = 0f;
                EquipmentDamage.Heal(ep, amount);
                if (Main.rand.NextBool(4))
                {
                    Vector2 pos = player.Center + Main.rand.NextVector2Circular(18f, 24f);
                    Dust d = Dust.NewDustPerfect(pos, DustID.HealingPlus, new Vector2(0f, -1.2f), 100, default, 0.9f);
                    d.noGravity = true;
                }
            }
        }

        public override void OnDeath(EquipmentPlayer ep)
        {
            ep.RemoveState(StateKey);
        }

        public override void OnRespawn(EquipmentPlayer ep)
        {
            ep.RemoveState(StateKey);
        }
    }
}
