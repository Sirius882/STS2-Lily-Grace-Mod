using Godot;
using static Godot.Mathf;
using static Lily.Visuals.Plate;

namespace Lily.Visuals;

internal sealed partial class LilyPerformance
{
    private void FloralBank(Vector2 origin,int count,float step,float span,float time,Plate bloom,float height=0)
    {
        for(int j=0;j<count;j++)
        {
            float seed=Hash(j+count),x=(j-(count-1)*.5f)*step;
            float u=Rise(time+.157f*seed+.00042f*Abs(x),.34f);
            float turn=.37f*Sin(4*_t+j*4);
            var a=origin+V(x,13*Cos(j*7));
            var p=a+V(15*turn,-(height+37+seed*52)*u);
            Silk(a,a+V(4,-27),p+V(23*turn,21),p,0,u,4,Exposure,new Color("80deb4"));
            Stamp(Leaf,p+V(9,13),44*u,Exposure,1.03f+turn);
            Stamp(bloom,p,(.61f+.53f*seed)*span*u,Exposure,turn+j*2.22f,.78f+.19f*seed);
        }
    }

    private void Meadow()
    {
        if(_behind)
        {
            for(int j=-1;j<=1;j++)
            {
                Stamp(Cloud,V(207*j-42*_t,-473+53*Sin(j)),295*Unfold,Exposure);
                Stamp(FieldGrass,V(209*j,-88),252*Unfold,Exposure,.047f*Cos(4*_t+j));
            }
            Stamp(Friend,V(-169,-239),298*Unfold,Exposure);
            Stamp(Traveller,V(221,-201),232*Unfold,Exposure);
            return;
        }
        FloralBank(V(0,-4),13,48,74,.369f,Plate.Lily);
        for(int i=0;i<3;i++)
        {
            float t=In(.377f+.063f*i,1.047f+.064f*i);
            Silk(V(-349,-102),V(9,-307+i*33),V(71,-39),V(376,-206),t-.312f,t,5,Exposure,Gold);
        }
    }

    private void CathedralChoir()
    {
        if(_behind)
        {
            Stamp(Rosette,V(-42,-337),491*Unfold,Exposure*.86f,_t*.26f);
            Stamp(Arch,V(-42,-352),444*Unfold,Exposure,.021f,1.46f);
        }
        for(int j=0;j<_targets.Length;j++)
        {
            var c=_targets[j];
            if(_behind)
            {
                Wings(c,.267f,284,.96f*Exposure);
                continue;
            }
            var feet=j<_ground.Length ? _front.ToLocal(_ground[j]):V(c.X,-13);
            Ground(feet,344*Rise(.21f,.572f),Exposure,.25f*j+_t*.51f);
            for(int i=-2;i<=2;i++)
            {
                float t=Sat((_t-.26f-Hash(i+11)*.32f)/.662f);
                var p=c+V(51*i,-211+411*t);
                Stamp(Shaft,p,43,Sin(Pi*t)*.77f,0,3.73f,IceLilac);
                Stamp(Feather,p,79,Sin(Pi*t),t*4+i);
            }
            Burst(c,_impact,147,17,.478f*j,Petal);
        }
    }

    private void FlowerSea()
    {
        for(int i=0;i<4;i++)
        {
            int n=7+i*4;
            float r=69+i*72;
            for(int j=0;j<n;j++)
            {
                float a=Tau*j/n+.37f*i+_t*.11f;
                if((Sin(a)<0)!=_behind)continue;
                float u=Pop(.139f+i*.127f+Hash(j+13*i)*.13f,.36f);
                var p=V(r*Cos(a),-71+r*Sin(a)*.213f-22*u+9*Sin(_t*7+a*2));
                Stamp(Plate.Lily,p,(64+12*i+19*Hash(j))*u*(.96f+Sin(a)*.27f),Exposure,a+.16f*Sin(_t*7+j),.742f,i%2==0?IceLilac:White);
                if(j%3==0)Spark(p+V(-2,-19),42,Exposure*u);
            }
        }
        Garland(V(0,-246),29,339,.521f,.937f,Petal);
    }

    private void ButterflySky()
    {
        var river=V(275,-465);
        if(_behind)
        {
            Stamp(Mist,river,644*Unfold,Exposure,-.61f,.71f,new Color("192350"));
            Stamp(Mist,river,537*Unfold,Exposure,-.61f,.41f,new Color("314b9c"));
            for(int j=0;j<63;j++)
            {
                float a=Hash(j)*1.76f-.88f;
                float t=Hash(j+92)*2-1;
                var p=river+V(t*246,-123*t+61*Sin(4*t+_t*2)+61*a);
                Stamp(Star,p,7+21*Hash(j+29),Exposure*(.62f+.38f*Sin(_t*8+j)),_t+j);
            }
            return;
        }
        var bottle=V(184,-273);
        Decant(bottle,156*Unfold,-.147f,.85f-.36f*In(.49f,.91f),Exposure,true);
        for(int s=-1;s<=1;s+=2)
        {
            var p=bottle+V(0,-69);var a=p+V(s*136,-137+38*s);var b=river+V(162*s,-138*s);
            var end=river+V(133+57*s,-62+59*s);
            for(int j=0;j<4;j++)
            {
                float u=In(.251f+j*.101f,1.083f+j*.064f);
                var q=Curve(p,a,b,end,u);
                if(j==0)Silk(p,a,b,end,In(.749f,1.193f),u,6,Exposure,Blue);
                float span=(j==0?151:93-11*j)*(.67f+.37f*Sin(Pi*u));
                float rot=.24f*s+.32f*Cos(7*u);
                float flap=.38f+.62f*Abs(Cos(_t*13+j));
                float alpha=Exposure*Sin(Pi*u);
                Stamp(Butterfly,q+V(-7,8),span*1.12f,alpha,rot,flap,new Color("111859"));
                Stamp(Butterfly,q,span,alpha,rot,flap,new Color(2.1f,2.3f,2.8f));
            }
        }
        Burst(river,.79f,94,10,.23f,Star);
    }

    private void RuinBloom()
    {
        if(_behind)
        {
            for(int s=-1;s<=1;s+=2)
            {
                Stamp(Ruin,V(171*s,-299),391*Unfold,Exposure);
                Stamp(FieldGrass,V(172*s,-109),314*Unfold,Exposure,.098f*Sin(_t*6));
            }
            return;
        }
        FloralBank(V(0,-18),10,57,76,.19f,Poppy);
        var p=V(192,-87-159*Rise(.368f,.49f));
        Silk(V(175,-36),V(141,-120),p+V(54,94),p,0,1,8,Exposure);
        Stamp(Plate.Lily,p,218*Pop(.451f,.391f),Exposure,.31f*Sin(_t*5));
        Burst(p,_impact,154,23,.361f,Star);
    }

    private void Demobilize()
    {
        float drop=In(.336f,1.07f);
        if(_behind)
        {
            Stamp(Eclipse,V(-138,-366-79*drop),553*Unfold,Exposure,.29f,1,Gold);
            Stamp(Ruin,V(-151,-191),409*Unfold,Exposure*.89f);
            Stamp(Shaft,V(147,-355),316,Exposure,.31f,2.53f,Gold);
            return;
        }
        var p=V(196+47*drop,-388+212*drop);
        Stamp(BlueCoat,p,248*Unfold,Exposure*(1-In(.65f,1.113f)),.04f-.61f*drop);
        Garland(p,22,214,.49f,.71f,Feather);
        FloralBank(V(0,-7),12,56,81,.489f,Plate.Lily);
    }

    private void Companions()
    {
        if(_behind)
        {
            for(int i=-3;i<=3;i++)
            {
                float u=Rise(.049f*Abs(i)+.129f,.531f);
                var q=V(i*(74+21*u),-216+41*Cos(i*1.8f));
                Stamp(i%2==0?Witness:Friend,q,(101+214*u)*(1-.09f*Abs(i)),Exposure*.88f,.035f*Sin(_t*5+i));
                Stamp(Shaft,q,94,Exposure*.53f,.068f*i,3.91f,Blue);
            }
            return;
        }
        var p=V(303,-496+11*Sin(_t*5));
        Stamp(Helmet,p,156*Pop(.221f,.434f),Exposure,-.24f+.3f*In(.337f,.62f));
        Ribbon(Source,p,.321f,.219f,67,6,Feather);
        Burst(p,_impact,143,19,.41f,Star);
    }

    private void QuietArch()
    {
        if(_behind)
        {
            Stamp(Ruin,V(-137,-293),497*Unfold,Exposure*.79f,0,1,Blue);
            Stamp(Arch,V(69,-328),431*Unfold,Exposure,0,1.47f,Blue);
            for(int i=0;i<6;i++)
                for(int s=-1;s<=1;s+=2)
                {
                    var p=V(s*(118+34*i),-308+29*i);
                    float u=Rise(.117f+.091f*i,.317f);
                    Stamp(Witness,p,(112+26*i)*u,Exposure,0,1,Blue);
                    Shine(p+V(0,-41-9*i),123,u*Exposure*.66f,Blue);
                }
            return;
        }
        for(int j=0;j<14;j++)
        {
            float t=Sat((_t-.051f*j-.195f)/.749f);
            var p=V((Hash(j)-.5f)*(106+258*t),-304+271*t*t);
            Stamp(Star,p,24+31*t,Sin(Pi*t),_t*j*.27f,.86f,Blue);
        }
        Stamp(Lantern,V(188,-304+16*Sin(_t*6)),147*Unfold,Exposure,_t*.16f);
    }

    private void UnnamedWar()
    {
        var p=V(236,-109);
        if(_behind)
        {
            for(int j=-1;j<=1;j++)Stamp(Ruin,V(218*j,-158),297*Unfold,Exposure,0,1.42f);
            Stamp(Smoke,V(162,-343),664,Exposure*.76f,-_t*.42f,1,Blackberry);
            return;
        }
        Stamp(Traveller,p+V(-43,0),184*Unfold,Exposure);
        Stamp(Friend,p+V(43,-16),215*Unfold,Exposure);
        float t=In(.261f,.714f);
        var glow=V(-359+574*t,-627+175*t);
        Stamp(Flash,glow,452,Sin(t*Pi),.281f,.31f,Pearl);
        Spark(glow,114,Pulse(.47f,.608f,.766f));
        for(int j=0;j<11;j++)
        {
            float u=Sat((_t-.526f-.13f*Hash(j))/.814f);
            var a=V(192+Hash(j+8)*197+21*Sin(j+7*u),-462+289*u*u);
            Stamp(Feather,a,37,Sin(Pi*u),j+u*7,.36f+.58f*Abs(Sin(u*6+j)),j%2==0?IceLilac:Rose);
        }
        Stamp(Poppy,p+V(0,69),76*Pop(.82f,.39f),Exposure);
    }
}
