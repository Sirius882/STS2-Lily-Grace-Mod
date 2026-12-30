using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Lily.Mechanics;
using Lily.Powers;
using Lily.Relics;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace Lily.Cards;

/// <summary>
/// Cake from Imagine（想象的蛋糕）：普通能力，1 费；
/// 本场战斗获得 +2 攻击检定加值。若预掷骰队列最左侧的骰子 ≥12（升级后 ≥8），额外获得 +1（升级后 +2）并抽 1 张牌；
/// 否则也可选择消耗 1 瓶调香瓶触发该额外效果。
/// </summary>
public sealed class LilyCakeFromImagine : LilyCardModel
{
    public LilyCakeFromImagine()
        : base(1, CardType.Power, CardRarity.Common, TargetType.Self)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyCakeFromImagine.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("BaseAtk", 2),
            new IntVar("Threshold", 12),
            new IntVar("BonusAtk", 1)
        };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-PRE_ROLLED_DICE", "LILY-PERFUME_BOTTLE");

    protected override void OnUpgrade()
    {
        DynamicVars["Threshold"].UpgradeValueBy(-4m);
        DynamicVars["BonusAtk"].UpgradeValueBy(1m);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<LilyAttackBonusPower>(choiceContext, Owner.Creature, 2m, Owner.Creature, this);

        int threshold = IsUpgraded ? 8 : 12;
        int bonusAtk = IsUpgraded ? 2 : 1;

        LilyPreRolledDiceController? queue = LilyPreRolledDiceController.GetFor(Owner);
        bool triggered = false;
        if (queue != null && queue.Queue.Count > 0)
        {
            int leftValue = LilyDice.ResolveWildDie(queue.Queue[^1], higherIsBetter: true);
            triggered = leftValue >= threshold;
        }

        if (!triggered)
        {
            PerfumeBlendingBottle? bottle = PerfumeBlendingBottle.GetFor(Owner);
            int pbReduction = Owner.Creature.GetPowerAmount<LilyMendAndCleansePower>();
            int effectivePbCost = Math.Max(0, 1 - pbReduction);
            if (bottle == null || !bottle.CanSpend(effectivePbCost))
            {
                return;
            }

            LilyCakeFromImagineTriggerChoice optTrigger =
                (LilyCakeFromImagineTriggerChoice)ModelDb.Card<LilyCakeFromImagineTriggerChoice>().ToMutable();
            optTrigger.Owner = Owner;
            optTrigger.Configure(effectivePbCost, bonusAtk);

            CardModel optSkip = ModelDb.Card<LilyCakeFromImagineSkipChoice>().ToMutable();
            optSkip.Owner = Owner;

            CardModel? picked = await CardSelectCmd.FromChooseACardScreen(
                choiceContext,
                new CardModel[] { optTrigger, optSkip },
                Owner,
                canSkip: false);

            if (picked is not LilyCakeFromImagineTriggerChoice)
            {
                return;
            }
            if (effectivePbCost > 0 && !bottle.TrySpend(effectivePbCost))
            {
                return;
            }
        }

        await PowerCmd.Apply<LilyAttackBonusPower>(choiceContext, Owner.Creature, bonusAtk, Owner.Creature, this);
        await CardPileCmd.Draw(choiceContext, 1m, Owner);
    }
}

public sealed class LilyCakeFromImagineTriggerChoice : LilyChoiceTokenCard
{
    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyCakeFromImagine.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("PbCost", 1),
            new IntVar("BonusAtk", 1)
        };

    public void Configure(int pbCost, int bonusAtk)
    {
        AssertMutable();
        DynamicVars["PbCost"].BaseValue = Math.Max(0, pbCost);
        DynamicVars["BonusAtk"].BaseValue = Math.Max(1, bonusAtk);
    }
}

public sealed class LilyCakeFromImagineSkipChoice : LilyChoiceTokenCard
{
    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyCakeFromImagine.webp";
}
