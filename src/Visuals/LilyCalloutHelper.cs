using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Logging;

namespace Lily.Visuals;

/// <summary>
/// 战斗提示辅助：按用户要求不再弹出任何未请求的浮窗气泡消息，仅保留调试日志输出。
/// </summary>
public static class LilyCalloutHelper
{
    public static void ShowKey(Creature? speaker, string key, params (string Name, object Value)[] args)
    {
        if (speaker == null)
        {
            return;
        }
        Log.Debug($"[Lily Callout] {speaker.Name}: {key}" + (args.Length > 0 ? $" ({string.Join(", ", args)})" : string.Empty));
    }

    public static void ShowRaw(Creature? speaker, string text, double duration = 1.6)
    {
        if (speaker == null)
        {
            return;
        }
        Log.Debug($"[Lily Callout] {speaker.Name}: {text}");
    }
}
