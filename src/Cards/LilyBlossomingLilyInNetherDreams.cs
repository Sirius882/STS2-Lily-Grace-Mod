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
/// Blossoming Lily in Nether Dreams（旧梦盛放的百合）：普通技能，1 费；
/// 本场战斗获得 1（升级后 2）点 AC（来自此牌的持久 AC 上限为 8，升级后 10），本回合再获得 5（升级后 6）点 AC。
/// </summary>
public sealed class LilyBlossomingLilyInNetherDreams : LilyCardModel
{
    public LilyBlossomingLilyInNetherDreams()
        : base(1, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyBlossomingLilyInNetherDreams.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("LastingAc", 1),
            new IntVar("AcCap", 8),
            new IntVar("TurnAc", 5)
        };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-ARMOR_CLASS");

    protected override void OnUpgrade()
    {
        DynamicVars["LastingAc"].UpgradeValueBy(1m);
        DynamicVars["AcCap"].UpgradeValueBy(2m);
        DynamicVars["TurnAc"].UpgradeValueBy(1m);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int lastingAc = IsUpgraded ? 2 : 1;
        int cap = IsUpgraded ? 10 : 8;
        int turnAc = IsUpgraded ? 6 : 5;

        await LilyBlossomingLilyAcPower.ApplyCappedAsync(choiceContext, Owner.Creature, Owner.Creature, lastingAc, cap, this);
        await PowerCmd.Apply<LilyBlossomingLilyTurnAcPower>(choiceContext, Owner.Creature, turnAc, Owner.Creature, this);
    }
}
