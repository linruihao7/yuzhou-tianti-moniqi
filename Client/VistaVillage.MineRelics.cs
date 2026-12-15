using Cosmos.Core;
using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

public partial class VistaVillage
{
    private readonly record struct OldMine(int Owner,float Worked);
    private readonly List<OldMine> _oldMines=[];
    private readonly List<VistaLand.Parcel> _scars=[];
    internal IReadOnlyList<VistaLand.Parcel> MineScars => _scars;
    private void RefreshScars()
    {
        _scars.Clear();
        if(_sites==null)return;
        foreach(var remnant in _oldMines)
            if(_sites[remnant.Owner,2] is {} site)_scars.Add(site);
    }
    private World? _historyWorld;
    private int _historyPlanet,_historyRuins=-1;
    private readonly Dictionary<int,long> _firstLots=[];

    // Recover original reservation order from the annual census, including
    // after a reload that never visited the abandoned settlement. This only
    // protects old addresses. No job, road or industry entry is reactivated.
    private int[] IncludeHistoricMines(int[] occupied)
    {
        _oldMines.Clear();
        var world=_earth!;
        if(!world.Ecological || world.Ruins.Count==0)
        {
            _historyWorld=null;
            return occupied;
        }
        if(_historyWorld!=world || _historyPlanet!=_planet || _historyRuins!=world.Ruins.Count)
        {
            _historyWorld=world;_historyPlanet=_planet;_historyRuins=world.Ruins.Count;
            _firstLots.Clear();
            foreach(var ruin in world.Ruins)
            {
                if(ruin.PlanetId!=_planet)continue;
                var land=world.Resources(_planet,ruin.RegionId);
                if(land.Ore<land.OreMax)_firstLots[Key(ruin.CivId,ruin.RegionId)]=long.MaxValue;
            }
            if(_firstLots.Count!=0)
            {
                int missing=_firstLots.Count;
                foreach(var report in world.Reports)
                {
                    foreach(var row in report.Rows)
                    {
                        if(row.PlanetId!=_planet || row.Population<=0)continue;
                        int key=Key(row.CivId,row.RegionId);
                        if(!_firstLots.TryGetValue(key,out long first) || first!=long.MaxValue)continue;
                        _firstLots[key]=report.EndSeconds-World.YearSeconds;
                        missing--;
                    }
                    if(missing==0)break;
                }
            }
        }
        if(_firstLots.Count==0)return occupied;
        var dates=new Dictionary<int,long>(_firstLots);
        foreach(var town in _towns)dates.TryAdd(Key(town.Civ,town.Region),town.Buildings.Founded);
        foreach(int key in _firstLots.Keys)
        {
            if(Array.IndexOf(occupied,key)>=0)continue;
            var land=world.Resources(_planet,key%12);
            if(land.Ore<land.OreMax)_oldMines.Add(new(key,1-land.Ore/(float)land.OreMax));
        }
        return dates.OrderBy(p=>p.Value).ThenBy(p=>p.Key%12).ThenBy(p=>p.Key).Select(p=>p.Key).ToArray();
    }

    private void PaintOldMines(Transform2D transform,Rect2 bounds)
    {
        if(_sites==null)return;
        foreach(var mine in _oldMines)
        {
            if(_sites[mine.Owner,2] is not {} lot || !bounds.HasPoint(transform*lot.Center))continue;
            DrawSetTransform(lot.Center,0,Vector2.One*lot.Scale);
            RetiredMine(lot,Hash(mine.Owner+_earth!.Seed),mine.Worked,0);
        }
    }

    // A spent seam leaves a boarded portal, broken railway, settling pond and
    // loading apron. Stored ore is still cleared by the original freight lane.
    private void RetiredMine(VistaLand.Parcel plot,int seed,float worked,int stock)
    {
        var shadow=Dye(0x302f31,.42f);
        var rust=Dye(0x925532);
        var sun=Dye(0xdeaa65);
        var grey=Dye(0x626368);
        var rim=Dye(0xb19a71);
        if(plot.Adit is {} foot)MineApproach(foot,3,1,seed,false,0,grey,grey,rust,1);
        int count=3+(int)(3*worked);
        for(int i=0;i<count;i++)
        {
            float x=-15+i*2.1f,y=-4+i*1.35f;
            float w=40-i*5,h=20-i*2.6f;
            var slope=grey.Darkened(i*.11f);
            Q(slope,new(x-w,y),new(x-w*.65f,y-h),new(x+w*.54f,y-h),
                new(x+w,y-h*.18f),new(x+w*.7f,y+h*.78f),new(x-w*.42f,y+h));
            Q(rim.Darkened(i*.13f),new(x-w+3,y+1),new(x-w*.52f,y-h+4),new(x+w*.5f,y-h+4),
                new(x+w-3,y-h*.18f+2),new(x+w*.65f,y+h*.68f),new(x-w*.4f,y+h-2));
            L(x-w,y,x-w*.65f,y-h,rim.Lightened(.24f),1.3f);
            L(x-w*.65f,y-h,x+w*.54f,y-h,rim.Lightened(.17f),1.3f);
        }
        Oval(-7,3,12,5,Dye(0x263842));
        Oval(-7,4,10,3.5f,Dye(0x357673));
        L(-13,3,-7,3,Dye(0x7cc2a5));
        L(-5,5,-1,5,Dye(0x93bb9a));
        // The headframe folds back over the upper bench. Its two footings
        // remain behind the frontage road, leaving a clear turning head.
        for(int i=0;i<2;i++)
        {
            float x=4+i*9;
            L(x,-11,x+19,-32,shadow,5);
            L(x-1,-12,x+18,-33,rust,3);
            L(x-1,-13,x+18,-34,sun);
        }
        for(int i=0;i<4;i++)
        {
            float x=4+i*4.5f,y=-13-i*5;
            L(x,y,x+9,y,rust,2);
            L(x,y,x+13.5f,y-5,rust,1.3f);
        }
        RuralWheel(26,-33,5,0,5,rust,rim);
        // Lift the freight end of the line when the pit closes. The public
        // road is still used by the town and by the last ore collection.
        bool Road(Vector2 at)
        {
            var position=plot.LocalPoint(at);
            foreach(var branch in _links)
            {
                var path=branch.Approach;
                for(int j=1;j<path.Length;j++)
                    if(SegmentDistance(position,path[j-1],path[j])<81)return true;
            }
            return false;
        }
        for(int i=0;i<9;i++)
        {
            if(i==3)continue;
            float x=-48+i*7,y=13+i*.74f;
            if(Road(new(x,y+4)))continue;
            L(x,y,x-(i==7?6:2),y+9,shadow,3.7f);
            L(x,y,x-(i==7?6:2),y+9,Dye(0x634333),2.7f);
        }
        for(int rail=0;rail<2;rail++)
        {
            float y=14+rail*5;
            if(!Road(new(-42,y+1)))L(-51,y,-32,y+2,rust,2);
            if(!Road(new(-16,y+4)))L(-22,y+3,-7,y+4.5f,rust,2);
            if(!Road(new(0,y+5)))L(-7,y+4.5f,6,y+6,rust,2);
        }
        for(int i=0;i<23;i++)
        {
            int h=Hash(seed+i*751);
            float x=h%92-45,y=i%3==0?-19+(h>>9)%5:14+(h>>9)%8;
            if(x>3 && y>0)continue;
            R(x,y,2+h%5,1,Dye(0x514b3e));
            L(x,y,x-2,y-2-h%4,Dye(0x56773d),1.6f);
            L(x,y,x+2,y-3,Dye(0x9ca749),1.6f);
        }
        for(int i=0;i<Math.Min(6,stock);i++)
            RuralBoulder(41+(i%3)*7,13-(i/3)*6,6,grey,sun);
    }
}
