using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using Lily.Mechanics;
using Lily.Powers;
using Lily.Relics;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.ValueProps;

namespace Lily.Cards;

/// <summary>
/// 18. First Meet（初遇）：普通技能，1 费；抽 1 张牌，本回合魅力检定 +1d8（升级后 +1d10，保留）。你可以将队列中任意 1 颗骰子移至队列任意位置。
/// </summary>
public sealed class LilyFirstMeet : LilyCardModel
{
    public LilyFirstMeet()
        : base(1, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyFirstMeet.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("DrawCount", 1),
            new IntVar("DiceSides", 8)
        };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-CHARISMA_CHECK", "LILY-PRE_ROLLED_DICE");

    protected override void OnUpgrade()
    {
        DynamicVars["DiceSides"].UpgradeValueBy(2m);
        AddKeyword(CardKeyword.Retain);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        const int drawCount = 1;
        int diceSides = IsUpgraded ? 10 : 8;

        await CardPileCmd.Draw(choiceContext, drawCount, Owner);

        LilyBraverThisTimePower? existing = Owner.Creature.GetPower<LilyBraverThisTimePower>();
        if (existing != null)
        {
            existing.AddDie(diceSides);
            await PowerCmd.Apply(choiceContext, existing, Owner.Creature, 1m, Owner.Creature, this);
        }
        else
        {
            LilyBraverThisTimePower power = (LilyBraverThisTimePower)ModelDb.Power<LilyBraverThisTimePower>().ToMutable();
            power.AddDie(diceSides);
            await PowerCmd.Apply(choiceContext, power, Owner.Creature, 1m, Owner.Creature, this);
        }

        LilyPreRolledDiceController? queue = LilyPreRolledDiceController.GetFor(Owner);
        if (queue != null && queue.Queue.Count >= 2)
        {
            (int FromIndex, int ToIndex)? moved = await LilyQueueInteractionSystem.RequestDragMoveAsync(
                Owner,
                choiceContext,
                queue,
                prompt: LilyQueueInteractionSystem.ResolveUiText(
                    "QUEUE_OP_FIRST_MEET_PROMPT",
                    "Optionally drag any 1 die to any slot in the queue, then confirm"),
                allowNoOp: true,
                canGrabDie: null,
                canDropAt: null,
                highlightLeftmostDropZone: false);
            if (moved.HasValue && moved.Value.FromIndex != moved.Value.ToIndex)
            {
                await queue.MoveDieToAsync(choiceContext, moved.Value.FromIndex, moved.Value.ToIndex, Owner.Creature);
            }
        }
    }
}
