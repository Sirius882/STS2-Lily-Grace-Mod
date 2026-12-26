using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Lily.Mechanics;
using Lily.Relics;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;

namespace Lily.Cards;

/// <summary>
/// 46. Run Lily, Run!（跑起来，莉莉！）：罕见技能，1 费（升级 0 费）；
/// 选择 1 名召唤友军立刻执行其当前意图并推进状态机；
/// 若其意图为攻击，你可先从队列最右侧 3 颗中任选 1 颗移至队列的任一位置。
/// </summary>
public sealed class LilyRunLilyRun : LilyCardModel
{
    public LilyRunLilyRun()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.AnyAlly)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyRunLilyRun.webp";

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-PRE_ROLLED_DICE");

    protected override bool IsPlayable
    {
        get
        {
            if (!base.IsPlayable)
            {
                return false;
            }
            ICombatState? combatState = CombatState ?? Owner?.Creature.CombatState;
            return combatState != null && combatState.Allies.Any(CanTargetCreature);
        }
    }

    public override bool CanTargetCreature(Creature target) =>
        target != null && target.IsAlive && (LilySummonSystem.IsSummonedAlly(target) || LilySummonSystem.IsPhantomAlly(target));

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target == null || !CanTargetCreature(cardPlay.Target))
        {
            return;
        }

        bool isAttackIntent = cardPlay.Target.Monster?.NextMove.Intents.Any(i => i is AttackIntent or MultiAttackIntent) == true;
        LilyPreRolledDiceController? queue = LilyPreRolledDiceController.GetFor(Owner);
        if (isAttackIntent && queue != null && queue.Queue.Count >= 2)
        {
            int srcCount = Math.Min(3, queue.Queue.Count);
            (int FromIndex, int ToIndex)? moved = await LilyQueueInteractionSystem.RequestDragMoveAsync(
                Owner,
                choiceContext,
                queue,
                prompt: LilyQueueInteractionSystem.ResolveUiText(
                    "QUEUE_OP_RUN_LILY_PROMPT",
                    "Optionally drag one of the rightmost 3 dice to any slot, then click Confirm"),
                allowNoOp: true,
                canGrabDie: (idx, _) => idx < srcCount,
                canDropAt: null,
                highlightLeftmostDropZone: false);
            if (moved.HasValue && moved.Value.FromIndex != moved.Value.ToIndex)
            {
                await queue.MoveDieToAsync(choiceContext, moved.Value.FromIndex, moved.Value.ToIndex, Owner.Creature);
            }
        }

        await LilySummonSystem.PerformSummonedAllyMoveAndAdvanceAsync(cardPlay.Target);
    }
}

/// <summary>
/// 跑起来，莉莉！目标队列位置选择 Token 牌（不进入图鉴/奖励池）。
/// </summary>
public sealed class LilyQueuePositionChoiceToken : LilyChoiceTokenCard
{
    public int TargetIndex { get; private set; }
    public int TotalCount { get; private set; }
    public int DieValue { get; private set; }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyRunLilyRun.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("Position", 1),
            new IntVar("DieValue", 1)
        };

    public override string Title
    {
        get
        {
            if (IsCanonical)
            {
                return base.Title;
            }
            string? lang = LocManager.Instance?.Language;
            if (string.Equals(lang, "zhs", StringComparison.OrdinalIgnoreCase))
            {
                if (TargetIndex == 0) return "第 1 位（最右侧）";
                if (TargetIndex == TotalCount - 1) return $"第 {TotalCount} 位（最左侧）";
                return $"第 {TargetIndex + 1} 位";
            }
            if (TargetIndex == 0) return "Slot 1 (Rightmost)";
            if (TargetIndex == TotalCount - 1) return $"Slot {TotalCount} (Leftmost)";
            return $"Slot {TargetIndex + 1}";
        }
    }

    public void Configure(int targetIndex, int totalCount, int sourceIndex, int dieValue)
    {
        AssertMutable();
        TargetIndex = targetIndex;
        TotalCount = totalCount;
        DieValue = dieValue;
        DynamicVars["Position"].BaseValue = targetIndex + 1;
        DynamicVars["DieValue"].BaseValue = dieValue;
    }
}
