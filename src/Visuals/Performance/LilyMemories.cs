using Godot;
using static Godot.Mathf;
using static Lily.Visuals.Plate;

namespace Lily.Visuals;

internal sealed partial class LilyPerformance
{
    private void HighWater()
    {
        float rise=Rise(.19f,.417f), v=Hold(.095f,.319f,.831f,1.309f);
        if (_behind)
        {
            Stamp(Moon,V(-145,-461),267*rise,v*.78f,-.533f);
            Ground(Feet,719*rise,v,_t);
            Stamp(Lens,V(-14,-246),672*rise,v*.64f);
        }
        for(int i=0;i<3;i++)
        {
            if ((i==2)==_behind) continue;
            float u=Sat((_t-.098f-.086f*i)/.832f);
            var p=V(-281+576*Ease(u),-92-Sin(u*Pi)*(i==2?72:212));
            float elevation=Sin(Pi*u);
            Stamp(Wave,p,(586-i*69)*elevation,v*(i==2?.71f:.88f),-.31f+.5f*u,(i==2?.73f:1.1f));
            for(int k=0;k<14;k++)
            {
                float h=Hash(k+i*51);
                float a=k*.327f-2+3*u;
                var bead=p+V((h-.3f)*329+50*Sin(a),-elevation*(67+134*h)-39*Sin(a));
                Stamp(Bubble,bead,16+h*59,v*elevation,a);
            }
        }
        if (!_behind)
        {
            for(int k=0;k<3;k++)
                Ribbon(V(-205,-116),V(303-k*52,-266+k*74),.34f+.116f*k,.381f,361-56*k,7,Fish);
            Burst(V(189,-283),.53f,201,23,.314f,Drop);
        }
    }

    private void Keepsake()
    {
        float v=Hold(.121f,.384f,.997f,1.47f);
        var c=V(192,-259);
        float open=In(.232f,.571f)*(1-In(.991f,1.28f));
        if (_behind)
        {
            Stamp(Clock,V(-136,-341),413*Rise(.14f,.397f),.57f*v,-.36f*_t);
            Stamp(Shaft,c,337,v*.63f,.25f,1.83f,_edge);
            return;
        }
        float tilt=1.78f*open;
        var hinge=c+V(0,-46);
        var top=hinge+V(0,-51*Sin(tilt));
        Stamp(Lid,top,266,v,0,.15f+.91f*open);
        for (int i=0;i<3;i++)
        {
            float f=In(.287f+i*.064f,.671f+i*.063f);
            float a=.34f*Sin((_t-.13f*i)*6.4f)*Exp(-1.4f*Max(0,_t-.437f));
            var hook=c+V((i-1)*84,-19-(i==1?249:196)*f);
            var tag=hook+V(0,68).Rotated(a);
            Line(hook,tag,_edge,1.8f,v*f);
            for(int j=0;j<5;j++) Stamp(Bead,hook.Lerp(tag,j*.2f),7,v*f);
            Stamp(Tag,tag,113*f,v*open,a);
            Stamp(Flash,tag+V(0,41-87*In(.52f+i*.07f,.864f+i*.07f)),113,v*open*.86f,.33f,.45f);
        }
        Stamp(Box,c,271*Pop(.112f,.271f),v);
        Shine(hinge,281,open*.68f,_edge);
        Garland(c+V(0,-70),11,212,.369f,.903f,Page);
    }

    private void Sanctuary()
    {
        float v=Hold(.108f,.383f,.897f,1.364f);
        if (_behind)
        {
            Stamp(Eclipse,V(-161,-373),491*Rise(.102f,.415f),.74f*v,-_t*.24f);
            Stamp(Shaft,V(0,-264),799,v*.62f,-.25f,1.24f,_edge);
            for(int i=0;i<4;i++)
            {
                float u=Rise(.114f+i*.065f,.354f);
                var p=V(-278+i*183,-61-97*u+18*Cos(i*3));
                Stamp(Tent,p,206+72*u,v*u,-.05f+.11f*Hash(i));
            }
            return;
        }
        if (_bannerHit >= 0)
        {
            float t = _t-_bannerHit;
            float k = Pulse(_bannerHit,_bannerHit+.064f,_bannerHit+.34f);
            var wound = HeartPoint+V(10,-34);
            Stamp(Flash,wound,286,k*.77f,-.31f,.31f,new Color("ff917d"));
            Stamp(Lens,wound,219*Rise(_bannerHit,.218f),k*.86f,0,.77f,Gold);
            for(int i=0;i<6;i++)
            {
                float u=Sat((t-i*.012f)/.398f);
                var p=wound+V((i-2.5f)*49*u,164*u*u-74*u);
                Stamp(Petal,p,26+12*Hash(i),Sin(Pi*u),i+.95f+u*4,.54f, Rose);
            }
        }
        var basePoint=V(250,-73);
        float lift=Rise(.201f,.337f);
        float wave=In(.376f,.68f);
        // The pole is part of Banner. Only draw the extension below its foot.
        var angle=.044f+.054f*Sin(_t*9);
        var tip=basePoint+V(0,-488*lift).Rotated(angle);
        var foot=tip+V(0,176*wave).Rotated(angle);
        Line(basePoint,foot,Blackberry,8,v);Line(basePoint,foot,Gold,4,v);
        float x=233*wave*(.947f+.053f*Sin(_t*11));
        var c=tip+V(.379f*x,87*wave).Rotated(angle);
        Stamp(Banner,c,x,v,angle,234*wave/Max(x,3));
        Burst(tip+V(78,49),.569f,156,21,.71f,Feather);
        for(int i=0;i<4;i++)
        {
            float f=Hold(.32f+.076f*i,.49f+.076f*i,.64f+.072f*i,.951f+.076f*i);
            Stamp(Hex,V(280-102*i,-281),181,f*.57f,.13f,1.65f,_edge);
        }
    }

    private void Courage()
    {
        var c=V(249,-319);
        float v=Hold(.076f,.378f,.858f,1.272f);
        if (_behind)
        {
            Stamp(Shaft,BodyCenter,636,v*.52f,-.45f,1.3f,_edge);
            Stamp(Compass,c,444*Rise(.133f,.325f),v*.54f,_t*.35f);
            for(int j=0;j<3;j++)
                Stamp(j==1?Witness:Friend,c+V(78+(j-1)*73,-162+21*Abs(j-1)),
                    214*Rise(.102f+j*.041f,.377f),v*(1-.08f*Abs(j-1)));
            return;
        }
        float open=Pop(.21f,.274f);
        for(int s=-1;s<=1;s+=2)
        {
            float angle=s*(.75f-.63f*In(.3f,.67f));
            var leaf=c+V(s*(39+55*open),17*open);
            Stamp(Laurel,leaf,-s*161*open,v,angle,1.28f);
            Ribbon(c+V(0,87),c+V(s*86,-104),.376f,.259f,7,5,Leaf,133*s);
        }
        Stamp(Heart,c,183*open*(1+.1f*Pulse(.633f,.751f,.962f)),v,.051f*Cos(6*_t));
        Burst(c,.453f,168,18,-.26f,Leaf);
        Garland(c,13,201,.463f,.762f,Leaf);
    }

    private void WinterLilies()
    {
        float v=Hold(.041f,.374f,.966f,1.486f);
        var c=V(11,-198);
        if(_behind)
        {
            Stamp(Moon,V(-125,-459),326*Rise(.178f,.34f),.77f*v,-.21f);
            Stamp(Shaft,BodyCenter,432,v*.69f,.061f,1.63f,_light);
            Stamp(Lace,V(0,-302),594*Rise(.064f,.37f),v*.71f,-.38f*_t);
            return;
        }
        for(int i=0;i<4;i++)
        {
            float b=.13f+i*.14f;
            Ground(Feet+V(0,-12*i),662*Rise(b,.439f),Pulse(b,b+.231f,b+.695f)*.74f,_t);
        }
        Garland(c,26,331,.101f,.739f,Petal,true);
        float bloom=In(.37f,.789f)*(1-In(.944f,1.356f));
        for(int i=0;i<6;i++)
        {
            float a=i*Tau/6+.4f*bloom;
            var p=c+Ray(a,91*bloom+13);
            Stamp(Petal,p,72+54*bloom,v,a+Pi/2,1.32f);
            Spark(p+Ray(a,55),33,bloom);
        }
        Stamp(Plate.Lily,c,147*bloom,v,-_t*.52f);
        Shine(c,234,v*.64f);
        Stamp(Flash,c,536,Pulse(.51f,.714f,1.193f),-.087f,.36f,_edge);
    }

    private void FalseStep()
    {
        float v=Hold(.09f,.25f,.594f,1.081f);
        float outwards=In(.123f,.411f)-In(.428f,.668f);
        var p=V(122+141*outwards,-342);
        if(_behind)
        {
            Stamp(Mirror,V(-78-77*outwards,-296),331,v*.69f,-.266f,1.52f);
            Stamp(Hex,V(-143,-341),382*Rise(.128f,.271f),v*.73f,.27f);
            return;
        }
        for(int i=2;i>=0;i--)
        {
            var c=p+V(i*-42,36*i);
            float u=Hold(.131f+.032f*i,.29f+.031f*i,.621f,.983f);
            Stamp(Prism,c,153,u*(1-.281f*i),.37f+outwards*.47f,1.81f,_light.Lerp(White,i*.35f));
        }
        Ribbon(Source,V(307,-269),.226f,.183f,121,7,Star);
        Ribbon(V(311,-291),V(-126,-275),.396f,.214f,-126,12,Star);
        Burst(p,.397f,143,13,.23f);
        Stamp(Flash,V(89,-251),628,Pulse(.404f,.591f,.819f),-.142f,.13f,_edge);
    }

    private void Interrobang()
    {
        float v=Hold(.061f,.374f,.823f,1.21f);
        if(_behind)
        {
            for(int i=0;i<9;i++)
            {
                float a=i*2.39996f;
                var p=V(2,-428)+Ray(a,151+103*Rise(.209f,.36f));
                Stamp(Page,p,114*Pop(.157f+.028f*i,.32f),v*.82f,a+_t*1.91f);
            }
            return;
        }
        var c=V(219,-486);
        var f=Pop(.21f,.227f,2.63f);
        var g=Pop(.382f,.189f,2.92f);
        Stamp(Lens,c,387*g,v*.73f,0,.84f,_edge);
        Stamp(Question,c+V(-61,52*(1-f)),204*f,v,-.276f+.23f*Sin(_t*17)*Exp(-Max(0,_t-.478f)*4));
        Stamp(Bang,c+V(61,-134+146*g),183*g,v,.16f+.21f*Sin(_t*21)*Exp(-Max(0,_t-.543f)*5));
        Burst(c+V(54,69),.556f,119,13,.35f,Page);
        for (int i=0;i<3;i++)
        {
            var p=V(-74,-535)+Ray(3.29f+i*.37f,53);
            Line(p,p+Ray(3.29f+i*.37f,49*f),Gold,6.1f,v);
        }
    }
}
