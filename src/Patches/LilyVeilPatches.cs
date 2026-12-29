using System;
using System.Collections.Generic;
using System.Reflection;
using Godot;
using HarmonyLib;
using Lily.Relics;
using Lily.Visuals;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Relics;
using MegaCrit.Sts2.Core.Nodes.Screens.GameOverScreen;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;

namespace Lily.Patches;

/// <summary>
/// 头纱 / 安魂 / 葡萄专属补丁：
/// 1) 任意途径将白色头纱替换为黑色头纱时均自动继承进度；
/// 2) 遗物栏右键待选头纱时重新打开强化选择界面；
/// 3) 悬停遗物栏头纱/安魂/葡萄前即时同步动态变量，保证悬浮提示实时准确；
/// 4) 保持打开中的头纱积分选择窗口位于 NOverlayStack 最顶层，避免被奖励/选遗物等后续叠层窗口盖掉。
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

    [HarmonyPatch(typeof(NOverlayStack), nameof(NOverlayStack.Push))]
    internal static class VeilOverlayStackPriorityPatch
    {
        private static readonly AccessTools.FieldRef<NOverlayStack, List<IOverlayScreen>> OverlaysRef =
            AccessTools.FieldRefAccess<NOverlayStack, List<IOverlayScreen>>("_overlays");
        private static readonly AccessTools.FieldRef<NOverlayStack, Control> BackstopRef =
            AccessTools.FieldRefAccess<NOverlayStack, Control>("_backstop");
        private static readonly AccessTools.FieldRef<NOverlayStack, Tween?> BackstopFadeRef =
            AccessTools.FieldRefAccess<NOverlayStack, Tween?>("_backstopFade");
        private static readonly PropertyInfo? StackIsCoveredProp =
            AccessTools.Property(typeof(NOverlayStack), "StackIsCovered");

        private static bool IsStackCovered() =>
            StackIsCoveredProp?.GetValue(null) is true;

        private static void EnsureTopOrdering(NOverlayStack stack, Control topNode, bool stackIsCovered)
        {
            Control? backstop = BackstopRef(stack);
            int childCount = stack.GetChildCount();
            if (childCount > 0)
            {
                stack.MoveChildSafely(topNode, childCount - 1);
            }
            if (backstop != null && GodotObject.IsInstanceValid(backstop))
            {
                if (childCount > 1)
                {
                    stack.MoveChildSafely(backstop, childCount - 2);
                }
                backstop.MouseFilter = Control.MouseFilterEnum.Stop;
                BackstopFadeRef(stack)?.Kill();
                backstop.Modulate = stackIsCovered ? Colors.Transparent : Colors.White;
            }
        }

        internal static void BringToFront(NOverlayStack stack, LilyVeilChoiceOverlay veil)
        {
            if (!GodotObject.IsInstanceValid(stack) || !GodotObject.IsInstanceValid(veil))
            {
                return;
            }
            List<IOverlayScreen> overlays = OverlaysRef(stack);
            IOverlayScreen? prevTop = stack.Peek();
            bool stackIsCovered = IsStackCovered();
            if (!ReferenceEquals(prevTop, veil))
            {
                prevTop?.AfterOverlayHidden();
                if (!overlays.Remove(veil))
                {
                    stack.Push(veil);
                    return;
                }
                overlays.Add(veil);
                EnsureTopOrdering(stack, veil, stackIsCovered);
                if (!stackIsCovered)
                {
                    veil.AfterOverlayShown();
                }
                ActiveScreenContext.Instance.Update();
                stack.EmitSignal(NOverlayStack.SignalName.Changed);
            }
            else
            {
                EnsureTopOrdering(stack, veil, stackIsCovered);
                if (!stackIsCovered)
                {
                    veil.AfterOverlayShown();
                }
            }
        }

        [HarmonyPrefix]
        private static bool Prefix(NOverlayStack __instance, IOverlayScreen screen)
        {
            if (screen is LilyVeilChoiceOverlay or NGameOverScreen)
            {
                return true;
            }
            if (__instance.Peek() is not LilyVeilChoiceOverlay veil ||
                !GodotObject.IsInstanceValid(veil) ||
                veil.IsClosing ||
                veil.IsQueuedForDeletion())
            {
                return true;
            }

            List<IOverlayScreen> overlays = OverlaysRef(__instance);
            Control? backstop = BackstopRef(__instance);
            Node screenNode = (Node)screen;
            bool stackIsCovered = IsStackCovered();

            __instance.AddChildSafely(screenNode);
            int insertIndex = Math.Max(0, overlays.Count - 1);
            overlays.Insert(insertIndex, screen);

            screen.AfterOverlayOpened();
            screen.AfterOverlayHidden();

            int beforeVeilIndex = backstop != null && GodotObject.IsInstanceValid(backstop)
                ? backstop.GetIndex()
                : Math.Max(0, veil.GetIndex());
            __instance.MoveChildSafely(screenNode, beforeVeilIndex);
            EnsureTopOrdering(__instance, veil, stackIsCovered);

            if (!stackIsCovered)
            {
                veil.AfterOverlayShown();
            }
            ActiveScreenContext.Instance.Update();
            __instance.EmitSignal(NOverlayStack.SignalName.Changed);
            Log.Debug($"[Lily Veil] Kept Veil overlay above pushed overlay {screen.GetType().Name}.");
            return false;
        }
    }
}
