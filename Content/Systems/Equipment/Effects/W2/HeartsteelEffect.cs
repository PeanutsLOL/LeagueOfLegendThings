using System;
using Terraria;
using Terraria.ModLoader;

namespace LeagueOfLegendThings.Content.Systems.Equipment.Effects.W2
{
    /// <summary>
    /// 心之钢 · 巨像消耗：
    /// - 对同一目标连续武器命中叠 1 层（每 0.5 秒至多 1 层，最多 3 层）；第 3 层触发并清零层数；
    /// - 触发：额外造成 70 + 6% 最大生命的物理伤害（固定 70 按 Calamity ProcScale 放大；6% 随最大生命自然缩放），
    ///   并获得 +6 最大生命（本场累计，上限 60 × StackCapScale：Vanilla +60 / Calamity +81）；
    /// - 切换目标、3 秒未命中同一目标、目标死亡/消失时清空层数；死亡或离开世界时清空层数与生命加成；
    /// - 仅在武器命中链（OnHitNPC，核心已过滤装备 proc/召唤物/增幅器飞弹）触发；Boss 同效。
    /// 数值：Vanilla local 180 + 被动上限 60 = 240 ≤ 250 HP cap。
    /// </summary>
    public sealed class HeartsteelEffect : EquipmentEffect
    {
        public override string Id => "Heartsteel";

        private const int MaxStacks = 3;
        private const int StackIcdTicks = 30;      // 0.5s
        private const int TargetResetTicks = 180;  // 3s
        private const float FixedDamage = 70f;
        private const float MaxLifeDamageRatio = 0.06f;
        private const int BonusLifePerTrigger = 6;
        private const int BonusLifeCap = 60;

        private const string StateKey = "Heartsteel.State";
        private const string StackIcdKey = "Heartsteel.StackIcd";
        private const string TargetTimerKey = "Heartsteel.TargetTimer";

        private sealed class ConsumptionState
        {
            public int TargetWhoAmI = -1;
            public int TargetType = -1;
            public int Stacks;
            public int BonusLife;
        }

        public override void UpdateEquips(EquipmentPlayer ep, Player player)
        {
            if (ep == null || player == null || player.dead) return;
            ConsumptionState state = ep.GetState<ConsumptionState>(StateKey);

            // 目标已死亡/消失：清空层数（避免把“幽灵层数”带到占同一槽位的新敌人）。
            if (state.TargetWhoAmI >= 0 && !IsTrackedTargetAlive(state))
                ResetStacks(ep, state);

            // 本场累计的最大生命加成：在核心原生属性注入之后追加；死亡/离开世界时由 Clear 清空。
            // profile 热切换（Calamity → Vanilla）时把已累计加成 clamp 到当前上限（§6.9.5.9）。
            int cap = Math.Max(1, (int)MathF.Round(BonusLifeCap * ep.Profile.StackCapScale));
            if (state.BonusLife > cap) state.BonusLife = cap;
            if (state.BonusLife > 0)
            {
                player.statLifeMax2 += state.BonusLife;
                if (player.statLife > player.statLifeMax2) player.statLife = player.statLifeMax2;
            }
        }

        public override void OnHitNPC(EquipmentPlayer ep, NPC target, NPC.HitInfo hit, int damageDone, bool fromProjectile)
        {
            if (ep == null || target == null || !target.active || target.friendly || target.lifeMax <= 5) return;
            Player player = ep.Player;
            if (player == null || player.dead) return;

            ConsumptionState state = ep.GetState<ConsumptionState>(StateKey);
            bool sameTarget = state.TargetWhoAmI == target.whoAmI && state.TargetType == target.type;
            bool windowExpired = ep.GetTimer(TargetTimerKey) <= 0;
            if (!sameTarget || windowExpired)
            {
                state.TargetWhoAmI = target.whoAmI;
                state.TargetType = target.type;
                state.Stacks = 0;
            }

            // 同一目标每 0.5 秒至多叠 1 层；每次有效武器命中都刷新 3 秒“连续命中”窗口。
            if (ep.GetTimer(StackIcdKey) <= 0)
            {
                state.Stacks = Math.Min(MaxStacks, state.Stacks + 1);
                ep.SetTimer(StackIcdKey, StackIcdTicks);
            }
            ep.SetTimer(TargetTimerKey, TargetResetTicks);

            if (state.Stacks < MaxStacks) return;

            // 第 3 层：触发并清零层数（目标即使被这一击击杀也照常结算增益）。
            state.Stacks = 0;
            Trigger(ep, player, target, state);
        }

        public override void PostUpdate(EquipmentPlayer ep, Player player)
        {
            if (ep == null) return;
            ConsumptionState state = ep.GetState<ConsumptionState>(StateKey);
            if (state.Stacks > 0 && ep.GetTimer(TargetTimerKey) <= 0)
                ResetStacks(ep, state);
        }

        public override void OnDeath(EquipmentPlayer ep)
        {
            Clear(ep);
        }

        public override void OnRespawn(EquipmentPlayer ep)
        {
            Clear(ep);
        }

        private static void Trigger(EquipmentPlayer ep, Player player, NPC target, ConsumptionState state)
        {
            // 普通物理伤害：EquipmentDamage.Deal 独立结算（受防御减免，不触发其他装备/增幅器/符文命中链）。
            float amount = FixedDamage * ep.Profile.ProcScale + player.statLifeMax2 * MaxLifeDamageRatio;
            EquipmentDamage.Deal(ep, target, amount, DamageClass.Default);

            int cap = Math.Max(1, (int)MathF.Round(BonusLifeCap * ep.Profile.StackCapScale));
            if (state.BonusLife >= cap) return;

            int before = state.BonusLife;
            state.BonusLife = Math.Min(cap, before + BonusLifePerTrigger);
            int gained = state.BonusLife - before;
            if (gained > 0 && !player.dead)
            {
                // 下一帧 UpdateEquips 才把新增上限计入 statLifeMax2；这里同步补回等量当前生命。
                int newMax = player.statLifeMax2 + gained;
                player.statLife = Math.Min(newMax, player.statLife + gained);
            }
        }

        private static bool IsTrackedTargetAlive(ConsumptionState state)
        {
            if (state == null || state.TargetWhoAmI < 0 || state.TargetWhoAmI >= Main.maxNPCs) return false;
            NPC npc = Main.npc[state.TargetWhoAmI];
            return npc != null && npc.active && !npc.friendly && npc.type == state.TargetType && npc.life > 0;
        }

        private static void ResetStacks(EquipmentPlayer ep, ConsumptionState state)
        {
            state.Stacks = 0;
            state.TargetWhoAmI = -1;
            state.TargetType = -1;
            ep.ClearTimer(TargetTimerKey);
        }

        private static void Clear(EquipmentPlayer ep)
        {
            if (ep == null) return;
            ep.RemoveState(StateKey);
            ep.ClearTimer(StackIcdKey);
            ep.ClearTimer(TargetTimerKey);
        }
    }
}
