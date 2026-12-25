using Terraria;
using Terraria.ModLoader;

namespace LeagueOfLegendThings.Content.Systems.Equipment.Effects.W0
{
    /// <summary>铁板靴：受到的直接接触与近战（NPC 直接）伤害降低 8%。</summary>
    public sealed class PlatedSteelcapsEffect : EquipmentEffect
    {
        public override string Id => "PlatedSteelcaps";

        public override void ModifyHitByNPC(EquipmentPlayer ep, NPC npc, ref Player.HurtModifiers modifiers)
        {
            modifiers.FinalDamage *= 0.92f;
        }
    }
}
