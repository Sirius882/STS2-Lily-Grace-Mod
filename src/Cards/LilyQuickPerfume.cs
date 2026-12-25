using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Lily.Mechanics;
using Lily.Powers;
using Lily.Relics;
using Lily.Visuals;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace Lily.Cards;

/// <summary>
/// 37. Quick Perfume（快速调香）：普通技能，0 费，消耗；
/// 你的下一次召唤不消耗能量。升级后先抽 1 张牌。
/// </summary>
public sealed class LilyQuickPerfume : LilyCardModel
{
    public LilyQuickPerfume()
        : base(0, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { CardKeyword.Exhaust };

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyQuickPerfume.webp";

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (IsUpgraded)
        {
            await CardPileCmd.Draw(choiceContext, 1m, Owner);
        }
        await PowerCmd.Apply<LilyQuickPerfumePower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }
}
