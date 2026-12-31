using Godot;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using static Godot.Mathf;

namespace Lily.Visuals;

/// <summary>A non-interactive portrait attached to a single illustrated actor.</summary>
internal sealed partial class LilyCameo : Node2D
{
    private const string Folder = "res://lily/images/ui/atelier/";
    private const string VideoFolder = "res://lily/videos/";
    private const int MaxCachedClips = 8;
    private const uint MagicLbv2 = 0x3256424C; // "LBV2", little-endian
    private const string CreditText = "@Gosari542";
    private const int CreditFontSize = 14;
    private static readonly Color CreditColor = new(0.95f, 0.93f, 0.98f, 0.88f);
    private static readonly Color CreditOutline = new(0.14f, 0.11f, 0.22f, 0.72f);
    private const int TileW = 520, TileH = 400, TilePad = 6, AtlasCols = 7;
    private const int CellW = TileW + TilePad * 2, CellH = TileH + TilePad * 2;
    private const float TileScale = TileW / 400f;
    private static readonly int[][] MoodTiles =
    [
        [1, 7, 21],          // Calm
        [0, 23, 28],         // Warm
        [8, 16, 26, 36],     // Brave
        [33],                // Sleep
        [12, 20],            // Surprised
        [14, 17, 18],        // Resolve
        [25, 15],            // Pained
        [35, 9],             // Scent
        [3, 5, 6, 24, 27],   // Cheer
        [4, 10, 13],         // Stern
        [11, 29, 30],        // Memory
        [32, 19, 31],        // Tender
        [22],                // Drowsy
        [37],                // Reverie
        [34, 2],             // Waking
    ];
    private static readonly Dictionary<Score, int> ScoreTile = BuildScoreTiles();
    private static Texture2D? _faces, _frame;
    private static Font? _creditFont;
    private LilyAnimatedBody _body = null!;
    private NCreature? _creature;
    private Expression _mood;
    private int _tile;
    private float _opening, _breath;
    private int? _lookingTile;
    private float _tilt, _fromTilt, _zoom, _fromZoom, _turn, _turnTime;
    private double _clipTime;
    private bool _clipDone = true;
    private CameoClip? _activeClip;
    private readonly Dictionary<int, CameoClip?> _clipCache = new();
    private readonly List<int> _clipLru = new(MaxCachedClips + 1);
    private bool _combat;
    private bool _merchant;
    private bool _overHand;
    private Vector2 _lastSpot;
    private Vector2 _offset;
    private Vector2? _pointer;
    private readonly Vector2[] _oval = new Vector2[96];
    private readonly Vector2[] _uv = new Vector2[96];
    private readonly Color[] _alpha = new Color[1];
    private readonly List<Rect2> _tips = new(8);

    private static Dictionary<Score, int> BuildScoreTiles()
    {
        var map = new Dictionary<Score, int>();
        var counters = new int[MoodTiles.Length];
        foreach (Score score in Enum.GetValues<Score>())
        {
            if (score == Score.None) continue;
            int moodIdx = (int)score.Face();
            int[] pool = MoodTiles[moodIdx];
            map[score] = pool[counters[moodIdx]++ % pool.Length];
        }
        return map;
    }

    private static int PickTile(Expression mood, Score score) =>
        score != Score.None && ScoreTile.TryGetValue(score, out int tile) ? tile : MoodTiles[(int)mood][0];

    private static (float Angle, float Zoom) TargetOptics(Expression mood, int tile)
    {
        var (rawAngle, rawZoom) = Optics[(int)mood];
        float nudge = MoodTiles[(int)mood].Length > 1 ? ((tile % 3) - 1) * 2.2f : 0f;
        float angle = Clamp(rawAngle + nudge, -8f, 8f);
        float zoom = Clamp(Max(1f, rawZoom), 1f, 1.055f);
        return (angle, zoom);
    }

    private Vector2 ClearOfTips(Vector2 spot, Vector2 size, float span, float unit)
    {
        if (!_combat || NGame.Instance?.HoverTipsContainer is not { } parent) return spot;
        // Card tips may flow into another column. A set's own bounds don't
        // enclose it. Measure each displayed item in the portrait's canvas.
        _tips.Clear();
        for (int n=0;n<parent.GetChildCount();n++)
        {
            if (parent.GetChild(n) is not NHoverTipSet set ||
                !set.IsVisibleInTree() || set.IsQueuedForDeletion()) continue;
            for (int j=0;j<set.GetChildCount();j++)
            {
                var column=set.GetChild(j);
                for (int k=0;k<column.GetChildCount();k++)
                    if (column.GetChild(k) is Control c && c.IsVisibleInTree() && !c.IsQueuedForDeletion())
                        _tips.Add((c.GetGlobalTransformWithCanvas()*new Rect2(Vector2.Zero,c.Size)).Grow(4*unit));
            }
        }
        if (_tips.Count == 0) return spot;
        var half = new Vector2(.47f,.35f)*span;
        Vector2 best=spot;
        float loss=float.MaxValue;
        void Consider(Vector2 center)
        {
            center=center.Clamp(new Vector2(half.X+7,126*unit+half.Y),size-half-Vector2.One*7);
            Rect2 bounds=new(center-half,2*half);
            float cost=spot.DistanceSquaredTo(center);
            foreach (var tip in _tips) cost+=1500*bounds.Intersection(tip).Area;
            if (cost<loss) { loss=cost; best=center; }
        }
        Consider(spot);
        if (loss==0) return best;
        foreach (var tip in _tips)
        {
            Consider(new(spot.X,tip.Position.Y-half.Y));
            Consider(new(tip.Position.X-half.X,spot.Y));
            Consider(new(tip.End.X+half.X,spot.Y));
            Consider(new(tip.End.X+half.X,126*unit+half.Y));
            Consider(new(tip.Position.X-half.X,126*unit+half.Y));
        }
        return best;
    }

    public override void _Input(InputEvent input)
    {
        // Positions from the viewport stay in the same stretched canvas as
        // the room. This also works for embedded and offscreen viewports.
        if (!_combat && input is InputEventMouseMotion motion)
            _pointer = motion.Position;
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMMouseExit || what == NotificationWMWindowFocusOut)
            _pointer = null;
        else if (what == NotificationPredelete)
            DisposeClips();
    }

    private CameoClip? GetOrOpenClip(int tile)
    {
        if (_clipCache.TryGetValue(tile, out CameoClip? cached))
        {
            _clipLru.Remove(tile);
            _clipLru.Add(tile);
            return cached;
        }

        string path = $"{VideoFolder}lily_cameo_{tile:00}.lbv";
        CameoClip? opened = CameoClip.TryOpen(path);
        _clipCache[tile] = opened;
        _clipLru.Add(tile);
        while (_clipLru.Count > MaxCachedClips)
        {
            int oldest = _clipLru[0];
            _clipLru.RemoveAt(0);
            if (_clipCache.Remove(oldest, out CameoClip? victim))
                victim?.Dispose();
        }
        return opened;
    }

    private void DisposeClips()
    {
        _activeClip = null;
        foreach (CameoClip? clip in _clipCache.Values)
            clip?.Dispose();
        _clipCache.Clear();
        _clipLru.Clear();
    }

    /// <summary>Lightweight LBV2 WebP frame reader for oval cameo playback (no orphan Sprite2D/audio nodes).</summary>
    private sealed class CameoClip : IDisposable
    {
        private readonly record struct Frame(uint TimeUs, uint Size, ulong Offset);

        private readonly Godot.FileAccess _file;
        private readonly Frame[] _frames;
        private readonly Image _image = new();
        private readonly ImageTexture _texture = new();
        private int _index = -1;
        private Vector2I _size;

        internal double Duration { get; }
        internal ImageTexture Texture => _texture;

        internal static CameoClip? TryOpen(string path)
        {
            if (!Godot.FileAccess.FileExists(path))
                return null;
            Godot.FileAccess? file = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Read);
            if (file == null)
                return null;

            try
            {
                ulong length = file.GetLength();
                if (length < 24 || file.Get32() != MagicLbv2)
                    throw new InvalidDataException($"Invalid LBV2 header in {path}");

                uint count = file.Get32();
                uint durationUs = file.Get32();
                _ = file.Get32(); // refHeight
                uint audioBytes = file.Get32();
                _ = file.Get32(); // reserved

                ulong previousEnd = 24UL + 24UL * count;
                if (count == 0 || count > 256 || durationUs == 0 || length < previousEnd + audioBytes)
                    throw new InvalidDataException($"Invalid LBV2 metadata in {path}");

                ulong endOfFrames = length - audioBytes;
                var frames = new Frame[count];
                for (int i = 0; i < frames.Length; i++)
                {
                    uint timeUs = file.Get32();
                    _ = file.Get32(); // x
                    _ = file.Get32(); // y
                    uint size = file.Get32();
                    ulong offset = file.Get64();
                    if ((i == 0 ? timeUs != 0 : timeUs <= frames[i - 1].TimeUs)
                        || offset != previousEnd || size == 0 || offset > endOfFrames
                        || size > endOfFrames - offset || timeUs >= durationUs)
                        throw new InvalidDataException($"Invalid LBV2 frame entry {i} in {path}");
                    frames[i] = new Frame(timeUs, size, offset);
                    previousEnd = offset + size;
                }

                var clip = new CameoClip(file, frames, durationUs / 1_000_000.0);
                clip.Seek(0.0);
                return clip;
            }
            catch (Exception ex)
            {
                if (IsInstanceValid(file))
                    file.Dispose();
                GD.PrintErr($"[LilyCameo] {path}: {ex.Message}");
                return null;
            }
        }

        private CameoClip(Godot.FileAccess file, Frame[] frames, double duration)
        {
            _file = file;
            _frames = frames;
            Duration = duration;
        }

        internal void Seek(double seconds)
        {
            double clamped = Math.Clamp(seconds, 0.0, Math.Max(0.0, Duration - 0.000001));
            uint time = (uint)Math.Round(clamped * 1_000_000);
            int left = 0, right = _frames.Length;
            while (left + 1 < right)
            {
                int mid = (left + right) / 2;
                if (_frames[mid].TimeUs <= time)
                    left = mid;
                else
                    right = mid;
            }
            if (left == _index)
                return;

            Frame frame = _frames[left];
            _file.Seek(frame.Offset);
            if (_image.LoadWebpFromBuffer(_file.GetBuffer(frame.Size)) != Error.Ok)
                return;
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

        public void Dispose()
        {
            _file.Dispose();
            _image.Dispose();
            _texture.Dispose();
        }
    }
    internal static void Attach(LilyAnimatedBody actor)
    {
        string name = actor.Name.ToString();
        if (name is not ("LilyCombatBody" or "LilyRestBody" or "LilyMerchantBody" or "LilyFakeMerchantBody"))
            return;
        var node = new LilyCameo
        {
            Name = "LilyCameo", _body = actor,
            _combat = name == "LilyCombatBody",
            _merchant = name.Contains("Merchant", StringComparison.Ordinal),
            Visible = false, ZIndex = 5,
            TextureFilter = TextureFilterEnum.LinearWithMipmaps
        };
        if (node._combat)
        {
            for (Node? p = actor.GetParent(); p != null; p = p.GetParent())
                if (p is NCreature c) { node._creature = c; break; }
        }
        actor.AddChild(node);
    }

    public override void _Ready()
    {
        for (int i = 0; i < _oval.Length; i++)
        {
            float a = Tau * i / _oval.Length;
            _oval[i] = new Vector2(167 * Cos(a), 121 * Sin(a));
        }
    }

    private static void EnsureTextures()
    {
        // Defer large cameo atlas decoding until first hover so combat room entry stays fast.
        if (!IsInstanceValid(_faces))
            _faces = GD.Load<Texture2D>(Folder + "cameo_photos.webp");
        if (!IsInstanceValid(_frame))
            _frame = GD.Load<Texture2D>(Folder + "cameo_rim.png");
        if (!IsInstanceValid(_creditFont))
            _creditFont = new SystemFont { FontNames = ["Arial"], Fallbacks = [ThemeDB.FallbackFont] };
    }

    private (Expression Mood, Score Card)? Hover()
    {
        if (!_body.IsVisibleInTree() || !_body.UsesOpenBone || _body.ActiveClip == LilySpineRig.Death ||
            NMapScreen.Instance?.IsOpen == true ||
            MegaCrit.Sts2.Core.Nodes.NGame.Instance?.FeedbackScreen?.Visible == true ||
            MegaCrit.Sts2.Core.Nodes.Screens.Overlays.NOverlayStack.Instance?.ScreenCount > 0 ||
            MegaCrit.Sts2.Core.Nodes.Screens.Capstones.NCapstoneContainer.Instance?.InUse == true) return null;
        if (_combat)
        {
            if (_creature is not { } creature || !IsInstanceValid(creature) ||
                creature.Entity?.IsAlive != true || creature.Entity.Player is not { } player)
                return null;
            var hand = NPlayerHand.Instance;
            if (hand != null && hand.InCardPlay ||
                MegaCrit.Sts2.Core.Nodes.CommonUi.NControllerManager.Instance?.IsUsingDirectionalNavigation == true)
                return null;
            if (hand?.FocusedHolder?.CardModel is { } card && card.Owner == player)
            {
                var score = LilyScores.Find(card);
                if (score != Score.None) return (score.Face(), score);
            }
            if (!creature.IsFocused) return null;
            return _body.ActiveClip switch
            {
                LilySpineRig.LowHealth or LilySpineRig.Hurt => (Expression.Pained, Score.None),
                LilySpineRig.Attack => (Expression.Resolve, Score.None),
                _ => (Expression.Warm, Score.None)
            };
        }

        if (_merchant && NMerchantRoom.Instance?.Inventory?.IsOpen == true) return null;
        // The stock merchant and camp figurines do not own a combat hitbox.
        // Keep the pointer test local so a flipped or rescaled player also works.
        var pointer = _pointer ?? GetViewport().GetMousePosition();
        var mouse = (_body.GetGlobalTransformWithCanvas().AffineInverse() * pointer) / Max(1, _body.LayoutHeight);
        float x = _body.FacingLeft ? -mouse.X : mouse.X;
        float y = mouse.Y;
        bool hit = _merchant ?
            (x is > -.25f and < .26f && y is > -.96f and < .015f) :
            (x is > -.29f and < .32f && y is > -.84f and < .028f);
        return !hit ? null : _merchant ? (Expression.Scent, Score.None) : (Expression.Sleep, Score.None);
    }

    public override void _Process(double delta)
    {
        var next = Hover();
        float dt = Min(.08f, (float)delta);
        if (next == null && _opening <= 0) return;
        if (next != null) EnsureTextures();
        if (_opening <= 0 && next is { } start)
        {
            _mood = start.Mood;
            _tile = PickTile(start.Mood, start.Card);
            _overHand = false;
            _breath = 0;
            _lookingTile = null;
            _tilt = 1;
            _zoom = 1f;
        }
        if (next is { } target)
        {
            int nextTile = PickTile(target.Mood, target.Card);
            if (_lookingTile != nextTile)
            {
                _turnTime = _lookingTile.HasValue ? .32f :
                    target.Mood switch
                    {
                        Expression.Drowsy => .47f, Expression.Reverie => .51f,
                        Expression.Cheer or Expression.Surprised => .22f, _ => .35f
                    };
                _lookingTile = nextTile;
                _mood = target.Mood;
                _tile = nextTile;
                _fromTilt = _tilt;
                _fromZoom = _zoom;
                _turn = 0;
                _activeClip = GetOrOpenClip(_tile);
                _clipTime = 0.0;
                _clipDone = _activeClip == null;
                _activeClip?.Seek(0.0);
            }
        }
        if (_activeClip != null && !_clipDone)
        {
            _clipTime += dt;
            if (_clipTime >= _activeClip.Duration)
            {
                _activeClip.Seek(_activeClip.Duration);
                _clipDone = true;
            }
            else
            {
                _activeClip.Seek(_clipTime);
            }
        }
        if (_lookingTile is { } goalTile)
        {
            var (goalAngle, goalZoom) = TargetOptics(_mood, goalTile);
            _turn = MoveToward(_turn, 1, dt / _turnTime);
            float ease = SmoothStep(0, 1, _turn);
            _tilt = Lerp(_fromTilt, goalAngle, ease);
            _zoom = Lerp(_fromZoom, goalZoom, ease);
        }
        _opening = MoveToward(_opening, next.HasValue ? 1 : 0, dt / (next.HasValue ? .26f : .149f));
        Visible = _opening > .002f;
        if (!Visible)
        {
            if (next == null)
            {
                _lookingTile = null;
                _activeClip = null;
                _clipTime = 0.0;
                _clipDone = true;
            }
            return;
        }
        _breath += dt;
        var world = _body.GetGlobalTransformWithCanvas();
        var feet = world.Origin;
        var size = GetViewport().GetVisibleRect().Size;
        float unit = Min(size.X / 1920f, size.Y / 1080f);
        var h = _body.LayoutHeight * world.Y.Length();
        var span = (_combat ? 298 : 312)*unit;
        float side = _body.FacingLeft ? 1 : -1;
        float margin = span*.48f;
        float dx = .326f*h + span*.49f;
        var spot = feet + new Vector2(dx*side, -h * (_combat ? .67f : .65f));
        if (spot.X < margin || spot.X > size.X - margin)
            spot.X = feet.X - dx*side;
        spot.X = Clamp(spot.X, margin+7, size.X-margin-7);
        spot.Y = Clamp(spot.Y, .13f*size.Y+span*.36f, size.Y-span*.41f);
        if (_combat && next.HasValue && NPlayerHand.Instance?.FocusedHolder?.CardModel != null)
            _overHand = true;
        if (_overHand) spot.Y = 238*unit;
        float u = _opening - 1f;
        float pop = 1 + u*u*(1.23f+2.23f*u);
        float scale = span/400f*(.74f+.26f*pop);
        float fold = .43f+.57f*pop;
        spot += unit*new Vector2((1-pop)*42*(-side), (1-pop)*26 + 4*Sin(2.9f*_breath));
        if (next.HasValue) _lastSpot=spot=ClearOfTips(spot,size,span,unit);
        else spot=_lastSpot;
        // Cancel the parent's negative horizontal scale and respect UI stretch.
        var local = world.AffineInverse();
        Transform = local * new Transform2D(new Vector2(scale,0), new Vector2(0,scale*fold),spot);
        Modulate = new Color(1,1,1,SmoothStep(0,.64f,_opening));
        _offset = new Vector2(Sin(2.19f * _breath) * 1.86f, Sin(3.09f * _breath) * 1.57f);
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_frame == null || _faces == null) return;
        // Keep the aperture and pearls stationary while the photo tilts gently.
        float tilt = DegToRad(_tilt + .47f * Sin(2.13f * _breath));
        float zoom = Max(1f, _zoom);
        Texture2D tex;
        Vector2 center;
        Vector2 texSize;
        if (_activeClip != null && !_clipDone && IsInstanceValid(_activeClip.Texture))
        {
            // Play the 0.5s clip inside the same oval/transform before swapping seamlessly to the static atlas tile.
            tex = _activeClip.Texture;
            center = new Vector2(TileW * .5f, TileH * .5f);
            texSize = tex.GetSize();
        }
        else
        {
            int col = _tile % AtlasCols;
            int row = _tile / AtlasCols;
            tex = _faces;
            center = new Vector2(col * CellW + TilePad + TileW * .5f, row * CellH + TilePad + TileH * .5f);
            texSize = _faces.GetSize();
        }
        var sample = new Transform2D(tilt, Vector2.Zero);
        for (int i = 0; i < _oval.Length; i++)
            _uv[i] = (center + (sample * ((_oval[i] - _offset) * TileScale)) / zoom) / texSize;
        _alpha[0] = Colors.White;
        DrawPolygon(_oval, _alpha, _uv, tex);
        DrawTexture(_frame, new Vector2(-200, -154));
        // Small moving pearl catches on opposite sides of the rim.
        for(int i=0;i<2;i++)
        {
            float a=_breath*.78f+Pi*i+.31f;
            var middle=new Vector2(172*Cos(a),126*Sin(a));
            float shimmer=Pow(.5f+.5f*Sin(_breath*4.3f+i*1.7f),3);
            var color=new Color(1,.976f,.92f,.91f*shimmer);
            DrawLine(middle-Vector2.Right*8,middle+Vector2.Right*8,color,1.84f,true);
            DrawLine(middle-Vector2.Up*12,middle+Vector2.Up*12,color,1.56f,true);
            DrawCircle(middle,3.4f,color);
        }
        if (_creditFont != null)
        {
            float creditWidth = _creditFont.GetStringSize(CreditText, fontSize: CreditFontSize).X;
            var creditPos = new Vector2(190f - creditWidth, 146f);
            DrawStringOutline(_creditFont, creditPos, CreditText, HorizontalAlignment.Left, -1, CreditFontSize, 3, CreditOutline);
            DrawString(_creditFont, creditPos, CreditText, HorizontalAlignment.Left, -1, CreditFontSize, CreditColor);
        }
    }
}
