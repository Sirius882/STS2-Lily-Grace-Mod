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
/// 25. Perfume Shield（防护香药）：普通技能，0 费；本回合获得 6（升级后 8）AC，本场战斗下一次专注检定必定成功。
/// </summary>
public sealed class LilyPerfumeShield : LilyCardModel
{
    public LilyPerfumeShield()
        : base(0, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyPerfumeShield.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new IntVar("AcGain", 6) };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-ARMOR_CLASS", "LILY-FOCUS");

    protected override void OnUpgrade()
    {
        DynamicVars["AcGain"].UpgradeValueBy(2m);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int ac = IsUpgraded ? 8 : 6;
        await PowerCmd.Apply<LilyPerfumeShieldAcPower>(choiceContext, Owner.Creature, ac, Owner.Creature, this);
        await PowerCmd.Apply<LilyFocusAutoSuccessPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }
}
