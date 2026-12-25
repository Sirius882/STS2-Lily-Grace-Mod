using Godot;
using MegaCrit.Sts2.Core.Localization;
using static Godot.Mathf;
using static Lily.Visuals.Plate;

namespace Lily.Visuals;

internal sealed partial class ElevenStage
{
    private sealed class LetterFaces
    {
        internal readonly Font Heading, Body, Verse;
        internal readonly string Before, Count, After;
        internal readonly bool Chinese;

        internal LetterFaces(ReturnTicket pass)
        {
            Chinese=LocManager.Instance.Language=="zhs";
            // The three voices have their own typefaces. The game supplies
            // the Chinese title and a CJK fallback for the brush lettering.
            Heading=GD.Load<Font>(Chinese?"res://fonts/zhs/SourceHanSerifSC-Bold.otf":"res://fonts/spectral_bold.ttf");
            Body=Chinese ? GD.Load<Font>("res://fonts/zhs/NotoSansMonoCJKsc-Regular.otf") :
                new SystemFont { FontNames=["Segoe UI","Noto Sans","Arial"], Fallbacks=[ThemeDB.FallbackFont] };
            Verse=Chinese ? new SystemFont {
                FontNames=["STKaiti","KaiTi","Kaiti SC","FangSong"],
                Fallbacks=[GD.Load<Font>("res://fonts/zhs/SourceHanSerifSC-Medium.otf"),ThemeDB.FallbackFont]
            } : GD.Load<Font>("res://fonts/bitter_medium_italic.ttf");
            var parts=pass["NOTE"].Split("{Count}",2,StringSplitOptions.None);
            Before=parts[0].TrimEnd();
            Count=Chinese?ConflictPopulation.Chinese:ConflictPopulation.English;
            After=parts.Length==2?parts[1].TrimStart():"";
        }
    }

    private LetterFaces? _faces;
    private ImageTexture? _mist;
    private static readonly Color LetterShadow=new("051830"), LetterGold=new("ffe4a6");

    // A soft pool of cool light behind the lettering, drawn below the
    // watermark, doves and Lily. Its boundary never becomes a panel edge.
    private void LetterMist(float shown)
    {
        if (_mist==null)
        {
            const int w=216,h=144;
            var pixels=new byte[w*h*4];
            for(int y=0,i=0;y<h;y++)
            {
                float v=(2*y+1f)/h-1;
                for(int x=0;x<w;x++)
                {
                    float u=(2*x+1f)/w-1;
                    float radius=Pow(u*u,1.42f)+Pow(v*v,1.42f);
                    float density=Exp(-4.5f*radius)*(1-SmoothStep(.74f,1,radius));
                    pixels[i++]=7; pixels[i++]=37; pixels[i++]=78;
                    pixels[i++]=(byte)RoundToInt(209*density);
                }
            }
            using var image=Image.CreateFromData(w,h,false,Image.Format.Rgba8,pixels);
            _mist=ImageTexture.CreateFromImage(image);
        }
        _ink.DrawSetTransform(Vector2.Zero);
        _ink.DrawTextureRect(_mist,new Rect2(-120,-176,2160,1440),false,Dye(Colors.White,shown));
    }

    private static float Measure(Font face,string text,int size) => face.GetStringSize(text,fontSize:size).X;

    private void Inscribe(Font face,string text,Vector2 at,int size,Color color,float strength,
        float width=790,bool right=false)
    {
        if (strength<.002f || text.Length==0)return;
        float len=Measure(face,text,size);
        if(len>width)
        {
            size=Max(1,FloorToInt(size*width/len));
            len=Measure(face,text,size);
        }
        var baseline=(at+V(right?-len:-len*.5f,.35f*size)).Round();
        _ink.DrawSetTransform(Vector2.Zero);
        _ink.DrawStringOutline(face,baseline+V(0,1),text,HorizontalAlignment.Left,-1,size,
            size>=45?5:3,Dye(LetterShadow,.68f*strength));
        _ink.DrawString(face,baseline,text,HorizontalAlignment.Left,-1,size,Dye(color,strength));
    }

    private void WitnessLine(LetterFaces f,float v)
    {
        if(v<.002f)return;
        // Measure the complete sentence, including the full ten-digit figure.
        // Both halves move together so its centre stays at x=960 even when
        // the localized text on the two sides has unequal lengths.
        int size=29, large=41;
        float left,middle,right,total;
        const float gap=9;
        do
        {
            left=Measure(f.Body,f.Before,size);
            middle=Measure(f.Body,f.Count,large);
            right=Measure(f.Body,f.After,size);
            total=left+middle+right+gap*2;
            if(total<=790 || size<=18)break;
            size--;large--;
        }while(true);
        float x=960-total*.5f;
        Inscribe(f.Body,f.Before,V(x+left*.5f,460),size,Salt,v);
        Inscribe(f.Body,f.Count,V(x+left+gap+middle*.5f,457),large,LetterGold,v);
        Inscribe(f.Body,f.After,V(x+total-right*.5f,460),size,Salt,v);
        Inscribe(f.Body,_pass["LETTER"],V(960,519),size,Water,v);
    }

    private void DrawPrayer()
    {
        var f=_faces??=new LetterFaces(_pass);
        float title=SmoothStep(.10f,.86f,_letterAge)*_fade;
        float body=SmoothStep(.47f,1.20f,_letterAge)*_fade;
        float lines=SmoothStep(.95f,1.71f,_letterAge)*_fade;
        float credit=SmoothStep(1.21f,1.96f,_letterAge)*_fade;
        Inscribe(f.Heading,_pass["HOME"],V(960,318),f.Chinese?63:59,Salt,title,930);
        var center=V(960,387);
        float sweep=SmoothStep(.25f,1.11f,_letterAge);
        if(sweep>.002f)
        {
            for(int side=-1;side<=1;side+=2)
            {
                var tip=center+V(side*(23+259*sweep),0);
                Line(center+V(23*side,0),tip,1.47f,LetterGold,.82f*title);
                Tile(Star,tip,27,title*.73f,0,1,Daybreak);
            }
            Tile(Plate.Lily,center,38,title,-.15f);
        }
        WitnessLine(f,body);
        string[] verse=_pass.Line.Split('\n');
        int verseSize=verse.Length>2?32:f.Chinese?38:33;
        float leading=verse.Length>2?41:49;
        for(int i=0;i<verse.Length;i++)
            Inscribe(f.Verse,verse[i],V(960,661+(i-(verse.Length-1)*.5f)*leading),verseSize,Salt,lines);
        Inscribe(f.Body,_pass.Poet,V(960,759),25,LetterGold,credit);
        if(_bonus!="") Inscribe(f.Body,_bonus,V(960,1033),24,Salt,credit,750);

        // Keep the source separate from both the poem and the native button,
        // including when the stage is fitted to a wider aspect ratio.
        if(credit>.002f)
        {
            var size=GetParent() is Control parent && parent.Size.X>1 ? parent.Size : GetViewportRect().Size;
            var corner=(size-Position)/Scale-V(40,32);
            Tile(Halo,corner-V(215,0),1250,.98f*credit,0,.132f,LetterShadow);
            Inscribe(f.Body,_pass["SOURCE"],corner,21,new Color("e4f2ff"),credit,566,true);
        }
    }
}
