using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace LeagueOfLegendThings.Content.Systems.Equipment
{
    /// <summary>
    /// 装备被动/主动效果基类。每种效果一个无状态单例（按 Id 注册），
    /// 所有 per-player / per-target 状态必须存放在 <see cref="EquipmentPlayer"/> 或
    /// <see cref="EquipmentGlobalNPC"/> 里，不能放在 effect 实例字段中（多人共享实例）。
    /// 继承类放在 Content/Systems/Equipment/Effects/ 下，注册由反射自动完成（Id == 物品 id）。
    /// </summary>
    public abstract class EquipmentEffect
    {
        /// <summary>效果 id，必须等于所属装备的 EquipmentDef.Id / Passive。</summary>
        public abstract string Id { get; }

        /// <summary>
        /// 装备 AP 总值乘区（如灭世者的死亡之帽 ×1.30）：在聚合所有装备 AP 后相乘，再受装备层 AP 上限约束。
        /// 只影响装备提供的 AP，不影响武器基础 AP 或增幅器/符文加成；默认 1。
        /// </summary>
        public virtual float ApTotalMultiplier => 1f;

        // ---------- 主动 ----------
        /// <summary>主动基础冷却（tick，60 = 1 秒）；0 表示被动装。</summary>
        public virtual int ActiveCooldownTicks => 0;

        public virtual bool HasActive => ActiveCooldownTicks > 0;

        /// <summary>主动额外可用性判断（死亡/受控/已冷却由 EquipmentPlayer 统一处理）。</summary>
        public virtual bool CanUseActive(EquipmentPlayer ep, Player player) => true;

        /// <summary>释放主动。调用时已通过冷却/死亡/受控检查；释放成功后 EquipmentPlayer 写入冷却。</summary>
        public virtual void UseActive(EquipmentPlayer ep, Player player, Vector2 mouseWorld) { }

        // ---------- 每帧（装备时） ----------
        /// <summary>在 EquipmentPlayer.UpdateEquips 中、原生属性（防御/生命/攻速/暴击/移速）已注入后调用。</summary>
        public virtual void UpdateEquips(EquipmentPlayer ep, Player player) { }

        /// <summary>每 tick 在 EquipmentPlayer.PostUpdate 中调用（计时器/DoT/回复等）。</summary>
        public virtual void PostUpdate(EquipmentPlayer ep, Player player) { }

        // ---------- 武器命中链 ----------
        /// <summary>武器命中（物品或弹幕）时调用。装备 proc 造成的伤害不会进入这里。</summary>
        public virtual void OnHitNPC(EquipmentPlayer ep, NPC target, NPC.HitInfo hit, int damageDone, bool fromProjectile) { }

        /// <summary>玩家造成的击杀（含装备 proc）时调用；同一目标每 tick 至多一次。</summary>
        public virtual void OnKill(EquipmentPlayer ep, NPC target, int damageDone) { }

        /// <summary>武器命中前修改 HitModifiers（伤害倍率、暴击倍率、穿透等）。</summary>
        public virtual void ModifyHitNPC(EquipmentPlayer ep, NPC target, ref NPC.HitModifiers modifiers, bool fromProjectile) { }

        // ---------- 受击链 ----------
        /// <summary>受到任意伤害时修改 HurtModifiers（减伤/护盾吸收/免疫等）。</summary>
        public virtual void ModifyHurt(EquipmentPlayer ep, ref Player.HurtModifiers modifiers) { }

        /// <summary>受到 NPC 直接伤害（接触/近战）时修改 HurtModifiers。</summary>
        public virtual void ModifyHitByNPC(EquipmentPlayer ep, NPC npc, ref Player.HurtModifiers modifiers) { }

        /// <summary>受到弹幕伤害时修改 HurtModifiers。</summary>
        public virtual void ModifyHitByProjectile(EquipmentPlayer ep, Projectile proj, ref Player.HurtModifiers modifiers) { }

        /// <summary>实际受到伤害（伤害结算后、扣血前）触发。</summary>
        public virtual void OnHurt(EquipmentPlayer ep, Player.HurtInfo info) { }

        /// <summary>实际受到伤害后触发（可用于反伤、叠层、护盾触发等）。</summary>
        public virtual void PostHurt(EquipmentPlayer ep, Player.HurtInfo info) { }

        /// <summary>受到 NPC 直接伤害后触发（反伤用）。</summary>
        public virtual void OnHitByNPC(EquipmentPlayer ep, NPC npc, Player.HurtInfo info) { }

        /// <summary>受到弹幕伤害后触发。</summary>
        public virtual void OnHitByProjectile(EquipmentPlayer ep, Projectile proj, Player.HurtInfo info) { }

        // ---------- 死亡 / 复活 ----------
        /// <summary>致命伤前：返回 false 取消本次死亡（守护天使等）。</summary>
        public virtual bool PreKill(EquipmentPlayer ep, double damage, int hitDirection, bool pvp, ref bool playSound, ref bool genGore, ref PlayerDeathReason damageSource) => true;

        /// <summary>复活后调用（EquipmentPlayer 已清空临时计时器/冷却）。</summary>
        public virtual void OnRespawn(EquipmentPlayer ep) { }

        /// <summary>死亡处理（UpdateDead 中调用，用于清理临时层数等）。</summary>
        public virtual void OnDeath(EquipmentPlayer ep) { }
    }
}
