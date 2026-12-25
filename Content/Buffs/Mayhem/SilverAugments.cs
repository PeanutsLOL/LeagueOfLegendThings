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
    /// 白银增幅器 — 取自 op.gg / LoL Wiki 的 ARAM: Mayhem 当前列表。
    /// 已过滤掉依赖英雄技能、召唤师技能、装备任务、友军/地形等当前尚未实现的内容。
    /// </summary>
    public static class SilverAugments
    {
        /// <summary>所有白银增幅器的内部名称（按 op.gg 当前白银池筛选）</summary>
        public static readonly string[] AllAugments = new[]
        {
            "BluntForce",        // 大力：+20% AD
            "ForgedByTheMaster", // 大师铸就：装备与增幅器伤害 +45%
            "Deft",              // 灵巧：+60% 攻速
            "Erosion",           // 侵蚀：命中削甲/魔抗，最多 20 层
            "DiveBomber",        // 俯冲轰炸：阵亡时爆炸，20% 目标最大生命真实伤害
            "DontBlink",         // 唯快不破：比目标移速快时按差值增伤
            "EscAPADe",          // 魔法转物理：AP 转额外 AD，+15% 总 AD
            "ADAPt",             // 物理转魔法：额外 AD 转 AP，+15% AP
            "EscapePlan",        // 逃跑计划：35% 生命以下获得护盾/移速/缩小
            "FirstAidKit",       // 急救用具：+20% 治疗和护盾强度
            "Goredrink",         // 渴血：+15% 全能吸血
            "Homeguard",         // 家园卫士：+100% 移速，受伤后失效 6 秒
            "HeavyHitter",       // 重量级打击手：攻击追加 3.5% 最大生命物理伤害
            "LightemUp",         // 点亮他们！：叠层时在身后凝聚弹体，叠满 4 层后直线发射追踪飞弹
            "KillSecured",       // 杀意翻涌：附近有低血量敌人时 +60% 移速
            "LonelyWarrior",     // 孤勇者：附近每个敌人提供攻速/护甲/魔抗
            "MindtoMatter",      // 由心及物：获得 50% 最大法力值的最大生命
            "Stats",             // 属性！：获得 2 个属性锻造器
            "TransmuteGold",     // 质变：黄金阶：获得 1 个随机黄金增幅器
            "Typhoon",           // 台风：攻击向命中的目标发射飞弹，固定 10–30（随等级）物理伤害
            "Zealot",            // 狂热者：攻击速度与暴击率随 AP 提升
            "WitchfulThinking",  // 巫师式思考：随等级获得 20~80 AP（按比例换算）
            "TankItOrLeaveIt"    // 会心防御：+25% 暴击率，暴击率提供 20% 减伤概率
        };

        /// <summary>随机抽取一个白银增幅器</summary>
        public static string Roll() => AllAugments[Main.rand.Next(AllAugments.Length)];

        // ============ 被动 / 每帧属性 ============

        public static void ApplyMaxLifePassive(MayhemPlayer mp)
        {
            if (mp == null || mp.HasShardholder || mp.SilverAugment != "MindtoMatter") return;
            Player player = mp.Player;
            player.statLifeMax2 += (int)(player.statManaMax2 * 0.50f);
        }

        public static void ApplyPassive(MayhemPlayer mp)
        {
            if (mp == null || mp.HasShardholder || string.IsNullOrEmpty(mp.SilverAugment)) return;
            Player player = mp.Player;

            switch (mp.SilverAugment)
            {
                case "BluntForce":
                    AdApHelper.AddAd(player, 0.20f);
                    break;

                case "ForgedByTheMaster":
                    // Terraria 的玩家伤害均来自武器 / 饰品 / 符文 / 增幅器，这里以全伤害 +45% 对应
                    player.GetDamage(DamageClass.Generic) += 0.45f;
                    break;

                case "Deft":
                    player.GetAttackSpeed(DamageClass.Melee) += 0.60f;
                    player.GetAttackSpeed(DamageClass.Ranged) += 0.60f;
                    break;

                case "Erosion":
                    if (mp.erosionTimer > 0)
                    {
                        mp.erosionTimer--;
                        if (mp.erosionTimer == 0) mp.erosionStacks = 0;
                    }
                    else if (mp.erosionStacks != 0)
                    {
                        mp.erosionStacks = 0;
                    }
                    break;

                case "EscapePlan":
                    if (mp.escapePlanCooldown > 0) mp.escapePlanCooldown--;
                    if (mp.escapePlanTimer > 0)
                    {
                        mp.escapePlanTimer--;
                        player.moveSpeed += 1.50f;
                    }
                    if (mp.escapePlanCooldown <= 0 && player.statLife < player.statLifeMax2 * 0.35f)
                    {
                        int shield = Math.Max(1, (int)(player.statLifeMax2 * 0.65f));
                        mp.HealFromAugment(shield);
                        player.moveSpeed += 1.50f;
                        mp.escapePlanTimer = 5 * 60;
                        mp.escapePlanCooldown = 75 * 60;

                        for (int i = 0; i < 8; i++)
                        {
                            Dust d = Dust.NewDustDirect(player.position, player.width, player.height, DustID.SpectreStaff);
                            d.velocity = Main.rand.NextVector2Circular(4f, 4f);
                            d.noGravity = true;
                            d.scale = 1.2f;
                        }
                    }
                    break;

                case "Homeguard":
                    if (mp.homeguardHitTimer > 0)
                    {
                        mp.homeguardHitTimer--;
                    }
                    else
                    {
                        player.moveSpeed += 1.00f;
                    }
                    break;

                case "KillSecured":
                    if (HasLowHealthEnemyNearby(player, 1200f))
                        player.moveSpeed += 0.60f;
                    break;

                case "LonelyWarrior":
                    int nearby = CountNearbyEnemies(player, 600f, 5);
                    if (nearby > 0)
                    {
                        float asBonus = 0.15f * nearby;
                        player.GetAttackSpeed(DamageClass.Melee) += asBonus;
                        player.GetAttackSpeed(DamageClass.Ranged) += asBonus;
                        player.statDefense += 10 * nearby;
                    }
                    break;

                case "WitchfulThinking":
                    // 20~80 AP 按 1 AP = 0.25% AP 换算，随基础最大生命（等级）成长
                    AdApHelper.AddAp(player, AdApHelper.LevelLerp(player, 0.05f, 0.20f));
                    break;

                case "TankItOrLeaveIt":
                    player.GetCritChance(DamageClass.Generic) += 25f;
                    break;
            }
        }

        /// <summary>
        /// 在所有层级的被动应用后结算：读取最终 AD / AP（包含棱彩 Hand of Baron、Goliath、Ominous Pact 等）。
        /// </summary>
        public static void ApplyLatePassive(MayhemPlayer mp)
        {
            if (mp == null || mp.HasShardholder || string.IsNullOrEmpty(mp.SilverAugment)) return;
            Player player = mp.Player;

            switch (mp.SilverAugment)
            {
                case "ADAPt":
                    // 额外 AD → AP（1 AP / 0.6 额外 AD），并按百分比模型补 15% AP
                    AdApHelper.AddAp(player, AdApHelper.GetPhysicalBonus(player) / 0.60f + 0.15f);
                    break;

                case "EscAPADe":
                    // AP → 额外 AD（1 额外 AD / 1.66 AP），并补 15% 总 AD
                    AdApHelper.AddAd(player, AdApHelper.GetMagicalBonus(player) / 1.66f + 0.15f);
                    break;

                case "Zealot":
                    float ap = AdApHelper.GetMagicalBonus(player);
                    float zealotAs = 0.35f + 0.05f * ap;
                    player.GetAttackSpeed(DamageClass.Melee) += zealotAs;
                    player.GetAttackSpeed(DamageClass.Ranged) += zealotAs;
                    player.GetCritChance(DamageClass.Generic) += 25f + 5f * ap;
                    break;
            }
        }

        // ============ 命中前修正 ============

        public static void ModifyHitNPC(MayhemPlayer mp, NPC target, ref NPC.HitModifiers modifiers, bool magicalHit)
        {
            if (mp == null || mp.HasShardholder || string.IsNullOrEmpty(mp.SilverAugment)) return;

            switch (mp.SilverAugment)
            {
                case "Erosion":
                    // 侵蚀的护甲穿透只在物理命中生效；魔法/召唤命中只走法术穿透（穿甲与法穿分开）
                    if (magicalHit) break;
                    float pen = Math.Min(0.30f, mp.erosionStacks * 0.015f);
                    modifiers.ScalingArmorPenetration += pen;
                    break;

                case "DontBlink":
                    // 每比目标多 10 移速 → +1% 伤害（Terraria 中把玩家移速映射到 330 基准）
                    Player player = mp.Player;
                    float playerMs = player.moveSpeed * 330f;
                    float targetMs = 300f + target.velocity.Length() * 60f;
                    float diff = playerMs - targetMs;
                    if (diff > 0f)
                    {
                        float bonus = Math.Min(0.50f, diff / 10f * 0.01f);
                        modifiers.ScalingBonusDamage += bonus;
                    }
                    break;
            }
        }

        // ============ 命中效果 ============

        public static void OnHitNPC(MayhemPlayer mp, NPC target, NPC.HitInfo hit, int damageDone)
        {
            if (mp == null || mp.HasShardholder || string.IsNullOrEmpty(mp.SilverAugment)) return;
            if (target.lifeMax <= 5 || target.friendly) return;
            Player player = mp.Player;

            switch (mp.SilverAugment)
            {
                case "Erosion":
                    if (mp.erosionStacks < 20) mp.erosionStacks++;
                    mp.erosionTimer = 4 * 60;
                    break;

                case "LightemUp":
                    if (Main.myPlayer != player.whoAmI) break;

                    // 每叠 1 层，在角色身后的弧形上出现 1 枚弹体（纯视觉，不可被命中）。
                    // 叠满 4 层后，这一组进入等待队列（60f 后发射）；当前叠层立即从 0 开始，
                    // 因此等待期间继续命中仍能正常凝聚下一组飞弹。
                    mp.lightemUpStacks++;
                    SpawnLightemUpOrb(player, mp.lightemUpStacks - 1, mp.lightemUpBatchId);
                    if (mp.lightemUpStacks >= 4)
                    {
                        mp.lightemUpPending.Add(new MayhemPlayer.LightemUpPendingVolley
                        {
                            BatchId = mp.lightemUpBatchId,
                            FireDelay = LightemUpVolleyDelayFrames
                        });
                        mp.lightemUpStacks = 0;
                        mp.lightemUpBatchId = mp.lightemUpNextBatchId++;
                    }
                    break;

                case "HeavyHitter":
                    int heavyDmg = Math.Max(1, (int)(player.statLifeMax2 * 0.035f));
                    target.SimpleStrikeNPC(heavyDmg, player.direction, crit: false, knockBack: 0f, damageType: DamageClass.Generic);
                    if (target.life <= 0) mp.NotifyKillFromAugment(target, heavyDmg);
                    break;

                case "Typhoon":
                    // 和暴击飞弹一样朝本次命中的目标发射，保证左右两侧的命中都稳定触发，
                    // 也避免“另一名敌人”在下方时飞弹被拉去向下飞。
                    // 造成固定 10–30（随等级）物理伤害，不再按本次伤害的百分比计算。
                    int typhoonDmg = Math.Max(1, (int)MathF.Round(AdApHelper.LevelLerp(player, 10f, 30f)));
                    Vector2 typhoonDir = player.DirectionTo(target.Center);
                    if (typhoonDir == Vector2.Zero) typhoonDir = new Vector2(player.direction, 0f);
                    // 与致命节奏一致：按 0 / 1 交替选择弧线方向
                    float typhoonArcSide = mp.TakeNextTyphoonMissileArcSide();

                    // 弹道代码块复制自致命节奏投射物（抛物线 → 追踪）。
                    Projectile.NewProjectile(
                        new EntitySource_OnHit(player, target),
                        player.Center,
                        typhoonDir * 10f,
                        ModContent.ProjectileType<TyphoonMissileProjectile>(),
                        typhoonDmg,
                        0f,
                        player.whoAmI,
                        typhoonArcSide,
                        0f);
                    break;
            }
        }

        // ============ 受击效果 ============

        public static void OnHurt(MayhemPlayer mp, Player.HurtInfo info)
        {
            if (mp == null || mp.HasShardholder || string.IsNullOrEmpty(mp.SilverAugment)) return;

            switch (mp.SilverAugment)
            {
                case "Homeguard":
                    if (info.Damage > 0) mp.homeguardHitTimer = 6 * 60;
                    break;
            }
        }

        // ============ 阵亡效果 ============

        public static void OnDeath(MayhemPlayer mp)
        {
            if (mp == null || mp.HasShardholder || mp.SilverAugment != "DiveBomber") return;
            Player player = mp.Player;
            Vector2 center = player.Center;

            foreach (NPC npc in Main.npc)
            {
                if (npc == null || !npc.active || npc.friendly || npc.lifeMax <= 5) continue;
                if (Vector2.DistanceSquared(center, npc.Center) > 500f * 500f) continue;

                int dmg = Math.Max(1, (int)MathF.Round(npc.lifeMax * 0.20f));
                npc.SimpleStrikeNPC(dmg, 0, crit: false, knockBack: 0f, damageType: DamageClass.Generic);
                if (npc.life <= 0) mp.NotifyKillFromAugment(npc, dmg);
                SpawnDust(npc.Center, DustID.Torch, 5);
            }
            SpawnDust(center, DustID.Torch, 12);
        }

        // ============ 工具 ============

        // ============ 点亮他们！：身后弹体弧形与发射 ============

        public const int LightemUpVolleyDelayFrames = 60;
        private const float LightemUpOrbCenterDistance = 26f;
        public const float LightemUpOrbRadius = 44f;
        // 按弧线从左到右依次出现：第 1 枚在最左，之后依次向右补满
        private static readonly float[] LightemUpOrbAngleDegrees = { -52f, -22f, 22f, 52f };

        public static Vector2 GetLightemUpAimDirection(Player player)
        {
            Vector2 toMouse = Main.MouseWorld - player.Center;
            if (toMouse.LengthSquared() < 1f)
                return new Vector2(player.direction == 0 ? 1 : player.direction, 0f);
            return Vector2.Normalize(toMouse);
        }

        /// <summary>按当前角色/鼠标位置与给定的弧形基准角计算弹体位置（所有弹体位于同一弧线上）。</summary>
        public static Vector2 GetLightemUpOrbPosition(Player player, int slot, float arcBaseAngle)
        {
            slot = Math.Clamp(slot, 0, 3);
            Vector2 aim = GetLightemUpAimDirection(player);
            // 弧形圆心位于角色与鼠标指针的连线上（角色身后），且与角色距离固定
            Vector2 arcCenter = player.Center - aim * LightemUpOrbCenterDistance;
            // 弹体分布在以弧心为圆心、朝角色身后展开的圆弧上
            float angle = arcBaseAngle + MathHelper.ToRadians(LightemUpOrbAngleDegrees[slot]);
            return arcCenter + new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * LightemUpOrbRadius;
        }

        /// <summary>
        /// 某枚弹体是否仍属于有效批次（当前叠层中的槽位，或正在原地等待发射的某个满层批次）。
        /// 不再使用多层半径：所有等待中的弹体都停留在原弧位，新一组的弹体也在同样位置生成并叠加等待。
        /// </summary>
        public static bool IsLightemUpOrbValid(MayhemPlayer mp, int batchId, int slot)
        {
            if (mp == null || mp.HasShardholder || mp.SilverAugment != "LightemUp") return false;
            if (slot < 0 || slot >= 4) return false;

            if (batchId == mp.lightemUpBatchId)
                return slot < mp.lightemUpStacks;

            for (int i = 0; i < mp.lightemUpPending.Count; i++)
            {
                if (mp.lightemUpPending[i].BatchId == batchId)
                    return true;
            }
            return false;
        }

        public static void SpawnLightemUpOrb(Player player, int slot, int batchId)
        {
            slot = Math.Clamp(slot, 0, 3);
            int orbType = ModContent.ProjectileType<LightemUpOrbProjectile>();
            // 清理同一批次、同一槽位的旧视觉弹体，避免重复叠在一起
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile old = Main.projectile[i];
                if (!old.active || old.type != orbType || old.owner != player.whoAmI) continue;
                if ((int)old.ai[0] == slot && (int)old.ai[1] == batchId)
                    old.Kill();
            }
            MayhemPlayer mp = player.GetModPlayer<MayhemPlayer>();
            if (!mp.lightemUpArcInitialized)
            {
                Vector2 aim = GetLightemUpAimDirection(player);
                mp.lightemUpArcAngle = (-aim).ToRotation();
                mp.lightemUpArcAngularVel = 0f;
                mp.lightemUpArcInitialized = true;
            }
            Vector2 pos = GetLightemUpOrbPosition(player, slot, mp.lightemUpArcAngle);
            Projectile.NewProjectile(
                new EntitySource_OnHit(player, null),
                pos,
                Vector2.Zero,
                orbType,
                0,
                0f,
                player.whoAmI,
                slot,
                batchId,
                0f);
        }

        /// <summary>发射某一组已叠满并等待了 60f 的弹体；不影响其他等待批次和当前叠层。</summary>
        internal static void FireLightemUpVolley(MayhemPlayer mp, MayhemPlayer.LightemUpPendingVolley volley)
        {
            if (mp == null || volley == null) return;
            Player player = mp.Player;
            if (player == null || !player.active || player.dead) return;
            if (mp.HasShardholder || mp.SilverAugment != "LightemUp") return;

            float baseDmg = AdApHelper.LevelLerp(player, 44f, 320f);
            float ad = AdApHelper.GetPhysicalBonus(player);
            float ap = AdApHelper.GetMagicalBonus(player);
            int total = Math.Max(1, (int)MathF.Round(baseDmg * (1f + 1.40f * ad + 0.76f * ap)));
            int per = total / 4;
            int extra = total % 4;

            int orbType = ModContent.ProjectileType<LightemUpOrbProjectile>();
            Vector2[] positions = new Vector2[4];
            bool[] hasOrb = new bool[4];
            int[] orbIndices = { -1, -1, -1, -1 };
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile orb = Main.projectile[i];
                if (!orb.active || orb.type != orbType || orb.owner != player.whoAmI) continue;
                if ((int)orb.ai[1] != volley.BatchId) continue;
                int slot = (int)orb.ai[0];
                if (slot < 0 || slot >= 4 || hasOrb[slot]) continue;
                positions[slot] = orb.Center;
                hasOrb[slot] = true;
                orbIndices[slot] = i;
            }

            // 兜底：若某个视觉弹体缺失，按当前弧形状态推算位置
            Vector2 aim = GetLightemUpAimDirection(player);
            float fallbackAngle = mp.lightemUpArcInitialized ? mp.lightemUpArcAngle : (-aim).ToRotation();
            for (int i = 0; i < 4; i++)
            {
                if (!hasOrb[i])
                    positions[i] = GetLightemUpOrbPosition(player, i, fallbackAngle);
            }

            int missileType = ModContent.ProjectileType<LightemUpMissileProjectile>();
            for (int i = 0; i < 4; i++)
            {
                int dmg = per + (i < extra ? 1 : 0);
                if (dmg < 1) dmg = 1;
                // 直线出膛：初速度沿鼠标瞄准方向；进入追踪后使用致命节奏同款转向/加速系数
                Projectile.NewProjectile(
                    new EntitySource_OnHit(player, null),
                    positions[i],
                    aim * 10f,
                    missileType,
                    dmg,
                    0f,
                    player.whoAmI,
                    0f,
                    0f,
                    0f);
            }

            // 视觉弹体化为真正的飞弹：移除这一批弹体（触发其金色消散粒子）
            for (int i = 0; i < 4; i++)
            {
                if (hasOrb[i] && orbIndices[i] >= 0 && Main.projectile[orbIndices[i]].active)
                    Main.projectile[orbIndices[i]].Kill();
            }
        }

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

        private static bool HasLowHealthEnemyNearby(Player player, float range)
        {
            float rangeSq = range * range;
            foreach (NPC npc in Main.npc)
            {
                if (npc == null || !npc.active || npc.friendly || npc.lifeMax <= 5) continue;
                if (npc.life >= npc.lifeMax * 0.40f) continue;
                if (Vector2.DistanceSquared(player.Center, npc.Center) <= rangeSq) return true;
            }
            return false;
        }

        private static int CountNearbyEnemies(Player player, float range, int cap)
        {
            int count = 0;
            float rangeSq = range * range;
            foreach (NPC npc in Main.npc)
            {
                if (npc == null || !npc.active || npc.friendly || npc.lifeMax <= 5) continue;
                if (Vector2.DistanceSquared(player.Center, npc.Center) > rangeSq) continue;
                if (++count >= cap) break;
            }
            return count;
        }

    }
}
