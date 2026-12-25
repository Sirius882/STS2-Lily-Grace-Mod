using Godot;
using static Godot.Mathf;
using static Lily.Visuals.Plate;

namespace Lily.Visuals;

/// <summary>All cues follow the actor clock. The mix never reads the run's RNG.</summary>
internal static class LilySounds
{
    internal const string Folder = "res://lily/audio/encore/";
    private static readonly Dictionary<string, AudioStream> Clips = new(StringComparer.Ordinal);
    internal static event Action<string, float>? Emitted;

    internal static AudioStreamPlayer? Play(Node parent, string id, float gain = -.9f)
    {
        if (!GodotObject.IsInstanceValid(parent) || !parent.IsInsideTree()) return null;
        if (!Clips.TryGetValue(id, out var stream))
        {
            string path = id=="repeat" ? LilySpineRig.GunshotPath : Folder + id + ".ogg";
            if (!ResourceLoader.Exists(path))
            {
                GD.PushWarning("[Lily] Missing cue " + id);
                return null;
            }
            stream = GD.Load<AudioStream>(path);
            if (stream == null) return null;
            Clips.Add(id, stream);
        }
        var player = new AudioStreamPlayer
        {
            Name = "LilySound_" + id, Stream = stream, Bus = "SFX", VolumeDb = gain,
        };
        parent.AddChild(player);
        player.Finished += player.QueueFree;
        player.Play();
        if (player.Playing) Emitted?.Invoke(id, gain);
        return player;
    }

    internal static string Accent(Score score) => score switch
    {
        Score.Rpg => "blast",
        Score.StationPutsch or Score.PiercingRound or Score.Extraction => "shard",
        Score.IvoryGatekeeper => "paw",
        Score.PhantasmsEnd or Score.FinalAct or Score.RequiemInADream or
            Score.RestInEndlessLight or Score.Encirclement => "chord",
        _ => "contact"
    };
}

internal sealed partial class LilyPerformance
{
    private bool _beatHeard, _accentHeard;
    private int _echo;
    private TaskCompletionSource? _contactPoint;
    private float _resumeAt;
    internal void LeaveStage() => ResolveLead();
    private void ResolveLead()
    {
        var source=_contactPoint;
        _contactPoint=null;
        source?.TrySetResult();
    }

    internal async Task WaitForImpact(Score key)
    {
        if (!_live || key!=_key || !_front.IsInsideTree()) return;
        // Cards that immediately take over the screen get to finish their
        // gesture before a deck selection or an enemy turn can cover it.
        _resumeAt=key switch
        {
            Score.ExecuteTheWarCriminals => 1.45f,
            Score.GuiltyVerdict => 1.13f,
            Score.CherishYourInstrument => 1.18f,
            Score.MetasIntervention => 1.1f,
            _ => _impact
        };
        if (_t+.0001f>=_resumeAt) return;
        var source=_contactPoint=new TaskCompletionSource();
        // Never strand an action during a scene change or a disabled actor.
        var safety=_front.GetTree().CreateTimer(_resumeAt+1.1f);
        void Release() => source.TrySetResult();
        safety.Timeout+=Release;
        try { await source.Task; }
        finally
        {
            if (GodotObject.IsInstanceValid(safety)) safety.Timeout-=Release;
            if (ReferenceEquals(source,_contactPoint)) _contactPoint=null;
        }
    }

    private void SoundAndResolve()
    {
        if (!_beatHeard && _t+.0001f>=_beat)
        {
            _beatHeard=true;
            // The seven lily_fire events already belong to the Spine track.
            if (!_key.HasFire()) LilySounds.Play(_rig.Node,_key.ToString(),-2.4f);
        }
        if (!_live && !_accentHeard && _t+.0001f>=_impact)
        {
            _accentHeard=true;
            if (_key.NativeAttack() || _key is Score.Rpg or Score.Shoot or Score.StationPutsch or
                Score.BlindShot or Score.Extraction or Score.RequiemInADream or Score.RestInEndlessLight)
                LilySounds.Play(_rig.Node,LilySounds.Accent(_key),_key==Score.Rpg?-1:-5);
        }
        // The gallery has no DamageResult stream. Mirror the spacing of the
        // real three-hit upgraded Panic instead of sounding only the first ray.
        if (!_live && _key==Score.Panic && _echo<(_rank>0?2:1) &&
            _t+.0001f>=(_echo==0?.7f:.91666f))
        {
            _echo++;
            LilySounds.Play(_rig.Node,"repeat",-3.4f);
            LilySounds.Play(_rig.Node,"contact",-6.8f);
        }
        if (_contactPoint!=null && _t+.0001f>=_resumeAt) ResolveLead();
    }
}

/// <summary>Per-receiver accents survive both the next hit and the caster's return to idle.</summary>
internal sealed partial class LilyContact : Node2D
{
    private float _age, _angle;
    private Vector2 _origin;
    private Color _core, _rim;
    private Score _key;
    private bool _blocked, _sendRay;
    private static Texture2D? _plate;
    private static Texture2D? _detail;

    internal static void Show(Node anchor, Vector2 target, Vector2? source, Score key,
        bool blocked, int ordinal, bool repeat)
    {
        _plate??=GD.Load<Texture2D>("res://lily/images/ui/atelier/enamel.png");
        _detail??=GD.Load<Texture2D>("res://lily/images/ui/atelier/encore.png");
        var colors=key.Colors();
        var node=new LilyContact {
            Name="LilyImpact_"+key, ZIndex=2, _angle=.53f+ordinal*2.39996f, _key=key,
            _core=blocked ? new Color("ccefff") : colors.Edge,
            _rim=blocked ? new Color("80c7ff") : colors.Light, _blocked=blocked,
            _sendRay=repeat && source.HasValue && key.HasFire(),
            TextureFilter=TextureFilterEnum.LinearWithMipmaps
        };
        anchor.AddChild(node);
        node.GlobalPosition=target;
        if (source.HasValue) node._origin=node.ToLocal(source.Value);
        node.QueueRedraw();
        string id=blocked?"block":LilySounds.Accent(key);
        if (repeat && source.HasValue && key is Score.Panic or Score.Shoot)
            LilySounds.Play(anchor,"repeat",-3.4f);
        LilySounds.Play(anchor,id,repeat ? -6.8f : key==Score.Rpg ? -1f : -5f);
    }
    public override void _Process(double delta)
    {
        _age+=(float)delta;
        if(_age>=.426f){ QueueFree();return; }
        QueueRedraw();
    }
    private void Glint(Plate plate,Vector2 c,float span,float a,float h,Color tint,float strength)
    {
        int i=(int)plate;
        DrawSetTransform(c,a,new Vector2(span/320,span*h/320));
        DrawTextureRectRegion((i<64?_plate:_detail)!,new Rect2(-160,-160,320,320),
            new Rect2((i%8)*320,((i>>3)&7)*320,320,320),new Color(tint,Clamp(strength,0,1)));
    }
    public override void _Draw()
    {
        float f=Clamp(_age/.416f,0,1),u=1-Pow(1-f,3),power=1-f;
        float size=_key==Score.Rpg ? 1.48f : _blocked?.76f:1;
        DrawSetTransform(Vector2.Zero);
        if(_sendRay && _age<.11f)
        {
            float r=1-_age/.11f;
            Glint(Flash,_origin,165*r,_angle,.69f,_core,r);
            DrawSetTransform(Vector2.Zero);
            DrawLine(_origin,Vector2.Zero,new Color(_rim,r*.6f),11*r,true);
            DrawLine(_origin,Vector2.Zero,new Color(_core,r),3*r,true);
        }
        Glint(Flash,Vector2.Zero,248*size,_angle,.38f,_core,power*power);
        Glint(Lens,Vector2.Zero,(61+172*u)*size,_angle+.35f,.719f,_rim,power);
        if(_blocked) Glint(Shield,Vector2.Zero,112,_angle*.09f,1,Colors.White,power);
        else if(_key==Score.Rpg)
        {
            // The blast travels through the group in saving-throw order. Each
            // puff starts on that creature's own hit, even at instant speed.
            for (int k=0;k<6;k++)
            {
                float angle=_angle+k*Tau/6+.21f*Sin(4*k);
                var p=Vector2.FromAngle(angle)*(22+u*(58+16*Cos(3*k)))+Vector2.Up*(61*f);
                Glint(Vapor,p,62+105*u,angle+.71f*f,1,k%2==1?_rim:Colors.White,.69f*power);
            }
            Glint(Scorch,Vector2.Zero,(144+36*u)*size,.34f+f,1,Colors.White,power*power);
            Glint(Lens,Vector2.Zero,125+281*u,-.09f,.32f,_core,power*power);
        }
        else if(_key==Score.IvoryGatekeeper)Glint(Paw,Vector2.Zero,96,-.23f+u*.38f,1,Colors.White,power);
        for(int i=0;i<10;i++)
        {
            float a=_angle+i*2.4f;
            var p=Vector2.FromAngle(a)*(21+u*(51+33*Sin(i*3.67f)))*size;
            p.Y+=44*f*f;
            Glint(i%3==1?Prism:Star,p,(18+13*Sin(i+4))*size,a+u,.56f,_core,power);
        }
        DrawSetTransform(Vector2.Zero);
    }
}
