using Godot;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using static Godot.Mathf;
using static Lily.Visuals.Plate;

namespace Lily.Visuals;

/// <summary>
/// Stage coordinates are the authored Spine plane, origin at the feet. A card
/// draws into two persistent canvas layers. Nothing is scheduled on the combat
/// clock and the picture never consumes a combat roll or holds an enemy node.
/// </summary>
internal sealed partial class LilyPerformance
{
    private const string Atlas = "res://lily/images/ui/atelier/enamel.png";
    private static Texture2D? _bank, _encore;
    private readonly LilySpineRig _rig;
    private readonly MegaSprite _sprite;
    private readonly LilyFxLayer _back;
    private readonly LilyFxLayer _front;
    private LilyFxLayer _canvas = null!;
    private Vector2[] _world = [];
    private Vector2[] _ground = [];
    private Vector2[] _targets = [];
    private Score _key;
    private Color _shadow, _light, _edge;
    private int _rank;
    private float _t, _beat, _impact, _duration, _opacity;
    private Vector2 _hand, _release;
    private bool _released, _live;
    private bool _missed;
    internal void MarkMiss() => _missed = true;
    private float _bannerHit = -10;

    internal bool MarkBannerHit()
    {
        if (_key != Score.NonexistentWarZone || _bannerHit >= 0) return false;
        _bannerHit = _rig.TrackSeconds;
        return true;
    }
    private bool _behind;
    private readonly Vector2[] _path = new Vector2[33];
    private readonly Color[] _ramp = new Color[33];
    private readonly Vector2[] _tri = new Vector2[3];
    private static readonly Color White = Godot.Colors.White;
    private static readonly Color Pearl = new("fff9e8");
    private static readonly Color Gold = new("ffc684");
    private static readonly Color Blue = new("89d6ff");
    private static readonly Color Rose = new("ff8ab4");
    private static readonly Color Blackberry = new("241638");
    private static readonly Vector2 Feet = new(0, -9);
    private static readonly Vector2 HeartPoint = new(0, -395);
    private static readonly Vector2 BodyCenter = new(0, -311);
    private Vector2 Aim => _targets[0];
    private Vector2 Source => _key.HasFire() && (_t < _beat + .135f || (_key is Score.Panic or Score.Shoot) && _t<.96f)
        ? _hand : _released ? _release : _hand;

    internal LilyPerformance(LilyAnimatedBody actor, LilySpineRig rig)
    {
        _rig = rig;
        _sprite = new MegaSprite(rig.Node);
        _bank ??= GD.Load<Texture2D>(Atlas);
        _encore ??= GD.Load<Texture2D>("res://lily/images/ui/atelier/encore.png");
        _back = new LilyFxLayer(this, true) { Name = "LilyBackdrop" };
        _front = new LilyFxLayer(this, false) { Name = "LilyPerformance", ZIndex = 3 };
        actor.AddChild(_back);
        // Keep the FX at the combat container's depth. A negative z puts it
        // underneath opaque room scenery. Sibling order places it behind Spine.
        actor.MoveChild(_back, rig.Node.GetIndex());
        actor.AddChild(_front);
        Finish();
    }

    internal void Start(Score key, int upgrades, Vector2[] targets, Vector2[]? ground, bool live)
    {
        _key = key;
        _t = 0;
        _released = false;
        _live = live;
        _missed = false;
        _beatHeard = _accentHeard = false;
        _echo=0;
        _bannerHit = -10;
        _rank = Clamp(upgrades, 0, 6);
        _world = targets;
        _ground = ground ?? [];
        _targets = new Vector2[Max(1, targets.Length)];
        (_shadow, _light, _edge) = key.Colors();
        (_duration, _beat, _impact, _) = key.Cues();
        _front.Visible = _back.Visible = true;
        _front.SetProcess(true);
        Advance();
    }

    internal void Finish()
    {
        _key = Score.None;
        _front.Visible = _back.Visible = false;
        _front.SetProcess(false);
        _front.QueueRedraw();
        _back.QueueRedraw();
        ResolveLead();
    }

    internal Vector2? Origin => _key!=Score.None && _released && _front.IsInsideTree() &&
        (!_key.HasFire() || _t<.96f) ? _front.ToGlobal(Source) : null;

    internal void Advance()
    {
        if (_key == Score.None) return;
        _back.Transform = _front.Transform = _rig.Node.Transform;
        _t = _rig.TrackSeconds;
        _opacity = In(.015f, .16f) * (1f - In(_duration - .32f, _duration - .025f));
        if (_world.Length == 0) _targets[0] = BodyCenter;
        for (int i = 0; i < _world.Length; i++)
            _targets[i] = _front.ToLocal(_world[i]);

        var transform = _sprite.GetGlobalBoneTransform(_key == Score.Rpg ? "comet_tip" : _key.HasFire() ? "hand_muzzle" : "spray_3");
        _hand = transform is { } xf ? _front.ToLocal(xf.Origin) : new Vector2(172, -471);
        if (!_released)
        {
            _release = _hand;
            _released = _t >= _beat;
        }
        _front.QueueRedraw();
        _back.QueueRedraw();
        SoundAndResolve();
    }

    internal void Paint(LilyFxLayer layer, bool behind)
    {
        if (_key == Score.None || _opacity < .002f || _bank == null) return;
        _canvas = layer;
        _behind = behind;
        if (_behind) Atmosphere();
        if (_missed && _t >= _beat)
        {
            if (!_behind)
            {
                var away = Aim + V(41,-151);
                Ribbon(Source,away,_beat-.015f,.129f,55,5,Feather);
                Stamp(Flash,away,296,Pulse(_beat,_beat+.079f,_beat+.26f),-.45f,.151f,_edge);
                Highlights();
            }
            layer.DrawSetTransform(Vector2.Zero);
            return;
        }
        DrawShot();
        if (!_behind) Highlights();
        layer.DrawSetTransform(Vector2.Zero);
    }

    private static Vector2 V(float x, float y) => new(x, y);
    private static Vector2 Ray(float angle, float radius) => Vector2.FromAngle(angle) * radius;
    private static float Sat(float x) => Clamp(x, 0f, 1f);
    private static float Ease(float x) { x = Sat(x); return x * x * (3f - 2f * x); }
    private float In(float start, float end) => Ease((_t - start) / (end - start));
    private float Rise(float start, float span) => 1f - Pow(1f - Sat((_t - start) / span), 3f);
    private float Pop(float start, float span, float overshoot = 1.32f)
    {
        float x = Sat((_t - start) / span) - 1;
        return 1 + x * x * (overshoot + x * (overshoot + 1));
    }
    private float Hold(float a, float b, float c, float d) => In(a, b) * (1 - In(c, d));
    private float Pulse(float a, float b, float c) => Hold(a, b, b, c);
    private static float Hash(int i)
    {
        uint k = (uint)i + 0x79c593e9;
        k = (k ^ (k >> 16)) * 0x7feb352d;
        k = (k ^ (k >> 15)) * 0x846ca68b;
        return ((k ^ (k >> 16)) & 0xffffff) / 16777216f;
    }
    private static Vector2 Curve(Vector2 p, Vector2 a, Vector2 b, Vector2 q, float t)
    {
        float s = 1 - t;
        return p * (s*s*s) + a * (3*s*s*t) + b * (3*s*t*t) + q * (t*t*t);
    }

    private void Stamp(Plate tile, Vector2 center, float span, float alpha = 1f, float angle = 0f,
        float aspect = 1f, Color? tint = null)
    {
        if (alpha * _opacity < .005f || Abs(span) < .24f || Abs(aspect) < .001f) return;
        Color color = tint ?? White;
        color.A *= Sat(alpha * _opacity);
        var scale = V(span / 320f, Abs(span) * aspect / 320f);
        _canvas.DrawSetTransform(center, angle, scale);
        var atlas=JudgmentArt.PlateTexture((int)tile<64?_bank!:_encore!,tile,out var cell);
        _canvas.DrawTextureRectRegion(atlas,new Rect2(-160,-160,320,320),new Rect2(cell,V(320,320)),color);
    }

    private void Shine(Vector2 p, float radius, float alpha, Color? color = null, float ratio = 1) =>
        Stamp(Halo, p, radius, alpha, 0, ratio, color ?? _light);

    private void Spark(Vector2 p, float r, float v, float a = 0, Color? color = null)
    {
        Stamp(Star, p, r * 2.35f, v, a, 1, color ?? _edge);
        Stamp(Bloom, p, r, v, a, .81f);
    }

    private void Line(Vector2 p, Vector2 q, Color c, float width, float alpha)
    {
        if (alpha * _opacity < .005f || width <= .03f) return;
        c.A *= Sat(alpha * _opacity);
        _canvas.DrawSetTransform(Vector2.Zero);
        _canvas.DrawLine(p, q, c, width, true);
    }

    private void Triangle(Vector2 a, Vector2 b, Vector2 c, Color shade, float alpha)
    {
        if (alpha * _opacity < .005f) return;
        // At the very first subframe of a split flash two tips coincide.
        // Keep coordinates local for the triangulator, and reject slivers
        // whose altitude is already below a fraction of a screen pixel.
        Vector2 ab = b-a, ac = c-a;
        float area2 = ab.Cross(ac);
        float span = Max(ab.Length(), Max(ac.Length(), (c-b).Length()));
        if (!float.IsFinite(area2) || Abs(area2) <= Max(.5f, .17f*span)) return;
        _tri[0] = Vector2.Zero;
        _tri[1] = area2 > 0 ? ab : ac;
        _tri[2] = area2 > 0 ? ac : ab;
        _canvas.DrawSetTransform(a);
        shade.A *= Sat(alpha * _opacity);
        _canvas.DrawColoredPolygon(_tri, shade);
    }

    /// <summary>A traveling, tapered path with a colored penumbra and a white-hot moving front.</summary>
    private void Silk(Vector2 p, Vector2 a, Vector2 b, Vector2 q, float start, float end,
        float width, float alpha, Color? ink = null)
    {
        start = Sat(start); end = Sat(end);
        if (alpha * _opacity < .01f || end - start < .003f) return;
        _canvas.DrawSetTransform(Vector2.Zero);
        for (int i = 0; i < _path.Length; i++)
        {
            float f = i / 32f;
            _path[i] = Curve(p, a, b, q, Lerp(start, end, f));
            var c = (ink ?? _light).Lerp(_edge, f*.68f);
            c.A = Sat(alpha * _opacity * (1f - Pow(Abs(1 - 2*f), 2f)) * (.37f + f*.84f));
            _ramp[i] = c;
        }
        _canvas.DrawPolylineColors(_path, _ramp, width, true);
        if (width < 2.9f) return;
        for (int i = 0; i < _ramp.Length; i++)
            _ramp[i] = new Color(Pearl, _ramp[i].A * .91f);
        _canvas.DrawPolylineColors(_path, _ramp, Max(.86f, width*.24f), true);
    }
}

/// <summary>Use child order for updates and z for drawing so the final wrist is available on this frame.</summary>
internal sealed partial class LilyFxLayer : Node2D
{
    private readonly LilyPerformance? _owner;
    private readonly bool _back;
    public LilyFxLayer() { }
    internal LilyFxLayer(LilyPerformance owner, bool back)
    {
        _owner = owner;
        _back = back;
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
    }

    public override void _Ready() => SetProcess(!_back);
    public override void _ExitTree() { if (!_back) _owner?.LeaveStage(); }
    public override void _Process(double delta) => _owner?.Advance();
    public override void _Draw() => _owner?.Paint(this, _back);
}
