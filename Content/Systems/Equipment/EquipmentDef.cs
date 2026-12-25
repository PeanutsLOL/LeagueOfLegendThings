using System;
using System.Collections.Generic;

namespace LeagueOfLegendThings.Content.Systems.Equipment
{
    public enum EquipmentStage
    {
        T0 = 0,
        T1 = 1,
        T2 = 2,
        T3 = 3,
        T4 = 4,
    }

    public enum EquipmentKind
    {
        Starter = 0,
        Legendary = 1,
        Boots = 2,
        Prismatic = 3,
        ArenaLegendary = 4,
    }

    public enum EquipmentStation
    {
        IronAnvil = 0,
        MythrilAnvil = 1,
        AncientManipulator = 2,
    }

    public enum AttackSpeedTarget
    {
        Physical = 0,
        Magic = 1,
        All = 2,
    }

    public enum EquipStatField
    {
        Ad = 0,
        Ap = 1,
        AttackSpeedPct = 2,
        CritChancePct = 3,
        CritDamageBonus = 4,
        MaxLife = 5,
        Defense = 6,
        Mana = 7,
        ManaRegen = 8,
        MoveSpeedPct = 9,
        VampPct = 10,
        HealShieldPct = 11,
        ArmorPenPct = 12,
        MagicPenPct = 13,
        TenacityPct = 14,
        Haste = 15,
    }

    /// <summary>
    /// 本地装备属性（显示单位）。全部为加法数值；在 <see cref="EquipmentStatSystem"/> 中按 profile 乘系数并封顶。
    /// 2026-12-25 起：Ad/Ap 直接为攻击力/法术强度点数（如 Ad = 75 表示 +75 攻击力），不再乘算武器伤害百分比；
    /// CritDamageBonus = 0.15 仍表示暴击倍率 +0.15。
    /// </summary>
    public sealed class EquipmentStats
    {
        public float Ad;               // 直接攻击力点数（+60 = +60 AD）
        public float Ap;               // 直接法术强度点数（+80 = +80 AP）
        public float AttackSpeedPct;   // 百分点
        public AttackSpeedTarget AttackSpeedTarget = AttackSpeedTarget.Physical;
        public float CritChancePct;    // 百分点
        public float CritDamageBonus;  // 倍率（0.15 => +15%）
        public int MaxLife;
        public int Defense;
        public int Mana;
        public float ManaRegen;        // 点/秒
        public float MoveSpeedPct;     // 百分点（8 => +0.08 moveSpeed）
        public float VampPct;          // 百分点
        public float HealShieldPct;    // 百分点
        public float ArmorPenPct;      // 护甲穿透百分点（只作用于物理伤害）
        public float MagicPenPct;      // 法术穿透百分点（只作用于魔法/召唤伤害）
        public float TenacityPct;      // 百分点
        public float Haste;            // 技能急速点
    }

    public readonly struct EquipmentMaterial
    {
        /// <summary>原版 ItemID（-1 表示非原版/组）。</summary>
        public readonly int ItemId;
        /// <summary>配方组名（为空表示不是组）。</summary>
        public readonly string Group;
        /// <summary>Mod 名（灾厄或本模组材料）。</summary>
        public readonly string Mod;
        /// <summary>Mod 物品内部名。</summary>
        public readonly string ModItem;
        public readonly int Count;

        private EquipmentMaterial(int itemId, string group, string mod, string modItem, int count)
        {
            ItemId = itemId;
            Group = group;
            Mod = mod;
            ModItem = modItem;
            Count = count;
        }

        public static EquipmentMaterial Vanilla(int itemId, int count) => new(itemId, null, null, null, count);
        public static EquipmentMaterial FromGroup(string group, int count) => new(-1, group, null, null, count);
        public static EquipmentMaterial FromMod(string mod, string modItem, int count) => new(-1, null, mod, modItem, count);

        public bool IsVanilla => ItemId >= 0;
        public bool IsGroup => !string.IsNullOrEmpty(Group);
        public bool IsModItem => !string.IsNullOrEmpty(Mod);
    }

    public sealed class EquipmentRecipe
    {
        public EquipmentStation Station;
        public EquipmentMaterial[] Materials;
    }

    /// <summary>单件装备的完整定义（由工具生成，运行时只读）。</summary>
    public sealed class EquipmentDef
    {
        public string Id;
        public EquipmentStage Stage;
        public EquipmentKind Kind;
        public int Ep;
        public string[] Tags;
        /// <summary>效果 id（EquipmentEffect.Id）；纯属性装为 null。</summary>
        public string Passive;
        /// <summary>是否有本地化风味文本（避免对缺失 key 调用 GetTextValue 显示原始 key）。</summary>
        public bool HasFlavor;
        public EquipmentStats Local;
        /// <summary>灾厄 profile 的整组本地数值覆写（null 表示按 multipliers 缩放 Local）。</summary>
        public EquipmentStats CalamityLocal;
        public EquipmentRecipe Recipe;
        /// <summary>灾厄 profile 的配方（材料替换）；null 表示保持基础配方。</summary>
        public EquipmentRecipe CalamityRecipe;
        /// <summary>运行时绑定（PostSetupContent 后可用）。</summary>
        public int ItemType = -1;

        public bool IsBoots => Kind == EquipmentKind.Boots;
        public bool IsPrismatic => Kind == EquipmentKind.Prismatic;
        public bool HasCalamityRecipe => CalamityRecipe != null;
        public bool HasCalamityLocal => CalamityLocal != null;

        /// <summary>
        /// 物品显示名（走 tModLoader 物品名本地化 Items.&lt;Id&gt;.DisplayName）。
        /// 运行时请用 <c>Lang.GetItemNameValue(def.ItemType)</c>；此属性仅作调试/兼容保留。
        /// </summary>
        public string NameKey => $"Mods.LeagueOfLegendThings.Items.{Id}.DisplayName";
        public string PassiveKey => $"Mods.LeagueOfLegendThings.Equipment.{Id}.Passive";
        public string FlavorKey => $"Mods.LeagueOfLegendThings.Equipment.{Id}.Flavor";

        public bool HasTag(string tag)
        {
            if (Tags == null) return false;
            foreach (string t in Tags)
                if (string.Equals(t, tag, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }
    }

    /// <summary>聚合后的装备属性（已按 profile 缩放并封顶，直接用于生效）。</summary>
    public sealed class EquipmentStatBlock
    {
        public float Ad;                 // 装备合计直接攻击力（已按 profile 缩放并封顶）
        public float Ap;                 // 装备合计直接法术强度（已按 profile 缩放并封顶，含 Rabadon 乘区）
        public float AttackSpeedPhysical; // 小数：0.12 = +12%
        public float AttackSpeedMagic;
        public float CritChancePct;      // 百分点（直接加到 GetCritChance）
        public float CritDamageBonus;    // 倍率：0.15
        public int MaxLife;
        public int Defense;
        public int Mana;
        public float ManaRegen;          // 点/秒
        public float MoveSpeed;          // 小数：0.08
        public float VampPct;            // 百分点
        public float HealShieldPct;      // 百分点
        public float ArmorPenPct;        // 护甲穿透百分点（物理命中生效）
        public float MagicPenPct;        // 法术穿透百分点（魔法/召唤命中生效）
        public float TenacityPct;        // 百分点
        public float Haste;              // 点
        public float HasteCdr => Haste <= 0f ? 0f : Math.Min(0.40f, Haste / (100f + Haste));

        public bool IsEmpty =>
            Ad == 0f && Ap == 0f && AttackSpeedPhysical == 0f && AttackSpeedMagic == 0f
            && CritChancePct == 0f && CritDamageBonus == 0f && MaxLife == 0 && Defense == 0 && Mana == 0
            && ManaRegen == 0f && MoveSpeed == 0f && VampPct == 0f && HealShieldPct == 0f
            && ArmorPenPct == 0f && MagicPenPct == 0f && TenacityPct == 0f && Haste == 0f;
    }
}
