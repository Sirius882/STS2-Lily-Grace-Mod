using Godot;
using static Godot.Mathf;
using static Lily.Visuals.Plate;

namespace Lily.Visuals;

internal sealed partial class LilyPerformance
{
    private void Silence()
    {
        var p=Mantel+V(7,-26);
        if (_behind)
        {
            Stamp(Mist,p,489,Exposure,-_t*.37f,1,Blackberry);
            Stamp(Arch,p,414*Unfold,Exposure*.48f,0,1.27f,Blackberry);
            return;
        }
        for(int s=-1;s<=1;s+=2)
        {
            float u=In(.18f,.41f);
            Shine(p+V(33*s,-74),49,Exposure*.63f*u,Gold);
            for (int i=0;i<4;i++)
                Stamp(Lens,p+V(s*(139+i*26),0),115+36*i,Exposure*(1-In(.396f,.5f)),Pi/2,.19f,_light);
        }
        Stamp(Unspoken,p+V(0,26-26*In(.13f,.41f)),341*Unfold,Exposure,-.021f);
        for(int s=-1;s<=1;s+=2)Shine(p+V(23*s,-66),53,Pulse(.369f,.427f,.781f),Gold);
    }

    private void Keyhole()
    {
        var c=V(223,-348);
        if(_behind)
        {
            for(int i=0;i<4;i++)
                Stamp(Arch,c,370+99*i,Exposure*(.67f-.11f*i),0,1.39f,Blue);
            return;
        }
        float open=Hold(.426f,.619f,.852f,1.21f);
        for(int i=0;i<6;i++)
        {
            float u=Hold(.06f*i,.156f+.059f*i,.527f+.04f*i,.714f+.05f*i);
            Stamp(Footprint,V(42+35*i,-52-i*33),i%2==0?-61:61,u,.71f);
        }
        Stamp(DoorLock,c,261*Unfold,Exposure,.12f*(1-open));
        Stamp(BlueEye,c+V(0,9),131*Pop(.391f,.24f),open,-.14f,.36f+.56f*open);
        Shine(c,179,.62f*open);
    }

    private void WhiteGate()
    {
        var c=Mantel;
        float v=Exposure,open=In(.261f,_beat),sweep=In(_beat,1.185f);
        if(_behind)
        {
            Stamp(Arch,c,417*Unfold,v*.82f,0,1.31f);
            Stamp(Shaft,c,251*open,v*.8f,.064f,2.33f,White);
            return;
        }
        Stamp(DayGate,c,358*Unfold,v);
        for(int s=-1;s<=1;s+=2)
        {
            var p=c+V(s*(163-96*open+212*sweep),56*s);
            Stamp(CatClaw,p,s*154*Unfold,v*(1-sweep),s*(1.68f+.32f*sweep));
        }
        Stamp(Flash,c,617,Pulse(.584f,.676f,1.066f),Pi/2,.72f,White);
        Burst(c,.646f,221,27,.47f,Feather);
    }

    private void WakeBell()
    {
        var c=Mantel;
        float shake=Pulse(.373f,.488f,.93f);
        if(_behind)
        {
            Stamp(WindowFrame,V(-89,-378),496*Unfold,Exposure*.72f);
            Stamp(Cloud,V(-216+74*_t,-419),268,Exposure*.83f);
            return;
        }
        Stamp(Alarm,c+V(6*Sin(74*_t)*shake,-22*shake),231*Unfold,Exposure,.18f*Sin(62*_t)*shake);
        for(int s=-1;s<=1;s+=2)
            for(int i=0;i<3;i++)
            {
                float u=Sat((_t-.359f-.073f*i)/.44f);
                var p=c+V(s*(84+66*u),-52-63*u);
                Stamp(Flash,p,102,Sin(Pi*u),-s*.88f,.36f,Gold);
                Spark(p,43,Sin(Pi*u));
            }
        Burst(c,.481f,139,16,.177f,Star);
    }

    private void SoftLid()
    {
        float u=In(.313f,.68f);
        var p=Aim+V(0,-29+21*u);
        if(_behind)
        {
            Stamp(Moon,p+V(-23,6),337*Unfold,Exposure*.76f,.71f-_t*.61f);
            return;
        }
        Stamp(BlueEye,p,249*Unfold,Exposure*(1-In(.484f,.57f)),0,1-.84f*u);
        Stamp(ClosedEye,p,249*Unfold,Exposure*In(.485f,.568f),0,.55f+.45f*u);
        for(int i=0;i<13;i++)
        {
            float f=Sat((_t-.343f-.226f*Hash(i))/.76f);
            var q=p+V((Hash(i+27)-.5f)*232+13*Sin(7*f+i),33+115*f*f);
            Spark(q,19+17*Hash(81+i),Sin(Pi*f),f*3);
        }
    }

    private void CloudCradle()
    {
        float v=Exposure, tilt=.24f*Sin(6*_t);
        var p=Mantel+V(0,-28);
        if (_behind)
        {
            for(int j=0;j<4;j++)
                Stamp(Cloud,V(-253+169*j,-323+57*Sin(_t*3+j)),277*Unfold,v*.77f,.12f*Cos(_t+j));
            Stamp(Orbit,p,413*Unfold,v*.77f,_t*.51f);
            return;
        }
        for(int s=-1;s<=1;s+=2)
        {
            var a=p+V(s*82,52).Rotated(tilt);
            Stamp(Cloud,a,s*198*Unfold,v,tilt+s*.13f);
            Stamp(Plate.Lily,a+V(s*29,18),85*Pop(.436f,.265f),v,tilt+s*.279f);
        }
        var star=p+V(0,-144+143*Rise(.385f,.439f)).Rotated(tilt);
        Stamp(Star,star,195*Unfold,v,tilt,1,Gold);
        Shine(star,204,v*.87f,IceLilac);
        Burst(star,_impact,142,16,.16f,Bubble);
    }

    private void Promise()
    {
        var p=Mantel;
        float touch=In(.175f,.49f)*(1-.54f*In(.57f,.94f));
        if(_behind)
        {
            Stamp(Shield,p,279*Pop(.47f,.251f),.76f*Exposure*In(.401f,.59f));
            return;
        }
        for(int s=-1;s<=1;s+=2)
        {
            var a=p+V(s*((s<0?73:54)+93*(1-touch)),s*6);
            Stamp(Fist,a,-s*(s<0?183:137)*Unfold,Exposure,-s*.139f);
            float ring=Rise(.452f+.044f*s,.416f);
            Stamp(Lens,p,(452+86*s)*ring,Sin(Pi*ring),s*.27f,.812f,Gold);
        }
        Spark(p,106,Pulse(.44f,.5f,.66f));
        Burst(p,.49f,148,15,.162f,Star);
    }

    private void FoldedStar()
    {
        var c=V(221,-333);
        float collapse=In(.25f,_beat);
        if(_behind)
        {
            Stamp(Orrery,c,467*Unfold,Exposure*.84f,-_t*.47f);
            return;
        }
        for(int j=0;j<3;j++)
        {
            float a=j*Pi/3;
            Stamp(Orbit,c,349*Unfold,Exposure,a+_t*.44f,.41f);
            float phase=3*_t+j*2.1f;
            var p=c+V(166*Cos(phase),65*Sin(phase)).Rotated(a+_t*.44f)*(1-collapse);
            Stamp(Bead,p,61,Exposure);
        }
        Stamp(Star,c,186*Pop(.451f,.312f),Exposure,_t*.9f,1,Blue);
        Stamp(Prism,c,115*Pop(.463f,.313f),Exposure,-.57f+_t*.81f);
        Burst(c,.521f,214,25,.57f,Star);
    }

    private void Reflection()
    {
        var c=Mantel;
        float t=In(.149f,.49f),r=In(.558f,1.29f);
        if(_behind)
        {
            Stamp(Mirror,c,329*Unfold,Exposure*.82f,.026f,1.21f);
            return;
        }
        for(int s=-1;s<=1;s+=2)
        {
            var p=c+V(s*(139-89*t+66*r),12-81*r);
            Stamp(Profile,p,-s*167*Unfold,Exposure,-s*(.31f-.22f*t));
            Ribbon(p,c+V(0,-154),.494f,.393f,91,4,Petal,s*62);
        }
        Stamp(Heart,c+V(0,66-39*r),82*Pop(.49f,.26f),Exposure);
        Spark(c,96,Pulse(.439f,.49f,.694f));
    }

    private void Nightmare()
    {
        var c=Mantel;
        float pull=In(.264f,.579f);
        if(_behind)
        {
            for(int s=-1;s<=1;s+=2)
                Stamp(Thorn,c+V(s*(198-101*pull),-9),s*296*Unfold,Exposure,s*.174f,1.63f,Rose);
        }
        var center=c+V(11*Sin(_t*9),55-92*pull+22*Sin(_t*7));
        if(_behind)for(int i=-2;i<=2;i++)
        {
            var p=c+V(i*86,-289);var b=center+V(i*31,13*i);
            Silk(p,p+V(63*(1-pull),99),b+V(-91*(1-pull),-81),b,0,Unfold,2.7f,Exposure,Rose);
        }
        if(_behind)return;
        Stamp(Witness,center,296*Unfold,Exposure,-.16f*Sin(_t*6));
        Stamp(Midnight,center+V(22,81),155*Pop(_beat,.29f),Exposure,_t*.71f);
        Stamp(IrisCross,center+V(22,81),64*Pop(.636f,.391f),Exposure,-_t*.21f);
    }

    private void RedIris()
    {
        var p=Mantel;
        if(_behind)
        {
            Stamp(Eclipse,p,442*Unfold,Exposure*.83f,.061f+_t*.45f);
            return;
        }
        Stamp(IrisCross,p,226*Unfold,Exposure,-.87f+Rise(.248f,.286f));
        Stamp(Crack,p,297*Rise(.459f,.198f),Exposure,.32f,1,Rose);
        Stamp(Flash,p,497,Pulse(.451f,.497f,.775f),.071f,.43f,Rose);
        Burst(p,.473f,186,22,.53f,Prism);
    }

    private void StillSleeping()
    {
        var p=V(224,-328+13*Sin(_t*5));
        if(_behind)
        {
            Stamp(Moon,V(-132,-456),371*Unfold,Exposure,-.56f);
            Stamp(Cloud,V(-135,-271),306*Unfold,Exposure*.74f);
            return;
        }
        Stamp(Pillow,p,246*Unfold,Exposure,-.36f+.063f*Cos(_t*4));
        Stamp(ClosedEye,p+V(-6,-8),144*Unfold,Exposure,-.36f,1,Gold);
        var lamp=p+V(137,-69);
        Stamp(Candle,lamp,122,Exposure);
        Shine(lamp+V(0,-33),191,Exposure*(1-In(.58f,.91f)),Gold);
        for(int j=0;j<5;j++)
        {
            float u=Sat((_t-.261f-j*.122f)/.837f);
            var b=p+V(-47+91*Sin(3*u+j),-41-169*u);
            Stamp(Bubble,b,67+33*u,Sin(u*Pi),_t);
            Stamp(Petal,b,37,Sin(u*Pi),j+u*4);
        }
    }
}
