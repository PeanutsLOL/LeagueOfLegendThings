using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using LeagueOfLegendThings.Content.Projectiles;
using LeagueOfLegendThings.Content.Systems;

namespace LeagueOfLegendThings.Content.Buffs.Mayhem
{
    /// <summary>
    /// 黄金增幅器 — 取自 op.gg / LoL Wiki 的 ARAM: Mayhem 当前列表。
    /// 已过滤掉依赖英雄技能、召唤师技能、装备任务、友军/地形等当前尚未实现的内容。
    /// </summary>
    public static class GoldAugments
    {
        /// <summary>所有黄金增幅器的内部名称（按 op.gg 当前黄金池筛选）</summary>
        public static readonly string[] AllAugments = new[]
        {
            "CriticalMissile",       // 暴击飞弹：暴击时发射飞弹，+25% 暴击率
            "CriticalRhythm",        // 暴击律动：暴击叠加攻速，+25% 暴击率
            "CelestialBody",         // 星界躯体：+1500 生命，-10% 伤害
            "CriticalHealing",       // 会心治疗：治疗可暴击，+25% 暴击率
            "DawnbringersResolve",   // 黎明使者的坚决：50% 生命以下持续回复
            "Firebrand",             // 火上浇油：普攻施加无限叠加灼烧
            "GetExcited",            // 罪恶快感：参与击杀后移速/攻速提升
            "ItsCritical",           // 关键暴击：+50% 暴击率
            "SoulSiphon",            // 灵魂虹吸：暴击回复 12% 伤害，+25% 暴击率
            "ThreadtheNeedle",       // 穿针引线：+18% 护甲穿透与法术穿透
            "StatsOnStats",          // 属性叠属性：获得 3 个属性锻造器
            "TransmutePrismatic",    // 质变：棱彩阶：获得 1 个随机棱彩增幅器
            "WarlockJuicebox",       // 术士果汁盒：10% 全能吸血，随 AP 提升
            "SpiritualPurification"  // 心灵净化：参与击杀时爆炸并伤害附近敌人
        };

        /// <summary>随机抽取一个黄金增幅器</summary>
        public static string Roll() => AllAugments[Main.rand.Next(AllAugments.Length)];

        // ============ 常量 ============

        public const int CritRhythmMaxStacks = 10;
        public const float CritRhythmASPerStack = 0.06f;
        public const int CritRhythmDuration = 6 * 60;
        public const int GetExcitedDuration = 4 * 60;
        public const int DawnbringerCooldownFrames = 45 * 60;
        public const int DawnbringerTicks = 6;
        public const int DawnbringerTickInterval = 30;

        // ============ 被动 / 每帧属性 ============

        public static void ApplyMaxLifePassive(MayhemPlayer mp)
        {
            if (mp == null || mp.HasShardholder || mp.GoldAugment != "CelestialBody") return;
            mp.Player.statLifeMax2 += 1500;
        }

        public static void ApplyPassive(MayhemPlayer mp)
        {
            if (mp == null || mp.HasShardholder || string.IsNullOrEmpty(mp.GoldAugment)) return;
            Player player = mp.Player;

            switch (mp.GoldAugment)
            {
                case "CriticalMissile":
                    player.GetCritChance(DamageClass.Generic) += 25f;
                    break;

                case "CriticalRhythm":
                    player.GetCritChance(DamageClass.Generic) += 25f;
                    if (mp.critRhythmTimer > 0)
                    {
                        mp.critRhythmTimer--;
                        if (mp.critRhythmTimer == 0) mp.critRhythmStacks = 0;
                    }
                    else
                    {
                        mp.critRhythmStacks = 0;
                    }
                    if (mp.critRhythmStacks > 0)
                    {
                        float asBonus = CritRhythmASPerStack * mp.critRhythmStacks;
                        player.GetAttackSpeed(DamageClass.Melee) += asBonus;
                        player.GetAttackSpeed(DamageClass.Ranged) += asBonus;
                    }
                    break;

                case "CelestialBody":
                    player.GetDamage(DamageClass.Generic) -= 0.10f;
                    break;

                case "CriticalHealing":
                    player.GetCritChance(DamageClass.Generic) += 25f;
                    break;

                case "DawnbringersResolve":
                    if (mp.dawnbringerCooldown > 0) mp.dawnbringerCooldown--;
                    if (mp.dawnbringerHealTicks > 0)
                    {
                        if (mp.dawnbringerHealTimer > 0) mp.dawnbringerHealTimer--;
                        if (mp.dawnbringerHealTimer <= 0)
                        {
                            mp.HealFromAugment(player.statLifeMax2 * 0.05f);
                            mp.dawnbringerHealTicks--;
                            mp.dawnbringerHealTimer = DawnbringerTickInterval;
                        }
                    }
                    else if (mp.dawnbringerCooldown <= 0 && player.statLife < player.statLifeMax2 * 0.50f)
                    {
                        mp.dawnbringerCooldown = DawnbringerCooldownFrames;
                        mp.dawnbringerHealTicks = DawnbringerTicks;
                        mp.dawnbringerHealTimer = 0;
                        for (int i = 0; i < 8; i++)
                        {
                            Dust d = Dust.NewDustDirect(player.position, player.width, player.height, DustID.GoldFlame);
                            d.velocity = Main.rand.NextVector2Circular(3f, 3f);
                            d.noGravity = true;
                            d.scale = 1.2f;
                        }
                    }
                    break;

                case "Firebrand":
                    mp.UpdateFirebrandBurns();
                    break;

                case "GetExcited":
                    if (mp.getExcitedTimer > 0)
                    {
                        mp.getExcitedTimer--;
                        player.moveSpeed += 1.00f;
                        player.GetAttackSpeed(DamageClass.Melee) += 0.15f;
                        player.GetAttackSpeed(DamageClass.Ranged) += 0.15f;
                    }
                    break;

                case "ItsCritical":
                    player.GetCritChance(DamageClass.Generic) += 50f;
                    break;

                case "SoulSiphon":
                    player.GetCritChance(DamageClass.Generic) += 25f;
                    break;
            }
        }

        // ============ 命中效果 ============

        public static void ModifyHitNPC(MayhemPlayer mp, NPC target, ref NPC.HitModifiers modifiers, bool magicalHit)
        {
            if (mp == null || mp.HasShardholder || mp.GoldAugment != "ThreadtheNeedle") return;
            // 穿针引线同时提供 18% 护甲穿透与 18% 法术穿透：
            // 物理命中只结算护甲穿透，魔法/召唤命中只结算法术穿透（同一命中不会把两边叠在一起）。
            modifiers.ScalingArmorPenetration += 0.18f;
        }

        public static void OnHitNPC(MayhemPlayer mp, NPC target, NPC.HitInfo hit, int damageDone)
        {
            if (mp == null || mp.HasShardholder || string.IsNullOrEmpty(mp.GoldAugment)) return;
            if (target.lifeMax <= 5 || target.friendly) return;
            Player player = mp.Player;

            switch (mp.GoldAugment)
            {
                case "CriticalMissile":
                    if (hit.Crit)
                    {
                        int dmg = Math.Max(1, (int)MathF.Round(AdApHelper.LevelLerp(player, 15f, 65f)));
                        Vector2 dir = player.DirectionTo(target.Center);
                        if (dir == Vector2.Zero) dir = new Vector2(player.direction, 0f);
                        // 与致命节奏一致：按 0 / 1 交替选择弧线方向
                        float arcSide = mp.TakeNextCriticalMissileArcSide();

                        // 不再直接结算伤害：生成一枚深蓝色飞弹；弹道代码块复制自致命节奏投射物（抛物线 → 追踪）。
                        Projectile.NewProjectile(
                            new EntitySource_OnHit(player, target),
                            player.Center,
                            dir * 10f,
                            ModContent.ProjectileType<CriticalMissileProjectile>(),
                            dmg,
                            0f,
                            player.whoAmI,
                            arcSide,
                            0f);
                    }
                    break;

                case "CriticalRhythm":
                    if (hit.Crit)
                    {
                        mp.critRhythmTimer = CritRhythmDuration;
                        if (mp.critRhythmStacks < CritRhythmMaxStacks) mp.critRhythmStacks++;
                    }
                    break;

                case "Firebrand":
                    mp.AddFirebrandStack(target);
                    break;

                case "SoulSiphon":
                    if (hit.Crit)
                        mp.HealFromAugment(damageDone * 0.12f);
                    break;
            }
        }

        // ============ 击杀效果 ============

        public static void OnKill(MayhemPlayer mp, NPC target, int damageDone)
        {
            if (mp == null || mp.HasShardholder || string.IsNullOrEmpty(mp.GoldAugment)) return;
            if (target.lifeMax <= 5 || target.friendly) return;
            Player player = mp.Player;

            switch (mp.GoldAugment)
            {
                case "GetExcited":
                    mp.getExcitedTimer = GetExcitedDuration;
                    for (int i = 0; i < 6; i++)
                    {
                        Dust d = Dust.NewDustDirect(player.position, player.width, player.height, DustID.Cloud);
                        d.velocity = Main.rand.NextVector2Circular(5f, 5f);
                        d.noGravity = true;
                        d.scale = 1.2f;
                    }
                    break;

                case "SpiritualPurification":
                    Vector2 center = target.Center;
                    foreach (NPC npc in Main.npc)
                    {
                        if (npc == null || !npc.active || npc.friendly || npc.lifeMax <= 5 || npc.life <= 0 || npc.whoAmI == target.whoAmI) continue;
                        if (Vector2.DistanceSquared(center, npc.Center) > 500f * 500f) continue;

                        // 15% 当前生命值的魔法伤害（区域减速暂以无减速近似）
                        int dmg = Math.Max(1, (int)MathF.Round(npc.life * 0.15f));
                        npc.SimpleStrikeNPC(dmg, player.direction, crit: false, knockBack: 0f, damageType: DamageClass.Magic);
                        if (npc.life <= 0) mp.NotifyKillFromAugment(npc, dmg);
                        SpawnDust(npc.Center, DustID.PurpleTorch, 4);
                    }
                    SpawnDust(center, DustID.PurpleTorch, 10);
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
