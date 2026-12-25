using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Lily.Mechanics;
using Lily.Relics;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace Lily.Cards;

/// <summary>
/// 4. Surprise Strike（偷袭）：基本攻击，1 费；
/// 仅当对目标攻击检定拥有优势时可用。造成 3d10（升级后 2d20）伤害；
/// 将本次攻击检定未被选中的最低点数骰子放回队列最左侧（升级后：可选择放回队列最右侧或最左侧）。
/// </summary>
public sealed class LilySurpriseStrike : LilyCardModel
{
    public LilySurpriseStrike()
        : base(1, CardType.Attack, CardRarity.Basic, TargetType.AnyEnemy)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilySurpriseStrike.webp";

    protected override bool IsPlayable
    {
        get
        {
            if (!base.IsPlayable)
            {
                return false;
            }
            MegaCrit.Sts2.Core.Combat.ICombatState? combatState = CombatState ?? Owner?.Creature.CombatState;
            return combatState != null && combatState.HittableEnemies.Any(CanTargetCreature);
        }
    }

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-ADVANTAGE", "LILY-PRE_ROLLED_DICE");

    protected override bool ShouldGlowGoldInternal => IsPlayable;

    public override bool CanTargetCreature(Creature target)
    {
        if (Owner == null || target == null || !target.IsAlive)
        {
            return false;
        }
        return LilyStatService.GetAttackAdvantageMode(Owner, Owner.Creature, target) == LilyRollAdvantage.Advantage;
    }

    public override LilyDiceExpression? GetAttackDamageDice(CardPlay? cardPlay) =>
        IsUpgraded ? new LilyDiceExpression(2, 20) : new LilyDiceExpression(3, 10);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await BuildPiercingAwareAttack(cardPlay)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        LilyPreRolledDiceController? queue = LilyPreRolledDiceController.GetFor(Owner);
        if (queue == null || !LilyAttackPipeline.TryGetCardPlayOutcome(cardPlay, out LilyAttackRollOutcome outcome))
        {
            return;
        }

        IReadOnlyList<int>? rawRolls = outcome.Roll.RawDiceRolls ?? outcome.Roll.DiceRolls;
        if (rawRolls == null || rawRolls.Count < 2)
        {
            return;
        }

        int selectedIdx = outcome.Roll.SelectedIndex;
        int lowestRaw = 0;
        int lowestEff = int.MaxValue;
        bool found = false;
        for (int i = 0; i < rawRolls.Count; i++)
        {
            if (i == selectedIdx)
            {
                continue;
            }
            int eff = LilyDice.ResolveWildDie(rawRolls[i], higherIsBetter: true);
            if (!found || eff < lowestEff)
            {
                found = true;
                lowestEff = eff;
                lowestRaw = rawRolls[i];
            }
        }
        if (!found)
        {
            return;
        }

        bool toRightmost = false;
        if (IsUpgraded)
        {
            LilySurpriseStrikeSideChoiceToken rightOpt = (LilySurpriseStrikeSideChoiceToken)ModelDb.Card<LilySurpriseStrikeSideChoiceToken>().ToMutable();
            rightOpt.Owner = Owner;
            rightOpt.Configure(lowestRaw, toRightmost: true);

            LilySurpriseStrikeSideChoiceToken leftOpt = (LilySurpriseStrikeSideChoiceToken)ModelDb.Card<LilySurpriseStrikeSideChoiceToken>().ToMutable();
            leftOpt.Owner = Owner;
            leftOpt.Configure(lowestRaw, toRightmost: false);

            CardModel? picked = await CardSelectCmd.FromChooseACardScreen(choiceContext, new CardModel[] { rightOpt, leftOpt }, Owner, canSkip: false);
            toRightmost = picked is LilySurpriseStrikeSideChoiceToken sideChoice && sideChoice.ToRightmost;
        }

        await queue.PutBackDieAsync(choiceContext, lowestRaw, toRightmost, Owner.Creature);
    }
}

/// <summary>
/// 偷袭+ 将未选中最低骰放回队列最右/最左的选择 Token 牌（不进入图鉴/奖励池）。
/// </summary>
public sealed class LilySurpriseStrikeSideChoiceToken : LilyChoiceTokenCard
{
    public bool ToRightmost { get; private set; }
    public int DieValue { get; private set; }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilySurpriseStrike.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("DieValue", 1),
            new IntVar("IsRight", 0)
        };

    public override string Title
    {
        get
        {
            if (IsCanonical)
            {
                return base.Title;
            }
            string valText = DieValue == 0 ? "0" : DieValue.ToString();
            string? lang = LocManager.Instance?.Language;
            if (string.Equals(lang, "zhs", StringComparison.OrdinalIgnoreCase))
            {
                return ToRightmost ? $"放回最右侧（{valText}）" : $"放回最左侧（{valText}）";
            }
            return ToRightmost ? $"Return to Rightmost ({valText})" : $"Return to Leftmost ({valText})";
        }
    }

    public void Configure(int dieValue, bool toRightmost)
    {
        AssertMutable();
        DieValue = dieValue;
        ToRightmost = toRightmost;
        DynamicVars["DieValue"].BaseValue = dieValue;
        DynamicVars["IsRight"].BaseValue = toRightmost ? 1 : 0;
    }
}
