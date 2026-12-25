using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace LeagueOfLegendThings.Content.Systems.Equipment.Effects.W2
{
    /// <summary>
    /// 冰霜之心 · 冰霜光环：12 格（192 像素）内的敌人移动速度降低 20%，且其攻击造成的伤害降低 12%；
    /// Boss：移速 -10%、攻击伤害 -6%（ApplySlow / ApplyChill 的 bossMultiplier 0.5）。
    /// 每 15 tick 扫描一次并重新施加 30 tick 的效果：离开光环后最多 0.5 秒自然消退；
    /// 减速与攻击迟滞在 EquipmentGlobalNPC 中均取最高值，不叠加。
    /// </summary>
    public sealed class FrozenHeartEffect : EquipmentEffect
    {
        public override string Id => "FrozenHeart";

        private const int ScanIntervalTicks = 15;
        private const int EffectDurationTicks = 30; // 0.5s
        private const float RadiusPixels = 12f * 16f; // 12 tiles = 192 px
        private const float RadiusSquared = RadiusPixels * RadiusPixels;
        private const float SlowPercent = 0.20f;
        private const float ChillPercent = 0.12f;
        private const float BossMultiplier = 0.5f;
        private const string StateKey = "FrozenHeart.State";

        private sealed class AuraState
        {
            public int ScanTimer;
        }

        public override void PostUpdate(EquipmentPlayer ep, Player player)
        {
            if (ep == null || player == null || player.dead) return;

            AuraState state = ep.GetState<AuraState>(StateKey);
            if (state.ScanTimer > 0)
            {
                state.ScanTimer--;
                if (state.ScanTimer > 0) return;
            }

            state.ScanTimer = ScanIntervalTicks;
            ApplyAura(player);
        }

        public override void OnDeath(EquipmentPlayer ep)
        {
            if (ep != null) ep.RemoveState(StateKey);
        }

        public override void OnRespawn(EquipmentPlayer ep)
        {
            if (ep != null) ep.RemoveState(StateKey);
        }

        private static void ApplyAura(Player player)
        {
            Vector2 center = player.Center;
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!EquipmentDamage.IsValidTarget(npc)) continue;
                if (Vector2.DistanceSquared(npc.Center, center) > RadiusSquared) continue;

                EquipmentGlobalNPC.ApplySlow(npc, SlowPercent, EffectDurationTicks, BossMultiplier);
                EquipmentGlobalNPC.ApplyChill(npc, ChillPercent, EffectDurationTicks, BossMultiplier);
            }
        }
    }
}
