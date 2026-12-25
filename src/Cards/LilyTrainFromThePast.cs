using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Lily.Mechanics;
using Lily.Powers;
using Lily.Relics;
using Lily.Visuals;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace Lily.Cards;

/// <summary>
/// 40. Train from the Past（来自过往的列车）：普通技能，0 费；
/// 从弃牌堆选择 1（升级后 2）张牌加入手牌（不可选择「来自过往的列车」或「我明白，要向前看」）。
/// </summary>
public sealed class LilyTrainFromThePast : LilyCardModel
{
    public LilyTrainFromThePast()
        : base(0, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyTrainFromThePast.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new CardsVar(1) };

    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(1m);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int maxHandRoom = CardPile.MaxCardsInHand - PileType.Hand.GetPile(Owner).Cards.Count;
        int want = Math.Min(DynamicVars.Cards.IntValue, maxHandRoom);
        CardPile discardPile = PileType.Discard.GetPile(Owner);
        Func<CardModel, bool> filter = c => c is not LilyTrainFromThePast && c is not LilyIMustLookAhead;
        int eligibleCount = discardPile.Cards.Count(filter);
        int pickCount = Math.Min(want, eligibleCount);
        if (pickCount <= 0)
        {
            return;
        }

        List<CardModel> picked = (await CardSelectCmd.FromCombatPile(
            choiceContext,
            discardPile,
            Owner,
            new CardSelectorPrefs(SelectionScreenPrompt, pickCount),
            filter)).ToList();

        if (picked.Count > 0)
        {
            await CardPileCmd.Add(picked, PileType.Hand);
        }
    }
}
