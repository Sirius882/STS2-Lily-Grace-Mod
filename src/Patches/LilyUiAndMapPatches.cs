using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using Lily.Cards;
using Lily.Core;
using Lily.Mechanics;
using Lily.Relics;
using Lily.Visuals;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.UI;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Relics;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using MegaCrit.Sts2.Core.Nodes.Screens.InspectScreens;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.Nodes.Screens.RelicCollection;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;
using System.Reflection;

namespace Lily.Patches;

/// <summary>
/// 莉莉 UI 交互补丁：
/// 1) 遗物栏右键触发安魂召唤/收回、大西洋雪松遗物右键及打开莉莉图谱；
/// 2) 战斗友方召唤物水平朝向面向敌人。
/// </summary>
internal static class LilyUiAndMapPatches
{
    private static bool IsAtlasStarterRelic(RelicModel? model) =>
        model is WitheredLily or LilyInFullBloom;

    private static void AttachRelicRightClickHandler(
        NClickableControl control,
        Func<RelicModel?> getRelicModel,
        Action<RelicModel> onRightClick)
    {
        control.MouseReleased += inputEvent =>
        {
            if (inputEvent is not InputEventMouseButton { ButtonIndex: MouseButton.Right } mb || mb.Pressed)
            {
                return;
            }
            if (!GodotObject.IsInstanceValid(control) || !control.IsVisibleInTree())
            {
                return;
            }
            if (MegaCrit.Sts2.Core.Nodes.NRun.Instance?.GlobalUi?.TargetManager?.IsInSelection == true)
            {
                return;
            }
            if (getRelicModel() is { } model)
            {
                onRightClick(model);
            }
        };
    }

    [HarmonyPatch(typeof(NRelicInventoryHolder), nameof(NRelicInventoryHolder._Ready))]
    internal static class RelicRightClickSummonPatch
    {
        [HarmonyPostfix]
        private static void Postfix(NRelicInventoryHolder __instance)
        {
            AttachRelicRightClickHandler(
                __instance,
                () => __instance.Relic?.Model,
                model =>
                {
                    if (IsAtlasStarterRelic(model))
                    {
                        LilyAtlasLauncher.TryOpenAtlas();
                        return;
                    }
                    if ((NOverlayStack.Instance?.ScreenCount ?? 0) > 0)
                    {
                        return;
                    }

                    if (model is LilyCapturedEnemyRelic captured)
                    {
                        LilySummonSystem.TryRequestSummonFromRightClick(captured);
                    }
                    else if (model is LeadWeighted20SidedDie leadDie && leadDie.Owner != null)
                    {
                        leadDie.ExecuteRightClick(leadDie.Owner);
                    }
                    else
                    {
                        LilyAtlasCedarRelicRegistry.TryInvokeRightClick(model);
                    }
                });
        }
    }

    [HarmonyPatch(typeof(NRelicBasicHolder), nameof(NRelicBasicHolder._Ready))]
    internal static class BasicRelicHolderAtlasPatch
    {
        [HarmonyPostfix]
        private static void Postfix(NRelicBasicHolder __instance)
        {
            AttachRelicRightClickHandler(
                __instance,
                () => __instance.Relic?.Model,
                model =>
                {
                    if (IsAtlasStarterRelic(model))
                    {
                        LilyAtlasLauncher.TryOpenAtlas();
                    }
                });
        }
    }

    [HarmonyPatch(typeof(NRelicCollectionEntry), nameof(NRelicCollectionEntry._Ready))]
    internal static class RelicCollectionAtlasPatch
    {
        [HarmonyPostfix]
        private static void Postfix(NRelicCollectionEntry __instance)
        {
            AttachRelicRightClickHandler(
                __instance,
                () => __instance.ModelVisibility == ModelVisibility.Visible ? __instance.relic : null,
                model =>
                {
                    if (IsAtlasStarterRelic(model))
                    {
                        LilyAtlasLauncher.TryOpenAtlas();
                    }
                });
        }
    }

    /// <summary>
    /// 分散布局并朝向修正友方召唤生物与幻影：
    /// 避免原版将全部宠物挤在玩家脚下同一条水平线段内（宽度仅玩家体型），
    /// 同时在 combat start（PositionPlayersAndPets）与战斗中召唤（AddCreature）保持一致的错落多排站位与 Y 轴遮挡顺序。
    /// </summary>
    internal static class SummonedAllyFormationHelper
    {
        public static bool IsCustomSpreadPet(Creature creature, MegaCrit.Sts2.Core.Entities.Players.Player owner)
        {
            if (creature.PetOwner != owner)
            {
                return false;
            }
            if (LocalContext.IsMe(owner) &&
                (creature.Monster is MegaCrit.Sts2.Core.Models.Monsters.Osty ||
                 creature.Monster is MegaCrit.Sts2.Core.Models.Monsters.Wuppy))
            {
                return false;
            }
            return true;
        }

        public static void FlipPetVisualIfNeeded(NCreature node)
        {
            if ((LilySummonSystem.IsSummonedAllyOrSpawnedMinion(node.Entity) ||
                 LilySummonSystem.IsPhantomAlly(node.Entity)) &&
                node.Visuals != null)
            {
                Vector2 scale = node.Visuals.Scale;
                node.Visuals.Scale = new Vector2(-Mathf.Abs(scale.X), scale.Y);
            }
        }

        public static void LayoutPlayerPets(NCreature playerNode, IReadOnlyList<NCreature> customPets)
        {
            if (!GodotObject.IsInstanceValid(playerNode) || customPets.Count == 0)
            {
                return;
            }

            float playerX = playerNode.Position.X;
            float playerY = playerNode.Position.Y;

            // 1 名召唤物放在莉莉斜前方；2+ 名按错落多行网格分散到我方半场（避开莉莉本体与中心敌方区）
            if (customPets.Count == 1)
            {
                NCreature only = customPets[0];
                only.Position = new Vector2(Mathf.Min(-125f, playerX + 150f), Mathf.Clamp(playerY + 18f, -120f, 255f));
                FlipPetVisualIfNeeded(only);
                SortContainerByY(playerNode.GetParent());
                return;
            }

            int count = customPets.Count;
            int rows = count switch
            {
                <= 2 => 1,
                <= 6 => 2,
                <= 12 => 3,
                _ => 4
            };

            // 分配各行位置（第 0 行在莉莉周边/前排，高行在后上方错开，保持整体在手牌上方且不贴顶）
            List<float> rowYs = new(rows);
            for (int r = 0; r < rows; r++)
            {
                float y = r switch
                {
                    0 => Mathf.Clamp(playerY + 42f, -75f, 255f),
                    1 => Mathf.Clamp(playerY - 78f, -110f, 195f),
                    2 => Mathf.Clamp(playerY - 178f, -145f, 140f),
                    _ => Mathf.Clamp(playerY - 260f, -175f, 95f)
                };
                rowYs.Add(y);
            }

            float leftBound = Mathf.Max(-735f, playerX - 310f);
            float rightBound = -65f;
            float minXGapAroundPlayer = 125f;

            // 生成每个排的候选槽位并均匀铺满当前人数
            int placed = 0;
            for (int r = 0; r < rows && placed < count; r++)
            {
                int remaining = count - placed;
                int rowsLeft = rows - r;
                int colsInRow = (int)Math.Ceiling((double)remaining / rowsLeft);
                float rowY = rowYs[r];

                // 仅在真正与玩家同一水平面（如第 0 行）时绕开玩家位置，避免高排退化为同 X 堆叠
                List<float> xPositions = new(colsInRow);
                bool nearPlayerPlane = r == 0 && Mathf.Abs(rowY - playerY) < 75f;
                if (nearPlayerPlane && colsInRow == 1)
                {
                    xPositions.Add(Mathf.Min(rightBound, playerX + 165f));
                }
                else if (nearPlayerPlane)
                {
                    // 将该行交错分布在玩家前方 [playerX + 135 .. rightBound] 与后方 [leftBound .. playerX - 135]
                    float frontStart = Mathf.Min(rightBound - 20f, playerX + minXGapAroundPlayer);
                    float frontSpan = Mathf.Max(0f, rightBound - frontStart);
                    float backEnd = Mathf.Max(leftBound + 20f, playerX - minXGapAroundPlayer);
                    float backSpan = Mathf.Max(0f, backEnd - leftBound);

                    int frontCount = (colsInRow + 1) / 2;
                    int backCount = colsInRow - frontCount;
                    for (int i = 0; i < frontCount; i++)
                    {
                        float t = frontCount <= 1 ? 0.45f : (float)i / (frontCount - 1);
                        xPositions.Add(frontStart + t * frontSpan);
                    }
                    for (int i = 0; i < backCount; i++)
                    {
                        float t = backCount <= 1 ? 0.55f : (float)i / (backCount - 1);
                        xPositions.Add(backEnd - t * backSpan);
                    }
                }
                else
                {
                    // 后方高排可在完整宽度交错排列，奇数行整体偏移半格避免上下遮挡
                    float span = Mathf.Max(160f, rightBound - leftBound);
                    float halfCell = span / Math.Max(2, colsInRow * 2);
                    float rowLeft = leftBound + ((r % 2 == 1) ? halfCell * 0.45f : 0f);
                    float rowRight = rightBound - ((r % 2 == 1) ? 0f : halfCell * 0.45f);
                    for (int i = 0; i < colsInRow; i++)
                    {
                        float t = colsInRow <= 1 ? 0.5f : (float)i / (colsInRow - 1);
                        // 从前（右）到后（左）依次排布，视觉层次更自然
                        xPositions.Add(Mathf.Lerp(rowRight, rowLeft, t));
                    }
                }

                for (int c = 0; c < colsInRow && placed < count; c++, placed++)
                {
                    NCreature pet = customPets[placed];
                    // 仅加微量纵深抖动打破生硬对齐，同时保证确定性（按索引而非随机）
                    float jitterY = ((placed % 3) - 1) * 8f;
                    pet.Position = new Vector2(xPositions[c], Mathf.Clamp(rowY + jitterY, -175f, 260f));
                    FlipPetVisualIfNeeded(pet);
                }
            }

            SortContainerByY(playerNode.GetParent());
        }

        private static void SortContainerByY(Node? container)
        {
            if (container == null || !GodotObject.IsInstanceValid(container))
            {
                return;
            }
            List<NCreature> children = container.GetChildren().OfType<NCreature>()
                .OrderBy(n => n.Position.Y)
                .ThenBy(n => n.Position.X)
                .ToList();
            for (int i = 0; i < children.Count; i++)
            {
                container.MoveChildSafely(children[i], i);
            }
        }
    }

    [HarmonyPatch(typeof(NCombatRoom), nameof(NCombatRoom.PositionPlayersAndPets))]
    internal static class FlipSummonedAlliesVisualsPatch
    {
        [HarmonyPostfix]
        private static void Postfix(List<NCreature> creatureNodes)
        {
            List<NCreature> players = creatureNodes.Where(n => n.Entity.IsPlayer).ToList();
            foreach (NCreature playerNode in players)
            {
                MegaCrit.Sts2.Core.Entities.Players.Player? player = playerNode.Entity.Player;
                if (player == null)
                {
                    continue;
                }
                List<NCreature> pets = creatureNodes
                    .Where(n => !n.Entity.IsPlayer && SummonedAllyFormationHelper.IsCustomSpreadPet(n.Entity, player))
                    .ToList();
                SummonedAllyFormationHelper.LayoutPlayerPets(playerNode, pets);
            }
        }
    }

    [HarmonyPatch(typeof(NCombatRoom), nameof(NCombatRoom.AddCreature))]
    internal static class SpreadSummonedAlliesOnAddPatch
    {
        [HarmonyPostfix]
        private static void Postfix(NCombatRoom __instance, Creature creature)
        {
            if (creature.PetOwner == null)
            {
                return;
            }
            MegaCrit.Sts2.Core.Entities.Players.Player owner = creature.PetOwner;
            if (!SummonedAllyFormationHelper.IsCustomSpreadPet(creature, owner))
            {
                return;
            }
            NCreature? playerNode = __instance.GetCreatureNode(owner.Creature);
            if (playerNode == null)
            {
                return;
            }
            List<NCreature> pets = __instance.CreatureNodes
                .Where(n => GodotObject.IsInstanceValid(n) &&
                            !n.Entity.IsPlayer &&
                            SummonedAllyFormationHelper.IsCustomSpreadPet(n.Entity, owner))
                .ToList();
            SummonedAllyFormationHelper.LayoutPlayerPets(playerNode, pets);
            __instance.UpdateCreatureNavigation();
        }
    }

    internal static class LilyTargetingContext
    {
        public static CardModel? ActiveCard { get; set; }
    }

    [HarmonyPatch(typeof(NMouseCardPlay), "SingleCreatureTargeting")]
    internal static class MouseSingleCreatureTargetingPatch
    {
        [HarmonyPrefix]
        private static void Prefix(NMouseCardPlay __instance, out CardModel? __state)
        {
            __state = LilyTargetingContext.ActiveCard;
            LilyTargetingContext.ActiveCard = __instance.Holder?.CardModel;
        }

        [HarmonyPostfix]
        private static void Postfix(CardModel? __state, ref Task __result)
        {
            __result = RestoreAsync(__result, __state);
        }

        private static async Task RestoreAsync(Task inner, CardModel? previous)
        {
            try
            {
                await (inner ?? Task.CompletedTask);
            }
            finally
            {
                LilyTargetingContext.ActiveCard = previous;
            }
        }
    }

    [HarmonyPatch(typeof(NControllerCardPlay), "SingleCreatureTargeting")]
    internal static class ControllerSingleCreatureTargetingPatch
    {
        private static readonly AccessTools.FieldRef<NControllerCardPlay, Callable> HoverCallableRef =
            AccessTools.FieldRefAccess<NControllerCardPlay, Callable>("_onCreatureHoverCallable");
        private static readonly AccessTools.FieldRef<NControllerCardPlay, Callable> UnhoverCallableRef =
            AccessTools.FieldRefAccess<NControllerCardPlay, Callable>("_onCreatureUnhoverCallable");
        private static readonly AccessTools.FieldRef<NControllerCardPlay, bool> SignalsConnectedRef =
            AccessTools.FieldRefAccess<NControllerCardPlay, bool>("_signalsConnected");
        private static readonly System.Reflection.MethodInfo? TryPlayCardMethod =
            AccessTools.Method(typeof(NCardPlay), "TryPlayCard", new[] { typeof(Creature) });
        private static readonly System.Reflection.MethodInfo? CancelPlayCardMethod =
            AccessTools.Method(typeof(NCardPlay), "CancelPlayCard");
        private static readonly System.Reflection.MethodInfo? DisconnectSignalsMethod =
            AccessTools.Method(typeof(NControllerCardPlay), "DisconnectTargetingSignals");

        [HarmonyPrefix]
        private static bool Prefix(NControllerCardPlay __instance, TargetType targetType, ref Task __result, out CardModel? __state)
        {
            __state = LilyTargetingContext.ActiveCard;
            CardModel? card = __instance.Holder?.CardModel;
            LilyTargetingContext.ActiveCard = card;

            if (targetType == TargetType.AnyAlly && card is LilyCardModel lilyCard)
            {
                __result = RunLilyControllerAnyAllyTargetingAsync(__instance, lilyCard, __state);
                return false;
            }
            return true;
        }

        [HarmonyPostfix]
        private static void Postfix(CardModel? __state, ref Task __result)
        {
            __result = RestoreAsync(__result, __state);
        }

        private static async Task RunLilyControllerAnyAllyTargetingAsync(
            NControllerCardPlay controller,
            LilyCardModel lilyCard,
            CardModel? previousCard)
        {
            try
            {
                ICombatState? combatState = lilyCard.CombatState ?? lilyCard.Owner?.Creature.CombatState;
                List<Creature> validAllies = combatState?.Allies
                    .Where(c => c.IsHittable || (lilyCard is LilyOpulentRevival && c.IsPlayer))
                    .Where(lilyCard.CanTargetCreature)
                    .ToList() ?? new List<Creature>();
                List<NCreature> nodes = validAllies
                    .Select(c => NCombatRoom.Instance?.GetCreatureNode(c))
                    .OfType<NCreature>()
                    .Where(n => n.IsVisible())
                    .ToList();

                if (nodes.Count == 0)
                {
                    CancelPlayCardMethod?.Invoke(controller, null);
                    return;
                }

                NTargetManager instance = NTargetManager.Instance;
                instance.Connect(NTargetManager.SignalName.CreatureHovered, HoverCallableRef(controller));
                instance.Connect(NTargetManager.SignalName.CreatureUnhovered, UnhoverCallableRef(controller));
                SignalsConnectedRef(controller) = true;
                try
                {
                    instance.StartTargeting(
                        TargetType.AnyAlly,
                        controller.Holder!.CardNode!,
                        TargetMode.Controller,
                        () => !GodotObject.IsInstanceValid(controller) || !(MegaCrit.Sts2.Core.Nodes.CommonUi.NControllerManager.Instance?.IsUsingDirectionalNavigation ?? false),
                        null);
                    NCombatRoom.Instance?.RestrictControllerNavigation(nodes.Select(n => n.Hitbox));
                    NCreature focused = nodes.First();
                    if (NCombatRoom.Instance?.LastTargetedCreature != null)
                    {
                        NCreature? prev = nodes.FirstOrDefault(n => n.Entity == NCombatRoom.Instance.LastTargetedCreature);
                        if (prev != null)
                        {
                            focused = prev;
                        }
                    }
                    focused.Hitbox.TryGrabFocus();
                    NCreature? selected = (NCreature?)(await instance.SelectionFinished());
                    NCombatRoom.Instance?.EnableControllerNavigation();
                    if (GodotObject.IsInstanceValid(controller))
                    {
                        if (selected != null)
                        {
                            TryPlayCardMethod?.Invoke(controller, new object[] { selected.Entity });
                        }
                        else
                        {
                            CancelPlayCardMethod?.Invoke(controller, null);
                        }
                    }
                }
                finally
                {
                    DisconnectSignalsMethod?.Invoke(controller, null);
                }
            }
            finally
            {
                LilyTargetingContext.ActiveCard = previousCard;
            }
        }

        private static async Task RestoreAsync(Task inner, CardModel? previous)
        {
            try
            {
                await (inner ?? Task.CompletedTask);
            }
            finally
            {
                LilyTargetingContext.ActiveCard = previous;
            }
        }
    }

    [HarmonyPatch(typeof(NTargetManager), "AllowedToTargetCreature")]
    internal static class TargetManagerFriendlyEntityPatch
    {
        [HarmonyPostfix]
        private static void Postfix(Creature creature, ref bool __result)
        {
            if (LilyTargetingContext.ActiveCard is LilyCardModel lilyCard &&
                lilyCard.TargetType == TargetType.AnyAlly)
            {
                bool allowState = creature != null &&
                                  creature.Side == CombatSide.Player &&
                                  (creature.IsAlive || (lilyCard is LilyOpulentRevival && creature.IsPlayer));
                __result = allowState && lilyCard.CanTargetCreature(creature!);
            }
        }
    }

    [HarmonyPatch(typeof(CardModel), nameof(CardModel.CanPlay), new[] { typeof(UnplayableReason), typeof(AbstractModel) }, new[] { ArgumentType.Out, ArgumentType.Out })]
    internal static class LilyAnyAllyCardCanPlayPatch
    {
        [HarmonyPostfix]
        private static void Postfix(CardModel __instance, ref UnplayableReason reason, ref bool __result)
        {
            if (__instance is LilyCardModel lilyCard &&
                lilyCard.TargetType == TargetType.AnyAlly &&
                reason.HasFlag(UnplayableReason.NoLivingAllies))
            {
                ICombatState? combatState = lilyCard.CombatState ?? lilyCard.Owner?.Creature.CombatState;
                if (combatState != null && combatState.Allies.Any(c => (c.IsAlive || (lilyCard is LilyOpulentRevival && c.IsPlayer)) && lilyCard.CanTargetCreature(c)))
                {
                    reason &= ~UnplayableReason.NoLivingAllies;
                    __result = reason == UnplayableReason.None;
                }
            }
        }
    }

    [HarmonyPatch(typeof(CardModel), nameof(CardModel.IsValidTarget))]
    internal static class LilyAnyAllyIsValidTargetPatch
    {
        [HarmonyPostfix]
        private static void Postfix(CardModel __instance, Creature? target, ref bool __result)
        {
            if (target != null &&
                __instance is LilyCardModel lilyCard &&
                lilyCard.TargetType == TargetType.AnyAlly)
            {
                if (__result)
                {
                    __result = lilyCard.CanTargetCreature(target);
                }
                else if (lilyCard is LilyOpulentRevival &&
                         target.Side == CombatSide.Player &&
                         lilyCard.CanTargetCreature(target))
                {
                    __result = true;
                }
            }
        }
    }

    [HarmonyPatch(typeof(NCombatUi), nameof(NCombatUi.Activate))]
    internal static class CombatUiPortentHudPatch
    {
        private const string HudNodeName = "LilyPortentHud";

        [HarmonyPostfix]
        private static void Postfix(NCombatUi __instance, CombatState state)
        {
            try
            {
                if (!GodotObject.IsInstanceValid(__instance))
                {
                    return;
                }
                LilyPreRolledDiceController.EnsureAllAttached(state);
                MegaCrit.Sts2.Core.Entities.Players.Player? me = LocalContext.GetMe(state);
                if (me == null || me.Character is not Lily.Core.Lily)
                {
                    LilyPortentHudControl? existing = __instance.GetNodeOrNull<LilyPortentHudControl>(HudNodeName);
                    if (existing != null && GodotObject.IsInstanceValid(existing))
                    {
                        existing.Hide();
                    }
                    return;
                }

                LilyPortentHudControl? hud = __instance.GetNodeOrNull<LilyPortentHudControl>(HudNodeName);
                if (hud == null || !GodotObject.IsInstanceValid(hud))
                {
                    hud = new LilyPortentHudControl { Name = HudNodeName };
                    __instance.AddChild(hud);
                }
                hud.Initialize(me);
            }
            catch
            {
            }
        }
    }

    internal static bool TryGetCapturedMonsterId(NRelic nRelic, out string? monsterIdEntry)
    {
        monsterIdEntry = null;
        try
        {
            RelicModel? model = NRelicModelField?.GetValue(nRelic) as RelicModel;
            if (model is LilyCapturedEnemyRelic captured)
            {
                monsterIdEntry = captured.CapturedMonsterIdEntry;
                return !string.IsNullOrWhiteSpace(monsterIdEntry);
            }
        }
        catch
        {
        }
        return false;
    }

    internal static void RefreshCapturedRelicNodeVisuals(NRelic nRelic)
    {
        if (!GodotObject.IsInstanceValid(nRelic) || !nRelic.IsNodeReady())
        {
            return;
        }

        RelicModel? model = NRelicModelField?.GetValue(nRelic) as RelicModel;
        if (model is not LilyCapturedEnemyRelic captured ||
            !captured.TryGetDynamicIcons(out Texture2D smallIcon, out Texture2D outlineIcon, out Texture2D bigIcon))
        {
            return;
        }

        object? iconSizeObj = NRelicIconSizeField?.GetValue(nRelic);
        NRelic.IconSize iconSize = iconSizeObj is NRelic.IconSize sz ? sz : NRelic.IconSize.Small;

        if (iconSize == NRelic.IconSize.Large)
        {
            nRelic.Icon.Texture = bigIcon;
            nRelic.Outline.Visible = false;
        }
        else
        {
            nRelic.Icon.Texture = smallIcon;
            nRelic.Outline.Visible = true;
            nRelic.Outline.Texture = outlineIcon;
        }

        nRelic.Icon.QueueRedraw();
        nRelic.Outline.QueueRedraw();
    }

    private static readonly FieldInfo? NRelicModelField = AccessTools.Field(typeof(NRelic), "_model");
    private static readonly FieldInfo? NRelicIconSizeField = AccessTools.Field(typeof(NRelic), "_iconSize");
    private static readonly FieldInfo? InspectRelicsField = AccessTools.Field(typeof(NInspectRelicScreen), "_relics");
    private static readonly FieldInfo? InspectIndexField = AccessTools.Field(typeof(NInspectRelicScreen), "_index");
    private static readonly FieldInfo? InspectImageField = AccessTools.Field(typeof(NInspectRelicScreen), "_relicImage");
    private static readonly FieldInfo? InspectUnlockedField = AccessTools.Field(typeof(NInspectRelicScreen), "_allUnlockedRelics");
    private static readonly FieldInfo? RelicRewardRelicField = AccessTools.Field(typeof(RelicReward), "_relic");

    private enum CapturedIconSlot { Small, Outline, Big }

    private static bool TryResolveCapturedSlot(RelicModel model, CapturedIconSlot slot, out Texture2D texture)
    {
        texture = null!;
        if (model is not LilyCapturedEnemyRelic captured ||
            !captured.TryGetDynamicIcons(out Texture2D smallIcon, out Texture2D outlineIcon, out Texture2D bigIcon))
        {
            return false;
        }
        texture = slot switch
        {
            CapturedIconSlot.Outline => outlineIcon,
            CapturedIconSlot.Big => bigIcon,
            _ => smallIcon
        };
        return true;
    }

    [HarmonyPatch(typeof(RelicModel), nameof(RelicModel.Icon), MethodType.Getter)]
    internal static class CapturedRelicIconGetterPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(RelicModel __instance, ref Texture2D __result)
        {
            if (TryResolveCapturedSlot(__instance, CapturedIconSlot.Small, out Texture2D tex))
            {
                __result = tex;
                return false;
            }
            return true;
        }

        [HarmonyPostfix]
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(RelicModel __instance, ref Texture2D __result)
        {
            if (TryResolveCapturedSlot(__instance, CapturedIconSlot.Small, out Texture2D tex)) __result = tex;
        }
    }

    [HarmonyPatch(typeof(RelicModel), nameof(RelicModel.IconOutline), MethodType.Getter)]
    internal static class CapturedRelicOutlineGetterPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(RelicModel __instance, ref Texture2D __result)
        {
            if (TryResolveCapturedSlot(__instance, CapturedIconSlot.Outline, out Texture2D tex))
            {
                __result = tex;
                return false;
            }
            return true;
        }

        [HarmonyPostfix]
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(RelicModel __instance, ref Texture2D __result)
        {
            if (TryResolveCapturedSlot(__instance, CapturedIconSlot.Outline, out Texture2D tex)) __result = tex;
        }
    }

    [HarmonyPatch(typeof(RelicModel), nameof(RelicModel.BigIcon), MethodType.Getter)]
    internal static class CapturedRelicBigIconGetterPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(RelicModel __instance, ref Texture2D __result)
        {
            if (TryResolveCapturedSlot(__instance, CapturedIconSlot.Big, out Texture2D tex))
            {
                __result = tex;
                return false;
            }
            return true;
        }

        [HarmonyPostfix]
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(RelicModel __instance, ref Texture2D __result)
        {
            if (TryResolveCapturedSlot(__instance, CapturedIconSlot.Big, out Texture2D tex)) __result = tex;
        }
    }

    [HarmonyPatch(typeof(NRelic), "Reload")]
    internal static class CapturedRelicNodeReloadPatch
    {
        [HarmonyPostfix]
        private static void Postfix(NRelic __instance)
        {
            if (NRelicModelField?.GetValue(__instance) is LilyCapturedEnemyRelic)
            {
                LilyMonsterIconCache.RegisterLiveNode(__instance);
                RefreshCapturedRelicNodeVisuals(__instance);
            }
        }
    }

    [HarmonyPatch(typeof(NInspectRelicScreen), "UpdateRelicDisplay")]
    internal static class CapturedRelicInspectScreenPatch
    {
        [HarmonyPostfix]
        private static void Postfix(NInspectRelicScreen __instance)
        {
            try
            {
                if (InspectRelicsField?.GetValue(__instance) is not IReadOnlyList<RelicModel> relics ||
                    InspectIndexField?.GetValue(__instance) is not int index ||
                    index < 0 || index >= relics.Count ||
                    InspectImageField?.GetValue(__instance) is not TextureRect relicImage)
                {
                    return;
                }

                RelicModel model = relics[index];
                if (InspectUnlockedField?.GetValue(__instance) is HashSet<RelicModel> unlocked &&
                    !unlocked.Contains(model.CanonicalInstance))
                {
                    return;
                }

                if (model is LilyCapturedEnemyRelic captured &&
                    captured.TryGetDynamicIcons(out _, out _, out Texture2D bigIcon))
                {
                    relicImage.Texture = bigIcon;
                    relicImage.QueueRedraw();
                }
            }
            catch
            {
            }
        }
    }

    [HarmonyPatch(typeof(RelicReward), nameof(RelicReward.CreateIcon))]
    internal static class CapturedRelicRewardIconPatch
    {
        [HarmonyPostfix]
        private static void Postfix(RelicReward __instance, TextureRect __result)
        {
            try
            {
                if (GodotObject.IsInstanceValid(__result) &&
                    RelicRewardRelicField?.GetValue(__instance) is LilyCapturedEnemyRelic captured &&
                    captured.TryGetDynamicIcons(out _, out _, out Texture2D bigIcon))
                {
                    __result.Texture = bigIcon;
                }
            }
            catch
            {
            }
        }
    }

    /// <summary>
    /// 当大西洋雪松等遗物选择界面同时展示超过 4 件遗物时，将单行横向排列扩展为居中多行网格，避免图标溢出屏幕。
    /// </summary>
    [HarmonyPatch(typeof(NChooseARelicSelection), nameof(NChooseARelicSelection._Ready))]
    internal static class ChooseRelicSelectionMultiRowPatch
    {
        private static readonly FieldInfo? BannerField =
            AccessTools.Field(typeof(NChooseARelicSelection), "_banner");
        private static readonly FieldInfo? RelicRowField =
            AccessTools.Field(typeof(NChooseARelicSelection), "_relicRow");
        private static readonly FieldInfo? SkipButtonField =
            AccessTools.Field(typeof(NChooseARelicSelection), "_skipButton");
        private static readonly FieldInfo? RelicsField =
            AccessTools.Field(typeof(NChooseARelicSelection), "_relics");
        private static readonly FieldInfo? CardTweenField =
            AccessTools.Field(typeof(NChooseARelicSelection), "_cardTween");
        private static readonly MethodInfo? SelectHolderMethod =
            AccessTools.Method(typeof(NChooseARelicSelection), "SelectHolder", new[] { typeof(NRelicBasicHolder) });
        private static readonly MethodInfo? OnSkipReleasedMethod =
            AccessTools.Method(typeof(NChooseARelicSelection), "OnSkipButtonReleased", new[] { typeof(NButton) });

        [HarmonyPrefix]
        private static bool Prefix(NChooseARelicSelection __instance)
        {
            if (RelicsField?.GetValue(__instance) is not IReadOnlyList<RelicModel> relics || relics.Count <= 4)
            {
                return true;
            }

            NCommonBanner banner = __instance.GetNode<NCommonBanner>("Banner");
            BannerField?.SetValue(__instance, banner);
            banner.label.SetTextAutoSize(new LocString("gameplay_ui", "CHOOSE_RELIC_HEADER").GetRawText());
            banner.AnimateIn();

            Control relicRow = __instance.GetNode<Control>("RelicRow");
            RelicRowField?.SetValue(__instance, relicRow);

            int count = relics.Count;
            int cols = count <= 10 ? (count + 1) / 2 : 5;
            int rows = (count + cols - 1) / cols;
            float xSpacing = cols >= 5 ? 190f : 205f;
            float ySpacing = rows >= 3 ? 145f : 170f;
            float scale = rows >= 3 ? 1.65f : 1.85f;
            float totalHeight = (rows - 1) * ySpacing;

            Tween cardTween = __instance.CreateTween().SetParallel();
            CardTweenField?.SetValue(__instance, cardTween);

            for (int i = 0; i < count; i++)
            {
                int row = i / cols;
                int col = i % cols;
                int rowCount = Math.Min(cols, count - row * cols);
                float rowStartX = -(rowCount - 1) * xSpacing * 0.5f;
                Vector2 targetOffset = new(
                    rowStartX + col * xSpacing,
                    -totalHeight * 0.5f + row * ySpacing);

                RelicModel relic = relics[i];
                NRelicBasicHolder holder = NRelicBasicHolder.Create(relic)!;
                holder.Scale = Vector2.One * scale;
                relicRow.AddChildSafely(holder);
                holder.Connect(
                    NClickableControl.SignalName.Released,
                    Callable.From<NRelicBasicHolder>(h => SelectHolderMethod?.Invoke(__instance, new object[] { h })));

                Vector2 targetPos = holder.Position + targetOffset;
                cardTween.TweenProperty(holder, "position", targetPos, 0.5)
                    .SetEase(Tween.EaseType.Out)
                    .SetTrans(Tween.TransitionType.Expo);
                cardTween.TweenProperty(holder, "modulate", Colors.White, 1.0)
                    .SetEase(Tween.EaseType.Out)
                    .SetTrans(Tween.TransitionType.Cubic)
                    .From(Colors.Black);
            }

            NChoiceSelectionSkipButton skipButton = __instance.GetNode<NChoiceSelectionSkipButton>("SkipButton");
            SkipButtonField?.SetValue(__instance, skipButton);
            skipButton.Connect(
                NClickableControl.SignalName.Released,
                Callable.From<NButton>(b => OnSkipReleasedMethod?.Invoke(__instance, new object[] { b })));
            skipButton.AnimateIn();

            List<NRelicBasicHolder> holders = relicRow.GetChildren().OfType<NRelicBasicHolder>().ToList();
            if (holders.Count > 0)
            {
                NRelicBasicHolder midHolder = holders[holders.Count / 2];
                skipButton.FocusNeighborTop = midHolder.GetPath();
            }
            skipButton.FocusNeighborBottom = skipButton.GetPath();
            skipButton.FocusNeighborLeft = skipButton.GetPath();
            skipButton.FocusNeighborRight = skipButton.GetPath();

            int childCount = relicRow.GetChildCount();
            for (int j = 0; j < childCount; j++)
            {
                Control child = relicRow.GetChild<Control>(j);
                int row = j / cols;
                int col = j % cols;
                int rowStart = row * cols;
                int rowEnd = Math.Min(childCount - 1, rowStart + cols - 1);

                child.FocusNeighborLeft = relicRow.GetChild(j > rowStart ? j - 1 : rowEnd).GetPath();
                child.FocusNeighborRight = relicRow.GetChild(j < rowEnd ? j + 1 : rowStart).GetPath();

                int upIdx = j - cols;
                int downIdx = j + cols;
                child.FocusNeighborTop = upIdx >= 0 ? relicRow.GetChild(upIdx).GetPath() : child.GetPath();
                child.FocusNeighborBottom = downIdx < childCount ? relicRow.GetChild(downIdx).GetPath() : skipButton.GetPath();
            }

            return false;
        }
    }
}
