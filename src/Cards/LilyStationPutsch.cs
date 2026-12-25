using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Lily.Mechanics;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace Lily.Cards;

/// <summary>
/// 74. Station Putsch（车站暴动）：稀有技能，2 费，消耗 2 瓶调香瓶；
/// 对全体敌人造成伤害：你与目标每有 1 点正优势差值（Lily 优势 - 目标优势），造成 1 次 1d20 伤害（升级后额外造成 1 次），豁免 DC 15（豁免成功无伤害）。
/// </summary>
public sealed class LilyStationPutsch : LilyCardModel
{
    public LilyStationPutsch()
        : base(2, CardType.Skill, CardRarity.Rare, TargetType.AllEnemies)
    {
    }

    public override int PerfumeBottleCost => 2;

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyStationPutsch.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("Dc", 15),
            new IntVar("ExtraHits", 0)
        };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-PERFUME_BOTTLE", "LILY-ADVANTAGE");

    protected override void OnUpgrade()
    {
        DynamicVars["ExtraHits"].UpgradeValueBy(1m);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!TrySpendPerfumeBottles(cardPlay))
        {
            return;
        }

        ICombatState? combatState = CombatState ?? Owner.Creature.CombatState;
        if (combatState == null)
        {
            return;
        }

        int ownerAdv = LilyStatService.GetAdvantage(Owner.Creature);
        int extraHits = IsUpgraded ? 1 : 0;

        foreach (Creature enemy in combatState.HittableEnemies.Where(e => e.IsAlive).ToList())
        {
            int diff = Math.Max(0, ownerAdv - LilyStatService.GetAdvantage(enemy));
            int hits = diff + extraHits;
            for (int i = 0; i < hits; i++)
            {
                if (enemy.IsDead || CombatManager.Instance.IsOverOrEnding)
                {
                    break;
                }
                await LilySavingThrowSystem.ResolveSaveSkillAsync(
                    choiceContext,
                    this,
                    cardPlay,
                    new[] { enemy },
                    new LilySaveSkillSpec(15, LilySaveSuccessEffect.NoDamage, new LilyDiceExpression(1, 20)));
            }
        }
    }
}
