using System;
using Terraria;
using Terraria.ModLoader;

namespace LeagueOfLegendThings.Content.Systems.Equipment.Effects.W1
{
    /// <summary>W1 低血护盾的剩余吸收量（每个护盾来源各自一份，存放在 EquipmentPlayer 的 state 中）。</summary>
    internal sealed class W1ShieldState
    {
        public int Amount;
    }

    /// <summary>本次受击还可被护盾吸收的伤害（由 ModifyHurtInfo 在扣血前写入）。</summary>
    internal sealed class W1ShieldHitState
    {
        public int Remaining;
    }

    /// <summary>
    /// W1 护盾吸收的共享实现（玛莫提乌斯之噬 / 斯特拉克的挑战护手）。
    /// 在 ModifyHurt 中通过 ModifyHurtInfo 登记本次伤害；在 OnHurt（扣血前）把吸收量补回生命，
    /// 因此最终生命损失 = 伤害 − 护盾吸收量，吸收量耗尽即“护盾被打破”。
    /// 多个护盾共享本次剩余伤害（Remaining），不会对同一伤害重复吸收。
    /// </summary>
    internal static class W1Shield
    {
        public const string HitKey = "W1.ShieldHit";

        public static void BeginHit(EquipmentPlayer ep, ref Player.HurtModifiers modifiers)
        {
            modifiers.ModifyHurtInfo += (ref Player.HurtInfo info) =>
            {
                ep.GetState<W1ShieldHitState>(HitKey).Remaining = info.Damage;
            };
        }

        public static void Absorb(EquipmentPlayer ep, W1ShieldState shield, Player player)
        {
            if (ep == null || shield == null || player == null || player.dead || shield.Amount <= 0) return;
            W1ShieldHitState hit = ep.GetState<W1ShieldHitState>(HitKey);
            if (hit.Remaining <= 0) return;
            int absorb = Math.Min(shield.Amount, hit.Remaining);
            if (absorb <= 0) return;
            shield.Amount -= absorb;
            hit.Remaining -= absorb;
            player.statLife += absorb; // OnHurt 在扣血前调用：补回吸收量，等效于护盾吸收
        }

        public static void Clear(EquipmentPlayer ep, string stateKey)
        {
            if (ep == null || string.IsNullOrEmpty(stateKey)) return;
            ep.GetState<W1ShieldState>(stateKey).Amount = 0;
            ep.GetState<W1ShieldHitState>(HitKey).Remaining = 0;
        }
    }
}
