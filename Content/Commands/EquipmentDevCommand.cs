using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using LeagueOfLegendThings.Content.Config;
using LeagueOfLegendThings.Content.Systems;
using LeagueOfLegendThings.Content.Systems.Equipment;

namespace LeagueOfLegendThings.Content.Commands
{
    /// <summary>
    /// 开发者模式调试命令（需在 设置 → 符文配置 → 开发者模式 开启）：
    /// /equipstats —— 打印当前装备聚合/上限/生效加成；
    /// /equipgive &lt;Id|all&gt; —— 快捷获取测试装备。
    /// </summary>
    public class EquipmentDevCommand : ModCommand
    {
        public override CommandType Type => CommandType.Chat;
        public override string Command => "equipstats";
        public override string Usage => "/equipstats";
        public override string Description => "开发者模式：打印当前装备聚合属性、上限、直接 AD/AP 与武器面板（W→P，x/N，y(x)）明细";

        public override void Action(CommandCaller caller, string input, string[] args)
        {
            if (!ModContent.GetInstance<RuneConfig>().DeveloperMode)
            {
                Main.NewText("需要先在 设置 → 符文配置 → 开发者模式 中开启。", 255, 120, 120);
                return;
            }
            Player player = caller.Player;
            EquipmentPlayer ep = player.GetModPlayer<EquipmentPlayer>();
            EquipmentProfile profile = EquipmentProfileSystem.Current;
            var sb = new StringBuilder();
            sb.Append("[Equipment] profile=").Append(profile.IsCalamity ? "Calamity" : "Vanilla");
            sb.Append(" | calInstalled=").Append(EquipmentProfileSystem.CalamityInstalled);
            sb.Append(" | active=[").Append(ep.DescribeActive()).Append(']');
            if (ep.IgnoredDefs.Count > 0)
            {
                sb.Append(" | ignored(unique)=");
                for (int i = 0; i < ep.IgnoredDefs.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    sb.Append(ep.IgnoredDefs[i].Id);
                }
            }
            Main.NewText(sb.ToString(), 170, 210, 255);

            EquipmentStatBlock s = ep.Stats;
            string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
            Main.NewText(
                $"[Caps] AD {F(s.Ad)}/{F(profile.CapAd)} (+Atma {F(ep.GearAd - s.Ad)}) AP {F(s.Ap)}/{F(profile.CapAp)} " +
                $"AS {F(s.AttackSpeedPhysical * 100)}/{F(profile.CapAttackSpeedPct * 100)}% Crit {F(s.CritChancePct)}/{F(profile.CapCritChancePct)} " +
                $"CritDmg +{F(s.CritDamageBonus)}/{F(profile.CapCritDamageBonus)} HP {s.MaxLife}/{profile.CapMaxLife} Def {s.Defense}/{profile.CapDefense} " +
                $"Mana {s.Mana}/{profile.CapMana} Regen {F(s.ManaRegen)}/{F(profile.CapManaRegen)} Move {F(s.MoveSpeed * 100)}/{F(profile.CapMoveSpeed * 100)}% " +
                $"Vamp {F(s.VampPct)}/{F(profile.CapVampPct)}% HealShield {F(s.HealShieldPct)}/{F(profile.CapHealShieldPct)}% " +
                $"ArmorPen {F(s.ArmorPenPct)}/{F(profile.CapArmorPenPct)}% MagicPen {F(s.MagicPenPct)}/{F(profile.CapMagicPenPct)}% " +
                $"Tenacity {F(s.TenacityPct)}/{F(profile.CapTenacityPct)}% Haste {F(s.Haste)} (CDR {F(s.HasteCdr * 100)}%)",
                190, 235, 200);

            AdApHelper.GetCurrentAdAp(player, out int ad, out int ap);
            float physBonus = AdApHelper.GetPhysicalBonus(player);
            float magicBonus = AdApHelper.GetMagicalBonus(player);
            float heldBonus = RuneDamageHelper.GetHeldWeaponBonus(player);
            string heldName = player.HeldItem != null && !player.HeldItem.IsAir ? player.HeldItem.Name : "(empty)";
            int pieces = ep.ActiveEquipmentCount;
            float g = (float)Math.Pow(EquipmentStatSystem.PanelCurveProgress(pieces), EquipmentStatSystem.PanelCurveExponent);
            float curveY = EquipmentStatSystem.ComputePanelCurveValue(ep.FinalAd, ep.FinalAp, pieces);
            Main.NewText(
                $"[Panel] held={heldName} baseW={F(ep.BaseWeaponPanel)} finalPanel={F(ep.FinalWeaponPanel)} effectivePanel={F(ep.EffectiveWeaponPanel)} (GetWeaponDamage={player.GetWeaponDamage(player.HeldItem)}) | " +
                $"AD={F(ep.FinalAd)}≈{ad} AP={F(ep.FinalAp)}≈{ap} | gearAD={F(ep.GearAd)} gearAP={F(ep.GearAp)} | " +
                $"hexAD={F(ep.HexAd)} hexAP={F(ep.HexAp)} | " +
                $"x={Math.Clamp(pieces, 1, EquipmentStatSystem.PanelCurveMaxPieces)}/{EquipmentStatSystem.PanelCurveMaxPieces} g(t)={F(g)} y(x)={F(curveY)} min(W,y)={F(ep.FinalWeaponPanel)} | " +
                $"AD/AP bonus: phys +{F(ep.PhysicalDamageBonus * 100)}% magic +{F(ep.MagicalDamageBonus * 100)}% | " +
                $"physBonus={F(physBonus * 100)}% magicBonus={F(magicBonus * 100)}% runeHeldBonus={F(heldBonus * 100)}%",
                235, 220, 170);

            for (int i = 0; i < ep.ActiveEffectOrder.Count; i++)
            {
                (EquipmentDef def, EquipmentEffect effect) = ep.ActiveEffectOrder[i];
                if (!effect.HasActive) continue;
                int cd = ep.GetActiveCooldownRemaining(effect.Id);
                int max = ep.GetActiveCooldownMax(def);
                Main.NewText($"[Active] {def.Id} key={EquipmentKeybinds.GetActiveKeyDisplay()} cd={cd}/{max} ticks", 255, 210, 140);
            }
        }
    }

    public class EquipmentGiveCommand : ModCommand
    {
        public override CommandType Type => CommandType.Chat;
        public override string Command => "equipgive";
        public override string Usage => "/equipgive <装备Id|all> [数量]";
        public override string Description => "开发者模式：获取测试装备（Id 见 tools/equipment/manifest.json；all = 全部装备）";

        public override void Action(CommandCaller caller, string input, string[] args)
        {
            if (!ModContent.GetInstance<RuneConfig>().DeveloperMode)
            {
                Main.NewText("需要先在 设置 → 符文配置 → 开发者模式 中开启。", 255, 120, 120);
                return;
            }
            if (args.Length == 0)
            {
                Main.NewText(Usage, 255, 190, 90);
                return;
            }
            int count = 1;
            if (args.Length >= 2 && int.TryParse(args[1], out int parsed))
                count = Math.Clamp(parsed, 1, 99);

            Player player = caller.Player;
            if (args[0].Equals("all", StringComparison.OrdinalIgnoreCase))
            {
                foreach (EquipmentDef def in EquipmentCatalog.All)
                {
                    if (def.ItemType > 0)
                        player.QuickSpawnItem(player.GetSource_Misc("EquipmentDev"), def.ItemType, 1);
                }
                player.QuickSpawnItem(player.GetSource_Misc("EquipmentDev"), ModContent.ItemType<Items.Equipment.Materials.ArenaPrism>(), 20);
                Main.NewText($"[Equipment] 已发放全部 {EquipmentCatalog.All.Count} 件装备 + 20 个斗魂棱彩。", 190, 230, 190);
                return;
            }

            EquipmentDef target = EquipmentCatalog.Get(args[0]);
            if (target == null)
            {
                foreach (EquipmentDef def in EquipmentCatalog.All)
                {
                    if (string.Equals(Lang.GetItemNameValue(def.ItemType), args[0], StringComparison.OrdinalIgnoreCase))
                    {
                        target = def;
                        break;
                    }
                }
            }
            if (target == null || target.ItemType <= 0)
            {
                Main.NewText($"[Equipment] 未知装备 Id: {args[0]}", 255, 120, 120);
                return;
            }
            player.QuickSpawnItem(player.GetSource_Misc("EquipmentDev"), target.ItemType, count);
            Main.NewText($"[Equipment] 已发放 {target.Id} ×{count}。", 190, 230, 190);
        }
    }
}
