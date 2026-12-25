using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using LeagueOfLegendThings.Content.Buffs.Mayhem;
using LeagueOfLegendThings.Content.Config;

namespace LeagueOfLegendThings.Content.Systems.Equipment
{
    /// <summary>
    /// 装备玩家层：扫描有效饰品栏 → 唯一性过滤 → 聚合属性 → 注入原生属性 → 分发效果钩子。
    /// 距离/冷却/临时状态用字符串键存放在 <see cref="_timers"/>，效果类保持无状态。
    /// </summary>
    public class EquipmentPlayer : ModPlayer
    {
        private const int FirstAccessorySlot = 3;
        private const int LastAccessorySlot = 9; // 3..9 = 7 个非社交饰品栏（含专家/大师额外栏）

        // ---------- 装备扫描结果 ----------
        public List<EquipmentDef> ActiveDefs { get; } = new();
        /// <summary>因同名 / 第二双靴子 / 第二件棱彩而未生效的装备（供提示/调试）。</summary>
        public List<EquipmentDef> IgnoredDefs { get; } = new();
        private readonly HashSet<string> _activeIds = new(StringComparer.Ordinal);
        private readonly Dictionary<string, EquipmentEffect> _activeEffects = new(StringComparer.Ordinal);
        private readonly List<(EquipmentDef Def, EquipmentEffect Effect)> _effectOrder = new();

        public EquipmentStatBlock Stats { get; private set; } = new();
        public EquipmentProfile Profile => EquipmentProfileSystem.Current;

        // ---------- 效果层附加属性预留（确保 proc/转化属性同样计入装备层 caps，§5.2） ----------
        private int _effectDefenseBonus;
        private float _effectMoveSpeedBonus;
        private float _effectAttackSpeedPhysicalBonus;
        private float _effectAttackSpeedMagicBonus;
        private float _effectAdBonus;

        // ---------- AD/AP 与武器面板缓存（新 40/60 模型；每帧由 UpdateEquips / ModifyWeaponDamage 刷新） ----------
        /// <summary>未穿装备时的手持武器原始面板 W（由 ModifyWeaponDamage 钩子前的 StatModifier 计算）。</summary>
        public float BaseWeaponPanel { get; private set; }
        /// <summary>最终武器面板封顶值 P = min(W, y(x))（AD/AP 增伤注入前；有效面板见 EffectiveWeaponPanel）。</summary>
        public float FinalWeaponPanel { get; private set; }
        /// <summary>最终 AD：物理武器 0.4×W + 0.6×装备 AD；魔法/召唤武器仅 0.6×装备 AD。</summary>
        public float FinalAd { get; private set; }
        /// <summary>最终 AP：魔法/召唤武器 0.4×W + 0.6×装备 AP；物理武器仅 0.6×装备 AP。</summary>
        public float FinalAp { get; private set; }
        /// <summary>AD 换算的物理伤害类别 Additive 增伤比例：AD/(AD+200)。</summary>
        public float PhysicalDamageBonus { get; private set; }
        /// <summary>AP 换算的魔法伤害类别 Additive 增伤比例：AP/(AP+200)。</summary>
        public float MagicalDamageBonus { get; private set; }
        /// <summary>基础封顶面板 P=min(W,y(x)) 叠加 AD/AP 增伤后的有效武器面板：P×(1+武器对应类型增伤)。</summary>
        public float EffectiveWeaponPanel { get; private set; }
        /// <summary>海克斯来源（属性锻造器固定点数 + 增幅器 Additive/适应之力/AP% 等）计入最终 AD 的点数。</summary>
        public float HexAd { get; private set; }
        /// <summary>海克斯来源（属性锻造器固定点数 + 增幅器 Additive/适应之力/AP% 等）计入最终 AP 的点数。</summary>
        public float HexAp { get; private set; }
        /// <summary>当前装备提供的直接 AD 合计（含 Atma 等效果层转化，受 CapAd 封顶）。</summary>
        public float GearAd => (Stats?.Ad ?? 0f) + _effectAdBonus;
        /// <summary>当前装备提供的直接 AP 合计（含 Rabadon 乘区，受 CapAp 封顶）。</summary>
        public float GearAp => Stats?.Ap ?? 0f;
        /// <summary>当前生效的装备件数 x（0..7）。</summary>
        public int ActiveEquipmentCount => ActiveDefs.Count;
        private bool _skipPanelHook;
        private uint _offenseCacheTick = uint.MaxValue;   // 本 tick 已计算缓存的标记
        private uint _injectionTick = uint.MaxValue;      // AD/AP 增伤已注入伤害类别的 tick
        private float _injectedPhysicalBonus;
        private float _injectedMagicalBonus;

        /// <summary>按“剩余装备层上限”预留防御；返回实际可加值（已计入本帧其他效果的占用）。</summary>
        public int ReserveDefenseRoom(int wanted)
        {
            if (wanted <= 0) return 0;
            int room = Math.Max(0, Profile.CapDefense - Stats.Defense - _effectDefenseBonus);
            int take = Math.Min(wanted, room);
            _effectDefenseBonus += take;
            return take;
        }

        /// <summary>按“剩余装备层上限”预留移速（小数，如 0.10）；返回实际可加值。</summary>
        public float ReserveMoveSpeedRoom(float wantedFraction)
        {
            if (wantedFraction <= 0f) return 0f;
            float room = Math.Max(0f, Profile.CapMoveSpeed - Stats.MoveSpeed - _effectMoveSpeedBonus);
            float take = Math.Min(wantedFraction, room);
            _effectMoveSpeedBonus += take;
            return take;
        }

        /// <summary>按“剩余装备层上限”预留攻速（小数）；magic=false 为物理（Melee/Ranged），true 为 Magic。</summary>
        public float ReserveAttackSpeedRoom(bool magic, float wantedFraction)
        {
            if (wantedFraction <= 0f) return 0f;
            float baseUsed = magic ? Stats.AttackSpeedMagic : Stats.AttackSpeedPhysical;
            float effectUsed = magic ? _effectAttackSpeedMagicBonus : _effectAttackSpeedPhysicalBonus;
            float room = Math.Max(0f, Profile.CapAttackSpeedPct - baseUsed - effectUsed);
            float take = Math.Min(wantedFraction, room);
            if (magic) _effectAttackSpeedMagicBonus += take;
            else _effectAttackSpeedPhysicalBonus += take;
            return take;
        }

        /// <summary>按“剩余装备 AD 上限”预留直接 AD 点数（Atma 等效果层转化）；返回实际可加值。</summary>
        public float ReserveAdRoom(float wantedAd)
        {
            if (wantedAd <= 0f) return 0f;
            float room = Math.Max(0f, Profile.CapAd - (Stats?.Ad ?? 0f) - _effectAdBonus);
            float take = Math.Min(wantedAd, room);
            _effectAdBonus += take;
            return take;
        }

        public IReadOnlyList<(EquipmentDef Def, EquipmentEffect Effect)> ActiveEffectOrder => _effectOrder;

        public bool IsActive(string id) => id != null && _activeIds.Contains(id);
        public EquipmentEffect GetEffect(string id) => id != null && _activeEffects.TryGetValue(id, out EquipmentEffect e) ? e : null;

        // ---------- 计时器 / 冷却 ----------
        private readonly Dictionary<string, int> _timers = new(StringComparer.Ordinal);
        private readonly List<string> _timerKeyBuffer = new();
        private readonly List<int> _killNotified = new();
        private readonly HashSet<int> _killNotifiedSet = new();

        /// <summary>距离上次受伤的 tick 数（用于脱战回复类效果）。</summary>
        public int TicksSinceHurt { get; private set; }

        public int GetTimer(string key)
        {
            if (string.IsNullOrEmpty(key)) return 0;
            return _timers.TryGetValue(key, out int v) ? v : 0;
        }

        public void SetTimer(string key, int ticks)
        {
            if (string.IsNullOrEmpty(key)) return;
            if (ticks <= 0) _timers.Remove(key);
            else _timers[key] = ticks;
        }

        public void ClearTimer(string key)
        {
            if (!string.IsNullOrEmpty(key)) _timers.Remove(key);
        }

        public bool TimerReady(string key) => GetTimer(key) <= 0;

        /// <summary>等价于 GetTimer：所有冷却也存放在同一计时器表（键前缀 cd:）。</summary>
        public int GetCooldown(string key) => GetTimer(key);
        public void SetCooldown(string key, int ticks) => SetTimer(key, ticks);
        public bool CooldownReady(string key) => GetTimer(key) <= 0;

        public int GetActiveCooldownRemaining(string effectId) => GetTimer("cd:" + effectId);

        /// <summary>主动实际冷却（已含技能急速与 Calamity 冷却缩放）。</summary>
        public int GetActiveCooldownMax(EquipmentDef def)
        {
            if (def == null || string.IsNullOrEmpty(def.Passive)) return 0;
            EquipmentEffect effect = GetEffect(def.Passive);
            if (effect == null || !effect.HasActive) return 0;
            float cd = effect.ActiveCooldownTicks * (1f - Stats.HasteCdr) * Profile.CooldownScale;
            return Math.Max(1, (int)MathF.Round(cd));
        }

        // ---------- 持久化数值（少量永久叠层） ----------
        private readonly Dictionary<string, float> _savedValues = new(StringComparer.Ordinal);

        // ---------- 运行时效果暂存（不存档、不跨世界） ----------
        private readonly Dictionary<string, object> _state = new(StringComparer.Ordinal);

        /// <summary>取得（不存在则创建）效果自己的运行时状态对象。键建议用效果 id。</summary>
        public T GetState<T>(string key) where T : class, new()
        {
            if (key == null) key = typeof(T).FullName ?? typeof(T).Name;
            if (_state.TryGetValue(key, out object existing) && existing is T typed)
                return typed;
            var created = new T();
            _state[key] = created;
            return created;
        }

        public void RemoveState(string key)
        {
            if (key != null) _state.Remove(key);
        }

        public void ClearStates() => _state.Clear();

        public float GetSavedFloat(string key) => key != null && _savedValues.TryGetValue(key, out float v) ? v : 0f;
        public void SetSavedFloat(string key, float value)
        {
            if (string.IsNullOrEmpty(key)) return;
            if (value == 0f) _savedValues.Remove(key);
            else _savedValues[key] = value;
        }
        public void RemoveSavedFloat(string key) => _savedValues.Remove(key);
        public void ClearSavedFloats() => _savedValues.Clear();

        // ---------- 调试/日志 ----------
        private readonly HashSet<string> _loggedErrors = new(StringComparer.Ordinal);

        private void LogEffectError(string context, Exception e)
        {
            string key = context + "|" + e.GetType().Name;
            if (!_loggedErrors.Add(key)) return;
            ModContent.GetInstance<LeagueOfLegendThings>()?.Logger.Error($"[Equipment] 效果异常（{context}）: {e}");
        }

        // ---------- 生命周期 ----------

        public override void OnEnterWorld()
        {
            _timers.Clear();
            _state.Clear();
            _deathNotified = false;
            _killNotified.Clear();
            _killNotifiedSet.Clear();
            TicksSinceHurt = 0;
            RefreshEquipment();
        }

        public override void UpdateEquips()
        {
            RefreshEquipment();
            ApplyNativeStats();
            NotifyIgnoredConflicts();

            // 每帧重置“效果层附加属性”预留；效果在 UpdateEquips 中通过 Reserve* 申请，保证总额不超装备层上限。
            _effectDefenseBonus = 0;
            _effectMoveSpeedBonus = 0f;
            _effectAttackSpeedPhysicalBonus = 0f;
            _effectAttackSpeedMagicBonus = 0f;
            _effectAdBonus = 0f;

            for (int i = 0; i < _effectOrder.Count; i++)
            {
                EquipmentEffect effect = _effectOrder[i].Effect;
                try
                {
                    effect.UpdateEquips(this, Player);
                }
                catch (Exception e)
                {
                    LogEffectError(effect.Id + ".UpdateEquips", e);
                }
            }

            // 效果层（Atma 等）完成 AD 转算后，统一结算最终 AD/AP 与武器面板缓存。
            RefreshOffenseFromHeldWeapon();
        }

        // ---------- AD/AP 与最终武器面板（40/60 + 归一化幂曲线） ----------

        /// <summary>
        /// 用“未穿装备时的手持武器原始面板 W”刷新 AD/AP 与最终面板缓存。
        /// 计算 W 时必须临时跳过本模组的 ModifyWeaponDamage 封顶钩子，避免递归/自我封顶。
        /// </summary>
        public void RefreshOffenseFromHeldWeapon()
        {
            if (Player == null) return;
            Item held = Player.HeldItem;
            if (held == null || held.IsAir || held.damage <= 0)
            {
                ClearOffenseCache();
                return;
            }

            float w;
            _skipPanelHook = true;
            try
            {
                w = Player.GetWeaponDamage(held);
            }
            catch
            {
                w = held.damage;
            }
            finally
            {
                _skipPanelHook = false;
            }
            CacheOffense(w, AdApHelper.IsMagicalWeapon(held), true);
        }

        /// <summary>供 HUD / 命令 / AdApHelper 在任意时机读取时保证缓存为当前手持武器（不改变其它系统）。</summary>
        public void EnsureOffenseCache()
        {
            // 同一 tick 内 UpdateEquips（或 ModifyWeaponDamage）已刷新过缓存时直接复用；
            // 避免在 AD/AP 增伤已注入伤害类别后再次用 GetWeaponDamage 计算 W 导致循环/重复计入增伤。
            if (_offenseCacheTick == Main.GameUpdateCount) return;
            RefreshOffenseFromHeldWeapon();
        }

        /// <summary>
        /// 增幅器/锻造器在 PostUpdateMiscEffects 施加完 AD/AP 相关 Additive/Flat 后刷新缓存（供 HUD/命令当 tick 看到海克斯 AD/AP）。
        /// 走一次当前手持武器 GetWeaponDamage（会触发 ModifyWeaponDamage 的重算与缓存写回），不修改其它系统。
        /// </summary>
        public void RefreshOffenseAfterAugments()
        {
            if (Player == null) return;
            Item held = Player.HeldItem;
            if (held == null || held.IsAir || held.damage <= 0)
            {
                ClearOffenseCache();
                return;
            }
            try
            {
                _ = Player.GetWeaponDamage(held);
            }
            catch
            {
                RefreshOffenseFromHeldWeapon();
            }
        }

        private void ClearOffenseCache()
        {
            BaseWeaponPanel = 0f;
            FinalWeaponPanel = 0f;
            FinalAd = 0f;
            FinalAp = 0f;
            PhysicalDamageBonus = 0f;
            MagicalDamageBonus = 0f;
            EffectiveWeaponPanel = 0f;
            HexAd = 0f;
            HexAp = 0f;
            _offenseCacheTick = uint.MaxValue;
        }

        /// <summary>
        /// 由原始武器面板（含海克斯直接 Additive/Flat，不含本 tick 的 AD/AP 增伤注入）结算最终 AD/AP/面板：
        /// - 海克斯（锻造器固定点数 + 增幅器 %AD/AP/适应之力/AP%/ADAPt/EscAPADe 等）从伤害类别读取
        ///   `GetPhysicalFlat/MagicalFlat` 与 `GetPhysicalBonus/MagicalBonus - AD/AP 增伤注入`；
        /// - 海克斯百分点折算：`hex = flat + pct × unitW`，其中 `unitW` 为剥离本类型海克斯直接加成后的武器原始面板；
        /// - 最终 AD/AP = 武器类型基础贡献(由 unitW) + 装备 60% + hexAD/AP；
        /// - `P = min(含海克斯直接加成的武器面板, y(FinalAd, FinalAp, x))`；AD/AP 增伤比例只按基础部分计算，
        ///   避免海克斯直接 Additive 与 AD/AP 增伤重复计数。
        /// </summary>
        private void ComputeOffenseFromRaw(float rawWeaponPanel, bool magicalWeapon)
        {
            if (rawWeaponPanel < 0f) rawWeaponPanel = 0f;
            float injectedPhys = CurrentInjectedPhysicalBonus;
            float injectedMag = CurrentInjectedMagicalBonus;
            float physFlat = Math.Max(0f, AdApHelper.GetPhysicalFlat(Player));
            float magFlat = Math.Max(0f, AdApHelper.GetMagicalFlat(Player));
            float physPct = Math.Max(0f, AdApHelper.GetPhysicalBonus(Player) - injectedPhys);
            float magPct = Math.Max(0f, AdApHelper.GetMagicalBonus(Player) - injectedMag);
            float matchingFlat = magicalWeapon ? magFlat : physFlat;
            float matchingPct = magicalWeapon ? magPct : physPct;
            float unitW = rawWeaponPanel > 0f
                ? Math.Max(0f, (rawWeaponPanel - matchingFlat) / (1f + matchingPct))
                : 0f;

            float gearAd = GearAd;
            float gearAp = GearAp;
            float baseAd = EquipmentStatSystem.ComputeFinalAd(unitW, gearAd, magicalWeapon);
            float baseAp = EquipmentStatSystem.ComputeFinalAp(unitW, gearAp, magicalWeapon);
            float hexAd = physFlat + physPct * unitW;
            float hexAp = magFlat + magPct * unitW;
            float ad = baseAd + hexAd;
            float ap = baseAp + hexAp;
            float panel = EquipmentStatSystem.ComputeFinalWeaponPanel(rawWeaponPanel, ad, ap, ActiveEquipmentCount);
            float physicalBonus = EquipmentStatSystem.ComputeDamageBonus(baseAd);
            float magicalBonus = EquipmentStatSystem.ComputeDamageBonus(baseAp);
            float weaponBonus = magicalWeapon ? magicalBonus : physicalBonus;
            float effectivePanel = panel * (1f + weaponBonus);

            BaseWeaponPanel = rawWeaponPanel;
            FinalAd = ad;
            FinalAp = ap;
            FinalWeaponPanel = panel;
            PhysicalDamageBonus = physicalBonus;
            MagicalDamageBonus = magicalBonus;
            EffectiveWeaponPanel = effectivePanel;
            HexAd = hexAd;
            HexAp = hexAp;
            _offenseCacheTick = Main.GameUpdateCount;
        }

        private void CacheOffense(float basePanel, bool magicalWeapon, bool updatePanelCache)
        {
            if (updatePanelCache)
            {
                ComputeOffenseFromRaw(basePanel, magicalWeapon);
            }
        }

        /// <summary>本 tick 由 AD/AP 增伤注入的物理/魔法 Additive（未注入时为 0）。</summary>
        public float CurrentInjectedPhysicalBonus => _injectionTick == Main.GameUpdateCount ? _injectedPhysicalBonus : 0f;
        /// <summary>本 tick 由 AD/AP 增伤注入的魔法 Additive（未注入时为 0）。</summary>
        public float CurrentInjectedMagicalBonus => _injectionTick == Main.GameUpdateCount ? _injectedMagicalBonus : 0f;

        /// <summary>由 <see cref="EquipmentStatSystem.ApplyOffense"/> 在 PostUpdateEquips 记录本 tick 对伤害类别的增伤注入量。</summary>
        internal void RecordDamageInjection(float physicalBonus, float magicalBonus, uint tick)
        {
            _injectedPhysicalBonus = Math.Max(0f, physicalBonus);
            _injectedMagicalBonus = Math.Max(0f, magicalBonus);
            _injectionTick = tick;
        }

        /// <summary>
        /// 当前物品对应类别在本 tick 已被注入的 Additive 增伤（用于从入参 StatModifier 还原原始武器面板 W）。
        /// 按物品实际伤害类别归属判断是否吃到了 AddAd（近战/远程/投掷/默认）或 AddAp（魔法/召唤/混合）注入。
        /// </summary>
        public float GetInjectedDamageBonusForItem(Item item)
        {
            if (_injectionTick != Main.GameUpdateCount || item == null) return 0f;
            DamageClass type = item.DamageType;
            bool physical = type.CountsAsClass(DamageClass.Melee)
                || type.CountsAsClass(DamageClass.Ranged)
                || type.CountsAsClass(DamageClass.Throwing)
                || type.CountsAsClass(DamageClass.Default);
            bool magical = type.CountsAsClass(DamageClass.Magic)
                || type.CountsAsClass(DamageClass.Summon)
                || type.CountsAsClass(DamageClass.MagicSummonHybrid)
                || type.CountsAsClass(DamageClass.SummonMeleeSpeed);
            if (physical && magical)
                return Math.Max(_injectedPhysicalBonus, _injectedMagicalBonus);
            if (physical) return _injectedPhysicalBonus;
            if (magical) return _injectedMagicalBonus;
            return 0f;
        }

        /// <summary>
        /// 面板封顶 P=min(W, y(x)) + AD/AP 伤害类别 Additive 增伤：在引擎汇总所有武器伤害修正后，
        /// 先把入参 StatModifier 还原为未注入的原始面板 W，再按 P×(1+对应类型增伤) 缩放到最终有效面板。
        /// 只改“武器面板”的最终伤害，不改变装备被动/主动的独立 proc（仍走 EquipmentDamage 统一入口）。
        /// </summary>
        public override void ModifyWeaponDamage(Item item, ref StatModifier damage)
        {
            if (_skipPanelHook) return;
            if (item == null || item.damage <= 0) return;
            // 只封顶当前手持武器：背包/对比/其它系统查询非手持物品时保持其原始面板（避免误伤离线比较）。
            if (Player == null || !ReferenceEquals(item, Player.HeldItem)) return;

            float total = damage.ApplyTo(item.damage);
            if (total <= 0.0001f) return;

            bool magicalWeapon = AdApHelper.IsMagicalWeapon(item);
            float injected = GetInjectedDamageBonusForItem(item);
            // 入参 StatModifier 已含本 tick 的 AD/AP Additive 注入；还原未注入的原始武器面板 W（含符文/增幅器/碎片）。
            StatModifier raw = new StatModifier(
                Math.Max(0f, damage.Additive - injected),
                damage.Multiplicative,
                damage.Flat,
                damage.Base);
            float w = raw.ApplyTo(item.damage);
            if (w <= 0.0001f)
            {
                w = total;
            }
            ComputeOffenseFromRaw(w, magicalWeapon);
            float target = EffectiveWeaponPanel;

            if (MathF.Abs(target - total) > 0.0001f)
                ScaleWeaponDamageModifier(ref damage, total, target);
        }

        /// <summary>
        /// 把 StatModifier 的最终值从 current 缩放到 target（可升可降；AD/AP 增伤可令有效面板高于 P）：
        /// final = ((base+Base)·Additive·Multiplicative) + Flat。
        /// 优先缩放非 Flat 部分；若目标低于现有 Flat，则直接压低 Flat 并把乘区归零。
        /// </summary>
        private static void ScaleWeaponDamageModifier(ref StatModifier damage, float current, float target)
        {
            float flat = damage.Flat;
            if (target <= flat + 0.0001f)
            {
                damage *= 0f;
                damage.Flat = Math.Max(0f, target);
                return;
            }

            float nonFlat = current - flat;
            if (nonFlat <= 0.0001f)
            {
                damage.Flat = Math.Max(0f, target);
                return;
            }

            float factor = (target - flat) / nonFlat;
            damage *= Math.Max(0f, factor);
        }

        private string _lastIgnoredSignature = "";

        /// <summary>唯一性冲突（同名 / 第二双靴 / 第二件棱彩）时，在聊天栏提示一次（仅本地玩家）。</summary>
        private void NotifyIgnoredConflicts()
        {
            if (IgnoredDefs.Count == 0)
            {
                _lastIgnoredSignature = "";
                return;
            }
            var parts = new List<string>();
            for (int i = 0; i < IgnoredDefs.Count; i++)
                parts.Add(Lang.GetItemNameValue(IgnoredDefs[i].ItemType));
            string names = string.Join("、", parts);
            string sig = names;
            if (sig == _lastIgnoredSignature) return;
            _lastIgnoredSignature = sig;
            if (Main.myPlayer == Player.whoAmI)
                Main.NewText(Language.GetTextValue("Mods.LeagueOfLegendThings.Equipment.Common.IgnoredWarning", names), 255, 165, 110);
        }

        public override void PostUpdateMiscEffects()
        {
            // 移速等已在 UpdateEquips 注入；此处保留给未来需要更晚注入的属性。
        }

        public override void PostUpdate()
        {
            // 计时器/冷却统一推进（死亡时也继续走，保证复活后冷却正常）
            if (_timers.Count > 0)
            {
                _timerKeyBuffer.Clear();
                _timerKeyBuffer.AddRange(_timers.Keys);
                for (int i = 0; i < _timerKeyBuffer.Count; i++)
                {
                    string key = _timerKeyBuffer[i];
                    if (!_timers.TryGetValue(key, out int v)) continue;
                    if (v <= 1) _timers.Remove(key);
                    else _timers[key] = v - 1;
                }
            }

            // 击杀通知去重集合（每 tick 清理；OnHitNPC 与 proc 结算都在本 tick 内完成）
            if (_killNotified.Count > 0)
            {
                _killNotified.Clear();
                _killNotifiedSet.Clear();
            }

            if (Player.dead)
            {
                TicksSinceHurt = 0;
                return;
            }

            TicksSinceHurt++;

            // 装备法力回复（直接回复；封顶在聚合层处理）
            if (Stats.ManaRegen > 0f && Player.statMana < Player.statManaMax2)
            {
                _manaRegenBuffer += Stats.ManaRegen / 60f;
                int whole = (int)_manaRegenBuffer;
                if (whole > 0)
                {
                    _manaRegenBuffer -= whole;
                    Player.statMana = Math.Min(Player.statManaMax2, Player.statMana + whole);
                }
            }

            // 韧性：按比例加速负面减益计时（仅白名单中的可减益；不影响装备对敌人的减速）
            if (Stats.TenacityPct > 0f)
            {
                // 每 tick 引擎本身已消耗 1 tick；额外消耗 x/(1-x) 才能使总时长缩短 x%（25% → 每 3 tick 多减 1 tick）。
                float x = Math.Clamp(Stats.TenacityPct / 100f, 0f, 0.75f);
                _tenacityAccum += x / (1f - x);
                while (_tenacityAccum >= 1f)
                {
                    _tenacityAccum -= 1f;
                    ReduceDebuffDurations();
                }
            }
            else
            {
                _tenacityAccum = 0f;
            }

            for (int i = 0; i < _effectOrder.Count; i++)
            {
                EquipmentEffect effect = _effectOrder[i].Effect;
                try
                {
                    effect.PostUpdate(this, Player);
                }
                catch (Exception e)
                {
                    LogEffectError(effect.Id + ".PostUpdate", e);
                }
            }
        }

        private float _manaRegenBuffer;
        private float _tenacityAccum;

        private static readonly int[] TenacityBuffs =
        {
            BuffID.Slow, BuffID.Confused, BuffID.Weak, BuffID.BrokenArmor, BuffID.Bleeding,
            BuffID.Poisoned, BuffID.OnFire, BuffID.Frostburn, BuffID.Chilled, BuffID.Frozen,
            BuffID.Ichor, BuffID.CursedInferno, BuffID.Venom, BuffID.ShadowFlame,
            BuffID.Daybreak, BuffID.BetsysCurse, BuffID.Oiled, BuffID.WitheredArmor,
            BuffID.WitheredWeapon, BuffID.Webbed, BuffID.Electrified,
        };

        private void ReduceDebuffDurations()
        {
            int[] types = Player.buffType;
            int[] times = Player.buffTime;
            if (types == null || times == null) return;
            int len = Math.Min(types.Length, times.Length);
            for (int t = 0; t < TenacityBuffs.Length; t++)
            {
                int buff = TenacityBuffs[t];
                for (int i = 0; i < len; i++)
                {
                    if (types[i] == buff && times[i] > 0)
                        times[i] = Math.Max(0, times[i] - 1);
                }
            }
        }

        public override void ProcessTriggers(Terraria.GameInput.TriggersSet triggersSet)
        {
            if (Main.myPlayer != Player.whoAmI) return;
            if (EquipmentKeybinds.ActiveKey == null) return;
            if (EquipmentKeybinds.ActiveKey.JustPressed)
                TryUseFirstReadyActive();
        }

        /// <summary>按槽位顺序触发第一件冷却就绪的主动装备；返回是否触发。</summary>
        public bool TryUseFirstReadyActive()
        {
            if (Player == null || Player.dead || Player.CCed) return false;
            Vector2 mouse = Main.MouseWorld;
            for (int i = 0; i < _effectOrder.Count; i++)
            {
                (EquipmentDef def, EquipmentEffect effect) = _effectOrder[i];
                if (!effect.HasActive) continue;
                string cdKey = "cd:" + effect.Id;
                if (_timers.TryGetValue(cdKey, out int cd) && cd > 0) continue;
                bool canUse;
                try
                {
                    canUse = effect.CanUseActive(this, Player);
                }
                catch (Exception e)
                {
                    LogEffectError(effect.Id + ".CanUseActive", e);
                    continue;
                }
                if (!canUse) continue;

                try
                {
                    effect.UseActive(this, Player, mouse);
                }
                catch (Exception e)
                {
                    LogEffectError(effect.Id + ".UseActive", e);
                    continue;
                }

                int max = GetActiveCooldownMax(def);
                if (max > 0) _timers[cdKey] = max;
                return true;
            }
            return false;
        }

        // ---------- 装备扫描 / 属性 ----------

        private void RefreshEquipment()
        {
            ActiveDefs.Clear();
            IgnoredDefs.Clear();
            _activeIds.Clear();
            _activeEffects.Clear();
            _effectOrder.Clear();

            bool bootsTaken = false;
            bool prismaticTaken = false;

            for (int i = FirstAccessorySlot; i <= LastAccessorySlot; i++)
            {
                Item item = Player.armor[i];
                if (item == null || item.IsAir) continue;
                EquipmentDef def = EquipmentCatalog.GetByItemType(item.type);
                if (def == null) continue;

                // 同名唯一：先装备的生效
                if (_activeIds.Contains(def.Id))
                {
                    IgnoredDefs.Add(def);
                    continue;
                }
                // 靴子唯一
                if (def.Kind == EquipmentKind.Boots && bootsTaken)
                {
                    IgnoredDefs.Add(def);
                    continue;
                }
                // 棱彩唯一
                if (def.Kind == EquipmentKind.Prismatic && prismaticTaken)
                {
                    IgnoredDefs.Add(def);
                    continue;
                }

                _activeIds.Add(def.Id);
                ActiveDefs.Add(def);
                if (def.Kind == EquipmentKind.Boots) bootsTaken = true;
                if (def.Kind == EquipmentKind.Prismatic) prismaticTaken = true;

                if (!string.IsNullOrEmpty(def.Passive))
                {
                    EquipmentEffect effect = EquipmentEffectRegistry.Get(def.Passive);
                    if (effect != null)
                    {
                        _activeEffects[def.Passive] = effect;
                        _effectOrder.Add((def, effect));
                    }
                    else
                    {
                        LogEffectError("missing effect " + def.Passive, new InvalidOperationException("EquipmentEffect not found"));
                    }
                }
            }

            Stats = EquipmentStatSystem.Aggregate(ActiveDefs, Profile);
            // 让 HUD / 其他系统可即时读取（EquipmentPlayer.Stats 是唯一来源）
        }

        private void ApplyNativeStats()
        {
            EquipmentStatBlock s = Stats;
            if (s == null) return;

            if (s.MaxLife != 0)
            {
                Player.statLifeMax2 += s.MaxLife;
                // 增加最大生命时同步补一点当前生命，避免刚装备时血量比例骤降（与原版装备一致的行为）
                if (Player.statLife > 0 && Player.statLifeMax2 > 0)
                    Player.statLife = Math.Min(Player.statLife, Player.statLifeMax2);
            }
            if (s.Mana != 0)
                Player.statManaMax2 += s.Mana;
            if (s.Defense != 0)
                Player.statDefense += s.Defense;
            if (s.AttackSpeedPhysical != 0f)
            {
                Player.GetAttackSpeed(DamageClass.Melee) += s.AttackSpeedPhysical;
                Player.GetAttackSpeed(DamageClass.Ranged) += s.AttackSpeedPhysical;
            }
            if (s.AttackSpeedMagic != 0f)
                Player.GetAttackSpeed(DamageClass.Magic) += s.AttackSpeedMagic;
            if (s.CritChancePct != 0f)
                Player.GetCritChance(DamageClass.Generic) += (int)MathF.Round(s.CritChancePct);
            if (s.MoveSpeed != 0f)
                Player.moveSpeed += s.MoveSpeed;
        }

        // ---------- 武器命中链 ----------

        public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone)
        {
            HandleWeaponHit(item, null, target, hit, damageDone, false);
        }

        public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
        {
            if (proj == null) return;
            // 装备自身 proc 弹幕不触发装备命中效果
            if (proj.ModProjectile is EquipmentProjectile) return;
            if (proj.GetGlobalProjectile<EquipmentGlobalProjectile>().IsEquipmentProc) return;
            // 增幅器飞弹命中不触发装备命中效果
            if (EquipmentGlobalProjectile.IsAugmentMissile(proj)) return;
            // 召唤物命中默认不叠层/不触发命中被动（避免鞭子/召唤物无限触发）
            if (proj.DamageType != null && (proj.DamageType.CountsAsClass(DamageClass.Summon) || proj.DamageType.CountsAsClass(DamageClass.SummonMeleeSpeed))) return;
            HandleWeaponHit(null, proj, target, hit, damageDone, true);
        }

        private void HandleWeaponHit(Item item, Projectile proj, NPC target, NPC.HitInfo hit, int damageDone, bool fromProjectile)
        {
            if (EquipmentDamage.IsDealingProc) return;
            if (target == null || !target.active || target.friendly || target.lifeMax <= 5) return;
            // 召唤 / 鞭子类直接命中不触发装备的命中被动（避免高频召唤/鞭子无限叠层；与弹幕守卫一致）
            if (item != null && item.DamageType != null
                && (item.DamageType.CountsAsClass(DamageClass.Summon) || item.DamageType.CountsAsClass(DamageClass.SummonMeleeSpeed)))
                return;

            // 装备吸血：只由武器命中触发，走现有吸血池通道
            if (Stats.VampPct > 0f && damageDone > 0)
            {
                float stolen = damageDone * Stats.VampPct / 100f;
                if (stolen > 0f)
                {
                    try
                    {
                        Player.GetModPlayer<LeechPoolPlayer>().TryConsume(stolen);
                    }
                    catch (Exception e)
                    {
                        LogEffectError("vamp", e);
                    }
                }
            }

            for (int i = 0; i < _effectOrder.Count; i++)
            {
                EquipmentEffect effect = _effectOrder[i].Effect;
                try
                {
                    effect.OnHitNPC(this, target, hit, damageDone, fromProjectile);
                }
                catch (Exception e)
                {
                    LogEffectError(effect.Id + ".OnHitNPC", e);
                }
            }
        }

        public override void ModifyHitNPCWithItem(Item item, NPC target, ref NPC.HitModifiers modifiers)
        {
            if (EquipmentDamage.IsDealingProc) return;
            bool magicalHit = item != null && AdApHelper.IsMagicalDamageClass(item.DamageType);
            ApplyWeaponHitModifiers(target, ref modifiers, false, magicalHit);
        }

        public override void ModifyHitNPCWithProj(Projectile proj, NPC target, ref NPC.HitModifiers modifiers)
        {
            if (EquipmentDamage.IsDealingProc) return;
            if (proj == null) return;
            if (proj.ModProjectile is EquipmentProjectile) return;
            if (proj.GetGlobalProjectile<EquipmentGlobalProjectile>().IsEquipmentProc) return;
            if (EquipmentGlobalProjectile.IsAugmentMissile(proj)) return;
            ApplyWeaponHitModifiers(target, ref modifiers, true, AdApHelper.IsMagicalDamageClass(proj.DamageType));
        }

        private void ApplyWeaponHitModifiers(NPC target, ref NPC.HitModifiers modifiers, bool fromProjectile, bool magicalHit)
        {
            if (EquipmentDamage.IsDealingProc) return;
            if (target == null || !target.active || target.friendly || target.lifeMax <= 5) return;

            // 暴击伤害倍率层（仅在暴击时由引擎应用；非暴击无副作用）
            if (Stats.CritDamageBonus > 0f)
                modifiers.CritDamage += Stats.CritDamageBonus;

            // 护甲穿透 / 法术穿透分开结算：
            // - 物理命中只吃 ArmorPenPct；魔法/召唤命中只吃 MagicPenPct；
            // - Terraria 敌人只有统一防御，对应类型穿透都映射为 ScalingArmorPenetration（不加真实伤害）；
            // - 两类穿透不会同时叠加到同一次命中（AD 装不会给魔法命中加法穿，AP 装不会给物理命中加穿甲）。
            float typePenPct = magicalHit ? Stats.MagicPenPct : Stats.ArmorPenPct;
            if (typePenPct > 0f)
            {
                float cur = modifiers.ScalingArmorPenetration.Value;
                float add = Math.Min(typePenPct / 100f, Math.Max(0f, 1f - cur));
                if (add > 0f) modifiers.ScalingArmorPenetration += add;
            }

            // 目标身上的破甲层数（Black Cleaver 等）：护甲削减只折算到物理命中；魔法命中只由法术穿透处理
            if (!magicalHit)
                EquipmentGlobalNPC.ApplyShredToHit(target, ref modifiers);

            for (int i = 0; i < _effectOrder.Count; i++)
            {
                EquipmentEffect effect = _effectOrder[i].Effect;
                try
                {
                    effect.ModifyHitNPC(this, target, ref modifiers, fromProjectile);
                }
                catch (Exception e)
                {
                    LogEffectError(effect.Id + ".ModifyHitNPC", e);
                }
            }
        }

        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            if (target == null || !target.active || target.friendly || target.lifeMax <= 5) return;
            if (target.life <= 0)
                NotifyEquipmentKill(target, damageDone);
        }

        /// <summary>装备造成的击杀通知（按目标/tick 去重；供 EquipmentDamage 在 proc 击杀后调用）。</summary>
        public void NotifyEquipmentKill(NPC target, int damageDone)
        {
            if (target == null || target.friendly || target.lifeMax <= 5 || target.life > 0) return;
            if (!_killNotifiedSet.Add(target.whoAmI)) return;
            _killNotified.Add(target.whoAmI);
            for (int i = 0; i < _effectOrder.Count; i++)
            {
                EquipmentEffect effect = _effectOrder[i].Effect;
                try
                {
                    effect.OnKill(this, target, damageDone);
                }
                catch (Exception e)
                {
                    LogEffectError(effect.Id + ".OnKill", e);
                }
            }
        }

        // ---------- 受击链 ----------

        public override void ModifyHurt(ref Player.HurtModifiers modifiers)
        {
            for (int i = 0; i < _effectOrder.Count; i++)
            {
                EquipmentEffect effect = _effectOrder[i].Effect;
                try { effect.ModifyHurt(this, ref modifiers); }
                catch (Exception e) { LogEffectError(effect.Id + ".ModifyHurt", e); }
            }
        }

        public override void ModifyHitByNPC(NPC npc, ref Player.HurtModifiers modifiers)
        {
            for (int i = 0; i < _effectOrder.Count; i++)
            {
                EquipmentEffect effect = _effectOrder[i].Effect;
                try { effect.ModifyHitByNPC(this, npc, ref modifiers); }
                catch (Exception e) { LogEffectError(effect.Id + ".ModifyHitByNPC", e); }
            }
        }

        public override void ModifyHitByProjectile(Projectile proj, ref Player.HurtModifiers modifiers)
        {
            for (int i = 0; i < _effectOrder.Count; i++)
            {
                EquipmentEffect effect = _effectOrder[i].Effect;
                try { effect.ModifyHitByProjectile(this, proj, ref modifiers); }
                catch (Exception e) { LogEffectError(effect.Id + ".ModifyHitByProjectile", e); }
            }
        }

        public override void OnHurt(Player.HurtInfo info)
        {
            for (int i = 0; i < _effectOrder.Count; i++)
            {
                EquipmentEffect effect = _effectOrder[i].Effect;
                try { effect.OnHurt(this, info); }
                catch (Exception e) { LogEffectError(effect.Id + ".OnHurt", e); }
            }
        }

        public override void PostHurt(Player.HurtInfo info)
        {
            TicksSinceHurt = 0;
            for (int i = 0; i < _effectOrder.Count; i++)
            {
                EquipmentEffect effect = _effectOrder[i].Effect;
                try { effect.PostHurt(this, info); }
                catch (Exception e) { LogEffectError(effect.Id + ".PostHurt", e); }
            }
        }

        public override void OnHitByNPC(NPC npc, Player.HurtInfo hurtInfo)
        {
            TicksSinceHurt = 0;
            for (int i = 0; i < _effectOrder.Count; i++)
            {
                EquipmentEffect effect = _effectOrder[i].Effect;
                try { effect.OnHitByNPC(this, npc, hurtInfo); }
                catch (Exception e) { LogEffectError(effect.Id + ".OnHitByNPC", e); }
            }
        }

        public override void OnHitByProjectile(Projectile proj, Player.HurtInfo hurtInfo)
        {
            TicksSinceHurt = 0;
            for (int i = 0; i < _effectOrder.Count; i++)
            {
                EquipmentEffect effect = _effectOrder[i].Effect;
                try { effect.OnHitByProjectile(this, proj, hurtInfo); }
                catch (Exception e) { LogEffectError(effect.Id + ".OnHitByProjectile", e); }
            }
        }

        public override bool PreKill(double damage, int hitDirection, bool pvp, ref bool playSound, ref bool genGore, ref PlayerDeathReason damageSource)
        {
            bool allow = true;
            for (int i = 0; i < _effectOrder.Count; i++)
            {
                EquipmentEffect effect = _effectOrder[i].Effect;
                try
                {
                    if (!effect.PreKill(this, damage, hitDirection, pvp, ref playSound, ref genGore, ref damageSource))
                    {
                        allow = false;
                        // 第一件成功阻止死亡的装备生效后不再触发其它死亡保护（避免多个复活/护盾同时消耗）
                        break;
                    }
                }
                catch (Exception e)
                {
                    LogEffectError(effect.Id + ".PreKill", e);
                }
            }
            return allow;
        }

        private bool _deathNotified;

        public override void UpdateDead()
        {
            if (_deathNotified) return;
            _deathNotified = true;
            for (int i = 0; i < _effectOrder.Count; i++)
            {
                EquipmentEffect effect = _effectOrder[i].Effect;
                try { effect.OnDeath(this); }
                catch (Exception e) { LogEffectError(effect.Id + ".OnDeath", e); }
            }
        }

        public override void OnRespawn()
        {
            _deathNotified = false;
            _timers.Clear();
            _tenacityAccum = 0f;
            _manaRegenBuffer = 0f;
            TicksSinceHurt = 0;
            for (int i = 0; i < _effectOrder.Count; i++)
            {
                EquipmentEffect effect = _effectOrder[i].Effect;
                try { effect.OnRespawn(this); }
                catch (Exception e) { LogEffectError(effect.Id + ".OnRespawn", e); }
            }
        }

        // ---------- 存档（只保存少量永久数值；装备本体由饰品栏原版存档保存） ----------

        public override void SaveData(TagCompound tag)
        {
            if (_savedValues.Count == 0) return;
            var keys = new List<string>();
            var vals = new List<float>();
            foreach (KeyValuePair<string, float> kv in _savedValues)
            {
                keys.Add(kv.Key);
                vals.Add(kv.Value);
            }
            tag["equipKeys"] = keys;
            tag["equipVals"] = vals;
        }

        public override void LoadData(TagCompound tag)
        {
            _savedValues.Clear();
            if (tag.ContainsKey("equipKeys") && tag.ContainsKey("equipVals"))
            {
                IList<string> keys = tag.GetList<string>("equipKeys");
                IList<float> vals = tag.GetList<float>("equipVals");
                int n = Math.Min(keys.Count, vals.Count);
                for (int i = 0; i < n; i++)
                    if (!string.IsNullOrEmpty(keys[i]))
                        _savedValues[keys[i]] = vals[i];
            }
        }

        /// <summary>供效果/调试读取当前生效的装备 id 列表。</summary>
        public string DescribeActive()
        {
            if (ActiveDefs.Count == 0) return "(none)";
            var parts = new List<string>();
            foreach (EquipmentDef d in ActiveDefs) parts.Add(d.Id);
            return string.Join(", ", parts);
        }
    }
}
