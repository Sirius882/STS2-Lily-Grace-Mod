using System.Collections.Generic;
using System.Threading.Tasks;
using Lily.Relics;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;

namespace Lily.Cards;

/// <summary>
/// 18. Intimidate（恐吓）：普通技能，0 费；
/// 抽 1 张牌，将队列最右侧 4 颗骰子按点数升序从左到右重新排列。
/// （升级后：并使重排列后的最右侧 2 颗骰子点数 +2，不超过 19，除非本来就是 20。）
/// </summary>
public sealed class LilyIntimidate : LilyCardModel
{
    public LilyIntimidate()
        : base(0, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyIntimidate.webp";

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-PRE_ROLLED_DICE");

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CardPileCmd.Draw(choiceContext, 1m, Owner);
        LilyPreRolledDiceController? queue = LilyPreRolledDiceController.GetFor(Owner);
        if (queue != null && queue.Queue.Count > 0)
        {
            await queue.SortRightmostAndBoostAsync(
                choiceContext,
                sortCount: 4,
                boostCount: IsUpgraded ? 2 : 0,
                boostDelta: IsUpgraded ? 2 : 0,
                boostMaxCap: 19,
                preserveExisting20: true,
                actor: Owner.Creature);
        }
    }
}
