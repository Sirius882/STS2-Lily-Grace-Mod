using Godot;
using static Godot.Mathf;
using static Lily.Visuals.Plate;

namespace Lily.Visuals;

internal sealed partial class LilyPerformance
{
    private void Decant(Vector2 p, float width, float angle, float fill, float v, bool uncork = false)
    {
        float a=width/320f;
        // The meniscus belongs to the horizontal liquid plane. Counter the
        // decanter's rocking motion and allow only a small capillary lag.
        var basePoint=p+V(0,119*a).Rotated(angle);
        Vector2 wine=basePoint+V(0,-76*fill*a);
        Stamp(Wine,wine,width*(.57f+.429f*fill),v,.11f*angle,fill/(.57f+.429f*fill));
        Stamp(Decanter,p,width,v,angle);
        {
            float h=uncork ? Pulse(.12f,.49f,.94f) : 0;
            var cap=p+V(0,-108*a-81*h*a).Rotated(angle);
            Stamp(Stopper,cap,width*.246f,v,angle+h*.47f);
            Stamp(Star,cap,112,v*h,angle);
        }
        for (int i=0;i<6;i++)
        {
            float u=PosMod(_t*(.71f+.3f*Hash(i))+i*.37f,1);
            Vector2 b=wine+V(35*Sin(i*2+u*5), (1-2*u)*46*fill)*a;
            Stamp(Bubble,b,(11+14*Hash(i))*a,v*Sin(Pi*u));
        }
    }

    private void DrawBreath()
    {
        float v = Hold(.085f,.35f,.813f,1.312f);
        if (_behind)
        {
            Stamp(Arch,V(-82,-395),434*Rise(.087f,.46f),v*.71f,-.06f,1.34f);
            Stamp(Shaft,V(-44,-401),401,v*.55f,.45f,1.77f,_edge);
            return;
        }
        for(int s=-1;s<=1;s+=2)
        {
            var p=Source+V(46,s*22+17);
            var q=Aim+V(s*35,8);
            Vector2 a=p+V(99,141*s), b=q+V(-146,-155*s);
            float lead=In(.389f,.843f), tail=In(.682f,1.208f);
            Silk(p,a,b,q,tail,lead,15,.43f*v);
            Silk(p,a,b,q,tail,lead,3.1f,v,_edge);
            for(int j=0;j<9;j++)
            {
                float u=Sat(lead-j*.057f);
                var pos=Curve(p,a,b,q,u);
                float f=Sin(u*Pi)*v;
                Stamp(Mist,pos,106+j*11,.28f*f,s*(_t+j),.88f,_edge);
                Stamp(j%2==0?Leaf:Drop,pos,(j%2==0?36:26),f,s*_t*3.1f+j,.99f);
            }
        }
        Stamp(Plate.Lily,Aim,123*Pop(.71f,.223f),Hold(.68f,.82f,.947f,1.21f),_t*.56f);
        Garland(Aim,15,165,.683f,.65f);
    }

    private void ReturningPulse()
    {
        float v=Hold(.13f,.36f,.919f,1.25f);
        var c=V(106,-348);
        if (_behind)
        {
            Stamp(Lens,c,484*Rise(.16f,.41f),v,_t*.3f,1.11f,_edge);
            Stamp(Shaft,V(0,-288),410,v*.51f,0,1.63f,_light);
            return;
        }
        var a=Source.Lerp(Feet,In(.259f,.546f));
        Stamp(Drop,a,74,Hold(.17f,.31f,.489f,.568f));
        for(int k=0;k<2;k++)
        {
            float t0=.53f+k*.28f;
            Ground(Feet,583*Rise(t0,.328f),Pulse(t0,t0+.057f,t0+.43f),k*.51f);
            var pulse=Pulse(t0-.05f,t0+.078f,t0+.286f);
            Stamp(Lens,c,301*Rise(t0-.01f,.29f),pulse,0,1,_light);
            Shine(c,305,pulse);
        }
        float h=Pop(.323f,.234f)+.18f*Pulse(.763f,.843f,.99f);
        Stamp(Heart,c,181*h,v,.09f*Sin(_t*5));
        for(int s=-1;s<=1;s+=2)
            Ribbon(Feet,c+V(s*41,-11),.49f,.28f,35,5,Star,222*s);
        Burst(c,.79f,148,12,.14f,Drop);
    }

    private void MoonCradle()
    {
        var c=Aim+V(0,-45);
        float v=Hold(.13f,.464f,.983f,1.42f);
        float tilt=.47f*Sin((_t-.28f)*5.37f)*Exp(-1.5f*Max(0,_t-.41f));
        if (_behind)
        {
            Stamp(Halo,c,567,v*.74f,0,1,_shadow);
            Stamp(Lace,c,427*Rise(.19f,.455f),.64f*v,.42f-_t*.34f);
            return;
        }
        Ribbon(Source,c,.194f,.399f,109,7,Star);
        for (int j=0;j<8;j++)
        {
            float a=j*.82f+_t;
            Stamp(Mist,c+V(149*Cos(a),57+38*Sin(a)),232*Rise(.24f+j*.027f,.32f),.79f*v,-a,.82f,j%2==0?_light:Blue);
        }
        Stamp(Moon,c,268*Pop(.346f,.381f),v,tilt);
        for(int i=0;i<3;i++)
        {
            float a=.24f*Sin(_t*4+i*.74f);
            var root=c+V(-63+i*63,-177+Abs(i-1)*27);
            var lamp=root+V(0,54+i*23).Rotated(a);
            float f=Hold(.396f+.06f*i,.601f+.079f*i,1.07f,1.39f);
            Line(root,lamp,_edge,1.21f,f);
            Stamp(Lantern,lamp,64,f,a);
            Shine(lamp,122,f*.62f,Gold);
        }
        Garland(c,13,216,.44f,.87f,Feather);
    }

    private void Fountain()
    {
        if (_behind)
        {
            Stamp(Lace,BodyCenter,601*Rise(.156f,.436f),.65f*Hold(.156f,.49f,.783f,1.209f),_t*.33f);
            return;
        }
        for(int i=0;i<_targets.Length;i++)
        {
            var p=_targets[i];
            float b=.29f+i*.039f;
            var a=Source.Lerp(p,.36f)+V(6,-174);
            var c=Source.Lerp(p,.72f)+V(41,-195);
            float open=In(b,b+.299f), end=In(b+.55f,b+.907f);
            float v=Hold(b,b+.216f,b+.71f,b+1);
            Silk(Source,a,c,p,end,open,11,.79f*v);
            Silk(Source,a+V(0,-17),c+V(0,-11),p,end,open,3,v,_edge);
            for(int j=0;j<10;j++)
            {
                float h=Hash(i*17+j);
                float age=Sat((_t-b-.23f-j*.023f)/.498f);
                var d=p+V(238*h-119,-159+292*age*age);
                Stamp(Drop,d,26+h*32,Sin(Pi*age),.12f*Cos(age*5+j));
                Line(d,d-V(0,67*age),_edge,1.49f,Sin(Pi*age)*.75f);
            }
            var feet = i < _ground.Length ? _front.ToLocal(_ground[i]) : V(p.X, Feet.Y);
            Ground(feet,398*Rise(b+.362f,.305f),Pulse(b+.359f,b+.61f,b+.998f),_t);
            Stamp(Plate.Lily,p,168*Pop(b+.172f,.29f),v,_t*.4f);
            Burst(p,b+.334f,141,17,.36f,Drop);
        }
    }

    private void Infusion()
    {
        var c=V(238,-311);
        float v=Hold(.089f,.273f,.787f,1.184f);
        float fill=In(.31f,.763f);
        if (_behind)
        {
            Stamp(Orbit,c,391*Rise(.061f,.425f),v*.84f,_t*1.16f);
            Stamp(Lens,c,415*fill,v,_t,.89f,_edge);
            return;
        }
        var neck=c+V(0,-101);
        Ribbon(Source,neck,.213f,.268f,148,8,Drop);
        for (int i=0;i<7;i++)
        {
            float u=Sat((_t-.212f-i*.05f)/.24f);
            var p=Curve(Source,Source+V(0,-103),neck+V(-33,-117),neck,u);
            Stamp(Drop,p,34,Sin(Pi*u),-.26f);
        }
        Decant(c,280*Pop(.09f,.304f),.27f*(1-fill)-.08f*Pulse(.774f,.849f,.981f),fill,v,true);
        Burst(c+V(0,-54),.755f,137,16,.47f,Bubble);
    }

    private void Familiar()
    {
        var p=V(305,-309);
        float v=Hold(.099f,.33f,.896f,1.31f);
        float split=In(.203f,.63f)*(1-In(.841f,1.24f));
        if (_behind)
        {
            Stamp(Mirror,V(-258,-304),301*Rise(.1f,.361f),v*.73f,-.19f,1.5f);
            Stamp(Cat,V(-274,-314+37*Cos(_t*4)),199*Pop(.22f,.277f),v*.73f,-.18f);
            return;
        }
        for (int s=-1;s<=1;s+=2)
        {
            float k=s*split;
            var c=p+V(94*k,61+39*Sin(6*_t+s));
            Decant(c,145*Rise(.15f,.212f),k*.36f,.73f,v);
            var top=c+V(0,-37);
            Silk(top,top+V(k*109,-138),p+V(-k*167,-36),p+V(0,-117),0,split,11,v*.76f,s<0?_edge:_light);
        }
        var head=p+V(0,-97+17*Cos(_t*7));
        Shine(head,213,v*.68f);
        Stamp(Cat,head,177*Pop(.349f,.324f),v,.14f*Cos(_t*6));
        Spark(head+V(41,-56),43,v*split);
    }

    private void DoubleHelix()
    {
        var c=Aim;
        float v=Hold(.12f,.561f,.983f,1.408f);
        if (_behind)
        {
            Stamp(Mirror,c,336*Rise(.16f,.41f),v*.61f,-.26f,1.2f);
            Stamp(Halo,c,477,v*.64f,.63f,1,_light);
        }
        for (int side=-1;side<=1;side+=2)
        {
            float turn=(_t-.342f)*6.17f+side*1.57f;
            Vector2 Knot(float a)=>c+V(162*Sin(a),102*Sin(a*2));
            if ((Cos(turn)<0)!=_behind) continue;
            var p=Knot(turn);
            var a=Knot(turn-.94f);
            var b=Knot(turn-.44f);
            Silk(Knot(turn-1.5f),a,b,p,0,1,4.5f,v,side==1?_edge:_light);
            float flap=.28f+.72f*Abs(Cos(_t*13+side*.45f));
            Stamp(Butterfly,p,156*flap,v,.39f*Sin(turn*2),1/flap);
            Spark(p,39,v);
        }
        if (!_behind)
        {
            Ribbon(Source,c,.211f,.301f,84,8,Butterfly);
            Stamp(Butterfly,c,201*Pop(.514f,.256f),v,.24f*Sin(_t*7),.84f+.13f*Cos(_t*11));
            Garland(c,18,247,.51f,.874f);
        }
    }

    private void Extraction()
    {
        float v=Hold(.149f,.371f,.83f,1.19f);
        var p=V(168,-248);
        if (_behind)
        {
            Stamp(Orrery,Aim,357*(1-.54f*In(.35f,.74f)),v*.73f,-_t*2.19f);
            return;
        }
        float u=In(.339f,.766f);
        float tail=In(.563f,.959f);
        var neck=p+V(0,-83);
        var a=Aim+V(-151,-267);var b=neck+V(176,133);
        for(int i=-1;i<=1;i++)
        {
            var d=V(0,64*i);
            Silk(Aim,a+d,b-d,neck,tail,u,i==0?11:4,v*.76f,i==0?_edge:_light);
        }
        var drop=Curve(Aim,a,b,neck,u);
        Spark(drop,96,v);
        Stamp(Drop,drop,92,v*(1-In(.743f,.82f)),u*Tau);
        Decant(p,221*Pop(.163f,.31f),-.17f+.17f*u,In(.632f,.893f),v);
        Burst(p,.772f,107,14,0,Drop);
    }

    private void Reverie()
    {
        var p=V(211,-347);float v=Hold(.13f,.396f,.998f,1.438f);
        if(_behind)
        {
            Stamp(Clock,V(-114,-387),429*Pop(.127f,.412f),v*.44f,_t*.25f);
            Stamp(Smoke,p,523,v*.51f,_t*.84f,1,_light);
            return;
        }
        var a=.13f+.26f*Sin(5*_t);
        Stamp(Moon,p,333*Pop(.235f,.395f),v,a);
        Decant(p+V(54,-28),133*Rise(.241f,.38f),a*.61f,.5f,v);
        for(int i=0;i<3;i++)
        {
            float u=In(.31f+i*.078f,.903f+i*.057f);
            float b=u*4.21f+i*Tau/3;
            var q=p+V(158*Cos(b),129*Sin(b));
            Silk(Source,Source+V(16,-151),q+V(133,-39),q,In(.511f,.96f),u,4,v);
            Stamp(Bubble,q,95*u,v,a);
            Stamp(Drop,q,46*u,v,.37f*Cos(b));
            Spark(q+V(-21,-19),26,u*v);
        }
    }

    private void Miasma()
    {
        for(int k=0;k<_targets.Length;k++)
        {
            var p=_targets[k];float t0=.28f+.064f*k;
            float v=Hold(t0,t0+.281f,t0+.658f,t0+.994f);
            if(!_behind)Ribbon(Source,p,t0-.1f,.283f,-59,14,Midnight);
            for(int j=0;j<10;j++)
            {
                if((j%2==0)!=_behind)continue;
                float b=j*2.39996f+_t*.84f;
                float age=Rise(t0+j*.022f,.491f);
                var c=p+V(Cos(b)*182*age,Sin(b)*90-113*age+67);
                Stamp(Smoke,c,(221+119*Hash(j))*age,v*.79f,b,.9f,j%3==0?_shadow:_light);
                float f=Sat((_t-t0-.027f*j)/(.527f+.286f*Hash(13*j)));
                var bubble=c-V(0,107*f);
                Stamp(Bubble,bubble,47+79*f,Sin(Pi*f),-b);
                if(f is > .73f and < .995f)Spark(bubble,76,Sin((f-.73f)*Pi/.27f));
            }
            if (!_behind)
            {
                Stamp(Midnight,p,173*Pop(t0+.084f,.267f),v*.94f,_t*-1.29f);
                Stamp(Bloom,p,166,v,.39f,1,_edge);
            }
        }
    }
}
