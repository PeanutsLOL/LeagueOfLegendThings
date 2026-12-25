using System.ComponentModel;
using Terraria.ModLoader.Config;

namespace LeagueOfLegendThings.Content.Config
{
    public class RuneConfig : ModConfig
    {
        public const int StatAnvilUIScaleMin = 60;
        public const int StatAnvilUIScaleMax = 130;
        public const int StatAnvilUIScaleDefault = 100;
        public const int AdApHudScaleMin = 80;
        public const int AdApHudScaleMax = 150;
        public const int AdApHudScaleDefault = 100;

        public override ConfigScope Mode => ConfigScope.ClientSide;
        [DefaultValue(false)]
        public bool EnableHardMode { get; set; }

        [DefaultValue(false)]
        public bool EnableAramMayhemRune { get; set; }

        [DefaultValue(false)]
        public bool LeechPoolBarLocked { get; set; }

        [DefaultValue(0f)]
        public float LeechPoolBarX { get; set; }

        [DefaultValue(0f)]
        public float LeechPoolBarY { get; set; }

        [Range(StatAnvilUIScaleMin, StatAnvilUIScaleMax)]
        [Increment(5)]
        [Slider]
        [DefaultValue(StatAnvilUIScaleDefault)]
        public int StatAnvilUIScale { get; set; } = StatAnvilUIScaleDefault;

        [DefaultValue(true)]
        public bool ShowAdApHud { get; set; } = true;

        [Range(AdApHudScaleMin, AdApHudScaleMax)]
        [Increment(5)]
        [Slider]
        [DefaultValue(AdApHudScaleDefault)]
        public int AdApHudScale { get; set; } = AdApHudScaleDefault;

        [DefaultValue(false)]
        public bool AdApHudLocked { get; set; }

        [Range(-1f, 10000f)]
        [Increment(1f)]
        [DefaultValue(-1f)]
        public float AdApHudX { get; set; } = -1f;

        [Range(-1f, 10000f)]
        [Increment(1f)]
        [DefaultValue(-1f)]
        public float AdApHudY { get; set; } = -1f;

        [DefaultValue(false)]
        public bool DeveloperMode { get; set; }
    }
}
