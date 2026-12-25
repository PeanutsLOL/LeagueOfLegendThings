using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent.UI.Elements;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;
using LeagueOfLegendThings.Content.Buffs.Mayhem;
using LeagueOfLegendThings.Content.Config;

namespace LeagueOfLegendThings.Content.UI
{
    public class StatAnvilUIState : UIState
    {
        private UIPanel _backdrop;        // 全屏半透明遮罩，防止点击穿透
        private UIPanel _header;          // 仅覆盖标题的窄面板
        private UIText _title;
        private ShardCard[] _cards = new ShardCard[3];
        private List<StatShardSystem.Shard> _options;
        private StatShardSystem.ShardTier _tier;
        private bool _shardholderWarning;
        private int _warningCard = -1;
        private int _openCooldown; // 打开后短暂禁用点击，防止误触
        private float _uiScale = 1f;
        private int _appliedScalePercent = -1;
        private int _appliedScreenWidth = -1;
        private int _appliedScreenHeight = -1;

        public bool IsVisible { get; private set; }
        public bool SelectionMade { get; set; }
        public StatShardSystem.Shard ChosenShard { get; private set; }

        // ============ 打开 / 关闭 ============

        private const float CARD_RATIO = 0.66f;

        public void Open(List<StatShardSystem.Shard> options, StatShardSystem.ShardTier tier)
        {
            _options = options;
            _tier = tier;
            SelectionMade = false;
            ChosenShard = null;
            _shardholderWarning = false;
            _warningCard = -1;
            _openCooldown = 20; // ~0.33 秒内忽略点击

            for (int i = 0; i < options.Count; i++)
                if (options[i].Id == StatShardSystem.SHARDHOLDER_ID)
                    _warningCard = i;

            // 全屏半透明遮罩（最先添加，最底层，拦截点击穿透）
            if (_backdrop == null)
            {
                _backdrop = new UIPanel();
                _backdrop.SetPadding(0);
                _backdrop.BackgroundColor = new Color(18, 18, 24) * 0.7f;
                _backdrop.BorderColor = Color.Transparent;
            }
            _backdrop.Width.Set(Main.screenWidth, 0f);
            _backdrop.Height.Set(Main.screenHeight, 0f);
            _backdrop.Left.Set(0, 0f);
            _backdrop.Top.Set(0, 0f);
            if (_backdrop.Parent == null) Append(_backdrop);

            // 每次打开重新布局，适配当前窗口分辨率
            LayoutAll();

            if (_header.Parent == null) Append(_header);
            for (int i = 0; i < 3; i++)
                if (_cards[i]?.Parent == null) Append(_cards[i]);

            IsVisible = true;
            SoundEngine.PlaySound(SoundID.MenuOpen);
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);
            if (_openCooldown > 0) _openCooldown--;

            if (!IsVisible) return;
            // 配置或屏幕尺寸变化时实时重排，使缩放设置即时生效
            if (GetConfiguredScalePercent() != _appliedScalePercent
                || Main.screenWidth != _appliedScreenWidth
                || Main.screenHeight != _appliedScreenHeight)
            {
                LayoutAll();
            }
        }

        public void Close()
        {
            IsVisible = false;
            SoundEngine.PlaySound(SoundID.MenuClose);
            _backdrop?.Remove();
            _header?.Remove();
            foreach (var c in _cards) c?.Remove();
        }

        // ============ 布局（打开时及配置/分辨率变化时执行）============

        private static int GetConfiguredScalePercent()
        {
            var config = ModContent.GetInstance<RuneConfig>();
            return Math.Clamp(config.StatAnvilUIScale, RuneConfig.StatAnvilUIScaleMin, RuneConfig.StatAnvilUIScaleMax);
        }

        private void LayoutAll()
        {
            float sw = Main.screenWidth;
            float sh = Main.screenHeight;
            int scalePercent = GetConfiguredScalePercent();
            float s = scalePercent / 100f;
            _uiScale = s;
            _appliedScalePercent = scalePercent;
            _appliedScreenWidth = Main.screenWidth;
            _appliedScreenHeight = Main.screenHeight;

            if (_backdrop != null)
            {
                _backdrop.Width.Set(sw, 0f);
                _backdrop.Height.Set(sh, 0f);
            }

            // --- 标题栏 ---
            if (_header == null)
            {
                _header = new UIPanel();
                _header.BackgroundColor = new Color(18, 18, 32) * 0.93f;
                _header.BorderColor = new Color(180, 160, 80);
            }
            _header.RemoveAllChildren();
            _header.SetPadding(Math.Max(2, (int)Math.Round(10f * s)));

            _title = new UIText(Language.GetTextValue("Mods.LeagueOfLegendThings.UI.StatAnvil.Title", "Stat Bonus - Choose a Shard"), 1.15f * s);
            _title.HAlign = 0.5f; _title.VAlign = 0.3f;
            _header.Append(_title);

            var tierLabel = new UIText(TierLabel(_tier), 0.8f * s);
            tierLabel.HAlign = 0.5f; tierLabel.VAlign = 0.85f;
            tierLabel.TextColor = TierColor(_tier);
            _header.Append(tierLabel);

            // --- 整体几何（以 100% 时的布局为基准按 s 缩放）---
            float headerW = Math.Min(480f * s, Math.Max(1f, sw - 16f));
            float headerH = 56f * s;
            float baseGap = Math.Max(0f, sh * 0.14f - (18f + 56f));
            float gap = baseGap * s;
            float cardW = sw / 3f * CARD_RATIO * s;   // 列宽的 66% × 缩放
            float cardH = sh * CARD_RATIO * s;        // 高度也按比例 × 缩放

            // 围绕 100% 时整组 UI 的垂直中心缩放；放大时若超出屏幕，先压缩标题与卡片间距，再压缩卡片高度
            float baseGroupCenterY = (18f + sh * (0.14f + CARD_RATIO)) / 2f;
            float groupH = headerH + gap + cardH;
            float headerTop = baseGroupCenterY - groupH * 0.5f;
            const float minMargin = 8f;
            if (headerTop < minMargin) headerTop = minMargin;

            float overflow = headerTop + groupH - (sh - minMargin);
            if (overflow > 0f)
            {
                float trimmedGap = Math.Min(gap, overflow);
                gap -= trimmedGap;
                overflow -= trimmedGap;
            }
            if (overflow > 0f)
                cardH = Math.Max(1f, cardH - overflow);

            _header.Width.Set(headerW, 0f);
            _header.Height.Set(headerH, 0f);
            _header.Left.Set((sw - headerW) / 2f, 0f);
            _header.Top.Set(headerTop, 0f);

            // --- 三张卡片 ---
            // 缩小时整排向屏幕中心收拢；放大时列中心保持三等分，避免卡片移出屏幕
            float centerX = sw / 2f;
            float offset = sw / 3f * Math.Min(s, 1f);
            float[] cx = { centerX - offset, centerX, centerX + offset };
            float cardTop = headerTop + headerH + gap;

            for (int i = 0; i < 3; i++)
            {
                if (_cards[i] == null)
                {
                    bool isSH = i < _options.Count && _options[i].Id == StatShardSystem.SHARDHOLDER_ID;
                    _cards[i] = new ShardCard(i, OnCardClick, isSH);
                }

                _cards[i].Width.Set(cardW, 0f);
                _cards[i].Height.Set(cardH, 0f);
                _cards[i].Left.Set(cx[i] - cardW / 2f, 0f);
                _cards[i].Top.Set(cardTop, 0f);
            }

            RefreshCards();
            Recalculate();
        }

        private void RefreshCards()
        {
            for (int i = 0; i < 3 && i < _options.Count; i++)
            {
                var shard = _options[i];
                bool isSH = shard.Id == StatShardSystem.SHARDHOLDER_ID;
                bool warned = isSH && _shardholderWarning;
                _cards[i]?.SetShard(shard, _tier, isSH, warned, _uiScale);
            }
        }

        // ============ 回调 ============

        private void OnCardClick(int cardIndex)
        {
            if (SelectionMade || cardIndex >= _options.Count) return;
            if (_openCooldown > 0) return; // 防误触冷却中

            var shard = _options[cardIndex];
            bool isSH = shard.Id == StatShardSystem.SHARDHOLDER_ID;

            if (isSH && !_shardholderWarning)
            {
                // 第一次点击 Shardholder → 弹出确认
                _shardholderWarning = true;
                float pct = shard.StatValue * 100f;
                Main.NewText(
                    Language.GetTextValue("Mods.LeagueOfLegendThings.UI.StatAnvil.ShardholderWarning", pct),
                    255, 80, 80);
                RefreshCards();
                return;
            }

            // 确认选择
            SelectionMade = true;
            ChosenShard = shard;
            Close();
        }

        // ============ 配色 ============

        private static string TierLabel(StatShardSystem.ShardTier t) => t switch
        {
            StatShardSystem.ShardTier.Silver    => Language.GetTextValue("Mods.LeagueOfLegendThings.UI.StatAnvil.SilverLabel", "Silver Shard (random value)"),
            StatShardSystem.ShardTier.Gold      => Language.GetTextValue("Mods.LeagueOfLegendThings.UI.StatAnvil.GoldLabel", "Gold Shard (fixed value)"),
            StatShardSystem.ShardTier.Prismatic => Language.GetTextValue("Mods.LeagueOfLegendThings.UI.StatAnvil.PrismaticLabel", "Prismatic Shard (powerful!)"),
            _ => ""
        };

        private static Color TierColor(StatShardSystem.ShardTier t) => t switch
        {
            StatShardSystem.ShardTier.Silver    => new Color(180, 180, 200),
            StatShardSystem.ShardTier.Gold      => new Color(230, 190, 60),
            StatShardSystem.ShardTier.Prismatic => new Color(210, 80, 230),
            _ => Color.White
        };

        private static Color TierBorder(StatShardSystem.ShardTier t) => t switch
        {
            StatShardSystem.ShardTier.Silver    => new Color(140, 140, 175),
            StatShardSystem.ShardTier.Gold      => new Color(210, 170, 45),
            StatShardSystem.ShardTier.Prismatic => new Color(185, 65, 210),
            _ => new Color(100, 100, 100)
        };

        // ============ 图标映射 ============

        /// <summary>根据碎片 ID 后缀返回对应的图标资源路径</summary>
        private static string GetIconPath(string shardId)
        {
            if (string.IsNullOrEmpty(shardId)) return null;
            string suffix = shardId.Contains('_') ? shardId.Substring(shardId.IndexOf('_') + 1) : shardId;

            return suffix switch
            {
                "AD"          => "LeagueOfLegendThings/Content/Icon/Shard_AD",
                "AP"          => "LeagueOfLegendThings/Content/Icon/Shard_AP",
                "Melee"       => "LeagueOfLegendThings/Content/Icon/Shard_AD",
                "Ranged"      => "LeagueOfLegendThings/Content/Icon/Shard_AD",
                "Might"       => "LeagueOfLegendThings/Content/Icon/Shard_AD",
                "Magic"       => "LeagueOfLegendThings/Content/Icon/Shard_AP",
                "Summon"      => "LeagueOfLegendThings/Content/Icon/Shard_AP",
                "Def"         => "LeagueOfLegendThings/Content/Icon/Shard_Armor",
                "Unbreak"     => "LeagueOfLegendThings/Content/Icon/Shard_Armor",
                "ArmPen"      => "LeagueOfLegendThings/Content/Icon/Shard_ArmorPen",
                "Mana"        => "LeagueOfLegendThings/Content/Icon/Shard_AP",
                "Life"        => "LeagueOfLegendThings/Content/Icon/Shard_Health",
                "LS"          => "LeagueOfLegendThings/Content/Icon/Shard_Omnivamp",
                "Heal"        => "LeagueOfLegendThings/Content/Icon/Shard_Heal",
                "AllDmg"      => "LeagueOfLegendThings/Content/Icon/Shard_AD",
                "AS"          => "LeagueOfLegendThings/Content/Icon/Shard_AS",
                "Crit"        => "LeagueOfLegendThings/Content/Icon/Shard_Crit",
                "Faith"       => "LeagueOfLegendThings/Content/Icon/Shard_CDR",
                "CritDmg"     => "LeagueOfLegendThings/Content/Icon/Shard_CritDmg",
                "Move"        => "LeagueOfLegendThings/Content/Icon/Shard_Move",
                "Precision"  => "LeagueOfLegendThings/Content/Icon/Shard_Crit",
                "Vitality"   => "LeagueOfLegendThings/Content/Icon/Shard_Health",
                "Shardholder" => "LeagueOfLegendThings/Content/Icon/Shard_CritDmg",
                _ => null
            };
        }

        private static string FormatShardValue(StatShardSystem.Shard shard)
        {
            if (shard == null) return "";
            float v = shard.StatValue;
            string suffix = shard.Id.Contains('_') ? shard.Id.Substring(shard.Id.IndexOf('_') + 1) : "";
            // Faith 显示为百分比（如 235%）
            if (suffix == "Faith")
                return $"{v * 100f:F0}%";
            // 百分比类
            if (suffix is "AS" or "Crit" or "Move" or "LS" or "Heal" or "CritDmg")
                return $"{v:P0}";
            // 百分比棱彩
            if (shard.Id.StartsWith("Pris_") && suffix is "Life")
                return $"{v:P0}";
            // 绝对值类
            if (suffix is "AD" or "AP" or "AllDmg")
                return $"{(int)Math.Round(v)}";
            return $"{(int)v}";
        }

        private static Asset<Texture2D> LoadShardIcon(string shardId)
        {
            string path = GetIconPath(shardId);
            if (path == null) return null;
            try { return ModContent.Request<Texture2D>(path, AssetRequestMode.ImmediateLoad); }
            catch { return null; }
        }

        // ============ 卡片元素 ============

        private class ShardCard : UIElement
        {
            private readonly int _index;
            private readonly System.Action<int> _onClick;
            private bool _isShardholder;

            private StatShardSystem.Shard _shard;
            private StatShardSystem.ShardTier _tier;
            private bool _warned;
            private float _hoverScale;
            private float _uiScale = 1f;

            public ShardCard(int index, System.Action<int> onClick, bool isShardholder)
            {
                _index = index; _onClick = onClick; _isShardholder = isShardholder;
            }

            public void SetShard(StatShardSystem.Shard shard, StatShardSystem.ShardTier tier,
                bool isSH, bool warned, float uiScale)
            {
                _shard = shard; _tier = tier; _isShardholder = isSH; _warned = warned;
                _uiScale = uiScale;
                Build();
            }

            private void Build()
            {
                RemoveAllChildren();

                float w = Width.Pixels > 0 ? Width.Pixels : 400;
                float h = Height.Pixels > 0 ? Height.Pixels : 300;
                float s = _uiScale;

                // 卡片背景
                var bg = new UIPanel();
                bg.Width.Set(w, 0f); bg.Height.Set(h, 0f); bg.SetPadding(0);
                bg.BackgroundColor = new Color(28, 28, 42) * 0.96f;
                bg.BorderColor = _warned ? new Color(255, 60, 60) : TierBorder(_tier);
                Append(bg);

                // 层级色条 — 足够高度让 UIPanel 9-slice 边框稳定渲染
                int stripH = Math.Max(6, (int)(Main.screenHeight * 0.01f * s)); // ~14px @1440p, 100%
                var strip = new UIPanel();
                strip.Width.Set(w, 0f); strip.Height.Set(stripH, 0f);
                strip.Left.Set(0, 0f); strip.Top.Set(0, 0f); strip.SetPadding(0);
                strip.BackgroundColor = TierColor(_tier);
                strip.BorderColor = TierBorder(_tier);
                Append(strip);

                // Shardholder 提示横幅
                if (_isShardholder && _warned)
                {
                    var warnBar = new UIPanel();
                    warnBar.Width.Set(w - 12f * s, 0f); warnBar.Height.Set(28f * s, 0f);
                    warnBar.Left.Set(6f * s, 0f); warnBar.Top.Set(10f * s, 0f);
                    warnBar.SetPadding(Math.Max(1, (int)Math.Round(4f * s)));
                    warnBar.BackgroundColor = new Color(120, 25, 25) * 0.85f;
                    warnBar.BorderColor = new Color(255, 80, 80);
                    var wt = new UIText(Language.GetTextValue("Mods.LeagueOfLegendThings.UI.StatAnvil.ClickAgain"), 0.75f * s);
                    wt.HAlign = 0.5f; wt.VAlign = 0.5f; wt.TextColor = new Color(255, 180, 180);
                    warnBar.Append(wt);
                    bg.Append(warnBar);
                }

                // 图标区
                float iconTop = (_isShardholder && _warned) ? 48f * s : 20f * s;
                float iconSize = w * 0.55f;
                var iconFrame = new UIPanel();
                iconFrame.Width.Set(iconSize, 0f); iconFrame.Height.Set(iconSize, 0f);
                iconFrame.Left.Set((w - iconSize) / 2f, 0f); iconFrame.Top.Set(iconTop, 0f);
                iconFrame.SetPadding(0);
                iconFrame.BackgroundColor = TierColor(_tier) * 0.15f;
                iconFrame.BorderColor = TierBorder(_tier) * 0.5f;
                bg.Append(iconFrame);

                // 图标 — 使用 NonPremultiplied 修复透明边缘溢色
                Asset<Texture2D> iconTex = LoadShardIcon(_shard?.Id);
                if (iconTex != null)
                {
                    var img = new NonPremultipliedUIImage(iconTex);
                    float imgSize = iconSize * 0.82f;
                    img.Width.Set(imgSize, 0f); img.Height.Set(imgSize, 0f);
                    img.Left.Set((iconSize - imgSize) / 2f, 0f);
                    img.Top.Set((iconSize - imgSize) / 2f, 0f);
                    iconFrame.Append(img);
                }
                else
                {
                    var iconLabel = new UIText(_shard?.GetDisplayName() ?? Language.GetTextValue("Mods.LeagueOfLegendThings.StatShards.Unknown"), 0.9f * s);
                    iconLabel.HAlign = 0.5f; iconLabel.VAlign = 0.5f;
                    iconLabel.TextColor = _isShardholder ? Color.Gold : Color.White;
                    iconFrame.Append(iconLabel);
                }

                // 描述 — HJSON 未加引号时 \n 是字面量，先转为真实换行再拆分
                float descTop = iconTop + iconSize + 12f * s;
                string desc;
                if (_isShardholder)
                    desc = Language.GetTextValue("Mods.LeagueOfLegendThings.UI.StatAnvil.ShardholderDesc", _shard?.StatValue ?? 0f);
                else if (_shard?.StatKey == "Faith")
                    desc = Language.GetTextValue("Mods.LeagueOfLegendThings.UI.StatAnvil.FaithCardDesc",
                        _shard.GetDisplayName(), _shard.StatValue);
                else if (_shard?.IsDualStat == true)
                    desc = FormatDualStatDesc(_shard);
                else
                    desc = $"{_shard?.GetDisplayName() ?? Language.GetTextValue("Mods.LeagueOfLegendThings.StatShards.Unknown")}\n+{FormatShardValue(_shard)}";

                desc = desc.Replace("\\n", "\n");
                string[] descLines = desc.Split('\n');
                float lineHeight = 22f * s;
                Color descColor = _isShardholder ? Color.Gold : new Color(220, 220, 235);
                for (int li = 0; li < descLines.Length; li++)
                {
                    var descLine = new UIText(descLines[li], 0.9f * s);
                    descLine.HAlign = 0.5f;
                    descLine.Top.Set(descTop + li * lineHeight, 0f);
                    descLine.Left.Set(8f * s, 0f);
                    descLine.Width.Set(Math.Max(1f, w - 16f * s), 0f);
                    descLine.TextColor = descColor;
                    bg.Append(descLine);
                }

                // 层标签（使用本地化）
                var tierBadge = new UIText(TierLabel(_tier), 0.72f * s);
                tierBadge.HAlign = 0.5f;
                tierBadge.Top.Set(h - 22f * s, 0f);
                tierBadge.Left.Set(10f * s, 0f);
                tierBadge.Width.Set(Math.Max(1f, w - 20f * s), 0f);
                tierBadge.TextColor = TierColor(_tier);
                bg.Append(tierBadge);

                // Shardholder Confirm 按钮
                if (_isShardholder && _warned)
                {
                    float btnW = w * 0.6f, btnH = 30f * s;
                    string confirmText = Language.GetTextValue("Mods.LeagueOfLegendThings.UI.StatAnvil.Confirm", "Confirm");
                    var btn = new UITextPanel<string>(confirmText, 0.85f * s);
                    btn.Width.Set(btnW, 0f); btn.Height.Set(btnH, 0f);
                    btn.Left.Set((w - btnW) / 2f, 0f); btn.Top.Set(h - btnH - 36f * s, 0f);
                    btn.SetPadding(Math.Max(1, (int)Math.Round(4f * s)));
                    btn.BackgroundColor = new Color(180, 40, 30);
                    btn.BorderColor = new Color(255, 60, 60);
                    btn.TextColor = Color.White;
                    btn.OnLeftClick += (_, _) => _onClick(_index);
                    bg.Append(btn);
                }
            }

            // 点击 — 全部委托给 OnCardClick，由其处理 Shardholder 两段确认逻辑
            public override void LeftClick(UIMouseEvent evt)
            {
                base.LeftClick(evt);
                _onClick(_index);
            }

            public override void MouseOver(UIMouseEvent evt)
            {
                base.MouseOver(evt);
                _hoverScale = 1.03f;
                SoundEngine.PlaySound(SoundID.MenuTick);
            }

            public override void MouseOut(UIMouseEvent evt)
            {
                base.MouseOut(evt);
                _hoverScale = 0f;
            }

            protected override void DrawSelf(SpriteBatch spriteBatch)
            {
                // 悬浮放大
                if (_hoverScale > 0f)
                {
                    var dims = GetDimensions();
                    var orig = new Vector2(dims.X + dims.Width / 2f, dims.Y + dims.Height / 2f);
                    // 简单放大通过 UIElement 不支持，这里仅做标记
                }
                base.DrawSelf(spriteBatch);
            }

            private static Color TierBorder(StatShardSystem.ShardTier t) => t switch
            {
                StatShardSystem.ShardTier.Silver    => new Color(140, 140, 175),
                StatShardSystem.ShardTier.Gold      => new Color(210, 170, 45),
                StatShardSystem.ShardTier.Prismatic => new Color(185, 65, 210),
                _ => new Color(100, 100, 100)
            };

            private static Color TierColor(StatShardSystem.ShardTier t) => t switch
            {
                StatShardSystem.ShardTier.Silver    => new Color(180, 180, 210),
                StatShardSystem.ShardTier.Gold      => new Color(240, 195, 55),
                StatShardSystem.ShardTier.Prismatic => new Color(220, 90, 240),
                _ => Color.White
            };

            /// <summary>双属性碎片描述 — 同时展示两个受影响的属性（使用本地化名称）</summary>
            private static string FormatDualStatDesc(StatShardSystem.Shard shard)
            {
                if (shard == null) return "";
                float v = shard.StatValue;
                string name = shard.GetDisplayName();
                string suffix = shard.Id.Contains('_') ? shard.Id.Substring(shard.Id.IndexOf('_') + 1) : "";

                string ad     = StatName("AD",        "AD");
                string ap     = StatName("AP",        "AP");
                string def    = StatName("Defense",   "Defense");
                string hp     = StatName("MaxLife",   "Max Life");
                string crit   = StatName("CritChance","Crit Chance");
                string atkspd = StatName("AttackSpeed","Attack Speed");
                string mana   = StatName("MaxMana",   "Max Mana");

                return suffix switch
                {
                    "Might" => $"{name}\n+{v:P0} {ad}",
                    "AllDmg" => $"{name}\n+{(int)Math.Round(StatShardSystem.NormalizeLegacyAdApValue(v))} {ad}\n+{(int)Math.Round(StatShardSystem.NormalizeLegacyAdApValue(v))} {ap}",
                    "Unbreak" => $"{name}\n+{(int)v} {def}\n+{(int)(v * 2)} {hp}",
                    "Precision" => $"{name}\n+{v:P0} {crit}\n+{v:P0} {atkspd}",
                    "Vitality" => $"{name}\n+{(int)v} {hp}\n+{(int)v} {mana}",
                    _ => $"{name}\n+{FormatShardValue(shard)}"
                };
            }

            private static string StatName(string key, string fallback)
            {
                string loc = Language.GetTextValue($"Mods.LeagueOfLegendThings.MayhemPlayer.Stats.{key}");
                return (string.IsNullOrEmpty(loc) || loc.EndsWith(key)) ? fallback : loc;
            }
        }

        // ============ 纯色填充矩形（无边框，避免 UIPanel 9-slice 渲染差异）============

        private class FilledRect : UIElement
        {
            private readonly Color _color;
            public FilledRect(Color color) { _color = color; IgnoresMouseInteraction = true; }

            protected override void DrawSelf(SpriteBatch spriteBatch)
            {
                var dim = GetDimensions();
                spriteBatch.Draw(Terraria.GameContent.TextureAssets.MagicPixel.Value,
                    new Rectangle((int)dim.X, (int)dim.Y, (int)dim.Width, (int)dim.Height),
                    _color);
            }
        }

    }
}
