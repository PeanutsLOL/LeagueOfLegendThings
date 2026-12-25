using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace LeagueOfLegendThings.Content.Systems.Equipment.Effects.W2
{
    /// <summary>
    /// 中娅沙漏：主动（F）进入 2.5 秒金身——无法行动、免疫一切伤害；
    /// 金身结束后 1.5 秒内受到的伤害降低 30%。
    /// - 主动冷却 90 秒由核心结算（受技能急速与 Calamity 冷却缩放影响）；死亡/受控由核心拦截。
    /// - 金身期间：Player.immune + immuneNoBlink + immuneTime、noItems、SetCCed()、清空移动/使用/跳跃/钩爪/坐骑等控制轴，
    ///   并把速度压 0；ModifyHurt 中额外把该帧伤害压 0 作为兜底。
    /// - 金身结束当 tick 写入 1.5 秒的 Grace 计时，ModifyHurt 中 FinalDamage ×0.70。
    /// - 死亡/复活时清除 Stasis/Grace 与状态，避免卡无敌或残留减伤。
    /// 注意：安装的 tModLoader 1.4.4.9 中 Player.CCed 为只读属性，标记受控用 Player.SetCCed()（逐帧调用，每帧重置）。
    /// </summary>
    public sealed class ZhonyasHourglassEffect : EquipmentEffect
    {
        public override string Id => "ZhonyasHourglass";

        private const int StasisTicks = 150;          // 2.5s
        private const int GraceTicks = 90;            // 1.5s
        private const float GraceDamageMultiplier = 0.30f; // 金身结束后 1.5s 内减伤 30%
        private const int CooldownTicks = 90 * 60;    // 90s

        private const string StasisKey = "Zhonya.Stasis";
        private const string GraceKey = "Zhonya.Grace";
        private const string StateKey = "Zhonya.State";

        private sealed class ZhonyaState
        {
            public bool WasStasis;
        }

        public override int ActiveCooldownTicks => 90 * 60;

        public override bool CanUseActive(EquipmentPlayer ep, Player player)
        {
            if (ep == null || player == null || player.dead) return false;
            // 金身期间不可重复开启（核心另会检查 Player.dead / Player.CCed）。
            if (ep.GetTimer(StasisKey) > 0) return false;
            return true;
        }

        public override void UseActive(EquipmentPlayer ep, Player player, Vector2 mouseWorld)
        {
            if (ep == null || player == null) return;
            ep.SetTimer(StasisKey, StasisTicks);
            ep.ClearTimer(GraceKey);
            ep.GetState<ZhonyaState>(StateKey).WasStasis = true;
            ApplyStasis(player);
        }

        public override void UpdateEquips(EquipmentPlayer ep, Player player)
        {
            if (ep == null || player == null || player.dead) return;
            if (ep.GetTimer(StasisKey) > 0) ApplyStasis(player);
        }

        public override void PostUpdate(EquipmentPlayer ep, Player player)
        {
            if (ep == null || player == null || player.dead) return;

            ZhonyaState state = ep.GetState<ZhonyaState>(StateKey);
            if (ep.GetTimer(StasisKey) > 0)
            {
                ApplyStasis(player);
                state.WasStasis = true;
                return;
            }

            if (!state.WasStasis) return;
            state.WasStasis = false;
            // 金身结束（核心已在本 tick 的 PostUpdate 中推进并移除了 Stasis 计时）：开启 1.5 秒宽容减伤。
            ep.SetTimer(GraceKey, GraceTicks);
        }

        public override void ModifyHurt(EquipmentPlayer ep, ref Player.HurtModifiers modifiers)
        {
            if (ep == null) return;
            if (ep.GetTimer(StasisKey) > 0)
            {
                // 兜底：金身期间任何仍进入 Hurt 流程的伤害归零（正常路径下 Player.immune 已拦截）。
                modifiers.FinalDamage *= 0f;
                return;
            }
            if (ep.GetTimer(GraceKey) > 0)
                modifiers.FinalDamage *= 1f - GraceDamageMultiplier;
        }

        public override void OnDeath(EquipmentPlayer ep)
        {
            Clear(ep);
        }

        public override void OnRespawn(EquipmentPlayer ep)
        {
            Clear(ep);
        }

        private static void Clear(EquipmentPlayer ep)
        {
            if (ep == null) return;
            ep.ClearTimer(StasisKey);
            ep.ClearTimer(GraceKey);
            ep.RemoveState(StateKey);
        }

        private static void ApplyStasis(Player player)
        {
            if (player == null || player.dead) return;

            // 免疫 + 锁住行动 / 物品 / 控制轴；逐帧写入以对抗每帧重置。
            player.immune = true;
            player.immuneNoBlink = true;
            player.immuneTime = Math.Max(player.immuneTime, 2);
            player.noItems = true;
            player.SetCCed();
            player.controlUseItem = false;
            player.controlUseTile = false;
            player.controlThrow = false;
            player.controlJump = false;
            player.controlLeft = false;
            player.controlRight = false;
            player.controlUp = false;
            player.controlDown = false;
            player.controlHook = false;
            player.controlMount = false;
            player.controlQuickHeal = false;
            player.controlQuickMana = false;
            player.controlTorch = false;
            player.controlSmart = false;
            player.velocity = Vector2.Zero;
        }
    }
}
