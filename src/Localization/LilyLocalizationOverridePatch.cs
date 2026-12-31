using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;

namespace Lily.Localization;

/// <summary>
/// 本地化表合并补丁：从 PCK 中的 `res://lily/localization/{lang}/` 加载并覆盖/合并词条，
/// 确保 `zhs` 与 `eng` 切换及测试无 PCK 回退场景都能正确解析所有文本与 HoverTip。
/// Merges Lily localization JSON tables (`eng` / `zhs`) on language load so both languages and
/// custom tables like `lily_ui` resolve cleanly.
/// </summary>
[HarmonyPatch(typeof(LocManager))]
internal static class LilyLocalizationOverridePatch
{
    private static readonly string[] SupportedTables =
    {
        "ancients",
        "characters",
        "relics",
        "powers",
        "cards",
        "static_hover_tips",
        "card_keywords",
        "lily_ui",
        "settings_ui"
    };

    [HarmonyPatch("LoadTablesFromPath")]
    [HarmonyPostfix]
    [HarmonyPriority(Priority.Last)]
    private static void MergeLilyTablesPostfix(
        string language,
        bool allowOverride,
        ref (Dictionary<string, LocTable> tables, bool overridesActive, List<LocValidationError> validationErrors) __result)
    {
        if (!allowOverride)
        {
            return;
        }
        ApplyOverridesToDictionary(__result.tables, language);
    }

    public static void ApplyCurrentLanguageOverrides()
    {
        LocManager? instance = LocManager.Instance;
        if (instance == null)
        {
            return;
        }
        string language = instance.Language ?? "eng";
        foreach (string tableName in SupportedTables)
        {
            try
            {
                Dictionary<string, string>? entries = TryReadModTable(language, tableName)
                    ?? (!string.Equals(language, "eng", StringComparison.OrdinalIgnoreCase)
                        ? TryReadModTable("eng", tableName)
                        : null);
                if (entries == null || entries.Count == 0)
                {
                    continue;
                }
                LocTable? table = instance.GetTable(tableName);
                table?.MergeWith(entries);
            }
            catch (Exception ex)
            {
                Log.Debug($"[Lily] Skipped runtime loc table '{tableName}': {ex.Message}");
            }
        }
    }

    private static void ApplyOverridesToDictionary(Dictionary<string, LocTable> tables, string language)
    {
        foreach (string tableName in SupportedTables)
        {
            Dictionary<string, string>? engEntries = TryReadModTable("eng", tableName);
            Dictionary<string, string>? langEntries = string.Equals(language, "eng", StringComparison.OrdinalIgnoreCase)
                ? engEntries
                : TryReadModTable(language, tableName);

            if (tables.TryGetValue(tableName, out LocTable? existing))
            {
                // Merge ONLY the target language's own translations so missing keys continue to use LocTable._fallback (eng CultureInfo)
                if (langEntries != null && langEntries.Count > 0)
                {
                    existing.MergeWith(langEntries);
                }
            }
            else if (langEntries != null || engEntries != null)
            {
                LocTable? fallback = engEntries != null && langEntries != null
                    ? new LocTable(tableName, new Dictionary<string, string>(engEntries))
                    : null;
                tables[tableName] = new LocTable(
                    tableName,
                    new Dictionary<string, string>(langEntries ?? engEntries!),
                    fallback);
            }
        }
    }

    private static Dictionary<string, string>? TryReadModTable(string language, string tableName)
    {
        string resPath = $"res://lily/localization/{language}/{tableName}.json";
        try
        {
            if (Godot.FileAccess.FileExists(resPath))
            {
                using Godot.FileAccess file = Godot.FileAccess.Open(resPath, Godot.FileAccess.ModeFlags.Read);
                if (file != null)
                {
                    string json = file.GetAsText();
                    return JsonSerializer.Deserialize<Dictionary<string, string>>(json);
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"[Lily] Error loading loc resource {resPath}: {ex.Message}");
        }

        // 无 Godot PCK 上下文时（如离线单元测试），尝试相对于程序集目录读取
        try
        {
            string? asmDir = Path.GetDirectoryName(typeof(LilyLocalizationOverridePatch).Assembly.Location);
            if (!string.IsNullOrEmpty(asmDir))
            {
                string diskPath = Path.Combine(asmDir, "lily", "localization", language, $"{tableName}.json");
                if (File.Exists(diskPath))
                {
                    return JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(diskPath));
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"[Lily] Fallback disk loc read failed for {language}/{tableName}: {ex.Message}");
        }

        return null;
    }
}

/// <summary>
/// 在 BaseLib 注入模型内联本地化（如 CharacterLoc）之后再次合并当前语言的 JSON 本地化表，
/// 防止内联回退文本覆盖 zhs/eng 外部表中的词条。
/// </summary>
[HarmonyPatch(typeof(ModelDb), nameof(ModelDb.Init))]
[HarmonyAfter("BaseLib")]
internal static class LilyPostModelDbLocalizationPatch
{
    private static void Postfix()
    {
        LilyLocalizationOverridePatch.ApplyCurrentLanguageOverrides();
    }
}
