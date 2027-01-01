using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using Lily.Cards;
using Lily.Mechanics;
using Lily.Relics;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace Lily.Powers;

/// <summary>
/// 战地施法者（War Caster）：可同时维持 2 个专注效果。
/// </summary>
public sealed class LilyWarCasterPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override string CustomPackedIconPath => "res://lily/images/powers/war_caster_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/war_caster_power.png";

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-FOCUS");
}

/// <summary>
/// 废墟中的白花临时 AC（White Bloom in Ruins）：本回合内操纵预掷骰队列获得的动态 AC，持续至敌方回合结束。
/// </summary>
public sealed class LilyWhiteBloomTurnAcPower : LilyTurnAcPowerBase
{
    protected override bool IsVisibleInternal => false;
    public override string CustomPackedIconPath => "res://lily/images/powers/white_bloom_turn_ac_power.png";
    public override string CustomBigIconPath => CustomPackedIconPath;
}

/// <summary>
/// 防御临时 AC（Defend）：本回合获得额外 AC，持续至敌方回合结束。
/// </summary>
public sealed class LilyDefendTurnAcPower : LilyTurnAcPowerBase
{
    protected override bool IsVisibleInternal => false;
    public override string CustomPackedIconPath => "res://lily/images/powers/defend_turn_ac_power.png";
    public override string CustomBigIconPath => CustomPackedIconPath;
}

/// <summary>
/// 梅塔临时 AC（Meta, Owner of Somnoire，0 放逐兜底）：本回合获得额外 AC，持续至敌方回合结束。
/// </summary>
public sealed class LilyMetaSomnoireTurnAcPower : LilyTurnAcPowerBase
{
    protected override bool IsVisibleInternal => false;
    public override string CustomPackedIconPath => "res://lily/images/powers/meta_somnoire_turn_ac_power.png";
    public override string CustomBigIconPath => CustomPackedIconPath;
}

/// <summary>
/// 废墟中的白花（White Bloom in Ruins）：
/// 每当你操纵骰子队列时，本回合获得 {Amount} AC（每回合上限 {Cap} AC）。
/// </summary>
public sealed class LilyWhiteBloomInRuinsPower : CustomPowerModel
{
    private int _turnCap;
    private int _gainedThisTurn;

    public int TurnCap
    {
        get => _turnCap;
        private set
        {
            AssertMutable();
            _turnCap = Math.Max(0, value);
            SyncVars();
        }
    }

    public int GainedThisTurn => _gainedThisTurn;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string CustomPackedIconPath => "res://lily/images/powers/white_bloom_in_ruins_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/white_bloom_in_ruins_power.png";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("Cap", 8),
            new IntVar("Remaining", 8)
        };

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-ARMOR_CLASS", "LILY-PRE_ROLLED_DICE");

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        SyncVars();
    }

    public void AddCap(int additionalCap)
    {
        AssertMutable();
        _turnCap += Math.Max(0, additionalCap);
        SyncVars();
    }

    private void SyncVars()
    {
        if (DynamicVars.ContainsKey("Cap"))
        {
            DynamicVars["Cap"].BaseValue = _turnCap;
        }
        if (DynamicVars.ContainsKey("Remaining"))
        {
            DynamicVars["Remaining"].BaseValue = Math.Max(0, _turnCap - _gainedThisTurn);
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
            _gainedThisTurn = 0;
            SyncVars();
        }
        return Task.CompletedTask;
    }

    public async Task OnQueueManipulatedAsync(PlayerChoiceContext choiceContext)
    {
        if (!IsMutable || Owner.IsDead || Amount <= 0 || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }
        int remaining = Math.Max(0, _turnCap - _gainedThisTurn);
        int gain = Math.Min(Amount, remaining);
        if (gain <= 0)
        {
            return;
        }
        _gainedThisTurn += gain;
        SyncVars();
        Flash();
        await PowerCmd.Apply<LilyWhiteBloomTurnAcPower>(choiceContext, Owner, gain, Owner, null);
    }
}

/// <summary>
/// 悄悄地靠近它（Creep Closer）队列联动能力：
/// 每当操作预掷骰队列（丢弃、交换、移动、反转或瓶中预言交换）时，本回合下一次攻击或豁免技能的重击阈值额外 -{Amount}（可叠加）。
/// </summary>
public sealed class LilyCreepCloserPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string CustomPackedIconPath => "res://lily/images/powers/creep_closer_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/creep_closer_power.png";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("BaseCrit", 0),
            new IntVar("TempCrit", 0)
        };

    internal void SyncCompositeVars()
    {
        if (DynamicVars.ContainsKey("BaseCrit"))
        {
            DynamicVars["BaseCrit"].BaseValue = Owner?.GetPowerAmount<LilyCritThresholdPower>() ?? 0;
        }
        if (DynamicVars.ContainsKey("TempCrit"))
        {
            DynamicVars["TempCrit"].BaseValue = Owner?.GetPowerAmount<LilyCreepCloserTempCritPower>() ?? 0;
        }
    }

    public static void RefreshDisplay(Creature? owner)
    {
        owner?.GetPower<LilyCreepCloserPower>()?.SyncCompositeVars();
    }

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        SyncCompositeVars();
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        SyncCompositeVars();
        return Task.CompletedTask;
    }

    public async Task OnQueueManipulatedAsync(PlayerChoiceContext choiceContext)
    {
        if (!IsMutable || Owner.IsDead || Amount <= 0 || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }
        Flash();
        await PowerCmd.Apply<LilyCreepCloserTempCritPower>(choiceContext, Owner, Amount, Owner, null);
    }
}

/// <summary>
/// 悄悄地靠近它（临时重击阈值减免）：持续至下一次攻击或豁免技能触发重击，或本回合结束。
/// </summary>
public sealed class LilyCreepCloserTempCritPower : CustomPowerModel, ILilyStatModifier
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    protected override bool IsVisibleInternal => false;
    public override string CustomPackedIconPath => "res://lily/images/powers/creep_closer_temp_crit_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/creep_closer_temp_crit_power.png";

    public int GetCritThresholdModifier(Creature owner) =>
        IsMutable && owner == Owner ? -Amount : 0;

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        LilyCreepCloserPower.RefreshDisplay(Owner);
        return Task.CompletedTask;
    }

    public override Task AfterPowerAmountChanged(PlayerChoiceContext choiceContext, PowerModel power, decimal amount, Creature? applier, CardModel? cardSource)
    {
        if (IsMutable && power == this)
        {
            LilyCreepCloserPower.RefreshDisplay(Owner);
        }
        return Task.CompletedTask;
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        LilyCreepCloserPower.RefreshDisplay(oldOwner);
        return Task.CompletedTask;
    }

    public static async Task ConsumeOnCritAsync(Creature? attacker)
    {
        LilyCreepCloserTempCritPower? temp = attacker?.GetPower<LilyCreepCloserTempCritPower>();
        if (temp != null && temp.IsMutable)
        {
            temp.Flash();
            await PowerCmd.Remove(temp);
        }
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Enemy)
        {
            await PowerCmd.Remove(this);
        }
    }
}

/// <summary>
/// 梦境蒸馏（C 项延迟补瓶）：本回合非首次打出梦境蒸馏选择 C 项时，于下回合开始时补充 {Amount} 瓶调香瓶。
/// </summary>
public sealed class LilyDelayedPerfumeRefillPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string CustomPackedIconPath => "res://lily/images/powers/delayed_perfume_refill_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/delayed_perfume_refill_power.png";

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        LilyCardBuffHelpers.BuildStaticTips("LILY-PERFUME_BOTTLE");

    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (!IsMutable || side != CombatSide.Player || !participants.Contains(Owner) || Owner.Player == null)
        {
            return;
        }
        int amount = Amount;
        Flash();
        await PowerCmd.Remove(this);
        if (amount > 0)
        {
            PerfumeBlendingBottle.GetFor(Owner.Player)?.Replenish(amount);
        }
    }
}
