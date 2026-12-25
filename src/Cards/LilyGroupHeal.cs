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
/// 11. Group Heal（群体治疗）：罕见技能，1 费，消耗 1 瓶调香瓶；为自身、全体队友与友方回复 1d12（升级后 1d20）生命。
/// </summary>
public sealed class LilyGroupHeal : LilyCardModel
{
    public LilyGroupHeal()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.AllAllies)
    {
    }

    public override int PerfumeBottleCost => 1;

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyGroupHeal.webp";

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-PERFUME_BOTTLE");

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
        int healAmount = LilyDice.RollDamage(rng, IsUpgraded ? new LilyDiceExpression(1, 20) : new LilyDiceExpression(1, 12));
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
