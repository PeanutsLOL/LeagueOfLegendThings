using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace LeagueOfLegendThings.Content.Systems.Equipment.Effects.W3
{
    /// <summary>
    /// 黑洞护手：主动 F（冷却 70 秒）在鼠标位置（距玩家最远 500 像素）生成持续 3 秒、半径 180 像素的黑洞。
    /// - 每秒造成：普通敌人 1.5% 最大生命魔法伤害（每跳上限 35，总计上限 420）；
    ///   Boss 0.75%/s（每跳上限 30，总计上限 240），Boss 不被牵引；
    /// - 范围内敌人减速 35%（每 tick 刷新短时减速）；普通敌人被持续牵引向中心；
    /// - 重复施放替换旧黑洞。所有伤害走 EquipmentDamage.Deal（普通魔法伤害、不触发命中链）。
    /// </summary>
    public sealed class BlackHoleGauntletEffect : EquipmentEffect
    {
        public override string Id => "BlackHoleGauntlet";
        public override int ActiveCooldownTicks => 70 * 60;

        private const string StateKey = "BlackHoleGauntlet.Hole";
        private const float MaxCastDistance = 500f;
        private const float Radius = 180f;
        private const int DurationTicks = 3 * 60;
        private const int TickInterval = 60;
        private const float SlowPct = 0.35f;
        private const int SlowRefreshTicks = 20;
        private const float NormalPctPerSecond = 0.015f;
        private const float BossPctPerSecond = 0.0075f;
        private const int NormalTickCap = 35;
        private const int BossTickCap = 30;
        private const int NormalTotalCap = 420;
        private const int BossTotalCap = 240;

        private sealed class HoleState
        {
            public bool Active;
            public Vector2 Center;
            public int Timer;
            public int TickTimer;
            public int TotalNormal;
            public int TotalBoss;
        }

        public override void UseActive(EquipmentPlayer ep, Player player, Vector2 mouseWorld)
        {
            Vector2 origin = player.Center;
            Vector2 delta = mouseWorld - origin;
            float dist = delta.Length();
            Vector2 center;
            if (dist > MaxCastDistance && dist > 0.01f)
                center = origin + delta / dist * MaxCastDistance;
            else
                center = mouseWorld;

            float maxX = Main.maxTilesX * 16f - 24f;
            float maxY = Main.maxTilesY * 16f - 24f;
            center.X = Math.Clamp(center.X, 24f, Math.Max(24f, maxX));
            center.Y = Math.Clamp(center.Y, 24f, Math.Max(24f, maxY));

            HoleState state = ep.GetState<HoleState>(StateKey);
            state.Active = true; // 替换旧黑洞
            state.Center = center;
            state.Timer = DurationTicks;
            state.TickTimer = TickInterval;
            state.TotalNormal = 0;
            state.TotalBoss = 0;

            for (int i = 0; i < 40; i++)
            {
                float angle = MathHelper.TwoPi * i / 40f;
                Vector2 offset = new Vector2(1f, 0f).RotatedBy(angle) * Radius;
                Dust d = Dust.NewDustPerfect(center + offset, DustID.Shadowflame, -offset * 0.06f, 100, default, 1.2f);
                d.noGravity = true;
            }
        }

        public override void PostUpdate(EquipmentPlayer ep, Player player)
        {
            HoleState state = ep.GetState<HoleState>(StateKey);
            if (!state.Active) return;
            if (player.dead)
            {
                state.Active = false;
                return;
            }

            Vector2 center = state.Center;

            // 持续减速与牵引（每 tick 刷新 20 tick 减速；离开范围后约 0.33 秒失效）
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!EquipmentDamage.IsValidTarget(npc) || npc.dontTakeDamage) continue;
                Vector2 toCenter = center - npc.Center;
                float d = toCenter.Length();
                if (d > Radius + npc.width * 0.25f) continue;
                EquipmentGlobalNPC.ApplySlow(npc, SlowPct, SlowRefreshTicks, 1f);
                if (!EquipmentDamage.IsBoss(npc) && d > 24f)
                {
                    float pull = Math.Min(2.2f, d * 0.12f);
                    npc.Center += toCenter / d * pull;
                }
            }

            // 环境粒子
            if (Main.rand.NextBool(2))
            {
                float angle = Main.rand.NextFloat(MathHelper.TwoPi);
                float r = Main.rand.NextFloat(24f, Radius);
                Vector2 offset = new Vector2(1f, 0f).RotatedBy(angle) * r;
                Dust d = Dust.NewDustPerfect(center + offset, DustID.PurpleCrystalShard, -offset * 0.035f, 100, default, 0.9f);
                d.noGravity = true;
            }

            // 每秒伤害一次，共 3 次
            state.Timer--;
            state.TickTimer--;
            if (state.TickTimer <= 0)
            {
                state.TickTimer = TickInterval;
                TickDamage(ep, state);
            }
            if (state.Timer <= 0) state.Active = false;
        }

        private static void TickDamage(EquipmentPlayer ep, HoleState state)
        {
            Vector2 center = state.Center;
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!EquipmentDamage.IsValidTarget(npc) || npc.dontTakeDamage) continue;
                if (Vector2.Distance(npc.Center, center) > Radius + npc.width * 0.25f) continue;

                bool boss = EquipmentDamage.IsBoss(npc);
                // Calamity profile 下百分比伤害使用相对上限（每次 ≤0.75% 最大生命，Boss ×0.65），
                // 不再叠加固定的 420/240 总上限，否则会架空相对上限（§6.9.3）。
                int remaining = ep.Profile.IsCalamity
                    ? int.MaxValue
                    : (boss ? BossTotalCap - state.TotalBoss : NormalTotalCap - state.TotalNormal);
                if (remaining <= 0) continue;
                float pct = boss ? BossPctPerSecond : NormalPctPerSecond;
                int tickCap = boss ? BossTickCap : NormalTickCap;
                float raw = EquipmentDamage.ComputePercentHpAmount(ep, npc, pct, 1f, tickCap, tickCap);
                if (raw <= 0f) continue;
                float amount = Math.Min(raw, remaining);
                int dealt = EquipmentDamage.Deal(ep, npc, amount, DamageClass.Magic);
                if (dealt <= 0) continue;
                if (boss) state.TotalBoss += dealt;
                else state.TotalNormal += dealt;

                for (int k = 0; k < 6; k++)
                {
                    Vector2 off = Main.rand.NextVector2Circular(npc.width * 0.4f, npc.height * 0.4f);
                    Dust d = Dust.NewDustPerfect(npc.Center + off, DustID.PurpleCrystalShard, -off * 0.05f, 100, default, 1.0f);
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
