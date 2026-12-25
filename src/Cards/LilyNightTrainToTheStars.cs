using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Lily.Mechanics;
using Lily.Powers;
using Lily.Visuals;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace Lily.Cards;

/// <summary>
/// 67. Night Train to the Stars（银河铁道之夜）：稀有能力，2 费（升级后 1 费）；
/// 每轮开始时，若你的优势层数严格大于场上所有存活敌人，则获得 1d4 点能量。
/// </summary>
public sealed class LilyNightTrainToTheStars : LilyCardModel
{
    public LilyNightTrainToTheStars()
        : base(2, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyNightTrainToTheStars.webp";

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-ADVANTAGE");

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<LilyWovenFairytalePower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }
}
