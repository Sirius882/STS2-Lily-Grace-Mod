using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils;
using Lily.Core;
using Lily.Mechanics;
using Lily.Powers;
using Lily.Visuals;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace Lily.Relics;

public enum LilyVeilUpgradeOption
{
    Ac = 0,
    SkillDc = 1,
    Attack = 2,
    CritThreshold = 3,
    BaseAdv = 4
}

/// <summary>
/// 联机同步白色/黑色头纱强化选择消息。
/// 通过单调递增的 ChoiceSequence 校验避免重复应用或乱序，并在战斗动作执行完毕后确定性落地。
/// </summary>
public sealed class LilyVeilChoiceNetMessage : ICustomMessage
{
    public ulong PlayerNetId { get; set; }
    public bool IsBossChoice { get; set; }
    public int Option { get; set; }
    public int ExpectedSequence { get; set; }
    public int ExpectedPoints { get; set; }
    public int ExpectedPendingBoss { get; set; }
    public int ExpectedCritPicks { get; set; }

    public bool ShouldBroadcast => true;
    public bool ShouldBuffer => true;
    public NetTransferMode Mode => NetTransferMode.Reliable;
    public LogLevel LogLevel => LogLevel.Debug;

    public void Serialize(PacketWriter writer)
    {
        writer.WriteULong(PlayerNetId);
        writer.WriteBool(IsBossChoice);
        writer.WriteInt(Option);
        writer.WriteInt(ExpectedSequence);
        writer.WriteInt(ExpectedPoints);
        writer.WriteInt(ExpectedPendingBoss);
        writer.WriteInt(ExpectedCritPicks);
    }

    public void Deserialize(PacketReader reader)
    {
        PlayerNetId = reader.ReadULong();
        IsBossChoice = reader.ReadBool();
        Option = reader.ReadInt();
        ExpectedSequence = reader.ReadInt();
        ExpectedPoints = reader.ReadInt();
        ExpectedPendingBoss = reader.ReadInt();
        ExpectedCritPicks = reader.ReadInt();
    }

    public void HandleMessage(ulong senderId)
    {
        // Reject spoofed peer messages unless sent by the owning player (or relayed by Host NetId 1)
        if (senderId != PlayerNetId && senderId != 1UL)
        {
            return;
        }
        TaskHelper.RunSafely(ApplyRemoteAsync(this));
    }

    private static async Task ApplyRemoteAsync(LilyVeilChoiceNetMessage msg)
    {
        int spins = 0;
        while (RunManager.Instance?.ActionExecutor.IsRunning == true && spins < 180)
        {
            spins++;
            await Task.Delay(16);
        }

        RunState? state = RunManager.Instance?.DebugOnlyGetState();
        Player? player = state?.Players.FirstOrDefault(p => p.NetId == msg.PlayerNetId);
        if (player == null)
        {
            return;
        }

        LilyVeilBase? veil = LilyVeilBase.GetFor(player);
        if (veil == null)
        {
            return;
        }

        if (!Enum.IsDefined(typeof(LilyVeilUpgradeOption), msg.Option))
        {
            return;
        }

        veil.TryApplyRemoteChoice(
            msg.IsBossChoice,
            (LilyVeilUpgradeOption)msg.Option,
            msg.ExpectedSequence,
            msg.ExpectedPoints,
            msg.ExpectedPendingBoss,
            msg.ExpectedCritPicks);
    }
}

internal static class VeilRelicHelpers
{
    internal static IEnumerable<IHoverTip> BuildCharismaTips()
    {
        LocString title = new("static_hover_tips", "LILY-CHARISMA_CHECK.title");
        LocString desc = new("static_hover_tips", "LILY-CHARISMA_CHECK.description");
        if (title.Exists() && desc.Exists())
        {
            return new IHoverTip[] { new HoverTip(title, desc) };
        }
        return Array.Empty<IHoverTip>();
    }

    internal static RoomType ResolveEnemyTier(Player? lily, Creature? enemy)
    {
        if (enemy?.CombatState?.Encounter?.RoomType is RoomType encType and (RoomType.Boss or RoomType.Elite or RoomType.Monster))
        {
            return encType;
        }
        if (lily?.RunState?.BaseRoom?.RoomType is RoomType baseType and (RoomType.Boss or RoomType.Elite or RoomType.Monster))
        {
            return baseType;
        }
        return RoomType.Monster;
    }

    internal static bool IsFinalVictoryBossCombat(CombatRoom room, IRunState? runState)
    {
        if (runState == null)
        {
            return false;
        }
        if (RunManager.Instance != null && RunManager.Instance.WinTime > 0f)
        {
            return true;
        }
        bool isBoss = room.RoomType == RoomType.Boss || room.Encounter?.RoomType == RoomType.Boss;
        if (!isBoss || runState.CurrentActIndex != runState.Acts.Count - 1)
        {
            return false;
        }
        bool isSecondBoss = runState.Map.SecondBossMapPoint != null &&
                            runState.CurrentMapCoord == runState.Map.SecondBossMapPoint.coord;
        bool isPrimaryBoss = runState.Map.SecondBossMapPoint == null &&
                             runState.Map.BossMapPoint != null &&
                             runState.CurrentMapCoord == runState.Map.BossMapPoint.coord;
        return isSecondBoss || isPrimaryBoss;
    }

    internal static string GetCritMaxSuffix()
    {
        try
        {
            LocString loc = new("lily_ui", "VEIL_CRIT_MAX_TAG");
            if (loc.Exists())
            {
                return loc.GetFormattedText();
            }
        }
        catch
        {
        }
        return " (MAX)";
    }
}

/// <summary>
/// 白色头纱 / 黑色头纱共享基类：
/// - 所有永久强化数值、积分、暴击阈值选择次数、待选首领强化及序列号均以 [SavedProperty] 持久化，
///   并在 白色头纱 -> 黑色头纱 替换时完整继承。
/// - 战斗胜利结算确定性累加积分/待选强化；强化选择在非战斗状态弹出专属 UI，并通过 LilyVeilChoiceNetMessage 同步所有端。
/// </summary>
[Pool(typeof(LilyRelicPool))]
public abstract class LilyVeilBase : CustomRelicModel, ILilyStatModifier, ILilyAdvantageLayers
{
    public const int NormalWinPoints = 1;
    public const int EliteWinPoints = 3;
    public const int PointsPerUpgrade = 3;
    public const int BlackVeilPickupPoints = 5;

    public const int AcPerPick = 2;
    public const int DcPerPick = 2;
    public const int AttackPerPick = 2;
    public const int MaxCritThresholdPicks = 3;
    public const int BaseAdvPerPick = 1;

    private int _points;
    private int _acBonus;
    private int _skillDcBonus;
    private int _attackBonus;
    private int _critThresholdPicks;
    private int _baseAdvBonus;
    private int _pendingBossChoices;
    private int _choiceSequence;
    private bool _pickupBonusGranted;
    private bool _inheritedFromVeil;

    public abstract bool IsBlackVeil { get; }

    public abstract string CaptureGrowthDisplay { get; }

    public override RelicRarity Rarity => RelicRarity.Starter;

    public override bool ShowCounter => true;

    public override int DisplayAmount => Points;

    public int PendingPointChoices => Points / PointsPerUpgrade;

    public bool HasPendingChoice => PendingBossChoices > 0 || PendingPointChoices > 0;

    public bool CanSelectCritThreshold => CritThresholdPicks < MaxCritThresholdPicks;

    public bool IsNextChoiceBoss => PendingBossChoices > 0;

    public int AdvantageLayers => IsMutable ? BaseAdvBonus : 0;

    [SavedProperty]
    public int Points
    {
        get => _points;
        set
        {
            AssertMutable();
            _points = Math.Max(0, value);
            OnProgressionStateChanged();
        }
    }

    [SavedProperty]
    public int AcBonus
    {
        get => _acBonus;
        set
        {
            AssertMutable();
            _acBonus = Math.Max(0, value);
            OnProgressionStateChanged();
        }
    }

    [SavedProperty]
    public int SkillDcBonus
    {
        get => _skillDcBonus;
        set
        {
            AssertMutable();
            _skillDcBonus = Math.Max(0, value);
            OnProgressionStateChanged();
        }
    }

    [SavedProperty]
    public int AttackBonus
    {
        get => _attackBonus;
        set
        {
            AssertMutable();
            _attackBonus = Math.Max(0, value);
            OnProgressionStateChanged();
        }
    }

    [SavedProperty]
    public int CritThresholdPicks
    {
        get => _critThresholdPicks;
        set
        {
            AssertMutable();
            _critThresholdPicks = Math.Clamp(value, 0, MaxCritThresholdPicks);
            OnProgressionStateChanged();
        }
    }

    [SavedProperty]
    public int BaseAdvBonus
    {
        get => _baseAdvBonus;
        set
        {
            AssertMutable();
            _baseAdvBonus = Math.Max(0, value);
            OnProgressionStateChanged();
        }
    }

    [SavedProperty]
    public int PendingBossChoices
    {
        get => _pendingBossChoices;
        set
        {
            AssertMutable();
            _pendingBossChoices = Math.Max(0, value);
            OnProgressionStateChanged();
        }
    }

    [SavedProperty]
    public int ChoiceSequence
    {
        get => _choiceSequence;
        set
        {
            AssertMutable();
            _choiceSequence = Math.Max(0, value);
        }
    }

    [SavedProperty]
    public bool PickupBonusGranted
    {
        get => _pickupBonusGranted;
        set
        {
            AssertMutable();
            _pickupBonusGranted = value;
        }
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("Points", 0),
            new IntVar("PointPicks", 0),
            new IntVar("PendingBoss", 0),
            new IntVar("AcBonus", 0),
            new IntVar("SkillDcBonus", 0),
            new IntVar("AttackBonus", 0),
            new IntVar("CritReduction", 0),
            new IntVar("CritMax", MaxCritThresholdPicks),
            new StringVar("CritStatus", string.Empty),
            new IntVar("BaseAdvBonus", 0),
            new StringVar("CaptureGrowth", "+1"),
            new IntVar("RequiemBonus", 0)
        };

    protected override IEnumerable<IHoverTip> ExtraHoverTips => VeilRelicHelpers.BuildCharismaTips();

    protected override void AfterCloned()
    {
        base.AfterCloned();
        _inheritedFromVeil = false;
        SyncDynamicVars();
        RefreshStatusIndicator();
    }

    public int GetArmorClassBonus(Creature owner) =>
        IsMutable && Owner != null && owner == Owner.Creature ? AcBonus : 0;

    public int GetDcModifierBonus(Creature owner) =>
        IsMutable && Owner != null && owner == Owner.Creature ? SkillDcBonus : 0;

    public int GetAttackBonusModifier(Creature owner) =>
        IsMutable && Owner != null && owner == Owner.Creature ? AttackBonus : 0;

    public int GetCritThresholdModifier(Creature owner) =>
        IsMutable && Owner != null && owner == Owner.Creature ? -CritThresholdPicks : 0;

    public virtual int GetCaptureBonusForTier(RoomType enemyTier) => 1;

    public static LilyVeilBase? GetFor(Player? player)
    {
        if (player == null)
        {
            return null;
        }
        return (LilyVeilBase?)player.Relics.OfType<BlackVeil>().FirstOrDefault()
               ?? player.Relics.OfType<WhiteVeil>().FirstOrDefault();
    }

    public static void RefreshAllForPlayer(Player? player)
    {
        if (player == null)
        {
            return;
        }
        foreach (LilyVeilBase veil in player.Relics.OfType<LilyVeilBase>())
        {
            if (veil.IsMutable)
            {
                veil.SyncDynamicVars();
                veil.RefreshStatusIndicator();
                veil.InvokeDisplayAmountChanged();
            }
        }
    }

    public static void OnEnemyCaptured(Player? lily, Creature enemy)
    {
        if (lily == null)
        {
            return;
        }
        RoomType tier = VeilRelicHelpers.ResolveEnemyTier(lily, enemy);
        OnEnemyCaptured(lily, tier);
    }

    public static void OnEnemyCaptured(Player? lily, RoomType enemyTier)
    {
        if (lily == null)
        {
            return;
        }
        Grape.RefreshAllForPlayer(lily);
        LilyVeilBase? veil = GetFor(lily);
        if (veil == null || !veil.IsMutable)
        {
            return;
        }
        int delta = veil.GetCaptureBonusForTier(enemyTier);
        if (delta <= 0)
        {
            return;
        }
        veil.Flash();
        Requiem.AddCharismaBonus(lily, delta);
        Log.Info($"[Lily Veil] Capture growth ({(veil.IsBlackVeil ? "Black" : "White")}, tier={enemyTier}): +{delta} to Requiem.");
    }

    public void CopyProgressionFrom(LilyVeilBase source)
    {
        AssertMutable();
        if (source == null || _inheritedFromVeil)
        {
            return;
        }
        _inheritedFromVeil = true;
        _points = Math.Max(0, source.Points);
        _acBonus = Math.Max(0, source.AcBonus);
        _skillDcBonus = Math.Max(0, source.SkillDcBonus);
        _attackBonus = Math.Max(0, source.AttackBonus);
        _critThresholdPicks = Math.Clamp(source.CritThresholdPicks, 0, MaxCritThresholdPicks);
        _baseAdvBonus = Math.Max(0, source.BaseAdvBonus);
        _pendingBossChoices = Math.Max(0, source.PendingBossChoices);
        _choiceSequence = Math.Max(0, source.ChoiceSequence);
        // PickupBonusGranted is intentionally NOT copied so Black Veil grants +5 pts once on obtain.
        OnProgressionStateChanged();
        Log.Info($"[Lily Veil] Inherited state: pts={_points}, AC=+{_acBonus}, DC=+{_skillDcBonus}, Atk=+{_attackBonus}, Crit=-{_critThresholdPicks}/{MaxCritThresholdPicks}, Adv=+{_baseAdvBonus}, pendingBoss={_pendingBossChoices}, seq={_choiceSequence}");
    }

    public IReadOnlyList<LilyVeilUpgradeOption> GetAvailableOptions(bool isBossChoice)
    {
        List<LilyVeilUpgradeOption> options = new(5)
        {
            LilyVeilUpgradeOption.Ac,
            LilyVeilUpgradeOption.SkillDc,
            LilyVeilUpgradeOption.Attack
        };
        if (CanSelectCritThreshold)
        {
            options.Add(LilyVeilUpgradeOption.CritThreshold);
        }
        if (isBossChoice)
        {
            options.Add(LilyVeilUpgradeOption.BaseAdv);
        }
        return options;
    }

    public bool CanApplyOption(bool isBossChoice, LilyVeilUpgradeOption option)
    {
        if (!IsMutable)
        {
            return false;
        }
        if (isBossChoice)
        {
            if (PendingBossChoices <= 0)
            {
                return false;
            }
        }
        else
        {
            if (Points < PointsPerUpgrade || option == LilyVeilUpgradeOption.BaseAdv)
            {
                return false;
            }
        }
        if (option == LilyVeilUpgradeOption.CritThreshold && !CanSelectCritThreshold)
        {
            return false;
        }
        return Enum.IsDefined(typeof(LilyVeilUpgradeOption), option);
    }

    public bool TryApplyLocalChoice(bool isBossChoice, LilyVeilUpgradeOption option)
    {
        if (!IsMutable || Owner == null || !LocalContext.IsMe(Owner))
        {
            return false;
        }
        if (CombatManager.Instance != null && CombatManager.Instance.IsInProgress)
        {
            LilyCalloutHelper.ShowKey(Owner.Creature, "VEIL_CALLOUT_COMBAT_LOCKED");
            return false;
        }
        if (!CanApplyOption(isBossChoice, option))
        {
            return false;
        }

        int expectedSeq = _choiceSequence;
        int expectedPts = _points;
        int expectedBoss = _pendingBossChoices;
        int expectedCrit = _critThresholdPicks;

        if (!ApplyChoiceInternal(isBossChoice, option))
        {
            return false;
        }

        if (RunManager.Instance != null &&
            !RunManager.Instance.IsSingleplayerOrFakeMultiplayer &&
            RunManager.Instance.NetService != null)
        {
            CustomMessageWrapper.Send(new LilyVeilChoiceNetMessage
            {
                PlayerNetId = Owner.NetId,
                IsBossChoice = isBossChoice,
                Option = (int)option,
                ExpectedSequence = expectedSeq,
                ExpectedPoints = expectedPts,
                ExpectedPendingBoss = expectedBoss,
                ExpectedCritPicks = expectedCrit
            }, RunManager.Instance.NetService);
        }

        return true;
    }

    internal bool TryApplyRemoteChoice(
        bool isBossChoice,
        LilyVeilUpgradeOption option,
        int expectedSeq,
        int expectedPts,
        int expectedBoss,
        int expectedCrit)
    {
        if (!IsMutable || Owner == null)
        {
            return false;
        }
        if (_choiceSequence != expectedSeq)
        {
            Log.Debug($"[Lily Veil] Ignored duplicate/stale choice packet for player {Owner.NetId}: local seq={_choiceSequence}, expected={expectedSeq}");
            return false;
        }
        if (_points != expectedPts || _pendingBossChoices != expectedBoss || _critThresholdPicks != expectedCrit)
        {
            Log.Warn($"[Lily Veil] Veil state mismatch on remote choice for player {Owner.NetId} (seq={expectedSeq}): local=({_points},{_pendingBossChoices},{_critThresholdPicks}) vs remote=({expectedPts},{expectedBoss},{expectedCrit}).");
        }
        return ApplyChoiceInternal(isBossChoice, option);
    }

    private bool ApplyChoiceInternal(bool isBossChoice, LilyVeilUpgradeOption option)
    {
        if (!CanApplyOption(isBossChoice, option))
        {
            return false;
        }

        if (isBossChoice)
        {
            _pendingBossChoices = Math.Max(0, _pendingBossChoices - 1);
        }
        else
        {
            _points = Math.Max(0, _points - PointsPerUpgrade);
        }

        switch (option)
        {
            case LilyVeilUpgradeOption.Ac:
                _acBonus += AcPerPick;
                break;
            case LilyVeilUpgradeOption.SkillDc:
                _skillDcBonus += DcPerPick;
                break;
            case LilyVeilUpgradeOption.Attack:
                _attackBonus += AttackPerPick;
                break;
            case LilyVeilUpgradeOption.CritThreshold:
                _critThresholdPicks = Math.Min(MaxCritThresholdPicks, _critThresholdPicks + 1);
                break;
            case LilyVeilUpgradeOption.BaseAdv:
                _baseAdvBonus += BaseAdvPerPick;
                if (Owner?.Creature.CombatState != null)
                {
                    LilyAdvantagePower.Refresh(Owner.Creature);
                }
                break;
            default:
                return false;
        }

        _choiceSequence++;
        OnProgressionStateChanged();
        if (Owner != null)
        {
            Flash();
        }
        Log.Info($"[Lily Veil] Applied {(isBossChoice ? "BOSS" : "POINT")} upgrade {option} (seq={_choiceSequence}) for player {Owner?.NetId}: pts={_points}, AC=+{_acBonus}, DC=+{_skillDcBonus}, Atk=+{_attackBonus}, Crit=-{_critThresholdPicks}/{MaxCritThresholdPicks}, Adv=+{_baseAdvBonus}, pendingBoss={_pendingBossChoices}");
        return true;
    }

    public static bool TryHandleRightClick(LilyVeilBase veil)
    {
        Player? owner = veil.Owner;
        if (owner == null || !LocalContext.IsMe(owner))
        {
            return false;
        }
        if (!veil.HasPendingChoice)
        {
            return false;
        }
        if (CombatManager.Instance != null && CombatManager.Instance.IsInProgress)
        {
            LilyCalloutHelper.ShowKey(owner.Creature, "VEIL_CALLOUT_COMBAT_LOCKED");
            return true;
        }
        LilyVeilChoiceOverlay.ShowForPlayer(owner);
        return true;
    }

    public override Task BeforeCombatStart()
    {
        SyncDynamicVars();
        RefreshStatusIndicator();
        return Task.CompletedTask;
    }

    public override Task AfterCombatVictory(CombatRoom room)
    {
        if (Owner == null)
        {
            return Task.CompletedTask;
        }

        RoomType effectiveType = room.Encounter?.RoomType is RoomType encType and (RoomType.Boss or RoomType.Elite or RoomType.Monster)
            ? encType
            : room.RoomType;

        bool isFinalVictory = VeilRelicHelpers.IsFinalVictoryBossCombat(room, Owner.RunState);
        if (effectiveType == RoomType.Boss)
        {
            _pendingBossChoices++;
            OnProgressionStateChanged();
            Flash();
            Log.Info($"[Lily Veil] Player {Owner.NetId} won Boss combat => pendingBoss={_pendingBossChoices}");
            if (!isFinalVictory && LocalContext.IsMe(Owner))
            {
                LilyCalloutHelper.ShowKey(Owner.Creature, "VEIL_CALLOUT_BOSS_READY");
            }
        }
        else if (effectiveType == RoomType.Elite)
        {
            _points += EliteWinPoints;
            OnProgressionStateChanged();
            Flash();
            Log.Info($"[Lily Veil] Player {Owner.NetId} won Elite combat => +{EliteWinPoints} pts ({_points})");
            if (LocalContext.IsMe(Owner))
            {
                LilyCalloutHelper.ShowKey(Owner.Creature, "VEIL_CALLOUT_GAINED_PTS", ("Delta", EliteWinPoints), ("Total", _points));
            }
        }
        else
        {
            _points += NormalWinPoints;
            OnProgressionStateChanged();
            Flash();
            Log.Info($"[Lily Veil] Player {Owner.NetId} won Normal combat => +{NormalWinPoints} pts ({_points})");
            if (LocalContext.IsMe(Owner))
            {
                LilyCalloutHelper.ShowKey(Owner.Creature, "VEIL_CALLOUT_GAINED_PTS", ("Delta", NormalWinPoints), ("Total", _points));
            }
        }

        if (!isFinalVictory && LocalContext.IsMe(Owner) && HasPendingChoice)
        {
            LilyVeilChoiceOverlay.TryScheduleOpenForPlayer(Owner);
        }
        return Task.CompletedTask;
    }

    public override Task AfterRoomEntered(AbstractRoom room)
    {
        SyncDynamicVars();
        RefreshStatusIndicator();
        if (Owner != null &&
            LocalContext.IsMe(Owner) &&
            HasPendingChoice &&
            room.RoomType != RoomType.Monster &&
            room.RoomType != RoomType.Elite &&
            room.RoomType != RoomType.Boss)
        {
            LilyVeilChoiceOverlay.TryScheduleOpenForPlayer(Owner);
        }
        return Task.CompletedTask;
    }

    public void SyncDynamicVars()
    {
        int requiemBonus = Owner != null ? Requiem.GetCharismaBonus(Owner) : 0;
        SetIntVar("Points", _points);
        SetIntVar("PointPicks", PendingPointChoices);
        SetIntVar("PendingBoss", _pendingBossChoices);
        SetIntVar("AcBonus", _acBonus);
        SetIntVar("SkillDcBonus", _skillDcBonus);
        SetIntVar("AttackBonus", _attackBonus);
        SetIntVar("CritReduction", _critThresholdPicks);
        SetIntVar("CritMax", MaxCritThresholdPicks);
        SetIntVar("BaseAdvBonus", _baseAdvBonus);
        SetIntVar("RequiemBonus", requiemBonus);
        SetStringVar("CaptureGrowth", CaptureGrowthDisplay);
        SetStringVar("CritStatus", _critThresholdPicks >= MaxCritThresholdPicks ? VeilRelicHelpers.GetCritMaxSuffix() : string.Empty);
    }

    private void OnProgressionStateChanged()
    {
        SyncDynamicVars();
        RefreshStatusIndicator();
        InvokeDisplayAmountChanged();
    }

    private void RefreshStatusIndicator()
    {
        if (!IsMutable)
        {
            return;
        }
        Status = HasPendingChoice ? RelicStatus.Active : RelicStatus.Normal;
    }

    private void SetIntVar(string name, int value)
    {
        if (DynamicVars.ContainsKey(name))
        {
            DynamicVars[name].BaseValue = value;
        }
    }

    private void SetStringVar(string name, string value)
    {
        if (DynamicVars.ContainsKey(name) && DynamicVars[name] is StringVar sv)
        {
            sv.StringValue = value;
        }
    }
}

/// <summary>
/// 白色头纱：
/// - 经安魂收服敌人时，永久令安魂记录的魅力检定加值 +1；
/// - 普通战斗胜利 +1 积分，精英战斗胜利 +3 积分；每满 3 积分消耗 3 点从 4 项强化中任选 1 项；
/// - Boss 胜利立即从 5 项强化中任选 1 项（独立于积分）。
/// </summary>
[Pool(typeof(LilyRelicPool))]
public sealed class WhiteVeil : LilyVeilBase
{
    public override bool IsBlackVeil => false;

    public override string CaptureGrowthDisplay => "+1";

    public override int GetCaptureBonusForTier(RoomType enemyTier) => 1;
}

/// <summary>
/// 黑色头纱：
/// - 替换白色头纱并完整继承积分、强化数值、暴击阈值次数与待选强化；
/// - 拾取时立即 +5 积分（仍按每 3 积分选择 1 项强化）；
/// - 经安魂收服敌人时，按敌人层级为安魂永久叠加魅力检定加值（普通 +1 / 精英 +2 / Boss +3）。
/// </summary>
[Pool(typeof(LilyRelicPool))]
public sealed class BlackVeil : LilyVeilBase
{
    public override bool IsBlackVeil => true;

    public override string CaptureGrowthDisplay => "+1 / +2 / +3";

    public override int GetCaptureBonusForTier(RoomType enemyTier) => enemyTier switch
    {
        RoomType.Boss => 3,
        RoomType.Elite => 2,
        _ => 1
    };

    public override async Task AfterObtained()
    {
        if (Owner == null)
        {
            return;
        }

        // 若经直接获取而非 RelicCmd.Replace 获得黑色头纱，仍继承并移除残留白色头纱
        WhiteVeil? strayWhite = Owner.Relics.OfType<WhiteVeil>().FirstOrDefault();
        if (strayWhite != null)
        {
            CopyProgressionFrom(strayWhite);
            await RelicCmd.Remove(strayWhite);
        }

        if (!PickupBonusGranted)
        {
            PickupBonusGranted = true;
            Points += BlackVeilPickupPoints;
            Flash();
            Log.Info($"[Lily Veil] Black Veil obtained by player {Owner.NetId}: +{BlackVeilPickupPoints} pts => {Points}");
            if (LocalContext.IsMe(Owner))
            {
                LilyCalloutHelper.ShowKey(Owner.Creature, "VEIL_INHERIT_BLACK", ("Bonus", BlackVeilPickupPoints), ("Total", Points));
            }
        }

        SyncDynamicVars();

        if (LocalContext.IsMe(Owner) &&
            HasPendingChoice &&
            CombatManager.Instance?.IsInProgress != true)
        {
            LilyVeilChoiceOverlay.TryScheduleOpenForPlayer(Owner);
        }
    }
}
