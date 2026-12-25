using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;
using LeagueOfLegendThings.Content.Systems.Equipment;

namespace LeagueOfLegendThings.Content.UI
{
    /// <summary>
    /// 装备主动 HUD（仅在装备了带主动效果的装备时显示）：
    /// 左下角显示主动装备图标、冷却倒计时与当前按键；就绪时金色描边。
    /// </summary>
    public class EquipmentActiveHudSystem : ModSystem
    {
        private const int IconSize = 36;
        private const int IconGap = 6;
        private const int Padding = 8;
        private const float RowHeight = 24f;

        private static readonly List<(EquipmentDef Def, EquipmentEffect Effect)> _buffer = new();

        private static bool ShouldShow()
        {
            if (Main.dedServ || Main.gameMenu) return false;
            int idx = Main.myPlayer;
            if (idx < 0 || idx >= Main.maxPlayers) return false;
            Player player = Main.player[idx];
            if (player == null || !player.active || player.dead) return false;
            var ep = player.GetModPlayer<EquipmentPlayer>();
            if (ep == null) return false;
            for (int i = 0; i < ep.ActiveEffectOrder.Count; i++)
                if (ep.ActiveEffectOrder[i].Effect.HasActive) return true;
            return false;
        }

        public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
        {
            int idx = layers.FindIndex(l => l.Name.Equals("Vanilla: Mouse Text"));
            if (idx == -1) idx = layers.Count;
            layers.Insert(idx, new LegacyGameInterfaceLayer(
                "LeagueOfLegendThings: Equipment Active HUD",
                delegate
                {
                    if (!ShouldShow()) return true;
                    Draw(Main.spriteBatch);
                    return true;
                },
                InterfaceScaleType.UI));
        }

        private static void Draw(SpriteBatch sb)
        {
            if (sb == null || Main.myPlayer < 0 || Main.myPlayer >= Main.maxPlayers) return;
            Player player = Main.player[Main.myPlayer];
            if (player == null) return;
            var ep = player.GetModPlayer<EquipmentPlayer>();
            if (ep == null) return;

            _buffer.Clear();
            for (int i = 0; i < ep.ActiveEffectOrder.Count; i++)
            {
                var pair = ep.ActiveEffectOrder[i];
                if (pair.Effect.HasActive) _buffer.Add(pair);
            }
            if (_buffer.Count == 0) return;

            int n = _buffer.Count;
            int width = Padding * 2 + n * IconSize + Math.Max(0, n - 1) * IconGap;
            int height = (int)RowHeight + IconSize + Padding * 2 + 2;
            int x = 16;
            int y = Main.screenHeight - height - 110; // 位于 AD/AP 面板上方
            if (y < 8) y = 8;
            if (x + width > Main.screenWidth - 8) x = Math.Max(8, Main.screenWidth - width - 8);

            Texture2D pixel = TextureAssets.MagicPixel.Value;
            // 背景与边框（与 AD/AP 面板同风格）
            sb.Draw(pixel, new Rectangle(x + 2, y + 2, width, height), Color.Black * 0.40f);
            sb.Draw(pixel, new Rectangle(x, y, width, height), new Color(8, 9, 14));
            sb.Draw(pixel, new Rectangle(x + 1, y + 1, width - 2, height - 2), new Color(96, 90, 64));
            sb.Draw(pixel, new Rectangle(x + 2, y + 2, width - 4, height - 4), new Color(16, 18, 28) * 0.94f);

            string title = Language.GetTextValue("Mods.LeagueOfLegendThings.UI.EquipmentHud.Title",
                EquipmentKeybinds.GetActiveKeyDisplay());
            Utils.DrawBorderString(sb, title, new Vector2(x + Padding, y + Padding - 1f), new Color(242, 196, 88), 0.78f);

            for (int i = 0; i < n; i++)
            {
                EquipmentDef def = _buffer[i].Def;
                EquipmentEffect effect = _buffer[i].Effect;
                int ix = x + Padding + i * (IconSize + IconGap);
                int iy = y + Padding + (int)RowHeight + 2;
                var rect = new Rectangle(ix, iy, IconSize, IconSize);

                int remaining = ep.GetActiveCooldownRemaining(effect.Id);
                int max = ep.GetActiveCooldownMax(def);
                bool ready = remaining <= 0;

                // 边框
                Color border = ready ? new Color(242, 196, 88) : new Color(88, 92, 108);
                sb.Draw(pixel, new Rectangle(ix - 2, iy - 2, IconSize + 4, IconSize + 4), border);
                sb.Draw(pixel, new Rectangle(ix - 1, iy - 1, IconSize + 2, IconSize + 2), new Color(14, 16, 24));

                if (def.ItemType > 0 && def.ItemType < TextureAssets.Item.Length)
                {
                    Texture2D tex = TextureAssets.Item[def.ItemType]?.Value;
                    if (tex != null)
                        sb.Draw(tex, rect, Color.White);
                }

                if (!ready)
                {
                    sb.Draw(pixel, rect, Color.Black * 0.62f);
                    float seconds = remaining / 60f;
                    string text = seconds >= 10f ? ((int)Math.Ceiling(seconds)).ToString() : seconds.ToString("0.0");
                    Vector2 size = FontAssets.MouseText.Value.MeasureString(text) * 0.85f;
                    Utils.DrawBorderString(sb, text,
                        new Vector2(ix + (IconSize - size.X) * 0.5f, iy + (IconSize - size.Y) * 0.5f),
                        new Color(246, 242, 232), 0.85f);
                }
                else
                {
                    // 就绪提示：底部小绿点
                    sb.Draw(pixel, new Rectangle(ix + IconSize - 8, iy + IconSize - 8, 5, 5), new Color(120, 235, 140));
                }

                // 悬停：显示名称与冷却
                var hoverRect = new Rectangle(ix, iy, IconSize, IconSize);
                if (hoverRect.Contains(Main.MouseScreen.ToPoint()))
                {
                    string name = Lang.GetItemNameValue(def.ItemType);
                    string cdText = ready
                        ? Language.GetTextValue("Mods.LeagueOfLegendThings.UI.EquipmentHud.Ready")
                        : $"{remaining / 60f:0.0}s / {max / 60f:0}s";
                    DrawHoverTip(sb, ix, iy, name, cdText);
                }
            }
        }

        private static void DrawHoverTip(SpriteBatch sb, int ix, int iy, string name, string cdText)
        {
            var font = FontAssets.MouseText.Value;
            string text = name + "  [" + cdText + "]";
            const float scale = 0.82f;
            Vector2 size = font.MeasureString(text) * scale;
            int w = (int)size.X + 20;
            int h = (int)size.Y + 12;
            int tx = ix + IconSize + 10;
            int ty = iy - 4;
            if (tx + w > Main.screenWidth - 4) tx = ix - w - 6;
            if (ty + h > Main.screenHeight - 4) ty = Main.screenHeight - h - 4;
            if (ty < 4) ty = 4;
            if (tx < 4) tx = 4;
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            sb.Draw(pixel, new Rectangle(tx, ty, w, h), new Color(8, 9, 14) * 0.95f);
            sb.Draw(pixel, new Rectangle(tx, ty, w, 1), new Color(96, 90, 64));
            sb.Draw(pixel, new Rectangle(tx, ty + h - 1, w, 1), new Color(96, 90, 64));
            Utils.DrawBorderString(sb, text, new Vector2(tx + 10, ty + 6), new Color(240, 232, 210), scale);
        }
    }
}
