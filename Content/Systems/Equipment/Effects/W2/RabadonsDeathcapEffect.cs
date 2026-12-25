namespace LeagueOfLegendThings.Content.Systems.Equipment.Effects.W2
{
    /// <summary>
    /// 灭世者的死亡之帽 · 魔法巨著：装备提供的法术强度总值 ×1.30（含自身直接 AP），
    /// 提高后的总值计入装备层 AP 上限（Vanilla 700 / Calamity 800）。
    /// 由 <see cref="EquipmentStatSystem.Aggregate"/> 的 ApTotalMultiplier 乘区统一生效：
    /// 先对所有已装备装备的直接 AP 求和，再乘 1.30，最后按 profile 的 AP 上限截断。
    /// 物品自身 tooltip 仍只显示本装备的基础 AP 与被动说明。
    /// </summary>
    public sealed class RabadonsDeathcapEffect : EquipmentEffect
    {
        public override string Id => "RabadonsDeathcap";

        public override float ApTotalMultiplier => 1.30f;
    }
}
