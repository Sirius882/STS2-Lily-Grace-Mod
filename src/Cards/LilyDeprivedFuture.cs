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

namespace Lily.Cards;

/// <summary>
/// Deprived Future（被剥夺的未来）：罕见攻击，1 费，消耗；
/// 造成 2d8（升级后 2d10）点伤害；令目标 AC -2（升级后 -3），若命中则额外 -1（升级后 -2）。
/// </summary>
public sealed class LilyDeprivedFuture : LilyCardModel
{
    public LilyDeprivedFuture()
        : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { CardKeyword.Exhaust };

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyDeprivedFuture.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("DiceSides", 8),
            new IntVar("AcReduce", 2),
            new IntVar("HitAcReduce", 1)
        };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-ARMOR_CLASS");

    protected override void OnUpgrade()
    {
        DynamicVars["DiceSides"].UpgradeValueBy(2m);
        DynamicVars["AcReduce"].UpgradeValueBy(1m);
        DynamicVars["HitAcReduce"].UpgradeValueBy(1m);
    }

    public override LilyDiceExpression? GetAttackDamageDice(CardPlay? cardPlay) =>
        new(2, IsUpgraded ? 10 : 8);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target == null && !IsPiercingAoEActive)
        {
            return;
        }

        IReadOnlyList<Creature> targets = ResolveEnemyTargets(cardPlay);
        await BuildPiercingAwareAttack(cardPlay).Execute(choiceContext);

        HashSet<Creature> hitTargets = new();
        if (LilyAttackPipeline.TryGetCardPlayHits(cardPlay, out IReadOnlyList<(Creature Target, bool IsCrit)> hits))
        {
            foreach ((Creature hitTarget, _) in hits)
            {
                hitTargets.Add(hitTarget);
            }
        }

        int baseReduce = IsUpgraded ? 3 : 2;
        int extraHitReduce = IsUpgraded ? 2 : 1;
        foreach (Creature target in targets)
        {
            if (target.IsDead)
            {
                continue;
            }
            int totalReduce = baseReduce + (hitTargets.Contains(target) ? extraHitReduce : 0);
            if (totalReduce > 0)
            {
                await PowerCmd.Apply<LilyAcReductionPower>(choiceContext, target, totalReduce, Owner.Creature, this);
            }
        }
    }
}
