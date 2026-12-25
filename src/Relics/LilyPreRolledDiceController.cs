using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils;
using Lily.Core;
using Lily.Mechanics;
using Lily.Powers;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;

namespace Lily.Relics;

/// <summary>
/// 预掷骰队列隐藏控制器（对应 角色基础.md §9）：
/// - 单人与多人游戏中，全队始终共享同一个 10 颗 d20 滑动预览队列（由队伍中首位莉莉承载，索引 0 为最右侧下一掷）。
/// - 玩家回合开始掷满 10 颗，玩家与敌方回合共用，敌方回合结束时清空。
/// - 任何操作队列的行为均会触发操作者自身的「悄悄地靠近它」重击阈值减免。
/// </summary>
[Pool(typeof(LilyRelicPool))]
public sealed class LilyPreRolledDiceController : CustomRelicModel, ILilyHiddenRelic
{
    public const int QueueSize = 10;

    private List<int> _queue = new(QueueSize);
    private List<bool> _gateMarks = new(QueueSize);
    private int _activeRoundNumber = -1;
    private int _gateMarksRoundNumber = -1;

    public static event Action? GlobalQueueStateChanged;

    public override RelicRarity Rarity => RelicRarity.None;
    public override bool IsAllowedInShops => false;
    public override bool IsStackable => false;

    /// <summary>
    /// 索引 0 为队列最右侧（下一次优先消耗）；索引 Count-1 为队列最左侧。
    /// </summary>
    public IReadOnlyList<int> Queue => _queue;

    public IReadOnlyList<bool> GateMarks => _gateMarks;

    public bool IsGateMarkedAt(int index) => index >= 0 && index < _gateMarks.Count && _gateMarks[index];

    public int ActiveRoundNumber => _activeRoundNumber;

    private bool IsCanonicalHolder(ICombatState? combatState)
    {
        if (Owner == null || combatState == null)
        {
            return true;
        }
        return GetCanonicalHolder(combatState) == Owner;
    }

    public static Player? GetCanonicalHolder(ICombatState? combatState)
    {
        if (combatState == null || combatState.Players.Count == 0)
        {
            return null;
        }
        return combatState.Players.FirstOrDefault(p => p.Character is Lily.Core.Lily) ?? combatState.Players[0];
    }

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _queue = _queue.ToList();
        _gateMarks = _gateMarks.ToList();
    }

    public static LilyPreRolledDiceController GetOrAttach(Player player)
    {
        ArgumentNullException.ThrowIfNull(player);
        LilyPreRolledDiceController? existing = player.Relics.OfType<LilyPreRolledDiceController>().FirstOrDefault();
        if (existing != null)
        {
            return existing;
        }

        LilyPreRolledDiceController created = (LilyPreRolledDiceController)ModelDb.Relic<LilyPreRolledDiceController>().ToMutable();
        player.AddRelicInternal(created, index: -1, silent: true);
        return created;
    }

    /// <summary>
    /// 获取整场战斗全队共享的唯一预掷骰队列控制器（优先挂载在队伍首位莉莉身上）。
    /// </summary>
    public static LilyPreRolledDiceController? GetShared(ICombatState? combatState)
    {
        Player? holder = GetCanonicalHolder(combatState);
        if (holder == null)
        {
            return null;
        }
        return holder.Relics.OfType<LilyPreRolledDiceController>().FirstOrDefault();
    }

    public static LilyPreRolledDiceController? GetOrAttachShared(ICombatState? combatState)
    {
        Player? holder = GetCanonicalHolder(combatState);
        return holder == null ? null : GetOrAttach(holder);
    }

    // 兼容旧调用点：重定向至当前战斗共享队列。
    public static LilyPreRolledDiceController? GetFor(Player? player)
    {
        if (player == null)
        {
            return null;
        }
        ICombatState? combatState = player.Creature.CombatState;
        return combatState != null
            ? GetShared(combatState)
            : player.Relics.OfType<LilyPreRolledDiceController>().FirstOrDefault();
    }

    public static void EnsureAllAttached(ICombatState combatState)
    {
        if (!combatState.Players.Any(p => p.Character is Lily.Core.Lily))
        {
            return;
        }
        LilyPreRolledDiceController? shared = GetOrAttachShared(combatState);
        shared?.EnsureRoundInitialized(combatState);
    }

    internal static void NotifyStateChanged() => GlobalQueueStateChanged?.Invoke();

    public void EnsureRoundInitialized(ICombatState combatState)
    {
        AssertMutable();
        if (_activeRoundNumber == combatState.RoundNumber && _queue.Count == QueueSize)
        {
            return;
        }
        RollFreshQueue(combatState);
    }

    public void RollFreshQueue(ICombatState combatState)
    {
        AssertMutable();
        _queue.Clear();
        _gateMarks.Clear();
        _activeRoundNumber = combatState.RoundNumber;
        _gateMarksRoundNumber = -1;
        Rng rng = LilyDice.GetDeterministicRng(combatState.RunState);
        for (int i = 0; i < QueueSize; i++)
        {
            _queue.Add(rng.NextInt(1, 21));
            _gateMarks.Add(false);
        }
        RefreshGateOfHeartMarks(combatState, rng);
        Log.Debug($"[Lily Queue] Round {_activeRoundNumber} shared queue (R->L): [{string.Join(",", _queue)}] marks=[{string.Join(",", Enumerable.Range(0, _gateMarks.Count).Where(i => _gateMarks[i]))}]");
        NotifyStateChanged();
    }

    public void RefreshGateOfHeartMarks(ICombatState combatState, Rng? rngOverride = null)
    {
        AssertMutable();
        EnsureMarksAligned();
        if (_queue.Count == 0)
        {
            return;
        }
        int gateHolderCount = combatState.Players.Count(p =>
            p.Creature.IsAlive && p.Relics.OfType<GateOfHeart>().Any());
        if (gateHolderCount <= 0)
        {
            return;
        }
        for (int i = 0; i < _gateMarks.Count; i++)
        {
            _gateMarks[i] = false;
        }
        Rng rng = rngOverride ?? LilyDice.GetDeterministicRng(combatState.RunState);
        List<int> candidates = Enumerable.Range(0, _queue.Count).ToList();
        int markCount = Math.Min(3, candidates.Count);
        for (int m = 0; m < markCount; m++)
        {
            int pick = rng.NextInt(0, candidates.Count);
            int slot = candidates[pick];
            candidates.RemoveAt(pick);
            _gateMarks[slot] = true;
        }
        _gateMarksRoundNumber = combatState.RoundNumber;
        foreach (Player p in combatState.Players)
        {
            foreach (GateOfHeart g in p.Relics.OfType<GateOfHeart>())
            {
                g.Flash();
            }
        }
        NotifyStateChanged();
    }

    private void EnsureMarksAligned()
    {
        while (_gateMarks.Count < _queue.Count) _gateMarks.Add(false);
        if (_gateMarks.Count > _queue.Count) _gateMarks.RemoveRange(_queue.Count, _gateMarks.Count - _queue.Count);
    }

    public void ClearQueue()
    {
        AssertMutable();
        if (_queue.Count == 0)
        {
            return;
        }
        _queue.Clear();
        _gateMarks.Clear();
        _gateMarksRoundNumber = -1;
        NotifyStateChanged();
    }

    public override Task BeforeCombatStart()
    {
        _queue.Clear();
        _gateMarks.Clear();
        _activeRoundNumber = -1;
        _gateMarksRoundNumber = -1;
        if (IsCanonicalHolder(Owner?.Creature.CombatState))
        {
            NotifyStateChanged();
        }
        return Task.CompletedTask;
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == CombatSide.Player && IsCanonicalHolder(combatState))
        {
            if (CombatManager.Instance.PlayersTakingExtraTurn.Count == 0 ||
                _activeRoundNumber != combatState.RoundNumber ||
                _queue.Count == 0)
            {
                EnsureRoundInitialized(combatState);
            }
            else
            {
                // 额外回合沿用同一队列，但仍重新标记 3 颗「心之门」骰子。
                RefreshGateOfHeartMarks(combatState);
            }
        }
        return Task.CompletedTask;
    }

    public override Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Enemy && IsCanonicalHolder(Owner?.Creature.CombatState))
        {
            ClearQueue();
        }
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _queue.Clear();
        _gateMarks.Clear();
        _activeRoundNumber = -1;
        _gateMarksRoundNumber = -1;
        NotifyStateChanged();
        return Task.CompletedTask;
    }

    /// <summary>
    /// 从共享队列最右侧连续消耗 count 颗骰子（无上限）。若 count > 10，消耗全部可见骰后继续从同一确定性 RNG 补掷并重填 10 颗。
    /// </summary>
    public int[] ConsumeDice(int count, Rng rng, ICombatState? combatState) =>
        ConsumeDice(count, rng, combatState, out _);

    public int[] ConsumeDice(int count, Rng rng, ICombatState? combatState, out bool anyGateMarked)
    {
        AssertMutable();
        count = Math.Max(1, count);
        if (combatState != null && _queue.Count == 0)
        {
            EnsureRoundInitialized(combatState);
        }
        EnsureMarksAligned();

        anyGateMarked = false;
        int[] taken = new int[count];
        if (count <= _queue.Count)
        {
            for (int i = 0; i < count; i++)
            {
                taken[i] = _queue[i];
                anyGateMarked |= _gateMarks[i];
            }
            _queue.RemoveRange(0, count);
            _gateMarks.RemoveRange(0, count);
            for (int i = 0; i < count; i++)
            {
                _queue.Add(rng.NextInt(1, 21));
                _gateMarks.Add(false);
            }
        }
        else
        {
            int visible = _queue.Count;
            for (int i = 0; i < visible; i++)
            {
                taken[i] = _queue[i];
                anyGateMarked |= _gateMarks[i];
            }
            for (int i = visible; i < count; i++)
            {
                taken[i] = rng.NextInt(1, 21);
            }
            _queue.Clear();
            _gateMarks.Clear();
            for (int i = 0; i < QueueSize; i++)
            {
                _queue.Add(rng.NextInt(1, 21));
                _gateMarks.Add(false);
            }
        }

        NotifyStateChanged();
        return taken;
    }

    public async Task<int[]> ConsumeRightmostAsManipulationAsync(
        PlayerChoiceContext choiceContext,
        int count,
        Rng rng,
        Creature? actor = null)
    {
        AssertMutable();
        int actual = Math.Clamp(count, 0, _queue.Count);
        if (actual <= 0)
        {
            return Array.Empty<int>();
        }
        int[] taken = ConsumeDice(actual, rng, actor?.CombatState ?? Owner?.Creature.CombatState);
        await NotifyQueueManipulatedAsync(choiceContext, actor);
        return taken;
    }

    public async Task<int[]> DiscardRightmostAsync(PlayerChoiceContext choiceContext, int count, Rng rng, Creature? actor = null)
    {
        AssertMutable();
        EnsureMarksAligned();
        int actual = Math.Clamp(count, 0, _queue.Count);
        if (actual <= 0)
        {
            return Array.Empty<int>();
        }
        int[] discarded = _queue.Take(actual).ToArray();
        _queue.RemoveRange(0, actual);
        _gateMarks.RemoveRange(0, actual);
        for (int i = 0; i < actual; i++)
        {
            _queue.Add(rng.NextInt(1, 21));
            _gateMarks.Add(false);
        }
        NotifyStateChanged();
        await NotifyQueueManipulatedAsync(choiceContext, actor);
        return discarded;
    }

    public Task<int?> MoveRightmostToLeftmostAsync(PlayerChoiceContext choiceContext, Creature? actor = null) =>
        _queue.Count == 0
            ? Task.FromResult<int?>(null)
            : MoveDieToAsync(choiceContext, 0, _queue.Count - 1, actor);

    public async Task<int?> MoveDieToAsync(PlayerChoiceContext choiceContext, int fromIndex, int toIndex, Creature? actor = null)
    {
        AssertMutable();
        EnsureMarksAligned();
        if (_queue.Count == 0 || fromIndex < 0 || fromIndex >= _queue.Count)
        {
            return null;
        }
        toIndex = Math.Clamp(toIndex, 0, _queue.Count - 1);
        int die = _queue[fromIndex];
        bool mark = _gateMarks[fromIndex];
        _queue.RemoveAt(fromIndex);
        _gateMarks.RemoveAt(fromIndex);
        _queue.Insert(toIndex, die);
        _gateMarks.Insert(toIndex, mark);
        NotifyStateChanged();
        await NotifyQueueManipulatedAsync(choiceContext, actor);
        return die;
    }

    public async Task<bool> InvertDieAtAsync(PlayerChoiceContext choiceContext, int index, Creature? actor = null)
    {
        AssertMutable();
        if (index < 0 || index >= _queue.Count)
        {
            return false;
        }
        if (_queue[index] != LilyDice.WildZeroDie)
        {
            _queue[index] = 21 - _queue[index];
        }
        NotifyStateChanged();
        await NotifyQueueManipulatedAsync(choiceContext, actor);
        return true;
    }

    public async Task<bool> SwapDiceAsync(PlayerChoiceContext choiceContext, int indexA, int indexB, Creature? actor = null)
    {
        AssertMutable();
        EnsureMarksAligned();
        if (indexA < 0 || indexA >= _queue.Count || indexB < 0 || indexB >= _queue.Count || indexA == indexB)
        {
            return false;
        }
        (_queue[indexA], _queue[indexB]) = (_queue[indexB], _queue[indexA]);
        (_gateMarks[indexA], _gateMarks[indexB]) = (_gateMarks[indexB], _gateMarks[indexA]);
        NotifyStateChanged();
        await NotifyQueueManipulatedAsync(choiceContext, actor);
        return true;
    }

    public async Task<bool> ModifyDieValueAsync(
        PlayerChoiceContext choiceContext,
        int index,
        int delta,
        int maxCap = 20,
        bool preserveExisting20 = false,
        Creature? actor = null)
    {
        AssertMutable();
        if (index < 0 || index >= _queue.Count)
        {
            return false;
        }
        _queue[index] = LilyDice.ApplyDieDelta(_queue[index], delta, maxCap, preserveExisting20);
        NotifyStateChanged();
        await NotifyQueueManipulatedAsync(choiceContext, actor);
        return true;
    }

    /// <summary>
    /// 将最右侧 sortCount 颗骰子按点数从左到右升序排列（最右侧 index=0 为最大，黄金零骰 0 按最高 21 排序），
    /// 并可选地令重排后的最右侧 boostCount 颗骰子点数增加 boostDelta。
    /// </summary>
    public async Task<bool> SortRightmostAndBoostAsync(
        PlayerChoiceContext choiceContext,
        int sortCount,
        int boostCount = 0,
        int boostDelta = 0,
        int boostMaxCap = 19,
        bool preserveExisting20 = true,
        Creature? actor = null)
    {
        AssertMutable();
        EnsureMarksAligned();
        int actual = Math.Clamp(sortCount, 0, _queue.Count);
        if (actual <= 0)
        {
            return false;
        }

        List<(int Value, bool Mark)> slice = new(actual);
        for (int i = 0; i < actual; i++)
        {
            slice.Add((_queue[i], _gateMarks[i]));
        }
        // 从右（index 0）到左（index actual-1）降序 => 界面从左到右升序排列。
        slice.Sort((a, b) =>
        {
            int ka = a.Value == LilyDice.WildZeroDie ? 21 : a.Value;
            int kb = b.Value == LilyDice.WildZeroDie ? 21 : b.Value;
            return kb.CompareTo(ka);
        });
        for (int i = 0; i < actual; i++)
        {
            int val = slice[i].Value;
            if (boostDelta != 0 && i < boostCount)
            {
                val = LilyDice.ApplyDieDelta(val, boostDelta, boostMaxCap, preserveExisting20);
            }
            _queue[i] = val;
            _gateMarks[i] = slice[i].Mark;
        }

        NotifyStateChanged();
        await NotifyQueueManipulatedAsync(choiceContext, actor);
        return true;
    }

    public async Task<int> SetRightmostToZeroAsync(PlayerChoiceContext choiceContext, int count, Creature? actor = null)
    {
        AssertMutable();
        int actual = Math.Clamp(count, 0, _queue.Count);
        if (actual <= 0)
        {
            return 0;
        }
        for (int i = 0; i < actual; i++)
        {
            _queue[i] = LilyDice.WildZeroDie;
        }
        NotifyStateChanged();
        await NotifyQueueManipulatedAsync(choiceContext, actor);
        return actual;
    }

    /// <summary>
    /// 供「偷袭」把本次攻击检定未选中的最低点数骰子放回队列最右侧（index 0）或最左侧（index Count）。
    /// </summary>
    public async Task PutBackDieAsync(PlayerChoiceContext choiceContext, int rawValue, bool toRightmost, Creature? actor = null)
    {
        AssertMutable();
        EnsureMarksAligned();
        if (toRightmost)
        {
            _queue.Insert(0, rawValue);
            _gateMarks.Insert(0, false);
            if (_queue.Count > QueueSize)
            {
                _queue.RemoveAt(_queue.Count - 1);
                _gateMarks.RemoveAt(_gateMarks.Count - 1);
            }
        }
        else
        {
            if (_queue.Count >= QueueSize)
            {
                _queue[_queue.Count - 1] = rawValue;
                _gateMarks[_gateMarks.Count - 1] = false;
            }
            else
            {
                _queue.Add(rawValue);
                _gateMarks.Add(false);
            }
        }
        NotifyStateChanged();
        await NotifyQueueManipulatedAsync(choiceContext, actor);
    }

    internal bool SwapWithPortentSlot(int queueIndex, LilyPortentDieSlot traySlot, Creature? actor = null)
    {
        AssertMutable();
        EnsureMarksAligned();
        if (queueIndex < 0 || queueIndex >= _queue.Count)
        {
            return false;
        }
        int fromQueue = _queue[queueIndex];
        bool markFromQueue = _gateMarks[queueIndex];
        _queue[queueIndex] = traySlot.Value;
        _gateMarks[queueIndex] = traySlot.IsGateMarked;
        traySlot.Value = fromQueue;
        traySlot.IsGateMarked = markFromQueue;
        NotifyStateChanged();
        LilyBottledPortentPower.NotifyStateChanged();
        TaskHelper.RunSafely(NotifyQueueManipulatedAsync(new BlockingPlayerChoiceContext(), actor));
        return true;
    }

    private async Task NotifyQueueManipulatedAsync(PlayerChoiceContext choiceContext, Creature? actor)
    {
        Creature? resolved = actor ?? Owner?.Creature;
        if (resolved == null || resolved.IsDead || CombatManager.Instance.IsOverOrEnding)
        {
            return;
        }
        LilyCreepCloserPower? creep = resolved.GetPower<LilyCreepCloserPower>();
        if (creep != null)
        {
            await creep.OnQueueManipulatedAsync(choiceContext);
        }
        LilyWhiteBloomInRuinsPower? bloom = resolved.GetPower<LilyWhiteBloomInRuinsPower>();
        if (bloom != null)
        {
            await bloom.OnQueueManipulatedAsync(choiceContext);
        }
    }
}
