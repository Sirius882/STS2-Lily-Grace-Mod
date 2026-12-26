using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Lily.Mechanics;
using Lily.Powers;
using Lily.Relics;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;

namespace Lily.Cards;

/// <summary>
/// Wish（祈愿）：罕见技能，3 费（升级后 2 费且保留），消耗 4 瓶调香瓶；
/// 选择一项：
/// A. 改写预掷骰队列中的每颗骰子（左键设为 1，右键设为 20）；
/// B. 完全回复所有友方与所有可召唤安魂遗物的生命值，并移除所有友方身上的负面效果；
/// C. 在本场战斗剩余时间内获得 +2 优势层数与 +5 AC。
/// </summary>
public sealed class LilyWish : LilyCardModel, ILilyAllAlliesCard
{
    public LilyWish()
        : base(3, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    public override int PerfumeBottleCost => 4;

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyWish.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("AdvBonus", LilyWishBlessingPower.AdvPerStack),
            new IntVar("AcBonus", LilyWishBlessingPower.AcPerStack)
        };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-PERFUME_BOTTLE", "LILY-PRE_ROLLED_DICE", "LILY-ADVANTAGE", "LILY-ARMOR_CLASS");

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
        AddKeyword(CardKeyword.Retain);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!TrySpendPerfumeBottles(cardPlay))
        {
            return;
        }

        LilyPreRolledDiceController? queue = LilyPreRolledDiceController.GetFor(Owner);
        List<CardModel> choices = new();

        if (queue != null && queue.Queue.Count > 0)
        {
            CardModel optRewrite = ModelDb.Card<LilyWishRewriteQueueChoice>().ToMutable();
            optRewrite.Owner = Owner;
            choices.Add(optRewrite);
        }

        CardModel optRestore = ModelDb.Card<LilyWishRestoreAlliesChoice>().ToMutable();
        optRestore.Owner = Owner;
        choices.Add(optRestore);

        CardModel optBuff = ModelDb.Card<LilyWishCombatBuffChoice>().ToMutable();
        optBuff.Owner = Owner;
        choices.Add(optBuff);

        CardModel? picked = choices.Count == 1
            ? choices[0]
            : await CardSelectCmd.FromChooseACardScreen(choiceContext, choices, Owner, canSkip: false);

        if (picked is LilyWishRewriteQueueChoice)
        {
            if (queue != null && queue.Queue.Count > 0)
            {
                List<int>? targetValues = await LilyQueueInteractionSystem.RequestRewriteQueueAsync(
                    Owner,
                    choiceContext,
                    queue);
                if (targetValues != null && targetValues.Count > 0)
                {
                    await queue.RewriteQueueValuesAsync(choiceContext, targetValues, Owner.Creature);
                }
            }
        }
        else if (picked is LilyWishRestoreAlliesChoice)
        {
            ICombatState? combatState = CombatState ?? Owner.Creature.CombatState;
            if (combatState != null)
            {
                foreach (Creature ally in combatState.Allies.Where(a => a.IsAlive).ToList())
                {
                    foreach (PowerModel power in ally.Powers.ToList())
                    {
                        if (power is LilyAdvantagePower)
                        {
                            continue;
                        }
                        bool isNegativeVanillaStat = (power is StrengthPower or DexterityPower) && power.Amount < 0;
                        if (power.Type == PowerType.Debuff || isNegativeVanillaStat)
                        {
                            await PowerCmd.Remove(power);
                        }
                    }

                    int missingHp = ally.MaxHp - ally.CurrentHp;
                    if (missingHp > 0 && ally.IsAlive)
                    {
                        using (LilyCombatSourceContext.EnterHealer(Owner))
                        {
                            await CreatureCmd.Heal(ally, missingHp);
                        }
                    }
                }

                foreach (Player player in combatState.Players)
                {
                    await Requiem.RestoreAllSummonableRelicsAsync(player);
                }
            }
        }
        else if (picked is LilyWishCombatBuffChoice)
        {
            await PowerCmd.Apply<LilyWishBlessingPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
        }
    }
}

public sealed class LilyWishRewriteQueueChoice : LilyChoiceTokenCard
{
    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyWish.webp";
}

public sealed class LilyWishRestoreAlliesChoice : LilyChoiceTokenCard
{
    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyWish.webp";
}

public sealed class LilyWishCombatBuffChoice : LilyChoiceTokenCard
{
    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyWish.webp";
}
