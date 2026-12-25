using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using LeagueOfLegendThings.Content.Projectiles;

namespace LeagueOfLegendThings.Content.Systems.Equipment
{
    /// <summary>
    /// 装备弹幕标记：IsEquipmentProc=true 的弹幕命中不触发装备的命中被动（防递归）。
    /// 同时为 <see cref="EquipmentPlayer"/> 提供增幅器飞弹识别。
    /// </summary>
    public class EquipmentGlobalProjectile : GlobalProjectile
    {
        public override bool InstancePerEntity => true;

        /// <summary>该弹幕是否由装备效果（直接或间接）生成。</summary>
        public bool IsEquipmentProc;

        public static bool IsEquipmentProjectile(Projectile proj)
        {
            if (proj == null) return false;
            return proj.GetGlobalProjectile<EquipmentGlobalProjectile>().IsEquipmentProc
                || proj.ModProjectile is EquipmentProjectile;
        }

        /// <summary>增幅器飞弹：暴击飞弹 / 台风飞弹 / 点亮他们飞弹（及其光球）命中不触发装备被动。</summary>
        public static bool IsAugmentMissile(Projectile proj)
        {
            if (proj == null) return false;
            int type = proj.type;
            return type == ModContent.ProjectileType<CriticalMissileProjectile>()
                || type == ModContent.ProjectileType<TyphoonMissileProjectile>()
                || type == ModContent.ProjectileType<LightemUpMissileProjectile>()
                || type == ModContent.ProjectileType<LightemUpOrbProjectile>();
        }
    }

    /// <summary>装备弹幕基类（可选用；tModLoader 会自动将其识别为装备 proc）。</summary>
    public abstract class EquipmentProjectile : ModProjectile
    {
        public virtual bool IsEquipmentProc => true;
    }
}
