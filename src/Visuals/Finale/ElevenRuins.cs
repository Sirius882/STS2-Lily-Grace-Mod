using Godot;
using static Godot.Mathf;
using static Lily.Visuals.Plate;

namespace Lily.Visuals;

internal sealed partial class ElevenStage
{
    // The source paintings share landscapes.py's 1920 x 1080 coordinates.
    // Boundaries pass through the bridge keystones, rivet bands and lamp wires.
    // Keep the very same pieces after the collapse, including on a skipped shot.
    private static readonly Color WinterSteel = new(.51f,.86f,1.27f);
    private static readonly Color WinterStone = new(.42f,.91f,1.32f);

    private void FallenStation(float day)
    {
        float t=_letter ? 5f : _time-DissolveAt;
        var stone=Colors.White.Lerp(WinterStone,day);
        var steel=Colors.White.Lerp(WinterSteel,day);
        _ink.DrawSetTransform(Vector2.Zero);
        _ink.DrawTexture(_paint["ruin"],V(-256,192),Dye(stone,.91f-.51f*day));

        // The smoke of the city cools to a thin layer of valley mist.
        for(int i=0;i<6;i++)
        {
            float wave=_drift*.31f+i*1.9f;
            Tile(Mist,V(163+332*i+34*Sin(wave),574+26*Sin(wave*1.43f)),
                703,.19f,.01f,.54f,Glow.Lerp(Air,day));
        }
        var arch=_paint["arch"];
        var rails=_paint["rails"];
        steel=Dye(steel,1-.14f*day);
        stone=Dye(stone,.98f-.28f*day);
        if(t<=0)
        {
            _ink.DrawSetTransform(Vector2.Zero);
            _ink.DrawTexture(rails,V(-256,612),stone);
        }
        else CrumblingViaduct(rails,t,stone);
        StationSupports(t,steel);
        StationRoof(arch,t,steel,day);
        if(t>0) ShatteredBallast(t,day);
        if(t<1.52f)
        {
            // Break the filament before the cable snaps.
            for(int side=-1;side<=1;side+=2)
            {
                var lamp=V(960+732*side,369);
                float flame=1-SmoothStep(.04f,.27f,t+(side==1?.09f:0));
                if(flame<=0) continue;
                float light=flame*(.77f+.13f*Cos(9*_drift+side)+.09f*Sin(67*_drift));
                Tile(Halo,lamp,225,light,0,1,Glow);
                Tile(Star,lamp,112,flame,.22f,1,Daybreak);
            }
        }
        if(t>0 && t<3.97f) ViaductDust(t,day);
        // Cool haze lies in front of the wreckage so solid beams stay opaque.
        if(day>.001f)
            for(int i=0;i<5;i++)
            {
                float x=-120+540*i+27*Sin(_drift*.27f+2*i);
                Tile(Halo,V(x,651+17*Cos(i)),1280,.47f*day,0,.58f,new Color("77acda"));
            }
    }

    // A weak joint starts by rotating, followed by free fall, one damped
    // rebound and a short skid. Translation is continuous at each impact.
    private void BrokenBay(Texture2D source, Vector2 origin, Rect2 region, Vector2 pivot,
        float age, float duration, Vector2 shift, float angle, Color light)
    {
        float u=Sat(age/duration);
        float fall=u*u;
        float after=Max(0,age-duration);
        float bounce=Sat(after/(.095f+duration*.14f));
        float lift=4*bounce*(1-bounce);
        float abrasion=SmoothStep(0,.242f,after);
        float turn=angle*(u*(.19f+.81f*u)-.044f*lift);
        Vector2 pos=pivot+V(shift.X*(u*(.71f+.29f*u)+.047f*abrasion),
            shift.Y*fall-(2.3f+Abs(shift.Y)*.016f)*lift);
        _ink.DrawSetTransform(pos,turn);
        _ink.DrawTextureRectRegion(source,new Rect2(region.Position-pivot,region.Size),
            new Rect2(region.Position-origin,region.Size),light);
    }

    private void CrumblingViaduct(Texture2D rails,float t,Color light)
    {
        // Long spans bend around the last standing pier, then slide off it.
        // Cut at the crown of four different arches, never at every pier.
        void Span(int a,int b,int pin,float start,float time,float tilt,float drop,float slide)
        {
            BrokenBay(rails,V(-256,612),new Rect2(a,612,b-a,238),V(pin,686),
                t-start,time,V(slide,drop),tilt,light);
        }
        Span(-256,334,58,.88f,1.29f,.203f,9,-14);
        Span(334,1070,702,.48f,1.15f,-.132f,58,33);
        Span(1070,1438,1254,.04f,.62f,.238f,80,-11);
        Span(1438,2176,1806,.26f,1.04f,-.181f,38,17);
    }

    private static float Rebound(float age,float duration)
    {
        float u=Sat(age/duration);
        return 4*u*(1-u);
    }

    private void StationRoof(Texture2D arch,float t,Color light,float day)
    {
        // Only two joints tear, at x=449 and 1291. The short springer, crown
        // and eastern haunch are rigid bodies. All four torn ends live in
        // their own beam's coordinates, including after it hits the track.
        Transform2D Piece(int lo,int hi,Vector2 pin,Vector2 arrival,float angle)
        {
            var pose=new Transform2D(angle,arrival-pin.Rotated(angle));
            _ink.DrawSetTransform(pose.Origin,angle);
            _ink.DrawTextureRectRegion(arch,new Rect2(lo,-108,hi-lo,690),
                new Rect2(lo+256,0,hi-lo,690),light);
            return pose;
        }
        var dark=new Color("21192f").Lerp(new Color("192f4c"),day);
        var bright=new Color("ee9a59").Lerp(new Color("9ec2d7"),day);
        void Split(Transform2D pose,Vector2 joint,int dir,float age,float rake,int seed)
        {
            if(age<=0) return;
            float open=SmoothStep(0,.32f,age);
            float spring=1+.21f*Sin(age*22)*Exp(-age*3.8f);
            // The outer flange kinks, the web rolls back on itself and
            // the slender tie springs loose. Each has a different yield.
            for(int i=0;i<3;i++)
            {
                float off=i==0?-1:i==1?.84f:-.43f;
                float stretch=(i==0?86:i==1?63:42)*(.78f+.47f*H(seed+i));
                float bend=(i==0?-49:i==1?33:-31)*spring*(.79f+.58f*H(seed+31+i));
                float width=i==0?8.5f:i==1?10:4.6f;
                var basePoint=joint+V(-dir*6,off*(seed<10?14:21));
                var a=pose*basePoint;
                Vector2 Rod(float x,float y) => pose*(basePoint+V(dir*x,rake*dir*x+y)*open);
                var b=Rod(stretch*.42f,0);
                var c=Rod(stretch*(i==2?1.24f:.79f),bend*.23f);
                var d=Rod(stretch*(i==2?.56f:1f),bend);
                Vector2 prev=a;
                for(int j=1;j<=10;j++)
                {
                    float f=j*.1f;
                    var point=Cubic(a,b,c,d,f);
                    var edge=(point-prev).Normalized().Orthogonal()*(dir*width*.24f);
                    Line(prev,point,width*(1-.47f*f),dark,open*light.A);
                    Line(prev+edge,point+edge,1.9f,bright,open*.84f);
                    prev=point;
                }
                Line(prev,prev+(c-d).Normalized()*4,2.8f,bright,open*.95f);
            }
        }

        // Shot side tears loose first. Its foot is driven outward under
        // load. The western end stays pinned until the last rivets shear.
        float e=Sat((t-.20f)/1.53f);
        float eb=Rebound(t-1.73f,.23f);
        var east=Piece(1291,2176,V(1795,513),
            V(1795+228*SmoothStep(0,1,e),513+309*e*e-11*eb),-.555f*e*e+.024f*eb);
        Split(east,V(1291,16),-1,t-.105f,.16f,22);
        float w=Sat((t-.87f)/1.54f);
        float wb=Rebound(t-2.41f,.19f);
        var west=Piece(-256,449,V(129,513),
            V(129-295*SmoothStep(0,1,w),513+268*w*w-6*wb),.711f*w*w-.021f*wb);
        Split(west,V(449,55),1,t-.68f,-.31f,1);

        // The crown first swings about the left joint. Once the right tip
        // hits the ground it becomes the fulcrum as the left end comes down.
        float swing=Sat((t-.105f)/1.30f);
        float fall=Sat((t-.68f)/1.39f);
        float y=55+642*fall*fall-12*Rebound(t-2.07f,.177f);
        float turn=.786f*swing*swing;
        const float reach=842.903f;
        float contact=Asin(Clamp((739-y)/reach,0,1))+.04629f;
        float overlap=Max(0,.09f-Abs(turn-contact));
        turn=Min(turn,contact)-overlap*overlap/.36f;
        float drift=SmoothStep(.68f,2.16f,t);
        var crown=Piece(449,1291,V(449,55),V(449+31*drift-52*Sin(Pi*drift),y),turn);
        Split(crown,V(449,55),-1,t-.68f,-.29f,5);
        Split(crown,V(1291,16),1,t-.105f,.18f,32);
    }

    private void StationSupports(float t,Color light)
    {
        var frame=_paint["gallery"];
        // Each gallery folds as a unit at its base. The roof bears on a
        // second hinge, keeping the riveted canopy attached to the columns.
        for(int side=-1;side<=1;side+=2)
        {
            bool west=side>0;
            float start=west?.81f:.09f;
            float duration=west?1.41f:1.21f;
            float u=Sat((t-start)/duration);
            float hinge=u*u*(1.32f-.32f*u);
            float rebound=Rebound(t-start-duration,.21f);
            float tilt=side*((west?1.451f:1.586f)*hinge-.026f*rebound);
            float x=west?-256:1600;
            var foot=V(west?128:1792,749);
            var joint=V(foot.X,120);
            var basePin=foot+V(-side*(west?238:8)*u*u,22*hinge-4*rebound);
            var top=basePin+(joint-foot).Rotated(tilt);
            void Section(int y,int height,Vector2 pin,Vector2 at,float angle)
            {
                _ink.DrawSetTransform(at,angle);
                _ink.DrawTextureRectRegion(frame,new Rect2(V(x,y)-pin,V(576,height)),
                    new Rect2(x+256,y+108,576,height),light);
            }
            Section(120,729,foot,basePin,tilt);
            float roll=side*(west?.205f:.318f)*SmoothStep(.24f,1,u)+.039f*side*rebound;
            Section(-108,228,joint,top,roll);
            // The connecting plates crush as the deck rolls away from
            // the columns. Their ends remain pinned at the two flanges.
            for(int j=-1;j<=1;j+=2)
            {
                var plate=top+V(j*16,0).Rotated(tilt);
                var bolt=top+V(j*18,-8).Rotated(roll);
                Line(plate,bolt,10,new Color("27233c"),light.A);
                Line(plate,bolt,2,new Color("de9061"),light.A);
            }
            float snap=west?.75f:.157f;
            float flight=west?.88f:.853f;
            float a=Sat((t-snap)/flight);
            var anchor=top+V(100*side,-2).Rotated(roll);
            var hook=V(960-732*side,118);
            var position=hook.Lerp(anchor,1-SmoothStep(0,.08f,a))+V(0,251)+
                V(side*(west?71:37)*a,371*a*a-10*Rebound(t-snap-flight,.177f));
            float whip=SmoothStep(0,.45f,a);
            float cable=204-62*whip;
            var tip=anchor+V(-side*63*whip*Sin(a*9)*Exp(-a),cable);
            float curl=whip*side*(49+24*Cos(10*a));
            var previous=anchor;
            for(int j=1;j<=12;j++)
            {
                var p=Cubic(anchor,anchor+V(-curl*.6f,57),tip+V(curl,-51),tip,j/12f);
                Line(previous,p,2.9f,new Color("27233c"),(1-SmoothStep(.43f,.99f,u))*light.A);
                previous=p;
            }
            float spin=side*(west?-1.88f:1.33f)*a;
            _ink.DrawSetTransform(position,spin);
            _ink.DrawTextureRectRegion(frame,new Rect2(-42,-52,84,110),
                new Rect2(960-732*side+256-42,921+108-52,84,110),light);
        }
    }

    private void ShatteredBallast(float t,float day)
    {
        // Slate and broken sleepers remain in the same positions at dawn.
        var deep=new Color("322033").Lerp(new Color("476d94"),day);
        var edge=new Color("da8756").Lerp(new Color("9ecbe1"),day);
        for(int i=0;i<29;i++)
        {
            float x=H(i+445)*2368-224;
            float weight=H(i+118);
            float age=t-.62f-Abs(1344-x)*.00056f-.77f*H(i+194);
            if (age<=0) continue;
            float u=Sat(age/(.39f+.33f*weight));
            float life=SmoothStep(0,.16f,u);
            float slope=H(i+65)-.5f;
            float y=671+57*H(i+269);
            float high=24+53*H(i+77);
            var p=V(x+137*u*slope,y+22*u*u-4*high*u*(1-u));
            var d=Polar(slope*1.6f+3.9f*(1-u),6+14*weight);
            var normal=d.Orthogonal()*.21f;
            Line(p-d,p+d,5+11*weight,deep,life*(.93f-.18f*day));
            Line(p-d+normal,p+normal,1.6f,edge,life*.68f);
        }
    }

    private void ViaductDust(float t,float day)
    {
        // Dust jets trail masonry impacts. Fine fragments are carried
        // farther than the heavier oxide flakes as the wind changes.
        for(int i=0;i<28;i++)
        {
            float x=-190+85*i;
            float arrival=i%2==0?.53f+Abs(1344-x)*.00056f:1.13f+Abs(x-960)*.00098f;
            float u=Sat((t-arrival-.146f*H(i+559))/(1.04f+.67f*H(i+361)));
            if(u<=0 || u>=1) continue;
            var p=V(x+91*u,721-128*u-24*Sin(Pi*u));
            Tile(Smoke,p,(136+332*u)*(.72f+.43f*H(i+97)),.56f*Sin(Pi*Pow(u,.64f)),
                -.24f*u,.54f+.21f*u,Daybreak.Lerp(Water,day));
        }
        for(int i=0;i<114;i++)
        {
            float x=-86+2117*H(i+703);
            float u=Sat((t-.68f-Abs(x-960)*.00093f-.91f*H(i+94))/(.44f+.96f*H(i+837)));
            if(u<=0 || u>=1) continue;
            var p=V(x+97*u+49*Sin(i+4*u),686-133*u-87*Sin(Pi*u));
            Tile(Star,p,6+24*H(i+742),.83f*Sin(Pi*u),5*u+i,1,Daybreak.Lerp(Air,day));
        }
    }
}

