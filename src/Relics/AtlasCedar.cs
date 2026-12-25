using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils;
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
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace Lily.Relics;

/// <summary>
/// 大西洋雪松：
/// - 初始计数 0；每次莉莉跳过卡牌奖励时计数 +1；
/// - 计数达到 4 时清零并从专属遗物池（`策划/莉莉/大西洋雪松遗物.md`）中选择 1 件遗物。
/// </summary>
[Pool(typeof(LilyRelicPool))]
public sealed class AtlasCedar : CustomRelicModel
{
    public const int SkipThreshold = 4;

    private int _counter;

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
        Log.Info($"[Lily AtlasCedar] Player {player.NetId} skipped card reward => counter {cedar.Counter}/{SkipThreshold}");

        if (cedar.Counter >= SkipThreshold)
        {
            cedar.Counter = 0;
            TaskHelper.RunSafely(OfferAtlasCedarSelectionAsync(player, cedar));
        }
    }

    public static async Task OfferAtlasCedarSelectionAsync(Player player, AtlasCedar cedar)
    {
        // Wait if currently mid-room-transition (e.g. BeforeLeavingRoom -> OnSkipped) so ClearScreens does not wipe the selection overlay
        if (RunManager.Instance != null)
        {
            int spins = 0;
            while (RunManager.Instance.IsChangingRooms && spins < 120)
            {
                spins++;
                await Task.Delay(16);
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
            LilyCalloutHelper.ShowKey(player.Creature, "ATLAS_CEDAR_EMPTY");
            return;
        }

        if (options.Count > 0)
        {
            cedar.Flash();
            RelicModel? selected = await RelicSelectCmd.FromChooseARelicScreen(player, options);
            if (selected != null)
            {
                await RelicCmd.Obtain(selected, player);
            }
        }
    }
}
