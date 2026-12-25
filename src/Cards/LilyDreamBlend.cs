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
/// 64. Dream Blend（幻梦调和）：罕见技能，1 费，消耗；
/// 令目标进行豁免（DC 16，升级后 18），失败则使目标在本场战斗中减少 1（升级后 2）层优势；
/// 同时你永久获得等于 max(0, 你的优势层数 - 目标优势层数) 的技能 DC 加值。
/// </summary>
public sealed class LilyDreamBlend : LilyCardModel
{
    public LilyDreamBlend()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { CardKeyword.Exhaust };

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyDreamBlend.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("BaseDc", 16),
            new IntVar("AdvReduce", 1)
        };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-ADVANTAGE", "LILY-SAVING_THROW");

    protected override void OnUpgrade()
    {
        DynamicVars["BaseDc"].UpgradeValueBy(2m);
        DynamicVars["AdvReduce"].UpgradeValueBy(1m);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);

        int baseDc = IsUpgraded ? 18 : 16;
        int advReduce = IsUpgraded ? 2 : 1;

        IReadOnlyList<LilySaveTargetResult> results = await LilySavingThrowSystem.ResolveSaveSkillAsync(
            choiceContext,
            this,
            cardPlay,
            new[] { cardPlay.Target },
            new LilySaveSkillSpec(baseDc, LilySaveSuccessEffect.NoDamage));

        if (results.Count > 0 && !results[0].Saved && !cardPlay.Target.IsDead)
        {
            await PowerCmd.Apply<LilyEnchantedPower>(choiceContext, cardPlay.Target, advReduce, Owner.Creature, this);
        }
        else if (results.Count > 0 && results[0].Saved)
        {
            LilyCalloutHelper.ShowKey(cardPlay.Target, "SAVE_PASS");
        }

        int diff = Math.Max(0, LilyStatService.GetAdvantage(Owner.Creature) - LilyStatService.GetAdvantage(cardPlay.Target));
        if (diff > 0 && Owner.Creature.IsAlive)
        {
            await PowerCmd.Apply<LilyDreamBlendPower>(choiceContext, Owner.Creature, diff, Owner.Creature, this);
        }
    }
}
