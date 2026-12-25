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
/// 34. Piercing Round（穿透弹）：罕见攻击，1 费；
/// 造成 2d6（升级后 2d8）伤害。若命中，抽 1（升级后 2）张牌，目标在 1 回合内优势层数 -1，且下一次由你要求进行的豁免检定 -2（升级后 -3）。
/// </summary>
public sealed class LilyPiercingRound : LilyCardModel
{
    public LilyPiercingRound()
        : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyPiercingRound.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("SavePenalty", 2),
            new IntVar("DrawCount", 1)
        };

    protected override void OnUpgrade()
    {
        DynamicVars["SavePenalty"].UpgradeValueBy(1m);
        DynamicVars["DrawCount"].UpgradeValueBy(1m);
    }

    public override LilyDiceExpression? GetAttackDamageDice(CardPlay? cardPlay) =>
        IsUpgraded ? new LilyDiceExpression(2, 8) : new LilyDiceExpression(2, 6);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await BuildPiercingAwareAttack(cardPlay)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (!LilyAttackPipeline.TryGetCardPlayHits(cardPlay, out IReadOnlyList<(Creature Target, bool IsCrit)> hitEntries))
        {
            return;
        }

        await CardPileCmd.Draw(choiceContext, IsUpgraded ? 2m : 1m, Owner);

        int penaltyAmount = IsUpgraded ? 3 : 2;
        foreach ((Creature hitTarget, _) in hitEntries)
        {
            if (hitTarget.IsDead)
            {
                continue;
            }
            await PowerCmd.Apply<LilyTimelinePower>(choiceContext, hitTarget, 1m, Owner.Creature, this);

            LilySavePenaltyPower? existingPenalty = hitTarget.GetPowerInstances<LilySavePenaltyPower>()
                .FirstOrDefault(p => p.CasterPlayer == Owner || p.Applier == Owner.Creature);
            if (existingPenalty != null)
            {
                existingPenalty.BindCaster(Owner);
                await PowerCmd.Apply(choiceContext, existingPenalty, hitTarget, penaltyAmount, Owner.Creature, this);
            }
            else
            {
                LilySavePenaltyPower penalty = (LilySavePenaltyPower)ModelDb.Power<LilySavePenaltyPower>().ToMutable();
                penalty.BindCaster(Owner);
                await PowerCmd.Apply(choiceContext, penalty, hitTarget, penaltyAmount, Owner.Creature, this);
            }
        }
    }
}
