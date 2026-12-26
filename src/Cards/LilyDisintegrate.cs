using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Lily.Mechanics;
using Lily.Relics;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace Lily.Cards;

/// <summary>
/// Disintegrate（解离）：稀有技能，1 费，消耗 3 瓶调香瓶；
/// 对单个敌人造成 10d6+40（升级后 12d6+50）点伤害，豁免 DC 15（升级后 17）；若击杀目标，补充 1 瓶调香瓶。
/// </summary>
public sealed class LilyDisintegrate : LilyCardModel
{
    public LilyDisintegrate()
        : base(1, CardType.Skill, CardRarity.Rare, TargetType.AnyEnemy)
    {
    }

    public override int PerfumeBottleCost => 3;

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyDisintegrate.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("DiceCount", 10),
            new IntVar("FlatDamage", 40),
            new IntVar("Dc", 15),
            new IntVar("PbRefund", 1)
        };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-PERFUME_BOTTLE", "LILY-SAVING_THROW");

    protected override void OnUpgrade()
    {
        DynamicVars["DiceCount"].UpgradeValueBy(2m);
        DynamicVars["FlatDamage"].UpgradeValueBy(10m);
        DynamicVars["Dc"].UpgradeValueBy(2m);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target == null || cardPlay.Target.IsDead)
        {
            return;
        }
        if (!TrySpendPerfumeBottles(cardPlay))
        {
            return;
        }

        Creature target = cardPlay.Target;
        bool wasAlive = target.IsAlive;
        int diceCount = IsUpgraded ? 12 : 10;
        int flatDamage = IsUpgraded ? 50 : 40;
        int baseDc = IsUpgraded ? 17 : 15;
        LilyDiceExpression dice = new(diceCount, 6, flatDamage);

        IReadOnlyList<LilySaveTargetResult> results = await LilySavingThrowSystem.ResolveSaveSkillAsync(
            choiceContext,
            this,
            cardPlay,
            new[] { target },
            new LilySaveSkillSpec(baseDc, LilySaveSuccessEffect.HalfDamage, dice));

        bool slain = wasAlive && results.Any(r => r.Target == target && r.Target.IsDead);
        if (slain)
        {
            PerfumeBlendingBottle.GetFor(Owner)?.Replenish(1);
        }
    }
}
