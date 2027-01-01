using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using Lily.Cards;
using Lily.Mechanics;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;

namespace Lily.Powers;

/// <summary>
/// 小黑（Ebony Gatekeeper）：优势层数 +1，持续 {Amount} 回合。
/// </summary>
public sealed class LilyEbonyGatekeeperPower : LilyAdvantageEffect
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override PowerInstanceType InstanceType => PowerInstanceType.Instanced;
    protected override bool IsVisibleInternal => false;
    public override string CustomPackedIconPath => "res://lily/images/powers/ebony_gatekeeper_power.png";
    public override string CustomBigIconPath => CustomPackedIconPath;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-ADVANTAGE");

    public override int AdvantageLayers => Amount > 0 ? 1 : 0;

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Enemy)
        {
            await PowerCmd.TickDownDuration(this);
        }
    }
}

/// <summary>
/// 护甲等级削减（被剥夺的未来 / Deprived Future）：本场战斗中目标 AC -{Amount}。
/// </summary>
public sealed class LilyAcReductionPower : CustomPowerModel, ILilyStatModifier
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;
    protected override bool IsVisibleInternal => false;
    public override string CustomPackedIconPath => "res://lily/images/powers/ac_reduction_power.png";
    public override string CustomBigIconPath => CustomPackedIconPath;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-ARMOR_CLASS");

    public int GetArmorClassBonus(Creature owner) => IsMutable && owner == Owner && Amount > 0 ? -Amount : 0;
}

/// <summary>
/// 战斗内攻击检定加值（想象的蛋糕、源于虚无的悲伤、滞留于你身畔的退潮等）：本场战斗攻击检定 +{Amount}。
/// </summary>
public sealed class LilyAttackBonusPower : CustomPowerModel, ILilyStatModifier
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    protected override bool IsVisibleInternal => false;
    public override string CustomPackedIconPath => "res://lily/images/powers/atk_power.png";
    public override string CustomBigIconPath => CustomPackedIconPath;

    public int GetAttackBonusModifier(Creature owner) => IsMutable && owner == Owner && Amount > 0 ? Amount : 0;
}

/// <summary>
/// 战斗内技能豁免 DC 加值（滞留于你身畔的退潮等）：本场战斗技能 DC +{Amount}。
/// </summary>
public sealed class LilySkillDcBonusPower : CustomPowerModel, ILilyStatModifier
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    protected override bool IsVisibleInternal => false;
    public override string CustomPackedIconPath => "res://lily/images/powers/dc_power.png";
    public override string CustomBigIconPath => CustomPackedIconPath;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-SAVING_THROW");

    public int GetDcModifierBonus(Creature owner) => IsMutable && owner == Owner && Amount > 0 ? Amount : 0;
}

/// <summary>
/// 源于虚无的悲伤（Sadness for Meaningless）：当你的攻击失手时，本回合获得 +{Amount} 攻击检定加值。
/// </summary>
public sealed class LilySadnessForMeaninglessPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string CustomPackedIconPath => "res://lily/images/powers/sadness_for_meaningless_power.png";
    public override string CustomBigIconPath => CustomPackedIconPath;

    public async Task OnOwnerAttackMissedAsync(PlayerChoiceContext choiceContext)
    {
        if (!IsMutable || Owner.IsDead || Amount <= 0 || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }
        Flash();
        await PowerCmd.Apply<LilyTurnAttackBonusPower>(choiceContext, Owner, Amount, Owner, null);
    }
}

/// <summary>
/// 本回合攻击检定加值（源于虚无的悲伤触发）：本回合结束前攻击检定 +{Amount}。
/// </summary>
public sealed class LilyTurnAttackBonusPower : CustomPowerModel, ILilyStatModifier
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    protected override bool IsVisibleInternal => false;
    public override string CustomPackedIconPath => "res://lily/images/powers/turn_attack_bonus_power.png";
    public override string CustomBigIconPath => CustomPackedIconPath;

    public int GetAttackBonusModifier(Creature owner) => IsMutable && owner == Owner && Amount > 0 ? Amount : 0;

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Enemy)
        {
            await PowerCmd.Remove(this);
        }
    }
}

/// <summary>
/// 旧梦盛放的百合（持久 AC）：本场战斗中来自此牌的持久 AC +{Amount}（上限 {Cap}）。
/// </summary>
public sealed class LilyBlossomingLilyAcPower : CustomPowerModel, ILilyStatModifier
{
    private int _maxCap = 8;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    protected override bool IsVisibleInternal => false;
    public override string CustomPackedIconPath => "res://lily/images/powers/blossoming_lily_power.png";
    public override string CustomBigIconPath => CustomPackedIconPath;

    public int MaxCap
    {
        get => _maxCap;
        private set
        {
            AssertMutable();
            _maxCap = Math.Max(0, value);
            SyncVars();
        }
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new IntVar("Cap", 8) };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-ARMOR_CLASS");

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        SyncVars();
    }

    private void SyncVars()
    {
        if (DynamicVars.ContainsKey("Cap"))
        {
            DynamicVars["Cap"].BaseValue = _maxCap;
        }
    }

    public int GetArmorClassBonus(Creature owner) => IsMutable && owner == Owner && Amount > 0 ? Amount : 0;

    public static async Task ApplyCappedAsync(
        PlayerChoiceContext choiceContext,
        Creature target,
        Creature applier,
        int delta,
        int cap,
        CardModel? cardSource)
    {
        if (target.IsDead || delta <= 0 || cap <= 0)
        {
            return;
        }
        LilyBlossomingLilyAcPower? existing = target.GetPower<LilyBlossomingLilyAcPower>();
        int nextCap = existing == null ? cap : Math.Max(existing.MaxCap, cap);
        int current = existing?.Amount ?? 0;
        int grant = Math.Min(delta, Math.Max(0, nextCap - current));

        if (existing != null)
        {
            existing.MaxCap = nextCap;
            if (grant > 0)
            {
                await PowerCmd.Apply(choiceContext, existing, target, grant, applier, cardSource);
            }
        }
        else if (grant > 0)
        {
            LilyBlossomingLilyAcPower created = (LilyBlossomingLilyAcPower)ModelDb.Power<LilyBlossomingLilyAcPower>().ToMutable();
            created.MaxCap = nextCap;
            await PowerCmd.Apply(choiceContext, created, target, grant, applier, cardSource);
        }
    }
}

/// <summary>
/// 旧梦盛放的百合（回合临时 AC）：获得 +{Amount} AC，持续至敌方回合结束。
/// </summary>
public sealed class LilyBlossomingLilyTurnAcPower : LilyTurnAcPowerBase
{
    protected override bool IsVisibleInternal => false;
    public override string CustomPackedIconPath => "res://lily/images/powers/blossoming_lily_turn_ac_power.png";
    public override string CustomBigIconPath => CustomPackedIconPath;
}

/// <summary>
/// 时之口琴（Harmonica of Time）：当你处于专注状态时，额外获得 +{Amount} AC。
/// </summary>
public sealed class LilyHarmonicaOfTimePower : CustomPowerModel, ILilyStatModifier
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string CustomPackedIconPath => "res://lily/images/powers/harmonica_of_time_power.png";
    public override string CustomBigIconPath => CustomPackedIconPath;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-FOCUS", "LILY-ARMOR_CLASS");

    public int GetArmorClassBonus(Creature owner) =>
        IsMutable && owner == Owner && Amount > 0 && LilyFocusSystem.IsMaintainingFocus(owner) ? Amount : 0;
}

/// <summary>
/// 攻击加值削减（豪耄 / Nice Cat 战斗内）：本场战斗中目标攻击检定 -{Amount}。
/// </summary>
public sealed class LilyAttackBonusReductionPower : CustomPowerModel, ILilyStatModifier
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;
    protected override bool IsVisibleInternal => false;
    public override string CustomPackedIconPath => "res://lily/images/powers/attack_bonus_reduction_power.png";
    public override string CustomBigIconPath => CustomPackedIconPath;

    public int GetAttackBonusModifier(Creature owner) => IsMutable && owner == Owner && Amount > 0 ? -Amount : 0;
}

/// <summary>
/// 临时攻击加值削减（豪耄 / Nice Cat 回合内）：目标本回合结束前攻击检定额外 -{Amount}。
/// </summary>
public sealed class LilyTurnAttackBonusReductionPower : CustomPowerModel, ILilyStatModifier
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;
    protected override bool IsVisibleInternal => false;
    public override string CustomPackedIconPath => "res://lily/images/powers/turn_attack_bonus_reduction_power.png";
    public override string CustomBigIconPath => CustomPackedIconPath;

    public int GetAttackBonusModifier(Creature owner) => IsMutable && owner == Owner && Amount > 0 ? -Amount : 0;

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side != CombatSide.Enemy)
        {
            return;
        }
        if (SkipNextDurationTick)
        {
            SkipNextDurationTick = false;
            return;
        }
        await PowerCmd.Remove(this);
    }
}

/// <summary>
/// 滞留于你身畔的退潮（Low Tide Lingering Where You Are）：
/// 每当你触发重击时，本场战斗获得 +{Amount} AC、+{Amount} 攻击加值与 +{Amount} 技能 DC（每回合至多触发 2 次）。
/// </summary>
public sealed class LilyLowTidePower : CustomPowerModel
{
    public const int MaxTriggersPerTurn = 2;

    private int _triggersThisTurn;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string CustomPackedIconPath => "res://lily/images/powers/low_tide_power.png";
    public override string CustomBigIconPath => CustomPackedIconPath;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new IntVar("TriggersLeft", MaxTriggersPerTurn) };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-ARMOR_CLASS", "LILY-SAVING_THROW");

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        SyncVars();
    }

    private void SyncVars()
    {
        if (DynamicVars.ContainsKey("TriggersLeft"))
        {
            DynamicVars["TriggersLeft"].BaseValue = Math.Max(0, MaxTriggersPerTurn - _triggersThisTurn);
        }
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (IsMutable && side == CombatSide.Player && participants.Contains(Owner))
        {
            _triggersThisTurn = 0;
            SyncVars();
        }
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        if (IsMutable)
        {
            _triggersThisTurn = 0;
            SyncVars();
        }
        return Task.CompletedTask;
    }

    public static async Task OnLilyCritTriggeredAsync(PlayerChoiceContext choiceContext, Player? player)
    {
        if (player == null || player.Creature.IsDead || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }
        foreach (LilyLowTidePower power in player.Creature.GetPowerInstances<LilyLowTidePower>().ToList())
        {
            if (!power.IsMutable || power.Amount <= 0 || power._triggersThisTurn >= MaxTriggersPerTurn)
            {
                continue;
            }
            power._triggersThisTurn++;
            power.SyncVars();
            power.Flash();
            int gain = power.Amount;
            await PowerCmd.Apply<LilyArmorClassPower>(choiceContext, player.Creature, gain, player.Creature, null);
            await PowerCmd.Apply<LilyAttackBonusPower>(choiceContext, player.Creature, gain, player.Creature, null);
            await PowerCmd.Apply<LilySkillDcBonusPower>(choiceContext, player.Creature, gain, player.Creature, null);
        }
    }
}
