using System.Collections.Generic;
using Terraria;
using Terraria.Audio;
using Terraria.ModLoader;
using LeagueOfLegendThings.Content.Items.Weapons.PreHM.TrueIceBowAshe;
using LeagueOfLegendThings.Content.Items.Weapons;

namespace LeagueOfLegendThings.Content.Items.Weapons.PreHM
{
    /// <summary>
    /// 追踪射手的专注层数、右键 Q 快速连射，以及 Q 的冷却与未命中/重击惩罚。
    /// </summary>
    public class RangersFocusPlayer : ModPlayer
    {
        // 游侠专注层数（最大4层）
        public int FocusStacks = 0;

        // 层数衰减计时器
        private int decayTimer = 0;
        private const int DecayTime = 60 * 2; // 2秒
        private const int FocusReadyStacks = 4;
        private const int MaxFocusStacks = 4;

        // 是否已达到4层（准备就绪状态）
        public bool IsReady = false;

        // 是否已播放就绪音效
        private bool readySoundPlayed = false;

        // 快速连射状态：持续5秒，命中可刷新
        public bool RapidFireMode = false;
        public int RapidFireTimer = 0;
        private const int RapidFireDuration = 5 * 60; // 5秒

        // ---------- Q 反滥用：重击 / 连续未命中惩罚 ----------

        /// <summary>Q 冷却时长：5 秒（300 ticks）。</summary>
        public const int RapidCooldownDuration = 5 * 60;

        /// <summary>单次实际受伤超过该值（严格 &gt;）会打断 Q 并触发 5 秒冷却。</summary>
        public const int HeavyHitDamageThreshold = 50;

        /// <summary>
        /// 一轮 Q 齐射的兜底判定窗口：第一箭射出后 90 ticks（1.5 秒，约 130+ 格飞行距离）。
        /// 若该轮全部箭矢已结束且无一命中（如全部撞地/撞墙），会立刻结算为未命中；
        /// 兜底窗口用于仍在空中飞行的箭矢（例如对空射击）：超过 90 ticks 仍未命中则整轮按未命中结算。
        /// 90 ticks 内任意一箭命中敌人即算命中轮。
        /// </summary>
        public const int RapidRoundHardDeadlineTicks = 90;

        private const int ConsecutiveMissedRoundsToPenalty = 2;

        /// <summary>Q 剩余冷却（ticks）；&gt;0 时不能开启右键连射。</summary>
        public int RapidCooldownTimer = 0;

        public bool IsRapidCooldownActive => RapidCooldownTimer > 0;

        /// <summary>当前连续未命中轮数（只读，供调试/说明）。</summary>
        public int ConsecutiveMissedRounds => consecutiveMissedRounds;

        private int consecutiveMissedRounds = 0;

        private sealed class RapidRoundState
        {
            public int Id;
            public bool Hit;
            public int TotalShots;
            public int ShotsFired;
            public int PendingArrows;
            public bool FiringDone;
            public int FallbackTicksLeft;
        }

        // 按开火顺序记录仍在判定中的 Q 轮次。每轮独立按顺序结算，命中轮清零连败，未命中轮累加。
        private readonly List<RapidRoundState> rapidRounds = new();
        private int nextRapidRoundId = 0;
        private int currentRapidRoundId = 0;

        public override void ResetEffects()
        {
            // 每帧更新
        }

        public override void PostUpdateMiscEffects()
        {
            // Q 冷却独立计时：无论当前是否在连射、是否叠层都递减
            if (RapidCooldownTimer > 0)
                RapidCooldownTimer--;

            // 快速连发模式
            if (RapidFireMode)
            {
                if (RapidFireTimer > 0)
                    RapidFireTimer--;

                // 结算已到判定窗口的齐射轮次：可能触发“连续两轮未命中”惩罚
                UpdateRapidRounds();

                // 惩罚可能已经打断连射；仅在仍处于连射且自然到时（5秒无命中刷新）时退出
                if (RapidFireMode && RapidFireTimer <= 0)
                {
                    ResetStacks();
                }

                return;
            }

            // 处理层数衰减
            if (FocusStacks > 0 && decayTimer > 0)
            {
                decayTimer--;

                if (decayTimer <= 0)
                {
                    // 衰减一次，清空所有层数
                    ResetStacks();
                    return;
                }
            }

            // 检查是否达到4层。
            // Q 冷却期间允许重新叠层，但不进入“就绪”状态、也不播放就绪音效：
            // 否则会提示玩家 Q 已可用，实际右键却仍被冷却拦截。
            // 冷却结束的同一帧若仍是 4 层，再正式就绪并播放一次就绪音效，此后右键即可开启。
            if (!IsRapidCooldownActive && FocusStacks >= FocusReadyStacks && !IsReady)
            {
                IsReady = true;

                // 播放就绪音效
                if (!readySoundPlayed)
                {
                    var readySound = new SoundStyle("LeagueOfLegendThings/Content/Items/Weapons/PreHM/TrueIceBowAshe/RMBATKReady");
                    SoundEngine.PlaySound(readySound, Player.Center);
                    readySoundPlayed = true;
                }
            }
        }

        /// <summary>
        /// 每次 Q 连射开火时调用（在 Shoot 中，生成弹体之前）。返回当前箭所属的轮次 ID。
        /// 每轮齐射以 ItemUsesThisAnimation 回到第 1 发为界；同一轮的所有箭共享同一个轮次 ID。
        /// </summary>
        public int RegisterRapidShot(Player player, int totalShotsInVolley)
        {
            if (!RapidFireMode)
                return 0;

            int shotIndex = player.ItemUsesThisAnimation;
            RapidRoundState round = null;

            if (shotIndex <= 1 || currentRapidRoundId == 0)
            {
                nextRapidRoundId++;
                if (nextRapidRoundId <= 0)
                    nextRapidRoundId = 1;
                currentRapidRoundId = nextRapidRoundId;

                round = new RapidRoundState
                {
                    Id = currentRapidRoundId,
                    Hit = false,
                    TotalShots = System.Math.Max(1, totalShotsInVolley),
                    ShotsFired = 0,
                    PendingArrows = 0,
                    FiringDone = false,
                    FallbackTicksLeft = RapidRoundHardDeadlineTicks
                };
                rapidRounds.Add(round);
            }
            else
            {
                // 同一轮后续箭矢：记录仍存在时继续累加；若该轮已因命中提前结算则忽略
                for (int i = 0; i < rapidRounds.Count; i++)
                {
                    if (rapidRounds[i].Id == currentRapidRoundId)
                    {
                        round = rapidRounds[i];
                        break;
                    }
                }
            }

            if (round != null && !round.FiringDone)
            {
                round.ShotsFired++;
                round.PendingArrows++;
                if (round.ShotsFired >= round.TotalShots)
                    round.FiringDone = true;
            }

            return currentRapidRoundId;
        }

        private RapidRoundState FindRapidRound(int roundId)
        {
            if (roundId == 0)
                return null;

            for (int i = 0; i < rapidRounds.Count; i++)
            {
                if (rapidRounds[i].Id == roundId)
                    return rapidRounds[i];
            }

            return null;
        }

        /// <summary>某支 Q 箭命中敌人：把对应轮次标记为命中轮（允许迟于本轮其它箭，但不跨轮）。</summary>
        public void NotifyRapidArrowHit(int roundId)
        {
            RapidRoundState round = FindRapidRound(roundId);
            if (round != null)
                round.Hit = true;
        }

        /// <summary>某支 Q 箭结束（撞地形、穿透耗尽或超时消失）：减少该轮仍在飞行的箭数。</summary>
        public void NotifyRapidArrowEnded(int roundId)
        {
            RapidRoundState round = FindRapidRound(roundId);
            if (round != null && round.PendingArrows > 0)
                round.PendingArrows--;
        }

        /// <summary>
        /// 结算 Q 各轮次。按开火顺序处理队首：命中轮立即清零连续未命中；
        /// 未命中轮在“本轮箭矢全部射完且全部结束无命中”时立刻累加；仍在空中的箭矢最多等 90 ticks 兜底；
        /// 连续两轮未命中 → 打断连射、清空专注并进入 5 秒 Q 冷却。
        /// </summary>
        private void UpdateRapidRounds()
        {
            if (rapidRounds.Count == 0)
                return;

            for (int i = 0; i < rapidRounds.Count; i++)
            {
                if (rapidRounds[i].FallbackTicksLeft > 0)
                    rapidRounds[i].FallbackTicksLeft--;
            }

            while (rapidRounds.Count > 0)
            {
                RapidRoundState head = rapidRounds[0];

                if (head.Hit)
                {
                    rapidRounds.RemoveAt(0);
                    consecutiveMissedRounds = 0;
                    continue;
                }

                bool allArrowsDone = head.FiringDone && head.PendingArrows <= 0;
                bool fallbackExpired = head.FallbackTicksLeft <= 0;
                if (!allArrowsDone && !fallbackExpired)
                    break;

                // 整轮没有任何一箭命中
                rapidRounds.RemoveAt(0);
                consecutiveMissedRounds++;

                if (consecutiveMissedRounds >= ConsecutiveMissedRoundsToPenalty)
                {
                    TriggerRapidPenalty();
                    return;
                }
            }
        }

        /// <summary>立即打断当前连射：清空专注层数、中断右键状态，并让 Q 进入 5 秒冷却。</summary>
        private void TriggerRapidPenalty()
        {
            RapidCooldownTimer = RapidCooldownDuration;
            ResetStacks();
        }

        public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
        {
            if (proj.owner != Player.whoAmI)
                return;

            var tag = proj.GetGlobalProjectile<TrueIceBowAsheGlobalProjectile>();
            if (!tag.IsFromTrueIceBow)
                return;

            if (RapidFireMode)
            {
                // 用开火时打上的轮次标记归属到具体那一轮，避免远距离箭矢误算到后面的轮次
                NotifyRapidArrowHit(tag.RapidRoundId);
                RefreshRapidFireDuration();
                return;
            }

            AddStack();
        }

        public void AddStack()
        {
            bool holdingTrueIceBow = AsheTrueIceBowFamily.IsHoldingTrueIceBow(Player);

            if (!holdingTrueIceBow)
                return;

            if (RapidFireMode)
                return;

            if (FocusStacks < MaxFocusStacks)
            {
                FocusStacks++;
            }

            // 重置衰减计时器
            decayTimer = DecayTime;
        }

        /// <summary>
        /// 清空专注层数并退出右键连射。不清除 Q 冷却计时（冷却由 RapidCooldownTimer 独立管理）。
        /// </summary>
        public void ResetStacks()
        {
            FocusStacks = 0;
            decayTimer = 0;
            IsReady = false;
            readySoundPlayed = false;
            RapidFireMode = false;
            RapidFireTimer = 0;

            rapidRounds.Clear();
            currentRapidRoundId = 0;
            consecutiveMissedRounds = 0;
        }

        public void ActivateRapidFire()
        {
            // 确保只有在持有真冰弓时才能激活
            bool holdingTrueIceBow = AsheTrueIceBowFamily.IsHoldingTrueIceBow(Player);
            if (!holdingTrueIceBow)
                return;

            // 重击 / 连续未命中惩罚的 5 秒 Q 冷却期间禁止开启右键连射
            if (IsRapidCooldownActive)
                return;

            if (IsReady)
            {
                RapidFireMode = true;
                RefreshRapidFireDuration();

                // 新的一轮 Q 连射：重置轮次追踪，不继承上一次的未命中连败
                rapidRounds.Clear();
                currentRapidRoundId = 0;
                consecutiveMissedRounds = 0;

                // 播放激活音效
                var activateSound = new SoundStyle("LeagueOfLegendThings/Content/Items/Weapons/PreHM/TrueIceBowAshe/RMBATKActivate");
                SoundEngine.PlaySound(activateSound, Player.Center);
            }
        }

        public void RefreshRapidFireDuration()
        {
            RapidFireTimer = RapidFireDuration;
        }

        public override void OnHurt(Player.HurtInfo info)
        {
            // 单次实际受伤 > 50：无论是否正在 Q，都直接清空专注、中断连射并让 Q 进入 5 秒冷却
            if (info.Damage > HeavyHitDamageThreshold)
            {
                RapidCooldownTimer = RapidCooldownDuration;
                ResetStacks();
                return;
            }

            // 轻伤（≤ 50）：保留原有规则——受到任何伤害都会清空层数并退出连射，但不追加 Q 冷却
            if (FocusStacks > 0 || RapidFireMode || IsReady)
            {
                ResetStacks();
            }
        }
    }
}
