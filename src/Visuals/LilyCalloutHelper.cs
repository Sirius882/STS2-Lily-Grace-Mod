using System;
using System.Collections.Generic;
using Lily.Core;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.TestSupport;

namespace Lily.Visuals;

/// <summary>
/// 战斗内轻量掷骰结果气泡提示：仅在非测试且 UI 节点树存在时播放，确保单元测试与服务端安全无异常。
/// </summary>
public static class LilyCalloutHelper
{
    // 检定结果不再使用对话气泡弹出（仅保留日志与非检定状态提示）。
    private static readonly HashSet<string> SuppressedCheckResultKeys = new(StringComparer.Ordinal)
    {
        "MISS_CALLOUT",
        "NAT1_MISS_CALLOUT",
        "CRIT_CALLOUT",
        "ROLL_CRIT_CALLOUT",
        "NAT1_REROLL",
        "FOCUS_MAINTAINED",
        "FOCUS_BROKEN",
        "CHARISMA_PRE_PASS",
        "CHARISMA_PRE_CRIT",
        "CHARISMA_IN_PASS",
        "SAVE_PASS",
        "PORTENT_FORCED_ROLL"
    };

    private static bool ShouldShowUiCallout =>
        TestMode.IsOff &&
        LilyEntry.Config.ShowDiceRollCallouts &&
        Godot.Engine.GetMainLoop() != null;

    public static void ShowKey(Creature? speaker, string key, params (string Name, object Value)[] args)
    {
        if (speaker == null || SuppressedCheckResultKeys.Contains(key) || !ShouldShowUiCallout)
        {
            return;
        }
        try
        {
            LocString loc = new("lily_ui", key);
            foreach ((string name, object value) in args)
            {
                switch (value)
                {
                    case string s:
                        loc.Add(name, s);
                        break;
                    case int iv:
                        loc.Add(name, iv);
                        break;
                    case decimal dv:
                        loc.Add(name, dv);
                        break;
                    case bool bv:
                        loc.Add(name, bv);
                        break;
                    case LocString ls:
                        loc.Add(name, ls);
                        break;
                    default:
                        loc.Add(name, value?.ToString() ?? string.Empty);
                        break;
                }
            }
            ThinkCmd.Play(loc, speaker, 1.8);
        }
        catch (Exception ex)
        {
            Log.Debug($"[Lily] Callout skipped cleanly for {key}: {ex.Message}");
        }
    }

    public static void ShowRaw(Creature? speaker, string text, double duration = 1.6)
    {
        if (speaker == null || !ShouldShowUiCallout)
        {
            return;
        }
        try
        {
            LocString loc = new("lily_ui", "GENERIC_RAW");
            if (!loc.Exists())
            {
                Log.Info($"[Lily Roll] {speaker.Name}: {text}");
                return;
            }
            loc.Add("Text", text);
            ThinkCmd.Play(loc, speaker, duration);
        }
        catch
        {
            Log.Info($"[Lily Roll] {speaker.Name}: {text}");
        }
    }
}
