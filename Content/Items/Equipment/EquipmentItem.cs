using System.Collections.Generic;
using System.Globalization;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using LeagueOfLegendThings.Content.Systems.Equipment;

namespace LeagueOfLegendThings.Content.Items.Equipment
{
    /// <summary>
    /// 装备物品基类（饰品载体）：每件装备是一个轻量 ModItem 子类，仅提供 EquipmentId；
    /// 数值/配方/图标全部来自 EquipmentCatalog 与 Generated 数据。
    /// </summary>
    public abstract class EquipmentItem : ModItem
    {
        public abstract string EquipmentId { get; }

        // 注意：不要缓存在实例字段里（tModLoader 会警告 ModItem 引用字段在克隆间共享不安全）；
        // Catalog 查询是 O(1) 字典查找，开销可忽略。
        public EquipmentDef Def => EquipmentCatalog.Get(EquipmentId);

        public override string Texture => "LeagueOfLegendThings/Content/Items/Equipment/Icons/" + EquipmentId;

        public override void SetDefaults()
        {
            EquipmentDef def = Def;
            Item.width = 28;
            Item.height = 28;
            Item.accessory = true;
            Item.maxStack = 1;
            Item.consumable = false;

            if (def == null)
            {
                Item.rare = ItemRarityID.Blue;
                return;
            }

            Item.rare = RarityFor(def);
            Item.value = ValueFor(def);
        }

        public static int RarityFor(EquipmentDef def)
        {
            if (def.Kind == EquipmentKind.Prismatic) return ItemRarityID.Quest;
            return def.Stage switch
            {
                EquipmentStage.T0 => ItemRarityID.Blue,
                EquipmentStage.T1 => ItemRarityID.LightRed,
                EquipmentStage.T2 => ItemRarityID.Pink,
                EquipmentStage.T3 => ItemRarityID.Yellow,
                _ => ItemRarityID.Red,
            };
        }

        private static int ValueFor(EquipmentDef def)
        {
            switch (def.Kind)
            {
                case EquipmentKind.Starter:
                    return Item.sellPrice(silver: 25);
                case EquipmentKind.Boots:
                    return Item.sellPrice(silver: 90);
                case EquipmentKind.Prismatic:
                    return Item.sellPrice(gold: 4);
                case EquipmentKind.ArenaLegendary:
                    return Item.sellPrice(gold: 3);
                default:
                    return def.Stage switch
                    {
                        EquipmentStage.T1 => Item.sellPrice(silver: 80),
                        EquipmentStage.T2 => Item.sellPrice(gold: 1, silver: 20),
                        EquipmentStage.T3 => Item.sellPrice(gold: 2),
                        _ => Item.sellPrice(gold: 3),
                    };
            }
        }

        // ==================== 工具提示 ====================

        private static string L(string key) => Language.GetTextValue("Mods.LeagueOfLegendThings.Equipment.Common." + key);

        private static string Fmt(float v)
        {
            return v.ToString("0.##", CultureInfo.InvariantCulture);
        }

        private static Color KindColor(EquipmentKind kind)
        {
            return kind switch
            {
                EquipmentKind.Starter => new Color(140, 205, 255),
                EquipmentKind.Boots => new Color(150, 220, 160),
                EquipmentKind.Prismatic => new Color(255, 170, 255),
                EquipmentKind.ArenaLegendary => new Color(255, 140, 130),
                _ => new Color(255, 205, 110),
            };
        }

        private static string KindLabelKey(EquipmentKind kind)
        {
            return kind switch
            {
                EquipmentKind.Starter => "TypeStarter",
                EquipmentKind.Boots => "TypeBoots",
                EquipmentKind.Prismatic => "TypePrismatic",
                EquipmentKind.ArenaLegendary => "TypeArenaLegendary",
                _ => "TypeLegendary",
            };
        }

        private static string StageLabelKey(EquipmentStage stage)
        {
            return "Stage" + stage;
        }

        private static string UniqueKey(EquipmentKind kind)
        {
            return kind switch
            {
                EquipmentKind.Boots => "UniqueBoots",
                EquipmentKind.Prismatic => "UniquePrismatic",
                EquipmentKind.ArenaLegendary => "UniqueArenaLegendary",
                _ => "UniqueNormal",
            };
        }

        public override void ModifyTooltips(List<TooltipLine> tooltips)
        {
            EquipmentDef def = Def;
            if (def == null) return;

            // 保留物品名行，其余按装备结构重建
            bool hasName = tooltips.Exists(l => l.Name == "ItemName");
            if (hasName)
                tooltips.RemoveAll(l => l.Name != "ItemName");

            EquipmentProfile profile = EquipmentProfileSystem.Current;
            EquipmentStats stats = EquipmentStatSystem.EffectiveStats(def, profile);

            // 1) 类型 + 阶段
            string kindLabel = L(KindLabelKey(def.Kind));
            string stageLabel = L(StageLabelKey(def.Stage));
            tooltips.Add(new TooltipLine(Mod, "EquipType", $"{kindLabel} · {stageLabel}")
            {
                OverrideColor = KindColor(def.Kind),
            });

            // 2) 本地属性行（直接 AD/AP 点数与其它属性；2026-12-25 起不再显示为 % 武器伤害）
            int statIndex = 0;
            AddStatLine(tooltips, ref statIndex, "StatAd", stats.Ad);
            AddStatLine(tooltips, ref statIndex, "StatAp", stats.Ap);
            if (stats.AttackSpeedPct > 0f)
            {
                string key = stats.AttackSpeedTarget == AttackSpeedTarget.Magic ? "StatAttackSpeedMagic" : "StatAttackSpeed";
                AddStatLine(tooltips, ref statIndex, key, stats.AttackSpeedPct);
            }
            AddStatLine(tooltips, ref statIndex, "StatCritChance", stats.CritChancePct);
            if (stats.CritDamageBonus > 0f)
                AddStatLine(tooltips, ref statIndex, "StatCritDamage", stats.CritDamageBonus * 100f);
            if (stats.MaxLife > 0)
                AddStatLine(tooltips, ref statIndex, "StatMaxLife", stats.MaxLife);
            if (stats.Defense > 0)
                AddStatLine(tooltips, ref statIndex, "StatDefense", stats.Defense);
            if (stats.Mana > 0)
                AddStatLine(tooltips, ref statIndex, "StatMana", stats.Mana);
            if (stats.ManaRegen > 0f)
                AddStatLine(tooltips, ref statIndex, "StatManaRegen", stats.ManaRegen);
            AddStatLine(tooltips, ref statIndex, "StatMoveSpeed", stats.MoveSpeedPct);
            AddStatLine(tooltips, ref statIndex, "StatVamp", stats.VampPct);
            AddStatLine(tooltips, ref statIndex, "StatHealShield", stats.HealShieldPct);
            if (stats.ArmorPenPct > 0f)
                AddStatLine(tooltips, ref statIndex, "StatArmorPen", stats.ArmorPenPct);
            if (stats.MagicPenPct > 0f)
                AddStatLine(tooltips, ref statIndex, "StatMagicPen", stats.MagicPenPct);
            if (stats.Haste > 0f)
                AddStatLine(tooltips, ref statIndex, "StatHaste", stats.Haste);
            AddStatLine(tooltips, ref statIndex, "StatTenacity", stats.TenacityPct);

            // 3) 唯一被动 / 主动说明
            int passiveIndex = 0;
            if (!string.IsNullOrEmpty(def.Passive))
            {
                string passive = Language.GetTextValue(def.PassiveKey);
                if (!string.IsNullOrEmpty(passive) && passive != def.PassiveKey)
                {
                    string[] lines = passive.Replace("\r\n", "\n").Split('\n');
                    foreach (string line in lines)
                    {
                        if (string.IsNullOrWhiteSpace(line)) continue;
                        tooltips.Add(new TooltipLine(Mod, "EquipPassive" + passiveIndex++, line.Trim())
                        {
                            OverrideColor = new Color(232, 226, 208),
                        });
                    }
                }

                EquipmentEffect effect = EquipmentEffectRegistry.Get(def.Passive);
                if (effect != null && effect.HasActive)
                {
                    string key = EquipmentKeybinds.GetActiveKeyDisplay();
                    tooltips.Add(new TooltipLine(Mod, "EquipActiveHint", L("ActiveKeyHint").Replace("{0}", key))
                    {
                        OverrideColor = new Color(242, 196, 88),
                    });
                }
            }

            // 4) 唯一性/上限说明
            tooltips.Add(new TooltipLine(Mod, "EquipUnique", L(UniqueKey(def.Kind)))
            {
                OverrideColor = new Color(128, 130, 140),
            });

            // 5) profile 标记（灾厄联动时显示；标准配置不显示以避免刷屏）
            if (profile.IsCalamity)
            {
                tooltips.Add(new TooltipLine(Mod, "EquipProfile", L("ProfileCalamity"))
                {
                    OverrideColor = new Color(210, 150, 255),
                });
            }

            // 6) 风味文本
            if (def.HasFlavor)
            {
                string flavor = Language.GetTextValue(def.FlavorKey);
                if (!string.IsNullOrEmpty(flavor) && flavor != def.FlavorKey)
                {
                    tooltips.Add(new TooltipLine(Mod, "EquipFlavor", flavor)
                    {
                        OverrideColor = new Color(130, 130, 145),
                    });
                }
            }
        }

        private void AddStatLine(List<TooltipLine> tooltips, ref int index, string key, float value)
        {
            if (value <= 0f) return;
            string text = L(key).Replace("{0}", Fmt(value));
            tooltips.Add(new TooltipLine(Mod, "EquipStat" + index++, text)
            {
                OverrideColor = new Color(178, 208, 242),
            });
        }
    }
}
