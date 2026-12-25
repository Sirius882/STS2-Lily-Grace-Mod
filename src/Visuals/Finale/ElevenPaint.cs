using Godot;
using static Godot.Mathf;
using static Lily.Visuals.Plate;

namespace Lily.Visuals;

/// <summary>Four depth groups in the station, painted on both sides of the
/// original skeletons. Distances in the 1920 by 1080 composition plane.</summary>
internal sealed partial class ElevenStage
{
    private const string Images="res://lily/images/ui/";
    private Texture2D _enamel=null!, _glass=null!;
    private readonly Dictionary<string,Texture2D> _paint=new();
    private ElevenPlane _ink=null!;
    private readonly Vector2[] _fold=new Vector2[4];
    private static readonly Color Salt=new("fff9e5"), Daybreak=new("ffd995"),
        Glow=new("ff9776"), Air=new("acf2ff"), Sky=new("81ccff"), Twilight=new("25152e"),
        Ocean=new("103263"), Ash=new("483553"), Water=new("dbf8ff");
    private void LoadPaint()
    {
        _enamel=GD.Load<Texture2D>(Images+"atelier/enamel.png");
        _glass=GD.Load<Texture2D>(Images+"atelier/encore.png");
        foreach (string k in new[]{"blue","dusk","ruin","rails","arch","gallery","field","poppies","atlas","edge","beam"})
        {
            var art=GD.Load<Texture2D>(Images+"eleven/"+k+".png");
            if (art==null) throw new InvalidOperationException("Missing station layer "+k);
            _paint.Add(k,art);
        }
    }
    private static Vector2 V(float x,float y) => new(x,y);
    private static Vector2 Polar(float a,float r) => Vector2.FromAngle(a)*r;
    private static float H(int i)
    {
        uint n=unchecked(((uint)i+0x9e3779b9)*0x7feb352d);
        n^=n>>16;n=unchecked(n*0x846ca68b);n^=n>>15;
        return (n&0xFFFFFF)/16777216f;
    }
    private static float Sat(float v) => Clamp(v,0,1);
    private float In(float first,float last) => SmoothStep(first,last,_time);
    private float Hold(float start,float a,float b,float end) => In(start,a)*(1-In(b,end));
    private float Pulse(float start,float apex,float end) => Hold(start,apex,apex,end);
    private static Color Dye(Color c,float amount) => new(c,Sat(amount)*c.A);
    private void Rect(Rect2 rect,Color c,float v)
    {
        if(v<=.002f)return;
        _ink.DrawSetTransform(Vector2.Zero);
        _ink.DrawRect(rect,Dye(c,v));
    }
    private void Wash(Color c,float alpha) => Rect(new Rect2(-5000,-5000,12000,12000),c,alpha);
    private void Picture(string name,float x,float y,float alpha=1,float scale=1,float angle=0)
    {
        if (alpha<=.002f)return;
        var im=_paint[name];
        _ink.DrawSetTransform(V(x,y),angle,Vector2.One*scale);
        _ink.DrawTexture(im,Vector2.Zero,Dye(Colors.White,alpha));
    }
    private void Tile(Plate key,Vector2 pivot,float width,float alpha=1,float turn=0,
        float vertical=1,Color? tint=null,float px=0,float py=0)
    {
        if (alpha<.003f || Abs(width)<.15f || Abs(vertical)<.002f) return;
        int i=(int)key;
        _ink.DrawSetTransform(pivot,turn,V(width/320,Abs(width)*vertical/320));
        var atlas=JudgmentArt.PlateTexture(i<64?_enamel:_glass,key,out var cell);
        _ink.DrawTextureRectRegion(atlas,new Rect2(-160-px,-160-py,320,320),
            new Rect2(cell,V(320,320)),Dye(tint??Colors.White,alpha));
    }
    private void Line(Vector2 a,Vector2 b,float w,Color c,float opacity)
    {
        if (opacity<.003f || w<.13f) return;
        _ink.DrawSetTransform(Vector2.Zero);
        _ink.DrawLine(a,b,Dye(c,opacity),w,true);
    }
    private void Ring(Vector2 p,float radius,Color color,float alpha,float w=1.5f,float ang=0,float arc=Tau)
    {
        if (alpha<.003f || arc<.01f || radius<.15f)return;
        _ink.DrawSetTransform(Vector2.Zero);
        _ink.DrawArc(p,radius,ang,ang+arc,112,Dye(color,alpha),w,true);
    }
    internal void Paint(ElevenPlane layer,bool foreground)
    {
        if (!_ready)return;
        _ink=layer;
        if (!foreground) Landscape();
        else
        {
            if (_struck || _letter) NearGrass();
            if (_letter) Letter();
            else Prelude();
        }
        layer.DrawSetTransform(Vector2.Zero);
    }
    // The ash shader and the new sky begin on the same draw. Flowers retain
    // their colour a little longer near the camera as the wave passes.
    private float Day => _letter?1:In(DissolveAt,11.85f);
    private float Blooming => _letter?1:In(DissolveAt,11.85f);
    private void Landscape()
    {
        if (!_letter && !_struck)
        {
            // Keep the actual room and its moving lights visible up to ignition.
            Wash(Twilight,.18f*In(3.5f,6.15f));
            return;
        }
        float day=Day;
        Wash(Twilight,1);
        if(day<1)
        {
            Picture("dusk",-256-1.1f*_time,-108-2*Sin(.33f*_drift));
            Tile(Halo,V(686,245),1135,.69f,0,1,Daybreak);
        }
        Picture("blue",-256,-108,day,4f/3f);
        FallenStation(day);
        if (day<1) Wash(Twilight,.26f*(1-day));
        if (!_letter) Backlight();
        // Match both painted horizons to the feet inherited from the room.
        // Keep the red bank opaque under the changing flowers until the pale
        // stems have grown in. The trusses must never show through the turf.
        FlowerBank("poppies",595+16*day,1-SmoothStep(.68f,1,day));
        FlowerBank("field",611+18*(1-day),.89f*day);
        SealOfPeace();
        Flock();
        float k=_actor.LayoutHeight/638;
        Tile(Halo,_rest+V(-42,-412)*k,1031*k,.3f,0,1,Glow.Lerp(Air,day));
        Tile(Halo,_rest-V(0,8)*k,579*k,.63f,0,.158f,Twilight);
        if (!_letter)
        {
            float weight=Hold(6.764f,7.243f,7.85f,8.863f);
            Tile(Halo,_enemyFoot+V(-66,-21)*_figureRatio,836*_figureRatio,.69f*weight,0,.164f,Twilight);
            Tile(Halo,_enemyFoot+V(196,-14)*_figureRatio,419*_figureRatio,.57f*weight,0,.185f,Twilight);
        }
    }

    private readonly Vector2[] _ridge=new Vector2[4], _ridgeUv=[Vector2.Zero,Vector2.Right,Vector2.One,Vector2.Down];
    private readonly Color[] _ridgeTint=new Color[1];
    private void FlowerBank(string texture,float origin,float opacity)
    {
        if (opacity<=.002f) return;
        Texture2D page=_paint[texture];
        float width=page.GetWidth(),height=page.GetHeight();
        _ridgeTint[0]=Dye(Colors.White,opacity);
        _ink.DrawSetTransform(Vector2.Zero);
        // The slope is defined in the painting's own coordinates. Move
        // contiguous strips without stretching the blossoms, or the actor.
        // The shoulder feathers out to the unchanged field below the poem.
        float BankY(float x)
        {
            float slope=31*Sin(.004f*x)+27*Sin(.006f*x+2.13f);
            float close=1-SmoothStep(50,362,Abs(x-_rest.X));
            float landing=1-SmoothStep(145,478,Abs(x-1440));
            float y=Lerp(origin,Min(origin,558-slope),.53f*landing);
            return Lerp(y,Clamp(_rest.Y-186-slope,499,645),close);
        }
        float left=-256;
        float baseY=BankY(left);
        const int strips=38;
        for (int i=1;i<=strips;i++)
        {
            float u=i/(float)strips;
            float right=-256+width*u, y=BankY(right);
            _ridge[0]=V(left,baseY);_ridge[1]=V(right,y);
            _ridge[2]=V(right,y+height);_ridge[3]=V(left,baseY+height);
            _ridgeUv[0].X=_ridgeUv[3].X=(i-1)/(float)strips;
            _ridgeUv[1].X=_ridgeUv[2].X=u;
            _ink.DrawPolygon(_ridge,_ridgeTint,_ridgeUv,page);
            left=right;baseY=y;
        }
    }

    private void NearGrass()
    {
        // Only the shortest blades cross the soles. Taller plants flank the
        // ankles, with their roots below the contact shadow. Ground flowers
        // by the wreckage give the scattered pieces the same depth cue.
        float day=Day;
        var leaf=new Color("945057").Lerp(new Color("95b69a"),day);
        var light=new Color("ed7d66").Lerp(new Color("e1f5d6"),day);
        float k=Clamp(_actor.LayoutHeight/300f,.68f,1.5f);
        for(int i=0;i<47;i++)
        {
            bool shoes=i<21;
            float x=shoes ? (i-10)*6.28f+H(i+72)*3 : (i-34)*20f+H(i+169)*15;
            float flank=SmoothStep(19,41,Abs(x));
            float wind=Sin(_drift*2.2f+1.09f*i)+.36f*Sin(_drift*3.14f+i);
            float tall=shoes ? (12+flank*14)*(1+.54f*H(32+i)) : 22+26*H(62+i);
            float contact=shoes ? 13+H(78+i)*6 : 3+H(136+i)*27;
            float scale=shoes?k:1;
            var plant=(shoes?_rest:V(1440,740))+V(x,contact)*scale;
            var tip=plant+V(.071f*wind*tall+5*Sin(i*3.62f),-tall)*scale;
            float strength=shoes?1:1-day*(1-SmoothStep(1352,1470,plant.X));
            Line(plant,tip,1.22f,leaf,.88f*strength);
            Line(plant.Lerp(tip,.44f),tip+V(.21f*tall,-1)*scale,.93f,light,.55f*strength);
            if (i%3!=1 || (shoes && flank<.3f)) continue;
            float r=(14+H(i+386)*12)*scale;
            if(day<1) Tile(Poppy,tip,r,.91f*(1-day)*strength,i+.044f*wind,.69f,Glow);
            if(day>0) Tile(Plate.Lily,tip,r,.91f*day*strength,i+.061f*wind,.89f,Water);
        }
    }
    private void Backlight()
    {
        float t=_time-Impact;
        float burst=Pulse(6.17f,6.24f,6.73f);
        if(t<-.075f || t>2.76f)return;
        Tile(Flash,_target,1714,burst,.18f,1,Glow);
        Tile(Crack,_target,718*In(Impact,6.354f),Hold(Impact,6.227f,6.368f,6.662f)*.75f);
        for(int i=0;i<29;i++)
        {
            float u=Sat((t-.072f*H(i))/.68f),a=H(i+123)*Tau;
            Tile(Flash,_target+Polar(a,226+637*u*H(i+777)),653*H(i+55)+251,Sin(Pi*u)*.79f,a,.083f,Daybreak);
        }
        for(int i=0;i<4;i++)
        {
            float u=Sat((t-.091f*i)/.88f);
            Ring(_target,22+671*(1-Pow(1-u,3)),i%2==0?Daybreak:Salt,Sin(Pi*u)*.74f,2+4*(1-u));
        }
    }
}
