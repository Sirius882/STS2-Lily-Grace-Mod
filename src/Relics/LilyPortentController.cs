using System;
using System.Collections.Generic;
using System.Linq;
using Lily.Mechanics;
using Lily.Powers;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;

namespace Lily.Relics;

/// <summary>
/// 瓶中预言（Bottled Portent）战斗内隐藏控制器（适配预掷骰队列）：
/// - 每轮开始清空上一轮托盘，普通层掷 2 颗 d20、升级层掷 3 颗 d20（不再提供固定 1 和 20）。
/// - 可随时与 10 颗预掷骰队列中任意槽位交换骰面，被换出的队列骰存回该托盘槽位，本轮内可反复交换；每回合最多交换 2（升级 3）次（多层叠加）。
/// </summary>
public sealed class LilyPortentController : RelicModel
{
    public override RelicRarity Rarity => RelicRarity.None;
    public override bool IsAllowedInShops => false;
    private LilyBottledPortentPower? _display;

    internal void Bind(LilyBottledPortentPower display)
    {
        _display = display;
        Owner = display.Owner.Player!;
    }

    private List<LilyPortentDieSlot> _slots = new();
    private int _normalStacks;
    private int _upgradedStacks;
    private int _activeRoundNumber = -1;
    private int _swapsUsedThisTurn;

    public IReadOnlyList<LilyPortentDieSlot> Slots => _slots;
    public int ActiveRoundNumber => _activeRoundNumber;
    public int MaxSwapsPerTurn => _normalStacks * 2 + _upgradedStacks * 3;
    public int SwapsUsedThisTurn => _swapsUsedThisTurn;
    public int RemainingSwapsThisTurn => Math.Max(0, MaxSwapsPerTurn - _swapsUsedThisTurn);

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _slots = _slots.Select(s => new LilyPortentDieSlot
        {
            Value = s.Value,
            IsFixed = s.IsFixed,
            Used = s.Used,
            IsGateMarked = s.IsGateMarked
        }).ToList();
    }

    public void AddPlayStack(bool isUpgraded)
    {
        AssertMutable();
        if (isUpgraded)
        {
            _upgradedStacks++;
        }
        else
        {
            _normalStacks++;
        }
        LilyBottledPortentPower.NotifyStateChanged();
    }

    public void ResetTurnSwaps()
    {
        AssertMutable();
        _swapsUsedThisTurn = 0;
        LilyBottledPortentPower.NotifyStateChanged();
    }

    public void RollRoundDice(ICombatState combatState)
    {
        AssertMutable();
        _slots.Clear();
        _activeRoundNumber = combatState.RoundNumber;

        Rng rng = LilyDice.GetDeterministicRng(combatState.RunState);
        int diceCount = _normalStacks * 2 + _upgradedStacks * 3;
        for (int i = 0; i < diceCount; i++)
        {
            _slots.Add(new LilyPortentDieSlot { Value = rng.NextInt(1, 21), IsFixed = false, Used = false });
        }

        if (_slots.Count > 0)
        {
            _display?.TriggerFlash();
        }
        LilyBottledPortentPower.NotifyStateChanged();
    }

    public bool CanSwapSlot(int trayIndex)
    {
        return IsMutable &&
               Owner?.Creature.IsAlive == true &&
               !CombatManager.Instance.IsOverOrEnding &&
               RemainingSwapsThisTurn > 0 &&
               trayIndex >= 0 &&
               trayIndex < _slots.Count;
    }

    public bool TrySwapWithQueue(
        int trayIndex,
        int queueIndex,
        int roundNumber,
        int? expectedTrayValue = null,
        int? expectedQueueValue = null)
    {
        AssertMutable();
        if (roundNumber != _activeRoundNumber || !CanSwapSlot(trayIndex) || Owner == null)
        {
            return false;
        }
        LilyPreRolledDiceController? queue = LilyPreRolledDiceController.GetShared(Owner.Creature.CombatState);
        if (queue == null || queue.ActiveRoundNumber != roundNumber || queueIndex < 0 || queueIndex >= queue.Queue.Count)
        {
            return false;
        }
        LilyPortentDieSlot traySlot = _slots[trayIndex];
        if (expectedTrayValue.HasValue && traySlot.Value != expectedTrayValue.Value)
        {
            return false;
        }
        if (expectedQueueValue.HasValue && queue.Queue[queueIndex] != expectedQueueValue.Value)
        {
            return false;
        }
        if (!queue.SwapWithPortentSlot(queueIndex, traySlot, Owner.Creature))
        {
            return false;
        }
        _swapsUsedThisTurn++;
        _display?.TriggerFlash();
        LilyBottledPortentPower.NotifyStateChanged();
        return true;
    }

    internal void ClearDiceAndHook()
    {
        _slots.Clear();
        _activeRoundNumber = -1;
        _swapsUsedThisTurn = 0;
        LilyBottledPortentPower.NotifyStateChanged();
    }
}
