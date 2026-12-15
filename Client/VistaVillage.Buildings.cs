using System;
using Godot;

public partial class VistaVillage
{
    private void Garden(Town town)
    {
        // Small kitchen gardens sit beside the main grain plots. The two settlements
        // grow different vegetables, while frost leaves both their vegetable beds bare.
        for (int i=0;i<3;i++)
        {
            float x = i switch { 0 => -101, 1 => 105, _ => -145 };
            float y = i switch { 0 => 61, 1 => 48, _ => -29 };
            R(x-1,y-2,32,13,Dye(0x745532));
            R(x,y-1,30,11,Dye(0x9f6c41));
            for (int k=0;k<12;k++)
            {
                float a = x + k%6*5, b = y + k/6*5;
                R(a,b+2,4.5f,2.5f,Dye(0x6b472e));
                if ((town.Budget?.Harvest ?? town.Climate.Harvest)<=0 || Season==3) continue;
                R(a,b,4,3,Dye(0x438141));
                R(a,b,2,2,Dye(0xa9d94e));
                R(a+1,b+1,2,2,Dye(town.Civ==0 ? 0xfa7d31u : 0xeee384u));
            }
            for (int k=0;k<4;k++)
            {
                R(x+10*k-1,y+7,2,6,Dye(0x80532b));
                R(x+10*k-1,y+7,2,1.4f,Dye(0xf5ce80));
            }
        }
        for (int i=0;i<town.Homes;i++)
        {
            var p=Dwellings[i];
            float x = p.X+(i%2==0 ? -17 : 18), y = p.Y+3;
            Hedge(x,y,i);
            R(p.X-7,y+1,6,2,Dye(0xd4c792));
            R(p.X-5,y+4,5,2,Dye(0xe1d29f));
        }
        Hedge(-3,-52,2);
        Hedge(56,-6,3);
        Hedge(-60,5,7);
        Hedge(-83,67,1);
        Hedge(-143,37,4);
        Hedge(35,76,2);
    }

    private void Hedge(float x,float y,int seed)
    {
        Oval(x+2,y,12,4,Dye(0x304733,.47f));
        for (int i=0;i<3;i++)
        {
            int h = Hash(seed*31+i);
            float a = x+i*5-8, b = y-(i==1?6:4);
            R(a-1,b-1,7,6,Dye(0x386449));
            R(a,b-3,5,6,Dye(0x588f38));
            R(a,b-3,3,2,Dye(0xa5c844));
            R(a+2,b,2,2,Dye(h%3==0 ? 0xff824au : h%3==1 ? 0xffeca8u : 0xeac534u));
        }
    }

    private void Longhouse(Color roof,bool bay)
    {
        var trim=Dye(0x583629);
        var rafter=Dye(0x98603b);
        var glint=roof.Lerp(Dye(0xffda87),.42f);
        var glass=_light<.57f ? Tone(0xffdc79) : Dye(0x486474);
        Oval(4,1,23,6,Dye(0x35392d,.43f));
        R(-18,-15,36,16,trim);
        R(-16,-13,32,11,Dye(bay ? 0xf8deaeu : 0xe5d6b9u));
        R(8,-13,8,11,Dye(0xbc9572));
        for(int i=0;i<3;i++)
        {
            float x = i==0 ? -14 : i==1 ? -6 : 10;
            R(x,-10,5,6,trim); R(x+1,-9,3,4,glass);
            R(x-1,-4,7,1.4f,rafter);
        }
        R(1,-11,7,11,trim); R(2,-10,4,9,rafter); R(5,-6,1.5f,1.5f,glint);
        Q(trim,new(-22,-12),new(-15,-25),new(13,-25),new(21,-12));
        Q(roof,new(-20,-13),new(-14,-24),new(12,-24),new(19,-13));
        for(int k=0;k<4;k++)
        {
            float y=-24+k*3;
            L(-14-k*1.4f,y,12+k*1.6f,y,glint,1.1f);
            for(int j=0;j<4;j++) R(-13+j*7+k%2*3,y+1,1.5f,2,roof.Darkened(.3f));
        }
        R(-14,-26,26,2,trim); R(-13,-26,23,1,glint);
        R(-8,-20,8,6,trim); R(-7,-19,5,4,glass);
        Q(trim,new(-10,-20),new(-4,-25),new(2,-20));
        L(-10,-20,-4,-25,glint,1.6f);
        R(-4,-20,1,5,trim);
        R(12,-23,4,10,roof.Darkened(.27f));
        R(-16,-3,14,3,Dye(0x54843a));
        for(int i=0;i<4;i++) R(-15+i*3,-4+i%2,2,2,Dye(i%2==0 ? 0xfc8b4au : 0xffed95u));
    }

    private void Windmill(Town town)
    {
        Local(town,Mill);
        var shade=Dye(0x58423a);
        var plaster=Dye(0xfce4af);
        var beam=Dye(0x7c5133);
        var stone=Dye(0xafa18b);
        var ink=Dye(0x493337);
        var red=Dye(town.Civ==0 ? 0xb6442du : 0x30587au);
        Oval(6,0,24,8,Dye(0x374031,.43f));
        Q(ink,new(-16,0),new(-10,-38),new(10,-38),new(16,0));
        Q(plaster,new(-14,-2),new(-9,-37),new(2,-37),new(5,-2));
        Q(stone,new(5,-2),new(2,-37),new(9,-37),new(14,-2));
        for(int i=0;i<4;i++)
        {
            R(-12+i,-5-i*7,24-2*i,1.8f,beam);
            R(-4,-13-i*5,4,2,Dye(0xc1996a));
        }
        R(-2,-12,7,12,ink);R(-1,-11,5,10,beam);
        R(-8,-21,4,6,ink); R(-7,-20,2,4,Tone(0xf9ce71));
        Q(ink,new(-15,-35),new(-2,-49),new(12,-42),new(15,-35));
        Q(red,new(-14,-36),new(-2,-48),new(11,-41),new(14,-36));
        L(-13,-36,-2,-48,Dye(0xf5b55b),2);
        R(-15,-35,30,3,shade);
        float angle = .32f + _time * (town.Climate.Cold ? 1.25f : .89f);
        for (int blade=0;blade<4;blade++)
        {
            Local(town,Mill+new Vector2(0,-30),1,angle+blade*MathF.PI*.5f);
            R(-1,-30,2.5f,32,ink);
            R(0,-29,6,20,shade);
            R(1,-28,4,18,plaster);
            for(int j=0;j<4;j++) R(0,-28+5*j,6,1,beam);
            R(-1,-30,7,1,Dye(0xf9c973));
        }
        Local(town,Mill);
        DrawCircle(new(0,-30),4,ink);
        DrawCircle(new(0,-30),2.5f,Dye(0xe3ad60));
    }

    private void Granary(Town town)
    {
        Local(town,Depot);
        var wheat=Dye(0xffdc79);
        R(-12,-28,12,11,Dye(0x8a5027));
        L(-6,-18,-6,-26,wheat,1.6f);
        for(int j=0;j<2;j++)
        {
            L(-6,-20-j*3,-9,-22-j*3,wheat,1.7f);
            L(-6,-20-j*3,-3,-22-j*3,wheat,1.7f);
        }
        float level=Math.Clamp(town.Place.Stock/(float)Math.Max(1,(town.Place.Population+9)/10),0,2);
        int bags = Math.Clamp((int)Math.Ceiling(level*5),0,10);
        for(int i=0;i<bags;i++)
        {
            float x = 11+i%5*5, y=4-i/5*4;
            Oval(x+1,y,4,2,Dye(0x4a3727,.66f));
            R(x-2,y-5,5,5,Dye(0xc27b35));
            R(x-2,y-5,3,4,Dye(0xf4bd58));
            R(x-1,y-7,2.5f,2,Dye(0xffdf8a));
        }
        if (level <= 0)
        {
            R(11,-2,15,4,Dye(0x805436));
            R(13,-2,11,2,Dye(0x46312a));
        }
        if (town.Visit=="Aid" && _time-town.VisitAt<4 && !_quiet)
        {
            for(int i=0;i<9;i++)
            {
                float t = (_time-town.VisitAt)*.6f-i*.09f;
                if (t<0 || t>1) continue;
                float x = 18+MathF.Cos(i*2)*13, y=5-48*(1-t);
                R(x,y,3,4,Tone(0xfbec86,1-t));
            }
        }
    }

    private void Construction(Town town,Vector2 point,float stage)
    {
        Local(town,point);
        var timber=Dye(0x7b4b2a);
        Oval(0,0,20,6,Dye(0x715333,.4f));
        for(int i=0;i<3;i++)
        {
            float x=2*i-16,y=-i*4;
            R(x,y-3,19,4,timber); R(x,y-3,18,1,Dye(0xe4a763));
            R(x,y-2,3,3,Dye(0xf7c980));
        }
        R(11,-6,8,7,Dye(0x946338));
        R(12,-5,6,5,Dye(0xc78e48));
        if(stage<=0) return;
        float amp=7+17*stage;
        for(int i=0;i<3;i++) R(-15+i*14,-amp,3,amp,timber);
        R(-16,-amp,33,3,Dye(0xecbb73));
        L(-14,0,13,-amp,timber,2);
        if(stage>.5f) L(13,0,-14,-amp,Dye(0xe1a55c),2);
        if(stage>.8f)
        {
            L(-16,-amp,0,-amp-11,timber,3);
            L(16,-amp,0,-amp-11,timber,3);
        }
    }

    private void Observatory(Town town,Color crest)
    {
        Local(town,Sky);
        var p=LocalPalette(town);
        var rail=Dye(p.Base).Darkened(.35f);
        crest=Inlay(p);
        Oval(4,1,21,7,Dye(0x3f3838,.33f));
        R(-15,-21,30,21,rail);
        R(-13,-20,24,19,Dye(p.Road));R(4,-20,9,19,Dye(p.Base));
        for(int i=0;i<3;i++)
        {
            R(-11+i*7,-15,4,8,rail);
            R(-10+i*7,-14,2,6,Tone(0xffbe54));
        }
        DrawCircle(new(0,-23),14,rail);
        DrawCircle(new(0,-23),12,Dye(p.Base).Lerp(crest,.3f));
        DrawArc(new(0,-23),10,3.5f,5,10,crest,3);
        R(-16,-22,32,5,Dye(0x424055)); R(-16,-22,31,2,crest);
        float angle=-.7f+MathF.Cos(_time*.27f)*.22f;
        Local(town,Sky+new Vector2(2,-27),1,angle);
        R(1,-4,20,8,rail);R(2,-3,17,5,Dye(0xd3af73));R(19,-6,5,12,rail);R(21,-4,3,8,crest);
    }

    private void Relay(Town town)
    {
        if (!town.Tower.Visible)
        {
            Construction(town,new(132,-50),town.Tower.Invested/100f);
            return;
        }
        Local(town,new(132,-50));
        var frame=Dye(0x353849);
        var edge=Dye(0xcdcfca);
        L(-7,0,0,-40,frame,3); L(7,0,0,-40,frame,3);
        for(int i=0;i<5;i++)
        {
            float n=7-i;
            L(-n,-i*7,n,-i*7-7,edge,1.5f);
            L(n,-i*7,-n,-i*7-7,frame,2);
        }
        DrawArc(new(-1,-40),12,.1f,2.6f,12,frame,6);
        DrawArc(new(-1,-41),11,.1f,2.6f,12,edge,4);
        L(0,-27,-6,-40,frame,2);
        DrawCircle(new(-6,-41),2.5f,Tone(town.Tower.Active ? 0x84fdebu : 0xee8d55u));
    }

    private void Bazaar(Town town,Color crest)
    {
        Local(town,Market);
        var dark=Dye(0x714023);
        Oval(3,2,18,6,Dye(0x563d38,.37f));
        R(-11,-15,2,16,dark);R(10,-15,2,16,dark);
        R(-13,-6,27,7,dark);R(-12,-5,24,4,Dye(0xd59a54));
        for(int i=0;i<7;i++)
        {
            float x=-14+i*4;
            R(x,-19,4,10,i%2==0 ? crest : Dye(0xffebbf));
            R(x,-11,4,4,i%2==0 ? crest.Darkened(.24f) : Dye(0xd0b584));
            if(i<6)R(x+3,-8,3,3,Dye(i<2 ? 0xdc5734u : i<4 ? 0xffd655u : 0x84b645u));
        }
        R(-14,-20,28,1.5f,dark);
    }

    private void Lantern(Town town,Vector2 position)
    {
        Local(town,position);
        R(-1,-12,2,12,Dye(0x69452d));
        R(-3,-15,6,6,Dye(0x47382a));
        R(-2,-14,4,4,Tone(0xffcb61));
        if(_light>.72f) return;
        float f = (_quiet ? .9f : .9f+.1f*MathF.Sin(_time*3.7f+position.X))*(.72f-_light);
        for(int i=0;i<4;i++) DrawCircle(new(0,-12),7+i*5,Tone(0xffb548,f*(.2f-.04f*i)));
    }

    private void Ruins()
    {
        for(int i=0;i<7;i++)
        {
            var pos = Dwellings[i];
            Oval(pos.X,pos.Y,17,6,Dye(0x494638,.43f));
            R(pos.X-11,pos.Y-4,23,5,Dye(0x837663));
            R(pos.X-12,pos.Y-12,5,13,Dye(0xbdb49c));
            R(pos.X+8,pos.Y-7,5,8,Dye(0x625e53));
            R(pos.X-11,pos.Y-2,6,4,Dye(0x678747));
        }
    }
}
