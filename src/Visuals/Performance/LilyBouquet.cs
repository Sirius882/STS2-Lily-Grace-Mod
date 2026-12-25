using Godot;
using static Godot.Mathf;
using static Lily.Visuals.Plate;

namespace Lily.Visuals;

internal sealed partial class LilyPerformance
{
    // The props take the open side of the silhouette. Moving pieces have
    // different pivot speeds, with a short settle after the wrist accent.
    private float Exposure => Hold(.075f, _beat-.066f, _duration-.56f, _duration-.15f);
    private Vector2 Mantel => V(231,-322+11*Sin(_t*5));
    private float Unfold => Pop(.136f,_beat-.056f,.98f);

    private void Birthday()
    {
        var p = V(229,-226-75*Rise(.16f,.39f)+12*Sin(_t*6));
        float u=Exposure;
        if (_behind)
        {
            Stamp(WindowFrame,V(-148,-371),456*Unfold,u*.76f,.02f,1.28f);
            Ground(Feet,532*Rise(.25f,.61f),u);
            for(int j=0;j<2;j++)
            {
                float r=Rise(.54f+j*.14f,.58f);
                Stamp(Heart,V(0,-69+45*r),544*r,Sin(Pi*r),0,.31f,Blue);
            }
        }
        else
        {
            Stamp(Salver,p+V(0,51),223*Unfold,u);
            Stamp(Cake,p,213*Pop(.23f,.29f),u);
            float drop=In(.26f,_beat);
            var fruit=p+V(43-51*drop, -227+161*drop*drop-16*Sin(Pi*In(_beat,.77f)));
            Stamp(Berry,fruit,53*Pop(.27f,.24f),u,-1.4f+1.7f*drop);
            Spark(fruit,72,Pulse(.51f,.58f,.8f));
            Ribbon(p,Feet,.56f,.33f,-18,5,Drop);
        }
        Garland(p,12,176,.54f,.64f,Petal);
    }

    private void Bedside()
    {
        MoonCradle();
        float v=Exposure;
        var p=V(202,-258);
        if (_behind)
        {
            Stamp(WindowFrame,V(-185,-316),322*Unfold,v*.58f,0,1.32f);
            for(int i=0;i<3;i++)
                Stamp(Cloud,Aim+V(-95+103*i,53+19*Sin(i*2+_t*3)),202,v*.91f,i*.08f);
            return;
        }
        Stamp(Candle,p,193*Unfold,v,-.05f+.05f*Sin(5*_t));
        Shine(p+V(0,-56),192,v*(.69f+.23f*Sin(14*_t)),Gold);
        for(int i=0;i<3;i++)Ribbon(p+V(0,-60),Aim+V(i*63-61,27),.44f+i*.089f,.391f,110+55*i,4);
    }

    private void FirstMist()
    {
        var p=Mantel+V(14,49); var c=p+V(0,-185);
        float v=Exposure;
        if (_behind)
        {
            Stamp(Mirror,V(-188,-366),389*Unfold,v*.74f,-.12f,1.32f);
            Stamp(Moon,c,243*Unfold,v,-.29f-.27f*_t);
            return;
        }
        Decant(p,212,.16f*Sin(6*_t),.79f-.39f*In(_beat,.88f),v,true);
        for(int i=-1;i<=1;i+=2)
        {
            Vector2 a=p+V(-27,-75),b=c+V(127*i,39),e=c+V(-91*i,-72);
            float tip=In(.4f,.83f);
            Silk(a,b,e,c+V(0,-76),In(.7f,1.15f),tip,13,v);
            Stamp(Butterfly,Curve(a,b,e,c+V(0,-76),tip),64*tip,v,tip*i, .4f+.6f*Abs(Cos(_t*15)));
        }
        Spark(c,130,Pulse(.45f,.71f,1.06f),-_t);
    }

    private void BedLight()
    {
        var p=V(239,-258);
        if (_behind)
        {
            Stamp(Arch,V(151,-387),419*Unfold,Exposure*.77f,0,1.45f);
            Stamp(Shaft,V(118,-374),271,Exposure*.6f,.45f,2.2f,IceLilac);
            return;
        }
        Stamp(Cot,p,294*Unfold,Exposure);
        for(int j=0;j<2;j++)
        {
            float u=In(.33f+j*.14f,.98f+j*.14f);
            var a=p+V(-129,42);var b=p+V(105,-12);
            var c=a.Lerp(b,u)+V(0,-51*Sin(Pi*u));
            Stamp(Lens,c,164,Sin(Pi*u),-.07f,1.36f);
            Shine(c,167,Sin(Pi*u));
            Ribbon(Source,p+V(48*j-56,-23),.33f+.19f*j,.25f,91,5,Petal);
        }
        Burst(p+V(18,-10),.574f,106,16,.17f,Prism);
        Garland(p,11,155,.62f,.61f);
    }

    private static readonly Color IceLilac=new("f5dffa");

    private void Crossing()
    {
        var c=Mantel;
        float join=In(.134f,_beat), separate=In(.68f,1.28f);
        if (_behind)
        {
            for (int j=0;j<6;j++)
            {
                var p=V(-270+95*j,-281+46*Sin(j*5));
                Stamp(Cypress,p,289*Unfold,Exposure*.49f,.062f*Sin(_t*4+j),1.68f);
            }
            return;
        }
        for (int s=-1;s<=1;s+=2)
        {
            var p=c+V(s*(42+137*(1-join)+65*separate),s*25-separate*78);
            Stamp(Ticket,p,205*Unfold,Exposure,s*(.68f-.34f*join+.44f*separate));
        }
        Stamp(RedWax,c,67*Pop(.48f,.13f),Hold(.48f,.55f,.71f,.94f),.18f);
        Spark(c,98,Pulse(.43f,.5f,.67f));
        Garland(c,15,151,.485f,.64f,Leaf);
    }

    private void WishStar()
    {
        var p=V(236,-433);
        float v=Exposure, rise=In(.18f,.58f);
        Garland(p,17,238,.09f,.61f,Star,true);
        if (_behind)
        {
            Stamp(Orrery,V(-143,-362),409*Unfold,.76f*v,_t*.62f);
            Stamp(Orbit,p,418*Unfold,.9f*v,-_t);
            return;
        }
        Silk(Source,Source+V(111,-54),p+V(92,108),p,In(.72f,1.1f),rise,7,v,Gold);
        Stamp(Star,p,207*Pop(_beat-.1f,.18f),v,_t-.74f,1.21f,Gold);
        Spark(p,118,Pulse(.41f,.56f,.79f));
        for(int s=-1;s<=1;s+=2)
        {
            float show=In(.51f,.69f)*(1-In(.91f,1.1f));
            Spark(p+V(s*46,-32+s*19),41,show,s*.17f,IceLilac);
        }
        Burst(p,.52f,141,16,.19f,Star);
    }

    private void NightWard()
    {
        SanctuaryWindow();
        if (_behind) return;
        var p=V(198,-303);
        float v=Exposure;
        Stamp(Candle,p,217*Unfold,v,.038f*Sin(_t*9));
        Shine(p+V(0,-63),224,(.56f+.3f*Cos(16*_t))*v,Gold);
        for(int s=-1;s<=1;s+=2)
        {
            float fold=In(.34f,.7f)*(1-In(.982f,1.41f));
            Stamp(PeaceWing,p+V(s*(127-61*fold),-23),-s*161,v,s*(.43f-.96f*fold));
        }
    }

    private void RedPetal()
    {
        var c=Aim;
        float relax=Rise(.48f,.53f);
        if (_behind)
        {
            for(int s=-1;s<=1;s+=2)
                Stamp(Thorn,c+V(s*(53+135*relax),35),s*317*Unfold,Exposure*(1-relax),s*.74f);
            return;
        }
        var p=Source.Lerp(c,In(.18f,.5f))+V((1-relax)*4*Sin(48*_t),-47*Sin(Pi*In(.18f,.5f)));
        Stamp(Palm,p+V(-7,-8),253*Unfold,Exposure,.24f);
        Stamp(Petal,p+V(2,11),109*Unfold,Exposure,.07f+Sin(_t*39)*.18f*(1-relax),.41f+relax*.59f,new Color("f73d23"));
        Shine(c,211,.29f*relax*Exposure,Gold);
        Garland(c,12,177,.48f,.61f,Leaf);
        Stamp(Heart,c+V(77,-92),75*relax,Sin(relax*Pi),.12f);
    }

    private void DoublePour()
    {
        var p=V(242,-213);
        float v=Exposure,pour=In(.22f,.52f)*(1-In(.83f,1.34f));
        if (_behind)
        {
            Stamp(Rosette,p+V(0,-117),406*Unfold,.36f*v,_t*.59f);
            return;
        }
        for(int s=-1;s<=1;s+=2)
        {
            float a=-s*(.26f+1.66f*pour);
            var f=p+V(s*147,-209+34*pour);
            Stamp(Decanter,f,148*Unfold,v,a,1,s<0?Rose:Blue);
            Stamp(Wine,f,119*Unfold,v*(1-.88f*In(.462f,.79f)),a,1,s<0?Rose:Blue);
            var neck=f+V(0,-55).Rotated(a);
            Silk(neck,neck+V(-18*s,12),p+V(9*s,-71),p+V(0,-42),In(.729f,.953f),In(.386f,.54f),9,v,s<0?Rose:Blue);
        }
        Decant(p,163,0,.16f+.8f*In(.54f,1.04f),v,true);
        Burst(p+V(0,-48),.54f,123,22,.78f,Bubble);
    }

    private void StopperPop()
    {
        float v=Exposure;var p=V(223,-295);
        if (_behind)
        {
            Stamp(Lace,p,314*Unfold,.85f*v,_t*1.5f);
            return;
        }
        float t=In(.354f,.958f);
        var cap=p+V(88*t,-82-129*Sin(t*Pi)+39*t);
        Decant(p,218*Unfold,-.2f+.31f*Sin(_t*5),.76f-.31f*t,v);
        Stamp(Plate.Lily,cap,88,v,2.4f*t);
        for(int s=-1;s<=1;s+=2)
            Silk(p+V(0,-78),p+V(s*146,-154),cap+V(-115*s,-81),cap,In(.54f,.89f),In(.34f,.57f),8,v);
        Burst(p+V(0,-86),.381f,126,16,0,Bubble);
    }
}
