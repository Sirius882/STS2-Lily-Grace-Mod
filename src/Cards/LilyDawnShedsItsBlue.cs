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
/// 70. Dawn Sheds Its Blue（脱下蓝色军装的黎明）：罕见能力，1 费；
/// 你的基础「防御」牌获得的 AC 额外 +2（升级后 +3）。
/// </summary>
public sealed class LilyDawnShedsItsBlue : LilyCardModel
{
    public LilyDawnShedsItsBlue()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyDawnShedsItsBlue.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new IntVar("AcBonus", 2) };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-ARMOR_CLASS");

    protected override void OnUpgrade()
    {
        DynamicVars["AcBonus"].UpgradeValueBy(1m);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int bonus = IsUpgraded ? 3 : 2;
        await PowerCmd.Apply<LilyPhantasmEndPower>(choiceContext, Owner.Creature, bonus, Owner.Creature, this);
    }
}
