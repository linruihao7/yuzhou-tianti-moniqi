using Cosmos.Core;
using Godot;
using System;

public partial class VistaVillage
{
    // The trade belongs to the town's rolling production record. Activity on
    // the ground follows this year's actual cargo and the present water supply.
    private bool TradeYard(Town t,int lot)
    {
        if(t.Register==null || lot==1 || t.Register.Trade==TownTrade.Mixed)return false;
        var trade=t.Register.Trade;
        int fieldKey=Key(t.Civ,t.Region);
        var field=fieldKey<_regionalFields.Length?_regionalFields[fieldKey]:null;
        if(field==null)return false;
        ref var land=ref field.State;
        var site=Rows[lot]+(t.Age>=4?new Vector2(0,7):Vector2.Zero);
        float scale=t.Age>=4?.88f:lot==0?.85f:.77f;
        Local(t,site,scale);
        var edge=Dye(0x443831);
        var rail=Dye(0xbc8047);
        var light=Dye(0xf5ce83);
        if(trade==TownTrade.Farm)
        {
            // Expand the two outer gardens into irrigated terraces. Crop
            // colour, furrows and feeder water respond to the growing season.
            bool wet=land.SeasonalDraw>0 || land.SeasonalNeed==0 && land.Water>0;
            float cover=Math.Clamp(land.Pasture/100f,0,1);
            var leaf=Dye(Season switch{0=>0x9bb64du,1=>0xb9ce4du,2=>0xffbe4du,_=>0xb28551u});
            R(-37,-16,75,33,edge);R(-35,-15,71,31,Dye(0x996139));
            for(int row=0;row<5;row++)
            {
                float y=-12+row*5.3f;
                R(-33,y,65,3,Dye(0x6d4826));
                for(int j=0;j<15;j++)
                {
                    float x=-32+j*4.35f;
                    int n=Hash(j*70+row+t.Region);
                    if(n%100>=cover*92 || Season==3 || !wet)continue;
                    float h=2+n%4;
                    L(x,y+1,x+1,y-h,leaf.Darkened(.32f),2.4f);
                    R(x-1,y-h,3,2,leaf);
                }
            }
            for(int j=0;j<2;j++)
            {
                float y=-13+j*28;
                R(-39,y-2,76,4,edge);
                R(-37,y-1,74,2.3f,wet?Dye(0x4099ac):Dye(0x845838));
                if(wet)for(int k=0;k<5;k++)
                    R(-35+k*14+(_quiet?0:_time*7%7),y-.8f,4,1,Dye(0x9ce6db));
            }
            if(t.Age>=4)
            {
                for(int k=0;k<3;k++)
                {
                    float x=-33+k*22;
                    Q(Dye(0x92f4cf,.28f),new(x,10),new(x,-7),new(x+10,-17),new(x+21,-7),new(x+21,10));
                    R(x,-7,1.5f,17,Dye(0x51685c));
                    L(x,-6,x+10,-17,Dye(0xccf5ea),1.6f);
                    L(x+10,-17,x+21,-7,Dye(0x7eb2a2),1.6f);
                    R(x,-8,22,1.3f,Dye(0xe2f6d2));
                }
                R(32,-7,1.6f,17,edge);
            }
            return true;
        }
        if(trade==TownTrade.Mine)
        {
            // A rail spur to the sorting apron. Empty rails and shuttered
            // gates remain through the occupation's multi-year transition.
            var yard=FieldAt(t.Civ,t.Region,2);
            int ore=yard?.Work.Delivered??0;
            bool idle=yard==null || yard.Value.Work.Closed || land.Ore==0 && yard.Value.Work.Load==0;
            var metal=Dye(idle?0x9d5f37u:0x677485u);
            R(-33,-12,68,26,edge);R(-32,-11,66,23,Dye(0x8e877a));
            for(int i=0;i<11;i++)R(-31+i*6,0,3.5f,12,edge);
            R(-35,1,70,2,Dye(0xc1c3ba));R(-35,8,70,2,Dye(0xc1c3ba));
            for(int i=0;i<Math.Min(7,ore);i++)
            {
                float x=-23+i%4*10,y=-7-i/4*5;
                Oval(x,y,7,5,edge);Oval(x-1,y-1,5.8f,4,metal);
                R(x-4,y-4,5,1.5f,Dye(0xd6b983));
            }
            for(int k=0;k<2;k++)
            {
                float x=-19+k*26;
                R(x,4,15,4,edge);R(x+1,1,13,4,metal);
                R(x+1,0,13,1.5f,light);R(x+2,7,3,2,edge);R(x+10,7,3,2,edge);
            }
            if(idle)
            {
                L(-27,-13,-12,6,rail,2.8f);L(-27,6,-12,-13,rail,2.8f);
                R(-29,-7,19,3,Dye(0xf1bb64));
                for(int j=0;j<6;j++)R(-34+j*5,10,2,4,Dye(0x718145));
            }
            return true;
        }

        // A port neighbourhood uses warehouses and ropeworks on land.
        // Its working jetty is rendered separately at the surveyed shoreline.
        var blue=Dye(0x368494);
        var plank=Dye(0x9b633d);
        R(-32,-13,64,26,edge);
        for(int k=0;k<13;k++)R(-31+k*4.8f,-12,4.3f,24,k%2==0?rail:plank);
        for(int k=0;k<5;k++)
        {
            float x=-29+12*k;
            R(x,-19,2,19,edge);R(x,-19,3,2,light);
            if(k==4)break;
            L(x,-16,x+12,-13,blue,2);
            L(x,-13,x+12,-16,Dye(0x658b88),1.4f);
            if(k<land.LocalLanded)
                for(int j=0;j<3;j++){R(x+3+j*3,-13,1.6f,6,Dye(0xc6ede3));R(x+2+j*3,-8,3,1.5f,blue);}
        }
        for(int i=0;i<Math.Min(5,land.LocalLanded);i++)
        {
            float x=-28+i*11;
            R(x,0,10,9,edge);R(x+1,1,8,6,blue);
            L(x+1,1,x+8,7,light);L(x+1,7,x+8,1,light);
        }
        return true;
    }

    private void TradeHouse(Town t,Vector2 at,float size,BuildingState building,TownTrade trade)
    {
        Local(t,at,size);
        int level=building.Level;
        bool modern=building.Age>=4;
        var deep=Dye(0x343038);
        var trim=Dye(LocalPalette(t).Trim);
        var beam=Dye(modern?0x54677cu:0x925a35u);
        var roof=Dye((building.Variant%3) switch {0=>0x7d5861u,1=>0xc35937u,_=>0x327b79u});
        var edge=Dye(0x51362b);var glint=Dye(0xf6ce83);
        var walls=Dye(0xe6bb82);var brick=Dye(0x976341);
        var glass=_light<.6f?Tone(0xffe499):Dye(0x71b6c3);
        if(t.Art is {PublicWorks:true} school)
        {
            var p=Pigments(school.School.Focus,school.School.Operating);
            roof=p.Roof;walls=walls.Lerp(p.Wall,.5f);glass=p.Glow;glint=p.Rim;
        }
        float width=19+level*2;
        Oval(4,1,width+6,6,Dye(0x243335,.43f));
        if(trade==TownTrade.Farm)
        {
            int n=level==3?3:2;
            float h=(modern?33:22)+level*5;
            for(int i=0;i<n;i++)
            {
                float x=(i-(n-1)*.5f)*(n==2?18:15);
                float y=-h+(i%2)*6;
                R(x-8,y,16,-y,edge);
                R(x-7,y+1,14,-y-2,walls);R(x+3,y+1,4,-y-2,Dye(0xb2814b));
                R(x-6,y+1,2,-y-3,Dye(0xffdfa4));
                for(int k=0;k<4;k++){R(x-8,y+3+k*6,16,1.8f,beam);R(x-8,y+3+k*6,16,.7f,glint);}
                Q(deep,new(x-10,y+1),new(x,y-12),new(x+10,y+1));
                Q(roof,new(x-8,y),new(x,y-10),new(x+8,y));
                R(x-1,y-14,2,4,beam);R(x-3,y-15,6,2,trim);
                R(x-4,-9,8,9,edge);R(x-3,-8,6,7,brick);R(x-3,-7,6,1,glint);
            }
            R(-width,-13,width*2,3,beam);R(-width,-14,width*2,1.4f,glint);
            if(modern){R(-width,-h-1,2,h+1,deep);R(-width,-h-2,width+2,2,trim);}
            return;
        }

        R(-width,-22,width*2,24,deep);
        R(1-width,-21,width*2-2,20,trade==TownTrade.Mine?brick:walls);
        for(int i=0;i<5;i++)R(-width+i*(width*.5f),-22,2.3f,23,beam);
        if(trade==TownTrade.Mine)
        {
            var mine=FieldAt(t.Civ,t.Region,2);
            bool active=mine is {} f && !f.Work.Closed &&
                (f.State.Active || f.Work.Load>0 || f.Work.Stock>0);
            float top=-34-level*6-(modern?9:0);
            for(int i=0;i<2;i++)
            {
                float x=-14+i*17;
                L(x-6,-3,x,top,deep,4);L(x-7,-3,x-1,top,beam,2.3f);
                L(x+11,-3,x,top,beam,3);
            }
            for(float y=-20;y>top;y-=8)
            {
                R(-17,y,23,2,beam);
                L(-15,y,3,Math.Max(top,y-8),glint,1.3f);
                L(3,y,-15,Math.Max(top,y-8),beam,1.5f);
            }
            R(-20,top-3,31,5,deep);R(-20,top-3,31,1.5f,glint);
            float clock=active && !_quiet?_time:0;
            RuralWheel(-6,top-4,6,clock*2.25f,6,beam,glint);
            L(-7,top-9,21,-21,deep,2);L(-8,top-10,20,-22,glint,1.2f);
            R(8,-25,16,4,beam);R(8,-25,16,1,glint);
            R(-21,-13,42,14,deep);
            for(int j=0;j<4;j++)R(-19+10*j,-12,8,10,active?glass:Dye(0x5b4840));
            if(!active)
            {
                for(int j=0;j<2;j++){float x=-19+20*j;L(x,-11,x+16,-2,glint,2);L(x,-2,x+16,-11,brick,2);}
                R(-21,-16,42,2.5f,Dye(0xbd7a36));
            }
            return;
        }

        var sea=Dye(0x217687);
        float height=24+level*6;
        R(-12,-height,22,height-15,deep);
        R(-10,-height+1,18,height-18,sea);
        for(int i=0;i<3;i++)R(-9+i*6,-height+4,4,6,glass);
        R(-14,-height-2,26,3,glint);R(-3,-height-14,2,12,edge);
        Q(trim,new(-1,-height-14),new(12,-height-11),new(-1,-height-8));
        for(int i=0;i<2;i++)
        {
            float x=(i-.5f)*width;
            Q(deep,new(x-width*.5f-3,-18),new(x,-32),new(x+width*.5f+3,-18));
            Q(sea,new(x-width*.5f,-19),new(x,-30),new(x+width*.5f,-19));
            R(x-6,-14,13,14,deep);R(x-5,-13,11,11,beam);
            for(int k=0;k<3;k++)R(x-5,-12+k*3,11,1,glint);
            R(x-3,-26,6,4,glass);
        }
        R(-width-2,-18,width*2+4,2.5f,edge);
        R(-width-2,-17,width*2+4,1.2f,glint);
        if(level>=2)
        {
            R(width,-40,3,41,beam);R(width-16,-41,23,3,edge);
            L(width,-29,width-12,-39,beam,2);
            R(width-14,-39,1,13,edge); R(width-16,-27,5,3,glint);
        }
    }

    private void RelitStreet(Town t)
    {
        // Retain the old square's stone thresholds and light its lamps again.
        for(int k=0;k<2;k++)
        {
            float x=k==0?-31:31;
            Local(t,new Vector2(x,14));
            R(-7,-3,15,6,Dye(0x615957));
            for(int j=0;j<3;j++)R(-6+5*j,-4,4,5,Dye(0xb4a58e));
            R(-3,-8,6,5,Dye(0xcead7a));R(-2,-7,4,2,Dye(0x786652));
            Lantern(t,new Vector2(x+4,14));
        }
    }
}
