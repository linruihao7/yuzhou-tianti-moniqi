using System;
using Godot;
using Cosmos.Core;

public partial class VistaVillage
{
    public (int Region, int Civ, int Age, int Lot)? HeritageAt(Vector2 world)
    {
        foreach(var t in _towns)
        {
            if (_time<t.FoundedAt) continue;
            for(int i=0;i<Math.Min(t.Homes,2);i++)
            {
                var saved=t.Building(i,_lastTick);
                if(!saved.Protected) continue;
                int age=saved.Age;
                var delta=(world-t.Point(Dwellings[i]))/t.Scale;
                if(Math.Abs(delta.X)<=18 && delta.Y>=-32 && delta.Y<=5)
                    return (t.Region,t.Civ,age,i);
            }
        }
        return null;
    }

    public string RenovationNote(int civ,int region)
    {
        var t=Home(civ,region);
        if (t==null) return "";
        var b=t.Building(-1,_lastTick);
        if(b.Rate<.5f) return "上年缺粮，街区建设放缓到四分之一";
        if(b.Rate<1) return "上年产粮没有盈余，施工速度为平时的七成";
        return "点建筑看等级和施工，点居民跟随";
    }

    private void Lot(Town t, int lot, Vector2 at, float size=1)
    {
        if (t.FoundedAt>=0 && lot>=0)
        {
            float progress = (_time-t.FoundedAt-lot*.39f)/1.65f;
            if (progress<1) { Construction(t,at,Math.Max(0,progress)); return; }
        }
        var b=t.Building(lot,_lastTick);
        if (b.Level==0)
        {
            if (b.Working) WorkSite(t,at,lot,b.Progress,size);
            return;
        }
        if(t.OpenDays(_lastTick)<140 && RetainCamp(t,at,lot))return;
        if(Blueprint(t,lot,b) is {} design)RouteBuilding(t,lot,at,size,b,design);
        else if(lot==-2 && t.Register is {Trade:not TownTrade.Mixed} specialty)
            TradeHouse(t,at,size,b,specialty.Trade);
        else if (b.Age < 4) AncientBuilding(t,b.Age,lot,at,size,b.Level,b.Family,b.Variant);
        else MetroBuilding(t,b.Age,lot,at,size,b.Level,b.Family,b.Variant);
        if (b.Working) Extension(t,at,lot,size,b);
        if (b.Protected)
        {
            // A bronze plaque is part of the old house, not an overlay or a button.
            Local(t,at+new Vector2(13,3),size);
            R(-1,-7,2,8,Dye(0x574538));
            R(-4,-9,8,6,Dye(0x433933)); R(-3,-8,6,4,Dye(0xe3ad57));
            R(-2,-7,4,1,Dye(0xffed9e)); R(-2,-5,3,1,Dye(0x986a36));
        }
    }

    private void Extension(Town t,Vector2 at,int lot,float size,BuildingState b)
    {
        // The occupied storeys remain visible while an annex or a new floor goes up.
        Local(t,at,size);
        float p=b.Progress, side=(b.Variant%2==0 ? 1 : -1);
        float x=side*(lot==-1?23:lot==-5?6:13);
        var beam=Dye(t.Age>=4?0x374966u:0x7c502fu);
        var gold=Dye(t.Age>=4?0xffbe42u:0xf3cd83u);
        R(x-8,-1,17,4,beam);R(x-7,-1,15,2,gold);
        for(int i=0;i<4;i++) R(x-7+i*4,-3-i%2,3,3,Dye(0xcc9362));
        if(p<.3f) return;
        float h=(lot==-1 ? (t.Age>=4 ? 73:45) : (t.Age>=4 ? 37:24))*Math.Min(1,.35f+(p-.3f)*1.5f);
        R(x-7,-h,2,h,beam); R(x+6,-h,2,h,beam);
        for(float f=0;f<h;f+=10)
        {
            L(x-6,-f,x+7,-Math.Min(h,f+10),gold,1.3f);
            R(x-8,-f,17,1.5f,beam);
        }
        R(x-9,-h,19,2,gold);
        if(p>=.73f)
        {
            L(x-8,-h,x,-h-7,beam,2);
            L(x,-h-7,x+8,-h,beam,2);
            R(x-8,-h-1,17,2,gold);
            if(!_quiet) Oval(x+3,-h-2,2,2,Tone(0xffe481,.65f+.25f*MathF.Sin(_time*5)));
        }
    }

    private void WorkSite(Town t,Vector2 at,int lot,float stage,float size)
    {
        if (t.Age < 4) { Construction(t,at,stage); return; }
        Local(t,at,size);
        float w = lot==-1 ? 27 : 15;
        float h = (lot==-1?75:37) * (.21f+.79f*stage);
        var steel=Dye(0x384450); var trim=Dye(0xfbb348);
        Oval(2,2,w+4,6,Dye(0x273343,.42f));
        R(-w,-h,w*2,h,Dye(0x829799,.9f));
        for (int i=0;i<=4;i++) R(-w+i*w*.5f-1,-h-3,2,h+4,steel);
        for(float y=0;y<h;y+=8)
        {
            R(-w-2,-y-2,w*2+4,2,steel); R(-w-2,-y-2,w*2+4,.7f,Dye(0xe8d1a6));
            L(-w,-y,w,-Math.Min(y+8,h),Dye(0xc4d7d9));
        }
        for(int i=0;i<6;i++) R(-w+i*5,-3,3,3,trim);
        if(lot!=-1) return;
        R(-w-4,-84,5,86,steel); R(-w-3,-84,2,84,trim);
        R(-w-12,-84,2*w+26,4,steel); R(-w-12,-84,2*w+26,2,trim);
        L(-w-9,-84,-w-2,-92,steel); L(-w-2,-92,w+12,-84,steel);
        float hook=5+MathF.Sin(_time*.9f)*17;
        float drop=-78+(73-h)*(.4f+.3f*MathF.Sin(_time*2.2f));
        L(hook,-82,hook,drop,steel); R(hook-5,drop,10,4,trim);
    }

    private void District(Town t)
    {
        if (_time<t.FoundedAt)
        {
            QueuePart(t,StreetPart.Foundation,Hall,.23f);
            QueuePart(t,StreetPart.Foundation,Depot,0);
            QueuePart(t,StreetPart.Foundation,Dwellings[0],.1f);
            return;
        }
        bool district=t.OpenDays(_lastTick)>=110;
        if (district && t.Age<4) QueuePart(t,StreetPart.RearWall,new(0,-77));
        for(int i=0;i<t.Homes;i++)
        {
            var p=Dwellings[i];
            float size = p.Y>60 ? .61f : p.Y>0 ? .73f : p.Y< -30 ? .96f : .87f;
            QueuePart(t,StreetPart.Building,p,size+(i%3)*.026f,i);
        }
        for(int i=0;i<Shops.Length;i++)
            if(ShopVisible(t,i))QueuePart(t,StreetPart.Building,Shops[i].Door,Shops[i].Size,12+i);
        if(t.Tech.Observatory && t.Tech.ObservatoryRegion==t.Region)
            QueuePart(t,StreetPart.Dome,Sky);
        else if(t.Tech.ProjectId==3 && t.Tech.Progress>0)
            QueuePart(t,StreetPart.Foundation,Sky,t.Tech.Progress/(float)Math.Max(1,t.Tech.Required));
        if(t.Tower.RegionId==t.Region && t.Tower.Status!="None")QueuePart(t,StreetPart.Antenna,new(132,-50));
        QueuePart(t,StreetPart.Building,Hall,t.Age<=3?1.12f:1,-1);
        QueuePart(t,StreetPart.Building,Depot,.86f,-2);
        QueuePart(t,StreetPart.Building,Mill,t.Age<=3?1:.86f,-3);
        if(district || t.Rebuilt)QueuePart(t,StreetPart.Street,new(0,-1));
        QueuePart(t,StreetPart.Building,LotAddress(t,-5),t.Age==0?1.25f:1,-5);
        QueuePart(t,StreetPart.Building,Market,.87f,-4);
        if(t.Tech.Workshop) QueuePart(t,StreetPart.Building,Shop,.89f,-6);
        else if(t.Tech.ProjectId==2 && t.Tech.Progress>0)
            QueuePart(t,StreetPart.Foundation,Shop,t.Tech.Progress/(float)Math.Max(1,t.Tech.Required));
        if(t.Age is >0 and <4)
        {
            QueuePart(t,StreetPart.Light,new(-52,12)); QueuePart(t,StreetPart.Light,new(54,10));
            QueuePart(t,StreetPart.Light,new(12,64)); QueuePart(t,StreetPart.Light,new(-97,-30));
        }
        if(district)QueuePart(t,StreetPart.Front,new(0,t.Age==3?96:88));
    }

    private void ForagingGround(Town t)
    {
        foreach(var site in Rows)
        {
            Local(t,site);
            for (int i=0;i<7;i++)
            {
                float x=(i%4)*12-18, y=(i/4)*8-7;
                Hedge(x,y,i);
                if (Season==3 || t.Climate.Harvest<=0) continue;
                for (int k=0;k<4;k++) R(x+k*3-6,y-5+Hash(i*8+k)%5,2,2,Dye(k%2==0?0xfad674u:0xff663fu));
            }
        }
    }

    private void CityGardens(Town t)
    {
        // The three original food sites survive as allotments and urban farms.
        for(int i=0;i<3;i++)
        {
            if(TradeYard(t,i))continue;
            var p = Rows[i]+(i==1 ? new Vector2(0,-12) : new Vector2(0,7));
            Local(t,p,.86f);
            R(-24,-9,48,17,Dye(0x32454a));
            R(-23,-8,46,13,Dye(0x87613c));
            bool dry=(t.Budget?.Harvest??t.Climate.Harvest)<=0;
            for(int j=0;j<4;j++)
            {
                R(-22,j*3-7,44,1.8f,Dye(dry||Season==3 ? 0xc39b6bu : Season==2 ? 0xefd069u : 0x93c841u));
                R(-17+j*10,-8,1,13,Dye(0x466964));
            }
            if(t.Age>=5)
            {
                var frame=Inlay(LocalPalette(t));
                for(int j=0;j<3;j++)
                {
                    float x=-23+j*15;
                    Q(Dye(LocalPalette(t).Road,.56f),new(x,4),new(x,-9),new(x+7,-16),new(x+15,-9),new(x+15,4));
                    R(x,-9,1,14,frame); L(x,-9,x+7,-16,frame); L(x+7,-16,x+15,-9,frame);
                    R(x,-9,15,1,frame);
                }
            }
        }
        DrawSetTransform(t.Center,0,t.Stretch);
        for(int i=-2;i<=2;i++)
        {
            Hedge(i*60+20,14,i+7);
            Hedge(i*58-15,-34,i+19);
        }
    }
}
