using System;
using System.Collections.Generic;
using Terraria.ModLoader;

namespace LeagueOfLegendThings.Content.Systems.Equipment
{
    /// <summary>
    /// 静态装备注册表：由 EquipmentCatalog.Generated.cs 提供数据，运行时通过 id / Item.type 查询。
    /// </summary>
    public static class EquipmentCatalog
    {
        private static readonly List<EquipmentDef> _all;
        private static readonly Dictionary<string, EquipmentDef> _byId;
        private static readonly Dictionary<int, EquipmentDef> _byItemType = new();
        private static bool _typesBound;

        static EquipmentCatalog()
        {
            _all = new List<EquipmentDef>();
            _byId = new Dictionary<string, EquipmentDef>(StringComparer.Ordinal);
            try
            {
                EquipmentDef[] defs = EquipmentCatalogGenerated.Build();
                foreach (EquipmentDef def in defs)
                {
                    if (def == null || string.IsNullOrEmpty(def.Id)) continue;
                    if (_byId.ContainsKey(def.Id))
                    {
                        ModContent.GetInstance<LeagueOfLegendThings>()?.Logger.Warn($"[Equipment] 重复的装备 id: {def.Id}");
                        continue;
                    }
                    _all.Add(def);
                    _byId[def.Id] = def;
                }
            }
            catch (Exception e)
            {
                ModContent.GetInstance<LeagueOfLegendThings>()?.Logger.Error("[Equipment] 加载装备目录失败: " + e);
            }
        }

        public static IReadOnlyList<EquipmentDef> All => _all;

        public static EquipmentDef Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            return _byId.TryGetValue(id, out EquipmentDef def) ? def : null;
        }

        public static EquipmentDef GetByItemType(int itemType)
        {
            return _byItemType.TryGetValue(itemType, out EquipmentDef def) ? def : null;
        }

        public static bool TryGetByItemType(int itemType, out EquipmentDef def)
        {
            return _byItemType.TryGetValue(itemType, out def);
        }

        public static int ItemType(string id)
        {
            EquipmentDef def = Get(id);
            return def?.ItemType ?? -1;
        }

        public static void BindItemType(string id, int itemType)
        {
            EquipmentDef def = Get(id);
            if (def == null || itemType <= 0) return;
            def.ItemType = itemType;
            _byItemType[itemType] = def;
        }

        /// <summary>在 PostSetupContent 中绑定 Item.type（需要在 ModContent 加载后调用）。</summary>
        public static void BindItemTypes()
        {
            if (_typesBound) return;
            _typesBound = true;
            try
            {
                EquipmentCatalogGenerated.BindItemTypes();
            }
            catch (Exception e)
            {
                ModContent.GetInstance<LeagueOfLegendThings>()?.Logger.Error("[Equipment] 绑定物品类型失败: " + e);
            }
        }

        public static void ResetBindings()
        {
            _byItemType.Clear();
            _typesBound = false;
            foreach (EquipmentDef def in _all)
                def.ItemType = -1;
        }

        /// <summary>开发/测试用：校验数据完整性，返回错误列表。</summary>
        public static List<string> Validate()
        {
            var errors = new List<string>();
            foreach (EquipmentDef def in _all)
            {
                if (def.Recipe == null || def.Recipe.Materials == null || def.Recipe.Materials.Length == 0)
                    errors.Add($"{def.Id}: 缺少基础配方");
                if (!string.IsNullOrEmpty(def.Passive) && EquipmentEffectRegistry.Get(def.Passive) == null)
                    errors.Add($"{def.Id}: passive '{def.Passive}' 没有对应的 EquipmentEffect 实现");
                if (def.Kind == EquipmentKind.Prismatic && def.Local == null)
                    errors.Add($"{def.Id}: 棱彩装备缺少本地属性");
            }
            return errors;
        }
    }
}
