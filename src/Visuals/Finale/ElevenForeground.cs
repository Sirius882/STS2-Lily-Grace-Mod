using Godot;
using static Godot.Mathf;
using static Lily.Visuals.Plate;

namespace Lily.Visuals;

internal sealed partial class ElevenStage
{
    private void Prelude()
    {
        if(_time>=3.56f && _time<=9.68f) Fracture();
        if(_struck)
        {
            Wind();
            ForeField();
            Picture("edge",-256,-108,.91f-.58f*Day,2);
            Wash(new Color("fff1c8"),.52f*Pulse(6.188f,6.233f,6.41f));
        }
        // Only the skip glyph follows pointer motion. No caption covers a shot.
        float a=_inputLight*.73f;
        if (a>.005f && !_done.Task.IsCompleted)
        {
            var c=_skipArea.GetCenter();
            Line(c+V(-9,-10),c+V(5,0),2,Salt,a);
            Line(c+V(-9,10),c+V(5,0),2,Salt,a);
            Line(c+V(10,-10),c+V(10,10),2,Salt,a);
        }
    }
    private void Fracture()
    {
        float dt=_time-Impact;
        float lockOn=Hold(3.84f,5.972f,6.18f,6.33f);
        var impact=_target;
        if (lockOn>0)
        {
            var p=_muzzle;
            Tile(Halo,p,128+129*lockOn,.59f*lockOn,0,1,Sky);
            for(int i=0;i<33;i++)
            {
                float t=Sat((_time-3.83f-1.33f*H(i))/1.06f);
                var q=p+Polar(i*2.4f+1.93f*t,(1-t)*(163+231*H(i+731)))*V(1,.64f);
                Tile(Star,q,11+39*H(i+78),lockOn*Sin(Pi*t),_time+i,1,Water);
            }
        }
        if(dt<-.00008f)return;
        Beam(impact,dt);
        float fracture=Hold(6.209f,6.313f,6.386f,6.62f);
        Tile(Crack,impact,572,.47f*fracture,-.043f);
        // Hot fragments lead the lighter ash. Each triangular fleck has its
        // own spin and lift. Rotate a convex quad to avoid inverted paths.
        for(int i=0;i<436;i++)
        {
            float seed=H(i+309);
            float u=Sat((dt-(i<126?.067f:1.82f)*seed)/(.47f+1.25f*H(i+415)));
            if(u<=.0005f || u>=.9999f) continue;
            float a=i*2.4f+seed*.7f;
            float travel=1-Pow(1-u,3);
            float radius=(i<126?257:67)+H(i+297)*319;
            var p=impact+Polar(a,radius*travel);
            if (i>=126) p+=V(139*seed+93*Sin(i*2),340*seed+148*H(i+77));
            p+=V((323+211*seed)*u+47*Sin(a+u*6)*u,206*u*u-375*u*seed);
            float w=(2+19*H(i+12))*(1-.47f*u);
            float t=a+9*u*H(i+138);
            float opacity=Sin(Pi*Pow(u,.58f));
            if(i%6==0)
            {
                Tile(Star,p,4.73f*w,opacity,t,1,i%4==0?Salt:Glow);
                continue;
            }
            var dx=Polar(t,w);
            var dy=Polar(t+Pi*.5f,w*(.127f+.42f*Abs(Cos(9*u+i))));
            _fold[0]=p+dx;_fold[1]=p+dy;_fold[2]=p-dx*.7f;_fold[3]=p-dy*.62f;
            _ink.DrawSetTransform(Vector2.Zero);
            _ink.DrawColoredPolygon(_fold,Dye((i%4) switch{0=>Daybreak,1=>Ash,2=>Twilight,_=>Glow},opacity));
        }
    }
    private void Wind()
    {
        // Flowers lift on the same gust as the dress. Avoid the text area
        // on the score page, including when a wide viewport is in use.
        float day=Day;
        for(int i=0;i<183;i++)
        {
            float loop=2.61f+5.08f*H(i+88);
            float u=PosMod(H(i+32)+_drift/loop,1);
            float h=H(i+62),a=H(i)*Tau;
            float life=Sin(Pi*u);
            float range=2532;
            var pos=V(-327+u*range,836-h*691+68*Sin(i*.33f+u*8)+114*Cos(i+u*3));
            pos.X+=71*Sin(a+u*9);pos.Y+=226*(u-.63f)*u-75*life;
            float op=life*(1-Day*.71f);
            var distance=(pos-(_rest-V(0,.84f*_actor.LayoutHeight)))*V(.85f,1);
            op*=SmoothStep(77,164,distance.Length());
            if (_letter && pos.Y>242 && Abs(pos.X-960)<460) op*=1-.82f*SmoothStep(0,.8f,_letterAge);
            if (pos.Y>513 && pos.X is >538 and <1510) op*=1-Day*.83f;
            if (i%4==0)
                Tile(Petal,pos,22+34*H(i+122),op*.83f,a+u*8,.22f+.78f*Abs(Cos(a+u*13)),Glow.Lerp(Colors.White,day));
            else
                Tile(Star,pos,9+23*H(i+718),op*(.51f+.39f*Cos(a+u*27)),u*3,1,Daybreak.Lerp(Colors.White,day));
        }
    }
    private void ForeField()
    {
        float spring=Blooming;
        for(int layer=0;layer<3;layer++)
        {
            int count=59-14*layer;
            for(int i=0;i<count;i++)
            {
                int j=100*layer+i;
                float k=H(241+j);
                float x=-133+i*2216f/(count-1)+17*Sin(j);
                float y=884+97*layer+23*Sin(i*.47f)-47*k;
                float size=(76+53*layer)*(.51f+.66f*H(j+197));
                float wind=Sin(j*.13f+_drift*2)+.51f*Sin(j+_drift*3.39f);
                float springHere=_letter?1:In(8.871f+.43f*layer+.00058f*x,9.745f+.46f*layer+.00058f*x);
                float bloom=Sin(Pi*springHere);
                if(layer==0)
                {
                    y+=61*Day*SmoothStep(490,820,x);
                    // Keep the longest poet credit well above the meadow.
                    float opening=1-SmoothStep(377,570,Abs(x-960));
                    if(_letter)y+=63*opening*SmoothStep(0,1.01f,_letterAge);
                }
                if(layer>0) y+=.33f*size*Day;
                var p=V(x+wind*size*.097f,y-wind*.021f*size+23*bloom);
                Tile(FieldGrass,p+V(0,44+size*.34f),size*1.471f,.95f,.16f*wind,1,
                    Twilight.Lerp(Colors.White,.37f+.52f*spring));
                float a=k*Tau+wind*.134f;
                var shade=Glow.Lerp(new Color("baafcc"),.27f*layer);
                if(springHere<1) Tile(Poppy,p,size*(1-.85f*springHere),1-springHere,a,.721f,shade);
                Tile(Plate.Lily,p,size*springHere,springHere,a,.91f-.134f*k,new Color("fffde7").Lerp(new Color("7886b4"),.155f*layer));
                if(bloom>.02f) Tile(Star,p,size*1.33f,bloom,a,1,Salt);
            }
        }
    }
    private void Dove(Vector2 p,float size,float alpha,float tilt,float phase,bool sprig=false)
    {
        float f=Sin(phase), arch=Cos(phase);
        var bright=new Color("effcff");
        var root=p+V(4,-7).Rotated(tilt)*(size/240);
        // The palm and the primary feathers share their joint, with the far
        // wing turning an eighth-cycle earlier. Tail fans on each downstroke.
        Tile(PeaceWing,root,size*.94f,alpha,tilt+.71f+.24f*arch,.24f+.73f*Sin(phase+.47f),new Color("bad1ef"),70,93);
        Tile(DoveTail,p+V(-size*.279f,size*.049f).Rotated(tilt),size*.74f,alpha,tilt-1.81f+.13f*arch,.85f,bright,0,93);
        Tile(DoveBody,p,size,alpha,tilt);
        Tile(PeaceWing,root,size*1.18f,alpha,tilt-.213f+.307f*arch,.19f+.89f*f,bright,70,93);
        if(sprig)
            Tile(Olive,p+V(.443f*size,-.112f*size).Rotated(tilt),size*.363f,alpha,tilt+.86f+.116f*arch,.77f);
    }
    private void Flock()
    {
        if(_drift<9.81f)return;
        for(int i=0;i<12;i++)
        {
            float size=54+H(i+345)*73;
            float d=9.52f+H(i+16)*5.41f;
            float f=PosMod((_drift-9.37f)/d+i*.381966f,1);
            float band=H(i+347);
            float height=142+band*316+51*Sin(i+5*f)-82*Sin(Pi*f)+51*(1-f);
            var p=V(-228+f*2385,height);
            float alpha=In(9.81f,11.613f)*SmoothStep(0,.18f,f)*(1-SmoothStep(.82f,1,f));
            float mask=SmoothStep(207,416,Abs(p.X-960));
            alpha*=.23f+.77f*mask;
            if (_letter) alpha*=1-.90f*SmoothStep(0,.8f,_letterAge)*SmoothStep(215,305,p.Y)*(1-SmoothStep(358,495,Abs(p.X-960)));
            Dove(p,size,alpha,-.18f+.22f*Sin(6*f+i),_drift*(8.16f+1.41f*H(i+95))+i);
        }
        if(!_letter)
        {
            float t=In(10.82f,14.56f);
            var p=V(-89+2104*t,544-118*t-289*Sin(Pi*t)-83*Sin(Tau*t));
            Dove(p,204+48*Sin(Pi*t),Hold(10.861f,11.56f,13.739f,14.523f),-.24f+.18f*Sin(7*t),_drift*7.18f,true);
        }
    }
    private void Letter()
    {
        Wind(); ForeField();
        Picture("edge",-256,-108,.33f,2);
        DrawPrayer();
    }
}
