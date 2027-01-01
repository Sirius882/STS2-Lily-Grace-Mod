using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using Lily.Cards;
using Lily.Mechanics;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;

namespace Lily.Powers;

/// <summary>
/// 中空弹持久重击破绽（Hollow Point 战斗内层数）：
/// 在本场战斗剩余时间内，施法者对该目标的攻击与豁免重击阈值 -{Amount}（每名敌人上限 2 / 升级 3）。
/// </summary>
public sealed class LilyHollowPointCombatCritPower : CustomPowerModel, ILilyStatModifier
{
    public Player? CasterPlayer { get; private set; }

    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override PowerInstanceType InstanceType => PowerInstanceType.InstancedPerApplier;
    public override string CustomPackedIconPath => "res://lily/images/powers/hollow_point_combat_crit_power.png";
    public override string CustomBigIconPath => CustomPackedIconPath;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new IntVar("RoundAmount", 0) };

    public void BindCaster(Player? caster)
    {
        AssertMutable();
        CasterPlayer = caster;
    }

    internal void SyncRoundVar()
    {
        if (!DynamicVars.ContainsKey("RoundAmount"))
        {
            return;
        }
        int round = 0;
        if (Owner != null)
        {
            LilyTargetCritVulnerabilityPower? roundPower = Owner.GetPowerInstances<LilyTargetCritVulnerabilityPower>()
                .FirstOrDefault(p => p.CasterPlayer == CasterPlayer || (CasterPlayer != null && p.Applier?.Player == CasterPlayer));
            round = roundPower?.Amount ?? 0;
        }
        DynamicVars["RoundAmount"].BaseValue = round;
    }

    public static void RefreshDisplayForTarget(Creature? target)
    {
        if (target == null)
        {
            return;
        }
        foreach (LilyHollowPointCombatCritPower p in target.GetPowerInstances<LilyHollowPointCombatCritPower>())
        {
            p.SyncRoundVar();
        }
    }

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        SyncRoundVar();
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        SyncRoundVar();
        return Task.CompletedTask;
    }

    public override Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        if (IsMutable && power == this)
        {
            SyncRoundVar();
        }
        return Task.CompletedTask;
    }

    public int GetTargetCritThresholdModifier(Creature attacker, Creature target) =>
        IsMutable && target == Owner && Amount > 0 && attacker.Player == CasterPlayer ? -Amount : 0;

    public static async Task ApplyToTargetCappedAsync(
        PlayerChoiceContext choiceContext,
        Creature target,
        Creature applier,
        Player casterPlayer,
        int delta,
        int cap,
        CardModel? cardSource)
    {
        if (target.IsDead || delta <= 0 || cap <= 0)
        {
            return;
        }
        LilyHollowPointCombatCritPower? existing = target.GetPowerInstances<LilyHollowPointCombatCritPower>()
            .FirstOrDefault(p => p.CasterPlayer == casterPlayer || p.Applier == applier);
        int current = existing?.Amount ?? 0;
        int grant = Math.Min(delta, Math.Max(0, cap - current));
        if (grant <= 0)
        {
            return;
        }

        if (existing != null)
        {
            existing.BindCaster(casterPlayer);
            await PowerCmd.Apply(choiceContext, existing, target, grant, applier, cardSource);
        }
        else
        {
            LilyHollowPointCombatCritPower created = (LilyHollowPointCombatCritPower)ModelDb.Power<LilyHollowPointCombatCritPower>().ToMutable();
            created.BindCaster(casterPlayer);
            await PowerCmd.Apply(choiceContext, created, target, grant, applier, cardSource);
        }
    }
}

/// <summary>
/// 延迟的钟声（Delayed Call）专注蓄能状态：
/// 最多持续 3 回合；初始蓄积 8d6（升级 8d8），每个己方回合开始追加 4d6（升级 5d6）。
/// 专注因任何原因结束（到期、被打断、被其他专注顶替）时，对所有存活敌人造成全部蓄积伤害（DC 15 / 16，豁免成功减半）。
/// </summary>
public sealed class LilyDelayedCallPower : CustomPowerModel
{
    private int _baseDiceCount = 8;
    private int _baseDiceSides = 6;
    private int _growthDiceCount = 4;
    private int _growthDiceSides = 6;
    private int _growthTurns;
    private int _baseDc = 15;
    private bool _detonated;
    private PlayerChoiceContext? _activeChoiceContext;

    public CardModel? SourceCard { get; private set; }
    public ILilyFocusEffect? BoundFocusEffect { get; private set; }

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override PowerInstanceType InstanceType => PowerInstanceType.Instanced;
    public override string CustomPackedIconPath => "res://lily/images/powers/delayed_call_power.png";
    public override string CustomBigIconPath => CustomPackedIconPath;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new StringVar("StoredDamage", "8d6"),
            new IntVar("GrowthDice", 4),
            new IntVar("GrowthSides", 6),
            new IntVar("BaseDc", 15)
        };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-FOCUS", "LILY-SAVING_THROW");

    public void Configure(
        int baseDiceCount,
        int baseDiceSides,
        int growthDiceCount,
        int growthDiceSides,
        int baseDc,
        CardModel? sourceCard,
        ILilyFocusEffect focusEffect)
    {
        AssertMutable();
        _baseDiceCount = Math.Max(1, baseDiceCount);
        _baseDiceSides = Math.Max(2, baseDiceSides);
        _growthDiceCount = Math.Max(0, growthDiceCount);
        _growthDiceSides = Math.Max(2, growthDiceSides);
        _growthTurns = 0;
        _baseDc = baseDc;
        _detonated = false;
        SourceCard = sourceCard;
        BoundFocusEffect = focusEffect;
        SyncVars();
    }

    public string FormatStoredDamage()
    {
        int addedDice = _growthTurns * _growthDiceCount;
        if (addedDice <= 0)
        {
            return $"{_baseDiceCount}d{_baseDiceSides}";
        }
        if (_baseDiceSides == _growthDiceSides)
        {
            return $"{_baseDiceCount + addedDice}d{_baseDiceSides}";
        }
        return $"{_baseDiceCount}d{_baseDiceSides}+{addedDice}d{_growthDiceSides}";
    }

    private void SyncVars()
    {
        if (DynamicVars.ContainsKey("StoredDamage"))
        {
            ((StringVar)DynamicVars["StoredDamage"]).StringValue = FormatStoredDamage();
        }
        if (DynamicVars.ContainsKey("GrowthDice"))
        {
            DynamicVars["GrowthDice"].BaseValue = _growthDiceCount;
        }
        if (DynamicVars.ContainsKey("GrowthSides"))
        {
            DynamicVars["GrowthSides"].BaseValue = _growthDiceSides;
        }
        if (DynamicVars.ContainsKey("BaseDc"))
        {
            DynamicVars["BaseDc"].BaseValue = _baseDc;
        }
    }

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        SyncVars();
    }

    public override async Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (!IsMutable || _detonated || side != CombatSide.Player || !participants.Contains(Owner))
        {
            return;
        }
        if (CombatManager.Instance.PlayersTakingExtraTurn.Count > 0)
        {
            return;
        }

        _growthTurns++;
        SyncVars();
        Flash();

        if (Amount > 1)
        {
            await PowerCmd.Decrement(this);
            return;
        }

        ILilyFocusEffect? bound = BoundFocusEffect;
        _activeChoiceContext = choiceContext;
        try
        {
            if (bound != null && LilyFocusSystem.IsMaintainingFocusEffect(Owner, bound))
            {
                await LilyFocusSystem.EndFocusAsync(Owner, bound, interrupted: false);
            }
            else
            {
                await DetonateAndRemoveAsync(Owner, choiceContext);
            }
        }
        finally
        {
            _activeChoiceContext = null;
        }
    }

    internal async Task DetonateAndRemoveAsync(Creature owner, PlayerChoiceContext? choiceContext = null)
    {
        if (!IsMutable || _detonated)
        {
            return;
        }
        _detonated = true;

        PlayerChoiceContext resolvedContext = choiceContext ?? _activeChoiceContext ?? new BlockingPlayerChoiceContext();
        ICombatState? combatState = owner.CombatState;

        if (owner.Powers.Contains(this))
        {
            await PowerCmd.Remove(this);
        }

        if (combatState == null || owner.Player == null || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        List<Creature> enemies = combatState.HittableEnemies.Where(e => e.IsAlive).ToList();
        if (enemies.Count == 0)
        {
            return;
        }

        Rng rng = LilyDice.GetDeterministicRng(combatState.RunState);
        int addedDice = _growthTurns * _growthDiceCount;
        LilyDiceExpression damageExpr;
        if (addedDice <= 0)
        {
            damageExpr = new LilyDiceExpression(_baseDiceCount, _baseDiceSides);
        }
        else if (_baseDiceSides == _growthDiceSides)
        {
            damageExpr = new LilyDiceExpression(_baseDiceCount + addedDice, _baseDiceSides);
        }
        else
        {
            // 升级后基础骰为 d8 而增长骰为 d6，先确定性掷出增长骰并入固定加值，确保豁免减半与重击缩放统一作用于全部蓄积伤害。
            int growthRoll = LilyDice.RollDiceOnly(rng, new LilyDiceExpression(addedDice, _growthDiceSides));
            damageExpr = new LilyDiceExpression(_baseDiceCount, _baseDiceSides, growthRoll);
        }

        CardModel source = SourceCard ?? ModelDb.Card<LilyDelayedCall>().ToMutable();
        if (source.Owner == null)
        {
            source.Owner = owner.Player;
        }

        CardPlay syntheticPlay = new()
        {
            Card = source,
            Player = owner.Player,
            Target = null,
            ResultPile = PileType.Discard,
            Resources = new ResourceInfo
            {
                EnergySpent = 0,
                EnergyValue = 0,
                StarsSpent = 0,
                StarValue = 0
            },
            IsAutoPlay = true,
            PlayIndex = 0,
            PlayCount = 1
        };

        await LilySavingThrowSystem.ResolveSaveSkillAsync(
            resolvedContext,
            source,
            syntheticPlay,
            enemies,
            new LilySaveSkillSpec(_baseDc, LilySaveSuccessEffect.HalfDamage, damageExpr),
            rng);
    }
}

/// <summary>
/// 祈愿赐福（Wish 选项 C）：本场战斗剩余时间内获得 +{AdvBonus} 优势层数与 +{AcBonus} AC（每层 +2 优势、+5 AC）。
/// </summary>
public sealed class LilyWishBlessingPower : LilyAdvantageEffect, ILilyStatModifier
{
    public const int AdvPerStack = 2;
    public const int AcPerStack = 5;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    protected override bool IsVisibleInternal => false;
    public override string CustomPackedIconPath => "res://lily/images/powers/wish_blessing_power.png";
    public override string CustomBigIconPath => CustomPackedIconPath;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("AdvBonus", AdvPerStack),
            new IntVar("AcBonus", AcPerStack)
        };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-ADVANTAGE", "LILY-ARMOR_CLASS");

    public override int AdvantageLayers => IsMutable && Amount > 0 ? AdvPerStack * Amount : 0;

    public int GetArmorClassBonus(Creature owner) =>
        IsMutable && owner == Owner && Amount > 0 ? AcPerStack * Amount : 0;

    private void SyncVars()
    {
        int stacks = Math.Max(1, Amount);
        if (DynamicVars.ContainsKey("AdvBonus"))
        {
            DynamicVars["AdvBonus"].BaseValue = AdvPerStack * stacks;
        }
        if (DynamicVars.ContainsKey("AcBonus"))
        {
            DynamicVars["AcBonus"].BaseValue = AcPerStack * stacks;
        }
    }

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        SyncVars();
    }

    public override async Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        SyncVars();
        await base.AfterApplied(applier, cardSource);
    }

    public override Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        if (IsMutable && power == this)
        {
            SyncVars();
            if (Owner != null)
            {
                LilyAdvantagePower.Refresh(Owner);
            }
        }
        return Task.CompletedTask;
    }
}
