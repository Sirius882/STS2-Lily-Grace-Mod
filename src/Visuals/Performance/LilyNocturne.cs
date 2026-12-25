using Godot;
using static Godot.Mathf;
using static Lily.Visuals.Plate;

namespace Lily.Visuals;

internal sealed partial class LilyPerformance
{
    private void MusicStaff(Vector2 p,float start,float width,float v)
    {
        for(int j=-2;j<=2;j++)
        {
            var q=p+V(0,j*13);
            Silk(q+V(-width,21),q+V(-52,-124),q+V(47,141),q+V(width,-53),
                In(start+.69f,start+1.16f),In(start,start+.42f),2.31f,v,Gold);
        }
        for(int i=0;i<8;i++)
        {
            float t=Sat((_t-start-.059f*i)/.77f);
            var q=p+V(width*(i/4f-1)+42*t,-59*t*t-37*Sin(i*1.31f));
            Stamp(Note,q,67+21*t,Sin(Pi*t),-.36f+.29f*Sin(7*t+i));
        }
    }
    private void Requiem()
    {
        var p=Aim;
        if(_behind)
        {
            Stamp(Moon,p,389*Unfold,Exposure,.76f-.76f*_t);
            Stamp(Traveller,p+V(0,36-176*In(.41f,1.341f)),245*Unfold,Exposure*(1-In(.92f,1.36f)));
            return;
        }
        MusicStaff(p,.199f,272,Exposure);
        Ribbon(Source,p,.31f,.29f,102,6,Feather);
        Burst(p,_impact,166,20,.38f,Star);
        Stamp(Plate.Lily,p,153*Pop(.653f,.443f),Exposure,.78f-_t*.6f);
        Garland(p,11,187,.72f,.734f);
    }

    private void Fireworks()
    {
        if (_behind)
        {
            Stamp(Bridge,V(-49,-111),711*Unfold,Exposure*.78f,0,.611f);
            Stamp(Moon,V(274,-419),187*Unfold,Exposure*.78f,.71f);
        }
        for(int j=0;j<5;j++)
        {
            bool far=j%2==0;
            if(far!=_behind)continue;
            var p=V((far?-1:1)*(171+Hash(j)*133),-316-212*Hash(18+j));
            float t0=.385f+.137f*j;
            float u=In(t0-.341f,t0);
            var foot=V(p.X,-77);
            Silk(foot,foot+V(17,-61),p+V(-33,166),p,In(t0-.14f,t0+.05f),u,5,Exposure,Gold);
            for(int i=0;i<24;i++)
            {
                float t=Sat((_t-t0)/(.639f+.137f*Hash(i)));
                var ray=Ray(i*Tau/24,128+56*Hash(i+j));
                Vector2 Point(float age)=>p+ray*(1-Pow(1-age,3))+V(0,128*age*age);
                var q=Point(t);
                float alpha=Sin(Pi*Sqrt(t));
                Line(Point(Max(0,t-.119f)),q,i%2==0?Gold:IceLilac,3,alpha);
                Spark(q,18+14*Hash(j+i),alpha,t*4);
            }
            Shine(p,217,Pulse(t0-.01f,t0+.05f,t0+.223f),j%2==0?Gold:Rose);
        }
    }

    private void BlackCat()
    {
        var c=V(223,-273);
        float u=Rise(.171f,.397f);
        if (_behind)
        {
            Stamp(DoorLock,c+V(-59,-92),276*Unfold,Exposure*.86f);
            Stamp(Shaft,c,221,Exposure*.8f,-.23f,2.01f,Gold);
            return;
        }
        var q=c+V(0,115*(1-u)-11*Sin(7*_t));
        var baseTail=q+V(33,53);
        var tail=baseTail+V(77+28*Sin(_t*6),-54-26*Cos(_t*5));
        for (int j=0;j<2;j++)
        {
            Vector2 Point(float u)=>Curve(baseTail,baseTail+V(148,41),tail+V(19,-87),tail,u);
            for(int i=0;i<24;i++)Line(Point(i/24f),Point((i+1)/24f),j==0?Gold:Blackberry,j==0?18:14,Exposure);
        }
        float blink=Pulse(.64f,.706f,.816f);
        Stamp(blink>.49f?ClosedKitten:Kitten,q,218*Unfold,Exposure,-.074f*Sin(6*_t));
        var key=q+V(86+27*Cos(_t*6),58+32*Sin(_t*6));
        Stamp(TinyKey,key,108*Pop(.354f,.251f),Exposure,-.72f+_t*1.08f);
        Spark(key,64,Pulse(.39f,.497f,.671f));
    }

    private void WhiteCat()
    {
        float t=In(.167f,.591f);
        if (_behind)
        {
            Stamp(WindowFrame,V(-162,-369),371*Unfold,Exposure*.66f);
            Stamp(Teapot,V(221,-218),244*Unfold,Exposure,.119f*Sin(_t*6));
            return;
        }
        var p=V(201,-287).Lerp(Aim,t)+V(0,-121*Sin(t*Pi));
        float u=In(.581f,1.24f);
        Stamp(WhiteKitten,p+V(68*t-91*u,-86*t-54*u),193*Unfold,Hold(.113f,.316f,.997f,1.29f),-.46f+.71f*t);
        for(int j=0;j<5;j++)
        {
            float a=Sat((_t-.169f-.067f*j)/.41f);
            var q=V(201,-287).Lerp(Aim,j*.25f)+V(0,(j%2==0?-27:14)+41);
            Stamp(Paw,q,71,Sin(a*Pi),1.03f);
        }
        Stamp(Paw,Aim+V(0,63),132*Pop(_impact-.049f,.183f),Hold(.443f,.558f,.691f,.91f),.35f);
        Burst(Aim+V(0,61),_impact,122,17,.311f,Bubble);
    }

    private void BellStaff()
    {
        var c=V(227,-368);
        if(_behind)
        {
            Stamp(Orbit,c,409*Unfold,Exposure,_t*.49f);
            MusicStaff(BodyCenter,.153f,349,Exposure*.78f);
            return;
        }
        for(int j=-1;j<=1;j++)
        {
            float hit=_beat+.102f*j;
            float a=Sin(23*(_t-hit))*Exp(-5*Max(0,_t-hit))*.61f*In(hit-.169f,hit);
            var top=c+V(91*j,-151+41*Abs(j));
            var p=top+V(0,107+23*Abs(j)).Rotated(a);
            Line(top,p,Gold,3,Exposure);
            Stamp(Chime,p,(141-28*Abs(j))*Unfold,Exposure,a);
            float u=Rise(hit,.571f);
            Stamp(Lens,p,207*u,Sin(Pi*u),a,.849f);
            Spark(p+V(0,37),71,Pulse(hit-.01f,hit+.05f,hit+.232f));
        }
    }

    private void Observatory()
    {
        var c=Mantel+V(0,44);
        if (_behind)
        {
            Stamp(Compass,c,343*Unfold,Exposure*.71f,_t*.38f);
            return;
        }
        Stamp(Microscope,c,242*Unfold,Exposure);
        var slide=c+V(-38,24);
        var lens=slide+V(126,-172)*Rise(.314f,.331f);
        Line(slide,lens,MintGlass,3,Exposure);
        Stamp(Specimen,lens,172*Pop(.362f,.297f),Exposure,_t*.266f);
        for(int j=0;j<5;j++)
        {
            float a=j*Tau/5+.34f*_t;
            var p=lens+Ray(a,47*Rise(.495f,.339f));
            Stamp(Plate.Lily,p,49*Pop(.487f,.362f),Exposure,a);
        }
        Spark(slide,61,Pulse(.463f,.55f,.737f));
    }
    private static readonly Color MintGlass=new("91ffe9");

    private void LostVoice()
    {
        var p=Mantel;
        float drop=In(.582f,1.24f);
        if(_behind)
        {
            Stamp(WindowFrame,V(-111,-383),452*Unfold,Exposure*.67f,-.16f);
            Stamp(Crack,p,413*Rise(.549f,.268f),Exposure);
            return;
        }
        var phone=p+V(63*drop,107*drop*drop);
        float a=-1.04f+1.74f*drop;
        var cord=phone+V(-81,61).Rotated(a);
        for(int j=0;j<18;j++)
        {
            var q=cord+V(6*Sin(_t*6+j),j*7);
            Stamp(Lens,q,24,Exposure,.3f,.64f);
        }
        _canvas.DrawSetTransform(Vector2.Zero);
        for(int j=0;j<_path.Length;j++)
        {
            float h=(1-In(.531f,.624f))*39*Sin(j*1.77f+_t*34)*Sin(j*.26f);
            _path[j]=p+V(-160+10*j,105+h);
        }
        _canvas.DrawPolyline(_path,new Color(IceLilac,Exposure*_opacity*(1-In(.76f,.98f))),3,true);
        Stamp(Handset,phone,251*Unfold,Exposure,a);
        Burst(p,_impact,193,17,.483f,Prism);
    }

    private void PrismCat()
    {
        var p=Mantel;
        float t=In(.889f,1.372f);
        if(_behind)
        {
            Stamp(DayGate,V(119,-359),468*Unfold,Exposure);
            Stamp(Orrery,p,498*Unfold,Exposure,_t*.671f);
            return;
        }
        var cat=p.Lerp(HeartPoint,t);
        float v=Exposure*(1-t);
        Stamp(WindowFrame,cat,345*Unfold,v*.43f,.04f);
        Stamp(Meta,cat,329*Unfold,v,.08f*Cos(_t*6));
        for(int i=0;i<5;i++)
        {
            float a=i*Tau/5+_t*3;
            var q=cat+Ray(a,192-155*t);
            Stamp(Prism,q,62,v,a+.17f,1,Color.FromHsv(i*.19f,.48f,1));
            Spark(q,46,v,a);
        }
        Garland(cat,21,263,.39f,.871f,Star,true);
        Spark(HeartPoint,144,Pulse(1.159f,1.302f,1.476f),_t*.83f);
    }

    private void PianoFlower()
    {
        var c=V(163,-243);
        if(_behind)
        {
            Stamp(Record,V(-162,-379),343*Unfold,Exposure,_t*.72f);
            MusicStaff(V(21,-364),.159f,336,Exposure);
            return;
        }
        for(int i=0;i<2;i++)
            for(int j=0;j<10;j++)
            {
                if(i==1 && j is 2 or 6 or 9)continue;
                float accent=Pulse(.29f+j*.054f,.357f+j*.054f,.59f+j*.054f);
                var p=c+V(35*j-158+i*17,13*accent-14*Cos(j*.39f)-23*i);
                Stamp(i==1?EbonyKey:IvoryKey,p,(i==1?101:121)*Unfold,Exposure,-.088f);
                if(i!=0)continue;
                Shine(p,81,accent,Gold);
                var note=p+V(0,-44);
                float u=Sat((_t-.311f-j*.054f)/.63f);
                Stamp(j%2==0?Note:Petal,note+V(29*Sin(u*5),-156*u),63,Sin(u*Pi),u*.85f);
            }
        Stamp(Plate.Lily,c+V(117,-51),128*Pop(.423f,.337f),Exposure,-.73f+_t*.46f);
    }

    private void Warrant()
    {
        float v=Hold(.117f,.29f,1.186f,1.63f);
        var c=V(233,-347);
        if(_behind)
        {
            for(int j=-3;j<=3;j++)
            {
                var q=V(j*102,-253-39*Cos(j*2));
                Stamp(j%2==0?Friend:Witness,q,286*Rise(.14f+.046f*Abs(j),.32f),v*.81f);
            }
            FloralBank(V(0,-51),12,58,85,.18f,Poppy);
            return;
        }
        float facing=_canvas.GlobalTransform.Determinant()<0?-1:1;
        for(int s=-1;s<=1;s+=2)
        {
            float ash=In(.859f+.043f*s,1.369f+.043f*s);
            var q=c+V(s*(43+97*ash),66*ash);
            Stamp(s<0?Page:Writ,q,267*facing*Unfold,v*(1-ash),s*(.17f+.37f*ash));
            for(int j=0;j<19;j++)
            {
                float u=Sat((_t-.783f-.237f*Hash(j))/.552f);
                var p=q+V(s*84*Hash(j+38)+u*58*Sin(j+7*u),107-199*Hash(j)-147*u);
                Stamp(Prism,p,12+23*Hash(j*2),Sin(u*Pi),u*6+j,.61f,j%2==0?_shadow:Gold);
            }
        }
        var p0=c+V(11,24);
        Stamp(RedWax,p0,114*Pop(.62f,.164f),v*(1-In(.929f,1.263f)),-.13f);
        float air=1-In(.351f,.64f),lift=In(.727f,.98f);
        var foot=p0+V(36*air+52*lift,-162*air-121*lift);
        _canvas.DrawSetTransform(foot,-.11f*air-.014f+.23f*lift,V(facing*.72f,.72f));
        _canvas.DrawTextureRectRegion(_bank!,new Rect2(-122,-172,244,190),
            new Rect2(((int)Signet&7)*320+38,((int)Signet>>3)*320+5,244,190),
            new Color(White,_opacity*Hold(.25f,.38f,.712f,.957f)));
        Stamp(Flash,p0,417,Pulse(.624f,.66f,.872f),.14f,.413f,Gold);
        Burst(p0,_impact,174,22,.261f,Star);
        Stamp(Plate.Lily,c+V(0,-56*In(.982f,1.541f)),189*Pop(.941f,.359f),In(.938f,1.21f),.87f-.58f*_t);
    }
}
