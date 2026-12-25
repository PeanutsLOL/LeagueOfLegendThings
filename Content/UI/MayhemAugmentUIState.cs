using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.UI.Elements;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;
using LeagueOfLegendThings.Content.Buffs.Mayhem;
using LeagueOfLegendThings.Content.Config;
using LeagueOfLegendThings.Content.Systems;

namespace LeagueOfLegendThings.Content.UI
{
    /// <summary>
    /// ARAM Mayhem 增幅器选择界面 — 3 张卡片，图标在上、名称和描述在下
    /// </summary>
    public class MayhemAugmentUIState : UIState
    {
        private DraggableUIPanel _panel;
        private UIText _title;
        private UIText _tierLabel;
        private SolidRect _topAccent;
        private AugmentCard[] _cards = new AugmentCard[3];
        private bool[] _cardRerolled = new bool[3];

        private string _tier = "";
        private string[] _currentOptions = new string[3];
        private HashSet<string> _usedAugments = new HashSet<string>();

        // ============ 开发者模式自选面板 ============
        private DraggableUIPanel _devPanel;
        private UIElement _devGrid;
        private UIText _devHint;
        private UIText _devPageLabel;
        private readonly UITextPanel<string>[] _devTabs = new UITextPanel<string>[3];
        private UITextPanel<string> _devPrev;
        private UITextPanel<string> _devNext;
        private UITextPanel<string> _devClose;
        private UITextPanel<string> _devPickButton;
        private string _devTier = "Silver";
        private int _devPage;
        private bool _reopenNormalAfterDev;
        private const int DevPerPage = 9;

        public bool SelectionMade { get; private set; }
        public string ChosenAugment { get; private set; }

        // ============ 初始化 ============

        public void OpenForTier(string tier)
        {
            _devPanel?.Remove();
            _reopenNormalAfterDev = false;
            _tier = tier;
            SelectionMade = false;
            ChosenAugment = "";
            _usedAugments.Clear();
            for (int i = 0; i < 3; i++) _cardRerolled[i] = false;

            RollFreshOptions();

            if (_panel == null) BuildPanel();
            else RefreshCards();

            if (_panel.Parent == null)
                Append(_panel);
        }

        public void Close()
        {
            _panel?.Remove();
            _devPanel?.Remove();
            _reopenNormalAfterDev = false;
        }

        public bool IsOpen => _panel?.Parent != null || _devPanel?.Parent != null;

        // ============ 面板构建 ============

        private void BuildPanel()
        {
            const int cardW = 204;
            const int cardH = 432;
            const int spacing = 22;
            const int padX = 28;
            const int headerH = 88;
            const int padBottom = 18;
            int contentW = 3 * cardW + 2 * spacing;
            int panelW = contentW + padX * 2;
            int panelH = headerH + cardH + padBottom;

            _panel = new DraggableUIPanel();
            _panel.SetPadding(0);
            _panel.BackgroundColor = new Color(12, 14, 24) * 0.985f;
            _panel.BorderColor = new Color(188, 160, 86);
            _panel.Width.Set(panelW, 0f);
            _panel.Height.Set(panelH, 0f);
            _panel.Left.Set(Main.screenWidth / 2f - panelW / 2f, 0f);
            _panel.Top.Set(Main.screenHeight / 2f - panelH / 2f, 0f);

            // 顶部装饰色条（颜色随层级更新）
            _topAccent = new SolidRect(panelW - 2, 3, TierColor(_tier) * 0.85f);
            _topAccent.Left.Set(1, 0f);
            _topAccent.Top.Set(1, 0f);
            _panel.Append(_topAccent);

            // 标题
            _title = new UIText(Language.GetTextValue("Mods.LeagueOfLegendThings.MayhemAugments.UI.ChooseTitle", "Choose Your Augment"), 1.25f);
            _title.HAlign = 0.5f;
            _title.Width.Set(panelW, 0f);
            _title.Left.Set(0, 0f);
            _title.Top.Set(15, 0f);
            _title.TextColor = new Color(246, 230, 190);
            _panel.Append(_title);

            // 层级标签
            _tierLabel = new UIText("", 0.84f);
            _tierLabel.HAlign = 0.5f;
            _tierLabel.Width.Set(panelW, 0f);
            _tierLabel.Left.Set(0, 0f);
            _tierLabel.Top.Set(47, 0f);
            _panel.Append(_tierLabel);

            // 标题区与卡片区的分隔线
            var divider = new SolidRect(contentW, 1, new Color(188, 160, 86) * 0.28f);
            divider.Left.Set(padX, 0f);
            divider.Top.Set(76, 0f);
            _panel.Append(divider);

            // 开发者模式入口（仅开启配置后显示）
            _devPickButton = new UITextPanel<string>(
                Language.GetTextValue("Mods.LeagueOfLegendThings.MayhemAugments.UI.DevPick", "开发者自选"), 0.72f);
            _devPickButton.Width.Set(118, 0f);
            _devPickButton.Height.Set(28, 0f);
            _devPickButton.Left.Set(panelW - padX - 118, 0f);
            _devPickButton.Top.Set(17, 0f);
            _devPickButton.SetPadding(4);
            _devPickButton.BackgroundColor = new Color(52, 40, 78);
            _devPickButton.BorderColor = new Color(168, 126, 222);
            _devPickButton.TextColor = new Color(240, 228, 255);
            _devPickButton.OnLeftClick += (_, _) => OpenDeveloperPicker(_tier);

            // 卡片
            int startX = padX;
            int cardTop = headerH;
            for (int i = 0; i < 3; i++)
            {
                var card = new AugmentCard(i, OnSelectCard, OnRerollCard);
                _cards[i] = card;
                card.Width.Set(cardW, 0f);
                card.Height.Set(cardH, 0f);
                card.Left.Set(startX + i * (cardW + spacing), 0f);
                card.Top.Set(cardTop, 0f);
                _panel.Append(card);
            }

            RefreshCards();
        }

        private void RefreshCards()
        {
            _tierLabel?.SetText(GetTierDisplayName(_tier));
            if (_tierLabel != null)
                _tierLabel.TextColor = TierColor(_tier);
            if (_topAccent != null)
                _topAccent.Fill = TierColor(_tier) * 0.85f;

            if (_devPickButton != null && _panel != null)
            {
                bool dev = ModContent.GetInstance<RuneConfig>().DeveloperMode;
                bool attached = _devPickButton.Parent != null;
                if (dev && !attached) _panel.Append(_devPickButton);
                else if (!dev && attached) _devPickButton.Remove();
            }

            for (int i = 0; i < 3; i++)
                _cards[i]?.SetAugment(_currentOptions[i], _tier, _cardRerolled[i]);
        }

        // ============ 随机抽取 ============

        private void RollFreshOptions()
        {
            string[] pool = PoolForTier(_tier);
            if (pool == null || pool.Length < 3) return;

            var shuffled = new List<string>(pool);
            int n = shuffled.Count;
            while (n > 1) { n--; int k = Main.rand.Next(n + 1); var t = shuffled[k]; shuffled[k] = shuffled[n]; shuffled[n] = t; }

            for (int i = 0; i < 3; i++)
            {
                _currentOptions[i] = shuffled[i];
                _usedAugments.Add(shuffled[i]);
            }
        }

        // ============ 回调 ============

        private void OnSelectCard(int cardIndex)
        {
            if (SelectionMade) return;
            string augment = _currentOptions[cardIndex];
            if (string.IsNullOrEmpty(augment)) return;
            SelectionMade = true;
            ChosenAugment = augment;
            ModContent.GetInstance<MayhemSelectionSystem>().CompleteSelection(augment, _tier);
            Close();
        }

        private void OnRerollCard(int cardIndex)
        {
            if (_cardRerolled[cardIndex]) return;
            string[] pool = PoolForTier(_tier);
            if (pool == null) return;

            var available = new List<string>();
            foreach (var a in pool)
                if (!_usedAugments.Contains(a)) available.Add(a);

            if (available.Count == 0) return;

            string roll = available[Main.rand.Next(available.Count)];
            _currentOptions[cardIndex] = roll;
            _usedAugments.Add(roll);
            _cardRerolled[cardIndex] = true;
            RefreshCards();
        }

        // ============ 开发者模式自选 ============

        /// <summary>打开自选增幅器面板（需要配置中开启开发者模式）。</summary>
        public void OpenDeveloperPicker(string initialTier = null)
        {
            if (!ModContent.GetInstance<RuneConfig>().DeveloperMode) return;

            bool normalVisible = _panel != null && _panel.Parent != null;
            if (normalVisible) _panel.Remove();
            _reopenNormalAfterDev = _reopenNormalAfterDev || normalVisible;

            if (!string.IsNullOrEmpty(initialTier) && IsValidTier(initialTier))
                _devTier = initialTier;
            else if (_reopenNormalAfterDev && IsValidTier(_tier))
                _devTier = _tier;
            else if (!IsValidTier(_devTier))
                _devTier = "Silver";
            _devPage = 0;

            EnsureDevPanel();
            RefreshDevPanel();
            if (_devPanel.Parent == null)
                Append(_devPanel);
        }

        private void CloseDeveloperPicker()
        {
            _devPanel?.Remove();
            if (_reopenNormalAfterDev)
            {
                _reopenNormalAfterDev = false;
                if (_panel != null)
                {
                    if (_panel.Parent == null) Append(_panel);
                    RefreshCards();
                }
            }
        }

        private static bool IsValidTier(string tier) =>
            tier is "Silver" or "Gold" or "Prismatic";

        private void EnsureDevPanel()
        {
            if (_devPanel != null) return;

            const int panelW = 720;
            const int panelH = 520;
            _devPanel = new DraggableUIPanel();
            _devPanel.SetPadding(0);
            _devPanel.BackgroundColor = new Color(14, 14, 26) * 0.98f;
            _devPanel.BorderColor = new Color(190, 120, 230);
            _devPanel.Width.Set(panelW, 0f);
            _devPanel.Height.Set(panelH, 0f);
            _devPanel.Left.Set(Main.screenWidth / 2f - panelW / 2f, 0f);
            _devPanel.Top.Set(Main.screenHeight / 2f - panelH / 2f, 0f);

            var title = new UIText(Language.GetTextValue("Mods.LeagueOfLegendThings.MayhemAugments.UI.DevTitle", "开发者模式 — 自选增幅器"), 1.15f);
            title.HAlign = 0.5f;
            title.Width.Set(panelW, 0f);
            title.Left.Set(0, 0f);
            title.Top.Set(12, 0f);
            title.TextColor = new Color(235, 205, 255);
            _devPanel.Append(title);

            _devHint = new UIText(Language.GetTextValue("Mods.LeagueOfLegendThings.MayhemAugments.UI.DevHint", "仅列出已实现的增幅器；点击卡片立即装备到对应层级。"), 0.68f);
            _devHint.HAlign = 0.5f;
            _devHint.Width.Set(panelW, 0f);
            _devHint.Left.Set(0, 0f);
            _devHint.Top.Set(42, 0f);
            _devHint.TextColor = new Color(170, 170, 195);
            _devPanel.Append(_devHint);

            string[] tiers = { "Silver", "Gold", "Prismatic" };
            string[] tabKeys = { "DevTabSilver", "DevTabGold", "DevTabPrismatic" };
            string[] fallback = { "白银", "黄金", "棱彩" };
            for (int i = 0; i < 3; i++)
            {
                string tier = tiers[i];
                var tab = new UITextPanel<string>(
                    Language.GetTextValue($"Mods.LeagueOfLegendThings.MayhemAugments.UI.{tabKeys[i]}", fallback[i]), 0.78f);
                tab.Width.Set(140, 0f);
                tab.Height.Set(28, 0f);
                tab.Left.Set(138 + i * 152, 0f);
                tab.Top.Set(68, 0f);
                tab.SetPadding(4);
                tab.BorderColor = new Color(120, 110, 150);
                tab.OnLeftClick += (_, _) =>
                {
                    _devTier = tier;
                    _devPage = 0;
                    RefreshDevPanel();
                };
                _devTabs[i] = tab;
                _devPanel.Append(tab);
            }

            _devGrid = new UIElement();
            _devGrid.Width.Set(664, 0f);
            _devGrid.Height.Set(330, 0f);
            _devGrid.Left.Set(28, 0f);
            _devGrid.Top.Set(104, 0f);
            _devPanel.Append(_devGrid);

            _devPrev = new UITextPanel<string>(
                Language.GetTextValue("Mods.LeagueOfLegendThings.MayhemAugments.UI.DevPrev", "上一页"), 0.78f);
            _devPrev.Width.Set(105, 0f);
            _devPrev.Height.Set(28, 0f);
            _devPrev.Left.Set(28, 0f);
            _devPrev.Top.Set(442, 0f);
            _devPrev.SetPadding(4);
            _devPrev.BorderColor = new Color(120, 110, 150);
            _devPrev.OnLeftClick += (_, _) =>
            {
                if (_devPage > 0)
                {
                    _devPage--;
                    RefreshDevPanel();
                }
            };
            _devPanel.Append(_devPrev);

            _devNext = new UITextPanel<string>(
                Language.GetTextValue("Mods.LeagueOfLegendThings.MayhemAugments.UI.DevNext", "下一页"), 0.78f);
            _devNext.Width.Set(105, 0f);
            _devNext.Height.Set(28, 0f);
            _devNext.Left.Set(141, 0f);
            _devNext.Top.Set(442, 0f);
            _devNext.SetPadding(4);
            _devNext.BorderColor = new Color(120, 110, 150);
            _devNext.OnLeftClick += (_, _) =>
            {
                string[] pool = PoolForTier(_devTier) ?? Array.Empty<string>();
                int pages = Math.Max(1, (pool.Length + DevPerPage - 1) / DevPerPage);
                if (_devPage < pages - 1)
                {
                    _devPage++;
                    RefreshDevPanel();
                }
            };
            _devPanel.Append(_devNext);

            _devPageLabel = new UIText("", 0.78f);
            _devPageLabel.HAlign = 0.5f;
            _devPageLabel.Width.Set(panelW, 0f);
            _devPageLabel.Left.Set(0, 0f);
            _devPageLabel.Top.Set(446, 0f);
            _devPageLabel.TextColor = new Color(210, 210, 225);
            _devPanel.Append(_devPageLabel);

            _devClose = new UITextPanel<string>(
                Language.GetTextValue("Mods.LeagueOfLegendThings.MayhemAugments.UI.DevClose", "关闭"), 0.78f);
            _devClose.Width.Set(100, 0f);
            _devClose.Height.Set(28, 0f);
            _devClose.Left.Set(592, 0f);
            _devClose.Top.Set(442, 0f);
            _devClose.SetPadding(4);
            _devClose.BackgroundColor = new Color(55, 40, 45);
            _devClose.BorderColor = new Color(150, 100, 100);
            _devClose.OnLeftClick += (_, _) => CloseDeveloperPicker();
            _devPanel.Append(_devClose);
        }

        private void RefreshDevPanel()
        {
            if (_devPanel == null || _devGrid == null) return;

            string[] pool = PoolForTier(_devTier) ?? Array.Empty<string>();
            int pages = Math.Max(1, (pool.Length + DevPerPage - 1) / DevPerPage);
            _devPage = Math.Clamp(_devPage, 0, pages - 1);

            string[] tiers = { "Silver", "Gold", "Prismatic" };
            for (int i = 0; i < 3; i++)
            {
                var tab = _devTabs[i];
                if (tab == null) continue;
                bool active = tiers[i] == _devTier;
                tab.BackgroundColor = active ? new Color(95, 65, 140) : new Color(36, 36, 54);
                tab.BorderColor = active ? TierColor(_devTier) : new Color(95, 95, 120);
                tab.TextColor = active ? Color.White : new Color(185, 185, 205);
            }

            _devPageLabel?.SetText(Language.GetTextValue(
                "Mods.LeagueOfLegendThings.MayhemAugments.UI.DevPage", _devPage + 1, pages));

            if (_devPrev != null)
            {
                bool enabled = _devPage > 0;
                _devPrev.BackgroundColor = enabled ? new Color(50, 50, 78) : new Color(30, 30, 42);
                _devPrev.TextColor = enabled ? Color.White : new Color(115, 115, 130);
            }
            if (_devNext != null)
            {
                bool enabled = _devPage < pages - 1;
                _devNext.BackgroundColor = enabled ? new Color(50, 50, 78) : new Color(30, 30, 42);
                _devNext.TextColor = enabled ? Color.White : new Color(115, 115, 130);
            }

            _devGrid.RemoveAllChildren();
            int start = _devPage * DevPerPage;
            int end = Math.Min(pool.Length, start + DevPerPage);
            for (int i = start; i < end; i++)
                AppendDevCard(i - start, pool[i]);
        }

        private void AppendDevCard(int slot, string augment)
        {
            const float cardW = 212f;
            const float cardH = 100f;
            const float gapX = 14f;
            const float gapY = 10f;
            int col = slot % 3;
            int row = slot / 3;

            var card = new UIPanel();
            card.Width.Set(cardW, 0f);
            card.Height.Set(cardH, 0f);
            card.Left.Set(col * (cardW + gapX), 0f);
            card.Top.Set(row * (cardH + gapY), 0f);
            card.SetPadding(0);
            card.BackgroundColor = new Color(31, 31, 47) * 0.97f;
            card.BorderColor = TierColor(_devTier) * 0.65f;
            card.OnLeftClick += (_, _) => SelectDevAugment(_devTier, augment);

            var icon = LoadAugmentIcon(augment);
            if (icon != null)
            {
                var img = new NonPremultipliedUIImage(icon);
                img.Width.Set(56, 0f);
                img.Height.Set(56, 0f);
                img.Left.Set(8, 0f);
                img.Top.Set(22, 0f);
                card.Append(img);
            }

            string display = Language.GetTextValue(
                $"Mods.LeagueOfLegendThings.MayhemAugments.{_devTier}.{augment}.DisplayName", augment);
            float nameScale = display.Length > 20 ? 0.62f : display.Length > 16 ? 0.68f : display.Length > 11 ? 0.74f : 0.82f;
            var nameText = new UIText(display, nameScale);
            nameText.Left.Set(72, 0f);
            nameText.Top.Set(15, 0f);
            nameText.Width.Set(130, 0f);
            nameText.TextColor = TierColor(_devTier);
            nameText.IgnoresMouseInteraction = true;
            card.Append(nameText);

            var idText = new UIText(augment, 0.60f);
            idText.Left.Set(72, 0f);
            idText.Top.Set(43, 0f);
            idText.Width.Set(130, 0f);
            idText.TextColor = new Color(145, 145, 170);
            idText.IgnoresMouseInteraction = true;
            card.Append(idText);

            var pickText = new UIText(
                Language.GetTextValue("Mods.LeagueOfLegendThings.MayhemAugments.UI.DevCardPick", "点击选择"), 0.62f);
            pickText.Left.Set(72, 0f);
            pickText.Top.Set(72, 0f);
            pickText.Width.Set(130, 0f);
            pickText.TextColor = new Color(190, 200, 225);
            pickText.IgnoresMouseInteraction = true;
            card.Append(pickText);

            _devGrid.Append(card);
        }

        private void SelectDevAugment(string tier, string augment)
        {
            var mp = Main.player[Main.myPlayer].GetModPlayer<MayhemPlayer>();
            if (!mp.TryDevSelectAugment(tier, augment, out string error))
            {
                if (!string.IsNullOrEmpty(error))
                    Main.NewText(error, 255, 120, 120);
                return;
            }

            string display = Language.GetTextValue(
                $"Mods.LeagueOfLegendThings.MayhemAugments.{tier}.{augment}.DisplayName", augment);
            string msg = Language.GetTextValue(
                "Mods.LeagueOfLegendThings.MayhemAugments.UI.DevSelected", tier, display);
            Main.NewText(msg, 190, 220, 255);
        }

        internal static Asset<Texture2D> LoadAugmentIcon(string codeName)
        {
            if (codeName != null && IconPaths.TryGetValue(codeName, out string path))
            {
                try { return ModContent.Request<Texture2D>(path, AssetRequestMode.ImmediateLoad); }
                catch { }
            }
            return null;
        }

        // ============ 辅助 ============

        private static string[] PoolForTier(string tier) => tier switch
        {
            "Silver" => SilverAugments.AllAugments,
            "Gold" => GoldAugments.AllAugments,
            "Prismatic" => PrismaticAugments.AllAugments,
            _ => null
        };

        private static string GetTierDisplayName(string tier) => tier switch
        {
            "Silver" => Language.GetTextValue("Mods.LeagueOfLegendThings.MayhemAugments.UI.SilverLabel", "Silver Augment — Pre-Hardmode"),
            "Gold" => Language.GetTextValue("Mods.LeagueOfLegendThings.MayhemAugments.UI.GoldLabel", "Gold Augment — Hardmode"),
            "Prismatic" => Language.GetTextValue("Mods.LeagueOfLegendThings.MayhemAugments.UI.PrismaticLabel", "Prismatic Augment — All Mech Bosses"),
            _ => ""
        };

        private static Color TierColor(string tier) => tier switch
        {
            "Silver" => new Color(180, 180, 200),
            "Gold" => new Color(230, 190, 60),
            "Prismatic" => new Color(210, 80, 230),
            _ => Color.White
        };

        /// <summary>内部名 → 材质资源路径映射</summary>
        internal static readonly Dictionary<string, string> IconPaths = new()
        {
            ["BluntForce"] = "LeagueOfLegendThings/Content/Icon/Blunt_Force_mayhem_augment",
            ["ForgedByTheMaster"] = "LeagueOfLegendThings/Content/Icon/MayhemAugments/ForgedByTheMaster",
            ["Deft"] = "LeagueOfLegendThings/Content/Icon/Deft_mayhem_augment",
            ["Erosion"] = "LeagueOfLegendThings/Content/Icon/Erosion_mayhem_augment",
            ["DiveBomber"] = "LeagueOfLegendThings/Content/Icon/Dive_Bomber_mayhem_augment",
            ["DontBlink"] = "LeagueOfLegendThings/Content/Icon/Don't_Blink_mayhem_augment",
            ["EscAPADe"] = "LeagueOfLegendThings/Content/Icon/EscAPADe_mayhem_augment",
            ["CelestialBody"] = "LeagueOfLegendThings/Content/Icon/Celestial_Body_mayhem_augment",
            ["CriticalRhythm"] = "LeagueOfLegendThings/Content/Icon/Critical_Rhythm_mayhem_augment",
            ["DoubleTap"] = "LeagueOfLegendThings/Content/Icon/Double_Tap_mayhem_augment",
            ["EscapePlan"] = "LeagueOfLegendThings/Content/Icon/Escape_Plan_mayhem_augment",
            ["Firebrand"] = "LeagueOfLegendThings/Content/Icon/Firebrand_mayhem_augment",
            ["SoulSiphon"] = "LeagueOfLegendThings/Content/Icon/Soul_Siphon_mayhem_augment",
            ["ThreadtheNeedle"] = "LeagueOfLegendThings/Content/Icon/MayhemAugments/ThreadtheNeedle",
            ["GetExcited"] = "LeagueOfLegendThings/Content/Icon/Get_Excited_mayhem_augment",
            ["Goliath"] = "LeagueOfLegendThings/Content/Icon/Goliath_mayhem_augment",
            ["GiantSlayer"] = "LeagueOfLegendThings/Content/Icon/Giant_Slayer_mayhem_augment",
            ["GlassCannon"] = "LeagueOfLegendThings/Content/Icon/Glass_Cannon_mayhem_augment",
            ["DualWield"] = "LeagueOfLegendThings/Content/Icon/Dual_Wield_mayhem_augment",
            ["CircleOfDeath"] = "LeagueOfLegendThings/Content/Icon/Circle_of_Death_mayhem_augment",
            ["Dropkick"] = "LeagueOfLegendThings/Content/Icon/Dropkick_mayhem_augment",

            // 新增当前版本增幅器图标（op.gg / Riot 官方素材）
            ["ADAPt"] = "LeagueOfLegendThings/Content/Icon/MayhemAugments/ADAPt",
            ["FirstAidKit"] = "LeagueOfLegendThings/Content/Icon/MayhemAugments/FirstAidKit",
            ["Goredrink"] = "LeagueOfLegendThings/Content/Icon/MayhemAugments/Goredrink",
            ["Homeguard"] = "LeagueOfLegendThings/Content/Icon/MayhemAugments/Homeguard",
            ["HeavyHitter"] = "LeagueOfLegendThings/Content/Icon/MayhemAugments/HeavyHitter",
            ["LightemUp"] = "LeagueOfLegendThings/Content/Icon/MayhemAugments/LightemUp",
            ["KillSecured"] = "LeagueOfLegendThings/Content/Icon/MayhemAugments/KillSecured",
            ["LonelyWarrior"] = "LeagueOfLegendThings/Content/Icon/MayhemAugments/LonelyWarrior",
            ["MindtoMatter"] = "LeagueOfLegendThings/Content/Icon/MayhemAugments/MindtoMatter",
            ["Stats"] = "LeagueOfLegendThings/Content/Icon/MayhemAugments/Stats",
            ["TransmuteGold"] = "LeagueOfLegendThings/Content/Icon/MayhemAugments/TransmuteGold",
            ["Typhoon"] = "LeagueOfLegendThings/Content/Icon/MayhemAugments/Typhoon",
            ["Zealot"] = "LeagueOfLegendThings/Content/Icon/MayhemAugments/Zealot",
            ["WitchfulThinking"] = "LeagueOfLegendThings/Content/Icon/MayhemAugments/WitchfulThinking",
            ["TankItOrLeaveIt"] = "LeagueOfLegendThings/Content/Icon/MayhemAugments/TankItOrLeaveIt",
            ["CriticalMissile"] = "LeagueOfLegendThings/Content/Icon/MayhemAugments/CriticalMissile",
            ["CriticalHealing"] = "LeagueOfLegendThings/Content/Icon/MayhemAugments/CriticalHealing",
            ["DawnbringersResolve"] = "LeagueOfLegendThings/Content/Icon/MayhemAugments/DawnbringersResolve",
            ["ItsCritical"] = "LeagueOfLegendThings/Content/Icon/MayhemAugments/ItsCritical",
            ["StatsOnStats"] = "LeagueOfLegendThings/Content/Icon/MayhemAugments/StatsOnStats",
            ["TransmutePrismatic"] = "LeagueOfLegendThings/Content/Icon/MayhemAugments/TransmutePrismatic",
            ["WarlockJuicebox"] = "LeagueOfLegendThings/Content/Icon/MayhemAugments/WarlockJuicebox",
            ["SpiritualPurification"] = "LeagueOfLegendThings/Content/Icon/MayhemAugments/SpiritualPurification",
            ["HandOfBaron"] = "LeagueOfLegendThings/Content/Icon/MayhemAugments/HandOfBaron",
            ["StatsOnStatsOnStats"] = "LeagueOfLegendThings/Content/Icon/MayhemAugments/StatsOnStatsOnStats",
            ["TapDancer"] = "LeagueOfLegendThings/Content/Icon/MayhemAugments/TapDancer",
            ["MasterofDuality"] = "LeagueOfLegendThings/Content/Icon/MayhemAugments/MasterofDuality",
            ["OminousPact"] = "LeagueOfLegendThings/Content/Icon/MayhemAugments/OminousPact",
        };

        /// <summary>
        /// 纯色矩形：用于细色条与分隔线，避免 UIPanel 9-slice 在 1–4px 高度下绘制不稳定。
        /// </summary>
        private class SolidRect : UIElement
        {
            public Color Fill;

            public SolidRect(float width, float height, Color fill)
            {
                Width.Set(width, 0f);
                Height.Set(height, 0f);
                Fill = fill;
            }

            protected override void DrawSelf(SpriteBatch spriteBatch)
            {
                CalculatedStyle d = GetDimensions();
                int x = (int)Math.Round(d.X);
                int y = (int)Math.Round(d.Y);
                int w = (int)Math.Round(d.Width);
                int h = Math.Max(1, (int)Math.Round(d.Height));
                if (w <= 0 || h <= 0) return;
                spriteBatch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(x, y, w, h), Fill);
            }
        }

        // ============ 卡片类 ============

        private class AugmentCard : UIElement
        {
            private readonly int _index;
            private readonly Action<int> _onSelect;
            private readonly Action<int> _onReroll;

            private string _augmentName;
            private string _tier;
            private bool _rerolled;
            private Asset<Texture2D> _icon;

            public AugmentCard(int index, Action<int> onSelect, Action<int> onReroll)
            {
                _index = index; _onSelect = onSelect; _onReroll = onReroll;
            }

            public void SetAugment(string name, string tier, bool rerolled)
            {
                _augmentName = name; _tier = tier; _rerolled = rerolled;
                _icon = LoadIcon(name);
                BuildCard();
            }

            private static Asset<Texture2D> LoadIcon(string codeName)
            {
                if (IconPaths.TryGetValue(codeName ?? "", out string path))
                {
                    try { return ModContent.Request<Texture2D>(path, AssetRequestMode.ImmediateLoad); }
                    catch { }
                }
                return null;
            }

            private void BuildCard()
            {
                RemoveAllChildren();

                float w = Width.Pixels > 0 ? Width.Pixels : 204;
                float h = Height.Pixels > 0 ? Height.Pixels : 432;

                // 卡片背景（统一的圆角面板 + 层级色顶部细条）
                var bg = new UIPanel();
                bg.Width.Set(w, 0f);
                bg.Height.Set(h, 0f);
                bg.SetPadding(0);
                bg.BackgroundColor = new Color(25, 26, 38) * 0.98f;
                bg.BorderColor = TierBorder(_tier) * 0.78f;
                Append(bg);

                var accent = new SolidRect(w - 2, 4, TierAccent(_tier));
                accent.Left.Set(1, 0f);
                accent.Top.Set(1, 0f);
                bg.Append(accent);

                // 图标区域：居中，保留统一的留白
                float iconSize = Math.Min(136f, w - 44f);
                float iconTop = 16f;
                float iconLeft = (w - iconSize) * 0.5f;

                var iconFrame = new UIPanel();
                iconFrame.Width.Set(iconSize, 0f);
                iconFrame.Height.Set(iconSize, 0f);
                iconFrame.Left.Set(iconLeft, 0f);
                iconFrame.Top.Set(iconTop, 0f);
                iconFrame.SetPadding(0);
                iconFrame.BackgroundColor = new Color(13, 15, 25) * 0.92f;
                iconFrame.BorderColor = TierBorder(_tier) * 0.55f;
                bg.Append(iconFrame);

                // 图标图像 — 使用 NonPremultiplied 修复透明 PNG 边缘色溢
                if (_icon != null)
                {
                    var img = new NonPremultipliedUIImage(_icon);
                    img.Width.Set(iconSize - 8, 0f);
                    img.Height.Set(iconSize - 8, 0f);
                    img.Left.Set(4, 0f);
                    img.Top.Set(4, 0f);
                    iconFrame.Append(img);
                }
                else
                {
                    var fallback = new UIText(_augmentName ?? "???", 0.9f);
                    fallback.HAlign = 0.5f;
                    fallback.VAlign = 0.5f;
                    iconFrame.Append(fallback);
                }

                // 层级小标（图标框内右上角，不压住边框）
                const float badgeW = 54f;
                const float badgeH = 18f;
                var tierBadge = new UIPanel();
                tierBadge.Width.Set(badgeW, 0f);
                tierBadge.Height.Set(badgeH, 0f);
                tierBadge.Left.Set(iconLeft + iconSize - badgeW - 8f, 0f);
                tierBadge.Top.Set(iconTop + 8f, 0f);
                tierBadge.SetPadding(0);
                tierBadge.BackgroundColor = TierAccent(_tier) * 0.95f;
                tierBadge.BorderColor = Color.Transparent;
                var badgeText = new UIText(_tier ?? "", 0.62f);
                badgeText.HAlign = 0.5f;
                badgeText.VAlign = 0.5f;
                badgeText.TextColor = Color.White;
                tierBadge.Append(badgeText);
                bg.Append(tierBadge);

                // 名称
                float nameTop = iconTop + iconSize + 14f;
                string locNameKey = $"Mods.LeagueOfLegendThings.MayhemAugments.{_tier}.{_augmentName}.DisplayName";
                string displayName = Language.GetTextValue(locNameKey, _augmentName ?? "");
                float nameScale = displayName.Length > 20 ? 0.72f : displayName.Length > 16 ? 0.80f : 0.94f;
                var nameText = new UIText(displayName, nameScale);
                nameText.HAlign = 0.5f;
                nameText.Top.Set(nameTop, 0f);
                nameText.Width.Set(w - 24f, 0f);
                nameText.Left.Set(12f, 0f);
                nameText.TextColor = TierColor(_tier);
                bg.Append(nameText);

                // 描述：放在内嵌的深色区域里，避免长描述把按钮顶开
                float descPanelTop = 196f;
                float descPanelH = 140f;
                var descPanel = new UIPanel();
                descPanel.Width.Set(w - 28f, 0f);
                descPanel.Height.Set(descPanelH, 0f);
                descPanel.Left.Set(14f, 0f);
                descPanel.Top.Set(descPanelTop, 0f);
                descPanel.SetPadding(0);
                descPanel.BackgroundColor = new Color(10, 11, 18) * 0.9f;
                descPanel.BorderColor = TierBorder(_tier) * 0.25f;
                bg.Append(descPanel);

                string desc = GetDesc(_augmentName);
                float descScale = desc.Length > 110 ? 0.67f : desc.Length > 75 ? 0.70f : 0.75f;
                var descText = new UIText(desc, descScale);
                descText.Top.Set(8f, 0f);
                descText.Left.Set(10f, 0f);
                descText.Width.Set(w - 48f, 0f);
                descText.TextColor = new Color(193, 195, 210);
                descText.IsWrapped = true;
                descText.TextOriginX = 0f;
                descPanel.Append(descText);

                // 按钮区：固定贴底，三张卡片完全一致
                float btnW = w - 28f;
                float btnX = 14f;
                float btnH = 34f;
                float rerollH = 32f;
                float btnBottom = h - 14f;
                float rerollTop = btnBottom - rerollH;
                float selectTop = rerollTop - 6f - btnH;

                string selectText = Language.GetTextValue("Mods.LeagueOfLegendThings.MayhemAugments.UI.Select", "Select");
                var selectBtn = new UITextPanel<string>(selectText, 0.86f);
                selectBtn.Width.Set(btnW, 0f);
                selectBtn.Height.Set(btnH, 0f);
                selectBtn.Left.Set(btnX, 0f);
                selectBtn.Top.Set(selectTop, 0f);
                selectBtn.SetPadding(6);
                selectBtn.BackgroundColor = new Color(40, 102, 58);
                selectBtn.BorderColor = new Color(104, 184, 116);
                selectBtn.TextColor = new Color(244, 250, 244);
                selectBtn.OnLeftClick += (_, _) => _onSelect(_index);
                bg.Append(selectBtn);

                // 刷新按钮
                string rerollText = _rerolled
                    ? Language.GetTextValue("Mods.LeagueOfLegendThings.MayhemAugments.UI.Rerolled", "↻ Rerolled")
                    : Language.GetTextValue("Mods.LeagueOfLegendThings.MayhemAugments.UI.Reroll", "↻ Reroll");
                var rerollBtn = new UITextPanel<string>(rerollText, 0.76f);
                rerollBtn.Width.Set(btnW, 0f);
                rerollBtn.Height.Set(rerollH, 0f);
                rerollBtn.Left.Set(btnX, 0f);
                rerollBtn.Top.Set(rerollTop, 0f);
                rerollBtn.SetPadding(5);

                if (_rerolled)
                {
                    rerollBtn.BackgroundColor = new Color(34, 34, 44);
                    rerollBtn.BorderColor = new Color(62, 62, 72);
                    rerollBtn.TextColor = new Color(120, 120, 130);
                }
                else
                {
                    rerollBtn.BackgroundColor = new Color(44, 44, 72);
                    rerollBtn.BorderColor = new Color(110, 110, 158);
                    rerollBtn.TextColor = new Color(220, 220, 240);
                    rerollBtn.OnLeftClick += (_, _) => _onReroll(_index);
                }
                bg.Append(rerollBtn);
            }

            // ============ 配色 ============

            private static Color TierBorder(string t) => t switch
            { "Silver" => new Color(170, 175, 205), "Gold" => new Color(214, 178, 68), "Prismatic" => new Color(196, 92, 220), _ => new Color(100, 100, 100) };

            private static Color TierAccent(string t) => t switch
            { "Silver" => new Color(120, 125, 165), "Gold" => new Color(192, 155, 46), "Prismatic" => new Color(164, 58, 190), _ => new Color(80, 80, 80) };

            private static Color TierColor(string t) => t switch
            { "Silver" => new Color(196, 199, 224), "Gold" => new Color(246, 210, 92), "Prismatic" => new Color(230, 125, 245), _ => Color.White };

            // ============ 描述 ============

            private string GetDesc(string name)
            {
                if (string.IsNullOrEmpty(name)) return name;
                string descKey = $"Mods.LeagueOfLegendThings.MayhemAugments.{_tier}.{name}.Description";
                string localized = Language.GetTextValue(descKey);
                // 如果本地化值等于 key（即未找到本地化），返回 internal name
                if (localized == descKey) return name;
                return localized;
            }
        }

        // ============ 可拖拽面板 ============

        private class DraggableUIPanel : UIPanel
        {
            private bool _dragging;
            private Vector2 _dragOffset;

            public override void LeftMouseDown(UIMouseEvent evt)
            {
                if (evt.Target == this)
                {
                    _dragging = true;
                    _dragOffset = new Vector2(Main.mouseX, Main.mouseY) - new Vector2(Left.Pixels, Top.Pixels);
                }
                base.LeftMouseDown(evt);
            }

            public override void LeftMouseUp(UIMouseEvent evt)
            {
                _dragging = false;
                base.LeftMouseUp(evt);
            }

            public override void Update(GameTime gameTime)
            {
                base.Update(gameTime);
                if (_dragging)
                {
                    Left.Pixels = Main.mouseX - _dragOffset.X;
                    Top.Pixels = Main.mouseY - _dragOffset.Y;
                    Left.Percent = 0f;
                    Top.Percent = 0f;
                }
                if (!Main.mouseLeft) _dragging = false;
            }
        }

    }
}
