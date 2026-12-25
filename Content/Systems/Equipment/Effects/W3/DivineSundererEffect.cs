using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace LeagueOfLegendThings.Content.Systems.Equipment.Effects.W3
{
    /// <summary>
    /// 神圣分离者：武器命中触发（内置冷却 1.5 秒 / 90 tick）。
    /// 额外造成目标最大生命 6% 的物理伤害（单次上限 80）；对 Boss 改为 4% 且上限 40
    /// （DealPercentHp：bossFactor = 2/3 使 6%×2/3 = 4%，bossFlatCap = 40）。
    /// 触发时回复自身最大生命 2%（EquipmentDamage.Heal）。装备 proc 不触发本效果。
    /// </summary>
    public sealed class DivineSundererEffect : EquipmentEffect
    {
        public override string Id => "DivineSunderer";

        private const string CooldownKey = "DivineSunderer.CD";
        private const int CooldownTicks = 90;
        private const float TargetMaxLifePct = 0.06f;
        private const float BossFactor = 2f / 3f;
        private const int NormalCap = 80;
        private const int BossCap = 40;
        private const float HealPct = 0.02f;

        public override void OnHitNPC(EquipmentPlayer ep, NPC target, NPC.HitInfo hit, int damageDone, bool fromProjectile)
        {
            if (target == null || !EquipmentDamage.IsValidTarget(target) || target.dontTakeDamage) return;
            if (!ep.CooldownReady(CooldownKey)) return;
            ep.SetCooldown(CooldownKey, CooldownTicks);

            // 普通物理伤害（DamageClass.Default 在本模组分类中视为物理；吃防御减免，不加真实伤害）
            int dealt = EquipmentDamage.DealPercentHp(ep, target, TargetMaxLifePct, DamageClass.Default,
                bossFactor: BossFactor, bossFlatCap: BossCap, absoluteCap: NormalCap);
            EquipmentDamage.Heal(ep, ep.Player.statLifeMax2 * HealPct);

            if (dealt > 0)
            {
                for (int i = 0; i < 6; i++)
                {
                    Vector2 off = Main.rand.NextVector2Circular(target.width * 0.35f, target.height * 0.35f);
                    Dust d = Dust.NewDustPerfect(target.Center + off, DustID.GoldFlame, Main.rand.NextVector2Circular(2.5f, 2.5f), 100, default, 1.0f);
                    d.noGravity = true;
                }
            }
        }
    }
}
