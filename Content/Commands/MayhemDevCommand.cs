using System;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;
using LeagueOfLegendThings.Content.Buffs.Mayhem;
using LeagueOfLegendThings.Content.Config;
using LeagueOfLegendThings.Content.UI;

namespace LeagueOfLegendThings.Content.Commands
{
    /// <summary>
    /// 开发者模式命令：/mayhemdev 打开自选面板；/mayhemdev &lt;tier&gt; &lt;ID或名称&gt; 直接设置增幅器。
    /// 需要先在 设置 → 符文配置 → 开发者模式 中开启。
    /// </summary>
    public class MayhemDevCommand : ModCommand
    {
        public override CommandType Type => CommandType.Chat;

        public override string Command => "mayhemdev";

        public override string Usage => "/mayhemdev（打开自选面板） 或 /mayhemdev <silver|gold|prismatic> <增幅器ID或名称>";

        public override string Description => "开发者模式：自选海克斯增幅器进行测试";

        public override void Action(CommandCaller caller, string input, string[] args)
        {
            if (!ModContent.GetInstance<RuneConfig>().DeveloperMode)
            {
                Main.NewText(Language.GetTextValue(
                    "Mods.LeagueOfLegendThings.MayhemAugments.UI.DevDisabled"), 255, 120, 120);
                return;
            }

            if (args.Length == 0)
            {
                ModContent.GetInstance<MayhemUISystem>().OpenDeveloperPicker();
                return;
            }

            if (args.Length < 2)
            {
                Main.NewText(Usage, 255, 190, 90);
                return;
            }

            string tier = NormalizeTier(args[0]);
            if (tier == null)
            {
                Main.NewText(Usage, 255, 190, 90);
                return;
            }

            string query = string.Join(" ", args, 1, args.Length - 1);
            string key = ResolveAugment(tier, query);
            if (key == null)
            {
                Main.NewText(Language.GetTextValue(
                    "Mods.LeagueOfLegendThings.MayhemAugments.UI.DevInvalid", query), 255, 120, 120);
                return;
            }

            var mp = caller.Player.GetModPlayer<MayhemPlayer>();
            if (!mp.TryDevSelectAugment(tier, key, out string error))
            {
                if (!string.IsNullOrEmpty(error))
                    Main.NewText(error, 255, 120, 120);
                return;
            }

            string display = Language.GetTextValue(
                $"Mods.LeagueOfLegendThings.MayhemAugments.{tier}.{key}.DisplayName", key);
            string msg = Language.GetTextValue(
                "Mods.LeagueOfLegendThings.MayhemAugments.UI.DevSelected", tier, display);
            Main.NewText(msg, 190, 220, 255);
        }

        private static string NormalizeTier(string input)
        {
            if (input == null) return null;
            switch (input.Trim().ToLowerInvariant())
            {
                case "silver":
                case "s":
                case "白银":
                    return "Silver";
                case "gold":
                case "g":
                case "黄金":
                    return "Gold";
                case "prismatic":
                case "p":
                case "棱彩":
                    return "Prismatic";
                default:
                    return null;
            }
        }

        private static string ResolveAugment(string tier, string query)
        {
            string[] pool = tier switch
            {
                "Silver" => SilverAugments.AllAugments,
                "Gold" => GoldAugments.AllAugments,
                "Prismatic" => PrismaticAugments.AllAugments,
                _ => null
            };
            if (pool == null || string.IsNullOrWhiteSpace(query)) return null;

            string trimmed = query.Trim();
            foreach (string key in pool)
            {
                if (key.Equals(trimmed, StringComparison.OrdinalIgnoreCase))
                    return key;

                string display = Language.GetTextValue(
                    $"Mods.LeagueOfLegendThings.MayhemAugments.{tier}.{key}.DisplayName", key);
                if (display.Equals(trimmed, StringComparison.OrdinalIgnoreCase))
                    return key;
            }
            return null;
        }
    }
}
