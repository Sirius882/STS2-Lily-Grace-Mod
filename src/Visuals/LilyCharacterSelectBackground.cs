using System;
using Godot;

namespace Lily.Visuals;

/// <summary>
/// 莉莉选人界面视频背景：原比例裁切铺满、原速循环，首帧海报占位，并在界面隐藏时暂停解码。
/// Lily character-select background video controller (attached in C# so the .tscn needs no C# script reference).
/// </summary>
public partial class LilyCharacterSelectBackground : Node
{
    public const string DriverNodeName = "LilySelectBgDriver";

    private Control _host = null!;
    private VideoStreamPlayer _video = null!;
    private TextureRect _poster = null!;
    private TextureRect _hardwareView = null!;
    private LilyHardwareVideo? _hardware;
    private Image? _lumaImage;
    private Image? _chromaImage;
    private ImageTexture? _lumaTexture;
    private ImageTexture? _chromaTexture;
    private ShaderMaterial? _nv12Material;
    private int _texWidth;
    private int _texHeight;
    private double _clock;
    private bool _clockStarted;
    private bool _decoded;
    private bool _fallback;
    private bool _reported;

    public static LilyCharacterSelectBackground? AttachTo(Control host)
    {
        if (!GodotObject.IsInstanceValid(host))
            return null;

        LilyCharacterSelectBackground? existing = host.GetNodeOrNull<LilyCharacterSelectBackground>(DriverNodeName);
        if (existing != null && GodotObject.IsInstanceValid(existing))
            return existing;

        var driver = new LilyCharacterSelectBackground { Name = DriverNodeName };
        host.AddChild(driver);
        return driver;
    }

    public Godot.Collections.Dictionary GetPlaybackStats() => new()
    {
        ["backend"] = _fallback ? "Theora fallback" : "MediaFoundation D3D11 NV12",
        ["playing"] = GodotObject.IsInstanceValid(_host) && _host.IsVisibleInTree() && (_clockStarted || (_fallback && _video.IsPlaying())),
        ["position"] = _fallback ? _video.StreamPosition : _clock % LilyHardwareVideo.Duration,
        ["presented"] = _hardware?.Presented ?? 0,
        ["decoded"] = _hardware?.Decoded ?? 0,
        ["skipped"] = _hardware?.Skipped ?? 0,
        ["hardware"] = _hardware?.Hardware ?? false,
        ["visible"] = _fallback ? _video.Visible : _hardwareView.Visible,
        ["width"] = _hardware?.Width ?? 3872,
        ["height"] = _hardware?.Height ?? 2160,
    };

    public override void _Ready()
    {
        _host = GetParent<Control>();
        _video = _host.GetNode<VideoStreamPlayer>("Video");
        _poster = _host.GetNode<TextureRect>("Poster");
        _hardwareView = _host.GetNode<TextureRect>("HardwareVideo");

        try
        {
            if (!OperatingSystem.IsWindows())
                throw new PlatformNotSupportedException("Media Foundation needs Windows.");
            _hardware = new LilyHardwareVideo();
        }
        catch (Exception ex)
        {
            UseFallback(ex);
        }

        _host.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopLeft);
        _host.Resized += UpdateLayout;
        _host.VisibilityChanged += SyncPlayback;
        FitViewport();
        UpdateLayout();
        SyncPlayback();
    }

    private void UpdateLayout()
    {
        if (!GodotObject.IsInstanceValid(_host) || _host.Size.X <= 0 || _host.Size.Y <= 0)
            return;

        float vw = _hardware?.Width ?? 3872;
        float vh = _hardware?.Height ?? 2160;
        float scale = Mathf.Max(_host.Size.X / vw, _host.Size.Y / vh);
        Vector2 size = new Vector2(vw, vh) * scale;
        _video.Size = _poster.Size = _hardwareView.Size = size;
        _video.Position = _poster.Position = _hardwareView.Position = (_host.Size - size) * 0.5f;
    }

    private void FitViewport()
    {
        if (!GodotObject.IsInstanceValid(_host))
            return;

        if (_host.GetParent() is CanvasItem parent)
        {
            Transform2D transform = parent.GetGlobalTransform();
            if (Mathf.Abs(transform.Scale.X) > 0.001f && Mathf.Abs(transform.Scale.Y) > 0.001f)
                _host.Scale = Vector2.One / transform.Scale;
            _host.Rotation = -transform.Rotation;
        }
        _host.GlobalPosition = Vector2.Zero;
        _host.Size = _host.GetViewportRect().Size;
    }

    private void SyncPlayback()
    {
        if (!_fallback || !GodotObject.IsInstanceValid(_host) || !GodotObject.IsInstanceValid(_video))
            return;

        if (_host.IsVisibleInTree())
        {
            _video.Paused = false;
            if (!_video.IsPlaying())
                _video.Play();
        }
        else
        {
            _video.Paused = true;
        }
    }

    public override void _Process(double delta)
    {
        if (!GodotObject.IsInstanceValid(_host))
            return;

        FitViewport();
        if (!_fallback)
        {
            if (_hardware?.Error is Exception error)
            {
                UseFallback(error);
                return;
            }

            if (!_host.IsVisibleInTree() || _hardware == null)
                return;

            if (_clockStarted)
                _clock += delta;

            LilyHardwareVideo.Frame? frame = _hardware.Take(_clock);
            if (frame == null)
                return;

            try
            {
                if (!_clockStarted)
                {
                    _clockStarted = true;
                    _clock = frame.Time;
                }
                Present(frame, _hardware.Width, _hardware.Height);
            }
            finally
            {
                _hardware.Release(frame);
            }
            return;
        }

        if (!_host.IsVisibleInTree())
        {
            _video.Paused = true;
            return;
        }

        _video.Paused = false;
        if (!_video.IsPlaying())
            _video.Play();

        if (!_decoded && _video.StreamPosition > 0)
        {
            _decoded = true;
            _video.Show();
            _poster.Hide();
        }
    }

    private void Present(LilyHardwareVideo.Frame frame, int width, int height)
    {
        if (_lumaImage == null || _texWidth != width || _texHeight != height)
        {
            _texWidth = width;
            _texHeight = height;
            _lumaImage = Image.CreateFromData(width, height, false, Image.Format.R8, frame.Luma);
            _chromaImage = Image.CreateFromData(width / 2, height / 2, false, Image.Format.Rg8, frame.Chroma);
            _lumaTexture = ImageTexture.CreateFromImage(_lumaImage);
            _chromaTexture = ImageTexture.CreateFromImage(_chromaImage);
            _nv12Material = new ShaderMaterial
            {
                Shader = GD.Load<Shader>("res://lily/shaders/lily_video_nv12.gdshader")
            };
            _nv12Material.SetShaderParameter("chroma", _chromaTexture);
            _hardwareView.Texture = _lumaTexture;
            _hardwareView.Material = _nv12Material;
            UpdateLayout();
        }
        else
        {
            _lumaImage.SetData(width, height, false, Image.Format.R8, frame.Luma);
            _chromaImage!.SetData(width / 2, height / 2, false, Image.Format.Rg8, frame.Chroma);
            _lumaTexture!.Update(_lumaImage);
            _chromaTexture!.Update(_chromaImage);
        }

        _hardwareView.Show();
        _poster.Hide();
        if (!_reported)
        {
            GD.Print($"[Lily] Character background: Media Foundation / D3D11, hardware={frame.Hardware}, {width}x{height}.");
            _reported = true;
        }
    }

    private void UseFallback(Exception error)
    {
        _hardware?.Dispose();
        _hardware = null;
        _fallback = true;
        if (GodotObject.IsInstanceValid(_hardwareView))
            _hardwareView.Hide();
        GD.PushWarning($"[Lily] Hardware character background unavailable, using Theora: {error.Message}");
        if (IsNodeReady())
            SyncPlayback();
    }

    public override void _ExitTree()
    {
        if (GodotObject.IsInstanceValid(_host))
        {
            _host.Resized -= UpdateLayout;
            _host.VisibilityChanged -= SyncPlayback;
        }
        _hardware?.Dispose();
        _hardware = null;
        if (GodotObject.IsInstanceValid(_video))
            _video.Stop();
        if (GodotObject.IsInstanceValid(_hardwareView))
        {
            _hardwareView.Texture = null;
            _hardwareView.Material = null;
        }
        _nv12Material?.Dispose();
        _nv12Material = null;
        _lumaTexture?.Dispose();
        _lumaTexture = null;
        _chromaTexture?.Dispose();
        _chromaTexture = null;
        _lumaImage?.Dispose();
        _lumaImage = null;
        _chromaImage?.Dispose();
        _chromaImage = null;
    }
}
