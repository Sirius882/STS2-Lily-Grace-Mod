using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Lily.Mechanics;
using Lily.Powers;
using Lily.Relics;
using Lily.Visuals;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.ValueProps;

namespace Lily.Cards;

/// <summary>
/// 51. Woven Phantasm（编织的梦之魇影）：罕见能力，1 费（升级后 0 费）；
/// 无论优势层数，己方攻击检定获得指定优势、要求敌方进行的豁免检定获得指定劣势；
/// 承受被攻击优势与己方豁免劣势副作用（同时持有「编织的梦之童话」时抵消全部副作用）。
/// </summary>
public sealed class LilyWovenPhantasm : LilyCardModel
{
    public LilyWovenPhantasm()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyWovenPhantasm.webp";

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-ADVANTAGE");

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<LilyFlowerInRelicsPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }
}
