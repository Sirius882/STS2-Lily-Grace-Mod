using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using FileAccess = Godot.FileAccess;

namespace Lily.Visuals;

/// <summary>
/// 按共用时钟随机读取去背（含地面阴影与可选 Ogg 音效）的莉莉 WebP 帧流（支持 LBV1 / LBV2 格式）。
/// Reads seekable transparent WebP frames (with ground shadow and optional Ogg Vorbis audio) from LBV1/LBV2 archives.
/// </summary>
internal sealed class LilyBattleVideo : IDisposable
{
    private const uint MagicV1 = 0x3156424C; // "LBV1", little-endian
    private const uint MagicV2 = 0x3256424C; // "LBV2", little-endian

    internal const string IdleClip = "idle";
    internal const string AttackClip = "attack";
    internal const string SkillAndPowerClip = "skill_and_power";
    internal const string RpgClip = "rpg";
    internal const string DeathClip = "death";

    internal const string DefaultVideoPath = "res://lily/videos/lily_idle.lbv";

    internal static string PathFor(string clip) => $"res://lily/videos/lily_{clip}.lbv";

    private readonly record struct Frame(uint TimeUs, int X, int Y, uint Size, ulong Offset);

    private readonly FileAccess _file;
    private readonly Frame[] _frames;
    private readonly Image _image = new();
    private readonly ImageTexture _texture = new();
    private readonly ulong _audioOffset;
    private readonly uint _audioBytes;
    private AudioStreamOggVorbis? _audio;
    private int _index = -1;
    private Vector2I _size;
    private bool _flip;

    internal float ReferenceHeight { get; }
    internal double Duration { get; }
    internal Sprite2D Sprite { get; } = new() { Centered = false };

    internal static LilyBattleVideo? TryOpenClip(string clip, float layoutHeight) =>
        TryOpen(layoutHeight, PathFor(clip));

    internal static LilyBattleVideo? TryOpen(float layoutHeight, string path = DefaultVideoPath)
    {
        if (!FileAccess.FileExists(path))
        {
            if (!path.Contains("/lily_card_", StringComparison.Ordinal))
                GD.PrintErr($"[LilyBattleVideo] Could not open {path}");
            return null;
        }
        FileAccess? file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
        if (file == null)
        {
            GD.PrintErr($"[LilyBattleVideo] Could not open {path}");
            return null;
        }

        try
        {
            ulong length = file.GetLength();
            if (length < 20)
                throw new InvalidDataException($"File too short in {path}");

            uint magic = file.Get32();
            bool isV2;
            if (magic == MagicV1)
                isV2 = false;
            else if (magic == MagicV2)
                isV2 = true;
            else
                throw new InvalidDataException($"Invalid magic in {path}");

            ulong headerBytes = isV2 ? 24UL : 20UL;
            if (length < headerBytes)
                throw new InvalidDataException($"Truncated header in {path}");

            uint count = file.Get32();
            uint durationUs = file.Get32();
            uint refHeight = file.Get32();
            uint audioBytes = isV2 ? file.Get32() : 0u;
            _ = file.Get32(); // reserved

            ulong previousEnd = headerBytes + 24UL * count;
            if (count == 0 || count > 4096 || durationUs == 0 || refHeight == 0 || length < previousEnd + audioBytes)
                throw new InvalidDataException($"Invalid header in {path}");

            ulong endOfFrames = length - audioBytes;
            var frames = new Frame[count];
            for (int i = 0; i < frames.Length; i++)
            {
                var frame = new Frame(
                    file.Get32(),
                    unchecked((int)file.Get32()),
                    unchecked((int)file.Get32()),
                    file.Get32(),
                    file.Get64());

                if ((i == 0 ? frame.TimeUs != 0 : frame.TimeUs <= frames[i - 1].TimeUs)
                    || frame.Offset != previousEnd
                    || frame.Offset > endOfFrames
                    || frame.Size == 0
                    || frame.Size > endOfFrames - frame.Offset
                    || frame.TimeUs >= durationUs)
                {
                    throw new InvalidDataException($"Invalid frame table entry {i} in {path}");
                }

                previousEnd = frame.Offset + frame.Size;
                frames[i] = frame;
            }

            if (previousEnd != endOfFrames)
                throw new InvalidDataException($"Unexpected trailing bytes in {path}");

            var video = new LilyBattleVideo(file, frames, refHeight, durationUs, endOfFrames, audioBytes, layoutHeight);
            try
            {
                video.Seek(0, false);
            }
            catch
            {
                video.Sprite.Free();
                video.Dispose();
                throw;
            }

            return video;
        }
        catch (Exception ex)
        {
            if (GodotObject.IsInstanceValid(file))
                file.Dispose();
            GD.PrintErr($"[LilyBattleVideo] {path}: {ex.Message}");
            return null;
        }
    }

    private LilyBattleVideo(
        FileAccess file,
        Frame[] frames,
        uint refHeight,
        uint durationUs,
        ulong audioOffset,
        uint audioBytes,
        float layoutHeight)
    {
        _file = file;
        _frames = frames;
        _audioOffset = audioOffset;
        _audioBytes = audioBytes;
        ReferenceHeight = refHeight;
        Duration = durationUs / 1_000_000.0;
        Sprite.Texture = _texture;
        SetLayoutHeight(layoutHeight);
    }

    internal AudioStreamOggVorbis? GetAudio()
    {
        if (_audioBytes == 0)
            return null;
        if (_audio == null)
        {
            _file.Seek(_audioOffset);
            _audio = AudioStreamOggVorbis.LoadFromBuffer(_file.GetBuffer(_audioBytes));
        }
        return _audio;
    }

    internal void SetLayoutHeight(float layoutHeight)
    {
        if (layoutHeight <= 0f)
            layoutHeight = ReferenceHeight;
        Sprite.Scale = Vector2.One * (layoutHeight / ReferenceHeight);
        if (_index >= 0)
            ApplyPosition();
    }

    internal void Seek(double seconds, bool flip)
    {
        double clamped = Math.Clamp(seconds, 0.0, Math.Max(0.0, Duration - 0.000001));
        uint time = (uint)Math.Round(clamped * 1_000_000);
        int left = 0, right = _frames.Length;
        while (left + 1 < right)
        {
            int middle = (left + right) / 2;
            if (_frames[middle].TimeUs <= time)
                left = middle;
            else
                right = middle;
        }

        if (left != _index)
        {
            Frame frame = _frames[left];
            _file.Seek(frame.Offset);
            if (_image.LoadWebpFromBuffer(_file.GetBuffer(frame.Size)) != Error.Ok)
                throw new InvalidDataException($"Invalid WebP payload at frame {left}");

            if (_image.GetFormat() != Image.Format.Rgba8)
                _image.Convert(Image.Format.Rgba8);

            Vector2I size = _image.GetSize();
            if (size == _size)
                _texture.Update(_image);
            else
            {
                _texture.SetImage(_image);
                _size = size;
            }

            _index = left;
        }

        SetFacing(flip);
    }

    internal void SetFacing(bool flip)
    {
        _flip = flip;
        if (_index < 0)
            return;
        Sprite.FlipH = flip;
        ApplyPosition();
    }

    private void ApplyPosition()
    {
        Frame frame = _frames[_index];
        Sprite.Position = new Vector2(_flip ? -frame.X - _size.X : frame.X, frame.Y) * Sprite.Scale;
    }

    public void Dispose()
    {
        _file.Dispose();
        _image.Dispose();
        _texture.Dispose();
    }
}

/// <summary>
/// 在 Node2D 下以 24 FPS 循环播放莉莉去背待机动画并支持单次动作/死亡片段切换的通用节点，
/// 适用于战斗、火堆、商店、假商店与结算死亡画面。
/// Reusable actor playing the Spine animations and the legacy video clips.
/// </summary>
public partial class LilyAnimatedBody : Node2D
{
    private readonly Dictionary<string, LilyBattleVideo?> _clips = new(StringComparer.Ordinal);
    private LilySpineRig? _rig;
    private LilyPerformance? _performance;
    private LilyBattleVideo? _idleVideo;
    private LilyBattleVideo? _activeVideo;
    private string _activeClip = LilyBattleVideo.IdleClip;
    private double _clock;
    private float _layoutHeight = 300f;
    private float _speed = 1f;
    private bool _flip;
    private bool _loop = true;
    private bool _holdEnd;
    private bool _initialized;
    private string _idleAnimation = LilySpineRig.Idle;
    private double? _idlePhase;

    private AudioStreamPlayer? _audioPlayer;
    private AudioStream? _playingStream;
    private double _lastAudioClock;
    private float _audioSpeed = 1f;

    public float LayoutHeight
    {
        get => _layoutHeight;
        set
        {
            _layoutHeight = value;
            _rig?.SetLayout(value, _flip);
            foreach (LilyBattleVideo? video in _clips.Values)
                video?.SetLayoutHeight(value);
        }
    }

    public bool FacingLeft
    {
        get => _flip;
        set
        {
            _flip = value;
            _rig?.SetLayout(_layoutHeight, value);
            _activeVideo?.SetFacing(value);
        }
    }

    public double InitialClockSeconds { get; set; }

    public bool IsLoaded => _rig != null || _idleVideo != null;

    internal bool UsesOpenBone => _rig != null;

    public string ActiveClip => _activeClip;
    internal double PerformanceSeconds => _rig?.TrackSeconds ?? _clock;

    public override void _Ready()
    {
        EnsureLoaded();
    }

    public bool EnsureLoaded()
    {
        if (_initialized)
            return IsLoaded;

        _initialized = true;
        _rig = LilySpineRig.Attach(this);
        if (_rig != null)
        {
            _rig.SetLayout(_layoutHeight, _flip);
            LilyCameo.Attach(this);
            ReturnToIdle();
            return true;
        }

        _idleVideo = LoadOrGetClip(LilyBattleVideo.IdleClip);
        if (_idleVideo == null)
            return false;

        ActivateVideo(_idleVideo, LilyBattleVideo.IdleClip, loop: true, holdEnd: false, speed: 1f,
            _idleVideo.Duration > 0 ? ((InitialClockSeconds % _idleVideo.Duration) + _idleVideo.Duration) % _idleVideo.Duration : 0);
        return true;
    }

    /// <summary>Same non-blocking presentation path for game and animation viewport.</summary>
    public bool PlayCardPerformance(string key, int upgrades, Vector2[] worldPoints, float speed = 1f, Vector2[]? groundPoints = null, bool live = false)
    {
        if (_holdEnd || !EnsureLoaded() || _rig == null ||
            !Enum.TryParse<Score>(key, false, out var score) || score == Score.None)
            return false;
        string anim = "card_" + score;
        if (!_rig.HasAnimation(anim) || !PlayAction(anim, speed))
            return false;
        _performance ??= new LilyPerformance(this, _rig);
        _performance.Start(score, upgrades, worldPoints, groundPoints, live);
        return true;
    }

    internal bool FoldBannerHit() => _performance?.MarkBannerHit() == true;
    internal Task WaitForImpact(Score key) => _performance?.WaitForImpact(key) ?? Task.CompletedTask;
    internal Vector2? ReleasePosition => _performance?.Origin;
    internal void MarkMiss() => _performance?.MarkMiss();

    public bool PlayAction(string clip, float speed = 1f)
    {
        if (!EnsureLoaded())
            return false;

        if (!float.IsFinite(speed) || speed <= 0f)
            speed = 1f;

        string animation = clip switch
        {
            LilyBattleVideo.AttackClip => LilySpineRig.Attack,
            LilyBattleVideo.SkillAndPowerClip => LilySpineRig.Cast,
            _ => clip,
        };
        if (_rig != null && _rig.HasAnimation(animation))
        {
            ActivateRig(animation, loop: false, holdEnd: false, speed, 0.0);
            return true;
        }

        LilyBattleVideo? target = LoadOrGetClip(clip);
        if (target == null)
            return false;

        ActivateVideo(target, clip, loop: false, holdEnd: false, speed: speed, startSeconds: 0.0);
        return true;
    }

    internal void Pray()
    {
        if (_rig==null || _activeClip=="prayer_loop" || !_rig.HasAnimation("prayer_loop")) return;
        _idlePhase=null;
        ActivateRig("prayer_loop",loop:true,holdEnd:false,1f,0);
    }

    public bool PlayDeath(float speed = 1f)
    {
        if (!EnsureLoaded())
            return false;

        if (_holdEnd)
            return true;

        if (!float.IsFinite(speed) || speed <= 0f)
            speed = 1f;

        if (_rig != null && _rig.HasAnimation(LilySpineRig.Death))
        {
            ActivateRig(LilySpineRig.Death, loop: false, holdEnd: true, speed, 0.0);
            return true;
        }

        LilyBattleVideo? deathVideo = LoadOrGetClip(LilyBattleVideo.DeathClip);
        if (deathVideo == null)
            return false;

        ActivateVideo(deathVideo, LilyBattleVideo.DeathClip, loop: false, holdEnd: true, speed: speed, startSeconds: 0.0);
        return true;
    }

    public void ReturnToIdle()
    {
        if (_rig != null)
        {
            if (_holdEnd && _activeClip == LilySpineRig.Death && _rig.HasAnimation(LilySpineRig.Revive))
            {
                // Resume at the actual floor contacts. A life-saving effect can
                // return the player before the last frame of the collapse.
                double recoveryStart = LilySpineRig.RecoveryPoint(_rig.TrackSeconds);
                ActivateRig(LilySpineRig.Revive, loop: false, holdEnd: false, _speed, recoveryStart);
                return;
            }
            string animation = _rig.HasAnimation(_idleAnimation) ? _idleAnimation : LilySpineRig.Idle;
            ActivateRig(animation, loop: true, holdEnd: false, 1f, InitialClockSeconds);
            return;
        }

        if (_idleVideo == null)
            return;

        double start = _idleVideo.Duration > 0
            ? ((InitialClockSeconds % _idleVideo.Duration) + _idleVideo.Duration) % _idleVideo.Duration
            : 0.0;
        ActivateVideo(_idleVideo, LilyBattleVideo.IdleClip, loop: true, holdEnd: false, speed: 1f, startSeconds: start);
    }

    internal void SetIdleAnimation(string animation)
    {
        if (_idleAnimation == animation)
            return;

        _idleAnimation = animation;
        if (_rig != null && _loop)
            ReturnToIdle();
    }

    private void ActivateRig(string animation, bool loop, bool holdEnd, float speed, double startSeconds)
    {
        if (_rig == null)
            return;

        RememberIdlePhase();
        _performance?.Finish();
        StopAudio();
        if (_activeVideo != null)
        {
            _activeVideo.Sprite.Visible = false;
            _activeVideo = null;
        }

        _activeClip = animation;
        _speed = speed;
        _loop = loop;
        _holdEnd = holdEnd;
        _rig.Play(animation, loop, speed, startSeconds, _idlePhase);
        _rig.Node.Visible = true;
    }

    private LilyBattleVideo? LoadOrGetClip(string clip)
    {
        if (_clips.TryGetValue(clip, out LilyBattleVideo? cached))
            return cached;

        LilyBattleVideo? loaded = LilyBattleVideo.TryOpenClip(clip, _layoutHeight);
        _clips[clip] = loaded;
        if (loaded != null)
        {
            loaded.Sprite.Name = $"LilyFrameSprite_{clip}";
            loaded.Sprite.Visible = false;
            AddChild(loaded.Sprite);
        }
        return loaded;
    }

    private void ActivateVideo(
        LilyBattleVideo video,
        string clip,
        bool loop,
        bool holdEnd,
        float speed,
        double startSeconds)
    {
        RememberIdlePhase();
        StopAudio();
        if (_rig != null)
            _rig.Node.Visible = false;
        if (_activeVideo != null && !ReferenceEquals(_activeVideo, video))
            _activeVideo.Sprite.Visible = false;

        _activeVideo = video;
        _activeClip = clip;
        _loop = loop;
        _holdEnd = holdEnd;
        _speed = speed;
        _clock = startSeconds;
        video.SetLayoutHeight(_layoutHeight);
        video.Sprite.Visible = true;
        video.Seek(_clock, _flip);
    }

    private void RememberIdlePhase()
    {
        if (_activeVideo == null && _loop && _rig?.GetLoopPhase() is double phase)
            _idlePhase = phase;
    }

    public override void _Process(double delta)
    {
        if (_activeVideo == null && _rig != null)
        {
            if (!_loop && !_holdEnd && _rig.ActionComplete())
            {
                if (_activeClip=="eleven") Pray();
                else ReturnToIdle();
            }
            _rig.EaseTransition((float)delta);
            return;
        }

        if (_activeVideo == null || !IsVisibleInTree())
        {
            StopAudio();
            return;
        }

        double duration = _activeVideo.Duration;
        if (duration <= 0)
            return;

        double next = _clock + delta * _speed;
        if (_loop)
        {
            _clock = ((next % duration) + duration) % duration;
        }
        else if (next >= duration)
        {
            if (_holdEnd)
            {
                _clock = duration;
                StopAudio();
            }
            else
            {
                ReturnToIdle();
                return;
            }
        }
        else
        {
            _clock = next;
        }

        try
        {
            _activeVideo.Seek(_clock, _flip);
            if (_clock < duration)
                SyncAudio(_activeVideo.GetAudio(), _clock, _speed);
        }
        catch (Exception ex)
        {
            GD.PrintErr($"[LilyAnimatedBody] Frame seek error ({_activeClip}): {ex.Message}");
            StopAudio();
        }
    }

    private void SyncAudio(AudioStream? stream, double clock, float speed)
    {
        if (stream == null)
        {
            StopAudio();
            return;
        }

        if (_audioPlayer == null || !GodotObject.IsInstanceValid(_audioPlayer))
        {
            _audioPlayer = new AudioStreamPlayer { Name = "LilyVideoAudio", Bus = "SFX" };
            AddChild(_audioPlayer);
        }

        if (!ReferenceEquals(_playingStream, stream) || clock < _lastAudioClock || Math.Abs(_audioSpeed - speed) > 0.01f)
        {
            _playingStream = stream;
            _audioPlayer.Stream = stream;
            _audioSpeed = speed;
            _audioPlayer.PitchScale = speed;
            _audioPlayer.Play((float)clock);
        }
        else if (_audioPlayer.Playing)
        {
            double pos = _audioPlayer.GetPlaybackPosition();
            if (Math.Abs(pos - clock) > 0.08 * _audioSpeed)
                _audioPlayer.Seek((float)clock);
        }

        _lastAudioClock = clock;
    }

    private void StopAudio()
    {
        if (_audioPlayer != null && GodotObject.IsInstanceValid(_audioPlayer))
            _audioPlayer.Stop();
        _playingStream = null;
        _lastAudioClock = 0.0;
    }

    public override void _Notification(int what)
    {
        if (what == NotificationPredelete)
        {
            StopAudio();
            foreach (LilyBattleVideo? video in _clips.Values)
                video?.Dispose();
            _clips.Clear();
            _idleVideo = null;
            _activeVideo = null;
        }
    }
}
