using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace LeagueOfLegendThings.Content.Systems.Equipment.Effects.W3
{
    /// <summary>
    /// 永霜：主动 F（冷却 50 秒）向前方 520 像素、70° 锥形喷出寒霜。
    /// - 普通敌人：ApplyFreeze 1.25 秒（75 tick）+ 35% 减速（195 tick，冻结结束后仍余 2 秒）；
    /// - Boss：不冻结，改为 35% 减速 2.5 秒（150 tick）+ 易伤 10% 2.5 秒（ApplyVulnerable）。
    /// </summary>
    public sealed class EverfrostEffect : EquipmentEffect
    {
        public override string Id => "Everfrost";
        public override int ActiveCooldownTicks => 50 * 60;

        private const float Range = 520f;
        private const float HalfAngleDeg = 35f;
        private const int FreezeTicks = 75;
        private const int SlowTicksAfterFreeze = 120;
        private const int BossTicks = 150;
        private const float SlowPct = 0.35f;
        private const float VulnerablePct = 0.10f;

        public override void UseActive(EquipmentPlayer ep, Player player, Vector2 mouseWorld)
        {
            Vector2 origin = player.Center;
            Vector2 aim = mouseWorld - origin;
            if (aim.LengthSquared() < 1f) aim = new Vector2(player.direction, 0f);
            aim = Vector2.Normalize(aim);
            float cosHalf = MathF.Cos(MathHelper.ToRadians(HalfAngleDeg));

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!EquipmentDamage.IsValidTarget(npc) || npc.dontTakeDamage) continue;
                Vector2 to = npc.Center - origin;
                float dist = to.Length();
                if (dist > Range + npc.width * 0.25f) continue;
                // 贴脸/体型覆盖时不做角度淘汰，否则按中心方向夹角判断 70° 锥形
                if (dist > npc.width * 0.5f + 20f && dist > 1f)
                {
                    Vector2 dirTo = to / dist;
                    if (Vector2.Dot(dirTo, aim) < cosHalf) continue;
                }

                if (EquipmentDamage.IsBoss(npc))
                {
                    EquipmentGlobalNPC.ApplySlow(npc, SlowPct, BossTicks, 1f);
                    EquipmentGlobalNPC.ApplyVulnerable(npc, VulnerablePct, BossTicks);
                }
                else
                {
                    EquipmentGlobalNPC.ApplyFreeze(npc, FreezeTicks);
                    EquipmentGlobalNPC.ApplySlow(npc, SlowPct, FreezeTicks + SlowTicksAfterFreeze, 1f);
                }

                for (int k = 0; k < 8; k++)
                {
                    Vector2 off = Main.rand.NextVector2Circular(npc.width * 0.4f, npc.height * 0.4f);
                    Dust d = Dust.NewDustPerfect(npc.Center + off, DustID.Flare_Blue, Main.rand.NextVector2Circular(3f, 3f), 100, default, 1.2f);
                    d.noGravity = true;
                }
            }

            // 锥形寒气视觉
            for (int i = 0; i < 36; i++)
            {
                float t = i / 35f;
                float angle = MathHelper.Lerp(-HalfAngleDeg, HalfAngleDeg, t);
                Vector2 dir = aim.RotatedBy(MathHelper.ToRadians(angle));
                for (int k = 0; k < 5; k++)
                {
                    float d = Range * Main.rand.NextFloat(0.2f, 1f);
                    Vector2 pos = origin + dir * d + Main.rand.NextVector2Circular(10f, 10f);
                    Dust dust = Dust.NewDustPerfect(pos, k == 0 ? DustID.WhiteTorch : DustID.Flare_Blue, dir * Main.rand.NextFloat(2f, 5f), 100, default, 1.0f);
                    dust.noGravity = true;
                }
            }
        }
    }
}
