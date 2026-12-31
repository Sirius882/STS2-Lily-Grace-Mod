using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using Lily.Mechanics;
using Lily.Powers;
using Lily.Relics;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.ValueProps;

namespace Lily.Cards;

/// <summary>
/// 33. Braver This Time（这次，勇敢一点）：罕见能力，1 费；
/// 每次敌方对你发动的攻击失手时，你的下次攻击检定获得 +1 优势且伤害骰 +1d6（升级后 +1d10），最多累计 3 次。
/// </summary>
public sealed class LilyBraverThisTime : LilyCardModel
{
    public LilyBraverThisTime()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyBraverThisTime.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new IntVar("DiceSides", 6) };

    protected override void OnUpgrade()
    {
        DynamicVars["DiceSides"].UpgradeValueBy(4m);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int diceSides = IsUpgraded ? 10 : 6;
        LilyFirstMeetingPower? existing = Owner.Creature.GetPower<LilyFirstMeetingPower>();
        if (existing != null)
        {
            existing.ConfigureDiceSides(diceSides);
        }
        else
        {
            LilyFirstMeetingPower power = (LilyFirstMeetingPower)ModelDb.Power<LilyFirstMeetingPower>().ToMutable();
            power.ConfigureDiceSides(diceSides);
            await PowerCmd.Apply(choiceContext, power, Owner.Creature, 1m, Owner.Creature, this);
        }
    }
}
