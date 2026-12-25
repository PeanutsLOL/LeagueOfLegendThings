using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using LeagueOfLegendThings.Content.Items.Equipment.Materials;

namespace LeagueOfLegendThings.Content.Systems.Equipment
{
    /// <summary>
    /// 装备施加在敌人身上的通用状态：
    /// - 减速（取高值，不叠乘；Boss 由施加方传入 bossMultiplier 适配）
    /// - 重伤（抑制自然再生；对 Boss 同样生效）
    /// - 破甲层数（Black Cleaver 等；命中时通过 ScalingArmorPenetration 折算，不产生真实伤害）
    /// 计时器在 PostAI 中推进；死亡时清空。
    /// </summary>
    public class EquipmentGlobalNPC : GlobalNPC
    {
        public override bool InstancePerEntity => true;

        // 减速：取最高百分比、最长剩余时间
        public int SlowTimer;
        public float SlowPercent;

        // 重伤：非 Boss 按百分比降低生命回复；Boss 完全抑制自然再生
        public int GrievousTimer;
        public float GrievousPercent = 40f;

        // 攻击迟滞（冰霜之心等）：降低该敌人对玩家造成的伤害，作为“攻击速度降低”的通用可落地形式
        public int ChillTimer;
        public float ChillPercent;

        // 定身/冻结（永霜等对非 Boss 使用）：期间锁住位置与速度；Boss 请改用减速/易伤。
        public int FreezeTimer;

        // 易伤：目标受到的伤害提高（永霜对 Boss 的适配等）；取最高值。
        public int VulnerableTimer;
        public float VulnerablePercent;

        // 破甲：层数 × 每层比例；取上限；到期清空
        public int ShredStacks;
        public int ShredTimer;
        public float ShredPerStack;
        public int ShredMaxStacks;

        private Vector2 _preAiPosition;
        private bool _hasPreAi;

        public bool HasSlow => SlowTimer > 0 && SlowPercent > 0f;
        public bool HasGrievous => GrievousTimer > 0;
        public float ShredFraction => ShredTimer > 0 ? Math.Min(0.60f, ShredStacks * ShredPerStack) : 0f;

        public override bool PreAI(NPC npc)
        {
            _preAiPosition = npc.position;
            _hasPreAi = true;
            return true;
        }

        public override void PostAI(NPC npc)
        {
            if (npc == null || !npc.active) return;

            if (npc.life <= 0)
            {
                ClearAll();
                return;
            }

            // 冻结：保持进入 AI 前的位置并清零速度（非 Boss 控制）
            if (FreezeTimer > 0)
            {
                FreezeTimer--;
                if (_hasPreAi)
                {
                    npc.position = _preAiPosition;
                    npc.velocity = Vector2.Zero;
                }
            }

            // 减速：用位移差回退一部分，兼容直接改 position 与 velocity 的 AI（瞬移/超远位移不处理）
            if (SlowTimer > 0)
            {
                SlowTimer--;
                if (SlowTimer > 0 && SlowPercent > 0f && _hasPreAi)
                {
                    Vector2 delta = npc.position - _preAiPosition;
                    if (delta.LengthSquared() > 1f && delta.LengthSquared() < 220f * 220f)
                    {
                        float f = Math.Clamp(SlowPercent, 0f, 0.75f);
                        npc.position -= delta * f;
                        npc.velocity *= 1f - f * 0.35f;
                    }
                }
                if (SlowTimer <= 0)
                {
                    SlowTimer = 0;
                    SlowPercent = 0f;
                }
            }

            if (GrievousTimer > 0)
            {
                GrievousTimer--;
                if (GrievousTimer <= 0)
                {
                    GrievousTimer = 0;
                    GrievousPercent = 40f;
                }
            }

            if (ChillTimer > 0)
            {
                ChillTimer--;
                if (ChillTimer <= 0)
                {
                    ChillTimer = 0;
                    ChillPercent = 0f;
                }
            }

            if (VulnerableTimer > 0)
            {
                VulnerableTimer--;
                if (VulnerableTimer <= 0)
                {
                    VulnerableTimer = 0;
                    VulnerablePercent = 0f;
                }
            }

            if (ShredTimer > 0)
            {
                ShredTimer--;
                if (ShredTimer <= 0)
                {
                    ShredStacks = 0;
                    ShredPerStack = 0f;
                    ShredMaxStacks = 0;
                }
            }

            _hasPreAi = false;
        }

        public override void OnKill(NPC npc)
        {
            // 终盘材料「斗魂棱彩」：月亮领主掉落 2–4 个/次（普通/专家/大师均生效）
            if (npc != null && npc.type == NPCID.MoonLordCore && npc.life <= 0 && Main.netMode != NetmodeID.MultiplayerClient)
            {
                try
                {
                    int count = Main.rand.Next(2, 5);
                    Item.NewItem(npc.GetSource_Death(), npc.Hitbox, ModContent.ItemType<ArenaPrism>(), count);
                }
                catch (Exception e)
                {
                    ModContent.GetInstance<LeagueOfLegendThings>()?.Logger.Warn("[Equipment] 斗魂棱彩掉落失败: " + e.Message);
                }
            }
            ClearAll();
        }

        public void ClearAll()
        {
            SlowTimer = 0;
            SlowPercent = 0f;
            GrievousTimer = 0;
            GrievousPercent = 40f;
            ChillTimer = 0;
            ChillPercent = 0f;
            FreezeTimer = 0;
            VulnerableTimer = 0;
            VulnerablePercent = 0f;
            ShredStacks = 0;
            ShredTimer = 0;
            ShredPerStack = 0f;
            ShredMaxStacks = 0;
            _hasPreAi = false;
        }

        public static EquipmentGlobalNPC Get(NPC npc)
        {
            if (npc == null) return null;
            try
            {
                return npc.GetGlobalNPC<EquipmentGlobalNPC>();
            }
            catch
            {
                return null;
            }
        }

        /// <summary>施加/刷新减速（取高值）。Boss 的百分比 = percent × bossMultiplier。</summary>
        public static void ApplySlow(NPC target, float percent, int ticks, float bossMultiplier = 0.5f)
        {
            if (!EquipmentDamage.IsValidTarget(target) || percent <= 0f || ticks <= 0) return;
            EquipmentGlobalNPC g = Get(target);
            if (g == null) return;
            if (EquipmentDamage.IsBoss(target))
                percent *= bossMultiplier;
            percent = Math.Clamp(percent, 0f, 0.80f);
            g.SlowPercent = Math.Max(g.SlowPercent, percent);
            g.SlowTimer = Math.Max(g.SlowTimer, ticks);
        }

        /// <summary>
        /// 施加/刷新重伤。非 Boss：降低 percent% 生命回复；Boss：完全抑制自然再生（Boss 同样生效）。
        /// </summary>
        public static void ApplyGrievous(NPC target, int ticks, float percent = 40f)
        {
            if (!EquipmentDamage.IsValidTarget(target) || ticks <= 0) return;
            EquipmentGlobalNPC g = Get(target);
            if (g == null) return;
            g.GrievousPercent = Math.Clamp(percent, 0f, 90f);
            g.GrievousTimer = Math.Max(g.GrievousTimer, ticks);
        }

        /// <summary>
        /// 施加/刷新攻击迟滞（冰霜之心等）：该敌人对玩家造成的伤害按 percent% 降低。
        /// 作为“降低敌人攻速”的通用实现；Boss 的百分比再乘 bossMultiplier。取最高值。
        /// </summary>
        public static void ApplyChill(NPC target, float percent, int ticks, float bossMultiplier = 0.5f)
        {
            if (!EquipmentDamage.IsValidTarget(target) || percent <= 0f || ticks <= 0) return;
            EquipmentGlobalNPC g = Get(target);
            if (g == null) return;
            if (EquipmentDamage.IsBoss(target))
                percent *= bossMultiplier;
            percent = Math.Clamp(percent, 0f, 0.50f);
            g.ChillPercent = Math.Max(g.ChillPercent, percent);
            g.ChillTimer = Math.Max(g.ChillTimer, ticks);
        }

        public override void ModifyHitPlayer(NPC npc, Player target, ref Player.HurtModifiers modifiers)
        {
            if (ChillTimer > 0 && ChillPercent > 0f)
                modifiers.FinalDamage *= 1f - Math.Clamp(ChillPercent, 0f, 0.50f);
        }

        /// <summary>
        /// 重伤在引擎的生命回复结算阶段生效（NPC.lifeRegen 每 tick 由引擎重建，不能原地反复缩放）：
        /// 非 Boss 将本次生命回复降低 percent%；Boss 完全抑制本次自然再生。重伤结束后自然恢复原值。
        /// </summary>
        public override void UpdateLifeRegen(NPC npc, ref int damage)
        {
            if (npc == null || !npc.active || npc.life <= 0) return;
            if (GrievousTimer <= 0 || npc.lifeRegen <= 0) return;
            if (EquipmentDamage.IsBoss(npc))
            {
                // 按 tModLoader 约定从 lifeRegen 中扣除（引擎每 tick 重建，不会残留到重伤结束之后）
                npc.lifeRegen -= npc.lifeRegen;
            }
            else
            {
                float cut = Math.Clamp(GrievousPercent, 0f, 90f) / 100f;
                npc.lifeRegen -= (int)MathF.Round(npc.lifeRegen * cut);
            }
        }

        /// <summary>冻结（定身）：仅建议对非 Boss 使用；Boss 请用 ApplySlow/ApplyVulnerable 适配。</summary>
        public static void ApplyFreeze(NPC target, int ticks)
        {
            if (!EquipmentDamage.IsValidTarget(target) || ticks <= 0) return;
            EquipmentGlobalNPC g = Get(target);
            if (g == null) return;
            g.FreezeTimer = Math.Max(g.FreezeTimer, ticks);
        }

        /// <summary>施加/刷新易伤：目标受到的伤害提高 percent%；取最高值。</summary>
        public static void ApplyVulnerable(NPC target, float percent, int ticks)
        {
            if (!EquipmentDamage.IsValidTarget(target) || percent <= 0f || ticks <= 0) return;
            EquipmentGlobalNPC g = Get(target);
            if (g == null) return;
            percent = Math.Clamp(percent, 0f, 0.50f);
            g.VulnerablePercent = Math.Max(g.VulnerablePercent, percent);
            g.VulnerableTimer = Math.Max(g.VulnerableTimer, ticks);
        }

        public override void ModifyHitByItem(NPC npc, Player player, Item item, ref NPC.HitModifiers modifiers)
        {
            if (VulnerableTimer > 0 && VulnerablePercent > 0f)
                modifiers.FinalDamage *= 1f + Math.Clamp(VulnerablePercent, 0f, 0.50f);
        }

        public override void ModifyHitByProjectile(NPC npc, Projectile projectile, ref NPC.HitModifiers modifiers)
        {
            if (VulnerableTimer > 0 && VulnerablePercent > 0f)
                modifiers.FinalDamage *= 1f + Math.Clamp(VulnerablePercent, 0f, 0.50f);
        }

        /// <summary>叠加破甲层数（未到期时累加；上限 maxStacks；到时清空）。</summary>
        public static void AddShred(NPC target, int stacks, float perStack, int maxStacks, int ticks)
        {
            if (!EquipmentDamage.IsValidTarget(target) || stacks <= 0 || ticks <= 0 || perStack <= 0f) return;
            EquipmentGlobalNPC g = Get(target);
            if (g == null) return;
            if (g.ShredTimer <= 0)
            {
                g.ShredStacks = 0;
                g.ShredPerStack = 0f;
                g.ShredMaxStacks = 0;
            }
            g.ShredPerStack = perStack;
            g.ShredMaxStacks = Math.Max(1, maxStacks);
            g.ShredStacks = Math.Min(g.ShredMaxStacks, g.ShredStacks + stacks);
            g.ShredTimer = Math.Max(g.ShredTimer, ticks);
        }

        /// <summary>把目标身上的破甲层数折算为本次命中的护甲穿透（不叠加乘算）。</summary>
        public static void ApplyShredToHit(NPC target, ref NPC.HitModifiers modifiers)
        {
            if (target == null) return;
            EquipmentGlobalNPC g = Get(target);
            if (g == null || g.ShredStacks <= 0 || g.ShredTimer <= 0) return;
            float f = g.ShredFraction;
            if (f > 0f)
            {
                float cur = modifiers.ScalingArmorPenetration.Value;
                float add = Math.Min(f, Math.Max(0f, 1f - cur));
                if (add > 0f) modifiers.ScalingArmorPenetration += add;
            }
        }
    }
}
