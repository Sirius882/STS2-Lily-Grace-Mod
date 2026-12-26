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
/// 每当你命中敌人时，使你对该敌人的重击阈值在本轮内 -1（升级后 -2），且在本场战斗剩余时间内 -1（每名敌人战斗内至多叠加 2 次，升级后 3 次）。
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
        new DynamicVar[]
        {
            new IntVar("CritReduction", 1),
            new IntVar("CombatCap", 2)
        };

    protected override void OnUpgrade()
    {
        DynamicVars["CritReduction"].UpgradeValueBy(1m);
        DynamicVars["CombatCap"].UpgradeValueBy(1m);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int roundReduction = IsUpgraded ? 2 : 1;
        int combatCap = IsUpgraded ? 3 : 2;
        LilyExplosiveBulletPower? existing = Owner.Creature.GetPower<LilyExplosiveBulletPower>();
        if (existing != null)
        {
            existing.ConfigureCombatCap(combatCap);
            await PowerCmd.Apply(choiceContext, existing, Owner.Creature, roundReduction, Owner.Creature, this);
        }
        else
        {
            LilyExplosiveBulletPower power = (LilyExplosiveBulletPower)ModelDb.Power<LilyExplosiveBulletPower>().ToMutable();
            power.ConfigureCombatCap(combatCap);
            await PowerCmd.Apply(choiceContext, power, Owner.Creature, roundReduction, Owner.Creature, this);
        }
    }
}
