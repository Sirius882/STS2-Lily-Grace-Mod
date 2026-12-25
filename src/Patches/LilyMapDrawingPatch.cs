using System;
using Godot;
using HarmonyLib;
using Lily.Visuals;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;

namespace Lily.Patches;

/// <summary>将莉莉的地图绘制线（实时绘制、联机同步与读档恢复）替换为黑-红-紫-白渐变画笔，橡皮擦与其他角色保持原样。</summary>
[HarmonyPatch(typeof(NMapDrawings), "CreateLineForPlayer", new[] { typeof(Player), typeof(bool) })]
internal static class LilyMapDrawingPatch
{
    [HarmonyPostfix]
    private static void Postfix(Player? player, bool isErasing, Line2D? __result)
    {
        try
        {
            if (!isErasing && player?.Character is Lily.Core.Lily && __result != null && GodotObject.IsInstanceValid(__result))
            {
                LilyMapBrushVisual.Style(__result);
            }
        }
        catch (Exception)
        {
        }
    }
}
