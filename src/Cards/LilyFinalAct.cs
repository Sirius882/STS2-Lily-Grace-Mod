using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Lily.Mechanics;
using Lily.Relics;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;

namespace Lily.Cards;

/// <summary>
/// 25. Final Act（终幕演出）：稀有技能，X 费，消耗 1 瓶调香瓶；
/// 先弃掉队列最右侧至多 X 颗骰子（自选 0～X 颗），再用新露出的最右侧骰子进行一次攻击检定，
/// 造成 X 次 3d8（升级后 6d6）攻击伤害（所有段数共享同一次攻击检定结果，响应高爆弹 AoE）。
/// </summary>
public sealed class LilyFinalAct : LilyCardModel, ILilySharedAttackRollCard
{
    public LilyFinalAct()
        : base(0, CardType.Skill, CardRarity.Rare, TargetType.AnyEnemy)
    {
    }

    protected override bool HasEnergyCostX => true;

    public override int PerfumeBottleCost => 1;

    public override bool UsesAttackCheck => true;

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyFinalAct.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("DiceCount", 3),
            new IntVar("DiceSides", 8)
        };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-PERFUME_BOTTLE", "LILY-ADVANTAGE", "LILY-PRE_ROLLED_DICE");

    public override LilyDiceExpression? GetAttackDamageDice(CardPlay? cardPlay) =>
        IsUpgraded ? new LilyDiceExpression(6, 6) : new LilyDiceExpression(3, 8);

    protected override void OnUpgrade()
    {
        DynamicVars["DiceCount"].UpgradeValueBy(3m);
        DynamicVars["DiceSides"].UpgradeValueBy(-2m);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int xValue = ResolveEnergyXValue();
        if (!TrySpendPerfumeBottles(cardPlay) || xValue <= 0)
        {
            return;
        }

        LilyPreRolledDiceController? queue = LilyPreRolledDiceController.GetFor(Owner);
        if (queue != null && queue.Queue.Count > 0)
        {
            int cap = Math.Min(xValue, queue.Queue.Count);
            List<CardModel> choices = new(cap + 1);
            for (int n = 0; n <= cap; n++)
            {
                LilyQueueDiscardChoiceToken opt = (LilyQueueDiscardChoiceToken)ModelDb.Card<LilyQueueDiscardChoiceToken>().ToMutable();
                opt.Owner = Owner;
                opt.Configure(n, queue.Queue.Take(n).ToArray());
                choices.Add(opt);
            }

            CardModel? picked;
            if (choices.Count <= 3)
            {
                picked = await CardSelectCmd.FromChooseACardScreen(choiceContext, choices, Owner, canSkip: true);
            }
            else
            {
                LocString header = new("lily_ui", "QUEUE_DISCARD_SELECT_HEADER");
                if (!header.Exists())
                {
                    header = new LocString("cards", "LILY-LILY_FINAL_ACT.title");
                }
                CardSelectorPrefs prefs = new(header, 0, 1);
                picked = (await CardSelectCmd.FromSimpleGrid(choiceContext, choices, Owner, prefs)).FirstOrDefault();
            }

            if (picked is LilyQueueDiscardChoiceToken choice && choice.DiscardCount > 0)
            {
                Rng rng = LilyDice.GetDeterministicRng(CombatState?.RunState ?? Owner.RunState);
                await queue.DiscardRightmostAsync(choiceContext, choice.DiscardCount, rng, Owner.Creature);
            }
        }

        await BuildPiercingAwareAttack(cardPlay)
            .WithHitCount(xValue)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }
}
