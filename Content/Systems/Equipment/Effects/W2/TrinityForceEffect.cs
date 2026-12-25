using Terraria;
using Terraria.ModLoader;

namespace LeagueOfLegendThings.Content.Systems.Equipment.Effects.W2
{
    /// <summary>
    /// 三相之力 · 咒刃：下一次普攻额外造成 60% 武器伤害的物理伤害；触发后进入 1.5 秒冷却。
    /// - 仅武器命中触发：OnHitNPC 只由核心的武器命中链（物品 / 武器弹幕）调用，
    ///   装备 proc、召唤物命中、增幅器飞弹均被核心过滤；
    /// - 额外伤害走 EquipmentDamage.Deal 独立结算（普通物理伤害，受防御减免，不触发其他命中链）；
    /// - Boss 同效；Calamity 下不再额外乘 ProcScale。
    /// </summary>
    public sealed class TrinityForceEffect : EquipmentEffect
    {
        public override string Id => "TrinityForce";

        private const float BonusDamageRatio = 0.60f;
        private const int CooldownTicks = 90; // 1.5s
        private const string CooldownKey = "TrinityForce.Spellblade";

        public override void OnHitNPC(EquipmentPlayer ep, NPC target, NPC.HitInfo hit, int damageDone, bool fromProjectile)
        {
            if (ep == null || target == null) return;
            if (!EquipmentDamage.IsValidTarget(target)) return;
            if (damageDone <= 0) return;
            if (ep.GetCooldown(CooldownKey) > 0) return;

            // “60% 武器伤害”：按当前手持武器的最终面板伤害（含装备/增幅器加成，不含本次命中暴击/防御结算）计算，
            // 避免“本次命中伤害（已暴击/已减防）×60%”被暴击与防御重复放大；极端情况（无手持伤害物品）回退为 damageDone。
            Player player = ep.Player;
            Item held = player?.HeldItem;
            float baseDamage = held != null && !held.IsAir && held.damage > 0
                ? player.GetWeaponDamage(held)
                : damageDone;
            float amount = baseDamage * BonusDamageRatio;
            if (amount <= 0f) return;

            ep.SetCooldown(CooldownKey, CooldownTicks);
            EquipmentDamage.Deal(ep, target, amount, DamageClass.Default);
        }
    }
}
