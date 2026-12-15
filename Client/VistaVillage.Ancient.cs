using System;
using Godot;

public partial class VistaVillage
{
    private Color AncientGlass => _light < .57f ? Tone(0xffd476) : Dye(0x33445a);

    private void AncientStock(Town t, int age)
    {
        int ration = Math.Max(1,(t.Place.Population+9)/10);
        int count = (int)Math.Ceiling(Math.Clamp(t.Place.Stock/(float)ration,0,2)*5);
        float start = age==0 ? 5 : 9;
        if (count == 0)
        {
            R(start,-3,11,4,Dye(0x70402d));
            R(start+1,-3,9,2,Dye(0x402b25));
        }
        for (int i=0;i<count;i++)
        {
            float x=start+(i%5)*4, y=3-i/5*4;
            R(x-2,y-5,5,6,Dye(0x76432a));
            R(x-2,y-4,4,4,Dye(0xe89a43));
            R(x-2,y-4,2,3,Dye(0xffd976));
            R(x-1,y-6,2,2,Dye(0xf7c56e));
        }
        if (t.Visit!="Aid" || _time-t.VisitAt>=4 || _quiet) return;
        for (int i=0;i<9;i++)
        {
            float a=(_time-t.VisitAt)*.6f-i*.09f;
            if (a>=0 && a<=1)
                R(16+MathF.Cos(i*2)*13,4-48*(1-a),3,4,Tone(0xfbec86,1-a));
        }
    }

    private void AncientTent(bool main, int variant, Color band, int tier)
    {
        float w=main?20+tier*3:11+tier+variant%4, h=main?31+tier*6:17+tier*3+variant%5;
        var ink=Dye(0x492c24);
        var seam=Dye(0x7e4630);
        var skin=Dye(main ? 0xd88b44u : variant%3==0 ? 0xbb7243u : variant%3==1 ? 0xe0a463u : 0xca8049u);
        var sun=Dye(0xffda8c);
        Oval(4,0,w*1.2f,5,Dye(0x252722,.42f));
        // Three lashing sticks extend past the smoke hole.
        for(int j=-1;j<=1;j++)
        {
            L(j*w*.98f,1,-j*6,-h-8+Math.Abs(j)*2,ink,main?3:2);
            L(j*w*.96f,-1,-j*6,-h-8+Math.Abs(j)*2,Dye(0xf7b66d),1);
        }
        Q(ink,new(-w-1,-1),new(-3,-h),new(3,-h),new(w+1,-1),new(w*.6f,2),new(-w*.6f,2));
        Q(skin,new(-w+1,-2),new(-2,-h+1),new(2,-h+1),new(w-1,-2),new(w*.58f,0),new(-w*.6f,0));
        Q(sun,new(-w+2,-3),new(-2,-h+2),new(-w*.36f,0));
        Q(seam,new(2,-h+1),new(w-1,-2),new(w*.6f,0));
        Q(skin.Darkened(.19f),new(2,-h+1),new(w*.56f,0),new(w*.28f,0));
        L(-w*.49f,-2,0,-h+2,seam,1);
        L(w*.57f,-1,1,-h+3,ink,1);
        for(int j=0;j<2;j++)
        {
            float f=.49f+j*.16f;
            Q(j==0 ? band : sun,new(-w*f,-h*(1-f)),new(0,-h*(1-f)+2),new(w*f,-h*(1-f)),new(w*f+1,-h*(1-f)+2),new(0,-h*(1-f)+5),new(-w*f-1,-h*(1-f)+2));
        }
        for(int j=-2;j<=2;j++)
        {
            float x=j*w*.3f, y=-h*.35f+1-Math.Abs(j);
            Q(ink,new(x-2,y),new(x,y+3),new(x+2,y));
        }
        Q(ink,new(-w*.37f,1),new(-1,-h*.46f),new(w*.18f,1));
        Q(sun,new(-w*.47f,0),new(-1,-h*.46f),new(-w*.31f,-2));
        Q(skin,new(1,-h*.4f),new(w*.23f,0),new(w*.31f,-2));
        if(_light<.62f) Q(Tone(0xff9f43,.8f),new(-w*.22f,0),new(-1,-h*.25f),new(w*.09f,0));
        R(-3,-h,7,3,seam); R(-3,-h,5,1,sun);
        for(int i=0;i<5;i++)
        {
            float y=-h*.67f+i*(h*.12f), x=-w*.5f*(h+y)/h;
            L(x-1,y-1,x+2,y-1,i%2==0?sun:seam,1.3f);
        }
        for(int j=-1;j<=1;j+=2)
        {
            L(w*j*.68f,-h*.27f,(w+3)*j,1,ink);
            R((w+3)*j-1,-2,2,4,ink);
        }
        if(tier==1) return;
        if(!main)
        {
            if(variant%2==0)
            {
                for(int i=0;i<3;i++)
                {
                    float x=w-5+i%2*4, y=1-i/2*3;
                    R(x-2,y-3,8,4,ink);R(x-1,y-3,7,2,seam);R(x-1,y-3,3,2,sun);
                }
            }
            else
            {
                R(-w-1,-9,2,10,seam);
                DrawCircle(new(-w,-5),4.5f,ink); DrawCircle(new(-w,-5),3.5f,band);
                R(-w-1,-8,2,6,sun);R(-w-3,-6,6,2,sun);
            }
            return;
        }
        // A painted sun and stitched flaps identify the meeting lodge.
        DrawCircle(new(0,-28),5,seam); DrawCircle(new(0,-28),4,sun); DrawCircle(new(0,-28),2,band);
        for(int i=-1;i<=1;i+=2)
        {
            R(i*8,-30,2,5,sun);
            for(int j=0;j<3;j++) R(i*(11+3*j)-1,-12+j*3,3,3,j%2==0?band:sun);
        }
        // A carved standard marks the council's larger lodge.
        R(-25,-32,3,34,ink); R(-25,-31,1,30,sun);
        L(-30,-32,-18,-32,ink,2);
        R(-28,-31,8,12,band); R(-27,-30,2,11,sun);
        Q(sun,new(-24,-28),new(-22,-25),new(-24,-22),new(-26,-25));
        R(-29,-20,10,2,ink);
        R(-27,-18,2,4,band); R(-23,-18,2,6,band);
        for(int j=0;j<2;j++)
        {
            float x=17+j*6;
            R(x-1,-18,2,18,ink);
            Q(Dye(0xc2bbae),new(x-3,-16),new(x,-23),new(x+2,-16));
            R(x-1,-15,3,2,band);
        }
        DrawCircle(new(17,-6),6,ink); DrawCircle(new(17,-6),5,band);
        DrawCircle(new(17,-6),3,sun); DrawCircle(new(17,-6),2,ink);
    }

    private void AncientCampRack(int lot)
    {
        var wood=Dye(0x583326);
        var cane=Dye(0xe79d50);
        Oval(3,0,19,4,Dye(0x373123,.38f));
        for(int i=-1;i<=1;i+=2)
        {
            L(i*17,1,i*11,-21,wood,3);
            L(i*16,0,i*11,-20,cane);
            L(i*9,0,i*15,-21,wood,2);
        }
        R(-18,-18,36,3,wood); R(-18,-18,35,1,cane);
        if(lot==-3)
        {
            R(-17,-23,34,2,wood); R(-15,-23,27,1,cane);
            L(-14,-25,-12,-17,wood,2); L(13,-25,11,-17,wood,2);
            for(int i=0;i<4;i++)
            {
                float x=i*6-9;
                float sway=MathF.Sin(_time*1.7f+i)*.65f;
                L(x,-18,x+sway,-12,wood);
                Q(Dye(0xd7623f),new(x+sway-2,-14),new(x+sway+2,-14),new(x+sway+2,-8),new(x+sway,-5),new(x+sway-2,-8));
                L(x+sway-1,-13,x+sway-1,-8,Dye(0xffb374));
            }
        }
        else if(lot==-4)
        {
            Q(Dye(0x884c32),new(-12,-15),new(-7,-13),new(5,-13),new(12,-15),new(9,-9),new(11,-4),new(0,-2),new(-10,-4),new(-8,-9));
            R(-6,-12,13,8,Dye(0xe2ae6f));
            L(-3,-12,-5,-6,Dye(0x995239),2); L(2,-12,4,-6,Dye(0x995239),2);
        }
        else
        {
            Q(wood,new(-19,-12),new(-12,-22),new(9,-22),new(19,-12));
            Q(Dye(0xbca355),new(-17,-13),new(-12,-21),new(8,-21),new(16,-13));
            for(int i=0;i<8;i++) L(i*3-12,-21,i*4-15,-12,Dye(0xffdb78));
            R(-12,-5,24,3,wood);
            for(int i=0;i<3;i++)
            {
                float x=-9+i*7;
                R(x-2,-11,6,6,Dye(0xb26634)); R(x-2,-10,4,4,cane); R(x-3,-11,8,2,wood);
            }
        }
    }

    private void AncientPlaza(int age)
    {
        var wood=Dye(0x613d28);
        var stone=Dye(0xffe6b4);
        var edge=Dye(0x695549);
        Oval(2,1,12,4,Dye(0x433a2f,.36f));
        if(age==0)
        {
            float heat=_quiet?1:1+MathF.Sin(_time*8)*.11f;
            Oval(0,-2,21*heat,10*heat,Tone(0xff8c28,.11f+.2f*(1-_light)));
            for(int j=0;j<9;j++)
            {
                float x=9*MathF.Cos(j*6.283f/9), y=4*MathF.Sin(j*6.283f/9);
                R(x-2,y-2,4,3,Dye(0x58524a)); R(x-2,y-3,3,2,Dye(0xd5b995));
            }
            L(-7,-4,6,2,wood,3); L(7,-3,-6,2,wood,3);
            for(int j=0;j<3;j++)
            {
                float x=4*j-4;
                float h=(j==1?16:10)*heat;
                Q(Tone(0xea5129),new(x-4,-2),new(x-3,-8),new(x+2,-h),new(x+3,-3));
                Q(Tone(0xffc327),new(x-3,-1),new(x,-h*.76f),new(x+3,-1));
            }
            Q(Tone(0xfff893),new(-4,-2),new(0,-9),new(3,-2));
            if(!_quiet) for(int j=0;j<4;j++)
            {
                float a=(_time*.78f+j*.25f)%1;
                R(MathF.Sin(a*6+j)*4+a*3,-10-a*14,1.7f,2,Tone(0xffcc49,1-a));
            }
            return;
        }
        Oval(0,-1,10,4,edge); R(-10,-5,20,4,Dye(0xb49873)); Oval(0,-5,10,4,stone);
        Oval(0,-5,8,2.7f,Dye(0x3196ae));
        if(age==1)
        {
            R(-8,-15,2,12,wood); R(6,-15,2,12,wood); R(-9,-12,18,2,wood);
            R(1,-12,1,7,wood); R(-2,-9,6,4,Dye(0xc88037)); R(-2,-9,6,1,wood);
            Q(wood,new(-11,-14),new(-4,-21),new(5,-21),new(11,-14));
            Q(Dye(0xd19843),new(-9,-15),new(-4,-20),new(5,-20),new(9,-15));
            R(-6,-21,11,1,stone);
        }
        else
        {
            R(-2,-14,4,10,edge); R(-2,-14,2,9,stone);
            Oval(0,-12,6,2,Dye(0xb79c7a)); Oval(0,-13,6,2,stone);
            Oval(0,-13,4,1,Dye(0x5ed0da));
            for(int j=-1;j<=1;j+=2)
            {
                L(4*j,-13,6*j,-6,Dye(0xa8f3ec),1.5f);
                float a=(_time*1.8f+(j+1)*.25f)%1;
                R(j*(4+a*2),-14+a*7,1.5f,2,Dye(0xe0ffff));
            }
            R(-1,-19,2,6,Dye(0x6abed1)); R(-2,-19,4,2,Dye(0xdef7fa));
        }
    }

    private void AncientThatch(bool main, bool store, int variant, int tier)
    {
        bool tall = main || store;
        float w=main?19+3*tier:store?18:10+tier+variant%3;
        float floor=store?-7:0, eave=floor-(main?16+3*tier:12+tier+variant%3);
        float ridge=eave-(main?14+3*tier:9+tier);
        var wood=Dye(0x553024);
        var trim=Dye(0x935731);
        var straw=Dye(variant%2==0?0xe8a74bu:0xd89946u);
        var light=Dye(0xffdc79);
        Oval(4,1,w+6,5,Dye(0x393126,.4f));
        if(store)
        {
            for(int j=-1;j<=1;j++)
            {
                float x=j*(w-3);
                R(x-2,-9,4,10,wood); R(x-2,-8,1.5f,7,trim);
            }
            L(-w+3,-7,-3,0,trim,2); L(3,-7,w-3,0,trim,2);
        }
        R(-w,eave-1,w*2,-eave+floor+2,wood);
        R(-w+1,eave+1,w*2-2,floor-eave-2,Dye(store?0xbf773du:0xffd598u));
        R(w*.46f,eave+1,w*.5f,floor-eave-2,Dye(store?0x894830u:0xb78259u));
        for(float y=eave+4;y<floor-1;y+=4) R(-w+1,y,w*2-2,1,Dye(0xb97f45));
        for(int j=0;j<3;j++)
        {
            float x=j==0?-w:j==1?w*.43f:w-2;
            R(x,eave,2,floor-eave,wood);
        }
        R(-w-1,floor-2,w*2+2,3,trim);
        R(-w*.4f-3,floor-11,8,11,wood);
        R(-w*.4f-2,floor-10,5,9,trim);
        R(-w*.4f+1,floor-7,2,2,light);
        if(store)
        {
            for(int i=0;i<4;i++) R(-11+i*2,-6+i*2,8,1.8f,Dye(0xd0984d));
            R(0,eave,6,10,wood); R(1,eave+1,4,6,light);
        }
        else
        {
            for(int j=0;j<(main?3:2);j++)
            {
                float x=j==0?0:j==1?w*.53f:-w+3;
                R(x,floor-11,6,7,wood); R(x+1,floor-10,4,5,AncientGlass);
                R(x+2.5f,floor-10,1,5,trim);
                R(x-1,floor-4,8,1.5f,trim);
            }
        }
        if (tier>1 && (main || (!store && variant%3==1)))
        {
            R(w*.51f,ridge-5,6,12,wood); R(w*.51f+1,ridge-4,4,10,Dye(0xba7f58));
            R(w*.51f-1,ridge-6,8,3,wood); R(w*.51f,ridge-6,5,1,Dye(0xc59164));
        }
        // Distinct bundles of golden straw overhang the gable and the darker side wall.
        Q(wood,new(-w-4,eave+2),new(-w+4,ridge-1),new(w-5,ridge-1),new(w+4,eave+2));
        Q(straw,new(-w-3,eave),new(-w+5,ridge),new(w-6,ridge),new(w+2,eave));
        Q(Dye(0xb27136),new(w-6,ridge),new(w+2,eave),new(w*.52f,eave));
        for(int j=0;j< (tall?16:10);j++)
        {
            float f=j/(tall?15f:9f);
            float x=-w+5+f*(2*w-11), dx=-w-2+f*(2*w+4);
            L(x,ridge+1,dx,eave+(Hash(j+variant)%3)-1,
                (j%3==0 ? light : j%3==1 ? Dye(0xbd7637) : Dye(0xffbf57)),1.6f);
        }
        R(-w+3,ridge-2,2*w-8,3,trim); R(-w+3,ridge-2,w*2-10,1,light);
        if(tier==1) return;
        if(main)
        {
            R(-17,-26,16,10,wood); R(-16,-25,14,8,Dye(0xecc18f));
            Q(wood,new(-21,-25),new(-10,-39),new(3,-25));
            Q(Dye(0xe5a44d),new(-18,-26),new(-10,-36),new(0,-26));
            L(-21,-25,-10,-39,light,2); L(-10,-39,3,-25,trim,2);
            R(-13,-29,7,11,wood); R(-12,-28,5,8,AncientGlass);
            R(-10,-28,1,9,trim);R(-12,-24,5,1,trim);
            R(-21,-16,28,3,trim); L(-21,-16,-4,-16,light);
            R(-20,-13,2,13,wood); R(4,-13,2,13,wood);
            R(-24,-1,34,2,Dye(0xb47b41)); R(-20,1,28,2,Dye(0xe8a653));
        }
        if(!main && !store && (tier==3 || variant%3==0))
        {
            R(-11,eave-5,10,7,wood); R(-10,eave-5,8,5,Dye(0xffd789));
            R(-8,eave-5,4,5,AncientGlass);
            Q(trim,new(-14,eave-4),new(-6,eave-13),new(2,eave-4));
            Q(straw,new(-12,eave-5),new(-6,eave-11),new(0,eave-5));
            L(-14,eave-5,-6,eave-13,light,1.5f);
            R(-7,eave-5,1,5,wood);
        }
        if(!store && variant%2==0)
        {
            R(4,-4,10,5,trim); R(4,-5,10,3,Dye(0x67812f));
            R(5,-6,3,3,Dye(0xff6c35)); R(10,-6,3,3,light);
        }
        else if(!store)
        {
            // Tied sheaves beside the house, shadowed imbrication at the eaves.
            for(int i=0;i<3;i++)
            {
                float x=w-5+i*4, y=i==1?-4:0;
                Q(trim,new(x-3,y),new(x-1,y-9),new(x+2,y-9),new(x+4,y));
                Q(straw,new(x-2,y-1),new(x-1,y-9),new(x+1,y-9),new(x+3,y-1));
                R(x-1,y-9,1.5f,6,light); R(x-2,y-5,5,1.5f,wood);
            }
        }
        if(main)
        {
            R(6,-17,17,3,wood);
            R(7,-16,15,2,Dye(0x5f892f)); R(9,-18,3,3,Dye(0xff6032)); R(16,-19,3,3,Dye(0xffcf54));
            R(9,-25,2,10,trim); R(18,-25,2,10,trim);
            R(6,-26,17,2,wood);
        }
        if(tier==3)
        {
            // A lower byre attaches to the broad side of the farmhouse.
            float x=w-5;
            R(x-3,-11,12,12,wood); R(x-2,-10,10,10,Dye(0xe5b77b));
            R(x,-9,6,9,wood);R(x+1,-8,4,6,trim);
            Q(wood,new(x-5,-10),new(x,-18),new(x+7,-18),new(x+11,-10));
            Q(straw,new(x-4,-11),new(x,-17),new(x+6,-17),new(x+10,-11));
            R(x,-18,7,2,light);
            if(main)
            {
                R(5,-43,11,8,wood); R(7,-42,7,6,AncientGlass);
                Q(wood,new(1,-42),new(10,-53),new(20,-42));
                Q(straw,new(4,-43),new(10,-50),new(17,-43));
                L(1,-42,10,-53,light,1.5f);
            }
        }
    }

    private void AncientMill(Town t, Vector2 pos, float size, bool stone, Color crest, int tier, int family)
    {
        var ink=Dye(0x49302a);
        var wood=Dye(0x8b4a29);
        var cream=Dye(0xffedbb);
        Oval(4,1,19,5,Dye(0x392d20,.4f));
        Q(ink,new(-14,0),new(-9,-32),new(9,-32),new(14,0));
        Q(Dye(stone?0xf5dfb4u:0xc38047u),new(-12,-2),new(-8,-31),new(8,-31),new(12,-2));
        Q(Dye(stone?0xab9079u:0x854122u),new(5,-1),new(3,-30),new(8,-30),new(12,-1));
        for(int i=0;i<4;i++) R(-11+i,-5-i*6,22-i*2,1.5f,wood);
        R(-4,-11,7,11,ink); R(-3,-10,4,9,wood); R(-2,-7,2,1.5f,cream);
        R(5,-15,4,6,ink); R(6,-14,2,4,AncientGlass);
        if(tier>1)
        {
            R(-15,-19,30,3,ink); R(-15,-19,28,1,Dye(0xe7a65d));
            for(int i=-3;i<=3;i++) R(i*5,-23,1.3f,5,wood);
            R(-15,-23,31,1.6f,wood);
        }
        Q(ink,new(-13,-29),new(-3,-41),new(5,-41),new(13,-29));
        Q(stone?crest:Dye(0xe9a443),new(-11,-30),new(-3,-40),new(4,-40),new(11,-30));
        L(-11,-30,-3,-40,cream,2); R(-13,-30,26,2,ink);
        float angle=.34f+_time*(t.Climate.Cold?1.2f:.82f);
        if(tier==3) AncientPennant(-3,-40,crest,12);
        int blades=family==0?4:family==1?5:6;
        for(int blade=0;blade<blades;blade++)
        {
            Local(t,pos+new Vector2(0,-26*size),size*(.74f+.11f*tier),angle+blade*MathF.Tau/blades);
            R(-1,-23,2,25,ink); R(0,-23,6,17,wood); R(1,-22,4,15,cream);
            for(int j=0;j<4;j++) R(0,-22+4*j,6,1,wood);
            R(-1,-23,7,1,Dye(0xffcf69));
        }
        Local(t,pos,size);
        DrawCircle(new(0,-26),3.6f,ink); DrawCircle(new(0,-26),2,cream);
    }

    private void AncientStall(int age, Color crest, int tier)
    {
        var trim=Dye(age==2?0xb09981u:0x6f3e26u);
        var shine=Dye(0xffebbe);
        var cloth=age==1?Dye(0xd29342):crest;
        Oval(4,1,19,5,Dye(0x393332,.35f));
        R(-14,-17,3,18,trim); R(11,-17,3,18,trim);
        R(-15,-6,30,7,Dye(0x66351d)); R(-14,-5,27,5,Dye(0xc57b3c));
        for(int j=0;j<7;j++)
        {
            float x=-17+j*5;
            var color=j%2==0 ? cloth : shine;
            Q(color,new(x+2,-21),new(x+7,-21),new(x+5,-12),new(x,-12));
            R(x,-12,5,3,color.Darkened(.21f)); R(x+1,-9,3,1,color.Darkened(.21f));
            if(j==6) continue;
            R(x+3,-8,4,3,Dye(j<2?0xd94e28u:j<4?0xf6ba43u:0x78b949u));
            R(x+4,-8,1,1,shine);
            R(x+2,-4,1,4,trim);
        }
        R(-16,-22,36,2,trim); R(-15,-22,26,1,shine);
        if(tier==1) return;
        // Open crates, a handcart and jars make the market readable beside a crowd.
        for(int j=0;j<2;j++)
        {
            float x=16+j*5,y=1-j*3;
            R(x-3,y-7,6,8,Dye(0x773e29));R(x-2,y-7,4,7,Dye(0xc97736));
            R(x-2,y-6,2,5,Dye(0xf4b45f));R(x-2,y-9,4,3,Dye(0xd38035));
            R(x-3,y-9,6,1,trim);
        }
        R(-24,-5,12,7,Dye(0x703921)); R(-23,-4,10,5,Dye(0xc07b3e));
        R(-24,-5,12,1.5f,Dye(0xf6b360));
        for(int j=0;j<3;j++)
        {
            float x=-23+j*3;
            R(x,-8,3,3,Dye(j==1?0x94bf46u:0xe84c2du)); R(x,-8,2,1,shine);
        }
        DrawCircle(new(-20,0),3,trim); DrawCircle(new(-20,0),1.6f,shine);
        R(-25,-6,2,6,trim);
        if(age>=2 && tier<3)
        {
            R(-15,-28,2,9,trim);
            L(-14,-28,12,-24,trim,1);
            for(int j=0;j<4;j++)
            {
                float x=-12+j*6,y=-28+j;
                Q(j%2==0?crest:shine,new(x,y),new(x+4,y+1),new(x+2+MathF.Sin(j+_time*2),y+5));
            }
        }
        if(age==3)
        {
            R(12,-31,2,10,trim);
            Q(crest,new(14,-30),new(24,-27+MathF.Sin(_time*3)),new(14,-24));
            R(-19,-5,6,6,trim); R(-18,-5,4,5,Dye(0xebad57)); R(-19,-4,6,1,trim);
        }
    }

    private void AncientVilla(bool store, int variant, int tier)
    {
        // Domestic architecture uses hipped clay roofs, stucco, recessed arcades
        // and a shaded courtyard. Only the civic complex has a temple pediment.
        var dark=Dye(0x684638);
        var plaster=Dye(0xffedcb);
        var cool=Dye(0xc49e83);
        var gold=Dye(0xe3b076);
        var roof=Dye(variant%3==0?0x1847a8u:variant%3==1?0x2676c9u:0x285cc1u);
        bool tall=!store && (tier==3 || tier==2 && variant%3!=0);
        float w=store?18:tall?14:12+tier+variant%2;
        float h=store?17:tall?23:13+tier;
        Oval(5,1,w+6,5,Dye(0x443426,.42f));
        // Cypress or olive trees on the uphill side of the property.
        float tx=variant%2==0?w+1:-w-1;
        R(tx-1,-13,2,14,Dye(0x693d29));
        if(variant%4<2)
        {
            Oval(tx,-13,4,12,Dye(0x24483a));
            Oval(tx-1,-17,3,11,Dye(0x40804a));
            R(tx-2,-23,1,11,Dye(0xa5b943));
        }
        else for(int k=-1;k<2;k++)
        {
            float x=tx+4*k, y=-12+3*Math.Abs(k);
            Oval(x,y,5,5,Dye(0x365d3e)); Oval(x-1,y-2,4,4,Dye(0x809837));
            R(x-3,y-5,4,2,Dye(0xcacf5b));
        }
        R(-w,-h,w*2,h+1,dark);
        R(-w+1,-h,w*2-2,h,plaster); R(w-7,-h,6,h,cool);
        R(-w,-2,w*2,2,cool); R(-w,-h,w*2,3,cool);
        for(int i=0;i<3;i++)
        {
            float x=-w+5+i*7;
            DrawCircle(new(x,-8),3,dark); R(x-3,-8,6,7,dark);
            R(x-2,-8,4,7,i==1?Dye(0xa45a36):AncientGlass);
            R(x-4,-8,2,1.5f,gold);
            R(x-4,-2,2,2,plaster);
        }
        R(w-5,-11,3,6,dark); R(w-4,-10,1,4,AncientGlass);
        if(tall)
        {
            for(int i=0;i<3;i++)
            {
                float x=-w+3+i*6;
                R(x,-19,4,6,dark); R(x+1,-18,2,4,AncientGlass);
                R(x-1,-14,6,1,Dye(0xaf7555));
            }
            R(-w,-13,w*2-6,2,Dye(0xb86b43));
            R(w-5,-19,3,5,dark);
        }
        if(tier==3 && !store)
        {
            float x=variant%2==0?-w+3:w-10;
            R(x,-39,9,14,dark); R(x+1,-38,7,12,plaster);
            R(x+3,-37,4,6,AncientGlass);
            R(x-1,-40,11,2,roof); R(x-1,-40,10,1,gold);
        }
        // Wide roof planes and curved barrel tiles catching the sunlight.
        Q(dark,new(-w-3,-h),new(-w+3,-h-10),new(w-5,-h-10),new(w+3,-h));
        Q(roof,new(-w-2,-h-1),new(-w+4,-h-9),new(w-6,-h-9),new(w+1,-h-1));
        Q(roof.Darkened(.31f),new(w-6,-h-9),new(w+1,-h-1),new(w-8,-h-1));
        for(int i=0;i<7;i++)
        {
            float x=-w+4+i*(w*2-10)/6;
            L(x,-h-8,x-4+i*.3f,-h-1,Dye(0x7cbeff),1.15f);
        }
        R(-w+3,-h-10,w*2-8,2,Dye(0x82bcfe));
        R(-w-2,-h-1,w*2+4,1,Dye(0x203e87));
        if(store)
        {
            R(-19,-13,15,13,dark); R(-18,-12,13,11,Dye(0xbc7547));
            L(-17,-11,-6,-2,gold,1.7f); L(-6,-11,-17,-2,gold,1.7f); R(-12,-12,1,11,dark);
            R(-20,-15,17,3,roof); R(-19,-15,16,1,Dye(0xffc667));
            R(-4,-17,5,5,gold);
        }
        else if (tier==3)
        {
            // Projecting side wing with a tile awning and flowering terrace.
            R(2,-10,15,11,cool); R(2,-10,11,10,plaster);
            R(5,-7,5,6,dark); R(6,-6,3,4,AncientGlass);
            Q(roof,new(0,-9),new(3,-15),new(15,-15),new(19,-9));
            R(3,-15,12,1,Dye(0xffbd69));R(0,-9,19,1,dark);
            R(9,-3,9,3,Dye(0x557631)); R(11,-5,3,3,Dye(0xf55128));
        }
        else
        {
            R(-w-3,-4,10,6,cool); R(-w-3,-5,10,2,plaster);
            R(-w-2,-7,8,3,Dye(0x659435)); R(-w,-8,3,3,Dye(0xff7d4c));
            R(-w+4,-9,2,3,Dye(0xf04040));
            if(tier==2)
            {
                R(w-8,-12,10,12,dark); R(w-7,-11,8,10,plaster);
                R(w-6,-9,5,6,AncientGlass);
                Q(roof,new(w-10,-11),new(w-7,-16),new(w,-16),new(w+4,-11));
                R(w-7,-16,8,1,gold);
            }
        }
    }

    private void AncientForum(bool main, int variant, Color crest, int tier)
    {
        var ink=Dye(0x725748);
        var cornice=Dye(0xfff9e4);
        var marble=Dye(0xfbe4c5);
        var side=Dye(0xc7aa90);
        var shade=Dye(0x8f7262);
        var terra=Dye(variant%2==0?0x1d50bau:0x1760b5u);
        float w=main?20+tier*3:13+2*tier;
        float h=main?21+7*tier:17+4*tier;
        float rise=main?11+tier*2:9;
        float peak=-(h+rise+4);
        Oval(4,1,w+7,6,Dye(0x343129,.4f));
        if(!main)
        {
            float x=variant%2==0 ? w+3 : -w-3;
            R(x,-16,2,16,Dye(0x68462e));
            Oval(x,-12,4,11,Dye(0x22573b)); Oval(x-1,-17,2.6f,10,Dye(0x48833d));
            R(x-2,-24,1,12,Dye(0x99b94f));
        }
        // Cream limestone stepped base, recessed front hall and six fluted columns.
        for(int j=0;j<(main?4:2);j++)
        {
            float width=w+(main?5:2)-j;
            R(-width,-1-j*2,width*2,2,shade); R(-width,-1-j*2,width*1.65f,1.2f,cornice);
        }
        float baseY=main?-7:-3;
        R(-w,-h,2*w,h+baseY,ink);
        R(-w+1,-h,w*2-2,h+baseY-1,shade);
        R(w*.51f,-h,w*.46f,h+baseY-1,side);
        R(-w*.19f-4,-h+4,8,h+baseY-4,Dye(0x624032)); R(-w*.19f-3,-h+5,5,h+baseY-5,Dye(0x995330));
        R(-w*.19f+1,baseY-5,1,2,cornice);
        for(int j=0;j<(main?3:2);j++)
        {
            float x=main?w*.55f+j*4:-w*.78f+j*w*1.46f;
            R(x-1,-h+4,4,7,shade); R(x,-h+5,2,5,AncientGlass);
        }
        int n=main?2+tier*2:3+tier;
        for(int j=0;j<n;j++)
        {
            float x=-w+2+j*(w*1.48f-3)/(n-1);
            float cw=main?4:2.6f;
            R(x-cw*.5f,-h,cw,h+baseY,side);
            R(x-cw*.5f,-h,cw*.61f,h+baseY,marble);
            R(x-cw*.5f,-h,1,h+baseY,cornice);
            R(x-cw*.5f-1,baseY-2,cw+2,2,marble);
            R(x-cw*.5f-1,-h,cw+2,2,cornice);
            if(main) R(x-3,-h+3,6,1,marble);
        }
        R(-w-2,-h-4,w*2+4,4,side); R(-w-2,-h-3,w*1.5f+3,2,marble);
        R(-w-2,-h,w*2+4,1,ink);
        Q(ink,new(-w-3,-h-4),new(-w*.25f,peak-2),new(w*.28f,peak-2),new(w+3,-h-4));
        Q(terra,new(-w-1,-h-5),new(-w*.25f,peak-1),new(w*.28f,peak-1),new(w+1,-h-5));
        for(int j=0;j<5;j++)
        {
            float x=w*(-.23f+.12f*j);
            L(x,peak,x+w*.72f,-h-5,Dye(0x79b8fa),1.3f);
        }
        Q(cornice,new(-w-3,-h-4),new(-w*.25f,peak-2),new(w*.5f+3,-h-4));
        Q(side,new(-w+1,-h-5),new(-w*.25f,peak+1),new(w*.5f-1,-h-5));
        R(-w-3,-h-5,w*2+6,1.6f,cornice);
        R(-w*.25f,peak-2,w*.54f,1.5f,Dye(0x91cafe));
        DrawCircle(new(-w*.25f,-h-(main?10:8)),main?4:2.5f,Dye(0xb67832));
        DrawCircle(new(-w*.25f,-h-(main?10:8)),main?2.5f:1.5f,Dye(0xffdb67));
        if(main && tier>=2)
        {
            for(int j=0;j<2;j++)
            {
                float x=j==0?-21:6;
                R(x,-32,5,14,crest); R(x+1,-32,1,13,Dye(0xffd777));
                Q(crest,new(x,-18),new(x+5,-18),new(x+2,-15));
            }
            for(int j=0;j<3;j++) R(-24+j*18,-h-7,2,3,marble);
        }
        if(tier==3)
        {
            for(int d=-1;d<=1;d+=2)
            {
                float x=d*(w-1);
                R(x-4,-17,8,17,shade); R(x-3,-17,4,15,marble);
                R(x-5,-18,10,2,cornice); R(x-5,-5,10,2,marble);
                DrawCircle(new(x,-20),3,Dye(0xe5a534));
                Q(Dye(0xffc13b),new(x-4,-20),new(x,-29),new(x+3,-20));
            }
            if(main) AncientPennant(-w*.25f,peak-1,crest,11);
        }
    }

    private void AncientGables(bool store, int variant, Color crest, int tier)
    {
        var timber=Dye(0x4c2c28);
        var beam=Dye(0x86472c);
        var plaster=Dye(variant%2==0?0xffdfadu:0xffefcbu);
        var roof=variant%4==1 ? Dye(0x984029) : variant%4==2 ? Dye(0xc14731) : crest;
        var glint=roof.Lerp(Dye(0xffb260),.52f);
        var glass=AncientGlass;
        var stone=Dye(0x9d836c);
        int h=store?22+tier:13+tier*5+variant%3;
        int w=store?18:11+tier;
        float rise=store?16:10+2*tier;
        Oval(4,1,w+5,5,Dye(0x302f23,.42f));
        R(-w+2,-h,2*w-4,h+1,timber);
        R(-w+3,-10,2*w-6,9,store?beam:stone);
        R(-w+5,-10,7,11,timber); R(-w+6,-9,5,9,beam);
        R(-w+9,-6,1,1.5f,Dye(0xffc253));
        R(-w+4,0,9,1.5f,Dye(0xdaa877));
        R(2,-9,7,6,timber); R(3,-8,5,4,glass); R(5,-8,1,4,timber);
        R(-w,-h,w*2,h-10,timber);
        R(-w+1,-h+1,w*2-2,h-13,plaster);
        R(w-8,-h+1,7,h-13,Dye(0xb78766));
        for(int j=0;j<3;j++)
        {
            float x=j==2?w-9:-w+2+j*9;
            R(x,-h,1.6f,h-11,timber);
            L(x+1,-12,x+6,-h+1,beam,1.3f);
        }
        for(int j=0;j<2;j++)
        {
            float x=-w+5+j*9;
            R(x-1,-h+2,6,6,timber); R(x,-h+3,4,4,glass);
            R(x+1,-h+3,1,4,beam);
            R(x-2,-h+8,8,1,beam);
        }
        R(-w-1,-12,2*w+2,2,beam); R(-w-1,-12,w+6,1,Dye(0xd08c48));
        int cx=w-6;
        if(tier>=2)
        {
            R(cx-2,-h-rise-3,5,15,timber); R(cx-1,-h-rise-3,3,13,Dye(0xd1784a));
            R(cx-3,-h-rise-4,7,2,timber);
        }
        if(tier==3)
        {
            R(-w-2,-20,w*2+4,3,beam); R(-w-2,-20,w*2,1,glint);
            R(1,-17,7,5,timber);R(2,-16,5,3,AncientGlass);
        }
        Q(timber,new(-w-3,-h+2),new(-6,-h-rise-2),new(w-6,-h-rise-2),new(w+4,-h+2));
        Q(roof,new(-6,-h-rise),new(w-6,-h-rise),new(w+2,-h),new(3,-h));
        Q(plaster,new(-w,-h),new(-6,-h-rise+1),new(2,-h));
        for(int j=0;j<4;j++)
        {
            float y=-h-rise+2+j*3.3f,x=-4+j*2;
            L(x,y,x+w-2,y,glint,1);
            R(x+5+j%2*4,y,1.5f,3,roof.Darkened(.31f));
        }
        R(-7,-h-rise+1,2,rise,timber); R(-w+4,-h-5,w-4,1.5f,beam);
        L(-w-3,-h+1,-6,-h-rise-1,glint,2);
        L(-6,-h-rise,-6+w,-h-rise,glint,1.5f);
        L(-6,-h-rise,4,-h+1,timber,2);
        R(-9,-h-7,6,6,timber); R(-8,-h-6,4,4,glass);
        if(!store && variant%3!=0)
        {
            R(1,-3,10,3,beam); R(0,-4,11,2,Dye(0x738535));
            R(2,-5,3,2,Dye(0xff6336)); R(7,-6,2,3,Dye(0xffda54));
        }
        if(store)
        {
            R(-6,-11,14,12,timber); R(-5,-10,12,9,beam);
            L(-5,-10,6,-1,Dye(0xe8ae61),1.5f); L(6,-10,-5,-1,Dye(0xe8ae61),1.5f);
            R(-1,-10,1,9,timber);
        }
    }

    private void AncientKeep(Color crest, Color shine, int tier)
    {
        var line=Dye(0x514350);
        var stone=Dye(0xd3bda3);
        var warm=Dye(0xffe2b4);
        var shade=Dye(0x8c7880);
        var dark=Dye(0x584047);
        var glass=AncientGlass;
        Oval(6,1,36,8,Dye(0x26243a,.4f));
        R(-25,-34,50,33,line); R(-24,-33,48,31,shade);
        Q(crest,new(-25,-33),new(-18,-48),new(17,-48),new(25,-33));
        for(int i=0;i<4;i++) R(-18-i*2,-48+i*4,36+i*4,1,shine);
        // A rectangular keep gains a second tower and a crown spire.
        if(tier==1)
        {
            R(-24,-31,48,31,stone); R(10,-31,14,31,shade);
            for(int i=-2;i<=2;i++)
            {
                R(i*9-2,-27,4,9,line); R(i*9-1,-26,2,7,glass);
            }
            R(-25,-17,50,3,warm);
            R(-6,-12,12,12,line); DrawCircle(new(0,-11),6,line);
            R(-5,-10,10,10,Dye(0x894e2e));
            R(-22,-45,13,45,line);R(-21,-44,10,43,stone);
            R(-22,-44,12,4,warm);R(-18,-36,4,9,line);
            Q(line,new(-26,-45),new(-15,-62),new(-6,-45));
            Q(crest,new(-24,-46),new(-15,-60),new(-8,-46));
            AncientPennant(-15,-59,crest,10);
            return;
        }
        R(-14,-54,28,32,line); R(-13,-53,26,31,stone); R(7,-53,6,31,shade);
        R(-15,-54,30,5,line); R(-15,-54,30,3,warm);
        for(int j=0;j<5;j++)
        {
            float x=-15+6.5f*j;
            R(x,-59,4,6,line); R(x,-58,3,5,stone); R(x,-59,4,1,warm);
        }
        for(int j=0;j<3;j++)
        {
            float x=-10+7*j;
            R(x,-45,4,10,dark); R(x+1,-46,2,12,dark); R(x+1,-44,2,8,glass);
            R(x-1,-35,6,1,warm);
        }
        R(-12,-31,20,2,shade); R(-14,-28,30,4,warm);
        if(tier==3)
        {
            Q(line,new(-17,-54),new(-4,-71),new(4,-71),new(17,-54));
            Q(crest,new(-15,-55),new(-3,-70),new(3,-70),new(15,-55));
            L(-15,-55,-3,-70,shine,1.6f); R(-16,-55,32,2,shade);
            R(-3,-63,6,7,line); R(-2,-62,4,5,glass);
            AncientPennant(0,-70,crest,11);
        }
        else
        {
            R(-2,-74,2,22,line);
            float sail=MathF.Sin(_time*2.7f)*1.4f;
            Q(crest,new(0,-73),new(17,-71+sail),new(13,-67+sail),new(17,-63+sail),new(0,-64));
            R(1,-72,3,7,shine); R(-2,-75,2,2,Dye(0xffc554));
        }
        for(int j=-1;j<=1;j+=2)
        {
            float x=j*22;
            R(x-8,-35,16,35,line); R(x-7,-35,14,34,stone); R(x+2,-35,5,34,shade);
            R(x-7,-34,2,32,warm);
            R(x-9,-37,18,5,line); R(x-8,-36,16,3,stone);
            Q(line,new(x-11,-36),new(x,-57),new(x+11,-36));
            Q(crest,new(x-9,-37),new(x,-55),new(x+9,-37));
            Q(crest.Darkened(.33f),new(x+1,-53),new(x+9,-37),new(x+3,-37));
            L(x-9,-37,x,-55,shine,1.5f);
            R(x-1,-58,2,4,Dye(0xffd46d));
            if(tier==3) AncientPennant(x,-56,crest,13);
            for(int i=0;i<2;i++)
            {
                float y=-28+i*16;
                R(x-3,y,4,8,line); R(x-2,y+1,2,5,glass);
                R(x-8,y+8,16,2,shade); R(x-8,y+8,10,1,warm);
            }
            R(x-5,-19,6,8,crest);
            Q(crest,new(x-5,-11),new(x+1,-11),new(x-2,-7));
            R(x-3,-18,2,7,shine);
        }
        R(-15,-23,30,23,stone); R(-15,-24,30,3,warm); R(-15,-21,30,2,shade);
        for(int j=0;j<5;j++) R(-15+j*6.5f,-27,4,4,stone);
        for(int j=0;j<3;j++)
        {
            R(-15,-18+j*6,5,2,shade); R(9,-15+j*6,6,2,warm);
        }
        DrawCircle(new(0,-9),8,line); R(-8,-9,16,10,line);
        DrawCircle(new(0,-9),6,Dye(0x8b482b)); R(-6,-9,12,9,Dye(0x8b482b));
        R(-1,-14,2,14,dark); R(-6,-9,12,2,dark); R(-6,-4,12,2,dark);
        R(-2,-19,4,4,warm); R(-10,0,20,2,shade); R(-8,0,15,1,warm);
        for(int j=0;j<5;j++)
        {
            R(-12+j*5,-51,3,3,shade);
            R(-12+j*5,-51,3,1,warm);
            R(-12+j*5,-33,2,1,shade);
        }
        R(-4,-30,8,8,line);R(-3,-30,6,7,crest);
        Q(crest,new(-3,-23),new(3,-23),new(0,-20));
        Q(Dye(0xffcb54),new(-2,-27),new(0,-29),new(2,-27),new(0,-24));
    }

    private void AncientWalls(Town t, int age, bool front)
    {
        DrawSetTransform(t.Center,0,t.Stretch);
        int family=t.Buildings.Theme;
        if(family!=0)
        {
            AncientBoundary(age,family,front);
            return;
        }
        if(age<2)
        {
            // Broken perimeter fencing keeps the early clearings open to the landscape.
            int count=age==0?5:9;
            var wood=Dye(0x77462c);
            var light=Dye(0xf9c06c);
            for(int dir=-1;dir<=1;dir+=2)
            {
                float x=(front?133:113)*dir, y=front?78:-67;
                float dx=-dir*8, dy=front?1:-1;
                if(age==0 && (front==(dir>0))) continue;
                for(int i=0;i<count;i++,x+=dx,y+=dy)
                {
                    L(x,y-4,x+dx,y+dy-4,wood,1.7f);
                    if(age==1) L(x,y-7,x+dx,y+dy-7,wood,1.3f);
                    R(x-1,y-9,2.5f,10,wood); R(x-1,y-10,2.5f,2,light);
                }
                R(x-1,y-9,2.5f,10,wood); R(x-1,y-10,2.5f,2,light);
                if(age==0)
                {
                    // Painted hides and split-horn standards mark the two approaches.
                    float a=x+dir*17;
                    R(a-14,y-19,29,2,wood);R(a-12,y-20,23,1,light);
                    for(int i=-1;i<=1;i+=2)
                    {
                        float b=a+11*i;
                        R(b-1,y-24,3,24,wood);
                        L(b,y-20,b+6*i,y-25,Dye(0xffefd3),2);
                        R(b-2,y-21,5,4,Dye(0xc14c24));
                    }
                    Q(Dye(0x983b20),new(a-8,y-18),new(a+8,y-18),new(a+7,y-8),new(a,y-4),new(a-7,y-8));
                    Q(light,new(a-5,y-12),new(a,y-17),new(a+5,y-12),new(a,y-8));
                    R(a-2,y-14,4,4,Dye(0x8d3118));
                }
                else
                {
                    for(int j=0;j<3;j++)
                    {
                        float a=x+dir*(8+j*7), b=y+(front?-1:1)*2;
                        Q(Dye(0x975720),new(a-4,b),new(a-2,b-13),new(a+2,b-13),new(a+5,b));
                        Q(Dye(0xffcb47),new(a-3,b-1),new(a-1,b-14),new(a+2,b-14),new(a+4,b-1));
                        R(a-3,b-8,7,2,wood); R(a-1,b-14,1,6,Dye(0xffeda3));
                    }
                }
            }
            return;
        }
        if(age==2)
        {
            if(!front) AncientAqueduct();
            return;
        }
        if(age!=3) return;
        if(!front)
        {
            AncientCurtain(-124,124,-81,17);
            for(int d=-1;d<=1;d+=2)
            {
                AncientFlank(d,false);
                AncientTurret(d*124,-80,true,t.Civ);
                AncientTurret(d*151,-56,false,t.Civ);
                AncientTurret(d*151,-9,false,t.Civ);
            }
            return;
        }
        for(int d=-1;d<=1;d+=2)
        {
            AncientFlank(d,true);
            AncientTurret(d*151,34,false,t.Civ);
        }
        // The gate is aligned with the north-south avenue. The curtain dips slightly
        // in front of the south field, so its crop remains visible through harvest.
        AncientCurtain(-132,-55,88,10);
        AncientCurtain(-55,-16,96,7);
        AncientCurtain(16,132,88,10);
        AncientTurret(-132,88,true,t.Civ); AncientTurret(132,88,true,t.Civ);
        AncientTurret(-55,96,false,t.Civ);
        AncientTurret(80,88,false,t.Civ);
        var edge=Dye(0x675058);
        var stone=Dye(0xddc19e);
        Q(edge,new(-13,73),new(13,73),new(13,97),new(8,97),new(8,88),new(5,84),new(0,82),new(-5,84),new(-8,88),new(-8,97),new(-13,97));
        Q(stone,new(-11,74),new(11,74),new(11,96),new(9,96),new(9,87),new(5,82),new(0,80),new(-5,82),new(-9,87),new(-9,96),new(-11,96));
        R(-12,72,24,3,Dye(0xf9dfb0));
        for(int j=-1;j<=1;j++) R(j*6-2,69,4,4,stone);
        R(-2,78,4,5,Dye(0xffe5b3));
        AncientTurret(-16,96,true,t.Civ); AncientTurret(16,96,true,t.Civ);
    }

    private void AncientFlank(int d, bool front)
    {
        // A continuous dark face and lighter parapet follow the chamfered corners.
        // Merlons no longer interrupt the face when this wall is seen nearly end on.
        var baseColor=Dye(0x5d4950);
        var relief=Dye(0x9c796b);
        var stone=Dye(0xd6b596);
        var cap=Dye(0xffdeae);
        float x=d*151, y=front?27:-62, end=front?68:-11;
        float ax=front?132*d:124*d, ay=front?88:-81;
        float bx=x, by=front?end:y;
        float h=front?12:17;
        Q(baseColor,new(ax,ay+1),new(bx,by+1),new(bx,by-h-4),new(ax,ay-h-4));
        Q(d==1 ^ front?relief:stone,new(ax,ay-2),new(bx,by-2),new(bx,by-h),new(ax,ay-h));
        L(ax,ay-h-2,bx,by-h-2,cap,3);
        L(ax,ay-h+2,bx,by-h+2,relief,1.5f);
        for(int j=1;j<5;j++)
        {
            float px=ax+(bx-ax)*j/5, py=ay+(by-ay)*j/5;
            R(px-2,py-h-7,5,6,baseColor);
            R(px-2,py-h-7,4,5,stone);
            R(px-2,py-h-7,4,1.5f,cap);
            R(px-1,py-6,4,1.5f,relief);
        }
        R(x-6,y-h,13,end-y+h+1,baseColor);
        R(x-5,y-h+1,10,end-y+h-1,relief);
        R(x-5,y-h+1,6,end-y+h-2,stone);
        R(x-4,y-h+1,2,end-y+h-4,cap);
        R(x+1,y-h+1,1,end-y+h-2,baseColor);
        for(float a=y-h+3;a<end-2;a+=7)
        {
            R(x-5,a,6,1,relief);
            R(x+2,a,4,4,baseColor);
            R(x+2,a,3,3,stone);
            R(x+2,a,3,1,cap);
        }
        R(x-6,end-4,13,3,relief);
        R(x-6,end-4,9,1.5f,stone);
        if(front)
        {
            R(x-6,end-10,13,3,baseColor); R(x-6,end-11,12,3,cap);
            R(x-6,end-10,3,9,stone);
            R(x+4,end-10,3,9,relief);
        }
    }

    private void AncientAqueduct()
    {
        var stone=Dye(0xf3d7af);
        var light=Dye(0xfff0d5);
        var shadow=Dye(0x9e7a61);
        var dark=Dye(0x775a4a);
        const float y=-72;
        for(int i=0;i<=12;i++)
        {
            float x=i*24-144;
            R(x-4,y-26,9,26,shadow); R(x-3,y-26,5,26,stone);
            R(x-5,y-3,11,3,shadow); R(x-5,y-4,10,2,light);
            if(i==12) break;
            // Open arch interiors reveal the forest behind the aqueduct.
            Q(shadow,new(x+2,y-24),new(x+22,y-24),new(x+22,y-8),new(x+18,y-14),new(x+12,y-17),new(x+7,y-15),new(x+2,y-9));
            Q(stone,new(x+1,y-24),new(x+21,y-24),new(x+21,y-10),new(x+17,y-16),new(x+12,y-19),new(x+6,y-17),new(x+1,y-12));
            R(x-4,y-12,8,2,light); R(x+10,y-23,4,5,light);
            R(x+9,y-24,6,1,Dye(0xb79572));
            R(x-3,y-7,4,1,Dye(0xc79d78)); R(x-3,y-16,4,1,Dye(0xc79d78));
            if (i%4==0 || i==11)
            {
                R(x-4,y-24,8,4,Dye(0x48653c));
                R(x-3,y-22,4,8,Dye(0x6b9a43));
                R(x+2,y-23,3,6,Dye(0x678238));
                R(x-3,y-23,3,4,Dye(0xa4bb42));
                R(x-2,y-15,2,3,Dye(0x83a13f));
            }
        }
        R(-149,y-29,298,6,Dye(0x16478e)); R(-149,y-26,298,3,light);
        R(-148,y-29,296,2,Dye(0x479ba5));
        for(int j=0;j<12;j++)
            R(-147+j*24+(_time*7+j*3)%16,y-29,6,1,Dye(0xb3efde));
    }

    private void AncientCurtain(float a, float b, float y, float h)
    {
        var dark=Dye(0x685459);
        var stone=Dye(0xc0a88b);
        var light=Dye(0xf0d6b0);
        Q(Dye(0x433535,.33f),new(a,y),new(b,y),new(b+6,y+5),new(a+6,y+5));
        R(a,y-h,b-a,h+1,dark); R(a,y-h+2,b-a,h-3,stone);
        R(a,y-h,b-a,2,light);
        R(a,y-h+3,b-a,1,Dye(0xa28978));
        for(float x=a;x<b-5;x+=8)
        {
            int i=(int)(x-a)/8;
            R(x,y-h-4,5,5,dark); R(x,y-h-4,4,5,stone); R(x,y-h-4,5,1.5f,light);
            if(i%5==2)
            {
                R(x-1,y-h+1,6,h,Dye(0x896b64)); R(x-2,y-h,5,h,stone);
                R(x-2,y-h,2,h,light); R(x-3,y-3,8,3,Dye(0xa78267));
            }
            else if(i%3==0) R(x,y-6,2,4,dark);
            else R(x,y-4,4,1.5f,Dye(0xdac29b));
            if(h>10)
            {
                R(x+1,y-11,4,2,i%2==0?Dye(0xa07d6c):Dye(0xe0c59b));
                R(x-2,y-8,4,1.3f,Dye(0xddbd97));
            }
            if(i%7==3)
            {
                R(x-3,y-1,9,4,Dye(0x395934)); R(x-2,y-3,6,4,Dye(0x709637));
                R(x,y-6,3,5,Dye(0x8da63d)); R(x,y-4,2,2,Dye(0xc4c857));
            }
        }
    }

    private void AncientTurret(float x, float y, bool flag, int civ)
    {
        float h=flag?26:18;
        var ink=Dye(0x5c4a50);
        var stone=Dye(0xd6ba99);
        var light=Dye(0xffe6b9);
        var shade=Dye(0x997d75);
        var banner=Dye(civ==0?0xe14b29u:0x2c91a6u);
        Oval(x+3,y,11,3,Dye(0x47352c,.4f));
        R(x-7,y-h,15,h+1,ink); R(x-6,y-h,13,h,stone);
        R(x+3,y-h,4,h,shade); R(x-7,y-4,15,3,shade); R(x-7,y-4,9,1,light);
        R(x-6,y-h+5,2,h-9,light);
        R(x+3,y-h+8,4,1,ink);
        R(x-5,y-8,3,1,shade);
        R(x-9,y-h,19,5,ink); R(x-9,y-h,18,3,stone); R(x-9,y-h,17,1,light);
        R(x-2,y-h+7,3,6,ink); R(x-1,y-h+8,1,4,AncientGlass);
        for(int j=0;j<3;j++)
        {
            R(x-9+j*7,y-h-4,5,5,ink);
            R(x-9+j*7,y-h-4,4,5,stone);
            R(x-9+j*7,y-h-4,5,1,light);
        }
        if(!flag)
        {
            if(Math.Abs(x)>145 && y<0)
            {
                R(x-5,y-h+6,3,8,banner);R(x-4,y-h+6,1,7,light);
            }
            return;
        }
        float top=y-h;
        if(Math.Abs(x)>100)
        {
            Q(ink,new(x-11,top),new(x,top-18),new(x+11,top));
            Q(banner,new(x-9,top-1),new(x,top-16),new(x+9,top-1));
            Q(banner.Darkened(.28f),new(x,top-16),new(x+9,top-1),new(x+2,top-1));
            L(x-9,top-1,x,top-16,light,1.2f);
            R(x-10,top-1,20,2,ink);
            top-=14;
        }
        R(x,top-18,1.6f,18,ink);
        float wave=MathF.Sin(_time*3+x)*1.3f;
        Q(banner,new(x+1,top-17),new(x+14,top-16+wave),new(x+10,top-13+wave),new(x+14,top-10+wave),new(x+1,top-10));
        R(x+1,top-17,2,7,light); R(x,top-19,2,2,Dye(0xffcf43));
        R(x-4,y-13,6,8,banner); R(x-2,y-12,2,5,Dye(0xffcb54));
    }
}
