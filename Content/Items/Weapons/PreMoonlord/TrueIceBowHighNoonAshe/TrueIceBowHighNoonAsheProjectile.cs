using Terraria;
using Terraria.ID;
using BaseProjectile = LeagueOfLegendThings.Content.Items.Weapons.PreHM.TrueIceBowAshe.TrueIceBowAsheProjectile;

namespace LeagueOfLegendThings.Content.Items.Weapons.PreMoonlord.TrueIceBowHighNoonAshe
{
    /// <summary>
    /// 西部天使·臻冰之弓的日耀光矢：穿透 3 个目标，少量破甲，命中点燃并附加日耀灼烧。
    /// </summary>
    public class TrueIceBowHighNoonAsheProjectile : BaseProjectile
    {
        public override string Texture => "LeagueOfLegendThings/Content/Items/Weapons/PreMoonlord/TrueIceBowHighNoonAshe/TrueIceBowHighNoonAsheProjectile";

        public override void SetStaticDefaults()
        {
            base.SetStaticDefaults();
            ProjectileID.Sets.TrailCacheLength[Type] = 10;
        }

        public override void SetDefaults()
        {
            base.SetDefaults();
            Projectile.penetrate = 3;
            // 独立本地免疫：扇面中的每一支箭都能结算一次；单支箭对同一目标只结算一次（不骗伤）。
            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = -1;
            Projectile.light = 0.75f;
            Projectile.timeLeft = 600;
            Projectile.ArmorPenetration = 6;
        }

        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            base.OnHitNPC(target, hit, damageDone);
            target.AddBuff(BuffID.OnFire3, 300);  // 5 秒地狱火
            target.AddBuff(BuffID.Daybreak, 300); // 5 秒日耀灼烧
        }
    }
}
