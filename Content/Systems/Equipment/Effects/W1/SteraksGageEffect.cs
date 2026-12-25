using System;
using Terraria;
using Terraria.ModLoader;

namespace LeagueOfLegendThings.Content.Systems.Equipment.Effects.W1
{
    /// <summary>
    /// 斯特拉克的挑战护手：生命值降至 40% 以下时，获得可吸收 20% 最大生命值伤害的护盾，
    /// 持续 5 秒（60 秒冷却）；护盾量吃治疗与护盾强度 / Calamity 护盾缩放。
    /// </summary>
    public sealed class SteraksGageEffect : EquipmentEffect
    {
        public override string Id => "SteraksGage";

        private const string ShieldKey = "SteraksGage.Shield";
        private const string ShieldTimeKey = "SteraksGage.ShieldTime";
        private const string CooldownKey = "SteraksGage.Cooldown";
        private const float ThresholdPct = 0.40f;
        private const float ShieldPct = 0.20f;
        private const int ShieldDurationTicks = 5 * 60;
        private const int CooldownTicks = 60 * 60;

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
