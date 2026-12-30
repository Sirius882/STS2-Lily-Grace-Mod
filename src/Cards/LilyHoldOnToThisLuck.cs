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
/// 49. Hold On to This Luck（保存这份幸运）：普通技能，0 费，消耗（升级后获得保留，仍消耗）；
/// 回复 1 点能量；依次进行战内魅力检定、豁免检定与攻击检定（DC/AC 18，升级后 16），任意一项成功则再回复 1 点能量。
/// </summary>
public sealed class LilyHoldOnToThisLuck : LilyCardModel
{
    public LilyHoldOnToThisLuck()
        : base(0, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyHoldOnToThisLuck.webp";

    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { CardKeyword.Exhaust };

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new IntVar("Dc", 18) };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-CHARISMA_CHECK", "LILY-SAVING_THROW");

    protected override void OnUpgrade()
    {
        DynamicVars["Dc"].UpgradeValueBy(-2m);
        AddKeyword(CardKeyword.Retain);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PlayerCmd.GainEnergy(1m, Owner);

        Rng rng = LilyDice.GetDeterministicRng(CombatState?.RunState ?? Owner.RunState);
        int dc = IsUpgraded ? 16 : 18;

        // 1) 无目标战内魅力检定（成功即停止，不再消耗后续骰子）
        int charismaAdv = LilyStatService.GetCharismaCheckAdvantageLevel(Owner);
        int charismaBonus = LilyStatService.RollCharismaBonus(Owner, rng, consume: true);
        LilyD20RollResult charismaRoll = LilyStatService.RollD20WithAdvantageLevel(
            Owner,
            Owner.Creature,
            rng,
            charismaAdv,
            modifier: charismaBonus,
            dc: dc,
            higherIsBetterForPlayer: true);
        bool charismaSuccess = charismaRoll.IsSuccess(useCriticalRules: true);
        Textbook.OnCharismaInBattleResolved(Owner, charismaSuccess);
        if (charismaSuccess)
        {
            Log.Info($"[Lily Fortune] DC/AC {dc} => CCiB {charismaRoll.NaturalRoll}+{charismaBonus}={charismaRoll.Total}(True) => +1 Energy (short-circuit)");
            await PlayerCmd.GainEnergy(1m, Owner);
            return;
        }

        // 2) 无目标豁免检定
        int saveAdv = LilyStatService.GetAdvantageLevel(Owner, Owner.Creature, LilyRollKind.Save);
        int saveBonus = LilyStatService.GetSaveBonus(Owner.Creature) + LilyStatService.RollSaveBonus(Owner.Creature, rng);
        LilyD20RollResult saveRoll = LilyStatService.RollD20WithAdvantageLevel(
            Owner,
            Owner.Creature,
            rng,
            saveAdv,
            modifier: saveBonus,
            dc: dc,
            higherIsBetterForPlayer: true);
        await LilyTrainDisadvantagePower.ConsumeAsync(Owner.Creature);
        bool saveSuccess = saveRoll.IsSuccess(useCriticalRules: true);
        if (saveSuccess)
        {
            Log.Info($"[Lily Fortune] DC/AC {dc} => CCiB {charismaRoll.Total}(False), Save {saveRoll.NaturalRoll}+{saveBonus}={saveRoll.Total}(True) => +1 Energy (short-circuit)");
            await PlayerCmd.GainEnergy(1m, Owner);
            return;
        }

        // 3) 无目标攻击检定（vs AC 18/16）
        int atkAdv = LilyStatService.GetAttackAdvantageLevel(Owner, Owner.Creature, target: null);
        int atkBonus = LilyStatService.GetAttackBonus(Owner.Creature) + LilyStatService.RollAttackRollBonus(Owner, Owner.Creature, rng);
        LilyD20RollResult atkRoll = LilyStatService.RollD20WithAdvantageLevel(
            Owner,
            Owner.Creature,
            rng,
            atkAdv,
            modifier: atkBonus,
            dc: dc,
            higherIsBetterForPlayer: true);
        await LilyTrainDisadvantagePower.ConsumeAsync(Owner.Creature);
        int critThreshold = LilyStatService.GetAttackCritThreshold(Owner.Creature);
        bool atkSuccess = !atkRoll.IsNat1 && (atkRoll.IsNat20 || atkRoll.NaturalRoll >= critThreshold || atkRoll.Total >= dc);

        Log.Info(
            $"[Lily Fortune] DC/AC {dc} => CCiB {charismaRoll.NaturalRoll}+{charismaBonus}={charismaRoll.Total}(False), " +
            $"Save {saveRoll.NaturalRoll}+{saveBonus}={saveRoll.Total}(False), " +
            $"Atk {atkRoll.NaturalRoll}+{atkBonus}={atkRoll.Total}({atkSuccess}) => {(atkSuccess ? "+1 Energy" : "NONE")}");

        if (atkSuccess)
        {
            await PlayerCmd.GainEnergy(1m, Owner);
        }
    }
}
