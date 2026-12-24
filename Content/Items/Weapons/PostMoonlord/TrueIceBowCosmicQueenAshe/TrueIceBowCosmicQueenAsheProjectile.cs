using Terraria;
using Terraria.ID;
using BaseProjectile = LeagueOfLegendThings.Content.Items.Weapons.PreHM.TrueIceBowAshe.TrueIceBowAsheProjectile;

namespace LeagueOfLegendThings.Content.Items.Weapons.PostMoonlord.TrueIceBowCosmicQueenAshe
{
    /// <summary>
    /// 掠星女皇·臻冰之弓的星辉箭：穿透 5 个目标，高破甲，命中附加星蚀破甲、日耀灼烧与霜冻。
    /// </summary>
    public class TrueIceBowCosmicQueenAsheProjectile : BaseProjectile
    {
        public override string Texture => "LeagueOfLegendThings/Content/Items/Weapons/PostMoonlord/TrueIceBowCosmicQueenAshe/TrueIceBowCosmicQueenAsheProjectile";

        public override void SetStaticDefaults()
        {
            base.SetStaticDefaults();
            ProjectileID.Sets.TrailCacheLength[Type] = 12;
        }

        public override void SetDefaults()
        {
            base.SetDefaults();
            Projectile.penetrate = 5;
            // 独立本地免疫：七连星矢各自结算一次；单支箭对同一目标只结算一次（不骗伤）。
            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = -1;
            Projectile.light = 0.8f;
            Projectile.timeLeft = 600;
            Projectile.ArmorPenetration = 15;
        }

        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            base.OnHitNPC(target, hit, damageDone);
            target.AddBuff(BuffID.BetsysCurse, 300); // 5 秒星蚀破甲（Betsy's Curse）
            target.AddBuff(BuffID.Daybreak, 300);    // 5 秒日耀灼烧
            target.AddBuff(BuffID.Frostburn2, 240);  // 4 秒霜冻
        }
    }
}
