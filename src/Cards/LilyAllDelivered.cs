using System.Collections.Generic;
using System.Threading.Tasks;
using Lily.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;

namespace Lily.Cards;

/// <summary>
/// 81. All Delivered（尽数往生）：普通能力，0 费（升级后固有）；
/// 每当有实体（无论友方或敌方）死亡时，你获得 1 点能量。
/// </summary>
public sealed class LilyAllDelivered : LilyCardModel
{
    public LilyAllDelivered()
        : base(0, CardType.Power, CardRarity.Common, TargetType.Self)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyAllDelivered.webp";

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        new IHoverTip[] { HoverTipFactory.ForEnergy(this) };

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Innate);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<LilyAllDeliveredPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }
}
