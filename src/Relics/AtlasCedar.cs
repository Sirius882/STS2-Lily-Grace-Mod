using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils;
using HarmonyLib;
using Lily.Core;
using Lily.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace Lily.Relics;

/// <summary>
/// 大西洋雪松：
/// - 初始计数 0；每次莉莉跳过卡牌奖励时计数 +1；
/// - 计数达到 4 时清零并从专属遗物池（`策划/莉莉/大西洋雪松遗物.md`）中选择 1 件遗物；
/// - 待选次数以 [SavedProperty] 持久化，防止跨幕/切房/SL 时 ClearScreens 静默吞掉已攒满的选遗物机会。
/// </summary>
[Pool(typeof(LilyRelicPool))]
public sealed class AtlasCedar : CustomRelicModel
{
    public const int SkipThreshold = 4;

    private static int _actTransitionDepth;
    private static bool _isOfferingSelection;

    private int _counter;
    private int _pendingSelections;

    public override RelicRarity Rarity => RelicRarity.Starter;

    public override bool ShowCounter => true;

    public override int DisplayAmount => Counter;

    [SavedProperty]
    public int Counter
    {
        get => _counter;
        set
        {
            AssertMutable();
            _counter = Math.Max(0, value);
            InvokeDisplayAmountChanged();
        }
    }

    [SavedProperty]
    public int PendingSelections
    {
        get => _pendingSelections;
        set
        {
            AssertMutable();
            _pendingSelections = Math.Max(0, value);
        }
    }

    internal static bool IsTransitioningAct => _actTransitionDepth > 0;

    internal static void BeginActTransition() => _actTransitionDepth++;

    internal static void EndActTransition()
    {
        if (_actTransitionDepth > 0)
        {
            _actTransitionDepth--;
        }
    }

    public override Task AfterRoomEntered(AbstractRoom room)
    {
        if (Owner != null && PendingSelections > 0 && room is not MapRoom)
        {
            ScheduleSelection(Owner, this);
        }
        return Task.CompletedTask;
    }

    public static void OnPlayerSkippedCardReward(Player? player)
    {
        if (player == null)
        {
            return;
        }

        AtlasCedar? cedar = player.Relics.OfType<AtlasCedar>().FirstOrDefault();
        if (cedar == null)
        {
            return;
        }

        cedar.Counter++;
        cedar.Flash();
        Log.Info($"[Lily AtlasCedar] Player {player.NetId} skipped card reward => counter {cedar.Counter}/{SkipThreshold} (pending={cedar.PendingSelections})");

        if (cedar.Counter >= SkipThreshold)
        {
            cedar.Counter -= SkipThreshold;
            cedar.PendingSelections++;
            Log.Info($"[Lily AtlasCedar] Player {player.NetId} queued relic selection (counter={cedar.Counter}/{SkipThreshold}, pending={cedar.PendingSelections})");
            ScheduleSelection(player, cedar);
        }
    }

    private static void ScheduleSelection(Player player, AtlasCedar cedar)
    {
        if (_isOfferingSelection)
        {
            return;
        }
        TaskHelper.RunSafely(OfferAtlasCedarSelectionAsync(player, cedar));
    }

    public static async Task OfferAtlasCedarSelectionAsync(Player player, AtlasCedar cedar)
    {
        if (_isOfferingSelection)
        {
            return;
        }
        _isOfferingSelection = true;
        try
        {
            // Yield once so synchronous multi-skip loops (e.g. Orrery / BeforeLeavingRoom) finish updating Counter & PendingSelections first.
            await Task.Delay(60);

            if (RunManager.Instance == null || player.RunState != RunManager.Instance.DebugOnlyGetState())
            {
                return;
            }

            while (cedar.PendingSelections > 0)
            {
                // Wait through room transitions (e.g. EnterMapPointInternal) and act transitions (EnterNextAct/EnterAct)
                // so ClearScreens() cannot cancel NChooseARelicSelection while Counter has already been cleared.
                if (RunManager.Instance != null)
                {
                    int spins = 0;
                    while ((RunManager.Instance.IsChangingRooms || IsTransitioningAct) && spins < 240)
                    {
                        spins++;
                        await Task.Delay(16);
                    }

                    if (player.RunState != RunManager.Instance.DebugOnlyGetState())
                    {
                        return;
                    }

                    if (RunManager.Instance.IsChangingRooms || IsTransitioningAct)
                    {
                        Log.Info($"[Lily AtlasCedar] Deferring relic selection until transition completes (pending={cedar.PendingSelections}).");
                        return;
                    }

                    if (player.RunState?.CurrentRoom is null or MapRoom)
                    {
                        Log.Info($"[Lily AtlasCedar] Deferring relic selection on map room until next room entry (pending={cedar.PendingSelections}).");
                        return;
                    }
                }

                IReadOnlyList<RelicModel> pool = LilyContentRegistry.GetAvailableAtlasCedarRelics(player);
                List<RelicModel> options = new();
                Rng rng = player.PlayerRng.Rewards;
                bool isMultiplayer = RunManager.Instance != null && !RunManager.Instance.IsSingleplayerOrFakeMultiplayer;
                bool allowFallback = !isMultiplayer && LilyEntry.Config.AllowAtlasCedarFallbackPool;

                if (pool.Count > 0)
                {
                    foreach (RelicModel relic in pool)
                    {
                        options.Add(relic.ToMutable());
                    }
                }
                else if (allowFallback)
                {
                    for (int i = 0; i < 3; i++)
                    {
                        options.Add(RelicFactory.PullNextRelicFromFront(player, rng).ToMutable());
                    }
                }
                else
                {
                    Log.Info("[Lily AtlasCedar] Reached 4 skips, but 大西洋雪松遗物.md pool is currently empty.");
                    cedar.PendingSelections = 0;
                    LilyCalloutHelper.ShowKey(player.Creature, "ATLAS_CEDAR_EMPTY");
                    return;
                }

                if (options.Count == 0)
                {
                    cedar.PendingSelections = 0;
                    return;
                }

                cedar.Flash();
                RelicModel? selected;
                try
                {
                    selected = await RelicSelectCmd.FromChooseARelicScreen(player, options);
                }
                catch (OperationCanceledException)
                {
                    // Selection overlay was torn down externally (e.g. ClearScreens / QuickSL); keep PendingSelections intact.
                    Log.Info($"[Lily AtlasCedar] Relic selection screen cancelled before choice; keeping pending={cedar.PendingSelections}.");
                    return;
                }

                cedar.PendingSelections--;
                if (selected != null)
                {
                    Log.Info($"[Lily AtlasCedar] Player {player.NetId} selected relic {selected.Id.Entry} (remaining pending={cedar.PendingSelections}).");
                    await RelicCmd.Obtain(selected, player);
                }
                else
                {
                    Log.Info($"[Lily AtlasCedar] Player {player.NetId} skipped relic selection (remaining pending={cedar.PendingSelections}).");
                }
            }
        }
        finally
        {
            _isOfferingSelection = false;
        }
    }

    /// <summary>
    /// RunManager.EnterNextAct / EnterAct do not toggle IsChangingRooms, yet they call ExitCurrentRooms()
    /// (which triggers BeforeLeavingRoom -> CardReward.OnSkipped) and then open MapRoom / ClearScreens().
    /// Track active act transitions so AtlasCedar defers its relic selection until the next real room is entered.
    /// </summary>
    [HarmonyPatch(typeof(RunManager), nameof(RunManager.EnterNextAct))]
    internal static class EnterNextActTransitionGuardPatch
    {
        [HarmonyPrefix]
        private static void Prefix() => BeginActTransition();

        [HarmonyPostfix]
        private static void Postfix(ref Task __result)
        {
            __result = TrackAsync(__result);
        }

        private static async Task TrackAsync(Task inner)
        {
            try
            {
                await inner;
            }
            finally
            {
                EndActTransition();
            }
        }
    }

    [HarmonyPatch(typeof(RunManager), nameof(RunManager.EnterAct))]
    internal static class EnterActTransitionGuardPatch
    {
        [HarmonyPrefix]
        private static void Prefix() => BeginActTransition();

        [HarmonyPostfix]
        private static void Postfix(ref Task __result)
        {
            __result = TrackAsync(__result);
        }

        private static async Task TrackAsync(Task inner)
        {
            try
            {
                await inner;
            }
            finally
            {
                EndActTransition();
            }
        }
    }
}
