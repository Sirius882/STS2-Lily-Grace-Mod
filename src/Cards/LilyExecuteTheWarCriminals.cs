using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;

namespace Lily.Cards;

/// <summary>
/// 82. Execute the War Criminals（处决战犯）：稀有技能，3 费（升级后 2 费），消耗 2 瓶调香瓶；
/// 打出时从牌组中选择 1 张牌，将该牌与本牌一同从牌组中移除。在旅程终点，你将能够处决建筑师。
/// 原预留的终局处决效果由持久化遗物记录，删牌结算后签发。
/// </summary>
public sealed class LilyExecuteTheWarCriminals : LilyCardModel
{
    private bool _playedAndRemoved;

    public LilyExecuteTheWarCriminals()
        : base(3, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    public override int PerfumeBottleCost => 2;

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyExecuteTheWarCriminals.webp";

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-PERFUME_BOTTLE");

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }

    protected override CardLocation GetResultLocationForCardPlay()
    {
        if (_playedAndRemoved)
        {
            return new CardLocation(Owner, PileType.None, CardPilePosition.Bottom);
        }
        return base.GetResultLocationForCardPlay();
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!TrySpendPerfumeBottles(cardPlay))
        {
            return;
        }

        _playedAndRemoved = true;

        CardModel? selfDeck = DeckVersion;
        List<CardModel> toRemove = new();

        if (Owner.Deck.Cards.Any(c => c != selfDeck))
        {
            IEnumerable<CardModel> picked = await CardSelectCmd.FromDeckForRemoval(
                Owner,
                new CardSelectorPrefs(CardSelectorPrefs.RemoveSelectionPrompt, 1),
                card => card != selfDeck);
            toRemove.AddRange(picked);
        }

        if (selfDeck != null && selfDeck.Pile?.Type == PileType.Deck && !toRemove.Contains(selfDeck))
        {
            toRemove.Add(selfDeck);
        }

        if (toRemove.Count > 0)
        {
            await CardPileCmd.RemoveFromDeck(toRemove);
        }
        // CardModel.OnPlayWrapper 在调用 OnPlay 之前就已计算 GetResultLocationForCardPlay，
        // 因此需在此直接将战斗中的本牌移除，避免其仍落入弃牌堆。
        await CardPileCmd.RemoveFromCombat(this, skipVisuals: false);
        Lily.Relics.WatchForwardRelic.GetOrAttach(Owner).WarrantSealed = true;
    }
}
