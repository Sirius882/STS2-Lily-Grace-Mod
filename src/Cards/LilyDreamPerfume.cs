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
        int discardCount = await LilyQueueInteractionSystem.RequestDiscardRightmostAsync(
            Owner,
            choiceContext,
            queue,
            maxDiscard: cap,
            promptOverride: LilyQueueInteractionSystem.ResolveUiText(
                "QUEUE_OP_DISCARD_PERFUME_PROMPT",
                $"Optionally discard up to {cap} rightmost dice (≤5 and ≥16 refunds 1 Energy), then confirm",
                ("Max", cap)));
        if (discardCount > 0)
        {
            Rng rng = LilyDice.GetDeterministicRng(CombatState?.RunState ?? Owner.RunState);
            int[] discarded = await queue.DiscardRightmostAsync(choiceContext, discardCount, rng, Owner.Creature);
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
                return DiscardCount == 0
                    ? "不丢弃预掷骰"
                    : $"丢弃 {DiscardCount} 颗预掷骰";
            }
            return DiscardCount switch
            {
                0 => "Keep All Dice",
                1 => "Discard 1 Die",
                _ => $"Discard {DiscardCount} Dice"
            };
        }
    }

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
