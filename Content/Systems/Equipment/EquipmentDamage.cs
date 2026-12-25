using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using LeagueOfLegendThings.Content.Buffs.Mayhem;

namespace LeagueOfLegendThings.Content.Systems.Equipment
{
    /// <summary>
    /// 装备伤害统一入口：
    /// - 使用 SimpleStrikeNPC 独立结算（不吃武器暴击 / 不进入 OnHitNPCWithItem/Proj 命中链）；
    /// - 结算期间置 <see cref="IsDealingProc"/>，装备的 OnHitNPC/OnKill 可据此避免递归；
    /// - 对 Boss 的百分比生命伤害统一走上限与系数；
    /// - 击杀后通知 Mayhem 击杀系统（内部按 tick 去重）。
    /// </summary>
    public static class EquipmentDamage
    {
        private static bool _dealingProc;

        /// <summary>当前是否正在结算装备 proc 伤害（用于防递归）。</summary>
        public static bool IsDealingProc => _dealingProc;

        public static bool IsBoss(NPC target)
        {
            if (target == null) return false;
            if (target.boss) return true;
            switch (target.type)
            {
                case NPCID.MoonLordCore:
                case NPCID.MoonLordHead:
                case NPCID.MoonLordHand:
                case NPCID.EaterofWorldsHead:
                case NPCID.EaterofWorldsBody:
                case NPCID.EaterofWorldsTail:
                case NPCID.TheDestroyer:
                case NPCID.TheDestroyerBody:
                case NPCID.TheDestroyerTail:
                case NPCID.SkeletronPrime:
                case NPCID.Retinazer:
                case NPCID.Spazmatism:
                case NPCID.Plantera:
                case NPCID.Golem:
                case NPCID.GolemHead:
                case NPCID.DukeFishron:
                case NPCID.CultistBoss:
                    return true;
                default:
                    return false;
            }
        }

        public static bool IsValidTarget(NPC target)
        {
            return target != null && target.active && !target.friendly && target.lifeMax > 5 && target.life > 0;
        }

        /// <summary>造成一次装备 proc 伤害（物理/魔法等由 damageClass 决定）。</summary>
        public static int Deal(EquipmentPlayer ep, NPC target, float amount, DamageClass damageClass, bool crit = false, float knockback = 0f)
        {
            if (ep == null || !IsValidTarget(target) || amount <= 0f) return 0;
            Player player = ep.Player;
            if (player == null) return 0;

            int dmg = Math.Max(1, (int)MathF.Round(amount));

            bool prev = _dealingProc;
            _dealingProc = true;
            try
            {
                target.SimpleStrikeNPC(dmg, player.direction, crit: crit, knockBack: knockback, damageType: damageClass);
            }
            finally
            {
                _dealingProc = prev;
            }

            if (target.life <= 0)
            {
                // 装备效果自身的击杀回调（按目标/tick 去重；Heartsteel/Atma 等需要）
                try
                {
                    ep.NotifyEquipmentKill(target, dmg);
                }
                catch
                {
                    // ignore
                }
                try
                {
                    player.GetModPlayer<MayhemPlayer>().NotifyKillFromAugment(target, dmg);
                }
                catch
                {
                    // Mayhem 系统不可用时忽略
                }
            }
            return dmg;
        }

        /// <summary>
        /// 按目标最大生命百分比造成装备 proc 伤害（普通防御结算，不是真实伤害）。
        /// Vanilla：非 Boss 单次上限 absoluteCap(500)；Boss 再乘 bossFactor 且单次上限 bossFlatCap。
        /// Calamity：改用相对上限（目标最大生命 0.75%/次，Boss 再乘 0.65）。
        /// </summary>
        public static int DealPercentHp(EquipmentPlayer ep, NPC target, float pctOfMaxLife, DamageClass damageClass,
            float bossFactor = 0.5f, int bossFlatCap = 40, int absoluteCap = 500)
        {
            if (ep == null || !IsValidTarget(target) || pctOfMaxLife <= 0f) return 0;
            float raw = ComputePercentHpAmount(ep, target, pctOfMaxLife, bossFactor, bossFlatCap, absoluteCap);
            if (raw <= 0f) return 0;
            return Deal(ep, target, raw, damageClass);
        }

        /// <summary>计算百分比生命伤害的实际数值（已按 profile 与 Boss 规则截断）。</summary>
        public static float ComputePercentHpAmount(EquipmentPlayer ep, NPC target, float pctOfMaxLife, float bossFactor = 0.5f, int bossFlatCap = 40, int absoluteCap = 500)
        {
            if (ep == null || target == null || pctOfMaxLife <= 0f) return 0f;
            bool boss = IsBoss(target);
            float raw = target.lifeMax * pctOfMaxLife;
            if (boss) raw *= bossFactor;
            EquipmentProfile profile = ep.Profile;
            if (profile.IsCalamity)
            {
                float relCap = target.lifeMax * profile.CalamityRelativeCapPerHit;
                if (boss) relCap *= profile.CalamityBossFactor;
                raw = Math.Min(raw, relCap);
            }
            else
            {
                raw = Math.Min(raw, Math.Max(0, absoluteCap));
                if (boss) raw = Math.Min(raw, Math.Max(0, bossFlatCap));
            }
            return raw;
        }

        /// <summary>
        /// 按目标“当前生命”百分比造成装备 proc 伤害（如破败王者之刃：当前生命 4%，单次上限 60，Boss 减半）。
        /// Vanilla：raw = life × pct；Boss 再 ×bossFactor；截断到 absoluteCap / bossCap。
        /// Calamity：额外按目标最大生命 0.75%/次（Boss ×0.65）做相对上限。
        /// </summary>
        public static int DealCurrentLifePercent(EquipmentPlayer ep, NPC target, float pctOfCurrentLife, DamageClass damageClass,
            int absoluteCap = 60, float bossFactor = 0.5f, int bossCap = 30)
        {
            if (ep == null || !IsValidTarget(target) || pctOfCurrentLife <= 0f) return 0;
            bool boss = IsBoss(target);
            float raw = target.life * pctOfCurrentLife;
            if (boss) raw *= bossFactor;
            EquipmentProfile profile = ep.Profile;
            if (profile.IsCalamity)
            {
                float relCap = target.lifeMax * profile.CalamityRelativeCapPerHit;
                if (boss) relCap *= profile.CalamityBossFactor;
                raw = Math.Min(raw, relCap);
            }
            else
            {
                raw = Math.Min(raw, boss ? Math.Max(0, bossCap) : Math.Max(0, absoluteCap));
            }
            if (raw <= 0f) return 0;
            return Deal(ep, target, raw, damageClass);
        }

        /// <summary>装备治疗：吃 healShieldPct 与 Calamity 治疗缩放；返回实际治疗量。</summary>
        public static int Heal(EquipmentPlayer ep, float amount)
        {
            if (ep == null || ep.Player == null || amount <= 0f) return 0;
            Player player = ep.Player;
            if (player.dead) return 0;
            float mult = 1f + ep.Stats.HealShieldPct / 100f;
            mult *= ep.Profile.HealScale;
            int missing = player.statLifeMax2 - player.statLife;
            if (missing <= 0) return 0;
            int heal = Math.Min(missing, (int)MathF.Round(amount * mult));
            if (heal <= 0) return 0;
            player.statLife += heal;
            player.HealEffect(heal);
            try
            {
                player.GetModPlayer<MayhemPlayer>().OnHealedByPlayer(heal);
            }
            catch
            {
                // ignore
            }
            return heal;
        }

        /// <summary>护盾量：吃 healShieldPct 与 Calamity 护盾缩放。</summary>
        public static float ScaleShield(EquipmentPlayer ep, float amount)
        {
            if (ep == null || amount <= 0f) return 0f;
            return amount * (1f + ep.Stats.HealShieldPct / 100f) * ep.Profile.ShieldScale;
        }

        /// <summary>通用固定值 proc 缩放（Calamity ×1.4）。</summary>
        public static float ScaleProc(EquipmentPlayer ep, float amount)
        {
            if (ep == null || amount <= 0f) return 0f;
            return amount * ep.Profile.ProcScale;
        }

        /// <summary>生成一个属于装备的弹幕（并标记为装备 proc，不触发武器命中链）。</summary>
        public static Projectile SpawnEquipmentProjectile(Player player, IEntitySource source, int type, Vector2 position, Vector2 velocity, int damage, float knockback, int owner = -1, float ai0 = 0f, float ai1 = 0f, float ai2 = 0f)
        {
            if (player == null) return null;
            Projectile proj = Projectile.NewProjectileDirect(source, position, velocity, type, damage, knockback, owner < 0 ? player.whoAmI : owner, ai0, ai1, ai2);
            if (proj != null)
                proj.GetGlobalProjectile<EquipmentGlobalProjectile>().IsEquipmentProc = true;
            return proj;
        }

        /// <summary>装备用生成源。</summary>
        public static IEntitySource Source(Player player, string context = "Equipment")
        {
            return new EntitySource_Parent(player, context);
        }
    }
}
