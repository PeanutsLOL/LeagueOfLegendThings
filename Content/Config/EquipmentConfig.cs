using System.ComponentModel;
using Terraria.ModLoader.Config;

namespace LeagueOfLegendThings.Content.Config
{
    /// <summary>装备 profile 选择：Auto = 检测到灾厄模组时自动切换；Vanilla = 始终基础；Calamity = 强制灾厄（未安装回退基础）。</summary>
    public enum EquipmentProfileMode
    {
        Auto = 0,
        Vanilla = 1,
        Calamity = 2,
    }

    /// <summary>
    /// 装备系统配置（服务端同步）。
    /// 只影响本模组装备的数值与配方，不修改灾厄模组本身。
    /// </summary>
    public class EquipmentConfig : ModConfig
    {
        public override ConfigScope Mode => ConfigScope.ServerSide;

        [DefaultValue(EquipmentProfileMode.Auto)]
        public EquipmentProfileMode ProfileMode { get; set; } = EquipmentProfileMode.Auto;
    }
}
