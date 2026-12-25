using Terraria.ModLoader;

namespace LeagueOfLegendThings.Content.Systems.Equipment
{
    /// <summary>装备主动键位（默认 F，可在设置 → 按键绑定中修改）。</summary>
    public class EquipmentKeybinds : ModSystem
    {
        public const string DefaultActiveKey = "F";
        public static ModKeybind ActiveKey { get; private set; }

        public override void Load()
        {
            ActiveKey = KeybindLoader.RegisterKeybind(Mod, "EquipmentActive", DefaultActiveKey);
        }

        public override void Unload()
        {
            ActiveKey = null;
        }

        public static string GetActiveKeyDisplay()
        {
            try
            {
                if (ActiveKey != null)
                {
                    var keys = ActiveKey.GetAssignedKeys();
                    if (keys != null && keys.Count > 0 && !string.IsNullOrWhiteSpace(keys[0]))
                        return keys[0];
                }
            }
            catch
            {
                // 忽略：回退默认键
            }
            return DefaultActiveKey;
        }
    }
}
