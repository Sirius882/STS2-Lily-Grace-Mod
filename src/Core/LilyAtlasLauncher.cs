using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using Godot;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.TestSupport;

namespace Lily.Core;

/// <summary>
/// 定位并调用系统默认浏览器打开随模组发布的独立 Lily 图谱页面（lily_atlas.html）。
/// Locates the bundled standalone Lily Atlas HTML next to the mod files (mods/ or Steam Workshop)
/// and opens it in the player's default web browser across platforms and install paths.
/// </summary>
public static class LilyAtlasLauncher
{
    public const string AtlasFileName = "lily_atlas.html";
    private const string LegacyAtlasFileName = "莉莉体系交互图谱.html";
    private const long OpenCooldownMs = 400;

    private static readonly object OpenGate = new();
    private static long _lastOpenTickMs = long.MinValue;

    public static bool TryOpenAtlas()
    {
        lock (OpenGate)
        {
            long now = System.Environment.TickCount64;
            if (_lastOpenTickMs != long.MinValue && now - _lastOpenTickMs < OpenCooldownMs)
            {
                return false;
            }
            _lastOpenTickMs = now;
        }

        string? htmlPath = FindAtlasHtmlPath();
        if (string.IsNullOrEmpty(htmlPath))
        {
            Log.Warn($"[Lily] Could not locate '{AtlasFileName}' in the Lily mod directory.");
            return false;
        }

        if (TestMode.IsOn)
        {
            Log.Info($"[Lily] TestMode active; resolved Lily Atlas HTML at: {htmlPath}");
            return true;
        }

        return OpenInDefaultBrowser(htmlPath);
    }

    public static string? FindAtlasHtmlPath()
    {
        string[] candidateFileNames = { AtlasFileName, LegacyAtlasFileName };
        foreach (string dir in EnumerateCandidateModDirectories())
        {
            foreach (string fileName in candidateFileNames)
            {
                string candidate = Path.Combine(dir, fileName);
                if (File.Exists(candidate))
                {
                    return Path.GetFullPath(candidate);
                }
            }
        }

        // Last-resort recursive scan inside <game>/mods in case ModManager/Assembly.Location are unavailable.
        string? exeDir = TryGetExecutableDirectory();
        if (!string.IsNullOrEmpty(exeDir))
        {
            string modsDir = Path.Combine(exeDir, "mods");
            if (Directory.Exists(modsDir))
            {
                try
                {
                    foreach (string fileName in candidateFileNames)
                    {
                        string? match = Directory.EnumerateFiles(modsDir, fileName, SearchOption.AllDirectories)
                            .FirstOrDefault();
                        if (!string.IsNullOrEmpty(match) && File.Exists(match))
                        {
                            return Path.GetFullPath(match);
                        }
                    }
                }
                catch (Exception ex)
                {
                    Log.Debug($"[Lily] Fallback mods scan skipped: {ex.Message}");
                }
            }
        }

        return null;
    }

    private static IEnumerable<string> EnumerateCandidateModDirectories()
    {
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);

        static bool TryNormalize(string? rawDir, HashSet<string> seenSet, out string normalized)
        {
            normalized = string.Empty;
            if (string.IsNullOrWhiteSpace(rawDir))
            {
                return false;
            }
            try
            {
                string full = Path.GetFullPath(rawDir);
                if (Directory.Exists(full) && seenSet.Add(full))
                {
                    normalized = full;
                    return true;
                }
            }
            catch
            {
            }
            return false;
        }

        Assembly lilyAssembly = typeof(LilyAtlasLauncher).Assembly;

        // 1. Directory containing lily.dll (accurate for both local mods/ and Steam Workshop installs).
        if (!string.IsNullOrEmpty(lilyAssembly.Location) &&
            TryNormalize(Path.GetDirectoryName(lilyAssembly.Location), seen, out string asmDir))
        {
            yield return asmDir;
        }

        // 2. Loaded Mod entry via AssemblyInfo or ModManager.Mods (handles custom Mod.path).
        Mod? mappedMod = null;
        try
        {
            mappedMod = AssemblyInfo.ModForType(typeof(LilyAtlasLauncher), out _);
        }
        catch
        {
        }
        if (mappedMod != null && TryNormalize(mappedMod.path, seen, out string mappedDir))
        {
            yield return mappedDir;
        }

        List<string> modManagerDirs = new();
        try
        {
            foreach (Mod mod in ModManager.Mods)
            {
                bool matchesId = string.Equals(mod.manifest?.id, LilyEntry.ModId, StringComparison.OrdinalIgnoreCase);
                bool matchesAsm = mod.assemblies.Contains(lilyAssembly);
                if ((matchesId || matchesAsm) && TryNormalize(mod.path, seen, out string modDir))
                {
                    modManagerDirs.Add(modDir);
                }
            }
        }
        catch
        {
        }
        foreach (string dir in modManagerDirs)
        {
            yield return dir;
        }

        // 3. Common relative mods/ subdirectories next to the game executable or AppContext.BaseDirectory.
        string? exeDir = TryGetExecutableDirectory();
        if (!string.IsNullOrEmpty(exeDir))
        {
            if (TryNormalize(Path.Combine(exeDir, "mods", "Lily"), seen, out string modsUpper))
            {
                yield return modsUpper;
            }
            if (TryNormalize(Path.Combine(exeDir, "mods", "lily"), seen, out string modsLower))
            {
                yield return modsLower;
            }
        }

        if (TryNormalize(AppContext.BaseDirectory, seen, out string baseDir))
        {
            yield return baseDir;
        }
    }

    private static string? TryGetExecutableDirectory()
    {
        try
        {
            string exePath = OS.GetExecutablePath();
            if (!string.IsNullOrWhiteSpace(exePath))
            {
                return Path.GetDirectoryName(exePath);
            }
        }
        catch
        {
        }

        try
        {
            string? procPath = System.Environment.ProcessPath;
            if (!string.IsNullOrWhiteSpace(procPath))
            {
                return Path.GetDirectoryName(procPath);
            }
        }
        catch
        {
        }

        return null;
    }

    private static bool OpenInDefaultBrowser(string htmlPath)
    {
        string fullPath = Path.GetFullPath(htmlPath);
        if (!File.Exists(fullPath) ||
            !fullPath.EndsWith(".html", StringComparison.OrdinalIgnoreCase))
        {
            Log.Warn($"[Lily] Refusing to open invalid Atlas path: {fullPath}");
            return false;
        }

        // Windows: ShellExecute handles raw local UTF-16 .html paths cleanly (even with #, %, spaces, CJK).
        // macOS / Linux: pass a properly percent-encoded RFC 3986 file:// URI, with raw path fallback.
        string primaryTarget = OperatingSystem.IsWindows()
            ? fullPath
            : new Uri(fullPath).AbsoluteUri;

        try
        {
            Error err = OS.ShellOpen(primaryTarget);
            if (err == Error.Ok)
            {
                Log.Info($"[Lily] Opened Lily Atlas in default browser: {fullPath}");
                return true;
            }
            Log.Warn($"[Lily] OS.ShellOpen('{primaryTarget}') returned {err}; trying Process.Start fallback.");
        }
        catch (Exception ex)
        {
            Log.Warn($"[Lily] OS.ShellOpen threw: {ex.Message}; trying Process.Start fallback.");
        }

        try
        {
            if (OperatingSystem.IsWindows())
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = fullPath,
                    UseShellExecute = true
                });
            }
            else if (OperatingSystem.IsMacOS())
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "open",
                    ArgumentList = { fullPath },
                    UseShellExecute = false
                });
            }
            else
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "xdg-open",
                    ArgumentList = { fullPath },
                    UseShellExecute = false
                });
            }
            Log.Info($"[Lily] Opened Lily Atlas via process fallback: {fullPath}");
            return true;
        }
        catch (Exception ex)
        {
            Log.Error($"[Lily] Failed to open Lily Atlas HTML '{fullPath}': {ex.Message}");
            return false;
        }
    }
}
