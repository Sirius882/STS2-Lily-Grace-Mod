using Godot;
using static Godot.Mathf;
using static Lily.Visuals.Plate;

namespace Lily.Visuals;

internal sealed partial class LilyPerformance
{
    private void FoldingShield()
    {
        var center=V(134,-318);
        float shut=In(.1f,.43f), release=In(.69f,1.14f);
        float v=Hold(.062f,.27f,.75f,1.12f);
        if (_behind)
        {
            Stamp(Rosette, V(-18,-321),555*Pop(.117f,.37f),v*.56f,-_t*.28f);
            Ground(Feet,628*Rise(.14f,.37f),v,_t);
            return;
        }
        for(int s=-1;s<=1;s+=2)
        {
            float yaw = .16f+.72f*shut-.61f*release;
            var p=center+V(s*(1-shut)*133,s*(1-shut)*77+release*34);
            Stamp(Hex,p,224*yaw, v*.79f, s*(1-shut)*.59f,1.46f/yaw,_edge);
            var rim=center+V(s*(147-27*shut),31-release*53);
            Stamp(Laurel,rim,s*128, v*.83f, s*(.42f-.21f*shut),1.7f);
        }
        Stamp(Shield, center, 297*Pop(.213f,.233f,.86f)*(1-.36f*release),v,-.084f*(1-shut),1.26f);
        var glint=center+V(-82+163*In(.39f,.68f),-101+212*In(.39f,.68f));
        Stamp(Flash,glint,307,Pulse(.365f,.512f,.705f),-.71f,.41f);
        Burst(center,.436f,149,15,.26f);
    }

    private void Cathedral()
    {
        var p=_world.Length>0?Aim:V(123,-312);
        float v=Hold(.092f,.37f,.75f,1.22f), lift=Rise(.098f,.428f);
        var window=p+V(0,137*(1-lift));
        if (_behind)
        {
            Stamp(Shaft,p,442,v*.57f,-.23f,1.56f,_light);
            Stamp(Arch,window,392*lift,v*.91f,0,1.43f);
            return;
        }
        float interlock=In(.187f,.469f);
        for(int s=-1;s<=1;s+=2)
        {
            var grip=p+V(s*(201-interlock*134),37+(1-interlock)*91);
            Stamp(Fleur, grip, 253, v, s*(.21f-interlock*.94f),1.56f);
            var top=grip+Ray(s*(.21f-interlock*.94f)-Pi/2,159);
            Spark(top,51, v, .31f);
            Silk(grip+V(s*101,50),grip+V(s*120,17),top+V(s*30,-35),top,In(.46f,.78f),interlock,6,v);
        }
        Stamp(Shield,p+V(0,78),147*Pop(.392f,.16f),v);
        Burst(p,.473f,171,24,0);
    }

    private void Wings(Vector2 center, float start, float extent, float v, bool fiery=false)
    {
        float open=In(start,start+.346f), lift=Pulse(start+.255f,start+.443f,start+.852f);
        for(int s=-1;s<=1;s+=2)
        {
            for (int j=0;j<7;j++)
            {
                float p = Ease((_t-start-.031f*j)/.31f);
                float a=s*(.12f+p*(1.37f-.16f*j)-.17f*lift);
                float h=extent*(.62f+j*.063f);
                var root=center+V(s*.14f*extent,51);
                var tip=root+Ray(a-Pi/2,h*(.61f+.22f*lift));
                Stamp(fiery?Phoenix:Feather,tip, s*h*.55f, v*p*.82f,a,1.6f);
            }
            float angle=s*(.78f-open*.81f-lift*.18f);
            float width=extent*(.34f+.64f*open);
            var basePoint=center+V(s*36,66-31*lift);
            var middle=basePoint+V(s*width*.394f,-width*.213f).Rotated(angle);
            Stamp(Wing,middle,s*width,v,angle,1,fiery?new Color("ffe0c1"):White);
            Spark(middle+V(s*width*.27f,-width*.24f),57,v*.81f);
        }
    }

    private void Grace()
    {
        var c=_world.Length>0?Aim:V(12,-335);
        float v=Hold(.12f,.42f,.862f,1.31f);
        if (_behind)
        {
            Stamp(Lace,c,549*Pop(.156f,.37f),v*.75f,_t*.47f);
            Wings(c,.172f,325,v);
            return;
        }
        Ribbon(Source,c,.35f,.25f,116,6);
        Stamp(Bead,c,134*Pop(.407f,.204f),v*.82f);
        Spark(c,158,v,.26f+_t*.6f,Gold);
        Burst(c,.546f,198,21,.48f,Feather);
        Garland(c,19,272,.41f,.83f,Feather);
    }

    private void SanctuaryWindow()
    {
        float v=Hold(.061f,.348f,.945f,1.412f);
        var c=V(0,-389);
        if(_behind)
        {
            Stamp(Arch,V(0,-304),512*Rise(.1f,.326f),v*.67f,0,1.37f);
            Stamp(Rosette,c,505*Rise(.08f,.414f),v,.34f*In(.137f,1.21f));
            Stamp(Shaft,c,499,v*.67f,.11f,1.81f,_edge);
            Wings(c,.273f,349,v);
            Ground(Feet,608*Rise(.19f,.321f),v,-_t);
            return;
        }
        for(int i=0;i<11;i++)
        {
            float a=i*Tau/11+_t*.86f;
            var p=c+Ray(a,236);
            float sparkle=.45f+.51f*Sin(2*a-_t*5);
            Spark(p,58,v*sparkle,_t);
        }
        Stamp(Crown,V(24,-662-9*In(.45f,.78f)),131*Pop(.41f,.231f),v);
        Garland(c,17,257,.486f,.91f,Feather);
    }

    private void Honeycomb()
    {
        float t=In(.06f,.77f);
        if (_behind)
        {
            var glow=V(-43,-306);
            Stamp(Lens,glow,642*Rise(.13f,.37f),Hold(.13f,.31f,.63f,1.1f),-.28f,1.21f,_edge);
            Shine(glow,647,.34f*t);
        }
        for(int i=0;i<13;i++)
        {
            float h=i==0?0:i<=6?1:1.72f;
            float a=(i-1)*Tau/6+(i>6?Pi/6:0);
            var c=V(88+Cos(a)*h*126,-311+Sin(a)*h*131);
            if((c.X<48 || c.Y < -485 && c.X < 170)!=_behind)continue;
            float b=.132f+i*.032f;
            float y=In(b,b+.21f);
            float v=Hold(b,b+.217f,.81f+.06f*Cos(i),1.161f);
            Stamp(Hex,c,175*Pop(b,.225f),v*(i==0?.99f:.7f),.026f+.41f*(1-y),.99f);
            if(!_behind)
            {
                float flash=Pulse(b+.11f,b+.204f,b+.41f);
                Stamp(Flash,c+V(0,73-145*In(b+.11f,b+.41f)),192,flash,-.33f,.41f,_edge);
            }
        }
        if(!_behind) Stamp(Decanter,V(88,-311),128*Pop(.303f,.236f),Hold(.3f,.49f,.749f,.96f));
    }

    private void Coronation()
    {
        float v=Hold(.1f,.333f,.772f,1.22f);
        if (_behind)
        {
            Stamp(Arch,V(0,-268),478*Rise(.127f,.423f),v*.56f,0,1.36f);
            Stamp(Compass,V(0,-402),582*Rise(.22f,.344f),v*.65f,-.66f+Rise(.25f,.385f)*.54f);
            Ground(Feet,622*Rise(.21f,.34f),v,_t);
            return;
        }
        for (int s=-1;s<=1;s+=2)
        {
            float lift=Rise(.19f,.383f);
            var q=V(s*(139+66*lift),-194-177*lift);
            Stamp(Laurel,q,-s*221,v,s*.17f,1.55f);
            for (int i=0;i<5;i++)
            {
                var p=V(s*(88+33*i), -23);
                var to=p+V(s*(97-i*21),-471+i*31);
                Ribbon(p,to,.239f+i*.03f,.32f,43,3+Hash(i)*2,Star,s*93);
            }
        }
        var top=V(7,-656-4*In(.219f,.56f));
        var badge=V(187,-301-48*In(.37f,.57f));
        Stamp(Shield,badge,183*Pop(.212f,.29f),v,-.211f);
        Stamp(Fist,badge,99*Pop(.219f,.31f),v,-1.276f);
        Stamp(Crown,top,146*Pop(.269f,.31f),v,-.11f+.083f*In(.4f,.62f));
        Burst(top,.567f,73,12,0);
    }

    private void Resurrection()
    {
        var c=_world.Length>0?Aim:V(9,-319);
        float rise=In(.13f,.714f);
        float v=Hold(.094f,.397f,1.043f,1.545f);
        if (_behind)
        {
            Shine(c,881,v*.71f,_light);
            Stamp(Eclipse,c,604*rise,v*.86f,-.5f*_t);
            Stamp(Rosette,c,476*rise,v*.81f,.73f*_t);
            Stamp(Shaft,c,616,v*.7f,.1f,1.39f,_light);
            Wings(c+V(0,162-184*rise),.281f,365,v,true);
            return;
        }
        var foot=c+V(0,_world.Length>0?157:296);
        Ground(foot,646*Rise(.223f,.32f),v,_t*1.2f);
        for(int i=0;i<7;i++)
        {
            float sign=(i%2)*2-1;
            var q=c+V(sign*(124+i*24),-141+31*Cos(i));
            Ribbon(foot,q,.327f+i*.047f,.43f,84,6,Phoenix,149*sign);
        }
        var flower=c+V(0,172-144*rise);
        
        Burst(flower,.562f,172,25,.36f,Phoenix);
        Stamp(Plate.Lily,flower,208*Pop(.546f,.267f),v,-.26f+.4f*rise);
        Garland(c,20,328,.533f,.93f,Phoenix);
    }
}
