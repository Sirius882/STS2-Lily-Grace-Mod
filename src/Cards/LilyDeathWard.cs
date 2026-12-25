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
/// 22. Death Ward（防死病房）：稀有能力，1 费，消耗 1 瓶调香瓶；
/// 本场战斗下一次任意己方单位即将死亡时，以 1 点生命存活。升级后获得固有与保留。
/// </summary>
public sealed class LilyDeathWard : LilyCardModel
{
    public LilyDeathWard()
        : base(1, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    public override int PerfumeBottleCost => 1;

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyDeathWard.webp";

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-PERFUME_BOTTLE");

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Innate);
        AddKeyword(CardKeyword.Retain);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!TrySpendPerfumeBottles(cardPlay))
        {
            return;
        }
        await PowerCmd.Apply<LilyDeathWardPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }
}
