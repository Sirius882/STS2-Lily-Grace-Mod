using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Lily.Mechanics;
using Lily.Monsters;
using Lily.Powers;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace Lily.Cards;

/// <summary>
/// 71. May My Reverie Never End（愿我的美梦永不落幕）：普通能力，1 费（升级后固有）；
/// 你的回合开始时，如果你正在专注，获得 1 点能量。
/// </summary>
public sealed class LilyMayMyReverieNeverEnd : LilyCardModel
{
    public LilyMayMyReverieNeverEnd()
        : base(1, CardType.Power, CardRarity.Common, TargetType.Self)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyMayMyReverieNeverEnd.webp";

    protected override IEnumerable<IHoverTip> ExtraHoverTips
    {
        get
        {
            List<IHoverTip> tips = LilyCardBuffHelpers.BuildStaticTips("LILY-FOCUS").ToList();
            tips.Add(HoverTipFactory.ForEnergy(this));
            return tips;
        }
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Innate);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<LilyTbd1Power>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }
}
