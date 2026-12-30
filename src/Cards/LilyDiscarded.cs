using System.Collections.Generic;
using System.Threading.Tasks;
using Lily.Mechanics;
using Lily.Relics;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Random;

namespace Lily.Cards;

/// <summary>
/// Discarded（被舍弃之物）：罕见技能，0 费，保留；
/// 选择预掷骰队列中任意 1（升级后 2）颗骰子并将其丢弃。
/// </summary>
public sealed class LilyDiscarded : LilyCardModel
{
    public LilyDiscarded()
        : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { CardKeyword.Retain };

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyDiscarded.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new IntVar("DiscardCount", 1) };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-PRE_ROLLED_DICE");

    protected override void OnUpgrade()
    {
        DynamicVars["DiscardCount"].UpgradeValueBy(1m);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        LilyPreRolledDiceController? queue = LilyPreRolledDiceController.GetFor(Owner);
        if (queue == null || queue.Queue.Count == 0)
        {
            return;
        }

        int count = IsUpgraded ? 2 : 1;
        string prompt = LilyQueueInteractionSystem.ResolveUiText(
            "QUEUE_OP_DISCARD_ANY_PROMPT",
            $"Choose any {count} die/dice to discard, then confirm",
            ("Count", count));
        List<int> picked = await LilyQueueInteractionSystem.RequestFreePickAsync(
            Owner,
            choiceContext,
            queue,
            minPick: count,
            maxPick: count,
            prompt: prompt);
        if (picked.Count > 0)
        {
            Rng rng = LilyDice.GetDeterministicRng(CombatState?.RunState ?? Owner.RunState);
            await queue.DiscardAtIndicesAsync(choiceContext, picked, rng, Owner.Creature);
        }
    }
}
