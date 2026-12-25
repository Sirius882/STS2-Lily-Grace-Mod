using System.Linq;
using BaseLib.Abstracts;
using Lily.Powers;
using Lily.Relics;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;
using MegaCrit.Sts2.Core.Runs;

namespace Lily.Mechanics;

/// <summary>
/// 联机同步瓶中预言（Bottled Portent）托盘与预掷骰队列之间的骰面交换消息。
/// 允许在任意时机（包括敌方回合攻击间隙）即时同步交换，且被换出的队列骰会回到原托盘槽位。
/// </summary>
public sealed class LilyPortentSwapNetMessage : ICustomMessage
{
    public ulong PlayerNetId { get; set; }
    public int RoundNumber { get; set; }
    public int TrayIndex { get; set; }
    public int QueueIndex { get; set; }
    public int ExpectedTrayValue { get; set; }
    public int ExpectedQueueValue { get; set; }

    public bool ShouldBroadcast => true;
    public bool ShouldBuffer => true;
    public NetTransferMode Mode => NetTransferMode.Reliable;
    public LogLevel LogLevel => LogLevel.Debug;

    public void Serialize(PacketWriter writer)
    {
        writer.WriteULong(PlayerNetId);
        writer.WriteInt(RoundNumber);
        writer.WriteInt(TrayIndex);
        writer.WriteInt(QueueIndex);
        writer.WriteInt(ExpectedTrayValue);
        writer.WriteInt(ExpectedQueueValue);
    }

    public void Deserialize(PacketReader reader)
    {
        PlayerNetId = reader.ReadULong();
        RoundNumber = reader.ReadInt();
        TrayIndex = reader.ReadInt();
        QueueIndex = reader.ReadInt();
        ExpectedTrayValue = reader.ReadInt();
        ExpectedQueueValue = reader.ReadInt();
    }

    public void HandleMessage(ulong senderId)
    {
        if (senderId != PlayerNetId && senderId != 1UL)
        {
            return;
        }
        RunState? state = RunManager.Instance?.DebugOnlyGetState();
        Player? player = state?.Players.FirstOrDefault(p => p.NetId == PlayerNetId);
        LilyBottledPortentPower? power = player?.Creature.GetPower<LilyBottledPortentPower>();
        if (power != null)
        {
            power.TrySwapWithQueue(TrayIndex, QueueIndex, RoundNumber, ExpectedTrayValue, ExpectedQueueValue);
        }
    }
}

public static class LilyPortentSystem
{
    public static bool TryRequestSwap(Player? owner, LilyBottledPortentPower power, int trayIndex, int queueIndex)
    {
        if (owner == null || !LocalContext.IsMe(owner))
        {
            return false;
        }
        if (CombatManager.Instance.IsOverOrEnding || !power.CanSwapSlot(trayIndex))
        {
            return false;
        }
        LilyPreRolledDiceController? queue = LilyPreRolledDiceController.GetFor(owner);
        if (queue == null || queueIndex < 0 || queueIndex >= queue.Queue.Count)
        {
            return false;
        }

        int roundNumber = power.ActiveRoundNumber;
        int trayValue = power.Slots[trayIndex].Value;
        int queueValue = queue.Queue[queueIndex];

        if (!power.TrySwapWithQueue(trayIndex, queueIndex, roundNumber, trayValue, queueValue))
        {
            return false;
        }

        if (RunManager.Instance != null &&
            !RunManager.Instance.IsSingleplayerOrFakeMultiplayer &&
            RunManager.Instance.NetService != null)
        {
            CustomMessageWrapper.Send(new LilyPortentSwapNetMessage
            {
                PlayerNetId = owner.NetId,
                RoundNumber = roundNumber,
                TrayIndex = trayIndex,
                QueueIndex = queueIndex,
                ExpectedTrayValue = trayValue,
                ExpectedQueueValue = queueValue
            }, RunManager.Instance.NetService);
        }

        return true;
    }
}
