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
/// 55. Hollow Point（中空弹）：稀有能力，1 费；
/// 当你的攻击命中敌人时，使该敌人在本轮剩余时间内受你触发的重击阈值 -2（升级后 -3，每次命中可叠加）。
/// </summary>
public sealed class LilyHollowPoint : LilyCardModel
{
    public LilyHollowPoint()
        : base(1, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyHollowPoint.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new IntVar("CritReduction", 2) };

    protected override void OnUpgrade()
    {
        DynamicVars["CritReduction"].UpgradeValueBy(1m);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int amount = IsUpgraded ? 3 : 2;
        await PowerCmd.Apply<LilyExplosiveBulletPower>(choiceContext, Owner.Creature, amount, Owner.Creature, this);
    }
}
