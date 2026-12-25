using System;
using BaseLib.Config;
using BaseLib.Patches.Localization;
using BaseLib.Patches.UI;
using BaseLib.Utils;
using HarmonyLib;
using Lily.Localization;
using Lily.Relics;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Models;

namespace Lily.Core;

/// <summary>
/// 莉莉模组显式入口：唯一 ModInitializer，负责注册 Harmony 补丁、遗物图标覆盖、自定义本地化表及配置。
/// </summary>
[ModInitializer(nameof(Init))]
public static class LilyEntry
{
    public const string ModId = "lily";

    private static readonly object InitLock = new();
    private static Harmony? _harmony;
    private static bool _initialized;

    public static LilyModConfig Config { get; private set; } = new();

    public static void Init()
    {
        lock (InitLock)
        {
            if (_initialized)
            {
                return;
            }

            Config = new LilyModConfig();

            try
            {
                Godot.Bridge.ScriptManagerBridge.LookupScriptsInAssembly(typeof(LilyEntry).Assembly);
            }
            catch (Exception ex)
            {
                Log.Warn($"[Lily] ScriptManagerBridge.LookupScriptsInAssembly warning: {ex.Message}");
            }

            _harmony = new Harmony("sts2.lily");
            _harmony.PatchAll(typeof(LilyEntry).Assembly);

            DefaultLoc.Set(ModId, "eng");
            CustomLocTableManager.Register("lily_ui");

            LilyAtlasCedarRelicRegistry.RegisterAll();
            RegisterRelicIcons();
            LilyLocalizationOverridePatch.ApplyCurrentLanguageOverrides();

            try
            {
                ModConfigRegistry.Register(ModId, Config);
            }
            catch (Exception ex)
            {
                Log.Warn($"[Lily] ModConfigRegistry.Register warning (non-fatal if headless): {ex.Message}");
            }

            _initialized = true;
            Log.Info("[Lily] Lily mod initialized successfully (D&D 5e systems & relics registered).");
        }
    }

    private static void RegisterRelicIcons()
    {
        RegisterRelicIcon<WitheredLily>("withered_lily");
        RegisterRelicIcon<LilyInFullBloom>("lily_in_full_bloom");
        RegisterRelicIcon<PerfumeBlendingBottle>("perfume_blending_bottle");
        RegisterRelicIcon<AtlasCedar>("atlas_cedar");
        RegisterRelicIcon<Requiem>("requiem");
        RegisterRelicIcon<LilyCapturedEnemyRelic>("captured_enemy");
        RegisterRelicIcon<WhiteVeil>("white_veil");
        RegisterRelicIcon<BlackVeil>("black_veil");
        RegisterRelicIcon<UneVieARever>("une_vie_a_rever");
        RegisterRelicIcon<Textbook>("textbook");
        RegisterRelicIcon<LeadWeighted20SidedDie>("lead_weighted_20_sided_die");

        // 大西洋雪松专属池及专属遗物图标（代码绘制专属美术资源）
        RegisterRelicIcon<AllIn>("all_in");
        RegisterRelicIcon<TurnSurge>("turn_surge");
        RegisterRelicIcon<SculptPerfumeBlending>("sculpt_perfume_blending");
        RegisterRelicIcon<DreamsFromNetherYears>("dreams_from_nether_years");
        RegisterRelicIcon<Grape>("grape");
        RegisterRelicIcon<Bewilderment>("bewilderment");
        RegisterRelicIcon<WallOfHeart>("wall_of_heart");
        RegisterRelicIcon<GateOfHeart>("gate_of_heart");
        RegisterRelicIcon<GardenInHeart>("garden_in_heart");
        RegisterRelicIcon<Pain>("pain");
        RegisterRelicIcon<UneVieAPeindre>("une_vie_a_peindre");
        RegisterRelicIcon<UneVieAAimer>("une_vie_a_aimer");
        RegisterRelicIcon<Nameplate>("nameplate");
        RegisterRelicIcon<TrainFromThePast>("train_from_the_past");
        RegisterRelicIcon<CriticalVail>("critical_vail");
        RegisterRelicIcon<BlueShirt>("blue_shirt");
        RegisterRelicIcon<DreamWeaving>("dream_weaving");
        RegisterRelicIcon<PerfumersNotes>("perfumers_notes");
        RegisterRelicIcon<WatchForwardRelic>("watch_forward");
        RegisterRelicIcon<LilyPreRolledDiceController>("pre_rolled_dice_controller");
    }

    private static void RegisterRelicIcon<TRelic>(string assetKey) where TRelic : RelicModel
    {
        RelicIconData iconData = new(
            BigIconPath: $"res://lily/images/relics/big/{assetKey}.png",
            PackedIconPath: $"res://lily/images/relics/{assetKey}.png",
            PackedIconOutlinePath: $"res://lily/images/relics/{assetKey}_outline.png");

        RelicImageOverridePatch.AddOverride<TRelic>(iconData);
    }
}
