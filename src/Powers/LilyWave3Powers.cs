using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using Lily.Mechanics;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;

namespace Lily.Powers;

/// <summary>
/// 坠于幻梦摇篮（Into the Dream Cradle）：本场战斗内技能豁免 DC +{Amount}。
/// </summary>
public sealed class LilyReadyPower : CustomPowerModel, ILilyStatModifier
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string CustomPackedIconPath => "res://lily/images/powers/ready_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/ready_power.png";

    public int GetDcModifierBonus(Creature owner) => owner == Owner ? Amount : 0;
}

/// <summary>
/// 你也不要受伤哦（You Stay Safe, Too）：获得 +{Amount} AC，持续至敌方回合结束。
/// </summary>
public sealed class LilyNoHurtToYouPower : LilyTurnAcPowerBase
{
    public override string CustomPackedIconPath => "res://lily/images/powers/no_hurt_to_you_power.png";
    public override string CustomBigIconPath => CustomPackedIconPath;
}

/// <summary>
/// 做好准备了吗？（Ready?）：本场战斗攻击检定获得额外 1d8 / 1d12 骰子加值（可叠加）。
/// </summary>
public sealed class LilyQuietlyApproachPower : CustomPowerModel, ILilyRollBonusProvider
{
    private List<int> _diceSides = new();

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _diceSides = _diceSides.ToList();
    }

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string CustomPackedIconPath => "res://lily/images/powers/quietly_approach_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/quietly_approach_power.png";

    public void AddDie(int sides)
    {
        AssertMutable();
        _diceSides.Add(Math.Max(4, sides));
    }

    public int RollAttackBonus(Player? player, Creature attacker, Rng rng)
    {
        if (!IsMutable || attacker != Owner || _diceSides.Count == 0)
        {
            return 0;
        }
        int sum = 0;
        foreach (int sides in _diceSides)
        {
            sum += rng.NextInt(1, sides + 1);
        }
        return sum;
    }
}

/// <summary>
/// 编织的梦之魇影（Woven Phantasm）：
/// 无论优势层数差，己方攻击检定与你要求敌方进行的豁免检定获得指定优势/劣势；
/// 若未同时持有「编织的梦之童话」，则承受受击优势与自身豁免劣势的副作用。
/// </summary>
public sealed class LilyFlowerInRelicsPower : CustomPowerModel, ILilyAdvantageProvider, ILilyOpponentAdvantageProvider
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override string CustomPackedIconPath => "res://lily/images/powers/woven_phantasm_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/woven_phantasm_power.png";

    private bool HasRequiemPartner => IsMutable && Owner != null && Owner.HasPower<LilyRequiemInDreamPower>();

    public int GetAdvantageSources(Player? player, Creature creature, LilyRollKind kind) =>
        IsMutable && creature == Owner && kind == LilyRollKind.AttackRoll ? 1 : 0;

    public int GetDisadvantageSources(Player? player, Creature creature, LilyRollKind kind) =>
        IsMutable && creature == Owner && !HasRequiemPartner && kind == LilyRollKind.Save ? 1 : 0;

    public int GetOpponentAdvantageSources(Creature holder, Creature roller, LilyRollKind kind) =>
        IsMutable && holder == Owner && roller != holder && !HasRequiemPartner && kind == LilyRollKind.AttackRoll ? 1 : 0;

    public int GetOpponentDisadvantageSources(Creature holder, Creature roller, LilyRollKind kind) =>
        IsMutable && holder == Owner && roller != holder && kind == LilyRollKind.Save ? 1 : 0;
}

/// <summary>
/// 编织的梦之童话（Woven Fairytale）：
/// 无论优势层数差，以你为目标的攻击检定获得指定劣势，你的豁免检定获得指定优势；
/// 若未同时持有「编织的梦之魇影」，则承受己方攻击劣势与敌方豁免优势的副作用。
/// </summary>
public sealed class LilyRequiemInDreamPower : CustomPowerModel, ILilyAdvantageProvider, ILilyOpponentAdvantageProvider
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override string CustomPackedIconPath => "res://lily/images/powers/woven_fairytale_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/woven_fairytale_power.png";

    private bool HasFlowerPartner => IsMutable && Owner != null && Owner.HasPower<LilyFlowerInRelicsPower>();

    public int GetAdvantageSources(Player? player, Creature creature, LilyRollKind kind) =>
        IsMutable && creature == Owner && kind == LilyRollKind.Save ? 1 : 0;

    public int GetDisadvantageSources(Player? player, Creature creature, LilyRollKind kind) =>
        IsMutable && creature == Owner && !HasFlowerPartner && kind == LilyRollKind.AttackRoll ? 1 : 0;

    public int GetOpponentAdvantageSources(Creature holder, Creature roller, LilyRollKind kind) =>
        IsMutable && holder == Owner && roller != holder && !HasFlowerPartner && kind == LilyRollKind.Save ? 1 : 0;

    public int GetOpponentDisadvantageSources(Creature holder, Creature roller, LilyRollKind kind) =>
        IsMutable && holder == Owner && roller != holder && kind == LilyRollKind.AttackRoll ? 1 : 0;
}

/// <summary>
/// 梦之童话的落幕（Fairytale's Finale）：将重击伤害倍率提升至 {Amount}%（250% / 300%，取最高档）。
/// </summary>
public sealed class LilyExpressBulletPower : CustomPowerModel, ILilyStatModifier
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string CustomPackedIconPath => "res://lily/images/powers/express_bullet_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/express_bullet_power.png";

    public decimal GetCritDamageMultiplier(Creature owner) =>
        owner == Owner ? Math.Max(2m, Amount / 100m) : 2m;
}

/// <summary>
/// 中空弹（Hollow Point）：每次攻击命中目标后，在本轮剩余时间内使该敌人受你触发的重击阈值 -{Amount}，
/// 并在本场战斗剩余时间内额外 -1（每名敌人战斗内至多叠加 {CombatCap} 层）。
/// </summary>
public sealed class LilyExplosiveBulletPower : CustomPowerModel
{
    private int _combatCap = 2;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string CustomPackedIconPath => "res://lily/images/powers/explosive_bullet_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/explosive_bullet_power.png";

    public int CombatCap
    {
        get => _combatCap;
        private set
        {
            AssertMutable();
            _combatCap = Math.Max(0, value);
            SyncVars();
        }
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[] { new IntVar("CombatCap", 2) };

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        SyncVars();
    }

    public void ConfigureCombatCap(int cap)
    {
        CombatCap = Math.Max(_combatCap, cap);
    }

    private void SyncVars()
    {
        if (DynamicVars.ContainsKey("CombatCap"))
        {
            DynamicVars["CombatCap"].BaseValue = _combatCap;
        }
    }

    /// <summary>
    /// 命中敌人时同时施加本轮重击破绽（Amount）与本场战斗永久重击破绽（每次 +1，受 CombatCap 上限约束）。
    /// </summary>
    public async Task ApplyHitToTargetAsync(
        PlayerChoiceContext choiceContext,
        Creature target,
        Creature attacker,
        Player casterPlayer,
        CardModel? cardSource)
    {
        if (!IsMutable || target.IsDead)
        {
            return;
        }
        if (Amount > 0)
        {
            await LilyTargetCritVulnerabilityPower.ApplyToTargetAsync(
                choiceContext,
                target,
                attacker,
                casterPlayer,
                Amount,
                cardSource);
        }
        if (_combatCap > 0)
        {
            await LilyHollowPointCombatCritPower.ApplyToTargetCappedAsync(
                choiceContext,
                target,
                attacker,
                casterPlayer,
                1,
                _combatCap,
                cardSource);
        }
    }
}

/// <summary>
/// 重击破绽（中空弹命中施加）：在本轮敌方回合结束前，施法者对该目标的攻击与豁免重击阈值 -{Amount}。
/// </summary>
public sealed class LilyTargetCritVulnerabilityPower : CustomPowerModel, ILilyStatModifier
{
    public Player? CasterPlayer { get; private set; }

    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override PowerInstanceType InstanceType => PowerInstanceType.InstancedPerApplier;
    public override string CustomPackedIconPath => "res://lily/images/powers/target_crit_vuln_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/target_crit_vuln_power.png";

    public void BindCaster(Player? caster)
    {
        AssertMutable();
        CasterPlayer = caster;
    }

    public int GetTargetCritThresholdModifier(Creature attacker, Creature target) =>
        IsMutable && target == Owner && Amount > 0 && attacker.Player == CasterPlayer ? -Amount : 0;

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side == Owner.Side && participants.Contains(Owner))
        {
            await PowerCmd.Remove(this);
        }
    }

    public static async Task ApplyToTargetAsync(
        PlayerChoiceContext choiceContext,
        Creature target,
        Creature applier,
        Player casterPlayer,
        int amount,
        CardModel? cardSource)
    {
        if (target.IsDead || amount <= 0)
        {
            return;
        }
        LilyTargetCritVulnerabilityPower? existing = target.GetPowerInstances<LilyTargetCritVulnerabilityPower>()
            .FirstOrDefault(p => p.CasterPlayer == casterPlayer || p.Applier == applier);
        if (existing != null)
        {
            existing.BindCaster(casterPlayer);
            await PowerCmd.Apply(choiceContext, existing, target, amount, applier, cardSource);
        }
        else
        {
            LilyTargetCritVulnerabilityPower created = (LilyTargetCritVulnerabilityPower)ModelDb.Power<LilyTargetCritVulnerabilityPower>().ToMutable();
            created.BindCaster(casterPlayer);
            await PowerCmd.Apply(choiceContext, created, target, amount, applier, cardSource);
        }
    }
}

/// <summary>
/// 高爆弹（Explosive Round）：本场战斗中，你的所有攻击（无论出自攻击牌、技能牌或其他来源）转化为范围攻击（攻击所有存活敌人）。
/// </summary>
public sealed class LilyPiercingBulletPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override string CustomPackedIconPath => "res://lily/images/powers/piercing_bullet_power.png";
    public override string CustomBigIconPath => "res://lily/images/powers/piercing_bullet_power.png";

}
