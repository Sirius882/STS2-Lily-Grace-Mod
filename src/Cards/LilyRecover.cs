using System.Collections.Generic;
using System.Threading.Tasks;
using Lily.Mechanics;
using Lily.Relics;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Random;

namespace Lily.Cards;

/// <summary>
/// 3. Recover（恢复）：基本技能，1 费；
/// 消耗预掷骰队列最右侧的 1 颗骰子，回复等同于 2（升级后 4）+ 该骰子点数的一半（向上取整）的生命。
/// </summary>
public sealed class LilyRecover : LilyCardModel
{
    public LilyRecover()
        : base(1, CardType.Skill, CardRarity.Basic, TargetType.Self)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyRecover.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new IntVar("BaseHeal", 2) };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-PRE_ROLLED_DICE");

    protected override void OnUpgrade()
    {
        DynamicVars["BaseHeal"].UpgradeValueBy(2m);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        LilyPreRolledDiceController? queue = LilyPreRolledDiceController.GetFor(Owner);
        if (queue == null || queue.Queue.Count == 0)
        {
            return;
        }
        Rng rng = LilyDice.GetDeterministicRng(CombatState?.RunState ?? Owner.RunState);
        int[] consumed = await queue.ConsumeRightmostAsManipulationAsync(choiceContext, 1, rng, Owner.Creature);
        if (consumed.Length == 0)
        {
            return;
        }
        int effectiveDie = LilyDice.ResolveWildDie(consumed[0], higherIsBetter: true);
        int baseHeal = IsUpgraded ? 4 : 2;
        int healAmount = baseHeal + (effectiveDie + 1) / 2;
        if (healAmount > 0)
        {
            using (LilyCombatSourceContext.EnterHealer(Owner))
            {
                await CreatureCmd.Heal(Owner.Creature, healAmount);
            }
        }
    }
}
