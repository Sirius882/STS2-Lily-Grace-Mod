using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using Lily.Cards;
using Lily.Mechanics;
using Lily.Powers;
using Lily.Relics;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.ControllerInput;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.Fonts;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.Capstones;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Nodes.Vfx.Cards;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;

namespace Lily.Visuals;

/// <summary>
/// 预掷骰队列与瓶中预言（Bottled Portent）战斗统一浮窗：
/// - 拖曳队列/托盘空白边框可自由移动整个浮窗位置；悬浮在骰子上触发备选动画。
/// - 战斗全程保持队列托盘显示；上轮骰子退场时调用原版卡牌移除出牌组动画（vfx_card_remove）烧毁，并为新骰入场预留动画钩子。
/// - 实时追踪所有实体的优势层数、眩晕、意图及召唤友方；悬停或瞄准卡牌（未松手打出）时实时预测打出后的队列状态与 E1/A1 意图落点，指针收回立即恢复。
/// </summary>
public partial class LilyPortentHudControl : Control
{
    private const string Art = "res://lily/images/ui/combat/portent/";
    private const string TrayCutoutShaderPath = "res://lily/shaders/portent_tray_cutout.gdshader";
    private const string IntentBandShaderPath = "res://lily/shaders/portent_intent_band.gdshader";
    private const string IntentSweepShaderPath = "res://lily/shaders/portent_intent_sweep.gdshader";
    private const float QueueDieSize = 54f;
    private const float QueueDieStep = 60f;
    private const float TrayDieSize = 50f;
    private const float TrayDieStep = 60f;
    private const float QueuePanelHeight = 108f;
    private const float TrayInsetX = 10.5f;
    private const float TrayInsetY = 8.5f;
    private const float SweepSpeedPxPerSec = 140f;

    // 跨回合与跨战斗记住玩家拖曳过的浮窗偏移量
    private static Vector2? _savedWindowOffset;

    private static readonly Color[] EnemyPalette =
    [
        new("E67E66"),
        new("E5B75C"),
        new("E384B6"),
        new("B688EA"),
        new("F0965E"),
        new("C97A8A")
    ];

    private static readonly Color[] AllyPalette =
    [
        new("5DC9B4"),
        new("6EB5E8"),
        new("86D49A")
    ];

    private static readonly Color RewriteCrimsonPlum = new("DF538D");
    private static readonly Color RewriteRoseGlow = new("FFC2DE");
    private static readonly Color RewriteRadiantGold = new("FFD463");
    private static readonly Color RewriteRadiantIvory = new("FFF6D2");
    private static readonly Color CreepManipPrimary = new("CC4A7A");
    private static readonly Color CreepManipSecondary = new("F9BED7");
    private static readonly Color BloomManipPrimary = new("BDA4F0");
    private static readonly Color BloomManipSecondary = new("F7F0FF");
    private static readonly Color GardenBloomPrimary = new("6CD196");
    private static readonly Color GardenBloomSecondary = new("FFF3B0");

    private static readonly AccessTools.FieldRef<NPlayerHand, NCardPlay?> CurrentCardPlayRef =
        AccessTools.FieldRefAccess<NPlayerHand, NCardPlay?>("_currentCardPlay");

    private static readonly Func<NTargetManager, Node?>? HoveredNodeGetter =
        CreateHoveredNodeGetter();

    private static Func<NTargetManager, Node?>? CreateHoveredNodeGetter()
    {
        var method = AccessTools.PropertyGetter(typeof(NTargetManager), "HoveredNode");
        if (method == null)
        {
            return null;
        }
        return (Func<NTargetManager, Node?>)Delegate.CreateDelegate(typeof(Func<NTargetManager, Node?>), method);
    }

    private readonly List<LilyPortentDieButton> _queueButtons = new();
    private readonly List<LilyPortentDieButton> _trayButtons = new();
    private readonly Dictionary<int, Texture2D?> _faceCache = new();
    private readonly List<IntentSpan> _intentSpans = new();
    private readonly List<int> _lastLiveQueueValues = new();
    private readonly List<Vector2> _lastLiveQueueLocalCenters = new();
    private int _lastLiveQueueRound = -1;
    private int _intentOverflowCount;

    private Player? _player;
    private NinePatchRect? _queueFrame;
    private NinePatchRect? _trayFrame;
    private Control? _intentOverlay;
    private Control? _intentSweepOverlay;
    private Label? _previewLabel;
    private TextureRect? _waitingSpinRect;
    private float _waitingSpinElapsed;
    private Label? _trayLabel;
    private Texture2D? _orbit;

    private float _sweepElapsed;
    private float _currentSweepX;
    private bool _hasActiveSweep;

    private bool _isDraggingWindow;
    private Vector2 _dragStartMouseGlobal;
    private Vector2 _dragStartOffset;

    private int? _selectedTrayIndex;
    private int? _selectedQueueIndex;
    private bool _refreshQueued;
    private double _pollAccum;
    private string _lastWorldSig = string.Empty;

    // 队列内联交互覆盖层状态（挂载在 GlobalUi.AboveTopBarVfxContainer，彻底阻断对 TopBar/设置/手牌的误点穿透）
    private ActiveQueueSession? _activeSession;
    private Control? _modalOverlayRoot;
    private ColorRect? _spotlightBackdrop;
    private Control? _modalStage;
    private NinePatchRect? _modalQueueFrame;
    private ShaderMaterial? _trayCutoutMat;
    private Control? _modalIntentOverlay;
    private Control? _modalIntentSweepOverlay;
    private readonly List<LilyPortentDieButton> _modalQueueButtons = new();
    private Label? _promptBar;
    private Control? _discardOverlay;
    private PeekStyleIconButton? _confirmBtn;
    private PeekStyleIconButton? _undoBtn;
    private PeekStyleIconButton? _peekBtn;
    private LilyPortentDieButton? _endRightBtn;
    private LilyPortentDieButton? _endLeftBtn;
    private Label? _endRightLabel;
    private Label? _endLeftLabel;
    private ActionPillButton? _deltaPlusBtn;
    private ActionPillButton? _deltaMinusBtn;
    private RewriteLegendControl? _rewriteLegend;
    private Texture2D? _confirmOnTex;
    private Texture2D? _confirmOffTex;
    private Texture2D? _resetTex;
    private Texture2D? _peekTex;
    private Texture2D? _peekSdfTex;
    private bool _leadSessionDismissedForCurrentRelic;
    private List<int>? _pendingRewriteCascadeIndices;
    private ulong _lastRewriteCascadeMs;
    private bool _suppressNextManipRipple;

    private sealed class ActiveQueueSession
    {
        public required LilyQueueInteractionRequest Request { get; init; }
        public required int[] InitialValues { get; init; }
        public required bool[] InitialGateMarks { get; init; }
        public required List<int> CurrentOrder { get; set; }
        public required TaskCompletionSource<List<int>> Tcs { get; init; }
        public required Vector2[] TargetPositions { get; init; }
        public LeadWeighted20SidedDie? LeadRelic { get; init; }
        public int LeadRoundNumber { get; init; }

        // DiscardRightmost state
        public int DiscardCount { get; set; }

        // FreePick / Invert state
        public HashSet<int> PickedIndices { get; } = new();

        // DragMove / DragSwapTwo state
        public int? DraggingOrigIndex { get; set; }
        public int DragStartPos { get; set; }
        public List<int>? PreDragOrder { get; set; }
        public Vector2 DragGrabOffset { get; set; }
        public float LastDragMouseX { get; set; }
        public int LastHoverSlot { get; set; } = -1;
        public bool DragPointerMoved { get; set; }
        public (int FromOrig, int ToSlot)? StagedMove { get; set; }
        public (int OrigA, int OrigB)? StagedSwap { get; set; }
        public bool HasValidCommit { get; set; }
        public int SpringBackOrigIndex { get; set; } = -1;

        // PickEndSlot state (0 = rightmost, 1 = leftmost)
        public int? SelectedEndSlot { get; set; }

        // AdjustDieDelta (Lead-weighted Die) state
        public int? LeadSelectedOrigIndex { get; set; }
        public int? LeadSelectedDelta { get; set; }

        // RewriteOneOrTwenty (Wish Option A) state
        public LilyPortentDieButton.RewriteVisualState[]? RewriteStates { get; set; }

        // Peek toggle state (matches vanilla NPeekButton)
        public bool IsPeeking { get; set; }
    }

    public static LilyPortentHudControl? FindForCombatUi()
    {
        NCombatUi? ui = NCombatRoom.Instance?.Ui;
        if (ui == null || !GodotObject.IsInstanceValid(ui))
        {
            return null;
        }
        LilyPortentHudControl? hud = ui.GetNodeOrNull<LilyPortentHudControl>("LilyPortentHud");
        return hud != null && GodotObject.IsInstanceValid(hud) ? hud : null;
    }

    private readonly record struct IntentSpan(int StartIdx, int EndIdx, Color Color, string Label, string Tooltip);
    private readonly record struct ProjectedDie(int? Value, bool Unknown, bool Swapped);

    public void Initialize(Player player)
    {
        _player = player;
        _sweepElapsed = 0f;
        EnsureBuilt();
        ApplySavedOffset();
        Refresh();
    }

    public override void _EnterTree()
    {
        base._EnterTree();
        LilyPreRolledDiceController.GlobalQueueStateChanged += OnStateChanged;
        LilyPreRolledDiceController.QueueRewritten += OnQueueRewritten;
        LilyBottledPortentPower.GlobalPortentStateChanged += OnStateChanged;
        LeadWeighted20SidedDie.TargetingStateChanged += OnStateChanged;
        CombatManager.Instance.TurnStarted += OnTurnChanged;
        CombatManager.Instance.CombatEnded += OnCombatEnded;
        SetProcess(true);
    }

    public override void _ExitTree()
    {
        base._ExitTree();
        LilyPreRolledDiceController.GlobalQueueStateChanged -= OnStateChanged;
        LilyPreRolledDiceController.QueueRewritten -= OnQueueRewritten;
        LilyBottledPortentPower.GlobalPortentStateChanged -= OnStateChanged;
        LeadWeighted20SidedDie.TargetingStateChanged -= OnStateChanged;
        CombatManager.Instance.TurnStarted -= OnTurnChanged;
        CombatManager.Instance.CombatEnded -= OnCombatEnded;
        FinishActiveSession(cancelOrFallback: true);
        if (_modalOverlayRoot != null && GodotObject.IsInstanceValid(_modalOverlayRoot))
        {
            _modalOverlayRoot.QueueFree();
            _modalOverlayRoot = null;
        }
    }

    private void OnQueueRewritten(IReadOnlyList<int> changedIndices)
    {
        if (!IsInstanceValid(this) || !IsInsideTree())
        {
            return;
        }
        _pendingRewriteCascadeIndices = changedIndices.ToList();
        _suppressNextManipRipple = true;
        OnStateChanged();
    }

    /// <summary>
    /// 在实时队列上自左向右播放「祈愿」全队列改写级联光效（汇入最右侧下一掷）。
    /// </summary>
    public void PlayQueueRewriteCascade(IReadOnlyList<int>? changedIndices = null)
    {
        if (!IsInstanceValid(this) || !IsInsideTree() || _queueButtons.Count == 0)
        {
            return;
        }
        ulong nowMs = Time.GetTicksMsec();
        if (nowMs - _lastRewriteCascadeMs < 260)
        {
            return;
        }
        _lastRewriteCascadeMs = nowMs;

        HashSet<int>? changedSet = changedIndices != null && changedIndices.Count > 0
            ? new HashSet<int>(changedIndices)
            : null;
        int qCount = _queueButtons.Count;
        for (int i = 0; i < qCount; i++)
        {
            LilyPortentDieButton btn = _queueButtons[i];
            if (!btn.Visible)
            {
                continue;
            }
            int col = Math.Max(0, LilyPreRolledDiceController.QueueSize - 1 - i);
            float delay = col * 0.042f;
            int val = btn.DieValue;
            bool wasChanged = changedSet == null || changedSet.Contains(i);
            if (!wasChanged)
            {
                btn.PlayManipulationRipple(new Color("B99CF0"), new Color("F3ECFF"), delay, 0.36f);
            }
            else if (val == 20)
            {
                btn.PlayRewriteBurst(mode: 0, delaySeconds: delay, duration: 0.62f);
            }
            else if (val == 1)
            {
                btn.PlayRewriteBurst(mode: 1, delaySeconds: delay, duration: 0.62f);
            }
            else
            {
                btn.PlayRewriteBurst(mode: 2, delaySeconds: delay, duration: 0.50f);
            }
        }
    }

    private void OnStateChanged()
    {
        if (_refreshQueued || !IsInstanceValid(this) || !IsInsideTree())
        {
            return;
        }
        _refreshQueued = true;
        Callable.From(Refresh).CallDeferred();
    }

    private void OnTurnChanged(CombatState state)
    {
        if (state.CurrentSide == CombatSide.Player)
        {
            _sweepElapsed = 0f;
        }
        OnStateChanged();
    }

    private void OnCombatEnded(MegaCrit.Sts2.Core.Rooms.CombatRoom _)
    {
        FinishActiveSession(cancelOrFallback: true);
        OnStateChanged();
    }

    private void EnsureBuilt()
    {
        if (_queueFrame != null)
        {
            return;
        }

        Name = "LilyPortentHud";
        MouseFilter = MouseFilterEnum.Ignore;
        AnchorLeft = AnchorRight = 0.5f;
        AnchorTop = AnchorBottom = 0.082f;
        OffsetLeft = -335f;
        OffsetRight = 335f;
        OffsetTop = 0f;
        OffsetBottom = 235f;
        // 保持 ZIndex = 0，使 NCombatUi.OnHandSelectModeEntered 将手牌移至最前时，
        // 弃牌/选牌暗遮罩与顶部提示文字不会被预掷骰浮窗遮挡。
        ZIndex = 0;
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;

        Texture2D? frameTex = ResourceLoader.Load<Texture2D>(Art + "frame.png");
        _orbit = ResourceLoader.Load<Texture2D>(Art + "orbit.png");

        _queueFrame = new NinePatchRect
        {
            Name = "LilyQueueFrame",
            Texture = frameTex,
            MouseFilter = MouseFilterEnum.Stop,
            MouseDefaultCursorShape = CursorShape.Move,
            Scale = Vector2.One / 3f,
            PatchMarginLeft = 82 * 3,
            PatchMarginRight = 82 * 3,
            PatchMarginTop = 54 * 3,
            PatchMarginBottom = 54 * 3,
            Modulate = new Color(1f, 1f, 1f, 0.90f),
            TooltipText = ResolveUiText("QUEUE_DRAG_TIP", "Drag empty tray area to move window")
        };
        _queueFrame.GuiInput += OnFrameGuiInput;
        AddChild(_queueFrame);

        _waitingSpinRect = new TextureRect
        {
            Name = "WaitingSpinDie",
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = MouseFilterEnum.Ignore,
            Visible = false
        };
        AddChild(_waitingSpinRect);

        _intentOverlay = new IntentOverlayControl(this)
        {
            Name = "IntentOverlay",
            MouseFilter = MouseFilterEnum.Ignore,
            ZIndex = 0
        };
        AddChild(_intentOverlay);

        _intentSweepOverlay = new IntentSweepOverlayControl(this)
        {
            Name = "IntentSweepOverlay",
            MouseFilter = MouseFilterEnum.Ignore,
            ZIndex = 5
        };
        AddChild(_intentSweepOverlay);

        _previewLabel = MakeLabel("PreviewLabel", "kreon_regular", FontType.Regular);
        _previewLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _previewLabel.AddThemeFontSizeOverride("font_size", 15);
        _previewLabel.AddThemeColorOverride("font_outline_color", new Color("1D1528E6"));
        _previewLabel.AddThemeConstantOverride("outline_size", 5);

        _trayFrame = new NinePatchRect
        {
            Name = "LilyTrayFrame",
            Texture = frameTex,
            MouseFilter = MouseFilterEnum.Stop,
            MouseDefaultCursorShape = CursorShape.Move,
            Scale = Vector2.One / 3f,
            PatchMarginLeft = 82 * 3,
            PatchMarginRight = 82 * 3,
            PatchMarginTop = 54 * 3,
            PatchMarginBottom = 54 * 3,
            Modulate = new Color(1f, 1f, 1f, 0.92f),
            TooltipText = ResolveUiText("QUEUE_DRAG_TIP", "Drag empty tray area to move window")
        };
        _trayFrame.GuiInput += OnFrameGuiInput;
        AddChild(_trayFrame);

        _trayLabel = MakeLabel("TrayLabel", "spectral_bold", FontType.Bold);
        _trayLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _trayLabel.AddThemeFontSizeOverride("font_size", 14);
        _trayLabel.AddThemeColorOverride("font_color", new Color("2D223A"));
        _trayLabel.AddThemeColorOverride("font_outline_color", new Color("FFFFFFDD"));
        _trayLabel.AddThemeConstantOverride("outline_size", 3);

        _confirmOnTex = ResourceLoader.Load<Texture2D>(Art + "queue_confirm_on.png");
        _confirmOffTex = ResourceLoader.Load<Texture2D>(Art + "queue_confirm_off.png");
        _resetTex = ResourceLoader.Load<Texture2D>(Art + "queue_reset.png");
        _peekTex = ResourceLoader.Load<Texture2D>("res://images/atlases/ui_atlas.sprites/peek_button.tres")
                   ?? ResourceLoader.Load<Texture2D>("res://images/packed/common_ui/peek_button.png");
        _peekSdfTex = ResourceLoader.Load<Texture2D>("res://images/packed/common_ui/peek_button_sdf.png");
    }

    private void EnsureModalOverlayBuilt()
    {
        // 挂载到 GlobalUi.AboveTopBarVfxContainer（在 run.tscn 中位于 RoomContainer、RelicInventory、TopBar 之后），
        // 确保视觉与 Godot 输入命中优先级均高于顶栏设置按钮与战斗场景；同时 Child 0 为暗遮罩、Child 1 为操作舞台，
        // 保证遮罩吞掉所有外部点击而绝不抢走骰子或确认/重置按钮的点击事件。
        Node? desiredParent = NRun.Instance?.GlobalUi?.AboveTopBarVfxContainer;
        if (desiredParent == null || !GodotObject.IsInstanceValid(desiredParent))
        {
            desiredParent = GetParent();
        }
        if (desiredParent == null || !GodotObject.IsInstanceValid(desiredParent))
        {
            return;
        }

        if (_modalOverlayRoot != null && GodotObject.IsInstanceValid(_modalOverlayRoot))
        {
            if (_modalOverlayRoot.GetParent() != desiredParent)
            {
                _modalOverlayRoot.GetParent()?.RemoveChild(_modalOverlayRoot);
                desiredParent.AddChild(_modalOverlayRoot);
            }
            desiredParent.MoveChild(_modalOverlayRoot, desiredParent.GetChildCount() - 1);
            return;
        }

        _modalOverlayRoot = new Control
        {
            Name = "LilyQueueModalOverlay",
            MouseFilter = MouseFilterEnum.Ignore,
            Visible = false,
            ZIndex = 10,
            TextureFilter = TextureFilterEnum.LinearWithMipmaps
        };
        _modalOverlayRoot.SetAnchorsPreset(LayoutPreset.FullRect);
        desiredParent.AddChild(_modalOverlayRoot);
        desiredParent.MoveChild(_modalOverlayRoot, desiredParent.GetChildCount() - 1);

        // Child 0: 全屏暗遮罩（画在最下层，但命中检测排在 Child 1 之后，因此吞掉所有外部误点，绝不拦截新 UI）
        _spotlightBackdrop = new ColorRect
        {
            Name = "LilyQueueSpotlightBackdrop",
            Color = new Color(0f, 0f, 0f, 0f),
            MouseFilter = MouseFilterEnum.Ignore,
            Visible = true
        };
        _spotlightBackdrop.SetAnchorsPreset(LayoutPreset.FullRect);
        _modalOverlayRoot.AddChild(_spotlightBackdrop);

        // Child 1: 交互舞台（仅包含托盘、骰子、确认/重置图标按钮及可选虚拟端位/调点药丸，无多余紫框）
        _modalStage = new Control
        {
            Name = "LilyQueueModalStage",
            MouseFilter = MouseFilterEnum.Ignore
        };
        _modalOverlayRoot.AddChild(_modalStage);

        Texture2D? frameTex = ResourceLoader.Load<Texture2D>(Art + "frame.png");
        Texture2D? cutoutMaskTex = GetFace(0);
        Shader? cutoutShader = ResourceLoader.Load<Shader>(TrayCutoutShaderPath);
        _trayCutoutMat = new ShaderMaterial { Shader = cutoutShader };
        _trayCutoutMat.SetShaderParameter("cutout_enabled", false);
        if (cutoutMaskTex != null)
        {
            _trayCutoutMat.SetShaderParameter("cutout_mask_tex", cutoutMaskTex);
        }
        _trayCutoutMat.SetShaderParameter("cutout_size_px", new Vector2(45f, 45f));
        _trayCutoutMat.SetShaderParameter("cutout_alpha", 0.22f);
        _trayCutoutMat.SetShaderParameter("coord_scale", 3.0f);
        _trayCutoutMat.SetShaderParameter("rim_width_px", 1.4f);
        _trayCutoutMat.SetShaderParameter("rim_strength", 0.18f);
        _trayCutoutMat.SetShaderParameter("rim_color", new Color(0.32f, 0.26f, 0.44f, 1f));
        _modalQueueFrame = new NinePatchRect
        {
            Name = "LilyModalQueueFrame",
            Texture = frameTex,
            Material = _trayCutoutMat,
            MouseFilter = MouseFilterEnum.Stop,
            MouseDefaultCursorShape = CursorShape.Arrow,
            Scale = Vector2.One / 3f,
            PatchMarginLeft = 82 * 3,
            PatchMarginRight = 82 * 3,
            PatchMarginTop = 54 * 3,
            PatchMarginBottom = 54 * 3,
            Modulate = Colors.White
        };
        _modalStage.AddChild(_modalQueueFrame);

        _modalIntentOverlay = new IntentOverlayControl(this)
        {
            Name = "LilyModalIntentOverlay",
            MouseFilter = MouseFilterEnum.Ignore,
            Visible = false,
            ZIndex = 1
        };
        _modalStage.AddChild(_modalIntentOverlay);

        _modalIntentSweepOverlay = new IntentSweepOverlayControl(this)
        {
            Name = "LilyModalIntentSweepOverlay",
            MouseFilter = MouseFilterEnum.Ignore,
            Visible = false,
            ZIndex = 6
        };
        _modalStage.AddChild(_modalIntentSweepOverlay);

        _discardOverlay = new DiscardOverlayControl(this)
        {
            Name = "LilyDiscardOverlay",
            MouseFilter = MouseFilterEnum.Ignore,
            Visible = false,
            ZIndex = 12
        };
        _modalStage.AddChild(_discardOverlay);

        _confirmBtn = new PeekStyleIconButton(
            _confirmOnTex,
            _confirmOffTex,
            ResolveUiText("QUEUE_OP_CONFIRM", "Confirm"))
        {
            Name = "LilyQueueConfirmBtn",
            Visible = false,
            ZIndex = 20,
            Size = new Vector2(80f, 80f)
        };
        _confirmBtn.Pressed += OnConfirmClicked;
        _modalStage.AddChild(_confirmBtn);

        _undoBtn = new PeekStyleIconButton(
            _resetTex,
            _resetTex,
            ResolveUiText("QUEUE_OP_UNDO", "Reset"))
        {
            Name = "LilyQueueUndoBtn",
            Visible = false,
            ZIndex = 20,
            Size = new Vector2(74f, 74f)
        };
        _undoBtn.Pressed += OnUndoClicked;
        _modalStage.AddChild(_undoBtn);

        _peekBtn = new PeekStyleIconButton(
            _peekTex,
            _peekTex,
            ResolveUiText("QUEUE_OP_PEEK", "Peek battlefield"),
            glowTex: _peekSdfTex)
        {
            Name = "LilyQueuePeekBtn",
            Visible = false,
            ZIndex = 25,
            Size = new Vector2(74f, 74f)
        };
        _peekBtn.Pressed += OnPeekClicked;
        _modalStage.AddChild(_peekBtn);

        _endRightBtn = new LilyPortentDieButton
        {
            Name = "LilyEndRightGhost",
            DragKind = "lily_end_slot",
            SlotIndex = 0,
            Orbit = _orbit,
            Visible = false,
            ZIndex = 16,
            Size = Vector2.One * QueueDieSize
        };
        _endRightBtn.OverlayMouseButton += (b, mb) =>
        {
            if (mb.Pressed) OnEndSlotClicked(0);
        };
        _modalStage.AddChild(_endRightBtn);

        _endLeftBtn = new LilyPortentDieButton
        {
            Name = "LilyEndLeftGhost",
            DragKind = "lily_end_slot",
            SlotIndex = 1,
            Orbit = _orbit,
            Visible = false,
            ZIndex = 16,
            Size = Vector2.One * QueueDieSize
        };
        _endLeftBtn.OverlayMouseButton += (b, mb) =>
        {
            if (mb.Pressed) OnEndSlotClicked(1);
        };
        _modalStage.AddChild(_endLeftBtn);

        _endRightLabel = new Label
        {
            Name = "EndRightLabel",
            MouseFilter = MouseFilterEnum.Ignore,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Text = ResolveUiText("QUEUE_OP_END_RIGHT", "Rightmost"),
            ZIndex = 17,
            Visible = false
        };
        ApplyVanillaPromptFont(_endRightLabel, 14, outlineSize: 4);
        _modalStage.AddChild(_endRightLabel);

        _endLeftLabel = new Label
        {
            Name = "EndLeftLabel",
            MouseFilter = MouseFilterEnum.Ignore,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Text = ResolveUiText("QUEUE_OP_END_LEFT", "Leftmost"),
            ZIndex = 17,
            Visible = false
        };
        ApplyVanillaPromptFont(_endLeftLabel, 14, outlineSize: 4);
        _modalStage.AddChild(_endLeftLabel);

        _deltaPlusBtn = new ActionPillButton("+3", isPrimary: true)
        {
            Name = "LilyLeadDeltaPlusBtn",
            Visible = false,
            ZIndex = 22,
            Size = new Vector2(56f, 34f)
        };
        _deltaPlusBtn.Pressed += () => OnLeadDeltaSelected(3);
        _modalStage.AddChild(_deltaPlusBtn);

        _deltaMinusBtn = new ActionPillButton("−3", isPrimary: true)
        {
            Name = "LilyLeadDeltaMinusBtn",
            Visible = false,
            ZIndex = 22,
            Size = new Vector2(56f, 34f)
        };
        _deltaMinusBtn.Pressed += () => OnLeadDeltaSelected(-3);
        _modalStage.AddChild(_deltaMinusBtn);

        _rewriteLegend = new RewriteLegendControl
        {
            Name = "LilyRewriteLegend",
            MouseFilter = MouseFilterEnum.Ignore,
            Visible = false,
            ZIndex = 22,
            Size = new Vector2(560f, 32f)
        };
        _modalStage.AddChild(_rewriteLegend);

        // Child 2: 原版 SelectionHeader 体例简洁纯文字说明（置于血条下方 buff 与手牌上边缘之间的空白带）
        _promptBar = new Label
        {
            Name = "LilyQueuePromptText",
            MouseFilter = MouseFilterEnum.Ignore,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        _promptBar.AnchorLeft = 0f;
        _promptBar.AnchorRight = 1f;
        _promptBar.AnchorTop = 0.788f;
        _promptBar.AnchorBottom = 0.788f;
        _promptBar.OffsetLeft = 0f;
        _promptBar.OffsetRight = 0f;
        _promptBar.OffsetTop = -24f;
        _promptBar.OffsetBottom = 24f;
        ApplyVanillaPromptFont(_promptBar, 32, outlineSize: 16);
        _modalOverlayRoot.AddChild(_promptBar);
    }

    private static void ApplyVanillaPromptFont(Label label, int fontSize, int outlineSize)
    {
        // 原版 SelectionHeader 为 MegaRichTextLabel，其 normal_font 使用 FontType.Regular 替换
        // （简体中文下对应 noto_sans_mono_cjksc_regular_shared.tres），英文则沿用 kreon_bold_glyph_space_two.tres。
        Font? res = ResourceLoader.Load<Font>("res://themes/kreon_bold_glyph_space_two.tres")
                    ?? ResourceLoader.Load<Font>("res://fonts/kreon_bold.ttf");
        if (res != null)
        {
            label.AddThemeFontOverride("font", res);
            label.ApplyLocaleFontSubstitution(FontType.Regular, "font");
        }
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeColorOverride("font_color", new Color(1f, 0.964706f, 0.886275f, 1f));
        label.AddThemeColorOverride("font_outline_color", new Color(0f, 0f, 0f, 0.25098f));
        label.AddThemeConstantOverride("outline_size", outlineSize);
    }

    private void ApplySavedOffset()
    {
        Vector2 delta = _savedWindowOffset ?? Vector2.Zero;
        OffsetLeft = -335f + delta.X;
        OffsetRight = 335f + delta.X;
        OffsetTop = delta.Y;
        OffsetBottom = 235f + delta.Y;
        ClampOffsetToViewport();
    }

    private void OnFrameGuiInput(InputEvent @event)
    {
        if (_activeSession != null)
        {
            return;
        }
        if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
        {
            if (mb.Pressed)
            {
                _isDraggingWindow = true;
                _dragStartMouseGlobal = GetGlobalMousePosition();
                _dragStartOffset = new Vector2(OffsetLeft + 335f, OffsetTop);
                GetViewport()?.SetInputAsHandled();
            }
            else if (_isDraggingWindow)
            {
                _isDraggingWindow = false;
                _savedWindowOffset = new Vector2(OffsetLeft + 335f, OffsetTop);
                GetViewport()?.SetInputAsHandled();
            }
        }
        else if (@event is InputEventMouseMotion && _isDraggingWindow)
        {
            Vector2 move = GetGlobalMousePosition() - _dragStartMouseGlobal;
            Vector2 next = _dragStartOffset + move;
            OffsetLeft = -335f + next.X;
            OffsetRight = 335f + next.X;
            OffsetTop = next.Y;
            OffsetBottom = 235f + next.Y;
            ClampOffsetToViewport();
            _savedWindowOffset = new Vector2(OffsetLeft + 335f, OffsetTop);
            GetViewport()?.SetInputAsHandled();
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (_activeSession != null)
        {
            HandleOverlayGlobalInput(@event);
            return;
        }
        if (@event is InputEventMouseButton rmb && rmb.ButtonIndex == MouseButton.Right && rmb.Pressed &&
            LeadWeighted20SidedDie.ActiveTargetingRelic != null)
        {
            LeadWeighted20SidedDie.ClearActiveTargeting();
            GetViewport()?.SetInputAsHandled();
            return;
        }
        if (_isDraggingWindow && @event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left && !mb.Pressed)
        {
            _isDraggingWindow = false;
            _savedWindowOffset = new Vector2(OffsetLeft + 335f, OffsetTop);
        }
    }

    private void ClampOffsetToViewport()
    {
        Viewport? vp = GetViewport();
        if (vp == null)
        {
            return;
        }
        Rect2 vr = vp.GetVisibleRect();
        float halfW = vr.Size.X * 0.5f;
        float minDeltaX = -halfW + 335f + 12f;
        float maxDeltaX = halfW - 335f - 12f;
        float baseY = vr.Size.Y * 0.082f;
        float minDeltaY = -baseY + 24f;
        float maxDeltaY = vr.Size.Y - baseY - QueuePanelHeight - 16f;
        float dx = Mathf.Clamp(OffsetLeft + 335f, Math.Min(minDeltaX, maxDeltaX), Math.Max(minDeltaX, maxDeltaX));
        float dy = Mathf.Clamp(OffsetTop, Math.Min(minDeltaY, maxDeltaY), Math.Max(minDeltaY, maxDeltaY));
        OffsetLeft = -335f + dx;
        OffsetRight = 335f + dx;
        OffsetTop = dy;
        OffsetBottom = 235f + dy;
    }

    private Label MakeLabel(string name, string font, FontType type)
    {
        var label = new Label
        {
            Name = name,
            MouseFilter = MouseFilterEnum.Ignore,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        AddChild(label);
        Font? res = ResourceLoader.Load<Font>($"res://fonts/{font}.ttf");
        if (res != null)
        {
            label.AddThemeFontOverride("font", res);
            label.ApplyLocaleFontSubstitution(type, "font");
        }
        return label;
    }

    private Texture2D? GetFace(int value)
    {
        value = Math.Clamp(value, 0, 20);
        if (!_faceCache.TryGetValue(value, out Texture2D? tex) || (tex != null && !GodotObject.IsInstanceValid(tex)))
        {
            tex = ResourceLoader.Load<Texture2D>($"{Art}d20_{value:00}.png");
            _faceCache[value] = tex;
        }
        return tex;
    }

    public override void _Process(double delta)
    {
        if (_activeSession != null)
        {
            if (_modalOverlayRoot != null && GodotObject.IsInstanceValid(_modalOverlayRoot))
            {
                bool blockedByGlobalMenu = (NCapstoneContainer.Instance?.InUse == true) ||
                                           (NMapScreen.Instance?.IsOpen == true);
                _modalOverlayRoot.Visible = !blockedByGlobalMenu;
            }
            UpdateOverlayAnimations((float)delta);
            if (!_activeSession.IsPeeking)
            {
                AdvanceIntentSweep((float)delta);
            }
            return;
        }
        if (!Visible || _player == null)
        {
            return;
        }
        AdvanceIntentSweep((float)delta);
        if (_waitingSpinRect != null && _waitingSpinRect.Visible)
        {
            _waitingSpinElapsed += (float)delta;
            Texture2D? spinFrame = LilyPortentSpinFrames.GetFrame(_waitingSpinElapsed);
            if (spinFrame != null)
            {
                _waitingSpinRect.Texture = spinFrame;
            }
        }
        _pollAccum += delta;
        if (_pollAccum < 0.06)
        {
            return;
        }
        _pollAccum = 0;

        string sig = BuildWorldSignature(out CardModel? hoveredCard, out Creature? targetEnemy);
        if (sig != _lastWorldSig)
        {
            _lastWorldSig = sig;
            ApplyLiveProjection(hoveredCard, targetEnemy);
        }
    }

    private string BuildWorldSignature(out CardModel? card, out Creature? targetEnemy)
    {
        card = null;
        targetEnemy = null;
        try
        {
            NPlayerHand? hand = NCombatRoom.Instance?.Ui?.Hand;
            if (hand != null && GodotObject.IsInstanceValid(hand))
            {
                if (hand.InCardPlay)
                {
                    NCardPlay? currentPlay = CurrentCardPlayRef(hand);
                    if (currentPlay != null && GodotObject.IsInstanceValid(currentPlay) && currentPlay.Holder != null)
                    {
                        card = currentPlay.Holder.CardModel;
                    }
                }
                if (card == null && hand.FocusedHolder != null && GodotObject.IsInstanceValid(hand.FocusedHolder))
                {
                    card = hand.FocusedHolder.CardModel;
                }
            }
            NTargetManager? tm = NTargetManager.Instance;
            if (tm != null && GodotObject.IsInstanceValid(tm) && HoveredNodeGetter != null)
            {
                Node? node = HoveredNodeGetter(tm);
                if (node is NCreature nc && GodotObject.IsInstanceValid(nc) && nc.Entity.Side == CombatSide.Enemy && nc.Entity.IsAlive)
                {
                    targetEnemy = nc.Entity;
                }
            }
        }
        catch
        {
        }

        StringBuilder sb = new(128);
        sb.Append(card?.GetHashCode() ?? 0).Append(':').Append(card?.IsUpgraded == true ? 1 : 0).Append(':');
        sb.Append(targetEnemy?.GetHashCode() ?? 0).Append('|');

        ICombatState? cs = _player?.Creature.CombatState;
        if (cs != null && _player != null)
        {
            sb.Append("Q:");
            LilyPreRolledDiceController? q = LilyPreRolledDiceController.GetFor(_player);
            if (q != null)
            {
                for (int i = 0; i < q.Queue.Count; i++)
                {
                    sb.Append(q.Queue[i]).Append(q.IsGateMarkedAt(i) ? '!' : ',');
                }
            }
            sb.Append("|L:").Append(LeadWeighted20SidedDie.ActiveTargetingRelic != null ? 1 : 0).Append('|');

            // 追踪所有存活敌人及友方召唤物的优势层数、眩晕与攻击意图变化
            foreach (Creature c in cs.Allies)
            {
                if (!c.IsAlive || c.IsPlayer || c.Monster == null) continue;
                int hits = CountAttackIntentHits(c);
                int adv = LilyStatService.CalculateAdvantageLayers(c);
                sb.Append("A").Append(c.GetHashCode()).Append('=').Append(hits).Append('/').Append(adv).Append(',');
            }
            sb.Append("P").Append(LilyStatService.CalculateAdvantageLayers(_player.Creature)).Append('|');
            foreach (Creature e in cs.Enemies)
            {
                if (!e.IsAlive || e.Monster == null) continue;
                int hits = CountAttackIntentHits(e);
                int adv = LilyStatService.CalculateAdvantageLayers(e);
                bool dazed = IsCreatureStunnedOrDazed(e);
                int atkAdv = LilyStatService.GetAttackAdvantageLevel(e.Player, e, _player.Creature);
                int savAdv = LilyStatService.GetAdvantageLevel(e.Player, e, LilyRollKind.Save, _player.Creature);
                sb.Append("E").Append(e.GetHashCode()).Append('=').Append(hits).Append('/').Append(adv)
                  .Append('/').Append(dazed ? 1 : 0).Append('/').Append(atkAdv).Append('/').Append(savAdv).Append(',');
            }
        }
        return sb.ToString();
    }

    public void Refresh()
    {
        _refreshQueued = false;
        if (!IsInstanceValid(this) || !IsInsideTree())
        {
            return;
        }

        bool validCombat = _player != null &&
                           LocalContext.IsMe(_player) &&
                           _player.Character is Lily.Core.Lily &&
                           _player.Creature.IsAlive &&
                           CombatManager.Instance.IsInProgress &&
                           !CombatManager.Instance.IsOverOrEnding;
        if (!validCombat)
        {
            FinishActiveSession(cancelOrFallback: true);
            _selectedTrayIndex = null;
            _selectedQueueIndex = null;
            _lastLiveQueueValues.Clear();
            _lastLiveQueueLocalCenters.Clear();
            _lastLiveQueueRound = -1;
            Hide();
            return;
        }

        // 若正在进行内联交互，不要覆盖实时选择/拖动状态；仅在灌铅遗物被外部取消时退出。
        if (_activeSession != null)
        {
            if (_activeSession.LeadRelic != null &&
                !ReferenceEquals(LeadWeighted20SidedDie.ActiveTargetingRelic, _activeSession.LeadRelic))
            {
                FinishActiveSession(cancelOrFallback: true);
            }
            else
            {
                return;
            }
        }

        EnsureBuilt();
        LilyPreRolledDiceController? queueCtrl = LilyPreRolledDiceController.GetOrAttachShared(_player!.Creature.CombatState);
        if (queueCtrl == null)
        {
            Hide();
            return;
        }
        LilyBottledPortentPower? portentPower = _player!.Creature.GetPower<LilyBottledPortentPower>();
        bool canSwapPortent = portentPower != null && portentPower.Slots.Count > 0;

        if (!canSwapPortent)
        {
            _selectedTrayIndex = null;
            _selectedQueueIndex = null;
        }
        else
        {
            if (_selectedTrayIndex.HasValue && _selectedTrayIndex.Value >= portentPower!.Slots.Count)
                _selectedTrayIndex = null;
            if (_selectedQueueIndex.HasValue && _selectedQueueIndex.Value >= queueCtrl.Queue.Count)
                _selectedQueueIndex = null;
        }

        int qCount = queueCtrl.Queue.Count;
        bool queueCleared = _lastLiveQueueValues.Count > 0 && qCount == 0;
        bool roundReplaced = _lastLiveQueueValues.Count > 0 && qCount > 0 &&
                             _lastLiveQueueRound != -1 && queueCtrl.ActiveRoundNumber != _lastLiveQueueRound;
        bool freshRoundEntered = qCount > 0 && queueCtrl.ActiveRoundNumber != _lastLiveQueueRound;

        if (queueCleared || roundReplaced)
        {
            PlayBurnAwayDiceAnimation(_lastLiveQueueValues.ToList(), _lastLiveQueueLocalCenters.ToList());
        }

        // Queue panel layout: 战斗全程保持托盘显示（即使 qCount == 0 也不隐藏）
        float qPanelW = Math.Max(420f, LilyPreRolledDiceController.QueueSize * QueueDieStep + 42f);
        float panelCenterX = Size.X / 2f;
        _queueFrame!.Position = new Vector2(panelCenterX - qPanelW / 2f, 0f);
        _queueFrame.Size = new Vector2(qPanelW, QueuePanelHeight) * 3f;
        _queueFrame.Visible = true;

        // Item 11: Replace waiting text pill with seamless looping Blender spinning d20 sprite sheet
        if (_waitingSpinRect != null)
        {
            _waitingSpinRect.Size = Vector2.One * QueueDieSize;
            _waitingSpinRect.Position = new Vector2(panelCenterX - QueueDieSize * 0.5f, (QueuePanelHeight - QueueDieSize) * 0.5f);
            Texture2D? spinFrame = LilyPortentSpinFrames.GetFrame(_waitingSpinElapsed);
            if (spinFrame != null)
            {
                _waitingSpinRect.Texture = spinFrame;
            }
            if (qCount == 0 && !queueCleared)
            {
                _waitingSpinRect.Modulate = Colors.White;
                _waitingSpinRect.Visible = true;
            }
            else if (queueCleared)
            {
                _waitingSpinRect.Modulate = new Color(1f, 1f, 1f, 0f);
                _waitingSpinRect.Visible = true;
                Tween wtw = _waitingSpinRect.CreateTween();
                wtw.TweenInterval(0.60f);
                wtw.TweenProperty(_waitingSpinRect, "modulate:a", 1f, 0.25f);
            }
            else
            {
                _waitingSpinRect.Visible = false;
            }
        }

        bool leadTargeting = LeadWeighted20SidedDie.ActiveTargetingRelic != null &&
                             ReferenceEquals(LeadWeighted20SidedDie.ActiveTargetingRelic.Owner, _player);
        bool hasGarden = LilyPreRolledDiceController.HasGardenInHeart(_player!.Creature.CombatState);
        List<int>? changedSinceLastRefresh = null;
        if (!queueCleared && !roundReplaced && !freshRoundEntered &&
            _lastLiveQueueValues.Count == qCount && qCount > 0 &&
            _lastLiveQueueRound == queueCtrl.ActiveRoundNumber)
        {
            for (int i = 0; i < qCount; i++)
            {
                if (_lastLiveQueueValues[i] != queueCtrl.Queue[i])
                {
                    changedSinceLastRefresh ??= new List<int>();
                    changedSinceLastRefresh.Add(i);
                }
            }
        }

        EnsureButtonCount(_queueButtons, qCount, LilyPortentDieButton.DragKindQueue);
        for (int i = 0; i < qCount; i++)
        {
            int val = queueCtrl.Queue[i];
            bool gateMarked = queueCtrl.IsGateMarkedAt(i);
            bool gardenEnforced = hasGarden && queueCtrl.IsGardenMarkedAt(i);
            bool gardenHigh = hasGarden && val >= 16;
            bool gardenLow = hasGarden && val >= 1 && val <= 4;
            LilyPortentDieButton btn = _queueButtons[i];
            btn.SlotIndex = i;
            btn.SetDieValue(val, GetFace(val));
            btn.ClearProjectedDisplay();
            btn.CanInteract = canSwapPortent || (leadTargeting && val != LilyDice.WildZeroDie);
            btn.IsNextDie = i == 0;
            btn.IsGateMarked = gateMarked;
            btn.IsGardenHigh = gardenHigh;
            btn.IsGardenLow = gardenLow;
            btn.IsGardenEnforced = gardenEnforced;
            if (gateMarked || gardenHigh || gardenLow)
            {
                btn.SetProcess(true);
            }
            btn.IsSelected = _selectedQueueIndex == i;
            btn.Size = Vector2.One * QueueDieSize;
            int col = LilyPreRolledDiceController.QueueSize - 1 - i;
            float x = panelCenterX - (LilyPreRolledDiceController.QueueSize * QueueDieStep) / 2f + col * QueueDieStep + (QueueDieStep - QueueDieSize) / 2f;
            float y = 21f;
            btn.Position = new Vector2(x, y);
            string baseTip = val == LilyDice.WildZeroDie
                ? ResolveUiText("QUEUE_DIE_ZERO_TIP", "Golden Zero Die: always resolves as the best result for you")
                : i == 0
                    ? ResolveUiText("QUEUE_DIE_NEXT_TIP", $"Next d20: {val} (Rightmost)", ("Roll", val))
                    : ResolveUiText("QUEUE_DIE_SLOT_TIP", $"Queue #{i + 1}: {val}", ("Index", i + 1), ("Roll", val));
            if (gateMarked)
            {
                baseTip += "\n" + ResolveUiText("GATE_MARKED_DIE_TIP", "Gate of Heart: +3 to attack roll & +1d6 damage when consumed for an attack");
            }
            if (gardenHigh)
            {
                baseTip += "\n" + ResolveUiText("GARDEN_DIE_HIGH_TIP", "Garden in Heart: High die (≥16)");
            }
            else if (gardenLow)
            {
                baseTip += "\n" + ResolveUiText("GARDEN_DIE_LOW_TIP", "Garden in Heart: Low die (≤4)");
            }
            btn.TooltipText = baseTip;
            btn.RefreshOverlays();
            btn.Show();
        }

        // 记录当前骰子值与本地中心坐标（随浮窗拖动同步），供下回合/回合末烧毁动画使用
        _lastLiveQueueValues.Clear();
        _lastLiveQueueLocalCenters.Clear();
        for (int i = 0; i < qCount; i++)
        {
            _lastLiveQueueValues.Add(queueCtrl.Queue[i]);
            _lastLiveQueueLocalCenters.Add(_queueButtons[i].Position + _queueButtons[i].Size * 0.5f);
        }
        _lastLiveQueueRound = qCount > 0 ? queueCtrl.ActiveRoundNumber : -1;

        if (_pendingRewriteCascadeIndices != null)
        {
            List<int> cascadeIndices = _pendingRewriteCascadeIndices;
            _pendingRewriteCascadeIndices = null;
            _suppressNextManipRipple = false;
            PlayQueueRewriteCascade(cascadeIndices);
        }
        else if (freshRoundEntered && _queueButtons.Count > 0)
        {
            PlayNewDiceEnterAnimation(_queueButtons);
            if (hasGarden)
            {
                for (int i = 0; i < qCount && i < _queueButtons.Count; i++)
                {
                    if (_queueButtons[i].IsGardenHigh || _queueButtons[i].IsGardenLow)
                    {
                        int col = Math.Max(0, LilyPreRolledDiceController.QueueSize - 1 - i);
                        _queueButtons[i].PlayManipulationRipple(GardenBloomPrimary, GardenBloomSecondary, col * 0.032f, 0.52f);
                    }
                }
            }
        }
        else if (!_suppressNextManipRipple && changedSinceLastRefresh != null && changedSinceLastRefresh.Count > 0)
        {
            bool hasCreep = _player!.Creature.GetPower<LilyCreepCloserPower>() != null;
            bool hasBloom = _player!.Creature.GetPower<LilyWhiteBloomInRuinsPower>() != null;
            if (hasCreep || hasBloom)
            {
                Color pCol = hasCreep && hasBloom
                    ? new Color("D484DB")
                    : hasCreep
                        ? CreepManipPrimary
                        : BloomManipPrimary;
                Color sCol = hasCreep && hasBloom
                    ? new Color("FFF0FA")
                    : hasCreep
                        ? CreepManipSecondary
                        : BloomManipSecondary;
                for (int k = 0; k < changedSinceLastRefresh.Count; k++)
                {
                    int idx = changedSinceLastRefresh[k];
                    if (idx >= 0 && idx < _queueButtons.Count)
                    {
                        _queueButtons[idx].PlayManipulationRipple(pCol, sCol, k * 0.028f, 0.42f);
                    }
                }
            }
        }
        _suppressNextManipRipple = false;

        _intentOverlay!.Position = Vector2.Zero;
        _intentOverlay.Size = new Vector2(Size.X, QueuePanelHeight);
        if (_intentSweepOverlay != null)
        {
            _intentSweepOverlay.Position = Vector2.Zero;
            _intentSweepOverlay.Size = new Vector2(Size.X, QueuePanelHeight);
            _intentSweepOverlay.Visible = qCount > 0;
        }

        _previewLabel!.Size = new Vector2(qPanelW + 80f, 22f);
        _previewLabel.Position = new Vector2(panelCenterX - (qPanelW + 80f) / 2f, -21f);

        // Portent Tray docked below the queue
        if (portentPower != null)
        {
            int tCount = portentPower.Slots.Count;
            float tPanelW = Math.Max(360f, Math.Max(2, tCount) * TrayDieStep + 64f);
            float tPanelH = 108f;
            float tTop = QueuePanelHeight + 8f;
            _trayFrame!.Position = new Vector2(panelCenterX - tPanelW / 2f, tTop);
            _trayFrame.Size = new Vector2(tPanelW, tPanelH) * 3f;
            _trayFrame.Show();

            EnsureButtonCount(_trayButtons, tCount, LilyPortentDieButton.DragKindTray);
            for (int i = 0; i < tCount; i++)
            {
                int val = portentPower.Slots[i].Value;
                bool gateMarked = portentPower.Slots[i].IsGateMarked;
                LilyPortentDieButton btn = _trayButtons[i];
                btn.SlotIndex = i;
                btn.SetDieValue(val, GetFace(val));
                btn.IsGateMarked = gateMarked;
                btn.CanInteract = qCount > 0 && portentPower.CanSwapSlot(i);
                btn.IsNextDie = false;
                btn.IsSelected = _selectedTrayIndex == i;
                btn.Size = Vector2.One * TrayDieSize;
                float x = panelCenterX - (tCount * TrayDieStep) / 2f + i * TrayDieStep + (TrayDieStep - TrayDieSize) / 2f;
                float y = tTop + 39f;
                btn.Position = new Vector2(x, y);
                btn.TooltipText = val == LilyDice.WildZeroDie
                    ? ResolveUiText("QUEUE_DIE_ZERO_TIP", "Golden Zero Die: always resolves as the best result for you")
                    : ResolveUiText("PORTENT_TRAY_SWAP_TIP", $"Portent {val} · Drag or click to swap with any queue die", ("Roll", val));
                btn.RefreshOverlays();
                btn.Show();
            }

            _trayLabel!.Size = new Vector2(tPanelW - 32f, 22f);
            _trayLabel.Position = new Vector2(panelCenterX - (tPanelW - 32f) / 2f, tTop + (tCount == 0 ? 43f : 16f));
            _trayLabel.Text = tCount == 0
                ? ResolveUiText("PORTENT_HUD_WAITING_ROUND", "Portent dice roll next round")
                : ResolveUiText("PORTENT_TRAY_HINT", "Portent Tray · Drag or click to swap");
            _trayLabel.Show();
        }
        else
        {
            _trayFrame!.Hide();
            _trayLabel!.Hide();
            EnsureButtonCount(_trayButtons, 0, LilyPortentDieButton.DragKindTray);
        }

        _lastWorldSig = BuildWorldSignature(out CardModel? hoveredCard, out Creature? targetEnemy);
        ApplyLiveProjection(hoveredCard, targetEnemy);
        Show();

        // 灌铅二十面骰右键进入瞄准时，自动拉起同一套聚光灯内联交互层。
        if (LeadWeighted20SidedDie.ActiveTargetingRelic is { } activeLead &&
            ReferenceEquals(activeLead.Owner, _player))
        {
            if (!_leadSessionDismissedForCurrentRelic && _activeSession == null && qCount > 0)
            {
                BeginLeadDieSession(activeLead, queueCtrl);
            }
        }
        else
        {
            _leadSessionDismissedForCurrentRelic = false;
        }
    }

    /// <summary>
    /// 预留钩子：新一轮骰子进入队列时的入场动画（后续实现时可在此补充缩放/落位/闪光动效）。
    /// </summary>
    protected virtual void PlayNewDiceEnterAnimation(IReadOnlyList<Control> newDice)
    {
        // Intentionally left as an extension hook for the upcoming new-dice enter animation.
    }

    /// <summary>
    /// 使用原版卡牌移除出牌组动画（vfx_card_remove.tscn）将上一回合剩余骰子烧毁。
    /// </summary>
    private void PlayBurnAwayDiceAnimation(IReadOnlyList<int> values, IReadOnlyList<Vector2> localCenters)
    {
        if (TestMode.IsOn || values.Count == 0 || !IsInsideTree())
        {
            return;
        }
        TaskHelper.RunSafely(RunBurnWaveAsync(values, localCenters));
    }

    private async Task WaitVisualAsync(double seconds)
    {
        if (!IsInstanceValid(this) || !IsInsideTree())
        {
            return;
        }
        SceneTree tree = GetTree();
        SceneTreeTimer timer = tree.CreateTimer(seconds);
        await ToSignal(timer, SceneTreeTimer.SignalName.Timeout);
    }

    private async Task RunBurnWaveAsync(IReadOnlyList<int> values, IReadOnlyList<Vector2> localCenters)
    {
        PackedScene? removeScene = null;
        try
        {
            removeScene = PreloadManager.Cache.GetScene(NCardRemoveVfx.scenePath);
        }
        catch
        {
            try
            {
                if (ResourceLoader.Exists(NCardRemoveVfx.scenePath))
                {
                    removeScene = ResourceLoader.Load<PackedScene>(NCardRemoveVfx.scenePath);
                }
            }
            catch
            {
            }
        }

        for (int i = 0; i < values.Count; i++)
        {
            if (!IsInstanceValid(this) || !IsInsideTree())
            {
                break;
            }
            Vector2 center = i < localCenters.Count ? localCenters[i] : Size * 0.5f;
            int val = values[i];
            _ = TaskHelper.RunSafely(PlaySingleDieBurnAsync(removeScene, val, center));
            await WaitVisualAsync(0.025);
        }
    }

    private async Task PlaySingleDieBurnAsync(PackedScene? removeScene, int val, Vector2 localCenter)
    {
        if (!IsInstanceValid(this) || !IsInsideTree())
        {
            return;
        }
        Texture2D? face = GetFace(val);
        TextureRect? ghost = null;
        if (face != null)
        {
            ghost = new TextureRect
            {
                Texture = face,
                CustomMinimumSize = Vector2.Zero,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                MouseFilter = MouseFilterEnum.Ignore,
                ZIndex = 30
            };
            AddChild(ghost);
            // AddChild 后再设 Size，避免 TextureRect 按原图 384×384 覆盖尺寸。
            ghost.Size = Vector2.One * QueueDieSize;
            ghost.PivotOffset = Vector2.One * (QueueDieSize * 0.5f);
            ghost.Position = localCenter - Vector2.One * (QueueDieSize * 0.5f);
        }

        Control? vfxRoot = null;
        try
        {
            if (removeScene != null)
            {
                // NCardRemoveVfx._Ready 会读取 NCard，因此提取其原版三组粒子子节点挂入普通 Control，
                // 再释放壳节点，完整复用原版斩击/侵蚀/余烬/烟雾效果且避免 ObjectDisposedException 与泄漏。
                // 原版粒子区域约 300×422px，且多数 GPUParticles2D 默认 local_coords=false，
                // 必须递归开启 LocalCoords=true 才能让父级 Scale=0.14f（约 42×59px）同步缩小粒子尺寸、速度与发射盒，匹配 54×54 骰子。
                Control rawScene = removeScene.Instantiate<Control>(PackedScene.GenEditState.Disabled);
                vfxRoot = new Control
                {
                    Scale = Vector2.One * 0.14f,
                    Position = localCenter,
                    MouseFilter = MouseFilterEnum.Ignore,
                    ZIndex = 35
                };
                AddChild(vfxRoot);

                foreach (Node child in rawScene.GetChildren().ToList())
                {
                    rawScene.RemoveChild(child);
                    vfxRoot.AddChild(child);
                }
                rawScene.Free();
                EnableLocalCoordsRecursive(vfxRoot);

                NParticlesContainer? ant = vfxRoot.GetNodeOrNull<NParticlesContainer>("anticipation_particles");
                NParticlesContainer? slashStart = vfxRoot.GetNodeOrNull<NParticlesContainer>("slash_particles/slash_start");
                NParticlesContainer? slashEnd = vfxRoot.GetNodeOrNull<NParticlesContainer>("slash_particles/slash_end");
                NParticlesContainer? cardParticles = vfxRoot.GetNodeOrNull<NParticlesContainer>("card_particles");

                cardParticles?.SetEmitting(false);
                ant?.Restart();
                await WaitVisualAsync(0.22);
                slashStart?.Restart();
                await WaitVisualAsync(0.10);
                slashEnd?.Restart();
                cardParticles?.Restart();
            }
            else
            {
                await WaitVisualAsync(0.12);
            }

            if (ghost != null && GodotObject.IsInstanceValid(ghost))
            {
                Tween tw = ghost.CreateTween();
                tw.SetParallel(true);
                tw.TweenProperty(ghost, "modulate:a", 0f, 0.28f);
                tw.TweenProperty(ghost, "scale", Vector2.One * 0.55f, 0.28f);
                tw.Chain().TweenCallback(Callable.From(() =>
                {
                    if (GodotObject.IsInstanceValid(ghost)) ghost.QueueFree();
                }));
            }
        }
        catch (Exception ex)
        {
            MegaCrit.Sts2.Core.Logging.Log.Debug($"[Lily Queue] Burn VFX fallback: {ex.Message}");
            if (ghost != null && GodotObject.IsInstanceValid(ghost)) ghost.QueueFree();
        }
        finally
        {
            if (vfxRoot != null && GodotObject.IsInstanceValid(vfxRoot))
            {
                await WaitVisualAsync(1.3);
                if (GodotObject.IsInstanceValid(vfxRoot)) vfxRoot.QueueFree();
            }
        }
    }

    private static void EnableLocalCoordsRecursive(Node root)
    {
        if (root is GpuParticles2D gpu)
        {
            gpu.LocalCoords = true;
        }
        else if (root is CpuParticles2D cpu)
        {
            cpu.LocalCoords = true;
        }
        foreach (Node child in root.GetChildren())
        {
            EnableLocalCoordsRecursive(child);
        }
    }

    private void EnsureButtonCount(List<LilyPortentDieButton> list, int count, string dragKind, Control? container = null)
    {
        Control targetParent = container ?? this;
        while (list.Count > count)
        {
            LilyPortentDieButton old = list[^1];
            list.RemoveAt(list.Count - 1);
            old.Hide();
            old.QueueFree();
        }
        while (list.Count < count)
        {
            var btn = new LilyPortentDieButton
            {
                Name = $"{dragKind}_{list.Count}",
                DragKind = dragKind,
                Orbit = _orbit
            };
            btn.Clicked += OnDieClicked;
            btn.OverlayMouseButton += OnOverlayDieMouseButton;
            btn.SwapRequested += OnSwapRequested;
            list.Add(btn);
            targetParent.AddChild(btn);
        }
    }

    private Vector2 GetQueueSlotLocalPosition(int slotIndex)
    {
        float panelCenterX = Size.X / 2f;
        int col = LilyPreRolledDiceController.QueueSize - 1 - slotIndex;
        float x = panelCenterX - (LilyPreRolledDiceController.QueueSize * QueueDieStep) / 2f + col * QueueDieStep + (QueueDieStep - QueueDieSize) / 2f;
        return new Vector2(x, 21f);
    }

    private int GetNearestQueueSlotFromLocalX(float localCenterX, int qCount)
    {
        float panelCenterX = Size.X / 2f;
        float leftEdge = panelCenterX - (LilyPreRolledDiceController.QueueSize * QueueDieStep) / 2f;
        float rel = (localCenterX - leftEdge) / QueueDieStep;
        int col = Mathf.FloorToInt(rel);
        int slotIdx = LilyPreRolledDiceController.QueueSize - 1 - col;
        return Math.Clamp(slotIdx, 0, Math.Max(0, qCount - 1));
    }

    private Rect2 GetForgivingQueueDropRect(int qCount)
    {
        float panelCenterX = Size.X / 2f;
        float qPanelW = Math.Max(420f, LilyPreRolledDiceController.QueueSize * QueueDieStep + 42f);
        float left = panelCenterX - qPanelW / 2f - 28f;
        return new Rect2(left, -36f, qPanelW + 56f, QueuePanelHeight + 76f);
    }

    public Task<List<int>> RunQueueInteractionAsync(
        LilyQueueInteractionRequest request,
        LilyPreRolledDiceController queue)
    {
        FinishActiveSession(cancelOrFallback: true);
        Refresh();
        if (!Visible || _player == null || queue.Queue.Count == 0)
        {
            return Task.FromResult(LilyQueueInteractionSystem.BuildFallbackResult(request, queue));
        }

        TaskCompletionSource<List<int>> tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        BeginInteractiveSession(request, queue, tcs, leadRelic: null);
        return tcs.Task;
    }

    private void BeginLeadDieSession(LeadWeighted20SidedDie relic, LilyPreRolledDiceController queue)
    {
        if (_activeSession != null || queue.Queue.Count == 0)
        {
            return;
        }
        var req = new LilyQueueInteractionRequest
        {
            Mode = LilyQueueInteractionMode.AdjustDieDelta,
            PromptText = ResolveUiText(
                "QUEUE_OP_LEAD_DIE_PROMPT",
                "Choose 1 die to adjust by ±3."),
            MinCount = 1,
            MaxCount = 1,
            AllowNoOp = false,
            CanCancel = true,
            CanPickDie = (_, v) => v != LilyDice.WildZeroDie
        };
        TaskCompletionSource<List<int>> tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        BeginInteractiveSession(req, queue, tcs, leadRelic: relic);
    }

    private void BeginInteractiveSession(
        LilyQueueInteractionRequest request,
        LilyPreRolledDiceController queue,
        TaskCompletionSource<List<int>> tcs,
        LeadWeighted20SidedDie? leadRelic)
    {
        EnsureBuilt();
        EnsureModalOverlayBuilt();
        if (_modalOverlayRoot == null || _modalStage == null || _modalQueueFrame == null || _spotlightBackdrop == null)
        {
            tcs.TrySetResult(LilyQueueInteractionSystem.BuildFallbackResult(request, queue));
            return;
        }

        int qCount = queue.Queue.Count;
        int[] initialValues = queue.Queue.ToArray();
        bool[] initialMarks = new bool[qCount];
        for (int i = 0; i < qCount; i++)
        {
            initialMarks[i] = queue.IsGateMarkedAt(i);
        }

        Vector2[] targets = new Vector2[qCount];
        for (int i = 0; i < qCount; i++)
        {
            targets[i] = GetQueueSlotLocalPosition(i);
        }

        _activeSession = new ActiveQueueSession
        {
            Request = request,
            InitialValues = initialValues,
            InitialGateMarks = initialMarks,
            CurrentOrder = Enumerable.Range(0, qCount).ToList(),
            Tcs = tcs,
            TargetPositions = targets,
            LeadRelic = leadRelic,
            LeadRoundNumber = queue.ActiveRoundNumber,
            RewriteStates = request.Mode == LilyQueueInteractionMode.RewriteOneOrTwenty
                ? new LilyPortentDieButton.RewriteVisualState[qCount]
                : null
        };

        // 隐藏普通战斗 HUD（防止与顶层模态舞台叠绘），实际交互全部在 _modalOverlayRoot 内完成
        Hide();

        float qPanelW = Math.Max(420f, LilyPreRolledDiceController.QueueSize * QueueDieStep + 42f);
        float panelCenterX = Size.X / 2f;
        float frameLeft = panelCenterX - qPanelW / 2f;
        float frameRight = panelCenterX + qPanelW / 2f;
        float contentLeft = frameLeft;
        float rightContentEdge = frameRight;

        // 同步 _modalStage 与常规托盘尺寸及屏幕位置
        _modalStage.Size = Size;
        _modalQueueFrame.Position = new Vector2(frameLeft, 0f);
        _modalQueueFrame.Size = new Vector2(qPanelW, QueuePanelHeight) * 3f;
        if (_trayCutoutMat != null)
        {
            bool showCutout = (request.Mode == LilyQueueInteractionMode.DragMove ||
                               request.Mode == LilyQueueInteractionMode.ClickMoveSingle) &&
                              request.HighlightLeftmostDropZone && qCount > 0;
            _trayCutoutMat.SetShaderParameter("cutout_enabled", showCutout);
            if (showCutout)
            {
                Vector2 leftPos = GetQueueSlotLocalPosition(qCount - 1);
                Vector2 cutoutCenterPx = leftPos + Vector2.One * (QueueDieSize * 0.5f) - _modalQueueFrame.Position;
                _trayCutoutMat.SetShaderParameter("cutout_center_px", cutoutCenterPx);
            }
        }
        _modalQueueFrame.Show();

        // 在 _modalStage 内创建/重置队列骰子按钮（下标与初始槽位一一对应）
        EnsureButtonCount(_modalQueueButtons, qCount, LilyPortentDieButton.DragKindQueue, _modalStage);
        for (int i = 0; i < qCount; i++)
        {
            LilyPortentDieButton btn = _modalQueueButtons[i];
            btn.SlotIndex = i;
            btn.SetDieValue(initialValues[i], GetFace(initialValues[i]));
            btn.ClearProjectedDisplay();
            btn.ClearOverlayFlags();
            btn.IsSelected = false;
            btn.IsPreviewRange = false;
            btn.IsPreviewWinner = false;
            btn.IsQueueManipPreview = false;
            btn.IsNextDie = i == 0;
            btn.IsGateMarked = initialMarks[i];
            btn.Size = Vector2.One * QueueDieSize;
            btn.Position = targets[i];
            btn.ZIndex = 5;
            btn.SuppressNativeDrag = true;
            btn.CanInteract = true;
            btn.MouseFilter = MouseFilterEnum.Stop;
            btn.MouseDefaultCursorShape = request.Mode is LilyQueueInteractionMode.DragMove or LilyQueueInteractionMode.DragSwapTwo
                ? CursorShape.Drag
                : CursorShape.PointingHand;
            btn.Show();
        }

        // PickEndSlot（偷袭+）展示左右两枚待放回骰子虚位
        bool isPickEnd = request.Mode == LilyQueueInteractionMode.PickEndSlot;
        if (isPickEnd && _endRightBtn != null && _endLeftBtn != null && _endRightLabel != null && _endLeftLabel != null)
        {
            Texture2D? retFace = GetFace(request.ReturnDieValue);
            Vector2 rightSlotPos = GetQueueSlotLocalPosition(-1);
            Vector2 leftSlotPos = GetQueueSlotLocalPosition(qCount);

            _endRightBtn.Position = rightSlotPos;
            _endRightBtn.SetDieValue(request.ReturnDieValue, retFace);
            _endRightBtn.ClearOverlayFlags();
            _endRightBtn.SuppressNativeDrag = true;
            _endRightBtn.CanInteract = true;
            _endRightBtn.IsDropTargetHighlight = false;
            _endRightBtn.Modulate = new Color(1f, 1f, 1f, 0.85f);
            _endRightBtn.Show();

            _endLeftBtn.Position = leftSlotPos;
            _endLeftBtn.SetDieValue(request.ReturnDieValue, retFace);
            _endLeftBtn.ClearOverlayFlags();
            _endLeftBtn.SuppressNativeDrag = true;
            _endLeftBtn.CanInteract = true;
            _endLeftBtn.IsDropTargetHighlight = false;
            _endLeftBtn.Modulate = new Color(1f, 1f, 1f, 0.85f);
            _endLeftBtn.Show();

            _endRightLabel.Size = new Vector2(QueueDieSize + 36f, 22f);
            _endRightLabel.Position = new Vector2(rightSlotPos.X - 18f, rightSlotPos.Y + QueueDieSize + 4f);
            _endRightLabel.Show();

            _endLeftLabel.Size = new Vector2(QueueDieSize + 36f, 22f);
            _endLeftLabel.Position = new Vector2(leftSlotPos.X - 18f, leftSlotPos.Y + QueueDieSize + 4f);
            _endLeftLabel.Show();

            contentLeft = Math.Min(contentLeft, leftSlotPos.X - 18f);
            rightContentEdge = Math.Max(rightContentEdge, rightSlotPos.X + QueueDieSize + 14f);
        }
        else
        {
            _endRightBtn?.Hide();
            _endLeftBtn?.Hide();
            _endRightLabel?.Hide();
            _endLeftLabel?.Hide();
        }

        // 左侧放置原版小眼睛查看战场按钮，右侧放置石牌风格的确认（✓）与重置（Word 重复箭头）图标按钮
        float peekX = contentLeft - 14f - 74f;
        float confirmX = rightContentEdge + 14f;
        float resetX = confirmX + 80f + 8f;
        float buttonsRight = resetX + 74f + 16f;

        Vector2 stageGlobal = GlobalPosition;
        Viewport? vp = GetViewport();
        if (vp != null)
        {
            float vrW = vp.GetVisibleRect().Size.X;
            float vrH = vp.GetVisibleRect().Size.Y;
            float globalLeft = stageGlobal.X + peekX - 12f;
            float globalRight = stageGlobal.X + buttonsRight;
            if (globalRight > vrW)
            {
                stageGlobal.X -= (globalRight - vrW);
            }
            else if (globalLeft < 0f)
            {
                stageGlobal.X -= globalLeft;
            }
            stageGlobal.Y = Mathf.Clamp(stageGlobal.Y, 24f, Math.Max(24f, vrH - QueuePanelHeight - 160f));
        }

        if (_peekBtn != null)
        {
            _peekBtn.Position = new Vector2(peekX, (QueuePanelHeight - 74f) * 0.5f);
            _peekBtn.SetEnabled(true);
            _peekBtn.SetActivePulse(false);
            _peekBtn.Show();
        }
        if (_confirmBtn != null)
        {
            _confirmBtn.Position = new Vector2(confirmX, (QueuePanelHeight - 80f) * 0.5f);
            _confirmBtn.Show();
        }
        if (_undoBtn != null)
        {
            _undoBtn.Position = new Vector2(resetX, (QueuePanelHeight - 74f) * 0.5f);
            _undoBtn.SetEnabled(true);
            _undoBtn.Show();
        }
        if (_rewriteLegend != null)
        {
            bool showLegend = request.Mode == LilyQueueInteractionMode.RewriteOneOrTwenty;
            _rewriteLegend.Visible = showLegend;
            if (showLegend)
            {
                _rewriteLegend.SetCenterX(panelCenterX, QueuePanelHeight + 10f);
            }
        }
        if (_discardOverlay != null)
        {
            _discardOverlay.Position = Vector2.Zero;
            _discardOverlay.Size = new Vector2(Size.X, QueuePanelHeight);
            _discardOverlay.Visible = false;
        }
        RebuildProjectedIntentSpans(qCount, 0, 0, new Dictionary<Creature, int>());
        if (_modalIntentOverlay != null)
        {
            _modalIntentOverlay.Position = Vector2.Zero;
            _modalIntentOverlay.Size = new Vector2(Size.X, QueuePanelHeight);
            _modalIntentOverlay.Visible = qCount > 0;
        }
        if (_modalIntentSweepOverlay != null)
        {
            _modalIntentSweepOverlay.Position = Vector2.Zero;
            _modalIntentSweepOverlay.Size = new Vector2(Size.X, QueuePanelHeight);
            _modalIntentSweepOverlay.Visible = qCount > 0;
        }
        RefreshIntentOverlays();
        if (_promptBar != null)
        {
            _promptBar.Show();
        }

        _spotlightBackdrop.MouseFilter = MouseFilterEnum.Stop;
        _spotlightBackdrop.Color = new Color(0f, 0f, 0f, 0f);
        _modalOverlayRoot.Show();
        _modalStage.GlobalPosition = stageGlobal;
        Tween btw = _spotlightBackdrop.CreateTween();
        btw.TweenProperty(_spotlightBackdrop, "color:a", 0.72f, 0.16f);

        UpdateOverlayVisuals();
        SetProcess(true);
    }

    private void OnOverlayDieMouseButton(LilyPortentDieButton button, InputEventMouseButton mb)
    {
        ActiveQueueSession? s = _activeSession;
        if (s == null)
        {
            return;
        }

        int origIdx = button.SlotIndex;
        if (origIdx < 0 || origIdx >= s.InitialValues.Length)
        {
            return;
        }

        if (s.Request.Mode == LilyQueueInteractionMode.RewriteOneOrTwenty)
        {
            if (!mb.Pressed || s.RewriteStates == null)
            {
                return;
            }
            if (mb.ButtonIndex == MouseButton.Left)
            {
                var next = s.RewriteStates[origIdx] == LilyPortentDieButton.RewriteVisualState.ToOne
                    ? LilyPortentDieButton.RewriteVisualState.None
                    : LilyPortentDieButton.RewriteVisualState.ToOne;
                s.RewriteStates[origIdx] = next;
                SfxCmd.Play("event:/sfx/ui/clicks/ui_click", next == LilyPortentDieButton.RewriteVisualState.None ? 0.55f : 0.78f);
                button.PlaySettlePulse();
                if (next == LilyPortentDieButton.RewriteVisualState.ToOne)
                {
                    button.PlayRewriteBurst(mode: 1, delaySeconds: 0f, duration: 0.48f);
                }
                else
                {
                    button.PlayManipulationRipple(new Color("B99CF0"), new Color("F3ECFF"), 0f, 0.30f);
                }
                UpdateOverlayVisuals();
            }
            else if (mb.ButtonIndex == MouseButton.Right)
            {
                var next = s.RewriteStates[origIdx] == LilyPortentDieButton.RewriteVisualState.ToTwenty
                    ? LilyPortentDieButton.RewriteVisualState.None
                    : LilyPortentDieButton.RewriteVisualState.ToTwenty;
                s.RewriteStates[origIdx] = next;
                SfxCmd.Play("event:/sfx/ui/clicks/ui_click", next == LilyPortentDieButton.RewriteVisualState.None ? 0.55f : 0.85f);
                button.PlaySettlePulse();
                if (next == LilyPortentDieButton.RewriteVisualState.ToTwenty)
                {
                    button.PlayRewriteBurst(mode: 0, delaySeconds: 0f, duration: 0.52f);
                }
                else
                {
                    button.PlayManipulationRipple(new Color("B99CF0"), new Color("F3ECFF"), 0f, 0.30f);
                }
                UpdateOverlayVisuals();
            }
            return;
        }

        if (mb.ButtonIndex != MouseButton.Left)
        {
            return;
        }

        switch (s.Request.Mode)
        {
            case LilyQueueInteractionMode.DiscardRightmost:
                if (mb.Pressed)
                {
                    int candidateCount = origIdx + 1;
                    bool ok = candidateCount <= s.Request.MaxCount &&
                              (s.Request.CanDiscardCount == null || s.Request.CanDiscardCount(candidateCount));
                    if (ok)
                    {
                        s.DiscardCount = candidateCount;
                        SfxCmd.Play("event:/sfx/ui/clicks/ui_click", 0.75f);
                        UpdateOverlayVisuals();
                    }
                    // 不符合规则则不做反应
                }
                break;

            case LilyQueueInteractionMode.FreePick:
                if (mb.Pressed)
                {
                    bool eligible = s.Request.CanPickDie == null || s.Request.CanPickDie(origIdx, s.InitialValues[origIdx]);
                    if (!eligible)
                    {
                        // 不符合规则则不做反应
                        return;
                    }
                    if (s.PickedIndices.Contains(origIdx))
                    {
                        s.PickedIndices.Remove(origIdx);
                    }
                    else if (s.Request.MaxCount == 1)
                    {
                        s.PickedIndices.Clear();
                        s.PickedIndices.Add(origIdx);
                    }
                    else if (s.PickedIndices.Count < s.Request.MaxCount)
                    {
                        s.PickedIndices.Add(origIdx);
                    }
                    else
                    {
                        return;
                    }
                    SfxCmd.Play("event:/sfx/ui/clicks/ui_click", 0.75f);
                    button.PlaySettlePulse();
                    UpdateOverlayVisuals();
                }
                break;

            case LilyQueueInteractionMode.ClickMoveSingle:
                if (mb.Pressed)
                {
                    bool canPick = s.Request.CanPickDie == null || s.Request.CanPickDie(origIdx, s.InitialValues[origIdx]);
                    if (!canPick)
                    {
                        button.StartShake();
                        return;
                    }
                    int qCount = s.InitialValues.Length;
                    int dstSlot = s.Request.FixedDestinationSlot >= 0
                        ? Math.Clamp(s.Request.FixedDestinationSlot, 0, qCount - 1)
                        : qCount - 1;
                    if (s.StagedMove.HasValue && s.StagedMove.Value.FromOrig == origIdx)
                    {
                        s.StagedMove = null;
                        s.HasValidCommit = false;
                        s.CurrentOrder = Enumerable.Range(0, qCount).ToList();
                    }
                    else
                    {
                        List<int> nextOrder = Enumerable.Range(0, qCount).ToList();
                        nextOrder.Remove(origIdx);
                        nextOrder.Insert(Math.Clamp(dstSlot, 0, nextOrder.Count), origIdx);
                        s.CurrentOrder = nextOrder;
                        s.StagedMove = (origIdx, dstSlot);
                        s.HasValidCommit = true;
                        button.ZIndex = 14;
                    }
                    for (int pos = 0; pos < s.CurrentOrder.Count; pos++)
                    {
                        s.TargetPositions[s.CurrentOrder[pos]] = GetQueueSlotLocalPosition(pos);
                    }
                    button.PlaySettlePulse();
                    SfxCmd.Play("event:/sfx/ui/clicks/ui_click", 0.8f);
                    UpdateOverlayVisuals();
                }
                break;

            case LilyQueueInteractionMode.DragMove:
                if (mb.Pressed)
                {
                    bool canGrab = CanGrabInDragMove(s, origIdx);
                    if (!canGrab)
                    {
                        button.StartShake();
                        return;
                    }
                    BeginDragDie(s, button, origIdx);
                }
                break;

            case LilyQueueInteractionMode.DragSwapTwo:
                if (mb.Pressed)
                {
                    bool canGrab = CanGrabInDragSwap(s, origIdx);
                    if (!canGrab)
                    {
                        button.StartShake();
                        return;
                    }
                    BeginDragDie(s, button, origIdx);
                }
                break;

            case LilyQueueInteractionMode.AdjustDieDelta:
                if (mb.Pressed)
                {
                    int val = s.InitialValues[origIdx];
                    if (val == LilyDice.WildZeroDie)
                    {
                        button.StartShake();
                        return;
                    }
                    if (s.LeadSelectedOrigIndex != origIdx)
                    {
                        s.LeadSelectedOrigIndex = origIdx;
                        s.LeadSelectedDelta = null;
                    }
                    SfxCmd.Play("event:/sfx/ui/clicks/ui_click", 0.75f);
                    UpdateOverlayVisuals();
                }
                break;
        }
    }

    private static bool CanGrabInDragMove(ActiveQueueSession s, int origIdx)
    {
        if (s.StagedMove.HasValue && s.StagedMove.Value.FromOrig == origIdx)
        {
            return true;
        }
        return s.Request.CanPickDie == null || s.Request.CanPickDie(origIdx, s.InitialValues[origIdx]);
    }

    private static bool CanGrabInDragSwap(ActiveQueueSession s, int origIdx)
    {
        if (s.StagedSwap.HasValue &&
            s.StagedSwap.Value.OrigA != origIdx &&
            s.StagedSwap.Value.OrigB != origIdx)
        {
            return false;
        }
        return s.Request.CanPickDie == null || s.Request.CanPickDie(origIdx, s.InitialValues[origIdx]);
    }

    private void BeginDragDie(ActiveQueueSession s, LilyPortentDieButton button, int origIdx)
    {
        s.SpringBackOrigIndex = -1;
        s.DraggingOrigIndex = origIdx;
        s.PreDragOrder = new List<int>(s.CurrentOrder);
        s.DragStartPos = s.CurrentOrder.IndexOf(origIdx);
        Vector2 localMouse = GetStageLocalMouse();
        s.DragGrabOffset = localMouse - button.Position;
        s.LastDragMouseX = localMouse.X;
        s.LastHoverSlot = s.DragStartPos;
        s.DragPointerMoved = false;

        button.IsGrabbed = true;
        button.ZIndex = 25;
        button.DragScaleBoost = 0.14f;
        button.SetProcess(true);
        button.QueueRedraw();
        SfxCmd.Play("event:/sfx/ui/clicks/ui_hover", 0.55f);
    }

    private void HandleOverlayGlobalInput(InputEvent @event)
    {
        ActiveQueueSession? s = _activeSession;
        if (s == null)
        {
            return;
        }

        if (@event.IsActionPressed(MegaInput.peek))
        {
            OnPeekClicked();
            GetViewport()?.SetInputAsHandled();
            return;
        }

        if (s.IsPeeking)
        {
            return;
        }

        if (@event is InputEventKey key && key.Pressed && key.Keycode == Key.Escape && s.Request.CanCancel)
        {
            DismissLeadTargetingAndClose();
            GetViewport()?.SetInputAsHandled();
            return;
        }
        if (@event is InputEventMouseButton rmb && rmb.Pressed && rmb.ButtonIndex == MouseButton.Right && s.Request.CanCancel)
        {
            DismissLeadTargetingAndClose();
            GetViewport()?.SetInputAsHandled();
            return;
        }

        if (s.DraggingOrigIndex.HasValue)
        {
            if (@event is InputEventMouseMotion)
            {
                s.DragPointerMoved = true;
                UpdateDragTargets(s);
                GetViewport()?.SetInputAsHandled();
            }
            else if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left && !mb.Pressed)
            {
                CompleteDragDie(s);
                GetViewport()?.SetInputAsHandled();
            }
        }
    }

    private void OnPeekClicked()
    {
        ActiveQueueSession? s = _activeSession;
        if (s == null || _spotlightBackdrop == null)
        {
            return;
        }
        SetSessionPeeking(s, !s.IsPeeking);
        SfxCmd.Play("event:/sfx/ui/clicks/ui_click", 0.7f);
    }

    private void SetSessionPeeking(ActiveQueueSession s, bool peeking)
    {
        if (s.IsPeeking == peeking)
        {
            return;
        }
        s.IsPeeking = peeking;
        _peekBtn?.SetActivePulse(peeking);

        if (_spotlightBackdrop != null && GodotObject.IsInstanceValid(_spotlightBackdrop))
        {
            _spotlightBackdrop.MouseFilter = peeking ? MouseFilterEnum.Ignore : MouseFilterEnum.Stop;
            Tween btw = _spotlightBackdrop.CreateTween();
            btw.TweenProperty(_spotlightBackdrop, "color:a", peeking ? 0f : 0.72f, 0.16f);
        }

        bool showUi = !peeking;
        bool showModalIntents = showUi && s.InitialValues.Length > 0;
        if (_modalQueueFrame != null) _modalQueueFrame.Visible = showUi;
        if (_modalIntentOverlay != null) _modalIntentOverlay.Visible = showModalIntents;
        if (_modalIntentSweepOverlay != null) _modalIntentSweepOverlay.Visible = showModalIntents;
        foreach (LilyPortentDieButton qb in _modalQueueButtons)
        {
            qb.Visible = showUi;
        }
        if (_confirmBtn != null) _confirmBtn.Visible = showUi;
        if (_undoBtn != null) _undoBtn.Visible = showUi;
        if (_promptBar != null) _promptBar.Visible = showUi;
        if (_discardOverlay != null)
        {
            _discardOverlay.Visible = false;
        }
        bool showEndSlots = showUi && s.Request.Mode == LilyQueueInteractionMode.PickEndSlot;
        if (_endRightBtn != null) _endRightBtn.Visible = showEndSlots;
        if (_endLeftBtn != null) _endLeftBtn.Visible = showEndSlots;
        if (_endRightLabel != null) _endRightLabel.Visible = showEndSlots;
        if (_endLeftLabel != null) _endLeftLabel.Visible = showEndSlots;
        if (_rewriteLegend != null)
        {
            _rewriteLegend.Visible = showUi && s.Request.Mode == LilyQueueInteractionMode.RewriteOneOrTwenty;
        }
        if (peeking)
        {
            _deltaPlusBtn?.Hide();
            _deltaMinusBtn?.Hide();
        }
        else
        {
            UpdateOverlayVisuals();
        }
    }

    private Vector2 GetStageLocalMouse() =>
        _modalStage != null && GodotObject.IsInstanceValid(_modalStage)
            ? _modalStage.GetLocalMousePosition()
            : GetLocalMousePosition();

    private void UpdateDragTargets(ActiveQueueSession s)
    {
        if (!s.DraggingOrigIndex.HasValue || s.PreDragOrder == null)
        {
            return;
        }
        int origIdx = s.DraggingOrigIndex.Value;
        int qCount = s.InitialValues.Length;
        Vector2 localMouse = GetStageLocalMouse();
        Vector2 dieTopLeft = localMouse - s.DragGrabOffset;
        float dieCenterX = dieTopLeft.X + QueueDieSize * 0.5f;

        bool insideTray = GetForgivingQueueDropRect(qCount).HasPoint(dieTopLeft + Vector2.One * (QueueDieSize * 0.5f));
        int hoverSlot = insideTray ? GetNearestQueueSlotFromLocalX(dieCenterX, qCount) : s.DragStartPos;
        s.LastHoverSlot = hoverSlot;

        if (s.Request.Mode == LilyQueueInteractionMode.DragMove)
        {
            // 智能手机桌面式避让：把抓取的骰子从队列抽离，按 hoverSlot 重新插入，其余骰子平滑滑动让出空位
            List<int> preview = new(s.PreDragOrder);
            preview.Remove(origIdx);
            int insertIdx = Math.Clamp(hoverSlot, 0, preview.Count);
            preview.Insert(insertIdx, origIdx);
            for (int pos = 0; pos < preview.Count; pos++)
            {
                int o = preview[pos];
                if (o != origIdx)
                {
                    s.TargetPositions[o] = GetQueueSlotLocalPosition(pos);
                }
            }
        }
        else if (s.Request.Mode == LilyQueueInteractionMode.DragSwapTwo)
        {
            // 交换两颗骰子：悬浮到目标槽位时，目标骰子平滑滑至抓起槽位示意互换
            List<int> preview = new(s.PreDragOrder);
            if (insideTray && hoverSlot != s.DragStartPos)
            {
                int displacedOrig = preview[hoverSlot];
                preview[s.DragStartPos] = displacedOrig;
                preview[hoverSlot] = origIdx;
            }
            for (int pos = 0; pos < preview.Count; pos++)
            {
                int o = preview[pos];
                if (o != origIdx)
                {
                    s.TargetPositions[o] = GetQueueSlotLocalPosition(pos);
                }
            }
        }
    }

    private void CompleteDragDie(ActiveQueueSession s)
    {
        if (!s.DraggingOrigIndex.HasValue || s.PreDragOrder == null)
        {
            return;
        }
        int origIdx = s.DraggingOrigIndex.Value;
        int qCount = s.InitialValues.Length;
        LilyPortentDieButton grabbedBtn = _modalQueueButtons[origIdx];

        Vector2 localMouse = GetStageLocalMouse();
        Vector2 dieCenter = localMouse - s.DragGrabOffset + Vector2.One * (QueueDieSize * 0.5f);
        bool insideTray = GetForgivingQueueDropRect(qCount).HasPoint(dieCenter);
        int dropSlot = insideTray ? GetNearestQueueSlotFromLocalX(dieCenter.X, qCount) : -1;

        grabbedBtn.IsGrabbed = false;
        grabbedBtn.DragScaleBoost = 0f;
        grabbedBtn.DragRotation = 0f;
        grabbedBtn.ZIndex = 14;
        s.DraggingOrigIndex = null;

        bool validDrop = false;
        if (s.Request.Mode == LilyQueueInteractionMode.DragMove && insideTray && dropSlot >= 0)
        {
            validDrop = s.Request.CanDropAt == null || s.Request.CanDropAt(origIdx, dropSlot);
        }
        else if (s.Request.Mode == LilyQueueInteractionMode.DragSwapTwo && insideTray && dropSlot >= 0)
        {
            if (dropSlot == s.DragStartPos)
            {
                validDrop = false;
            }
            else
            {
                validDrop = s.Request.CanDropAt == null || s.Request.CanDropAt(origIdx, dropSlot);
            }
        }

        if (!validDrop)
        {
            // 不符合规则：平滑飞回原位，避让骰子同步归位
            s.CurrentOrder = new List<int>(s.PreDragOrder);
            for (int pos = 0; pos < s.CurrentOrder.Count; pos++)
            {
                s.TargetPositions[s.CurrentOrder[pos]] = GetQueueSlotLocalPosition(pos);
            }
            s.SpringBackOrigIndex = origIdx;
            if (s.DragPointerMoved)
            {
                SfxCmd.Play("event:/sfx/ui/clicks/ui_click", 0.35f);
            }
        }
        else if (s.Request.Mode == LilyQueueInteractionMode.DragMove)
        {
            // 始终相对初始顺序重排，保证最终提交为单次 MoveDieToAsync(fromOrig, dropSlot)
            List<int> nextOrder = Enumerable.Range(0, qCount).ToList();
            nextOrder.Remove(origIdx);
            nextOrder.Insert(Math.Clamp(dropSlot, 0, nextOrder.Count), origIdx);
            s.CurrentOrder = nextOrder;
            for (int pos = 0; pos < s.CurrentOrder.Count; pos++)
            {
                s.TargetPositions[s.CurrentOrder[pos]] = GetQueueSlotLocalPosition(pos);
            }
            s.StagedMove = (origIdx, dropSlot);
            s.HasValidCommit = true;
            grabbedBtn.PlaySettlePulse();
            SfxCmd.Play("event:/sfx/ui/clicks/ui_click", 0.8f);
        }
        else if (s.Request.Mode == LilyQueueInteractionMode.DragSwapTwo)
        {
            int partnerOrig = s.PreDragOrder[dropSlot];
            if (s.StagedSwap.HasValue &&
                ((s.StagedSwap.Value.OrigA == origIdx && s.StagedSwap.Value.OrigB == partnerOrig) ||
                 (s.StagedSwap.Value.OrigA == partnerOrig && s.StagedSwap.Value.OrigB == origIdx)))
            {
                // 把已交换的两颗拖回彼此位置即还原为未交换状态
                s.CurrentOrder = Enumerable.Range(0, qCount).ToList();
                s.StagedSwap = null;
                s.HasValidCommit = false;
            }
            else
            {
                // 保持只交换 2 颗：若已在拖动之前暂存过交换，则把当前这颗与新的目标互换
                int anchorOrig = s.StagedSwap.HasValue
                    ? (s.StagedSwap.Value.OrigA == origIdx ? s.StagedSwap.Value.OrigA : s.StagedSwap.Value.OrigB)
                    : origIdx;
                int otherOrig = anchorOrig == partnerOrig ? s.PreDragOrder[s.DragStartPos] : partnerOrig;
                List<int> nextOrder = Enumerable.Range(0, qCount).ToList();
                if (anchorOrig == otherOrig)
                {
                    s.StagedSwap = null;
                    s.HasValidCommit = false;
                }
                else
                {
                    (nextOrder[anchorOrig], nextOrder[otherOrig]) = (nextOrder[otherOrig], nextOrder[anchorOrig]);
                    s.StagedSwap = (anchorOrig, otherOrig);
                    s.HasValidCommit = true;
                }
                s.CurrentOrder = nextOrder;
            }
            for (int pos = 0; pos < s.CurrentOrder.Count; pos++)
            {
                s.TargetPositions[s.CurrentOrder[pos]] = GetQueueSlotLocalPosition(pos);
            }
            grabbedBtn.PlaySettlePulse();
            SfxCmd.Play("event:/sfx/ui/clicks/ui_click", 0.8f);
        }

        s.PreDragOrder = null;
        UpdateOverlayVisuals();
    }

    private void UpdateOverlayAnimations(float dt)
    {
        ActiveQueueSession? s = _activeSession;
        if (s == null)
        {
            return;
        }
        int qCount = s.InitialValues.Length;
        float smooth = 1f - MathF.Exp(-18f * dt);
        float springSmooth = 1f - MathF.Exp(-14f * dt);

        if (s.DraggingOrigIndex.HasValue)
        {
            int o = s.DraggingOrigIndex.Value;
            LilyPortentDieButton btn = _modalQueueButtons[o];
            Vector2 localMouse = GetStageLocalMouse();
            float vx = (localMouse.X - s.LastDragMouseX) / Math.Max(0.008f, dt);
            s.LastDragMouseX = localMouse.X;
            Vector2 targetPos = localMouse - s.DragGrabOffset;
            btn.Position = btn.Position.Lerp(targetPos, 1f - MathF.Exp(-32f * dt));
            btn.DragRotation = Mathf.Lerp(btn.DragRotation, Mathf.Clamp(vx * 0.00032f, -0.18f, 0.18f), 1f - MathF.Exp(-16f * dt));
            btn.QueueRedraw();
        }

        for (int o = 0; o < qCount && o < _modalQueueButtons.Count; o++)
        {
            if (s.DraggingOrigIndex == o)
            {
                continue;
            }
            LilyPortentDieButton btn = _modalQueueButtons[o];
            Vector2 target = s.TargetPositions[o];
            float k = s.SpringBackOrigIndex == o ? springSmooth : smooth;
            if (btn.Position.DistanceSquaredTo(target) > 0.25f)
            {
                btn.Position = btn.Position.Lerp(target, k);
            }
            else
            {
                btn.Position = target;
                if (s.SpringBackOrigIndex == o)
                {
                    s.SpringBackOrigIndex = -1;
                    btn.ZIndex = 5;
                }
                else if (btn.ZIndex > 5 && !btn.IsGrabbed)
                {
                    btn.ZIndex = 5;
                }
            }
        }
    }

    private void OnEndSlotClicked(int endSlot)
    {
        ActiveQueueSession? s = _activeSession;
        if (s == null || s.Request.Mode != LilyQueueInteractionMode.PickEndSlot)
        {
            return;
        }
        s.SelectedEndSlot = endSlot;
        SfxCmd.Play("event:/sfx/ui/clicks/ui_click", 0.75f);
        UpdateOverlayVisuals();
    }

    private void OnLeadDeltaSelected(int delta)
    {
        ActiveQueueSession? s = _activeSession;
        if (s == null || s.Request.Mode != LilyQueueInteractionMode.AdjustDieDelta || !s.LeadSelectedOrigIndex.HasValue)
        {
            return;
        }
        int origIdx = s.LeadSelectedOrigIndex.Value;
        int cur = s.InitialValues[origIdx];
        int next = Math.Clamp(cur + delta, 1, 20);
        if (next == cur)
        {
            return;
        }
        s.LeadSelectedDelta = delta;
        SfxCmd.Play("event:/sfx/ui/clicks/ui_click", 0.75f);
        UpdateOverlayVisuals();
    }

    private void OnUndoClicked()
    {
        ActiveQueueSession? s = _activeSession;
        if (s == null)
        {
            return;
        }
        int qCount = s.InitialValues.Length;
        s.DiscardCount = 0;
        s.PickedIndices.Clear();
        s.DraggingOrigIndex = null;
        s.PreDragOrder = null;
        s.StagedMove = null;
        s.StagedSwap = null;
        s.HasValidCommit = false;
        s.SelectedEndSlot = null;
        s.LeadSelectedOrigIndex = null;
        s.LeadSelectedDelta = null;
        if (s.RewriteStates != null)
        {
            Array.Clear(s.RewriteStates, 0, s.RewriteStates.Length);
        }
        s.SpringBackOrigIndex = -1;
        s.CurrentOrder = Enumerable.Range(0, qCount).ToList();
        for (int i = 0; i < qCount; i++)
        {
            s.TargetPositions[i] = GetQueueSlotLocalPosition(i);
            if (i < _modalQueueButtons.Count)
            {
                _modalQueueButtons[i].IsGrabbed = false;
                _modalQueueButtons[i].DragScaleBoost = 0f;
                _modalQueueButtons[i].DragRotation = 0f;
                _modalQueueButtons[i].ZIndex = 5;
            }
        }
        SfxCmd.Play("event:/sfx/ui/clicks/ui_click", 0.65f);
        UpdateOverlayVisuals();
    }

    private void OnConfirmClicked()
    {
        ActiveQueueSession? s = _activeSession;
        if (s == null || !IsSessionConfirmEnabled(s))
        {
            return;
        }
        SfxCmd.Play("event:/sfx/ui/clicks/ui_click", 0.85f);

        if (s.LeadRelic != null && _player != null &&
            s.LeadSelectedOrigIndex.HasValue && s.LeadSelectedDelta.HasValue)
        {
            LeadWeighted20SidedDie relic = s.LeadRelic;
            Player owner = _player;
            int queueIdx = s.LeadSelectedOrigIndex.Value;
            int delta = s.LeadSelectedDelta.Value;
            int roundNum = s.LeadRoundNumber;
            int expectedVal = s.InitialValues[queueIdx];
            _leadSessionDismissedForCurrentRelic = true;
            LeadWeighted20SidedDie.ClearActiveTargeting();
            FinishActiveSession(cancelOrFallback: false);
            relic.CommitAdjustmentLocalAndNet(owner, queueIdx, delta, roundNum, expectedVal);
            return;
        }

        List<int> result = BuildSessionCommitResult(s);
        if (s.Request.Mode == LilyQueueInteractionMode.RewriteOneOrTwenty &&
            s.RewriteStates != null &&
            s.RewriteStates.Any(st => st != LilyPortentDieButton.RewriteVisualState.None))
        {
            _suppressNextManipRipple = true;
        }
        FinishActiveSession(cancelOrFallback: false, explicitResult: result);
    }

    private void DismissLeadTargetingAndClose()
    {
        if (_activeSession?.LeadRelic != null)
        {
            _leadSessionDismissedForCurrentRelic = true;
            LeadWeighted20SidedDie.ClearActiveTargeting();
        }
        FinishActiveSession(cancelOrFallback: true);
    }

    private static bool IsSessionConfirmEnabled(ActiveQueueSession s)
    {
        return s.Request.Mode switch
        {
            LilyQueueInteractionMode.DiscardRightmost =>
                s.DiscardCount >= s.Request.MinCount && s.DiscardCount <= s.Request.MaxCount,
            LilyQueueInteractionMode.FreePick =>
                s.PickedIndices.Count >= s.Request.MinCount && s.PickedIndices.Count <= s.Request.MaxCount,
            LilyQueueInteractionMode.DragSwapTwo =>
                s.Request.AllowNoOp || s.StagedSwap.HasValue,
            LilyQueueInteractionMode.DragMove =>
                s.Request.AllowNoOp || s.HasValidCommit,
            LilyQueueInteractionMode.ClickMoveSingle =>
                s.Request.AllowNoOp || s.StagedMove.HasValue,
            LilyQueueInteractionMode.PickEndSlot =>
                s.SelectedEndSlot.HasValue,
            LilyQueueInteractionMode.AdjustDieDelta =>
                s.LeadSelectedOrigIndex.HasValue && s.LeadSelectedDelta.HasValue,
            LilyQueueInteractionMode.RewriteOneOrTwenty =>
                s.RewriteStates != null && s.InitialValues.Length > 0,
            _ => false
        };
    }

    private static List<int> BuildSessionCommitResult(ActiveQueueSession s)
    {
        return s.Request.Mode switch
        {
            LilyQueueInteractionMode.DiscardRightmost => new List<int> { s.DiscardCount },
            LilyQueueInteractionMode.FreePick => s.PickedIndices.OrderBy(i => i).ToList(),
            LilyQueueInteractionMode.DragSwapTwo => s.StagedSwap.HasValue
                ? new List<int> { s.StagedSwap.Value.OrigA, s.StagedSwap.Value.OrigB }
                : new List<int>(),
            LilyQueueInteractionMode.DragMove => s.StagedMove.HasValue
                ? new List<int> { s.StagedMove.Value.FromOrig, s.StagedMove.Value.ToSlot }
                : new List<int>(),
            LilyQueueInteractionMode.ClickMoveSingle => s.StagedMove.HasValue
                ? new List<int> { s.StagedMove.Value.FromOrig }
                : new List<int>(),
            LilyQueueInteractionMode.PickEndSlot => s.SelectedEndSlot.HasValue
                ? new List<int> { s.SelectedEndSlot.Value }
                : new List<int>(),
            LilyQueueInteractionMode.RewriteOneOrTwenty => BuildRewriteCommitList(s),
            _ => new List<int>()
        };
    }

    private static List<int> BuildRewriteCommitList(ActiveQueueSession s)
    {
        int qCount = s.InitialValues.Length;
        List<int> targets = new(qCount);
        for (int i = 0; i < qCount; i++)
        {
            var st = s.RewriteStates != null && i < s.RewriteStates.Length
                ? s.RewriteStates[i]
                : LilyPortentDieButton.RewriteVisualState.None;
            targets.Add(st switch
            {
                LilyPortentDieButton.RewriteVisualState.ToOne => 1,
                LilyPortentDieButton.RewriteVisualState.ToTwenty => 20,
                _ => -1
            });
        }
        return targets;
    }

    private void UpdateOverlayVisuals()
    {
        ActiveQueueSession? s = _activeSession;
        if (s == null)
        {
            return;
        }
        int qCount = s.InitialValues.Length;

        for (int i = 0; i < qCount && i < _modalQueueButtons.Count; i++)
        {
            LilyPortentDieButton btn = _modalQueueButtons[i];
            btn.IsDiscardSelected = false;
            btn.IsPickedInvert = false;
            btn.InvertTargetFace = null;
            btn.CanPreviewInvertOnHover = false;
            btn.RewriteState = LilyPortentDieButton.RewriteVisualState.None;
            btn.ShowRewriteHoverChoices = false;
            btn.RewriteOneFace = null;
            btn.RewriteTwentyFace = null;
            btn.IsSelected = false;
            btn.IsDropTargetHighlight = false;
            btn.IsLeadTargetHighlight = false;
            btn.IsIneligibleDimmed = false;
            btn.ClearProjectedDisplay();

            switch (s.Request.Mode)
            {
                case LilyQueueInteractionMode.DiscardRightmost:
                    bool inSuffix = i < s.DiscardCount;
                    btn.IsDiscardSelected = inSuffix;
                    btn.IsIneligibleDimmed = (i + 1) > s.Request.MaxCount;
                    break;

                case LilyQueueInteractionMode.FreePick:
                    bool eligible = s.Request.CanPickDie == null || s.Request.CanPickDie(i, s.InitialValues[i]);
                    btn.IsIneligibleDimmed = !eligible;
                    if (s.Request.InvertPreview && eligible)
                    {
                        int inv = s.InitialValues[i] == LilyDice.WildZeroDie ? 0 : 21 - s.InitialValues[i];
                        btn.InvertTargetFace = GetFace(inv);
                        btn.CanPreviewInvertOnHover = true;
                    }
                    if (s.PickedIndices.Contains(i))
                    {
                        if (s.Request.InvertPreview)
                        {
                            btn.IsPickedInvert = true;
                            int inv = s.InitialValues[i] == LilyDice.WildZeroDie ? 0 : 21 - s.InitialValues[i];
                            Texture2D? invFace = GetFace(inv);
                            btn.InvertTargetFace = invFace;
                            btn.SetProjectedDisplay(inv, invFace, isUnknown: false, isSwapped: false);
                        }
                        else
                        {
                            btn.IsDiscardSelected = true;
                        }
                    }
                    break;

                case LilyQueueInteractionMode.ClickMoveSingle:
                    bool canClickMove = s.Request.CanPickDie == null || s.Request.CanPickDie(i, s.InitialValues[i]);
                    btn.IsIneligibleDimmed = !canClickMove;
                    if (s.StagedMove.HasValue && s.StagedMove.Value.FromOrig == i)
                    {
                        btn.IsSelected = true;
                    }
                    break;

                case LilyQueueInteractionMode.DragMove:
                    bool canGrabMove = CanGrabInDragMove(s, i);
                    btn.IsIneligibleDimmed = !canGrabMove;
                    if (s.StagedMove.HasValue && s.StagedMove.Value.FromOrig == i)
                    {
                        btn.IsSelected = true;
                    }
                    break;

                case LilyQueueInteractionMode.DragSwapTwo:
                    bool canGrabSwap = CanGrabInDragSwap(s, i);
                    btn.IsIneligibleDimmed = !canGrabSwap;
                    if (s.StagedSwap.HasValue && (s.StagedSwap.Value.OrigA == i || s.StagedSwap.Value.OrigB == i))
                    {
                        btn.IsSelected = true;
                    }
                    break;

                case LilyQueueInteractionMode.AdjustDieDelta:
                    int val = s.InitialValues[i];
                    btn.IsIneligibleDimmed = val == LilyDice.WildZeroDie;
                    btn.IsLeadTargetHighlight = val != LilyDice.WildZeroDie && s.LeadSelectedOrigIndex != i;
                    if (s.LeadSelectedOrigIndex == i)
                    {
                        btn.IsSelected = true;
                        if (s.LeadSelectedDelta.HasValue)
                        {
                            int nextVal = Math.Clamp(val + s.LeadSelectedDelta.Value, 1, 20);
                            btn.SetProjectedDisplay(nextVal, GetFace(nextVal), isUnknown: false, isSwapped: false);
                        }
                    }
                    break;

                case LilyQueueInteractionMode.RewriteOneOrTwenty:
                    btn.ShowRewriteHoverChoices = true;
                    btn.RewriteOneFace = GetFace(1);
                    btn.RewriteTwentyFace = GetFace(20);
                    var rwState = s.RewriteStates != null && i < s.RewriteStates.Length
                        ? s.RewriteStates[i]
                        : LilyPortentDieButton.RewriteVisualState.None;
                    btn.RewriteState = rwState;
                    int origVal = s.InitialValues[i];
                    string lmbLabel = ResolveUiText("QUEUE_OP_REWRITE_LEGEND_LMB", "Left: 1");
                    string rmbLabel = ResolveUiText("QUEUE_OP_REWRITE_LEGEND_RMB", "Right: 20");
                    if (rwState == LilyPortentDieButton.RewriteVisualState.ToOne)
                    {
                        btn.SetProjectedDisplay(1, GetFace(1), isUnknown: false, isSwapped: false);
                        btn.TooltipText = $"{origVal} → 1  ({lmbLabel} / {rmbLabel})";
                    }
                    else if (rwState == LilyPortentDieButton.RewriteVisualState.ToTwenty)
                    {
                        btn.SetProjectedDisplay(20, GetFace(20), isUnknown: false, isSwapped: false);
                        btn.TooltipText = $"{origVal} → 20  ({lmbLabel} / {rmbLabel})";
                    }
                    else
                    {
                        btn.TooltipText = $"{origVal}  ({lmbLabel} / {rmbLabel})";
                    }
                    break;
            }

            btn.SetProcess(true);
            btn.RefreshOverlays();
        }

        if (s.Request.Mode == LilyQueueInteractionMode.PickEndSlot && _endRightBtn != null && _endLeftBtn != null)
        {
            _endRightBtn.IsSelected = s.SelectedEndSlot == 0;
            _endRightBtn.IsDropTargetHighlight = false;
            _endRightBtn.Modulate = s.SelectedEndSlot == 1 ? new Color(1f, 1f, 1f, 0.42f) : Colors.White;
            _endRightBtn.SetProcess(true);
            _endRightBtn.QueueRedraw();

            _endLeftBtn.IsSelected = s.SelectedEndSlot == 1;
            _endLeftBtn.IsDropTargetHighlight = false;
            _endLeftBtn.Modulate = s.SelectedEndSlot == 0 ? new Color(1f, 1f, 1f, 0.42f) : Colors.White;
            _endLeftBtn.SetProcess(true);
            _endLeftBtn.QueueRedraw();
        }

        // 灌铅二十面骰 +3 / -3 内联药丸按钮
        if (s.Request.Mode == LilyQueueInteractionMode.AdjustDieDelta &&
            s.LeadSelectedOrigIndex.HasValue &&
            _deltaPlusBtn != null && _deltaMinusBtn != null)
        {
            int o = s.LeadSelectedOrigIndex.Value;
            int cur = s.InitialValues[o];
            bool canPlus = Math.Clamp(cur + 3, 1, 20) != cur;
            bool canMinus = Math.Clamp(cur - 3, 1, 20) != cur;
            Vector2 diePos = GetQueueSlotLocalPosition(o);
            float centerX = diePos.X + QueueDieSize * 0.5f;
            float y = QueuePanelHeight + 6f;

            _deltaPlusBtn.Visible = canPlus;
            _deltaMinusBtn.Visible = canMinus;
            if (canPlus && canMinus)
            {
                _deltaPlusBtn.Position = new Vector2(centerX - 60f, y);
                _deltaMinusBtn.Position = new Vector2(centerX + 4f, y);
            }
            else if (canPlus)
            {
                _deltaPlusBtn.Position = new Vector2(centerX - 28f, y);
            }
            else if (canMinus)
            {
                _deltaMinusBtn.Position = new Vector2(centerX - 28f, y);
            }
            _deltaPlusBtn.SetActiveHighlight(s.LeadSelectedDelta == 3);
            _deltaMinusBtn.SetActiveHighlight(s.LeadSelectedDelta == -3);
        }
        else
        {
            _deltaPlusBtn?.Hide();
            _deltaMinusBtn?.Hide();
        }

        _confirmBtn?.SetEnabled(IsSessionConfirmEnabled(s));
        _discardOverlay?.QueueRedraw();

        if (_rewriteLegend != null)
        {
            bool showLegend = s.Request.Mode == LilyQueueInteractionMode.RewriteOneOrTwenty && !s.IsPeeking;
            _rewriteLegend.Visible = showLegend;
            if (showLegend && s.RewriteStates != null)
            {
                int ones = 0;
                int twenties = 0;
                for (int i = 0; i < s.RewriteStates.Length; i++)
                {
                    if (s.RewriteStates[i] == LilyPortentDieButton.RewriteVisualState.ToOne) ones++;
                    else if (s.RewriteStates[i] == LilyPortentDieButton.RewriteVisualState.ToTwenty) twenties++;
                }
                _rewriteLegend.UpdateState(
                    ResolveUiText("QUEUE_OP_REWRITE_LEGEND_LMB", "Left: 1"),
                    ResolveUiText("QUEUE_OP_REWRITE_LEGEND_RMB", "Right: 20"),
                    ResolveUiText("QUEUE_OP_REWRITE_COUNTS",
                        $"1×{ones} · 20×{twenties} · Changed {ones + twenties}/{qCount}",
                        ("Ones", ones),
                        ("Twenties", twenties),
                        ("Changed", ones + twenties),
                        ("Total", qCount)));
            }
        }

        if (_promptBar != null)
        {
            _promptBar.Text = s.Request.PromptText;
        }
    }

    private void FinishActiveSession(bool cancelOrFallback, List<int>? explicitResult = null)
    {
        ActiveQueueSession? s = _activeSession;
        if (s == null)
        {
            return;
        }
        _activeSession = null;

        _trayCutoutMat?.SetShaderParameter("cutout_enabled", false);
        _modalIntentOverlay?.Hide();
        _modalIntentSweepOverlay?.Hide();
        _confirmBtn?.Hide();
        _undoBtn?.Hide();
        _peekBtn?.SetActivePulse(false);
        _peekBtn?.Hide();
        _discardOverlay?.Hide();
        _endRightBtn?.Hide();
        _endLeftBtn?.Hide();
        _endRightLabel?.Hide();
        _endLeftLabel?.Hide();
        _deltaPlusBtn?.Hide();
        _deltaMinusBtn?.Hide();
        _rewriteLegend?.Hide();
        if (_spotlightBackdrop != null && GodotObject.IsInstanceValid(_spotlightBackdrop))
        {
            _spotlightBackdrop.MouseFilter = MouseFilterEnum.Ignore;
            _spotlightBackdrop.Color = new Color(0f, 0f, 0f, 0f);
        }
        if (_modalOverlayRoot != null && GodotObject.IsInstanceValid(_modalOverlayRoot))
        {
            _modalOverlayRoot.Hide();
        }
        foreach (LilyPortentDieButton qb in _modalQueueButtons)
        {
            qb.ClearOverlayFlags();
            qb.ZIndex = 0;
        }
        if (IsInstanceValid(this))
        {
            Show();
        }

        List<int> finalResult = explicitResult ??
                                (cancelOrFallback && s.LeadRelic == null && _player != null
                                    ? BuildFallbackForSession(s)
                                    : new List<int>());
        s.Tcs.TrySetResult(finalResult);

        if (IsInstanceValid(this) && IsInsideTree())
        {
            OnStateChanged();
        }
    }

    private static List<int> BuildFallbackForSession(ActiveQueueSession s)
    {
        if (s.Request.Mode == LilyQueueInteractionMode.DiscardRightmost)
        {
            return new List<int> { s.Request.MinCount };
        }
        if (s.Request.AllowNoOp)
        {
            return new List<int>();
        }
        if (s.Request.Mode == LilyQueueInteractionMode.PickEndSlot)
        {
            return new List<int> { 1 };
        }
        return new List<int>();
    }

    private sealed partial class RewriteLegendControl : Control
    {
        private readonly Label _lmbLabel;
        private readonly Label _rmbLabel;
        private readonly Label _countsLabel;
        private float? _anchorCenterX;
        private float _anchorTopY;

        public RewriteLegendControl()
        {
            _lmbLabel = CreateLegendLabel("LmbLabel", RewriteRoseGlow);
            _rmbLabel = CreateLegendLabel("RmbLabel", RewriteRadiantIvory);
            _countsLabel = CreateLegendLabel("CountsLabel", new Color("F4ECF8"));
            AddChild(_lmbLabel);
            AddChild(_rmbLabel);
            AddChild(_countsLabel);
            Resized += LayoutLabels;
        }

        public void SetCenterX(float centerX, float topY)
        {
            _anchorCenterX = centerX;
            _anchorTopY = topY;
            Position = new Vector2(centerX - Size.X * 0.5f, topY);
        }

        private static Label CreateLegendLabel(string name, Color color)
        {
            var lbl = new Label
            {
                Name = name,
                MouseFilter = MouseFilterEnum.Ignore,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Left
            };
            ApplyVanillaPromptFont(lbl, 15, outlineSize: 4);
            lbl.AddThemeColorOverride("font_color", color);
            return lbl;
        }

        public void UpdateState(string lmbText, string rmbText, string countsText)
        {
            _lmbLabel.Text = lmbText;
            _rmbLabel.Text = rmbText;
            _countsLabel.Text = countsText;
            LayoutLabels();
            QueueRedraw();
        }

        private void LayoutLabels()
        {
            float y = 2f;
            float h = Math.Max(20f, Size.Y - 4f);
            float lmbW = Math.Max(58f, _lmbLabel.GetMinimumSize().X);
            float rmbW = Math.Max(68f, _rmbLabel.GetMinimumSize().X);
            float cntW = Math.Max(140f, _countsLabel.GetMinimumSize().X);

            float totalW = 16f + lmbW + 22f + 16f + rmbW + 18f + 1f + 16f + cntW;
            float neededW = Math.Max(520f, totalW + 40f);
            if (Math.Abs(Size.X - neededW) > 1f)
            {
                Size = new Vector2(neededW, Size.Y);
            }
            if (_anchorCenterX.HasValue)
            {
                Position = new Vector2(_anchorCenterX.Value - Size.X * 0.5f, _anchorTopY);
            }

            float x = (Size.X - totalW) * 0.5f;
            _lmbLabel.Position = new Vector2(x + 16f, y);
            _lmbLabel.Size = new Vector2(lmbW + 4f, h);
            x += 16f + lmbW + 22f;

            _rmbLabel.Position = new Vector2(x + 16f, y);
            _rmbLabel.Size = new Vector2(rmbW + 4f, h);
            x += 16f + rmbW + 18f + 1f + 16f;

            _countsLabel.Position = new Vector2(x, y);
            _countsLabel.Size = new Vector2(cntW + 12f, h);
        }

        public override void _Draw()
        {
            Rect2 bgRect = new(Vector2.Zero, Size);
            var bgStyle = new StyleBoxFlat
            {
                BgColor = new Color(0.11f, 0.08f, 0.17f, 0.86f),
                BorderColor = new Color(0.75f, 0.62f, 0.90f, 0.48f),
                BorderWidthLeft = 1,
                BorderWidthTop = 1,
                BorderWidthRight = 1,
                BorderWidthBottom = 1,
                CornerRadiusTopLeft = 14,
                CornerRadiusTopRight = 14,
                CornerRadiusBottomLeft = 14,
                CornerRadiusBottomRight = 14,
                ShadowColor = new Color(0f, 0f, 0f, 0.36f),
                ShadowSize = 6
            };
            DrawStyleBox(bgStyle, bgRect);

            float cy = Size.Y * 0.5f;
            DrawLegendMouse(new Vector2(_lmbLabel.Position.X - 10f, cy), isLeft: true, RewriteCrimsonPlum);
            DrawLegendMouse(new Vector2(_rmbLabel.Position.X - 10f, cy), isLeft: false, RewriteRadiantGold);
            float divX = _countsLabel.Position.X - 16f;
            DrawLine(new Vector2(divX, 7f), new Vector2(divX, Size.Y - 7f), new Color(1f, 0.95f, 1f, 0.28f), 1.2f);
        }

        private void DrawLegendMouse(Vector2 center, bool isLeft, Color activeColor)
        {
            Rect2 body = new(center + new Vector2(-6f, -8f), new Vector2(12f, 16f));
            DrawRect(body, new Color(0.18f, 0.14f, 0.25f, 0.95f), true);
            Rect2 btn = isLeft
                ? new Rect2(center + new Vector2(-5f, -7f), new Vector2(4.5f, 6.5f))
                : new Rect2(center + new Vector2(0.5f, -7f), new Vector2(4.5f, 6.5f));
            DrawRect(btn, activeColor, true);
            Color rim = new(0.95f, 0.90f, 1f, 0.85f);
            DrawRect(body, rim, false, 1.3f);
            DrawLine(center + new Vector2(-5.5f, -0.5f), center + new Vector2(5.5f, -0.5f), rim, 1.0f);
            DrawLine(center + new Vector2(0f, -7.5f), center + new Vector2(0f, -0.5f), rim, 1.0f);
        }
    }

    private sealed partial class DiscardOverlayControl : Control
    {
        private readonly LilyPortentHudControl _owner;

        public DiscardOverlayControl(LilyPortentHudControl owner)
        {
            _owner = owner;
        }

        public override void _Draw()
        {
            // Item 7 removed DiscardRightmost red rectangle & cut lines;
            // Item 8 moved leftmost drop slot to portent_tray_cutout.gdshader on _modalQueueFrame.
        }
    }

    private sealed partial class PeekStyleIconButton : Control
    {
        private readonly Texture2D? _enabledTex;
        private readonly Texture2D? _disabledTex;
        private readonly TextureRect _icon;
        private readonly TextureRect? _glow;
        private bool _enabled = true;
        private bool _hovered;
        private bool _pressedDown;
        private bool _activePulse;
        private float _pulseElapsed;

        public event Action? Pressed;

        public PeekStyleIconButton(Texture2D? enabledTex, Texture2D? disabledTex, string tooltip, Texture2D? glowTex = null)
        {
            _enabledTex = enabledTex;
            _disabledTex = disabledTex;
            TooltipText = tooltip;
            MouseFilter = MouseFilterEnum.Stop;
            FocusMode = FocusModeEnum.None;

            if (glowTex != null)
            {
                _glow = new TextureRect
                {
                    Texture = glowTex,
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                    MouseFilter = MouseFilterEnum.Ignore,
                    Modulate = new Color(0.55f, 0.92f, 1f, 0f),
                    Visible = false
                };
                _glow.AnchorLeft = _glow.AnchorTop = 0f;
                _glow.AnchorRight = _glow.AnchorBottom = 1f;
                _glow.OffsetLeft = _glow.OffsetTop = -12f;
                _glow.OffsetRight = _glow.OffsetBottom = 12f;
                AddChild(_glow);
            }

            _icon = new TextureRect
            {
                Texture = _enabledTex,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                MouseFilter = MouseFilterEnum.Ignore
            };
            _icon.SetAnchorsPreset(LayoutPreset.FullRect);
            AddChild(_icon);

            Resized += () => _icon.PivotOffset = Size * 0.5f;
            MouseEntered += () =>
            {
                _hovered = true;
                MouseDefaultCursorShape = _enabled ? CursorShape.PointingHand : CursorShape.Arrow;
                if (_enabled)
                {
                    SfxCmd.Play("event:/sfx/ui/clicks/ui_hover", 0.45f);
                }
                UpdateVisual();
            };
            MouseExited += () =>
            {
                _hovered = false;
                _pressedDown = false;
                UpdateVisual();
            };
            UpdateVisual();
        }

        public void SetEnabled(bool enabled)
        {
            _enabled = enabled;
            _icon.Texture = enabled ? _enabledTex : _disabledTex;
            MouseDefaultCursorShape = enabled && _hovered ? CursorShape.PointingHand : CursorShape.Arrow;
            UpdateVisual();
        }

        public void SetActivePulse(bool active)
        {
            _activePulse = active;
            if (_glow != null)
            {
                _glow.Visible = active;
                if (!active)
                {
                    _glow.Modulate = new Color(0.55f, 0.92f, 1f, 0f);
                }
            }
            SetProcess(active);
            UpdateVisual();
        }

        public override void _Process(double delta)
        {
            if (!_activePulse || _glow == null)
            {
                SetProcess(false);
                return;
            }
            _pulseElapsed += (float)delta;
            float a = 0.55f + 0.35f * MathF.Sin(_pulseElapsed * 5.2f);
            _glow.Modulate = new Color(0.62f, 0.94f, 1f, a);
        }

        private void UpdateVisual()
        {
            _icon.PivotOffset = Size * 0.5f;
            if (!_enabled)
            {
                _icon.Scale = Vector2.One;
                _icon.Modulate = new Color(0.92f, 0.92f, 0.95f, 0.92f);
                return;
            }
            if (_pressedDown)
            {
                _icon.Scale = Vector2.One * 0.94f;
                _icon.Modulate = new Color(0.95f, 0.95f, 0.95f, 1f);
            }
            else if (_hovered || _activePulse)
            {
                _icon.Scale = Vector2.One * 1.10f;
                _icon.Modulate = new Color(1.14f, 1.14f, 1.10f, 1f);
            }
            else
            {
                _icon.Scale = Vector2.One;
                _icon.Modulate = Colors.White;
            }
        }

        public override void _GuiInput(InputEvent @event)
        {
            if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
            {
                if (!_enabled)
                {
                    AcceptEvent();
                    return;
                }
                if (mb.Pressed)
                {
                    _pressedDown = true;
                    UpdateVisual();
                    Pressed?.Invoke();
                    AcceptEvent();
                }
                else if (_pressedDown)
                {
                    _pressedDown = false;
                    UpdateVisual();
                    AcceptEvent();
                }
            }
        }
    }

    private sealed partial class ActionPillButton : Control
    {
        private readonly string _text;
        private readonly bool _isPrimary;
        private readonly Label _label;
        private bool _enabled = true;
        private bool _hovered;
        private bool _activeHighlight;

        public event Action? Pressed;

        public ActionPillButton(string text, bool isPrimary)
        {
            _text = text;
            _isPrimary = isPrimary;
            MouseFilter = MouseFilterEnum.Stop;
            FocusMode = FocusModeEnum.None;

            _label = new Label
            {
                Text = _text,
                MouseFilter = MouseFilterEnum.Ignore,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            _label.SetAnchorsPreset(LayoutPreset.FullRect);
            Font? font = ResourceLoader.Load<Font>("res://fonts/spectral_bold.ttf");
            if (font != null)
            {
                _label.AddThemeFontOverride("font", font);
                _label.ApplyLocaleFontSubstitution(FontType.Bold, "font");
            }
            AddChild(_label);

            MouseEntered += () =>
            {
                _hovered = true;
                MouseDefaultCursorShape = _enabled ? CursorShape.PointingHand : CursorShape.Arrow;
                if (_enabled)
                {
                    SfxCmd.Play("event:/sfx/ui/clicks/ui_hover", 0.45f);
                }
                UpdateLabelVisuals();
                QueueRedraw();
            };
            MouseExited += () =>
            {
                _hovered = false;
                UpdateLabelVisuals();
                QueueRedraw();
            };
            Resized += UpdateLabelVisuals;
            UpdateLabelVisuals();
        }

        public void SetEnabled(bool enabled)
        {
            _enabled = enabled;
            MouseDefaultCursorShape = enabled && _hovered ? CursorShape.PointingHand : CursorShape.Arrow;
            UpdateLabelVisuals();
            QueueRedraw();
        }

        public void SetActiveHighlight(bool active)
        {
            _activeHighlight = active;
            UpdateLabelVisuals();
            QueueRedraw();
        }

        private void UpdateLabelVisuals()
        {
            Color textColor = !_enabled
                ? new Color(0.68f, 0.64f, 0.76f, 0.62f)
                : _activeHighlight
                    ? new Color("FFF8E6")
                    : _isPrimary
                        ? new Color("FFF8EB")
                        : new Color("EDE6FA");
            int fontSize = Size.Y <= 36f ? 16 : 18;
            float liftY = _enabled && _hovered ? -1f : 0f;
            _label.Position = new Vector2(0f, liftY);
            _label.Size = Size;
            _label.AddThemeFontSizeOverride("font_size", fontSize);
            _label.AddThemeColorOverride("font_color", textColor);
            _label.AddThemeColorOverride("font_outline_color", new Color("1D1528CC"));
            _label.AddThemeConstantOverride("outline_size", 3);
        }

        public override void _GuiInput(InputEvent @event)
        {
            if (@event is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left && _enabled)
            {
                Pressed?.Invoke();
                AcceptEvent();
            }
        }

        public override void _Draw()
        {
            Rect2 rect = new(Vector2.Zero, Size);
            Color bg;
            Color border;

            if (!_enabled)
            {
                bg = new Color(0.18f, 0.14f, 0.24f, 0.72f);
                border = new Color(0.50f, 0.44f, 0.62f, 0.40f);
            }
            else if (_activeHighlight)
            {
                bg = new Color("6D45C4F2");
                border = new Color("FFD670FF");
            }
            else if (_isPrimary)
            {
                bg = _hovered ? new Color("8658E0F8") : new Color("6B42C0F0");
                border = _hovered ? new Color("FFE5A0FF") : new Color("F1B849EE");
            }
            else
            {
                bg = _hovered ? new Color("4A3B63F2") : new Color("352949E8");
                border = _hovered ? new Color("D7B7FFFF") : new Color("A890C8CC");
            }

            var style = new StyleBoxFlat
            {
                BgColor = bg,
                BorderColor = border,
                BorderWidthLeft = 2,
                BorderWidthTop = 2,
                BorderWidthRight = 2,
                BorderWidthBottom = 2,
                CornerRadiusTopLeft = 14,
                CornerRadiusTopRight = 14,
                CornerRadiusBottomLeft = 14,
                CornerRadiusBottomRight = 14,
                ShadowColor = _enabled && (_isPrimary || _activeHighlight) ? new Color("F1B84944") : new Color(0f, 0f, 0f, 0.35f),
                ShadowSize = _enabled && (_isPrimary || _activeHighlight) ? 8 : 4
            };
            DrawStyleBox(style, rect);
        }
    }

    private void OnDieClicked(LilyPortentDieButton button)
    {
        if (_player == null)
        {
            return;
        }
        if (button.DragKind == LilyPortentDieButton.DragKindQueue &&
            LeadWeighted20SidedDie.ActiveTargetingRelic is { } leadDie &&
            ReferenceEquals(leadDie.Owner, _player))
        {
            leadDie.OnQueueDieClickedLocal(_player, button.SlotIndex);
            return;
        }
        LilyBottledPortentPower? portent = _player.Creature.GetPower<LilyBottledPortentPower>();
        if (portent == null)
        {
            return;
        }

        if (button.DragKind == LilyPortentDieButton.DragKindTray)
        {
            if (_selectedQueueIndex.HasValue)
            {
                int qIdx = _selectedQueueIndex.Value;
                _selectedQueueIndex = null;
                _selectedTrayIndex = null;
                ExecuteSwap(portent, button.SlotIndex, qIdx);
                return;
            }
            _selectedTrayIndex = _selectedTrayIndex == button.SlotIndex ? null : button.SlotIndex;
        }
        else
        {
            if (_selectedTrayIndex.HasValue)
            {
                int tIdx = _selectedTrayIndex.Value;
                _selectedTrayIndex = null;
                _selectedQueueIndex = null;
                ExecuteSwap(portent, tIdx, button.SlotIndex);
                return;
            }
            _selectedQueueIndex = _selectedQueueIndex == button.SlotIndex ? null : button.SlotIndex;
        }
        SfxCmd.Play("event:/sfx/ui/clicks/ui_click", 0.7f);
        Refresh();
    }

    private void OnSwapRequested(string srcKind, int srcIdx, string dstKind, int dstIdx)
    {
        if (_player == null)
        {
            return;
        }
        LilyBottledPortentPower? portent = _player.Creature.GetPower<LilyBottledPortentPower>();
        if (portent == null)
        {
            return;
        }

        int trayIdx = srcKind == LilyPortentDieButton.DragKindTray ? srcIdx : dstIdx;
        int queueIdx = srcKind == LilyPortentDieButton.DragKindQueue ? srcIdx : dstIdx;
        _selectedTrayIndex = null;
        _selectedQueueIndex = null;
        ExecuteSwap(portent, trayIdx, queueIdx);
    }

    private void ExecuteSwap(LilyBottledPortentPower portent, int trayIndex, int queueIndex)
    {
        if (_player == null)
        {
            return;
        }
        if (LilyPortentSystem.TryRequestSwap(_player, portent, trayIndex, queueIndex))
        {
            SfxCmd.Play("event:/sfx/ui/clicks/ui_click");
        }
    }

    private static bool IsCreatureStunnedOrDazed(Creature creature)
    {
        if (creature.GetPower<LilyDazedPower>() != null)
        {
            return true;
        }
        return creature.Monster?.NextMove.Intents.Any(i => i is StunIntent) == true;
    }

    private static int CountAttackIntentHits(Creature creature)
    {
        if (creature.Monster == null || IsCreatureStunnedOrDazed(creature))
        {
            return 0;
        }
        int totalHits = 0;
        foreach (AbstractIntent intent in creature.Monster.NextMove.Intents)
        {
            if (intent is MultiAttackIntent multi)
            {
                totalHits += Math.Max(1, multi.Repeats);
            }
            else if (intent is AttackIntent)
            {
                totalHits += 1;
            }
        }
        return totalHits;
    }

    private void ApplyLiveProjection(CardModel? card, Creature? targetEnemy)
    {
        for (int i = 0; i < _queueButtons.Count; i++)
        {
            LilyPortentDieButton btn = _queueButtons[i];
            btn.IsPreviewRange = false;
            btn.IsPreviewWinner = false;
            btn.IsQueueManipPreview = false;
            btn.IsLeadTargetHighlight = false;
            btn.ClearProjectedDisplay();
            btn.RefreshOverlays();
        }
        if (_previewLabel == null || _player == null)
        {
            return;
        }
        _previewLabel.Text = string.Empty;

        LilyPreRolledDiceController? queueCtrl = LilyPreRolledDiceController.GetFor(_player);
        if (queueCtrl == null || queueCtrl.Queue.Count == 0)
        {
            _intentSpans.Clear();
            _intentOverflowCount = 0;
            _hasActiveSweep = false;
            RefreshIntentOverlays();
            return;
        }

        IReadOnlyList<int> liveQ = queueCtrl.Queue;
        int qCount = liveQ.Count;
        bool hasProjection = false;
        int advDeltaSelf = 0;
        int advDeltaAllAllies = 0;
        Dictionary<Creature, int> advDeltaByEnemy = new();

        if (LeadWeighted20SidedDie.ActiveTargetingRelic is { } activeLead &&
            ReferenceEquals(activeLead.Owner, _player))
        {
            for (int i = 0; i < qCount && i < _queueButtons.Count; i++)
            {
                if (liveQ[i] != LilyDice.WildZeroDie)
                {
                    _queueButtons[i].IsLeadTargetHighlight = true;
                    _queueButtons[i].SetProcess(true);
                    _queueButtons[i].RefreshOverlays();
                }
            }
            SetPreviewText(ResolveUiText("LEAD_DIE_TARGETING_HINT", "Lead-weighted Die: Click any die to adjust ±3 (Right-click to cancel)"), "FFE198");
            RebuildProjectedIntentSpans(qCount, 0, 0, advDeltaByEnemy);
            RefreshIntentOverlays();
            return;
        }

        if (card is LilyCardModel lilyCard)
        {
            Creature? defaultEnemy = targetEnemy ?? _player.Creature.CombatState?.HittableEnemies.FirstOrDefault(e => e.IsAlive);
            // 先计算若打出该牌可能带来的优势层数变化（用于实时更新下游 E1/A1 意图吃骰）
            SimulateAdvantageDeltas(lilyCard, defaultEnemy, ref advDeltaSelf, ref advDeltaAllAllies, advDeltaByEnemy);

            // 1. 队列操作类卡牌预测
            if (lilyCard is LilyShiftTheDice && !lilyCard.IsUpgraded && qCount >= 2)
            {
                hasProjection = true;
                var proj = liveQ.Select(v => new ProjectedDie(v, false, false)).ToList();
                proj[0] = new ProjectedDie(liveQ[1], false, true);
                proj[1] = new ProjectedDie(liveQ[0], false, true);
                ApplyProjectedQueueButtons(proj);
                SetPreviewText(ResolveUiText("QUEUE_PREVIEW_SWAP_TWO", "Swap rightmost 2 dice") + ResolveUiText("QUEUE_PREVIEW_AFTER_NOTE", " (projected after play)"), "FFE2D8");
            }
            else if (lilyCard is LilyShiftTheDice)
            {
                for (int i = 0; i < qCount; i++)
                {
                    _queueButtons[i].IsQueueManipPreview = true;
                    _queueButtons[i].QueueRedraw();
                }
                SetPreviewText(ResolveUiText("QUEUE_PREVIEW_SWAP_ANY", "Swap any 2 dice"), "FFE2D8");
            }
            else if (lilyCard is LilyDreamDistillation)
            {
                for (int i = 0; i < qCount; i++)
                {
                    _queueButtons[i].IsQueueManipPreview = true;
                    _queueButtons[i].QueueRedraw();
                }
                SetPreviewText(ResolveUiText("QUEUE_PREVIEW_MOVE_ANY_LEFT", "Option A: Move any 1 die to leftmost slot"), "FFE2D8");
            }
            else if (lilyCard is LilyDreamPerfume)
            {
                int maxDiscard = lilyCard.IsUpgraded ? 3 : 2;
                for (int i = 0; i < Math.Min(maxDiscard, qCount); i++)
                {
                    _queueButtons[i].IsQueueManipPreview = true;
                    _queueButtons[i].QueueRedraw();
                }
                SetPreviewText(ResolveUiText("QUEUE_PREVIEW_DISCARD", $"May discard up to {maxDiscard} rightmost dice", ("Count", maxDiscard)), "FFE2D8");
            }
            else if (lilyCard is LilyScienceInPeace)
            {
                for (int i = 0; i < Math.Min(2, qCount); i++)
                {
                    _queueButtons[i].IsQueueManipPreview = true;
                    _queueButtons[i].QueueRedraw();
                }
                SetPreviewText(ResolveUiText("QUEUE_PREVIEW_DISCARD", "May discard up to 2 rightmost dice", ("Count", 2)), "FFE2D8");
            }
            else if (lilyCard is LilyDefend)
            {
                _queueButtons[0].IsQueueManipPreview = true;
                _queueButtons[0].QueueRedraw();
                SetPreviewText(ResolveUiText("QUEUE_PREVIEW_DISCARD_ONE", "May discard rightmost die"), "FFE2D8");
            }
            else if (lilyCard is LilyRecover or LilyHereAmongTheLiving)
            {
                hasProjection = true;
                ApplyShiftedQueuePreview(liveQ, 1);
                SetPreviewText(ResolveUiText("QUEUE_PREVIEW_CONSUME_ONE", "Consumes rightmost die") + ResolveUiText("QUEUE_PREVIEW_AFTER_NOTE", " (projected after play)"), "FFE198");
            }
            else if (lilyCard is LilyIntimidate)
            {
                int sortCount = Math.Min(4, qCount);
                if (sortCount > 0)
                {
                    hasProjection = true;
                    var slice = liveQ.Take(sortCount).OrderByDescending(v => v == LilyDice.WildZeroDie ? 21 : v).ToList();
                    if (lilyCard.IsUpgraded)
                    {
                        for (int i = 0; i < Math.Min(2, slice.Count); i++)
                        {
                            slice[i] = LilyDice.ApplyDieDelta(slice[i], 2, maxCap: 19, preserveExisting20: true);
                        }
                    }
                    var proj = new List<ProjectedDie>(qCount);
                    for (int i = 0; i < qCount; i++)
                    {
                        proj.Add(i < sortCount
                            ? new ProjectedDie(slice[i], false, true)
                            : new ProjectedDie(liveQ[i], false, false));
                    }
                    ApplyProjectedQueueButtons(proj);
                    SetPreviewText(ResolveUiText("QUEUE_PREVIEW_SORT_FOUR", "Sort rightmost 4 dice ascending (L→R)") + ResolveUiText("QUEUE_PREVIEW_AFTER_NOTE", " (projected after play)"), "FFE2D8");
                }
            }
            else if (lilyCard is LilyRunLilyRun)
            {
                for (int i = 0; i < Math.Min(3, qCount); i++)
                {
                    _queueButtons[i].IsQueueManipPreview = true;
                    _queueButtons[i].QueueRedraw();
                }
                SetPreviewText(ResolveUiText("QUEUE_PREVIEW_RUN_LILY", "If ally attacks: may move 1 of rightmost 3 dice anywhere"), "FFE2D8");
            }
            else if (lilyCard is LilyMetaOwnerOfSomnoire)
            {
                int banishCount = LilyMetaOwnerOfSomnoire.CountBanishableEntities(_player);
                int zeroCount = Math.Min(banishCount, qCount);
                if (zeroCount > 0)
                {
                    hasProjection = true;
                    var proj = new List<ProjectedDie>(qCount);
                    for (int i = 0; i < qCount; i++)
                    {
                        proj.Add(i < zeroCount
                            ? new ProjectedDie(0, false, true)
                            : new ProjectedDie(liveQ[i], false, false));
                    }
                    ApplyProjectedQueueButtons(proj);
                    SetPreviewText(ResolveUiText("QUEUE_PREVIEW_META_ZERO", $"Turn {zeroCount} rightmost dice into Golden 0", ("Count", zeroCount)) + ResolveUiText("QUEUE_PREVIEW_AFTER_NOTE", " (projected after play)"), "FFE198");
                }
            }
            else if (lilyCard is LilyFinalAct)
            {
                int xEnergy = Math.Max(0, _player.PlayerCombatState?.Energy ?? 0);
                int maxDiscard = Math.Min(xEnergy, qCount);
                for (int i = 0; i < maxDiscard; i++)
                {
                    _queueButtons[i].IsQueueManipPreview = true;
                    _queueButtons[i].QueueRedraw();
                }
                SetPreviewText(ResolveUiText("QUEUE_PREVIEW_DISCARD", $"May discard up to {maxDiscard} rightmost dice", ("Count", maxDiscard)), "FFE2D8");
            }
            else if (lilyCard is LilyReady)
            {
                for (int i = 0; i < qCount; i++)
                {
                    _queueButtons[i].IsQueueManipPreview = true;
                    _queueButtons[i].QueueRedraw();
                }
                SetPreviewText(ResolveUiText("QUEUE_PREVIEW_INVERT", "Invert 1 die (21 − x)"), "FFE2D8");
            }
            else if (string.Equals(lilyCard.GetType().Name, "LilyWish", StringComparison.Ordinal))
            {
                for (int i = 0; i < qCount; i++)
                {
                    _queueButtons[i].IsQueueManipPreview = true;
                    _queueButtons[i].QueueRedraw();
                }
                SetPreviewText(ResolveUiText("QUEUE_PREVIEW_WISH", "Option A: Rewrite every die (1 / 20)"), "FFE198");
            }
            // 2. 攻击检定类卡牌预测（支持多段如慌乱、瞄准射击雕点与拖到目标上时按该目标实时更新）
            else if (lilyCard.UsesAttackCheck && defaultEnemy != null)
            {
                hasProjection = true;
                IReadOnlyList<int> effectiveLiveQ = liveQ;
                if (lilyCard is LilyAimedShot && qCount > 0)
                {
                    int delta = lilyCard.IsUpgraded ? 5 : 2;
                    int cap = lilyCard.IsUpgraded ? 20 : 19;
                    var boosted = liveQ.ToList();
                    boosted[0] = LilyDice.ApplyDieDelta(boosted[0], delta, maxCap: cap, preserveExisting20: !lilyCard.IsUpgraded);
                    effectiveLiveQ = boosted;
                }
                int hits = lilyCard is LilyPanic ? (lilyCard.IsUpgraded ? 3 : 2) : 1;
                int advLevel = LilyStatService.GetAttackAdvantageLevel(_player, _player.Creature, defaultEnemy);
                int dicePerHit = 1 + Math.Abs(advLevel);
                int totalConsume = dicePerHit * hits;
                ApplyShiftedQueuePreview(effectiveLiveQ, totalConsume);
                if (hits == 1)
                {
                    SetPreviewRollLine(effectiveLiveQ, advLevel, isAttack: true);
                }
                else
                {
                    string kind = ResolveUiText("QUEUE_PREVIEW_ROLL_KIND_ATK", "ATK");
                    SetPreviewText(ResolveUiText("QUEUE_PREVIEW_MULTI_LINE", $"{kind}×{hits} · consumes {totalConsume} dice",
                        ("Kind", kind), ("Hits", hits), ("Count", totalConsume)) + ResolveUiText("QUEUE_PREVIEW_AFTER_NOTE", ""), "FFE198");
                }
            }
            // 3. 豁免技能类卡牌预测（群体按全部存活敌人顺次消耗，单体支持瞄准目标切换）
            else if (IsSaveSkillCard(lilyCard, out bool isAoE))
            {
                ICombatState? cs = _player.Creature.CombatState;
                if (cs != null && isAoE)
                {
                    int totalConsume = 0;
                    foreach (Creature e in cs.Enemies)
                    {
                        if (!e.IsAlive) continue;
                        int advLevel = LilyStatService.GetAdvantageLevel(e.Player, e, LilyRollKind.Save, _player.Creature);
                        totalConsume += 1 + Math.Abs(advLevel);
                    }
                    if (totalConsume > 0)
                    {
                        hasProjection = true;
                        ApplyShiftedQueuePreview(liveQ, totalConsume);
                        string kind = ResolveUiText("QUEUE_PREVIEW_ROLL_KIND_SAVE", "SAVE");
                        SetPreviewText(ResolveUiText("QUEUE_PREVIEW_AOE_LINE", $"AoE {kind} · consumes {totalConsume} dice",
                            ("Kind", kind), ("Count", totalConsume)) + ResolveUiText("QUEUE_PREVIEW_AFTER_NOTE", ""), "FFE198");
                    }
                }
                else if (defaultEnemy != null)
                {
                    hasProjection = true;
                    int hits = lilyCard is LilyShoot ? 1 + lilyCard.CurrentUpgradeLevel : 1;
                    int advLevel = LilyStatService.GetAdvantageLevel(defaultEnemy.Player, defaultEnemy, LilyRollKind.Save, _player.Creature);
                    int dicePerHit = 1 + Math.Abs(advLevel);
                    int totalConsume = dicePerHit * hits;
                    ApplyShiftedQueuePreview(liveQ, totalConsume);
                    if (hits == 1)
                    {
                        SetPreviewRollLine(liveQ, advLevel, isAttack: false);
                    }
                    else
                    {
                        string kind = ResolveUiText("QUEUE_PREVIEW_ROLL_KIND_SAVE", "SAVE");
                        SetPreviewText(ResolveUiText("QUEUE_PREVIEW_MULTI_LINE", $"{kind}×{hits} · consumes {totalConsume} dice",
                            ("Kind", kind), ("Hits", hits), ("Count", totalConsume)) + ResolveUiText("QUEUE_PREVIEW_AFTER_NOTE", ""), "FFE198");
                    }
                }
            }
            else if (lilyCard is LilyLastCall)
            {
                hasProjection = true;
                ApplyShiftedQueuePreview(liveQ, 1);
                SetPreviewText($"1d20 → {liveQ[0]}" + ResolveUiText("QUEUE_PREVIEW_AFTER_NOTE", ""), "FFE198");
            }
            else if (advDeltaSelf != 0 || advDeltaAllAllies != 0 || advDeltaByEnemy.Count > 0)
            {
                // 纯改优势卡牌（如小黑、万家灯火、轻嗅）：保持原骰面但立即更新下方 E1/A1 意图吃骰范围
                hasProjection = true;
                SetPreviewText(ResolveUiText("QUEUE_PREVIEW_AFTER_NOTE", " (projected after play)").Trim(), "CDEEFF");
            }
        }

        // 重算下方 A1/E1·1 意图标记（含召唤友方与未眩晕敌人，且实时融入打出该牌后的优势层数变化）
        RebuildProjectedIntentSpans(qCount, advDeltaSelf + advDeltaAllAllies, advDeltaAllAllies, advDeltaByEnemy);
        RefreshIntentOverlays();

        if (!hasProjection && _queueButtons.Count > 0 && _previewLabel.Text.Length == 0)
        {
            // 未悬停任何影响队列的卡牌：全部恢复原始骰面
            for (int i = 0; i < _queueButtons.Count; i++)
            {
                _queueButtons[i].ClearProjectedDisplay();
            }
        }
        // Sync shader overlays (glow/shatter/spin/badge) immediately after any hover projection change.
        for (int i = 0; i < _queueButtons.Count; i++)
        {
            _queueButtons[i].RefreshOverlays();
        }
    }

    private void ApplyProjectedQueueButtons(IReadOnlyList<ProjectedDie> projected)
    {
        for (int i = 0; i < _queueButtons.Count && i < projected.Count; i++)
        {
            ProjectedDie pd = projected[i];
            Texture2D? face = pd.Value.HasValue ? GetFace(pd.Value.Value) : null;
            _queueButtons[i].SetProjectedDisplay(pd.Value, face, pd.Unknown, pd.Swapped);
            if (pd.Swapped)
            {
                _queueButtons[i].SetProcess(true);
            }
        }
    }

    private void ApplyShiftedQueuePreview(IReadOnlyList<int> liveQ, int consumeCount)
    {
        int qCount = liveQ.Count;
        var proj = new List<ProjectedDie>(qCount);
        for (int i = 0; i < qCount; i++)
        {
            int src = i + consumeCount;
            if (src < qCount)
            {
                proj.Add(new ProjectedDie(liveQ[src], false, false));
            }
            else
            {
                proj.Add(new ProjectedDie(null, true, false));
            }
        }
        // 显示打出后向左补入的 "?" 槽位，并用青环标出新补骰槽，避免与投影后落到最右端的 E1/A1 意图混淆
        ApplyProjectedQueueButtons(proj);
        int refillStart = Math.Max(0, qCount - consumeCount);
        for (int i = refillStart; i < qCount; i++)
        {
            _queueButtons[i].IsPreviewRange = true;
            _queueButtons[i].SetProcess(true);
            _queueButtons[i].RefreshOverlays();
        }
    }

    private void SetPreviewRollLine(IReadOnlyList<int> liveQ, int advLevel, bool isAttack)
    {
        int consume = 1 + Math.Abs(advLevel);
        int visible = Math.Min(consume, liveQ.Count);
        int pickIdx = 0;
        int pickVal = LilyDice.ResolveWildDie(liveQ[0], isAttack);
        for (int i = 1; i < visible; i++)
        {
            int v = LilyDice.ResolveWildDie(liveQ[i], isAttack);
            if (advLevel > 0 ? v > pickVal : v < pickVal)
            {
                pickIdx = i;
                pickVal = v;
            }
        }
        if (consume <= liveQ.Count && pickIdx < _queueButtons.Count)
        {
            // 仅在文字中明确胜出点数，保持已位移槽位的清晰对照
        }

        string kind = isAttack
            ? ResolveUiText("QUEUE_PREVIEW_ROLL_KIND_ATK", "ATK")
            : ResolveUiText("QUEUE_PREVIEW_ROLL_KIND_SAVE", "SAVE");
        string mode = advLevel > 0
            ? ResolveUiText("QUEUE_PREVIEW_ADV_TAG", $"ADV+{advLevel}", ("Level", advLevel))
            : advLevel < 0
                ? ResolveUiText("QUEUE_PREVIEW_DIS_TAG", $"DIS{advLevel}", ("Level", advLevel))
                : ResolveUiText("QUEUE_PREVIEW_FLAT_TAG", "1d20");
        string pickText = consume > liveQ.Count
            ? ResolveUiText("QUEUE_PREVIEW_OVERFLOW", $">queue (+{consume - liveQ.Count})", ("Extra", consume - liveQ.Count))
            : pickVal.ToString();

        SetPreviewText(
            ResolveUiText("QUEUE_PREVIEW_ROLL_LINE", $"{kind} ({mode}) · {consume}d20 → {pickText}",
                ("Kind", kind), ("Mode", mode), ("Count", consume), ("Pick", pickText)) +
            ResolveUiText("QUEUE_PREVIEW_AFTER_NOTE", " (projected after play)"),
            "FFE198");
    }

    private static bool IsSaveSkillCard(LilyCardModel card, out bool isAoE)
    {
        isAoE = card is LilyRpg or LilyStationPutsch or LilyRestInEndlessLight;
        return isAoE || card is LilyBlindShot or LilyExtraction or LilyShoot or LilySleepyPerfume or LilyCureFear or LilyDreamBlend or LilyRequiemInADream;
    }

    private static void SimulateAdvantageDeltas(
        LilyCardModel card,
        Creature? targetEnemy,
        ref int advDeltaSelf,
        ref int advDeltaAllAllies,
        Dictionary<Creature, int> advDeltaByEnemy)
    {
        switch (card)
        {
            case LilyEbonyGatekeeper:
                advDeltaSelf += card.IsUpgraded ? 2 : 1;
                break;
            case LilyAThousandLights:
                advDeltaAllAllies += card.IsUpgraded ? 2 : 1;
                break;
            case LilySmell when targetEnemy != null:
                advDeltaByEnemy[targetEnemy] = advDeltaByEnemy.GetValueOrDefault(targetEnemy) - 1;
                break;
            case LilyEncirclement when targetEnemy != null:
                advDeltaByEnemy[targetEnemy] = advDeltaByEnemy.GetValueOrDefault(targetEnemy) - 1;
                break;
            case LilyPiercingRound when targetEnemy != null:
                advDeltaByEnemy[targetEnemy] = advDeltaByEnemy.GetValueOrDefault(targetEnemy) - 1;
                break;
            case LilyDreamBlend when targetEnemy != null:
                advDeltaByEnemy[targetEnemy] = advDeltaByEnemy.GetValueOrDefault(targetEnemy) - (card.IsUpgraded ? 2 : 1);
                break;
        }
    }

    private void RebuildProjectedIntentSpans(int queueCount, int advDeltaLily, int advDeltaSummons, Dictionary<Creature, int> advDeltaByEnemy)
    {
        _intentSpans.Clear();
        _intentOverflowCount = 0;
        ICombatState? combatState = _player?.Creature.CombatState;
        if (combatState == null || _player == null || queueCount <= 0)
        {
            return;
        }

        int cursor = 0;

        // 1. 友方召唤物 / 幻影在玩家回合结束时先于敌人行动
        Creature? firstEnemy = combatState.Enemies.FirstOrDefault(e => e.IsAlive);
        int allyNum = 0;
        foreach (Creature ally in combatState.Allies)
        {
            if (!ally.IsAlive || ally.IsPlayer || ally.Monster == null)
            {
                continue;
            }
            if (ally.PetOwner != _player)
            {
                continue;
            }
            int allyHits = CountAttackIntentHits(ally);
            if (allyHits <= 0 || firstEnemy == null)
            {
                continue;
            }
            allyNum++;
            Color col = AllyPalette[(allyNum - 1) % AllyPalette.Length];
            int allyAdv = LilyStatService.GetAttackAdvantageLevel(_player, ally, firstEnemy)
                          + advDeltaSummons - advDeltaByEnemy.GetValueOrDefault(firstEnemy);
            int dicePerHit = 1 + Math.Abs(allyAdv);
            AppendIntentSpans(ref cursor, queueCount, allyHits, dicePerHit, col, $"A{allyNum}", ally.Name);
        }

        // 2. 存活且未被眩晕/昏沉、有攻击意图的敌人依次消耗预掷骰
        int enemyNum = 0;
        foreach (Creature enemy in combatState.Enemies)
        {
            if (!enemy.IsAlive || enemy.Monster == null)
            {
                continue;
            }
            enemyNum++;
            int totalHits = CountAttackIntentHits(enemy);
            if (totalHits <= 0)
            {
                continue;
            }
            Color col = EnemyPalette[(enemyNum - 1) % EnemyPalette.Length];
            int advLevel = LilyStatService.GetAttackAdvantageLevel(enemy.Player, enemy, _player.Creature)
                           + advDeltaByEnemy.GetValueOrDefault(enemy) - advDeltaLily;
            int dicePerHit = 1 + Math.Abs(advLevel);
            AppendIntentSpans(ref cursor, queueCount, totalHits, dicePerHit, col, $"E{enemyNum}", enemy.Name);
        }
    }

    private void AppendIntentSpans(ref int cursor, int queueCount, int totalHits, int dicePerHit, Color col, string prefix, string actorName)
    {
        for (int h = 0; h < totalHits; h++)
        {
            int start = cursor;
            int end = cursor + dicePerHit - 1;
            cursor += dicePerHit;
            if (start >= queueCount)
            {
                _intentOverflowCount += dicePerHit;
                continue;
            }
            int clampedEnd = Math.Min(end, queueCount - 1);
            if (end >= queueCount)
            {
                _intentOverflowCount += end - (queueCount - 1);
            }
            string label = totalHits > 1 ? $"{prefix}·{h + 1}" : prefix;
            string tip = ResolveUiText("QUEUE_INTENT_SPAN_TIP", $"{actorName} (projects {dicePerHit} d20)",
                ("Name", actorName), ("Count", dicePerHit));
            _intentSpans.Add(new IntentSpan(start, clampedEnd, col, label, tip));
        }
    }

    private void SetPreviewText(string text, string hexColor)
    {
        if (_previewLabel == null)
        {
            return;
        }
        _previewLabel.Text = text;
        _previewLabel.AddThemeColorOverride("font_color", new Color(hexColor));
    }

    private void GetTrayInnerRect(out float left, out float right, out float top, out float bottom)
    {
        float qPanelW = Math.Max(420f, LilyPreRolledDiceController.QueueSize * QueueDieStep + 42f);
        float panelCenterX = Size.X / 2f;
        left = panelCenterX - qPanelW / 2f + TrayInsetX;
        right = panelCenterX + qPanelW / 2f - TrayInsetX;
        top = TrayInsetY;
        bottom = QueuePanelHeight - TrayInsetY;
    }

    private (float L1, float L2) ComputeIntentSpanBounds(IntentSpan span)
    {
        GetTrayInnerRect(out float trayLeft, out float trayRight, out _, out _);
        float panelCenterX = Size.X / 2f;
        float baseLeft = panelCenterX - (LilyPreRolledDiceController.QueueSize * QueueDieStep) / 2f;
        int leftCol = LilyPreRolledDiceController.QueueSize - 1 - span.EndIdx;
        int rightCol = LilyPreRolledDiceController.QueueSize - 1 - span.StartIdx;
        float l1 = span.EndIdx >= LilyPreRolledDiceController.QueueSize - 1
            ? trayLeft
            : baseLeft + leftCol * QueueDieStep;
        float l2 = span.StartIdx <= 0
            ? trayRight
            : baseLeft + (rightCol + 1) * QueueDieStep;
        return (l1, Math.Max(l1 + 1f, l2));
    }

    private void AdvanceIntentSweep(float dt)
    {
        if (_intentSpans.Count == 0)
        {
            _hasActiveSweep = false;
            RefreshIntentOverlays();
            return;
        }
        _sweepElapsed += dt;
        GetTrayInnerRect(out float trayLeft, out float trayRight, out _, out _);
        float leftmostL1 = float.MaxValue;
        for (int i = 0; i < _intentSpans.Count; i++)
        {
            float l1 = ComputeIntentSpanBounds(_intentSpans[i]).L1;
            if (l1 < leftmostL1)
            {
                leftmostL1 = l1;
            }
        }
        if (leftmostL1 >= float.MaxValue * 0.5f)
        {
            leftmostL1 = trayLeft;
        }
        float sweepStart = leftmostL1 - QueueDieStep;
        float sweepEnd = trayRight + QueueDieStep;
        float sweepRange = Math.Max(1f, sweepEnd - sweepStart);
        _currentSweepX = sweepStart + ((_sweepElapsed * SweepSpeedPxPerSec) % sweepRange);
        _hasActiveSweep = true;
        RefreshIntentOverlays();
    }

    private void RefreshIntentOverlays()
    {
        if (_intentOverlay is IntentOverlayControl bands && GodotObject.IsInstanceValid(bands))
        {
            bands.SyncBands();
        }
        if (_intentSweepOverlay is IntentSweepOverlayControl sweep && GodotObject.IsInstanceValid(sweep))
        {
            sweep.SyncSweep();
        }
        if (_modalIntentOverlay is IntentOverlayControl modalBands && GodotObject.IsInstanceValid(modalBands))
        {
            modalBands.SyncBands();
        }
        if (_modalIntentSweepOverlay is IntentSweepOverlayControl modalSweep && GodotObject.IsInstanceValid(modalSweep))
        {
            modalSweep.SyncSweep();
        }
    }

    private sealed partial class IntentOverlayControl : Control
    {
        private readonly LilyPortentHudControl _owner;
        private readonly List<ColorRect> _bandRects = new();
        private readonly List<ShaderMaterial> _bandMats = new();
        private Shader? _bandShader;

        public IntentOverlayControl(LilyPortentHudControl owner)
        {
            _owner = owner;
        }

        public void SyncBands()
        {
            int count = _owner._intentSpans.Count;
            if (count > 0 && (_bandShader == null || !GodotObject.IsInstanceValid(_bandShader)))
            {
                _bandShader = ResourceLoader.Load<Shader>(IntentBandShaderPath);
            }
            while (_bandRects.Count < count)
            {
                var mat = new ShaderMaterial { Shader = _bandShader };
                mat.SetShaderParameter("alpha_left", 0.70f);
                mat.SetShaderParameter("alpha_right", 0.00f);
                mat.SetShaderParameter("corner_radius_ratio", 0.10f);
                mat.SetShaderParameter("die_step_px", QueueDieStep);
                mat.SetShaderParameter("sweep_peak", 0.10f);
                mat.SetShaderParameter("edge_softness_px", 1.0f);
                var rect = new ColorRect
                {
                    MouseFilter = MouseFilterEnum.Ignore,
                    ShowBehindParent = true,
                    Material = mat,
                    Color = Colors.White,
                    Visible = false
                };
                AddChild(rect);
                _bandRects.Add(rect);
                _bandMats.Add(mat);
            }

            _owner.GetTrayInnerRect(out _, out _, out float trayTop, out float trayBottom);
            float height = Math.Max(1f, trayBottom - trayTop);
            float sweepX = _owner._hasActiveSweep ? _owner._currentSweepX : -10000f;

            for (int i = 0; i < _bandRects.Count; i++)
            {
                if (i >= count)
                {
                    _bandRects[i].Visible = false;
                    continue;
                }
                IntentSpan span = _owner._intentSpans[i];
                (float l1, float l2) = _owner.ComputeIntentSpanBounds(span);
                float width = Math.Max(1f, l2 - l1);
                ColorRect rect = _bandRects[i];
                ShaderMaterial mat = _bandMats[i];
                rect.Position = new Vector2(l1, trayTop);
                rect.Size = new Vector2(width, height);
                rect.Visible = true;
                mat.SetShaderParameter("band_color", span.Color);
                mat.SetShaderParameter("band_left_px", l1);
                mat.SetShaderParameter("band_width_px", width);
                mat.SetShaderParameter("band_height_px", height);
                mat.SetShaderParameter("sweep_x_px", sweepX);
            }
            QueueRedraw();
        }

        public override void _Draw()
        {
            if (_owner._intentSpans.Count == 0 || _owner._intentOverflowCount <= 0)
            {
                return;
            }
            _owner.GetTrayInnerRect(out float trayLeft, out _, out _, out float trayBottom);
            Font font = GetThemeDefaultFont();
            float labelY = trayBottom - 4f;
            DrawString(font, new Vector2(trayLeft - 28f, labelY), $"+{_owner._intentOverflowCount}", HorizontalAlignment.Right, 26f, 11, new Color("FFE198"));
        }
    }

    private sealed partial class IntentSweepOverlayControl : Control
    {
        private readonly LilyPortentHudControl _owner;
        private readonly List<ColorRect> _sweepRects = new();
        private readonly List<ShaderMaterial> _sweepMats = new();
        private Shader? _sweepShader;

        public IntentSweepOverlayControl(LilyPortentHudControl owner)
        {
            _owner = owner;
        }

        public void SyncSweep()
        {
            int count = _owner._hasActiveSweep ? _owner._intentSpans.Count : 0;
            if (count > 0 && (_sweepShader == null || !GodotObject.IsInstanceValid(_sweepShader)))
            {
                _sweepShader = ResourceLoader.Load<Shader>(IntentSweepShaderPath);
            }
            while (_sweepRects.Count < count)
            {
                var mat = new ShaderMaterial { Shader = _sweepShader };
                mat.SetShaderParameter("sweep_color", new Color(1f, 0.97f, 0.92f, 1f));
                mat.SetShaderParameter("corner_radius_ratio", 0.10f);
                mat.SetShaderParameter("edge_softness_px", 1.0f);
                mat.SetShaderParameter("die_step_px", QueueDieStep);
                mat.SetShaderParameter("sweep_peak", 0.10f);
                mat.SetShaderParameter("enabled", true);
                var rect = new ColorRect
                {
                    MouseFilter = MouseFilterEnum.Ignore,
                    Material = mat,
                    Color = Colors.White,
                    Visible = false
                };
                AddChild(rect);
                _sweepRects.Add(rect);
                _sweepMats.Add(mat);
            }

            _owner.GetTrayInnerRect(out _, out _, out float trayTop, out float trayBottom);
            float height = Math.Max(1f, trayBottom - trayTop);
            float sweepX = _owner._hasActiveSweep ? _owner._currentSweepX : -10000f;

            for (int i = 0; i < _sweepRects.Count; i++)
            {
                if (i >= count)
                {
                    _sweepRects[i].Visible = false;
                    continue;
                }
                IntentSpan span = _owner._intentSpans[i];
                (float l1, float l2) = _owner.ComputeIntentSpanBounds(span);
                float width = Math.Max(1f, l2 - l1);
                ColorRect rect = _sweepRects[i];
                ShaderMaterial mat = _sweepMats[i];
                rect.Position = new Vector2(l1, trayTop);
                rect.Size = new Vector2(width, height);
                rect.Visible = true;
                mat.SetShaderParameter("enabled", true);
                mat.SetShaderParameter("band_left_px", l1);
                mat.SetShaderParameter("band_width_px", width);
                mat.SetShaderParameter("band_height_px", height);
                mat.SetShaderParameter("sweep_x_px", sweepX);
            }
        }
    }

    private static string ResolveUiText(string key, string fallback, params (string Name, object Value)[] args)
    {
        try
        {
            LocString loc = new("lily_ui", key);
            if (loc.Exists())
            {
                foreach ((string name, object val) in args)
                {
                    switch (val)
                    {
                        case int iv:
                            loc.Add(name, iv);
                            break;
                        case string sv:
                            loc.Add(name, sv);
                            break;
                        default:
                            loc.Add(name, val?.ToString() ?? string.Empty);
                            break;
                    }
                }
                return loc.GetFormattedText();
            }
        }
        catch
        {
        }
        return fallback;
    }
}
