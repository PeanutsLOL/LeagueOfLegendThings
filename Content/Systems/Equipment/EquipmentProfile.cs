using System;
using LeagueOfLegendThings.Content.Config;
using Terraria.ModLoader;

namespace LeagueOfLegendThings.Content.Systems.Equipment
{
    /// <summary>
    /// 装备 profile：Vanilla（基础方案）与 Calamity（灾厄联动）。
    /// 只决定本模组装备的数值系数/上限与配方，不引用也不修改灾厄模组本身。
    /// </summary>
    public sealed class EquipmentProfile
    {
        public static readonly EquipmentProfile Vanilla = new(false);
        public static readonly EquipmentProfile Calamity = new(true);

        public bool IsCalamity { get; }

        private EquipmentProfile(bool calamity)
        {
            IsCalamity = calamity;
        }

        // ---------- 装备层硬上限（聚合后截断） ----------
        // AD/AP 改为直接点数后的装备层合计上限：上限只防极端堆叠；武器面板由 y(x) 曲线再封顶到原始面板。
        public float CapAd => IsCalamity ? 450f : 400f;                   // 点
        public float CapAp => IsCalamity ? 800f : 700f;                   // 点
        public float CapAttackSpeedPct => IsCalamity ? 0.55f : 0.45f;     // 小数
        public float CapCritChancePct => IsCalamity ? 80f : 75f;          // 百分点
        public float CapCritDamageBonus => IsCalamity ? 0.50f : 0.40f;    // 倍率
        public int CapMaxLife => IsCalamity ? 350 : 250;
        public int CapDefense => IsCalamity ? 100 : 70;
        public int CapMana => 150;
        public float CapManaRegen => 3.0f;                                // 点/秒
        public float CapMoveSpeed => 0.20f;                               // 小数
        public float CapVampPct => 12f;                                   // 百分点
        public float CapHealShieldPct => IsCalamity ? 32f : 25f;          // 百分点
        public float CapArmorPenPct => IsCalamity ? 35f : 30f;            // 护甲穿透百分点（独立封顶）
        public float CapMagicPenPct => IsCalamity ? 35f : 30f;            // 法术穿透百分点（独立封顶）
        public float CapTenacityPct => IsCalamity ? 30f : 25f;            // 百分点
        public float CapHaste => 66.67f;                                  // CDR 封顶 40%

        // ---------- Calamity 数值缩放（无 calamityLocal 覆写时） ----------
        public float MultAd => IsCalamity ? 1.10f : 1f;                    // 直接 AD/AP ×1.1（灾厄）
        public float MultAp => IsCalamity ? 1.10f : 1f;
        public float MultAttackSpeedPct => 1f;
        public float MultCritChancePct => 1f;
        public float MultCritDamageBonus => 1f;
        public float MultMaxLife => IsCalamity ? 1.20f : 1f;              // 0.24 / 0.20
        public float MultDefense => IsCalamity ? 1.15f : 1f;              // 0.40/0.30 相对 0.35/0.25
        public float MultMana => 1f;
        public float MultManaRegen => 1f;
        public float MultMoveSpeedPct => 1f;
        public float MultVampPct => 1f;
        public float MultHealShieldPct => IsCalamity ? 1.30f : 1f;        // 治疗/护盾 ×1.3
        public float MultArmorPenPct => 1f;
        public float MultMagicPenPct => 1f;
        public float MultTenacityPct => 1f;
        public float MultHaste => 1f;

        // ---------- 被动数值缩放（效果实现读取） ----------
        /// <summary>固定值 proc（反伤、附加伤害等）缩放：Vanilla 1.0 / Calamity 1.4。</summary>
        public float ProcScale => IsCalamity ? 1.4f : 1f;
        /// <summary>护盾量缩放：Vanilla 1.0 / Calamity 1.3。</summary>
        public float ShieldScale => IsCalamity ? 1.3f : 1f;
        /// <summary>叠层上限缩放：Vanilla 1.0 / Calamity 1.35。</summary>
        public float StackCapScale => IsCalamity ? 1.35f : 1f;
        /// <summary>主动冷却缩放：Vanilla 1.0 / Calamity 0.9。</summary>
        public float CooldownScale => IsCalamity ? 0.90f : 1f;
        /// <summary>治疗量缩放（在 healShieldPct 之外，仅用于 Calamity 的额外强化）。</summary>
        public float HealScale => IsCalamity ? 1.20f : 1f;

        // ---------- 百分比生命伤害（§6.9.3） ----------
        /// <summary>Vanilla 绝对单次上限（沿用 GetPercentHPDamage 的 500）。</summary>
        public int PercentHpAbsoluteCap => 500;
        /// <summary>Calamity 下单次相对上限：目标最大生命的 0.75%。</summary>
        public float CalamityRelativeCapPerHit => 0.0075f;
        /// <summary>Calamity 下 Boss 额外系数。</summary>
        public float CalamityBossFactor => 0.65f;

        public string DisplayKey => IsCalamity
            ? "Mods.LeagueOfLegendThings.Equipment.Common.ProfileCalamity"
            : "Mods.LeagueOfLegendThings.Equipment.Common.ProfileVanilla";
    }

    /// <summary>解析当前生效的 profile（Auto + 可覆盖；Calamity 强制但未安装时回退并警告一次）。</summary>
    public static class EquipmentProfileSystem
    {
        private static bool _warnedMissingCalamity;
        private static bool _warnedNoConfig;

        /// <summary>当前启用的 profile。每次读取都反映配置（配置重载后生效）。</summary>
        public static EquipmentProfile Current => Resolve();

        public static bool IsCalamityActive => Current.IsCalamity;

        public static bool CalamityInstalled
        {
            get
            {
                try
                {
                    return ModLoader.HasMod("CalamityMod");
                }
                catch
                {
                    return false;
                }
            }
        }

        public static EquipmentProfile Resolve()
        {
            EquipmentProfileMode mode = EquipmentProfileMode.Auto;
            try
            {
                var cfg = ModContent.GetInstance<EquipmentConfig>();
                if (cfg != null) mode = cfg.ProfileMode;
            }
            catch
            {
                if (!_warnedNoConfig)
                {
                    _warnedNoConfig = true;
                }
            }

            switch (mode)
            {
                case EquipmentProfileMode.Vanilla:
                    return EquipmentProfile.Vanilla;
                case EquipmentProfileMode.Calamity:
                    if (CalamityInstalled) return EquipmentProfile.Calamity;
                    WarnMissingCalamityOnce();
                    return EquipmentProfile.Vanilla;
                default:
                    return CalamityInstalled ? EquipmentProfile.Calamity : EquipmentProfile.Vanilla;
            }
        }

        private static void WarnMissingCalamityOnce()
        {
            if (_warnedMissingCalamity) return;
            _warnedMissingCalamity = true;
            try
            {
                ModContent.GetInstance<LeagueOfLegendThings>()?.Logger.Warn(
                    "[Equipment] ProfileMode=Calamity 但未检测到灾厄模组（CalamityMod），已回退到 Vanilla 基础配置。");
            }
            catch
            {
                // 忽略日志失败
            }
        }

        public static void ResetWarnings()
        {
            _warnedMissingCalamity = false;
            _warnedNoConfig = false;
        }
    }
}
