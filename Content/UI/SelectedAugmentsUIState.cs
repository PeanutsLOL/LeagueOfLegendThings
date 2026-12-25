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

namespace LeagueOfLegendThings.Content.UI
{
    /// <summary>
    /// 左下角的“已选海克斯”控件：按钮显示当前已选数量，按下展开所有已选增幅器及详细信息。
    /// 默认收起；位置自动跟随 AD/AP 面板上方。
    /// </summary>
    public class SelectedAugmentsUIState : UIState
    {
        private const float PanelWidth = 560f;
        private const float PanelHeight = 462f;
        private const float ButtonWidth = 132f;
        private const float ButtonHeight = 28f;

        public UITextPanel<string> Button;
        public UIPanel Panel;

        private bool _open;
        private string _lastSignature = "";
        private string _lastButtonText = "";

        public bool IsOpen => _open && Panel?.Parent != null;

        public override void OnInitialize()
        {
            Button = new UITextPanel<string>("", 0.78f);
            Button.Width.Set(ButtonWidth, 0f);
            Button.Height.Set(ButtonHeight, 0f);
            Button.SetPadding(4);
            Button.BackgroundColor = new Color(38, 32, 56) * 0.96f;
            Button.BorderColor = new Color(165, 140, 80);
            Button.TextColor = new Color(246, 232, 198);
            Button.OnLeftClick += (_, _) => Toggle();
            Append(Button);

            Panel = new UIPanel();
            Panel.Width.Set(PanelWidth, 0f);
            Panel.Height.Set(PanelHeight, 0f);
            Panel.SetPadding(0);
            Panel.BackgroundColor = new Color(14, 15, 25) * 0.98f;
            Panel.BorderColor = new Color(155, 132, 75);
        }

        public void Show()
        {
            if (Button != null && Button.Parent == null)
                Append(Button);
        }

        public void Hide()
        {
            _open = false;
            _lastSignature = "";
            Panel?.Remove();
            Button?.Remove();
        }

        public void Toggle()
        {
            _open = !_open;
            if (_open)
            {
                RefreshPanel(true);
                if (Panel.Parent == null)
                    Append(Panel);
            }
            else
            {
                Panel.Remove();
            }
            UpdateButtonText();
            UpdateLayout();
        }

        public void Close()
        {
            if (!_open) return;
            _open = false;
            Panel.Remove();
            UpdateButtonText();
        }

        public void UpdateLayout()
        {
            if (Button == null) return;

            var cfg = ModContent.GetInstance<RuneConfig>();
            float hudScale = Math.Clamp(cfg.AdApHudScale, RuneConfig.AdApHudScaleMin, RuneConfig.AdApHudScaleMax) / 100f;
            float hudH = (28f * 2f + 7f * 2f) * hudScale;
            float hudX = cfg.AdApHudX >= 0f ? cfg.AdApHudX : 16f;
            float hudY = cfg.AdApHudY >= 0f ? cfg.AdApHudY : Main.screenHeight - hudH - 16f;

            float bx = Math.Clamp(hudX, 0f, Math.Max(0f, Main.screenWidth - ButtonWidth));
            float by = hudY - 8f - ButtonHeight;
            if (by < 4f)
                by = hudY + hudH + 8f;
            by = Math.Clamp(by, 0f, Math.Max(0f, Main.screenHeight - ButtonHeight));

            Button.Left.Set(bx, 0f);
            Button.Top.Set(by, 0f);
            UpdateButtonText();

            float px = 0f, py = 0f;
            if (_open && Panel != null)
            {
                RefreshPanel(false);
                px = Math.Clamp(bx, 4f, Math.Max(4f, Main.screenWidth - PanelWidth - 4f));
                py = by - PanelHeight - 8f;
                if (py < 4f)
                    py = by + ButtonHeight + 8f;
                py = Math.Clamp(py, 4f, Math.Max(4f, Main.screenHeight - PanelHeight - 4f));
                Panel.Left.Set(px, 0f);
                Panel.Top.Set(py, 0f);
            }

            Button.Recalculate();
            if (_open && Panel?.Parent != null)
                Panel.Recalculate();

            // 悬停在控件 / 面板上时阻止误触武器
            if (Main.LocalPlayer != null)
            {
                Point mouse = Main.MouseScreen.ToPoint();
                bool hoverButton = new Rectangle((int)bx, (int)by, (int)ButtonWidth, (int)ButtonHeight).Contains(mouse);
                bool hoverPanel = _open && Panel?.Parent != null
                    && new Rectangle((int)px, (int)py, (int)PanelWidth, (int)PanelHeight).Contains(mouse);
                if (hoverButton || hoverPanel)
                    Main.LocalPlayer.mouseInterface = true;
            }
        }

        private void UpdateButtonText()
        {
            if (Button == null) return;
            var mp = Main.player[Main.myPlayer]?.GetModPlayer<MayhemPlayer>();
            int count = 0;
            if (mp != null)
            {
                if (!string.IsNullOrEmpty(mp.SilverAugment)) count++;
                if (!string.IsNullOrEmpty(mp.GoldAugment)) count++;
                if (!string.IsNullOrEmpty(mp.PrismaticAugment)) count++;
            }

            string text = Language.GetTextValue(
                "Mods.LeagueOfLegendThings.UI.SelectedAugments.Button", count);
            if (Button.Text != text)
            {
                Button.SetText(text);
                _lastButtonText = text;
            }
        }

        private void RefreshPanel(bool force)
        {
            if (Panel == null) return;
            if (Main.myPlayer < 0 || Main.myPlayer >= Main.maxPlayers) return;
            var mp = Main.player[Main.myPlayer]?.GetModPlayer<MayhemPlayer>();
            if (mp == null) return;

            string signature = $"{mp.SilverAugment}|{mp.GoldAugment}|{mp.PrismaticAugment}|{mp.HasShardholder}";
            if (!force && signature == _lastSignature) return;
            _lastSignature = signature;

            Panel.RemoveAllChildren();

            var title = new UIText(
                Language.GetTextValue("Mods.LeagueOfLegendThings.UI.SelectedAugments.Title"), 1.0f);
            title.Left.Set(16f, 0f);
            title.Top.Set(10f, 0f);
            title.TextColor = new Color(246, 232, 198);
            Panel.Append(title);

            var close = new UITextPanel<string>(
                Language.GetTextValue("Mods.LeagueOfLegendThings.UI.SelectedAugments.Close", "×"), 1.0f);
            close.Width.Set(28f, 0f);
            close.Height.Set(24f, 0f);
            close.Left.Set(PanelWidth - 42f, 0f);
            close.Top.Set(8f, 0f);
            close.SetPadding(0);
            close.BackgroundColor = new Color(50, 32, 32);
            close.BorderColor = new Color(130, 90, 80);
            close.TextColor = new Color(235, 220, 210);
            close.OnLeftClick += (_, _) => Close();
            Panel.Append(close);

            float entryStartY = 46f;
            if (mp.HasShardholder)
            {
                var note = new UIText(
                    Language.GetTextValue("Mods.LeagueOfLegendThings.UI.SelectedAugments.Shardholder"), 0.72f);
                note.Left.Set(16f, 0f);
                note.Top.Set(34f, 0f);
                note.Width.Set(PanelWidth - 32f, 0f);
                note.TextColor = new Color(240, 170, 110);
                note.TextOriginX = 0f;
                Panel.Append(note);
                entryStartY = 62f;
            }

            AppendEntry(0, "Silver", mp.SilverAugment, entryStartY);
            AppendEntry(1, "Gold", mp.GoldAugment, entryStartY);
            AppendEntry(2, "Prismatic", mp.PrismaticAugment, entryStartY);
        }

        private void AppendEntry(int index, string tier, string augment, float startY)
        {
            const float entryHeight = 126f;
            float y = startY + index * entryHeight;

            string tierKey = tier switch
            {
                "Silver" => "TierSilver",
                "Gold" => "TierGold",
                "Prismatic" => "TierPrismatic",
                _ => "TierSilver"
            };
            Color tierColor = tier switch
            {
                "Silver" => new Color(190, 190, 215),
                "Gold" => new Color(240, 200, 75),
                "Prismatic" => new Color(220, 105, 240),
                _ => Color.White
            };

            var tierLabel = new UIText(
                Language.GetTextValue($"Mods.LeagueOfLegendThings.UI.SelectedAugments.{tierKey}", tier), 0.68f);
            tierLabel.Left.Set(90f, 0f);
            tierLabel.Top.Set(y, 0f);
            tierLabel.TextColor = tierColor * 0.85f;
            Panel.Append(tierLabel);

            if (string.IsNullOrEmpty(augment))
            {
                var empty = new UIText(
                    Language.GetTextValue("Mods.LeagueOfLegendThings.UI.SelectedAugments.None"), 0.85f);
                empty.Left.Set(90f, 0f);
                empty.Top.Set(y + 24f, 0f);
                empty.TextColor = new Color(120, 123, 140);
                Panel.Append(empty);
                return;
            }

            var icon = MayhemAugmentUIState.LoadAugmentIcon(augment);
            if (icon != null)
            {
                var img = new NonPremultipliedUIImage(icon);
                img.Width.Set(64f, 0f);
                img.Height.Set(64f, 0f);
                img.Left.Set(16f, 0f);
                img.Top.Set(y + 10f, 0f);
                Panel.Append(img);
            }

            string displayName = Language.GetTextValue(
                $"Mods.LeagueOfLegendThings.MayhemAugments.{tier}.{augment}.DisplayName", augment);
            var name = new UIText(displayName, 0.95f);
            name.Left.Set(90f, 0f);
            name.Top.Set(y + 18f, 0f);
            name.Width.Set(PanelWidth - 104f, 0f);
            name.TextColor = tierColor;
            Panel.Append(name);

            string descKey = $"Mods.LeagueOfLegendThings.MayhemAugments.{tier}.{augment}.Description";
            string description = Language.GetTextValue(descKey);
            if (string.IsNullOrEmpty(description) || description == descKey)
                description = augment;
            var descText = new UIText(description, 0.76f);
            descText.Left.Set(90f, 0f);
            descText.Top.Set(y + 45f, 0f);
            descText.Width.Set(PanelWidth - 104f, 0f);
            descText.TextColor = new Color(184, 186, 202);
            descText.IsWrapped = true;
            descText.TextOriginX = 0f;
            Panel.Append(descText);
        }
    }

    public class SelectedAugmentsUISystem : ModSystem
    {
        private UserInterface _interface;
        internal SelectedAugmentsUIState State;

        public override void Load()
        {
            if (!Main.dedServ)
            {
                State = new SelectedAugmentsUIState();
                State.Activate();
                _interface = new UserInterface();
                _interface.SetState(State);
            }
        }

        public override void Unload()
        {
            _interface = null;
            State = null;
        }

        private static bool ShouldShow()
        {
            if (Main.dedServ || Main.gameMenu) return false;
            if (!ModContent.GetInstance<RuneConfig>().EnableAramMayhemRune) return false;

            int idx = Main.myPlayer;
            if (idx < 0 || idx >= Main.maxPlayers || Main.player[idx] == null || !Main.player[idx].active)
                return false;

            // 增幅器选择 / 开发者自选 / 锻体界面打开时隐藏，避免与模态面板重叠
            if (ModContent.GetInstance<MayhemUISystem>()?.MayhemUI?.IsOpen == true) return false;
            if (ModContent.GetInstance<StatAnvilUISystem>()?.StatAnvilUI?.IsVisible == true) return false;
            return true;
        }

        public override void UpdateUI(GameTime gameTime)
        {
            if (State == null) return;
            if (ShouldShow())
            {
                State.Show();
                State.UpdateLayout();
            }
            else
            {
                State.Hide();
            }
            _interface?.Update(gameTime);
        }

        public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
        {
            if (_interface == null) return;

            int idx = layers.FindIndex(l => l.Name.Equals("LeagueOfLegendThings: AD AP HUD"));
            if (idx != -1)
            {
                layers.Insert(idx + 1, BuildLayer());
                return;
            }

            idx = layers.FindIndex(l => l.Name.Equals("Vanilla: Mouse Text"));
            if (idx == -1) idx = layers.Count;
            layers.Insert(idx, BuildLayer());
        }

        private LegacyGameInterfaceLayer BuildLayer()
        {
            return new LegacyGameInterfaceLayer(
                "LeagueOfLegendThings: Selected Augments HUD",
                delegate
                {
                    if (State?.Button?.Parent != null && ShouldShow())
                        _interface.Draw(Main.spriteBatch, new GameTime());
                    return true;
                },
                InterfaceScaleType.UI);
        }
    }
}
