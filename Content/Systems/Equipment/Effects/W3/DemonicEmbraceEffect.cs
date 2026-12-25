using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace LeagueOfLegendThings.Content.Systems.Equipment.Effects.W3
{
    /// <summary>
    /// 恶魔之拥：你的魔法伤害命中敌人时点燃其 3 秒（180 tick），每秒造成目标最大生命 1.5% 的魔法伤害
    /// （每跳上限 35；Boss 0.75%/s、每跳上限 25），重复命中只刷新持续时间不叠加。
    /// 只要场上存在你点燃的敌人，获得 +8 防御。灼烧走 EquipmentDamage.DealPercentHp（普通魔法伤害）。
    /// </summary>
    public sealed class DemonicEmbraceEffect : EquipmentEffect
    {
        public override string Id => "DemonicEmbrace";

        private const string StateKey = "DemonicEmbrace.Burn";
        private const int BurnDurationTicks = 3 * 60;
        private const int TickInterval = 60;
        private const float BurnPctPerSecond = 0.015f;
        private const float BossFactor = 0.5f;
        private const int NormalTickCap = 35;
        private const int BossTickCap = 25;
        private const int DefenseWhileBurning = 8;

        private sealed class BurnInfo
        {
            public int NpcType;
            public int Timer;
            public int TickTimer;
        }

        private sealed class BurnState
        {
            public readonly Dictionary<int, BurnInfo> Burns = new();
            public readonly List<int> Expired = new();
        }

        public override void OnHitNPC(EquipmentPlayer ep, NPC target, NPC.HitInfo hit, int damageDone, bool fromProjectile)
        {
            if (target == null || !EquipmentDamage.IsValidTarget(target)) return;
            // 与 W1 的魔法/召唤分类一致：Magic、Summon、MagicSummonHybrid、鞭子（SummonMeleeSpeed）均视为“魔法伤害”
            DamageClass dt = hit.DamageType ?? DamageClass.Default;
            bool magical = dt.CountsAsClass(DamageClass.Magic)
                || dt.CountsAsClass(DamageClass.Summon)
                || dt.CountsAsClass(DamageClass.MagicSummonHybrid)
                || dt.CountsAsClass(DamageClass.SummonMeleeSpeed);
            if (!magical) return;

            BurnState state = ep.GetState<BurnState>(StateKey);
            if (state.Burns.TryGetValue(target.whoAmI, out BurnInfo info) && info.NpcType == target.type && info.Timer > 0)
            {
                info.Timer = BurnDurationTicks; // 只刷新持续时间
            }
            else
            {
                state.Burns[target.whoAmI] = new BurnInfo
                {
                    NpcType = target.type,
                    Timer = BurnDurationTicks,
                    TickTimer = TickInterval
                };
            }
        }

        public override void UpdateEquips(EquipmentPlayer ep, Player player)
        {
            BurnState state = ep.GetState<BurnState>(StateKey);
            if (state.Burns.Count == 0) return;
            foreach (KeyValuePair<int, BurnInfo> kv in state.Burns)
            {
                int idx = kv.Key;
                if (idx < 0 || idx >= Main.maxNPCs) continue;
                NPC npc = Main.npc[idx];
                if (npc != null && npc.active && npc.life > 0 && !npc.friendly && npc.type == kv.Value.NpcType && kv.Value.Timer > 0)
                {
                    // 与 Atma 等效果共享剩余防御上限（不突破装备层 CapDefense）
                    int def = ep.ReserveDefenseRoom(DefenseWhileBurning);
                    if (def > 0) player.statDefense += def;
                    return;
                }
            }
        }

        public override void PostUpdate(EquipmentPlayer ep, Player player)
        {
            BurnState state = ep.GetState<BurnState>(StateKey);
            if (state.Burns.Count == 0) return;
            state.Expired.Clear();

            foreach (KeyValuePair<int, BurnInfo> kv in state.Burns)
            {
                int idx = kv.Key;
                BurnInfo info = kv.Value;
                NPC npc = idx >= 0 && idx < Main.maxNPCs ? Main.npc[idx] : null;
                if (npc == null || !npc.active || npc.life <= 0 || npc.friendly || npc.type != info.NpcType || info.Timer <= 0)
                {
                    state.Expired.Add(idx);
                    continue;
                }

                info.TickTimer--;
                info.Timer--;
                if (info.TickTimer <= 0)
                {
                    info.TickTimer = TickInterval;
                    // 普通：1.5%/s 上限 35；Boss：0.75%/s（×0.5）上限 25；普通魔法伤害
                    EquipmentDamage.DealPercentHp(ep, npc, BurnPctPerSecond, DamageClass.Magic,
                        bossFactor: BossFactor, bossFlatCap: BossTickCap, absoluteCap: NormalTickCap);
                    for (int k = 0; k < 3; k++)
                    {
                        Vector2 off = Main.rand.NextVector2Circular(npc.width * 0.4f, npc.height * 0.4f);
                        Dust d = Dust.NewDustPerfect(npc.Center + off, DustID.Shadowflame, Main.rand.NextVector2Circular(1.8f, 1.8f), 100, default, 1.0f);
                        d.noGravity = true;
                    }
                    if (npc.life <= 0)
                    {
                        state.Expired.Add(idx);
                        continue;
                    }
                }
                if (info.Timer <= 0) state.Expired.Add(idx);
            }

            for (int i = 0; i < state.Expired.Count; i++) state.Burns.Remove(state.Expired[i]);
            state.Expired.Clear();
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
