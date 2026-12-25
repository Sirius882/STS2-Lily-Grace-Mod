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
/// 27. Extraction（萃取）：普通技能，1 费；
/// 造成 2d10 伤害，豁免 DC 12（升级后 15），豁免成功减半；若未豁免或被本牌击杀，补充 1 瓶调香瓶并抽 1（升级后 2）张牌。
/// </summary>
public sealed class LilyExtraction : LilyCardModel
{
    public LilyExtraction()
        : base(1, CardType.Skill, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyExtraction.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("Dc", 12),
            new IntVar("DrawCount", 1)
        };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-PERFUME_BOTTLE", "LILY-SAVING_THROW");

    protected override void OnUpgrade()
    {
        DynamicVars["Dc"].UpgradeValueBy(3m);
        DynamicVars["DrawCount"].UpgradeValueBy(1m);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        IReadOnlyList<Creature> targets = ResolveEnemyTargets(cardPlay);
        if (targets.Count == 0)
        {
            return;
        }
        LilyDiceExpression dice = new LilyDiceExpression(2, 10);
        int baseDc = IsUpgraded ? 15 : 12;

        IReadOnlyList<LilySaveTargetResult> results = await LilySavingThrowSystem.ResolveSaveSkillAsync(
            choiceContext,
            this,
            cardPlay,
            targets,
            new LilySaveSkillSpec(baseDc, LilySaveSuccessEffect.HalfDamage, dice));

        int replenishCount = results.Count(r => !r.Saved || r.Target.IsDead);
        if (replenishCount > 0)
        {
            PerfumeBlendingBottle.GetFor(Owner)?.Replenish(replenishCount);
            await CardPileCmd.Draw(choiceContext, IsUpgraded ? 2m : 1m, Owner);
        }
    }
}
