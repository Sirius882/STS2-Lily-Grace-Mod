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
/// 56. Mass Heal（群体医疗术）：稀有技能，2 费，消耗 1 瓶调香瓶，消耗；
/// 恢复所有存活友方单位 6d8（升级后 8d8）点生命。
/// </summary>
public sealed class LilyMassHeal : LilyCardModel
{
    public LilyMassHeal()
        : base(2, CardType.Skill, CardRarity.Rare, TargetType.AllAllies)
    {
    }

    public override int PerfumeBottleCost => 1;

    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { CardKeyword.Exhaust };

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyMassHeal.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new IntVar("HealDiceCount", 6) };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-PERFUME_BOTTLE");

    protected override void OnUpgrade()
    {
        DynamicVars["HealDiceCount"].UpgradeValueBy(2m);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!TrySpendPerfumeBottles(cardPlay))
        {
            return;
        }
        ICombatState? combatState = CombatState ?? Owner.Creature.CombatState;
        if (combatState == null)
        {
            return;
        }

        Rng rng = LilyDice.GetDeterministicRng(combatState.RunState);
        int healAmount = LilyDice.RollDamage(rng, IsUpgraded ? new LilyDiceExpression(8, 8) : new LilyDiceExpression(6, 8));
        if (healAmount <= 0)
        {
            return;
        }

        using (LilyCombatSourceContext.EnterHealer(Owner))
        {
            foreach (Creature ally in combatState.Allies.Where(a => a.IsAlive).ToList())
            {
                await CreatureCmd.Heal(ally, healAmount);
            }
        }
    }
}
