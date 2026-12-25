using System;
using Godot;
using MegaCrit.Sts2.Core.Commands;

namespace Lily.Visuals;

/// <summary>
/// 预掷骰队列与瓶中预言托盘共用的可拖拽/可点击 d20 骰子控件。
/// 支持悬停备选动画（即使不可交换也可触发）、拖放交换以及卡牌悬停时的预测骰面展示。
/// </summary>
internal sealed partial class LilyPortentDieButton : Control
{
    public const string DragKindTray = "lily_portent_tray";
    public const string DragKindQueue = "lily_dice_queue";

    private static readonly Color Violet = new("9359DD");
    private static readonly Color Gold = new("F1B849");
    private static readonly Color Cyan = new("4FB7DA");
    private static readonly Color Coral = new("E06C84");
    private static readonly Color Ink = new("2D223A");
    private static readonly Color UnknownTint = new("52426E");

    public string DragKind { get; set; } = DragKindQueue;
    public int SlotIndex { get; set; }
    public int DieValue { get; private set; } = 1;
    public Texture2D? Face { get; set; }
    public Texture2D? Orbit { get; set; }

    public bool CanInteract { get; set; }
    public bool IsSelected { get; set; }
    public bool IsNextDie { get; set; }
    public bool IsGateMarked { get; set; }
    public bool IsPreviewRange { get; set; }
    public bool IsPreviewWinner { get; set; }
    public bool IsQueueManipPreview { get; set; }
    public bool IsDropHovered { get; set; }

    // 悬停/瞄准卡牌时的预测骰面覆盖（不会修改真实队列值）
    public bool HasProjectedOverride { get; private set; }
    public bool IsProjectedUnknown { get; private set; }
    public bool IsProjectedSwapped { get; private set; }
    private Texture2D? _projectedFace;
    private int _projectedValue = 1;

    public event Action<LilyPortentDieButton>? Clicked;
    public event Action<string, int, string, int>? SwapRequested;

    private bool _hovered;
    private float _elapsed;
    private float _hoverLerp;

    public LilyPortentDieButton()
    {
        FocusMode = FocusModeEnum.None;
        MouseFilter = MouseFilterEnum.Stop;
        MouseEntered += () =>
        {
            _hovered = true;
            MouseDefaultCursorShape = CanInteract ? CursorShape.PointingHand : CursorShape.Arrow;
            SfxCmd.Play("event:/sfx/ui/clicks/ui_hover", CanInteract ? 0.45f : 0.25f);
            SetProcess(true);
            QueueRedraw();
        };
        MouseExited += () =>
        {
            _hovered = false;
            IsDropHovered = false;
            SetProcess(true);
            QueueRedraw();
        };
    }

    public void SetDieValue(int value, Texture2D? faceTexture)
    {
        DieValue = Math.Clamp(value, 0, 20);
        Face = faceTexture;
        QueueRedraw();
    }

    public void SetProjectedDisplay(int? value, Texture2D? faceTexture, bool isUnknown, bool isSwapped)
    {
        HasProjectedOverride = true;
        IsProjectedUnknown = isUnknown;
        IsProjectedSwapped = isSwapped;
        _projectedValue = value.HasValue ? Math.Clamp(value.Value, 0, 20) : 1;
        _projectedFace = faceTexture;
        QueueRedraw();
    }

    public void ClearProjectedDisplay()
    {
        if (!HasProjectedOverride && !IsProjectedUnknown && !IsProjectedSwapped)
        {
            return;
        }
        HasProjectedOverride = false;
        IsProjectedUnknown = false;
        IsProjectedSwapped = false;
        _projectedFace = null;
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _elapsed += dt;

        float targetHover = _hovered ? 1f : 0f;
        float speed = _hovered ? 12f : 9f;
        _hoverLerp = Mathf.MoveToward(_hoverLerp, targetHover, dt * speed);

        if (!_hovered && _hoverLerp <= 0.001f && !IsSelected && !IsPreviewWinner && !IsDropHovered && !IsProjectedSwapped && !IsGateMarked)
        {
            _hoverLerp = 0f;
            SetProcess(false);
        }
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left && CanInteract)
        {
            Clicked?.Invoke(this);
            AcceptEvent();
        }
    }

    public override Variant _GetDragData(Vector2 atPosition)
    {
        if (!CanInteract)
        {
            return default;
        }
        var preview = new Control { CustomMinimumSize = Size, Size = Size, MouseFilter = MouseFilterEnum.Ignore };
        if (Face != null)
        {
            var tex = new TextureRect
            {
                Texture = Face,
                Size = Size * 1.08f,
                Position = -Size * 0.54f,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                Modulate = new Color(1f, 1f, 1f, 0.88f),
                MouseFilter = MouseFilterEnum.Ignore
            };
            preview.AddChild(tex);
        }
        SetDragPreview(preview);

        return new Godot.Collections.Dictionary
        {
            { "kind", DragKind },
            { "index", SlotIndex },
            { "value", DieValue }
        };
    }

    public override bool _CanDropData(Vector2 atPosition, Variant data)
    {
        if (!CanInteract || data.VariantType != Variant.Type.Dictionary)
        {
            IsDropHovered = false;
            return false;
        }
        var dict = data.AsGodotDictionary();
        if (!dict.ContainsKey("kind") || !dict.ContainsKey("index"))
        {
            return false;
        }
        string sourceKind = dict["kind"].AsString();
        bool allowed = sourceKind != DragKind &&
                       (sourceKind == DragKindTray || sourceKind == DragKindQueue);
        if (allowed != IsDropHovered)
        {
            IsDropHovered = allowed;
            SetProcess(true);
            QueueRedraw();
        }
        return allowed;
    }

    public override void _DropData(Vector2 atPosition, Variant data)
    {
        IsDropHovered = false;
        if (!CanInteract || data.VariantType != Variant.Type.Dictionary)
        {
            return;
        }
        var dict = data.AsGodotDictionary();
        string sourceKind = dict["kind"].AsString();
        int sourceIndex = dict["index"].AsInt32();
        SwapRequested?.Invoke(sourceKind, sourceIndex, DragKind, SlotIndex);
        QueueRedraw();
    }

    public override void _Draw()
    {
        Vector2 center = Size / 2f;
        Vector2 unit = Size / 100f;
        float pulse = MathF.Sin(_elapsed * 4.2f);
        float hoverEase = 1f - MathF.Pow(1f - _hoverLerp, 3f);

        Color ringColor = Colors.Transparent;
        float ringAlpha = 0f;

        if (IsDropHovered || IsSelected)
        {
            ringColor = Gold;
            ringAlpha = 0.95f;
        }
        else if (IsPreviewWinner)
        {
            ringColor = Gold;
            ringAlpha = 0.95f;
        }
        else if (IsProjectedSwapped)
        {
            ringColor = Coral;
            ringAlpha = 0.92f;
        }
        else if (IsPreviewRange)
        {
            ringColor = Cyan;
            ringAlpha = 0.78f;
        }
        else if (IsQueueManipPreview)
        {
            ringColor = Coral;
            ringAlpha = 0.80f;
        }
        else if (hoverEase > 0.01f)
        {
            ringColor = CanInteract ? Violet : Cyan;
            ringAlpha = 0.85f * hoverEase;
        }
        else if (IsGateMarked)
        {
            ringColor = new Color("FF7256");
            ringAlpha = 0.82f + 0.14f * pulse;
        }
        else if (IsNextDie)
        {
            ringColor = Gold;
            ringAlpha = 0.55f;
        }

        DrawSetTransform(center, 0, unit);
        if (IsGateMarked)
        {
            Color gateGlow = new("FF7256");
            DrawCircle(Vector2.Zero, 54f, new Color(gateGlow, 0.24f + 0.08f * pulse), true, -1, true);
        }
        if (ringAlpha > 0f)
        {
            DrawCircle(Vector2.Zero, 52f + hoverEase * 3f, new Color(ringColor, ringAlpha * 0.22f), true, -1, true);
            DrawCircle(Vector2.Zero, 50f + hoverEase * 2f, new Color(ringColor, ringAlpha), false, IsPreviewWinner || IsSelected || IsProjectedSwapped || IsGateMarked ? 4.2f : 2.8f, true);
        }

        if (Orbit != null && (IsSelected || IsPreviewWinner || IsDropHovered))
        {
            DrawSetTransform(center, _elapsed * 0.65f, unit);
            DrawTextureRect(Orbit, new Rect2(-55, -55, 110, 110), false, new Color(Gold, 0.85f));
        }

        float scale = 1f;
        float lift = 0f;
        float rot = 0f;
        if (IsPreviewWinner || IsSelected || IsDropHovered)
        {
            scale = 1.09f + pulse * 0.025f;
            lift = 6f;
        }
        else if (IsProjectedSwapped || IsPreviewRange || IsQueueManipPreview)
        {
            scale = 1.04f;
            lift = 3.5f;
        }

        // 悬停备选动画（叠加在任意状态上：轻抬、放大与轻微呼吸倾角）
        if (hoverEase > 0.001f)
        {
            scale += 0.09f * hoverEase;
            lift += 6f * hoverEase;
            rot = MathF.Sin(_elapsed * 5.2f) * 0.055f * hoverEase;
        }

        bool drawUnknown = HasProjectedOverride && IsProjectedUnknown;
        Texture2D? drawFace = HasProjectedOverride ? _projectedFace : Face;
        int drawVal = HasProjectedOverride ? _projectedValue : DieValue;

        if (drawUnknown)
        {
            DrawSetTransform(center, 0, unit);
            DrawCircle(Vector2.Zero, 41f, new Color(Ink, 0.30f), true, -1, true);
            DrawSetTransform(center - Vector2.Down * lift * unit.Y, rot, unit * scale);
            DrawCircle(Vector2.Zero, 40f, new Color(UnknownTint, 0.88f), true, -1, true);
            DrawCircle(Vector2.Zero, 39f, new Color(Cyan, 0.72f), false, 2.6f, true);
            Font font = GetThemeDefaultFont();
            DrawString(font, new Vector2(-46, 15), "?", HorizontalAlignment.Center, 92, 42, new Color("EFE8FF"));
        }
        else if (drawFace != null)
        {
            DrawSetTransform(center, 0, unit);
            DrawTextureRect(drawFace, new Rect2(-46, -42, 92, 92), false, new Color(Ink, 0.25f));
            DrawSetTransform(center - Vector2.Down * lift * unit.Y, rot, unit * scale);
            DrawTextureRect(drawFace, new Rect2(-48, -48, 96, 96), false, HasProjectedOverride ? new Color(1f, 0.96f, 0.88f) : Colors.White);
        }
        else
        {
            string number = drawVal.ToString();
            Font font = GetThemeDefaultFont();
            DrawSetTransform(center - Vector2.Down * lift * unit.Y, rot, unit * scale);
            DrawCircle(Vector2.Zero, 40, Ink, true, -1, true);
            DrawString(font, new Vector2(-46, 13), number, HorizontalAlignment.Center, 92, 38, Colors.White);
        }

        if (IsNextDie)
        {
            // 最右侧「下一掷」微型金三角标
            DrawSetTransform(center, 0, unit);
            Vector2[] tri = [new(0, -56), new(-9, -68), new(9, -68)];
            DrawColoredPolygon(tri, new Color(Gold, 0.95f));
        }
        if (IsGateMarked)
        {
            // 心之门标记：骰底小型赤金菱形徽记
            DrawSetTransform(center, 0, unit);
            Vector2[] diamond = [new(0, 44), new(8, 53), new(0, 62), new(-8, 53)];
            DrawColoredPolygon(diamond, new Color("FF7256"));
            Vector2[] inner = [new(0, 48), new(4.2f, 53), new(0, 58), new(-4.2f, 53)];
            DrawColoredPolygon(inner, new Color("FFE5A8"));
        }
    }
}
