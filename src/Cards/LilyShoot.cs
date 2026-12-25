using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Lily.Mechanics;
using Lily.Powers;
using Lily.Relics;
using Lily.Visuals;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace Lily.Cards;

/// <summary>
/// 28. Shoot（射击）：罕见技能，1 费，消耗 1 瓶调香瓶；
/// 造成 2d12 伤害（豁免 DC 14）；可升级 3 次，每次升级额外造成一次 2d10 伤害，每次伤害独立进行豁免检定。
/// </summary>
public sealed class LilyShoot : LilyCardModel
{
    public LilyShoot()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    public override int MaxUpgradeLevel => 3;

    public override int PerfumeBottleCost => 1;

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyShoot.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new IntVar("ExtraHits", 0) };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-PERFUME_BOTTLE");

    protected override void OnUpgrade()
    {
        DynamicVars["ExtraHits"].UpgradeValueBy(1m);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        if (!TrySpendPerfumeBottles(cardPlay))
        {
            return;
        }

        await LilySavingThrowSystem.ResolveSaveSkillAsync(
            choiceContext,
            this,
            cardPlay,
            new[] { cardPlay.Target },
            new LilySaveSkillSpec(14, LilySaveSuccessEffect.HalfDamage, new LilyDiceExpression(2, 12)));

        int extraHits = CurrentUpgradeLevel;
        for (int i = 0; i < extraHits; i++)
        {
            if (cardPlay.Target.IsDead || CombatManager.Instance.IsOverOrEnding)
            {
                break;
            }
            await LilySavingThrowSystem.ResolveSaveSkillAsync(
                choiceContext,
                this,
                cardPlay,
                new[] { cardPlay.Target },
                new LilySaveSkillSpec(14, LilySaveSuccessEffect.HalfDamage, new LilyDiceExpression(2, 10)));
        }
    }
}
