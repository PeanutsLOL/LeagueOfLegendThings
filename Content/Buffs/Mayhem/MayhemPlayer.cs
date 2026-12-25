using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using LeagueOfLegendThings.Content.Config;
using LeagueOfLegendThings.Content.Items.Mayhem;
using LeagueOfLegendThings.Content.Projectiles;
using LeagueOfLegendThings.Content.Systems;
using LeagueOfLegendThings.Content.Systems.Equipment;
using LeagueOfLegendThings.Content.UI;

namespace LeagueOfLegendThings.Content.Buffs.Mayhem
{
    /// <summary>
    /// 海克斯大乱斗玩家类 — v2: 集成 StatShardSystem
    /// </summary>
    public class MayhemPlayer : ModPlayer
    {
        // ==================== 存档数据 ====================

        public string SilverAugment = "";
        public string GoldAugment = "";
        public string PrismaticAugment = "";

        /// <summary>Shardholder 增幅倍率 (1.0 = 未激活, 1.2-1.8 = 激活)</summary>
        public float ShardholderMultiplier = 1.0f;
        /// <summary>是否已选择 Shardholder</summary>
        public bool HasShardholder;

        /// <summary>已选择的碎片 ID 列表（用于存档）</summary>
        public List<string> TakenShardIds = new();
        /// <summary>已选择碎片的数值列表（与 IDs 一一对应）</summary>
        public List<float> TakenShardValues = new();
        /// <summary>Faith 碎片生成的子碎片 ID（每 2 个对应一个 Faith 选择）</summary>
        public List<string> FaithSubShardIds = new();
        /// <summary>Faith 碎片生成的子碎片数值（与 FaithSubShardIds 一一对应）</summary>
        public List<float> FaithSubShardValues = new();
        /// <summary>已购买铁砧总次数</summary>
        public int TotalShardsTaken;

        // ==================== 伤害类型转换（ADAPt / EscAPADe） ====================

        private Item _convertedTypeItem;
        private DamageClass _convertedTypeOriginal;
        private DamageClass _convertedTypeTarget;

        /// <summary>当前被临时转换了 DamageType 的手持物品（用于弹幕生成时同步类型）。</summary>
        public Item ConvertedTypeItem => _convertedTypeItem;
        /// <summary>当前转换后的伤害类型（Magic / Summon 或物理类型）。</summary>
        public DamageClass ConvertedTypeTarget => _convertedTypeTarget;

        private int _nextCriticalMissileArcSide;
        private int _nextTyphoonMissileArcSide;

        /// <summary>与致命节奏投射物一致：暴击飞弹单独按 0 / 1 交替选择弧线方向。</summary>
        public float TakeNextCriticalMissileArcSide()
        {
            float side = _nextCriticalMissileArcSide;
            _nextCriticalMissileArcSide ^= 1;
            return side;
        }

        /// <summary>与致命节奏投射物一致：台风飞弹单独按 0 / 1 交替选择弧线方向。</summary>
        public float TakeNextTyphoonMissileArcSide()
        {
            float side = _nextTyphoonMissileArcSide;
            _nextTyphoonMissileArcSide ^= 1;
            return side;
        }

        // ==================== 缓存的碎片属性（一次性计算，避免无限累加） ====================
        private int _cachedDefense, _cachedMaxLife, _cachedMaxMana;
        private float _cachedMaxLifePct; // 棱彩百分比生命值
        // AD / AP 现在表示固定点数（1–5 每片），直接加到对应武器伤害上
        private float _cachedAD, _cachedAP;
        private float _cachedAtkSpd, _cachedCritChance, _cachedMoveSpd, _cachedLifeSteal;
        internal float CachedLifeSteal => _cachedLifeSteal; // LeechPoolCollector 读取

        // ==================== 运行时状态 ====================
        internal int erosionStacks, erosionTimer;
        internal int critRhythmTimer, critRhythmStacks;
        internal int escapePlanCooldown, escapePlanTimer;
        internal int getExcitedTimer;
        internal int homeguardHitTimer;
        internal int lightemUpStacks;
        internal int lightemUpBatchId;
        internal int lightemUpNextBatchId = 1;
        internal readonly List<LightemUpPendingVolley> lightemUpPending = new();
        internal float lightemUpArcAngle;
        internal float lightemUpArcAngularVel;
        internal bool lightemUpArcInitialized;
        internal int dawnbringerCooldown, dawnbringerHealTicks, dawnbringerHealTimer;
        internal int tapDancerStacks, tapDancerTimer;
        internal int masterDualityStacks, masterDualityTimer;
        private bool diveBomberTriggered;
        private bool _devSelection;
        private int tierCheckCooldown;

        private sealed class FirebrandBurn
        {
            public int NpcIndex;
            public int Stacks;
            public int Duration;
            public int TickTimer;
        }

        /// <summary>“点亮他们！”已叠满、正在等待发射的一组 4 发弹体。</summary>
        internal sealed class LightemUpPendingVolley
        {
            public int BatchId;
            public int FireDelay;
        }

        private readonly List<FirebrandBurn> _firebrandBurns = new();
        private readonly HashSet<int> _killNotifiedThisTick = new();
        private readonly Dictionary<int, int> _preHitLife = new();

        // ==================== 生命周期 ====================

        public override void OnEnterWorld()
        {
            RestoreConvertedItemType();
            if (!ModContent.GetInstance<RuneConfig>().EnableAramMayhemRune) return;
            NormalizeLegacyAugments();
            diveBomberTriggered = false;
            _devSelection = false;
            ResetCombatState();
            _firebrandBurns.Clear();
            var save = ModContent.GetInstance<MayhemSaveSystem>();
            RefreshSaveTiers(save);
            RecalcCachedStats(); // 加载存档后重新计算缓存
            if (Main.myPlayer == Player.whoAmI)
            {
                if (ModContent.GetInstance<RuneConfig>().DeveloperMode)
                    Main.NewText(Language.GetTextValue(
                        "Mods.LeagueOfLegendThings.MayhemAugments.UI.DevHintChat"), 190, 220, 255);
                RequestMissingAugments(save);
            }
        }

        public override void PostUpdate()
        {
            if (!ModContent.GetInstance<RuneConfig>().EnableAramMayhemRune) return;

            if (Main.myPlayer == Player.whoAmI)
            {
                _killNotifiedThisTick.Clear();
                ConsumeAugmentSelection();
                ConsumeShardSelection();

                // 点亮他们！：身后的弧形以当前“角色→鼠标”的反方向为基准，
                // 弧心始终位于角色—鼠标连线上且距角色固定；弧形朝向用阻尼弹簧跟随，产生轻微惯性。
                if (lightemUpStacks > 0 || lightemUpPending.Count > 0)
                {
                    float targetArcAngle = (-SilverAugments.GetLightemUpAimDirection(Player)).ToRotation();
                    if (!lightemUpArcInitialized)
                    {
                        lightemUpArcAngle = targetArcAngle;
                        lightemUpArcAngularVel = 0f;
                        lightemUpArcInitialized = true;
                    }
                    float diff = MathHelper.WrapAngle(targetArcAngle - lightemUpArcAngle);
                    // 角速度阻尼：惯性约为原来的 3 倍，弧形朝向明显滞后且几乎不回摆
                    lightemUpArcAngularVel = lightemUpArcAngularVel * 0.50f + diff * 0.08f;
                    lightemUpArcAngle = MathHelper.WrapAngle(lightemUpArcAngle + lightemUpArcAngularVel);
                }

                // 点亮他们！：满 4 层的每组弹体等待 60f 后再直线发射；
                // 等待期间当前这一组已重置，新的命中仍会正常叠层并凝聚下一组弹体。
                for (int i = 0; i < lightemUpPending.Count; )
                {
                    LightemUpPendingVolley volley = lightemUpPending[i];
                    volley.FireDelay--;
                    if (volley.FireDelay <= 0)
                    {
                        SilverAugments.FireLightemUpVolley(this, volley);
                        lightemUpPending.RemoveAt(i);
                    }
                    else
                    {
                        i++;
                    }
                }

                if (lightemUpStacks == 0 && lightemUpPending.Count == 0)
                {
                    lightemUpArcAngularVel = 0f;
                    lightemUpArcInitialized = false;
                }

                if (tierCheckCooldown <= 0)
                {
                    tierCheckCooldown = 60;
                    var save = ModContent.GetInstance<MayhemSaveSystem>();
                    bool oldG = save.GoldTierUnlocked, oldP = save.PrismaticTierUnlocked;
                    RefreshSaveTiers(save);
                    if (oldG != save.GoldTierUnlocked || oldP != save.PrismaticTierUnlocked)
                        RequestMissingAugments(save);
                }
                else tierCheckCooldown--;
            }
        }

        /// <summary>
        /// 在引擎重建装备属性后注入碎片加成。
        /// UpdateEquips 每帧仅调用一次，statDefense 等已从零重建，直接 += 不会累积。
        /// </summary>
        public override void UpdateEquips()
        {
            if (!ModContent.GetInstance<RuneConfig>().EnableAramMayhemRune) return;

            RecalcCachedStats();

            if (TakenShardIds.Count == 0) return;

            Player.statDefense += _cachedDefense;
            Player.statLifeMax2 += _cachedMaxLife;
            if (_cachedMaxLifePct > 0f)
                Player.statLifeMax2 += (int)(Player.statLifeMax2 * _cachedMaxLifePct);
            Player.statManaMax2 += _cachedMaxMana;
            // AD / AP 固定点数分别加到物理 / 魔法与召唤武器伤害上
            AdApHelper.AddFlatAd(Player, _cachedAD);
            AdApHelper.AddFlatAp(Player, _cachedAP);
            Player.GetAttackSpeed(DamageClass.Melee)  += _cachedAtkSpd;
            Player.GetAttackSpeed(DamageClass.Ranged) += _cachedAtkSpd;
            Player.GetCritChance(DamageClass.Generic) += (int)(_cachedCritChance * 100f);
            Player.moveSpeed += _cachedMoveSpd;
        }

        /// <summary>
        /// 在装备属性结算后、ItemCheck 之前执行：
        /// ADAPt 将手持物理武器的 DamageType 临时转为 Magic / Summon，使其真正按法师 / 召唤师加成计算；
        /// EscAPADe 将手持纯魔法武器的 DamageType 临时转为物理类型，使其按 AD 加成计算。
        /// 固定 AD / AP 点数也会按增幅器说明的比例转入转换后的伤害类型。
        /// </summary>
        public override void PostUpdateEquips()
        {
            RestoreConvertedItemType();

            if (ModContent.GetInstance<RuneConfig>().EnableAramMayhemRune && !HasShardholder && !string.IsNullOrEmpty(SilverAugment))
                ApplyHeldWeaponConversion();

            // ADAPt/EscAPADe 已在上面改变 HeldItem.DamageType（并转移固定点）；
            // 先按转换后的有效类型刷新武器面板/AD/AP 与增伤归属缓存，再做伤害类别注入，
            // 避免缓存与注入沿用转换前的武器类型（Copilot review PR #3）。
            Player.GetModPlayer<EquipmentPlayer>().RefreshOffenseFromHeldWeapon();

            // 2026-12-25 直接 AD/AP 改版 + 伤害类别注入恢复：
            // 先由 EquipmentPlayer.UpdateEquips 以未注入的原始面板 W 结算最终 AD/AP 与 P=min(W, y(x))，
            // 再在类型转换之后把 AD/AP 换算成物理/魔法伤害类别 Additive 增伤注入（bonus = stat/(stat+200)），
            // 使武器命中、吃 GetPhysicalBonus/GetMagicalBonus 的符文/增幅器都吃到 AD/AP 增伤。
            EquipmentStatSystem.ApplyOffense(Player);
        }

        /// <summary>
        /// ADAPt 把物理武器临时转为 Magic/Summon，EscAPADe 把纯魔法武器临时转为物理类型；
        /// 并把固定 AD/AP 按增幅器比例转入转换后的伤害类型。
        /// </summary>
        private void ApplyHeldWeaponConversion()
        {
            Item held = Player.HeldItem;
            if (held == null || held.IsAir || held.damage <= 0) return;

            DamageClass target = null;
            float transferFlat = 0f;

            if (SilverAugment == "ADAPt" && !AdApHelper.IsMagicalWeapon(held))
            {
                target = AdApHelper.GetBestMagicalClass(Player, held);
                transferFlat = AdApHelper.GetPhysicalFlat(Player) / 0.60f; // 1 AP / 0.6 AD
            }
            else if (SilverAugment == "EscAPADe" && AdApHelper.IsPureMagicWeapon(held))
            {
                target = AdApHelper.GetBestPhysicalClass(Player, held);
                transferFlat = AdApHelper.GetMagicalFlat(Player) / 1.66f; // 1 AD / 1.66 AP
            }

            if (target == null || target == held.DamageType) return;

            _convertedTypeItem = held;
            _convertedTypeOriginal = held.DamageType;
            _convertedTypeTarget = target;
            held.DamageType = target;

            // 物理→魔法：把物理专属固定 AD 按比例转入目标法术类；魔法→物理：把法术专属固定 AP 按比例转入物理类。
            if (transferFlat > 0f)
                Player.GetDamage(target).Flat += transferFlat;
        }

        private void RestoreConvertedItemType()
        {
            if (_convertedTypeItem != null
                && _convertedTypeOriginal != null
                && _convertedTypeTarget != null
                && _convertedTypeItem.DamageType == _convertedTypeTarget)
            {
                _convertedTypeItem.DamageType = _convertedTypeOriginal;
            }
            _convertedTypeItem = null;
            _convertedTypeOriginal = null;
            _convertedTypeTarget = null;
        }

        public override void PostUpdateMiscEffects()
        {
            if (!ModContent.GetInstance<RuneConfig>().EnableAramMayhemRune) return;

            // 增幅器效果（Shardholder 激活时跳过）
            if (!HasShardholder)
            {
                // 先结算所有影响最大生命的被动，保证后续生命阈值 / 治疗量 / 百分比属性读取最终上限
                SilverAugments.ApplyMaxLifePassive(this);
                GoldAugments.ApplyMaxLifePassive(this);
                PrismaticAugments.ApplyMaxLifePassive(this);
                SilverAugments.ApplyPassive(this);
                GoldAugments.ApplyPassive(this);
                PrismaticAugments.ApplyPassive(this);
                // 依赖其他增幅器属性的转换 / 缩放（ADAPt、escAPADe、Zealot）最后结算
                SilverAugments.ApplyLatePassive(this);
            }

            // 锻造器固定点与全部增幅器的 AD/AP/适应之力/AP%/转换已写入伤害类别：
            // 刷新最终 AD/AP 缓存，将海克斯贡献计入 FinalAd/FinalAp（HexAd/HexAp），并让 HUD/命令当前 tick 立即可见。
            Player.GetModPlayer<EquipmentPlayer>().RefreshOffenseAfterAugments();
        }

        public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone)
        {
            if (!ModContent.GetInstance<RuneConfig>().EnableAramMayhemRune) return;
            if (target.lifeMax <= 5 || target.friendly) return;

            // 碎片生命偷取 → 填入吸血池
            if (_cachedLifeSteal > 0f)
            {
                float stolen = damageDone * _cachedLifeSteal;
                if (stolen > 0f) Player.GetModPlayer<LeechPoolPlayer>().TryConsume(stolen);
            }

            if (HasShardholder) return; // Shardholder 激活时无增幅器效果

            float omnivamp = GetCurrentOmnivamp();
            if (damageDone > 0 && omnivamp > 0f)
                HealFromAugment(damageDone * omnivamp);
            SilverAugments.OnHitNPC(this, target, hit, damageDone);
            GoldAugments.OnHitNPC(this, target, hit, damageDone);
            PrismaticAugments.OnHitNPC(this, target, hit, damageDone);
        }

        public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
        {
            if (!ModContent.GetInstance<RuneConfig>().EnableAramMayhemRune) return;
            if (target.lifeMax <= 5 || target.friendly) return;

            // 碎片生命偷取 → 填入吸血池
            if (_cachedLifeSteal > 0f)
            {
                float stolen = damageDone * _cachedLifeSteal;
                if (stolen > 0f) Player.GetModPlayer<LeechPoolPlayer>().TryConsume(stolen);
            }

            if (HasShardholder) return;

            float omnivamp = GetCurrentOmnivamp();
            if (damageDone > 0 && omnivamp > 0f)
                HealFromAugment(damageDone * omnivamp);
            // 增幅器飞弹（暴击飞弹 / 台风飞弹 / 点亮他们飞弹）的命中只结算飞弹自身伤害：
            // 不再触发白银、黄金、棱彩的命中效果，避免这些飞弹互相触发、重复叠层或递归生成。
            bool isAugmentMissile = proj.type == ModContent.ProjectileType<CriticalMissileProjectile>()
                || proj.type == ModContent.ProjectileType<TyphoonMissileProjectile>()
                || proj.type == ModContent.ProjectileType<LightemUpMissileProjectile>();
            if (!isAugmentMissile)
            {
                SilverAugments.OnHitNPC(this, target, hit, damageDone);
                GoldAugments.OnHitNPC(this, target, hit, damageDone);
                PrismaticAugments.OnHitNPC(this, target, hit, damageDone);
            }
        }

        public override void ModifyHitNPCWithItem(Item item, NPC target, ref NPC.HitModifiers modifiers)
        {
            if (!ModContent.GetInstance<RuneConfig>().EnableAramMayhemRune) return;
            RecordPreHitLife(target);
            if (HasShardholder) return;
            bool magical = item != null && AdApHelper.IsMagicalDamageClass(item.DamageType);
            SilverAugments.ModifyHitNPC(this, target, ref modifiers, magical);
            GoldAugments.ModifyHitNPC(this, target, ref modifiers, magical);
            PrismaticAugments.ModifyHitNPC(this, target, ref modifiers);
        }

        public override void ModifyHitNPCWithProj(Projectile proj, NPC target, ref NPC.HitModifiers modifiers)
        {
            if (!ModContent.GetInstance<RuneConfig>().EnableAramMayhemRune) return;
            RecordPreHitLife(target);
            if (HasShardholder) return;
            bool magical = proj != null && AdApHelper.IsMagicalDamageClass(proj.DamageType);
            SilverAugments.ModifyHitNPC(this, target, ref modifiers, magical);
            GoldAugments.ModifyHitNPC(this, target, ref modifiers, magical);
            PrismaticAugments.ModifyHitNPC(this, target, ref modifiers);
        }

        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            if (!ModContent.GetInstance<RuneConfig>().EnableAramMayhemRune) return;
            if (target.lifeMax <= 5 || target.friendly) return;
            if (HasShardholder) return;
            if (!hit.InstantKill && target.life <= 0)
                NotifyKillFromAugment(target, damageDone);
        }

        public override void PostHurt(Player.HurtInfo info)
        {
            if (!ModContent.GetInstance<RuneConfig>().EnableAramMayhemRune) return;
            if (HasShardholder) return;
            SilverAugments.OnHurt(this, info);
        }

        public override void ModifyHitByNPC(NPC npc, ref Player.HurtModifiers modifiers)
        {
            ApplyTankItOrLeaveIt(ref modifiers);
        }

        public override void ModifyHitByProjectile(Projectile proj, ref Player.HurtModifiers modifiers)
        {
            ApplyTankItOrLeaveIt(ref modifiers);
        }

        private void ApplyTankItOrLeaveIt(ref Player.HurtModifiers modifiers)
        {
            if (!ModContent.GetInstance<RuneConfig>().EnableAramMayhemRune) return;
            if (HasShardholder || SilverAugment != "TankItOrLeaveIt") return;

            // 会心防御：使用暴击率（最多 50%）进行一次判定，触发时使本次所受伤害降低 20%
            float chance = Math.Clamp(Player.GetCritChance(DamageClass.Generic) / 100f, 0f, 0.50f);
            if (Main.rand.NextFloat() < chance)
                modifiers.FinalDamage *= 0.80f;
        }

        public override void OnRespawn()
        {
            RestoreConvertedItemType();
            diveBomberTriggered = false;
        }

        public override void UpdateDead()
        {
            RestoreConvertedItemType();
            if (!ModContent.GetInstance<RuneConfig>().EnableAramMayhemRune) return;
            ResetCombatState();

            if (!HasShardholder && SilverAugment == "DiveBomber" && !diveBomberTriggered)
            {
                diveBomberTriggered = true;
                SilverAugments.OnDeath(this);
            }
        }

        // ==================== 存档 ====================

        public override void SaveData(TagCompound tag)
        {
            tag[nameof(SilverAugment)] = SilverAugment;
            tag[nameof(GoldAugment)] = GoldAugment;
            tag[nameof(PrismaticAugment)] = PrismaticAugment;
            tag[nameof(ShardholderMultiplier)] = ShardholderMultiplier;
            tag[nameof(HasShardholder)] = HasShardholder;
            tag[nameof(TakenShardIds)] = TakenShardIds;
            tag[nameof(TakenShardValues)] = TakenShardValues;
            tag[nameof(FaithSubShardIds)] = FaithSubShardIds;
            tag[nameof(FaithSubShardValues)] = FaithSubShardValues;
            tag[nameof(TotalShardsTaken)] = TotalShardsTaken;
        }

        public override void LoadData(TagCompound tag)
        {
            if (tag.ContainsKey(nameof(SilverAugment))) SilverAugment = tag.GetString(nameof(SilverAugment));
            if (tag.ContainsKey(nameof(GoldAugment))) GoldAugment = tag.GetString(nameof(GoldAugment));
            if (tag.ContainsKey(nameof(PrismaticAugment))) PrismaticAugment = tag.GetString(nameof(PrismaticAugment));
            if (tag.ContainsKey(nameof(ShardholderMultiplier))) ShardholderMultiplier = tag.GetFloat(nameof(ShardholderMultiplier));
            if (tag.ContainsKey(nameof(HasShardholder))) HasShardholder = tag.GetBool(nameof(HasShardholder));
            if (tag.ContainsKey(nameof(TotalShardsTaken))) TotalShardsTaken = tag.GetInt(nameof(TotalShardsTaken));

            if (tag.ContainsKey(nameof(TakenShardIds)))
            {
                var idList = tag.GetList<string>(nameof(TakenShardIds));
                TakenShardIds = new List<string>(idList);
            }
            if (tag.ContainsKey(nameof(TakenShardValues)))
            {
                var valList = tag.GetList<float>(nameof(TakenShardValues));
                TakenShardValues = new List<float>(valList);
            }
            if (tag.ContainsKey(nameof(FaithSubShardIds)))
            {
                var idList = tag.GetList<string>(nameof(FaithSubShardIds));
                FaithSubShardIds = new List<string>(idList);
            }
            if (tag.ContainsKey(nameof(FaithSubShardValues)))
            {
                var valList = tag.GetList<float>(nameof(FaithSubShardValues));
                FaithSubShardValues = new List<float>(valList);
            }

            // 迁移：旧存档的 Faith 没有子碎片数据，为其补全
            MigrateFaithSubShards();
            NormalizeLegacyAugments();
        }

        /// <summary>为旧存档中缺少子碎片的 Faith 补全随机数据</summary>
        private void MigrateFaithSubShards()
        {
            int faithCount = 0;
            foreach (var id in TakenShardIds)
                if (id.Contains("_Faith")) faithCount++;

            while (FaithSubShardIds.Count < faithCount * 2)
            {
                var (sub1, sub2) = StatShardSystem.GenerateFaithSubShards();
                FaithSubShardIds.Add(sub1.Id);
                FaithSubShardValues.Add(sub1.StatValue);
                FaithSubShardIds.Add(sub2.Id);
                FaithSubShardValues.Add(sub2.StatValue);
            }

            // 清理多余数据（玩家可能通过某种方式删除了 Faith 碎片）
            while (FaithSubShardIds.Count > faithCount * 2)
            {
                int last = FaithSubShardIds.Count - 1;
                FaithSubShardIds.RemoveAt(last);
                FaithSubShardValues.RemoveAt(last);
            }
        }

        /// <summary>重置所有属性锻造器数据（调试用）</summary>
        public void ResetAllShards()
        {
            TakenShardIds.Clear();
            TakenShardValues.Clear();
            FaithSubShardIds.Clear();
            FaithSubShardValues.Clear();
            TotalShardsTaken = 0;
            HasShardholder = false;
            ShardholderMultiplier = 1.0f;
            _cachedDefense = _cachedMaxLife = _cachedMaxMana = 0;
            _cachedMaxLifePct = 0f;
            _cachedAD = _cachedAP = 0f;
            _cachedAtkSpd = _cachedCritChance = _cachedMoveSpd = _cachedLifeSteal = 0f;
            ResetCombatState();
            _firebrandBurns.Clear();
        }

        /// <summary>
        /// 开发者模式：立即把指定层级的增幅器设为指定项。实际生效与属性奖励仍在 PostUpdate 的
        /// ConsumeAugmentSelection 中走正常流程，因此会正确触发属性 / 质变等附带效果。
        /// </summary>
        public bool TryDevSelectAugment(string tier, string augment, out string error)
        {
            error = "";
            if (!ModContent.GetInstance<RuneConfig>().DeveloperMode)
            {
                error = Language.GetTextValue("Mods.LeagueOfLegendThings.MayhemAugments.UI.DevDisabled");
                return false;
            }
            if (HasShardholder)
            {
                error = Language.GetTextValue("Mods.LeagueOfLegendThings.MayhemAugments.UI.DevShardholder");
                return false;
            }

            string[] pool = tier switch
            {
                "Silver" => SilverAugments.AllAugments,
                "Gold" => GoldAugments.AllAugments,
                "Prismatic" => PrismaticAugments.AllAugments,
                _ => null
            };
            if (pool == null || Array.IndexOf(pool, augment) < 0)
            {
                error = Language.GetTextValue("Mods.LeagueOfLegendThings.MayhemAugments.UI.DevInvalid", augment);
                return false;
            }

            var sel = ModContent.GetInstance<MayhemSelectionSystem>();
            sel.PendingTier = "";
            sel.SelectedAugment = augment;
            sel.CompletedTier = tier;
            sel.SelectionComplete = true;
            _devSelection = true;
            ModContent.GetInstance<MayhemUISystem>().CloseAugmentUI();
            return true;
        }

        /// <summary>获取当前碎片属性的文本摘要（用于物品 tooltip）</summary>
        public List<string> GetShardStatSummary()
        {
            var lines = new List<string>();
            if (TakenShardIds.Count == 0) return lines;

            void Add(string label, float val, string suffix, bool isInt)
            {
                if (val == 0f) return;
                if (isInt) lines.Add($"{label}: +{(int)val}{suffix}");
                else lines.Add($"{label}: +{val:P0}{suffix}");
            }

            Add(Language.GetTextValue("Mods.LeagueOfLegendThings.MayhemPlayer.Stats.Defense"),      _cachedDefense,   "", true);
            Add(Language.GetTextValue("Mods.LeagueOfLegendThings.MayhemPlayer.Stats.MaxLife"),     _cachedMaxLife,   $"({_cachedMaxLifePct:P0})", true);
            Add(Language.GetTextValue("Mods.LeagueOfLegendThings.MayhemPlayer.Stats.MaxMana"),     _cachedMaxMana,   "", true);
            if (_cachedAD != 0f)
                lines.Add($"{Language.GetTextValue("Mods.LeagueOfLegendThings.MayhemPlayer.Stats.AD")}: +{MathF.Round(_cachedAD):F0}");
            if (_cachedAP != 0f)
                lines.Add($"{Language.GetTextValue("Mods.LeagueOfLegendThings.MayhemPlayer.Stats.AP")}: +{MathF.Round(_cachedAP):F0}");
            Add(Language.GetTextValue("Mods.LeagueOfLegendThings.MayhemPlayer.Stats.AttackSpeed"), _cachedAtkSpd,    "", false);
            Add(Language.GetTextValue("Mods.LeagueOfLegendThings.MayhemPlayer.Stats.CritChance"),  _cachedCritChance,"", false);
            Add(Language.GetTextValue("Mods.LeagueOfLegendThings.MayhemPlayer.Stats.MoveSpeed"),   _cachedMoveSpd,   "", false);
            Add(Language.GetTextValue("Mods.LeagueOfLegendThings.MayhemPlayer.Stats.LifeSteal"),   _cachedLifeSteal, "", false);

            return lines;
        }

        // ==================== StatAnvil 交互 ====================

        /// <summary>能否使用铁砧物品</summary>
        public bool CanUseStatAnvil()
        {
            var save = ModContent.GetInstance<MayhemSaveSystem>();
            return save.SilverTierUnlocked; // 始终可以用（只要有解锁）
        }

        /// <summary>打开铁砧 UI（由 StatBonusAnvilItem 调用）</summary>
        public void OpenStatAnvilUI()
        {
            if (Main.myPlayer != Player.whoAmI) return;

            bool boosted = !HasShardholder && (GoldAugment == "StatsOnStats" || PrismaticAugment == "StatsOnStatsOnStats");
            var tier = StatShardSystem.RollTier(TotalShardsTaken, boosted);
            var options = StatShardSystem.RollShards(tier, 3, HasShardholder, TotalShardsTaken);
            ModContent.GetInstance<StatAnvilUISystem>().OpenSelection(options, tier);
        }

        // ==================== 属性应用 ====================

        /// <summary>
        /// 从 TakenShardIds + TakenShardValues 直接计算所有缓存属性。
        /// 不经过 ReconstructShards/CalculateStats，避免对象重建导致的潜在 bug。
        /// 在 ConsumeShardSelection 和 UpdateEquips 中调用。
        /// </summary>
        private void RecalcCachedStats()
        {
            MigrateLegacyAdApShardValues();

            _cachedDefense = _cachedMaxLife = _cachedMaxMana = 0;
            _cachedMaxLifePct = 0f;
            _cachedAD = _cachedAP = 0f;
            _cachedAtkSpd = _cachedCritChance = _cachedMoveSpd = _cachedLifeSteal = 0f;

            float shMult = HasShardholder ? ShardholderMultiplier : 1.0f;
            int faithIdx = 0;

            for (int i = 0; i < TakenShardIds.Count && i < TakenShardValues.Count; i++)
            {
                string id = TakenShardIds[i];
                float val = TakenShardValues[i];

                // Shardholder 本身不产生属性，只影响倍率
                if (id == StatShardSystem.SHARDHOLDER_ID) continue;

                // 根据 ID 前缀判断归属
                if (!id.StartsWith("Sil_") && !id.StartsWith("Gold_") && !id.StartsWith("Pris_"))
                    continue;

                string suffix = id.Substring(id.IndexOf('_') + 1);

                // Faith 碎片：从子碎片数据中读取随机生成的 2 个黄金碎片
                if (suffix == "Faith")
                {
                    int subIdx = faithIdx * 2;
                    faithIdx++;

                    if (subIdx + 1 < FaithSubShardIds.Count)
                    {
                        // 新行为：应用随机子碎片（子碎片效果 = 子碎片基础值 × Faith倍率 × Shardholder倍率）
                        for (int s = 0; s < 2; s++)
                        {
                            string subId = FaithSubShardIds[subIdx + s];
                            float subVal = FaithSubShardValues[subIdx + s] * val * shMult;
                            ApplyShardStat(subId, subVal);
                        }
                    }
                    else
                    {
                        // 旧存档兼容：固定全伤+防御
                        float faithVal = val * shMult;
                        float flatFaith = StatShardSystem.NormalizeLegacyAdApValue(faithVal * 0.03f);
                        _cachedAD      += flatFaith;
                        _cachedAP      += flatFaith;
                        _cachedDefense += (int)(faithVal * 3f);
                    }
                    continue;
                }

                val *= shMult;
                ApplyShardStat(id, val);
            }
        }

        /// <summary>
        /// 旧存档的 AD/AP 类碎片保存的是 3%–6% 的百分比小数；迁移到 1–5 的固定点数。
        /// 重复调用安全（已经是固定点数的值都 >= 1）。
        /// </summary>
        private void MigrateLegacyAdApShardValues()
        {
            NormalizeList(TakenShardIds, TakenShardValues);
            NormalizeList(FaithSubShardIds, FaithSubShardValues);
        }

        private static void NormalizeList(List<string> ids, List<float> values)
        {
            if (ids == null || values == null) return;
            int count = Math.Min(ids.Count, values.Count);
            for (int i = 0; i < count; i++)
            {
                string id = ids[i];
                if (string.IsNullOrEmpty(id)) continue;
                string suffix = id.Contains('_') ? id.Substring(id.IndexOf('_') + 1) : id;
                if (!StatShardSystem.IsFlatAdApSuffix(suffix)) continue;
                if (values[i] > 0f && values[i] < 1f)
                    values[i] = StatShardSystem.NormalizeLegacyAdApValue(values[i]);
            }
        }

        /// <summary>根据碎片 ID 和后缀，将值累加到对应缓存字段</summary>
        private void ApplyShardStat(string id, float val)
        {
            if (!id.Contains('_')) return;
            string suffix = id.Substring(id.IndexOf('_') + 1);

            switch (suffix)
            {
                case "AD": _cachedAD += StatShardSystem.NormalizeLegacyAdApValue(val); break;
                case "AP": _cachedAP += StatShardSystem.NormalizeLegacyAdApValue(val); break;
                // 旧存档 / 旧版 Faith 子碎片 → 统一换算为 AD / AP
                case "Melee": case "Ranged": case "Might": _cachedAD += StatShardSystem.NormalizeLegacyAdApValue(val); break;
                case "Magic": case "Summon": _cachedAP += StatShardSystem.NormalizeLegacyAdApValue(val); break;
                case "Def":    _cachedDefense   += (int)val; break;
                case "Life":
                    if (id.StartsWith("Pris_"))
                        _cachedMaxLifePct += val;
                    else
                        _cachedMaxLife += (int)val;
                    break;
                case "Mana":   _cachedMaxMana   += (int)val; break;
                case "AS":     _cachedAtkSpd    += val; break;
                case "Crit":   _cachedCritChance += val; break;
                case "Move":   _cachedMoveSpd   += val; break;
                case "LS":     _cachedLifeSteal += val; break;
                case "AllDmg":
                    float flatAll = StatShardSystem.NormalizeLegacyAdApValue(val);
                    _cachedAD += flatAll;
                    _cachedAP += flatAll;
                    break;
                case "ArmPen": case "CritDmg": case "Heal": break;
                case "Unbreak":
                    _cachedDefense += (int)val;
                    _cachedMaxLife += (int)(val * 2);
                    break;
                case "Precision":
                    _cachedCritChance += val;
                    _cachedAtkSpd    += val;
                    break;
                case "Vitality":
                    _cachedMaxLife += (int)val;
                    _cachedMaxMana += (int)val;
                    break;
            }
        }

        // ==================== 选择消耗 ====================

        private void ConsumeAugmentSelection()
        {
            if (HasShardholder) return;

            var sel = ModContent.GetInstance<MayhemSelectionSystem>();
            if (!sel.SelectionComplete || string.IsNullOrEmpty(sel.SelectedAugment)) return;
            ResetCombatState();
            switch (sel.CompletedTier)
            {
                case "Silver":
                    SilverAugment = sel.SelectedAugment;
                    ProcessSilverGrantEffects();
                    break;
                case "Gold":
                    GoldAugment = sel.SelectedAugment;
                    ProcessGoldGrantEffects();
                    break;
                case "Prismatic":
                    PrismaticAugment = sel.SelectedAugment;
                    ProcessPrismaticGrantEffects();
                    break;
            }
            _firebrandBurns.Clear();
            sel.Reset();
            bool fromDev = _devSelection;
            _devSelection = false;
            // 连续弹出仍缺少的下一层级（例如迁移旧存档后需要补选黄金 / 棱彩）；
            // 开发者直接指定某一层级时不自动弹下一个，避免打断测试。
            if (!fromDev)
                RequestMissingAugments(ModContent.GetInstance<MayhemSaveSystem>());
        }

        /// <summary>处理白银增幅器获得时的附带奖励，并在质变后链式处理新获得的黄金增幅器。</summary>
        private void ProcessSilverGrantEffects()
        {
            // 属性！：获得 2 个属性锻造器
            if (SilverAugment == "Stats")
                GrantForgeItems(2);

            // 质变：黄金阶 → 立刻获得一个随机黄金阶增幅器（跳过后续黄金选择）
            if (SilverAugment == "TransmuteGold")
            {
                GoldAugment = PickDifferent(GoldAugments.AllAugments, GoldAugment);
                ProcessGoldGrantEffects();
            }
        }

        /// <summary>处理黄金增幅器获得时的附带奖励，并在质变后链式处理新获得的棱彩增幅器。</summary>
        private void ProcessGoldGrantEffects()
        {
            // 属性叠属性：获得 3 个属性锻造器
            if (GoldAugment == "StatsOnStats")
                GrantForgeItems(3);

            // 质变：棱彩阶 → 立刻获得一个随机棱彩阶增幅器
            if (GoldAugment == "TransmutePrismatic")
            {
                PrismaticAugment = PickDifferent(PrismaticAugments.AllAugments, PrismaticAugment);
                ProcessPrismaticGrantEffects();
            }
        }

        /// <summary>处理棱彩增幅器获得时的附带奖励。</summary>
        private void ProcessPrismaticGrantEffects()
        {
            // 属性叠属性叠属性：获得 4 个属性锻造器（之后锻造的黄金/棱彩概率提升）
            if (PrismaticAugment == "StatsOnStatsOnStats")
                GrantForgeItems(4);
        }

        private void ConsumeShardSelection()
        {
            var ui = ModContent.GetInstance<StatAnvilUISystem>();
            var shard = ui.ConsumeSelection();
            if (shard == null) return;

            // Shardholder 特殊处理
            if (shard.Id == StatShardSystem.SHARDHOLDER_ID)
            {
                HasShardholder = true;
                ShardholderMultiplier = 1.0f + shard.StatValue;
                SilverAugment = ""; GoldAugment = ""; PrismaticAugment = "";
                string shMsg = Language.GetTextValue("Mods.LeagueOfLegendThings.UI.StatAnvil.ShardholderActivated");
                Main.NewText(string.Format(shMsg, $"{ShardholderMultiplier:F2}"), 255, 215, 0);
            }

            TakenShardIds.Add(shard.Id);
            TakenShardValues.Add(shard.StatValue);
            TotalShardsTaken++;
            RecalcCachedStats();

            // Faith Shard：随机抽取 2 个黄金碎片效果
            if (shard.Id.Contains("_Faith"))
            {
                var (sub1, sub2) = StatShardSystem.GenerateFaithSubShards();
                FaithSubShardIds.Add(sub1.Id);
                FaithSubShardValues.Add(sub1.StatValue);
                FaithSubShardIds.Add(sub2.Id);
                FaithSubShardValues.Add(sub2.StatValue);

                // 重新计算属性（子碎片数据已加入）
                RecalcCachedStats();

                float faithPct = shard.StatValue * 100f;
                float shMult = HasShardholder ? ShardholderMultiplier : 1f;
                string desc1 = StatShardSystem.FormatSubShardText(sub1, shard.StatValue * shMult);
                string desc2 = StatShardSystem.FormatSubShardText(sub2, shard.StatValue * shMult);
                string faithMsg = Language.GetTextValue("Mods.LeagueOfLegendThings.UI.StatAnvil.FaithDetails");
                Main.NewText(string.Format(faithMsg, $"{faithPct:F0}", desc1, desc2), 200, 220, 255);
            }
        }

        // ==================== 辅助 ====================

        private void ResetCombatState()
        {
            erosionStacks = erosionTimer = 0;
            critRhythmTimer = critRhythmStacks = 0;
            escapePlanCooldown = escapePlanTimer = 0;
            getExcitedTimer = 0;
            homeguardHitTimer = 0;
            lightemUpStacks = 0;
            lightemUpPending.Clear();
            lightemUpBatchId = lightemUpNextBatchId++;
            lightemUpArcAngle = 0f;
            lightemUpArcAngularVel = 0f;
            lightemUpArcInitialized = false;
            dawnbringerCooldown = dawnbringerHealTicks = dawnbringerHealTimer = 0;
            tapDancerStacks = tapDancerTimer = 0;
            masterDualityStacks = masterDualityTimer = 0;
            _firebrandBurns.Clear();
            _killNotifiedThisTick.Clear();
            _preHitLife.Clear();
        }

        /// <summary>
        /// 新版本增幅器列表迁移：
        /// - 旧 Gold 的 EscapePlan → 新 Silver
        /// - 旧 Gold 的 DoubleTap → 新 Prismatic
        /// - 已下架 / 不再支持（依赖技能、召唤师技能等）的旧增幅器清空，进入世界后会重新弹出对应层级选择。
        /// </summary>
        private void NormalizeLegacyAugments()
        {
            if (GoldAugment == "EscapePlan")
            {
                if (Array.IndexOf(SilverAugments.AllAugments, SilverAugment) < 0)
                    SilverAugment = "EscapePlan";
                GoldAugment = "";
            }
            if (GoldAugment == "DoubleTap")
            {
                if (Array.IndexOf(PrismaticAugments.AllAugments, PrismaticAugment) < 0)
                    PrismaticAugment = "DoubleTap";
                GoldAugment = "";
            }

            if (Array.IndexOf(SilverAugments.AllAugments, SilverAugment) < 0) SilverAugment = "";
            if (Array.IndexOf(GoldAugments.AllAugments, GoldAugment) < 0) GoldAugment = "";
            if (Array.IndexOf(PrismaticAugments.AllAugments, PrismaticAugment) < 0) PrismaticAugment = "";
        }

        private static string PickDifferent(string[] pool, string exclude)
        {
            if (pool == null || pool.Length == 0) return "";
            if (pool.Length == 1) return pool[0];

            string pick;
            do
            {
                pick = pool[Main.rand.Next(pool.Length)];
            } while (pick == exclude);
            return pick;
        }

        private void GrantForgeItems(int count)
        {
            if (count <= 0) return;
            Player.QuickSpawnItem(Player.GetSource_Misc("MayhemAugment"),
                ModContent.ItemType<StatBonusAnvilItem>(), count);
        }

        /// <summary>Gets called before a player hit is applied, so Dropkick can check the target's pre-hit health.</summary>
        public void RecordPreHitLife(NPC target)
        {
            if (target == null || !target.active) return;
            _preHitLife[target.whoAmI] = target.life;
        }

        public int ConsumePreHitLife(NPC target, int fallbackDamageDone)
        {
            if (target == null) return 0;
            if (_preHitLife.TryGetValue(target.whoAmI, out int life))
            {
                _preHitLife.Remove(target.whoAmI);
                return life;
            }
            return Math.Max(0, target.life + Math.Max(0, fallbackDamageDone));
        }

        /// <summary>
        /// 统一处理玩家造成的击杀（主攻击、副伤害、DoT、回血环伤害等），
        /// 同一 NPC 在同一帧内只触发一次参与击杀效果。
        /// </summary>
        public void NotifyKillFromAugment(NPC target, int damageDone)
        {
            if (target == null || target.life > 0 || target.lifeMax <= 5 || target.friendly) return;
            if (HasShardholder) return;
            if (_killNotifiedThisTick.Add(target.whoAmI))
                GoldAugments.OnKill(this, target, damageDone);
        }

        /// <summary>增幅器提供的治疗，自动计入急救用具 +20% 与会心治疗暴击 +40%。</summary>
        public void HealFromAugment(float amount)
        {
            if (amount <= 0f) return;

            float mult = 1f;
            // 装备的治疗/护盾强度与 Calamity 治疗缩放始终生效（不依赖增幅器是否启用）
            var equipPlayer = Player.GetModPlayer<EquipmentPlayer>();
            if (equipPlayer != null)
            {
                mult *= 1f + equipPlayer.Stats.HealShieldPct / 100f;
                mult *= equipPlayer.Profile.HealScale;
            }
            if (!HasShardholder)
            {
                if (SilverAugment == "FirstAidKit") mult += 0.20f;
                if (GoldAugment == "CriticalHealing")
                {
                    float critChance = Math.Clamp(Player.GetCritChance(DamageClass.Generic) / 100f, 0f, 1f);
                    if (Main.rand.NextFloat() < critChance) mult += 0.40f;
                }
            }

            int missing = Player.statLifeMax2 - Player.statLife;
            if (missing <= 0) return;

            int heal = Math.Min(missing, (int)MathF.Round(amount * mult));
            if (heal <= 0) return;

            Player.statLife += heal;
            Player.HealEffect(heal);
            OnHealedByPlayer(heal);
        }

        /// <summary>实际发生治疗后触发死亡之环：治疗量的 70% 伤害 1000 像素内最近的敌人。</summary>
        public void OnHealedByPlayer(int healAmount)
        {
            if (healAmount <= 0 || HasShardholder || PrismaticAugment != "CircleOfDeath") return;

            NPC nearest = null;
            float bestDist = 1000f * 1000f;
            foreach (NPC npc in Main.npc)
            {
                if (npc == null || !npc.active || npc.friendly || npc.lifeMax <= 5) continue;
                float dist = Vector2.DistanceSquared(Player.Center, npc.Center);
                if (dist < bestDist)
                {
                    bestDist = dist;
                    nearest = npc;
                }
            }
            if (nearest == null) return;

            int dmg = Math.Max(1, (int)MathF.Round(healAmount * 0.70f));
            nearest.SimpleStrikeNPC(dmg, Player.direction, crit: false, knockBack: 0f, damageType: DamageClass.Magic);
            if (nearest.life <= 0)
                NotifyKillFromAugment(nearest, dmg);
        }

        /// <summary>当前启用增幅器提供的全能吸血比例（渴血 15%；术士果汁盒 10% + 每 100 AP 3%；不祥契约按已损失生命最多 20%）。</summary>
        private float GetCurrentOmnivamp()
        {
            if (HasShardholder) return 0f;
            float v = 0f;
            if (SilverAugment == "Goredrink") v += 0.15f;
            if (GoldAugment == "WarlockJuicebox")
            {
                float ap = AdApHelper.GetMagicalBonus(Player);
                v += 0.10f + 0.03f * ap;
            }
            if (PrismaticAugment == "OminousPact")
            {
                float missing = 1f - Math.Clamp(Player.statLife / (float)Math.Max(1, Player.statLifeMax2), 0f, 1f);
                v += 0.20f * Math.Clamp(missing / 0.70f, 0f, 1f);
            }
            return v;
        }

        /// <summary>火上浇油：每次普攻命中添加一层灼烧，5 秒内每秒造成 0.4% 目标最大生命 × 层数的魔法伤害（5 秒共 2%/层）。</summary>
        internal void AddFirebrandStack(NPC target)
        {
            if (target == null || !target.active) return;
            FirebrandBurn entry = null;
            foreach (var burn in _firebrandBurns)
            {
                if (burn.NpcIndex == target.whoAmI)
                {
                    entry = burn;
                    break;
                }
            }
            if (entry == null)
            {
                entry = new FirebrandBurn { NpcIndex = target.whoAmI, TickTimer = 60 };
                _firebrandBurns.Add(entry);
            }
            entry.Stacks++;
            entry.Duration = 5 * 60;
            if (entry.TickTimer > 60) entry.TickTimer = 60;
        }

        internal void UpdateFirebrandBurns()
        {
            if (HasShardholder || GoldAugment != "Firebrand")
            {
                _firebrandBurns.Clear();
                return;
            }

            for (int i = _firebrandBurns.Count - 1; i >= 0; i--)
            {
                FirebrandBurn burn = _firebrandBurns[i];
                if (burn.NpcIndex < 0 || burn.NpcIndex >= Main.maxNPCs)
                {
                    _firebrandBurns.RemoveAt(i);
                    continue;
                }

                NPC npc = Main.npc[burn.NpcIndex];
                if (npc == null || !npc.active || npc.friendly || npc.lifeMax <= 5 || npc.life <= 0)
                {
                    _firebrandBurns.RemoveAt(i);
                    continue;
                }

                burn.Duration--;
                if (burn.Duration < 0)
                {
                    _firebrandBurns.RemoveAt(i);
                    continue;
                }

                burn.TickTimer--;
                if (burn.TickTimer <= 0)
                {
                    burn.TickTimer += 60;
                    int dmg = Math.Max(1, (int)MathF.Round(npc.lifeMax * 0.004f * burn.Stacks));
                    npc.SimpleStrikeNPC(dmg, 0, crit: false, knockBack: 0f, damageType: DamageClass.Magic);
                    if (npc.life <= 0)
                        NotifyKillFromAugment(npc, dmg);
                    for (int d = 0; d < 2; d++)
                    {
                        Dust dust = Dust.NewDustDirect(npc.position, npc.width, npc.height, DustID.Torch);
                        dust.velocity = Main.rand.NextVector2Circular(2f, 2f);
                        dust.noGravity = true;
                    }
                }
            }
        }

        private void RefreshSaveTiers(MayhemSaveSystem save)
        {
            save.SilverTierUnlocked = true;
            if (Main.hardMode) save.GoldTierUnlocked = true;
            if (NPC.downedMechBoss1 && NPC.downedMechBoss2 && NPC.downedMechBoss3)
                save.PrismaticTierUnlocked = true;
        }

        private void RequestMissingAugments(MayhemSaveSystem save)
        {
            // Shardholder 激活后不再弹出增幅器选择
            if (HasShardholder) return;

            var sel = ModContent.GetInstance<MayhemSelectionSystem>();
            if (!string.IsNullOrEmpty(sel.PendingTier)) return;

            bool dev = ModContent.GetInstance<RuneConfig>().DeveloperMode;

            if (string.IsNullOrEmpty(SilverAugment) && save.SilverTierUnlocked)
                sel.RequestSelection("Silver");
            else if (string.IsNullOrEmpty(GoldAugment) && (save.GoldTierUnlocked || dev))
                sel.RequestSelection("Gold");
            else if (string.IsNullOrEmpty(PrismaticAugment) && (save.PrismaticTierUnlocked || dev))
                sel.RequestSelection("Prismatic");
        }
    }
}
