using System;
using Godot;

public partial class VistaVillage
{
    private void PaintFarmland(Outpost f)
    {
        var state=f.State;
        bool wood=state.Kind==0;
        var gate=f.Plot.Gate;
        float clock=state.Active?_time+(f.Seed%349)*.061f:0;
        // Only local lanes belong here. The approach to the actual water or forest
        // is taken from the same survey as the main haul road.
        var delivery=wood ? new Vector2(12,21) : new Vector2(15,-8);
        if(gate.Y < -8)delivery=wood?new(22,-12):new(16,-18);
        else if(gate.Y>15 || gate.X<0)delivery=wood?new(12,21):new(7,26);
        YardPath(f,delivery,wood?7.2f:5.8f);
        if(wood)WoodlandMargin(f,clock);
        else FarmsteadMargin(f,clock);
        if(state.Level>0)
        {
            RuralComplex(f);
            if(wood)TimberFrontage(f);
            else FarmsteadFrontage(f,clock);
        }
        if(state.Working)RuralWorks(f);
    }

    private static bool ByRuralGate(Outpost f,float x,float y,float reach)
        =>f.Plot.Gate.DistanceSquaredTo(new Vector2(x,y))<reach*reach;

    private void Stump(float x,float y,float radius)
    {
        var ink=Dye(0x4b3827);
        Oval(x+1,y+1,radius+1.3f,radius*.53f,Dye(0x302523,.36f));
        R(x-radius,y-3,radius*2,4,ink);
        R(x-radius+1,y-3,radius*.6f,4,Dye(0xa45c2a));
        Oval(x,y-3,radius+1,2.2f,ink);
        Oval(x,y-3,radius,1.55f,Dye(0xf5c771));
        R(x-1,y-3.6f,2,1.2f,Dye(0xbf7545));
    }

    private void WoodlandMargin(Outpost f,float clock)
    {
        // Trees are staggered in depth and give way to the surveyed approach.
        // A narrow skid trail has two pale wheel ruts with a grass strip between.
        var shade=Dye(0x262f22,.36f);
        var bark=Dye(0x705135);
        var rut=Dye(0xc3995a,.78f);
        for(int j=0;j<2;j++)
        {
            L(-47,3+j*4,-12,7+j*4,rut,2);
            L(-12,7+j*4,17,17+j*4,rut,2);
        }
        for(int j=0;j<25;j++)
        {
            int h=Hash(unchecked(f.Seed+173*j));
            float x=h%115-57,y=-27+(h>>8)%55;
            if(ByRuralGate(f,x,y,10)) continue;
            if(j%4==2 && Math.Abs(x)>36)
            {
                R(x,y-2,1,4,Dye(0x427038));
                R(x-2,y-3,2,2,Dye(0x9eaa46));
            }
            else R(x,y,2+h%4,1,Dye(j%3==0 ? 0xe2bc69u:0x6c5831u,.78f));
        }
        float bias=f.Plot.Anchor is {} a ? Math.Clamp(a.X*.07f,-6,6):0;
        for(int j=0;j<8;j++)
        {
            if(f.Ecology!=null && j!=6)continue;
            int h=Hash(unchecked(f.Seed+1759*j));
            float x=-51+j*14+h%6+bias,y=-27+((h>>8)%9);
            if(ByRuralGate(f,x,y,15) || (x>20 && f.State.Level>1 && j%2==0))continue;
            float height=23+(h>>15)%20;
            RuralTree(x,y,height,(f.Theme+(h>>13)%2)%3,(_quiet?0:.013f*MathF.Sin(clock+j)));
        }
        for(int j=0;j<(f.Ecology==null?3:0);j++)
        {
            int h=Hash(f.Seed+j*11);
            float x=-55+j*13,y=-7-(h>>4)%7;
            if(!ByRuralGate(f,x,y,10))RuralTree(x,y,24+h%12,f.Theme,0);
        }
        if(!ByRuralGate(f,57,-5,13)) RuralTree(57,-5,26,f.Theme,0);
        for(int j=0;j<(f.Ecology==null?5:0);j++)
        {
            float x=-59+j*7,y=18+3*(j%2)+(Hash(f.Seed+j)>>4)%5;
            if(ByRuralGate(f,x,y,10))continue;
            Stump(x,y,2.5f+j%2);
            L(x+1,y+2,x+4,y+4,bark,1);
        }
        // Drying racks stand on their own posts, with gaps and shadows under the piles.
        if(f.State.Level>0)
        {
            Q(shade,new(23,17),new(48,16),new(52,22),new(27,24));
            Q(shade,new(-40,18),new(-17,18),new(-12,23),new(-37,25));
            for(int i=0;i<2;i++)
            {
                R(25+i*15,17,3,7,bark);
                R(-36+i*14,18,3,6,bark);
            }
            if(f.State.Level>=2)
            {
                L(26,0,48,11,shade,5);
                L(51,0,64,7,shade,4);
            }
        }
        // The returning empty sled coincides with the mill feeding its stock.
        if(f.Plot.Anchor.HasValue && f.State.Active && !_quiet && MathF.Sin(_time*1.41f)<0)
        {
            float trip=.5f+.5f*MathF.Cos(_time*1.41f);
            RuralLog(-48+trip*22,6+trip*2,12,false);
        }
    }

    private void TimberFrontage(Outpost f)
    {
        // Regrowth on a few disturbed patches, not a hedge outlining the site.
        for(int j=0;j<(f.Ecology==null?5:0);j++)
        {
            int h=Hash(f.Seed+37*j);
            float x=j<3?47+(j%3)*7:-51+j*8,y=24+(h>>7)%10;
            if(ByRuralGate(f,x,y,15))continue;
            if(j==3){Stump(x,y,3);continue;}
            float hgt=7+h%6;
            Oval(x+1,y,4,1.3f,Dye(0x344725,.4f));
            R(x-1,y-4,2,4,Dye(0x71462b));
            Q(Dye(0x1b6240),new(x-4,y-2),new(x,y-hgt),new(x+4,y-2));
            Q(Dye(0x88b73d),new(x-4,y-3),new(x,y-hgt),new(x,y-4));
        }
        if(!ByRuralGate(f,51,13,9) && (f.Ecology==null || f.Work.Stock>0))
        {
            RuralLog(46,18,15,true);
            if(f.State.Level>=2 && (f.Ecology==null || f.Work.Stock>=3))RuralLog(47,13,14,true);
            if(f.State.Level==3 && (f.Ecology==null || f.Work.Stock>=5))RuralLog(48,8,13,true);
        }
    }

    private void FarmDitch(Vector2 a,Vector2 b,float clock,bool running,float flow)
    {
        L(a.X,a.Y+.7f,b.X,b.Y+.7f,Dye(0x6e5836),5);
        L(a.X,a.Y,b.X,b.Y,Dye(0xccac70),4);
        L(a.X,a.Y,b.X,b.Y,Dye(flow<=0?0x906438u:running?0x237c90u:0x5b8174u),1+2*flow);
        if(!running || flow<=0 || _quiet)return;
        for(int i=0;i<2;i++)
        {
            float t=(clock*.51f+i*.5f)%1;
            var p=a.Lerp(b,t);var q=a.Lerp(b,Math.Min(1,t+.16f));
            L(p.X,p.Y,q.X,q.Y,Dye(0x91e4df),1);
        }
    }

    private void FarmsteadMargin(Outpost f,float clock)
    {
        // The outer ditch follows the planted terraces to a lower collector.
        var s=f.State;
        bool active=s.Active;
        float flow=f.Irrigation;
        var wood=Dye(0x71422d);
        var straw=Dye(0xf1c366);
        var shadow=Dye(0x273827,.4f);
        for(int k=0;k<5;k++)
        {
            float x=-49+k*24,y=-25-(Hash(f.Seed+17*k)>>4)%7;
            if(ByRuralGate(f,x,y,15))continue;
            OrchardTree(x,y,Hash(f.Seed+k));
        }
        L(9,-10,4,26,Dye(0xd6b573,.82f),5);
        L(4,26,40,21,Dye(0xe1c68a,.87f),4);
        if(s.Level==0 && s.Progress<.21f)return;
        var inlet=ResourceLanding(s.Kind);
        FarmDitch(inlet,new(-61,11),clock,active,flow);
        FarmDitch(new(-61,11),new(-58,0),clock,active,flow);
        FarmDitch(new(-58,0),new(-49,-2),clock,active,flow);
        FarmDitch(inlet,new(-56,26),clock,active,flow);
        FarmDitch(new(-56,26),new(-48,29),clock,active,flow);
        FarmDitch(new(-61,11),new(-51,14),clock,active,flow);
        if(f.Plot.Anchor==null)
        {
            Oval(-59,17,8,4,shadow);
            R(-65,11,13,6,wood);
            R(-64,11,11,5,Dye(0xb3a58d));
            Oval(-59,11,7,3,wood);
            Oval(-59,11,5.5f,2,Dye(flow>0?0x32787eu:0x573f32u));
            R(-65,1,2,14,wood);R(-55,1,2,14,wood);
            L(-64,5,-53,5,straw,2);
            L(-59,5,-59,10,wood);
            Q(wood,new(-68,2),new(-60,-5),new(-52,2));
            L(-67,1,-60,-5,straw,1.6f);
        }
        else
        {
            // Sluice crosspieces leave the external channel visible between them.
            R(-64,10,2,10,wood);R(-57,10,2,10,wood);
            R(-65,10,11,2,straw);R(-65,13,10,1,wood);
            L(-61,10,-61,15,wood);
            RuralLight(-63,8,f.Age,active && flow>0);
        }
        if(s.Level>0)
        {
            for(int i=0;i<3;i++)
            {
                float x=52+i*4,y=14-i*6;
                if(ByRuralGate(f,x,y,11))continue;
                Oval(x+1,y+2,6,2,shadow);
                R(x-4,y-3,9,6,Dye(0x9b5c28));
                Oval(x,y-3,4.5f,3,straw);
                R(x-1,y-5,1.2f,8,Dye(0x81532b));
            }
        }
    }

    private void OrchardTree(float x,float y,int seed)
    {
        int season=Season;
        var bark=Dye(0x64402b);
        float h=8+seed%7;
        Oval(x+2,y+1,7,2.8f,Dye(0x203529,.41f));
        R(x-1.5f,y-h,3,h,bark);
        L(x,y-4,x-6,y-h,bark,1.8f);
        L(x,y-5,x+5,y-h-3,bark,2);
        if(season==3)return;
        var tip=Dye(season==0?0xf7ccbeu:season==2?0xec933bu:0x8fc446u);
        var body=Dye(season==0?0xd87d79u:season==2?0xb7622fu:0x4c8b36u);
        for(int j=0;j<3;j++)
        {
            float u=x+(j-1)*5,v=y-h-(j==1?6:1);
            Oval(u,v,6,5,Dye(0x364828));
            Oval(u-.6f,v-1.5f,5.4f,4.4f,body);
            Oval(u-2,v-3,3.6f,2.8f,tip);
            R(u-2,v-5,2,1,Dye(0xffe8b4));
            if(season==2)R(u+1,v,2,2,Dye(0xfcd455));
        }
    }

    private void FarmsteadFrontage(Outpost f,float clock)
    {
        var shade=Dye(0x3d4326,.34f);
        var timber=Dye(0x74492e);
        var top=Dye(0xefcc8b);
        if(f.Ecology is {} local)GrazingBank(f,local.State.Pasture,local.State.Season);
        // A small stile and split rail fence end at the real delivery entrance.
        for(int j=0;j<6;j++)
        {
            float x=10+j*9,y=33-j*1.55f;
            if(ByRuralGate(f,x,y,12))continue;
            L(x,y,x+5,y+2,shade,2.6f);
            R(x-1,y-7,2.2f,8,timber);
            R(x-1,y-7,2,1,top);
            if(j==5||ByRuralGate(f,x+9,y-1.55f,12))continue;
            L(x,y-3,x+9,y-4.55f,timber,2.5f);L(x,y-4,x+9,y-5.55f,top);
        }
        if(f.State.Level>=2 && !ByRuralGate(f,39,26,10))
        {
            float step=f.State.Active?MathF.Sin(clock*1.8f):0;
            for(int j=0;j<2;j++)
            {
                float x=37+j*6+step*(j==0?3:-2),y=26-j*3;
                Oval(x+1,y,3,1,shade);
                R(x-1,y-2,3,2,Dye(0xfff4cf));R(x-2,y-4,1.8f,2,top);
                R(x-2,y-5,1.5f,1.6f,Dye(0xcb4233));
            }
        }
    }

    private void GrazingBank(Outpost f,int pasture,int season)
    {
        var turf=Dye(season==2?0xb8ac45u:season==3?0x979454u:0x709d38u);
        var tips=Dye(season==3?0xd6c990u:0xc6d863u);
        var soil=Dye(0x91623c,.72f);
        for(int i=0;i<45;i++)
        {
            int h=Hash(f.Seed+727*i);
            float x=10+h%47,y=32-(x-10)*.155f+(h>>7)%10-5;
            if(ByRuralGate(f,x,y,13))continue;
            if((h>>14)%100>=pasture)
            {
                Oval(x,y,2.6f,1.1f,soil);
                if((h&3)==0)R(x,y,2.7f,1,Dye(0xe8bf6e));
                continue;
            }
            float length=1+pasture*.03f;
            Oval(x,y,3.2f,1.25f,turf);
            L(x,y,x-1.2f,y-length,turf.Darkened(.32f),1.1f);
            L(x,y,x+1.5f,y-length*.84f,tips,1.1f);
        }
    }

    private void RuralWorks(Outpost f)
    {
        // Growing sawmills add drying bays. Farms dig canals and build a barn.
        bool wood=f.State.Kind==0;
        float p=f.State.Progress;
        int level=f.State.Level;
        float x=level==0?(wood?0:14):wood?37:32;
        float y=level==0?(wood?1:-11):wood?22:18;
        var beam=Dye(0x63442d);var light=Dye(0xe4b570);
        var shade=Dye(0x332d29,.37f);
        if(level==0)
        {
            if(wood)
            {
                for(int j=0;j<4;j++)RuralLog(-32+j,20-j*4,15,false);
                Stump(-42,5,4);Stump(20,-11,3);
                if(p>.23f)RuralLog(25,10,17,true);
            }
            else
            {
                for(int j=0;j<3;j++)
                {
                    float a=-46-(j==1?5:0),b=-8+j*14;
                    float w=12+33*Math.Clamp(4*p-j,0f,1f);
                    Q(beam,new(a,b),new(a+w,b-4),new(a+w-4,b+5),new(a-4,b+9));
                    for(int n=0;n<3;n++) L(a-1,b+2+n*3,a+w-3,b-2+n*3,light,1.3f);
                }
                for(int i=0;i<4;i++)R(3+i*7,2,3,12,light);
            }
        }
        float span=level==0?17:10;
        Q(shade,new(x-span,y-4),new(x+span,y-5),new(x+span+5,y+3),new(x-span,y+4));
        L(x-span,y,x+span,y,beam,3);
        float height=3+Math.Clamp((p-.15f)*1.6f,0,1)*(level==0?18:10);
        for(int j=-1;j<=1;j++)
        {
            float u=x+j*span;
            R(u-1,y-height,2,height,beam);
            R(u-1,y-height,1,height,light);
        }
        if(p>.25f)
        {
            L(x-span,y-height,x+span,y-height,beam,3);
            L(x-span,y,x,y-height,light,1.8f);
            L(x,y-height,x+span,y,light,1.8f);
        }
        if(p>.65f)
        {
            L(x-span-2,y-height+1,x,y-height-10,beam,3);
            L(x,y-height-10,x+span+2,y-height+1,beam,3);
            int boards=(int)((p-.65f)*23);
            for(int j=0;j<boards;j++)R(x-span+1+2*j,y-height+2,1.6f,height-2,light);
        }
    }
}
