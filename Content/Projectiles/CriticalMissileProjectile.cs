using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using LeagueOfLegendThings.Content.Buffs.Mayhem;

namespace LeagueOfLegendThings.Content.Projectiles
{
    /// <summary>
    /// 暴击飞弹：由“暴击飞弹”增幅器在暴击时发射。
    /// 弹道部分（常量、OnSpawn、AI、RunArcPhase、RunHomingPhase、FindTarget）
    /// 是从致命节奏投射物 LethalTempoNoteProjectile 原样复制后，再做适配的：
    /// 仅更换了伤害类型、贴图、拖尾和粒子，不改动抛物线和追踪参数。
    /// 形状复用致命节奏的飞弹贴图并重新绘制为深蓝色；拖尾为同形状残影，边缘粉红、内部深蓝。
    /// </summary>
    public class CriticalMissileProjectile : ModProjectile
    {
        public override string Texture => "LeagueOfLegendThings/Content/Projectiles/CriticalMissileProjectile";

        // ===== 以下弹道代码块复制自 LethalTempoNoteProjectile =====
        // ai[0]：0 = 向上弧，1 = 向下弧
        // ai[1]：飞行基准方向角（弧度），在 OnSpawn 中设置，用于对称弧线
        // localAI[0]：阶段，0 = 抛物线，1 = 追踪
        // localAI[1]：抛物线计时器

        private static float ForwardSpeed = 5f;        // 抛物线前向速度
        private static float ArcLift = 3.5f;          // 抛物线初始垂直速度幅度（当前一半）
        private static float Gravity = 0.14f;         // 抛物线重力（越小曲线越长）
        private static int ArcTimeLimit = 55;         // 抛物线最长持续帧数
        private static int ArcMinTime = 12;           // 至少跑这么多帧再允许进入追踪
        private static float HomingRange = 1920f;      // 追踪范围
        private static float HomingSpeedStart = 10f;  // 追踪初速度（开始较慢）
        private static float HomingSpeedMax = 66f;    // 追踪最大速度（后半段很快）
        private static float HomingAccel = 2.0f;      // 追踪加速度（每帧加速）
        private static float HomingInertia = 6f;     // 追踪转向惯性（减小以便快速贴合）
        // ===== 弹道常量结束 =====

        private const int TrailLength = 18;

        // 适配的外观参数：深蓝飞弹 + 粉红边拖尾
        private const string TrailTexturePath = "LeagueOfLegendThings/Content/Projectiles/CriticalMissileTrail";
        private static readonly Color TrailDustColor = new Color(255, 125, 200);
        private static readonly Color TrailSparkColor = new Color(255, 185, 225);
        private const int TrailDustType = DustID.PinkTorch;
        private const int TrailSparkType = DustID.Enchanted_Pink;

        public override void SetStaticDefaults()
        {
            ProjectileID.Sets.TrailCacheLength[Type] = TrailLength;
            ProjectileID.Sets.TrailingMode[Type] = 1;
        }

        public override void SetDefaults()
        {
            // 适配：尺寸、贴图缩放、飞行时间、碰撞与追踪参数沿用致命节奏投射物
            Projectile.width = 12;
            Projectile.height = 12;
            Projectile.scale = 0.375f;

            Projectile.friendly = true;
            Projectile.DamageType = DamageClass.Magic; // 适配：暴击飞弹为魔法伤害
            Projectile.tileCollide = false; // 穿过物块
            Projectile.penetrate = 1;
            Projectile.timeLeft = 600;
            Projectile.light = 0.55f;
            Projectile.alpha = 0;
            Projectile.aiStyle = -1; // 自定义 AI

            // 保证命中后立即消失，不重复触发
            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = -1;

            // 适配：拖尾残影使用的历史位置
            Projectile.oldPos = new Vector2[TrailLength];
        }

        // ===== 以下 OnSpawn / AI / RunArcPhase / RunHomingPhase / FindTarget 原样复制自 LethalTempoNoteProjectile =====

        public override void OnSpawn(IEntitySource source)
        {
            // 飞行基准方向：从玩家指向目标
            Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
            // 垂直方向：dir 逆时针旋转 90° = (-dir.y, dir.x)
            Vector2 perp = new Vector2(-dir.Y, dir.X);

            // 弧线方向：ai[0]=0 沿 +perp（上弧），ai[0]=1 沿 -perp（下弧）
            float arcSign = Projectile.ai[0] == 0f ? 1f : -1f;

            // 初速度：前向分量 + 垂直弧线分量（相对飞行方向对称）
            Projectile.velocity = dir * ForwardSpeed + perp * ArcLift * arcSign;

            // 存储飞行方向角，供后续弧线阶段使用
            Projectile.ai[1] = dir.ToRotation();

            Projectile.localAI[0] = 0f; // 阶段：抛物线
            Projectile.localAI[1] = 0f; // 计时（抛物线阶段计时）
        }

        public override void AI()
        {
            if (Projectile.localAI[0] == 0f)
            {
                RunArcPhase();
            }
            else
            {
                RunHomingPhase();
            }

            // 贴图箭头朝上：旋转使箭头沿速度方向
            Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;

            // 适配：致命节奏此处是金色尾焰粒子，这里替换为自身拖尾粒子
            SpawnTrailParticles();
        }

        private void RunArcPhase()
        {
            Projectile.localAI[1]++;

            // 从存储的角度恢复飞行方向与垂直方向
            float baseAngle = Projectile.ai[1];
            Vector2 dir = new Vector2((float)Math.Cos(baseAngle), (float)Math.Sin(baseAngle));
            Vector2 perp = new Vector2(-dir.Y, dir.X); // 逆时针 90°

            // 弧线符号：L(ai[0]=0) 沿 +perp，R(ai[0]=1) 沿 -perp
            float arcSign = Projectile.ai[0] == 0f ? 1f : -1f;

            // 沿飞行方向的速度阻尼
            float forwardSpeed = Vector2.Dot(Projectile.velocity, dir);
            forwardSpeed *= 0.96f;
            // 垂直分量：减速（拉回飞行轴线），实现镜像对称的弧线
            float perpSpeed = Vector2.Dot(Projectile.velocity, perp);
            perpSpeed -= Gravity * arcSign; // 向飞行轴线拉回

            Projectile.velocity = dir * forwardSpeed + perp * perpSpeed;

            // 顶点判断：垂直分量过零即到弧顶
            float newPerpSpeed = Vector2.Dot(Projectile.velocity, perp);
            bool passedApex = (arcSign > 0f && newPerpSpeed <= 0f)  // +perp 抛 → perp 降为 ≤0
                           || (arcSign < 0f && newPerpSpeed >= 0f); // -perp 抛 → perp 升为 ≥0

            bool timeout = Projectile.localAI[1] >= ArcTimeLimit;
            if ((passedApex && Projectile.localAI[1] >= ArcMinTime) || timeout)
            {
                Projectile.localAI[0] = 1f;
                Projectile.localAI[1] = 0f; // 切换追踪后计时重新开始，用于加速
            }
        }

        private void RunHomingPhase()
        {
            NPC target = FindTarget();
            if (target == null)
            {
                // 无目标时按存储的飞行方向漂移，避免卡在原地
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

        // ===== 致命节奏弹道代码块结束；以下为暴击飞弹自身的适配代码 =====

        private void SpawnTrailParticles()
        {
            Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
            Vector2 tail = Projectile.Center - dir * 12f;

            // 仅保留少量粒子，主要拖尾由 PreDraw 中的贴图残影表现
            if (Main.rand.NextBool(3))
            {
                Dust d = Dust.NewDustDirect(
                    tail - new Vector2(2f),
                    4,
                    4,
                    TrailDustType,
                    -Projectile.velocity.X * 0.05f,
                    -Projectile.velocity.Y * 0.05f,
                    120,
                    TrailDustColor,
                    0.75f);
                d.noGravity = true;
                d.velocity += Main.rand.NextVector2Circular(0.35f, 0.35f);
                d.fadeIn = 0.7f;
            }

            if (Main.rand.NextBool(5))
            {
                Dust s = Dust.NewDustDirect(
                    tail - new Vector2(1.5f),
                    3,
                    3,
                    TrailSparkType,
                    -Projectile.velocity.X * 0.04f,
                    -Projectile.velocity.Y * 0.04f,
                    130,
                    TrailSparkColor,
                    0.65f);
                s.noGravity = true;
                s.velocity += Main.rand.NextVector2Circular(0.3f, 0.3f);
                s.fadeIn = 0.6f;
            }
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D tex = TextureAssets.Projectile[Type].Value;
            Vector2 origin = tex.Size() * 0.5f;

            // 与臻冰之弓一致：用同一形状的贴图残影形成拖尾。
            // 残影使用“边缘染色、内部保持主色”的贴图，因此边缘渐隐为拖尾色，内部仍保持原本配色。
            Texture2D trailTex = ModContent.Request<Texture2D>(TrailTexturePath, AssetRequestMode.ImmediateLoad).Value;
            if (Projectile.oldPos != null && Projectile.oldPos.Length > 0)
            {
                for (int i = Projectile.oldPos.Length - 1; i >= 0; i--)
                {
                    Vector2 oldPos = Projectile.oldPos[i];
                    if (oldPos == Vector2.Zero) continue;

                    float trailRot;
                    if (i == 0)
                        trailRot = Projectile.rotation;
                    else if (Projectile.oldPos[i - 1] != Vector2.Zero)
                    {
                        Vector2 trailDir = Projectile.oldPos[i - 1] - oldPos;
                        trailRot = trailDir.LengthSquared() > 0.01f
                            ? trailDir.ToRotation() + MathHelper.PiOver2
                            : Projectile.rotation;
                    }
                    else
                        trailRot = Projectile.rotation;

                    float progress = (Projectile.oldPos.Length - i) / (float)Projectile.oldPos.Length;
                    Color trailColor = Projectile.GetAlpha(lightColor) * (0.55f * progress);

                    Main.EntitySpriteDraw(
                        trailTex,
                        oldPos + Projectile.Size * 0.5f - Main.screenPosition,
                        null,
                        trailColor,
                        trailRot,
                        origin,
                        Projectile.scale,
                        SpriteEffects.None,
                        0f);
                }
            }

            Vector2 drawPos = Projectile.Center - Main.screenPosition;
            Main.EntitySpriteDraw(
                tex,
                drawPos,
                null,
                Projectile.GetAlpha(lightColor),
                Projectile.rotation,
                origin,
                Projectile.scale,
                SpriteEffects.None,
                0f);
            return false;
        }

        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            for (int i = 0; i < 5; i++)
            {
                Vector2 pos = target.Center + Main.rand.NextVector2Circular(target.width * 0.35f, target.height * 0.35f);
                Dust d = Dust.NewDustDirect(
                    pos,
                    4,
                    4,
                    Main.rand.NextBool(2) ? TrailDustType : TrailSparkType,
                    0f,
                    0f,
                    100,
                    Main.rand.NextBool(2) ? TrailDustColor : TrailSparkColor,
                    1.0f);
                d.noGravity = true;
                d.velocity = Main.rand.NextVector2Circular(3.5f, 3.5f);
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
            Vector2 center = Projectile.Center;
            for (int i = 0; i < 4; i++)
            {
                Dust d = Dust.NewDustDirect(
                    center - new Vector2(4f),
                    8,
                    8,
                    Main.rand.NextBool(2) ? TrailDustType : TrailSparkType,
                    0f,
                    0f,
                    100,
                    Main.rand.NextBool(2) ? TrailDustColor : TrailSparkColor,
                    0.9f);
                d.noGravity = true;
                d.velocity = Main.rand.NextVector2Circular(3f, 3f);
                d.fadeIn = 0.8f;
            }
        }
    }
}
