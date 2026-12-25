using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using LeagueOfLegendThings.Content.Projectiles.Equipment.W3;

namespace LeagueOfLegendThings.Content.Systems.Equipment.Effects.W3
{
    /// <summary>
    /// 狂风之力：主动 F（冷却 50 秒）。
    /// 1) 向鼠标方向冲刺至多 300 像素（到达鼠标位置或遇实心方块即停止，不穿墙）；
    /// 2) 发射 3 枚追踪飞弹，每枚追踪 900 像素内当前生命最低的敌人（可重复锁定同一目标），
    ///    造成 60 + 手持武器伤害 40% 的物理伤害（EquipmentDamage.Deal，普通物理、受防御减免、不触发命中链）。
    /// </summary>
    public sealed class GaleforceEffect : EquipmentEffect
    {
        public override string Id => "Galeforce";
        public override int ActiveCooldownTicks => 50 * 60;

        private const float MaxDash = 300f;
        private const float DashStep = 8f;
        private const float TargetRange = 900f;
        private const int MissileCount = 3;
        private const float BaseDamage = 60f;
        private const float WeaponDamagePct = 0.4f;

        public override void UseActive(EquipmentPlayer ep, Player player, Vector2 mouseWorld)
        {
            Vector2 start = player.Center;
            Vector2 aim = mouseWorld - start;
            float aimDist = aim.Length();
            if (aimDist > 1f)
            {
                Vector2 dir = aim / aimDist;
                float maxDash = Math.Min(MaxDash, aimDist);
                Vector2 pos = player.position;
                float traveled = 0f;
                int worldW = Main.maxTilesX * 16;
                int worldH = Main.maxTilesY * 16;
                while (traveled < maxDash)
                {
                    float step = Math.Min(DashStep, maxDash - traveled);
                    Vector2 cand = pos + dir * step;
                    if (cand.X < 8f || cand.Y < 8f || cand.X + player.width > worldW - 8f || cand.Y + player.height > worldH - 8f) break;
                    if (Collision.SolidCollision(cand, player.width, player.height)) break;
                    pos = cand;
                    traveled += step;
                }
                if (traveled > 0f)
                {
                    player.position = pos;
                    player.velocity = Vector2.Zero;
                    player.fallStart = (int)(player.position.Y / 16f);
                    for (float d = 16f; d <= traveled; d += 16f)
                    {
                        Vector2 p = start + dir * d;
                        Vector2 v = -dir * Main.rand.NextFloat(1f, 3f) + Main.rand.NextVector2Circular(1f, 1f);
                        Dust dust = Dust.NewDustPerfect(p, DustID.WhiteTorch, v, 100, default, 1.0f);
                        dust.noGravity = true;
                    }
                }
            }

            Item held = player.HeldItem;
            int heldDamage = held != null && !held.IsAir && held.damage > 0 ? Math.Max(0, player.GetWeaponDamage(held)) : 0;
            float amount = BaseDamage * ep.Profile.ProcScale + WeaponDamagePct * heldDamage;
            Vector2 spawn = player.Center;
            Vector2 fallbackDir = aim.LengthSquared() > 1f ? Vector2.Normalize(aim) : new Vector2(player.direction, 0f);

            for (int m = 0; m < MissileCount; m++)
            {
                NPC target = FindTarget(player.Center, TargetRange);
                if (target == null) break;
                Vector2 to = target.Center - spawn;
                Vector2 vel = to.LengthSquared() > 1f ? Vector2.Normalize(to) * GaleforceMissileProjectile.LaunchSpeed : fallbackDir * GaleforceMissileProjectile.LaunchSpeed;
                EquipmentDamage.SpawnEquipmentProjectile(player, EquipmentDamage.Source(player, "Galeforce"),
                    ModContent.ProjectileType<GaleforceMissileProjectile>(), spawn, vel, 0, 2f,
                    player.whoAmI, target.whoAmI, amount);
            }
        }

        private static NPC FindTarget(Vector2 from, float range)
        {
            NPC best = null;
            float bestLife = float.MaxValue;
            float bestDist = float.MaxValue;
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!EquipmentDamage.IsValidTarget(npc)) continue;
                if (npc.dontTakeDamage) continue;
                float dist = Vector2.Distance(npc.Center, from);
                if (dist > range) continue;
                if (npc.life < bestLife || (npc.life == bestLife && dist < bestDist))
                {
                    best = npc;
                    bestLife = npc.life;
                    bestDist = dist;
                }
            }
            return best;
        }
    }
}
