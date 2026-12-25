using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Terraria.ModLoader;

namespace LeagueOfLegendThings.Content.Systems.Equipment
{
    /// <summary>反射发现并注册所有 EquipmentEffect 子类（无状态单例，按 Id 索引）。</summary>
    public static class EquipmentEffectRegistry
    {
        private static readonly Dictionary<string, EquipmentEffect> _effects = new(StringComparer.Ordinal);
        private static bool _loaded;
        private static readonly List<string> _errors = new();

        public static IReadOnlyDictionary<string, EquipmentEffect> All => _effects;
        public static IReadOnlyList<string> LoadErrors => _errors;

        public static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            _effects.Clear();
            _errors.Clear();
            try
            {
                Assembly asm = typeof(EquipmentEffectRegistry).Assembly;
                foreach (Type type in asm.GetTypes())
                {
                    if (type == null || type.IsAbstract || type.IsInterface || type.IsGenericTypeDefinition) continue;
                    if (!typeof(EquipmentEffect).IsAssignableFrom(type)) continue;
                    if (type.GetConstructor(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null, Type.EmptyTypes, null) == null)
                    {
                        _errors.Add($"{type.FullName}: 缺少无参构造函数");
                        continue;
                    }
                    EquipmentEffect effect;
                    try
                    {
                        effect = (EquipmentEffect)Activator.CreateInstance(type);
                    }
                    catch (Exception e)
                    {
                        _errors.Add($"{type.FullName}: 实例化失败: {e.GetBaseException().Message}");
                        continue;
                    }
                    if (effect == null || string.IsNullOrEmpty(effect.Id))
                    {
                        _errors.Add($"{type.FullName}: Id 为空");
                        continue;
                    }
                    if (_effects.ContainsKey(effect.Id))
                    {
                        _errors.Add($"{type.FullName}: 重复的效果 Id '{effect.Id}'（已有 {_effects[effect.Id].GetType().Name}）");
                        continue;
                    }
                    _effects[effect.Id] = effect;
                }
            }
            catch (Exception e)
            {
                _errors.Add("反射加载效果失败: " + e);
            }

            Mod mod = ModLoader.GetMod("LeagueOfLegendThings");
            foreach (string error in _errors)
                mod?.Logger.Warn("[Equipment] 效果注册: " + error);
        }

        public static EquipmentEffect Get(string id)
        {
            EnsureLoaded();
            if (string.IsNullOrEmpty(id)) return null;
            return _effects.TryGetValue(id, out EquipmentEffect effect) ? effect : null;
        }

        public static IEnumerable<EquipmentEffect> WithActive()
        {
            EnsureLoaded();
            return _effects.Values.Where(e => e.HasActive);
        }

        public static void Reset()
        {
            _loaded = false;
            _effects.Clear();
            _errors.Clear();
        }
    }
}
