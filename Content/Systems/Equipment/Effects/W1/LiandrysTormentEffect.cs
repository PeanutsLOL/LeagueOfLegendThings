using System.Collections.Generic;
using Terraria;
using Terraria.ModLoader;

namespace LeagueOfLegendThings.Content.Systems.Equipment.Effects.W1
{
    /// <summary>
    /// 兰德里的折磨：魔法伤害命中点燃目标 3 秒，每秒造成目标最大生命 2% 的魔法伤害（每跳上限 60）；
    /// 对 Boss 减半为每秒 1% 最大生命，每跳上限 40。重复命中只刷新持续时间，不叠加。
    /// 灼烧状态按目标 whoAmI 记在 EquipmentPlayer 的 state 中，在 PostUpdate 推进（装备者死亡/复活时清空）。
    /// </summary>
    public sealed class LiandrysTormentEffect : EquipmentEffect
    {
        public override string Id => "LiandrysTorment";

        private const string StateKey = "LiandrysTorment.Burns";
        private const float PctPerTick = 0.02f;
        private const int NormalTickCap = 60;
        private const float BossFactor = 0.5f;
        private const int BossTickCap = 40;
        private const int DurationTicks = 180; // 3s
        private const int TickIntervalTicks = 60; // 1s

        private sealed class Burn
        {
            public int TicksLeft;
            public int NextTick;
        }

        private sealed class BurnState
        {
            public readonly Dictionary<int, Burn> Burns = new();
            public readonly List<int> Finished = new();
        }

        public override void OnHitNPC(EquipmentPlayer ep, NPC target, NPC.HitInfo hit, int damageDone, bool fromProjectile)
        {
            if (!W1HitTypes.IsMagical(hit)) return;
            if (!EquipmentDamage.IsValidTarget(target)) return;

            BurnState state = ep.GetState<BurnState>(StateKey);
            if (state.Burns.TryGetValue(target.whoAmI, out Burn existing))
            {
                existing.TicksLeft = DurationTicks; // 仅刷新持续时间，NextTick 不变
                return;
            }
            state.Burns[target.whoAmI] = new Burn
            {
                TicksLeft = DurationTicks,
                NextTick = TickIntervalTicks,
            };
        }

        public override void PostUpdate(EquipmentPlayer ep, Player player)
        {
            BurnState state = ep.GetState<BurnState>(StateKey);
            if (state.Burns.Count == 0) return;

            state.Finished.Clear();
            foreach (KeyValuePair<int, Burn> kv in state.Burns)
            {
                int index = kv.Key;
                Burn burn = kv.Value;
                if (index < 0 || index >= Main.maxNPCs)
                {
                    state.Finished.Add(index);
                    continue;
                }
                NPC npc = Main.npc[index];
                if (!EquipmentDamage.IsValidTarget(npc))
                {
                    state.Finished.Add(index);
                    continue;
                }

                burn.TicksLeft--;
                burn.NextTick--;
                if (burn.NextTick <= 0)
                {
                    burn.NextTick += TickIntervalTicks;
                    EquipmentDamage.DealPercentHp(
                        ep, npc, PctPerTick, DamageClass.Magic,
                        bossFactor: BossFactor, bossFlatCap: BossTickCap, absoluteCap: NormalTickCap);
                }
                if (burn.TicksLeft <= 0) state.Finished.Add(index);
            }

            for (int i = 0; i < state.Finished.Count; i++)
                state.Burns.Remove(state.Finished[i]);
        }

        public override void OnDeath(EquipmentPlayer ep) => Clear(ep);

        public override void OnRespawn(EquipmentPlayer ep) => Clear(ep);

        private static void Clear(EquipmentPlayer ep)
        {
            ep.GetState<BurnState>(StateKey).Burns.Clear();
        }
    }
}
