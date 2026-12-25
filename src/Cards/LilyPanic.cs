using System.Collections.Generic;
using System.Threading.Tasks;
using Lily.Mechanics;
using Lily.Relics;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace Lily.Cards;

/// <summary>
/// 17. Panic（慌乱）：普通攻击，1 费；
/// 造成 2（升级后 3）次 1d6 伤害；结算完毕后，若队列新的最右侧骰子 ≤5（升级后 ≤6），抽 1 张牌。
/// </summary>
public sealed class LilyPanic : LilyCardModel
{
    public LilyPanic()
        : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyPanic.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("Hits", 2),
            new IntVar("Threshold", 5)
        };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-PRE_ROLLED_DICE");

    protected override void OnUpgrade()
    {
        DynamicVars["Hits"].UpgradeValueBy(1m);
        DynamicVars["Threshold"].UpgradeValueBy(1m);
    }

    public override LilyDiceExpression? GetAttackDamageDice(CardPlay? cardPlay) =>
        new LilyDiceExpression(1, 6);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int hits = IsUpgraded ? 3 : 2;
        await BuildPiercingAwareAttack(cardPlay)
            .WithHitCount(hits)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        LilyPreRolledDiceController? queue = LilyPreRolledDiceController.GetFor(Owner);
        if (queue != null && queue.Queue.Count > 0)
        {
            int head = queue.Queue[0];
            int threshold = IsUpgraded ? 6 : 5;
            if (head == LilyDice.WildZeroDie || head <= threshold)
            {
                await CardPileCmd.Draw(choiceContext, 1m, Owner);
            }
        }
    }
}
