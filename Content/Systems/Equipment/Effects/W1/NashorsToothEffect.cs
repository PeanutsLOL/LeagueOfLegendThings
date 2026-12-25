using Terraria;
using Terraria.ModLoader;
using LeagueOfLegendThings.Content.Systems;

namespace LeagueOfLegendThings.Content.Systems.Equipment.Effects.W1
{
    /// <summary>
    /// 纳什之牙：武器命中额外造成 12 + 15% 法术强度的魔法伤害（普通魔法伤害，受防御减免）。
    /// “法术强度”取 AdApHelper.GetAp(player)（直接 AD/AP 改版后 = 0.4×武器原始面板 + 0.6×装备 AP 合计，受 Rabadon 乘区影响）。
    /// 基础 12 点吃 Calamity ProcScale（Vanilla ×1.0，Calamity ×1.4）。
    /// </summary>
    public sealed class NashorsToothEffect : EquipmentEffect
    {
        public override string Id => "NashorsTooth";

        private const float BaseDamage = 12f;
        private const float ApRatio = 0.15f;

        public override void OnHitNPC(EquipmentPlayer ep, NPC target, NPC.HitInfo hit, int damageDone, bool fromProjectile)
        {
            Player player = ep.Player;
            if (player == null) return;
            int ap = AdApHelper.GetAp(player);
            float amount = EquipmentDamage.ScaleProc(ep, BaseDamage) + ApRatio * ap;
            if (amount <= 0f) return;
            EquipmentDamage.Deal(ep, target, amount, DamageClass.Magic);
        }
    }
}
