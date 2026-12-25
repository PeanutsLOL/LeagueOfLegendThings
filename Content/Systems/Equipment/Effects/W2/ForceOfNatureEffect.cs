using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace LeagueOfLegendThings.Content.Systems.Equipment.Effects.W2
{
    /// <summary>
    /// 自然之力 · 坚定：
    /// - 受到“魔法/元素伤害”时获得 1 层（每 0.5 秒至多 1 层），最多 5 层；每层使受到的所有伤害降低 3%（最高 15%）。
    /// - 8 秒未受到魔法/元素伤害后清空全部层数（物理伤害不刷新该 8 秒窗口）；死亡/离开世界清空。
    /// 魔法/元素判定（沿用 lead 确认口径）：
    /// - 弹幕命中：该弹幕的伤害类型不是近战/远程/投掷（敌方弹幕默认 Default/Generic，视为法术/元素弹幕）；
    /// - 任意命中（含 NPC 接触/近战）：命中后玩家身上带有元素类减益（灼烧/霜火/冰冻/中毒/诅咒/暗影烈焰/神圣/电击/腐蚀等）。
    /// 通过 OnHitByProjectile / OnHitByNPC 在实际受伤后叠层；info.Damage &gt; 0 才计入；最后一层由 ModifyHurt 在结算前读取。
    /// </summary>
    public sealed class ForceOfNatureEffect : EquipmentEffect
    {
        public override string Id => "ForceOfNature";

        private const int MaxStacks = 5;
        private const int StackIcdTicks = 30;   // 0.5s
        private const int ResetTicks = 480;     // 8s
        private const float DamageReductionPerStack = 0.03f;

        private const string StateKey = "ForceOfNature.State";
        private const string StackIcdKey = "ForceOfNature.StackIcd";
        private const string ResetKey = "ForceOfNature.Reset";

        // 元素类减益：命中后玩家带有其一即视为受到元素伤害。
        private static readonly int[] ElementalDebuffs =
        {
            BuffID.OnFire, BuffID.Frostburn, BuffID.Chilled, BuffID.Frozen,
            BuffID.Poisoned, BuffID.Venom, BuffID.CursedInferno,
            BuffID.ShadowFlame, BuffID.Daybreak, BuffID.BetsysCurse, BuffID.Oiled,
            BuffID.Electrified, BuffID.Ichor, BuffID.WitheredArmor, BuffID.WitheredWeapon,
        };

        private sealed class SteadfastState
        {
            public int Stacks;
        }

        public override void ModifyHurt(EquipmentPlayer ep, ref Player.HurtModifiers modifiers)
        {
            if (ep == null) return;
            int stacks = ep.GetState<SteadfastState>(StateKey).Stacks;
            if (stacks <= 0) return;
            if (stacks > MaxStacks) stacks = MaxStacks;
            modifiers.FinalDamage *= 1f - DamageReductionPerStack * stacks;
        }

        public override void OnHitByProjectile(EquipmentPlayer ep, Projectile proj, Player.HurtInfo info)
        {
            if (ep == null || ep.Player == null || ep.Player.dead) return;
            if (info.Damage <= 0) return;

            if (IsNonPhysicalProjectile(proj) || HasElementalDebuff(ep.Player))
                GainStack(ep);
        }

        public override void OnHitByNPC(EquipmentPlayer ep, NPC npc, Player.HurtInfo info)
        {
            if (ep == null || ep.Player == null || ep.Player.dead) return;
            if (info.Damage <= 0) return;

            // 接触/近战默认物理；只有命中后附带元素类减益时才视为元素伤害。
            if (HasElementalDebuff(ep.Player))
                GainStack(ep);
        }

        public override void PostUpdate(EquipmentPlayer ep, Player player)
        {
            if (ep == null) return;
            SteadfastState state = ep.GetState<SteadfastState>(StateKey);
            if (state.Stacks <= 0) return;

            // 8 秒窗口只被魔法/元素伤害刷新；核心已在本 tick 的 PostUpdate 中先推进计时器。
            if (ep.GetTimer(ResetKey) <= 0)
            {
                state.Stacks = 0;
                ep.ClearTimer(StackIcdKey);
            }
        }

        public override void OnDeath(EquipmentPlayer ep)
        {
            Clear(ep);
        }

        public override void OnRespawn(EquipmentPlayer ep)
        {
            Clear(ep);
        }

        private static void GainStack(EquipmentPlayer ep)
        {
            // 任何魔法/元素命中都刷新 8 秒窗口（即使 0.5 秒叠层 ICD 未到）。
            ep.SetTimer(ResetKey, ResetTicks);
            if (ep.GetTimer(StackIcdKey) > 0) return;

            SteadfastState state = ep.GetState<SteadfastState>(StateKey);
            if (state.Stacks < MaxStacks) state.Stacks++;
            ep.SetTimer(StackIcdKey, StackIcdTicks);
        }

        private static void Clear(EquipmentPlayer ep)
        {
            if (ep == null) return;
            ep.RemoveState(StateKey);
            ep.ClearTimer(StackIcdKey);
            ep.ClearTimer(ResetKey);
        }

        private static bool IsNonPhysicalProjectile(Projectile proj)
        {
            if (proj == null) return false;
            DamageClass type = proj.DamageType;
            if (type == null) return true;
            if (type.CountsAsClass(DamageClass.Melee)
                || type.CountsAsClass(DamageClass.Ranged)
                || type.CountsAsClass(DamageClass.Throwing))
                return false;
            return true;
        }

        private static bool HasElementalDebuff(Player player)
        {
            if (player == null) return false;
            for (int i = 0; i < ElementalDebuffs.Length; i++)
            {
                if (player.HasBuff(ElementalDebuffs[i])) return true;
            }
            return false;
        }
    }
}
