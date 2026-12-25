using System;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace LeagueOfLegendThings.Content.Systems.Equipment.Effects.W2
{
    /// <summary>
    /// 守护天使 · 重生：受到致命伤害时改为复活——恢复 40% 最大生命，并获得 2 秒无敌。
    /// 冷却 180 秒；每场 Boss 战最多触发 1 次：
    /// - 以 Main.npc 中是否存在存活 Boss（EquipmentDamage.IsBoss）判定 Boss 战；
    /// - 进入 Boss 战（无 Boss → 有 Boss 的上升沿）时重置“本场已触发”；
    /// - Boss 战持续期间（含玩家死亡后复活、Boss 仍存活）不会二次触发——严格每场 Boss 战仅 1 次；
    /// - Boss 全灭后回到非 Boss 战状态并重置；离开世界由核心清空运行时状态（OnEnterWorld）。
    /// - 状态不随死亡/复活清除（避免同一场 Boss 战靠送死刷新一次复活）；冷却计时器由核心在
    ///   OnRespawn 时统一清空，因此同场战斗的防重复依赖 UsedInBossFight，而非 180 秒冷却。
    /// 冷却由核心计时器保存（cooldown key），在 180 秒内不再触发；PreKill 返 false 取消本次死亡。
    /// </summary>
    public sealed class GuardianAngelEffect : EquipmentEffect
    {
        public override string Id => "GuardianAngel";

        private const int CooldownTicks = 180 * 60;   // 180s
        private const int InvulnerabilityTicks = 120; // 2s
        private const float ReviveHealthFraction = 0.40f;

        private const string CooldownKey = "GuardianAngel.CD";
        private const string StateKey = "GuardianAngel.State";

        private sealed class RebirthState
        {
            public bool InBossFight;
            public bool UsedInBossFight;
        }

        public override void PostUpdate(EquipmentPlayer ep, Player player)
        {
            if (ep == null) return;

            RebirthState state = ep.GetState<RebirthState>(StateKey);
            bool bossFight = AnyBossAlive();
            if (bossFight)
            {
                if (!state.InBossFight)
                {
                    // 新的一场 Boss 战：重置“本场已触发”标记。
                    state.InBossFight = true;
                    state.UsedInBossFight = false;
                }
            }
            else
            {
                state.InBossFight = false;
                state.UsedInBossFight = false;
            }
        }

        public override bool PreKill(EquipmentPlayer ep, double damage, int hitDirection, bool pvp,
            ref bool playSound, ref bool genGore, ref PlayerDeathReason damageSource)
        {
            if (ep == null || ep.Player == null || ep.Player.dead) return true;
            if (ep.GetCooldown(CooldownKey) > 0) return true;

            Player player = ep.Player;
            RebirthState state = ep.GetState<RebirthState>(StateKey);
            // 在 PreKill 里现查存活 Boss：即便本 tick 的 PostUpdate 尚未运行也能正确识别新 Boss 战。
            bool bossFight = AnyBossAlive();
            if (bossFight)
            {
                if (state.UsedInBossFight) return true;
                state.InBossFight = true;
                state.UsedInBossFight = true;
            }
            else
            {
                state.InBossFight = false;
            }

            // 取消本次死亡：恢复 40% 最大生命 + 2 秒无敌，并写入 180 秒冷却。
            player.statLife = Math.Max(1, (int)(player.statLifeMax2 * ReviveHealthFraction));
            player.immune = true;
            player.immuneNoBlink = true;
            player.immuneTime = InvulnerabilityTicks;
            ep.SetCooldown(CooldownKey, CooldownTicks);
            return false;
        }

        private static bool AnyBossAlive()
        {
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (npc == null || !npc.active || npc.friendly || npc.life <= 0) continue;
                if (EquipmentDamage.IsBoss(npc)) return true;
            }
            return false;
        }
    }
}
