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
/// 26. Dream Distillation（梦境蒸馏）：罕见技能，0 费；
/// 选择一项（升级后先抽 1 牌）：
/// A. 抽 1 牌，并将预掷骰队列最右侧的骰子移至最左侧；
/// B. 消耗 1 调香瓶回复 2 能量；
/// C. 消耗 1 能量补充 1 调香瓶（若本回合非首次打出本牌，补瓶延迟至下回合开始）。
/// </summary>
public sealed class LilyDreamDistillation : LilyCardModel
{
    public LilyDreamDistillation()
        : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyDreamDistillation.webp";

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-PERFUME_BOTTLE", "LILY-PRE_ROLLED_DICE");

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (IsUpgraded)
        {
            await CardPileCmd.Draw(choiceContext, 1m, Owner);
        }

        PerfumeBlendingBottle? bottle = PerfumeBlendingBottle.GetFor(Owner);
        bool canPayPb = bottle != null && bottle.CanSpend(1);
        bool canPayEnergy = (Owner.PlayerCombatState?.Energy ?? 0) >= 1;

        List<CardModel> choices = new();
        CardModel optDraw = ModelDb.Card<LilyDreamDistillationDrawChoice>().ToMutable();
        optDraw.Owner = Owner;
        choices.Add(optDraw);

        if (canPayPb)
        {
            CardModel optEnergy = ModelDb.Card<LilyDreamDistillationEnergyChoice>().ToMutable();
            optEnergy.Owner = Owner;
            choices.Add(optEnergy);
        }
        if (canPayEnergy)
        {
            CardModel optPb = ModelDb.Card<LilyDreamDistillationRefillChoice>().ToMutable();
            optPb.Owner = Owner;
            choices.Add(optPb);
        }

        CardModel? picked = choices.Count == 1
            ? choices[0]
            : await CardSelectCmd.FromChooseACardScreen(choiceContext, choices, Owner, canSkip: false);

        if (picked is LilyDreamDistillationEnergyChoice)
        {
            if (bottle != null && bottle.TrySpend(1))
            {
                await PlayerCmd.GainEnergy(2m, Owner);
            }
        }
        else if (picked is LilyDreamDistillationRefillChoice)
        {
            if ((Owner.PlayerCombatState?.Energy ?? 0) >= 1)
            {
                await PlayerCmd.LoseEnergy(1m, Owner);
                ICombatState? combatState = CombatState ?? Owner.Creature.CombatState;
                bool playedEarlierThisTurn = combatState != null &&
                    CombatManager.Instance.History.CardPlaysFinished.Any(e =>
                        e.HappenedThisTurn(combatState) &&
                        e.CardPlay.Player == Owner &&
                        e.CardPlay.Card is LilyDreamDistillation &&
                        e.CardPlay != cardPlay);
                if (playedEarlierThisTurn)
                {
                    await PowerCmd.Apply<LilyDelayedPerfumeRefillPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
                }
                else
                {
                    bottle?.Replenish(1);
                }
            }
        }
        else if (picked is LilyDreamDistillationDrawChoice)
        {
            await CardPileCmd.Draw(choiceContext, 1m, Owner);
            LilyPreRolledDiceController? queue = LilyPreRolledDiceController.GetFor(Owner);
            if (queue != null && queue.Queue.Count > 0)
            {
                List<CardModel> slotChoices = new(queue.Queue.Count);
                for (int i = 0; i < queue.Queue.Count; i++)
                {
                    int val = queue.Queue[i];
                    LilyQueueSlotChoiceToken opt = (LilyQueueSlotChoiceToken)ModelDb.Card<LilyQueueSlotChoiceToken>().ToMutable();
                    opt.Owner = Owner;
                    opt.Configure(i, val, val == LilyDice.WildZeroDie ? 0 : 21 - val, isInvertMode: false);
                    slotChoices.Add(opt);
                }

                CardSelectorPrefs prefs = new(SelectionScreenPrompt, 1, 1);
                CardModel? chosenSlot = (await CardSelectCmd.FromSimpleGrid(choiceContext, slotChoices, Owner, prefs)).FirstOrDefault();
                if (chosenSlot is LilyQueueSlotChoiceToken slotToken)
                {
                    await queue.MoveDieToAsync(choiceContext, slotToken.SlotIndex, queue.Queue.Count - 1, Owner.Creature);
                }
            }
        }
    }
}

public sealed class LilyDreamDistillationDrawChoice : LilyChoiceTokenCard { }

public sealed class LilyDreamDistillationEnergyChoice : LilyChoiceTokenCard { }

public sealed class LilyDreamDistillationRefillChoice : LilyChoiceTokenCard { }
