using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace LeagueOfLegendThings.Content.Systems.Equipment.Effects.W3
{
    /// <summary>
    /// 厌恨锁链：自动标记 2400 像素内的 Boss；没有 Boss 时标记 900 像素内最近的敌人。
    /// - 宿敌直接攻击你时伤害 -18%（通过 EquipmentGlobalNPC.ApplyChill，每 tick 刷新 2 tick；Boss 同样 18%）；
    /// - 你命中宿敌（含其 Boss 分段）时伤害 +10%；
    /// - 目标死亡或离开范围（Boss 2400 / 普通 1600 像素）后自动改标；Boss 出现时优先改标 Boss。
    /// </summary>
    public sealed class AnathemaChainsEffect : EquipmentEffect
    {
        public override string Id => "AnathemaChains";

        private const string StateKey = "AnathemaChains.Mark";
        private const float BossMarkRange = 2400f;
        private const float BossKeepRange = 2400f;
        private const float EnemyMarkRange = 900f;
        private const float EnemyKeepRange = 1600f;
        private const float DirectDamageReductionPct = 0.18f;
        private const float DamageAmp = 1.10f;
        private const int ChillTicks = 2;

        private sealed class MarkState
        {
            public int MarkedWhoAmI = -1;
            public int MarkedType = -1;
        }

        public override void PostUpdate(EquipmentPlayer ep, Player player)
        {
            if (player.dead) return;
            MarkState state = ep.GetState<MarkState>(StateKey);
            NPC current = GetMarked(state);
            bool keep = false;
            if (current != null)
            {
                float dist = Vector2.Distance(current.Center, player.Center);
                bool boss = EquipmentDamage.IsBoss(current);
                if (boss)
                {
                    keep = dist <= BossKeepRange;
                }
                else
                {
                    // 没有 Boss 时保留；一旦 Boss 进入 2400 像素则改标 Boss
                    keep = dist <= EnemyKeepRange && FindBoss(player.Center, BossMarkRange) == null;
                }
            }
            if (!keep)
            {
                NPC chosen = FindBoss(player.Center, BossMarkRange);
                if (chosen == null) chosen = FindNearestEnemy(player.Center, EnemyMarkRange);
                state.MarkedWhoAmI = chosen != null ? chosen.whoAmI : -1;
                state.MarkedType = chosen != null ? chosen.type : -1;
                current = chosen;
            }
            if (current == null) return;

            // 宿敌的直接攻击伤害 -18%：bossMultiplier=1 保证 Boss 也是 18%
            EquipmentGlobalNPC.ApplyChill(current, DirectDamageReductionPct, ChillTicks, 1f);
        }

        public override void ModifyHitNPC(EquipmentPlayer ep, NPC target, ref NPC.HitModifiers modifiers, bool fromProjectile)
        {
            if (target == null || !target.active) return;
            MarkState state = ep.GetState<MarkState>(StateKey);
            int marked = state.MarkedWhoAmI;
            if (marked < 0) return;
            if (target.whoAmI == marked || (target.realLife >= 0 && target.realLife == marked))
                modifiers.FinalDamage *= DamageAmp;
        }

        public override void OnDeath(EquipmentPlayer ep)
        {
            ep.RemoveState(StateKey);
        }

        public override void OnRespawn(EquipmentPlayer ep)
        {
            ep.RemoveState(StateKey);
        }

        private static NPC GetMarked(MarkState state)
        {
            if (state.MarkedWhoAmI < 0 || state.MarkedWhoAmI >= Main.maxNPCs) return null;
            NPC npc = Main.npc[state.MarkedWhoAmI];
            if (npc == null || !npc.active || npc.life <= 0 || npc.friendly || npc.lifeMax <= 5 || npc.type != state.MarkedType) return null;
            return npc;
        }

        private static NPC FindBoss(Vector2 center, float range)
        {
            NPC best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!EquipmentDamage.IsValidTarget(npc) || !EquipmentDamage.IsBoss(npc)) continue;
                // 多段 Boss 只标记头部/本体（realLife 指向自身的段），避免标记到躯干
                if (npc.realLife >= 0 && npc.realLife != npc.whoAmI) continue;
                float d = Vector2.Distance(npc.Center, center);
                if (d > range || d >= bestDist) continue;
                best = npc;
                bestDist = d;
            }
            return best;
        }

        private static NPC FindNearestEnemy(Vector2 center, float range)
        {
            NPC best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!EquipmentDamage.IsValidTarget(npc)) continue;
                if (EquipmentDamage.IsBoss(npc)) continue;
                if (npc.realLife >= 0 && npc.realLife != npc.whoAmI) continue;
                float d = Vector2.Distance(npc.Center, center);
                if (d > range || d >= bestDist) continue;
                best = npc;
                bestDist = d;
            }
            return best;
        }
    }
}
