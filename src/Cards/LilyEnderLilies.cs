using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Lily.Mechanics;
using Lily.Powers;
using Lily.Visuals;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace Lily.Cards;

/// <summary>
/// 66. Ender Lilies（终焉的百合花）：稀有能力，2 费，消耗 3 瓶（升级后 2 瓶）调香瓶；
/// 将你的最低 AC 下限提升至 18。
/// </summary>
public sealed class LilyEnderLilies : LilyCardModel
{
    public LilyEnderLilies()
        : base(2, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    public override int PerfumeBottleCost => IsUpgraded ? 2 : 3;

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyEnderLilies.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new IntVar("AcFloor", 18) };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-PERFUME_BOTTLE", "LILY-ARMOR_CLASS");

    protected override void OnUpgrade()
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!TrySpendPerfumeBottles(cardPlay))
        {
            return;
        }

        const int targetFloor = 18;
        LilyDreambellChimePower? existing = Owner.Creature.GetPower<LilyDreambellChimePower>();
        int delta = existing == null ? targetFloor : Math.Max(0, targetFloor - existing.Amount);
        if (delta > 0)
        {
            await PowerCmd.Apply<LilyDreambellChimePower>(choiceContext, Owner.Creature, delta, Owner.Creature, this);
        }
    }
}
