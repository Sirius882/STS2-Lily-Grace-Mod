using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Lily.Core;
using Lily.Relics;
using Lily.Visuals;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace Lily.Mechanics;

/// <summary>
/// 战前魅力检定结果快照，绑定到对应 CombatRoom。
/// </summary>
public sealed class LilyPreBattleOutcome
{
    public bool CombatSkipped { get; init; }
    public bool DoubleLoot { get; init; }
    public HashSet<Player> SucceededLilys { get; } = new();
    public Dictionary<Player, int> SucceededRolls { get; } = new();
    public bool DoubleLootApplied { get; set; }
    public bool RewardsDuplicated { get; set; }
    public bool RelicsGranted { get; set; }
}

/// <summary>
/// 莉莉魅力检定与战中魅力检定（CCiB）及安魂敌方收服逻辑。
/// 严格遵循 `角色基础.md §2, §3, §4`。
/// </summary>
public static class LilyCharismaSystem
{
    private static readonly ConditionalWeakTable<CombatRoom, LilyPreBattleOutcome> PreBattleOutcomes = new();
    private static readonly ConditionalWeakTable<Creature, object> SkipAfterDeathCharismaCreatures = new();

    internal static void MarkSkipAfterDeathCharisma(Creature creature)
    {
        SkipAfterDeathCharismaCreatures.AddOrUpdate(creature, new object());
    }

    internal static bool ShouldSkipAfterDeathCharisma(Creature? creature)
    {
        return creature != null && SkipAfterDeathCharismaCreatures.TryGetValue(creature, out _);
    }

    public static bool TryGetPreBattleOutcome(CombatRoom? room, out LilyPreBattleOutcome? outcome)
    {
        outcome = null;
        return room != null && PreBattleOutcomes.TryGetValue(room, out outcome);
    }

    public static bool HasNat20DoubleLoot(AbstractRoom? room)
    {
        return room is CombatRoom combatRoom &&
               PreBattleOutcomes.TryGetValue(combatRoom, out LilyPreBattleOutcome? outcome) &&
               outcome.CombatSkipped &&
               outcome.DoubleLoot;
    }

    /// <summary>
    /// 战前魅力检定 DC：普通战斗 16，精英战斗 18，其余（含 Boss）不触发（返回 null）。
    /// </summary>
    public static int? GetPreBattleDc(RoomType roomType)
    {
        return roomType switch
        {
            RoomType.Monster => 16,
            RoomType.Elite => 18,
            _ => null
        };
    }

    /// <summary>
    /// 战中魅力检定 DC（对应 角色基础.md §3；支持配置表按怪物覆盖 ccib_immune）：
    /// Act 1 (index 0): Normal 16 | Elite 18 | Boss 20
    /// Act 2 (index 1): Normal 18 | Elite 21 | Boss 24
    /// Act 3+ (index >= 2): Normal 20 | Elite 23 | Boss 免疫（返回 null，除非显式配置 ccib_immune=false）
    /// </summary>
    public static int? GetInBattleDc(int actIndex, RoomType enemyRoomType, MonsterModel? targetMonster = null)
    {
        bool? ccibImmuneOverride = LilyEnemyStatsDatabase.GetCcibImmuneOverride(targetMonster);
        if (ccibImmuneOverride == true)
        {
            return null;
        }

        if (actIndex <= 0)
        {
            return enemyRoomType switch
            {
                RoomType.Boss => 20,
                RoomType.Elite => 18,
                _ => 16
            };
        }
        if (actIndex == 1)
        {
            return enemyRoomType switch
            {
                RoomType.Boss => 24,
                RoomType.Elite => 21,
                _ => 18
            };
        }
        // Act 3+
        return enemyRoomType switch
        {
            // Boss 默认免疫战中魅力检定，除非配置表显式设为 ccib_immune=false
            RoomType.Boss => ccibImmuneOverride == false ? 26 : null,
            RoomType.Elite => 23,
            _ => 20
        };
    }

    /// <summary>
    /// 进入战斗房间时执行 CCbB：
    /// - 仅对 Normal 或 Elite 战斗生效（排除 Boss / 已结束 / 读档恢复房）。
    /// - 多人时按 RunState.Players 固定顺序使用确定性 RNG 为所有莉莉玩家掷骰（同步无阻塞）；
    ///   任意莉莉成功则全队跳过战斗并触发战利品与胜利钩子；任一天然 20 则全队双倍战利品。
    /// - 仅个体成功且携带 Requiem 的莉莉会将其收为各自独立的遗物副本。
    /// </summary>
    public static Task<bool> TryResolvePreBattleCharismaAsync(CombatRoom combatRoom, IRunState runState, bool isRestoringRoomStackBase)
    {
        if (isRestoringRoomStackBase || combatRoom.IsPreFinished)
        {
            return Task.FromResult(false);
        }

        // 双重检查：房间与遭遇均不得为 Boss，且只允许普通或精英战斗
        RoomType effectiveRoomType = combatRoom.RoomType;
        if (combatRoom.Encounter?.RoomType == RoomType.Boss)
        {
            effectiveRoomType = RoomType.Boss;
        }

        int? dcOpt = GetPreBattleDc(effectiveRoomType);
        if (!dcOpt.HasValue)
        {
            return Task.FromResult(false);
        }

        List<Player> lilyPlayers = runState.Players.Where(p => p.Character is Lily.Core.Lily).ToList();
        if (lilyPlayers.Count == 0)
        {
            return Task.FromResult(false);
        }

        int dc = dcOpt.Value;
        Rng rng = LilyDice.GetDeterministicRng(runState);
        LilyPreBattleOutcome outcome = new()
        {
            CombatSkipped = false,
            DoubleLoot = false
        };

        bool anySuccess = false;
        bool anyNat20 = false;

        foreach (Player lily in lilyPlayers)
        {
            int advLevel = lily.Relics.OfType<DreamsFromNetherYears>().Any()
                ? 1
                : LilyStatService.GetCharismaCheckAdvantageLevel(lily);
            int bonus = LilyStatService.RollCharismaBonus(lily, rng, consume: false, isInBattle: false)
                + LilyStatService.GetPreBattleCharismaFlatBonus(lily);
            LilyD20RollResult roll = LilyStatService.RollD20WithAdvantageLevel(lily, lily.Creature, rng, advLevel, modifier: bonus, dc: dc, usePreRolledQueue: false);
            bool success = roll.IsSuccess(useCriticalRules: true);
            bool nat20 = roll.IsNat20;

            Log.Info($"[Lily CCbB] Player {lily.NetId} rolled {roll.NaturalRoll}+{bonus}={roll.Total} (mode={roll.Mode}, dice={roll.RollCount}) vs DC {dc} => {(nat20 ? "NAT 20 CRIT" : success ? "SUCCESS" : "FAIL")}");

            if (success)
            {
                anySuccess = true;
                outcome.SucceededLilys.Add(lily);
                outcome.SucceededRolls[lily] = roll.Total;
            }
            if (nat20)
            {
                anyNat20 = true;
            }
        }

        if (!anySuccess)
        {
            return Task.FromResult(false);
        }

        LilyPreBattleOutcome finalizedOutcome = new()
        {
            CombatSkipped = true,
            DoubleLoot = anyNat20
        };
        foreach (Player succeeded in outcome.SucceededLilys)
        {
            finalizedOutcome.SucceededLilys.Add(succeeded);
            if (outcome.SucceededRolls.TryGetValue(succeeded, out int r))
            {
                finalizedOutcome.SucceededRolls[succeeded] = r;
            }
        }
        PreBattleOutcomes.AddOrUpdate(combatRoom, finalizedOutcome);

        // 跳过战斗：标记为预完成，实际发牌/Callout/战利品钩子延后至 EnterInternal（StartPreFinishedCombat 生成 Encounter.MonstersWithSlots）之后执行
        combatRoom.MarkPreFinished();
        return Task.FromResult(true);
    }

    /// <summary>
    /// 在 `CombatRoom.EnterInternal`（含 `StartPreFinishedCombat`）完成后授予战前收服的召唤遗物、播报 Callout 并触发胜利钩子。
    /// </summary>
    public static async Task FinalizePreBattleCharismaPostEnterAsync(CombatRoom combatRoom, IRunState runState)
    {
        if (!TryGetPreBattleOutcome(combatRoom, out LilyPreBattleOutcome? finalizedOutcome) ||
            finalizedOutcome == null ||
            !finalizedOutcome.CombatSkipped ||
            finalizedOutcome.RelicsGranted)
        {
            return;
        }

        finalizedOutcome.RelicsGranted = true;

        int? dcOpt = GetPreBattleDc(combatRoom.Encounter?.RoomType == RoomType.Boss ? RoomType.Boss : combatRoom.RoomType);
        int dc = dcOpt ?? 12;

        if (finalizedOutcome.DoubleLoot)
        {
            foreach (Player lily in finalizedOutcome.SucceededLilys)
            {
                LilyCalloutHelper.ShowKey(lily.Creature, "CHARISMA_PRE_CRIT");
            }
        }
        else
        {
            foreach (Player lily in finalizedOutcome.SucceededLilys)
            {
                int rolled = finalizedOutcome.SucceededRolls.GetValueOrDefault(lily, 20);
                LilyCalloutHelper.ShowKey(lily.Creature, "CHARISMA_PRE_PASS", ("Roll", rolled), ("Dc", dc));
            }
        }

        List<Creature> enemies = BuildPreBattleEncounterCreatures(combatRoom, runState);
        foreach (Player lily in finalizedOutcome.SucceededLilys)
        {
            if (!lily.Relics.OfType<Requiem>().Any())
            {
                continue;
            }
            foreach (Creature enemy in enemies)
            {
                await GrantCapturedEnemyRelicAsync(
                    lily,
                    enemy,
                    combatRoom.Encounter?.RoomType == RoomType.Boss ? RoomType.Boss : combatRoom.RoomType,
                    actNumberOverride: runState.CurrentActIndex + 1);
            }
        }

        // 触发原版战斗胜利钩子（确保 燃烧之血 等胜利遗物触发）
        await Hook.AfterCombatVictory(runState, combatRoom.CombatState, combatRoom);
    }

    private static List<Creature> BuildPreBattleEncounterCreatures(CombatRoom combatRoom, IRunState runState)
    {
        if (combatRoom.CombatState?.Enemies.Count > 0)
        {
            return combatRoom.CombatState.Enemies.ToList();
        }

        List<Creature> creatures = new();
        EncounterModel? encounter = combatRoom.Encounter;
        if (encounter == null)
        {
            return creatures;
        }

        if (!encounter.HaveMonstersBeenGenerated)
        {
            encounter.GenerateMonstersWithSlots(runState);
        }

        foreach ((MonsterModel monster, string? slot) in encounter.MonstersWithSlots)
        {
            Creature temp = new(monster, CombatSide.Enemy, slot);
            temp.SetUniqueMonsterHpValue(creatures, runState.Rng.Niche);
            temp.ScaleMonsterHpForMultiplayer(encounter, runState.Players.Count, runState.CurrentActIndex);
            creatures.Add(temp);
        }
        return creatures;
    }

    /// <summary>
    /// 战斗中敌方死亡时触发 CCiB（对应 角色基础.md §3 &amp; §4）：
    /// 队伍中所有莉莉玩家无论存活或阵亡，均独立掷 1d20 魅力检定。
    /// </summary>
    public static async Task ResolveInBattleCharismaOnEnemyDeathAsync(
        IRunState runState,
        ICombatState? combatState,
        Creature deadCreature,
        bool wasRemovalPrevented,
        Rng? rngOverride = null)
    {
        if (wasRemovalPrevented ||
            combatState == null ||
            deadCreature.Side != CombatSide.Enemy ||
            deadCreature.Monster == null ||
            ShouldSkipAfterDeathCharisma(deadCreature))
        {
            return;
        }

        RoomType enemyRoomType = ResolveEnemyRoomTypeForCcib(runState, combatState);
        int? dcOpt = GetInBattleDc(runState.CurrentActIndex, enemyRoomType, deadCreature.Monster);
        if (!dcOpt.HasValue)
        {
            Log.Debug($"[Lily CCiB] Skipped for immune enemy {deadCreature.Monster.Id.Entry} (Act {runState.CurrentActIndex + 1}, room={enemyRoomType}).");
            return;
        }

        int dc = dcOpt.Value;
        List<Player> lilyPlayers = combatState.Players.Where(p => p.Character is Lily.Core.Lily).ToList();
        if (lilyPlayers.Count == 0)
        {
            return;
        }

        Rng rng = LilyDice.GetDeterministicRng(runState, rngOverride);

        foreach (Player lily in lilyPlayers)
        {
            // 注意规则：即使莉莉已阵亡仍独立进行 CCiB
            int advLevel = LilyStatService.GetCharismaCheckAdvantageLevel(lily);
            int bonus = LilyStatService.RollCharismaBonus(lily, rng, consume: true, isInBattle: true);
            LilyD20RollResult roll = LilyStatService.RollD20WithAdvantageLevel(lily, lily.Creature, rng, advLevel, modifier: bonus, dc: dc, usePreRolledQueue: true, queueOwner: lily);
            bool success = roll.IsSuccess(useCriticalRules: true);

            Log.Info($"[Lily CCiB] Lily {lily.NetId} (dead={lily.Creature.IsDead}) vs {deadCreature.Monster.Id.Entry} rolled {roll.NaturalRoll}+{bonus}={roll.Total} (mode={roll.Mode}, dice={roll.RollCount}) vs DC {dc} => {(success ? "CAPTURED" : "FAIL")}");

            Textbook.OnCharismaInBattleResolved(lily, success);

            if (success && lily.Relics.OfType<Requiem>().Any())
            {
                await GrantCapturedEnemyRelicAsync(lily, deadCreature, enemyRoomType, actNumberOverride: runState.CurrentActIndex + 1);
                LilyCalloutHelper.ShowKey(
                    lily.Creature.IsAlive ? lily.Creature : deadCreature,
                    "CHARISMA_IN_PASS",
                    ("Enemy", deadCreature.Name),
                    ("Roll", roll.Total),
                    ("Dc", dc));
            }
        }
    }

    public static async Task<LilyCapturedEnemyRelic> GrantCapturedEnemyRelicAsync(
        Player lily,
        Creature enemy,
        RoomType? enemyTierOverride = null,
        int? actNumberOverride = null)
    {
        int resolvedAct = actNumberOverride ?? LilyEnemyStatsDatabase.ResolveCurrentAct(enemy.CombatState?.RunState ?? lily.RunState);
        LilyCapturedEnemyRelic captured = LilyCapturedEnemyRelic.CreateForEnemy(enemy, resolvedAct);
        await RelicCmd.Obtain(captured, lily);
        RoomType enemyTier = enemyTierOverride ??
            (enemy.CombatState != null
                ? ResolveEnemyRoomTypeForCcib(lily.RunState, enemy.CombatState)
                : (lily.RunState.BaseRoom?.RoomType ?? RoomType.Monster));
        LilyVeilBase.OnEnemyCaptured(lily, enemyTier);
        return captured;
    }

    internal static RoomType ResolveEnemyRoomTypeForCcib(IRunState runState, ICombatState combatState)
    {
        if (combatState.Encounter?.RoomType is RoomType encType and (RoomType.Boss or RoomType.Elite or RoomType.Monster))
        {
            return encType;
        }
        return runState.BaseRoom?.RoomType ?? RoomType.Monster;
    }
}
