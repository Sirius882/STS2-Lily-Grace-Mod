using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Lily.Mechanics;
using Lily.Powers;
using Lily.Visuals;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace Lily.Cards;

/// <summary>
/// 62. Ivory Gatekeeper（小白）：罕见攻击，2 费（升级后 1 费）；
/// 造成 2d20 伤害。若命中，你打出的下一张非 X 费卡牌消耗 0 能量。
/// </summary>
public sealed class LilyIvoryGatekeeper : LilyCardModel
{
    public LilyIvoryGatekeeper()
        : base(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyIvoryGatekeeper.webp";

    public override LilyDiceExpression? GetAttackDamageDice(CardPlay? cardPlay) =>
        new LilyDiceExpression(2, 20);

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await BuildPiercingAwareAttack(cardPlay)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (LilyAttackPipeline.TryGetCardPlayHits(cardPlay, out IReadOnlyList<(Creature Target, bool IsCrit)> hits) &&
            hits.Count > 0 &&
            Owner.Creature.IsAlive)
        {
            await PowerCmd.Apply<LilyFreeNextCardPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
        }
    }
}
