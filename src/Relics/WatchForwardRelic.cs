using System;
using System.Collections.Generic;
using System.Linq;
using BaseLib.Abstracts;
using BaseLib.Utils;
using HarmonyLib;
using Lily.Core;
using Lily.Mechanics;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Relics;
using MegaCrit.Sts2.Core.Saves.Runs;
using Vector2 = Godot.Vector2;

namespace Lily.Relics;

/// <summary>
/// 标记接口：从顶栏遗物栏 UI 中隐藏的系统内部持久化遗物。
/// </summary>
public interface ILilyHiddenRelic
{
}

/// <summary>
/// 隐藏持久遗物（Through Their Eyes）：记录全旅途战前魅力检定（CCbB）的永久加值并随存档自动序列化保存。
/// </summary>
[Pool(typeof(LilyRelicPool))]
public sealed class WatchForwardRelic : CustomRelicModel, ILilyHiddenRelic, ILilyPreBattleCharismaBonusProvider
{
    private int _preBattleCharismaBonus;
    private bool _warrantSealed;

    // The card removes itself from the run deck. Its verdict must live
    // on the player, including across a save and a resumed journey.
    [SavedProperty]
    public bool WarrantSealed
    {
        get => _warrantSealed;
        set { AssertMutable(); _warrantSealed = value; }
    }

    public static bool HasWarrant(Player? player) =>
        player?.Relics.OfType<WatchForwardRelic>().Any(r => r.WarrantSealed) == true;

    public override RelicRarity Rarity => RelicRarity.None;

    public override bool IsAllowedInShops => false;

    public override bool IsStackable => false;

    [SavedProperty]
    public int PreBattleCharismaBonus
    {
        get => _preBattleCharismaBonus;
        set
        {
            AssertMutable();
            _preBattleCharismaBonus = Math.Max(0, value);
        }
    }

    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _preBattleCharismaBonus = PreBattleCharismaBonus;
        _warrantSealed = WarrantSealed;
    }

    public int GetPreBattleCharismaBonus(Player player) =>
        IsMutable && Owner == player ? _preBattleCharismaBonus : 0;

    public static WatchForwardRelic GetOrAttach(Player player)
    {
        ArgumentNullException.ThrowIfNull(player);
        WatchForwardRelic? existing = player.Relics.OfType<WatchForwardRelic>().FirstOrDefault();
        if (existing != null)
        {
            return existing;
        }

        WatchForwardRelic created = (WatchForwardRelic)ModelDb.Relic<WatchForwardRelic>().ToMutable();
        player.AddRelicInternal(created, index: -1, silent: true);
        return created;
    }
}

[HarmonyPatch(typeof(NRelicInventory))]
internal static class LilyHiddenRelicInventoryPatches
{
    [HarmonyPrefix]
    [HarmonyPatch("Add", typeof(RelicModel), typeof(bool), typeof(int))]
    private static bool PrefixAdd(
        RelicModel relic,
        ref int index,
        Player? ____player,
        List<NRelicInventoryHolder> ____relicNodes)
    {
        if (relic is ILilyHiddenRelic)
        {
            return false;
        }
        if (index >= 0)
        {
            int visibleIndex = index;
            if (____player != null)
            {
                int limit = Math.Min(index, ____player.Relics.Count);
                visibleIndex = 0;
                for (int i = 0; i < limit; i++)
                {
                    if (____player.Relics[i] is not ILilyHiddenRelic)
                    {
                        visibleIndex++;
                    }
                }
            }
            index = Math.Min(visibleIndex, ____relicNodes.Count);
        }
        return true;
    }

    [HarmonyPrefix]
    [HarmonyPatch("Remove", typeof(RelicModel))]
    private static bool PrefixRemove(RelicModel relic) => relic is not ILilyHiddenRelic;

    [HarmonyPrefix]
    [HarmonyPatch(nameof(NRelicInventory.AnimateRelic), typeof(RelicModel), typeof(Vector2?), typeof(Vector2?))]
    private static bool PrefixAnimateRelic(RelicModel relic) => relic is not ILilyHiddenRelic;
}

[HarmonyPatch(typeof(RelicModel), nameof(RelicModel.IsTradable), MethodType.Getter)]
internal static class LilyHiddenRelicNotTradablePatch
{
    [HarmonyPostfix]
    private static void Postfix(RelicModel __instance, ref bool __result)
    {
        if (__instance is ILilyHiddenRelic)
        {
            __result = false;
        }
    }
}
