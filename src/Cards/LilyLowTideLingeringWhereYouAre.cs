using System.Collections.Generic;
using System.Threading.Tasks;
using Lily.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace Lily.Cards;

/// <summary>
/// Low Tide Lingering Where You Are（滞留于你身畔的退潮）：稀有能力，1 费，消耗 1 瓶调香瓶；
/// 升级后先在本场战斗获得 +2 AC、+2 攻击加值与 +2 技能 DC。
/// 每当你触发重击时，本场战斗获得 +1 AC、+1 攻击加值与 +1 技能 DC（每回合至多触发 2 次）。
/// </summary>
public sealed class LilyLowTideLingeringWhereYouAre : LilyCardModel
{
    public LilyLowTideLingeringWhereYouAre()
        : base(1, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    public override int PerfumeBottleCost => 1;

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyLowTideLingeringWhereYouAre.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new IntVar("ImmediateGain", 2) };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-PERFUME_BOTTLE", "LILY-ARMOR_CLASS", "LILY-SAVING_THROW");

    protected override void OnUpgrade()
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!TrySpendPerfumeBottles(cardPlay))
        {
            return;
        }

        if (IsUpgraded)
        {
            await PowerCmd.Apply<LilyArmorClassPower>(choiceContext, Owner.Creature, 2m, Owner.Creature, this);
            await PowerCmd.Apply<LilyAttackBonusPower>(choiceContext, Owner.Creature, 2m, Owner.Creature, this);
            await PowerCmd.Apply<LilySkillDcBonusPower>(choiceContext, Owner.Creature, 2m, Owner.Creature, this);
        }

        await PowerCmd.Apply<LilyLowTidePower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }
}
