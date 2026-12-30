using System.Collections.Generic;
using System.Threading.Tasks;
using Lily.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace Lily.Cards;

/// <summary>
/// Sadness for Meaningless（源于虚无的悲伤）：罕见能力，1 费；
/// 获得 +2（升级后 +3）攻击检定加值；本回合中当你的攻击失手时，本回合额外获得 +2（升级后 +3）攻击检定加值。
/// </summary>
public sealed class LilySadnessForMeaningless : LilyCardModel
{
    public LilySadnessForMeaningless()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilySadnessForMeaningless.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("AtkBonus", 2),
            new IntVar("MissAtkBonus", 2)
        };

    protected override void OnUpgrade()
    {
        DynamicVars["AtkBonus"].UpgradeValueBy(1m);
        DynamicVars["MissAtkBonus"].UpgradeValueBy(1m);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int amount = IsUpgraded ? 3 : 2;
        await PowerCmd.Apply<LilyAttackBonusPower>(choiceContext, Owner.Creature, amount, Owner.Creature, this);
        await PowerCmd.Apply<LilySadnessForMeaninglessPower>(choiceContext, Owner.Creature, amount, Owner.Creature, this);
    }
}
