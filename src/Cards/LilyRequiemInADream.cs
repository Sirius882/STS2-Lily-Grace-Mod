using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Lily.Mechanics;
using Lily.Powers;
using Lily.Relics;
using Lily.Visuals;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace Lily.Cards;

/// <summary>
/// 36. Requiem in a Dream（梦中的安魂曲）：稀有技能，2 费，消耗 1 瓶调香瓶；
/// 对一名敌人进行战中魅力检定（升级后仅本次检定 +1d4）。若成功，目标直接死亡并成为你的可召唤遗物；
/// 若失败，造成 2d20 伤害（豁免 DC 16 / 升级后 DC 18），并将你的战中魅力检定加值加入伤害检定。
/// </summary>
public sealed class LilyRequiemInADream : LilyCardModel
{
    public LilyRequiemInADream()
        : base(2, CardType.Skill, CardRarity.Rare, TargetType.AnyEnemy)
    {
    }

    public override int PerfumeBottleCost => 1;

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyRequiemInADream.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new IntVar("FailDc", 16) };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-PERFUME_BOTTLE", "LILY-CHARISMA_CHECK");

    protected override void OnUpgrade()
    {
        DynamicVars["FailDc"].UpgradeValueBy(2m);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);
        if (cardPlay.Target.IsDead || !TrySpendPerfumeBottles(cardPlay))
        {
            return;
        }

        ICombatState? combatState = CombatState ?? Owner.Creature.CombatState;
        IRunState runState = combatState?.RunState ?? Owner.RunState;
        Rng rng = LilyDice.GetDeterministicRng(runState);

        RoomType enemyRoomType = combatState != null
            ? LilyCharismaSystem.ResolveEnemyRoomTypeForCcib(runState, combatState)
            : RoomType.Monster;
        int? dcOpt = LilyCharismaSystem.GetInBattleDc(runState.CurrentActIndex, enemyRoomType, cardPlay.Target.Monster);

        bool charismaSuccess = false;
        int rolledTotal = 0;
        int dcUsed = 0;

        if (dcOpt.HasValue)
        {
            dcUsed = dcOpt.Value;
            int advLevel = LilyStatService.GetCharismaCheckAdvantageLevel(Owner);
            int ccibBonus = LilyStatService.RollCharismaBonus(Owner, rng, consume: true);
            int upgradeOneTimeBonus = IsUpgraded ? rng.NextInt(1, 5) : 0;
            LilyD20RollResult roll = LilyStatService.RollD20WithAdvantageLevel(
                Owner,
                Owner.Creature,
                rng,
                advLevel,
                modifier: ccibBonus + upgradeOneTimeBonus,
                dc: dcUsed);
            charismaSuccess = roll.IsSuccess(useCriticalRules: true);
            rolledTotal = roll.Total;

            Textbook.OnCharismaInBattleResolved(Owner, charismaSuccess);
        }

        if (charismaSuccess)
        {
            await LilyCharismaSystem.GrantCapturedEnemyRelicAsync(Owner, cardPlay.Target);
            LilyCalloutHelper.ShowKey(
                Owner.Creature,
                "CHARISMA_IN_PASS",
                ("Enemy", cardPlay.Target.Name),
                ("Roll", rolledTotal),
                ("Dc", dcUsed));
            LilyCharismaSystem.MarkSkipAfterDeathCharisma(cardPlay.Target);
            await CreatureCmd.Kill(cardPlay.Target, this, force: true);
            return;
        }

        int damageCcibBonus = LilyStatService.RollCharismaBonus(Owner, rng, consume: false);
        int failDc = IsUpgraded ? 18 : 16;
        await LilySavingThrowSystem.ResolveSaveSkillAsync(
            choiceContext,
            this,
            cardPlay,
            new[] { cardPlay.Target },
            new LilySaveSkillSpec(
                failDc,
                LilySaveSuccessEffect.HalfDamage,
                new LilyDiceExpression(2, 20, damageCcibBonus)),
            rng);
    }
}
