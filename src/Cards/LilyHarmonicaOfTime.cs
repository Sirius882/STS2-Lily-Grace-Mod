using System.Collections.Generic;
using System.Threading.Tasks;
using Lily.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace Lily.Cards;

/// <summary>
/// Harmonica of Time（时之口琴）：罕见能力，1 费（升级后获得固有）；
/// 处于专注状态时，额外获得 6（升级后 8）点 AC。
/// </summary>
public sealed class LilyHarmonicaOfTime : LilyCardModel
{
    public LilyHarmonicaOfTime()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyHarmonicaOfTime.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new IntVar("AcBonus", 6) };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-FOCUS", "LILY-ARMOR_CLASS");

    protected override void OnUpgrade()
    {
        DynamicVars["AcBonus"].UpgradeValueBy(2m);
        AddKeyword(CardKeyword.Innate);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int acBonus = IsUpgraded ? 8 : 6;
        await PowerCmd.Apply<LilyHarmonicaOfTimePower>(choiceContext, Owner.Creature, acBonus, Owner.Creature, this);
    }
}
