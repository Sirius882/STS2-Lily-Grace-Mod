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
/// 20. May You Wander No More（愿你的灵魂不再迷惘）：稀有技能，0 费，保留；
/// 收回场上所有已召唤友方，每收回 1 个抽 1 牌、获得 1 点能量并获得 1d4（升级后 1d6 且先为收回的友方回复 1d4 生命）格挡。
/// </summary>
public sealed class LilyMayYouWanderNoMore : LilyCardModel
{
    public LilyMayYouWanderNoMore()
        : base(0, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { CardKeyword.Retain };

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyMayYouWanderNoMore.webp";

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        new IHoverTip[] { HoverTipFactory.Static(StaticHoverTip.Block) };

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ICombatState? combatState = CombatState ?? Owner.Creature.CombatState;
        if (combatState == null)
        {
            return;
        }

        List<Creature> summonedAllies = combatState.Allies
            .Where(LilySummonSystem.IsSummonedAlly)
            .Where(c => c.IsAlive)
            .ToList();

        if (summonedAllies.Count == 0)
        {
            return;
        }

        Rng rng = LilyDice.GetDeterministicRng(combatState.RunState);
        int collapsedCount = 0;

        foreach (Creature ally in summonedAllies)
        {
            if (IsUpgraded)
            {
                int heal = LilyDice.RollDamage(rng, new LilyDiceExpression(1, 4));
                if (heal > 0)
                {
                    using (LilyCombatSourceContext.EnterHealer(Owner))
                    {
                        await CreatureCmd.Heal(ally, heal, playAnim: false);
                    }
                }
            }

            if (await LilySummonSystem.CollapseSummonedAllyAsync(ally))
            {
                collapsedCount++;
            }
        }

        if (collapsedCount <= 0)
        {
            return;
        }

        await CardPileCmd.Draw(choiceContext, collapsedCount, Owner);
        await PlayerCmd.GainEnergy(collapsedCount, Owner);

        int blockDiceSides = IsUpgraded ? 6 : 4;
        int totalBlock = LilyDice.RollDamage(rng, new LilyDiceExpression(collapsedCount, blockDiceSides));
        if (totalBlock > 0)
        {
            await CreatureCmd.GainBlock(Owner.Creature, totalBlock, ValueProp.Move, cardPlay);
        }
    }
}
