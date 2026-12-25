using System;
using Terraria;
using Terraria.ModLoader;
using LeagueOfLegendThings.Content.Systems.Equipment;

namespace LeagueOfLegendThings.Content.Systems
{
    /// <summary>
    /// AD / AP 计算（2026-12-25 直接 AD/AP 改版 + 类型归属）：
    /// 物理武器 <c>AD = 0.4 × W + 0.6 × 装备 AD</c>、<c>AP = 0.6 × 装备 AP</c>；
    /// 魔法/召唤武器 <c>AP = 0.4 × W + 0.6 × 装备 AP</c>、<c>AD = 0.6 × 装备 AD</c>。
    /// 最终 AD/AP 经 <see cref="EquipmentStatSystem.ApplyOffense"/> 换算为物理/魔法伤害类别 Additive 增伤
    /// （<c>stat/(stat+200)</c>）。由 <see cref="EquipmentPlayer"/> 缓存。
    /// </summary>
    public static class AdApHelper
    {
        /// <summary>手持武器是否属于魔法 / 召唤系（对应 AP）。</summary>
        public static bool IsMagicalWeapon(Item item)
        {
            if (item == null || item.IsAir || item.damage <= 0) return false;
            return IsMagicalDamageClass(item.DamageType);
        }

        /// <summary>
        /// 伤害类别是否属于魔法 / 召唤系（对应法术穿透与 AP）；其余（Melee/Ranged/Throwing/Default 等）视为物理（对应护甲穿透与 AD）。
        /// 与 <see cref="IsMagicalWeapon"/>、W1HitTypes.IsMagical 分类保持一致。
        /// </summary>
        public static bool IsMagicalDamageClass(DamageClass type)
        {
            if (type == null) return false;
            return type.CountsAsClass(DamageClass.Magic)
                || type.CountsAsClass(DamageClass.Summon)
                || type.CountsAsClass(DamageClass.MagicSummonHybrid)
                || type.CountsAsClass(DamageClass.SummonMeleeSpeed);
        }

        /// <summary>
        /// 是否适合作为“魔法转物理”的施法武器：纯魔法武器。
        /// 召唤类（含鞭子 / 召唤混合）不在此列，避免破坏召唤物自身的伤害类型。
        /// </summary>
        public static bool IsPureMagicWeapon(Item item)
        {
            if (item == null || item.IsAir || item.damage <= 0) return false;
            return item.CountsAsClass(DamageClass.Magic)
                && !item.CountsAsClass(DamageClass.Summon)
                && !item.CountsAsClass(DamageClass.SummonMeleeSpeed);
        }

        /// <summary>
        /// 读取当前最终 AD / AP（四舍五入整数；供 HUD / 开发命令 / 效果读取）。
        /// 空手或手持非伤害物品时两者均为 0。
        /// </summary>
        public static void GetCurrentAdAp(Player player, out int ad, out int ap)
        {
            ad = 0;
            ap = 0;
            if (player == null) return;
            EquipmentPlayer ep = player.GetModPlayer<EquipmentPlayer>();
            if (ep == null) return;
            ep.EnsureOffenseCache();
            ad = (int)MathF.Round(ep.FinalAd);
            ap = (int)MathF.Round(ep.FinalAp);
        }

        public static int GetAd(Player player)
        {
            GetCurrentAdAp(player, out int ad, out _);
            return ad;
        }

        public static int GetAp(Player player)
        {
            GetCurrentAdAp(player, out _, out int ap);
            return ap;
        }

        /// <summary>
        /// 将 AD 加成按物理伤害类注入（近战 / 远程 / 投掷 / 默认）。
        /// MagicSummonHybrid 等仅由 Magic / Summon 的继承覆盖。
        /// </summary>
        public static void AddAd(Player player, float bonus)
        {
            if (player == null || bonus == 0f) return;
            player.GetDamage(DamageClass.Melee) += bonus;
            player.GetDamage(DamageClass.Ranged) += bonus;
            player.GetDamage(DamageClass.Throwing) += bonus;
            player.GetDamage(DamageClass.Default) += bonus;
        }

        /// <summary>将 AP 加成按魔法 / 召唤伤害类注入（对 MagicSummonHybrid 抵消重复继承）。</summary>
        public static void AddAp(Player player, float bonus)
        {
            if (player == null || bonus == 0f) return;
            player.GetDamage(DamageClass.Magic) += bonus;
            player.GetDamage(DamageClass.Summon) += bonus;
            player.GetDamage(DamageClass.MagicSummonHybrid) -= bonus;
        }

        /// <summary>将固定 AD 点数加到物理武器伤害上（近战 / 远程 / 投掷 / 默认）。</summary>
        public static void AddFlatAd(Player player, float flat)
        {
            if (player == null || flat == 0f) return;
            player.GetDamage(DamageClass.Melee).Flat += flat;
            player.GetDamage(DamageClass.Ranged).Flat += flat;
            player.GetDamage(DamageClass.Throwing).Flat += flat;
            player.GetDamage(DamageClass.Default).Flat += flat;
        }

        /// <summary>将固定 AP 点数加到魔法 / 召唤武器伤害上（对 MagicSummonHybrid 抵消重复继承）。</summary>
        public static void AddFlatAp(Player player, float flat)
        {
            if (player == null || flat == 0f) return;
            player.GetDamage(DamageClass.Magic).Flat += flat;
            player.GetDamage(DamageClass.Summon).Flat += flat;
            player.GetDamage(DamageClass.MagicSummonHybrid).Flat -= flat;
        }

        /// <summary>适应之力：按当前手持武器类型加到 AD 或 AP。</summary>
        public static void AddAdaptive(Player player, float bonus)
        {
            if (player == null || bonus == 0f) return;
            if (IsMagicalWeapon(player.HeldItem))
                AddAp(player, bonus);
            else
                AddAd(player, bonus);
        }

        /// <summary>当前玩家的 AD 专属加成（不含通用伤害加成，包含碎片与增幅器）。</summary>
        public static float GetPhysicalBonus(Player player)
        {
            if (player == null) return 0f;
            float generic = player.GetTotalDamage(DamageClass.Generic).Additive;
            float melee = player.GetTotalDamage(DamageClass.Melee).Additive - generic;
            float ranged = player.GetTotalDamage(DamageClass.Ranged).Additive - generic;
            float throwing = player.GetTotalDamage(DamageClass.Throwing).Additive - generic;
            float defaultDmg = player.GetTotalDamage(DamageClass.Default).Additive - generic;
            return Math.Max(0f, Math.Max(Math.Max(melee, ranged), Math.Max(throwing, defaultDmg)));
        }

        /// <summary>当前玩家物理专属的固定伤害点数（不含通用固定伤害），用于物理→魔法时转移固定 AD。</summary>
        public static float GetPhysicalFlat(Player player)
        {
            if (player == null) return 0f;
            float generic = player.GetTotalDamage(DamageClass.Generic).Flat;
            float melee = player.GetTotalDamage(DamageClass.Melee).Flat - generic;
            float ranged = player.GetTotalDamage(DamageClass.Ranged).Flat - generic;
            float throwing = player.GetTotalDamage(DamageClass.Throwing).Flat - generic;
            float defaultDmg = player.GetTotalDamage(DamageClass.Default).Flat - generic;
            return Math.Max(0f, Math.Max(Math.Max(melee, ranged), Math.Max(throwing, defaultDmg)));
        }

        /// <summary>当前玩家的 AP 专属加成（不含通用伤害加成，包含碎片与增幅器）。</summary>
        public static float GetMagicalBonus(Player player)
        {
            if (player == null) return 0f;
            float generic = player.GetTotalDamage(DamageClass.Generic).Additive;
            float magic = player.GetTotalDamage(DamageClass.Magic).Additive - generic;
            float summon = player.GetTotalDamage(DamageClass.Summon).Additive - generic;
            return Math.Max(0f, Math.Max(magic, summon));
        }

        /// <summary>当前玩家法术专属的固定伤害点数（不含通用固定伤害），用于魔法→物理时转移固定 AP。</summary>
        public static float GetMagicalFlat(Player player)
        {
            if (player == null) return 0f;
            float generic = player.GetTotalDamage(DamageClass.Generic).Flat;
            float magic = player.GetTotalDamage(DamageClass.Magic).Flat - generic;
            float summon = player.GetTotalDamage(DamageClass.Summon).Flat - generic;
            return Math.Max(0f, Math.Max(magic, summon));
        }

        /// <summary>选出该武器按法术 / 召唤加成计算时伤害更高的一类，供“物理转魔法”使用。</summary>
        public static DamageClass GetBestMagicalClass(Player player, Item held)
        {
            if (player == null || held == null) return DamageClass.Magic;
            DamageClass original = held.DamageType;
            DamageClass best = DamageClass.Magic;
            int bestDamage = -1;
            try
            {
                held.DamageType = DamageClass.Magic;
                bestDamage = player.GetWeaponDamage(held);

                held.DamageType = DamageClass.Summon;
                int summonDamage = player.GetWeaponDamage(held);
                if (summonDamage > bestDamage)
                {
                    bestDamage = summonDamage;
                    best = DamageClass.Summon;
                }
            }
            finally
            {
                held.DamageType = original;
            }
            return best;
        }

        /// <summary>选出该武器按物理加成计算时伤害最高的一类，供“魔法转物理”使用。</summary>
        public static DamageClass GetBestPhysicalClass(Player player, Item held)
        {
            if (player == null || held == null) return DamageClass.Melee;
            DamageClass original = held.DamageType;
            DamageClass best = DamageClass.Melee;
            int bestDamage = -1;
            var candidates = new[] { DamageClass.Melee, DamageClass.Ranged, DamageClass.Throwing, DamageClass.Default };
            try
            {
                foreach (var candidate in candidates)
                {
                    held.DamageType = candidate;
                    int damage = player.GetWeaponDamage(held);
                    if (damage > bestDamage)
                    {
                        bestDamage = damage;
                        best = candidate;
                    }
                }
            }
            finally
            {
                held.DamageType = original;
            }
            return best;
        }

        /// <summary>Terraria 没有等级，用基础最大生命（100→500）近似 1→18 级的成长进度。</summary>
        public static float GetLevelProgress(Player player)
        {
            if (player == null) return 0f;
            return Math.Clamp((player.statLifeMax - 100f) / 400f, 0f, 1f);
        }

        public static float LevelLerp(Player player, float min, float max)
        {
            return min + (max - min) * GetLevelProgress(player);
        }
    }
}
