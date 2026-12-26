using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Lily.Mechanics;
using Lily.Relics;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;

namespace Lily.Cards;

/// <summary>
/// 6. Slip the Destiny（错位的命运）：普通技能，0 费；
/// 交换预掷骰队列最右侧的 2 颗骰子；若其中任意一颗 ≤5 或 ≥16，抽 1 张牌。
/// （升级后：交换预掷骰队列任意 2 颗骰子，抽 1 张牌。）
/// </summary>
public sealed class LilyShiftTheDice : LilyCardModel
{
    public LilyShiftTheDice()
        : base(0, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    // 暂用瓶中预言卡面作为占位图，待专属原图到位后替换。
    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyBottledPortent.webp";

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-PRE_ROLLED_DICE");

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        LilyPreRolledDiceController? queue = LilyPreRolledDiceController.GetFor(Owner);
        if (queue == null || queue.Queue.Count < 2)
        {
            if (IsUpgraded)
            {
                await CardPileCmd.Draw(choiceContext, 1m, Owner);
            }
            return;
        }

        if (!IsUpgraded)
        {
            int d0 = queue.Queue[0];
            int d1 = queue.Queue[1];
            await queue.SwapDiceAsync(choiceContext, 0, 1, Owner.Creature);
            if (d0 == LilyDice.WildZeroDie || d1 == LilyDice.WildZeroDie || d0 <= 5 || d0 >= 16 || d1 <= 5 || d1 >= 16)
            {
                await CardPileCmd.Draw(choiceContext, 1m, Owner);
            }
            return;
        }

        (int IndexA, int IndexB)? pair = await LilyQueueInteractionSystem.RequestSwapTwoAsync(
            Owner,
            choiceContext,
            queue,
            LilyQueueInteractionSystem.ResolveUiText(
                "QUEUE_OP_SWAP_TWO_PROMPT",
                "Drag any die onto another die to swap them, then click Confirm"));
        if (pair.HasValue)
        {
            await queue.SwapDiceAsync(choiceContext, pair.Value.IndexA, pair.Value.IndexB, Owner.Creature);
        }
        await CardPileCmd.Draw(choiceContext, 1m, Owner);
    }
}
