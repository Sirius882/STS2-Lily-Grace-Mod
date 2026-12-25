using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using Lily.Mechanics;
using Lily.Powers;
using Lily.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;

namespace Lily.Cards;

/// <summary>
/// 6. Sleepy Perfume（助眠香）：基本技能，1 费，消耗 1 瓶调香瓶；
/// 目标进行豁免（基础 DC 13），失败则陷入昏沉（眩晕跳过回合），持续 3 回合；
/// 期间目标每次受击或回合开始时进行豁免（DC 16 / 升级后 DC 18），失败则继续昏沉，成功或持续回合结束后解除。专注。
/// 当敌人因本牌陷入昏沉时，其优势层数 -1。
/// </summary>
public sealed class LilySleepyPerfume : LilyCardModel, ITranscendenceCard
{
    public LilySleepyPerfume()
        : base(1, CardType.Skill, CardRarity.Basic, TargetType.AnyEnemy)
    {
    }

    public override int PerfumeBottleCost => 1;

    public CardModel GetTranscendenceTransformedCard() => ModelDb.Card<LilyThenCloseYourEyes>();

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilySleepyPerfume.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("InitialDc", 13),
            new IntVar("OngoingDc", 16),
            new IntVar("Duration", 3)
        };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-PERFUME_BOTTLE").Concat(LilyDazeHelpers.BuildDazeHoverTips());

    protected override void OnUpgrade()
    {
        DynamicVars["OngoingDc"].UpgradeValueBy(2m);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);

        if (cardPlay.Target.IsDead || !TrySpendPerfumeBottles(cardPlay))
        {
            return;
        }

        const int initialBaseDc = 13;
        int ongoingBaseDc = IsUpgraded ? 18 : 16;
        const int duration = 3;
        int dcModifier = LilyStatService.GetDcModifier(Owner.Creature);

        IReadOnlyList<LilySaveTargetResult> results = await LilySavingThrowSystem.ResolveSaveSkillAsync(
            choiceContext,
            this,
            cardPlay,
            new[] { cardPlay.Target },
            new LilySaveSkillSpec(initialBaseDc, LilySaveSuccessEffect.NoDamage));

        if (results.Count == 0)
        {
            return;
        }

        LilySaveTargetResult outcome = results[0];
        if (outcome.Saved)
        {
            LilyCalloutHelper.ShowKey(cardPlay.Target, "SAVE_PASS");
            return;
        }

        LilyDazeFocusEffect focusEffect = new(
            cardPlay.Target,
            "SLEEPY_PERFUME",
            () => ModelDb.Card<LilySleepyPerfume>().Title);
        await LilyDazeHelpers.ApplyFocusedDazeAsync(
            choiceContext,
            this,
            Owner,
            cardPlay.Target,
            ongoingBaseDc + dcModifier,
            duration,
            focusEffect,
            wakeOnAttack: true);
    }
}
