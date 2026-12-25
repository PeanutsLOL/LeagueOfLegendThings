using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using LeagueOfLegendThings.Content.Buffs.Mayhem;
using LeagueOfLegendThings.Content.Config;

namespace LeagueOfLegendThings.Content.Projectiles
{
    /// <summary>
    /// “点亮他们！”叠层时在角色身后的弧形上凝聚的视觉弹体。
    /// 贴图直接使用致命节奏的投射物贴图；本身是中立、零伤害的纯视觉实体，不会被敌人或弹幕碰撞。
    /// 未发射时箭头朝向角色自身，发射后由飞弹按瞄准/速度方向旋转。
    /// 弧形的圆心位于“角色—鼠标指针”连线上（角色身后），距角色固定距离；弧形朝向以阻尼弹簧滞后跟随鼠标，形成轻微惯性。
    /// 叠满一组的 4 枚弹体会在原先的弧位原地等待 60f 再发射；等待期间继续命中会叠出下一组，
    /// 新一组的弹体同样在原来的弧位生成，与等待中的旧组叠放，不再向外排成一长条。
    /// 满层等待 60f 后，由 SilverAugments.FireLightemUpVolley 在对应位置生成真正的直线追踪飞弹，随后本体消散。
    /// </summary>
    public class LightemUpOrbProjectile : ModProjectile
    {
        public override string Texture => "LeagueOfLegendThings/Content/Projectiles/LethalTempoNoteProjectile";

        private const float OrbScale = 0.44f;

        public override void SetDefaults()
        {
            Projectile.width = 2;
            Projectile.height = 2;
            Projectile.scale = OrbScale;

            // 纯视觉：既不伤害敌人也不伤害玩家，且不参与任何碰撞
            Projectile.friendly = false;
            Projectile.hostile = false;
            Projectile.damage = 0;
            Projectile.penetrate = 1;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.timeLeft = 600;
            Projectile.alpha = 0;
            Projectile.aiStyle = -1;
            Projectile.light = 0.7f;
        }

        public override void AI()
        {
            int slot = (int)Projectile.ai[0];
            int batchId = (int)Projectile.ai[1];
            Player player = Main.player[Projectile.owner];
            if (!player.active || player.dead || player.whoAmI != Main.myPlayer)
            {
                Projectile.Kill();
                return;
            }

            MayhemPlayer mp = player.GetModPlayer<MayhemPlayer>();
            if (!ModContent.GetInstance<RuneConfig>().EnableAramMayhemRune
                || mp.HasShardholder
                || mp.SilverAugment != "LightemUp")
            {
                Projectile.Kill();
                return;
            }

            if (!SilverAugments.IsLightemUpOrbValid(mp, batchId, slot))
            {
                Projectile.Kill();
                return;
            }

            // 只要所属批次仍有效，就持续存在（不会因计时器耗尽而消失）
            Projectile.timeLeft = 60;

            Vector2 aim = SilverAugments.GetLightemUpAimDirection(player);
            // 弧心每帧都由当前“角色—鼠标”连线与固定圆心距离确定；
            // 弧形的基准朝向由 MayhemPlayer 以阻尼弹簧跟随鼠标，产生轻微惯性（约为此前的 3 倍）。
            // 所有等待中的批次共用同一圈弧位，原地停驻。
            Vector2 arcPos = SilverAugments.GetLightemUpOrbPosition(player, slot, mp.lightemUpArcAngle);
            Projectile.position = arcPos - Projectile.Size * 0.5f;
            Projectile.velocity = Vector2.Zero;

            // 未发射时箭头指向角色自身（从身后的弧位朝内指向玩家）
            Vector2 toPlayer = player.Center - Projectile.Center;
            Vector2 facing = toPlayer.LengthSquared() > 1f ? toPlayer.SafeNormalize(Vector2.UnitX) : aim;
            Projectile.rotation = facing.ToRotation() + MathHelper.PiOver2;

            // 极少量金色微尘，强调这是凝聚中的弹体
            if (Main.rand.NextBool(9))
            {
                Vector2 pos = Projectile.Center - aim * 6f + Main.rand.NextVector2Circular(5f, 5f);
                Dust d = Dust.NewDustDirect(pos, 2, 2, DustID.GoldFlame, 0f, 0f, 140, default, 0.8f);
                d.noGravity = true;
                d.velocity = -aim * 0.6f + Main.rand.NextVector2Circular(0.5f, 0.5f);
                d.fadeIn = 0.8f;
            }
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D tex = TextureAssets.Projectile[Type].Value;
            Vector2 origin = tex.Size() * 0.5f;
            Vector2 drawPos = Projectile.Center - Main.screenPosition;
            float pulse = 0.93f + 0.07f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 6f + Projectile.whoAmI * 0.7f);

            // 淡淡的金色外发光，让凝聚在身后的致命节奏弹体更醒目
            Color glow = new Color(255, 220, 140) * 0.24f;
            Main.EntitySpriteDraw(
                tex,
                drawPos,
                null,
                glow,
                Projectile.rotation,
                origin,
                Projectile.scale * 1.3f * pulse,
                SpriteEffects.None,
                0f);

            Color bodyColor = Projectile.GetAlpha(Color.Lerp(lightColor, Color.White, 0.55f));
            Main.EntitySpriteDraw(
                tex,
                drawPos,
                null,
                bodyColor,
                Projectile.rotation,
                origin,
                Projectile.scale * pulse,
                SpriteEffects.None,
                0f);
            return false;
        }

        public override void OnKill(int timeLeft)
        {
            for (int i = 0; i < 4; i++)
            {
                Dust d = Dust.NewDustDirect(
                    Projectile.Center - new Vector2(3f),
                    6,
                    6,
                    DustID.GoldFlame,
                    0f,
                    0f,
                    120,
                    default,
                    0.9f);
                d.noGravity = true;
                d.velocity = Main.rand.NextVector2Circular(1.8f, 1.8f);
                d.fadeIn = 0.7f;
            }
        }
    }
}
