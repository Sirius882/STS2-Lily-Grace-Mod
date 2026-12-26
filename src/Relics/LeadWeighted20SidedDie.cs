using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils;
using Lily.Cards;
using Lily.Core;
using Lily.Mechanics;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace Lily.Relics;

/// <summary>
/// 联机同步灌铅二十面骰（+3 / -3）调整预掷骰队列的消息。
/// </summary>
public sealed class LilyLeadDieModifyNetMessage : ICustomMessage
{
    public ulong PlayerNetId { get; set; }
    public int RoundNumber { get; set; }
    public int QueueIndex { get; set; }
    public int Delta { get; set; }
    public int ExpectedValue { get; set; }

    public bool ShouldBroadcast => true;
    public bool ShouldBuffer => true;
    public NetTransferMode Mode => NetTransferMode.Reliable;
    public LogLevel LogLevel => LogLevel.Debug;

    public void Serialize(PacketWriter writer)
    {
        writer.WriteULong(PlayerNetId);
        writer.WriteInt(RoundNumber);
        writer.WriteInt(QueueIndex);
        writer.WriteInt(Delta);
        writer.WriteInt(ExpectedValue);
    }

    public void Deserialize(PacketReader reader)
    {
        PlayerNetId = reader.ReadULong();
        RoundNumber = reader.ReadInt();
        QueueIndex = reader.ReadInt();
        Delta = reader.ReadInt();
        ExpectedValue = reader.ReadInt();
    }

    public void HandleMessage(ulong senderId)
    {
        if (senderId != PlayerNetId && senderId != 1UL)
        {
            return;
        }
        RunState? state = RunManager.Instance?.DebugOnlyGetState();
        Player? player = state?.Players.FirstOrDefault(p => p.NetId == PlayerNetId);
        LeadWeighted20SidedDie? relic = player?.Relics.OfType<LeadWeighted20SidedDie>().FirstOrDefault();
        if (relic != null && player != null)
        {
            TaskHelper.RunSafely(relic.ApplyDieAdjustmentAsync(player, QueueIndex, Delta, RoundNumber, ExpectedValue));
        }
    }
}

/// <summary>
/// 灌铅二十面骰（普通遗物）：
/// 每回合限 1 次，右键点击本遗物并点选队列中任意 1 颗骰子，使其点数 +3 或 -3（不超过 1～20）。
/// </summary>
[Pool(typeof(LilyRelicPool))]
public sealed class LeadWeighted20SidedDie : CustomRelicModel, ILilyRightClickRelic
{
    private bool _usedThisTurn;
    private bool _choosingDelta;

    public static LeadWeighted20SidedDie? ActiveTargetingRelic { get; private set; }
    public static event Action? TargetingStateChanged;

    public override RelicRarity Rarity => RelicRarity.Common;

    public static void ClearActiveTargeting()
    {
        if (ActiveTargetingRelic == null)
        {
            return;
        }
        LeadWeighted20SidedDie prev = ActiveTargetingRelic;
        ActiveTargetingRelic = null;
        if (prev.IsMutable && !prev._usedThisTurn)
        {
            prev.Status = RelicStatus.Normal;
        }
        TargetingStateChanged?.Invoke();
    }

    public override Task BeforeCombatStart()
    {
        ResetCharge();
        return Task.CompletedTask;
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == CombatSide.Player)
        {
            ResetCharge();
        }
        return Task.CompletedTask;
    }

    public override Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Player && ReferenceEquals(ActiveTargetingRelic, this))
        {
            ClearActiveTargeting();
        }
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        ResetCharge();
        return Task.CompletedTask;
    }

    public bool CanRightClickTrigger(Player owner)
    {
        if (!IsMutable || _usedThisTurn || _choosingDelta || Owner != owner)
        {
            return false;
        }
        if (!CombatManager.Instance.IsInProgress ||
            CombatManager.Instance.IsOverOrEnding ||
            CombatManager.Instance.IsEnemyTurnStarted ||
            CombatManager.Instance.EndingPlayerTurnPhaseOne ||
            CombatManager.Instance.EndingPlayerTurnPhaseTwo ||
            RunManager.Instance?.ActionExecutor.IsRunning == true ||
            !owner.Creature.IsAlive ||
            owner.Creature.CombatState?.CurrentSide != CombatSide.Player)
        {
            return false;
        }
        LilyPreRolledDiceController? queue = LilyPreRolledDiceController.GetFor(owner);
        return queue != null && queue.Queue.Any(v => v != LilyDice.WildZeroDie);
    }

    public void ExecuteRightClick(Player owner)
    {
        if (!LocalContext.IsMe(owner))
        {
            return;
        }
        if (ReferenceEquals(ActiveTargetingRelic, this))
        {
            ClearActiveTargeting();
            return;
        }
        if (!CanRightClickTrigger(owner))
        {
            return;
        }
        ClearActiveTargeting();
        ActiveTargetingRelic = this;
        Status = RelicStatus.Active;
        Flash();
        TargetingStateChanged?.Invoke();
    }

    public void OnQueueDieClickedLocal(Player owner, int queueIndex)
    {
        if (!LocalContext.IsMe(owner) || !ReferenceEquals(ActiveTargetingRelic, this) || !CanRightClickTrigger(owner))
        {
            return;
        }
        LilyPreRolledDiceController? queue = LilyPreRolledDiceController.GetFor(owner);
        if (queue == null || queueIndex < 0 || queueIndex >= queue.Queue.Count)
        {
            return;
        }
        int currentVal = queue.Queue[queueIndex];
        if (currentVal == LilyDice.WildZeroDie)
        {
            return;
        }
        TaskHelper.RunSafely(PromptDeltaChoiceAsync(owner, queue, queueIndex, currentVal, queue.ActiveRoundNumber));
    }

    private async Task PromptDeltaChoiceAsync(
        Player owner,
        LilyPreRolledDiceController queue,
        int queueIndex,
        int currentVal,
        int roundNumber)
    {
        _choosingDelta = true;
        try
        {
            List<CardModel> choices = new(2);
            foreach (int delta in new[] { 3, -3 })
            {
                int nextVal = Math.Clamp(currentVal + delta, 1, 20);
                if (nextVal == currentVal)
                {
                    continue;
                }
                LilyLeadDieDeltaChoiceToken opt = (LilyLeadDieDeltaChoiceToken)ModelDb.Card<LilyLeadDieDeltaChoiceToken>().ToMutable();
                opt.Owner = owner;
                opt.Configure(currentVal, nextVal, delta);
                choices.Add(opt);
            }
            if (choices.Count == 0)
            {
                ClearActiveTargeting();
                return;
            }

            BlockingPlayerChoiceContext ctx = new();
            CardModel? picked = await CardSelectCmd.FromChooseACardScreen(ctx, choices, owner, canSkip: true);
            if (picked is not LilyLeadDieDeltaChoiceToken selected)
            {
                ClearActiveTargeting();
                return;
            }

            ClearActiveTargeting();
            if (RunManager.Instance != null &&
                !RunManager.Instance.IsSingleplayerOrFakeMultiplayer &&
                RunManager.Instance.NetService != null)
            {
                CustomMessageWrapper.Send(new LilyLeadDieModifyNetMessage
                {
                    PlayerNetId = owner.NetId,
                    RoundNumber = roundNumber,
                    QueueIndex = queueIndex,
                    Delta = selected.Delta,
                    ExpectedValue = currentVal
                }, RunManager.Instance.NetService);
            }

            await ApplyDieAdjustmentAsync(owner, queueIndex, selected.Delta, roundNumber, currentVal);
        }
        finally
        {
            _choosingDelta = false;
        }
    }

    public void CommitAdjustmentLocalAndNet(
        Player owner,
        int queueIndex,
        int delta,
        int roundNumber,
        int expectedValue)
    {
        if (RunManager.Instance != null &&
            !RunManager.Instance.IsSingleplayerOrFakeMultiplayer &&
            RunManager.Instance.NetService != null)
        {
            CustomMessageWrapper.Send(new LilyLeadDieModifyNetMessage
            {
                PlayerNetId = owner.NetId,
                RoundNumber = roundNumber,
                QueueIndex = queueIndex,
                Delta = delta,
                ExpectedValue = expectedValue
            }, RunManager.Instance.NetService);
        }

        TaskHelper.RunSafely(ApplyDieAdjustmentAsync(owner, queueIndex, delta, roundNumber, expectedValue));
    }

    internal async Task ApplyDieAdjustmentAsync(
        Player owner,
        int queueIndex,
        int delta,
        int roundNumber,
        int expectedValue)
    {
        if (!IsMutable || _usedThisTurn || Owner != owner || (delta != 3 && delta != -3))
        {
            return;
        }
        LilyPreRolledDiceController? queue = LilyPreRolledDiceController.GetFor(owner);
        if (queue == null || queue.ActiveRoundNumber != roundNumber || queueIndex < 0 || queueIndex >= queue.Queue.Count)
        {
            return;
        }
        if (queue.Queue[queueIndex] != expectedValue || expectedValue == LilyDice.WildZeroDie)
        {
            return;
        }

        _usedThisTurn = true;
        Status = RelicStatus.Disabled;
        Flash();
        await queue.ModifyDieValueAsync(new BlockingPlayerChoiceContext(), queueIndex, delta, maxCap: 20, preserveExisting20: false, actor: owner.Creature);
    }

    private void ResetCharge()
    {
        if (ReferenceEquals(ActiveTargetingRelic, this))
        {
            ActiveTargetingRelic = null;
            TargetingStateChanged?.Invoke();
        }
        _usedThisTurn = false;
        _choosingDelta = false;
        Status = RelicStatus.Normal;
    }
}

/// <summary>
/// 灌铅二十面骰 +3 / -3 选择用 Token 牌（不进入图鉴/奖励池）。
/// </summary>
public sealed class LilyLeadDieDeltaChoiceToken : LilyChoiceTokenCard
{
    public int Delta { get; private set; }
    public int OldValue { get; private set; }
    public int NewValue { get; private set; }

    public override string PortraitPath =>
        "res://lily/images/packed/card_portraits/lily/LilyBottledPortent.webp";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("OldValue", 1),
            new IntVar("NewValue", 4),
            new StringVar("DeltaText", "+3")
        };

    public override string Title
    {
        get
        {
            if (IsCanonical)
            {
                return base.Title;
            }
            string sign = Delta >= 0 ? $"+{Delta}" : Delta.ToString();
            string? lang = LocManager.Instance?.Language;
            if (string.Equals(lang, "zhs", StringComparison.OrdinalIgnoreCase))
            {
                return $"{sign}（{OldValue} → {NewValue}）";
            }
            return $"{sign} ({OldValue} → {NewValue})";
        }
    }

    public void Configure(int oldValue, int newValue, int delta)
    {
        AssertMutable();
        OldValue = oldValue;
        NewValue = newValue;
        Delta = delta;
        DynamicVars["OldValue"].BaseValue = oldValue;
        DynamicVars["NewValue"].BaseValue = newValue;
        ((StringVar)DynamicVars["DeltaText"]).StringValue = delta >= 0 ? $"+{delta}" : delta.ToString();
    }
}
