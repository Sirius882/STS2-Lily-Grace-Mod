using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using static Godot.Mathf;

namespace Lily.Visuals;

internal sealed partial class ElevenStage
{
    // The game owns the original puppet. Give the cinematic its own instance
    // of the live model and the unmodified game death scene. No cutout of the
    // enemy, local copy of the game atlas or frame of a flattened body is used.
    private const string DeathScene="res://scenes/vfx/vfx_monster_death.tscn";
    private const float Separation=Impact, DissolveAt=7.85f;
    private NMonsterDeathVfx? _death;
    private Node2D? _puppet;
    private MegaSprite? _architect;
    private Node2D? _lamp;
    private MegaAnimationState? _enemy;
    private Vector2 _viewOrigin;
    private bool _broken, _dissolving;
    private readonly List<Fragment> _pieces=new();
    private static readonly System.Reflection.MethodInfo? RunDissolve=
        AccessTools.DeclaredMethod(typeof(NMonsterDeathVfx),"PlayVfxInternal");
    private static readonly Vector2 ArchitectFoot=V(1474,867);
    private Vector2 _enemyFoot=ArchitectFoot;
    private float _figureRatio=1;
    private Vector2 InRoom(Vector2 point)=>_enemyFoot+(point-ArchitectFoot)*_figureRatio;

    private void PrepareArchitect()
    {
        var native=NCombatRoom.Instance?.CreatureNodes.FirstOrDefault(n=>n.Entity.Monster is Architect);
        var model=native?.Entity.Monster ?? (Architect)ModelDb.Monster<Architect>().ToMutable();
        _death=GD.Load<PackedScene>(DeathScene).Instantiate<NMonsterDeathVfx>();
        _death.Name="ArchitectAsh";
        AddChild(_death);
        var visual=_death.GetNode<Sprite2D>("Visual");
        var view=_death.GetNode<SubViewport>("Viewport");
        // Allow for the staff spinning across the ground and both the mask
        // and the book leaving the right edge. Leave a transparent margin.
        const int side=1656;
        if (native==null) throw new InvalidOperationException("Architect is not in the room.");
        var roomPose=GetGlobalTransformWithCanvas().AffineInverse()*native.Visuals.GetGlobalTransformWithCanvas();
        _enemyFoot=roomPose.Origin;
        _figureRatio=roomPose.Y.Length()/1.302f;
        _death.Position=_enemyFoot+V(-43,-371)*_figureRatio;
        _death.Hide();
        view.Size=view.Size2DOverride=new Vector2I(side,side);
        view.Disable3D=true;
        view.RenderTargetUpdateMode=SubViewport.UpdateMode.Always;
        visual.Modulate=Colors.White;
        visual.TextureFilter=TextureFilterEnum.Linear;
        _viewOrigin=_death.Position-Vector2.One*(side/2f);
        var figure=model.CreateVisuals();
        view.AddChild(figure);
        figure.UpdatePhobiaMode(model);figure.SetUpSkin(model);
        figure.Transform=new Transform2D(0,-_viewOrigin)*roomPose;
        SetMeta("enemy_foot",_enemyFoot);
        SetMeta("enemy_scale",roomPose.Y.Length());
        _puppet=figure.GetCurrentBody();
        _lamp=figure.GetNodeOrNull<Node2D>("Visuals/FireSlot/Fire_Particles");
        // The original additive light expects an opaque canvas. Preserve its
        // socket and project a cyan glint onto the actual background instead.
        _lamp?.Hide();
        _architect=figure.SpineBody;
        _enemy=_architect?.GetAnimationState();
        _enemy?.SetAnimation("idle_loop",true);
        _enemy?.SetAnimation("_tracks/head_reading",true,1);
    }

    private readonly record struct Flight(Vector2 Pivot,Vector2 Destination,float Land,
        float Roll,float Bounce,bool Ejected=false);

    // Pivots and landing planes are fitted to this scene's original meshes
    // in stage units. Heavier components slide, lighter ones rebound. All
    // members of a group share one rigid transform even under rotation.
    private static Flight FlightFor(string name,int i)
    {
        if (name.StartsWith("mask_",StringComparison.Ordinal))
        {
            float f=H(i+76);
            if(i%3!=0) return new(V(1477,370),V(2366+H(i)*511,174+f*423),.57f+f*.14f,7+10*f,0,true);
            return new(V(1477,370),V(1091+f*567,826-19*H(713+i)),.81f+f*.38f,-4.8f-5.1f*f,.34f);
        }
        return name switch
        {
            "pen_back" or "pen_front" or "angled_pen" or "flame_base" or "flame_base_glow" =>
                new(V(1331,537),V(1127,811),.867f,1.997f,.191f),
            "cape" => new(V(1522,563),V(2299,568),1.09f,2.94f,0,true),
            "r_arm" or "r_hand" or "r_lower_arm" or "r_sleeve" =>
                new(V(1516,479),V(1617,783),.86f,-1.613f,.189f),
            "l_sleeve_upper" or "l_sleeve_new" or "l_sleeve_hole" or "l_sleeve_lower"
                or "l_hand" or "angled_hand" or "l_arm" or "l_arm_shadowless" =>
                new(V(1398,499),V(1195,809),.83f,-1.959f,.194f),
            "r_shoulder_pauldron" => new(V(1515,436),V(2438,485),.737f,9.182f,0,true),
            "l_shoulder_pauldron" => new(V(1416,444),V(853,821),.858f,-5.917f,.241f),
            "sash" => new(V(1498,622),V(1727,797),1.114f,1.277f,.104f),
            "book" => new(V(1552,433),V(2351,244),.78f,7.114f,0,true),
            "top_head_wing" or "bottom_head_wing" or "top_wing_a" or "bottom_wing_a"
                or "top_wing_b" or "bottom_wing_b" =>
                new(V(1477,403),V(2147+H(i)*417,59+H(27+i)*526),.728f+H(i)*.113f,8+H(i+3)*7,0,true),
            "top_upper_leg_armor" or "top_knee" or "top_shin" or "top_lower_leg"
                or "top _upper_leg" or "top_upper_leg" or "top_foot" =>
                new(V(1407,573),V(1358,807),.686f,-1.263f,.178f),
            "bottom_upper_leg_armor" or "bottom_knee" or "bottom_shin" or "bottom_lower_leg"
                or "bottom_upper_leg" or "bottom_foot" =>
                new(V(1405,631),V(1666,810),.71f,-1.306f,.187f),
            "chest" or "hips" or "belt" or "neck" =>
                new(V(1467,494),V(1476,812),.784f,1.337f,.157f),
            // Maintain the face and its hair as a single silhouette. It
            // exits behind the flash, while the gilded mask separates.
            _ => new(V(1471,379),V(2298,323),.611f,2.547f,0,true)
        };
    }

    private sealed class Fragment
    {
        internal readonly Flight Path;
        internal readonly List<(Node2D Mesh,Transform2D Pose)> Layers=new();
        internal Fragment(Flight path) {Path=path;}
        internal (Vector2 P,float Angle) Evaluate(float elapsed)
        {
            var k=Path;float t=Min(elapsed,k.Land);
            float f=t/k.Land;
            const float gravity=2283;
            var p=k.Pivot.Lerp(k.Destination,f)-V(0,.5f*gravity*t*(k.Land-t));
            float spin=k.Roll*f;
            if(elapsed<=k.Land || k.Ejected) return (p,spin);
            float w=elapsed-k.Land;
            float v=Max(0,(k.Destination.Y-k.Pivot.Y)/k.Land+.5f*gravity*k.Land)*k.Bounce;
            float g=2*v/gravity;
            float hop=w<g?w*(v-.5f*gravity*w):
                Max(0,(w-g)*(v*.28f-.5f*gravity*(w-g)));
            float slide=1-Exp(-8.3f*w);
            p+=V((k.Destination.X-k.Pivot.X)*.076f*slide,-hop);
            spin+=.097f*Sin(21*w)*Exp(-6*w)*Sign(k.Roll);
            return (p,spin);
        }
    }

    private void Separate()
    {
        _broken=true;
        if (_puppet==null || _architect==null)return;
        // Freeze at the moment of ignition, then map the current draw order
        // (not the atlas index) to the SpineMesh2D rendered for each slot.
        _enemy?.SetTimeScale(0);
        _puppet.SetProcessInternal(false);
        using var skeleton=_architect.GetSkeleton();
        if(skeleton==null)return;
        using var orderVariant=skeleton.BoundObject.Call("get_draw_order");
        using var order=orderVariant.AsGodotArray();
        var meshes=_puppet.GetChildren(true).OfType<Node2D>()
            .Where(n=>n.GetClass()=="SpineMesh2D").ToArray();
        if(meshes.Length!=order.Count)
        {
            GD.PushWarning($"[Lily] Architect draw order changed ({meshes.Length} / {order.Count}).");
            return;
        }
        int active=0;
        for(int i=0;i<order.Count;i++)
        {
            using var slot=order[i].AsGodotObject();
            using var data=slot.Call("get_data").AsGodotObject();
            using var nameVar=data.Call("get_name");
            string name=nameVar.AsString();
            using var attached=slot.Call("get_attachment");
            using var attachment=attached.AsGodotObject();
            if (attachment==null) continue;
            if(name=="shadow"){meshes[i].Hide();continue;}
            var basis=FlightFor(name,i);
            var destination=basis.Ejected ? basis.Destination : InRoom(basis.Destination);
            var path=basis with {Pivot=InRoom(basis.Pivot),Destination=destination};
            var piece=_pieces.FirstOrDefault(p=>p.Path==path);
            if(piece==null) { piece=new Fragment(path);_pieces.Add(piece); }
            piece.Layers.Add((meshes[i],meshes[i].Transform));
            active++;
        }
        SetMeta("pieces",_pieces.Count);
        SetMeta("ejected",_pieces.Count(q=>q.Path.Ejected));
        SetMeta("landed",_pieces.Count(q=>!q.Path.Ejected));
        SetMeta("attachments",active);
        GC.KeepAlive(skeleton);
    }

    private void Destruction()
    {
        if (_letter || _skipped || !_struck || !IsInstanceValid(_death) || _dissolving) return;
        if (!_broken)
        {
            Separate();
            SetMeta("break_time",_time);
        }
        if (_puppet!=null)
        {
            var toStage=new Transform2D(0,_viewOrigin)*_puppet.GlobalTransform;
            var inverse=toStage.AffineInverse();
            foreach(var p in _pieces)
            {
                var (point,angle)=p.Evaluate(Max(.0001f,_time-Separation)+.012f);
                var transform=inverse*new Transform2D(angle,point-p.Path.Pivot.Rotated(angle))*toStage;
                foreach(var (mesh,pose) in p.Layers) mesh.Transform=transform*pose;
            }
        }
        if(_time<DissolveAt)return;
        _dissolving=true;
        var view=_death!.GetNode<SubViewport>("Viewport");
        view.RenderTargetUpdateMode=SubViewport.UpdateMode.Once;
        var dust=_death.GetNode<CpuParticles2D>("%Particles");
        // PlayVfx() would move the live room's creature. Feed the already
        // separated meshes to the stock scene's own second half instead.
        if (RunDissolve?.Invoke(_death,null) is Task effect)
        {
            TaskHelper.RunSafely(effect);
            SetMeta("death_fx",_time);
        }
        else
        {
            // Older engine distributions may omit that internal entry.
            // Animate the very same native material and particles directly.
            var visual=_death.GetNode<Sprite2D>("Visual");
            dust.Emitting=true;
            SfxCmd.Play("event:/sfx/enemy/enemy_fade");
            var fade=_death.CreateTween();
            fade.TweenProperty(visual.Material,"shader_parameter/threshold",0f,2.5f)
                .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
            fade.TweenCallback(Callable.From(_death.QueueFree));
        }
        dust.EmissionShape=CpuParticles2D.EmissionShapeEnum.Rectangle;
        dust.EmissionRectExtents=V(435,53)*_figureRatio;
        dust.Position=InRoom(V(1401,795))-_death.Position;
        dust.Amount=445;
        dust.Emitting=true;
        _pieces.Clear();
    }
}
