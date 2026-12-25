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
/// 20. Encirclement（合围）：普通攻击，2 费；
/// 造成 2d10（升级后 2d12）伤害，令目标优势层数减少 1，持续 2（升级后 3）回合。
/// 若命中，下回合获得 1 点能量（优势攻击也不额外回能）。
/// </summary>
public sealed class LilyEncirclement : LilyCardModel
{
    public LilyEncirclement()
        : base(2, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyEncirclement.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new IntVar("Turns", 2) };

    protected override IEnumerable<IHoverTip> ExtraHoverTips
    {
        get
        {
            List<IHoverTip> tips = LilyCardBuffHelpers.BuildStaticTips("LILY-ADVANTAGE").ToList();
            tips.Add(HoverTipFactory.ForEnergy(this));
            return tips;
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Turns"].UpgradeValueBy(1m);
    }

    public override LilyDiceExpression? GetAttackDamageDice(CardPlay? cardPlay) =>
        IsUpgraded ? new LilyDiceExpression(2, 12) : new LilyDiceExpression(2, 10);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await BuildPiercingAwareAttack(cardPlay)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (!LilyAttackPipeline.TryGetCardPlayHitDetails(cardPlay, out IReadOnlyList<(Creature Target, bool IsCrit, bool HadAdvantage)> hits))
        {
            return;
        }

        int turns = IsUpgraded ? 3 : 2;
        foreach ((Creature hitTarget, _, _) in hits)
        {
            if (hitTarget.IsDead)
            {
                continue;
            }
            await PowerCmd.Apply<LilyEncirclementPower>(choiceContext, hitTarget, turns, Owner.Creature, this);
        }

        if (hits.Count > 0 && Owner.Creature.IsAlive)
        {
            await PowerCmd.Apply<MegaCrit.Sts2.Core.Models.Powers.EnergyNextTurnPower>(
                choiceContext,
                Owner.Creature,
                1m,
                Owner.Creature,
                this);
        }
    }
}
