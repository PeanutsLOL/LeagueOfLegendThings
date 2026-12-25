using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;
using LeagueOfLegendThings.Content.Config;
using LeagueOfLegendThings.Content.Systems;
using LeagueOfLegendThings.Content.Systems.Equipment;

namespace LeagueOfLegendThings.Content.UI
{
    /// <summary>
    /// 左下角 AD / AP 面板：显示最终 AD/AP（0.4×手持武器原始面板 + 0.6×装备直接 AD/AP）与武器面板封顶（W→min(W,y(x))）。
    /// </summary>
    public class AdApHudUIState : UIState
    {
        public AdApHudPanel Panel;

        public override void OnInitialize()
        {
            Panel = new AdApHudPanel();
            Append(Panel);
        }
    }

    public class AdApHudPanel : UIElement
    {
        private const float BaseWidth = 132f;
        private const float RowHeight = 28f;
        private const float PaddingX = 12f;
        private const float PaddingY = 7f;
        private const float DefaultMargin = 16f;

        private bool _dragging;
        private Vector2 _dragOffset;

        public AdApHudPanel()
        {
            IgnoresMouseInteraction = true; // 拖拽由 Update 手动处理
        }

        private static float GetScale()
        {
            var cfg = ModContent.GetInstance<RuneConfig>();
            return Math.Clamp(cfg.AdApHudScale, RuneConfig.AdApHudScaleMin, RuneConfig.AdApHudScaleMax) / 100f;
        }

        public void CancelDrag() => _dragging = false;

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);

            var cfg = ModContent.GetInstance<RuneConfig>();
            float s = GetScale();
            float w = BaseWidth * s;
            float h = (RowHeight * 2f + PaddingY * 2f) * s;
            Width.Set(w, 0f);
            Height.Set(h, 0f);

            float sw = Main.screenWidth;
            float sh = Main.screenHeight;
            float x, y;
            bool wasDragging = _dragging;

            // 打开背包/设置/聊天/属性铁砧等界面或失去焦点时，不响应面板拖拽
            bool modalOpen = Main.playerInventory || Main.ingameOptionsWindow || Main.editSign
                || Main.editChest || Main.drawingPlayerChat
                || ModContent.GetInstance<StatAnvilUISystem>()?.StatAnvilUI?.IsVisible == true;
            if (_dragging && (cfg.AdApHudLocked || modalOpen || !Main.hasFocus))
                _dragging = false;

            if (_dragging)
            {
                if (!Main.mouseLeft)
                {
                    _dragging = false;
                    x = Left.Pixels;
                    y = Top.Pixels;
                }
                else
                {
                    Vector2 mouse = Main.MouseScreen;
                    x = mouse.X - _dragOffset.X;
                    y = mouse.Y - _dragOffset.Y;
                }
            }
            else
            {
                // -1 表示未保存过位置：默认固定在左下角
                x = cfg.AdApHudX >= 0f ? cfg.AdApHudX : DefaultMargin;
                y = cfg.AdApHudY >= 0f ? cfg.AdApHudY : sh - h - DefaultMargin;
            }

            x = Math.Clamp(x, 0f, Math.Max(0f, sw - w));
            y = Math.Clamp(y, 0f, Math.Max(0f, sh - h));

            Left.Set(x, 0f);
            Top.Set(y, 0f);
            Recalculate();

            if (_dragging)
            {
                cfg.AdApHudX = x;
                cfg.AdApHudY = y;
            }
            else if (wasDragging)
            {
                // 拖拽结束时落盘保存位置（否则只改内存，重启后可能丢失）
                cfg.AdApHudX = x;
                cfg.AdApHudY = y;
                cfg.SaveChanges();
            }

            if (Main.LocalPlayer != null && !modalOpen)
            {
                var rect = new Rectangle((int)x, (int)y, (int)Math.Ceiling(w), (int)Math.Ceiling(h));
                bool hovering = rect.Contains(Main.MouseScreen.ToPoint());

                // 悬停在面板上时阻止误触攻击；按住左键可拖动（未锁定时）
                if (hovering)
                    Main.LocalPlayer.mouseInterface = true;

                if (hovering && Main.mouseLeft && Main.hasFocus && !cfg.AdApHudLocked && !_dragging)
                {
                    _dragging = true;
                    _dragOffset = Main.MouseScreen - new Vector2(x, y);
                }
            }
        }

        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            float s = GetScale();
            var dim = GetDimensions();
            int x = (int)dim.X;
            int y = (int)dim.Y;
            int w = (int)Math.Ceiling(dim.Width);
            int h = (int)Math.Ceiling(dim.Height);

            var pixel = TextureAssets.MagicPixel.Value;

            // 背景与边框（无 9-slice，避免不同分辨率下的边框渲染差异）
            spriteBatch.Draw(pixel, new Rectangle(x + 2, y + 2, w, h), Color.Black * 0.45f);
            spriteBatch.Draw(pixel, new Rectangle(x, y, w, h), new Color(8, 9, 14));
            spriteBatch.Draw(pixel, new Rectangle(x + 1, y + 1, w - 2, h - 2), new Color(96, 90, 64));
            spriteBatch.Draw(pixel, new Rectangle(x + 2, y + 2, w - 4, h - 4), new Color(16, 18, 28) * 0.94f);
            // 左侧装饰条
            spriteBatch.Draw(pixel, new Rectangle(x + 2, y + 2, 2, h - 4), new Color(180, 160, 80) * 0.8f);

            AdApHelper.GetCurrentAdAp(Main.LocalPlayer, out int ad, out int ap);
            var font = FontAssets.MouseText.Value;
            float textScale = s;
            float rowH = RowHeight * s;
            float padX = PaddingX * s;
            float padY = PaddingY * s;
            string adText = ad.ToString();
            string apText = ap.ToString();

            float glyphH = font.MeasureString("AD").Y * textScale;
            float adValueW = font.MeasureString(adText).X * textScale;
            float apValueW = font.MeasureString(apText).X * textScale;
            float valueRight = x + w - padX - 2f;

            Color adLabel = new Color(242, 196, 88);
            Color apLabel = new Color(138, 166, 255);
            Color activeValue = new Color(246, 242, 232);
            Color inactiveValue = new Color(122, 126, 142);

            float row1Top = y + padY + Math.Max(0f, (rowH - glyphH) * 0.5f);
            float row2Top = row1Top + rowH;

            Utils.DrawBorderString(spriteBatch, "AD", new Vector2(x + padX + 2f, row1Top), adLabel, textScale);
            Utils.DrawBorderString(spriteBatch, adText, new Vector2(valueRight - adValueW, row1Top),
                ad > 0 ? activeValue : inactiveValue, textScale);

            // 两行之间的分隔线
            int sepY = (int)(y + padY + rowH);
            spriteBatch.Draw(pixel, new Rectangle(x + 3 + (int)padX, sepY, w - 6 - (int)(padX * 2f), 1),
                new Color(78, 82, 104) * 0.75f);

            Utils.DrawBorderString(spriteBatch, "AP", new Vector2(x + padX + 2f, row2Top), apLabel, textScale);
            Utils.DrawBorderString(spriteBatch, apText, new Vector2(valueRight - apValueW, row2Top),
                ap > 0 ? activeValue : inactiveValue, textScale);

            // 悬停说明
            var rect = new Rectangle(x, y, w, h);
            if (rect.Contains(Main.MouseScreen.ToPoint()))
                DrawTooltip(spriteBatch);
        }

        private static void DrawTooltip(SpriteBatch sb)
        {
            string line1 = Language.GetTextValue("Mods.LeagueOfLegendThings.UI.AdApHud.TooltipAd");
            string line2 = Language.GetTextValue("Mods.LeagueOfLegendThings.UI.AdApHud.TooltipAp");
            string line3 = Language.GetTextValue("Mods.LeagueOfLegendThings.UI.AdApHud.TooltipDrag");
            const float scale = 0.82f;
            const int lineH = 23;

            var font = FontAssets.MouseText.Value;
            var lines = new List<(string Text, Color Color, float Scale)>
            {
                (line1, new Color(242, 196, 88), scale),
                (line2, new Color(150, 176, 255), scale),
            };

            // 装备直接 AD/AP 贡献（40/60 模型）与武器面板封顶情况
            EquipmentPlayer ep = Main.LocalPlayer.GetModPlayer<EquipmentPlayer>();
            if (ep != null)
            {
                float gearAd = ep.GearAd;
                float gearAp = ep.GearAp;
                if (gearAd > 0.0001f || gearAp > 0.0001f)
                {
                    bool calamity = EquipmentProfileSystem.IsCalamityActive;
                    string key = calamity
                        ? "Mods.LeagueOfLegendThings.UI.AdApHud.TooltipEquipCalamity"
                        : "Mods.LeagueOfLegendThings.UI.AdApHud.TooltipEquip";
                    string equipLine = Language.GetTextValue(key, gearAd, gearAp);
                    lines.Add((equipLine, new Color(168, 214, 178), scale));
                }
                string panelLine = Language.GetTextValue(
                    "Mods.LeagueOfLegendThings.UI.AdApHud.TooltipPanel",
                    ep.BaseWeaponPanel, ep.FinalWeaponPanel,
                    Math.Clamp(ep.ActiveEquipmentCount, 0, EquipmentStatSystem.PanelCurveMaxPieces),
                    EquipmentStatSystem.PanelCurveMaxPieces,
                    ep.EffectiveWeaponPanel);
                lines.Add((panelLine, new Color(196, 176, 126), scale));
                string bonusLine = Language.GetTextValue(
                    "Mods.LeagueOfLegendThings.UI.AdApHud.TooltipDamage",
                    ep.PhysicalDamageBonus * 100f,
                    ep.MagicalDamageBonus * 100f);
                lines.Add((bonusLine, new Color(214, 168, 150), scale));
                if (ep.HexAd > 0.0001f || ep.HexAp > 0.0001f)
                {
                    string hexLine = Language.GetTextValue(
                        "Mods.LeagueOfLegendThings.UI.AdApHud.TooltipHex",
                        ep.HexAd, ep.HexAp);
                    lines.Add((hexLine, new Color(206, 178, 232), scale));
                }
            }
            lines.Add((line3, new Color(155, 158, 170), scale * 0.9f));

            float maxWidth = 0f;
            foreach (var l in lines)
                maxWidth = Math.Max(maxWidth, font.MeasureString(l.Text).X * l.Scale);
            int tipW = (int)maxWidth + 24;
            int tipH = lineH * lines.Count + 16;

            int tipX = (int)Main.MouseScreen.X + 18;
            int tipY = (int)Main.MouseScreen.Y - tipH - 10;
            if (tipX + tipW > Main.screenWidth) tipX = Main.screenWidth - tipW - 4;
            if (tipY < 4) tipY = (int)Main.MouseScreen.Y + 22;
            if (tipY + tipH > Main.screenHeight) tipY = Main.screenHeight - tipH - 4;
            if (tipX < 4) tipX = 4;

            sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(tipX, tipY, tipW, tipH), Color.Black);
            sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(tipX + 1, tipY + 1, tipW - 2, tipH - 2),
                new Color(96, 90, 64));
            sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(tipX + 2, tipY + 2, tipW - 4, tipH - 4),
                new Color(21, 22, 34));

            for (int i = 0; i < lines.Count; i++)
            {
                Utils.DrawBorderString(sb, lines[i].Text, new Vector2(tipX + 12, tipY + 8 + lineH * i),
                    lines[i].Color, lines[i].Scale);
            }
        }
    }

    public class AdApHudUISystem : ModSystem
    {
        private UserInterface _interface;
        internal AdApHudUIState State;

        public override void Load()
        {
            if (!Main.dedServ)
            {
                State = new AdApHudUIState();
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
            if (!ModContent.GetInstance<RuneConfig>().ShowAdApHud) return false;
            int idx = Main.myPlayer;
            return idx >= 0 && idx < Main.maxPlayers && Main.player[idx] != null && Main.player[idx].active;
        }

        public override void UpdateUI(GameTime gameTime)
        {
            if (State == null) return;

            if (ShouldShow())
            {
                if (State.Panel?.Parent == null)
                    State.Append(State.Panel);
            }
            else
            {
                if (State.Panel?.Parent != null)
                    State.Panel.Remove();
                State.Panel?.CancelDrag();
            }

            _interface?.Update(gameTime);
        }

        public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
        {
            if (_interface == null) return;
            int idx = layers.FindIndex(l => l.Name.Equals("Vanilla: Mouse Text"));
            if (idx == -1) idx = layers.Count;
            layers.Insert(idx, new LegacyGameInterfaceLayer(
                "LeagueOfLegendThings: AD AP HUD",
                delegate
                {
                    if (State?.Panel?.Parent != null && ShouldShow())
                        _interface.Draw(Main.spriteBatch, new GameTime());
                    return true;
                },
                InterfaceScaleType.UI));
        }
    }
}
