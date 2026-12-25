using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using LeagueOfLegendThings.Content.Systems;

namespace LeagueOfLegendThings.Content.Buffs.Mayhem
{
    /// <summary>
    /// 棱彩增幅器 — 取自 op.gg / LoL Wiki 的 ARAM: Mayhem 当前列表。
    /// 已过滤掉依赖英雄技能、召唤师技能、装备任务、友军/地形等当前尚未实现的内容。
    /// </summary>
    public static class PrismaticAugments
    {
        /// <summary>所有棱彩增幅器的内部名称（按 op.gg 当前棱彩池筛选）</summary>
        public static readonly string[] AllAugments = new[]
        {
            "Goliath",            // 歌利亚巨人：+35% 生命、+15% 适应之力、体型增大
            "GiantSlayer",        // 巨人杀手：变小、+20% 移速、按目标体型差增伤
            "GlassCannon",        // 玻璃大炮：最大生命 -30%，造成额外 15% 伤害
            "DualWield",          // 双刀流：攻击额外发射 40% 伤害飞弹，+10% 攻速
            "DoubleTap",          // 双发快射：暴击追加一次 30% 伤害攻击特效，+25% 暴击率
            "Dropkick",           // 飞身踢：攻击处决低生命目标并回复生命
            "CircleOfDeath",      // 死亡之环：治疗量的 70% 伤害最近敌人
            "HandOfBaron",        // 男爵之手：+25% 适应之力
            "StatsOnStatsOnStats",// 属性叠属性叠属性：获得 4 个属性锻造器并提高高阶概率
            "TapDancer",          // 踢踏舞：攻击叠移速，按移速获得攻速
            "MasterofDuality",    // 物法皆修：攻击叠法术强度
            "OminousPact"         // 不祥契约：已损失生命越高，AP/移速/全能吸血越高
        };

        /// <summary>随机抽取一个棱彩增幅器</summary>
        public static string Roll() => AllAugments[Main.rand.Next(AllAugments.Length)];

        // ============ 常量 ============

        public const int TapDancerDuration = 5 * 60;
        public const int MasterDualityDuration = 5 * 60;

        // ============ 被动 / 每帧属性 ============

        public static void ApplyMaxLifePassive(MayhemPlayer mp)
        {
            if (mp == null || mp.HasShardholder || string.IsNullOrEmpty(mp.PrismaticAugment)) return;
            Player player = mp.Player;

            switch (mp.PrismaticAugment)
            {
                case "Goliath":
                    player.statLifeMax2 = (int)(player.statLifeMax2 * 1.35f);
                    break;

                case "GlassCannon":
                    player.statLifeMax2 = (int)(player.statLifeMax2 * 0.70f);
                    break;
            }
        }

        public static void ApplyPassive(MayhemPlayer mp)
        {
            if (mp == null || mp.HasShardholder || string.IsNullOrEmpty(mp.PrismaticAugment)) return;
            Player player = mp.Player;

            switch (mp.PrismaticAugment)
            {
                case "Goliath":
                    AdApHelper.AddAdaptive(player, 0.15f);
                    break;

                case "GiantSlayer":
                    player.moveSpeed += 0.20f;
                    break;

                case "DualWield":
                    player.GetAttackSpeed(DamageClass.Melee) += 0.10f;
                    player.GetAttackSpeed(DamageClass.Ranged) += 0.10f;
                    break;

                case "DoubleTap":
                    player.GetCritChance(DamageClass.Generic) += 25f;
                    break;

                case "HandOfBaron":
                    AdApHelper.AddAdaptive(player, 0.25f);
                    break;

                case "TapDancer":
                    if (mp.tapDancerTimer > 0)
                    {
                        mp.tapDancerTimer--;
                        if (mp.tapDancerTimer == 0) mp.tapDancerStacks = 0;
                    }
                    else if (mp.tapDancerStacks != 0)
                    {
                        mp.tapDancerStacks = 0;
                    }
                    if (mp.tapDancerStacks > 0)
                    {
                        // 每层 +10 移动速度（以 330 基准换算为 moveSpeed）；攻速为总移速数值的 10%
                        float flatMs = 10f * mp.tapDancerStacks;
                        player.moveSpeed += flatMs / 330f;
                        float totalMs = 330f * player.moveSpeed;
                        float asBonus = 0.10f * totalMs / 100f;
                        player.GetAttackSpeed(DamageClass.Melee) += asBonus;
                        player.GetAttackSpeed(DamageClass.Ranged) += asBonus;
                    }
                    break;

                case "MasterofDuality":
                    if (mp.masterDualityTimer > 0)
                    {
                        mp.masterDualityTimer--;
                        if (mp.masterDualityTimer == 0) mp.masterDualityStacks = 0;
                    }
                    else if (mp.masterDualityStacks != 0)
                    {
                        mp.masterDualityStacks = 0;
                    }
                    if (mp.masterDualityStacks > 0)
                    {
                        float apPerStack = AdApHelper.LevelLerp(player, 0.015f, 0.045f);
                        AdApHelper.AddAp(player, mp.masterDualityStacks * apPerStack);
                    }
                    break;

                case "OminousPact":
                    float missing = 1f - Math.Clamp(player.statLife / (float)Math.Max(1, player.statLifeMax2), 0f, 1f);
                    float factor = Math.Clamp(missing / 0.70f, 0f, 1f);
                    AdApHelper.AddAp(player, 0.30f * factor); // 75~150 AP → 15%~30% AP
                    player.moveSpeed += 0.50f * factor;
                    break;
            }
        }

        // ============ 命中前修正 ============

        public static void ModifyHitNPC(MayhemPlayer mp, NPC target, ref NPC.HitModifiers modifiers)
        {
            if (mp == null || mp.HasShardholder || string.IsNullOrEmpty(mp.PrismaticAugment)) return;
            Player player = mp.Player;

            switch (mp.PrismaticAugment)
            {
                case "GlassCannon":
                    // 造成额外 15% 真实伤害（Terraria 中以缩放增伤近似）
                    modifiers.ScalingBonusDamage += 0.15f;
                    break;

                case "GiantSlayer":
                    // 对体型大于自己的敌人造成 10%~30% 额外伤害
                    float playerSize = Math.Max(1f, Math.Max(player.width, player.height));
                    float targetSize = Math.Max(target.width, target.height);
                    float ratio = targetSize / playerSize;
                    float sizeBonus = ratio >= 3f ? 0.30f : ratio >= 2f ? 0.25f : ratio >= 1.5f ? 0.15f : ratio >= 1.1f ? 0.10f : 0f;
                    modifiers.ScalingBonusDamage += sizeBonus;
                    break;
            }
        }

        // ============ 命中效果 ============

        public static void OnHitNPC(MayhemPlayer mp, NPC target, NPC.HitInfo hit, int damageDone)
        {
            if (mp == null || mp.HasShardholder || string.IsNullOrEmpty(mp.PrismaticAugment)) return;
            if (target.lifeMax <= 5 || target.friendly) return;
            Player player = mp.Player;

            switch (mp.PrismaticAugment)
            {
                case "DualWield":
                    if (damageDone > 0)
                    {
                        int bolt = Math.Max(1, (int)MathF.Round(damageDone * 0.40f));
                        target.SimpleStrikeNPC(bolt, player.direction, crit: false, knockBack: 0f, damageType: DamageClass.Generic);
                        if (target.life <= 0) mp.NotifyKillFromAugment(target, bolt);
                        SpawnDust(target.Center, DustID.SilverFlame, 3);
                    }
                    break;

                case "DoubleTap":
                    if (hit.Crit)
                    {
                        int extra = Math.Max(1, (int)MathF.Round(damageDone * 0.30f));
                        target.SimpleStrikeNPC(extra, player.direction, crit: false, knockBack: 0f, damageType: DamageClass.Generic);
                        if (target.life <= 0) mp.NotifyKillFromAugment(target, extra);
                        SpawnDust(target.Center, DustID.GoldFlame, 4);
                    }
                    break;

                case "Dropkick":
                    // 以命中前生命判定是否满足处决条件，避免任何满血击杀都触发回血
                    int preHitLife = mp.ConsumePreHitLife(target, damageDone);
                    float threshold = Math.Clamp(0.05f + damageDone / 50f * 0.01f, 0.05f, 0.15f);
                    if (preHitLife <= target.lifeMax * threshold)
                    {
                        if (target.life > 0)
                        {
                            int executeDmg = target.life + 9999;
                            target.SimpleStrikeNPC(executeDmg, player.direction, crit: false, knockBack: 0f, damageType: DamageClass.Generic);
                            if (target.life <= 0) mp.NotifyKillFromAugment(target, executeDmg);
                        }
                        mp.HealFromAugment(50f);
                        SpawnDust(target.Center, DustID.RedTorch, 8);
                    }
                    break;

                case "TapDancer":
                    mp.tapDancerStacks++;
                    mp.tapDancerTimer = TapDancerDuration;
                    break;

                case "MasterofDuality":
                    mp.masterDualityStacks++;
                    mp.masterDualityTimer = MasterDualityDuration;
                    break;
            }
        }

        // ============ 工具 ============

        private static void SpawnDust(Vector2 center, int dustId, int count)
        {
            for (int i = 0; i < count; i++)
            {
                Dust d = Dust.NewDustDirect(center - Vector2.One * 8f, 16, 16, dustId);
                d.velocity = Main.rand.NextVector2Circular(4f, 4f);
                d.noGravity = true;
                d.scale = 1.2f;
            }
        }
    }
}
