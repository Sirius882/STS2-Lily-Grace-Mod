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
/// 7. Science in Peace（和平的科学）：普通技能，1 费；
/// 抽 2 张牌，本回合获得 5（升级后 7）点 AC；可弃掉队列最右侧至多 2 颗骰子，
/// 每弃掉 1 颗 ≥14（升级后 ≥11）的骰子额外获得 3 点 AC。
/// </summary>
public sealed class LilyScienceInPeace : LilyCardModel
{
    public LilyScienceInPeace()
        : base(1, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyScienceInPeace.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("Ac", 5),
            new IntVar("Threshold", 14)
        };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-ARMOR_CLASS", "LILY-PRE_ROLLED_DICE");

    protected override void OnUpgrade()
    {
        DynamicVars["Ac"].UpgradeValueBy(2m);
        DynamicVars["Threshold"].UpgradeValueBy(-3m);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CardPileCmd.Draw(choiceContext, 2m, Owner);
        int baseAc = IsUpgraded ? 7 : 5;
        int threshold = IsUpgraded ? 11 : 14;
        await PowerCmd.Apply<LilyScienceInPeacePower>(choiceContext, Owner.Creature, baseAc, Owner.Creature, this);

        LilyPreRolledDiceController? queue = LilyPreRolledDiceController.GetFor(Owner);
        if (queue == null || queue.Queue.Count == 0)
        {
            return;
        }

        int cap = Math.Min(2, queue.Queue.Count);
        List<CardModel> choices = new(cap + 1);
        for (int n = 0; n <= cap; n++)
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
            int[] discarded = await queue.DiscardRightmostAsync(choiceContext, choice.DiscardCount, rng, Owner.Creature);
            int bonusAc = 0;
            foreach (int raw in discarded)
            {
                if (LilyDice.ResolveWildDie(raw, higherIsBetter: true) >= threshold)
                {
                    bonusAc += 3;
                }
            }
            if (bonusAc > 0)
            {
                await PowerCmd.Apply<LilyScienceInPeacePower>(choiceContext, Owner.Creature, bonusAc, Owner.Creature, this);
            }
        }
    }
}
