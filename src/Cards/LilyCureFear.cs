using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using Lily.Mechanics;
using Lily.Powers;
using Lily.Relics;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.ValueProps;

namespace Lily.Cards;

/// <summary>
/// 23. Cure Fear（治愈恐惧）：罕见技能，0 费；
/// 选择一名敌人进行豁免（DC 10/14 + 你的战中魅力检定加值）。失败则其在本场战斗中优势层数 -1。
/// </summary>
public sealed class LilyCureFear : LilyCardModel
{
    public LilyCureFear()
        : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyCureFear.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new IntVar("BaseDc", 10) };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-ADVANTAGE", "LILY-CHARISMA_CHECK");

    protected override void OnUpgrade()
    {
        DynamicVars["BaseDc"].UpgradeValueBy(4m);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);

        Rng rng = LilyDice.GetDeterministicRng(CombatState?.RunState ?? Owner.RunState);
        int ccibBonus = LilyStatService.RollCharismaBonus(Owner, rng, consume: false);
        int baseDc = (IsUpgraded ? 14 : 10) + ccibBonus;

        IReadOnlyList<LilySaveTargetResult> results = await LilySavingThrowSystem.ResolveSaveSkillAsync(
            choiceContext,
            this,
            cardPlay,
            new[] { cardPlay.Target },
            new LilySaveSkillSpec(baseDc, LilySaveSuccessEffect.NoDamage),
            rng);

        if (results.Count == 0 || results[0].Saved || cardPlay.Target.IsDead)
        {
            if (results.Count > 0 && results[0].Saved)
            {
                Lily.Visuals.LilyCalloutHelper.ShowKey(cardPlay.Target, "SAVE_PASS");
            }
            return;
        }

        await PowerCmd.Apply<LilyEnchantedPower>(choiceContext, cardPlay.Target, 1m, Owner.Creature, this);
    }
}
