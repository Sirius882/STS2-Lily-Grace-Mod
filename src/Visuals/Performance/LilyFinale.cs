using Godot;
using static Godot.Mathf;
using static Lily.Visuals.Plate;

namespace Lily.Visuals;

internal sealed partial class LilyPerformance
{
    private void Avenue()
    {
        float v=Hold(.097f,.418f,.824f,1.25f);
        var horizon=V(307,-265);
        if (_behind)
        {
            float aperture=Rise(.31f,.475f);
            Stamp(Arch,horizon,207*aperture,v,0,1.51f);
            Stamp(Shaft,horizon,294*aperture,v*.81f,-.16f,1.72f,_edge);
            Spark(horizon,172,aperture*v);
        }
        var origin=V(-49,-34);
        if (_behind) for(int i=11;i>=0;i--)
        {
            float f=i/11f;
            float g=1-Pow(1-f,1.45f);
            float up=Pop(.123f+.041f*i,.217f);
            var p=origin.Lerp(horizon+V(0,107),g)+V(0,55*(1-up));
            float size=176-122*g;
            for(int side=-1;side<=1;side+=2)
            {
                var tile=p+V(22*side*(1-g),15*side*(1-g));
                Stamp(Tile,tile,size*up,v,-.22f,.32f,side<0?Blue:White);
            }
            Stamp(Flash,p,size,v*Pulse(.17f+.041f*i,.306f+.041f*i,.49f+.041f*i),-.216f,.31f,_edge);
        }
        if (_behind) return;
        for(int j=0;j<4;j++)
            Ribbon(origin,horizon,.39f+.104f*j,.349f,84+59*j,4.77f,Page,64);
        Burst(horizon,.717f,97,16,.43f,Page);
    }

    private void Citadel()
    {
        float v=Hold(.069f,.39f,.977f,1.367f);
        if (_behind)
        {
            Stamp(Eclipse,V(-74,-387),601*Rise(.118f,.461f),v*.78f,-_t*.21f);
            Stamp(Lace,V(-74,-387),522*Rise(.118f,.445f),v*.61f,_t*.25f);
            for(int i=-2;i<=2;i++)
            {
                float f=Pop(.132f+Abs(i)*.079f+.054f*(i%2),.373f,.71f);
                var p=V(134*i,-34-(i==0?271:188)*f);
                Stamp(Tower,p,281,v,0,(i==0?2.11f:1.48f)*f);
            }
            return;
        }
        var c=V(247,-131);
        float gate=Rise(.323f,.346f);
        Stamp(Rampart,c,291,v,0,gate);
        for(int s=-1;s<=1;s+=2)
        {
            float t=Pop(.346f+.067f*s,.371f,.83f);
            Stamp(Tower,c+V(s*119,106-153*t),151,v,0,2.25f*t);
            float flag=In(.627f+.066f*s,.896f+.066f*s);
            Stamp(Banner,c+V(46+s*119,-202+39*(1-flag)),122*flag,v,.07f*Sin(_t*8+s));
        }
        Stamp(Tile,c+V(0,73),164*In(.61f,.87f),v,.15f,.38f);
        Burst(c+V(0,-57),.636f,132,19,0);
    }

    private void LastCurtain()
    {
        var c=Aim;float v=Hold(.061f,.403f,1.057f,1.53f);
        float shut=In(.54f,.88f)-In(1.071f,1.489f);
        if(_behind)
        {
            Stamp(Mist,c,583,v*.86f,_t*.29f,1.38f,_shadow);
            Stamp(Arch,c,363*Rise(.121f,.384f),v*.68f,0,1.44f);
            return;
        }
        Ground(c+V(0,183),519*Rise(.146f,.311f),v,_t);
        for(int s=-1;s<=1;s+=2)
        {
            Stamp(Shaft,c+V(s*79,-95),236*(1-.66f*shut),v*.79f,s*.41f,2.91f,_edge);
            var folds=c+V(s*(126-68*shut),-1-93*(1-Rise(.106f,.31f)));
            Stamp(Curtain,folds,-s*175,v,s*.043f,2.36f);
            var finial=c+V(s*(148-67*shut),33);
            Spark(finial,57,v);
        }
        Ribbon(Source,c,.282f,.317f,99,9,Plate.Lily);
        Stamp(Plate.Lily,c,209*Pop(.536f,.264f),v*.88f,-.39f+shut*.17f);
        Stamp(Flash,c,524,Pulse(.47f,.66f,.914f),0,.36f,Gold);
        Garland(c,27,234,.439f,1.033f);
        Burst(c,.849f,163,21,.19f,Petal);
    }

    private void LastTrain()
    {
        var c=Aim;
        float v=Hold(.138f,.368f,.917f,1.371f);
        if (_behind)
        {
            Stamp(Eclipse,c,469*Rise(.13f,.448f),v,-In(.33f,1.233f));
            Stamp(Clock,c,397*Rise(.189f,.358f),v*.73f,1.18f-_t*2.15f);
            return;
        }
        float end=In(.579f,1.035f);
        Stamp(Hourglass,c,219*Rise(.195f,.346f)*(1-end),v,In(.271f,.665f)*Pi);
        for(int k=0;k<9;k++)
        {
            float a=k*Tau/9;
            var p=c+Ray(a,189);
            Silk(p,p+Ray(a+Pi/2,91),c+Ray(a+.68f,135),c,In(.536f,.787f),In(.32f,.647f),4,v);
        }
        Stamp(Midnight,c,253*Pop(.552f,.315f),v,-_t*.71f);
        Stamp(Flash,c,551,Pulse(.553f,.679f,.923f),-.093f,.23f);
        Garland(c,22,236,.612f,.719f,Midnight);
        Burst(c,.63f,146,28,.28f,Prism);
    }

    private void Sentence()
    {
        var c=Aim;
        float v=Hold(.082f,.241f,1.103f,1.462f);
        float unfurl=In(.092f,.395f), depart=In(1.079f,1.475f);
        float since=Max(0,_t-_beat);
        float jolt=Sin(since*45)*Exp(-since*16);
        if (_behind)
        {
            Stamp(Mist,c,636,v*.93f,.19f*_t,1.16f,_shadow);
            Stamp(Arch,c,551*Rise(.084f,.341f),v*.86f,0,1.093f);
            Stamp(Shaft,c-V(43,38),298,v*.6f,.27f,1.79f,_edge);
            for(int side=-1;side<=1;side+=2)
            {
                var p=c+V(side*156,-129);
                Silk(p,p+V(side*101,59),p+V(side*80,287),c+V(0,233),
                    In(.817f,1.364f),In(.105f,.574f),4,v,Gold);
            }
            return;
        }
        if (v*_opacity<.005f || unfurl<=.001f) return;

        // Counter-reflect both the paper and the impression when the actor turns.
        var basis=_canvas.GlobalTransform;
        float facing=basis.X.Cross(basis.Y)<0 ? -1 : 1;
        float turn=facing*(.061f-.284f*(1-unfurl)+.028f*jolt+.018f*Sin(_t*5)+.137f*depart);
        var paper=c+V(facing*(16*depart-52*(1-unfurl)),18*(1-unfurl)-79*depart+18*jolt-7*Sin(5*_t));
        Vector2 OnPage(float x,float y) => paper+V(facing*x,y).Rotated(turn);
        const float factor=1.46f;
        float edge=-160+320*unfurl;
        Shine(c,519,v*.84f,_shadow,1.15f);
        _canvas.DrawSetTransform(paper,turn,V(facing*factor,factor));
        var paperArt=JudgmentArt.PlateTexture(_bank!,Writ,out var paperCell);
        var stampArt=JudgmentArt.PlateTexture(_bank!,Signet,out var stampCell);
        _canvas.DrawTextureRectRegion(paperArt,new Rect2(-160,-160,320,edge+160),
            new Rect2(paperCell.X,paperCell.Y,320,edge+160),
            new Color(White,v*_opacity));
        float curl=Hold(.133f,.187f,.325f,.39f);
        if (curl>.001f)
        {
            var left=OnPage(-155,edge*factor-6);
            var right=OnPage(155,edge*factor-6);
            Line(left,right,Blackberry,20,curl*.74f);
            Line(left,right,Gold,14,curl);
            Line(left-V(0,3),right-V(0,3),Pearl,5,curl);
            Stamp(Flash,(left+right)/2,407,curl*.82f,turn,.15f,Gold);
            Spark(left,42,curl);
            Spark(right,42,curl);
        }
        // The face of the stamp and the mark share a pivot on the sheet. The
        // heavy lacquer handle accelerates into a short hold, then peels away.
        var impression=OnPage(5,81);
        float slant=turn-facing*.234f;
        float wind=Rise(.22f,.164f);
        float t=Sat((_t-(_beat-.185f))/.185f);
        float air=1-t*t*(.48f+.52f*t);
        float lift=Rise(_beat+.052f,.271f);
        float body=Hold(.215f,.334f,_beat+.118f,_beat+.355f);
        var foot=impression+V(facing*((227+25*(1-wind))*air+212*lift),
            -(101+70*wind)*air-146*lift);
        float angle=slant+facing*((.36f+.12f*(1-wind))*air+.47f*lift);
        float contact=Pulse(_beat-.103f,_beat,_beat+.207f);
        Shine(impression,265,contact*.81f,Blackberry,.52f);
        if (_t>=_beat)
        {
            // Both islands use the atlas's six-pixel inset. The upper region
            // has its working face at y=177, the lower is centred on y=256.
            _canvas.DrawSetTransform(impression,slant,V(facing,1));
            _canvas.DrawTextureRectRegion(stampArt,new Rect2(-119,-53.5f,238,107),
                new Rect2(stampCell.X+38,stampCell.Y+201,244,110),
                new Color(White,v*_opacity*In(_beat+.015f,_beat+.068f)));
            Burst(impression,_beat,177,22,slant,Bead);
        }
        if (body>.002f)
        {
            var shadow=foot+V(facing*(14+25*air),12+22*air);
            _canvas.DrawSetTransform(shadow,angle,V(facing*1.21f,1.21f));
            var source=new Rect2(stampCell.X+38,stampCell.Y+5,244,190);
            var stamp=new Rect2(-122,-172,244,190);
            _canvas.DrawTextureRectRegion(stampArt,stamp,source,new Color(Blackberry,body*.51f*_opacity));
            _canvas.DrawSetTransform(foot,angle,V(facing*1.21f,1.21f));
            _canvas.DrawTextureRectRegion(stampArt,stamp,source,new Color(White,body*_opacity));
            Spark(foot+V(-71*facing,-56).Rotated(angle),58,body*Pulse(.231f,.361f,.568f));
            Stamp(Flash,foot,387,contact*.97f,angle,.157f,Gold);
        }
        // Points of reflected light skate around the dry edge of the ink.
        for(int s=-1;s<=1;s+=2)
        {
            float gleam=In(.683f,1.222f);
            var corner=impression+V(facing*s*(208*gleam-104),s*43).Rotated(slant);
            Spark(corner,52,.87f*Pulse(.683f,.916f+.067f*s,1.222f),slant);
            float revealed=Ease((edge*factor+177*s)/19);
            Spark(OnPage(141*s,-177*s),43,v*revealed*(.51f+.43f*Sin(_t*12+s)));
        }
    }

    private void Constellation()
    {
        var c=V(246,-331);
        float v=Hold(.1f,.367f,1.03f,1.448f);
        if (_behind)
        {
            Stamp(Orrery,c,521*Rise(.081f,.423f),v*.65f,.129f+_t*.42f);
            Stamp(Orbit,c,603*Rise(.123f,.421f),v*.75f,-_t*.78f);
            Stamp(Smoke,c,557,v*.54f,-_t,.83f,_light);
            return;
        }
        // Roll the dice inside the glass. The star polygon stays behind
        // both the meniscus and the dice so it cannot bisect a face.
        float vessel = Pop(.144f,.342f);
        float tilt = .078f*Sin(_t*7);
        for(int i=0;i<7;i++)
        {
            float a=_t*.83f+i*Tau/7;
            var p=c+V(Cos(a)*202,Sin(a)*176);
            var q=c+V(Cos(a+2*Tau/7)*202,Sin(a+2*Tau/7)*176);
            Line(p,q,Gold,1.3f,v*.41f);
            Spark(p,27+8*Sin(9*_t+i),v*.84f);
        }
        Decant(c,345*vessel,tilt,.83f,v);
        for(int s=-1;s<=1;s+=2)
        {
            float a=Rise(.244f+.046f*s,.55f+.071f*s);
            float b=a*5.71f+s*.847f+_t*2;
            var p=c+V(s*(39+6*Cos(b)),48+15*Sin(b)+s*7).Rotated(tilt)*vessel;
            var axis=V(Cos(b),Sin(b));
            for(int j=0;j<6;j++)
            {
                var star=p-axis*(j*7);
                Stamp(Star,star,20-j*2,.74f*v*(1-j*.11f),a*Tau+j,.94f,_edge);
            }
            Stamp(Die,p,77*Pop(.284f+.055f*s,.31f)*vessel,v,s*(1-a)*5.4f+.17f*s,.78f+.23f*Abs(Cos(a*Pi*4)));
            Spark(p+V(18,-19),32,Pulse(.642f+.06f*s,.824f+.06f*s,1.01f+.06f*s));
        }
        Stamp(Flash,c+V(0,-45),351,.57f*Pulse(.446f,.563f,.791f),.126f,.47f,_edge);
    }
}
