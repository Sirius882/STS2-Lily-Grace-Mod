using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using HarmonyLib;
using Lily.Cards;
using Lily.Core;
using Lily.Powers;
using Lily.Visuals;
using Godot;
using MegaCrit.Sts2.Core.Audio.Debug;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.ValueProps;

namespace Lily.Mechanics;

/// <summary>
/// 攻击命中步结果（供单元测试与管线共用）。
/// </summary>
public readonly record struct LilyAttackRollOutcome(
    bool IsHit,
    bool IsCrit,
    bool IsNat1Miss,
    LilyD20RollResult Roll,
    int TargetAc,
    bool TriggeredGateOfHeart = false)
{
    /// <summary>Change Note 27-1-1.1：常规命中或触发暴击均会造成伤害。</summary>
    public bool DealsDamage => IsHit || IsCrit;

    /// <summary>
    /// Change Note 27-1-1.1：常规攻击检定管常规 1× 伤害，暴击判定管额外暴击伤害（critMultiplier - 1）。
    /// 命中+暴击 = critMultiplier；未过 AC+暴击 = critMultiplier - 1；仅命中 = 1；皆未过 = 0。
    /// </summary>
    public decimal GetDamageMultiplier(decimal critMultiplier)
    {
        if (IsCrit)
        {
            return IsHit ? critMultiplier : Math.Max(0m, critMultiplier - 1m);
        }
        return IsHit ? 1m : 0m;
    }
}

/// <summary>
/// 莉莉攻击检定与伤害管线（对应 角色基础.md §5 &amp; §7 专注联动）：
/// - 适用范围：莉莉打出的所有攻击牌，以及敌方以莉莉为目标的攻击。
/// - Step 1: 1d20 攻击检定（26-12-30.1 + 27-1-1.1：天然1必定失手且不暴击；常规命中 roll + attack_bonus >= target.AC 与自然骰暴击判定独立执行，暴击不跳过 AC 检定）。
/// - Step 2: 伤害确定（常规检定管 1×，暴击判定管额外暴击倍率 critMult-1）。
/// - Step 3 (Focus): 莉莉维持专注期间，每次受击且造成伤害（含被原版格挡吸收，但完全失手及被 Osty 挡下时不触发）触发专注检定。
/// </summary>
public static class LilyAttackPipeline
{
    private sealed class AttackRollBox
    {
        public LilyAttackRollOutcome Outcome { get; set; }
        public bool HasOutcome { get; set; }
        public List<(Creature Target, bool IsCrit, bool HadAdvantage)> HitTargets { get; } = new();
        public List<(Creature Target, bool IsCrit, decimal DamageMultiplier)> HitMultipliers { get; } = new();
    }

    private static readonly ConditionalWeakTable<CardPlay, AttackRollBox> CardPlayOutcomes = new();

    public static bool TryGetCardPlayOutcome(CardPlay? cardPlay, out LilyAttackRollOutcome outcome)
    {
        if (cardPlay != null && CardPlayOutcomes.TryGetValue(cardPlay, out AttackRollBox? box) && box.HasOutcome)
        {
            outcome = box.Outcome;
            return true;
        }
        outcome = default;
        return false;
    }

    public static bool TryGetCardPlayHits(CardPlay? cardPlay, out IReadOnlyList<(Creature Target, bool IsCrit)> hits)
    {
        if (cardPlay != null && CardPlayOutcomes.TryGetValue(cardPlay, out AttackRollBox? box) && box.HitTargets.Count > 0)
        {
            hits = box.HitTargets.Select(h => (h.Target, h.IsCrit)).ToList();
            return true;
        }
        hits = Array.Empty<(Creature, bool)>();
        return false;
    }

    public static bool TryGetCardPlayHitDetails(CardPlay? cardPlay, out IReadOnlyList<(Creature Target, bool IsCrit, bool HadAdvantage)> hits)
    {
        if (cardPlay != null && CardPlayOutcomes.TryGetValue(cardPlay, out AttackRollBox? box) && box.HitTargets.Count > 0)
        {
            hits = box.HitTargets;
            return true;
        }
        hits = Array.Empty<(Creature, bool, bool)>();
        return false;
    }

    public static bool TryGetCardPlayHitMultipliers(CardPlay? cardPlay, out IReadOnlyList<(Creature Target, bool IsCrit, decimal DamageMultiplier)> hits)
    {
        if (cardPlay != null && CardPlayOutcomes.TryGetValue(cardPlay, out AttackRollBox? box) && box.HitMultipliers.Count > 0)
        {
            hits = box.HitMultipliers;
            return true;
        }
        hits = Array.Empty<(Creature, bool, decimal)>();
        return false;
    }
    private static readonly AsyncLocal<int> AttackCommandDamageDepth = new();

    /// <summary>
    /// 指示当前是否处于 AttackCommand 的伤害结算内部（以便区分 Save 技能伤害与普通攻击伤害）。
    /// </summary>
    internal static bool IsExecutingAttackCommandDamage => AttackCommandDamageDepth.Value > 0;

    private static readonly AccessTools.FieldRef<AttackCommand, decimal> DamagePerHitRef =
        AccessTools.FieldRefAccess<AttackCommand, decimal>("_damagePerHit");

    private static readonly AccessTools.FieldRef<AttackCommand, CalculatedDamageVar?> CalculatedDamageVarRef =
        AccessTools.FieldRefAccess<AttackCommand, CalculatedDamageVar?>("_calculatedDamageVar");

    private static readonly AccessTools.FieldRef<AttackCommand, int> HitCountRef =
        AccessTools.FieldRefAccess<AttackCommand, int>("_hitCount");

    private static readonly AccessTools.FieldRef<AttackCommand, ICombatState?> CombatStateRef =
        AccessTools.FieldRefAccess<AttackCommand, ICombatState?>("_combatState");

    private static readonly AccessTools.FieldRef<AttackCommand, List<List<DamageResult>>> ResultsRef =
        AccessTools.FieldRefAccess<AttackCommand, List<List<DamageResult>>>("_results");

    private static readonly AccessTools.FieldRef<AttackCommand, Func<Task>?> BeforeDamageRef =
        AccessTools.FieldRefAccess<AttackCommand, Func<Task>?>("_beforeDamage");

    private static readonly AccessTools.FieldRef<AttackCommand, Func<Task>?> AfterAttackerAnimRef =
        AccessTools.FieldRefAccess<AttackCommand, Func<Task>?>("_afterAttackerAnim");

    private static readonly System.Reflection.MethodInfo GetPossibleTargetsMethod =
        AccessTools.Method(typeof(AttackCommand), "GetPossibleTargets")
        ?? throw new MissingMethodException(typeof(AttackCommand).FullName, "GetPossibleTargets");

    private static IReadOnlyList<Creature> InvokeGetPossibleTargets(AttackCommand command)
    {
        return (IReadOnlyList<Creature>)(GetPossibleTargetsMethod.Invoke(command, null) ?? Array.Empty<Creature>());
    }

    private static readonly AccessTools.FieldRef<AttackCommand, string?> AttackerAnimNameRef =
        AccessTools.FieldRefAccess<AttackCommand, string?>("_attackerAnimName");

    private static readonly AccessTools.FieldRef<AttackCommand, float> AttackerAnimDelayRef =
        AccessTools.FieldRefAccess<AttackCommand, float>("_attackerAnimDelay");

    private static readonly AccessTools.FieldRef<AttackCommand, string?> AttackerSfxRef =
        AccessTools.FieldRefAccess<AttackCommand, string?>("_attackerSfx");

    private static readonly AccessTools.FieldRef<AttackCommand, string?> TmpAttackerSfxRef =
        AccessTools.FieldRefAccess<AttackCommand, string?>("_tmpAttackerSfx");

    private static readonly AccessTools.FieldRef<AttackCommand, Creature?> VisualAttackerRef =
        AccessTools.FieldRefAccess<AttackCommand, Creature?>("_visualAttacker");

    private static readonly AccessTools.FieldRef<AttackCommand, bool> ShouldPlayAnimationRef =
        AccessTools.FieldRefAccess<AttackCommand, bool>("_shouldPlayAnimation");

    /// <summary>
    /// 纯算法判定 Step 1 攻击检定。
    /// </summary>
    public static MegaCrit.Sts2.Core.Entities.Players.Player? ResolveQueueOwner(Creature attacker, Creature? target)
    {
        if (attacker.Player?.Character is Lily.Core.Lily)
            return attacker.Player;
        if (attacker.Monster is Osty && attacker.PetOwner?.Character is Lily.Core.Lily)
            return attacker.PetOwner;
        if (LilySummonSystem.IsSummonedAlly(attacker))
            return attacker.GetPower<LilySummonedAllyPower>()?.SourceRelic?.Owner;
        if (LilySummonSystem.IsPhantomAlly(attacker))
            return attacker.PetOwner;
        if (target?.Player?.Character is Lily.Core.Lily)
            return target.Player;
        if (target?.Monster is Osty && target.PetOwner?.Character is Lily.Core.Lily)
            return target.PetOwner;
        if (target != null && LilySummonSystem.IsPhantomAlly(target))
            return target.PetOwner;
        if (target != null && LilySummonSystem.IsSummonedAlly(target))
            return target.GetPower<LilySummonedAllyPower>()?.SourceRelic?.Owner;
        return null;
    }

    public static LilyAttackRollOutcome EvaluateAttackRoll(
        Creature attacker,
        Creature target,
        Rng rng,
        int cardAttackBonusOffset = 0)
    {
        int attackBonus = LilyStatService.GetAttackBonus(attacker, cardAttackBonusOffset)
            + LilyStatService.RollAttackRollBonus(attacker.Player, attacker, rng);
        int targetAc = LilyStatService.GetArmorClass(target);
        int advLevel = LilyStatService.GetAttackAdvantageLevel(attacker.Player, attacker, target);
        bool mustCrit = LilyStatService.IsAttackMustCrit(attacker.Player, attacker, target);

        bool higherIsBetterForPlayer = attacker.Side == CombatSide.Player;
        LilyD20RollResult roll = LilyStatService.RollD20WithAdvantageLevel(
            attacker.Player,
            attacker,
            rng,
            advLevel,
            attackBonus,
            targetAc,
            out bool anyGateMarked,
            usePreRolledQueue: true,
            queueOwner: ResolveQueueOwner(attacker, target),
            higherIsBetterForPlayer: higherIsBetterForPlayer);

        bool triggeredGateOfHeart = false;
        if (anyGateMarked && attacker.Player != null)
        {
            Lily.Relics.GateOfHeart? gate = attacker.Player.Relics.OfType<Lily.Relics.GateOfHeart>().FirstOrDefault();
            if (gate != null)
            {
                triggeredGateOfHeart = true;
                gate.Flash();
                roll = roll with { Modifier = roll.Modifier + Lily.Relics.GateOfHeart.AttackRollBonus };
            }
        }

        int critThreshold = LilyStatService.GetAttackCritThreshold(attacker, target);
        bool hit = !roll.IsNat1 && roll.Total >= targetAc;
        if (mustCrit)
        {
            return new LilyAttackRollOutcome(IsHit: hit, IsCrit: true, IsNat1Miss: false, roll, targetAc, triggeredGateOfHeart);
        }
        if (roll.IsNat1)
        {
            return new LilyAttackRollOutcome(IsHit: false, IsCrit: false, IsNat1Miss: true, roll, targetAc, triggeredGateOfHeart);
        }
        bool isCrit = roll.IsNat20 || roll.NaturalRoll >= critThreshold;
        return new LilyAttackRollOutcome(IsHit: hit, IsCrit: isCrit, IsNat1Miss: false, roll, targetAc, triggeredGateOfHeart);
    }

    /// <summary>
    /// 判定某条 <see cref="AttackCommand"/> 是否应当走莉莉 D&amp;D 攻击检定管线。
    /// </summary>
    public static bool ShouldInterceptAttackCommand(AttackCommand command)
    {
        if (command.Attacker == null || !command.DamageProps.IsPoweredAttack())
        {
            return false;
        }

        // 条件 A：莉莉发动的任意受力量加成的攻击（含攻击牌、带攻击检定的技能牌、遗物/能力等其他来源）
        if (command.Attacker.Player?.Character is Lily.Core.Lily)
        {
            return true;
        }

        // 条件 B：莉莉安魂召唤友方或旧友幻影的攻击（角色基础.md §5）
        if (LilySummonSystem.IsSummonedAlly(command.Attacker) || LilySummonSystem.IsPhantomAlly(command.Attacker))
        {
            return true;
        }

        // 条件 C：敌方以莉莉、其 Osty 或旧友幻影为目标（包含敌方多目标中含上述目标）的攻击
        if (command.Attacker.Side == CombatSide.Enemy)
        {
            IReadOnlyList<Creature> possibleTargets = InvokeGetPossibleTargets(command);
            if (possibleTargets.Any(t =>
                t.Player?.Character is Lily.Core.Lily ||
                (t.Monster is Osty && t.PetOwner?.Character is Lily.Core.Lily) ||
                LilySummonSystem.IsPhantomAlly(t)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 在 Harmony Prefix 接管下执行符合 D&amp;D 5e 流程的多段多目标攻击。
    /// </summary>
    public static async Task ExecuteCustomAttackCommandAsync(AttackCommand command, PlayerChoiceContext? choiceContext)
    {
        Creature? attacker = command.Attacker;
        // 单体攻击（Targeting）不会赋值 AttackCommand._combatState，优先从 Attacker.CombatState 读取
        ICombatState? combatState = attacker?.CombatState ?? CombatStateRef(command);
        if (combatState == null || (CombatManager.Instance.IsOverOrEnding && combatState.IsLiveCombat()))
        {
            return;
        }
        if (attacker != null && attacker.IsDead)
        {
            return;
        }

        Rng rng = LilyDice.GetDeterministicRng(combatState.RunState);
        List<List<DamageResult>> allResults = ResultsRef(command);
        Func<Task>? beforeDamage = BeforeDamageRef(command);
        Func<Task>? afterAnim = AfterAttackerAnimRef(command);

        if (afterAnim != null)
        {
            await afterAnim();
        }

        var score = LilyScores.Find(command.ModelSource as CardModel);
        var visual = score.NativeAttack() ? Lily.Patches.LilyCreatureVisualSync.For(attacker) : null;
        bool custom = visual?.CanCue(score) == true && ShouldPlayAnimationRef(command) &&
                      AttackerAnimNameRef(command) == "Attack" && (VisualAttackerRef(command) ?? attacker) == attacker;
        bool cuePending = custom;
        async Task PresentFirstRoll(bool missed = false)
        {
            if (!cuePending) return;
            cuePending = false;
            // Let existing status changes run before the wrist accent. A
            // Feint decrement can itself take up to two thirds of a second.
            attacker!.GetCreatureNode()?.SetAnimationTrigger("Attack");
            if (missed) visual!.MarkMiss();
            await visual!.WaitForImpact(score);
        }
        if (!custom && ShouldPlayAnimationRef(command))
        {
            string? animName = AttackerAnimNameRef(command);
            string? atkSfx = AttackerSfxRef(command);
            string? tmpAtkSfx = TmpAttackerSfxRef(command);
            if (!string.IsNullOrEmpty(atkSfx))
            {
                SfxCmd.Play(atkSfx);
            }
            else if (!string.IsNullOrEmpty(tmpAtkSfx))
            {
                NDebugAudioManager.Instance?.Play(tmpAtkSfx);
            }
            if (!string.IsNullOrEmpty(animName))
            {
                Creature? visualAttacker = VisualAttackerRef(command) ?? attacker;
                if (visualAttacker != null)
                {
                    await CreatureCmd.TriggerAnim(visualAttacker, animName, AttackerAnimDelayRef(command));
                }
            }
        }

        CardModel? cardSource = command.ModelSource as CardModel;
        bool isLilyPlayerAttack = attacker?.Player?.Character is Lily.Core.Lily && command.DamageProps.IsPoweredAttack();
        bool isLilyCardAttack = command.CardPlay != null && cardSource != null && isLilyPlayerAttack;
        bool isSummonedAllyAttack = LilySummonSystem.IsSummonedAlly(attacker) || LilySummonSystem.IsPhantomAlly(attacker);
        bool shareRollPerTarget = cardSource is ILilySharedAttackRollCard shared && shared.ShareAttackRollAcrossHits;
        Dictionary<Creature, LilyAttackRollOutcome>? sharedRollsByTarget = shareRollPerTarget ? new Dictionary<Creature, LilyAttackRollOutcome>() : null;

        ILilyDiceDamageCard? diceCard = cardSource as ILilyDiceDamageCard;
        int cardAtkOffset = diceCard?.GetCardAttackBonusOffset(command.CardPlay) ?? 0;
        PlayerChoiceContext resolvedChoiceContext = choiceContext ?? new BlockingPlayerChoiceContext();

        await Hook.BeforeAttack(combatState, command);
        int hitCount = Math.Max(0, (int)Hook.ModifyAttackHitCount(combatState, command, Math.Max(1, HitCountRef(command))));

        for (int hitIdx = 0; hitIdx < hitCount; hitIdx++)
        {
            if (CombatManager.Instance.IsOverOrEnding || (attacker != null && attacker.IsDead))
            {
                break;
            }

            IReadOnlyList<Creature> targets = InvokeGetPossibleTargets(command);
            if (isLilyPlayerAttack && attacker != null && attacker.HasPower<LilyPiercingBulletPower>())
            {
                targets = combatState.HittableEnemies.ToList();
            }
            if (targets.Count == 0)
            {
                break;
            }

            if (beforeDamage != null)
            {
                await beforeDamage();
            }

            List<DamageResult> hitResultsThisStrike = new();

            foreach (Creature target in targets.ToList())
            {
                if (target.IsDead || target.CombatState == null || !combatState.ContainsCreature(target) || CombatManager.Instance.IsOverOrEnding)
                {
                    continue;
                }

                if (target.HasPower<LilySomnoireHiddenPower>())
                {
                    if (cuePending) await PresentFirstRoll(true);
                    LilyCalloutHelper.ShowKey(target, "SOMNOIRE_HIDDEN");
                    continue;
                }

                decimal baseDamage = ResolveBaseStrikeDamage(command, target);
                bool targetIsLily = target.Player?.Character is Lily.Core.Lily;
                bool targetIsLilyOsty = target.Monster is Osty && target.PetOwner?.Character is Lily.Core.Lily;
                bool targetIsPhantom = LilySummonSystem.IsPhantomAlly(target);
                bool useAttackRoll = isLilyPlayerAttack || isSummonedAllyAttack || (attacker?.Side == CombatSide.Enemy && (targetIsLily || targetIsLilyOsty || targetIsPhantom));

                if (!useAttackRoll)
                {
                    if (cuePending) await PresentFirstRoll();
                    IEnumerable<DamageResult> normalRes = await CreatureCmd.Damage(
                        resolvedChoiceContext,
                        new[] { target },
                        baseDamage,
                        command.DamageProps,
                        attacker,
                        cardSource,
                        command.CardPlay);
                    hitResultsThisStrike.AddRange(normalRes);
                    continue;
                }

                if (attacker == null)
                {
                    continue;
                }

                // ===== Step 1: Attack Roll (1d20 + attack_bonus vs target.AC) =====
                int firstMeetingPendingDiceSides = 0;
                bool hadFirstMeetingCharge = false;
                bool isFirstSharedHit = !shareRollPerTarget || hitIdx == 0;
                LilyAttackRollOutcome atkRoll;

                if (sharedRollsByTarget != null && sharedRollsByTarget.TryGetValue(target, out LilyAttackRollOutcome cachedRoll))
                {
                    atkRoll = cachedRoll;
                }
                else
                {
                    firstMeetingPendingDiceSides = isLilyCardAttack
                        ? (attacker.GetPower<LilyFirstMeetingChargePower>()?.DiceSides ?? 0)
                        : 0;
                    hadFirstMeetingCharge = isLilyCardAttack && (attacker.GetPower<LilyFirstMeetingChargePower>()?.Amount ?? 0) > 0;

                    atkRoll = EvaluateAttackRoll(attacker, target, rng, cardAtkOffset);
                    if (sharedRollsByTarget != null)
                    {
                        sharedRollsByTarget[target] = atkRoll;
                    }
                    await LilyTrainDisadvantagePower.ConsumeAsync(attacker);
                    if (command.CardPlay != null)
                    {
                        AttackRollBox box = CardPlayOutcomes.GetOrCreateValue(command.CardPlay);
                        if (!box.HasOutcome || atkRoll.IsCrit || (!box.Outcome.DealsDamage && atkRoll.DealsDamage))
                        {
                            box.Outcome = atkRoll;
                            box.HasOutcome = true;
                        }
                        if (atkRoll.DealsDamage)
                        {
                            bool hadAdv = atkRoll.Roll.AdvantageLevel > 0;
                            decimal hitDamageMult = atkRoll.GetDamageMultiplier(LilyStatService.GetCritDamageMultiplier(attacker));
                            int hitTargetIdx = box.HitTargets.FindIndex(h => h.Target == target);
                            if (hitTargetIdx >= 0)
                            {
                                box.HitTargets[hitTargetIdx] = (target, box.HitTargets[hitTargetIdx].IsCrit || atkRoll.IsCrit, box.HitTargets[hitTargetIdx].HadAdvantage || hadAdv);
                                box.HitMultipliers[hitTargetIdx] = (
                                    target,
                                    box.HitMultipliers[hitTargetIdx].IsCrit || atkRoll.IsCrit,
                                    Math.Max(box.HitMultipliers[hitTargetIdx].DamageMultiplier, hitDamageMult));
                            }
                            else
                            {
                                box.HitTargets.Add((target, atkRoll.IsCrit, hadAdv));
                                box.HitMultipliers.Add((target, atkRoll.IsCrit, hitDamageMult));
                            }
                        }
                    }

                    if (isLilyCardAttack)
                    {
                        LilyFeintPower? feint = attacker.GetPower<LilyFeintPower>();
                        if (feint != null && feint.Amount > 0)
                        {
                            await PowerCmd.Decrement(feint);
                        }
                        LilyFirstMeetingChargePower? charge = attacker.GetPower<LilyFirstMeetingChargePower>();
                        if (charge != null && charge.Amount > 0)
                        {
                            await PowerCmd.Decrement(charge);
                        }
                    }

                    string outcomeLabel = atkRoll.IsCrit
                        ? (atkRoll.IsHit ? "CRIT (AC PASS)" : "CRIT (AC MISS)")
                        : atkRoll.IsHit ? "HIT" : atkRoll.IsNat1Miss ? "NAT1 MISS" : "MISS";
                    Log.Info($"[Lily Attack] {attacker.Name} -> {target.Name} rolled {atkRoll.Roll.NaturalRoll}+{atkRoll.Roll.Modifier}={atkRoll.Roll.Total}{atkRoll.Roll.FormatDiceSuffix()} vs AC {atkRoll.TargetAc} => {outcomeLabel}");
                }

                if (cuePending) await PresentFirstRoll(!atkRoll.DealsDamage);
                if (!atkRoll.DealsDamage)
                {
                    if (isFirstSharedHit)
                    {
                        if (isLilyPlayerAttack && attacker.Player != null)
                        {
                            LilySadnessForMeaninglessPower? sadness = attacker.GetPower<LilySadnessForMeaninglessPower>();
                            if (sadness != null)
                            {
                                await sadness.OnOwnerAttackMissedAsync(resolvedChoiceContext);
                            }
                        }

                        LilyCalloutHelper.ShowKey(target, atkRoll.IsNat1Miss ? "NAT1_MISS_CALLOUT" : "MISS_CALLOUT");

                        // 攻击失手时不触发专注检定（角色基础.md §7）；若目标持有「这次，勇敢一点」或「蓝色的夜晚」则触发对应收益
                        if (target.IsAlive)
                        {
                            LilyFirstMeetingPower? firstMeeting = target.GetPower<LilyFirstMeetingPower>();
                            if (firstMeeting != null)
                            {
                                await firstMeeting.OnAttackMissedTargetAsync(resolvedChoiceContext);
                            }
                            foreach (LilyTbd3Power tbd3 in target.GetPowerInstances<LilyTbd3Power>().ToList())
                            {
                                await tbd3.OnAttackMissedTargetAsync(resolvedChoiceContext);
                            }
                        }
                    }
                    continue;
                }

                if (atkRoll.IsCrit && isFirstSharedHit)
                {
                    string critCalloutKey = atkRoll.IsHit
                        ? (atkRoll.Roll.IsNat20 ? "CRIT_CALLOUT" : "ROLL_CRIT_CALLOUT")
                        : "CRIT_MISS_AC_CALLOUT";
                    LilyCalloutHelper.ShowKey(attacker, critCalloutKey);
                }

                // ===== Step 2: Damage Roll (27-1-1.1: 常规命中 1×，暴击额外 +(critMult - 1)×) =====
                decimal critMult = LilyStatService.GetCritDamageMultiplier(attacker);
                decimal damageMult = atkRoll.GetDamageMultiplier(critMult);
                decimal strikeDamage;
                if (isLilyPlayerAttack)
                {
                    LilyDiceExpression? expr = diceCard?.GetAttackDamageDice(command.CardPlay);
                    if (expr.HasValue)
                    {
                        strikeDamage = LilyDice.RollDamage(rng, expr.Value, isCrit: damageMult != 1m, critMultiplier: damageMult);
                    }
                    else
                    {
                        strikeDamage = damageMult != 1m ? baseDamage * damageMult : baseDamage;
                    }
                    strikeDamage = Math.Max(0m, strikeDamage + LilyStatService.RollDamageRollBonus(
                        attacker.Player,
                        attacker,
                        target,
                        rng,
                        damageMult,
                        includeAdvantageBonus: true,
                        extraRelativeAdv: hadFirstMeetingCharge ? 1 : 0));
                    if (hadFirstMeetingCharge && firstMeetingPendingDiceSides > 0)
                    {
                        int fmBonus = rng.NextInt(1, firstMeetingPendingDiceSides + 1);
                        strikeDamage += damageMult != 1m ? LilyDice.ScaleCritDamage(fmBonus, damageMult) : fmBonus;
                    }
                    if (atkRoll.TriggeredGateOfHeart)
                    {
                        int gateBonus = rng.NextInt(1, 7);
                        strikeDamage += damageMult != 1m ? LilyDice.ScaleCritDamage(gateBonus, damageMult) : gateBonus;
                    }
                    strikeDamage += Lily.Relics.TrainFromThePast.RollBonusOnAttackHit(attacker.Player, attacker, rng, atkRoll);
                }
                else if (attacker.Monster is Lily.Monsters.LilyPhantomComrade phantom)
                {
                    decimal rolledPhantomDamage = LilyDice.RollDamage(rng, phantom.DamageDice, isCrit: damageMult != 1m, critMultiplier: damageMult);
                    int advBonus = LilyStatService.RollAdvantageDamageBonus(attacker, target, rng, damageMult);
                    decimal delta = baseDamage - phantom.NominalDamage;
                    strikeDamage = Math.Max(0m, rolledPhantomDamage + advBonus + (damageMult != 1m ? delta * damageMult : delta));
                }
                else
                {
                    strikeDamage = damageMult != 1m ? baseDamage * damageMult : baseDamage;
                }

                int preHitHp = target.CurrentHp;
                int preHitMaxHp = target.MaxHp;

                if (!custom && !string.IsNullOrEmpty(command.HitSfx))
                {
                    SfxCmd.Play(command.HitSfx);
                }
                else if (!custom && !string.IsNullOrEmpty(command.TmpHitSfx))
                {
                    NDebugAudioManager.Instance?.Play(command.TmpHitSfx);
                }
                if (!custom && !string.IsNullOrEmpty(command.HitVfx))
                {
                    VfxCmd.PlayOnCreatureCenter(target, command.HitVfx);
                }

                if (target.IsDead || target.CombatState == null || !combatState.ContainsCreature(target))
                {
                    continue;
                }

                List<DamageResult> hitResults;
                AttackCommandDamageDepth.Value++;
                try
                {
                    hitResults = (await CreatureCmd.Damage(
                        resolvedChoiceContext,
                        new[] { target },
                        strikeDamage,
                        command.DamageProps,
                        attacker,
                        cardSource,
                        command.CardPlay)).ToList();
                }
                finally
                {
                    AttackCommandDamageDepth.Value--;
                }

                hitResultsThisStrike.AddRange(hitResults);

                if (isLilyCardAttack && target.IsAlive && attacker.Player != null)
                {
                    LilyExplosiveBulletPower? explosiveBullet = attacker.GetPower<LilyExplosiveBulletPower>();
                    if (explosiveBullet != null && explosiveBullet.Amount > 0)
                    {
                        await explosiveBullet.ApplyHitToTargetAsync(
                            resolvedChoiceContext,
                            target,
                            attacker,
                            attacker.Player,
                            cardSource);
                    }
                }
                if (isLilyPlayerAttack && atkRoll.IsCrit && attacker.Player != null && isFirstSharedHit)
                {
                    await LilyCreepCloserTempCritPower.ConsumeOnCritAsync(attacker);
                    await Lily.Relics.DreamWeaving.OnLilyCritTriggeredAsync(resolvedChoiceContext, attacker.Player);
                    await LilyLowTidePower.OnLilyCritTriggeredAsync(resolvedChoiceContext, attacker.Player);
                }
                if (isLilyCardAttack && cardSource!.Type == CardType.Skill && target.Side == CombatSide.Enemy && attacker.Player != null)
                {
                    Lily.Relics.PerfumersNotes.OnSkillHitEnemy(attacker.Player, command.CardPlay);
                }

                // ===== Step 3: Focus Check (当莉莉作为被击目标维持专注时，无论是否被格挡挡下；若被 Osty 挡下且未波及莉莉本体则免检定) =====
                bool ostyPrevented = hitResults.Any(r =>
                        r.Receiver != target &&
                        r.Receiver.Monster is Osty &&
                        (r.BlockedDamage > 0 || r.UnblockedDamage > 0 || r.WasTargetKilled)) &&
                    hitResults.Where(r => r.Receiver == target).All(r => r.UnblockedDamage == 0);

                if (targetIsLily && target.IsAlive && !ostyPrevented && LilyFocusSystem.IsMaintainingFocus(target))
                {
                    List<DamageResult> targetResults = hitResults.Where(r => r.Receiver == target).ToList();
                    decimal totalDealtBeforeBlock = targetResults.Sum(r => (decimal)(r.BlockedDamage + r.UnblockedDamage));
                    if (targetResults.Count == 0 && strikeDamage > 0m)
                    {
                        totalDealtBeforeBlock = strikeDamage;
                    }
                    if (totalDealtBeforeBlock > 0m)
                    {
                        await LilyFocusSystem.ResolveHitFocusCheckAsync(target, totalDealtBeforeBlock, preHitHp, preHitMaxHp, rng, attacker);
                    }
                }
            }

            allResults.Add(hitResultsThisStrike);
        }

        if (cuePending) await PresentFirstRoll(true);
        if (attacker != null)
        {
            CombatManager.Instance.History.CreatureAttacked(combatState, attacker, allResults.SelectMany(r => r).ToList());
        }
        await Hook.AfterAttack(combatState, resolvedChoiceContext, command);
    }

    private static decimal ResolveBaseStrikeDamage(AttackCommand command, Creature target)
    {
        CalculatedDamageVar? calcVar = CalculatedDamageVarRef(command);
        if (calcVar != null)
        {
            return calcVar.Calculate(target);
        }
        return DamagePerHitRef(command);
    }
}
