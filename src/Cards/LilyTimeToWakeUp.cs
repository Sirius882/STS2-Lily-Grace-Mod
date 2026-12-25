using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using Lily.Mechanics;
using Lily.Powers;
using Lily.Relics;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace Lily.Cards;

/// <summary>
/// 45. Time to Wake Up（梦，该醒了）：先古技能（尘封魔典 ITomeCard），0 费；
/// 回复 1 点能量与 1 瓶调香瓶（升级后回复 2 点能量与 1 瓶调香瓶，保留）。
/// </summary>
public sealed class LilyTimeToWakeUp : LilyCardModel, ITomeCard
{
    public LilyTimeToWakeUp()
        : base(0, CardType.Skill, CardRarity.Ancient, TargetType.Self)
    {
    }

    // 莉莉专属先古立绘采用原版事件卡面 606x852 的竖版比例，以完整契合 NCard._ancientPortrait。
    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyTimeToWakeUp.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new EnergyVar(1),
            new IntVar("PerfumeRestore", 1)
        };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-PERFUME_BOTTLE");

    protected override void OnUpgrade()
    {
        DynamicVars.Energy.UpgradeValueBy(1m);
        AddKeyword(CardKeyword.Retain);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PlayerCmd.GainEnergy(DynamicVars.Energy.IntValue, Owner);
        PerfumeBlendingBottle.GetFor(Owner)?.Replenish(DynamicVars["PerfumeRestore"].IntValue);
    }
}
