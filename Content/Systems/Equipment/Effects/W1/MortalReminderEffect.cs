using Terraria;

namespace LeagueOfLegendThings.Content.Systems.Equipment.Effects.W1
{
    /// <summary>
    /// 凡性的提醒：物理伤害命中施加 40% 重伤，持续 3 秒。
    /// 非 Boss 目标的生命回复降低 40%；对 Boss 完全抑制其自然再生（由 EquipmentGlobalNPC 处理）。
    /// 护甲穿透由 local.armorPenPct 经核心注入（仅物理命中生效），本效果不重复加穿透。
    /// </summary>
    public sealed class MortalReminderEffect : EquipmentEffect
    {
        public override string Id => "MortalReminder";

        private const float GrievousPercent = 40f;
        private const int GrievousTicks = 180; // 3s

        public override void OnHitNPC(EquipmentPlayer ep, NPC target, NPC.HitInfo hit, int damageDone, bool fromProjectile)
        {
            if (!W1HitTypes.IsPhysical(hit)) return;
            EquipmentGlobalNPC.ApplyGrievous(target, GrievousTicks, GrievousPercent);
        }
    }
}
