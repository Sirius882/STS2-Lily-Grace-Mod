using Godot;
using static Godot.Mathf;
using static Lily.Visuals.Plate;

namespace Lily.Visuals;

internal sealed partial class LilyPerformance
{
    private void Rocket()
    {
        // A single comet. Even if the card picks multiple victims it does
        // not split into a fan of identical projectiles at the wrist.
        float ignition=Pulse(_beat-.032f,_beat+.024f,_beat+.176f);
        float summon=Pulse(.13f,.248f,.44f)+Pulse(1.24f,1.392f,1.55f);
        var cradle=V(95,-379);
        var c=Aim;
        for(int j=1;j<_targets.Length;j++)c=c.Lerp(_targets[j],1f/(j+1));
        if(_behind)
        {
            Stamp(Eclipse,V(-77,-369),579*Rise(.102f,.42f),Hold(.09f,.354f,.618f,1.08f)*.65f,-_t*.51f);
            Shine(cradle,572,summon*.73f,Gold);
            Stamp(Shaft,cradle,301,ignition*.64f,.57f,2.13f,Gold);
            Stamp(Smoke,c,688*Rise(.807f,.47f),Hold(.816f,.962f,1.135f,1.62f)*.72f,.19f,1,_shadow);
            return;
        }
        for(int j=0;j<9;j++)
        {
            float a=j*2.4f+_t*3.1f;
            var p=cradle+V(Cos(a)*(171-64*summon),Sin(a)*(85-34*summon));
            Stamp(Petal,p,37,summon,a+.948f,.34f+.64f*Abs(Cos(a)),Gold);
            Spark(p,45,summon*.63f);
        }
        Stamp(Flash,Source,379,ignition,.048f,.75f,Gold);
        Stamp(Scorch,Source,172,ignition*.83f,-_t);
        float u=Sat((_t-_beat)/(_impact-_beat));
        var b=Source.Lerp(c,.39f)+V(0,-66);var e=Source.Lerp(c,.742f)+V(0,-68);
        float v=Hold(_beat-.009f,_beat+.013f,_impact,_impact+.102f);
        var tip=Curve(Source,b,e,c,u);
        var dir=(tip-Curve(Source,b,e,c,Max(0,u-.036f))).Angle();
        Silk(Source,b,e,c,In(.704f,.991f),u,32,v*.51f,new Color("ff6844"));
        Silk(Source,b,e,c,In(.719f,.935f),u,13,v,Gold);
        Stamp(Comet,tip,128,v,dir);
        Shine(tip,146,v*.89f,Gold);
        for(int i=0;i<9;i++)
        {
            float age=Sat((_t-.61f-i*.019f)/.47f);
            var p=Curve(Source,b,e,c,i/9f)+V(18*Sin(i*2+age*4),-48*age);
            Stamp(Smoke,p,69+121*age,.55f*Sin(Pi*age),i+age,1,Gold);
        }
        float blast=Rise(_impact,.403f);
        float flash=Pulse(_impact-.012f,_impact+.044f,_impact+.223f);
        float plume=Hold(_impact,_impact+.088f,_impact+.324f,_impact+.816f);
        var up=V(0,-95*In(_impact,_impact+.87f));
        for(int j=0;j<12;j++)
        {
            float a=j*Tau/12+Hash(j)*.37f;
            var p=c+Ray(a,(85+91*Hash(j))*blast)+up*(.51f+Hash(101+j));
            Stamp(Vapor,p,(111+126*blast)*(.72f+.52f*Hash(121+j)),plume*.95f,a+_t*.44f,1,j%3==0?Rose:White);
            Stamp(Bloom,p,177,plume*(1-.67f*blast),-a,.82f,Gold);
        }
        Stamp(Scorch,c+up,497*blast,plume*(1-In(.943f,1.28f)),-.14f);
        Stamp(Lens,c,847*blast,plume,-.166f,.39f,Gold);
        Stamp(Lens,c,581*blast,plume*.81f,.248f,.91f,White);
        Burst(c,_impact,243,38,.27f,Phoenix);
        Stamp(Flash,c,857,flash,.012f,.68f,Gold);
        for(int j=0;j<_targets.Length;j++)
        {
            var p=_targets[j];
            if(_targets.Length>1)Burst(p,_impact,139,13,.71f*j,Prism);
            Shine(p,372,flash,Pearl);
        }
    }

    private void StarLily()
    {
        var c=Aim;
        if (_behind)
        {
            Stamp(ShadowBeast,c,329*Unfold,Exposure*(1-In(.47f,.76f)),-.18f);
            Stamp(Shaft,c,258*Unfold,Exposure,.396f,2.71f,_light);
            return;
        }
        Stamp(Midnight,c,298*Unfold,Exposure*(1-In(_impact,.73f)),.316f*_t);
        StrikeRay(Source,c,_impact,1.31f);
        for(int i=0;i<6;i++)
        {
            float u=Rise(.429f+.028f*i,.41f),a=i*Tau/6+.31f*u;
            Stamp(Petal,c+Ray(a,82*u),176*u,Exposure,a+Pi/2,1.1f);
        }
        Stamp(Plate.Lily,c,155*Pop(.49f,.31f),Exposure,-.22f);
        Garland(c,27,241,.48f,.86f);
        Burst(c,_impact,177,19,.09f,Star);
    }

    private void ScarletLine()
    {
        var dir=(Aim-Source).Normalized();
        float v=Exposure,travel=In(.37f,.56f);
        if (_behind)
        {
            Stamp(Poppy,Aim,343*Unfold,v*.96f,-.227f+_t*.52f);
            return;
        }
        for(int i=1;i<=3;i++)
        {
            var p=Source.Lerp(Aim,.23f*i)+V(0,32*(1-travel)*(i-2));
            float a=In(.148f+.054f*i,.463f);
            Stamp(Lens,p,(154+22*i)*a,v*(1-In(.58f,.93f)),dir.Angle()+Pi/2,.27f,Rose);
            Spark(p,63,Pulse(.446f+.014f*i,.49f+.012f*i,.68f));
        }
        StrikeRay(Source,Aim+dir*176,_impact,1.145f,.26f);
        Burst(Aim,.503f,167,21,-.9f,Petal);
        Stamp(Lens,Aim,611*Rise(.49f,.31f),Pulse(.487f,.595f,.91f),dir.Angle(),.187f,Rose);
    }

    private void SunsetShot()
    {
        if(_behind)
        {
            for(int i=-1;i<=1;i++)Stamp(Ruin,V(258*i,-142),289*Unfold,Exposure*.74f);
            Stamp(Eclipse,Aim+V(44,-97),345*Unfold,Exposure*.89f,_t*.196f,1,Gold);
            return;
        }
        for(int j=0;j<=(_live?0:Min(3,_rank));j++)
        {
            float start=_impact+j*.21f;float u=Rise(start,.41f);
            var c=Aim+V(0,j*14);
            StrikeRay(Source,c,start,1.13f,.196f);
            Stamp(Flash,c,565,Pulse(start-.01f,start+.043f,start+.274f),j%2==0?-.583f:.49f,.42f,Gold);
            Stamp(Poppy,c,177*(.5f+u),Pulse(start,start+.09f,start+.372f),.4f*u);
            Burst(c,start,162,23,.61f*j,Petal);
        }
    }

    private void EndlessLight()
    {
        float v=Exposure;
        if(_behind)
        {
            Stamp(Rosette,Aim,446*Unfold,v*.8f,_t*.66f,1,Gold);
            for(int i=-2;i<=2;i++)
                Stamp(Shaft,Aim+V(36*i,-52),131,v*.76f,-i*.35f,4.33f,Gold);
            return;
        }
        for(int i=0;i<4;i++)
        {
            float t=Sat((_t-.165f-.077f*i)/.72f);
            Stamp(Lens,Aim+V(0,-204+353*t),324,Sin(t*Pi),.21f*Sin(_t*6+i),.34f,Gold);
        }
        float hit=Pulse(.593f,_impact+.041f,.998f);
        Silk(Aim+V(0,-334),Aim+V(0,-76),Aim+V(0,41),Aim+V(0,288),0,1,47,hit,Gold);
        Stamp(Flash,Aim,782,hit,Pi/2,.191f,Pearl);
        Burst(Aim,_impact,203,32,.17f,Star);
        Garland(Aim,21,226,.61f,.859f,Feather);
    }

    private void PrismCharge()
    {
        var c=Mantel;
        if(_behind)
        {
            Stamp(Eclipse,c,339*Unfold,Exposure*.78f,.39f*Sin(_t*4));
            return;
        }
        for(int j=-4;j<=4;j++)
        {
            float a=j*.31f-1.134f;
            float s=In(.18f,.48f),t=Rise(_impact,.416f);
            var p=c+Ray(a,121-93*s+152*t);
            Stamp(Prism,p,74*Unfold,Exposure,a+Pi/2,.63f+.59f*s,j%2==0?Rose:Blue);
            Silk(c,c+Ray(a-.19f,80),p+Ray(a+.21f,21),p,0,t,7,Exposure);
        }
        Spark(c,173,Exposure,_t*.67f);
        Burst(c,_impact,211,26,.31f);
    }

    private void FinaleStage()
    {
        LastCurtain();
        if(_behind)
        {
            Stamp(Eclipse,Aim+V(0,-127),349*Unfold,Exposure*.66f,_t*.45f);
            Stamp(ShadowBeast,Aim,214*Unfold,Exposure*(1-In(.54f,.84f)));
            return;
        }
        StrikeRay(Source,Aim,_impact,1,.18f);
        Stamp(Flash,Aim,617,Pulse(.489f,.55f,.772f),-.35f,.29f,Gold);
        Burst(Aim,_impact,162,21,.374f,Star);
    }

    private void StationGlass()
    {
        if(_behind)
        {
            OnPlatform(63,-341,519,Exposure*.8f);
            Stamp(Podium,V(-178,-208),314*Unfold,Exposure);
            return;
        }
        foreach(var c in _targets)
        {
            float t=Rise(_impact,.48f);
            Stamp(WindowFrame,c,311*Unfold,Exposure*(1-In(.574f,.764f)),.028f);
            Stamp(Crack,c,346*t,Hold(.572f,.631f,.706f,.877f),.08f);
            Burst(c,_impact,172,26,.13f,Prism);
            Stamp(Flash,c,515,Pulse(.57f,.612f,.79f),-.256f,.54f,IceLilac);
            for(int j=0;j<13;j++)
            {
                float r=Sat((_t-.57f-.12f*Hash(j))/.72f),a=j*2.4f;
                var q=c+Ray(a,(114+72*Hash(j))*t)+V(0,201*r*r);
                Stamp(Prism,q,35+36*Hash(j),Sin(Pi*r),a+r*7,.13f+.74f*Abs(Sin(a+r*9)));
            }
        }
    }

    private void ClosingRing()
    {
        var p=Aim;
        float r=In(.169f,.5f),scatter=Rise(.509f,.54f);
        for(int j=0;j<10;j++)
        {
            float a=j*Tau/10+_t*.47f;
            if((Sin(a)<0)!=_behind)continue;
            var q=p+V(Cos(a)*(281-194*r+189*scatter),Sin(a)*(104-63*r+86*scatter));
            Stamp(Witness,q,177*Unfold,Exposure*(1-scatter*.91f));
            Stamp(Poppy,q+V(0,56),83,Exposure,a+scatter);
        }
        if(_behind)return;
        Stamp(Lens,p,771-623*r+431*scatter,Exposure,.07f,.346f,Rose);
        Shine(p,383,Pulse(.42f,.52f,.779f),White);
        Burst(p,_impact,187,20,.21f,Petal);
    }
}
