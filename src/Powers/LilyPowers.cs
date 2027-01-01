using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using HarmonyLib;
using Lily.Cards;
using Lily.Mechanics;
using Lily.Relics;
using Lily.Visuals;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.ValueProps;

namespace Lily.Powers;

/// <summary>
/// 护甲等级（AC）能力：展示莉莉（或被赋予 AC 的生物）当前战斗内的 AC 数值。
/// </summary>
public sealed class LilyArmorClassPower : CustomPowerModel, ILilyStatModifier
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    protected override bool IsVisibleInternal => false;

    public override string CustomPackedIconPath => "res://lily/images/powers/ac_power.png";

    public override string CustomBigIconPath => "res://lily/images/powers/ac_power.png";

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        new IHoverTip[] { HoverTipFactory.Static(StaticHoverTip.Block) };

    public int GetArmorClassBonus(Creature owner) => IsMutable && owner == Owner ? Amount : 0;
}

/// <summary>
/// 专注状态能力（默认唯一，持有战地施法者时可同时维持 2 个）：挂载在战斗内 Creature 实例上，确保状态严格绑定战斗生命周期。
/// Focus (Concentration) state power attached to Owner inside CombatState.
/// </summary>
public sealed class LilyFocusPower : CustomPowerModel
{
    private List<ILilyFocusEffect> _activeEffects = new();

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Single;

    public override string CustomPackedIconPath => "res://lily/images/powers/focus_power.png";

    public override string CustomBigIconPath => "res://lily/images/powers/focus_power.png";

    public IReadOnlyList<ILilyFocusEffect> ActiveEffects => _activeEffects;

    public ILilyFocusEffect? ActiveEffect => _activeEffects.Count > 0 ? _activeEffects[^1] : null;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new StringVar("FocusName", "None") };

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _activeEffects = _activeEffects.ToList();
    }

    internal bool ContainsEffect(ILilyFocusEffect effect) => _activeEffects.Contains(effect);

    internal void AddEffect(ILilyFocusEffect effect)
    {
        AssertMutable();
        if (!_activeEffects.Contains(effect))
        {
            _activeEffects.Add(effect);
        }
        SyncFocusName();
    }

    internal bool RemoveEffect(ILilyFocusEffect effect)
    {
        AssertMutable();
        bool removed = _activeEffects.Remove(effect);
        if (removed)
        {
            SyncFocusName();
        }
        return removed;
    }

    internal ILilyFocusEffect? RemoveOldestEffect()
    {
        AssertMutable();
        if (_activeEffects.Count == 0)
        {
            return null;
        }
        ILilyFocusEffect oldest = _activeEffects[0];
        _activeEffects.RemoveAt(0);
        SyncFocusName();
        return oldest;
    }

    internal List<ILilyFocusEffect> TakeEffectsById(string effectId)
    {
        AssertMutable();
        List<ILilyFocusEffect> matched = _activeEffects.Where(e => e.EffectId == effectId).ToList();
        if (matched.Count > 0)
        {
            _activeEffects.RemoveAll(e => e.EffectId == effectId);
            SyncFocusName();
        }
        return matched;
    }

    internal List<ILilyFocusEffect> TakeAllEffects()
    {
        AssertMutable();
        List<ILilyFocusEffect> all = _activeEffects.ToList();
        _activeEffects.Clear();
        SyncFocusName();
        return all;
    }

    private void SyncFocusName()
    {
        if (DynamicVars.ContainsKey("FocusName"))
        {
            ((StringVar)DynamicVars["FocusName"]).StringValue = _activeEffects.Count == 0
                ? "None"
                : string.Join(" / ", _activeEffects.Select(e => e.DisplayName));
        }
    }

    public override async Task AfterCombatEnd(CombatRoom room)
    {
        List<ILilyFocusEffect> effects = TakeAllEffects();
        foreach (ILilyFocusEffect effect in effects)
        {
            await effect.OnFocusEndedAsync(Owner, interrupted: false);
        }
    }
}

/// <summary>
/// 安魂召唤物绑定能力：在召唤物存活/死亡时跟踪来源遗物，确保死亡时永久移除遗物、战斗结束时同步剩余生命值。
/// Summon tracking power binding an active allied summon to its captured enemy relic inside CombatState.
/// </summary>
public sealed class LilySummonedAllyPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Single;

    protected override bool IsVisibleInternal => false;

    public override string CustomPackedIconPath => "res://lily/images/powers/summoned_ally_power.png";

    public override string CustomBigIconPath => "res://lily/images/powers/summoned_ally_power.png";

    public LilyCapturedEnemyRelic? SourceRelic { get; private set; }

    public LilyCreatureCombatProfile? CapturedProfile { get; private set; }

    internal void BindRelic(LilyCapturedEnemyRelic relic)
    {
        AssertMutable();
        SourceRelic = relic;
        CapturedProfile = relic.ResolveEffectiveProfile();
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        if (IsMutable && Owner != null)
        {
            LilyAdvantagePower.Refresh(Owner);
        }
        return Task.CompletedTask;
    }

    public override async Task AfterDeath(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? cardSource,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        if (creature != Owner || wasRemovalPrevented || SourceRelic == null)
        {
            return;
        }

        LilyCapturedEnemyRelic relic = SourceRelic;
        SourceRelic = null;
        await LilySummonSystem.HandleSummonedAllyDiedAsync(relic);
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        if (SourceRelic != null && Owner.IsAlive)
        {
            LilySummonSystem.SyncSurvivingAllyHp(SourceRelic, Owner);
        }
        return Task.CompletedTask;
    }
}

/// <summary>
/// 轻嗅伤害增益（Smell）：为莉莉的伤害检定额外附加 1d4（或升级后 1d6），持续 3 回合。
/// </summary>
public sealed class LilySmellDamagePower : CustomPowerModel, ILilyRollBonusProvider
{
    private int _diceSides = 4;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string CustomPackedIconPath => "res://lily/images/powers/smell_damage_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/smell_damage_power.png";

    public int DiceSides
    {
        get => _diceSides;
        private set
        {
            AssertMutable();
            _diceSides = Math.Max(4, value);
            if (DynamicVars.ContainsKey("DiceSides"))
            {
                DynamicVars["DiceSides"].BaseValue = _diceSides;
            }
        }
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new IntVar("DiceSides", 4) };

    public void ConfigureDiceSides(int diceSides)
    {
        DiceSides = Math.Max(DiceSides, diceSides);
    }

    public int RollDamageBonus(Player? player, Creature attacker, Creature? target, Rng rng, bool isCrit) =>
        RollDamageBonusScaled(player, attacker, target, rng, isCrit ? LilyStatService.GetCritDamageMultiplier(attacker) : 1m);

    public int RollDamageBonusScaled(Player? player, Creature attacker, Creature? target, Rng rng, decimal damageMultiplier)
    {
        if (!IsMutable || attacker != Owner || damageMultiplier <= 0m)
        {
            return 0;
        }
        int roll = rng.NextInt(1, DiceSides + 1);
        return damageMultiplier != 1m ? LilyDice.ScaleCritDamage(roll, damageMultiplier) : roll;
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Enemy)
        {
            await PowerCmd.TickDownDuration(this);
        }
    }
}

/// <summary>
/// 轻嗅目标标记（Smell）：使目标优势层数 -1，持续 3 回合。
/// </summary>
public sealed class LilySmellTargetPower : LilyAdvantageEffect
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override PowerInstanceType InstanceType => PowerInstanceType.Instanced;
    protected override bool IsVisibleInternal => false;
    public override string CustomPackedIconPath => "res://lily/images/powers/smell_target_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/smell_target_power.png";

    public override int AdvantageLayers => Amount > 0 ? -1 : 0;

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Enemy)
        {
            await PowerCmd.TickDownDuration(this);
        }
    }
}

/// <summary>
/// 昏沉（Sleepy Perfume）：陷入眩晕/晕眩（跳过回合）；优势层数 -1；
/// 受击或回合开始时需进行豁免（DC 16 / 升级后 DC 18），失败则继续昏沉，成功或持续回合结束后解除。
/// </summary>
public sealed class LilyDazedPower : LilyAdvantageEffect
{
    private int _ongoingDc = 16;
    private bool _wakeOnAttack = true;
    private bool _skipNextTurnStartSave;

    public Player? CasterPlayer { get; private set; }
    public ILilyFocusEffect? BoundFocusEffect { get; private set; }

    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override PowerInstanceType InstanceType => PowerInstanceType.InstancedPerApplier;
    protected override bool IsVisibleInternal => false;
    public override string CustomPackedIconPath => "res://lily/images/powers/dazed_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/dazed_power.png";

    public int OngoingDc
    {
        get => _ongoingDc;
        private set
        {
            AssertMutable();
            _ongoingDc = value;
            if (DynamicVars.ContainsKey("OngoingDc"))
            {
                DynamicVars["OngoingDc"].BaseValue = _ongoingDc;
            }
        }
    }

    public bool WakeOnAttack
    {
        get => _wakeOnAttack;
        private set
        {
            AssertMutable();
            _wakeOnAttack = value;
            if (DynamicVars.ContainsKey("WakeOnAttack"))
            {
                DynamicVars["WakeOnAttack"].BaseValue = _wakeOnAttack ? 1m : 0m;
            }
        }
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new IntVar("OngoingDc", 16), new IntVar("WakeOnAttack", 1) };

    public override int AdvantageLayers => Amount > 0 ? -1 : 0;

    public void Configure(
        int ongoingDc,
        Player? casterPlayer = null,
        ILilyFocusEffect? focusEffect = null,
        bool wakeOnAttack = true,
        bool skipInitialTurnStartSave = true)
    {
        OngoingDc = ongoingDc;
        CasterPlayer = casterPlayer;
        BoundFocusEffect = focusEffect;
        WakeOnAttack = wakeOnAttack;
        _skipNextTurnStartSave = skipInitialTurnStartSave;
    }

    public override async Task AfterDeath(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? cardSource,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        if (creature == Owner && !wasRemovalPrevented)
        {
            await ReleaseFocusIfOwnedAsync();
        }
    }

    public override async Task AfterAttack(PlayerChoiceContext choiceContext, AttackCommand command)
    {
        if (!WakeOnAttack || Owner == null || Owner.IsDead || Owner.CombatState == null || command.Attacker == Owner)
        {
            return;
        }
        // 仅真实命中目标（产生伤害结果，含被格挡）才触发昏沉苏醒检定；攻击失手（MISS/NAT1）不唤醒目标
        bool hitOwner = command.Results.SelectMany(r => r).Any(r => r.Receiver == Owner);
        if (!hitOwner)
        {
            return;
        }

        await TryRollWakeUpSaveAsync(choiceContext);
    }

    public override async Task AfterDamageReceived(
        PlayerChoiceContext choiceContext,
        Creature target,
        DamageResult result,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        if (!WakeOnAttack ||
            LilyAttackPipeline.IsExecutingAttackCommandDamage ||
            target != Owner ||
            Owner.IsDead ||
            Owner.CombatState == null ||
            dealer == Owner ||
            cardSource == null)
        {
            return;
        }
        if (result.BlockedDamage <= 0 && result.UnblockedDamage <= 0)
        {
            return;
        }

        await TryRollWakeUpSaveAsync(choiceContext);
    }

    public override async Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side != Owner.Side || Owner.IsDead || Owner.CombatState == null)
        {
            return;
        }

        if (Amount <= 0)
        {
            await EndDazeAsync();
            return;
        }

        // 初次施加昏沉后的第一个己方回合（如第1回合助眠香失败后进入敌方第1回合）直接生效，不立即进行苏醒检定
        if (_skipNextTurnStartSave)
        {
            _skipNextTurnStartSave = false;
            if (Owner.IsAlive && Owner.Monster != null && Owner.Monster.NextMove.Id != "STUNNED")
            {
                await CreatureCmd.Stun(Owner, Owner.Monster.NextMove.Id);
            }
            return;
        }

        bool wokeUp = await TryRollWakeUpSaveAsync(choiceContext);
        if (!wokeUp && Owner.IsAlive && Owner.Monster != null && Owner.Monster.NextMove.Id != "STUNNED")
        {
            await CreatureCmd.Stun(Owner, Owner.Monster.NextMove.Id);
        }
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side != CombatSide.Enemy)
        {
            return;
        }
        await PowerCmd.TickDownDuration(this);
    }

    private async Task<bool> TryRollWakeUpSaveAsync(PlayerChoiceContext choiceContext)
    {
        if (Owner == null || Owner.IsDead || Owner.CombatState == null || Amount <= 0 || !Owner.GetPowerInstances<LilyDazedPower>().Contains(this))
        {
            return false;
        }

        Rng rng = LilyDice.GetDeterministicRng(Owner.CombatState.RunState);
        var (roll, _) = await LilySavingThrowSystem.RollAgainstCasterAsync(CasterPlayer, Owner, rng, OngoingDc);
        bool saved = roll.IsSuccess(useCriticalRules: true);

        await LilySavingThrowSystem.NotifyEnemySaveOutcomeAsync(choiceContext, CasterPlayer, Owner, OngoingDc, roll, saved);

        Log.Info($"[Lily Daze] {Owner.Name} Save {roll.NaturalRoll}+{roll.Modifier}={roll.Total} vs DC {OngoingDc} => {(saved ? "WOKE UP" : "STILL DAZED")}");

        if (saved)
        {
            LilyCalloutHelper.ShowKey(Owner, "SAVE_PASS");
            await EndDazeAsync();
            return true;
        }
        if (Owner.IsAlive && Owner.Monster != null && Owner.Monster.NextMove.Id != "STUNNED")
        {
            await CreatureCmd.Stun(Owner, Owner.Monster.NextMove.Id);
        }
        return false;
    }

    public override async Task AfterRemoved(Creature oldOwner)
    {
        await base.AfterRemoved(oldOwner);
        await ReleaseFocusIfOwnedAsync();
        TryUnstunIfNoDazeRemains(oldOwner, oldOwner.CombatState);
    }

    internal async Task EndDazeAsync()
    {
        Creature target = Owner;
        ICombatState? combatState = target.CombatState;
        await ReleaseFocusIfOwnedAsync();
        await PowerCmd.Remove(this);
        TryUnstunIfNoDazeRemains(target, combatState);
    }

    private static void TryUnstunIfNoDazeRemains(Creature creature, ICombatState? combatState)
    {
        LilyDazeHelpers.TryUnstunIfNoDazeRemains(creature, combatState);
    }

    private async Task ReleaseFocusIfOwnedAsync()
    {
        ILilyFocusEffect? bound = BoundFocusEffect;
        Player? caster = CasterPlayer;
        BoundFocusEffect = null;
        if (bound != null && caster != null &&
            LilyFocusSystem.IsMaintainingFocusEffect(caster.Creature, bound))
        {
            await LilyFocusSystem.EndFocusAsync(caster.Creature, bound, interrupted: false);
        }
    }
}

internal sealed class LilyDazeFocusEffect : ILilyFocusEffect
{
    private readonly Creature _target;
    private readonly Func<string> _displayNameProvider;

    public LilyDazeFocusEffect(Creature target, string effectId, Func<string> displayNameProvider)
    {
        _target = target;
        EffectId = effectId;
        _displayNameProvider = displayNameProvider;
    }

    public string EffectId { get; }
    public string DisplayName => _displayNameProvider();

    public Task OnFocusStartedAsync(Creature owner) => Task.CompletedTask;

    public async Task OnFocusEndedAsync(Creature owner, bool interrupted)
    {
        LilyDazedPower? dazed = _target.GetPowerInstances<LilyDazedPower>()
            .FirstOrDefault(p => p.BoundFocusEffect == this);
        if (dazed != null)
        {
            await dazed.EndDazeAsync();
        }
    }
}

internal static class LilyDazeHelpers
{
    public static IEnumerable<IHoverTip> BuildDazeHoverTips()
    {
        List<IHoverTip> tips = new();
        MegaCrit.Sts2.Core.Localization.LocString focusTitle = new("static_hover_tips", "LILY-FOCUS.title");
        MegaCrit.Sts2.Core.Localization.LocString focusDesc = new("static_hover_tips", "LILY-FOCUS.description");
        if (focusTitle.Exists() && focusDesc.Exists())
        {
            tips.Add(new HoverTip(focusTitle, focusDesc));
        }
        tips.Add(HoverTipFactory.Static(StaticHoverTip.Stun));
        tips.AddRange(LilyCardBuffHelpers.BuildStaticTips("LILY-ADVANTAGE"));
        return tips;
    }

    /// <summary>
    /// 施加绑定专注的昏沉效果（<see cref="LilyDazedPower"/>），并立即眩晕怪物目标。
    /// 供 Sleepy Perfume 与 Then Close Your Eyes 共用，通过 <paramref name="wakeOnAttack"/> 区分受击是否触发苏醒豁免。
    /// </summary>
    public static async Task ApplyFocusedDazeAsync(
        PlayerChoiceContext choiceContext,
        CardModel sourceCard,
        Player caster,
        Creature target,
        int ongoingDc,
        int duration,
        ILilyFocusEffect focusEffect,
        bool wakeOnAttack)
    {
        LilyDazedPower? existing = target.GetPowerInstances<LilyDazedPower>()
            .FirstOrDefault(p => p.CasterPlayer == caster || p.Applier == caster.Creature);
        bool dazeActive;
        if (existing != null)
        {
            existing.Configure(ongoingDc, caster, focusEffect, wakeOnAttack);
            int delta = Math.Max(0, duration - existing.Amount);
            if (delta > 0)
            {
                await PowerCmd.Apply(choiceContext, existing, target, delta, caster.Creature, sourceCard);
            }
            dazeActive = target.GetPowerInstances<LilyDazedPower>().Contains(existing) && existing.Amount > 0;
        }
        else
        {
            LilyDazedPower daze = (LilyDazedPower)ModelDb.Power<LilyDazedPower>().ToMutable();
            daze.Configure(ongoingDc, caster, focusEffect, wakeOnAttack);
            await PowerCmd.Apply(choiceContext, daze, target, duration, caster.Creature, sourceCard);
            dazeActive = daze.Owner == target && target.GetPowerInstances<LilyDazedPower>().Contains(daze);
        }

        if (!dazeActive)
        {
            return;
        }

        await LilyFocusSystem.StartFocusAsync(caster.Creature, focusEffect);

        if (target.IsAlive && target.Monster != null)
        {
            string? plannedNextMoveId = target.Monster.NextMove.Id != "STUNNED"
                ? target.Monster.NextMove.Id
                : target.Monster.NextMove.FollowUpStateId;
            await CreatureCmd.Stun(target, plannedNextMoveId);
        }
    }

    public static void TryUnstunIfNoDazeRemains(Creature creature, ICombatState? combatState)
    {
        if (combatState == null ||
            !creature.IsAlive ||
            creature.Monster == null ||
            creature.HasPower<LilyDazedPower>() ||
            creature.HasPower<LilySentenceDazePower>())
        {
            return;
        }
        if (creature.Monster.NextMove.Id == "STUNNED")
        {
            string? followUpId = creature.Monster.NextMove.FollowUpStateId;
            creature.Monster.NextMove.MustPerformOnceBeforeTransitioning = false;
            MonsterMoveStateMachine? sm = creature.Monster.MoveStateMachine;
            MoveState? restored = null;
            if (sm != null && !string.IsNullOrEmpty(followUpId) && sm.States.TryGetValue(followUpId, out MonsterState? candidate) && candidate is MoveState ms && ms.Id != "STUNNED")
            {
                restored = ms;
            }
            if (restored != null)
            {
                creature.Monster.SetMoveImmediate(restored, forceTransition: true);
            }
            IReadOnlyList<Creature> targets = creature.Side == CombatSide.Enemy
                ? combatState.PlayerCreatures.Where(c => c.IsAlive).ToList()
                : combatState.HittableEnemies.ToList();
            if (targets.Count > 0)
            {
                creature.PrepareForNextTurn(targets, rollNewMove: restored == null);
            }
        }
    }
}
