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
/// 15. Nonexistent War Zone（不存在的战区）：罕见能力，1 费，消耗 1 瓶调香瓶；
/// 所有友方（含自身）获得 2 AC 并失去 1 点生命；每有 1 名除自身外获得该增益的友方，自身额外获得 1 AC。
/// 升级后：自身获得 4 AC，除自身外所有友方获得 2 AC（无生命流失），每名除自身外获得该增益的友方使自身额外获得 1 AC。
/// </summary>
public sealed class LilyNonexistentWarZone : LilyCardModel
{
    public LilyNonexistentWarZone()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    public override int PerfumeBottleCost => 1;

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyNonexistentWarZone.webp";

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-PERFUME_BOTTLE", "LILY-ARMOR_CLASS");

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

        List<Creature> allies = combatState.Allies.Where(a => a.IsAlive).ToList();
        int otherAlliesBuffed = 0;

        foreach (Creature ally in allies)
        {
            if (ally == Owner.Creature)
            {
                int selfAc = IsUpgraded ? 4 : 2;
                await PowerCmd.Apply<LilyArmorClassPower>(choiceContext, ally, selfAc, Owner.Creature, this);
            }
            else
            {
                await PowerCmd.Apply<LilyArmorClassPower>(choiceContext, ally, 2m, Owner.Creature, this);
                otherAlliesBuffed++;
            }
        }

        if (otherAlliesBuffed > 0 && Owner.Creature.IsAlive)
        {
            await PowerCmd.Apply<LilyArmorClassPower>(choiceContext, Owner.Creature, otherAlliesBuffed, Owner.Creature, this);
        }

        if (!IsUpgraded)
        {
            // Apply HP loss with dealer=null and other allies before Owner so self-lethal does not skip remaining allies
            foreach (Creature ally in allies.Where(a => a.IsAlive).OrderBy(a => a == Owner.Creature ? 1 : 0).ToList())
            {
                await CreatureCmd.Damage(
                    choiceContext,
                    new[] { ally },
                    1m,
                    ValueProp.Unblockable | ValueProp.Unpowered,
                    null,
                    this,
                    cardPlay);
            }
        }
    }
}
