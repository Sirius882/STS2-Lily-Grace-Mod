using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Lily.Mechanics;
using Lily.Powers;
using Lily.Relics;
using Lily.Visuals;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.ValueProps;

namespace Lily.Cards;

/// <summary>
/// 54. Fairytale's Finale（梦之童话的落幕）：罕见能力，1 费；
/// 你的攻击与豁免技能重击伤害倍率提升至 250%（升级后 300%，多次打出取最高档）。
/// </summary>
public sealed class LilyFairytalesFinale : LilyCardModel
{
    public LilyFairytalesFinale()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyFairytalesFinale.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new IntVar("CritPct", 250) };

    protected override void OnUpgrade()
    {
        DynamicVars["CritPct"].UpgradeValueBy(50m);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int targetPct = IsUpgraded ? 300 : 250;
        LilyExpressBulletPower? existing = Owner.Creature.GetPower<LilyExpressBulletPower>();
        int delta = existing == null ? targetPct : Math.Max(0, targetPct - existing.Amount);
        if (delta > 0)
        {
            await PowerCmd.Apply<LilyExpressBulletPower>(choiceContext, Owner.Creature, delta, Owner.Creature, this);
        }
    }
}
