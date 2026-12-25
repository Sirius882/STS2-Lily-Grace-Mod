using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using Lily.Mechanics;
using Lily.Powers;
using Lily.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;

namespace Lily.Cards;

/// <summary>
/// 3. Smell（轻嗅）：基本技能，1 费；
/// 3 回合内伤害检定 +1d4（升级后 +1d6 并抽 1 张牌），且所选单一目标优势层数 -1。
/// </summary>
public sealed class LilySmell : LilyCardModel
{
    public LilySmell()
        : base(1, CardType.Skill, CardRarity.Basic, TargetType.AnyEnemy)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilySmell.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new IntVar("DiceSides", 4) };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-ADVANTAGE");

    protected override void OnUpgrade()
    {
        DynamicVars["DiceSides"].UpgradeValueBy(2m);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        if (cardPlay.Target.IsDead)
        {
            return;
        }

        int diceSides = IsUpgraded ? 6 : 4;
        LilySmellDamagePower? existingDmg = Owner.Creature.GetPower<LilySmellDamagePower>();
        if (existingDmg != null)
        {
            existingDmg.ConfigureDiceSides(diceSides);
            int delta = Math.Max(0, 3 - existingDmg.Amount);
            if (delta > 0)
            {
                await PowerCmd.Apply(choiceContext, existingDmg, Owner.Creature, delta, Owner.Creature, this);
            }
        }
        else
        {
            LilySmellDamagePower dmgPower = (LilySmellDamagePower)ModelDb.Power<LilySmellDamagePower>().ToMutable();
            dmgPower.ConfigureDiceSides(diceSides);
            await PowerCmd.Apply(choiceContext, dmgPower, Owner.Creature, 3m, Owner.Creature, this);
        }

        await PowerCmd.Apply<LilySmellTargetPower>(choiceContext, cardPlay.Target, 3m, Owner.Creature, this);
        if (IsUpgraded)
        {
            await CardPileCmd.Draw(choiceContext, 1m, Owner);
        }
    }
}
