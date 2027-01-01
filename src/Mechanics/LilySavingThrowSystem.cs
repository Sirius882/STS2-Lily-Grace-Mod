using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Lily.Cards;
using Lily.Core;
using Lily.Powers;
using Lily.Relics;
using Lily.Visuals;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.ValueProps;

namespace Lily.Mechanics;

/// <summary>
/// 敌方行动上下文栈：用于精准识别没有显式传递 creator/applier 的敌方状态牌注入与负面效果施加。
/// </summary>
public static class LilyCombatSourceContext
{
    private sealed class Frame : IDisposable
    {
        private readonly Creature? _previousEnemy;
        private bool _disposed;

        public Frame(Creature? previous) => _previousEnemy = previous;

        public void Dispose()
        {
            if (!_disposed)
            {
                _currentEnemyActor.Value = _previousEnemy;
                _disposed = true;
            }
        }
    }

    private sealed class FallbackMonsterFrame : IDisposable
    {
        private readonly MonsterModel? _previousMonster;
        private bool _disposed;

        public FallbackMonsterFrame(MonsterModel? previous) => _previousMonster = previous;

        public void Dispose()
        {
            if (!_disposed)
            {
                _currentFallbackMonster.Value = _previousMonster;
                _disposed = true;
            }
        }
    }

    private sealed class HealerNode
    {
        public readonly Player? Healer;
        public readonly HealerNode? Prev;
        public volatile bool Active = true;

        public HealerNode(Player? healer, HealerNode? prev)
        {
            Healer = healer;
            Prev = prev;
        }
    }

    private sealed class HealerFrame : IDisposable
    {
        private readonly HealerNode _node;
        private bool _disposed;

        public HealerFrame(HealerNode node) => _node = node;

        public void Dispose()
        {
            if (!_disposed)
            {
                // Marking Active=false invalidates this frame across all copied async ExecutionContexts
                _node.Active = false;
                _disposed = true;
            }
        }
    }

    private static readonly System.Threading.AsyncLocal<Creature?> _currentEnemyActor = new();
    private static readonly System.Threading.AsyncLocal<MonsterModel?> _currentFallbackMonster = new();
    private static readonly System.Threading.AsyncLocal<HealerNode?> _currentHealerNode = new();

    public static Creature? CurrentEnemyActor => _currentEnemyActor.Value;
    public static MonsterModel? CurrentFallbackMonster => _currentFallbackMonster.Value;
    public static bool HasEnemySource =>
        _currentEnemyActor.Value?.Side == CombatSide.Enemy || _currentFallbackMonster.Value != null;
    public static Player? CurrentHealer
    {
        get
        {
            HealerNode? node = _currentHealerNode.Value;
            while (node != null && !node.Active)
            {
                node = node.Prev;
            }
            return node?.Healer;
        }
    }

    public static IDisposable EnterEnemyAction(Creature enemy)
    {
        Creature? prev = _currentEnemyActor.Value;
        _currentEnemyActor.Value = enemy;
        return new Frame(prev);
    }

    public static IDisposable EnterEnemyMonsterContext(MonsterModel monster)
    {
        MonsterModel? prev = _currentFallbackMonster.Value;
        _currentFallbackMonster.Value = monster;
        return new FallbackMonsterFrame(prev);
    }

    public static IDisposable EnterHealer(Player? healer)
    {
        HealerNode? activePrev = _currentHealerNode.Value;
        while (activePrev != null && !activePrev.Active)
        {
            activePrev = activePrev.Prev;
        }
        HealerNode node = new(healer, activePrev);
        _currentHealerNode.Value = node;
        return new HealerFrame(node);
    }
}

/// <summary>
/// 莉莉豁免技能卡（Save Skill）中每个目标的检定结果记录。
/// </summary>
public readonly record struct LilySaveTargetResult(
    Creature Target,
    LilyD20RollResult Roll,
    bool Saved,
    int FinalDamageApplied,
    bool IsCrit = false);

/// <summary>
/// 统一豁免检定管线，覆盖：
/// 1) 敌方对莉莉的塞牌与减益 Debuff（含力量、敏捷降低）；
/// 2) 莉莉打出的豁免技能牌（final_dc = base_dc + Lily.dc_modifier，AoE 统一掷骰一次伤害）。
/// </summary>
public static class LilySavingThrowSystem
{
    /// <summary>
    /// 判定敌方施加给莉莉的 Power 是否属于需要豁免的 Debuff。
    /// </summary>
    public static bool IsEnemyDebuff(PowerModel power, decimal amount)
    {
        // 原版 StrengthPower / DexterityPower 的 PowerType 均为 Buff（AllowNegative=true），
        // 当施加值为负数时即为降低原版力量/敏捷，需要豁免（角色基础.md §6）。
        // 其余 Debuff 仅在增加层数（amount > 0）时属于施加负面效果；递减（PowerCmd.Decrement）不触发豁免。
        return power is StrengthPower or DexterityPower ? amount < 0m : (power.Type == PowerType.Debuff && amount > 0m);
    }

    private static (Creature? Actor, MonsterModel? FallbackMonster) ResolveEnemySource(
        Creature? explicitEnemy,
        ICombatState? combat)
    {
        if (explicitEnemy?.Side == CombatSide.Enemy)
        {
            return (explicitEnemy, null);
        }
        Creature? ctxEnemy = LilyCombatSourceContext.CurrentEnemyActor;
        if (ctxEnemy?.Side == CombatSide.Enemy)
        {
            return (ctxEnemy, null);
        }
        MonsterModel? fallback = LilyCombatSourceContext.CurrentFallbackMonster;
        if (fallback != null && combat != null)
        {
            Creature? liveMatch = combat.Enemies.FirstOrDefault(e => e.IsAlive && e.Monster?.Id == fallback.Id);
            if (liveMatch != null)
            {
                return (liveMatch, null);
            }
        }
        return (null, fallback);
    }

    /// <summary>
    /// 判定敌方向牌堆添加卡牌事件对莉莉而言是否需要豁免，并执行检定。
    /// 返回 true 表示豁免成功（彻底抵消加牌）。
    /// </summary>
    public static bool TryNegateEnemyCardAddition(
        CardModel card,
        PileType pileType,
        Player? explicitCreator,
        Rng? rngOverride = null)
    {
        if (card.Owner?.Character is not Lily.Core.Lily)
        {
            return false;
        }

        if (pileType is not (PileType.Deck or PileType.Draw or PileType.Hand or PileType.Discard))
        {
            return false;
        }

        ICombatState? combat = card.CombatState ?? card.Owner.Creature.CombatState;
        (Creature? enemyActor, MonsterModel? fallbackMonster) = ResolveEnemySource(explicitEnemy: null, combat);
        bool isEnemySourced = (enemyActor != null || fallbackMonster != null) && explicitCreator == null;
        if (!isEnemySourced && explicitCreator == null && card.Type is CardType.Status or CardType.Curse && CombatManager.Instance.IsInProgress)
        {
            bool duringEnemyTurnOrAttack = combat != null &&
                (combat.CurrentSide == CombatSide.Enemy || combat.Allies.Any(a => a.IsAttacking));
            isEnemySourced = duringEnemyTurnOrAttack;
        }

        if (!isEnemySourced)
        {
            return false;
        }

        if (card.Owner.Creature.HasPower<LilySomnoireHiddenPower>())
        {
            LilyCalloutHelper.ShowKey(card.Owner.Creature, "SOMNOIRE_HIDDEN");
            return true;
        }

        Creature target = card.Owner.Creature;
        int currentAct = LilyEnemyStatsDatabase.ResolveCurrentAct(card.CombatState?.RunState ?? card.Owner.RunState);
        int dc = enemyActor != null
            ? LilyEnemyStatsDatabase.GetDc(enemyActor)
            : (fallbackMonster != null ? LilyEnemyStatsDatabase.GetProfile(fallbackMonster, currentAct).DcModifier : 0);
        Rng rng = LilyDice.GetDeterministicRng(card.CombatState?.RunState ?? card.Owner.RunState, rngOverride);
        int bonus = LilyStatService.GetSaveBonus(target) + LilyStatService.RollSaveBonus(target, rng);
        int advLevel = enemyActor != null
            ? LilyStatService.GetAdvantageLevel(target.Player, target, LilyRollKind.Save, enemyActor)
            : LilyStatService.GetAdvantageLevelAgainstMonster(target.Player, target, LilyRollKind.Save, fallbackMonster);

        LilyD20RollResult roll = LilyStatService.RollD20WithAdvantageLevel(card.Owner, target, rng, advLevel, bonus, dc);
        bool saved = roll.IsSuccess(useCriticalRules: true);

        string sourceName = enemyActor?.Name ?? fallbackMonster?.Id.Entry ?? "unknown";
        Log.Info($"[Lily Save] {target.Name} vs {card.Id.Entry} ({pileType}, src={sourceName}) rolled {roll.NaturalRoll}+{bonus}={roll.Total}{roll.FormatDiceSuffix()} vs DC {dc} => {(saved ? "NEGATED" : "FAILED")}");

        if (saved)
        {
            LilyCalloutHelper.ShowKey(target, "SAVE_PASS");
        }
        return saved;
    }

    /// <summary>
    /// 判定敌方对莉莉施加的 Debuff 是否被豁免抵消。
    /// 返回 true 表示豁免成功（彻底抵消施加）。
    /// </summary>
    public static bool TryNegateEnemyDebuff(
        PowerModel power,
        Creature target,
        decimal amount,
        Creature? applier,
        CardModel? cardSource,
        Rng? rngOverride = null)
    {
        if (cardSource != null || target.Player?.Character is not Lily.Core.Lily)
        {
            return false;
        }

        (Creature? enemyActor, MonsterModel? fallbackMonster) = ResolveEnemySource(applier, target.CombatState);
        if (enemyActor == null && fallbackMonster == null)
        {
            return false;
        }

        if (!IsEnemyDebuff(power, amount))
        {
            return false;
        }

        if (target.HasPower<LilySomnoireHiddenPower>())
        {
            LilyCalloutHelper.ShowKey(target, "SOMNOIRE_HIDDEN");
            return true;
        }

        int currentAct = LilyEnemyStatsDatabase.ResolveCurrentAct(target.CombatState?.RunState ?? target.Player.RunState);
        int dc = enemyActor != null
            ? LilyEnemyStatsDatabase.GetDc(enemyActor)
            : LilyEnemyStatsDatabase.GetProfile(fallbackMonster, currentAct).DcModifier;
        Rng rng = LilyDice.GetDeterministicRng(target.CombatState?.RunState ?? target.Player.RunState, rngOverride);
        int bonus = LilyStatService.GetSaveBonus(target) + LilyStatService.RollSaveBonus(target, rng);
        int advLevel = enemyActor != null
            ? LilyStatService.GetAdvantageLevel(target.Player, target, LilyRollKind.Save, enemyActor)
            : LilyStatService.GetAdvantageLevelAgainstMonster(target.Player, target, LilyRollKind.Save, fallbackMonster);

        LilyD20RollResult roll = LilyStatService.RollD20WithAdvantageLevel(target.Player, target, rng, advLevel, bonus, dc);
        bool saved = roll.IsSuccess(useCriticalRules: true);

        string sourceName = enemyActor?.Name ?? fallbackMonster?.Id.Entry ?? "unknown";
        Log.Info($"[Lily Save] {target.Name} vs {power.Id.Entry} ({amount}, src={sourceName}) rolled {roll.NaturalRoll}+{bonus}={roll.Total}{roll.FormatDiceSuffix()} vs DC {dc} => {(saved ? "NEGATED" : "FAILED")}");

        if (saved)
        {
            LilyCalloutHelper.ShowKey(target, "SAVE_PASS");
        }
        return saved;
    }

    /// <summary>
    /// 技能豁免与后续唤醒检定共用同一流程。仅消耗本次施法者施加的豁免减值。
    /// </summary>
    public static async Task<(LilyD20RollResult Roll, bool Crit)> RollAgainstCasterAsync(
        Player? asker, Creature target, Rng rng, int dc)
    {
        Creature? caster = asker?.Creature;
        // 用一生去梦（Une vie à rêver）：敌人每次进行豁免检定前掷 1d10 加在 DC 上。
        if (asker != null && target.Side == CombatSide.Enemy)
        {
            dc += UneVieARever.RollEnemySaveDcBonus(asker, rng);
        }

        int bonus = LilyStatService.GetSaveBonus(target) + LilyStatService.RollSaveBonus(target, rng);
        foreach (var penalty in target.GetPowerInstances<LilySavePenaltyPower>().ToList())
        {
            if (penalty.CasterPlayer != asker || penalty.Amount <= 0) continue;
            bonus -= penalty.Amount;
            await PowerCmd.Remove(penalty);
        }

        int advLevel = LilyStatService.GetAdvantageLevel(target.Player, target, LilyRollKind.Save, caster);
        Player? queueOwner = asker?.Character is Lily.Core.Lily ? asker : target.Player;
        bool higherIsBetterForPlayer = target.Side == CombatSide.Player;
        var roll = LilyStatService.RollD20WithAdvantageLevel(
            target.Player,
            target,
            rng,
            advLevel,
            bonus,
            dc,
            usePreRolledQueue: true,
            queueOwner: queueOwner,
            higherIsBetterForPlayer: higherIsBetterForPlayer);
        await LilyTrainDisadvantagePower.ConsumeAsync(target);
        int threshold = caster == null ? 1 : 21 - LilyStatService.GetAttackCritThreshold(caster, target);
        bool crit = roll.IsNat1 || roll.NaturalRoll <= threshold ||
                    (caster != null && LilyStatService.IsAttackMustCrit(asker, caster, target));
        return (roll, crit);
    }

    /// <summary>
    /// 解析莉莉自身打出的豁免技能牌（供 `专有卡牌.md` 中的法术/技能牌调用）。
    /// AoE 技能先统一掷一次伤害骰，再按各目标自身豁免结果应用全伤 / 半伤 / 无伤。
    /// </summary>
    public static async Task<IReadOnlyList<LilySaveTargetResult>> ResolveSaveSkillAsync(
        PlayerChoiceContext choiceContext,
        CardModel card,
        CardPlay cardPlay,
        IEnumerable<Creature> targets,
        LilySaveSkillSpec spec,
        Rng? rngOverride = null)
    {
        Creature caster = card.Owner.Creature;
        int finalDc = spec.BaseDc + LilyStatService.GetDcModifier(caster);
        Rng rng = LilyDice.GetDeterministicRng(card.CombatState?.RunState ?? card.Owner.RunState, rngOverride);

        // AoE 或单体统一在此先掷出基础伤害值一次；相对优势的 +1d6 加值按各自目标差值单独结算
        int rolledBaseDamage = spec.AoEDamageDice.HasValue
            ? LilyDice.RollDamage(rng, spec.AoEDamageDice.Value, isCrit: false)
            : Math.Max(0, spec.FlatFallbackDamage);
        bool hasDamageRoll = spec.AoEDamageDice.HasValue || rolledBaseDamage > 0;

        if (hasDamageRoll)
        {
            rolledBaseDamage = Math.Max(0, rolledBaseDamage +
                LilyStatService.RollDamageRollBonus(card.Owner, caster, target: null, rng, isCrit: false, includeAdvantageBonus: false));
        }

        List<LilySaveTargetResult> outcomes = new();
        foreach (Creature target in targets.ToList())
        {
            if (target.IsDead)
            {
                continue;
            }

            var (roll, isCrit) = await RollAgainstCasterAsync(card.Owner, target, rng, finalDc);
            // A saving throw can consume visible powers. Cue the attack after
            // that presentation and before creating the first damage number.
            if (outcomes.Count == 0 && Lily.Patches.LilyCreatureVisualSync.For(caster) is { } sync)
                await sync.CueFirstSave(card, target);
            bool saved = roll.IsSuccess(useCriticalRules: true);
            Log.Info($"[Lily Save] {target.Name} vs {card.Id.Entry} rolled {roll.NaturalRoll}+{roll.Modifier}={roll.Total}{roll.FormatDiceSuffix()} vs DC {roll.Dc} => {(isCrit ? (saved ? "CRIT (SAVED)" : "CRIT (FAIL)") : saved ? "SAVED" : "FAIL")}");

            // Change Note 27-1-1.1：常规豁免管常规倍率（失败 1×、减半成功 0.5×、无伤成功 0×），暴击独立管额外倍率 +(critMult - 1)×。
            decimal baseMult = saved
                ? spec.OnSaveSuccess switch
                {
                    LilySaveSuccessEffect.NoDamage => 0m,
                    LilySaveSuccessEffect.HalfDamage => 0.5m,
                    LilySaveSuccessEffect.FullDamage => 1m,
                    _ => 0m
                }
                : 1m;
            decimal critMult = LilyStatService.GetCritDamageMultiplier(caster);
            decimal totalDamageMult = baseMult + (isCrit ? Math.Max(0m, critMult - 1m) : 0m);

            bool willApplyDamage = hasDamageRoll && totalDamageMult > 0m;
            int targetBaseDamage = willApplyDamage
                ? Math.Max(0, rolledBaseDamage + LilyStatService.RollAdvantageDamageBonus(caster, target, rng, 1m))
                : rolledBaseDamage;

            int damageForTarget;
            if (willApplyDamage)
            {
                if (isCrit)
                {
                    string calloutKey = saved
                        ? (spec.OnSaveSuccess == LilySaveSuccessEffect.HalfDamage ? "CRIT_SAVED_HALF_CALLOUT" : "CRIT_SAVED_NO_CALLOUT")
                        : "ROLL_CRIT_CALLOUT";
                    LilyCalloutHelper.ShowKey(caster, calloutKey);
                }
                damageForTarget = totalDamageMult == 1m
                    ? targetBaseDamage
                    : LilyDice.ScaleCritDamage(targetBaseDamage, totalDamageMult);
            }
            else
            {
                damageForTarget = 0;
            }

            if (damageForTarget > 0)
            {
                int preHitHp = target.CurrentHp;
                int preHitMaxHp = target.MaxHp;
                List<DamageResult> dmgResults = (await CreatureCmd.Damage(
                    choiceContext,
                    new[] { target },
                    damageForTarget,
                    ValueProp.Unpowered,
                    caster,
                    card,
                    cardPlay)).ToList();

                bool ostyPrevented = dmgResults.Any(r =>
                        r.Receiver != target &&
                        r.Receiver.Monster is MegaCrit.Sts2.Core.Models.Monsters.Osty &&
                        (r.BlockedDamage > 0 || r.UnblockedDamage > 0 || r.WasTargetKilled)) &&
                    dmgResults.Where(r => r.Receiver == target).All(r => r.UnblockedDamage == 0);

                if (!ostyPrevented && target.Player?.Character is Lily.Core.Lily && target.IsAlive && LilyFocusSystem.IsMaintainingFocus(target))
                {
                    await LilyFocusSystem.ResolveHitFocusCheckAsync(target, damageForTarget, preHitHp, preHitMaxHp, rng, caster);
                }
            }

            await NotifyEnemySaveOutcomeAsync(choiceContext, card.Owner, target, roll.Dc, roll, saved);
            if (card.Type == CardType.Skill && !cardPlay.IsAutoPlay && target.Side == CombatSide.Enemy && (!saved || damageForTarget > 0))
            {
                PerfumersNotes.OnSkillHitEnemy(card.Owner, cardPlay);
            }
            if (isCrit && hasDamageRoll)
            {
                await LilyCreepCloserTempCritPower.ConsumeOnCritAsync(card.Owner.Creature);
                await DreamWeaving.OnLilyCritTriggeredAsync(choiceContext, card.Owner);
                await LilyLowTidePower.OnLilyCritTriggeredAsync(choiceContext, card.Owner);
            }

            outcomes.Add(new LilySaveTargetResult(target, roll, saved, damageForTarget, isCrit));
        }

        return outcomes;
    }

    public static async Task NotifyEnemySaveOutcomeAsync(
        PlayerChoiceContext choiceContext,
        Player? asker,
        Creature target,
        int dc,
        LilyD20RollResult roll,
        bool saved)
    {
        if (saved || asker == null || target.Side != CombatSide.Enemy || target.IsDead)
        {
            return;
        }
        if (dc - roll.Total < 5)
        {
            return;
        }
        TrainFromThePast? train = asker.Relics.OfType<TrainFromThePast>().FirstOrDefault();
        if (train == null)
        {
            return;
        }
        train.Flash();
        int missing = 2 - target.GetPowerAmount<LilyTrainDisadvantagePower>();
        if (missing > 0)
        {
            await PowerCmd.Apply<LilyTrainDisadvantagePower>(choiceContext, target, missing, asker.Creature, null);
        }
    }
}
