using System;
using System.Collections.Generic;
using Terraria;
using Terraria.ModLoader;
using LeagueOfLegendThings.Content.Buffs.Mayhem;

namespace LeagueOfLegendThings.Content.Systems.Equipment
{
    /// <summary>
    /// 装备属性聚合 + AD/AP 与武器面板计算（2026-12-25 直接 AD/AP 改版）：
    /// - <see cref="Aggregate"/>：按 profile 缩放、求和、封顶（AD/AP 为直接点数；护甲穿透/法术穿透分别求和封顶）；
    /// - AD / AP：武器 40% 只计入武器对应伤害类型（物理→AD、魔法/召唤→AP），装备 60% 计入各自 AD/AP；
    /// - 最终武器面板：<c>min(W, y(x))</c>，其中
    ///   <c>y(x) = (AD+AP)·0.9 + Δ·g((x-1)/(N-1))</c>，<c>g(t)=t^p</c>，<c>p=0.75</c>，<c>Δ=0.10·(AD+AP)</c>，<c>N=7</c>，<c>x=有效装备件数</c>；
    ///   即 y 是 (AD+AP) 从 90% 到 100% 的归一化幂曲线，再由原始武器面板 W 封顶。
    /// - 装备不再向伤害类别注入 Additive 百分比；最终面板由 <see cref="EquipmentPlayer.ModifyWeaponDamage"/> 统一缩放。
    /// </summary>
    public static class EquipmentStatSystem
    {
        // ==================== AD/AP 权重 ====================
        /// <summary>武器原始面板对 AD/AP 的权重：0.4。</summary>
        public const float WeaponAdApWeight = 0.40f;
        /// <summary>装备 AD/AP 点数的权重：0.6。</summary>
        public const float EquipmentAdApWeight = 0.60f;

        // ==================== 武器面板归一化幂曲线 ====================
        /// <summary>y(x) 基准系数：(AD+AP) × 0.9。</summary>
        public const float PanelCurveBaseFactor = 0.90f;
        /// <summary>Δ 系数：Δ = 0.10 × (AD+AP)，使曲线从 90% 归一化增长到 100%。</summary>
        public const float PanelCurveDeltaFactor = 0.10f;
        /// <summary>N：有效装备件数上限（3..9 = 7 个有效饰品栏）。</summary>
        public const int PanelCurveMaxPieces = 7;
        /// <summary>p：归一化幂指数 0.75（先快后慢）。</summary>
        public const float PanelCurveExponent = 0.75f;

        // ==================== AD/AP 增伤（恢复伤害类别 Additive 注入） ====================
        /// <summary>
        /// AD/AP → 对应伤害类型 Additive 增伤的中点常数 K：
        /// `bonus = stat / (stat + K)`（递减收益，0→0、K→50%、∞→100%）。
        /// K=200 时：AD=40 → +16.7%，AD=244 → +55.0%；AP=40 → +16.7%，AP=460 → +69.7%。
        /// 与旧装备层 +60%/+70% 量级接近，同时避免高 AD/AP 线性爆炸。
        /// </summary>
        public const float DamageBonusHalfPoint = 200f;

        /// <summary>返回某件装备在当前 profile 下实际生效的本地数值（未封顶）。</summary>
        public static EquipmentStats EffectiveStats(EquipmentDef def, EquipmentProfile profile)
        {
            if (def == null) return new EquipmentStats();
            if (profile == null || !profile.IsCalamity)
                return def.Local ?? new EquipmentStats();
            if (def.CalamityLocal != null)
                return def.CalamityLocal;

            EquipmentStats b = def.Local ?? new EquipmentStats();
            return new EquipmentStats
            {
                Ad = b.Ad * profile.MultAd,
                Ap = b.Ap * profile.MultAp,
                AttackSpeedPct = b.AttackSpeedPct * profile.MultAttackSpeedPct,
                AttackSpeedTarget = b.AttackSpeedTarget,
                CritChancePct = b.CritChancePct * profile.MultCritChancePct,
                CritDamageBonus = b.CritDamageBonus * profile.MultCritDamageBonus,
                MaxLife = (int)MathF.Round(b.MaxLife * profile.MultMaxLife),
                Defense = (int)MathF.Round(b.Defense * profile.MultDefense),
                Mana = (int)MathF.Round(b.Mana * profile.MultMana),
                ManaRegen = b.ManaRegen * profile.MultManaRegen,
                MoveSpeedPct = b.MoveSpeedPct * profile.MultMoveSpeedPct,
                VampPct = b.VampPct * profile.MultVampPct,
                HealShieldPct = b.HealShieldPct * profile.MultHealShieldPct,
                ArmorPenPct = b.ArmorPenPct * profile.MultArmorPenPct,
                MagicPenPct = b.MagicPenPct * profile.MultMagicPenPct,
                TenacityPct = b.TenacityPct * profile.MultTenacityPct,
                Haste = b.Haste * profile.MultHaste,
            };
        }

        /// <summary>聚合已生效装备（已按唯一性过滤）的本地属性，并应用装备层硬上限。</summary>
        public static EquipmentStatBlock Aggregate(IReadOnlyList<EquipmentDef> activeDefs, EquipmentProfile profile)
        {
            profile ??= EquipmentProfile.Vanilla;
            float ad = 0f, ap = 0f, asPhys = 0f, asMag = 0f, crit = 0f, critDmg = 0f;
            int hp = 0, def = 0, mana = 0;
            float regen = 0f, move = 0f, vamp = 0f, heal = 0f, armorPen = 0f, magicPen = 0f, ten = 0f, haste = 0f;
            float apTotalMultiplier = 1f;

            if (activeDefs != null)
            {
                foreach (EquipmentDef equip in activeDefs)
                {
                    EquipmentStats s = EffectiveStats(equip, profile);
                    if (s == null) continue;
                    ad += s.Ad;
                    ap += s.Ap;
                    switch (s.AttackSpeedTarget)
                    {
                        case AttackSpeedTarget.Magic:
                            asMag += s.AttackSpeedPct;
                            break;
                        case AttackSpeedTarget.All:
                            asPhys += s.AttackSpeedPct;
                            asMag += s.AttackSpeedPct;
                            break;
                        default:
                            asPhys += s.AttackSpeedPct;
                            break;
                    }
                    crit += s.CritChancePct;
                    critDmg += s.CritDamageBonus;
                    hp += s.MaxLife;
                    def += s.Defense;
                    mana += s.Mana;
                    regen += s.ManaRegen;
                    move += s.MoveSpeedPct;
                    vamp += s.VampPct;
                    heal += s.HealShieldPct;
                    armorPen += s.ArmorPenPct;
                    magicPen += s.MagicPenPct;
                    ten += s.TenacityPct;
                    haste += s.Haste;

                    // AP 总值乘区（Rabadon）：对所有已装备的装备 AP 求和后相乘，再封顶
                    if (!string.IsNullOrEmpty(equip.Passive))
                    {
                        EquipmentEffect effect = EquipmentEffectRegistry.Get(equip.Passive);
                        if (effect != null && effect.ApTotalMultiplier != 1f)
                            apTotalMultiplier *= effect.ApTotalMultiplier;
                    }
                }
            }

            return new EquipmentStatBlock
            {
                Ad = Math.Min(ad, profile.CapAd),
                Ap = Math.Min(ap * apTotalMultiplier, profile.CapAp),
                AttackSpeedPhysical = Math.Min(asPhys / 100f, profile.CapAttackSpeedPct),
                AttackSpeedMagic = Math.Min(asMag / 100f, profile.CapAttackSpeedPct),
                CritChancePct = Math.Min(crit, profile.CapCritChancePct),
                CritDamageBonus = Math.Min(critDmg, profile.CapCritDamageBonus),
                MaxLife = Math.Min(hp, profile.CapMaxLife),
                Defense = Math.Min(def, profile.CapDefense),
                Mana = Math.Min(mana, profile.CapMana),
                ManaRegen = Math.Min(regen, profile.CapManaRegen),
                MoveSpeed = Math.Min(move / 100f, profile.CapMoveSpeed),
                VampPct = Math.Min(vamp, profile.CapVampPct),
                HealShieldPct = Math.Min(heal, profile.CapHealShieldPct),
                ArmorPenPct = Math.Min(armorPen, profile.CapArmorPenPct),
                MagicPenPct = Math.Min(magicPen, profile.CapMagicPenPct),
                TenacityPct = Math.Min(ten, profile.CapTenacityPct),
                Haste = Math.Min(haste, profile.CapHaste),
            };
        }

        /// <summary>
        /// 最终 AD：只有物理武器把 0.4 × 武器原始面板计入 AD；魔法 / 召唤武器只计 0.6 × 装备 AD。
        /// </summary>
        public static float ComputeFinalAd(float weaponBasePanel, float gearAd, bool magicalWeapon)
        {
            float weaponShare = magicalWeapon ? 0f : WeaponAdApWeight * Math.Max(0f, weaponBasePanel);
            return weaponShare + EquipmentAdApWeight * Math.Max(0f, gearAd);
        }

        /// <summary>
        /// 最终 AP：只有魔法 / 召唤武器把 0.4 × 武器原始面板计入 AP；物理武器只计 0.6 × 装备 AP。
        /// 装备 AP 合计已含 Rabadon 乘区。
        /// </summary>
        public static float ComputeFinalAp(float weaponBasePanel, float gearAp, bool magicalWeapon)
        {
            float weaponShare = magicalWeapon ? WeaponAdApWeight * Math.Max(0f, weaponBasePanel) : 0f;
            return weaponShare + EquipmentAdApWeight * Math.Max(0f, gearAp);
        }

        /// <summary>x 归一化：x = 有效装备件数（0/1 件均视为 1），N = 7，返回 (x-1)/(N-1) ∈ [0,1]。</summary>
        public static float PanelCurveProgress(int activePieces)
        {
            const int n = PanelCurveMaxPieces;
            float x = Math.Clamp(activePieces <= 0 ? 1 : activePieces, 1, n);
            return n <= 1 ? 1f : Math.Clamp((x - 1f) / (n - 1f), 0f, 1f);
        }

        /// <summary>
        /// y(x) = (AD+AP)·0.9 + Δ·g(t)，g(t)=t^0.75，Δ = 0.10·(AD+AP)，t=(x-1)/(N-1)。
        /// 等价于 y = (AD+AP) × (0.9 + 0.1·t^0.75)。
        /// </summary>
        public static float ComputePanelCurveValue(float ad, float ap, int activePieces)
        {
            float sum = Math.Max(0f, ad) + Math.Max(0f, ap);
            float g = (float)Math.Pow(PanelCurveProgress(activePieces), PanelCurveExponent);
            float delta = PanelCurveDeltaFactor * sum;
            return PanelCurveBaseFactor * sum + delta * g;
        }

        /// <summary>最终武器面板 = min(原始武器面板 W, y(x))。</summary>
        public static float ComputeFinalWeaponPanel(float weaponBasePanel, float ad, float ap, int activePieces)
        {
            if (weaponBasePanel <= 0f) return 0f;
            float y = ComputePanelCurveValue(ad, ap, activePieces);
            return Math.Min(weaponBasePanel, Math.Max(0f, y));
        }

        /// <summary>AD/AP 点数换算为对应伤害类别的 Additive 增伤比例：stat / (stat + 200)。</summary>
        public static float ComputeDamageBonus(float stat)
        {
            if (stat <= 0f) return 0f;
            return stat / (stat + DamageBonusHalfPoint);
        }

        /// <summary>
        /// 在装备/类型转换/增幅器结算后，把最终 AD/AP 换算成物理/魔法伤害类别的 Additive 增伤注入：
        /// - AD → 物理类（Melee/Ranged/Throwing/Default）；AP → Magic/Summon；
        /// - 所有武器命中、吃 GetPhysicalBonus/GetMagicalBonus 的符文/增幅器都会生效；
        /// - 装备固定 proc 仍走独立固定值/百分比生命结算，不吃该增伤（用户确认口径）。
        /// 记录注入量与本 tick 编号，ModifyWeaponDamage 据此从入参 StatModifier 中还原未注入的原始面板 W。
        /// </summary>
        public static void ApplyOffense(Player player)
        {
            if (player == null) return;
            EquipmentPlayer ep = player.GetModPlayer<EquipmentPlayer>();
            if (ep == null) return;
            float physicalBonus = Math.Max(0f, ep.PhysicalDamageBonus);
            float magicalBonus = Math.Max(0f, ep.MagicalDamageBonus);
            if (physicalBonus > 0f)
                AdApHelper.AddAd(player, physicalBonus);
            if (magicalBonus > 0f)
                AdApHelper.AddAp(player, magicalBonus);
            ep.RecordDamageInjection(physicalBonus, magicalBonus, Main.GameUpdateCount);
        }
    }
}
