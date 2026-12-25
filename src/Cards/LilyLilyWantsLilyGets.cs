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
/// 19. Lily Wants, Lily Gets（莉莉想要，莉莉得到）：普通技能，1 费；
/// 呼唤（Osty）1d20（升级后 2d10+1d6）。莉莉的 Osty 继承莉莉的 AC，且当 Osty 替莉莉挡下攻击时莉莉无需进行专注检定。
/// </summary>
public sealed class LilyLilyWantsLilyGets : LilyCardModel
{
    public LilyLilyWantsLilyGets()
        : base(1, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyLilyWantsLilyGets.webp";

    protected override IEnumerable<IHoverTip> ExtraHoverTips
    {
        get
        {
            List<IHoverTip> tips = LilyCardBuffHelpers.BuildStaticTips("LILY-ARMOR_CLASS", "LILY-FOCUS").ToList();
            tips.Add(HoverTipFactory.Static(StaticHoverTip.SummonStatic));
            return tips;
        }
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        Rng rng = LilyDice.GetDeterministicRng(CombatState?.RunState ?? Owner.RunState);
        int amount = IsUpgraded
            ? LilyDice.RollDamage(rng, new LilyDiceExpression(2, 10)) + LilyDice.RollDamage(rng, new LilyDiceExpression(1, 6))
            : LilyDice.RollDamage(rng, new LilyDiceExpression(1, 20));

        if (amount > 0)
        {
            await OstyCmd.Summon(choiceContext, Owner, amount, this);
        }
    }
}
