using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using Godot;
using Lily.Mechanics;
using Lily.Patches;
using Lily.Visuals;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.ValueProps;

namespace Lily.Powers;

/// <summary>
/// 和平的科学临时 AC（Science in Peace）：获得额外 AC，持续至敌方回合结束。
/// </summary>
public sealed class LilyScienceInPeacePower : LilyTurnAcPowerBase
{
    protected override bool IsVisibleInternal => false;
    public override string CustomPackedIconPath => "res://lily/images/powers/science_in_peace_power.png";
    public override string CustomBigIconPath => CustomPackedIconPath;
}

/// <summary>
/// 最后通话（Last Call）：回合结束时进行 d20 检定（DC 9 / 升级 DC 6），成功则躲入心之集域直至下回合开始。
/// </summary>
public sealed class LilyLastCallPower : CustomPowerModel
{
    private int _bestDc = 9;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string CustomPackedIconPath => "res://lily/images/powers/last_call_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/last_call_power.png";

    public int BestDc
    {
        get => _bestDc;
        private set
        {
            AssertMutable();
            _bestDc = Math.Clamp(value, 1, 20);
        }
    }

    public void ConfigureDc(int dc)
    {
        BestDc = BestDc <= 0 ? dc : Math.Min(BestDc, dc);
    }

    public override async Task BeforeSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (!IsMutable || side != Owner.Side || !participants.Contains(Owner) || !Owner.IsAlive || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }

        Rng rng = LilyDice.GetDeterministicRng(Owner.CombatState?.RunState ?? Owner.Player?.RunState);
        int dc = Math.Clamp(Amount > 0 ? Amount : BestDc, 1, 20);
        LilyD20RollResult roll = LilyStatService.RollD20WithAdvantageLevel(
            Owner.Player,
            Owner,
            rng,
            advantageLevel: 0,
            modifier: 0,
            dc: dc,
            higherIsBetterForPlayer: true);

        if (roll.IsSuccess(useCriticalRules: true))
        {
            Flash();
            await PowerCmd.Apply<LilySomnoireHiddenPower>(choiceContext, Owner, 1m, Owner, null);
        }
    }
}

/// <summary>
/// 隐于心之集域（Last Call 生效状态）：免疫一切攻击、伤害与负面效果，直至下回合开始返回。
/// </summary>
public sealed class LilySomnoireHiddenPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    protected override bool IsVisibleInternal => false;
    public override string CustomPackedIconPath => "res://lily/images/powers/somnoire_hidden_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/somnoire_hidden_power.png";

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        SetNodeModulate(Owner, new Color(1f, 1f, 1f, 0.40f));
        return Task.CompletedTask;
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        SetNodeModulate(oldOwner, Colors.White);
        return Task.CompletedTask;
    }

    private static void SetNodeModulate(Creature? creature, Color color)
    {
        if (creature == null || !TestMode.IsOff)
        {
            return;
        }
        NCreature? node = NCombatRoom.Instance?.GetCreatureNode(creature);
        if (node != null && GodotObject.IsInstanceValid(node))
        {
            node.Modulate = color;
        }
    }

    public override decimal ModifyDamageCap(Creature? target, ValueProp props, Creature? dealer, CardModel? cardSource, CardPlay? cardPlay) =>
        IsMutable && target == Owner ? 0m : decimal.MaxValue;

    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource, CardPlay? cardPlay) =>
        IsMutable && target == Owner ? 0m : 1m;

    public override decimal ModifyHpLostAfterOsty(Creature target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource, DamagePreviewTiming timing) =>
        IsMutable && target == Owner ? 0m : amount;

    public override async Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side != CombatSide.Player || CombatManager.Instance.PlayersTakingExtraTurn.Count > 0)
        {
            return;
        }
        await PowerCmd.Remove(this);
    }
}

/// <summary>
/// “心之集域”主人梅塔魅力加值（Meta, Owner of Somnoire）：本场战斗魅力检定获得 +1d10（或升级 +2d6）加值。
/// </summary>
public sealed class LilyMetaSomnoireCharismaPower : CustomPowerModel, ILilyRollBonusProvider
{
    private List<(int Count, int Sides)> _diceGroups = new();

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _diceGroups = _diceGroups.ToList();
    }

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string CustomPackedIconPath => "res://lily/images/powers/meta_somnoire_charisma_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/meta_somnoire_charisma_power.png";

    public void AddDice(int count, int sides)
    {
        AssertMutable();
        _diceGroups.Add((Math.Max(1, count), Math.Max(4, sides)));
    }

    public int RollCharismaBonus(Player player, Rng rng, bool consume)
    {
        if (!IsMutable || Owner?.Player != player)
        {
            return 0;
        }
        int total = 0;
        foreach ((int count, int sides) in _diceGroups)
        {
            for (int i = 0; i < count; i++)
            {
                total += rng.NextInt(1, sides + 1);
            }
        }
        return total;
    }

    public (int Min, int Max) GetCharismaBonusRange(Player player, bool consume = false)
    {
        if (!IsMutable || Owner?.Player != player)
        {
            return (0, 0);
        }
        int min = 0;
        int max = 0;
        foreach ((int count, int sides) in _diceGroups)
        {
            min += count;
            max += count * sides;
        }
        return (min, max);
    }
}

/// <summary>
/// 合围（Encirclement）：目标优势层数 -1，持续 {Amount} 回合。
/// </summary>
public sealed class LilyEncirclementPower : LilyAdvantageEffect
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override PowerInstanceType InstanceType => PowerInstanceType.Instanced;
    protected override bool IsVisibleInternal => false;
    public override string CustomPackedIconPath => "res://lily/images/powers/encirclement_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/encirclement_power.png";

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
/// 师出无名的战争（No Reason We War）：直至下个玩家回合开始前，所有实体的攻击检定 -{Amount}。
/// </summary>
public sealed class LilyNoReasonWeWarPower : CustomPowerModel, ILilyStatModifier
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;
    protected override bool IsVisibleInternal => false;
    public override string CustomPackedIconPath => "res://lily/images/powers/no_reason_we_war_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/no_reason_we_war_power.png";

    public int GetAttackBonusModifier(Creature owner) => IsMutable && owner == Owner ? -Amount : 0;

    public override async Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side != CombatSide.Player || CombatManager.Instance.PlayersTakingExtraTurn.Count > 0)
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
/// 珍惜你的乐器+（Cherish Your Instrument+）：记录本回合因此牌保留的手牌，并在下回合开始时令其费用 -1（最低为 0）。
/// </summary>
public sealed class LilyCherishInstrumentPower : CustomPowerModel
{
    private List<CardModel> _retainedCards = new();

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _retainedCards = _retainedCards.ToList();
    }

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    protected override bool IsVisibleInternal => false;
    public override string CustomPackedIconPath => "res://lily/images/powers/cherish_instrument_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/cherish_instrument_power.png";

    public void TrackRetainedCards(IEnumerable<CardModel> cards)
    {
        AssertMutable();
        foreach (CardModel card in cards)
        {
            if (!_retainedCards.Contains(card))
            {
                _retainedCards.Add(card);
            }
        }
    }

    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (!IsMutable || side != Owner.Side)
        {
            return;
        }
        int reduction = Math.Max(1, Amount);
        foreach (CardModel card in _retainedCards)
        {
            if (card.Pile?.Type == PileType.Hand)
            {
                card.EnergyCost.AddThisTurn(-reduction, reduceOnly: true);
            }
        }
        _retainedCards.Clear();
        await PowerCmd.Remove(this);
    }
}

/// <summary>
/// 尽数往生（All Delivered）：任意实体（无论友方或敌方）死亡时，获得 {Amount} 点能量。
/// </summary>
public sealed class LilyAllDeliveredPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string CustomPackedIconPath => "res://lily/images/powers/all_delivered_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/all_delivered_power.png";

    public override async Task AfterDeath(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? cardSource,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        if (!IsMutable || wasRemovalPrevented || SilentKillDeathSuppressionPatch.IsSilentKill(creature))
        {
            return;
        }
        if (!Owner.IsAlive || Owner.Player == null || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }
        Flash();
        await PlayerCmd.GainEnergy(Amount, Owner.Player);
    }
}
