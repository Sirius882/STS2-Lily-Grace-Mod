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
using MegaCrit.Sts2.Core.Nodes.Vfx.Cards;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;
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
    private const float QueueDieSize = 54f;
    private const float QueueDieStep = 60f;
    private const float TrayDieSize = 50f;
    private const float TrayDieStep = 60f;
    private const float QueuePanelHeight = 108f;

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
    private Label? _previewLabel;
    private Label? _waitingLabel;
    private Label? _trayLabel;
    private Texture2D? _orbit;

    private bool _isDraggingWindow;
    private Vector2 _dragStartMouseGlobal;
    private Vector2 _dragStartOffset;

    private int? _selectedTrayIndex;
    private int? _selectedQueueIndex;
    private bool _refreshQueued;
    private double _pollAccum;
    private string _lastWorldSig = string.Empty;

    private readonly record struct IntentSpan(int StartIdx, int EndIdx, Color Color, string Label, string Tooltip);
    private readonly record struct ProjectedDie(int? Value, bool Unknown, bool Swapped);

    public void Initialize(Player player)
    {
        _player = player;
        EnsureBuilt();
        ApplySavedOffset();
        Refresh();
    }

    public override void _EnterTree()
    {
        base._EnterTree();
        LilyPreRolledDiceController.GlobalQueueStateChanged += OnStateChanged;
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
        LilyBottledPortentPower.GlobalPortentStateChanged -= OnStateChanged;
        LeadWeighted20SidedDie.TargetingStateChanged -= OnStateChanged;
        CombatManager.Instance.TurnStarted -= OnTurnChanged;
        CombatManager.Instance.CombatEnded -= OnCombatEnded;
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

    private void OnTurnChanged(CombatState _) => OnStateChanged();
    private void OnCombatEnded(MegaCrit.Sts2.Core.Rooms.CombatRoom _) => OnStateChanged();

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

        _waitingLabel = MakeLabel("WaitingLabel", "spectral_bold", FontType.Bold);
        _waitingLabel.AddThemeFontSizeOverride("font_size", 15);
        _waitingLabel.AddThemeColorOverride("font_color", new Color("4D3B68E6"));
        var waitingBg = new StyleBoxFlat
        {
            BgColor = new Color("F9F6FFEB"),
            CornerRadiusTopLeft = 8,
            CornerRadiusTopRight = 8,
            CornerRadiusBottomLeft = 8,
            CornerRadiusBottomRight = 8,
            ContentMarginLeft = 14,
            ContentMarginRight = 14,
            ContentMarginTop = 3,
            ContentMarginBottom = 3
        };
        _waitingLabel.AddThemeStyleboxOverride("normal", waitingBg);

        _intentOverlay = new IntentOverlayControl(this)
        {
            Name = "IntentOverlay",
            MouseFilter = MouseFilterEnum.Ignore
        };
        AddChild(_intentOverlay);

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
        if (!Visible || _player == null)
        {
            return;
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
            _selectedTrayIndex = null;
            _selectedQueueIndex = null;
            _lastLiveQueueValues.Clear();
            _lastLiveQueueLocalCenters.Clear();
            _lastLiveQueueRound = -1;
            Hide();
            return;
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

        _waitingLabel!.Size = new Vector2(210f, 28f);
        _waitingLabel.Position = new Vector2(panelCenterX - 105f, 40f);
        _waitingLabel.Text = ResolveUiText("QUEUE_WAITING_ROUND", "Rolling next round…");
        if (qCount == 0 && !queueCleared)
        {
            _waitingLabel.Modulate = Colors.White;
            _waitingLabel.Visible = true;
        }
        else if (queueCleared)
        {
            _waitingLabel.Modulate = new Color(1f, 1f, 1f, 0f);
            _waitingLabel.Visible = true;
            Tween wtw = _waitingLabel.CreateTween();
            wtw.TweenInterval(0.60f);
            wtw.TweenProperty(_waitingLabel, "modulate:a", 1f, 0.25f);
        }
        else
        {
            _waitingLabel.Visible = false;
        }

        bool leadTargeting = LeadWeighted20SidedDie.ActiveTargetingRelic != null &&
                             ReferenceEquals(LeadWeighted20SidedDie.ActiveTargetingRelic.Owner, _player);
        EnsureButtonCount(_queueButtons, qCount, LilyPortentDieButton.DragKindQueue);
        for (int i = 0; i < qCount; i++)
        {
            int val = queueCtrl.Queue[i];
            bool gateMarked = queueCtrl.IsGateMarkedAt(i);
            LilyPortentDieButton btn = _queueButtons[i];
            btn.SlotIndex = i;
            btn.SetDieValue(val, GetFace(val));
            btn.ClearProjectedDisplay();
            btn.CanInteract = canSwapPortent || (leadTargeting && val != LilyDice.WildZeroDie);
            btn.IsNextDie = i == 0;
            btn.IsGateMarked = gateMarked;
            if (gateMarked)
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
            btn.TooltipText = baseTip;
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

        if (freshRoundEntered && _queueButtons.Count > 0)
        {
            PlayNewDiceEnterAnimation(_queueButtons);
        }

        _intentOverlay!.Position = Vector2.Zero;
        _intentOverlay.Size = new Vector2(Size.X, QueuePanelHeight);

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

    private void EnsureButtonCount(List<LilyPortentDieButton> list, int count, string dragKind)
    {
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
            btn.SwapRequested += OnSwapRequested;
            list.Add(btn);
            AddChild(btn);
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
            btn.ClearProjectedDisplay();
            btn.QueueRedraw();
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
            _intentOverlay?.QueueRedraw();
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
                    _queueButtons[i].IsQueueManipPreview = true;
                    _queueButtons[i].QueueRedraw();
                }
            }
            SetPreviewText(ResolveUiText("LEAD_DIE_TARGETING_HINT", "Lead-weighted Die: Click any die to adjust ±3 (Right-click to cancel)"), "FFE198");
            RebuildProjectedIntentSpans(qCount, 0, 0, advDeltaByEnemy);
            _intentOverlay?.QueueRedraw();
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
        _intentOverlay?.QueueRedraw();

        if (!hasProjection && _queueButtons.Count > 0 && _previewLabel.Text.Length == 0)
        {
            // 未悬停任何影响队列的卡牌：全部恢复原始骰面
            for (int i = 0; i < _queueButtons.Count; i++)
            {
                _queueButtons[i].ClearProjectedDisplay();
            }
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
            _queueButtons[i].QueueRedraw();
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

    private sealed partial class IntentOverlayControl : Control
    {
        private readonly LilyPortentHudControl _owner;

        public IntentOverlayControl(LilyPortentHudControl owner)
        {
            _owner = owner;
        }

        public override void _Draw()
        {
            if (_owner._intentSpans.Count == 0)
            {
                return;
            }
            float panelCenterX = _owner.Size.X / 2f;
            float baseLeft = panelCenterX - (LilyPreRolledDiceController.QueueSize * QueueDieStep) / 2f;
            Font font = GetThemeDefaultFont();
            const float barY = 80f;
            foreach (IntentSpan span in _owner._intentSpans)
            {
                int leftCol = LilyPreRolledDiceController.QueueSize - 1 - span.EndIdx;
                int rightCol = LilyPreRolledDiceController.QueueSize - 1 - span.StartIdx;
                float x1 = baseLeft + leftCol * QueueDieStep + 4f;
                float x2 = baseLeft + (rightCol + 1) * QueueDieStep - 4f;
                Rect2 bar = new(x1, barY, Math.Max(14f, x2 - x1), 13f);
                DrawRect(bar, new Color(span.Color, 0.90f), true);
                DrawRect(bar, new Color("1D1528AA"), false, 1f);
                DrawString(font, new Vector2(x1, barY + 10.5f), span.Label, HorizontalAlignment.Center, bar.Size.X, 10, new Color("1D1528"));
            }
            if (_owner._intentOverflowCount > 0)
            {
                DrawString(font, new Vector2(baseLeft - 28f, barY + 11f), $"+{_owner._intentOverflowCount}", HorizontalAlignment.Right, 26f, 11, new Color("FFE198"));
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
