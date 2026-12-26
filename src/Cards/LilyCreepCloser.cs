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
/// 32. Creep Closer（悄悄地靠近它）：罕见能力，1 费；
/// 你的重击阈值 -1（升级后 -2）；每当你操作预掷骰队列（丢弃、交换、移动、反转或瓶中预言交换）时，本回合下一次攻击或豁免技能重击阈值额外 -2（可叠加至触发重击或回合结束）。
/// </summary>
public sealed class LilyCreepCloser : LilyCardModel
{
    public LilyCreepCloser()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyCreepCloser.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("BaseCritReduction", 1),
            new IntVar("QueueCritBonus", 2)
        };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-PRE_ROLLED_DICE");

    protected override void OnUpgrade()
    {
        DynamicVars["BaseCritReduction"].UpgradeValueBy(1m);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int baseReduction = IsUpgraded ? 2 : 1;
        await PowerCmd.Apply<LilyCritThresholdPower>(choiceContext, Owner.Creature, baseReduction, Owner.Creature, this);
        await PowerCmd.Apply<LilyCreepCloserPower>(choiceContext, Owner.Creature, 2m, Owner.Creature, this);
    }
}
