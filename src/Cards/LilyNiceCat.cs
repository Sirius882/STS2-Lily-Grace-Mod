using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Lily.Mechanics;
using Lily.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;

namespace Lily.Cards;

/// <summary>
/// Nice Cat（豪耄）：罕见技能，1 费，消耗 1 瓶调香瓶；
/// 令目标（升级后为所有敌人）进行豁免检定（DC 14，升级后 17）。失败则使其本场战斗攻击加值 -2；
/// 若打出时该目标意图为攻击，则本回合额外 -3。
/// </summary>
public sealed class LilyNiceCat : LilyCardModel
{
    public LilyNiceCat()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    public override TargetType TargetType =>
        IsUpgraded ? TargetType.AllEnemies : base.TargetType;

    public override int PerfumeBottleCost => 1;

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyNiceCat.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("Dc", 14),
            new IntVar("CombatAtkReduce", 2),
            new IntVar("TurnAtkReduce", 3)
        };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-PERFUME_BOTTLE", "LILY-SAVING_THROW");

    protected override void OnUpgrade()
    {
        DynamicVars["Dc"].UpgradeValueBy(3m);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!TrySpendPerfumeBottles(cardPlay))
        {
            return;
        }

        IReadOnlyList<Creature> targets = ResolveEnemyTargets(cardPlay)
            .Where(t => t.IsAlive)
            .ToList();
        if (targets.Count == 0)
        {
            return;
        }

        HashSet<Creature> intendingAttack = new();
        foreach (Creature target in targets)
        {
            bool willAttack = target.Monster?.NextMove.Intents.Any(i => i is AttackIntent or MultiAttackIntent) == true;
            if (willAttack)
            {
                intendingAttack.Add(target);
            }
        }

        int baseDc = IsUpgraded ? 17 : 14;
        IReadOnlyList<LilySaveTargetResult> results = await LilySavingThrowSystem.ResolveSaveSkillAsync(
            choiceContext,
            this,
            cardPlay,
            targets,
            new LilySaveSkillSpec(
                baseDc,
                LilySaveSuccessEffect.NoDamage,
                AoEDamageDice: null,
                FlatFallbackDamage: 0,
                NegateSecondaryEffectOnSave: true));

        foreach (LilySaveTargetResult result in results)
        {
            if (result.Saved || result.Target.IsDead)
            {
                continue;
            }
            await PowerCmd.Apply<LilyAttackBonusReductionPower>(choiceContext, result.Target, 2m, Owner.Creature, this);
            if (intendingAttack.Contains(result.Target))
            {
                await PowerCmd.Apply<LilyTurnAttackBonusReductionPower>(choiceContext, result.Target, 3m, Owner.Creature, this);
            }
        }
    }
}
