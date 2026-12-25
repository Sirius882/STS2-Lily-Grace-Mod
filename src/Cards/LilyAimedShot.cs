using System.Collections.Generic;
using System.Threading.Tasks;
using Lily.Mechanics;
using Lily.Relics;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace Lily.Cards;

/// <summary>
/// 16. Aimed Shot（瞄准射击）：普通攻击，1 费；
/// 先将队列最右侧 1 颗骰子点数 +2（不超过 19，除非本来就是 20），再造成 3d6 伤害。
/// （升级后：先 +5，不超过 20，再造成 3d6 伤害。）
/// </summary>
public sealed class LilyAimedShot : LilyCardModel
{
    public LilyAimedShot()
        : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyAimedShot.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("Boost", 2),
            new IntVar("Cap", 19)
        };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-PRE_ROLLED_DICE");

    protected override void OnUpgrade()
    {
        DynamicVars["Boost"].UpgradeValueBy(3m);
        DynamicVars["Cap"].UpgradeValueBy(1m);
    }

    public override LilyDiceExpression? GetAttackDamageDice(CardPlay? cardPlay) =>
        new LilyDiceExpression(3, 6);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        LilyPreRolledDiceController? queue = LilyPreRolledDiceController.GetFor(Owner);
        if (queue != null && queue.Queue.Count > 0)
        {
            await queue.ModifyDieValueAsync(
                choiceContext,
                index: 0,
                delta: IsUpgraded ? 5 : 2,
                maxCap: IsUpgraded ? 20 : 19,
                preserveExisting20: !IsUpgraded,
                actor: Owner.Creature);
        }

        await BuildPiercingAwareAttack(cardPlay)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }
}
