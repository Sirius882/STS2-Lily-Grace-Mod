using System;
using System.Collections.Generic;
using System.Linq;
using Lily.Cards;
using Lily.Powers;
using Lily.Relics;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;

namespace Lily.Mechanics;

/// <summary>
/// 攻击/豁免/魅力检定预览结论（按对莉莉是否有利归为两类相反状态，随机加值跨越阈值或超队列时为 Uncertain）。
/// - Land：攻击命中/重击，或敌方豁免失败/大失败（或魅力收服成功）—— 能打出伤害/debuff，共用同一套正向预览 UI。
/// - Miss：攻击失手（含天然 1），或敌方豁免通过（或魅力收服失败）—— 共用另一套相反的预览 UI。
/// </summary>
public enum LilyCheckPreviewVerdict
{
    Land = 0,
    Miss = 1,
    Uncertain = 2
}

/// <summary>
/// Change Note 27-1-1.1：暴击触发但常规检定未过（攻击未过 AC / 豁免成功）时的减伤标识。
/// </summary>
public enum LilyCritPenaltyKind
{
    None = 0,
    MissedRegular = 1,
    SavedHalf = 2
}

/// <summary>
/// 单次检定预览明细。
/// </summary>
public readonly record struct LilyRollPreviewResult(
    bool IsSaveCheck,
    bool IsCharismaCheck,
    LilyCheckPreviewVerdict Verdict,
    bool IsCrit,
    int NaturalRoll,
    int MinTotal,
    int MaxTotal,
    int MinTarget,
    int MaxTarget,
    int DiceCount,
    bool IsNat1,
    bool IsNat20,
    bool TriggeredGate,
    bool IsOverflow,
    LilyCritPenaltyKind CritPenalty = LilyCritPenaltyKind.None);

/// <summary>
/// 卡牌在预掷骰队列中占用的单个检定/消耗区间（与敌人意图使用同一套带状+扫光特效绘制）。
/// </summary>
public readonly record struct LilyQueuePreviewSpan(
    int StartIdx,
    int EndIdx,
    int FullDiceCount,
    string Label,
    string Tooltip);

/// <summary>
/// 悬停/瞄准卡牌时的完整只读队列与检定预览快照（绝不修改真实队列与 RNG）。
/// </summary>
public sealed class LilyCardQueuePreview
{
    public IReadOnlyList<LilyQueuePreviewSpan> QueueSpans { get; init; } = Array.Empty<LilyQueuePreviewSpan>();
    public int TotalConsumedDice { get; init; }
    public IReadOnlyList<(Creature Target, IReadOnlyList<LilyRollPreviewResult> Rolls)> TargetPreviews { get; init; } =
        Array.Empty<(Creature, IReadOnlyList<LilyRollPreviewResult>)>();
    public string SummaryText { get; init; } = string.Empty;
    public string SummaryHex { get; init; } = "FFE198";
    public IReadOnlyList<int>? ManipHighlightIndices { get; init; }
    public bool ManipHighlightAll { get; init; }
}

/// <summary>
/// 计算手持/悬停/瞄准莉莉卡牌时的预掷骰队列占用区间与攻击命中/豁免通过预测。
/// 严格只读，禁止调用任何 RNG.NextInt 或修改战斗状态。
/// </summary>
public static class LilyRollPreviewCalculator
{
    public static LilyCardQueuePreview Compute(
        Player player,
        CardModel card,
        LilyPreRolledDiceController queueCtrl,
        Creature? hoveredEnemy)
    {
        IReadOnlyList<int> liveQ = queueCtrl.Queue;
        int qCount = liveQ.Count;
        if (qCount <= 0)
        {
            return new LilyCardQueuePreview();
        }

        ICombatState? combatState = player.Creature.CombatState;
        List<Creature> aliveEnemies = combatState?.HittableEnemies.Where(e => e.IsAlive).ToList() ?? new List<Creature>();
        Creature? validHovered = hoveredEnemy != null && hoveredEnemy.IsAlive && CanTargetEnemy(card, hoveredEnemy)
            ? hoveredEnemy
            : null;
        Creature? defaultEnemy = validHovered ?? aliveEnemies.FirstOrDefault(e => CanTargetEnemy(card, e)) ?? aliveEnemies.FirstOrDefault();

        if (card is LilyCardModel lilyCard)
        {
            // 1. 仅操作/可选弃置骰子、不会强制消耗队列的卡牌：只保留高亮提示，不改动骰面，也不顺延意图特效。
            if (TryBuildManipOnlyPreview(player, lilyCard, qCount, out LilyCardQueuePreview manipPreview))
            {
                return manipPreview;
            }

            // 2. 固定消耗最右侧 1 颗骰子的非检定卡牌（恢复、烟火人间、最后通话）。
            if (lilyCard is LilyRecover or LilyHereAmongTheLiving)
            {
                string tip = ResolveUiText("QUEUE_PREVIEW_CARD_SPAN_TIP",
                    $"{lilyCard.Title} (uses 1 d20)", ("Name", lilyCard.Title), ("Count", 1));
                return new LilyCardQueuePreview
                {
                    QueueSpans = [new LilyQueuePreviewSpan(0, 0, 1, "C", tip)],
                    TotalConsumedDice = 1,
                    SummaryText = ResolveUiText("QUEUE_PREVIEW_CONSUME_ONE", "Consumes rightmost die"),
                    SummaryHex = "C8DCFF"
                };
            }
            if (lilyCard is LilyLastCall)
            {
                string tip = ResolveUiText("QUEUE_PREVIEW_CARD_SPAN_TIP",
                    $"{lilyCard.Title} (uses 1 d20)", ("Name", lilyCard.Title), ("Count", 1));
                return new LilyCardQueuePreview
                {
                    QueueSpans = [new LilyQueuePreviewSpan(0, 0, 1, "C", tip)],
                    TotalConsumedDice = 1,
                    SummaryText = ResolveUiText("QUEUE_PREVIEW_CONSUME_LAST_CALL", "End of turn: 1d20") + $" → {liveQ[0]}",
                    SummaryHex = "C8DCFF"
                };
            }

            // 2.5 保存这份幸运：无目标短路的 魅力 -> 豁免 -> 攻击 检定链（DC/AC 18/16），按顺序标出所用骰子并顺延意图。
            if (lilyCard is LilyHoldOnToThisLuck)
            {
                return BuildHoldOnToThisLuckPreview(player, lilyCard, liveQ);
            }

            // 3. 死亡香药为 Attack 类型但直接斩杀、不做任何检定，跳过预览。
            if (lilyCard is LilyPerfumeOfDeath)
            {
                return new LilyCardQueuePreview();
            }

            // 4. 攻击检定类卡牌（含 终幕演出 及高爆弹 PiercingBullet AoE 化）。
            if (lilyCard.UsesAttackCheck)
            {
                return BuildAttackPreview(player, lilyCard, queueCtrl, liveQ, aliveEnemies, validHovered, defaultEnemy);
            }

            // 5. 豁免技能类卡牌（单体、多段射击、群体 RPG/车站暴动、梦中的安魂曲魅力+豁免）。
            if (IsSaveSkillCard(lilyCard, out bool isAoE))
            {
                return BuildSavePreview(player, lilyCard, queueCtrl, liveQ, combatState, aliveEnemies, validHovered, defaultEnemy, isAoE);
            }

            return new LilyCardQueuePreview();
        }

        // 非莉莉专有卡牌：任意会走 LilyAttackPipeline 攻击检定的受力量加成攻击牌（如黯淡匕首、打击、旋风斩等）。
        if (UsesAttackCheck(card))
        {
            return BuildAttackPreview(player, card, queueCtrl, liveQ, aliveEnemies, validHovered, defaultEnemy);
        }

        return new LilyCardQueuePreview();
    }

    private static bool CanTargetEnemy(CardModel card, Creature creature)
    {
        if (card is LilyCardModel lilyCard)
        {
            return lilyCard.CanTargetCreature(creature);
        }
        return card.TargetType == TargetType.AnyEnemy
            ? card.IsValidTarget(creature)
            : creature.IsAlive && creature.Side == CombatSide.Enemy;
    }

    private static bool UsesAttackCheck(CardModel card)
    {
        if (card is LilyCardModel lilyCard)
        {
            return lilyCard.UsesAttackCheck;
        }
        if (card.Type != CardType.Attack)
        {
            return false;
        }
        if (card.TargetType is not (TargetType.AnyEnemy or TargetType.AllEnemies or TargetType.RandomEnemy))
        {
            return false;
        }
        return card.DynamicVars.Values.OfType<DamageVar>().Any(v => v.Props.IsPoweredAttack());
    }

    private static int ResolveAttackHitCount(CardModel card, Player player, Creature? target)
    {
        if (card is LilyPanic)
        {
            return card.IsUpgraded ? 3 : 2;
        }
        if (card is ILilySharedAttackRollCard shared && shared.ShareAttackRollAcrossHits)
        {
            return 1;
        }
        if (card is LilyCardModel)
        {
            return 1;
        }
        if (card.EnergyCost.CostsX)
        {
            int x = Math.Max(0, player.PlayerCombatState?.Energy ?? 0);
            if (card is MegaCrit.Sts2.Core.Models.Cards.HeavenlyDrill &&
                card.DynamicVars.TryGetValue("Energy", out DynamicVar? ev) &&
                x >= ev.IntValue)
            {
                x *= 2;
            }
            return x;
        }
        if (card is MegaCrit.Sts2.Core.Models.Cards.Dismantle)
        {
            return target != null && target.HasPower<MegaCrit.Sts2.Core.Models.Powers.VulnerablePower>()
                ? Math.Max(1, card.DynamicVars.HitCount.IntValue)
                : 1;
        }
        if (card.DynamicVars.TryGetValue("HitCount", out DynamicVar? hitVar))
        {
            return Math.Max(1, hitVar.IntValue);
        }
        if (card.DynamicVars.TryGetValue("CalculatedHits", out DynamicVar? calcVar) && calcVar is CalculatedVar cv)
        {
            try
            {
                return Math.Max(0, (int)cv.Calculate(target));
            }
            catch
            {
                return 1;
            }
        }
        return 1;
    }

    private static bool TryBuildManipOnlyPreview(
        Player player,
        LilyCardModel lilyCard,
        int qCount,
        out LilyCardQueuePreview preview)
    {
        preview = null!;
        if (lilyCard is LilyShiftTheDice && !lilyCard.IsUpgraded && qCount >= 2)
        {
            preview = new LilyCardQueuePreview
            {
                ManipHighlightIndices = [0, 1],
                SummaryText = ResolveUiText("QUEUE_PREVIEW_SWAP_TWO", "Swap rightmost 2 dice"),
                SummaryHex = "FFE2D8"
            };
            return true;
        }
        if (lilyCard is LilyShiftTheDice)
        {
            preview = new LilyCardQueuePreview
            {
                ManipHighlightAll = true,
                SummaryText = ResolveUiText("QUEUE_PREVIEW_SWAP_ANY", "Swap any 2 dice"),
                SummaryHex = "FFE2D8"
            };
            return true;
        }
        if (lilyCard is LilyDreamDistillation)
        {
            preview = new LilyCardQueuePreview
            {
                ManipHighlightAll = true,
                SummaryText = ResolveUiText("QUEUE_PREVIEW_MOVE_ANY_LEFT", "Option A: Move any 1 die to leftmost slot"),
                SummaryHex = "FFE2D8"
            };
            return true;
        }
        if (lilyCard is LilyDreamPerfume)
        {
            int maxDiscard = Math.Min(lilyCard.IsUpgraded ? 3 : 2, qCount);
            preview = new LilyCardQueuePreview
            {
                ManipHighlightIndices = Enumerable.Range(0, maxDiscard).ToList(),
                SummaryText = ResolveUiText("QUEUE_PREVIEW_DISCARD", $"May discard up to {maxDiscard} rightmost dice", ("Count", lilyCard.IsUpgraded ? 3 : 2)),
                SummaryHex = "FFE2D8"
            };
            return true;
        }
        if (lilyCard is LilyScienceInPeace)
        {
            int maxDiscard = Math.Min(2, qCount);
            preview = new LilyCardQueuePreview
            {
                ManipHighlightIndices = Enumerable.Range(0, maxDiscard).ToList(),
                SummaryText = ResolveUiText("QUEUE_PREVIEW_DISCARD", "May discard up to 2 rightmost dice", ("Count", 2)),
                SummaryHex = "FFE2D8"
            };
            return true;
        }
        if (lilyCard is LilyDefend)
        {
            preview = new LilyCardQueuePreview
            {
                ManipHighlightIndices = [0],
                SummaryText = ResolveUiText("QUEUE_PREVIEW_DISCARD_ONE", "May discard rightmost die"),
                SummaryHex = "FFE2D8"
            };
            return true;
        }
        if (lilyCard is LilyIntimidate)
        {
            int sortCount = Math.Min(4, qCount);
            preview = new LilyCardQueuePreview
            {
                ManipHighlightIndices = Enumerable.Range(0, sortCount).ToList(),
                SummaryText = ResolveUiText("QUEUE_PREVIEW_SORT_FOUR", "Sort rightmost 4 dice ascending (L→R)"),
                SummaryHex = "FFE2D8"
            };
            return true;
        }
        if (lilyCard is LilyRunLilyRun)
        {
            int moveCount = Math.Min(3, qCount);
            preview = new LilyCardQueuePreview
            {
                ManipHighlightIndices = Enumerable.Range(0, moveCount).ToList(),
                SummaryText = ResolveUiText("QUEUE_PREVIEW_RUN_LILY", "If attacking: may move 1 of rightmost 3 dice anywhere"),
                SummaryHex = "FFE2D8"
            };
            return true;
        }
        if (lilyCard is LilyMetaOwnerOfSomnoire)
        {
            int zeroCount = Math.Min(LilyMetaOwnerOfSomnoire.CountBanishableEntities(player), qCount);
            preview = new LilyCardQueuePreview
            {
                ManipHighlightIndices = zeroCount > 0 ? Enumerable.Range(0, zeroCount).ToList() : Array.Empty<int>(),
                SummaryText = zeroCount > 0
                    ? ResolveUiText("QUEUE_PREVIEW_META_ZERO", $"Turn {zeroCount} rightmost dice into Golden 0", ("Count", zeroCount))
                    : string.Empty,
                SummaryHex = "FFE198"
            };
            return true;
        }
        if (lilyCard is LilyReady)
        {
            preview = new LilyCardQueuePreview
            {
                ManipHighlightAll = true,
                SummaryText = ResolveUiText("QUEUE_PREVIEW_INVERT", "Invert 1 die (21 − x)"),
                SummaryHex = "FFE2D8"
            };
            return true;
        }
        if (lilyCard is LilyWish)
        {
            preview = new LilyCardQueuePreview
            {
                ManipHighlightAll = true,
                SummaryText = ResolveUiText("QUEUE_PREVIEW_WISH", "Option A: Rewrite every die (1 / 20)"),
                SummaryHex = "FFE198"
            };
            return true;
        }
        if (lilyCard is LilyDiscarded)
        {
            int count = Math.Min(lilyCard.IsUpgraded ? 2 : 1, qCount);
            preview = new LilyCardQueuePreview
            {
                ManipHighlightAll = true,
                SummaryText = ResolveUiText("QUEUE_PREVIEW_DISCARD_ANY", $"Discard any {count} die/dice", ("Count", count)),
                SummaryHex = "FFE2D8"
            };
            return true;
        }
        if (lilyCard is LilyFirstMeet)
        {
            preview = new LilyCardQueuePreview
            {
                ManipHighlightAll = qCount >= 2,
                SummaryText = ResolveUiText("QUEUE_PREVIEW_MOVE_ANY_ANYWHERE", "May move any 1 die anywhere"),
                SummaryHex = "FFE2D8"
            };
            return true;
        }
        if (lilyCard is LilyCakeFromImagine)
        {
            int threshold = lilyCard.IsUpgraded ? 8 : 12;
            preview = new LilyCardQueuePreview
            {
                ManipHighlightIndices = [qCount - 1],
                SummaryText = ResolveUiText("QUEUE_PREVIEW_LEFT_CHECK", $"Checks leftmost die ≥{threshold}", ("Threshold", threshold)),
                SummaryHex = "FFE198"
            };
            return true;
        }
        return false;
    }

    private static LilyCardQueuePreview BuildAttackPreview(
        Player player,
        CardModel card,
        LilyPreRolledDiceController queueCtrl,
        IReadOnlyList<int> liveQ,
        List<Creature> aliveEnemies,
        Creature? validHovered,
        Creature? defaultEnemy)
    {
        int qCount = liveQ.Count;
        bool isFinalAct = card is LilyFinalAct;
        int xEnergy = Math.Max(0, player.PlayerCombatState?.Energy ?? 0);
        if (isFinalAct && xEnergy <= 0)
        {
            return new LilyCardQueuePreview
            {
                SummaryText = ResolveUiText("QUEUE_PREVIEW_DISCARD", "May discard up to 0 rightmost dice", ("Count", 0)),
                SummaryHex = "FFE2D8"
            };
        }

        // 瞄准射击在攻击检定前先增强队列最右侧骰子（仅作用于本地计算副本，不改真实队列显示）。
        IReadOnlyList<int> effectiveQ = liveQ;
        if (card is LilyAimedShot && qCount > 0)
        {
            int delta = card.IsUpgraded ? 5 : 2;
            int cap = card.IsUpgraded ? 20 : 19;
            List<int> boosted = liveQ.ToList();
            boosted[0] = LilyDice.ApplyDieDelta(boosted[0], delta, maxCap: cap, preserveExisting20: !card.IsUpgraded);
            effectiveQ = boosted;
        }

        bool hasPiercing = player.Creature.HasPower<LilyPiercingBulletPower>();
        bool isAoE = card.TargetType == TargetType.AllEnemies ||
                     (hasPiercing && card.TargetType is TargetType.AnyEnemy or TargetType.RandomEnemy);
        bool isRandomMultiTarget = !isAoE && card.TargetType == TargetType.RandomEnemy && aliveEnemies.Count > 1;
        int hits = isFinalAct ? 1 : ResolveAttackHitCount(card, player, isAoE || isRandomMultiTarget ? null : defaultEnemy);
        if (hits <= 0)
        {
            return new LilyCardQueuePreview();
        }
        int cardAtkOffset = card is ILilyDiceDamageCard diceCard ? diceCard.GetCardAttackBonusOffset(null) : 0;
        bool hasGateRelic = player.Relics.OfType<GateOfHeart>().Any();
        bool hasNat1Reroll = LilyStatService.HasNat1RerollProvider(player, player.Creature);

        int initialFeint = player.Creature.GetPowerAmount<LilyFeintPower>();
        int initialFmCharge = player.Creature.GetPowerAmount<LilyFirstMeetingChargePower>();
        int initialTrain = player.Creature.GetPowerAmount<LilyTrainDisadvantagePower>();

        List<LilyQueuePreviewSpan> spans = new();
        List<(Creature Target, IReadOnlyList<LilyRollPreviewResult> Rolls)> targetPreviews = new();
        int cursor = 0;

        if (isAoE)
        {
            int feintLeft = initialFeint;
            int fmLeft = initialFmCharge;
            int trainLeft = initialTrain;
            int rollIdx = 0;

            // LilyAttackPipeline executes hit-major loop across targets.
            var rollsByTarget = new Dictionary<Creature, List<LilyRollPreviewResult>>();
            for (int h = 0; h < hits; h++)
            {
                for (int eIdx = 0; eIdx < aliveEnemies.Count; eIdx++)
                {
                    Creature enemy = aliveEnemies[eIdx];
                    int advLevel = ComputeAttackAdvantageLevel(player, player.Creature, enemy, initialFeint, feintLeft, initialFmCharge, fmLeft, initialTrain, trainLeft);
                    int diceCount = 1 + Math.Abs(advLevel);
                    LilyRollPreviewResult roll = EvaluateAttackSlice(
                        player, enemy, effectiveQ, queueCtrl, cursor, diceCount, advLevel, cardAtkOffset, hasGateRelic, hasNat1Reroll);
                    AppendSpanIfVisible(spans, qCount, cursor, diceCount, $"C{rollIdx + 1}", card.Title);
                    cursor += diceCount;
                    rollIdx++;

                    if (!rollsByTarget.TryGetValue(enemy, out List<LilyRollPreviewResult>? list))
                    {
                        list = new List<LilyRollPreviewResult>();
                        rollsByTarget[enemy] = list;
                    }
                    list.Add(roll);

                    if (feintLeft > 0) feintLeft--;
                    if (fmLeft > 0) fmLeft--;
                    if (trainLeft > 0) trainLeft--;
                }
            }
            foreach (Creature enemy in aliveEnemies)
            {
                if (rollsByTarget.TryGetValue(enemy, out List<LilyRollPreviewResult>? list))
                {
                    targetPreviews.Add((enemy, list));
                }
            }
        }
        else if (isRandomMultiTarget)
        {
            // 多目标随机攻击无法提前确定命中对象，仅按玩家自身优势估算队列消耗区间，不在敌方身上标注假命中结论。
            int feintLeft = initialFeint;
            int fmLeft = initialFmCharge;
            int trainLeft = initialTrain;
            for (int h = 0; h < hits; h++)
            {
                int advLevel = ComputeAttackAdvantageLevel(player, player.Creature, target: null, initialFeint, feintLeft, initialFmCharge, fmLeft, initialTrain, trainLeft);
                int diceCount = 1 + Math.Abs(advLevel);
                AppendSpanIfVisible(spans, qCount, cursor, diceCount, hits > 1 ? $"C·{h + 1}" : "C", card.Title);
                cursor += diceCount;
                if (feintLeft > 0) feintLeft--;
                if (fmLeft > 0) fmLeft--;
                if (trainLeft > 0) trainLeft--;
            }
        }
        else if (defaultEnemy != null)
        {
            // 队列标记使用当前瞄准目标（无瞄准时取首个有效敌人）。
            int feintLeft = initialFeint;
            int fmLeft = initialFmCharge;
            int trainLeft = initialTrain;
            List<LilyRollPreviewResult> queueRolls = new(hits);
            for (int h = 0; h < hits; h++)
            {
                int advLevel = ComputeAttackAdvantageLevel(player, player.Creature, defaultEnemy, initialFeint, feintLeft, initialFmCharge, fmLeft, initialTrain, trainLeft);
                int diceCount = 1 + Math.Abs(advLevel);
                LilyRollPreviewResult roll = EvaluateAttackSlice(
                    player, defaultEnemy, effectiveQ, queueCtrl, cursor, diceCount, advLevel, cardAtkOffset, hasGateRelic, hasNat1Reroll);
                AppendSpanIfVisible(spans, qCount, cursor, diceCount, hits > 1 ? $"C·{h + 1}" : "C", card.Title);
                cursor += diceCount;
                queueRolls.Add(roll);
                if (feintLeft > 0) feintLeft--;
                if (fmLeft > 0) fmLeft--;
                if (trainLeft > 0) trainLeft--;
            }

            if (validHovered != null)
            {
                targetPreviews.Add((validHovered, queueRolls));
            }
            else
            {
                // 未瞄准具体敌人时，为每个有效敌人独立预览若指向它时的命中情况。
                foreach (Creature enemy in aliveEnemies)
                {
                    if (!CanTargetEnemy(card, enemy))
                    {
                        continue;
                    }
                    if (enemy == defaultEnemy)
                    {
                        targetPreviews.Add((enemy, queueRolls));
                        continue;
                    }
                    int eHits = isFinalAct ? 1 : ResolveAttackHitCount(card, player, enemy);
                    int eCursor = 0;
                    int eFeint = initialFeint;
                    int eFm = initialFmCharge;
                    int eTrain = initialTrain;
                    List<LilyRollPreviewResult> eRolls = new(eHits);
                    for (int h = 0; h < eHits; h++)
                    {
                        int advLevel = ComputeAttackAdvantageLevel(player, player.Creature, enemy, initialFeint, eFeint, initialFmCharge, eFm, initialTrain, eTrain);
                        int diceCount = 1 + Math.Abs(advLevel);
                        eRolls.Add(EvaluateAttackSlice(
                            player, enemy, effectiveQ, queueCtrl, eCursor, diceCount, advLevel, cardAtkOffset, hasGateRelic, hasNat1Reroll));
                        eCursor += diceCount;
                        if (eFeint > 0) eFeint--;
                        if (eFm > 0) eFm--;
                        if (eTrain > 0) eTrain--;
                    }
                    targetPreviews.Add((enemy, eRolls));
                }
            }
        }

        string summary;
        if (isFinalAct)
        {
            summary = ResolveUiText("QUEUE_PREVIEW_FINAL_ACT_LINE",
                $"May discard ≤{xEnergy}, then ATK ({cursor} d20)",
                ("Max", xEnergy), ("Count", cursor));
        }
        else if (isAoE)
        {
            string kind = ResolveUiText("QUEUE_PREVIEW_ROLL_KIND_ATK", "ATK");
            summary = ResolveUiText("QUEUE_PREVIEW_AOE_LINE",
                $"AoE {kind} · consumes {cursor} dice",
                ("Kind", kind), ("Count", cursor));
        }
        else if (hits > 1)
        {
            string kind = ResolveUiText("QUEUE_PREVIEW_ROLL_KIND_ATK", "ATK");
            summary = ResolveUiText("QUEUE_PREVIEW_MULTI_LINE",
                $"{kind}×{hits} · consumes {cursor} dice",
                ("Kind", kind), ("Hits", hits), ("Count", cursor));
        }
        else if (isRandomMultiTarget)
        {
            string kind = ResolveUiText("QUEUE_PREVIEW_ROLL_KIND_ATK", "ATK");
            summary = ResolveUiText("QUEUE_PREVIEW_MULTI_LINE",
                $"{kind}×{hits} · consumes {cursor} dice",
                ("Kind", kind), ("Hits", hits), ("Count", cursor));
        }
        else if (defaultEnemy != null && targetPreviews.Count > 0)
        {
            int advLevel = LilyStatService.GetAttackAdvantageLevel(player, player.Creature, defaultEnemy);
            LilyRollPreviewResult firstRoll = targetPreviews[0].Rolls[0];
            summary = BuildSingleRollSummary(isAttack: true, advLevel, cursor, firstRoll, qCount);
        }
        else
        {
            summary = string.Empty;
        }

        return new LilyCardQueuePreview
        {
            QueueSpans = spans,
            TotalConsumedDice = cursor,
            TargetPreviews = targetPreviews,
            SummaryText = summary,
            SummaryHex = "C8DCFF"
        };
    }

    private static LilyCardQueuePreview BuildSavePreview(
        Player player,
        LilyCardModel lilyCard,
        LilyPreRolledDiceController queueCtrl,
        IReadOnlyList<int> liveQ,
        ICombatState? combatState,
        List<Creature> aliveEnemies,
        Creature? validHovered,
        Creature? defaultEnemy,
        bool isAoE)
    {
        int qCount = liveQ.Count;
        bool isRequiem = lilyCard is LilyRequiemInADream;
        int baseDc = GetSaveCardBaseDc(player, lilyCard, out int extraDcMin, out int extraDcMax);
        (int dcModMin, int dcModMax) = UneVieARever.GetEnemySaveDcBonusRange(player);
        int casterDcMod = LilyStatService.GetDcModifier(player.Creature);
        int minDc = baseDc + casterDcMod + extraDcMin + dcModMin;
        int maxDc = baseDc + casterDcMod + extraDcMax + dcModMax;

        (bool saveHasDamage, LilySaveSuccessEffect saveSuccessEffect) = GetSaveCardDamageSpec(lilyCard);
        List<LilyQueuePreviewSpan> spans = new();
        List<(Creature Target, IReadOnlyList<LilyRollPreviewResult> Rolls)> targetPreviews = new();
        int cursor = 0;

        if (isAoE && combatState != null)
        {
            int ownerAdv = LilyStatService.GetAdvantage(player.Creature);
            int spanNum = 0;
            foreach (Creature enemy in aliveEnemies)
            {
                int hits = lilyCard is LilyStationPutsch
                    ? Math.Max(0, ownerAdv - LilyStatService.GetAdvantage(enemy)) + (lilyCard.IsUpgraded ? 1 : 0)
                    : 1;
                if (hits <= 0)
                {
                    continue;
                }
                int trainLeft = enemy.GetPowerAmount<LilyTrainDisadvantagePower>();
                int pendingPenalty = GetPendingSavePenalty(enemy, player);
                bool penaltyAvailable = pendingPenalty > 0;
                List<LilyRollPreviewResult> enemyRolls = new(hits);
                for (int h = 0; h < hits; h++)
                {
                    int advLevel = ComputeSaveAdvantageLevel(player, enemy, enemy.GetPowerAmount<LilyTrainDisadvantagePower>(), trainLeft);
                    int diceCount = 1 + Math.Abs(advLevel);
                    int usedPenalty = penaltyAvailable ? pendingPenalty : 0;
                    LilyRollPreviewResult roll = EvaluateSaveSlice(
                        player, enemy, liveQ, cursor, diceCount, advLevel, usedPenalty, minDc, maxDc, saveHasDamage, saveSuccessEffect);
                    spanNum++;
                    AppendSpanIfVisible(spans, qCount, cursor, diceCount, $"C{spanNum}", lilyCard.Title);
                    cursor += diceCount;
                    enemyRolls.Add(roll);
                    penaltyAvailable = false;
                    if (trainLeft > 0) trainLeft--;
                }
                targetPreviews.Add((enemy, enemyRolls));
            }

            string kind = ResolveUiText("QUEUE_PREVIEW_ROLL_KIND_SAVE", "SAVE");
            return new LilyCardQueuePreview
            {
                QueueSpans = spans,
                TotalConsumedDice = cursor,
                TargetPreviews = targetPreviews,
                SummaryText = cursor > 0
                    ? ResolveUiText("QUEUE_PREVIEW_AOE_LINE", $"AoE {kind} · consumes {cursor} dice", ("Kind", kind), ("Count", cursor))
                    : string.Empty,
                SummaryHex = "C8DCFF"
            };
        }

        if (defaultEnemy == null)
        {
            return new LilyCardQueuePreview();
        }

        int singleHits = lilyCard is LilyShoot ? 1 + lilyCard.CurrentUpgradeLevel : 1;
        List<LilyRollPreviewResult> queueRolls = EvaluateSingleEnemySaveOrRequiem(
            player, lilyCard, defaultEnemy, liveQ, isRequiem, singleHits, minDc, maxDc, saveHasDamage, saveSuccessEffect, spans, qCount, out cursor);

        if (validHovered != null)
        {
            targetPreviews.Add((validHovered, queueRolls));
        }
        else
        {
            foreach (Creature enemy in aliveEnemies)
            {
                if (!lilyCard.CanTargetCreature(enemy))
                {
                    continue;
                }
                if (enemy == defaultEnemy)
                {
                    targetPreviews.Add((enemy, queueRolls));
                    continue;
                }
                List<LilyRollPreviewResult> eRolls = EvaluateSingleEnemySaveOrRequiem(
                    player, lilyCard, enemy, liveQ, isRequiem, singleHits, minDc, maxDc, saveHasDamage, saveSuccessEffect, spansOut: null, qCount, out _);
                targetPreviews.Add((enemy, eRolls));
            }
        }

        string summary;
        if (isRequiem)
        {
            summary = ResolveUiText("QUEUE_PREVIEW_REQUIEM_LINE",
                $"Charm / Save · uses {cursor} dice", ("Count", cursor));
        }
        else if (singleHits > 1)
        {
            string kind = ResolveUiText("QUEUE_PREVIEW_ROLL_KIND_SAVE", "SAVE");
            summary = ResolveUiText("QUEUE_PREVIEW_MULTI_LINE",
                $"{kind}×{singleHits} · consumes {cursor} dice",
                ("Kind", kind), ("Hits", singleHits), ("Count", cursor));
        }
        else
        {
            int advLevel = LilyStatService.GetAdvantageLevel(defaultEnemy.Player, defaultEnemy, LilyRollKind.Save, player.Creature);
            summary = BuildSingleRollSummary(isAttack: false, advLevel, cursor, queueRolls[0], qCount);
        }

        return new LilyCardQueuePreview
        {
            QueueSpans = spans,
            TotalConsumedDice = cursor,
            TargetPreviews = targetPreviews,
            SummaryText = summary,
            SummaryHex = "C8DCFF"
        };
    }

    private static List<LilyRollPreviewResult> EvaluateSingleEnemySaveOrRequiem(
        Player player,
        LilyCardModel lilyCard,
        Creature enemy,
        IReadOnlyList<int> liveQ,
        bool isRequiem,
        int hits,
        int minDc,
        int maxDc,
        bool saveHasDamage,
        LilySaveSuccessEffect saveSuccessEffect,
        List<LilyQueuePreviewSpan>? spansOut,
        int qCount,
        out int cursor)
    {
        cursor = 0;
        List<LilyRollPreviewResult> results = new();

        if (isRequiem)
        {
            ICombatState? combatState = player.Creature.CombatState;
            IRunState runState = combatState?.RunState ?? player.RunState;
            RoomType roomType = combatState != null
                ? LilyCharismaSystem.ResolveEnemyRoomTypeForCcib(runState, combatState)
                : RoomType.Monster;
            int? ccDc = LilyCharismaSystem.GetInBattleDc(runState.CurrentActIndex, roomType, enemy.Monster);
            if (ccDc.HasValue)
            {
                int ccAdv = LilyStatService.GetCharismaCheckAdvantageLevel(player);
                int ccDice = 1 + Math.Abs(ccAdv);
                (int ccMin, int ccMax) = LilyStatService.GetCharismaBonusRange(player, consume: true, isInBattle: true);
                if (lilyCard.IsUpgraded)
                {
                    ccMin += 1;
                    ccMax += 4;
                }
                LilyRollPreviewResult ccRoll = EvaluateCharismaSlice(liveQ, cursor, ccDice, ccAdv, ccMin, ccMax, ccDc.Value);
                if (spansOut != null)
                {
                    AppendSpanIfVisible(spansOut, qCount, cursor, ccDice, "CC", lilyCard.Title);
                }
                cursor += ccDice;
                results.Add(ccRoll);

                if (ccRoll.Verdict == LilyCheckPreviewVerdict.Land)
                {
                    // 魅力收服必然成功时目标直接阵亡，不再进行后续豁免检定。
                    return results;
                }
            }
        }

        int initialTrain = enemy.GetPowerAmount<LilyTrainDisadvantagePower>();
        int trainLeft = initialTrain;
        int pendingPenalty = GetPendingSavePenalty(enemy, player);
        bool penaltyAvailable = pendingPenalty > 0;
        for (int h = 0; h < hits; h++)
        {
            int advLevel = ComputeSaveAdvantageLevel(player, enemy, initialTrain, trainLeft);
            int diceCount = 1 + Math.Abs(advLevel);
            int usedPenalty = penaltyAvailable ? pendingPenalty : 0;
            LilyRollPreviewResult roll = EvaluateSaveSlice(
                player, enemy, liveQ, cursor, diceCount, advLevel, usedPenalty, minDc, maxDc, saveHasDamage, saveSuccessEffect);
            if (spansOut != null)
            {
                string lbl = isRequiem ? "S" : (hits > 1 ? $"C·{h + 1}" : "C");
                AppendSpanIfVisible(spansOut, qCount, cursor, diceCount, lbl, lilyCard.Title);
            }
            cursor += diceCount;
            results.Add(roll);
            penaltyAvailable = false;
            if (trainLeft > 0) trainLeft--;
        }

        return results;
    }

    private static int GetSaveCardBaseDc(Player player, LilyCardModel lilyCard, out int extraDcMin, out int extraDcMax)
    {
        extraDcMin = 0;
        extraDcMax = 0;
        switch (lilyCard)
        {
            case LilyBlindShot:
                return lilyCard.IsUpgraded ? 12 : 10;
            case LilyCureFear:
                (extraDcMin, extraDcMax) = LilyStatService.GetCharismaBonusRange(player, consume: false, isInBattle: true);
                return lilyCard.IsUpgraded ? 14 : 10;
            case LilyDisintegrate:
                return lilyCard.IsUpgraded ? 17 : 15;
            case LilyDreamBlend:
                return lilyCard.IsUpgraded ? 18 : 16;
            case LilyExtraction:
                return lilyCard.IsUpgraded ? 15 : 12;
            case LilyRestInEndlessLight:
                return 16;
            case LilySleepyPerfume:
                return 13;
            case LilyShoot:
                return 14;
            case LilyRpg:
                return lilyCard.IsUpgraded ? 18 : 14;
            case LilyStationPutsch:
                return 15;
            case LilyRequiemInADream:
                return lilyCard.IsUpgraded ? 18 : 16;
            case LilyNiceCat:
                return lilyCard.IsUpgraded ? 17 : 14;
            default:
                return 0;
        }
    }

    private static (bool HasDamage, LilySaveSuccessEffect OnSaveSuccess) GetSaveCardDamageSpec(LilyCardModel card) => card switch
    {
        LilyBlindShot or LilyDisintegrate or LilyExtraction or LilyRequiemInADream or LilyRpg or LilyShoot =>
            (true, LilySaveSuccessEffect.HalfDamage),
        LilyRestInEndlessLight or LilyStationPutsch =>
            (true, LilySaveSuccessEffect.NoDamage),
        _ => (false, LilySaveSuccessEffect.NoDamage)
    };

    private static bool IsSaveSkillCard(LilyCardModel card, out bool isAoE)
    {
        isAoE = card is LilyRpg or LilyStationPutsch || (card is LilyNiceCat && card.IsUpgraded);
        return isAoE || card is LilyBlindShot or LilyCureFear or LilyDisintegrate or LilyDreamBlend
            or LilyExtraction or LilyRequiemInADream or LilyRestInEndlessLight or LilyShoot or LilySleepyPerfume or LilyNiceCat;
    }

    private static LilyCardQueuePreview BuildHoldOnToThisLuckPreview(
        Player player,
        LilyCardModel lilyCard,
        IReadOnlyList<int> liveQ)
    {
        int qCount = liveQ.Count;
        int dc = lilyCard.IsUpgraded ? 16 : 18;
        int cursor = 0;
        List<LilyQueuePreviewSpan> spans = new();
        bool hasNat1Reroll = LilyStatService.HasNat1RerollProvider(player, player.Creature);

        // 1) 战内魅力检定
        int ccAdv = LilyStatService.GetCharismaCheckAdvantageLevel(player);
        int ccDice = 1 + Math.Abs(ccAdv);
        (int ccMin, int ccMax) = LilyStatService.GetCharismaBonusRange(player, consume: true, isInBattle: true);
        LilyRollPreviewResult ccRoll = EvaluateCharismaSlice(liveQ, cursor, ccDice, ccAdv, ccMin, ccMax, dc);
        AppendSpanIfVisible(spans, qCount, cursor, ccDice, "CC", lilyCard.Title);
        cursor += ccDice;
        if (ccRoll.Verdict != LilyCheckPreviewVerdict.Land)
        {
            // 2) 自身豁免检定（higherIsBetterForPlayer: true）
            int initialTrain = player.Creature.GetPowerAmount<LilyTrainDisadvantagePower>();
            int trainLeft = initialTrain;
            int saveAdv = LilyStatService.GetAdvantageLevel(player, player.Creature, LilyRollKind.Save);
            int saveDice = 1 + Math.Abs(saveAdv);
            LilyRollPreviewResult saveRoll = EvaluateSelfCheckSlice(
                liveQ, cursor, saveDice, saveAdv,
                LilyStatService.GetSaveBonus(player.Creature),
                LilyStatService.GetSaveRollBonusRange(player.Creature),
                dc, isCritOnNaturalOrThreshold: false, critThreshold: 20, hasNat1Reroll);
            AppendSpanIfVisible(spans, qCount, cursor, saveDice, "S", lilyCard.Title);
            cursor += saveDice;
            if (trainLeft > 0) trainLeft--;

            if (saveRoll.Verdict != LilyCheckPreviewVerdict.Land)
            {
                // 3) 无目标攻击检定（vs AC 18/16）
                int atkAdv = trainLeft > 0 || initialTrain <= 0
                    ? LilyStatService.GetAttackAdvantageLevel(player, player.Creature, target: null)
                    : ComputeAttackAdvantageLevel(player, player.Creature, player.Creature, 0, 0, 0, 0, initialTrain, trainLeft);
                int atkDice = 1 + Math.Abs(atkAdv);
                int critThreshold = LilyStatService.GetAttackCritThreshold(player.Creature);
                AppendSpanIfVisible(spans, qCount, cursor, atkDice, "A", lilyCard.Title);
                cursor += atkDice;
                _ = critThreshold;
            }
        }

        return new LilyCardQueuePreview
        {
            QueueSpans = spans,
            TotalConsumedDice = cursor,
            SummaryText = ResolveUiText("QUEUE_PREVIEW_HOLD_LUCK", $"Check chain (DC {dc}) · uses {cursor} dice", ("Dc", dc), ("Count", cursor)),
            SummaryHex = "C8DCFF"
        };
    }

    private static LilyRollPreviewResult EvaluateSelfCheckSlice(
        IReadOnlyList<int> liveQ,
        int startIdx,
        int diceCount,
        int advLevel,
        int flatBonus,
        (int Min, int Max) randRange,
        int dc,
        bool isCritOnNaturalOrThreshold,
        int critThreshold,
        bool hasNat1Reroll)
    {
        if (startIdx + diceCount > liveQ.Count)
        {
            return new LilyRollPreviewResult(false, false, LilyCheckPreviewVerdict.Uncertain, false, 0, 0, 0, dc, dc, diceCount, false, false, false, true);
        }
        int[] slice = new int[diceCount];
        for (int i = 0; i < diceCount; i++)
        {
            slice[i] = liveQ[startIdx + i];
        }
        LilyD20RollResult eval = LilyDice.EvaluateD20Rolls(slice, advLevel, modifier: 0, dc: dc, higherIsBetterForPlayer: true);
        int minTotal = eval.NaturalRoll + flatBonus + randRange.Min;
        int maxTotal = eval.NaturalRoll + flatBonus + randRange.Max;

        LilyCheckPreviewVerdict verdict;
        if (eval.IsNat1)
        {
            verdict = hasNat1Reroll ? LilyCheckPreviewVerdict.Uncertain : LilyCheckPreviewVerdict.Miss;
        }
        else if (eval.IsNat20 || (isCritOnNaturalOrThreshold && eval.NaturalRoll >= critThreshold) || minTotal >= dc)
        {
            verdict = LilyCheckPreviewVerdict.Land;
        }
        else if (maxTotal < dc)
        {
            verdict = LilyCheckPreviewVerdict.Miss;
        }
        else
        {
            verdict = LilyCheckPreviewVerdict.Uncertain;
        }
        return new LilyRollPreviewResult(false, false, verdict, eval.IsNat20, eval.NaturalRoll, minTotal, maxTotal, dc, dc, diceCount, eval.IsNat1, eval.IsNat20, false, false);
    }

    private static int GetPendingSavePenalty(Creature target, Player caster)
    {
        int total = 0;
        foreach (LilySavePenaltyPower p in target.GetPowerInstances<LilySavePenaltyPower>())
        {
            if (p.CasterPlayer == caster && p.Amount > 0)
            {
                total += p.Amount;
            }
        }
        return total;
    }

    private static int ComputeAttackAdvantageLevel(
        Player player,
        Creature attacker,
        Creature? target,
        int initialFeint,
        int feintLeft,
        int initialFm,
        int fmLeft,
        int initialTrain,
        int trainLeft)
    {
        bool lostTransient = (initialFeint > 0 && feintLeft <= 0) ||
                             (initialFm > 0 && fmLeft <= 0) ||
                             (initialTrain > 0 && trainLeft <= 0);
        if (!lostTransient)
        {
            return LilyStatService.GetAttackAdvantageLevel(player, attacker, target);
        }

        int adv = 0;
        int dis = 0;
        foreach (RelicModel relic in player.Relics)
        {
            if (relic is ILilyAdvantageProvider p)
            {
                adv += p.GetAdvantageSources(player, attacker, LilyRollKind.AttackRoll);
                dis += p.GetDisadvantageSources(player, attacker, LilyRollKind.AttackRoll);
            }
        }
        foreach (PowerModel power in attacker.Powers)
        {
            if (power is LilyFeintPower && feintLeft <= 0) continue;
            if (power is ILilyAdvantageProvider p)
            {
                adv += p.GetAdvantageSources(player, attacker, LilyRollKind.AttackRoll);
                dis += p.GetDisadvantageSources(player, attacker, LilyRollKind.AttackRoll);
            }
        }
        if (target != null)
        {
            foreach (PowerModel power in target.Powers)
            {
                if (power is ILilyOpponentAdvantageProvider op)
                {
                    adv += op.GetOpponentAdvantageSources(target, attacker, LilyRollKind.AttackRoll);
                    dis += op.GetOpponentDisadvantageSources(target, attacker, LilyRollKind.AttackRoll);
                }
            }
        }

        int stackDiff = target != null
            ? LilyDice.ResolveAdvantageLevel(LilyStatService.GetAdvantage(attacker), LilyStatService.GetAdvantage(target))
            : LilyStatService.GetAdvantage(attacker);
        foreach (RelicModel relic in player.Relics)
        {
            if (relic is ILilyContextualAdvantageModifier mod)
            {
                stackDiff += mod.GetContextualAdvantageDelta(attacker, LilyRollKind.AttackRoll, target);
            }
        }
        foreach (PowerModel power in attacker.Powers)
        {
            if (power is LilyFirstMeetingChargePower && fmLeft <= 0) continue;
            if (power is ILilyContextualAdvantageModifier mod)
            {
                stackDiff += mod.GetContextualAdvantageDelta(attacker, LilyRollKind.AttackRoll, target);
            }
        }
        if (target != null)
        {
            foreach (PowerModel power in target.Powers)
            {
                if (power is ILilyContextualAdvantageModifier mod)
                {
                    stackDiff += mod.GetOpponentContextualAdvantageDelta(target, attacker, LilyRollKind.AttackRoll);
                }
            }
        }
        if (trainLeft > 0)
        {
            return Math.Min(-1, stackDiff);
        }
        if (adv > 0 || dis > 0)
        {
            if (adv == dis) return 0;
            return adv > dis ? Math.Max(1, stackDiff) : Math.Min(-1, stackDiff);
        }
        return stackDiff;
    }

    private static int ComputeSaveAdvantageLevel(Player caster, Creature target, int initialTrain, int trainLeft)
    {
        if (!(initialTrain > 0 && trainLeft <= 0))
        {
            return LilyStatService.GetAdvantageLevel(target.Player, target, LilyRollKind.Save, caster.Creature);
        }

        int adv = 0;
        int dis = 0;
        foreach (PowerModel power in target.Powers)
        {
            if (power is ILilyAdvantageProvider p)
            {
                adv += p.GetAdvantageSources(target.Player, target, LilyRollKind.Save);
                dis += p.GetDisadvantageSources(target.Player, target, LilyRollKind.Save);
            }
        }
        foreach (RelicModel relic in caster.Relics)
        {
            if (relic is ILilyOpponentAdvantageProvider op)
            {
                adv += op.GetOpponentAdvantageSources(caster.Creature, target, LilyRollKind.Save);
                dis += op.GetOpponentDisadvantageSources(caster.Creature, target, LilyRollKind.Save);
            }
        }
        foreach (PowerModel power in caster.Creature.Powers)
        {
            if (power is ILilyOpponentAdvantageProvider op)
            {
                adv += op.GetOpponentAdvantageSources(caster.Creature, target, LilyRollKind.Save);
                dis += op.GetOpponentDisadvantageSources(caster.Creature, target, LilyRollKind.Save);
            }
        }

        int stackDiff = LilyDice.ResolveAdvantageLevel(LilyStatService.GetAdvantage(target), LilyStatService.GetAdvantage(caster.Creature));
        foreach (PowerModel power in target.Powers)
        {
            if (power is ILilyContextualAdvantageModifier mod)
            {
                stackDiff += mod.GetContextualAdvantageDelta(target, LilyRollKind.Save, caster.Creature);
            }
        }
        foreach (RelicModel relic in caster.Relics)
        {
            if (relic is ILilyContextualAdvantageModifier mod)
            {
                stackDiff += mod.GetOpponentContextualAdvantageDelta(caster.Creature, target, LilyRollKind.Save);
            }
        }
        foreach (PowerModel power in caster.Creature.Powers)
        {
            if (power is ILilyContextualAdvantageModifier mod)
            {
                stackDiff += mod.GetOpponentContextualAdvantageDelta(caster.Creature, target, LilyRollKind.Save);
            }
        }
        if (adv > 0 || dis > 0)
        {
            if (adv == dis) return 0;
            return adv > dis ? Math.Max(1, stackDiff) : Math.Min(-1, stackDiff);
        }
        return stackDiff;
    }

    private static LilyRollPreviewResult EvaluateAttackSlice(
        Player player,
        Creature target,
        IReadOnlyList<int> effectiveQ,
        LilyPreRolledDiceController queueCtrl,
        int startIdx,
        int diceCount,
        int advLevel,
        int cardAtkOffset,
        bool hasGateRelic,
        bool hasNat1Reroll)
    {
        int targetAc = LilyStatService.GetArmorClass(target);
        bool mustCrit = LilyStatService.IsAttackMustCrit(player, player.Creature, target);

        if (target.HasPower<LilySomnoireHiddenPower>())
        {
            return new LilyRollPreviewResult(false, false, LilyCheckPreviewVerdict.Miss, false, 0, 0, 0, targetAc, targetAc, diceCount, false, false, false, false);
        }

        if (startIdx + diceCount > effectiveQ.Count)
        {
            LilyCheckPreviewVerdict ov = mustCrit ? LilyCheckPreviewVerdict.Land : LilyCheckPreviewVerdict.Uncertain;
            return new LilyRollPreviewResult(false, false, ov, mustCrit, 0, 0, 0, targetAc, targetAc, diceCount, false, false, false, true);
        }

        int[] slice = new int[diceCount];
        bool triggeredGate = false;
        for (int i = 0; i < diceCount; i++)
        {
            slice[i] = effectiveQ[startIdx + i];
            if (hasGateRelic && queueCtrl.IsGateMarkedAt(startIdx + i))
            {
                triggeredGate = true;
            }
        }

        LilyD20RollResult eval = LilyDice.EvaluateD20Rolls(slice, advLevel, modifier: 0, dc: targetAc, higherIsBetterForPlayer: true);
        int flatBonus = LilyStatService.GetAttackBonus(player.Creature, cardAtkOffset)
                        + (triggeredGate ? GateOfHeart.AttackRollBonus : 0);
        (int randMin, int randMax) = LilyStatService.GetAttackRollBonusRange(player, player.Creature);
        int minTotal = eval.NaturalRoll + flatBonus + randMin;
        int maxTotal = eval.NaturalRoll + flatBonus + randMax;
        int critThreshold = LilyStatService.GetAttackCritThreshold(player.Creature, target);

        LilyCheckPreviewVerdict verdict;
        bool isCrit = false;
        LilyCritPenaltyKind critPenalty = LilyCritPenaltyKind.None;
        if (mustCrit || (!eval.IsNat1 && (eval.IsNat20 || eval.NaturalRoll >= critThreshold)))
        {
            verdict = LilyCheckPreviewVerdict.Land;
            isCrit = true;
            if (eval.IsNat1 || maxTotal < targetAc)
            {
                critPenalty = LilyCritPenaltyKind.MissedRegular;
            }
        }
        else if (eval.IsNat1)
        {
            verdict = hasNat1Reroll ? LilyCheckPreviewVerdict.Uncertain : LilyCheckPreviewVerdict.Miss;
        }
        else if (minTotal >= targetAc)
        {
            verdict = LilyCheckPreviewVerdict.Land;
        }
        else if (maxTotal < targetAc)
        {
            verdict = LilyCheckPreviewVerdict.Miss;
        }
        else
        {
            verdict = LilyCheckPreviewVerdict.Uncertain;
        }

        return new LilyRollPreviewResult(
            IsSaveCheck: false,
            IsCharismaCheck: false,
            Verdict: verdict,
            IsCrit: isCrit,
            NaturalRoll: eval.NaturalRoll,
            MinTotal: minTotal,
            MaxTotal: maxTotal,
            MinTarget: targetAc,
            MaxTarget: targetAc,
            DiceCount: diceCount,
            IsNat1: eval.IsNat1,
            IsNat20: eval.IsNat20,
            TriggeredGate: triggeredGate,
            IsOverflow: false,
            CritPenalty: critPenalty);
    }

    private static LilyRollPreviewResult EvaluateSaveSlice(
        Player caster,
        Creature target,
        IReadOnlyList<int> liveQ,
        int startIdx,
        int diceCount,
        int advLevel,
        int pendingPenalty,
        int minDc,
        int maxDc,
        bool hasDamage,
        LilySaveSuccessEffect onSaveSuccess)
    {
        bool mustCrit = LilyStatService.IsAttackMustCrit(caster, caster.Creature, target);
        if (startIdx + diceCount > liveQ.Count)
        {
            LilyCheckPreviewVerdict ov = (hasDamage && mustCrit) ? LilyCheckPreviewVerdict.Land : LilyCheckPreviewVerdict.Uncertain;
            return new LilyRollPreviewResult(true, false, ov, hasDamage && mustCrit, 0, 0, 0, minDc, maxDc, diceCount, false, false, false, true);
        }

        int[] slice = new int[diceCount];
        for (int i = 0; i < diceCount; i++)
        {
            slice[i] = liveQ[startIdx + i];
        }

        LilyD20RollResult eval = LilyDice.EvaluateD20Rolls(slice, advLevel, modifier: 0, dc: minDc, higherIsBetterForPlayer: false);
        int flatBonus = LilyStatService.GetSaveBonus(target) - pendingPenalty;
        (int randMin, int randMax) = LilyStatService.GetSaveRollBonusRange(target);
        int lowTotal = eval.NaturalRoll + flatBonus + randMin;
        int highTotal = eval.NaturalRoll + flatBonus + randMax;
        int critFailThreshold = 21 - LilyStatService.GetAttackCritThreshold(caster.Creature, target);

        bool rawCrit = mustCrit || eval.IsNat1 || eval.NaturalRoll <= critFailThreshold;
        bool definitelyFailed = !eval.IsNat20 && (eval.IsNat1 || highTotal < minDc);
        bool definitelyPassed = eval.IsNat20 || (!eval.IsNat1 && lowTotal >= maxDc);

        LilyCheckPreviewVerdict verdict;
        bool isCrit = hasDamage && rawCrit;
        LilyCritPenaltyKind critPenalty = LilyCritPenaltyKind.None;
        if (isCrit)
        {
            verdict = LilyCheckPreviewVerdict.Land;
            if (definitelyPassed)
            {
                critPenalty = onSaveSuccess == LilySaveSuccessEffect.HalfDamage
                    ? LilyCritPenaltyKind.SavedHalf
                    : LilyCritPenaltyKind.MissedRegular;
            }
        }
        else if (definitelyFailed)
        {
            verdict = LilyCheckPreviewVerdict.Land;
        }
        else if (definitelyPassed)
        {
            verdict = LilyCheckPreviewVerdict.Miss;
        }
        else
        {
            verdict = LilyCheckPreviewVerdict.Uncertain;
        }

        return new LilyRollPreviewResult(
            IsSaveCheck: true,
            IsCharismaCheck: false,
            Verdict: verdict,
            IsCrit: isCrit,
            NaturalRoll: eval.NaturalRoll,
            MinTotal: lowTotal,
            MaxTotal: highTotal,
            MinTarget: minDc,
            MaxTarget: maxDc,
            DiceCount: diceCount,
            IsNat1: eval.IsNat1,
            IsNat20: eval.IsNat20,
            TriggeredGate: false,
            IsOverflow: false,
            CritPenalty: critPenalty);
    }

    private static LilyRollPreviewResult EvaluateCharismaSlice(
        IReadOnlyList<int> liveQ,
        int startIdx,
        int diceCount,
        int advLevel,
        int minBonus,
        int maxBonus,
        int dc)
    {
        if (startIdx + diceCount > liveQ.Count)
        {
            return new LilyRollPreviewResult(false, true, LilyCheckPreviewVerdict.Uncertain, false, 0, 0, 0, dc, dc, diceCount, false, false, false, true);
        }

        int[] slice = new int[diceCount];
        for (int i = 0; i < diceCount; i++)
        {
            slice[i] = liveQ[startIdx + i];
        }

        LilyD20RollResult eval = LilyDice.EvaluateD20Rolls(slice, advLevel, modifier: 0, dc: dc, higherIsBetterForPlayer: true);
        int minTotal = eval.NaturalRoll + minBonus;
        int maxTotal = eval.NaturalRoll + maxBonus;

        LilyCheckPreviewVerdict verdict;
        bool isCrit = false;
        if (eval.IsNat1)
        {
            verdict = LilyCheckPreviewVerdict.Miss;
        }
        else if (eval.IsNat20)
        {
            verdict = LilyCheckPreviewVerdict.Land;
            isCrit = true;
        }
        else if (minTotal >= dc)
        {
            verdict = LilyCheckPreviewVerdict.Land;
        }
        else if (maxTotal < dc)
        {
            verdict = LilyCheckPreviewVerdict.Miss;
        }
        else
        {
            verdict = LilyCheckPreviewVerdict.Uncertain;
        }

        return new LilyRollPreviewResult(
            IsSaveCheck: false,
            IsCharismaCheck: true,
            Verdict: verdict,
            IsCrit: isCrit,
            NaturalRoll: eval.NaturalRoll,
            MinTotal: minTotal,
            MaxTotal: maxTotal,
            MinTarget: dc,
            MaxTarget: dc,
            DiceCount: diceCount,
            IsNat1: eval.IsNat1,
            IsNat20: eval.IsNat20,
            TriggeredGate: false,
            IsOverflow: false);
    }

    private static void AppendSpanIfVisible(
        List<LilyQueuePreviewSpan> spans,
        int qCount,
        int startIdx,
        int diceCount,
        string label,
        string cardTitle)
    {
        if (startIdx >= qCount || diceCount <= 0)
        {
            return;
        }
        int endIdx = Math.Min(startIdx + diceCount - 1, qCount - 1);
        string tip = ResolveUiText("QUEUE_PREVIEW_CARD_SPAN_TIP",
            $"{cardTitle} (uses {diceCount} d20)", ("Name", cardTitle), ("Count", diceCount));
        spans.Add(new LilyQueuePreviewSpan(startIdx, endIdx, diceCount, label, tip));
    }

    private static string BuildSingleRollSummary(
        bool isAttack,
        int advLevel,
        int consume,
        LilyRollPreviewResult roll,
        int qCount)
    {
        string kind = isAttack
            ? ResolveUiText("QUEUE_PREVIEW_ROLL_KIND_ATK", "ATK")
            : ResolveUiText("QUEUE_PREVIEW_ROLL_KIND_SAVE", "SAVE");
        string mode = advLevel > 0
            ? ResolveUiText("QUEUE_PREVIEW_ADV_TAG", $"ADV+{advLevel}", ("Level", advLevel))
            : advLevel < 0
                ? ResolveUiText("QUEUE_PREVIEW_DIS_TAG", $"DIS{advLevel}", ("Level", advLevel))
                : ResolveUiText("QUEUE_PREVIEW_FLAT_TAG", "1d20");
        string pickText = roll.IsOverflow
            ? ResolveUiText("QUEUE_PREVIEW_OVERFLOW", $">queue (+{consume - qCount})", ("Extra", consume - qCount))
            : roll.NaturalRoll.ToString();

        return ResolveUiText("QUEUE_PREVIEW_ROLL_LINE",
            $"{kind} ({mode}) · {consume}d20 → {pickText}",
            ("Kind", kind), ("Mode", mode), ("Count", consume), ("Pick", pickText));
    }

    private static string ResolveUiText(string key, string fallback, params (string Name, object Value)[] args)
    {
        try
        {
            LocString loc = new("lily_ui", key);
            if (loc.Exists())
            {
                foreach ((string name, object val) in args)
                {
                    switch (val)
                    {
                        case int iv:
                            loc.Add(name, iv);
                            break;
                        case string sv:
                            loc.Add(name, sv);
                            break;
                        default:
                            loc.Add(name, val?.ToString() ?? string.Empty);
                            break;
                    }
                }
                return loc.GetFormattedText();
            }
        }
        catch
        {
        }
        return fallback;
    }
}
