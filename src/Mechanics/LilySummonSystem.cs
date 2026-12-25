using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using HarmonyLib;
using Lily.Core;
using Lily.Monsters;
using Lily.Powers;
using Lily.Relics;
using Lily.Visuals;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;

namespace Lily.Mechanics;

/// <summary>
/// 联机安魂右键召唤/收回自定义消息（使用 BaseLib ICustomMessage 避免 STS2 硬编码 NetAction 子类型表限制）。
/// </summary>
public sealed class LilyRequiemSummonNetMessage : ICustomMessage
{
    public ulong PlayerNetId { get; set; }
    public int RelicIndex { get; set; }
    public bool IsCollapse { get; set; }

    public bool ShouldBroadcast => true;
    public bool ShouldBuffer => true;
    public NetTransferMode Mode => NetTransferMode.Reliable;
    public LogLevel LogLevel => LogLevel.Debug;

    public void Serialize(PacketWriter writer)
    {
        writer.WriteULong(PlayerNetId);
        writer.WriteInt(RelicIndex);
        writer.WriteBool(IsCollapse);
    }

    public void Deserialize(PacketReader reader)
    {
        PlayerNetId = reader.ReadULong();
        RelicIndex = reader.ReadInt();
        IsCollapse = reader.ReadBool();
    }

    public void HandleMessage(ulong senderId)
    {
        RunState? state = RunManager.Instance?.DebugOnlyGetState();
        if (state == null)
        {
            return;
        }
        // Reject spoofed peer messages unless sent by the owning player (or relayed by Host NetId 1)
        if (senderId != PlayerNetId && senderId != 1UL)
        {
            return;
        }
        Player? player = state.Players.FirstOrDefault(p => p.NetId == PlayerNetId);
        if (player == null)
        {
            return;
        }
        if (RelicIndex < 0 || RelicIndex >= player.Relics.Count)
        {
            return;
        }
        if (player.Relics[RelicIndex] is LilyCapturedEnemyRelic relic)
        {
            TaskHelper.RunSafely(LilySummonSystem.HandleRemoteSummonMessageAsync(player, relic, IsCollapse));
        }
    }
}

/// <summary>
/// 莉莉安魂召唤系统：管理右键激活召唤/收回、能量与首召抽牌、友方 AI 回合与战后 HP 同步/死亡永久移除。
/// </summary>
public static class LilySummonSystem
{
    private static readonly AccessTools.FieldRef<PlayerCombatState, List<Creature>>? PlayerPetsFieldRef = TryBuildPlayerPetsFieldRef();
    private static readonly ConditionalWeakTable<ICombatState, HashSet<LilyCapturedEnemyRelic>> InFlightRelics = new();
    private static readonly ConditionalWeakTable<Creature, object> AllySpawnedMinions = new();
    internal static readonly System.Threading.AsyncLocal<int> AllyMusicSuppressionDepth = new();

    private static bool TryAcquireRelicFlight(ICombatState combatState, LilyCapturedEnemyRelic relic)
    {
        HashSet<LilyCapturedEnemyRelic> set = InFlightRelics.GetOrCreateValue(combatState);
        lock (set)
        {
            return set.Add(relic);
        }
    }

    private static void ReleaseRelicFlight(ICombatState combatState, LilyCapturedEnemyRelic relic)
    {
        if (InFlightRelics.TryGetValue(combatState, out HashSet<LilyCapturedEnemyRelic>? set))
        {
            lock (set)
            {
                set.Remove(relic);
            }
        }
    }

    private static bool IsPlayerActionPhaseReady(Player owner)
    {
        return CombatManager.Instance.IsInProgress &&
               !CombatManager.Instance.IsOverOrEnding &&
               !CombatManager.Instance.IsEnemyTurnStarted &&
               !CombatManager.Instance.EndingPlayerTurnPhaseOne &&
               !CombatManager.Instance.EndingPlayerTurnPhaseTwo &&
               owner.Creature.IsAlive &&
               owner.Creature.CombatState?.CurrentSide == CombatSide.Player;
    }

    internal static async Task HandleRemoteSummonMessageAsync(Player player, LilyCapturedEnemyRelic relic, bool isCollapse)
    {
        int spins = 0;
        while (RunManager.Instance?.ActionExecutor.IsRunning == true && spins < 120)
        {
            spins++;
            await Task.Delay(16);
        }
        if (isCollapse)
        {
            await ExecuteCollapseFromRelicAsync(player, relic);
        }
        else
        {
            await ExecuteSummonFromRelicAsync(player, relic);
        }
    }

    private static AccessTools.FieldRef<PlayerCombatState, List<Creature>>? TryBuildPlayerPetsFieldRef()
    {
        try
        {
            return AccessTools.FieldRefAccess<PlayerCombatState, List<Creature>>("_pets");
        }
        catch
        {
            return null;
        }
    }

    public static bool IsSummonedAlly(Creature? creature)
    {
        return creature != null &&
               creature.Side == CombatSide.Player &&
               creature.PetOwner != null &&
               creature.HasPower<LilySummonedAllyPower>();
    }

    public static bool IsAllySpawnedMinion(Creature? creature)
    {
        return creature != null &&
               creature.Side == CombatSide.Player &&
               creature.PetOwner != null &&
               AllySpawnedMinions.TryGetValue(creature, out _);
    }

    public static bool IsPhantomAlly(Creature? creature)
    {
        return creature != null &&
               creature.Side == CombatSide.Player &&
               creature.Monster is LilyPhantomComrade;
    }

    public static bool IsSummonedAllyOrSpawnedMinion(Creature? creature)
    {
        return IsSummonedAlly(creature) || IsAllySpawnedMinion(creature);
    }

    /// <summary>
    /// 静默移除或清理旧友幻影（专注中断或被替代时静默消失；若已阵亡则清理宠物与战斗队列残留）。
    /// </summary>
    public static async Task DespawnPhantomAllyAsync(Creature ally, bool removeIfDead = true)
    {
        ICombatState? combatState = ally.CombatState;
        if (ally.IsDead && !removeIfDead)
        {
            return;
        }

        if (ally.IsAlive)
        {
            foreach (PowerModel power in ally.Powers.ToList())
            {
                await PowerCmd.Remove(power);
            }
            ally.RemoveAllPowersInternalExcept();

            if (TestMode.IsOff)
            {
                NCreature? node = NCombatRoom.Instance?.GetCreatureNode(ally);
                if (node != null)
                {
                    NCombatRoom.Instance?.RemoveCreatureNode(node);
                    node.SetIsInteractable(on: false, changeVisibilityImmediately: true);
                    node.Visible = false;
                }
            }

            if (CombatManager.Instance.IsInProgress)
            {
                CombatManager.Instance.RemoveCreature(ally);
            }
        }

        if (ally.PetOwner?.PlayerCombatState != null && PlayerPetsFieldRef != null)
        {
            PlayerPetsFieldRef(ally.PetOwner.PlayerCombatState).Remove(ally);
        }

        combatState?.RemoveCreature(ally);
    }

    internal static void MarkAllySpawnedMinion(Creature creature)
    {
        AllySpawnedMinions.GetOrCreateValue(creature);
    }

    public static Creature? FindActiveSummonedAlly(LilyCapturedEnemyRelic relic, ICombatState? combatState = null)
    {
        combatState ??= CombatManager.Instance.DebugOnlyGetState();
        if (combatState == null)
        {
            return null;
        }
        return combatState.Allies.FirstOrDefault(c =>
            c.IsAlive &&
            c.GetPower<LilySummonedAllyPower>()?.SourceRelic == relic);
    }

    public static bool IsRelicActiveInCurrentCombat(LilyCapturedEnemyRelic relic, ICombatState? combatState = null)
    {
        return FindActiveSummonedAlly(relic, combatState) != null;
    }

    /// <summary>
    /// 玩家右键点击已捕获敌人遗物时的入口：
    /// 若该遗物当前已在场上召唤，则收回（Collapse）；否则检查 1 点能量并召唤上场。
    /// </summary>
    public static bool TryRequestSummonFromRightClick(LilyCapturedEnemyRelic relic)
    {
        Player? owner = relic.Owner;
        if (owner == null || !LocalContext.IsMe(owner))
        {
            return false;
        }

        if (!IsPlayerActionPhaseReady(owner))
        {
            return false;
        }

        if (RunManager.Instance?.ActionExecutor.IsRunning == true)
        {
            return false;
        }

        if (owner.PlayerCombatState == null)
        {
            return false;
        }

        ICombatState? combatState = owner.Creature.CombatState;
        if (combatState == null)
        {
            return false;
        }

        int relicIndex = -1;
        for (int i = 0; i < owner.Relics.Count; i++)
        {
            if (ReferenceEquals(owner.Relics[i], relic))
            {
                relicIndex = i;
                break;
            }
        }
        if (relicIndex < 0)
        {
            return false;
        }

        bool isCollapse = IsRelicActiveInCurrentCombat(relic, combatState);
        if (!isCollapse && relic.CapturedMaxHp > 0 && relic.StoredHp <= 0)
        {
            return false;
        }
        bool hasFreeSummon = (owner.Creature.GetPower<LilyQuickPerfumePower>()?.Amount ?? 0) > 0;
        if (!isCollapse && !hasFreeSummon && owner.PlayerCombatState.Energy < 1)
        {
            LilyCalloutHelper.ShowKey(owner.Creature, "SUMMON_FAIL_NO_ENERGY");
            return false;
        }

        if (!TryAcquireRelicFlight(combatState, relic))
        {
            return false;
        }

        // 单人模式或伪多人：直接异步执行；真实联机则通过 BaseLib CustomMessageWrapper 广播并本地执行
        if (RunManager.Instance != null &&
            !RunManager.Instance.IsSingleplayerOrFakeMultiplayer &&
            RunManager.Instance.NetService != null)
        {
            LilyRequiemSummonNetMessage msg = new()
            {
                PlayerNetId = owner.NetId,
                RelicIndex = relicIndex,
                IsCollapse = isCollapse
            };
            CustomMessageWrapper.Send(msg, RunManager.Instance.NetService);
        }

        TaskHelper.RunSafely(RunPreAcquiredRelicActionAsync(combatState, owner, relic, isCollapse));
        return true;
    }

    private static async Task RunPreAcquiredRelicActionAsync(
        ICombatState combatState,
        Player owner,
        LilyCapturedEnemyRelic relic,
        bool isCollapse)
    {
        try
        {
            if (isCollapse)
            {
                await ExecuteCollapseFromRelicCoreAsync(owner, relic);
            }
            else
            {
                await ExecuteSummonFromRelicCoreAsync(owner, relic);
            }
        }
        finally
        {
            ReleaseRelicFlight(combatState, relic);
        }
    }

    /// <summary>
    /// 实际执行召唤流程：消耗 1 点能量 -> 若为本场战斗首次召唤该遗物则抽 1 张牌 -> 在玩家侧生成对应怪物友方。
    /// </summary>
    public static async Task<Creature?> ExecuteSummonFromRelicAsync(Player owner, LilyCapturedEnemyRelic relic)
    {
        ICombatState? combatState = owner.Creature.CombatState;
        if (combatState == null || !TryAcquireRelicFlight(combatState, relic))
        {
            return null;
        }
        try
        {
            return await ExecuteSummonFromRelicCoreAsync(owner, relic);
        }
        finally
        {
            ReleaseRelicFlight(combatState, relic);
        }
    }

    private static async Task<Creature?> ExecuteSummonFromRelicCoreAsync(Player owner, LilyCapturedEnemyRelic relic)
    {
        ICombatState? combatState = owner.Creature.CombatState;
        if (combatState == null || !IsPlayerActionPhaseReady(owner) || owner.PlayerCombatState == null)
        {
            return null;
        }
        if (IsRelicActiveInCurrentCombat(relic, combatState))
        {
            return null;
        }
        if (relic.CapturedMaxHp > 0 && relic.StoredHp <= 0)
        {
            await RelicCmd.Remove(relic);
            return null;
        }
        LilyQuickPerfumePower? quickPerfume = owner.Creature.GetPower<LilyQuickPerfumePower>();
        bool freeSummon = quickPerfume is { Amount: > 0 };
        if (!freeSummon && owner.PlayerCombatState.Energy < 1)
        {
            return null;
        }

        MonsterModel? template = ResolveMonsterModel(relic.CapturedMonsterIdEntry);
        if (template == null)
        {
            Log.Error($"[Lily Summon] Could not resolve monster template '{relic.CapturedMonsterIdEntry}'.");
            return null;
        }

        relic.Flash();
        if (freeSummon)
        {
            quickPerfume!.TriggerFlash();
            await PowerCmd.Decrement(quickPerfume);
        }
        else
        {
            await PlayerCmd.LoseEnergy(1m, owner);
        }

        BlockingPlayerChoiceContext choiceContext = new();
        if (!relic.HasBeenSummonedThisCombat)
        {
            relic.HasBeenSummonedThisCombat = true;
            await CardPileCmd.Draw(choiceContext, 1m, owner);
        }

        MonsterModel monster = (MonsterModel)template.ToMutable();
        Creature ally = combatState.CreateCreature(monster, CombatSide.Player, null);

        int maxHp = Math.Max(1, relic.CapturedMaxHp > 0 ? relic.CapturedMaxHp : monster.MaxInitialHp);
        int storedHp = Math.Clamp(relic.StoredHp > 0 ? relic.StoredHp : maxHp, 1, maxHp);
        await CreatureCmd.SetMaxHp(ally, maxHp);
        ally.SetCurrentHpInternal(storedHp);

        // 先挂载跟踪能力再加入玩家宠物列表
        LilySummonedAllyPower trackingPower = (LilySummonedAllyPower)ModelDb.Power<LilySummonedAllyPower>().ToMutable();
        trackingPower.BindRelic(relic);

        await PlayerCmd.AddPet(ally, owner);
        await PowerCmd.Apply(choiceContext, trackingPower, ally, 1m, owner.Creature, null, silent: true);
        relic.Status = RelicStatus.Active;

        // 初始化该怪物的 AI 行动状态机与初始意图（AddPet -> AddCreature 通常已调用过 SetUpForCombat）
        AllyMusicSuppressionDepth.Value++;
        try
        {
            await monster.AfterAddedToRoom();
        }
        finally
        {
            AllyMusicSuppressionDepth.Value--;
        }
        await PrepareSpawnedAllyPetAsync(ally, combatState);

        Log.Info($"[Lily Summon] {owner.NetId} summoned {monster.Id.Entry} ({storedHp}/{maxHp} HP).");
        return ally;
    }

    /// <summary>
    /// 清理敌方遭遇专属的阶段切换/分裂/偷钱能力，并初始化友方召唤物或衍生随从的行动状态机与镜像朝向。
    /// </summary>
    internal static async Task SanitizeAllyMonsterPowersAsync(Creature ally)
    {
        foreach (PowerModel power in ally.Powers.ToList())
        {
            if (power is MegaCrit.Sts2.Core.Models.Powers.InfestedPower ||
                power is MegaCrit.Sts2.Core.Models.Powers.SurprisePower ||
                power is MegaCrit.Sts2.Core.Models.Powers.StockPower ||
                power is MegaCrit.Sts2.Core.Models.Powers.AdaptablePower ||
                power is MegaCrit.Sts2.Core.Models.Powers.SteamEruptionPower ||
                power is MegaCrit.Sts2.Core.Models.Powers.ReattachPower ||
                power is MegaCrit.Sts2.Core.Models.Powers.IllusionPower ||
                power is MegaCrit.Sts2.Core.Models.Powers.ThieveryPower ||
                power is MegaCrit.Sts2.Core.Models.Powers.EscapeArtistPower ||
                power is MegaCrit.Sts2.Core.Models.Powers.SwipePower ||
                power is MegaCrit.Sts2.Core.Models.Powers.SandpitPower ||
                power is MegaCrit.Sts2.Core.Models.Powers.PersonalHivePower)
            {
                await PowerCmd.Remove(power);
            }
        }
    }

    internal static async Task PrepareSpawnedAllyPetAsync(Creature ally, ICombatState combatState)
    {
        await SanitizeAllyMonsterPowersAsync(ally);

        MonsterModel? monster = ally.Monster;
        if (monster == null)
        {
            return;
        }
        if (monster.MoveStateMachine == null)
        {
            monster.SetUpForCombat();
        }
        IReadOnlyList<Creature> enemies = combatState.HittableEnemies;
        TryRollMonsterMoveSafely(monster, enemies);
        if (TestMode.IsOff && HasValidNextMove(monster))
        {
            UpdateAllyVisualsOrientationAndIntent(ally, enemies);
        }
    }

    public static async Task<bool> ExecuteCollapseFromRelicAsync(Player owner, LilyCapturedEnemyRelic relic)
    {
        ICombatState? combatState = owner.Creature.CombatState;
        if (combatState == null || !TryAcquireRelicFlight(combatState, relic))
        {
            return false;
        }
        try
        {
            return await ExecuteCollapseFromRelicCoreAsync(owner, relic);
        }
        finally
        {
            ReleaseRelicFlight(combatState, relic);
        }
    }

    private static Task<bool> ExecuteCollapseFromRelicCoreAsync(Player owner, LilyCapturedEnemyRelic relic)
    {
        ICombatState? combatState = owner.Creature.CombatState;
        if (combatState == null || !IsPlayerActionPhaseReady(owner))
        {
            return Task.FromResult(false);
        }
        Creature? ally = FindActiveSummonedAlly(relic, combatState);
        if (ally == null)
        {
            return Task.FromResult(false);
        }
        return CollapseSummonedAllyAsync(ally);
    }

    /// <summary>
    /// 收回（Collapse）已召唤友方：同步剩余生命值回遗物，并将单位移出战斗且不触发死亡移除遗物逻辑。
    /// </summary>
    public static async Task<bool> CollapseSummonedAllyAsync(Creature ally)
    {
        ICombatState? combatState = ally.CombatState;
        if (combatState == null || !IsSummonedAlly(ally) || ally.IsDead)
        {
            return false;
        }

        LilySummonedAllyPower? tracking = ally.GetPower<LilySummonedAllyPower>();
        LilyCapturedEnemyRelic? relic = tracking?.SourceRelic;
        if (relic != null)
        {
            SyncSurvivingAllyHp(relic, ally);
            relic.Status = RelicStatus.Normal;
        }

        foreach (PowerModel power in ally.Powers.ToList())
        {
            await PowerCmd.Remove(power);
        }
        ally.RemoveAllPowersInternalExcept();

        if (TestMode.IsOff)
        {
            NCreature? node = NCombatRoom.Instance?.GetCreatureNode(ally);
            if (node != null)
            {
                NCombatRoom.Instance?.RemoveCreatureNode(node);
                node.SetIsInteractable(on: false, changeVisibilityImmediately: true);
                node.Visible = false;
            }
        }

        if (ally.PetOwner?.PlayerCombatState != null && PlayerPetsFieldRef != null)
        {
            PlayerPetsFieldRef(ally.PetOwner.PlayerCombatState).Remove(ally);
        }

        CombatManager.Instance.RemoveCreature(ally);
        combatState.RemoveCreature(ally);

        Log.Info($"[Lily Summon] Collapsed summoned ally {ally.Name} (saved HP={relic?.StoredHp}/{relic?.CapturedMaxHp}).");
        return true;
    }

    internal static bool HasValidNextMove(MonsterModel? monster)
    {
        return monster?.NextMove != null &&
               !string.IsNullOrEmpty(monster.NextMove.Id) &&
               !string.Equals(monster.NextMove.Id, "UNSET_MOVE", StringComparison.Ordinal);
    }

    internal static bool TryRollMonsterMoveSafely(MonsterModel monster, IEnumerable<Creature> targets)
    {
        try
        {
            monster.RollMove(targets);
            if (HasValidNextMove(monster))
            {
                return true;
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"[Lily Summon] {monster.Id.Entry} RollMove failed ({ex.GetType().Name}: {ex.Message}); falling back to state machine MoveState.");
        }

        if (monster.MoveStateMachine == null)
        {
            return false;
        }

        List<MoveState> candidates = monster.MoveStateMachine.States.Values
            .OfType<MoveState>()
            .Where(m => !string.Equals(m.Id, "UNSET_MOVE", StringComparison.Ordinal) &&
                        !string.Equals(m.Id, "DEAD", StringComparison.OrdinalIgnoreCase) &&
                        !string.Equals(m.Id, "DEAD_MOVE", StringComparison.OrdinalIgnoreCase))
            .OrderBy(m => m.Id, StringComparer.Ordinal)
            .ToList();
        if (candidates.Count == 0)
        {
            return false;
        }

        List<MoveState> preferred = candidates
            .Where(m => !string.Equals(m.Id, "SPAWNED_MOVE", StringComparison.OrdinalIgnoreCase) &&
                        !string.Equals(m.Id, "STUNNED", StringComparison.OrdinalIgnoreCase))
            .ToList();
        List<MoveState> pool = preferred.Count > 0 ? preferred : candidates;
        int idx = monster.RunRng?.MonsterAi != null
            ? monster.RunRng.MonsterAi.NextInt(0, pool.Count)
            : 0;
        monster.SetMoveImmediate(pool[idx], forceTransition: true);
        return HasValidNextMove(monster);
    }

    public static async Task PerformSummonedAllyMoveAndAdvanceAsync(Creature ally)
    {
        ICombatState? combatState = ally.CombatState;
        if (combatState == null || CombatManager.Instance.IsOverOrEnding || ally.IsDead || ally.Monster == null)
        {
            return;
        }
        if (combatState.HittableEnemies.Count == 0)
        {
            return;
        }

        if (!HasValidNextMove(ally.Monster))
        {
            TryRollMonsterMoveSafely(ally.Monster, combatState.HittableEnemies);
        }
        if (!HasValidNextMove(ally.Monster))
        {
            Log.Warn($"[Lily Summon] Ally {ally.Monster.Id.Entry} has no valid MoveState; skipping turn.");
            return;
        }

        await ally.Monster.PerformMove();
        IReadOnlyList<Creature> remainingEnemies = combatState.HittableEnemies;
        if (ally.IsAlive && remainingEnemies.Count > 0)
        {
            TryRollMonsterMoveSafely(ally.Monster, remainingEnemies);
            if (TestMode.IsOff && HasValidNextMove(ally.Monster))
            {
                NCreature? node = NCombatRoom.Instance?.GetCreatureNode(ally);
                if (node != null)
                {
                    await node.UpdateIntent(remainingEnemies);
                }
            }
        }
    }

    public static async Task ExecuteAlliedMonsterTurnsAsync(ICombatState combatState)
    {
        List<Creature> allies = combatState.Allies
            .Where(c => IsSummonedAllyOrSpawnedMinion(c) || IsPhantomAlly(c))
            .Where(c => c.IsAlive)
            .OrderBy(c => IsPhantomAlly(c) ? 1 : 0)
            .ToList();
        if (allies.Count == 0)
        {
            return;
        }

        foreach (Creature ally in allies)
        {
            if (CombatManager.Instance.IsOverOrEnding || ally.IsDead || ally.Monster == null)
            {
                continue;
            }
            if (combatState.HittableEnemies.Count == 0)
            {
                break;
            }

            await PerformSummonedAllyMoveAndAdvanceAsync(ally);
        }
    }

    public static async Task HandleSummonedAllyDiedAsync(LilyCapturedEnemyRelic relic)
    {
        if (relic.Owner == null || !relic.Owner.Relics.Contains(relic))
        {
            return;
        }
        Log.Info($"[Lily Summon] Summoned ally {relic.CapturedMonsterIdEntry} died in battle -> permanently removing Relic.");
        await RelicCmd.Remove(relic);
    }

    public static void SyncSurvivingAllyHp(LilyCapturedEnemyRelic relic, Creature ally)
    {
        if (ally.IsAlive && relic.Owner != null && relic.Owner.Relics.Contains(relic))
        {
            relic.UpdateStoredHp(ally.CurrentHp);
            Log.Info($"[Lily Summon] Updated surviving ally {relic.CapturedMonsterIdEntry} stored_hp -> {relic.StoredHp}/{relic.CapturedMaxHp}.");
        }
    }

    internal static MonsterModel? ResolveMonsterModel(string idEntry)
    {
        if (string.IsNullOrWhiteSpace(idEntry))
        {
            return null;
        }
        return ModelDb.Monsters.FirstOrDefault(m => string.Equals(m.Id.Entry, idEntry, StringComparison.OrdinalIgnoreCase))
            ?? ModelDb.GetByIdOrNull<MonsterModel>(new ModelId(ModelDb.GetCategory(typeof(MonsterModel)), idEntry.ToUpperInvariant()));
    }

    internal static void UpdateAllyVisualsOrientationAndIntent(Creature ally, IReadOnlyList<Creature> enemies)
    {
        try
        {
            NCreature? node = NCombatRoom.Instance?.GetCreatureNode(ally);
            if (node == null)
            {
                return;
            }
            // 原版敌人 Spine 默认朝左，作为玩家方友方时水平镜像朝右面向敌人
            if (node.Visuals != null)
            {
                Godot.Vector2 scale = node.Visuals.Scale;
                node.Visuals.Scale = new Godot.Vector2(-Math.Abs(scale.X), scale.Y);
            }
            TaskHelper.RunSafely(node.UpdateIntent(enemies));
        }
        catch (Exception ex)
        {
            Log.Debug($"[Lily Summon] Non-fatal visual setup warning: {ex.Message}");
        }
    }
}
