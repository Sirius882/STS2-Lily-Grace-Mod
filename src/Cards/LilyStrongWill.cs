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
/// 17. Strong Will（坚韧意志）：罕见能力，1 费；专注检定获得优势（升级后额外 +1d4）。
/// </summary>
public sealed class LilyStrongWill : LilyCardModel
{
    public LilyStrongWill()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyStrongWill.webp";

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-FOCUS");

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        LilyStrongWillPower? existing = Owner.Creature.GetPower<LilyStrongWillPower>();
        if (existing != null)
        {
            if (IsUpgraded)
            {
                existing.EnableDiceBonus();
            }
        }
        else
        {
            LilyStrongWillPower power = (LilyStrongWillPower)ModelDb.Power<LilyStrongWillPower>().ToMutable();
            if (IsUpgraded)
            {
                power.EnableDiceBonus();
            }
            await PowerCmd.Apply(choiceContext, power, Owner.Creature, 1m, Owner.Creature, this);
        }
    }
}
