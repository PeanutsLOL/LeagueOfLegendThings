using Terraria;
using Terraria.ModLoader;

namespace LeagueOfLegendThings.Content.Items.Weapons.PreHM.TrueIceBowAshe
{
    public class TrueIceBowAsheGlobalProjectile : GlobalProjectile
    {
        public bool IsFromTrueIceBow;
        // 右键 Q 连射时标记该箭属于哪一轮齐射；0 表示普通射击。由玩家端 RangersFocusPlayer 结算命中/未命中。
        public int RapidRoundId;
        public bool NoDropVelocityInitialized;
        public float LockedVelocityY;
        
        public override bool InstancePerEntity => true;

        public override void AI(Projectile projectile)
        {
            if (!IsFromTrueIceBow)
                return;

            if (!NoDropVelocityInitialized)
            {
                LockedVelocityY = projectile.velocity.Y;
                NoDropVelocityInitialized = true;
            }

            projectile.velocity.Y = LockedVelocityY;
        }
    }
}
