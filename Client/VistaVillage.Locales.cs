using System;
using Godot;

public partial class VistaVillage
{
    private enum Canopy { Acacia,Reeds,Pine,Orchard,Willow,Bamboo,Cypress,Palm,Kapok,Blossom,Maple,Prism }
    private readonly record struct StreetPalette(uint Soil,uint Road,uint Base,uint Trim,uint Foliage,uint Tips,Canopy Trees);

    // Each row follows the landmark families, left to right. These are local
    // materials, not a screen tint. Building dyes, moving people, lamps, climate
    // and the outlying planet retain their individual lighting and seasons.
    private static readonly StreetPalette[] Palettes=
    [
        new(0xc2834e,0xeaba6d,0x814535,0xf9d588,0x657639,0xc9be4c,Canopy.Acacia),
        new(0x489b91,0xb68852,0x285e5a,0xecd880,0x3e9055,0xd7dd72,Canopy.Reeds),
        new(0x618572,0x9d8364,0x434940,0xe6bd83,0x15534d,0x68b397,Canopy.Pine),
        new(0xbdb455,0xe0ba71,0x8d5932,0xfdeb9c,0x65903b,0xd6d356,Canopy.Orchard),
        new(0x47aca4,0xb38052,0x315b56,0xffedaa,0x338565,0x92cf67,Canopy.Willow),
        new(0x8ea885,0xb7b9a9,0x4e6260,0xf4eac9,0x35704c,0x9eca6e,Canopy.Bamboo),
        new(0xcebfa0,0xffeed0,0x76899c,0x328bb1,0x295b46,0x67a541,Canopy.Cypress),
        new(0xe4b26d,0xf5d69a,0x975745,0x219e9e,0x268374,0xb3cd52,Canopy.Palm),
        new(0x68854d,0x887e68,0x404b45,0xeeb354,0x175347,0x72b64b,Canopy.Kapok),
        new(0x9ba858,0xc9b398,0x897268,0xffddac,0x608039,0xb8ce57,Canopy.Orchard),
        new(0x747c82,0x96938f,0x434456,0xe99744,0x1e4553,0x81aaae,Canopy.Pine),
        new(0x82a68c,0xdfccb1,0x586a6c,0x9a4d35,0xc85868,0xffc8bf,Canopy.Blossom),
        new(0x987656,0xbb9572,0x633d37,0xfcc67d,0x905336,0xf4ab44,Canopy.Maple),
        new(0x595661,0x716971,0x3c3749,0xff943f,0x344245,0x977459,Canopy.Pine),
        new(0x8d9c78,0xd3bc90,0x4d7265,0xffe8ae,0x217260,0x8abc79,Canopy.Cypress),
        new(0x87a4a2,0xb2c6c6,0x425f75,0xcbf7ff,0x26766c,0x78bf76,Canopy.Cypress),
        new(0xca9669,0xe8c496,0x975b41,0xffedbc,0x448248,0xbdcb5f,Canopy.Palm),
        new(0x493e62,0x655377,0x322e51,0xf075dd,0x77469b,0xfb8bcf,Canopy.Blossom),
        new(0x70b699,0xc4e4cd,0x437371,0xc6ffff,0x158670,0x9cdf6c,Canopy.Willow),
        new(0x3b6860,0x5e8875,0x244552,0xe9bc64,0x086664,0xaac957,Canopy.Kapok),
        new(0x879ec8,0xc9dbea,0x564880,0xf0ccff,0x667ed7,0xa2fbfd,Canopy.Prism),
        new(0x3a424f,0x59576a,0x242e45,0xfdd272,0x976331,0xffde82,Canopy.Prism),
        new(0x989cb0,0xe4d6ce,0x636b8a,0xcf3449,0xb33f54,0xff8d72,Canopy.Maple),
        new(0x394973,0x5a5c93,0x302b5c,0x65ffee,0xa445ea,0x66f4ff,Canopy.Prism)
    ];
    private static int Locale(Town t) => t.Age*3+t.Buildings.Theme;
    private static StreetPalette LocalPalette(Town t)
    {
        var local=Palettes[Locale(t)];
        if(t.Art is not {PublicWorks:true} a || a.Public<6)return local;
        var c=Craft(a.School.Focus);
        (uint soil,uint plants,uint tips,Canopy grove)=a.School.Focus switch
        {
            Cosmos.Core.PathKind.Mind=>(0xc2b8cdu,0x775698u,0xd5a1ecu,Canopy.Cypress),
            Cosmos.Core.PathKind.Machine=>(0x949496u,0x596250u,0xd1b864u,Canopy.Pine),
            Cosmos.Core.PathKind.Living=>(0xbfa884u,0x348264u,0xf0938au,Canopy.Blossom),
            Cosmos.Core.PathKind.Digital=>(0x849bb4u,0x265785u,0x72e6e8u,Canopy.Prism),
            Cosmos.Core.PathKind.Habitat=>(0xaec085u,0x347c48u,0xb8da62u,Canopy.Willow),
            _=>(0xd4ae77u,0x7d813au,0xf7ac44u,Canopy.Orchard)
        };
        return new(soil,c.Side,c.Ink,c.Rim,plants,tips,t.Age>=4?grove:local.Trees);
    }
    private Color Inlay(StreetPalette p)=>Dye(p.Trim).Lerp(Tone(p.Trim),.64f*(1-_light));

    private void Foundation(Town t)
    {
        int style=Locale(t);
        int key=t.Buildings.Variant(t.Age,-1);
        var p=LocalPalette(t);
        var earth=Dye(p.Soil);
        var rock=Dye(p.Base);
        bool raised=style is 8 or 10;
        bool water=style is 1 or 4;
        bool urban=t.Age>=4;
        bool wild=t.Age==0;
        float radius=wild?143:urban?158:152;
        float depth=wild?77:urban?86:88;
        float step=5;
        // Stagger the verge and vary its width. Raised districts use exposed
        // stone courses, and marshes use a shallower bank and animated shallows.
        for(int i=-19;i<=19;i++)
        {
            float y=i*step;
            int h=Hash((key>>4)+i/2);
            float u=Mathf.Clamp(Math.Abs(y)/depth,0,1);
            float edge=wild||water?MathF.Sqrt(1-u*u):1-MathF.Pow(u,6)*.27f;
            if(Math.Abs(y)>depth) continue;
            float w=radius*edge;
            float x=-w-h%11,r=w+(h>>6)%11;
            if(raised)
            {
                int lip=style==10?12:6;
                R(x,y+lip,r-x,step+2,rock.Darkened(.29f));
                R(x+1,y+lip-4,r-x-3,step+1,rock);
                R(x,y,r-x,step+3,earth.Lightened(.27f));
            }
            else if(water)
            {
                // Ochre shoreline, reeds and shallow shelves around the blue channel.
                // Rows must meet, never paint the bank over the preceding channel.
                R(x-4,y,r-x+8,step+.2f,Dye(0xc1b668,.75f));
                R(x-2,y,r-x+4,step+.2f,Dye(0x81cdb3));
                R(x,y,r-x,step+.45f,earth);
                float band=9+h%12, length=r-x-2*band;
                if(length>0 && u<.92f)
                {
                    R(x+band,y,length,step+.45f,Dye(style==1?0x39877fu:0x2b9e9eu));
                    if(u<.78f && length>44)R(x+band+22,y,length-44,step+.45f,Dye(style==1?0x307675u:0x278890u));
                }
                for(int k=0;k<2;k++)
                {
                    float v=k==0?x:r-7;
                    R(v,y+1,6,1.2f,Dye(0xd3f9d6));
                    if((i+k)%3!=0)continue;
                    R(v+1,y,3,4,Dye(0x3e743f));
                    R(v+3,y-4,1.5f,7,Dye(0x85b948));
                    R(v,y-2,1.6f,4,Dye(0xf0ce78));
                }
                continue;
            }
            else if(!urban)
            {
                float fade=(1-u*u*u);
                R(x-12,y,r-x+24,step,earth with { A=.14f*fade });
                R(x-4,y,r-x+8,step,earth with { A=.27f*fade });
                R(x+6,y,r-x-12,step,earth with { A=.53f*fade });
                if(r-x>48)R(x+24,y,r-x-48,step,earth with { A=.48f*fade });
                for(int k=0;k<6;k++)
                {
                    int j=Hash(h/3+k);
                    R((k%2==0?x:r)+j%33-17,y+j%4,3+j%8,2,earth with { A=.59f*fade });
                }
                continue;
            }
            R(x,y,r-x,step+.25f,earth);
        }
        if(raised)
        {
            for(int i=0;i<21;i++)
            {
                float x=i*11-111, y=89+Hash(i+14)%4;
                R(x,y,8,style==10?6:3,rock.Lightened(.08f*(i%4)));
                R(x,y,9,1.3f,earth.Lightened(.24f));
            }
        }
        if(!urban && !water)
        {
            for(int i=0;i<42;i++)
            {
                int h=Hash((key>>3)+i*17);
                float x=(h%247-123),y=(h>>8)%119-59;
                if(wild && x*x/19000+y*y/5300>.9f)continue;
                Oval(x,y,6+h%19,3+(h>>5)%9,(i%2==0?rock:earth.Lightened(.24f)) with {A=.14f});
            }
        }
        for(int i=0;i<(urban?34:141);i++)
        {
            int h=Hash(i+(key>>5));
            float v=(h%173-86)/86f;
            float x=v*radius;
            float y=((h>>8)%159-79)*(wild||water?MathF.Sqrt(1-v*v):1);
            if(water)
            {
                float drift=_quiet?0:MathF.Sin(i+_time*.75f)*2;
                R(x+drift,y,3+h%9,1.2f,Dye(0xb4ffdf,.51f));
                if(i%5==0) Lily(x,y,h);
            }
            else
            {
                var fleck=(i%3==0?rock:earth.Lightened(.33f)) with { A=.32f };
                R(x,y,2+h%7,1+h%3,fleck);
                if(i%6==0) R(x+6,y-2,4,1,fleck);
            }
        }
        if(water)
        {
            // Moorings stay clear of all entrances and actual walking lanes.
            for(int s=-1;s<=1;s+=2)
            {
                float x=s*75+(_quiet ? 0:2.5f*MathF.Sin(_time*.74f+s));
                for(int j=0;j<5;j++) Lily(s*89-11+j*6,35+Hash(j+5)%9,Hash(j+1));
                Oval(x,27,16,3,Dye(0x1f645c,.6f));
                Q(Dye(0x593a27),new(x-15,19),new(x+16,19),new(x+10,26),new(x-9,26));
                Q(Dye(0xe3aa61),new(x-14,18),new(x+16,18),new(x+10,21),new(x-9,21));
                L(x-7,26,x+6,16,Dye(0x493f37),1.6f);
                R(x-10,28,14,1.2f,Dye(0xc2efe5));
            }
        }
        if(style is 5 or 7 or 11 or 18)
        {
            for(int s=-1;s<=1;s+=2)
            {
                float x=111*s;
                Oval(x,26,38,15,rock);
                Oval(x,25,36,14,Dye(style==7?0x219496u:0x4c9994u));
                Oval(x,24,33,11,Dye(style==7?0x28b6abu:0x60b9aeu));
                for(int j=0;j<6;j++)
                {
                    int h=Hash(j+11);
                    R(x-26+j*9,19+h%10,7,1,Dye(0xb6ece2));
                    if(j%2==0) Lily(x-18+j*9,19+h%9,h);
                }
                if(style==7) continue;
                // A little arched footbridge with a dark reflection below it.
                for(int j=-5;j<=5;j++)
                {
                    float y=25+j*3;
                    R(x-5,y+3,17,3,rock);
                    R(x-7,y-3+j*j*.2f,14,3.5f,Dye(0xcd8960));
                }
                for(int k=-1;k<=1;k+=2)
                {
                    for(int j=-1;j<=1;j++) R(x+k*7-1,13+j*13+Math.Abs(j)*4,2,9,Dye(0x823f2b));
                    L(x+7*k,4,x+7*k,13,Dye(0xca4a36),2);
                    L(x+7*k,13,x+7*k,30,Dye(0xca4a36),2);
                }
            }
        }
    }

    private void Lily(float x,float y,int h)
    {
        Oval(x,y,3.6f,1.9f,Dye(0x256f56));R(x-3,y-2,5,2,Dye(0x94cc4b));
        if(h%2==0){R(x-1,y-4,3,2,Dye(0xff9baf));R(x,y-5,1.5f,2,Dye(0xffefc0));}
    }
}
