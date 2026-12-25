using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Lily.Mechanics;
using Lily.Powers;
using Lily.Relics;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;

namespace Lily.Cards;

/// <summary>
/// 1. Defend（防御）：基本技能，1 费；
/// 本回合获得 5（升级后 7）点 AC；你可以选择弃掉预掷骰队列最右侧的 1 颗骰子。
/// </summary>
public sealed class LilyDefend : LilyCardModel
{
    public LilyDefend()
        : base(1, CardType.Skill, CardRarity.Basic, TargetType.Self)
    {
    }

    protected override HashSet<CardTag> CanonicalTags => new() { CardTag.Defend };

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyDefend.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("AcGain", 5)
        };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-ARMOR_CLASS", "LILY-PRE_ROLLED_DICE");

    protected override void OnUpgrade()
    {
        DynamicVars["AcGain"].UpgradeValueBy(2m);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int bonusFromDawn = Owner.Creature.GetPowerAmount<LilyPhantasmEndPower>();
        int totalAc = (IsUpgraded ? 7 : 5) + Math.Max(0, bonusFromDawn);
        if (totalAc > 0)
        {
            await PowerCmd.Apply<LilyDefendTurnAcPower>(
                choiceContext,
                Owner.Creature,
                totalAc,
                Owner.Creature,
                this);
        }

        LilyPreRolledDiceController? queue = LilyPreRolledDiceController.GetFor(Owner);
        if (queue == null || queue.Queue.Count == 0)
        {
            return;
        }

        List<CardModel> choices = new(2);
        for (int n = 0; n <= 1; n++)
        {
            LilyQueueDiscardChoiceToken opt = (LilyQueueDiscardChoiceToken)ModelDb.Card<LilyQueueDiscardChoiceToken>().ToMutable();
            opt.Owner = Owner;
            opt.Configure(n, queue.Queue.Take(n).ToArray());
            choices.Add(opt);
        }

        CardModel? picked = await CardSelectCmd.FromChooseACardScreen(choiceContext, choices, Owner, canSkip: true);
        if (picked is LilyQueueDiscardChoiceToken choice && choice.DiscardCount > 0)
        {
            Rng rng = LilyDice.GetDeterministicRng(CombatState?.RunState ?? Owner.RunState);
            await queue.DiscardRightmostAsync(choiceContext, 1, rng, Owner.Creature);
        }
    }
}
