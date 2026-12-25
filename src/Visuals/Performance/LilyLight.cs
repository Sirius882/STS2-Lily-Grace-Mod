using Godot;
using static Godot.Mathf;
using static Lily.Visuals.Plate;

namespace Lily.Visuals;

internal sealed partial class LilyPerformance
{
    private void Atmosphere()
    {
        float rise = In(.04f, _beat);
        float hold = Hold(.06f, _beat, _beat+.19f, _duration-.04f);
        float breath = .5f + .5f*Sin(_t*4.2f);
        // The backlight casts a low projection only at her feet, never into the HUD.
        var lamp = V(33*Sin(3*_t), -254-rise*118);
        Stamp(Mist, lamp + V(-60,33), 720+rise*170, .67f*hold, -.1f+_t*.17f, .84f, _shadow);
        Stamp(Shaft, lamp+V(-50,-30), 324+rise*170, .32f*hold, .21f-_t*.094f, 1.48f, _light);
        Shine(lamp, 680, .48f*hold, _light);
        Shine(Feet, 640, .45f*hold, _light, .21f);
        float opening = Rise(.1f, .41f);
        Stamp(Lens, Feet, 562*opening, .72f*hold, 0, .193f, _edge);
        Stamp(Lens, Feet, 436*opening, .46f*hold, 0, .193f, _light);
        for (int i = 0; i < 16; i++)
        {
            float seed = Hash(i+17*(int)_key), w = Hash(i+46);
            float a = seed*Tau+_t*(.22f+w*.25f);
            var p = Feet+V(Cos(a)*(154+w*140), Sin(a)*34 - 562*Sat((_t*.68f+seed*.6f)-.11f));
            Stamp(Star, p, 8+w*32, hold*(.45f+.5f*Sin(_t*(7+4*w)+i)), _t+i, 1.42f, i%3==0?Pearl:_edge);
        }
        if (_key.HasFire())
        {
            for (int i=0;i<7;i++)
            {
                float b = i*.11f-.37f;
                Stamp(Flash, BodyCenter+V(-43,-47+i*26), 747, hold*(.27f+.11f*breath), b, .124f, _light);
            }
        }
    }

    private void Highlights()
    {
        float wind = Hold(_beat-.23f, _beat-.046f, _beat+.023f, _beat+.201f);
        if (!_key.HasFire())
        {
            Shine(_hand, 156, .58f*wind);
            Spark(_hand, 44+39*wind, wind*.75f, _t*2.2f);
        }
        float glow = Pulse(_beat-.062f,_beat+.025f,_beat+.35f);
        Stamp(Flash, Source, 235+156*glow, glow*.46f, -.18f, .38f, _edge);
        float drift = In(_beat-.18f,_duration);
        int n = 6 + 2*_rank;
        for (int i=0;i<n;i++)
        {
            float w = Hash(i*19+103), u = Sat((drift-w*.26f)*1.35f);
            var p = Source + Ray(i*2.39996f+u*2.4f, 27+(119+55*w)*u) + V(0,-88*u+99*u*u);
            Stamp(Star, p, 28+w*29, .73f*Sin(Pi*u), i+_t*2, 1, _edge);
        }
    }

    private void Ground(Vector2 p, float width, float v, float phase = 0)
    {
        if (v < .003f) return;
        Shine(p, width*1.2f, .7f*v, _light, .28f);
        Stamp(Lens, p, width, .86f*v, 0, .21f, _edge);
        Stamp(Lens, p, width*.83f, .72f*v, 0, .21f, _light);
        for (int j=0;j<14;j++)
        {
            float a = phase+j*Tau/14;
            Stamp(Star, p+V(Cos(a)*width*.36f, Sin(a)*width*.076f), 21, v*(.64f+.31f*Cos(a*3)), a, 1.6f, _edge);
        }
    }

    private void Burst(Vector2 center, float t0, float radius, int count, float turn=0f, Plate bits=Prism)
    {
        float age = _t - t0;
        if (age < 0 || age > .77f) return;
        float wave = Rise(t0,.42f), flash = Pulse(t0-.012f, t0+.043f,t0+.265f);
        Shine(center, radius*3.4f, .78f*flash);
        Stamp(Lens, center, radius*(.3f+wave*2.4f), .95f*(1-wave*.73f)*(1-In(t0+.18f,t0+.43f)),turn,.82f,_edge);
        Spark(center,radius*1.2f,flash,turn);
        for (int i=0;i<count+_rank*2;i++)
        {
            float h = Hash(i+32), k = Hash(i*73+1);
            float u = Sat((age-.028f*k)/(.31f+.39f*h));
            float r = (1-Pow(1-u,3))*(.56f+k*.92f)*radius;
            float a = i*2.39996f+turn+k*.18f;
            float v = Sin(Pi*Pow(u,.68f));
            var p = center + Ray(a,r)+V(0,(u*u-.23f*u)*36);
            var tail = Ray(a, (1-u)*(.36f+r*.35f));
            if ((i&1)==0) Line(p-tail, p, _edge, 1.1f+k*1.8f, v);
            if (i%3==2) Stamp(bits, p, 9+29*k, v, a+u*5, 1, i%2==0?_edge:White);
            else Stamp(Star,p,22+47*h,v,turn+u*1.1f,.7f+h,_edge);
        }
    }

    private void Garland(Vector2 c, int count, float radius, float t0, float life, Plate petal=Petal, bool inward=false)
    {
        for (int i=0;i<count;i++)
        {
            float h = Hash(101+i), w = Hash(i*34+8);
            float u = Sat((_t-t0-.13f*h)/(life*(.77f+.23f*w)));
            if (u is <=0 or >=1) continue;
            float f = inward?1-u:u;
            float a = i*2.39996f+.86f*f+h*.53f;
            float size = (22+37*w)*(1+f*.27f);
            float r = radius*(.14f+.94f*Ease(f))*(.72f+.47f*h);
            var p = c+V(Cos(a)*r, Sin(a)*r*.65f-105*f+121*f*f);
            float depth = Sin(a);
            if ((depth<0) != _behind) continue;
            float alpha = Sin(Pi*u)*(.79f+depth*.2f);
            Stamp(petal, p, size, alpha, a+u*6.3f+w, .15f+.85f*Abs(Cos(h*7+u*4.2f)), depth<0?_edge:White);
            if (i%3==0) Spark(p+V(6,-3),size*.55f,alpha*.82f);
        }
    }

    private void Ribbon(Vector2 p, Vector2 q, float start, float travel, float arch, float width=8, Plate tip=Star, float sway=0)
    {
        float u = In(start,start+travel);
        float trail = In(start+travel*.35f,start+travel+.21f);
        float v = Hold(start,start+.054f,start+travel,start+travel+.18f);
        if (v<.002f) return;
        var a = p.Lerp(q,.33f)+V(sway,-arch);
        var b = p.Lerp(q,.68f)+V(-sway,-arch*.81f);
        Silk(p,a,b,q,trail,u,width*2.3f,v*.27f);
        Silk(p,a,b,q,trail,u,width,v*.91f,_edge);
        var head = Curve(p,a,b,q,u);
        var tail = Curve(p,a,b,q,Max(0,u-.021f));
        Shine(head,130,v*.63f);
        if (tip!=Star) Stamp(tip,head,width*15,v,(head-tail).Angle());
        Spark(head,width*5.7f,v,(head-tail).Angle());
    }

    private void StrikeRay(Vector2 p, Vector2 q, float time, float thickness=1, float hang=.20f)
    {
        float beam = Hold(time-.012f,time+.018f,time+.054f,time+hang);
        if (beam<=.001f) return;
        Vector2 u = (q-p).Normalized(), v = u.Orthogonal();
        var end = q+u*52;
        var mid = p.Lerp(end,.54f);
        float w = thickness*(1.32f-.83f*In(time,time+hang));
        Line(p,end,_shadow,37*w,beam*.25f);
        Line(p,end,_light,19*w,beam*.42f);
        Triangle(p-v*9*w,p+v*9*w,end,_edge,beam);
        Line(p,end,White,3.7f*w,beam);
        Stamp(Flash,mid,p.DistanceTo(q)*1.28f,beam*.87f,u.Angle(),Min(.25f,190*w/Max(24,p.DistanceTo(q))),_edge);
        for (int k=-1;k<=1;k+=2)
        {
            float bend=k*(51+In(time,time+hang)*39)*w;
            Silk(p,p.Lerp(q,.36f)+v*bend,p.Lerp(q,.72f)-v*bend*.37f,end,0,1,3.1f*w,beam*.84f);
        }
    }
}
