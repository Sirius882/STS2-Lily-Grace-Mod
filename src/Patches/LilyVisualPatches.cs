using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using Lily.Cards;
using Lily.Core;
using Lily.Relics;
using Lily.Visuals;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.UI;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Events.Custom;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.Blitz;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using MegaCrit.Sts2.Core.Nodes.Screens.Dread;
using MegaCrit.Sts2.Core.Nodes.Screens.GameOverScreen;
using MegaCrit.Sts2.Core.Nodes.Screens.RunHistoryScreen;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;

namespace Lily.Patches;

/// <summary>
/// 莉莉全场景通用动态形象补丁：
/// 1) 战斗与战斗事件（NCreature）：接管视觉并同步缩放/朝向/死亡；
/// 2) 火堆（NRestSiteRoom）：隐藏 Necrobinder/Osty Spine，放置莉莉动态形象并同步左右镜像；
/// 3) 商店（NMerchantRoom / NStandardMerchantRoom / NBlitzMerchantRoom）：隐藏占位 Spine，放置莉莉动态形象；
/// 4) 假商店（NFakeMerchant）：隐藏占位 Body，放置莉莉动态形象；
/// 5) 死亡与结算（NCreature.StartDeathAnim / NGameOverScreen）：在战斗死亡与非战斗 Game Over 持续展示莉莉形象。
/// </summary>
internal static class LilyVisualPatches
{
    internal const string CombatSyncNodeName = "LilyCreatureVisualSync";
    internal const string RestNodeName = "LilyRestBody";
    internal const string MerchantNodeName = "LilyMerchantBody";
    internal const string FakeMerchantNodeName = "LilyFakeMerchantBody";
    internal const string GameOverNodeName = "LilyGameOverBody";

    // Leave a clear line from the hand to the enemies. The native play tween,
    // card scale, pile ownership, targeting and peek behaviour stay intact.
    [HarmonyPatch(typeof(PileTypeExtensions), nameof(PileTypeExtensions.GetTargetPosition))]
    internal static class PlayAboveTrajectory
    {
        private static void Postfix(PileType pileType, NCard? node, ref Vector2 __result)
        {
            if (pileType != PileType.Play || node?.Model is not Lily.Cards.LilyCardModel card ||
                LilyScores.Find(card) == Score.None || !CombatManager.Instance.IsInProgress ||
                NCombatRoom.Instance?.Ui?.PlayContainer is not { } panel) return;
            float center = Mathf.Max(88f + node.Size.Y * .4f, panel.Size.Y * .246f);
            __result.Y = Mathf.Min(__result.Y, center - node.Size.Y * .5f);
        }
    }

    // CombatHistory appends the actual damage immediately before the number
    // is created. No extra hit for a failed roll or a predicted target.
    [HarmonyPatch(typeof(CombatHistory), nameof(CombatHistory.DamageReceived))]
    internal static class DamageAccentPatch
    {
        private static void Postfix(Creature receiver, Creature? dealer, DamageResult result, CardModel? cardSource)
        {
            if (cardSource is not Lily.Cards.LilyCardModel || receiver == dealer) return;
            try { LilyCreatureVisualSync.For(dealer)?.Contact(receiver, result, cardSource); }
            catch (Exception ex) { GD.PushWarning("[Lily] Contact: " + ex.Message); }
        }
    }

    internal static void HideBodyChildren(Node? body)
    {
        if (body == null || !GodotObject.IsInstanceValid(body))
            return;

        foreach (Node child in body.GetChildren())
        {
            if (child is CanvasItem ci)
                ci.Visible = false;
        }
    }

    internal static void HideSpineChildren(Node? container)
    {
        if (container == null || !GodotObject.IsInstanceValid(container))
            return;

        foreach (Node child in container.GetChildren())
        {
            if (child is Node2D n2d && n2d.GetClass() == "SpineSprite")
                n2d.Visible = false;
        }
    }

    internal static Control? GetBoundsNode(NCreatureVisuals visuals)
    {
        Control? bounds = visuals.GetNodeOrNull<Control>("%Bounds");
        if (bounds != null && GodotObject.IsInstanceValid(bounds))
            return bounds;

        Node? sc = visuals.GetNodeOrNull<Node>("ScaleContainer");
        if (sc != null && GodotObject.IsInstanceValid(sc))
        {
            Control? nested = sc.GetNodeOrNull<Control>("Bounds") ?? sc.GetNodeOrNull<Control>("%Bounds");
            if (nested != null && GodotObject.IsInstanceValid(nested))
                return nested;
        }

        return visuals.GetNodeOrNull<Control>("Bounds");
    }

    internal static LilyAnimatedBody? AttachToCreatureVisuals(
        NCreatureVisuals visuals,
        string nodeName,
        bool flipH,
        float fallbackHeight = 300f)
    {
        if (!GodotObject.IsInstanceValid(visuals))
            return null;

        LilyAnimatedBody? existing = visuals.GetNodeOrNull<LilyAnimatedBody>(nodeName);
        if (existing != null && GodotObject.IsInstanceValid(existing))
            return existing;

        Control? bounds = GetBoundsNode(visuals);
        Vector2 size = bounds != null && GodotObject.IsInstanceValid(bounds) ? bounds.Size : Vector2.Zero;
        if (size.X <= 1f || size.Y <= 1f)
            size = new Vector2(210f, fallbackHeight);

        Vector2 localPos = bounds != null && GodotObject.IsInstanceValid(bounds)
            ? (bounds.GetParent() == visuals ? bounds.Position : visuals.ToLocal(bounds.GlobalPosition))
            : new Vector2(-size.X * 0.5f, -size.Y);

        var animBody = new LilyAnimatedBody
        {
            Name = nodeName,
            LayoutHeight = size.Y,
            FacingLeft = flipH,
            Position = localPos + new Vector2(size.X * 0.5f, size.Y),
        };
        visuals.AddChild(animBody);
        if (!animBody.EnsureLoaded())
        {
            animBody.QueueFree();
            return null;
        }

        HideBodyChildren(visuals.GetNodeOrNull<Node2D>("%Visuals"));
        Node2D? phobia = visuals.GetNodeOrNull<Node2D>("%PhobiaModeVisuals");
        if (phobia != null && GodotObject.IsInstanceValid(phobia))
            phobia.Visible = false;

        return animBody;
    }

    [HarmonyPatch(typeof(NCreature), nameof(NCreature._Ready))]
    internal static class CreatureReadyPatch
    {
        [HarmonyPostfix]
        private static void Postfix(NCreature __instance)
        {
            try
            {
                Creature? creature = __instance?.Entity;
                if (creature == null || !creature.IsPlayer || creature.Player?.Character is not Core.Lily)
                    return;

                NCreatureVisuals? visuals = __instance!.Visuals;
                if (visuals == null || !GodotObject.IsInstanceValid(visuals))
                    return;

                LilyCreatureVisualSync? sync = visuals.GetNodeOrNull<LilyCreatureVisualSync>(CombatSyncNodeName);
                if (sync == null || !GodotObject.IsInstanceValid(sync))
                {
                    sync = new LilyCreatureVisualSync { Name = CombatSyncNodeName };
                    visuals.AddChild(sync);
                }

                sync.Bind(__instance);
            }
            catch { }
        }
    }

    [HarmonyPatch(typeof(NCreature), nameof(NCreature.StartDeathAnim))]
    internal static class CreatureDeathAnimPatch
    {
        [HarmonyPrefix]
        private static void Prefix(NCreature __instance)
        {
            try
            {
                if (__instance?.Entity?.Player?.Character is not Core.Lily)
                    return;

                NCreatureVisuals? visuals = __instance.Visuals;
                if (visuals != null && GodotObject.IsInstanceValid(visuals))
                {
                    if (visuals.FormVfxHolder != null)
                        visuals.RemoveFormVfx();

                    visuals.GetNodeOrNull<LilyCreatureVisualSync>(CombatSyncNodeName)?.MarkDead();
                }

                if (__instance.Entity.Player != null)
                    SfxCmd.PlayDeath(__instance.Entity.Player);
            }
            catch { }
        }

        [HarmonyPostfix]
        private static void Postfix(NCreature __instance, ref float __result)
        {
            try
            {
                if (__instance?.Entity?.Player?.Character is Core.Lily)
                    __result = 0f;
            }
            catch { }
        }
    }

    [HarmonyPatch(typeof(NCreature), nameof(NCreature.SetAnimationTrigger))]
    internal static class CreatureAnimTriggerPatch
    {
        [HarmonyPostfix]
        private static void Postfix(NCreature __instance, string trigger)
        {
            try
            {
                if (__instance?.Entity?.Player?.Character is not Core.Lily)
                    return;

                if (string.Equals(trigger, "Dead", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(trigger, "Die", StringComparison.OrdinalIgnoreCase))
                {
                    __instance.Visuals?.GetNodeOrNull<LilyCreatureVisualSync>(CombatSyncNodeName)?.MarkDead();
                }
                else if (string.Equals(trigger, "Revive", StringComparison.OrdinalIgnoreCase))
                {
                    __instance.Visuals?.GetNodeOrNull<LilyCreatureVisualSync>(CombatSyncNodeName)?.ClearDead();
                }
                else
                {
                    __instance.Visuals?.GetNodeOrNull<LilyCreatureVisualSync>(CombatSyncNodeName)?.HandleGameTrigger(trigger);
                }
            }
            catch { }
        }
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.BeforeCardPlayed))]
    internal static class BeforeCardPlayedAnimPatch
    {
        [HarmonyPostfix]
        private static void Postfix(ref Task __result, ICombatState combatState, CardPlay cardPlay)
        {
            _ = combatState;
            if (cardPlay.Card == null || cardPlay.Player?.Character is not Core.Lily)
                return;
            __result = DispatchAsync(__result, cardPlay);
        }

        private static async Task DispatchAsync(Task original, CardPlay cardPlay)
        {
            await (original ?? Task.CompletedTask);
            try
            {
                Player? player = cardPlay.Player;
                if (player?.Character is not Core.Lily)
                    return;

                Creature? creature = player.Creature;
                if (creature == null || creature.IsDead)
                    return;

                NCreature? creatureNode = NCombatRoom.Instance?.GetCreatureNode(creature);
                LilyCreatureVisualSync? sync = creatureNode?.Visuals?.GetNodeOrNull<LilyCreatureVisualSync>(CombatSyncNodeName);
                if (sync == null || !GodotObject.IsInstanceValid(sync))
                    return;

                if (sync.PreparePerformance(cardPlay))
                {
                    var score = LilyScores.Find(cardPlay.Card);
                    if (!score.NativeAttack()) await sync.WaitForImpact(score);
                    return;
                }

                if (cardPlay.Card is Lily.Cards.LilyRpg)
                {
                    sync.PlayAction(LilyBattleVideo.RpgClip);
                    return;
                }

                switch (cardPlay.Card.Type)
                {
                    case CardType.Attack:
                        // AttackCommand starts the animation immediately before the damage wait.
                        // These two attacks resolve perfume saves or kills directly instead.
                        if (!sync.UsesOpenBone || cardPlay.Card is Lily.Cards.LilyExtraction or Lily.Cards.LilyPerfumeOfDeath)
                            sync.PlayAction(LilyBattleVideo.AttackClip);
                        break;
                    case CardType.Skill:
                    case CardType.Power:
                        sync.PlayAction(LilyBattleVideo.SkillAndPowerClip);
                        break;
                }
            }
            catch (Exception ex) { GD.PushWarning($"[Lily] Performance dispatch: {ex}"); }
        }
    }

    [HarmonyPatch(typeof(NRunHistoryPlayerIcon), nameof(NRunHistoryPlayerIcon._Ready))]
    internal static class RunHistoryPlayerIconPatch
    {
        [HarmonyPostfix]
        private static void Postfix(NRunHistoryPlayerIcon __instance)
        {
            try
            {
                TextureRect? icon = __instance.GetNodeOrNull<TextureRect>("%Icon");
                if (icon != null && GodotObject.IsInstanceValid(icon))
                {
                    icon.ExpandMode = TextureRect.ExpandModeEnum.FitWidth;
                    icon.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
                }
            }
            catch { }
        }
    }

    [HarmonyPatch(typeof(NCard), nameof(NCard.UpdateVisuals))]
    internal static class CardFrameMaterialPatch
    {
        private static readonly Color LightFrameTextColor = new("24232A");
        private static readonly Color DefaultDescriptionShadowColor = new("00000040");

        private static readonly AccessTools.FieldRef<NCard, TextureRect> FrameRef =
            AccessTools.FieldRefAccess<NCard, TextureRect>("_frame");

        private static readonly AccessTools.FieldRef<NCard, MegaRichTextLabel> DescriptionLabelRef =
            AccessTools.FieldRefAccess<NCard, MegaRichTextLabel>("_descriptionLabel");

        private static readonly ConditionalWeakTable<NCard, object> StyledDescriptionNodes = new();

        private static void RestoreDescriptionAppearance(NCard node)
        {
            if (!StyledDescriptionNodes.TryGetValue(node, out _))
                return;

            try
            {
                MegaRichTextLabel descriptionLabel = DescriptionLabelRef(node);
                if (GodotObject.IsInstanceValid(descriptionLabel))
                {
                    descriptionLabel.AddThemeColorOverride(ThemeConstants.RichTextLabel.DefaultColor, StsColors.cream);
                    descriptionLabel.AddThemeColorOverride(ThemeConstants.RichTextLabel.FontShadowColor, DefaultDescriptionShadowColor);
                }
            }
            finally
            {
                StyledDescriptionNodes.Remove(node);
            }
        }

        [HarmonyPostfix]
        private static void Postfix(NCard __instance)
        {
            try
            {
                if (!GodotObject.IsInstanceValid(__instance))
                    return;

                if (__instance.Model is not CardModel card || card.Pool is not LilyCardPool)
                {
                    RestoreDescriptionAppearance(__instance);
                    return;
                }

                // 莉莉卡框下框为浅白银底色，可见卡面且非远古卡时切换深灰炭色说明文本以保持清晰可读性
                MegaRichTextLabel descriptionLabel = DescriptionLabelRef(__instance);
                if (GodotObject.IsInstanceValid(descriptionLabel))
                {
                    bool useDarkText = __instance.Visibility == ModelVisibility.Visible
                        && card.Rarity != CardRarity.Ancient;
                    if (useDarkText)
                    {
                        descriptionLabel.AddThemeColorOverride(ThemeConstants.RichTextLabel.DefaultColor, LightFrameTextColor);
                        descriptionLabel.AddThemeColorOverride(ThemeConstants.RichTextLabel.FontShadowColor, StsColors.transparentBlack);
                        if (!StyledDescriptionNodes.TryGetValue(__instance, out _))
                            StyledDescriptionNodes.Add(__instance, new object());
                    }
                    else
                    {
                        RestoreDescriptionAppearance(__instance);
                    }
                }

                if (card.Rarity == CardRarity.Ancient)
                    return;

                TextureRect frame = FrameRef(__instance);
                if (GodotObject.IsInstanceValid(frame))
                {
                    frame.Texture = card.Frame;
                    frame.Material = null;
                }
            }
            catch { }
        }
    }

    /// <summary>
    /// 为「梅塔的干预」选怪卡片注入目标怪物的离屏静态战斗形象（与捕获遗物图标同源），
    /// 并在后台捕获完成后自动刷新仍处于显示中的卡片贴图。
    /// </summary>
    [HarmonyPatch(typeof(NCard))]
    internal static class MonsterChoiceCardPortraitPatch
    {
        private static readonly AccessTools.FieldRef<NCard, TextureRect> PortraitRef =
            AccessTools.FieldRefAccess<NCard, TextureRect>("_portrait");

        [HarmonyPatch("UpdatePortrait")]
        [HarmonyPostfix]
        private static void UpdatePortraitPostfix(NCard __instance)
        {
            ApplyCapturedMonsterPortrait(__instance);
        }

        [HarmonyPatch(nameof(NCard.SetPortraitTexture))]
        [HarmonyPostfix]
        private static void SetPortraitTexturePostfix(NCard __instance)
        {
            ApplyCapturedMonsterPortrait(__instance);
        }

        internal static void RefreshChoiceCardPortrait(NCard card)
        {
            ApplyCapturedMonsterPortrait(card);
        }

        private static void ApplyCapturedMonsterPortrait(NCard cardNode)
        {
            try
            {
                if (!GodotObject.IsInstanceValid(cardNode) ||
                    cardNode.Model is not LilyMetasInterventionMonsterChoice choice ||
                    choice.SelectedMonster == null)
                {
                    return;
                }

                TextureRect portrait = PortraitRef(cardNode);
                if (!GodotObject.IsInstanceValid(portrait))
                {
                    return;
                }

                LilyMonsterIconCache.RegisterLiveNode(cardNode);
                if (LilyMonsterIconCache.TryGetTextures(
                        choice.SelectedMonster.Id.Entry,
                        out _,
                        out _,
                        out Texture2D bigIcon))
                {
                    portrait.Texture = bigIcon;
                    portrait.QueueRedraw();
                }
            }
            catch
            {
            }
        }
    }

    /// <summary>
    /// 在莉莉消耗调香瓶（PB）的卡牌左侧常规能量图标旁，复用原版储君星能图标槽位（StarIcon / StarLabel）
    /// 显示调香瓶遗物图标与所需瓶数（含升级减费绿字、梦铃减费绿字、花满梦土 X≥3 蓝字与不足红字）。
    /// </summary>
    [HarmonyPatch(typeof(NCard))]
    internal static class PerfumeBottleCardCostVisualPatch
    {
        private const string PerfumeBottleIconPath = "res://lily/images/relics/perfume_blending_bottle.png";
        private static readonly Color DefaultBottleOutlineColor = new("1D243CE6");

        private static readonly AccessTools.FieldRef<NCard, TextureRect> EnergyIconRef =
            AccessTools.FieldRefAccess<NCard, TextureRect>("_energyIcon");

        private static readonly AccessTools.FieldRef<NCard, TextureRect> StarIconRef =
            AccessTools.FieldRefAccess<NCard, TextureRect>("_starIcon");

        private static readonly AccessTools.FieldRef<NCard, MegaLabel> StarLabelRef =
            AccessTools.FieldRefAccess<NCard, MegaLabel>("_starLabel");

        private static readonly AccessTools.FieldRef<NCard, TextureRect> UnplayableStarIconRef =
            AccessTools.FieldRefAccess<NCard, TextureRect>("_unplayableStarIcon");

        private sealed class StarLayoutSnapshot
        {
            public float StarLeft, StarTop, StarRight, StarBottom;
            public Vector2 StarPivot;
            public float LabelLeft, LabelTop, LabelRight, LabelBottom;
            public int MinFontSize, MaxFontSize;
            public int OutlineSize, ShadowOutlineSize;
            public bool HadOutlineOverride, HadShadowOutlineOverride;
            public int OriginalChildIndex;
            public bool AppliedBottleLayout;
        }

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<NCard, StarLayoutSnapshot> StarLayouts = new();

        private static StarLayoutSnapshot CaptureStarLayout(NCard card, TextureRect starIcon, MegaLabel starLabel)
        {
            if (StarLayouts.TryGetValue(card, out StarLayoutSnapshot? existing))
            {
                return existing;
            }
            StarLayoutSnapshot snap = new()
            {
                StarLeft = starIcon.OffsetLeft,
                StarTop = starIcon.OffsetTop,
                StarRight = starIcon.OffsetRight,
                StarBottom = starIcon.OffsetBottom,
                StarPivot = starIcon.PivotOffset,
                LabelLeft = starLabel.OffsetLeft,
                LabelTop = starLabel.OffsetTop,
                LabelRight = starLabel.OffsetRight,
                LabelBottom = starLabel.OffsetBottom,
                MinFontSize = starLabel.MinFontSize,
                MaxFontSize = starLabel.MaxFontSize,
                HadOutlineOverride = starLabel.HasThemeConstantOverride("outline_size"),
                OutlineSize = starLabel.GetThemeConstant("outline_size"),
                HadShadowOutlineOverride = starLabel.HasThemeConstantOverride("shadow_outline_size"),
                ShadowOutlineSize = starLabel.GetThemeConstant("shadow_outline_size"),
                OriginalChildIndex = starIcon.GetIndex(),
                AppliedBottleLayout = false
            };
            StarLayouts.Add(card, snap);
            return snap;
        }

        private static void ApplyBottleStarLayout(NCard card, TextureRect starIcon, MegaLabel starLabel, TextureRect unplayableStarIcon)
        {
            StarLayoutSnapshot snap = CaptureStarLayout(card, starIcon, starLabel);
            // 瓶子图标略微放大（80x80），置于常规能量图标之前，允许瓶口略被百合花瓣遮盖。
            if (starIcon.GetParent() is Node parent)
            {
                TextureRect energyIcon = EnergyIconRef(card);
                if (GodotObject.IsInstanceValid(energyIcon) && energyIcon.GetParent() == parent)
                {
                    int targetIndex = energyIcon.GetIndex();
                    if (starIcon.GetIndex() > targetIndex)
                    {
                        parent.MoveChild(starIcon, targetIndex);
                    }
                }
            }
            starIcon.OffsetLeft = -190f;
            starIcon.OffsetTop = -189f;
            starIcon.OffsetRight = -110f;
            starIcon.OffsetBottom = -109f;
            starIcon.PivotOffset = new Vector2(40f, 40f);

            // perfume_blending_bottle.png (128x128) 瓶肚中心在 (60.5, 88) ≈ (0.473, 0.688)，对应 80x80 内相对中心偏移 (-2.2, +15)。
            starLabel.OffsetLeft = -21f;
            starLabel.OffsetTop = -3f;
            starLabel.OffsetRight = 17f;
            starLabel.OffsetBottom = 31f;
            starLabel.MinFontSize = 18;
            starLabel.MaxFontSize = 26;
            starLabel.AddThemeConstantOverride("outline_size", 10);
            starLabel.AddThemeConstantOverride("shadow_outline_size", 10);

            if (GodotObject.IsInstanceValid(unplayableStarIcon))
            {
                unplayableStarIcon.OffsetLeft = 14f;
                unplayableStarIcon.OffsetTop = 28f;
                unplayableStarIcon.OffsetRight = 62f;
                unplayableStarIcon.OffsetBottom = 76f;
            }
            snap.AppliedBottleLayout = true;
        }

        private static void RestoreVanillaStarLayout(NCard card, TextureRect starIcon, MegaLabel starLabel, TextureRect unplayableStarIcon)
        {
            if (!StarLayouts.TryGetValue(card, out StarLayoutSnapshot? snap) || !snap.AppliedBottleLayout)
            {
                return;
            }
            starIcon.OffsetLeft = snap.StarLeft;
            starIcon.OffsetTop = snap.StarTop;
            starIcon.OffsetRight = snap.StarRight;
            starIcon.OffsetBottom = snap.StarBottom;
            starIcon.PivotOffset = snap.StarPivot;
            if (starIcon.GetParent() is Node parent)
            {
                int restoreIdx = Math.Clamp(snap.OriginalChildIndex, 0, Math.Max(0, parent.GetChildCount() - 1));
                if (starIcon.GetIndex() != restoreIdx)
                {
                    parent.MoveChild(starIcon, restoreIdx);
                }
            }
            starLabel.OffsetLeft = snap.LabelLeft;
            starLabel.OffsetTop = snap.LabelTop;
            starLabel.OffsetRight = snap.LabelRight;
            starLabel.OffsetBottom = snap.LabelBottom;
            starLabel.MinFontSize = snap.MinFontSize;
            starLabel.MaxFontSize = snap.MaxFontSize;
            if (snap.HadOutlineOverride)
                starLabel.AddThemeConstantOverride("outline_size", snap.OutlineSize);
            else
                starLabel.RemoveThemeConstantOverride("outline_size");
            if (snap.HadShadowOutlineOverride)
                starLabel.AddThemeConstantOverride("shadow_outline_size", snap.ShadowOutlineSize);
            else
                starLabel.RemoveThemeConstantOverride("shadow_outline_size");
            if (GodotObject.IsInstanceValid(unplayableStarIcon))
            {
                unplayableStarIcon.OffsetLeft = 5f;
                unplayableStarIcon.OffsetTop = 5f;
                unplayableStarIcon.OffsetRight = 53f;
                unplayableStarIcon.OffsetBottom = 53f;
            }
            snap.AppliedBottleLayout = false;
        }

        private static readonly AccessTools.FieldRef<NCard, TextureRect> UnplayableEnergyIconRef =
            AccessTools.FieldRefAccess<NCard, TextureRect>("_unplayableEnergyIcon");

        private static readonly AccessTools.FieldRef<NCard, Control> EnchantmentTabRef =
            AccessTools.FieldRefAccess<NCard, Control>("_enchantmentTab");

        private static readonly AccessTools.FieldRef<NCard, Vector2> DefaultEnchantmentPositionRef =
            AccessTools.FieldRefAccess<NCard, Vector2>("_defaultEnchantmentPosition");

        private static readonly AccessTools.FieldRef<NCard, bool> PretendCardCanBePlayedRef =
            AccessTools.FieldRefAccess<NCard, bool>("_pretendCardCanBePlayed");

        private static readonly System.Threading.AsyncLocal<CardPreviewMode?> CurrentUpdatePreviewMode = new();

        private static Texture2D? _vanillaStarTexture;
        private static Texture2D? _bottleIconTexture;

        private static Texture2D? GetBottleIconTexture()
        {
            if (_bottleIconTexture == null || !GodotObject.IsInstanceValid(_bottleIconTexture))
            {
                _bottleIconTexture = ResourceLoader.Load<Texture2D>(PerfumeBottleIconPath, null, ResourceLoader.CacheMode.Reuse);
            }
            return _bottleIconTexture;
        }

        private static void EnsureVanillaStarTextureCaptured(TextureRect starIcon)
        {
            Texture2D? bottleTex = GetBottleIconTexture();
            if (_vanillaStarTexture == null &&
                starIcon.Texture != null &&
                GodotObject.IsInstanceValid(starIcon.Texture) &&
                !ReferenceEquals(starIcon.Texture, bottleTex))
            {
                _vanillaStarTexture = starIcon.Texture;
            }
        }

        [HarmonyPatch(nameof(NCard.UpdateVisuals))]
        [HarmonyPrefix]
        private static void UpdateVisualsPrefix(CardPreviewMode previewMode, out CardPreviewMode? __state)
        {
            __state = CurrentUpdatePreviewMode.Value;
            CurrentUpdatePreviewMode.Value = previewMode;
        }

        [HarmonyPatch(nameof(NCard.UpdateVisuals))]
        [HarmonyPostfix]
        [HarmonyPriority(Priority.Last)]
        [HarmonyAfter(
            "sts2.aemeath.ww",
            "sts2.denia",
            "com.ritsukage.sts2-RitsuLib",
            "com.ritsukage.sts2-RitsuLib.framework-core")]
        private static void UpdateVisualsPostfix(NCard __instance, PileType pileType)
        {
            ApplyPerfumeBottleCostVisuals(__instance, pileType);
        }

        [HarmonyPatch(nameof(NCard.UpdateVisuals))]
        [HarmonyFinalizer]
        private static void UpdateVisualsFinalizer(CardPreviewMode? __state)
        {
            CurrentUpdatePreviewMode.Value = __state;
        }

        [HarmonyPatch("UpdateStarCostVisuals")]
        [HarmonyPrefix]
        private static bool UpdateStarCostVisualsPrefix(NCard __instance, PileType pileType)
        {
            return ApplyPerfumeBottleCostVisuals(__instance, pileType);
        }

        private static bool ApplyPerfumeBottleCostVisuals(NCard __instance, PileType pileType)
        {
            if (!GodotObject.IsInstanceValid(__instance))
            {
                return true;
            }

            TextureRect starIcon = StarIconRef(__instance);
            if (!GodotObject.IsInstanceValid(starIcon))
            {
                return true;
            }

            EnsureVanillaStarTextureCaptured(starIcon);

            Texture2D? bottleTex = GetBottleIconTexture();
            MegaLabel starLabel = StarLabelRef(__instance);
            TextureRect unplayableStarIcon = UnplayableStarIconRef(__instance);
            if (__instance.Model is not LilyCardModel lilyCard || !lilyCard.HasPerfumeBottleCost)
            {
                if (_vanillaStarTexture != null &&
                    GodotObject.IsInstanceValid(_vanillaStarTexture) &&
                    bottleTex != null &&
                    ReferenceEquals(starIcon.Texture, bottleTex))
                {
                    starIcon.Texture = _vanillaStarTexture;
                }
                RestoreVanillaStarLayout(__instance, starIcon, starLabel, unplayableStarIcon);
                return true;
            }

            if (__instance.Visibility != ModelVisibility.Visible)
            {
                if (_vanillaStarTexture != null &&
                    GodotObject.IsInstanceValid(_vanillaStarTexture) &&
                    bottleTex != null &&
                    ReferenceEquals(starIcon.Texture, bottleTex))
                {
                    starIcon.Texture = _vanillaStarTexture;
                }
                RestoreVanillaStarLayout(__instance, starIcon, starLabel, unplayableStarIcon);
                starLabel.SetTextAutoSize(string.Empty);
                starIcon.Visible = false;
                starLabel.AddThemeColorOverride(ThemeConstants.Label.FontColor, StsColors.cream);
                starLabel.AddThemeColorOverride(ThemeConstants.Label.FontOutlineColor, lilyCard.Pool.EnergyOutlineColor);
                if (GodotObject.IsInstanceValid(unplayableStarIcon))
                {
                    unplayableStarIcon.Visible = false;
                }
                return false;
            }

            if (bottleTex != null && GodotObject.IsInstanceValid(bottleTex))
            {
                starIcon.Texture = bottleTex;
            }
            ApplyBottleStarLayout(__instance, starIcon, starLabel, unplayableStarIcon);

            bool isUpgradePreview = CurrentUpdatePreviewMode.Value == CardPreviewMode.Upgrade ||
                                    lilyCard.UpgradePreviewType.IsPreview();
            bool useCombatEffectiveCost = pileType == PileType.Hand &&
                                          !isUpgradePreview &&
                                          lilyCard.CombatState != null;

            int baseCost = lilyCard.GetBasePerfumeBottleCost();
            int displayCost = useCombatEffectiveCost
                ? lilyCard.GetEffectivePerfumeBottleCost()
                : baseCost;

            starLabel.SetTextAutoSize(displayCost.ToString());
            starIcon.Visible = displayCost >= 0;

            bool pretendCanBePlayed = PretendCardCanBePlayedRef(__instance);
            Color fontColor = StsColors.cream;
            Color outlineColor = DefaultBottleOutlineColor;

            if (isUpgradePreview && lilyCard.WasPerfumeBottleCostReducedByUpgrade)
            {
                fontColor = StsColors.green;
                outlineColor = StsColors.energyGreenOutline;
            }
            else if (pileType == PileType.Hand && lilyCard.CombatState != null)
            {
                if (!pretendCanBePlayed && lilyCard.IsPerfumeBottleCostMissing())
                {
                    fontColor = StsColors.red;
                    outlineColor = StsColors.unplayableEnergyCostOutline;
                }
                else if (displayCost < baseCost)
                {
                    fontColor = StsColors.green;
                    outlineColor = StsColors.energyGreenOutline;
                }
                else if (displayCost > lilyCard.CanonicalPerfumeBottleCost)
                {
                    fontColor = StsColors.energyBlue;
                    outlineColor = StsColors.energyBlueOutline;
                }
            }

            starLabel.AddThemeColorOverride(ThemeConstants.Label.FontColor, fontColor);
            starLabel.AddThemeColorOverride(ThemeConstants.Label.FontOutlineColor, outlineColor);

            if (GodotObject.IsInstanceValid(unplayableStarIcon))
            {
                if (pileType == PileType.Hand && !lilyCard.CanPlay(out UnplayableReason reason, out _))
                {
                    bool hasResourceReason = reason.HasFlag(UnplayableReason.EnergyCostTooHigh) ||
                                             reason.HasFlag(UnplayableReason.StarCostTooHigh);
                    unplayableStarIcon.Visible = !hasResourceReason && !lilyCard.IsPerfumeBottleCostOnlyBlocker();
                }
                else
                {
                    unplayableStarIcon.Visible = false;
                }
            }

            return false;
        }

        [HarmonyPatch("UpdateEnergyCostVisuals")]
        [HarmonyPostfix]
        private static void UpdateEnergyCostVisualsPostfix(NCard __instance, PileType pileType)
        {
            if (!GodotObject.IsInstanceValid(__instance) ||
                pileType != PileType.Hand ||
                __instance.Model is not LilyCardModel lilyCard)
            {
                return;
            }

            if (lilyCard.IsPerfumeBottleCostOnlyBlocker())
            {
                TextureRect unplayableEnergyIcon = UnplayableEnergyIconRef(__instance);
                if (GodotObject.IsInstanceValid(unplayableEnergyIcon))
                {
                    unplayableEnergyIcon.Visible = false;
                }
            }
        }

        [HarmonyPatch("UpdateEnchantmentVisuals")]
        [HarmonyPostfix]
        private static void UpdateEnchantmentVisualsPostfix(NCard __instance)
        {
            if (!GodotObject.IsInstanceValid(__instance) ||
                __instance.Model is not LilyCardModel lilyCard ||
                !lilyCard.HasPerfumeBottleCost)
            {
                return;
            }

            Control enchantmentTab = EnchantmentTabRef(__instance);
            if (GodotObject.IsInstanceValid(enchantmentTab))
            {
                enchantmentTab.Position = DefaultEnchantmentPositionRef(__instance);
            }
        }
    }

    [HarmonyPatch(typeof(EnergyIconHelper), nameof(EnergyIconHelper.GetPath), typeof(string))]
    internal static class EnergyIconPathPatch
    {
        private const string LilyEnergyIconPath = "res://lily/images/ui/cards/lily_energy_icon.png";

        [HarmonyPrefix]
        private static bool Prefix(string prefix, ref string __result)
        {
            if (string.Equals(prefix, "lily", StringComparison.OrdinalIgnoreCase))
            {
                __result = LilyEnergyIconPath;
                return false;
            }
            return true;
        }
    }

    internal static class SpriteFontEnergyIconHelper
    {
        internal const string BrokenSpriteFontPath = "res://images/packed/sprite_fonts/lily_energy_icon.png";
        internal const string LilyTextEnergyIconPath = "res://lily/images/ui/cards/lily_energy_icon_text.png";
    }

    [HarmonyPatch(typeof(MegaRichTextLabel), nameof(MegaRichTextLabel.SetTextAutoSize), typeof(string))]
    internal static class SpriteFontRichTextSetAutoSizePatch
    {
        [HarmonyPrefix]
        [HarmonyPriority(Priority.First)]
        private static void Prefix(ref string text)
        {
            if (!string.IsNullOrEmpty(text) &&
                text.Contains(SpriteFontEnergyIconHelper.BrokenSpriteFontPath, StringComparison.OrdinalIgnoreCase))
            {
                text = text.Replace(
                    SpriteFontEnergyIconHelper.BrokenSpriteFontPath,
                    SpriteFontEnergyIconHelper.LilyTextEnergyIconPath,
                    StringComparison.OrdinalIgnoreCase);
            }
        }
    }

    [HarmonyPatch]
    internal static class SpriteFontEnergyIconAssetCachePatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (MethodInfo method in AccessTools.GetDeclaredMethods(typeof(MegaCrit.Sts2.Core.Assets.AssetCache)))
            {
                if (!method.IsGenericMethod &&
                    (method.Name == "LoadAsset" || method.Name == "GetAsset"))
                {
                    ParameterInfo[] ps = method.GetParameters();
                    if (ps.Length == 1 && ps[0].ParameterType == typeof(string))
                    {
                        yield return method;
                    }
                }
            }
        }

        [HarmonyPrefix]
        [HarmonyPriority(Priority.First)]
        private static void Prefix(ref string path)
        {
            if (string.Equals(path, SpriteFontEnergyIconHelper.BrokenSpriteFontPath, StringComparison.OrdinalIgnoreCase))
            {
                path = SpriteFontEnergyIconHelper.LilyTextEnergyIconPath;
            }
        }
    }

    [HarmonyPatch(typeof(NEnergyCounter), nameof(NEnergyCounter._Ready))]
    internal static class EnergyCounterFlowerPatch
    {
        private const string FlowerNodeName = "LilyEnergyFlower";

        private static readonly AccessTools.FieldRef<NEnergyCounter, Player> PlayerRef =
            AccessTools.FieldRefAccess<NEnergyCounter, Player>("_player");

        [HarmonyPostfix]
        private static void Postfix(NEnergyCounter __instance)
        {
            try
            {
                if (!GodotObject.IsInstanceValid(__instance))
                    return;

                Player? player = PlayerRef(__instance);
                if (player?.Character is not Core.Lily)
                    return;

                Control? layers = __instance.GetNodeOrNull<Control>("%Layers");
                if (layers != null && GodotObject.IsInstanceValid(layers))
                {
                    if (layers.GetNodeOrNull<TextureRect>("Layer1") is { } layer1 && GodotObject.IsInstanceValid(layer1))
                    {
                        layer1.Texture = null;
                        layer1.Visible = false;
                    }
                    if (layers.GetNodeOrNull<Control>("Layer3") is { } layer3 && GodotObject.IsInstanceValid(layer3))
                        layer3.Visible = false;
                    if (layers.GetNodeOrNull<Control>("%RotationLayers") is { } rotLayers && GodotObject.IsInstanceValid(rotLayers))
                        rotLayers.Visible = false;
                    layers.Visible = false;
                }

                // The top-level falling petals use depth 20. Keep the original
                // energy label and its outline readable through every tumble.
                if (__instance.GetNodeOrNull<Control>("Label") is { } label)
                    label.ZIndex = Math.Max(label.ZIndex, 21);
                LilyEnergyFlowerControl? flower = __instance.GetNodeOrNull<LilyEnergyFlowerControl>(FlowerNodeName);
                if (flower == null || !GodotObject.IsInstanceValid(flower))
                {
                    flower = new LilyEnergyFlowerControl { Name = FlowerNodeName };
                    flower.Initialize(player);
                    __instance.AddChild(flower);
                    if (layers != null && GodotObject.IsInstanceValid(layers))
                        __instance.MoveChild(flower, layers.GetIndex() + 1);
                }
                else
                {
                    flower.Initialize(player);
                    flower.SyncFromPlayer(animate: false);
                }
            }
            catch (Exception ex) { GD.PushWarning($"[Lily] Energy flower: {ex}"); }
        }
    }

    [HarmonyPatch]
    internal static class CharacterSelectBgAttachPatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (Type t in new[]
            {
                typeof(NCharacterSelectScreen),
                typeof(NBlitzScreen),
                typeof(NDreadScreen),
                typeof(NMultiplayerLoadGameScreen),
            })
            {
                MethodInfo? m = AccessTools.Method(t, nameof(Node._Ready));
                if (m != null)
                    yield return m;
            }
        }

        [HarmonyPostfix]
        private static void Postfix(Control __instance)
        {
            try
            {
                Control? bgContainer = __instance.GetNodeOrNull<Control>("AnimatedBg");
                if (bgContainer == null || !GodotObject.IsInstanceValid(bgContainer))
                    return;

                foreach (Node existing in bgContainer.GetChildren())
                    TryAttachBg(existing);

                bgContainer.ChildEnteredTree += TryAttachBg;
                bgContainer.TreeExiting += () => bgContainer.ChildEnteredTree -= TryAttachBg;
            }
            catch { }
        }

        private static void TryAttachBg(Node node)
        {
            try
            {
                if (node is Control control && GodotObject.IsInstanceValid(control) && control.HasMeta("lily_bg"))
                    LilyCharacterSelectBackground.AttachTo(control);
            }
            catch { }
        }
    }

    [HarmonyPatch(typeof(NRestSiteRoom), nameof(NRestSiteRoom._Ready))]
    internal static class RestSiteReadyPatch
    {
        private const float TargetHeight = 540f;
        private const float SeatedOffsetY = 120f;

        [HarmonyPostfix]
        private static void Postfix(NRestSiteRoom __instance)
        {
            try
            {
                for (int i = 0; i < __instance.Characters.Count; i++)
                {
                    NRestSiteCharacter ch = __instance.Characters[i];
                    if (ch?.Player?.Character is not Core.Lily)
                        continue;

                    if (ch.GetNodeOrNull<LilyAnimatedBody>(RestNodeName) != null)
                        continue;

                    var body = new LilyAnimatedBody
                    {
                        Name = RestNodeName,
                        LayoutHeight = TargetHeight,
                        FacingLeft = i % 2 == 1,
                        Position = new Vector2(0f, 60f),
                        InitialClockSeconds = i * 1.7,
                    };
                    body.SetIdleAnimation(LilySpineRig.Rest);
                    ch.AddChild(body);
                    if (!body.EnsureLoaded())
                    {
                        body.QueueFree();
                        continue;
                    }

                    if (body.UsesOpenBone)
                    {
                        // The room positions its character markers on top of each bench.
                        // Lower the feet from that marker so the knee and skirt hang over the edge.
                        float seatY = ch.Player.RunState.Act is Glory ? SeatedOffsetY - 12f : SeatedOffsetY;
                        body.Position = new Vector2(0f, seatY);
                    }

                    HideSpineChildren(ch);
                }
            }
            catch { }
        }
    }

    [HarmonyPatch(typeof(NMerchantRoom), nameof(NMerchantRoom._Ready))]
    internal static class MerchantReadyPatch
    {
        private const float TargetHeight = 430f;

        private static readonly AccessTools.FieldRef<NMerchantRoom, List<Player>> PlayersRef =
            AccessTools.FieldRefAccess<NMerchantRoom, List<Player>>("_players");

        [HarmonyPostfix]
        private static void Postfix(NMerchantRoom __instance)
        {
            try
            {
                List<Player> players = PlayersRef(__instance);
                IReadOnlyList<NMerchantCharacter> visuals = __instance.PlayerVisuals;
                int count = Mathf.Min(players.Count, visuals.Count);

                for (int i = 0; i < count; i++)
                {
                    if (players[i].Character is not Core.Lily)
                        continue;

                    NMerchantCharacter container = visuals[i];
                    if (container == null || !GodotObject.IsInstanceValid(container))
                        continue;

                    if (container.GetNodeOrNull<LilyAnimatedBody>(MerchantNodeName) != null)
                        continue;

                    var body = new LilyAnimatedBody
                    {
                        Name = MerchantNodeName,
                        LayoutHeight = TargetHeight,
                        FacingLeft = false,
                        Position = new Vector2(0f, 15f),
                        InitialClockSeconds = i * 1.3,
                    };
                    body.SetIdleAnimation(LilySpineRig.Merchant);
                    container.AddChild(body);
                    if (!body.EnsureLoaded())
                    {
                        body.QueueFree();
                        continue;
                    }

                    // Keep SpineSprite in tree as GetChild(0) so PlayAnimation("die") on Game Over stays safe.
                    HideSpineChildren(container);
                }
            }
            catch { }
        }
    }

    [HarmonyPatch(typeof(NMerchantCharacter), nameof(NMerchantCharacter.PlayAnimation))]
    internal static class MerchantAnimationPatch
    {
        [HarmonyPostfix]
        private static void Postfix(NMerchantCharacter __instance, string anim)
        {
            if (anim == LilySpineRig.Death)
                __instance.GetNodeOrNull<LilyAnimatedBody>(MerchantNodeName)?.PlayDeath();
        }
    }

    [HarmonyPatch(typeof(NFakeMerchant), nameof(NFakeMerchant._Ready))]
    internal static class FakeMerchantReadyPatch
    {
        private const float TargetHeight = 285f;

        private static readonly AccessTools.FieldRef<NFakeMerchant, List<Player>> PlayersRef =
            AccessTools.FieldRefAccess<NFakeMerchant, List<Player>>("_players");

        [HarmonyPostfix]
        private static void Postfix(NFakeMerchant __instance)
        {
            try
            {
                Control? characterContainer = __instance.GetNodeOrNull<Control>("%CharacterContainer");
                if (characterContainer == null || !GodotObject.IsInstanceValid(characterContainer))
                    return;

                List<Player> players = PlayersRef(__instance);
                List<NCreatureVisuals> visuals = characterContainer.GetChildren().OfType<NCreatureVisuals>().ToList();
                int count = Mathf.Min(players.Count, visuals.Count);

                for (int i = 0; i < count; i++)
                {
                    if (players[i].Character is not Core.Lily)
                        continue;

                    NCreatureVisuals target = visuals[count - 1 - i];
                    if (!GodotObject.IsInstanceValid(target))
                        continue;

                    Control? bounds = GetBoundsNode(target);
                    if (bounds != null && GodotObject.IsInstanceValid(bounds))
                    {
                        bounds.OffsetLeft = -105f;
                        bounds.OffsetTop = -270f;
                        bounds.OffsetRight = 105f;
                        bounds.OffsetBottom = 0f;
                    }

                    AttachToCreatureVisuals(target, FakeMerchantNodeName, flipH: false, fallbackHeight: TargetHeight)
                        ?.SetIdleAnimation(LilySpineRig.Merchant);
                }
            }
            catch { }
        }
    }

    [HarmonyPatch(typeof(NGameOverScreen), "MoveCreaturesToDifferentLayerAndDisableUi")]
    internal static class GameOverVisualPatch
    {
        private static readonly AccessTools.FieldRef<NGameOverScreen, RunState> RunStateRef =
            AccessTools.FieldRefAccess<NGameOverScreen, RunState>("_runState");

        private static readonly AccessTools.FieldRef<NGameOverScreen, RunHistory> HistoryRef =
            AccessTools.FieldRefAccess<NGameOverScreen, RunHistory>("_history");

        private static readonly AccessTools.FieldRef<NGameOverScreen, Control> CreatureContainerRef =
            AccessTools.FieldRefAccess<NGameOverScreen, Control>("_creatureContainer");

        [HarmonyPostfix]
        private static void Postfix(NGameOverScreen __instance)
        {
            try
            {
                RunHistory? history = HistoryRef(__instance);
                if (history?.Win == true)
                    return;

                Control container = CreatureContainerRef(__instance);
                if (container == null || !GodotObject.IsInstanceValid(container))
                    return;

                if (NCombatRoom.Instance != null)
                {
                    foreach (NCreature creatureNode in NCombatRoom.Instance.CreatureNodes)
                    {
                        if (creatureNode?.Entity?.Player?.Character is not Core.Lily || !creatureNode.Entity.IsDead)
                            continue;

                        NCreatureVisuals? visuals = creatureNode.Visuals;
                        if (visuals == null || !GodotObject.IsInstanceValid(visuals))
                            continue;

                        LilyCreatureVisualSync? sync = visuals.GetNodeOrNull<LilyCreatureVisualSync>(CombatSyncNodeName);
                        if (sync != null && GodotObject.IsInstanceValid(sync))
                        {
                            sync.MarkDead();
                            continue;
                        }

                        bool flip = creatureNode.Body != null && GodotObject.IsInstanceValid(creatureNode.Body) && creatureNode.Body.Scale.X < 0f;
                        AttachToCreatureVisuals(visuals, GameOverNodeName, flip)?.PlayDeath();
                    }
                    return;
                }

                // Merchant Game Over reparents NMerchantCharacter, which already owns LilyMerchantBody.
                if (NMerchantRoom.Instance != null)
                    return;

                // Rest site / event / ancient Game Over creates fresh NCreatureVisuals per player.
                RunState runState = RunStateRef(__instance);
                List<NCreatureVisuals> created = container.GetChildren().OfType<NCreatureVisuals>().ToList();
                int count = Math.Min(runState.Players.Count, created.Count);
                bool isRestSite = NRestSiteRoom.Instance != null;
                for (int i = 0; i < count; i++)
                {
                    if (runState.Players[i].Character is not Core.Lily)
                        continue;

                    NCreatureVisuals v = created[i];
                    // If NGameOverScreen already set negative Scale.X on v, avoid setting FlipH=true which would double-flip
                    bool flip = isRestSite && i % 2 == 1 && v.Scale.X >= 0f;
                    AttachToCreatureVisuals(v, GameOverNodeName, flip)?.PlayDeath();
                }
            }
            catch { }
        }
    }
}

/// <summary>
/// 挂载在 NCreatureVisuals 下的同步节点，驱动莉莉战斗动画并随 Visuals 进入 Game Over 结算层。
/// </summary>
public partial class LilyCreatureVisualSync : Node
{
    private NCreature? _creatureNode;
    private LilyAnimatedBody? _animBody;
    private Vector2 _lastBodyScale = Vector2.One;
    private Vector2 _lastBoundsSize = Vector2.Zero;
    private bool _isDead;

    internal bool UsesOpenBone => _animBody?.UsesOpenBone ?? false;
    private (Score Key, int Upgrades, Vector2[] Points)? _pending;
    private WeakReference<CardModel>? _performing;
    private int _contacts;

    internal Task WaitForImpact(Score key)
    {
        if (NonInteractiveMode.IsActive ||
            _pending != null || _isDead || _animBody == null || !GodotObject.IsInstanceValid(_animBody)) return Task.CompletedTask;
        // At 10x, let the attack reach its contact frame (3–5 frames at
        // 60 fps). Passive effects and non-interactive runs never wait.
        if (SaveManager.Instance.PrefsSave.FastMode == FastModeType.Instant && !key.NativeAttack() &&
            key is not (Score.Rpg or Score.Shoot or Score.BlindShot or Score.RestInEndlessLight or
                        Score.Extraction or Score.StationPutsch or Score.RequiemInADream))
            return Task.CompletedTask;
        return _animBody.WaitForImpact(key);
    }

    internal static LilyCreatureVisualSync? For(Creature? who)
    {
        if (who?.Player?.Character is not Core.Lily || NonInteractiveMode.IsActive) return null;
        return NCombatRoom.Instance?.GetCreatureNode(who)?.Visuals?.GetNodeOrNull<LilyCreatureVisualSync>(
            LilyVisualPatches.CombatSyncNodeName);
    }

    internal bool CanCue(Score key) => key.NativeAttack() && _pending?.Key == key && !_isDead && UsesOpenBone;
    internal void MarkMiss() => _animBody?.MarkMiss();
    internal async Task CueFirstSave(CardModel card, Creature first)
    {
        if (_pending is not { } cue || cue.Key != LilyScores.Find(card) || cue.Key.NativeAttack() ||
            _performing == null || !_performing.TryGetTarget(out var current) || current != card) return;
        _pending = null;
        // The room's node order may differ from saving-throw order. Track
        // the first real impact, including when an earlier target has died.
        if (cue.Key == Score.Rpg && NCombatRoom.Instance?.GetCreatureNode(first) is { } victim)
            cue.Points = [victim.VfxSpawnPosition];
        if (StartPerformance(cue.Key, cue.Upgrades, cue.Points)) await WaitForImpact(cue.Key);
    }

    internal void Contact(Creature receiver, DamageResult result, CardModel card)
    {
        if (_isDead || _performing == null || !_performing.TryGetTarget(out var active) || active != card ||
            receiver == _creatureNode?.Entity || !receiver.IsEnemy || _animBody == null ||
            !GodotObject.IsInstanceValid(_animBody) || NCombatRoom.Instance?.GetCreatureNode(receiver) is not { } target)
            return;
        var key = LilyScores.Find(card);
        if (key == Score.None || (!result.WasFullyBlocked && result.UnblockedDamage + result.OverkillDamage <= 0)) return;
        LilyContact.Show(_animBody, target.VfxSpawnPosition, _animBody.ReleasePosition, key, result.WasFullyBlocked,
            _contacts, _contacts > 0);
        _contacts++;
    }

    internal bool PreparePerformance(CardPlay cardPlay)
    {
        _pending = null;
        _performing = null;
        if (_isDead || !UsesOpenBone || _animBody == null || !GodotObject.IsInstanceValid(_animBody))
            return false;
        var key = LilyScores.Find(cardPlay.Card);
        if (key == Score.None || NCombatRoom.Instance is not { } room)
            return false;
        _performing = new WeakReference<CardModel>(cardPlay.Card);
        _contacts = 0;

        // Resolve once, before a lethal effect can remove its target from the room.
        // A picture may outlive a creature. Never hold references to its pooled node.
        Vector2[] points;
        Vector2[]? groundPoints = null;
        if (cardPlay.Card.TargetType is TargetType.AllEnemies or TargetType.AllAllies)
        {
            bool enemies = cardPlay.Card.TargetType == TargetType.AllEnemies;
            var recipients = room.CreatureNodes.Where(n => GodotObject.IsInstanceValid(n) &&
                n.Entity.IsAlive && n.Entity.IsEnemy == enemies).ToArray();
            points = recipients.Select(n => n.VfxSpawnPosition).ToArray();
            if (key is Score.GroupHeal or Score.MassHeal)
                groundPoints = recipients.Select(n => n.GetBottomOfHitbox()).ToArray();
        }
        else if (cardPlay.Target != null && cardPlay.Target != cardPlay.Player.Creature &&
                 room.GetCreatureNode(cardPlay.Target) is { } target)
            points = [target.VfxSpawnPosition];
        else
            points = [];

        if (key.NativeAttack() || key is Score.Rpg or Score.Shoot or Score.BlindShot or Score.RestInEndlessLight or Score.Extraction)
        {
            // DamageCmd invokes Attack at the beginning of the native hit wait.
            // Consume this cue just once, including when the same card is repeated.
            _pending = (key, cardPlay.Card.CurrentUpgradeLevel, points);
            return true;
        }
        return StartPerformance(key, cardPlay.Card.CurrentUpgradeLevel, points, groundPoints);
    }

    private bool StartPerformance(Score key, int upgrades, Vector2[] points, Vector2[]? groundPoints = null)
    {
        var mode = SaveManager.Instance?.PrefsSave?.FastMode ?? FastModeType.Normal;
        return _animBody?.PlayCardPerformance(key.ToString(), upgrades, points,
            LilySpineRig.GetPlaybackSpeed(mode), groundPoints, live: true) ?? false;
    }

    public void Bind(NCreature creatureNode)
    {
        _creatureNode = creatureNode;
        NCreatureVisuals? visuals = creatureNode.Visuals;
        if (visuals == null || !GodotObject.IsInstanceValid(visuals))
            return;

        if (_animBody == null || !GodotObject.IsInstanceValid(_animBody))
        {
            _animBody = LilyVisualPatches.AttachToCreatureVisuals(visuals, "LilyCombatBody", flipH: false);
        }
        else
        {
            LilyVisualPatches.HideBodyChildren(visuals.GetNodeOrNull<Node2D>("%Visuals"));
        }

        if (creatureNode.Entity?.IsDead == true)
            MarkDead();
        else
            UpdateIdleAnimation();

        SyncLayout();
        SyncFacing();
        SetProcess(true);
    }

    public void PlayAction(string clip)
    {
        if (_isDead || _animBody == null || !GodotObject.IsInstanceValid(_animBody))
            return;

        FastModeType mode = SaveManager.Instance?.PrefsSave?.FastMode ?? FastModeType.Normal;
        _animBody.PlayAction(clip, LilySpineRig.GetPlaybackSpeed(mode));
    }

    internal void HandleGameTrigger(string trigger)
    {
        if (!UsesOpenBone)
            return;

        switch (trigger)
        {
            case "Attack":
                if (_pending is { } cue)
                {
                    _pending = null;
                    if (StartPerformance(cue.Key, cue.Upgrades, cue.Points))
                        break;
                }
                PlayAction(LilySpineRig.Attack);
                break;
            case "Hit":
                // The one HP paid by the bearer is part of raising the banner.
                // Keep the game's native damage number and spark. Other hits
                // still interrupt the cast and death always takes precedence.
                if (_animBody?.ActiveClip == "card_NonexistentWarZone" &&
                    CombatManager.Instance.History.Entries.LastOrDefault() is DamageReceivedEntry
                    { Dealer: null, CardSource: Lily.Cards.LilyNonexistentWarZone { IsUpgraded: false } source } damage &&
                    damage.Receiver == _creatureNode?.Entity && source.Owner.Creature == damage.Receiver &&
                    damage.Receiver.IsAlive && _animBody.FoldBannerHit())
                    break;
                PlayAction(LilySpineRig.Hurt);
                break;
            case "Idle":
                UpdateIdleAnimation();
                break;
        }
    }

    public void MarkDead()
    {
        if (_isDead)
            return;

        _isDead = true;
        _pending = null;
        if (_animBody != null && GodotObject.IsInstanceValid(_animBody))
            _animBody.PlayDeath();
    }

    public void ClearDead()
    {
        if (!_isDead)
            return;
        _isDead = false;
        if (_animBody != null && GodotObject.IsInstanceValid(_animBody))
        {
            UpdateIdleAnimation();
            _animBody.ReturnToIdle();
        }
    }

    private void UpdateIdleAnimation()
    {
        if (_animBody is { UsesOpenBone: true } && GodotObject.IsInstanceValid(_animBody) && _creatureNode?.Entity is { } entity)
        {
            string animation = entity.GetHpPercentRemaining() <= 0.25 ? LilySpineRig.LowHealth : LilySpineRig.Idle;
            _animBody.SetIdleAnimation(animation);
        }
    }

    private void SyncLayout()
    {
        if (_creatureNode == null || !GodotObject.IsInstanceValid(_creatureNode))
            return;
        if (_animBody == null || !GodotObject.IsInstanceValid(_animBody))
            return;

        NCreatureVisuals? visuals = _creatureNode.Visuals;
        if (visuals == null || !GodotObject.IsInstanceValid(visuals))
            return;

        Control? bounds = LilyVisualPatches.GetBoundsNode(visuals);
        if (bounds == null || !GodotObject.IsInstanceValid(bounds))
            return;

        Vector2 size = bounds.Size;
        if (size.X <= 1f || size.Y <= 1f)
            size = new Vector2(210f, 300f);

        Vector2 localPos = bounds.GetParent() == visuals
            ? bounds.Position
            : visuals.ToLocal(bounds.GlobalPosition);
        _animBody.LayoutHeight = size.Y;
        _animBody.Position = localPos + new Vector2(size.X * 0.5f, size.Y);
        _lastBoundsSize = size;
    }

    private void SyncFacing()
    {
        if (_creatureNode == null || !GodotObject.IsInstanceValid(_creatureNode))
            return;
        if (_animBody == null || !GodotObject.IsInstanceValid(_animBody))
            return;

        bool flip = false;
        Node2D? body = _creatureNode.Body;
        if (body != null && GodotObject.IsInstanceValid(body))
        {
            _lastBodyScale = body.Scale;
            flip = body.Scale.X < 0f;
        }

        _animBody.FacingLeft = flip;
    }

    public override void _Process(double delta)
    {
        try
        {
            if (!GodotObject.IsInstanceValid(this) || GetParent() == null || !IsInsideTree())
                return;

            if (_creatureNode == null || !GodotObject.IsInstanceValid(_creatureNode))
            {
                // Keep playing if Visuals was reparented to Game Over screen on death.
                if (!_isDead)
                    QueueFree();
                return;
            }

            if (_creatureNode.Entity?.IsDead == true)
                MarkDead();
            else if (_isDead && _creatureNode.Entity?.IsAlive == true)
                ClearDead();
            else
                UpdateIdleAnimation();

            Node2D? body = _creatureNode.Body;
            if (body != null && GodotObject.IsInstanceValid(body) && !body.Scale.IsEqualApprox(_lastBodyScale))
                SyncFacing();

            NCreatureVisuals? visuals = _creatureNode.Visuals;
            if (visuals != null && GodotObject.IsInstanceValid(visuals))
            {
                Control? bounds = LilyVisualPatches.GetBoundsNode(visuals);
                if (bounds != null && GodotObject.IsInstanceValid(bounds) && !bounds.Size.IsEqualApprox(_lastBoundsSize))
                    SyncLayout();
            }
        }
        catch { }
    }
}
