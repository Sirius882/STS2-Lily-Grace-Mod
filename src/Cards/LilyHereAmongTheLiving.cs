using System.Collections.Generic;
using System.Threading.Tasks;
using Lily.Mechanics;
using Lily.Relics;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Random;

namespace Lily.Cards;

/// <summary>
/// 50. Here Among the Living（烟火人间）：罕见技能，1 费；
/// 消耗队列最右侧 1 颗骰子，你的最大生命值永久提高 floor(点数 / 4)（升级后 ceil(点数 / 3)）。
/// </summary>
public sealed class LilyHereAmongTheLiving : LilyCardModel
{
    public LilyHereAmongTheLiving()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyHereAmongTheLiving.webp";

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-PRE_ROLLED_DICE");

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
        int eff = LilyDice.ResolveWildDie(consumed[0], higherIsBetter: true);
        int maxHpGain = IsUpgraded ? (eff + 2) / 3 : eff / 4;
        if (maxHpGain > 0)
        {
            await CreatureCmd.GainMaxHp(Owner.Creature, maxHpGain);
        }
    }
}
