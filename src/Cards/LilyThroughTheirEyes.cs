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
/// 57. Through Their Eyes（带上他们的眼睛）：罕见技能，2 费，消耗 1 瓶调香瓶；
/// 永久获得 +1（升级后打出时掷 1d2）战前魅力检定（CCbB）加值（通过隐藏持久遗物跨保存/读档保留）。
/// </summary>
public sealed class LilyThroughTheirEyes : LilyCardModel
{
    public LilyThroughTheirEyes()
        : base(2, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    public override int PerfumeBottleCost => 1;

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyThroughTheirEyes.webp";

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-PERFUME_BOTTLE", "LILY-CHARISMA_CHECK");

    protected override void OnUpgrade()
    {
    }

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!TrySpendPerfumeBottles(cardPlay))
        {
            return Task.CompletedTask;
        }

        int bonus = 1;
        if (IsUpgraded)
        {
            Rng rng = LilyDice.GetDeterministicRng(CombatState?.RunState ?? Owner.RunState);
            bonus = rng.NextInt(1, 3);
        }

        WatchForwardRelic.GetOrAttach(Owner).PreBattleCharismaBonus += bonus;
        return Task.CompletedTask;
    }
}
