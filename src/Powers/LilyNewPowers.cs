using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using Lily.Cards;
using Lily.Mechanics;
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
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.ValueProps;

namespace Lily.Powers;

/// <summary>
/// 绮梦香息（Dream Perfume）：技能的基础 DC 提高。
/// </summary>
public sealed class LilyTbd7Power : CustomPowerModel, ILilyStatModifier
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    protected override bool IsVisibleInternal => false;
    public override string CustomPackedIconPath => "res://lily/images/powers/dream_perfume_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/dream_perfume_power.png";

    public int GetDcModifierBonus(Creature owner) => IsMutable && owner == Owner ? Amount : 0;
}

/// <summary>
/// 剑刃防护（Blade Ward）：受攻击伤害减半；若为升级版，额外获得 +2 AC。
/// </summary>
public sealed class LilyBladeWardPower : CustomPowerModel, ILilyStatModifier
{
    private bool _hasAcBonus;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string CustomPackedIconPath => "res://lily/images/powers/blade_ward_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/blade_ward_power.png";

    public bool HasAcBonus
    {
        get => _hasAcBonus;
        private set
        {
            AssertMutable();
            _hasAcBonus = value;
            if (DynamicVars.ContainsKey("AcBonus"))
            {
                DynamicVars["AcBonus"].BaseValue = _hasAcBonus ? 2 : 0;
            }
        }
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new IntVar("AcBonus", 0) };

    public void EnableAcBonus()
    {
        HasAcBonus = true;
    }

    public int GetArmorClassBonus(Creature owner) =>
        IsMutable && owner == Owner && HasAcBonus ? 2 : 0;

    public override decimal ModifyDamageMultiplicative(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (!IsMutable)
        {
            return 1m;
        }
        if (target == Owner && props.IsPoweredAttack())
        {
            return 0.5m;
        }
        return 1m;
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
/// 莉莉的庇佑（Lily's Blessing）：攻击、豁免与魅力检定 +1d4，且优势层数 +1。
/// </summary>
public sealed class LilyBlessPower : LilyAdvantageEffect, ILilyRollBonusProvider
{
    public Player? CasterPlayer { get; private set; }
    public ILilyFocusEffect? BoundFocusEffect { get; private set; }

    public override PowerInstanceType InstanceType => PowerInstanceType.Instanced;
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string CustomPackedIconPath => "res://lily/images/powers/bless_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/bless_power.png";

    public void ConfigureFocus(Player casterPlayer, ILilyFocusEffect focusEffect)
    {
        AssertMutable();
        CasterPlayer = casterPlayer;
        BoundFocusEffect = focusEffect;
    }

    public void ClearFocusBinding()
    {
        AssertMutable();
        BoundFocusEffect = null;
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

    public override async Task AfterRemoved(Creature oldOwner)
    {
        await base.AfterRemoved(oldOwner);
        await ReleaseFocusIfOwnedAsync();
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

    public bool AlreadyAppliesToAttackRoll => true;

    public int RollAttackBonus(Player? player, Creature attacker, Rng rng) =>
        IsMutable && attacker == Owner ? rng.NextInt(1, 5) : 0;

    public int RollSaveBonus(Creature creature, Rng rng) =>
        IsMutable && creature == Owner ? rng.NextInt(1, 5) : 0;

    public int RollCharismaBonus(Player player, Rng rng, bool consume) =>
        IsMutable && Owner?.Player == player ? rng.NextInt(1, 5) : 0;

    public (int Min, int Max) GetAttackBonusRange(Player? player, Creature attacker) =>
        IsMutable && attacker == Owner ? (1, 4) : (0, 0);

    public (int Min, int Max) GetSaveBonusRange(Creature creature) =>
        IsMutable && creature == Owner ? (1, 4) : (0, 0);

    public (int Min, int Max) GetCharismaBonusRange(Player player, bool consume = false) =>
        IsMutable && Owner?.Player == player ? (1, 4) : (0, 0);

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
/// 梦愈净瑕（Mend and Cleanse）：每当你治疗一个单位时，赋予其 3 回合的剑刃防护与莉莉的庇佑。
/// </summary>
public sealed class LilyLivingTheUnlivedPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override string CustomPackedIconPath => "res://lily/images/powers/living_the_unlived_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/living_the_unlived_power.png";

    public override async Task AfterCurrentHpChanged(Creature creature, decimal delta)
    {
        if (!IsMutable || delta <= 0m || creature.IsDead || Owner.CombatState == null)
        {
            return;
        }
        if (creature.Side != Owner.Side)
        {
            return;
        }
        if (Owner.Player == null || LilyCombatSourceContext.CurrentHealer != Owner.Player)
        {
            return;
        }

        BlockingPlayerChoiceContext ctx = new();
        await LilyCardBuffHelpers.ApplyBladeWardAsync(ctx, creature, Owner, turns: 3, withAcBonus: false, sourceCard: null);
        await LilyCardBuffHelpers.ApplyBlessAsync(ctx, creature, Owner, turns: 3, sourceCard: null);
    }
}

/// <summary>
/// 坚韧意志（Strong Will）：专注检定获得优势（升级后额外 +1d4）。
/// </summary>
public sealed class LilyStrongWillPower : CustomPowerModel, ILilyAdvantageProvider, ILilyRollBonusProvider
{
    private bool _hasDiceBonus;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override string CustomPackedIconPath => "res://lily/images/powers/strong_will_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/strong_will_power.png";

    public bool HasDiceBonus
    {
        get => _hasDiceBonus;
        private set
        {
            AssertMutable();
            _hasDiceBonus = value;
        }
    }

    public void EnableDiceBonus()
    {
        HasDiceBonus = true;
    }

    public int GetAdvantageSources(Player? player, Creature creature, LilyRollKind kind) =>
        IsMutable && creature == Owner && kind == LilyRollKind.FocusCheck ? 1 : 0;

    public int RollFocusCheckBonus(Creature creature, Rng rng) =>
        IsMutable && creature == Owner && HasDiceBonus ? rng.NextInt(1, 5) : 0;
}

/// <summary>
/// 初遇（First Meet）：本回合魅力检定获得 +1d8（或 +1d10）加值。
/// </summary>
public sealed class LilyBraverThisTimePower : CustomPowerModel, ILilyRollBonusProvider
{
    private List<int> _diceSides = new();

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _diceSides = _diceSides.ToList();
    }

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string CustomPackedIconPath => "res://lily/images/powers/braver_this_time_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/braver_this_time_power.png";

    public void AddDie(int sides)
    {
        AssertMutable();
        _diceSides.Add(Math.Max(4, sides));
    }

    public int RollCharismaBonus(Player player, Rng rng, bool consume) =>
        IsMutable && Owner?.Player == player ? RollAll(rng) : 0;

    public (int Min, int Max) GetCharismaBonusRange(Player player, bool consume = false)
    {
        if (!IsMutable || Owner?.Player != player || _diceSides.Count == 0)
        {
            return (0, 0);
        }
        int min = _diceSides.Count;
        int max = 0;
        foreach (int sides in _diceSides)
        {
            max += sides;
        }
        return (min, max);
    }

    private int RollAll(Rng rng)
    {
        int sum = 0;
        foreach (int sides in _diceSides)
        {
            sum += rng.NextInt(1, sides + 1);
        }
        return sum;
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
/// 防死病房（Death Ward）：本场战斗下一次任意己方单位即将死亡时，以 1 点生命存活。
/// </summary>
public sealed class LilyDeathWardPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string CustomPackedIconPath => "res://lily/images/powers/death_ward_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/death_ward_power.png";

    public override bool ShouldDie(Creature creature)
    {
        if (!IsMutable || Amount <= 0 || Owner.CombatState == null)
        {
            return true;
        }
        if (creature.Side == CombatSide.Player && Owner.CombatState.Allies.Contains(creature))
        {
            return false;
        }
        return true;
    }

    public override async Task AfterPreventingDeath(Creature creature)
    {
        Flash();
        await PowerCmd.Decrement(this);
        await CreatureCmd.SetCurrentHp(creature, 1m);
    }
}

/// <summary>
/// 治愈恐惧（Cure Fear）：使目标在本场战斗中优势层数永久 -1（可叠加）。
/// </summary>
public sealed class LilyEnchantedPower : LilyAdvantageEffect
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;
    protected override bool IsVisibleInternal => false;
    public override string CustomPackedIconPath => "res://lily/images/powers/enchanted_power.png";
    public override string CustomBigIconPath => CustomPackedIconPath;
    public override int AdvantageLayers => -Amount;

}

/// <summary>
/// 回合临时 AC 基类（如 Perfume Shield、You Stay Safe, Too）：持续至敌方回合结束，使敌方进攻真正受到 AC 减免。
/// </summary>
public abstract class LilyTurnAcPowerBase : CustomPowerModel, ILilyStatModifier
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string CustomPackedIconPath => "res://lily/images/powers/ac_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/ac_power.png";

    public int GetArmorClassBonus(Creature owner) => owner == Owner ? Amount : 0;

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Enemy)
        {
            await PowerCmd.Remove(this);
        }
    }
}

/// <summary>
/// 防护香药临时 AC（Perfume Shield）：获得额外 AC，持续至敌方回合结束。
/// </summary>
public sealed class LilyPerfumeShieldAcPower : LilyTurnAcPowerBase
{
    protected override bool IsVisibleInternal => false;
    public override string CustomPackedIconPath => "res://lily/images/powers/perfume_shield_ac_power.png";
    public override string CustomBigIconPath => CustomPackedIconPath;
}

/// <summary>
/// 稳固专注（Perfume Shield）：本场战斗下一次专注检定必定成功。
/// </summary>
public sealed class LilyFocusAutoSuccessPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string CustomPackedIconPath => "res://lily/images/powers/focus_auto_success_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/focus_auto_success_power.png";

    internal void TriggerFlash() => Flash();
}

/// <summary>
/// 双重调剂（Twin Blend）：本回合打出的下一张消耗调香瓶的牌重放多次且重放不消耗调香瓶。
/// </summary>
public sealed class LilyTwinBlendPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string CustomPackedIconPath => "res://lily/images/powers/twin_blend_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/twin_blend_power.png";

    private bool HasPerfumeCost(CardModel card) =>
        card.Owner.Creature == Owner &&
        (card is LilyCardModel lilyCard
            ? lilyCard.GetEffectivePerfumeBottleCost() > 0
            : card is ILilyPerfumeCostCard pb && pb.PerfumeBottleCost > 0);

    public override int ModifyCardPlayCount(CardModel card, Creature? target, int playCount)
    {
        if (HasPerfumeCost(card))
        {
            return playCount + Amount;
        }
        return playCount;
    }

    public override async Task AfterModifyingCardPlayCount(CardModel card)
    {
        if (HasPerfumeCost(card))
        {
            Flash();
            await PowerCmd.Remove(this);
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
/// 毒药云（Miasma Cloud）：专注效果。自身优势层数 +1，每回合结束时全体敌人进行 豁免并承受 2d6/3d6 伤害。
/// </summary>
public sealed class LilyMiasmaCloudPower : LilyAdvantageEffect
{
    private int _diceCount = 2;
    private int _baseDc = 14;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override string CustomPackedIconPath => "res://lily/images/powers/miasma_cloud_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/miasma_cloud_power.png";

    public int DiceCount
    {
        get => _diceCount;
        private set
        {
            AssertMutable();
            _diceCount = Math.Max(1, value);
            if (DynamicVars.ContainsKey("DiceCount"))
            {
                DynamicVars["DiceCount"].BaseValue = _diceCount;
            }
        }
    }

    public int BaseDc
    {
        get => _baseDc;
        private set
        {
            AssertMutable();
            _baseDc = value;
            if (DynamicVars.ContainsKey("BaseDc"))
            {
                DynamicVars["BaseDc"].BaseValue = _baseDc;
            }
        }
    }

    public CardModel? SourceCard { get; private set; }
    public ILilyFocusEffect? BoundFocusEffect { get; private set; }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("DiceCount", 2),
            new IntVar("BaseDc", 14)
        };

    public void Configure(int diceCount, int baseDc, CardModel? sourceCard, ILilyFocusEffect? focusEffect = null)
    {
        DiceCount = diceCount;
        BaseDc = baseDc;
        SourceCard = sourceCard;
        BoundFocusEffect = focusEffect;
    }

    public override int AdvantageLayers => Amount > 0 ? 1 : 0;

    public override async Task BeforeSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side != CombatSide.Player || !participants.Contains(Owner) || Owner.CombatState == null || Owner.Player == null)
        {
            return;
        }
        List<Creature> enemies = Owner.CombatState.HittableEnemies.Where(e => e.IsAlive).ToList();
        if (enemies.Count == 0)
        {
            return;
        }

        CardModel source = SourceCard ?? ModelDb.Card<LilyMiasmaCloud>().ToMutable();
        if (source.Owner == null)
        {
            source.Owner = Owner.Player;
        }

        CardPlay syntheticPlay = new()
        {
            Card = source,
            Player = Owner.Player,
            Target = null,
            ResultPile = PileType.Exhaust,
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

        Flash();
        await LilySavingThrowSystem.ResolveSaveSkillAsync(
            choiceContext,
            source,
            syntheticPlay,
            enemies,
            new LilySaveSkillSpec(
                BaseDc,
                LilySaveSuccessEffect.HalfDamage,
                new LilyDiceExpression(DiceCount, 6)));
    }
}

/// <summary>
/// 恐吓（Intimidate）：本回合接下来的攻击检定获得优势。
/// </summary>
public sealed class LilyFeintPower : CustomPowerModel, ILilyAdvantageProvider
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string CustomPackedIconPath => "res://lily/images/powers/feint_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/feint_power.png";

    public int GetAdvantageSources(Player? player, Creature creature, LilyRollKind kind) =>
        IsMutable && creature == Owner && kind == LilyRollKind.AttackRoll && Amount > 0 ? 1 : 0;

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Enemy)
        {
            await PowerCmd.Remove(this);
        }
    }
}

/// <summary>
/// 悄悄地靠近它（Creep Closer）：攻击检定重击阈值降低。
/// </summary>
public sealed class LilyCritThresholdPower : CustomPowerModel, ILilyStatModifier
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    protected override bool IsVisibleInternal => false;
    public override string CustomPackedIconPath => "res://lily/images/powers/crit_threshold_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/crit_threshold_power.png";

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
}

/// <summary>
/// 这次，勇敢一点（Braver This Time）：
/// 每次敌方对你发动的攻击失手时，获得 1 层「勇气蓄势」（至多 3 层）。
/// </summary>
public sealed class LilyFirstMeetingPower : CustomPowerModel
{
    private int _diceSides = 6;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override string CustomPackedIconPath => "res://lily/images/powers/first_meeting_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/first_meeting_power.png";

    public int DiceSides
    {
        get => _diceSides;
        private set
        {
            AssertMutable();
            _diceSides = Math.Max(6, value);
            if (DynamicVars.ContainsKey("DiceSides"))
            {
                DynamicVars["DiceSides"].BaseValue = _diceSides;
            }
        }
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("DiceSides", 6),
            new IntVar("Charges", 0)
        };

    internal void SyncChargesVar()
    {
        if (DynamicVars.ContainsKey("Charges"))
        {
            DynamicVars["Charges"].BaseValue = Owner?.GetPowerAmount<LilyFirstMeetingChargePower>() ?? 0;
        }
    }

    public static void RefreshDisplay(Creature? owner)
    {
        owner?.GetPower<LilyFirstMeetingPower>()?.SyncChargesVar();
    }

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        SyncChargesVar();
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        SyncChargesVar();
        return Task.CompletedTask;
    }

    public void ConfigureDiceSides(int diceSides)
    {
        DiceSides = Math.Max(DiceSides, diceSides);
    }

    public async Task OnAttackMissedTargetAsync(PlayerChoiceContext choiceContext)
    {
        if (!IsMutable || Owner.IsDead)
        {
            return;
        }
        LilyFirstMeetingChargePower? existing = Owner.GetPower<LilyFirstMeetingChargePower>();
        if (existing != null)
        {
            existing.ConfigureDiceSides(DiceSides);
            if (existing.Amount < 3)
            {
                Flash();
                await PowerCmd.Apply(choiceContext, existing, Owner, 1m, Owner, null);
            }
        }
        else
        {
            Flash();
            LilyFirstMeetingChargePower charge = (LilyFirstMeetingChargePower)ModelDb.Power<LilyFirstMeetingChargePower>().ToMutable();
            charge.ConfigureDiceSides(DiceSides);
            await PowerCmd.Apply(choiceContext, charge, Owner, 1m, Owner, null);
        }
    }
}

/// <summary>
/// 勇气蓄势（Braver This Time 充能计数，至多 3 层）。
/// </summary>
public sealed class LilyFirstMeetingChargePower : CustomPowerModel, ILilyContextualAdvantageModifier
{
    private int _diceSides = 6;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    protected override bool IsVisibleInternal => false;
    public override string CustomPackedIconPath => "res://lily/images/powers/first_meeting_charge_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/first_meeting_charge_power.png";

    public int DiceSides
    {
        get => _diceSides;
        private set
        {
            AssertMutable();
            _diceSides = Math.Max(6, value);
            if (DynamicVars.ContainsKey("DiceSides"))
            {
                DynamicVars["DiceSides"].BaseValue = _diceSides;
            }
        }
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new IntVar("DiceSides", 6) };

    public void ConfigureDiceSides(int diceSides)
    {
        DiceSides = Math.Max(DiceSides, diceSides);
    }

    public int GetContextualAdvantageDelta(Creature roller, LilyRollKind kind, Creature? opponent) =>
        IsMutable && roller == Owner && kind == LilyRollKind.AttackRoll && Amount > 0 ? 1 : 0;

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        LilyFirstMeetingPower.RefreshDisplay(Owner);
        return Task.CompletedTask;
    }

    public override Task AfterPowerAmountChanged(PlayerChoiceContext choiceContext, PowerModel power, decimal amount, Creature? applier, CardModel? cardSource)
    {
        if (IsMutable && power == this)
        {
            LilyFirstMeetingPower.RefreshDisplay(Owner);
        }
        return Task.CompletedTask;
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        LilyFirstMeetingPower.RefreshDisplay(oldOwner);
        return Task.CompletedTask;
    }
}

/// <summary>
/// 穿透弹（Piercing Round）：目标在 1 回合内优势层数 -1。
/// </summary>
public sealed class LilyTimelinePower : LilyAdvantageEffect
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;
    protected override bool IsVisibleInternal => false;
    public override string CustomPackedIconPath => "res://lily/images/powers/timeline_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/timeline_power.png";

    public override int AdvantageLayers => -Amount;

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
/// 豁免削弱（Piercing Round）：目标下一次由莉莉要求进行的豁免检定获得 -{Amount} 减值。
/// </summary>
public sealed class LilySavePenaltyPower : CustomPowerModel
{
    public Player? CasterPlayer { get; private set; }

    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override PowerInstanceType InstanceType => PowerInstanceType.InstancedPerApplier;
    public override string CustomPackedIconPath => "res://lily/images/powers/save_penalty_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/save_penalty_power.png";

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

    public void BindCaster(Player? caster)
    {
        AssertMutable();
        CasterPlayer = caster;
    }
}

/// <summary>
/// 来自过往的列车（Train from the past）：接下来的两次 d20 检定具有劣势。
/// </summary>
public sealed class LilyTrainDisadvantagePower : CustomPowerModel
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string CustomPackedIconPath => "res://lily/images/powers/train_disadvantage_power.png";
    public override string CustomBigIconPath => CustomPackedIconPath;

    // 仅在实际掷骰后消耗，查询可用目标和预览不消耗次数。
    public static async Task ConsumeAsync(Creature roller)
    {
        if (roller.GetPower<LilyTrainDisadvantagePower>() is { Amount: > 0 } train)
            await PowerCmd.Decrement(train);
    }
}

/// <summary>
/// 快速调香（Quick Perfume）：下一次安魂召唤不消耗能量。
/// </summary>
public sealed class LilyQuickPerfumePower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string CustomPackedIconPath => "res://lily/images/powers/quick_perfume_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/quick_perfume_power.png";

    internal void TriggerFlash() => Flash();
}

/// <summary>
/// 有罪判决（Guilty Verdict）专注引导状态：维持专注撑过接下来 1 个敌方回合后使目标陷入 3 回合昏沉与 3 层易伤（未升级专注检定 -2）。
/// </summary>
public sealed class LilyEvilSentenceFocusPower : CustomPowerModel, ILilyStatModifier
{
    private int _dazeRounds = 3;
    private int _vulnerableAmount = 3;
    private int _focusCheckPenalty = 2;

    public Creature? TargetCreature { get; private set; }
    public CardModel? SourceCard { get; private set; }
    public ILilyFocusEffect? BoundFocusEffect { get; private set; }

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override PowerInstanceType InstanceType => PowerInstanceType.Instanced;
    public override string CustomPackedIconPath => "res://lily/images/powers/evil_sentence_focus_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/evil_sentence_focus_power.png";

    public int FocusCheckPenalty
    {
        get => _focusCheckPenalty;
        private set
        {
            AssertMutable();
            _focusCheckPenalty = Math.Max(0, value);
            if (DynamicVars.ContainsKey("FocusPenalty"))
            {
                DynamicVars["FocusPenalty"].BaseValue = _focusCheckPenalty;
            }
        }
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("DazeRounds", 3),
            new IntVar("VulnerableAmount", 3),
            new IntVar("FocusPenalty", 2)
        };

    public void Configure(
        Creature target,
        int dazeRounds,
        int vulnerableAmount,
        int focusCheckPenalty,
        CardModel? sourceCard,
        ILilyFocusEffect focusEffect)
    {
        AssertMutable();
        TargetCreature = target;
        _dazeRounds = Math.Max(1, dazeRounds);
        _vulnerableAmount = Math.Max(1, vulnerableAmount);
        FocusCheckPenalty = focusCheckPenalty;
        SourceCard = sourceCard;
        BoundFocusEffect = focusEffect;
        if (DynamicVars.ContainsKey("DazeRounds"))
        {
            DynamicVars["DazeRounds"].BaseValue = _dazeRounds;
        }
        if (DynamicVars.ContainsKey("VulnerableAmount"))
        {
            DynamicVars["VulnerableAmount"].BaseValue = _vulnerableAmount;
        }
    }

    public int GetFocusCheckBonusModifier(Creature owner) =>
        IsMutable && owner == Owner && _focusCheckPenalty > 0 ? -_focusCheckPenalty : 0;

    public override async Task AfterDeath(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? cardSource,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        if (!IsMutable || wasRemovalPrevented || creature != TargetCreature)
        {
            return;
        }
        if (LilyFocusSystem.IsMaintainingFocusEffect(Owner, BoundFocusEffect))
        {
            await LilyFocusSystem.EndFocusAsync(Owner, BoundFocusEffect!, interrupted: false);
        }
    }

    public override async Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (!IsMutable || side != CombatSide.Player || !participants.Contains(Owner))
        {
            return;
        }
        if (CombatManager.Instance.PlayersTakingExtraTurn.Count > 0)
        {
            return;
        }

        if (Amount > 1)
        {
            await PowerCmd.Decrement(this);
            return;
        }

        Creature? target = TargetCreature;
        int dazeRounds = _dazeRounds;
        int vulnAmount = _vulnerableAmount;
        CardModel? source = SourceCard;
        ILilyFocusEffect? bound = BoundFocusEffect;

        if (LilyFocusSystem.IsMaintainingFocusEffect(Owner, bound))
        {
            await LilyFocusSystem.EndFocusAsync(Owner, bound!, interrupted: false);
        }
        else
        {
            await PowerCmd.Remove(this);
        }

        if (target != null && target.IsAlive && !CombatManager.Instance.IsOverOrEnding)
        {
            await PowerCmd.Apply<MegaCrit.Sts2.Core.Models.Powers.VulnerablePower>(
                choiceContext,
                target,
                vulnAmount,
                Owner,
                source);

            await PowerCmd.Apply<LilySentenceDazePower>(
                choiceContext,
                target,
                dazeRounds,
                Owner,
                source);

            if (target.IsAlive && target.Monster != null)
            {
                await CreatureCmd.Stun(target);
            }
        }
    }
}

/// <summary>
/// 罪孽昏沉（Guilty Verdict）：目标在接下来指定回合内保持眩晕（无受击/回合开始唤醒豁免）。
/// </summary>
public sealed class LilySentenceDazePower : CustomPowerModel
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;
    protected override bool IsVisibleInternal => false;
    public override string CustomPackedIconPath => "res://lily/images/powers/sentence_daze_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/sentence_daze_power.png";

    public override async Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side != Owner.Side || Owner.IsDead || Owner.CombatState == null || Amount <= 0)
        {
            return;
        }
        if (Owner.Monster != null && Owner.Monster.NextMove.Id != "STUNNED")
        {
            await CreatureCmd.Stun(Owner);
        }
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Enemy)
        {
            await PowerCmd.TickDownDuration(this);
        }
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        LilyDazeHelpers.TryUnstunIfNoDazeRemains(oldOwner, oldOwner.CombatState);
        return Task.CompletedTask;
    }
}

/// <summary>
/// 瓶中预言（Bottled Portent）单颗预存骰子条目。
/// </summary>
public sealed class LilyPortentDieSlot
{
    public int Value { get; set; }
    public bool IsFixed { get; init; }
    public bool Used { get; set; }
    public bool IsGateMarked { get; set; }
}

/// <summary>
/// 瓶中预言（Bottled Portent）：每轮开始时清空上一轮托盘并掷出 2（升级 3）颗 d20，
/// 可随时与 10 颗预掷骰队列中任意槽位拖拽交换，被换出的骰子返回原托盘槽位。
/// </summary>
public sealed class LilyBottledPortentPower : CustomPowerModel
{
    private Lily.Relics.LilyPortentController? _controller;

    private Lily.Relics.LilyPortentController Controller =>
        _controller ??= (Lily.Relics.LilyPortentController)ModelDb.Relic<Lily.Relics.LilyPortentController>().ToMutable();

    public static event Action? GlobalPortentStateChanged;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    protected override bool IsVisibleInternal => false;
    public override string CustomPackedIconPath => "res://lily/images/powers/bottled_portent_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/bottled_portent_power.png";

    public IReadOnlyList<LilyPortentDieSlot> Slots => Controller.Slots;
    public int ActiveRoundNumber => Controller.ActiveRoundNumber;
    public int MaxSwapsPerTurn => Controller.MaxSwapsPerTurn;
    public int SwapsUsedThisTurn => Controller.SwapsUsedThisTurn;
    public int RemainingSwapsThisTurn => Controller.RemainingSwapsThisTurn;

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _controller = (Lily.Relics.LilyPortentController?)_controller?.MutableClone();
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        Controller.Bind(this);
        return Task.CompletedTask;
    }

    public void AddPlayStack(bool isUpgraded) => Controller.AddPlayStack(isUpgraded);
    public bool CanSwapSlot(int trayIndex) => Controller.CanSwapSlot(trayIndex);
    public bool TrySwapWithQueue(int trayIndex, int queueIndex, int roundNumber, int? expectedTrayValue = null, int? expectedQueueValue = null) =>
        Controller.TrySwapWithQueue(trayIndex, queueIndex, roundNumber, expectedTrayValue, expectedQueueValue);

    internal void TriggerFlash() => Flash();

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (!IsMutable || side != CombatSide.Player || !participants.Contains(Owner))
        {
            return Task.CompletedTask;
        }
        // 每回合（含额外回合）重置交换次数；仅在新一轮开始时重置托盘并重新投掷预言骰。
        Controller.ResetTurnSwaps();
        if (CombatManager.Instance.PlayersTakingExtraTurn.Count > 0)
        {
            return Task.CompletedTask;
        }

        Controller.RollRoundDice(combatState);
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(MegaCrit.Sts2.Core.Rooms.CombatRoom room)
    {
        Controller.ClearDiceAndHook();
        return Task.CompletedTask;
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        Controller.ClearDiceAndHook();
        return Task.CompletedTask;
    }

    internal static void NotifyStateChanged()
    {
        GlobalPortentStateChanged?.Invoke();
    }
}
