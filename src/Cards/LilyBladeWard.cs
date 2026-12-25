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
/// 12. Blade Ward（剑刃防护）：普通技能，1 费；选择一个友方单位（含自身），使其 2 回合内受到攻击伤害减半（升级后额外获得 +2 AC）。
/// </summary>
public sealed class LilyBladeWard : LilyCardModel
{
    public LilyBladeWard()
        : base(1, CardType.Skill, CardRarity.Common, TargetType.AnyAlly)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyBladeWard.webp";

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        IsUpgraded ? LilyCardBuffHelpers.BuildStaticTips("LILY-ARMOR_CLASS") : Array.Empty<IHoverTip>();

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        Creature target = cardPlay.Target ?? Owner.Creature;
        await LilyCardBuffHelpers.ApplyBladeWardAsync(
            choiceContext,
            target,
            Owner.Creature,
            turns: 2,
            withAcBonus: IsUpgraded,
            sourceCard: this);
    }
}
