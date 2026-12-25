using Godot;
using static Godot.Mathf;
using static Lily.Visuals.Plate;

namespace Lily.Visuals;

internal sealed partial class LilyPerformance
{
    // Small changes of focus between the wrist, the trail, and a distant hit.
    private void FirstStar()
    {
        float v = Hold(.26f,.45f,.54f,.74f);
        if (_behind)
        {
            Stamp(Orbit, Aim, 254*Pop(.29f,.27f), v*.72f, .31f-_t*.79f);
            return;
        }
        StrikeRay(Source,Aim,.5f,.84f);
        Burst(Aim,.504f,152,23,-.22f);
        Ribbon(Aim,Aim+V(-180,-43),.57f,.29f,81,4);
        float r = Rise(.498f,.26f);
        Stamp(Lens, Aim, 479*r, .86f*Pulse(.49f,.569f,.89f), -.47f, .32f, Blue);
        Stamp(Flash,Aim,561,Pulse(.49f,.55f,.74f),-.38f,.52f,Blue);
    }

    private void ShadowDoor()
    {
        float v = Hold(.15f,.38f,.54f,.79f);
        float open = In(.12f,.4f)*(1-In(.45f,.62f));
        if (_behind)
        {
            Stamp(Smoke,Aim,581,v*.89f,-_t*.48f,1,_shadow);
            Stamp(Arch,Aim,280*open,v*.94f, .29f, 1.65f/Max(.035f,open),_light);
            return;
        }
        var a = Aim+V(116,-209);
        var b = Aim+V(-99,158);
        Stamp(Flash, Aim, 547, v*.96f, (b-a).Angle(),.24f,_edge);
        Ribbon(a,b,.399f,.167f,13,12,Prism);
        StrikeRay(Source,Aim,.50f,.65f,.125f);
        StrikeRay(a,b,.516f,1.63f,.23f);
        Burst(Aim,.532f,165,21,.63f,Feather);
        Garland(Aim,11,237,.51f,.63f,Feather);
    }

    private void Transit()
    {
        float align = In(.135f,.449f), shot = Rise(.49f,.36f);
        float v = Hold(.045f,.31f,.544f,.923f);
        if (_behind)
        {
            Stamp(Compass,Aim,494-147*align+188*shot,v*.68f,-1.64f+.79f*align+.61f*shot);
            Stamp(Shaft,Aim,302*align,v*.42f,.14f,2,_light);
            return;
        }
        float direction = (Aim-Source).Angle();
        Stamp(Reticle,Aim,455-167*align+337*shot,v,(1-align)*1.176f+.11f*shot);
        for (int j=0;j<4;j++)
        {
            float a=j*Pi/2+direction;
            var p=Aim+Ray(a,217-137*align+134*shot);
            Stamp(Prism,p,67,v,a-Pi/2,1.7f);
            Line(Aim+Ray(a,19),p,_edge,1.85f,v*.86f);
        }
        Spark(Aim,89,v,direction);
        StrikeRay(Source,Aim,.5f,.64f,.315f);
        var tip=Aim+Ray(direction,201);
        StrikeRay(Aim,tip,.537f,.7f,.17f);
        Burst(Aim,.54f,151,24,direction);
        Stamp(Flash,Aim,533,Pulse(.519f,.58f,.9f),direction+Pi/2,.16f,Blue);
    }

    private void Scatter()
    {
        if (_behind)
        {
            Stamp(Mist,Aim,510,Hold(.24f,.44f,.65f,1.1f)*.8f,.5f-_t,.85f,_shadow);
            return;
        }
        int n = _live ? 1 : _rank>0?3:2;
        for (int j=0;j<n;j++)
        {
            float t0 = j==0 ? .5f : j==1 ? .7f : .91666f;
            Vector2 end = Aim+V(-43+j*49,(j%2==0?-1:1)*34);
            float a = (j%2==0?-1:1)*(.76f+.24f*j);
            float u = Rise(t0,.24f);
            StrikeRay(Source,end,t0,1.21f-j*.19f,.146f);
            var q = end + Ray(a,144*u);
            var p = end - Ray(a,169*u);
            float v=Pulse(t0-.01f,t0+.054f,t0+.32f);
            if (u > .004f)
            {
                Triangle(p,q,end+Ray(a+.97f,29),Gold,.82f*v);
                Triangle(p,q,end-Ray(a+.97f,15),_light,v);
            }
            Stamp(Flash,end,474,v,a,.38f,_edge);
            Burst(end,t0+.026f,135,14,a);
        }
        Stamp(Bang,Aim+V(-43,-157),96*Pop(.47f,.18f),Hold(.47f,.61f,.69f,.87f),-.21f);
    }

    private void OtherHour()
    {
        float v=Hold(.08f,.32f,.78f,1.26f);
        float spread=Rise(.5f,.255f)*(1-In(.82f,1.19f));
        float turn=In(.1f,.53f)-In(.54f,1.07f)*1.77f;
        if (_behind)
        {
            Stamp(Eclipse,Aim,468*Rise(.04f,.45f),v,-turn);
            Stamp(Clock,Aim,375*Pop(.16f,.357f),v*.88f,.36f*turn);
            for(int side=-1;side<=1;side+=2)
                Stamp(Mirror,Aim+V(side*(67+117*spread),25),side*241,.55f*v,side*(.13f+spread*.53f),1.3f,side<0?Blue:Rose);
            return;
        }
        for(int side=-1;side<=1;side+=2)
        {
            var color=side<0?Blue:Rose;
            float a=side*(.42f+turn*3.18f);
            var pivot=Aim+V(spread*side*43,0);
            // The two vanes run in opposite directions through the split.
            Stamp(Hand,pivot+Ray(a-Pi/2,63),92,v,a,2.2f,color);
            var q=Aim+V(0,side*50*spread);
            Silk(Source,Source.Lerp(q,.35f)+V(12,-173*side),Source.Lerp(q,.78f)+V(0,79*side),q,In(.66f,1.1f),In(.39f,.551f),11,Hold(.39f,.5f,.71f,1.08f),color);
            for(int i=0;i<8;i++)
            {
                float r=Hash(i+61);
                var piece=Aim+V(side*(22+spread*(71+r*110)),(i-3.5f)*38);
                Stamp(Prism,piece,23+45*r,spread,_t*5*side+i,1.6f,color);
            }
        }
        StrikeRay(Source,Aim,.50f,1.03f);
        Burst(Aim,.518f,154,19,-.53f);
        Stamp(Flash,Aim,558,Pulse(.46f,.57f,.93f),-1.24f,.4f,Rose);
    }

    private void Starlight()
    {
        int n=5+_rank*2;
        if (_behind)
        {
            float v=Hold(.19f,.35f,.63f,.985f);
            Stamp(Lace,Aim,361*Rise(.27f,.24f),v*.6f,-_t*1.07f);
            return;
        }
        var axis=(Aim-Source).Normalized().Orthogonal();
        for(int i=0;i<n;i++)
        {
            float h=Hash(8+i), t0=.5f+.028f*(i%4);
            var p=Aim+axis*((i-(n-1)*.5f)*Min(65,345f/n))+V(h*65-33,0);
            var color=Rose.Lerp(Blue,h);
            StrikeRay(Source,p,t0,.41f,.148f);
            float v=Pulse(t0,t0+.071f,t0+.334f);
            Stamp(Prism,p,109*Pop(t0,.104f),v,.38f+i*.94f+_t*2,1,color);
            Stamp(Star,p,211,v,-_t*2.1f+i,.84f,color);
            Burst(p,t0+.06f,67,6,i);
        }
    }
}
