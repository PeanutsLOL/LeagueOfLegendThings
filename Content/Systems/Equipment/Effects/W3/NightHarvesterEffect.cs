using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace LeagueOfLegendThings.Content.Systems.Equipment.Effects.W3
{
    /// <summary>
    /// 暗夜收割者：你的武器或弹幕命中敌人时，以目标为中心 140 像素爆发：
    /// 对范围内敌人造成 90 + 其最大生命 12% 的魔法伤害（百分比部分单次上限 60；Boss 上限 30），
    /// 同时自身移速 +15% 持续 2 秒；对同一目标内置冷却 6 秒。
    /// 召唤物与鞭子不触发；爆发伤害走 EquipmentDamage.Deal，不会再次触发命中效果。
    /// </summary>
    public sealed class NightHarvesterEffect : EquipmentEffect
    {
        public override string Id => "NightHarvester";

        private const string StateKey = "NightHarvester.Targets";
        private const string MoveSpeedTimerKey = "NightHarvester.MoveSpeed";
        private const float BurstRadius = 140f;
        private const float BaseDamage = 90f;
        private const float PctMaxLife = 0.12f;
        private const int NormalPctCap = 60;
        private const int BossPctCap = 30;
        private const int TargetCooldownTicks = 6 * 60;
        private const int MoveSpeedTicks = 2 * 60;
        private const float MoveSpeedBonus = 0.15f;

        private sealed class TargetCd
        {
            public int NpcType;
            public int Ticks;
        }

        private sealed class HarvestState
        {
            public readonly Dictionary<int, TargetCd> Cooldowns = new();
            public readonly List<int> Expired = new();
        }

        public override void UpdateEquips(EquipmentPlayer ep, Player player)
        {
            if (ep.GetTimer(MoveSpeedTimerKey) > 0)
            {
                float move = ep.ReserveMoveSpeedRoom(MoveSpeedBonus);
                if (move > 0f) player.moveSpeed += move;
            }
        }

        public override void OnHitNPC(EquipmentPlayer ep, NPC target, NPC.HitInfo hit, int damageDone, bool fromProjectile)
        {
            if (target == null || !EquipmentDamage.IsValidTarget(target)) return;
            DamageClass dt = hit.DamageType;
            // 召唤物与鞭子不触发
            if (dt != null && (dt.CountsAsClass(DamageClass.Summon) || dt.CountsAsClass(DamageClass.SummonMeleeSpeed))) return;

            HarvestState state = ep.GetState<HarvestState>(StateKey);
            if (state.Cooldowns.TryGetValue(target.whoAmI, out TargetCd cd) && cd.NpcType == target.type && cd.Ticks > 0) return;
            if (cd != null)
            {
                cd.NpcType = target.type;
                cd.Ticks = TargetCooldownTicks;
            }
            else
            {
                state.Cooldowns[target.whoAmI] = new TargetCd { NpcType = target.type, Ticks = TargetCooldownTicks };
            }

            Vector2 center = target.Center;
            float basePart = BaseDamage * ep.Profile.ProcScale;
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC victim = Main.npc[i];
                if (!EquipmentDamage.IsValidTarget(victim) || victim.dontTakeDamage) continue;
                if (Vector2.Distance(victim.Center, center) > BurstRadius + victim.width * 0.25f) continue;
                // 12% 最大生命；普通上限 60；Boss 同样 12% 但上限 30（bossFactor=1, bossFlatCap=30）
                float pctPart = EquipmentDamage.ComputePercentHpAmount(ep, victim, PctMaxLife, 1f, BossPctCap, NormalPctCap);
                EquipmentDamage.Deal(ep, victim, basePart + pctPart, DamageClass.Magic);
            }

            ep.SetTimer(MoveSpeedTimerKey, MoveSpeedTicks);

            // 暗紫爆发视觉
            for (int i = 0; i < 24; i++)
            {
                float angle = MathHelper.TwoPi * i / 24f;
                Vector2 offset = new Vector2(1f, 0f).RotatedBy(angle) * BurstRadius;
                Dust d = Dust.NewDustPerfect(center + offset * 0.6f, DustID.Enchanted_Pink, offset * 0.07f, 100, default, 1.1f);
                d.noGravity = true;
            }
        }

        public override void PostUpdate(EquipmentPlayer ep, Player player)
        {
            HarvestState state = ep.GetState<HarvestState>(StateKey);
            if (state.Cooldowns.Count == 0) return;
            state.Expired.Clear();
            foreach (KeyValuePair<int, TargetCd> kv in state.Cooldowns)
            {
                kv.Value.Ticks--;
                if (kv.Value.Ticks <= 0) state.Expired.Add(kv.Key);
            }
            for (int i = 0; i < state.Expired.Count; i++) state.Cooldowns.Remove(state.Expired[i]);
            state.Expired.Clear();
        }

        public override void OnDeath(EquipmentPlayer ep)
        {
            ep.RemoveState(StateKey);
            ep.ClearTimer(MoveSpeedTimerKey);
        }

        public override void OnRespawn(EquipmentPlayer ep)
        {
            ep.RemoveState(StateKey);
            ep.ClearTimer(MoveSpeedTimerKey);
        }
    }
}
