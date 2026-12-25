using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace LeagueOfLegendThings.Content.Systems.Equipment.Effects.W3
{
    /// <summary>
    /// 渴血战斧：主动 F（冷却 20 秒）挥砍周围 220 像素内敌人，
    /// 造成 100 + 自身最大生命 12% 的物理伤害；每命中一个敌人回复自身最大生命 4%，
    /// 单次施放最多计入 3 个敌人（即最多 12%）；回复走 EquipmentDamage.Heal。
    /// </summary>
    public sealed class GoredrinkerEffect : EquipmentEffect
    {
        public override string Id => "Goredrinker";
        public override int ActiveCooldownTicks => 20 * 60;

        private const float Radius = 220f;
        private const float BaseDamage = 100f;
        private const float OwnMaxLifePct = 0.12f;
        private const float HealPctPerHit = 0.04f;
        private const int MaxHealHits = 3;

        public override void UseActive(EquipmentPlayer ep, Player player, Vector2 mouseWorld)
        {
            Vector2 center = player.Center;
            float baseAmount = BaseDamage + player.statLifeMax2 * OwnMaxLifePct;
            float amount = baseAmount * ep.Profile.ProcScale;
            int hits = 0;

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!EquipmentDamage.IsValidTarget(npc) || npc.dontTakeDamage) continue;
                if (Vector2.Distance(npc.Center, center) > Radius + npc.width * 0.25f) continue;
                // 普通物理伤害（DamageClass.Default 在本模组分类中视为物理；吃防御减免，不加真实伤害）
                int dealt = EquipmentDamage.Deal(ep, npc, amount, DamageClass.Default, knockback: 2f);
                if (dealt <= 0) continue;
                hits++;
                for (int k = 0; k < 5; k++)
                {
                    Vector2 off = Main.rand.NextVector2Circular(npc.width * 0.4f, npc.height * 0.4f);
                    Vector2 v = Main.rand.NextVector2Circular(3.2f, 3.2f);
                    Dust d = Dust.NewDustPerfect(npc.Center + off, DustID.RedTorch, v, 100, default, 1.0f);
                    d.noGravity = true;
                }
            }

            if (hits > 0)
            {
                int counted = Math.Min(hits, MaxHealHits);
                EquipmentDamage.Heal(ep, player.statLifeMax2 * HealPctPerHit * counted);
            }

            // 挥砍光环视觉
            for (int i = 0; i < 36; i++)
            {
                float angle = MathHelper.TwoPi * i / 36f;
                Vector2 offset = new Vector2(1f, 0f).RotatedBy(angle) * Radius;
                Dust d = Dust.NewDustPerfect(center + offset, DustID.RedTorch, offset * 0.05f, 100, default, 1.1f);
                d.noGravity = true;
            }
        }
    }
}
