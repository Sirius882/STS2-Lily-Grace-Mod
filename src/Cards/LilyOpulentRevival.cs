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
/// 43. Opulent Revival（华丽复苏）：稀有技能，2 费，消耗 2 瓶调香瓶，消耗；
/// 选择一名友方（含自身），完全回复其生命值（升级后同时回满能量）。
/// 若其为已阵亡友方，先复活之；否则其获得一个额外回合（未升级时立即结束你的本回合）。
/// </summary>
public sealed class LilyOpulentRevival : LilyCardModel
{
    public LilyOpulentRevival()
        : base(2, CardType.Skill, CardRarity.Rare, TargetType.AnyAlly)
    {
    }

    public override int PerfumeBottleCost => 2;

    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { CardKeyword.Exhaust };

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyOpulentRevival.webp";

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-PERFUME_BOTTLE");

    public override bool CanTargetCreature(Creature target)
    {
        if (target == null || target.Side != CombatSide.Player)
        {
            return false;
        }
        if (target.IsPlayer)
        {
            return true;
        }
        return target.IsAlive;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!TrySpendPerfumeBottles(cardPlay))
        {
            return;
        }

        Creature target = cardPlay.Target ?? Owner.Creature;
        bool wasDead = target.IsDead;

        if (target.MaxHp > 0 && target.CurrentHp < target.MaxHp)
        {
            using (LilyCombatSourceContext.EnterHealer(Owner))
            {
                await CreatureCmd.Heal(target, target.MaxHp);
            }
        }

        if (wasDead && target.Player != null && target.Player.PlayerCombatState is { } revivedPcs)
        {
            ICombatState? combatState = CombatState ?? Owner.Creature.CombatState;
            if (combatState != null &&
                revivedPcs.DrawPile.Cards.Count +
                revivedPcs.Hand.Cards.Count +
                revivedPcs.DiscardPile.Cards.Count +
                revivedPcs.ExhaustPile.Cards.Count == 0)
            {
                foreach (CardModel deckCard in target.Player.Deck.Cards.ToList())
                {
                    CardModel clone = combatState.CloneCard(deckCard);
                    clone.DeckVersion = deckCard;
                    revivedPcs.DrawPile.AddInternal(clone);
                }
                revivedPcs.DrawPile.RandomizeOrderInternal(target.Player, target.Player.RunState.Rng.Shuffle, combatState);
            }
        }

        if (IsUpgraded && target.Player?.PlayerCombatState is { } pcs)
        {
            int maxEnergy = pcs.MaxEnergy;
            if (pcs.Energy < maxEnergy)
            {
                await PlayerCmd.SetEnergy(maxEnergy, target.Player);
            }
        }

        if (!wasDead && target.IsAlive)
        {
            if (target.Player != null)
            {
                await PowerCmd.Apply<MegaCrit.Sts2.Core.Models.Powers.ExtraTurnPower>(
                    choiceContext,
                    target,
                    1m,
                    Owner.Creature,
                    this);
            }
            else if (target.Monster != null)
            {
                await LilySummonSystem.PerformSummonedAllyMoveAndAdvanceAsync(target);
            }
        }

        if (!IsUpgraded)
        {
            PlayerCmd.EndTurn(Owner, canBackOut: false);
        }
    }
}
