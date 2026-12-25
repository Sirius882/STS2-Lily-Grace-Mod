using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using Lily.Mechanics;
using Lily.Powers;
using Lily.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;

namespace Lily.Cards;

/// <summary>
/// 1. Strike（打击）：基本攻击，1 费，造成 2d6（升级后 2d8）伤害。
/// </summary>
public sealed class LilyStrike : LilyCardModel
{
    public LilyStrike()
        : base(1, CardType.Attack, CardRarity.Basic, TargetType.AnyEnemy)
    {
    }

    protected override HashSet<CardTag> CanonicalTags => new() { CardTag.Strike };

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyStrike.webp";

    public override LilyDiceExpression? GetAttackDamageDice(CardPlay? cardPlay) =>
        IsUpgraded ? new LilyDiceExpression(2, 8) : new LilyDiceExpression(2, 6);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await BuildPiercingAwareAttack(cardPlay)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }
}
