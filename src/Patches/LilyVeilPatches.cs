using Godot;
using HarmonyLib;
using Lily.Relics;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Relics;

namespace Lily.Patches;

/// <summary>
/// 头纱 / 安魂 / 葡萄专属补丁：
/// 1) 任意途径将白色头纱替换为黑色头纱时均自动继承进度；
/// 2) 遗物栏右键待选头纱时重新打开强化选择界面；
/// 3) 悬停遗物栏头纱/安魂/葡萄前即时同步动态变量，保证悬浮提示实时准确。
/// </summary>
internal static class LilyVeilPatches
{
    [HarmonyPatch(typeof(RelicCmd), nameof(RelicCmd.Replace))]
    internal static class VeilReplaceInheritancePatch
    {
        [HarmonyPrefix]
        private static void Prefix(RelicModel original, RelicModel replace)
        {
            if (original is WhiteVeil whiteVeil && replace is BlackVeil blackVeil)
            {
                blackVeil.CopyProgressionFrom(whiteVeil);
            }
        }
    }

    [HarmonyPatch(typeof(NRelicInventoryHolder), nameof(NRelicInventoryHolder._Ready))]
    internal static class VeilRightClickReopenPatch
    {
        [HarmonyPostfix]
        private static void Postfix(NRelicInventoryHolder __instance)
        {
            __instance.MouseReleased += inputEvent =>
            {
                if (inputEvent is not InputEventMouseButton { ButtonIndex: MouseButton.Right } mb || mb.Pressed)
                {
                    return;
                }
                if (!GodotObject.IsInstanceValid(__instance) || !__instance.IsVisibleInTree())
                {
                    return;
                }
                if (MegaCrit.Sts2.Core.Nodes.NRun.Instance?.GlobalUi?.TargetManager?.IsInSelection == true)
                {
                    return;
                }
                if (__instance.Relic?.Model is LilyVeilBase veil)
                {
                    LilyVeilBase.TryHandleRightClick(veil);
                }
            };
        }
    }

    [HarmonyPatch(typeof(NRelicInventoryHolder), "OnFocus")]
    internal static class DynamicRelicTooltipRefreshPatch
    {
        [HarmonyPrefix]
        private static void Prefix(NRelicInventoryHolder __instance)
        {
            switch (__instance.Relic?.Model)
            {
                case LilyVeilBase veil:
                    veil.SyncDynamicVars();
                    break;
                case Requiem requiem:
                    requiem.SyncDynamicVars();
                    break;
                case Grape grape:
                    grape.SyncDynamicVars();
                    break;
            }
        }
    }
}
