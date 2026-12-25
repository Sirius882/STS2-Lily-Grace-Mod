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
/// 27. Twin Blend（双重调剂）：罕见技能，0 费，保留；
/// 本回合下一张消耗调香瓶的牌重放 1（升级后 2）次且重放不消耗调香瓶。
/// </summary>
public sealed class LilyTwinBlend : LilyCardModel
{
    public LilyTwinBlend()
        : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { CardKeyword.Retain };

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyTwinBlend.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new IntVar("ReplayCount", 1) };

    protected override IEnumerable<IHoverTip> ExtraHoverTips
    {
        get
        {
            List<IHoverTip> tips = LilyCardBuffHelpers.BuildStaticTips("LILY-PERFUME_BOTTLE").ToList();
            tips.Add(HoverTipFactory.Static(StaticHoverTip.ReplayStatic));
            return tips;
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["ReplayCount"].UpgradeValueBy(1m);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int replays = IsUpgraded ? 2 : 1;
        await PowerCmd.Apply<LilyTwinBlendPower>(choiceContext, Owner.Creature, replays, Owner.Creature, this);
    }
}
