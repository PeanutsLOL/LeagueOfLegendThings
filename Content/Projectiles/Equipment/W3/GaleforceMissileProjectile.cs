using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using LeagueOfLegendThings.Content.Systems.Equipment;

namespace LeagueOfLegendThings.Content.Projectiles.Equipment.W3
{
    /// <summary>
    /// 狂风之力追踪飞弹：纯视觉/引导弹（friendly=false，不参与自动命中与无敌帧），
    /// 追踪目标并在接近时通过 EquipmentDamage.Deal 结算物理 proc 伤害（不吃武器暴击，不进入命中链）。
    /// ai[0] = 目标 whoAmI；ai[1] = 伤害；owner = 玩家。
    /// </summary>
    public sealed class GaleforceMissileProjectile : EquipmentProjectile
    {
        public const float LaunchSpeed = 12f;
        private const float Speed = 12f;
        private const float RetargetRange = 900f;

        public override string Texture => "LeagueOfLegendThings/Content/Projectiles/CriticalMissileProjectile";

        public override void SetDefaults()
        {
            Projectile.width = 12;
            Projectile.height = 12;
            Projectile.friendly = false;
            Projectile.hostile = false;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.penetrate = -1;
            Projectile.timeLeft = 150;
            Projectile.extraUpdates = 2;
            Projectile.scale = 0.9f;
        }

        public override void AI()
        {
            Player owner = Main.player[Projectile.owner];
            if (owner == null || !owner.active || owner.dead)
            {
                Projectile.Kill();
                return;
            }
            EquipmentPlayer ep = owner.GetModPlayer<EquipmentPlayer>();
            if (ep == null || !ep.IsActive("Galeforce"))
            {
                Projectile.Kill();
                return;
            }

            int idx = (int)Projectile.ai[0];
            NPC target = idx >= 0 && idx < Main.maxNPCs ? Main.npc[idx] : null;
            if (!EquipmentDamage.IsValidTarget(target) || target.dontTakeDamage)
            {
                target = FindTarget(owner.Center, RetargetRange);
                if (target == null)
                {
                    Projectile.Kill();
                    return;
                }
                Projectile.ai[0] = target.whoAmI;
            }

            Vector2 to = target.Center - Projectile.Center;
            float dist = to.Length();
            if (dist <= 26f + target.width * 0.25f)
            {
                float dmg = Math.Max(1f, Projectile.ai[1]);
                // 普通物理伤害（DamageClass.Default 在本模组分类中视为物理）
                EquipmentDamage.Deal(ep, target, dmg, DamageClass.Default, knockback: 2f);
                for (int i = 0; i < 10; i++)
                {
                    Vector2 v = Main.rand.NextVector2Circular(8f, 8f);
                    Dust d = Dust.NewDustPerfect(target.Center, DustID.GoldFlame, v, 100, default, 1.0f);
                    d.noGravity = true;
                }
                Projectile.Kill();
                return;
            }

            Vector2 desired = to / dist * Speed;
            Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.35f);
            Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;
            if (Main.rand.NextBool(2))
            {
                Dust d = Dust.NewDustPerfect(Projectile.Center, DustID.WhiteTorch, -Projectile.velocity * 0.12f, 100, default, 0.85f);
                d.noGravity = true;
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
