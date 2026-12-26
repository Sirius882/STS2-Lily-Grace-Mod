using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Lily.Relics;
using Lily.Visuals;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;

namespace Lily.Mechanics;

/// <summary>
/// 预掷骰队列内联交互模式（取代原先的卡牌选择弹窗）。
/// </summary>
public enum LilyQueueInteractionMode
{
    /// <summary>弃置最右侧连续若干颗骰子（点击某颗骰子高亮它及其右侧全部骰子）。</summary>
    DiscardRightmost,

    /// <summary>自由点选骰子（点一个高亮一个；用于自由弃置及骰子翻转）。</summary>
    FreePick,

    /// <summary>直接拖动任意 2 颗骰子互换位置（如「错位的命运+」）。</summary>
    DragSwapTwo,

    /// <summary>直接拖动合规骰子到合规目标位置（如「跑起来，莉莉！」移最右 3 颗到任意位置）。</summary>
    DragMove,

    /// <summary>点选 1 颗骰子并自动飞向唯一确定的目标槽位（如「梦境蒸馏」移至最左侧）。</summary>
    ClickMoveSingle,

    /// <summary>将 1 颗归还骰子放回队列最右侧或最左侧（如「偷袭+」）。</summary>
    PickEndSlot,

    /// <summary>点选非 0 骰子并用 +3 / -3 调整点数（供「灌铅二十面骰」使用）。</summary>
    AdjustDieDelta,

    /// <summary>改写队列中任意骰子：左键设为 1，右键设为 20（供「祈愿」选项 A 使用）。</summary>
    RewriteOneOrTwenty
}

/// <summary>
/// 一次预掷骰队列内联交互的规则与文案配置。
/// </summary>
public sealed class LilyQueueInteractionRequest
{
    public LilyQueueInteractionMode Mode { get; init; }
    public string PromptText { get; init; } = string.Empty;
    public int MinCount { get; init; }
    public int MaxCount { get; init; }
    public bool AllowNoOp { get; init; }
    public bool InvertPreview { get; init; }
    public bool CanCancel { get; init; }
    public bool HighlightLeftmostDropZone { get; init; }
    public int FixedDestinationSlot { get; init; } = -1;
    public int ReturnDieValue { get; init; }

    /// <summary>
    /// 判定给定初始槽位与点数的骰子是否可点选 / 可抓起。
    /// </summary>
    public Func<int, int, bool>? CanPickDie { get; init; }

    /// <summary>
    /// 判定在拖动模式下，将初始槽位 srcOrigIndex 放到目标槽位 dstSlotIndex 是否符合规则。
    /// </summary>
    public Func<int, int, bool>? CanDropAt { get; init; }

    /// <summary>
    /// 供「弃置最右侧」校验某数量 count 是否符合规则（默认 0..MaxCount）。
    /// </summary>
    public Func<int, bool>? CanDiscardCount { get; init; }
}

/// <summary>
/// 预掷骰队列内联交互调度与联机同步入口（遵循原版 PlayerChoiceSynchronizer 协议）。
/// </summary>
public static class LilyQueueInteractionSystem
{
    public static string ResolveUiText(string key, string fallback, params (string Name, object Value)[] args)
    {
        try
        {
            LocString loc = new("lily_ui", key);
            if (loc.Exists())
            {
                foreach ((string name, object val) in args)
                {
                    switch (val)
                    {
                        case int iv:
                            loc.Add(name, iv);
                            break;
                        case string sv:
                            loc.Add(name, sv);
                            break;
                        default:
                            loc.Add(name, val?.ToString() ?? string.Empty);
                            break;
                    }
                }
                return loc.GetFormattedText();
            }
        }
        catch
        {
        }
        return fallback;
    }

    public static async Task<int> RequestDiscardRightmostAsync(
        Player player,
        PlayerChoiceContext choiceContext,
        LilyPreRolledDiceController queue,
        int maxDiscard,
        string? promptOverride = null,
        int minDiscard = 0)
    {
        int cap = Math.Clamp(maxDiscard, 0, queue.Queue.Count);
        int min = Math.Clamp(minDiscard, 0, cap);
        if (cap == 0)
        {
            return 0;
        }

        string prompt = promptOverride ?? ResolveUiText(
            "QUEUE_OP_DISCARD_RIGHTMOST_PROMPT",
            $"Click a die to discard it and all dice to its right (0–{cap}), then confirm",
            ("Max", cap));

        List<int> picked = await RequestSyncedAsync(player, choiceContext, queue, new LilyQueueInteractionRequest
        {
            Mode = LilyQueueInteractionMode.DiscardRightmost,
            PromptText = prompt,
            MinCount = min,
            MaxCount = cap,
            AllowNoOp = min == 0
        });

        if (picked.Count == 0)
        {
            return 0;
        }
        return Math.Clamp(picked[0], 0, cap);
    }

    public static async Task<List<int>> RequestFreePickAsync(
        Player player,
        PlayerChoiceContext choiceContext,
        LilyPreRolledDiceController queue,
        int minPick,
        int maxPick,
        string prompt,
        bool invertPreview = false,
        Func<int, int, bool>? canPickDie = null)
    {
        int qCount = queue.Queue.Count;
        int max = Math.Clamp(maxPick, 0, qCount);
        int min = Math.Clamp(minPick, 0, max);
        if (max == 0)
        {
            return new List<int>();
        }

        return await RequestSyncedAsync(player, choiceContext, queue, new LilyQueueInteractionRequest
        {
            Mode = LilyQueueInteractionMode.FreePick,
            PromptText = prompt,
            MinCount = min,
            MaxCount = max,
            AllowNoOp = min == 0,
            InvertPreview = invertPreview,
            CanPickDie = canPickDie
        });
    }

    public static async Task<(int IndexA, int IndexB)?> RequestSwapTwoAsync(
        Player player,
        PlayerChoiceContext choiceContext,
        LilyPreRolledDiceController queue,
        string? promptOverride = null)
    {
        if (queue.Queue.Count < 2)
        {
            return null;
        }

        string prompt = promptOverride ?? ResolveUiText(
            "QUEUE_OP_SWAP_TWO_PROMPT",
            "Drag any die onto another die to swap them, then confirm");

        List<int> picked = await RequestSyncedAsync(player, choiceContext, queue, new LilyQueueInteractionRequest
        {
            Mode = LilyQueueInteractionMode.DragSwapTwo,
            PromptText = prompt,
            MinCount = 1,
            MaxCount = 1,
            AllowNoOp = false
        });

        if (picked.Count < 2 || picked[0] == picked[1])
        {
            return null;
        }
        if (picked[0] < 0 || picked[0] >= queue.Queue.Count || picked[1] < 0 || picked[1] >= queue.Queue.Count)
        {
            return null;
        }
        return (picked[0], picked[1]);
    }

    public static async Task<(int FromIndex, int ToIndex)?> RequestDragMoveAsync(
        Player player,
        PlayerChoiceContext choiceContext,
        LilyPreRolledDiceController queue,
        string prompt,
        bool allowNoOp,
        Func<int, int, bool>? canGrabDie = null,
        Func<int, int, bool>? canDropAt = null,
        bool highlightLeftmostDropZone = false)
    {
        if (queue.Queue.Count == 0)
        {
            return null;
        }

        List<int> picked = await RequestSyncedAsync(player, choiceContext, queue, new LilyQueueInteractionRequest
        {
            Mode = LilyQueueInteractionMode.DragMove,
            PromptText = prompt,
            MinCount = allowNoOp ? 0 : 1,
            MaxCount = 1,
            AllowNoOp = allowNoOp,
            HighlightLeftmostDropZone = highlightLeftmostDropZone,
            CanPickDie = canGrabDie,
            CanDropAt = canDropAt
        });

        if (picked.Count < 2)
        {
            return null;
        }
        int from = picked[0];
        int to = picked[1];
        if (from < 0 || from >= queue.Queue.Count || to < 0 || to >= queue.Queue.Count)
        {
            return null;
        }
        return (from, to);
    }

    public static async Task<int?> RequestClickMoveToSlotAsync(
        Player player,
        PlayerChoiceContext choiceContext,
        LilyPreRolledDiceController queue,
        int destinationSlot,
        string prompt,
        bool allowNoOp = false,
        Func<int, int, bool>? canPickDie = null,
        bool highlightLeftmostDropZone = false)
    {
        if (queue.Queue.Count == 0)
        {
            return null;
        }
        int clampedDst = Math.Clamp(destinationSlot, 0, queue.Queue.Count - 1);
        List<int> picked = await RequestSyncedAsync(player, choiceContext, queue, new LilyQueueInteractionRequest
        {
            Mode = LilyQueueInteractionMode.ClickMoveSingle,
            PromptText = prompt,
            MinCount = allowNoOp ? 0 : 1,
            MaxCount = 1,
            AllowNoOp = allowNoOp,
            FixedDestinationSlot = clampedDst,
            HighlightLeftmostDropZone = highlightLeftmostDropZone,
            CanPickDie = canPickDie
        });

        if (picked.Count == 0)
        {
            return null;
        }
        int from = picked[0];
        if (from < 0 || from >= queue.Queue.Count)
        {
            return null;
        }
        return from;
    }

    public static async Task<bool> RequestPickEndSlotAsync(
        Player player,
        PlayerChoiceContext choiceContext,
        LilyPreRolledDiceController queue,
        int returnDieValue,
        string? promptOverride = null)
    {
        string prompt = promptOverride ?? ResolveUiText(
            "QUEUE_OP_PICK_END_PROMPT",
            "Choose whether to return die ({Value}) to the rightmost or leftmost end, then confirm",
            ("Value", returnDieValue));

        List<int> picked = await RequestSyncedAsync(player, choiceContext, queue, new LilyQueueInteractionRequest
        {
            Mode = LilyQueueInteractionMode.PickEndSlot,
            PromptText = prompt,
            MinCount = 1,
            MaxCount = 1,
            AllowNoOp = false,
            ReturnDieValue = returnDieValue
        });

        return picked.Count > 0 && picked[0] == 0;
    }

    /// <summary>
    /// 供「祈愿」选项 A 改写共享预掷骰队列：左键设为 1，右键设为 20，再次点击同值可还原为未改动。
    /// 返回与队列等长的目标数组（索引 0 为最右侧）：-1 表示保持原值不变，1 或 20 表示改写目标点数。
    /// </summary>
    public static async Task<List<int>?> RequestRewriteQueueAsync(
        Player player,
        PlayerChoiceContext choiceContext,
        LilyPreRolledDiceController queue,
        string? promptOverride = null)
    {
        int qCount = queue.Queue.Count;
        if (qCount == 0)
        {
            return null;
        }

        string prompt = promptOverride ?? ResolveUiText(
            "QUEUE_OP_REWRITE_PROMPT",
            "Rewrite the queue: left-click sets 1, right-click sets 20, then confirm");

        List<int> picked = await RequestSyncedAsync(player, choiceContext, queue, new LilyQueueInteractionRequest
        {
            Mode = LilyQueueInteractionMode.RewriteOneOrTwenty,
            PromptText = prompt,
            MinCount = 0,
            MaxCount = qCount,
            AllowNoOp = true
        });

        List<int> normalized = new(qCount);
        for (int i = 0; i < qCount; i++)
        {
            int v = i < picked.Count ? picked[i] : -1;
            normalized.Add(v is 1 or 20 ? v : -1);
        }
        return normalized;
    }

    private static async Task<List<int>> RequestSyncedAsync(
        Player player,
        PlayerChoiceContext choiceContext,
        LilyPreRolledDiceController queue,
        LilyQueueInteractionRequest request)
    {
        if (TestMode.IsOn)
        {
            return BuildFallbackResult(request, queue);
        }

        uint choiceId = RunManager.Instance.PlayerChoiceSynchronizer.ReserveChoiceId(player);
        await choiceContext.SignalPlayerChoiceBegun(player, PlayerChoiceOptions.None);
        List<int> result;
        try
        {
            bool selectLocally = LocalContext.IsMe(player) &&
                                 RunManager.Instance.NetService.Type != NetGameType.Replay;
            if (selectLocally)
            {
                LilyPortentHudControl? hud = LilyPortentHudControl.FindForCombatUi();
                result = hud != null
                    ? await hud.RunQueueInteractionAsync(request, queue)
                    : BuildFallbackResult(request, queue);
                RunManager.Instance.PlayerChoiceSynchronizer.SyncLocalChoice(
                    player,
                    choiceId,
                    PlayerChoiceResult.FromIndexes(result));
            }
            else
            {
                result = (await RunManager.Instance.PlayerChoiceSynchronizer
                    .WaitForRemoteChoice(player, choiceId))
                    .AsIndexes();
            }
        }
        finally
        {
            await choiceContext.SignalPlayerChoiceEnded();
        }
        return result;
    }

    public static List<int> BuildFallbackResult(LilyQueueInteractionRequest request, LilyPreRolledDiceController queue)
    {
        int qCount = queue.Queue.Count;
        switch (request.Mode)
        {
            case LilyQueueInteractionMode.DiscardRightmost:
                return request.MinCount == 0 ? new List<int> { 0 } : new List<int> { Math.Min(request.MinCount, qCount) };

            case LilyQueueInteractionMode.FreePick:
                if (request.MinCount == 0)
                {
                    return new List<int>();
                }
                List<int> eligible = new();
                for (int i = 0; i < qCount && eligible.Count < request.MinCount; i++)
                {
                    if (request.CanPickDie == null || request.CanPickDie(i, queue.Queue[i]))
                    {
                        eligible.Add(i);
                    }
                }
                return eligible;

            case LilyQueueInteractionMode.DragSwapTwo:
                return qCount >= 2 ? new List<int> { 0, 1 } : new List<int>();

            case LilyQueueInteractionMode.DragMove:
                if (request.AllowNoOp)
                {
                    return new List<int>();
                }
                for (int src = 0; src < qCount; src++)
                {
                    if (request.CanPickDie != null && !request.CanPickDie(src, queue.Queue[src]))
                    {
                        continue;
                    }
                    for (int dst = qCount - 1; dst >= 0; dst--)
                    {
                        if (request.CanDropAt == null || request.CanDropAt(src, dst))
                        {
                            return new List<int> { src, dst };
                        }
                    }
                }
                return qCount > 0 ? new List<int> { 0, qCount - 1 } : new List<int>();

            case LilyQueueInteractionMode.ClickMoveSingle:
                if (request.AllowNoOp)
                {
                    return new List<int>();
                }
                for (int src = 0; src < qCount; src++)
                {
                    if (request.CanPickDie == null || request.CanPickDie(src, queue.Queue[src]))
                    {
                        return new List<int> { src };
                    }
                }
                return qCount > 0 ? new List<int> { 0 } : new List<int>();

            case LilyQueueInteractionMode.PickEndSlot:
                return new List<int> { 1 };

            case LilyQueueInteractionMode.RewriteOneOrTwenty:
                return Enumerable.Repeat(-1, qCount).ToList();

            default:
                return new List<int>();
        }
    }
}
