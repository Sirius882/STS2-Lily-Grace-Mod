using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Lily.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;

namespace Lily.Cards;

/// <summary>
/// 80. Cherish Your Instrument（珍惜你的乐器）：罕见技能，1 费，消耗；
/// 抽 2 张牌，结束你的回合，将手中的所有牌保留 1 回合（升级后以此法保留的手牌在下回合费用 -1，最低为 0）。
/// </summary>
public sealed class LilyCherishYourInstrument : LilyCardModel
{
    public LilyCherishYourInstrument()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { CardKeyword.Exhaust };

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyCherishYourInstrument.webp";

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        new IHoverTip[] { HoverTipFactory.FromKeyword(CardKeyword.Retain) };

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CardPileCmd.Draw(choiceContext, 2m, Owner);
        await PowerCmd.Apply<RetainHandPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);

        if (IsUpgraded)
        {
            List<CardModel> handCards = PileType.Hand.GetPile(Owner).Cards.Where(c => c != this).ToList();
            if (handCards.Count > 0)
            {
                LilyCherishInstrumentPower? existing = Owner.Creature.GetPower<LilyCherishInstrumentPower>();
                if (existing != null)
                {
                    existing.TrackRetainedCards(handCards);
                    await PowerCmd.Apply(choiceContext, existing, Owner.Creature, 1m, Owner.Creature, this);
                }
                else
                {
                    LilyCherishInstrumentPower power = (LilyCherishInstrumentPower)ModelDb
                        .Power<LilyCherishInstrumentPower>()
                        .ToMutable();
                    power.TrackRetainedCards(handCards);
                    await PowerCmd.Apply(choiceContext, power, Owner.Creature, 1m, Owner.Creature, this);
                }
            }
        }

        PlayerCmd.EndTurn(Owner, canBackOut: false);
    }
}
