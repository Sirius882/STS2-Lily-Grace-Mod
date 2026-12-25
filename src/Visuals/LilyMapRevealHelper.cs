using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Lily.Relics;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace Lily.Visuals;

/// <summary>
/// Boss 与精英地图预知辅助（对应 `凋零的百合` 揭示全部 Boss 与 `盛放的百合` 揭示全部 Boss 和精英）。
/// </summary>
public static class LilyMapRevealHelper
{
    private static readonly AccessTools.FieldRef<ActModel, RoomSet>? ActRoomsRef = TryBuildActRoomsRef();
    private static readonly AccessTools.FieldRef<RoomSet, EncounterModel?>? RoomSetBossFieldRef = TryBuildBossFieldRef();

    private static AccessTools.FieldRef<ActModel, RoomSet>? TryBuildActRoomsRef()
    {
        try
        {
            return AccessTools.FieldRefAccess<ActModel, RoomSet>("_rooms");
        }
        catch
        {
            return null;
        }
    }

    private static AccessTools.FieldRef<RoomSet, EncounterModel?>? TryBuildBossFieldRef()
    {
        try
        {
            return AccessTools.FieldRefAccess<RoomSet, EncounterModel?>("_boss");
        }
        catch
        {
            return null;
        }
    }

    public static bool PartyHasBossReveal(IRunState? runState)
    {
        if (runState == null)
        {
            return false;
        }
        Player? local = LocalContext.GetMe(runState);
        if (local != null && (local.Relics.OfType<WitheredLily>().Any() || local.Relics.OfType<LilyInFullBloom>().Any()))
        {
            return true;
        }
        return runState.Players.Any(p => p.Relics.OfType<WitheredLily>().Any() || p.Relics.OfType<LilyInFullBloom>().Any());
    }

    public static bool PartyHasEliteReveal(IRunState? runState)
    {
        if (runState == null)
        {
            return false;
        }
        Player? local = LocalContext.GetMe(runState);
        if (local != null && local.Relics.OfType<LilyInFullBloom>().Any())
        {
            return true;
        }
        return runState.Players.Any(p => p.Relics.OfType<LilyInFullBloom>().Any());
    }

    public static IHoverTip BuildBossForesightHoverTip(IRunState runState, bool includeElites)
    {
        List<string> lines = new();
        for (int i = 0; i < runState.Acts.Count; i++)
        {
            ActModel act = runState.Acts[i];
            List<string> actParts = new();

            if (TryGetActBosses(act, out EncounterModel? boss, out EncounterModel? secondBoss) && boss != null)
            {
                string bossTitle = boss.Title.GetFormattedText();
                if (secondBoss != null)
                {
                    bossTitle = $"{bossTitle} & {secondBoss.Title.GetFormattedText()}";
                }
                string bossLabel = ResolveUi("MAP_FORESIGHT_BOSS", "Boss: [red]{Name}[/red]", ("Name", bossTitle));
                actParts.Add(bossLabel);
            }

            if (includeElites && TryGetRemainingElites(act, out List<string> elites) && elites.Count > 0)
            {
                string eliteLabel = ResolveUi("MAP_FORESIGHT_ELITES", "Elites: [gold]{Names}[/gold]", ("Names", string.Join(", ", elites)));
                actParts.Add(eliteLabel);
            }

            if (actParts.Count > 0)
            {
                string actLabel = act.Title.GetFormattedText();
                lines.Add(ResolveUi("MAP_FORESIGHT_ACT_LINE", "[blue]Act {Index} ({Act})[/blue]: {Details}",
                    ("Index", i + 1), ("Act", actLabel), ("Details", string.Join(" | ", actParts))));
            }
        }

        string headerKey = includeElites ? "BOSS_ELITE_REVEAL_HEADER" : "BOSS_REVEAL_HEADER";
        LocString titleLoc = SafeLocOrLiteral("lily_ui", headerKey, includeElites ? "Boss & Elite Foresight" : "Boss Foresight");
        string body = lines.Count > 0
            ? string.Join("\n", lines)
            : ResolveUi("MAP_FORESIGHT_EMPTY", "All act bosses are not generated yet.");
        return new HoverTip(titleLoc, body);
    }

    public static IHoverTip? BuildNextEliteHoverTip(IRunState? runState)
    {
        if (runState?.Act == null)
        {
            return null;
        }
        if (!TryGetRemainingElites(runState.Act, out List<string> elites) || elites.Count == 0)
        {
            return null;
        }
        LocString title = SafeLocOrLiteral("lily_ui", "BOSS_ELITE_REVEAL_HEADER", "Elite Foresight");
        string body = ResolveUi("MAP_FORESIGHT_NEXT_ELITE", "Next Elite: [gold]{Next}[/gold]\nQueue: {Queue}",
            ("Next", elites[0]), ("Queue", string.Join(" -> ", elites)));
        return new HoverTip(title, body);
    }

    private static string ResolveUi(string key, string fallback, params (string Name, object Value)[] args)
    {
        try
        {
            LocString loc = new("lily_ui", key);
            if (!loc.Exists())
            {
                return fallback;
            }
            foreach ((string name, object val) in args)
            {
                if (val is int iv) loc.Add(name, iv);
                else loc.Add(name, val?.ToString() ?? string.Empty);
            }
            return loc.GetFormattedText();
        }
        catch
        {
            return fallback;
        }
    }

    private static bool TryGetActBosses(ActModel act, out EncounterModel? boss, out EncounterModel? secondBoss)
    {
        boss = null;
        secondBoss = null;
        try
        {
            if (ActRoomsRef != null && RoomSetBossFieldRef != null)
            {
                RoomSet rooms = ActRoomsRef(act);
                if (RoomSetBossFieldRef(rooms) == null)
                {
                    return false;
                }
            }
            boss = act.BossEncounter;
            secondBoss = act.SecondBossEncounter;
            return boss != null;
        }
        catch
        {
            return false;
        }
    }

    private static bool TryGetRemainingElites(ActModel act, out List<string> eliteNames)
    {
        eliteNames = new List<string>();
        try
        {
            if (ActRoomsRef == null)
            {
                return false;
            }
            RoomSet rooms = ActRoomsRef(act);
            if (rooms.eliteEncounters.Count == 0)
            {
                return false;
            }

            int start = Math.Max(0, rooms.eliteEncountersVisited);
            for (int i = 0; i < rooms.eliteEncounters.Count; i++)
            {
                int idx = (start + i) % rooms.eliteEncounters.Count;
                eliteNames.Add(rooms.eliteEncounters[idx].Title.GetFormattedText());
            }
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static LocString SafeLocOrLiteral(string table, string key, string fallback)
    {
        LocString loc = new(table, key);
        if (loc.Exists())
        {
            return loc;
        }
        LocString lit = new("static_hover_tips", "LILY-CHARISMA_CHECK.title");
        return lit.Exists() ? lit : loc;
    }
}
