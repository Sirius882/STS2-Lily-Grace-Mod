using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils;
using Godot;
using Lily.Core;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace Lily.Relics;

/// <summary>
/// 调香瓶（对应 D&amp;D 简化法术位，不区分环位）：
/// - 初始上限 5，当前 5；
/// - 进入休息处时回复上限的 2/5（向上取整）；
/// - 在休息处休息、或进入先古之民房间时完全补满；
/// - 每次击败 Boss，使上限提高 2。
/// </summary>
[Pool(typeof(LilyRelicPool))]
public sealed class PerfumeBlendingBottle : CustomRelicModel
{
    public const int DefaultMaxBottles = 5;
    public const int BossDefeatMaxIncrease = 2;

    private int _maxBottles = DefaultMaxBottles;
    private int _currentBottles = DefaultMaxBottles;

    public override RelicRarity Rarity => RelicRarity.Starter;

    public override bool ShowCounter => true;

    public override int DisplayAmount => CurrentBottles;

    // Order -1 guarantees MaxBottles restores before CurrentBottles (alphabetically 'C' < 'M')
    [SavedProperty(SerializationCondition.AlwaysSave, -1)]
    public int MaxBottles
    {
        get => _maxBottles;
        set
        {
            AssertMutable();
            _maxBottles = Math.Max(0, value);
            if (_currentBottles > _maxBottles)
            {
                _currentBottles = _maxBottles;
            }
            SyncDynamicVars();
            InvokeDisplayAmountChanged();
        }
    }

    [SavedProperty]
    public int CurrentBottles
    {
        get => _currentBottles;
        set
        {
            AssertMutable();
            _currentBottles = Math.Clamp(value, 0, Math.Max(0, _maxBottles));
            SyncDynamicVars();
            InvokeDisplayAmountChanged();
        }
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new DynamicVar[]
        {
            new IntVar("CurrentBottles", DefaultMaxBottles),
            new IntVar("MaxBottles", DefaultMaxBottles)
        };

    protected override IEnumerable<IHoverTip> ExtraHoverTips
    {
        get
        {
            LocString title = new("static_hover_tips", "LILY-PERFUME_BOTTLE.title");
            LocString desc = new("static_hover_tips", "LILY-PERFUME_BOTTLE.description");
            if (title.Exists() && desc.Exists())
            {
                return new IHoverTip[] { new HoverTip(title, desc) };
            }
            return Array.Empty<IHoverTip>();
        }
    }

    public static PerfumeBlendingBottle? GetFor(Player? player)
    {
        return player?.Relics.OfType<PerfumeBlendingBottle>().FirstOrDefault();
    }

    public bool CanSpend(int amount) => amount <= 0 || CurrentBottles >= amount;

    public bool TrySpend(int amount)
    {
        if (amount <= 0)
        {
            return true;
        }
        if (CurrentBottles < amount)
        {
            return false;
        }
        CurrentBottles -= amount;
        if (Owner != null) Flash();
        NotifyHandVisualsChanged(Owner);
        return true;
    }

    public void Replenish(int amount)
    {
        if (amount <= 0)
        {
            return;
        }
        int before = CurrentBottles;
        CurrentBottles = Math.Min(MaxBottles, CurrentBottles + amount);
        if (CurrentBottles > before && Owner != null)
        {
            Flash();
            NotifyHandVisualsChanged(Owner);
        }
    }

    public void ReplenishTwoFifthsCeil()
    {
        Replenish((int)Math.Ceiling(MaxBottles * 2m / 5m));
    }

    public void ReplenishFull()
    {
        int before = CurrentBottles;
        CurrentBottles = MaxBottles;
        if (CurrentBottles > before && Owner != null)
        {
            Flash();
            NotifyHandVisualsChanged(Owner);
        }
    }

    internal static void NotifyHandVisualsChanged(Player? player)
    {
        try
        {
            if (CombatManager.Instance == null || !CombatManager.Instance.IsInProgress || player == null || !LocalContext.IsMe(player))
            {
                return;
            }
            NPlayerHand? hand = NCombatRoom.Instance?.Ui?.Hand;
            if (hand == null || !GodotObject.IsInstanceValid(hand))
            {
                return;
            }
            foreach (NHandCardHolder holder in hand.CardHolderContainer.GetChildren().OfType<NHandCardHolder>())
            {
                holder.UpdateCard();
            }
        }
        catch
        {
        }
    }

    public void IncreaseMax(int delta)
    {
        if (delta == 0)
        {
            return;
        }
        MaxBottles += delta;
        if (Owner != null) Flash();
    }

    public override Task AfterRoomEntered(AbstractRoom room)
    {
        if (Owner == null || Owner.Creature.IsDead)
        {
            return Task.CompletedTask;
        }

        if (room.RoomType == RoomType.RestSite)
        {
            ReplenishTwoFifthsCeil();
        }
        else if (IsAncientRoom(room, Owner.RunState))
        {
            ReplenishFull();
        }

        return Task.CompletedTask;
    }

    public override Task AfterRestSiteHeal(Player player, bool isMimicked)
    {
        if (player == Owner)
        {
            ReplenishFull();
        }
        return Task.CompletedTask;
    }

    public override Task AfterCombatVictory(CombatRoom room)
    {
        if (Owner != null &&
            (room.RoomType == RoomType.Boss || room.Encounter?.RoomType == RoomType.Boss))
        {
            IncreaseMax(BossDefeatMaxIncrease);
        }
        return Task.CompletedTask;
    }

    private void SyncDynamicVars()
    {
        if (DynamicVars.ContainsKey("CurrentBottles"))
        {
            DynamicVars["CurrentBottles"].BaseValue = _currentBottles;
        }
        if (DynamicVars.ContainsKey("MaxBottles"))
        {
            DynamicVars["MaxBottles"].BaseValue = _maxBottles;
        }
    }

    private static bool IsAncientRoom(AbstractRoom room, MegaCrit.Sts2.Core.Runs.IRunState? runState)
    {
        if (room is EventRoom eventRoom && eventRoom.CanonicalEvent is AncientEventModel)
        {
            return true;
        }
        return runState?.CurrentMapPoint?.PointType == MapPointType.Ancient;
    }
}
