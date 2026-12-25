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
/// 39. I Must Look Ahead（我明白，要向前看）：普通技能，0 费；
/// 从抽牌堆选择 1（升级后 2）张牌加入手牌。
/// </summary>
public sealed class LilyIMustLookAhead : LilyCardModel
{
    public LilyIMustLookAhead()
        : base(0, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyIMustLookAhead.webp";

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
        CardPile drawPile = PileType.Draw.GetPile(Owner);
        int pickCount = Math.Min(want, drawPile.Cards.Count);
        if (pickCount <= 0)
        {
            return;
        }

        List<CardModel> picked = (await CardSelectCmd.FromCombatPile(
            choiceContext,
            drawPile,
            Owner,
            new CardSelectorPrefs(SelectionScreenPrompt, pickCount))).ToList();

        if (picked.Count > 0)
        {
            await CardPileCmd.Add(picked, PileType.Hand);
        }
    }
}
