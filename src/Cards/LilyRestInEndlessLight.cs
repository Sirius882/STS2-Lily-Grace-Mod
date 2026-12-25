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
/// 53. Rest in Endless Light（安息于无垠辉光）：稀有技能，2 费，消耗 2 瓶调香瓶；
/// 令目标进行豁免（基础 DC 16），失败造成 8d20（升级后 9d20）伤害（豁免成功无伤害）；
/// 若目标豁免失败，额外随机选择一名其他存活敌人造成 4d20（升级后 5d20）点无豁免伤害。
/// </summary>
public sealed class LilyRestInEndlessLight : LilyCardModel
{
    public LilyRestInEndlessLight()
        : base(2, CardType.Skill, CardRarity.Rare, TargetType.AnyEnemy)
    {
    }

    public override int PerfumeBottleCost => 2;

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyRestInEndlessLight.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("BaseDc", 16),
            new IntVar("DamageDiceCount", 8),
            new IntVar("SplashDiceCount", 4)
        };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-PERFUME_BOTTLE", "LILY-SAVING_THROW");

    protected override void OnUpgrade()
    {
        DynamicVars["DamageDiceCount"].UpgradeValueBy(1m);
        DynamicVars["SplashDiceCount"].UpgradeValueBy(1m);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        if (!TrySpendPerfumeBottles(cardPlay))
        {
            return;
        }

        Rng rng = LilyDice.GetDeterministicRng(CombatState?.RunState ?? Owner.RunState);
        LilyDiceExpression primaryDice = IsUpgraded ? new LilyDiceExpression(9, 20) : new LilyDiceExpression(8, 20);
        IReadOnlyList<LilySaveTargetResult> results = await LilySavingThrowSystem.ResolveSaveSkillAsync(
            choiceContext,
            this,
            cardPlay,
            new[] { cardPlay.Target },
            new LilySaveSkillSpec(16, LilySaveSuccessEffect.NoDamage, primaryDice),
            rng);

        if (results.Count == 0 || results[0].Saved)
        {
            return;
        }

        ICombatState? combatState = CombatState ?? Owner.Creature.CombatState;
        List<Creature> otherEnemies = combatState?.HittableEnemies
            .Where(e => e.IsAlive && e != cardPlay.Target)
            .ToList() ?? new List<Creature>();
        if (otherEnemies.Count == 0)
        {
            return;
        }

        Creature splashTarget = otherEnemies[rng.NextInt(otherEnemies.Count)];
        LilyDiceExpression splashDice = IsUpgraded ? new LilyDiceExpression(5, 20) : new LilyDiceExpression(4, 20);
        int splashDamage = LilyDice.RollDamage(rng, splashDice, isCrit: false);
        if (splashDamage > 0)
        {
            await CreatureCmd.Damage(
                choiceContext,
                new[] { splashTarget },
                splashDamage,
                ValueProp.Unpowered,
                Owner.Creature,
                this,
                cardPlay);
        }
    }
}
