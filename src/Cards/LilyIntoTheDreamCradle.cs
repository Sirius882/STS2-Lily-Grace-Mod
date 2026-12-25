using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Lily.Mechanics;
using Lily.Powers;
using Lily.Relics;
using Lily.Visuals;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.ValueProps;

namespace Lily.Cards;

/// <summary>
/// 47. Into the Dream Cradle（坠于幻梦摇篮）：稀有能力，1 费；你的技能牌豁免 DC +6（升级后 +9）。
/// </summary>
public sealed class LilyIntoTheDreamCradle : LilyCardModel
{
    public LilyIntoTheDreamCradle()
        : base(1, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyIntoTheDreamCradle.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new IntVar("DcBonus", 6) };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-SAVING_THROW");

    protected override void OnUpgrade()
    {
        DynamicVars["DcBonus"].UpgradeValueBy(3m);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int amount = IsUpgraded ? 9 : 6;
        await PowerCmd.Apply<LilyReadyPower>(choiceContext, Owner.Creature, amount, Owner.Creature, this);
    }
}
