using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Lily.Mechanics;
using Lily.Powers;
using Lily.Visuals;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace Lily.Cards;

/// <summary>
/// 60. Dreamland of Flowers（花满梦土）：罕见能力，X 费，消耗调香瓶（X > 3 时 2 瓶，否则 1 瓶；升级后调香瓶消耗 -1）；
/// 获得 X 层永久优势。
/// </summary>
public sealed class LilyDreamlandOfFlowers : LilyCardModel
{
    public LilyDreamlandOfFlowers()
        : base(0, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override bool HasEnergyCostX => true;

    public override bool HasPerfumeBottleCost => true;

    public override int PerfumeBottleCost => IsUpgraded ? 0 : 1;

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyDreamlandOfFlowers.webp";

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-PERFUME_BOTTLE", "LILY-ADVANTAGE");

    public override int GetBasePerfumeBottleCost(int? xEnergyOverride = null)
    {
        int x;
        if (xEnergyOverride.HasValue)
        {
            x = xEnergyOverride.Value;
        }
        else if (CombatState != null && Owner?.PlayerCombatState != null)
        {
            x = Hook.ModifyXValue(CombatState, this, EnergyCost.GetAmountToSpend());
        }
        else
        {
            x = 0;
        }

        int baseCost = x > 3 ? 2 : 1;
        return IsUpgraded ? Math.Max(0, baseCost - 1) : baseCost;
    }

    protected override void OnUpgrade()
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int xValue = ResolveEnergyXValue();
        if (!TrySpendPerfumeBottles(cardPlay, xValue) || xValue <= 0)
        {
            return;
        }

        await PowerCmd.Apply<LilyPersistentAdvantagePower>(choiceContext, Owner.Creature, xValue, Owner.Creature, this);
    }
}
