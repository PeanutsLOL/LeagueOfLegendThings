using System;
using Terraria;
using Terraria.ModLoader;

namespace LeagueOfLegendThings.Content.Systems.Equipment.Effects.W1
{
    /// <summary>
    /// 玛莫提乌斯之噬：生命值降至 35% 以下时，获得可吸收 15% 最大生命值伤害的护盾，
    /// 持续 5 秒（45 秒冷却）；护盾量吃治疗与护盾强度 / Calamity 护盾缩放。
    /// </summary>
    public sealed class MawOfMalmortiusEffect : EquipmentEffect
    {
        public override string Id => "MawOfMalmortius";

        private const string ShieldKey = "MawOfMalmortius.Shield";
        private const string ShieldTimeKey = "MawOfMalmortius.ShieldTime";
        private const string CooldownKey = "MawOfMalmortius.Cooldown";
        private const float ThresholdPct = 0.35f;
        private const float ShieldPct = 0.15f;
        private const int ShieldDurationTicks = 5 * 60;
        private const int CooldownTicks = 45 * 60;

        public override void PostUpdate(EquipmentPlayer ep, Player player)
        {
            if (player == null || player.dead) return;
            W1ShieldState shield = ep.GetState<W1ShieldState>(ShieldKey);
            if (ep.GetTimer(ShieldTimeKey) > 0) return;
            shield.Amount = 0;
            if (ep.GetTimer(CooldownKey) > 0) return;
            if (player.statLifeMax2 <= 0 || player.statLife >= player.statLifeMax2 * ThresholdPct) return;

            int amount = (int)MathF.Round(EquipmentDamage.ScaleShield(ep, player.statLifeMax2 * ShieldPct));
            if (amount <= 0) return;
            shield.Amount = amount;
            ep.SetTimer(ShieldTimeKey, ShieldDurationTicks);
            ep.SetTimer(CooldownKey, CooldownTicks);
        }

        public override void ModifyHurt(EquipmentPlayer ep, ref Player.HurtModifiers modifiers)
        {
            W1ShieldState shield = ep.GetState<W1ShieldState>(ShieldKey);
            if (shield.Amount > 0 && ep.GetTimer(ShieldTimeKey) > 0)
                W1Shield.BeginHit(ep, ref modifiers);
        }

        public override void OnHurt(EquipmentPlayer ep, Player.HurtInfo info)
        {
            if (ep.GetTimer(ShieldTimeKey) <= 0) return;
            W1Shield.Absorb(ep, ep.GetState<W1ShieldState>(ShieldKey), ep.Player);
        }

        public override void OnDeath(EquipmentPlayer ep) => W1Shield.Clear(ep, ShieldKey);

        public override void OnRespawn(EquipmentPlayer ep) => W1Shield.Clear(ep, ShieldKey);
    }
}
