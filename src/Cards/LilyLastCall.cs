using System;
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
/// 42. Last Call（最后通话）：稀有能力，2 费，消耗 1 瓶调香瓶；
/// 你的回合结束时进行 d20 检定（DC 9 / 升级后 DC 6），若成功则躲入心之集域：任何攻击、伤害与负面效果都无法找到你（全数免疫），直到你下回合开始时返回。
/// </summary>
public sealed class LilyLastCall : LilyCardModel
{
    public LilyLastCall()
        : base(2, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    public override int PerfumeBottleCost => 1;

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyLastCall.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new IntVar("Dc", 9) };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-PERFUME_BOTTLE");

    protected override void OnUpgrade()
    {
        DynamicVars["Dc"].UpgradeValueBy(-3m);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!TrySpendPerfumeBottles(cardPlay))
        {
            return;
        }

        int targetDc = IsUpgraded ? 6 : 9;
        LilyLastCallPower? existing = Owner.Creature.GetPower<LilyLastCallPower>();
        if (existing != null)
        {
            if (targetDc < existing.Amount)
            {
                int delta = targetDc - existing.Amount;
                existing.ConfigureDc(targetDc);
                await PowerCmd.ModifyAmount(choiceContext, existing, delta, Owner.Creature, this);
            }
        }
        else
        {
            LilyLastCallPower power = (LilyLastCallPower)ModelDb.Power<LilyLastCallPower>().ToMutable();
            power.ConfigureDc(targetDc);
            await PowerCmd.Apply(choiceContext, power, Owner.Creature, targetDc, Owner.Creature, this);
        }
    }
}
