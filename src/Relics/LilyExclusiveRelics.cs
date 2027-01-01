using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils;
using Lily.Core;
using Lily.Mechanics;
using Lily.Powers;
using Lily.Visuals;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;

namespace Lily.Relics;

/// <summary>
/// Turn Surge（动作如潮，稀有遗物）：每场战斗限一次，右键后在当前回合结束后额外获得 1 个回合。
/// </summary>
[Pool(typeof(LilyRelicPool))]
public sealed class TurnSurge : CustomRelicModel, ILilyRightClickRelic
{
    private bool _usedThisCombat;
    private bool _extraTurnPending;

    public override RelicRarity Rarity => RelicRarity.Rare;

    public override Task BeforeCombatStart()
    {
        _usedThisCombat = false;
        _extraTurnPending = false;
        Status = RelicStatus.Normal;
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _usedThisCombat = false;
        _extraTurnPending = false;
        Status = RelicStatus.Normal;
        return Task.CompletedTask;
    }

    public bool CanRightClickTrigger(Player owner)
    {
        return !_usedThisCombat &&
               CombatManager.Instance.IsInProgress &&
               !CombatManager.Instance.IsOverOrEnding &&
               !CombatManager.Instance.IsEnemyTurnStarted &&
               !CombatManager.Instance.EndingPlayerTurnPhaseOne &&
               !CombatManager.Instance.EndingPlayerTurnPhaseTwo &&
               MegaCrit.Sts2.Core.Runs.RunManager.Instance?.ActionExecutor.IsRunning != true &&
               owner.Creature.IsAlive &&
               owner.Creature.CombatState?.CurrentSide == CombatSide.Player;
    }

    public void ExecuteRightClick(Player owner)
    {
        if (_usedThisCombat)
        {
            return;
        }
        _usedThisCombat = true;
        _extraTurnPending = true;
        Status = RelicStatus.Active;
        Flash();
        LilyCalloutHelper.ShowKey(owner.Creature, "TURN_SURGE_ARMED");
    }

    public override bool ShouldTakeExtraTurn(Player player)
    {
        return IsMutable && _extraTurnPending && Owner != null && player == Owner;
    }

    public override Task AfterTakingExtraTurn(Player player)
    {
        if (IsMutable && Owner != null && player == Owner)
        {
            _extraTurnPending = false;
            Status = RelicStatus.Disabled;
            Flash();
        }
        return Task.CompletedTask;
    }
}

/// <summary>
/// Wall of Heart（心之壁，罕见遗物）：AC +3。
/// </summary>
[Pool(typeof(LilyRelicPool))]
public sealed class WallOfHeart : CustomRelicModel, ILilyStatModifier
{
    public override RelicRarity Rarity => RelicRarity.Uncommon;

    public int GetArmorClassBonus(Creature owner) => IsMutable && Owner != null && owner == Owner.Creature ? 3 : 0;
}

/// <summary>
/// Gate of Heart（心之门，罕见遗物）：
/// 每回合开始时，自动高亮标记当前队列中随机 3 颗骰子；当你消耗该骰子进行攻击检定时，本次攻击检定 +3 且伤害 +1d6。
/// </summary>
[Pool(typeof(LilyRelicPool))]
public sealed class GateOfHeart : CustomRelicModel
{
    public const int AttackRollBonus = 3;

    public override RelicRarity Rarity => RelicRarity.Uncommon;
}

/// <summary>
/// Dreams from Nether Years（过往的梦，罕见遗物）：战前魅力检定获得优势。
/// </summary>
[Pool(typeof(LilyRelicPool))]
public sealed class DreamsFromNetherYears : CustomRelicModel
{
    public override RelicRarity Rarity => RelicRarity.Uncommon;
}

/// <summary>
/// Une vie à peindre（用一生去绘，罕见遗物）：魅力检定获得 +1d8 加值。
/// </summary>
[Pool(typeof(LilyRelicPool))]
public sealed class UneVieAPeindre : CustomRelicModel, ILilyRollBonusProvider
{
    public override RelicRarity Rarity => RelicRarity.Uncommon;

    public int RollCharismaBonus(Player player, Rng rng, bool consume)
    {
        return IsMutable && Owner != null && player == Owner ? rng.NextInt(1, 9) : 0;
    }

    public (int Min, int Max) GetCharismaBonusRange(Player player, bool consume = false)
    {
        return IsMutable && Owner != null && player == Owner ? (1, 8) : (0, 0);
    }
}

/// <summary>
/// Une vie à aimer（用一生去爱，罕见遗物）：伤害检定获得 +1d6 加值。
/// </summary>
[Pool(typeof(LilyRelicPool))]
public sealed class UneVieAAimer : CustomRelicModel, ILilyRollBonusProvider
{
    public override RelicRarity Rarity => RelicRarity.Uncommon;

    public int RollDamageBonus(Player? player, Creature attacker, Creature? target, Rng rng, bool isCrit) =>
        RollDamageBonusScaled(player, attacker, target, rng, isCrit ? LilyStatService.GetCritDamageMultiplier(attacker) : 1m);

    public int RollDamageBonusScaled(Player? player, Creature attacker, Creature? target, Rng rng, decimal damageMultiplier)
    {
        if (!IsMutable || Owner == null || attacker != Owner.Creature || damageMultiplier <= 0m)
        {
            return 0;
        }
        int roll = rng.NextInt(1, 7);
        return damageMultiplier != 1m ? LilyDice.ScaleCritDamage(roll, damageMultiplier) : roll;
    }
}

/// <summary>
/// Train from the past（来自过往的列车，稀有遗物）：
/// 若你的攻击检定结果 - 目标 AC >= 5 或重击，额外造成 2d6 点伤害；
/// 若任意敌人未通过你要求的豁免检定且差值 >= 5，其后两次检定具有劣势。
/// </summary>
[Pool(typeof(LilyRelicPool))]
public sealed class TrainFromThePast : CustomRelicModel
{
    public override RelicRarity Rarity => RelicRarity.Rare;

    public static int RollBonusOnAttackHit(Player? player, Creature attacker, Rng rng, LilyAttackRollOutcome outcome)
    {
        if (player == null || attacker != player.Creature || !outcome.DealsDamage)
        {
            return 0;
        }
        TrainFromThePast? relic = null;
        foreach (RelicModel r in player.Relics)
        {
            if (r is TrainFromThePast t)
            {
                relic = t;
                break;
            }
        }
        if (relic == null)
        {
            return 0;
        }
        if (outcome.IsCrit || (outcome.Roll.Total - outcome.TargetAc >= 5))
        {
            relic.Flash();
            return rng.NextInt(1, 7) + rng.NextInt(1, 7);
        }
        return 0;
    }
}
