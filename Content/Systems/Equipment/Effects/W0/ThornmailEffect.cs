using System;
using Terraria;
using Terraria.ModLoader;

namespace LeagueOfLegendThings.Content.Systems.Equipment.Effects.W0
{
    /// <summary>
    /// 荆棘之甲：受到直接接触/近战伤害时，向攻击者反弹 25% 所受伤害 + 8 的物理伤害。
    /// 单次上限 60（Boss 30）；Calamity profile 下固定值按 ProcScale(1.4) 放大。
    /// </summary>
    public sealed class ThornmailEffect : EquipmentEffect
    {
        public override string Id => "Thornmail";

        public override void OnHitByNPC(EquipmentPlayer ep, NPC npc, Player.HurtInfo info)
        {
            if (npc == null || !npc.active || npc.friendly || npc.lifeMax <= 5 || npc.life <= 0) return;
            int taken = info.Damage;
            if (taken <= 0) return;

            float scale = ep.Profile.ProcScale;
            float raw = taken * 0.25f + 8f * scale;
            bool boss = EquipmentDamage.IsBoss(npc);
            float cap = (boss ? 30f : 60f) * scale;
            float amount = Math.Min(raw, cap);
            if (amount <= 0f) return;

            EquipmentDamage.Deal(ep, npc, amount, DamageClass.Melee);
        }
    }
}
