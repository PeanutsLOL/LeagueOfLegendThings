using Terraria;
using Terraria.ModLoader;

namespace LeagueOfLegendThings.Content.Systems.Equipment.Effects.W3
{
    /// <summary>
    /// 破碎王后之冕：受到伤害时触发——当次伤害及随后 1.5 秒（90 tick）内所受伤害降低 55%，
    /// 内置冷却 28 秒（1680 tick）。脱战不重置冷却。
    /// 触发判定：窗口期已开启，或冷却就绪。窗口与冷却在触发受击的 PostHurt 中写入。
    /// </summary>
    public sealed class CrownOfTheShatteredQueenEffect : EquipmentEffect
    {
        public override string Id => "CrownOfTheShatteredQueen";

        private const string StateKey = "CrownOfTheShatteredQueen.Trigger";
        private const string WindowTimerKey = "Crown.Window";
        private const string CooldownKey = "Crown.CD";
        private const float DamageReduction = 0.55f;
        private const int WindowTicks = 90;
        private const int CooldownTicks = 28 * 60;

        private sealed class CrownState
        {
            public bool Pending;
        }

        public override void ModifyHurt(EquipmentPlayer ep, ref Player.HurtModifiers modifiers)
        {
            CrownState state = ep.GetState<CrownState>(StateKey);
            bool inWindow = ep.GetTimer(WindowTimerKey) > 0;
            bool ready = ep.CooldownReady(CooldownKey);
            if (inWindow || ready)
            {
                modifiers.FinalDamage *= 1f - DamageReduction;
                state.Pending = true;
            }
        }

        public override void PostHurt(EquipmentPlayer ep, Player.HurtInfo info)
        {
            CrownState state = ep.GetState<CrownState>(StateKey);
            if (!state.Pending) return;
            state.Pending = false;
            // 仅触发这次减伤的受击开启窗口与冷却；窗口内/CD 中的受击不会重置
            if (ep.CooldownReady(CooldownKey))
            {
                ep.SetTimer(WindowTimerKey, WindowTicks);
                ep.SetCooldown(CooldownKey, CooldownTicks);
            }
        }

        public override void OnDeath(EquipmentPlayer ep)
        {
            ep.RemoveState(StateKey);
            ep.ClearTimer(WindowTimerKey);
            ep.ClearTimer(CooldownKey);
        }

        public override void OnRespawn(EquipmentPlayer ep)
        {
            ep.RemoveState(StateKey);
        }
    }
}
