using Terraria;
using Terraria.ModLoader;

namespace LeagueOfLegendThings.Content.Systems.Equipment.Effects.W0
{
    /// <summary>多兰之盾：3 秒未受伤后，每秒回复 2% 最大生命（吃治疗强度）。</summary>
    public sealed class DoranShieldEffect : EquipmentEffect
    {
        public override string Id => "DoranShield";

        private const int OutOfCombatTicks = 180;
        private const float RegenPerSecond = 0.02f;

        private sealed class RegenState
        {
            public float Buffer;
        }

        public override void PostUpdate(EquipmentPlayer ep, Player player)
        {
            if (player.dead) return;
            RegenState state = ep.GetState<RegenState>("DoranShield.Regen");
            if (ep.TicksSinceHurt < OutOfCombatTicks || player.statLife >= player.statLifeMax2)
            {
                state.Buffer = 0f;
                return;
            }
            state.Buffer += player.statLifeMax2 * RegenPerSecond / 60f;
            if (state.Buffer >= 1f)
            {
                float amount = state.Buffer;
                state.Buffer = 0f;
                EquipmentDamage.Heal(ep, amount);
            }
        }

        public override void OnDeath(EquipmentPlayer ep)
        {
            ep.RemoveState("DoranShield.Regen");
        }

        public override void OnRespawn(EquipmentPlayer ep)
        {
            ep.RemoveState("DoranShield.Regen");
        }
    }
}
