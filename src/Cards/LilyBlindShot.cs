using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Lily.Mechanics;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace Lily.Cards;

/// <summary>
/// 26. Blind Shot（盲射）：普通技能，0 费；
/// 造成 2d8（升级后 2d12）伤害，豁免 DC 10（升级后 12）；若目标豁免骰自然点数 ≤5（升级后 ≤6），抽 1 张牌。
/// </summary>
public sealed class LilyBlindShot : LilyCardModel
{
    public LilyBlindShot()
        : base(0, CardType.Skill, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyBlindShot.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("DiceSides", 8),
            new IntVar("Dc", 10),
            new IntVar("DrawThreshold", 5)
        };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-SAVING_THROW", "LILY-PRE_ROLLED_DICE");

    protected override void OnUpgrade()
    {
        DynamicVars["DiceSides"].UpgradeValueBy(4m);
        DynamicVars["Dc"].UpgradeValueBy(2m);
        DynamicVars["DrawThreshold"].UpgradeValueBy(1m);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        LilyDiceExpression dice = IsUpgraded ? new LilyDiceExpression(2, 12) : new LilyDiceExpression(2, 8);
        int baseDc = IsUpgraded ? 12 : 10;
        int threshold = IsUpgraded ? 6 : 5;

        IReadOnlyList<LilySaveTargetResult> results = await LilySavingThrowSystem.ResolveSaveSkillAsync(
            choiceContext,
            this,
            cardPlay,
            new[] { cardPlay.Target },
            new LilySaveSkillSpec(baseDc, LilySaveSuccessEffect.HalfDamage, dice));

        if (results.Any(r => r.Roll.NaturalRoll <= threshold))
        {
            await CardPileCmd.Draw(choiceContext, 1m, Owner);
        }
    }
}
