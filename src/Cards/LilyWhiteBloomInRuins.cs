using System.Collections.Generic;
using System.Threading.Tasks;
using Lily.Powers;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace Lily.Cards;

/// <summary>
/// 40. White Bloom in Ruins（废墟中的白花）：罕见能力，1 费；
/// 每当你操纵骰子队列（弃骰、交换、移位、翻转、雕点、排序、消耗或设为 0）时，
/// 本回合获得 2（升级后 3）点 AC（每回合上限 8 / 升级后 12 点 AC）。
/// </summary>
public sealed class LilyWhiteBloomInRuins : LilyCardModel
{
    public LilyWhiteBloomInRuins()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyWhiteBloomInRuins.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("Ac", 2),
            new IntVar("Cap", 8)
        };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-ARMOR_CLASS", "LILY-PRE_ROLLED_DICE");

    protected override void OnUpgrade()
    {
        DynamicVars["Ac"].UpgradeValueBy(1m);
        DynamicVars["Cap"].UpgradeValueBy(4m);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int acPerTrig = IsUpgraded ? 3 : 2;
        int capGain = IsUpgraded ? 12 : 8;
        LilyWhiteBloomInRuinsPower? existing = Owner.Creature.GetPower<LilyWhiteBloomInRuinsPower>();
        if (existing != null)
        {
            existing.AddCap(capGain);
            await PowerCmd.Apply(choiceContext, existing, Owner.Creature, acPerTrig, Owner.Creature, this);
        }
        else
        {
            LilyWhiteBloomInRuinsPower power = (LilyWhiteBloomInRuinsPower)ModelDb.Power<LilyWhiteBloomInRuinsPower>().ToMutable();
            power.AddCap(capGain);
            await PowerCmd.Apply(choiceContext, power, Owner.Creature, acPerTrig, Owner.Creature, this);
        }
    }
}
