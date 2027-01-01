using System;
using System.Text.Json;
using Godot;
using MegaCrit.Sts2.Core.Commands;

namespace Lily.Visuals;

/// <summary>
/// 共享加载并缓存 Blender 渲染的无缝循环旋转 d20 序列帧（供未知补骰占位与等待下一轮掷骰复用）。
/// </summary>
internal static class LilyPortentSpinFrames
{
    private const string SheetPath = "res://lily/images/ui/combat/portent/d20_spin_sheet.png";
    private const string MetaPath = "res://lily/images/ui/combat/portent/d20_spin_meta.json";

    private static Texture2D? _sheet;
    private static AtlasTexture[]? _frames;
    private static int _frameCount = 48;
    private static float _fps = 28f;
    private static bool _loadAttempted;

    public static bool EnsureLoaded()
    {
        if (_frames != null && _sheet != null && GodotObject.IsInstanceValid(_sheet))
        {
            return _frames.Length > 0;
        }
        if (_loadAttempted && (_sheet == null || !GodotObject.IsInstanceValid(_sheet)))
        {
            _loadAttempted = false;
        }
        if (_loadAttempted)
        {
            return _frames != null && _frames.Length > 0;
        }
        _loadAttempted = true;

        int cols = 8;
        int cellW = 192;
        int cellH = 192;
        _frameCount = 48;
        _fps = 28f;

        try
        {
            if (Godot.FileAccess.FileExists(MetaPath))
            {
                using Godot.FileAccess fa = Godot.FileAccess.Open(MetaPath, Godot.FileAccess.ModeFlags.Read);
                string json = fa.GetAsText();
                using JsonDocument doc = JsonDocument.Parse(json);
                JsonElement root = doc.RootElement;
                if (root.TryGetProperty("frame_count", out JsonElement fc)) _frameCount = Math.Max(1, fc.GetInt32());
                if (root.TryGetProperty("cols", out JsonElement c)) cols = Math.Max(1, c.GetInt32());
                if (root.TryGetProperty("cell_width", out JsonElement cw)) cellW = Math.Max(1, cw.GetInt32());
                if (root.TryGetProperty("cell_height", out JsonElement ch)) cellH = Math.Max(1, ch.GetInt32());
                if (root.TryGetProperty("fps", out JsonElement f)) _fps = Math.Max(1f, (float)f.GetDouble());
            }
        }
        catch
        {
            // Keep verified default metadata if JSON reading fails at runtime.
        }

        _sheet = ResourceLoader.Load<Texture2D>(SheetPath);
        if (_sheet == null)
        {
            _frames = null;
            return false;
        }

        _frames = new AtlasTexture[_frameCount];
        for (int i = 0; i < _frameCount; i++)
        {
            int col = i % cols;
            int row = i / cols;
            _frames[i] = new AtlasTexture
            {
                Atlas = _sheet,
                Region = new Rect2(col * cellW, row * cellH, cellW, cellH),
                FilterClip = true
            };
        }
        return true;
    }

    public static Texture2D? GetFrame(float elapsedSeconds)
    {
        if (!EnsureLoaded() || _frames == null || _frames.Length == 0)
        {
            return null;
        }
        float raw = elapsedSeconds * _fps;
        int idx = ((int)MathF.Floor(raw) % _frames.Length + _frames.Length) % _frames.Length;
        return _frames[idx];
    }
}

/// <summary>
/// 预掷骰队列与瓶中预言托盘共用的可拖拽/可点击 d20 骰子控件。
/// 支持悬停备选动画（即使不可交换也可触发）、拖放交换以及卡牌悬停时的预测骰面展示。
/// </summary>
internal sealed partial class LilyPortentDieButton : Control
{
    public const string DragKindTray = "lily_portent_tray";
    public const string DragKindQueue = "lily_dice_queue";

    public enum RewriteVisualState
    {
        None = 0,
        ToOne = 1,
        ToTwenty = 2
    }

    private const float GlowUvPadding = 0.26f;
    private const float ShatterUvPadding = 0.14f;
    private const string GlowShaderPath = "res://lily/shaders/portent_die_glow.gdshader";
    private const string ShatterShaderPath = "res://lily/shaders/portent_die_shatter.gdshader";
    private const string RewriteShaderPath = "res://lily/shaders/portent_die_rewrite.gdshader";
    private const string GardenShaderPath = "res://lily/shaders/portent_garden_shimmer.gdshader";

    private static readonly Color Violet = new("9359DD");
    private static readonly Color Gold = new("F1B849");
    private static readonly Color RadiantGold = new("FFD45E");
    private static readonly Color RadiantIvory = new("FFF6D2");
    private static readonly Color CrimsonPlum = new("D94A86");
    private static readonly Color RoseHighlight = new("FFC2DE");
    private static readonly Color GardenHighGlow = new("7AD998");
    private static readonly Color GardenLowGlow = new("64BFA0");
    private static readonly Color GardenHighSheen = new("FFF2A6");
    private static readonly Color GardenLowSheen = new("D6C9F7");
    private static readonly Color Cyan = new("4FB7DA");
    private static readonly Color Coral = new("E06C84");
    private static readonly Color Ink = new("2D223A");
    private static readonly Color UnknownTint = new("52426E");

    private static Shader? _glowShader;
    private static Shader? _shatterShader;
    private static Shader? _rewriteShader;
    private static Shader? _gardenShader;

    public string DragKind { get; set; } = DragKindQueue;
    public int SlotIndex { get; set; }
    public int DieValue { get; private set; } = 1;
    public Texture2D? Face { get; set; }
    public Texture2D? Orbit { get; set; }
    public Texture2D? InvertTargetFace { get; set; }
    public bool CanPreviewInvertOnHover { get; set; }

    // 祈愿选项 A（全队列改写）视觉状态与双角悬停预览
    public RewriteVisualState RewriteState { get; set; }
    public bool ShowRewriteHoverChoices { get; set; }
    public Texture2D? RewriteOneFace { get; set; }
    public Texture2D? RewriteTwentyFace { get; set; }

    // 心中的花园：>=16 与 <=4 骰子的轻量植物露光提示
    public bool IsGardenHigh { get; set; }
    public bool IsGardenLow { get; set; }
    public bool IsGardenEnforced { get; set; }

    public bool CanInteract { get; set; }
    public bool SuppressNativeDrag { get; set; }
    public bool IsSelected { get; set; }
    public bool IsDiscardSelected { get; set; }
    public bool IsPickedInvert { get; set; }
    public bool IsDropTargetHighlight { get; set; }
    public bool IsLeadTargetHighlight { get; set; }
    public bool IsIneligibleDimmed { get; set; }
    public bool IsGrabbed { get; set; }
    public bool IsNextDie { get; set; }
    public bool IsGateMarked { get; set; }
    public bool IsPreviewRange { get; set; }
    public bool IsPreviewWinner { get; set; }
    public bool IsQueueManipPreview { get; set; }
    public bool IsDropHovered { get; set; }
    public float DragScaleBoost { get; set; }
    public float DragRotation { get; set; }

    // 悬停/瞄准卡牌时的预测骰面覆盖（不会修改真实队列值）
    public bool HasProjectedOverride { get; private set; }
    public bool IsProjectedUnknown { get; private set; }
    public bool IsProjectedSwapped { get; private set; }
    private Texture2D? _projectedFace;
    private int _projectedValue = 1;

    private TextureRect? _glowRect;
    private ShaderMaterial? _glowMat;
    private TextureRect? _shatterRect;
    private ShaderMaterial? _shatterMat;
    private TextureRect? _invertBadgeRect;
    private ShaderMaterial? _invertBadgeMat;
    private TextureRect? _rewriteOneBadgeRect;
    private ShaderMaterial? _rewriteOneBadgeMat;
    private TextureRect? _rewriteTwentyBadgeRect;
    private ShaderMaterial? _rewriteTwentyBadgeMat;
    private TextureRect? _gardenShimmerRect;
    private ShaderMaterial? _gardenShimmerMat;
    private TextureRect? _rewriteBurstRect;
    private ShaderMaterial? _rewriteBurstMat;
    private TextureRect? _spinRect;

    public event Action<LilyPortentDieButton>? Clicked;
    public event Action<LilyPortentDieButton, InputEventMouseButton>? OverlayMouseButton;
    public event Action<string, int, string, int>? SwapRequested;

    private bool _hovered;
    private float _elapsed;
    private float _hoverLerp;
    private float _shakeTimer;
    private float _shakeOffsetX;
    private float _settlePulseTimer;
    private float _rewriteBurstDelay;
    private float _rewriteBurstTimer;
    private float _rewriteBurstDuration = 0.56f;
    private int _rewriteBurstMode;
    private Color _rewriteBurstPrimary = RadiantGold;
    private Color _rewriteBurstSecondary = RadiantIvory;
    private const float ShakeDuration = 0.28f;
    private const float SettlePulseDuration = 0.22f;

    public LilyPortentDieButton()
    {
        FocusMode = FocusModeEnum.None;
        MouseFilter = MouseFilterEnum.Stop;
        ClipContents = false;
        EnsureShaderChildren();
        Resized += SyncShaderOverlays;
        MouseEntered += () =>
        {
            _hovered = true;
            MouseDefaultCursorShape = CanInteract ? CursorShape.PointingHand : CursorShape.Arrow;
            SfxCmd.Play("event:/sfx/ui/clicks/ui_hover", CanInteract ? 0.45f : 0.25f);
            SetProcess(true);
            SyncShaderOverlays();
            QueueRedraw();
        };
        MouseExited += () =>
        {
            _hovered = false;
            IsDropHovered = false;
            SetProcess(true);
            SyncShaderOverlays();
            QueueRedraw();
        };
    }

    private void EnsureShaderChildren()
    {
        if (_glowRect != null)
        {
            return;
        }
        if (_glowShader == null || !GodotObject.IsInstanceValid(_glowShader))
        {
            _glowShader = ResourceLoader.Load<Shader>(GlowShaderPath);
        }
        if (_shatterShader == null || !GodotObject.IsInstanceValid(_shatterShader))
        {
            _shatterShader = ResourceLoader.Load<Shader>(ShatterShaderPath);
        }
        if (_rewriteShader == null || !GodotObject.IsInstanceValid(_rewriteShader))
        {
            _rewriteShader = ResourceLoader.Load<Shader>(RewriteShaderPath);
        }
        if (_gardenShader == null || !GodotObject.IsInstanceValid(_gardenShader))
        {
            _gardenShader = ResourceLoader.Load<Shader>(GardenShaderPath);
        }

        _glowMat = new ShaderMaterial { Shader = _glowShader };
        _glowMat.SetShaderParameter("uv_padding", GlowUvPadding);
        _glowMat.SetShaderParameter("draw_source", false);
        _glowMat.SetShaderParameter("saturation_scale", 0.6667f);
        _glowMat.SetShaderParameter("breath_min", 0.70f);
        _glowMat.SetShaderParameter("breath_max", 1.00f);
        _glowMat.SetShaderParameter("breath_speed", 2.4f);
        _glowMat.SetShaderParameter("flow_speed", 0.45f);
        _glowRect = new TextureRect
        {
            Name = "GlowOverlay",
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = MouseFilterEnum.Ignore,
            ShowBehindParent = true,
            Material = _glowMat,
            Visible = false
        };
        AddChild(_glowRect);

        _shatterMat = new ShaderMaterial { Shader = _shatterShader };
        _shatterMat.SetShaderParameter("uv_padding", ShatterUvPadding);
        _shatterMat.SetShaderParameter("shatter_amount", 0.62f);
        _shatterMat.SetShaderParameter("seam_color", new Color(0.92f, 0.30f, 0.30f, 1f));
        _shatterMat.SetShaderParameter("crack_bg_color", new Color(0.16f, 0.04f, 0.07f, 0f));
        _shatterMat.SetShaderParameter("seam_width", 0.015f);
        _shatterMat.SetShaderParameter("max_spread", 0.062f);
        _shatterMat.SetShaderParameter("max_rotation", 0.115f);
        _shatterRect = new TextureRect
        {
            Name = "ShatterOverlay",
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = MouseFilterEnum.Ignore,
            Material = _shatterMat,
            Visible = false
        };
        AddChild(_shatterRect);

        _invertBadgeMat = new ShaderMaterial { Shader = _glowShader };
        _invertBadgeMat.SetShaderParameter("uv_padding", GlowUvPadding);
        _invertBadgeMat.SetShaderParameter("draw_source", true);
        _invertBadgeMat.SetShaderParameter("rainbow_flow", 1.0f);
        _invertBadgeMat.SetShaderParameter("saturation_scale", 0.6667f);
        _invertBadgeMat.SetShaderParameter("glow_size", 0.32f);
        _invertBadgeMat.SetShaderParameter("glow_intensity", 1.55f);
        _invertBadgeMat.SetShaderParameter("breath_min", 0.70f);
        _invertBadgeMat.SetShaderParameter("breath_max", 1.00f);
        _invertBadgeMat.SetShaderParameter("breath_speed", 2.4f);
        _invertBadgeMat.SetShaderParameter("flow_speed", 0.45f);
        _invertBadgeRect = new TextureRect
        {
            Name = "InvertTargetBadge",
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = MouseFilterEnum.Ignore,
            ZIndex = 2,
            Material = _invertBadgeMat,
            Visible = false
        };
        AddChild(_invertBadgeRect);

        _rewriteOneBadgeMat = new ShaderMaterial { Shader = _glowShader };
        _rewriteOneBadgeMat.SetShaderParameter("uv_padding", GlowUvPadding);
        _rewriteOneBadgeMat.SetShaderParameter("draw_source", true);
        _rewriteOneBadgeMat.SetShaderParameter("rainbow_flow", 0.0f);
        _rewriteOneBadgeMat.SetShaderParameter("glow_color", CrimsonPlum);
        _rewriteOneBadgeMat.SetShaderParameter("saturation_scale", 0.85f);
        _rewriteOneBadgeMat.SetShaderParameter("glow_size", 0.30f);
        _rewriteOneBadgeMat.SetShaderParameter("glow_intensity", 1.50f);
        _rewriteOneBadgeMat.SetShaderParameter("breath_min", 0.80f);
        _rewriteOneBadgeMat.SetShaderParameter("breath_max", 1.00f);
        _rewriteOneBadgeRect = new TextureRect
        {
            Name = "RewriteOneBadge",
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = MouseFilterEnum.Ignore,
            ZIndex = 3,
            Material = _rewriteOneBadgeMat,
            Visible = false
        };
        AddChild(_rewriteOneBadgeRect);

        _rewriteTwentyBadgeMat = new ShaderMaterial { Shader = _glowShader };
        _rewriteTwentyBadgeMat.SetShaderParameter("uv_padding", GlowUvPadding);
        _rewriteTwentyBadgeMat.SetShaderParameter("draw_source", true);
        _rewriteTwentyBadgeMat.SetShaderParameter("rainbow_flow", 0.0f);
        _rewriteTwentyBadgeMat.SetShaderParameter("glow_color", RadiantGold);
        _rewriteTwentyBadgeMat.SetShaderParameter("saturation_scale", 0.90f);
        _rewriteTwentyBadgeMat.SetShaderParameter("glow_size", 0.30f);
        _rewriteTwentyBadgeMat.SetShaderParameter("glow_intensity", 1.55f);
        _rewriteTwentyBadgeMat.SetShaderParameter("breath_min", 0.80f);
        _rewriteTwentyBadgeMat.SetShaderParameter("breath_max", 1.00f);
        _rewriteTwentyBadgeRect = new TextureRect
        {
            Name = "RewriteTwentyBadge",
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = MouseFilterEnum.Ignore,
            ZIndex = 3,
            Material = _rewriteTwentyBadgeMat,
            Visible = false
        };
        AddChild(_rewriteTwentyBadgeRect);

        _gardenShimmerMat = new ShaderMaterial { Shader = _gardenShader };
        _gardenShimmerMat.SetShaderParameter("intensity", 0.45f);
        _gardenShimmerMat.SetShaderParameter("cycle_speed", 0.42f);
        _gardenShimmerRect = new TextureRect
        {
            Name = "GardenShimmerOverlay",
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = MouseFilterEnum.Ignore,
            ZIndex = 1,
            Material = _gardenShimmerMat,
            Visible = false
        };
        AddChild(_gardenShimmerRect);

        _rewriteBurstMat = new ShaderMaterial { Shader = _rewriteShader };
        _rewriteBurstMat.SetShaderParameter("uv_padding", GlowUvPadding);
        _rewriteBurstMat.SetShaderParameter("progress", 0.0f);
        _rewriteBurstRect = new TextureRect
        {
            Name = "RewriteBurstOverlay",
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = MouseFilterEnum.Ignore,
            ZIndex = 4,
            Material = _rewriteBurstMat,
            Visible = false
        };
        AddChild(_rewriteBurstRect);

        _spinRect = new TextureRect
        {
            Name = "SpinPlaceholder",
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = MouseFilterEnum.Ignore,
            Visible = false
        };
        AddChild(_spinRect);
    }

    public void RefreshOverlays()
    {
        SyncShaderOverlays();
        QueueRedraw();
    }

    public void SetDieValue(int value, Texture2D? faceTexture)
    {
        DieValue = Math.Clamp(value, 0, 20);
        Face = faceTexture;
        SyncShaderOverlays();
        QueueRedraw();
    }

    public void SetProjectedDisplay(int? value, Texture2D? faceTexture, bool isUnknown, bool isSwapped)
    {
        HasProjectedOverride = true;
        IsProjectedUnknown = isUnknown;
        IsProjectedSwapped = isSwapped;
        _projectedValue = value.HasValue ? Math.Clamp(value.Value, 0, 20) : 1;
        _projectedFace = faceTexture;
        if (isUnknown)
        {
            SetProcess(true);
        }
        SyncShaderOverlays();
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
        SyncShaderOverlays();
        QueueRedraw();
    }

    public void StartShake()
    {
        _shakeTimer = ShakeDuration;
        SfxCmd.Play("event:/sfx/ui/clicks/ui_click", 0.35f);
        SetProcess(true);
        SyncShaderOverlays();
        QueueRedraw();
    }

    public void PlaySettlePulse()
    {
        _settlePulseTimer = SettlePulseDuration;
        SetProcess(true);
        SyncShaderOverlays();
        QueueRedraw();
    }

    /// <summary>
    /// 播放命运改写爆发动画：mode 0 = 辉金 20，1 = 绛紫/绯红 1，2 = 珠光紫涟漪。
    /// </summary>
    public void PlayRewriteBurst(int mode, float delaySeconds = 0f, float duration = 0.56f)
    {
        _rewriteBurstMode = Math.Clamp(mode, 0, 2);
        if (_rewriteBurstMode == 0)
        {
            _rewriteBurstPrimary = RadiantGold;
            _rewriteBurstSecondary = RadiantIvory;
        }
        else if (_rewriteBurstMode == 1)
        {
            _rewriteBurstPrimary = CrimsonPlum;
            _rewriteBurstSecondary = RoseHighlight;
        }
        else
        {
            _rewriteBurstPrimary = new Color("A97CE8");
            _rewriteBurstSecondary = new Color("F4EBFF");
        }
        _rewriteBurstDuration = Math.Max(0.18f, duration);
        _rewriteBurstDelay = Math.Max(0f, delaySeconds);
        _rewriteBurstTimer = _rewriteBurstDuration;
        SetProcess(true);
        SyncShaderOverlays();
        QueueRedraw();
    }

    /// <summary>
    /// 播放自定义色系轻量涟漪（供心中的花园、悄悄地靠近它、废墟中的白花等反馈复用）。
    /// </summary>
    public void PlayManipulationRipple(Color primary, Color secondary, float delaySeconds = 0f, float duration = 0.44f)
    {
        _rewriteBurstMode = 2;
        _rewriteBurstPrimary = primary;
        _rewriteBurstSecondary = secondary;
        _rewriteBurstDuration = Math.Max(0.18f, duration);
        _rewriteBurstDelay = Math.Max(0f, delaySeconds);
        _rewriteBurstTimer = _rewriteBurstDuration;
        SetProcess(true);
        SyncShaderOverlays();
        QueueRedraw();
    }

    public void ClearOverlayFlags()
    {
        SuppressNativeDrag = false;
        IsDiscardSelected = false;
        IsPickedInvert = false;
        InvertTargetFace = null;
        CanPreviewInvertOnHover = false;
        RewriteState = RewriteVisualState.None;
        ShowRewriteHoverChoices = false;
        RewriteOneFace = null;
        RewriteTwentyFace = null;
        IsDropTargetHighlight = false;
        IsLeadTargetHighlight = false;
        IsIneligibleDimmed = false;
        IsGrabbed = false;
        DragScaleBoost = 0f;
        DragRotation = 0f;
        _shakeTimer = 0f;
        _shakeOffsetX = 0f;
        _settlePulseTimer = 0f;
        _rewriteBurstDelay = 0f;
        _rewriteBurstTimer = 0f;
        SyncShaderOverlays();
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _elapsed += dt;

        if (_shakeTimer > 0f)
        {
            _shakeTimer = Math.Max(0f, _shakeTimer - dt);
            float t = 1f - (_shakeTimer / ShakeDuration);
            float damping = 1f - t;
            _shakeOffsetX = MathF.Sin(t * MathF.PI * 6f) * 9.5f * damping;
        }
        else
        {
            _shakeOffsetX = 0f;
        }

        if (_settlePulseTimer > 0f)
        {
            _settlePulseTimer = Math.Max(0f, _settlePulseTimer - dt);
        }

        if (_rewriteBurstDelay > 0f)
        {
            _rewriteBurstDelay = Math.Max(0f, _rewriteBurstDelay - dt);
            if (_rewriteBurstDelay <= 0f)
            {
                PlaySettlePulse();
            }
        }
        else if (_rewriteBurstTimer > 0f)
        {
            _rewriteBurstTimer = Math.Max(0f, _rewriteBurstTimer - dt);
        }

        float targetHover = _hovered && !IsGrabbed ? 1f : 0f;
        float speed = _hovered ? 12f : 9f;
        _hoverLerp = Mathf.MoveToward(_hoverLerp, targetHover, dt * speed);

        if (!_hovered && _hoverLerp <= 0.001f && !IsSelected && !IsDiscardSelected && !IsPickedInvert &&
            RewriteState == RewriteVisualState.None && !IsGardenHigh && !IsGardenLow &&
            !IsLeadTargetHighlight && !IsGrabbed && !IsPreviewWinner && !IsDropHovered &&
            !IsProjectedSwapped && !IsProjectedUnknown && !IsGateMarked && !IsPreviewRange && !IsQueueManipPreview &&
            _shakeTimer <= 0f && _settlePulseTimer <= 0f && _rewriteBurstTimer <= 0f && _rewriteBurstDelay <= 0f)
        {
            _hoverLerp = 0f;
            SyncShaderOverlays();
            SetProcess(false);
        }
        else
        {
            SyncShaderOverlays();
        }
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mb && (mb.ButtonIndex == MouseButton.Left || mb.ButtonIndex == MouseButton.Right))
        {
            if (SuppressNativeDrag)
            {
                OverlayMouseButton?.Invoke(this, mb);
                AcceptEvent();
                return;
            }
            if (mb.ButtonIndex == MouseButton.Left && mb.Pressed && CanInteract)
            {
                Clicked?.Invoke(this);
                AcceptEvent();
            }
        }
    }

    public override Variant _GetDragData(Vector2 atPosition)
    {
        if (!CanInteract || SuppressNativeDrag)
        {
            return default;
        }
        // 使用同款抓取态 LilyPortentDieButton 作为拖放预览，避免裸 TextureRect 在 IgnoreSize 生效前按原图 384×384 锁定尺寸，并保持与正常拖拽一致的尺寸、阴影与金光。
        var preview = new Control
        {
            CustomMinimumSize = Vector2.Zero,
            Size = Vector2.Zero,
            MouseFilter = MouseFilterEnum.Ignore,
            TextureFilter = TextureFilterEnum.LinearWithMipmaps
        };
        var previewDie = new LilyPortentDieButton
        {
            SlotIndex = SlotIndex,
            MouseFilter = MouseFilterEnum.Ignore,
            CanInteract = false,
            SuppressNativeDrag = true,
            IsGrabbed = true,
            DragScaleBoost = 0.14f
        };
        preview.AddChild(previewDie);
        previewDie.Size = Size;
        previewDie.Position = -atPosition;
        previewDie.SetDieValue(DieValue, Face);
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
            SyncShaderOverlays();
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
        SyncShaderOverlays();
        QueueRedraw();
    }

    private void ComputeVisualTransform(out Vector2 center, out Vector2 unit, out float hoverEase, out float scale, out float lift, out float rot)
    {
        center = Size / 2f + new Vector2(_shakeOffsetX, 0f);
        unit = Size / 100f;
        float pulse = MathF.Sin(_elapsed * 4.2f);
        hoverEase = 1f - MathF.Pow(1f - _hoverLerp, 3f);

        scale = 1f + DragScaleBoost;
        lift = 0f;
        rot = DragRotation;
        if (IsGrabbed)
        {
            lift = 9f;
        }
        else if (IsDiscardSelected || IsPickedInvert || RewriteState != RewriteVisualState.None || IsPreviewWinner || IsSelected || IsDropHovered)
        {
            scale = 1.09f + pulse * 0.025f;
            lift = 6f;
        }
        else if (IsProjectedSwapped || IsPreviewRange || IsQueueManipPreview || IsLeadTargetHighlight)
        {
            scale = 1.04f;
            lift = 3.5f;
        }

        if (_settlePulseTimer > 0f)
        {
            float p = _settlePulseTimer / SettlePulseDuration;
            scale += 0.14f * MathF.Sin(p * MathF.PI);
        }

        // 悬停备选动画（叠加在任意状态上：轻抬、放大与轻微呼吸倾角）
        if (hoverEase > 0.001f && !IsGrabbed)
        {
            scale += 0.09f * hoverEase;
            lift += 6f * hoverEase;
            rot += MathF.Sin(_elapsed * 5.2f) * 0.055f * hoverEase;
        }
    }

    private void SyncShaderOverlays()
    {
        EnsureShaderChildren();
        if (_glowRect == null || _glowMat == null || _shatterRect == null || _shatterMat == null ||
            _invertBadgeRect == null || _invertBadgeMat == null)
        {
            return;
        }

        ComputeVisualTransform(out Vector2 center, out Vector2 unit, out float hoverEase, out float scale, out float lift, out float rot);
        bool drawUnknown = HasProjectedOverride && IsProjectedUnknown;
        Texture2D? drawFace = HasProjectedOverride ? _projectedFace : Face;
        float faceAlpha = IsIneligibleDimmed ? 0.50f : 1f;
        Vector2 dieCenter = center - Vector2.Down * lift * unit.Y;
        Vector2 dieBaseSize = new(96f * unit.X, 96f * unit.Y);

        // Items 1, 3, 5, 10: Silhouette-hugging Microsoft Word soft shape glow (replaces all DrawCircle rings & orbit.png)
        Color glowColor = Colors.Transparent;
        float glowIntensity = 0f;
        float glowSize = 0.26f;
        float rainbowFlow = 0f;
        float phaseOffset = SlotIndex * 0.27f;
        float invertStrength = IsPickedInvert
            ? 1f
            : (CanPreviewInvertOnHover ? hoverEase : 0f);

        if (_shakeTimer > 0f)
        {
            glowColor = new Color("FF5C6C");
            glowIntensity = 1.65f * (_shakeTimer / ShakeDuration);
            glowSize = 0.28f;
        }
        else if (IsGrabbed)
        {
            glowColor = Gold;
            glowIntensity = 1.65f;
            glowSize = 0.30f;
        }
        else if (RewriteState == RewriteVisualState.ToOne)
        {
            glowColor = CrimsonPlum;
            glowIntensity = 1.62f;
            glowSize = 0.29f;
            phaseOffset = SlotIndex * 0.21f;
        }
        else if (RewriteState == RewriteVisualState.ToTwenty)
        {
            glowColor = RadiantGold;
            glowIntensity = 1.68f;
            glowSize = 0.30f;
            phaseOffset = SlotIndex * 0.21f;
        }
        else if (invertStrength > 0.01f)
        {
            // Item 3: rainbow flowing glow matching Item 1 style (pinned or hover-previewed invert)
            glowColor = Violet;
            glowIntensity = 1.55f * invertStrength;
            glowSize = 0.28f;
            rainbowFlow = 1.0f;
            phaseOffset = SlotIndex * 0.25f;
        }
        else if (IsDropHovered || IsSelected)
        {
            glowColor = Gold;
            glowIntensity = 1.55f;
            glowSize = 0.28f;
        }
        else if (IsPreviewWinner)
        {
            glowColor = Gold;
            glowIntensity = 1.55f;
            glowSize = 0.28f;
        }
        else if (IsProjectedSwapped)
        {
            glowColor = Coral;
            glowIntensity = 1.45f;
            glowSize = 0.26f;
        }
        else if (IsLeadTargetHighlight)
        {
            // Item 10: Lead-weighted 20-sided Die purple silhouette glow (#9359DD)
            glowColor = Violet;
            glowIntensity = 1.48f;
            glowSize = 0.26f;
        }
        else if (IsPreviewRange)
        {
            glowColor = Cyan;
            glowIntensity = 1.25f;
            glowSize = 0.24f;
        }
        else if (IsQueueManipPreview)
        {
            glowColor = Coral;
            glowIntensity = 1.28f;
            glowSize = 0.24f;
        }
        else if (hoverEase > 0.01f)
        {
            glowColor = CanInteract ? Violet : Cyan;
            glowIntensity = 1.35f * hoverEase;
            glowSize = 0.25f;
        }
        else if (IsGateMarked)
        {
            // Item 5: Gate of Heart uses the exact same rainbow flowing glow as Item 3
            glowColor = Colors.White;
            glowIntensity = 1.50f;
            glowSize = 0.28f;
            rainbowFlow = 1.0f;
            phaseOffset = SlotIndex * 0.31f;
        }
        else if (IsNextDie)
        {
            // Item 4: gold triangle marker unchanged; subtle gold silhouette glow replaces old circle ring
            glowColor = Gold;
            glowIntensity = 0.85f;
            glowSize = 0.22f;
        }
        else if (IsGardenHigh)
        {
            glowColor = GardenHighGlow;
            glowIntensity = IsGardenEnforced ? 0.72f : 0.56f;
            glowSize = 0.21f;
            phaseOffset = SlotIndex * 0.33f;
        }
        else if (IsGardenLow)
        {
            glowColor = GardenLowGlow;
            glowIntensity = IsGardenEnforced ? 0.64f : 0.48f;
            glowSize = 0.20f;
            phaseOffset = SlotIndex * 0.37f;
        }

        bool showGlow = !drawUnknown && drawFace != null && glowIntensity > 0.01f && !IsDiscardSelected;
        _glowRect.Visible = showGlow;
        if (showGlow)
        {
            Vector2 paddedGlowSize = dieBaseSize / (1f - 2f * GlowUvPadding);
            _glowRect.Texture = drawFace;
            _glowRect.Size = paddedGlowSize;
            _glowRect.PivotOffset = paddedGlowSize * 0.5f;
            _glowRect.Position = dieCenter - paddedGlowSize * 0.5f;
            _glowRect.Rotation = rot;
            _glowRect.Scale = Vector2.One * scale;
            _glowMat.SetShaderParameter("glow_color", glowColor);
            _glowMat.SetShaderParameter("glow_size", glowSize);
            _glowMat.SetShaderParameter("glow_intensity", glowIntensity);
            _glowMat.SetShaderParameter("rainbow_flow", rainbowFlow);
            _glowMat.SetShaderParameter("phase_offset", phaseOffset);
        }

        // Item 2: Shattered die effect replaces discard red X badge
        bool showShatter = IsDiscardSelected && !drawUnknown && drawFace != null;
        _shatterRect.Visible = showShatter;
        if (showShatter)
        {
            Vector2 paddedShatterSize = dieBaseSize / (1f - 2f * ShatterUvPadding);
            _shatterRect.Texture = drawFace;
            _shatterRect.Size = paddedShatterSize;
            _shatterRect.PivotOffset = paddedShatterSize * 0.5f;
            _shatterRect.Position = dieCenter - paddedShatterSize * 0.5f;
            _shatterRect.Rotation = rot;
            _shatterRect.Scale = Vector2.One * scale;
            _shatterMat.SetShaderParameter("seed_phase", SlotIndex * 0.7f);
            _shatterMat.SetShaderParameter("tint_color", new Color(1f, 0.91f, 0.89f, faceAlpha));
        }

        // Item 3: Target inverted die face icon at top-right corner with rainbow flowing glow (pinned or hover preview)
        Texture2D? targetInvFace = InvertTargetFace ?? (IsPickedInvert ? drawFace : null);
        bool showInvertBadge = invertStrength > 0.01f && targetInvFace != null && !drawUnknown && !ShowRewriteHoverChoices;
        _invertBadgeRect.Visible = showInvertBadge;
        if (showInvertBadge)
        {
            Vector2 badgeBaseSize = new(34f * unit.X, 34f * unit.Y);
            Vector2 paddedBadgeSize = badgeBaseSize / (1f - 2f * GlowUvPadding);
            Vector2 badgeOffset = new Vector2(30f * unit.X, -30f * unit.Y) * scale;
            float badgeScale = scale * (0.84f + 0.16f * invertStrength);
            _invertBadgeRect.Texture = targetInvFace;
            _invertBadgeRect.Size = paddedBadgeSize;
            _invertBadgeRect.PivotOffset = paddedBadgeSize * 0.5f;
            _invertBadgeRect.Position = dieCenter + badgeOffset - paddedBadgeSize * 0.5f;
            _invertBadgeRect.Rotation = 0f;
            _invertBadgeRect.Scale = Vector2.One * badgeScale;
            _invertBadgeRect.Modulate = new Color(1f, 1f, 1f, invertStrength);
            _invertBadgeMat.SetShaderParameter("phase_offset", SlotIndex * 0.25f + 0.15f);
        }

        // Wish Option A: Dual hover corner preview badges (left-click = 1 crimson-plum, right-click = 20 radiant gold)
        bool showRewriteBadges = ShowRewriteHoverChoices && hoverEase > 0.01f && !drawUnknown;
        if (_rewriteOneBadgeRect != null && _rewriteOneBadgeMat != null)
        {
            bool showOne = showRewriteBadges && RewriteOneFace != null;
            _rewriteOneBadgeRect.Visible = showOne;
            if (showOne)
            {
                float alphaOne = hoverEase * (RewriteState == RewriteVisualState.ToOne ? 0.44f : 1.0f);
                Vector2 badgeBaseSize = new(28f * unit.X, 28f * unit.Y);
                Vector2 paddedBadgeSize = badgeBaseSize / (1f - 2f * GlowUvPadding);
                Vector2 badgeOffset = new Vector2(-31f * unit.X, -31f * unit.Y) * scale;
                float badgeScale = scale * (0.86f + 0.14f * hoverEase);
                _rewriteOneBadgeRect.Texture = RewriteOneFace;
                _rewriteOneBadgeRect.Size = paddedBadgeSize;
                _rewriteOneBadgeRect.PivotOffset = paddedBadgeSize * 0.5f;
                _rewriteOneBadgeRect.Position = dieCenter + badgeOffset - paddedBadgeSize * 0.5f;
                _rewriteOneBadgeRect.Scale = Vector2.One * badgeScale;
                _rewriteOneBadgeRect.Modulate = new Color(1f, 1f, 1f, alphaOne);
                _rewriteOneBadgeMat.SetShaderParameter("phase_offset", SlotIndex * 0.19f);
            }
        }
        if (_rewriteTwentyBadgeRect != null && _rewriteTwentyBadgeMat != null)
        {
            bool showTwenty = showRewriteBadges && RewriteTwentyFace != null;
            _rewriteTwentyBadgeRect.Visible = showTwenty;
            if (showTwenty)
            {
                float alphaTwenty = hoverEase * (RewriteState == RewriteVisualState.ToTwenty ? 0.44f : 1.0f);
                Vector2 badgeBaseSize = new(28f * unit.X, 28f * unit.Y);
                Vector2 paddedBadgeSize = badgeBaseSize / (1f - 2f * GlowUvPadding);
                Vector2 badgeOffset = new Vector2(31f * unit.X, -31f * unit.Y) * scale;
                float badgeScale = scale * (0.86f + 0.14f * hoverEase);
                _rewriteTwentyBadgeRect.Texture = RewriteTwentyFace;
                _rewriteTwentyBadgeRect.Size = paddedBadgeSize;
                _rewriteTwentyBadgeRect.PivotOffset = paddedBadgeSize * 0.5f;
                _rewriteTwentyBadgeRect.Position = dieCenter + badgeOffset - paddedBadgeSize * 0.5f;
                _rewriteTwentyBadgeRect.Scale = Vector2.One * badgeScale;
                _rewriteTwentyBadgeRect.Modulate = new Color(1f, 1f, 1f, alphaTwenty);
                _rewriteTwentyBadgeMat.SetShaderParameter("phase_offset", SlotIndex * 0.19f + 0.4f);
            }
        }

        // Garden in Heart: understated botanical dew shimmer strictly inside the die silhouette
        if (_gardenShimmerRect != null && _gardenShimmerMat != null)
        {
            bool showGarden = (IsGardenHigh || IsGardenLow) &&
                              !drawUnknown &&
                              drawFace != null &&
                              !IsDiscardSelected &&
                              RewriteState == RewriteVisualState.None &&
                              !IsGrabbed;
            _gardenShimmerRect.Visible = showGarden;
            if (showGarden)
            {
                _gardenShimmerRect.Texture = drawFace;
                _gardenShimmerRect.Size = dieBaseSize;
                _gardenShimmerRect.PivotOffset = dieBaseSize * 0.5f;
                _gardenShimmerRect.Position = dieCenter - dieBaseSize * 0.5f;
                _gardenShimmerRect.Rotation = rot;
                _gardenShimmerRect.Scale = Vector2.One * scale;
                _gardenShimmerMat.SetShaderParameter("rim_color", IsGardenHigh ? GardenHighGlow : GardenLowGlow);
                _gardenShimmerMat.SetShaderParameter("sheen_color", IsGardenHigh ? GardenHighSheen : GardenLowSheen);
                _gardenShimmerMat.SetShaderParameter("intensity",
                    IsGardenHigh ? (IsGardenEnforced ? 0.58f : 0.42f) : (IsGardenEnforced ? 0.52f : 0.38f));
                _gardenShimmerMat.SetShaderParameter("phase_offset", SlotIndex * 0.23f);
            }
        }

        // Rewrite burst / cascade wave / manipulation ripple shader
        if (_rewriteBurstRect != null && _rewriteBurstMat != null)
        {
            bool showBurst = _rewriteBurstDelay <= 0f && _rewriteBurstTimer > 0f && !drawUnknown && drawFace != null;
            _rewriteBurstRect.Visible = showBurst;
            if (showBurst)
            {
                float progress = 1f - Math.Clamp(_rewriteBurstTimer / Math.Max(0.01f, _rewriteBurstDuration), 0f, 1f);
                Vector2 paddedBurstSize = dieBaseSize / (1f - 2f * GlowUvPadding);
                _rewriteBurstRect.Texture = drawFace;
                _rewriteBurstRect.Size = paddedBurstSize;
                _rewriteBurstRect.PivotOffset = paddedBurstSize * 0.5f;
                _rewriteBurstRect.Position = dieCenter - paddedBurstSize * 0.5f;
                _rewriteBurstRect.Rotation = rot;
                _rewriteBurstRect.Scale = Vector2.One * scale;
                _rewriteBurstMat.SetShaderParameter("progress", progress);
                _rewriteBurstMat.SetShaderParameter("mode", _rewriteBurstMode);
                _rewriteBurstMat.SetShaderParameter("primary_color", _rewriteBurstPrimary);
                _rewriteBurstMat.SetShaderParameter("secondary_color", _rewriteBurstSecondary);
                _rewriteBurstMat.SetShaderParameter("ring_strength", _rewriteBurstMode == 2 ? 0.72f : 1.05f);
                _rewriteBurstMat.SetShaderParameter("sheen_strength", _rewriteBurstMode == 2 ? 0.85f : 1.15f);
                _rewriteBurstMat.SetShaderParameter("star_strength", _rewriteBurstMode == 2 ? 0.0f : 0.95f);
            }
        }

        // Item 6: Unknown refill slot displays seamless looping Blender spinning d20 sprite sheet
        if (_spinRect != null)
        {
            Texture2D? spinFrame = drawUnknown ? LilyPortentSpinFrames.GetFrame(_elapsed + SlotIndex * 0.19f) : null;
            bool showSpin = drawUnknown && spinFrame != null;
            _spinRect.Visible = showSpin;
            if (showSpin)
            {
                _spinRect.Texture = spinFrame;
                _spinRect.Size = dieBaseSize;
                _spinRect.PivotOffset = dieBaseSize * 0.5f;
                _spinRect.Position = dieCenter - dieBaseSize * 0.5f;
                _spinRect.Rotation = rot;
                _spinRect.Scale = Vector2.One * scale;
                _spinRect.Modulate = new Color(1f, 1f, 1f, faceAlpha);
            }
        }
    }

    public override void _Draw()
    {
        ComputeVisualTransform(out Vector2 center, out Vector2 unit, out float hoverEase, out float scale, out float lift, out float rot);

        bool drawUnknown = HasProjectedOverride && IsProjectedUnknown;
        Texture2D? drawFace = HasProjectedOverride ? _projectedFace : Face;
        int drawVal = HasProjectedOverride ? _projectedValue : DieValue;
        float faceAlpha = IsIneligibleDimmed ? 0.50f : 1f;

        if (drawUnknown)
        {
            if (_spinRect == null || !_spinRect.Visible)
            {
                // Fallback only if sprite sheet failed to load
                DrawSetTransform(center, 0, unit);
                DrawCircle(Vector2.Zero, 41f, new Color(Ink, 0.30f), true, -1, true);
                DrawSetTransform(center - Vector2.Down * lift * unit.Y, rot, unit * scale);
                DrawCircle(Vector2.Zero, 40f, new Color(UnknownTint, 0.88f), true, -1, true);
                Font font = GetThemeDefaultFont();
                DrawString(font, new Vector2(-46, 15), "?", HorizontalAlignment.Center, 92, 42, new Color("EFE8FF"));
            }
        }
        else if (drawFace != null)
        {
            if (!IsDiscardSelected)
            {
                DrawSetTransform(center, 0, unit);
                float shadowDrop = IsGrabbed ? 14f : 6f;
                DrawTextureRect(drawFace, new Rect2(-46, -48 + shadowDrop, 92, 92), false, new Color(Ink, IsGrabbed ? 0.38f : 0.25f));
                DrawSetTransform(center - Vector2.Down * lift * unit.Y, rot, unit * scale);
                float invertTint = IsPickedInvert ? 1f : (CanPreviewInvertOnHover ? (1f - MathF.Pow(1f - _hoverLerp, 3f)) : 0f);
                Color baseTint = HasProjectedOverride
                    ? new Color(1f, 0.96f, 0.88f, faceAlpha)
                    : new Color(1f, 1f, 1f, faceAlpha);
                Color tint = RewriteState == RewriteVisualState.ToOne
                    ? new Color(1.00f, 0.87f, 0.94f, faceAlpha)
                    : RewriteState == RewriteVisualState.ToTwenty
                        ? new Color(1.06f, 1.02f, 0.88f, faceAlpha)
                        : invertTint > 0.01f
                            ? baseTint.Lerp(new Color(0.95f, 0.88f, 1f, faceAlpha), invertTint)
                            : baseTint;
                DrawTextureRect(drawFace, new Rect2(-48, -48, 96, 96), false, tint);
            }
        }
        else
        {
            string number = drawVal.ToString();
            Font font = GetThemeDefaultFont();
            DrawSetTransform(center - Vector2.Down * lift * unit.Y, rot, unit * scale);
            DrawCircle(Vector2.Zero, 40, new Color(Ink, faceAlpha), true, -1, true);
            DrawString(font, new Vector2(-46, 13), number, HorizontalAlignment.Center, 92, 38, new Color(Colors.White, faceAlpha));
        }

        if (IsNextDie)
        {
            // Item 4: 最右侧「下一掷」微型金三角标保持不变
            DrawSetTransform(center, 0, unit);
            Vector2[] tri = [new(0, -56), new(-9, -68), new(9, -68)];
            DrawColoredPolygon(tri, new Color(Gold, 0.95f));
        }

        if (RewriteState != RewriteVisualState.None && !drawUnknown)
        {
            // 改写命运底角菱形徽记：1 = 绯红绛紫，20 = 辉金象牙
            DrawSetTransform(center - Vector2.Down * lift * unit.Y, 0, unit);
            Color markerFill = RewriteState == RewriteVisualState.ToOne ? CrimsonPlum : RadiantGold;
            Color markerCore = RewriteState == RewriteVisualState.ToOne ? RoseHighlight : RadiantIvory;
            Vector2[] outer = [new(0, 44), new(8, 52), new(0, 60), new(-8, 52)];
            Vector2[] inner = [new(0, 48), new(4, 52), new(0, 56), new(-4, 52)];
            DrawColoredPolygon(outer, new Color(Ink, 0.90f));
            DrawColoredPolygon(inner, markerFill);
            DrawCircle(new Vector2(0, 52), 1.9f, markerCore, true, -1, true);
        }

        if (ShowRewriteHoverChoices && hoverEase > 0.05f && !drawUnknown)
        {
            // 悬停双角提示下方的微型鼠标左右键标识（左侧亮绯紫，右侧亮辉金）
            DrawSetTransform(center - Vector2.Down * lift * unit.Y, 0, unit);
            float a = hoverEase;
            DrawMiniMouseGlyph(new Vector2(-31f * scale, -4f * scale), isLeft: true, CrimsonPlum, a * (RewriteState == RewriteVisualState.ToOne ? 0.48f : 0.96f));
            DrawMiniMouseGlyph(new Vector2(31f * scale, -4f * scale), isLeft: false, RadiantGold, a * (RewriteState == RewriteVisualState.ToTwenty ? 0.48f : 0.96f));
        }
    }

    private void DrawMiniMouseGlyph(Vector2 pos, bool isLeft, Color activeColor, float alpha)
    {
        Color bg = new(0.11f, 0.08f, 0.16f, 0.88f * alpha);
        Color rim = new(0.95f, 0.92f, 1.0f, 0.85f * alpha);
        Color btn = new(activeColor, alpha);

        Rect2 body = new(pos + new Vector2(-6f, -8f), new Vector2(12f, 16f));
        DrawRect(body, bg, true);
        Rect2 half = isLeft
            ? new Rect2(pos + new Vector2(-5f, -7f), new Vector2(4.5f, 6.5f))
            : new Rect2(pos + new Vector2(0.5f, -7f), new Vector2(4.5f, 6.5f));
        DrawRect(half, btn, true);
        DrawRect(body, rim, false, 1.5f);
        DrawLine(pos + new Vector2(-5.5f, -0.5f), pos + new Vector2(5.5f, -0.5f), rim, 1.1f);
        DrawLine(pos + new Vector2(0f, -7.5f), pos + new Vector2(0f, -0.5f), rim, 1.1f);
    }
}
