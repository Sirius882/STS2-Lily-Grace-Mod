using System;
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
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;

namespace Lily.Cards;

/// <summary>
/// 9. Dream Perfume（绮梦香息）：罕见技能，1 费；
/// 抽 3（升级后 4）张牌，弃置 1 张牌。你可以从预掷骰队列最右侧丢弃至多 2（升级后 3）颗骰子（并从左侧补掷）。
/// </summary>
public sealed class LilyDreamPerfume : LilyCardModel
{
    public LilyDreamPerfume()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyDreamPerfume.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("DrawCount", 3),
            new IntVar("MaxDiscard", 2)
        };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-PRE_ROLLED_DICE");

    protected override void OnUpgrade()
    {
        DynamicVars["DrawCount"].UpgradeValueBy(1m);
        DynamicVars["MaxDiscard"].UpgradeValueBy(1m);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int drawCount = IsUpgraded ? 4 : 3;
        int maxDiscard = IsUpgraded ? 3 : 2;

        await CardPileCmd.Draw(choiceContext, drawCount, Owner);

        CardPile handPile = PileType.Hand.GetPile(Owner);
        if (handPile.Cards.Count > 0)
        {
            CardSelectorPrefs prefs = new(SelectionScreenPrompt, 1, 1);
            List<CardModel> discarded = (await CardSelectCmd.FromHandForDiscard(choiceContext, Owner, prefs, filter: null, source: this)).ToList();
            if (discarded.Count > 0)
            {
                await CardCmd.Discard(choiceContext, discarded);
            }
        }

        LilyPreRolledDiceController? queue = LilyPreRolledDiceController.GetFor(Owner);
        if (queue == null || queue.Queue.Count == 0)
        {
            return;
        }

        int cap = Math.Min(maxDiscard, queue.Queue.Count);
        List<CardModel> choices = new(cap + 1);
        for (int n = 0; n <= cap; n++)
        {
            LilyQueueDiscardChoiceToken opt = (LilyQueueDiscardChoiceToken)ModelDb.Card<LilyQueueDiscardChoiceToken>().ToMutable();
            opt.Owner = Owner;
            opt.Configure(n, queue.Queue.Take(n).ToArray());
            choices.Add(opt);
        }

        CardModel? picked;
        if (choices.Count <= 3)
        {
            picked = await CardSelectCmd.FromChooseACardScreen(choiceContext, choices, Owner, canSkip: true);
        }
        else
        {
            LocString header = new("lily_ui", "QUEUE_DISCARD_SELECT_HEADER");
            if (!header.Exists())
            {
                header = new LocString("cards", "LILY-LILY_DREAM_PERFUME.title");
            }
            CardSelectorPrefs prefs = new(header, 0, 1);
            picked = (await CardSelectCmd.FromSimpleGrid(choiceContext, choices, Owner, prefs)).FirstOrDefault();
        }
        if (picked is LilyQueueDiscardChoiceToken choice && choice.DiscardCount > 0)
        {
            Rng rng = LilyDice.GetDeterministicRng(CombatState?.RunState ?? Owner.RunState);
            int[] discarded = await queue.DiscardRightmostAsync(choiceContext, choice.DiscardCount, rng, Owner.Creature);
            if (LilyDice.MatchesHighLowPair(discarded, lowMax: 5, highMin: 16))
            {
                await PlayerCmd.GainEnergy(1m, Owner);
            }
        }
    }
}

/// <summary>
/// 预掷骰队列丢弃数量选择用 Token 牌（不进入图鉴/奖励池）。
/// </summary>
public sealed class LilyQueueDiscardChoiceToken : LilyChoiceTokenCard
{
    public int DiscardCount { get; private set; }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyDreamPerfume.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("Count", 0),
            new StringVar("DiceText", "-")
        };

    public void Configure(int count, int[] diceValues)
    {
        AssertMutable();
        DiscardCount = count;
        DynamicVars["Count"].BaseValue = count;
        ((StringVar)DynamicVars["DiceText"]).StringValue = count == 0
            ? "-"
            : string.Join(", ", diceValues);
    }
}
