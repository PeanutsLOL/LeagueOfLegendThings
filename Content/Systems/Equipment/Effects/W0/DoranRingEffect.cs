using Terraria;
using Terraria.ModLoader;

namespace LeagueOfLegendThings.Content.Systems.Equipment.Effects.W0
{
    /// <summary>多兰之戒：击败敌人回复 8 点法力（每秒至多触发一次）。</summary>
    public sealed class DoranRingEffect : EquipmentEffect
    {
        public override string Id => "DoranRing";
        private const int CooldownTicks = 60;
        private const int ManaRestore = 8;

        public override void OnKill(EquipmentPlayer ep, NPC target, int damageDone)
        {
            if (ep.GetCooldown("DoranRing.Kill") > 0) return;
            Player player = ep.Player;
            if (player == null || player.dead) return;
            if (player.statMana >= player.statManaMax2) return;
            int restore = System.Math.Min(ManaRestore, player.statManaMax2 - player.statMana);
            if (restore <= 0) return;
            player.statMana += restore;
            ep.SetCooldown("DoranRing.Kill", CooldownTicks);
        }
    }
}
