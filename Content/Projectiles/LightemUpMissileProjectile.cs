using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using LeagueOfLegendThings.Content.Buffs.Mayhem;

namespace LeagueOfLegendThings.Content.Projectiles
{
    /// <summary>
    /// “点亮他们！”叠满后发射的飞弹。
    /// 与致命节奏的抛物线弹体不同：它不走弧线阶段，而是在生成时沿瞄准方向直线出膛；
    /// 随后直接进入追踪阶段，追踪的转向/加速系数（HomingSpeedStart / HomingSpeedMax / HomingAccel / HomingInertia）
    /// 与 RunHomingPhase / FindTarget 均原样复制自 LethalTempoNoteProjectile。
    /// 贴图直接使用致命节奏的投射物贴图。
    /// </summary>
    public class LightemUpMissileProjectile : ModProjectile
    {
        public override string Texture => "LeagueOfLegendThings/Content/Projectiles/LethalTempoNoteProjectile";

        // ===== 追踪系数原样复制自 LethalTempoNoteProjectile（无抛物线阶段） =====
        private static float HomingRange = 1920f;      // 追踪范围
        private static float HomingSpeedStart = 10f;  // 追踪初速度（开始较慢）
        private static float HomingSpeedMax = 66f;    // 追踪最大速度（后半段很快）
        private static float HomingAccel = 2.0f;      // 追踪加速度（每帧加速）
        private static float HomingInertia = 6f;     // 追踪转向惯性（减小以便快速贴合）

        public override void SetDefaults()
        {
            Projectile.width = 12;
            Projectile.height = 12;
            // 比致命节奏弹体略小，避免 4 发齐射遮挡视野
            Projectile.scale = 0.32f;

            Projectile.friendly = true;
            Projectile.DamageType = DamageClass.Magic;
            Projectile.tileCollide = false;
            Projectile.penetrate = 1;
            Projectile.timeLeft = 600;
            Projectile.light = 0.5f;
            Projectile.alpha = 0;
            Projectile.aiStyle = -1;

            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = -1;
        }

        public override void OnSpawn(IEntitySource source)
        {
            // 直线出膛：保留外部传入的初速度，不施加垂直弧线分量。
            // ai[1] 记录出膛方向，供无目标时保持直线漂移使用。
            Projectile.ai[1] = Projectile.velocity.ToRotation();
            Projectile.localAI[0] = 1f; // 直接跳过抛物线阶段，进入追踪阶段
            Projectile.localAI[1] = 0f; // 追踪计时从 0 开始，逐帧加速
            Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;
        }

        public override void AI()
        {
            // 直线出膛后立即按致命节奏的追踪逻辑转向、加速
            RunHomingPhase();

            // 贴图箭头朝上：旋转使箭头沿速度方向
            Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;

            // 沿用致命节奏的金色尾焰粒子
            if (Main.rand.NextBool(2))
            {
                Vector2 tailPos = Projectile.position - Projectile.velocity * 0.6f;

                Dust star = Dust.NewDustDirect(
                    tailPos,
                    Projectile.width,
                    Projectile.height,
                    DustID.Enchanted_Gold,
                    Projectile.velocity.X * 0.15f,
                    Projectile.velocity.Y * 0.15f,
                    100,
                    default,
                    1.8f
                );
                star.noGravity = true;
                star.velocity *= 0.35f;
                star.fadeIn = 1.3f;

                Dust glow = Dust.NewDustDirect(
                    tailPos,
                    Projectile.width,
                    Projectile.height,
                    DustID.GoldFlame,
                    Projectile.velocity.X * 0.1f,
                    Projectile.velocity.Y * 0.1f,
                    120,
                    default,
                    1.0f
                );
                glow.noGravity = true;
                glow.velocity *= 0.3f;
            }
        }

        private void RunHomingPhase()
        {
            NPC target = FindTarget();
            if (target == null)
            {
                // 无目标时按记录的方向直线漂移，避免卡在原地
                if (Projectile.velocity.Length() < 1f)
                {
                    float angle = Projectile.ai[1];
                    Projectile.velocity = new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * 3f;
                }
                return;
            }

            // 根据追踪时间逐帧提速，直到封顶
            float desiredSpeed = HomingSpeedStart + Projectile.localAI[1] * HomingAccel;
            if (desiredSpeed > HomingSpeedMax)
                desiredSpeed = HomingSpeedMax;
            Projectile.localAI[1]++;

            Vector2 desiredVel = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * desiredSpeed;
            Projectile.velocity = (Projectile.velocity * (HomingInertia - 1f) + desiredVel) / HomingInertia;

            // 保持上限
            float speed = Projectile.velocity.Length();
            if (speed > desiredSpeed)
            {
                Projectile.velocity *= desiredSpeed / speed;
            }
        }

        private NPC FindTarget()
        {
            NPC best = null;
            float bestDist = HomingRange;

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.CanBeChasedBy()) continue;

                float dist = Vector2.Distance(Projectile.Center, npc.Center);
                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = npc;
                }
            }

            return best;
        }

        // ===== 追踪系数与逻辑复制结束 =====

        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            for (int i = 0; i < 5; i++)
            {
                Dust d = Dust.NewDustDirect(
                    target.Center + Main.rand.NextVector2Circular(target.width * 0.3f, target.height * 0.3f),
                    4,
                    4,
                    DustID.GoldFlame,
                    0f,
                    0f,
                    100,
                    default,
                    1.2f);
                d.noGravity = true;
                d.velocity = Main.rand.NextVector2Circular(3f, 3f);
                d.fadeIn = 0.8f;
            }

            if (target.life <= 0)
            {
                Player owner = Main.player[Projectile.owner];
                if (owner != null)
                    owner.GetModPlayer<MayhemPlayer>().NotifyKillFromAugment(target, damageDone);
            }

            Projectile.Kill();
        }

        public override void OnKill(int timeLeft)
        {
            for (int i = 0; i < 3; i++)
            {
                Dust d = Dust.NewDustDirect(
                    Projectile.Center - new Vector2(4f),
                    8,
                    8,
                    DustID.GoldFlame,
                    0f,
                    0f,
                    100,
                    default,
                    0.9f);
                d.noGravity = true;
                d.velocity = Main.rand.NextVector2Circular(2.2f, 2.2f);
                d.fadeIn = 0.7f;
            }
        }
    }
}
