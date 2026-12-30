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
/// 48. You Stay Safe, Too（你也不要受伤哦）：罕见技能，1 费；所有友方本回合获得 5（升级后 7）点 AC（持续至敌方回合结束）。
/// </summary>
public sealed class LilyYouStaySafeToo : LilyCardModel, ILilyAllAlliesCard
{
    public LilyYouStaySafeToo()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.AllAllies)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyYouStaySafeToo.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new IntVar("Ac", 5) };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-ARMOR_CLASS");

    protected override void OnUpgrade()
    {
        DynamicVars["Ac"].UpgradeValueBy(2m);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ICombatState? combatState = CombatState ?? Owner.Creature.CombatState;
        if (combatState == null)
        {
            return;
        }
        int acBonus = IsUpgraded ? 7 : 5;
        foreach (Creature ally in combatState.Allies.Where(a => a.IsAlive).ToList())
        {
            await PowerCmd.Apply<LilyNoHurtToYouPower>(choiceContext, ally, acBonus, Owner.Creature, this);
        }
    }
}
