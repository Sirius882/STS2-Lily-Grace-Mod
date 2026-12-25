using Godot;
using static Godot.Mathf;
using static Lily.Visuals.Plate;

namespace Lily.Visuals;

internal sealed partial class ElevenStage
{
    private static Vector2 Cubic(Vector2 a,Vector2 b,Vector2 c,Vector2 d,float u)
    {
        float v=1-u;
        return v*v*v*a+3*v*v*u*b+3*v*u*u*c+u*u*u*d;
    }

    // The UN projection is generated from the Natural Earth coastline data.
    // The two branches are living paths. Their leaves unfurl in the order
    // the branch reaches each joint, first the outer rank then the inner.
    private readonly Vector2[] _blade=new Vector2[32];
    private static Vector2 Stem(float u)
    {
        if(u<.48f)return Cubic(V(-51,254),V(56,199),V(211,226),V(255,42),u/.48f);
        return Cubic(V(255,42),V(287,-67),V(226,-152),V(167,-208),(u-.48f)/.52f);
    }
    private void SealOfPeace()
    {
        float map=In(8.211f,10.689f);
        if(map<.001f)return;
        // This is a watermark on the sky. Keep the same axis and radius
        // when the victory layer inherits the scene from the event room.
        float shown=_letter?SmoothStep(0,.94f,_letterAge)*_fade:0;
        if(shown>.001f) LetterMist(shown);
        float alpha=map*(.30f-.154f*shown+.006f*Sin(1.6f*_drift));
        var origin=V(960,338);
        const float scale=1.168f;
        _ink.DrawSetTransform(origin,0,Vector2.One*(scale*428/1200));
        _ink.DrawTexture(_paint["atlas"],V(-600,-600),Dye(Colors.White,alpha));
        for(int side=-1;side<=1;side+=2)
        {
            Vector2 Point(float u)=>origin+Stem(u)*V(scale*side,scale);
            float open=In(side<0?9.125f:9.257f,side<0?11.997f:12.166f);
            if(open<=.001f)continue;
            var previous=Point(0);
            for(int i=1;i<=88;i++)
            {
                float t=i/88f;
                var current=Point(Min(t,open));
                Line(previous,current,(5.6f-3.7f*t)*scale,Colors.White,alpha);
                previous=current;
                if(t>=open)break;
            }
            // Drooping outer leaves, smaller upward leaves and an unpaired tip.
            for(int n=0;n<=12;n++)
            {
                float u=.163f+.0649f*n;
                float rootAngle=(Point(u+.003f)-Point(u-.003f)).Angle();
                for(int whorl=0;whorl<2;whorl++)
                {
                    int sign=whorl==0?1:-1;
                    float start=u+.029f*whorl;
                    float grow=SmoothStep(0,1,(open-start)/.139f+In(12.08f,12.62f)*.72f);
                    if (grow<.012f || whorl==1 && n>=11)continue;
                    float richness=.9f+.18f*Sin(Pi*n/11);
                    float size=(whorl==0?78:57)*scale*grow*richness;
                    float angle=rootAngle+side*sign*(.40f+.33f*grow);
                    if(n==12)angle=rootAngle-.03f*side;
                    if(whorl==1)angle=rootAngle-side*.53f;
                    var stalk=Point(u);
                    var along=Vector2.FromAngle(angle);
                    var normal=along.Orthogonal()*sign*side;
                    for(int i=0;i<16;i++)
                    {
                        float r=i/15f;
                        float curve=Sin(Pi*r);
                        var p=stalk+size*(r*along-.141f*curve*normal);
                        var w=normal*size*(.138f+.046f*r)*Pow(Max(0,curve),.926f);
                        _blade[i]=p+w;
                        _blade[31-i]=p-w;
                    }
                    _ink.DrawSetTransform(Vector2.Zero);
                    _ink.DrawColoredPolygon(_blade,Dye(Colors.White,alpha*SmoothStep(0,.36f,grow)));
                }
            }
            if(open<.999f)
            {
                Tile(Halo,previous,193,.41f*Sin(open*Pi),0,1,Air);
                Tile(Star,previous,98,Sin(open*Pi),_time,.82f,Salt);
            }
        }
    }

    private void Beam(Vector2 impact,float dt)
    {
        if(dt<-.0001f || dt>.654f)return;
        // Widen about a single axis, independent of lens flares and particles.
        // The proximal tip follows the braced barrel right through kickback.
        float surge=In(Impact,Impact+.124f);
        float fade=1-In(Impact+.221f,Impact+.613f);
        float width=(21+28*surge)*(.83f+.17f*Cos(32*dt))*(.13f+.87f*fade);
        var from=_muzzle;
        var axis=(impact-from).Normalized();
        var end=impact+axis*(53+404*In(Impact,Impact+.089f));
        var normal=axis.Orthogonal();
        float angle=axis.Angle();
        Tile(Halo,from,321,.73f*fade,angle,1,Air);
        Tile(Halo,impact,959,.92f*fade,angle,1,Daybreak);
        float length=from.DistanceTo(end);
        _ink.DrawSetTransform(from,angle,V(length/1536f,width/39));
        _ink.DrawTexture(_paint["beam"],V(0,-256),Dye(Colors.White,fade));
        Tile(Bloom,from,106+28*surge,fade,angle,1,Water);
        Tile(Flash,from+axis*53,341,fade,angle,.37f,Water);
        for(int j=0;j<24;j++)
        {
            float u=PosMod(H(j+59)+dt*(1.34f+H(j+62)*3),1);
            var p=from.Lerp(end,u)+normal*(j%2==0?-1:1)*width*(.84f+.46f*H(j)+.55f*u);
            Tile(Flash,p,129+H(j+784)*319,fade*Sin(Pi*u),angle,.054f,j%2==0?Air:Daybreak);
        }
        for(int i=0;i<4;i++)
        {
            float u=Sat((dt-.064f*i)/.333f);
            float size=347*(1-Pow(1-u,3));
            var p=from+axis*(89+674*u*u);
            Tile(Lens,p,size*.336f,Sin(Pi*u)*fade,angle,2.93f,Water);
            Tile(Flash,p,size*.73f,Sin(Pi*u)*fade,angle,.37f,Air);
        }
        Tile(Flash,from,419,fade,angle,.553f,Water);
        Tile(Flash,from,317,fade,angle+Pi*.5f,.25f,Air);
        Tile(Flash,impact,1232,fade,angle+.66f,.34f,Daybreak);
        Tile(Flash,impact,1143,fade,angle-1.03f,.357f,Water);
        Tile(Bloom,impact,501,fade,-2*dt);
    }
}
