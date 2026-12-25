using Godot;
using static Godot.Mathf;
using static Lily.Visuals.Plate;

namespace Lily.Visuals;

internal sealed partial class LilyPerformance
{
    private void OnPlatform(float x,float y,float width,float alpha)
    {
        var p=V(x,y);
        Stamp(Station,p,width*Unfold,alpha);
        for(int j=-2;j<=2;j++)
        {
            float fall=In(.086f+.033f*j,.473f+.041f*j);
            var q=p+V(j*width*.16f,width*(.07f-.16f*fall));
            Stamp(Shaft,q,76,alpha*fall*.51f,.21f,3.2f,Gold);
        }
    }

    private void Homeward()
    {
        float v=Exposure;
        if (_behind)
        {
            OnPlatform(-90,-346,508,v*.76f);
            for(int i=0;i<6;i++)
            {
                float light=v*(1-In(.43f+.089f*i,.637f+.084f*i));
                var p=V(-261+115*i,-145+41*Sin(i));
                Stamp(Lantern,p,104,v);
                Shine(p,166,light,Blue);
            }
            return;
        }
        var a=V(427,-187);var b=V(323,-601);
        float t=In(.203f,.81f);
        var destination=Source+V(72,49);
        var p1=Curve(a,b,destination+V(36,-124),destination,t);
        Stamp(Ticket,p1,163-108*t,v*(1-In(.8f,1.04f)),1.48f-1.72f*t);
        Ribbon(a,destination,.19f,.62f,187,3);
        Stamp(Plate.Lily,destination+V(31,28),83*Pop(_beat,.31f),v,.94f-_t*.5f);
        Garland(destination,18,217,.12f,.85f,Petal,true);
    }

    private void RunSignal()
    {
        var end=Aim.DistanceTo(BodyCenter)<123 ? V(250,-294):Aim;
        if (_behind)
        {
            for(int j=0;j<3;j++)
            {
                float t=Sat((_t-.236f*j)/.79f);
                Stamp(Tower,V(422-t*755,-209),294,.73f*Sin(Pi*t),.091f,1.41f);
                Stamp(Flash,V(538-t*755,-172-j*42),639,.94f*Sin(Pi*t),-.086f,.083f,Gold);
            }
            return;
        }
        var start=V(101,-203);
        Ribbon(start,end,.21f,.235f,72,8,Star);
        for(int j=0;j<6;j++)
        {
            float t=Sat((_t-.12f-.05f*j)/.61f);
            var p=start.Lerp(end,j/5f)+V(0,67-35*Sin(j*.61f)+14*(j%2));
            Stamp(Footprint,p,68*(1+t*.35f),Sin(Pi*t),1.31f+.26f*(j%2),1,Gold);
        }
        Stamp(Banner,end,195*Pop(.332f,.21f),Exposure,.102f*Cos(_t*12));
        Garland(end,14,213,.38f,.61f,Leaf);
    }

    private void WindowSeat()
    {
        var p=V(223,-344);
        float t=In(.113f,1.23f),v=Exposure;
        if (_behind)
        {
            for(int j=0;j<4;j++)
            {
                float w=PosMod(j*.25f+t*.71f,1);
                Stamp(Cloud,V(429-765*w,-471+56*Sin(j*4)),243,v*Sin(w*Pi));
            }
            Stamp(WindowFrame,V(108-176*t,-326),542*Unfold,v,.015f,1.23f);
            Stamp(Bridge,V(81-173*t,-138),443,v*.54f,.11f,.41f);
            return;
        }
        for(int j=0;j<3;j++)
        {
            float f=In(.18f+j*.09f,.92f+j*.09f);
            var q=p+V(163-534*f,41*j+96*Sin(f*Tau)-11);
            Stamp(Page,q,127,v*Sin(f*Pi),-.88f+1.92f*f,.23f+.77f*Abs(Cos(6*f+j)));
        }
        float u=In(.4f,1.28f);
        var head=Source+V(184*u,-107*u-49*Sin(Tau*u));
        Ribbon(Source,head,.44f,.51f,26,3);
        Stamp(Butterfly,head,146*Pop(.42f,.28f),v,-.29f+.31f*Cos(7*u),.23f+.74f*Abs(Cos(_t*15)));
    }

    private void OldTrain()
    {
        float v=Exposure;
        if (_behind)
        {
            for(int j=-1;j<=1;j++)
                Stamp(Bridge,V(82+302*j,-291+32*j),355*Unfold,v,.106f);
            for(int i=0;i<4;i++)
            {
                float u=Sat((_t-.074f-i*.19f)/.86f);
                var p=V(-317+868*u,-406+95*u);
                Stamp(i==0?EngineFront:Railcar,p+V(0,i==0?-18:0),i==0?288:224,v*Sin(Pi*u)*1.93f,.105f);
                Stamp(Flash,p+V(-98,17),312,Sin(Pi*u)*.71f,.101f,.14f,Gold);
                if(i==0)
                {
                    for(int j=1;j<8;j++)
                        Stamp(Cloud,p+V(53-j*34,-61-17*j+9*Cos(_t*15-j)),62+j*14,Sin(Pi*u)*(.94f-j*.103f));
                }
            }
            return;
        }
        for(int j=0;j<6;j++)
        {
            float t=Sat((_t-j*.098f-.19f)/.816f);
            var q=V(459-745*t,-179+39*Sin(j+6*t));
            Stamp(Ticket,q,98+7*j,Sin(Pi*t),j+3*t,.34f+.66f*Abs(Sin(t*8)));
        }
        Stamp(Dial,V(350,-565),144*Pop(.33f,.34f),v,-_t*.36f);
        Spark(V(350,-565),96,Pulse(.51f,.597f,.79f));
    }

    private void CelestialExpress()
    {
        float v=Exposure;
        Vector2 Track(float t)=>Curve(V(-367,-132),V(52,-220),V(277,-656),V(479,-533),Sat(t));
        if (_behind)
        {
            Stamp(Moon,V(-227,-465),248*Unfold,v,-.67f);
            Stamp(Orrery,V(126,-394),593*Unfold,.67f*v,-_t*.37f);
            for(int j=0;j<35;j++)
            {
                float u=j/35f, width=1.1f-.68f*u;
                var p=Track(u);var q=Track(u+.02857f);
                var n=(q-p).Normalized().Orthogonal()*12*width;
                for(int s=-1;s<=1;s+=2)Line(p+n*s,q+n*s,IceLilac,3*width,v);
                Line(p-n*1.61f,p+n*1.61f,Blue,4*width,v);
                Spark(p,19+9*Cos(6*_t+j),v);
            }
        }
        for(int j=5;j>=0;j--)
        {
            float u=Sat((_t-.144f-.124f*j)/.977f);
            if ((u<.47f)!=_behind)continue;
            var p=Track(u);float w=1.2f-.65f*u;
            var dir=(Track(u+.01f)-Track(u-.01f)).Normalized();
            var center=p+dir.Orthogonal()*38*w;
            Stamp(j==0?EngineFront:Railcar,center,147*w,Sin(Pi*u)*1.49f,dir.Angle());
            Shine(center,131*w,.73f*Sin(Pi*u),Gold);
            if(j==0)Spark(center+dir*59*w,65*w,Sin(Pi*u),dir.Angle(),Gold);
        }
    }

    private void Sightline()
    {
        float v=Exposure,t=In(.1f,1.37f);
        var p=V(231,-346);
        if (_behind)
        {
            Stamp(Bridge,V(-203+297*t,-225),551*Unfold,v*.81f,.14f);
            Stamp(WindowFrame,V(208-263*t,-352),493*Unfold,v,.08f,1.24f);
            Stamp(Cloud,V(318-148*t,-499),373*Unfold,v*.78f);
            return;
        }
        Stamp(Plate.Lily,p,226*Pop(.28f,.43f),v,.36f-.51f*t);
        float eye=Hold(.47f,.72f,.88f,1.22f);
        Spark(p,77,eye,.17f,Blue);
        Stamp(Butterfly,p+V(62+71*t,-24-93*t),86*eye,eye,-.11f,.33f+.66f*Abs(Sin(18*_t)));
        Ribbon(Source,p,.29f,.24f,39,6);
        Garland(p,17,189,.48f,.795f,Petal);
    }

    private void LightOnWater(Vector2 p,float size,float a,float v)
    {
        var mirror=V(p.X,-43+Abs(-43-p.Y)*.198f);
        Stamp(LanternSky,p,size,v,a);
        Shine(p,size*1.53f,.61f*v,Gold);
        Stamp(LanternSky,mirror,size,v*.41f,-a,-.271f);
        for(int i=0;i<3;i++)Stamp(Lens,mirror+V(0,i*6),size*(.56f+.32f*i+.13f*Sin(5*_t+i)),v*(.57f-.11f*i),0,.125f,Gold);
    }

    private void LanternRelease()
    {
        float v=Exposure;
        if (_behind)
        {
            for(int j=0;j<10;j++)
            {
                float f=Sat((_t-.16f*Hash(j)) / 1.51f);
                var p=V(739*Hash(51+j)-320+21*Sin(j+4*_t),-23-(371+Hash(j)*299)*f);
                LightOnWater(p,53+38*Hash(72+j),.148f*Sin(7*_t+j),v*.89f);
            }
            return;
        }
        for(int j=0;j<_targets.Length;j++)
        {
            float u=In(.18f+.05f*j,1.51f);
            var p=_targets[j]+V(17*Sin(_t*6+j)+(_targets[j].DistanceTo(BodyCenter)<158?194:0),185-u*325);
            LightOnWater(p,149*Unfold,.138f*Cos(5*_t+j),v);
            Spark(p,71,Pulse(.43f,.57f+.05f*j,.91f+.05f*j));
        }
    }

    private void WaterLights()
    {
        if(_behind)
        {
            for(int j=-1;j<=1;j++)
            {
                var p=V(267*j,-182+42*Cos(j*2));
                Stamp(Cottage,p,294*Unfold,Exposure);
                Stamp(Cottage,p+V(9,194),294*Unfold,.33f*Exposure,0,-.43f,Blue);
            }
            return;
        }
        for(int i=0;i<4;i++)
        {
            var p=V(-198+i*157+35*Sin(i+_t*1.51f),-87-31*Sin(_t*3+i));
            LightOnWater(p,103*Unfold,.17f*Cos(3*_t+i),Exposure);
        }
        Ribbon(Source,V(251,-98),.423f,.45f,44,4,Star);
    }

    private void Luggage()
    {
        if (_behind) OnPlatform(-97,-334,474,Exposure*.76f);
        for(int j=-1;j<=1;j++)
        {
            if (_behind != (j==0)) continue;
            float start=.221f+.085f*(j+1),u=Pop(start,.29f),open=Rise(start+.19f,.31f);
            var p=V(217*j,-15-u*(105-42*Abs(j)));
            Stamp(Suitcase,p,201*u,Exposure,j*.09f);
            for(int i=-1;i<=1;i++)
            {
                var flower=p+V(i*43*open,-43-46*open-15*Cos(i*2));
                Stamp(Plate.Lily,flower,(91-13*Abs(i))*open,Exposure,i*.36f+.18f*Sin(_t*5+j));
            }
            var f=In(start+.31f,1.32f+.08f*j);
            Stamp(Ticket,p+V(86*Sin(Tau*f),-393*f),128*(1-f*.53f),Sin(Pi*f),j+.71f+f*3.98f);
        }
        if (!_behind) Garland(V(0,-158),21,331,.556f,.838f);
    }
}
