using System.Collections.Generic;
using System.Threading.Tasks;
using Lily.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;

namespace Lily.Cards;

/// <summary>
/// 战地施法者（War Caster）：稀有能力，1 费（升级后固有）；
/// 你可以同时专注 2 个效果。
/// </summary>
public sealed class LilyWarCaster : LilyCardModel
{
    public LilyWarCaster()
        : base(1, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyWarCaster.webp";

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-FOCUS");

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Innate);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<LilyWarCasterPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }
}
