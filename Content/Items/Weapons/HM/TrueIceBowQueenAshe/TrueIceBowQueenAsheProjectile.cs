using Terraria;
using Terraria.ID;
using BaseProjectile = LeagueOfLegendThings.Content.Items.Weapons.PreHM.TrueIceBowAshe.TrueIceBowAsheProjectile;

namespace LeagueOfLegendThings.Content.Items.Weapons.HM.TrueIceBowQueenAshe
{
    /// <summary>
    /// 女皇·臻冰之弓的皇家冰晶箭：穿透 2 个目标，命中施加减速与霜火灼烧。
    /// 飞行轨迹、拖尾和 Y 轴锁定逻辑沿用经典冰箭。
    /// </summary>
    public class TrueIceBowQueenAsheProjectile : BaseProjectile
    {
        public override string Texture => "LeagueOfLegendThings/Content/Items/Weapons/HM/TrueIceBowQueenAshe/TrueIceBowQueenAsheProjectile";

        public override void SetStaticDefaults()
        {
            base.SetStaticDefaults();
            ProjectileID.Sets.TrailCacheLength[Type] = 8;
        }

        public override void SetDefaults()
        {
            base.SetDefaults();
            Projectile.penetrate = 2;
            // 穿透箭默认会使用/受到同类型弹体的共享无敌帧，右键扇面齐射时后几支箭会被吞伤害。
            // 每支箭各自管理 NPC 免疫（-1：对同一目标只结算一次），既让扇面每支箭都能命中，
            // 也避免单支穿透箭贴着大体型敌人数次“骗伤”。
            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = -1;
            Projectile.light = 0.65f;
            Projectile.timeLeft = 600;
        }

        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            base.OnHitNPC(target, hit, damageDone);
            target.AddBuff(BuffID.Frostburn, 240); // 4 秒霜火
            target.AddBuff(BuffID.Slow, 180);      // 3 秒减速
        }
    }
}
