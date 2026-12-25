using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Lily.Relics;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace Lily.Cards;

/// <summary>
/// 50. Ready?（做好准备了吗？）：罕见技能，1 费（升级后 0 费）；
/// 选择预掷骰队列中 1 颗骰子将其点数反转（新点数 = 21 - 当前点数）。抽 1 张牌。
/// </summary>
public sealed class LilyReady : LilyCardModel
{
    public LilyReady()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyReady.webp";

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-PRE_ROLLED_DICE");

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        LilyPreRolledDiceController? queue = LilyPreRolledDiceController.GetFor(Owner);
        if (queue != null && queue.Queue.Count > 0)
        {
            List<CardModel> choices = new(queue.Queue.Count);
            for (int i = 0; i < queue.Queue.Count; i++)
            {
                int val = queue.Queue[i];
                LilyQueueSlotChoiceToken opt = (LilyQueueSlotChoiceToken)ModelDb.Card<LilyQueueSlotChoiceToken>().ToMutable();
                opt.Owner = Owner;
                opt.Configure(i, val, val == Lily.Mechanics.LilyDice.WildZeroDie ? 0 : 21 - val, isInvertMode: true);
                choices.Add(opt);
            }

            CardSelectorPrefs prefs = new(SelectionScreenPrompt, 1, 1);
            CardModel? picked = (await CardSelectCmd.FromSimpleGrid(choiceContext, choices, Owner, prefs)).FirstOrDefault();
            if (picked is LilyQueueSlotChoiceToken slotChoice)
            {
                await queue.InvertDieAtAsync(choiceContext, slotChoice.SlotIndex, Owner.Creature);
            }
        }

        await CardPileCmd.Draw(choiceContext, 1m, Owner);
    }
}

/// <summary>
/// 预掷骰队列单个槽位选择用 Token 牌（供「做好准备了吗？」与「拨动骰面+」共用）。
/// </summary>
public sealed class LilyQueueSlotChoiceToken : LilyChoiceTokenCard
{
    public int SlotIndex { get; private set; }
    public bool IsInvertMode { get; private set; }

    public override string PortraitPath => IsInvertMode
        ? "res://lily/images/packed/card_portraits/lily/LilyReady.webp"
        : "res://lily/images/packed/card_portraits/lily/LilyBottledPortent.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("Position", 1),
            new IntVar("Value", 1),
            new IntVar("Inverted", 20),
            new IntVar("ShowInvert", 0)
        };

    public void Configure(int slotIndex, int value, int inverted, bool isInvertMode)
    {
        AssertMutable();
        SlotIndex = slotIndex;
        IsInvertMode = isInvertMode;
        DynamicVars["Position"].BaseValue = slotIndex + 1;
        DynamicVars["Value"].BaseValue = value;
        DynamicVars["Inverted"].BaseValue = inverted;
        DynamicVars["ShowInvert"].BaseValue = isInvertMode ? 1 : 0;
    }
}
