namespace Cosmos.Core;

public sealed partial class World
{
    private long NextDisaster
    {
        get
        {
            long next=_weatherAt;
            if(Geological)return long.MaxValue;
            foreach(var front in _rainfall.Values)next=Math.Min(next,front.Until);
            foreach(var job in _shields.Values)if(!job.Ready)next=Math.Min(next,job.Finish);
            foreach(var c in _rescues.Values)
            {
                if(!c.Active)continue;
                if(c.StageEnd>0)next=Math.Min(next,c.StageEnd);
                if(c.InTransit>0 && c.StoppedAt==0)next=Math.Min(next,c.AidEnd);
            }
            return next;
        }
    }
    // Weather varies deterministically by watershed, year and terrain. No
    // random stream is consumed by inspecting the risk panel or the map.
    private int NoiseAt(int patch,int x,int y,int modulo)
    {
        unchecked
        {
            uint a=(uint)(Seed+patch*0x45d9f3b+x*1091+y*0xf621);
            a=(a^(a>>16))*0x7feb352dU;a=(a^(a>>15))*0x846ca68bU;
            return (int)((a^(a>>16))%(uint)modulo);
        }
    }

    public ClimateRisk RiskAt(int planet,int region)
    {
        if(!HasHazards || Geological || planet is <1 or >3 || (uint)region>=12)return default;
        var r=Resources(planet,region);
        var t=Climate(planet,region);
        int patch=r.PatchId;
        int wet=100*r.Water/Math.Max(1,r.WaterMax),wood=100*r.Forest/Math.Max(1,r.ForestMax);
        int rain=HasPaths?WeatherPower(planet,region):LocalRain(planet,region);
        bool low=planet==2 && region==0 && Scene==StoryMap.Floodplain;
        bool pine=planet==2 && region==0 && Scene==StoryMap.Forest;
        int bank=low?0:pine?24:NoiseAt(patch,2,7,23)+6;
        int weather=NoiseAt(patch/2,Year,102,19)-9;
        int day=Day-1;
        int storm=Math.Max(0,34-Math.Abs(day-312)*4/9);
        int heat=Math.Max(0,36-Math.Abs(day-180)*4/9);
        int pulse=Year%4 is 1 or 3?29:8;
        int temperature=(int)Math.Clamp(t.Temperature,-25,46);
        int flood=wet*46/100+Math.Min(9,r.Rain/5)+storm-bank+weather+rain+(low?pulse+Math.Min(28,storm):0);
        int fire=wood/3+(100-wet)/4+heat+temperature/3-weather-rain+
            (pine?pulse*heat/30-4:-(int)(Regions(planet)[region].Water*18));
        if(HasPaths)
        {
            int shield=WetlandProtection(planet,region);
            flood-=shield;fire-=shield;
            if(IsAffected(planet,region,Influence.Storm))fire+=43;
        }
        if(!t.Habitable)flood=fire=0;
        if(wood<14)fire=0;
        return new(Math.Clamp(flood,0,150),Math.Clamp(fire,0,150),r.Water,r.Forest,rain,bank);
    }

    // Local heights are continuous across each district. East is the low
    // embankment. A central drainage channel winds around a ridge.
    public int GroundHeight(int planet,int region,int x,int y)
    {
        int channel=7+((x/3+region)%5-2);
        int ridge=(x-10)*(x-10)+(y-4)*(y-4)<11?22:0;
        return (22-x)*2+Math.Abs(y-channel)*3+ridge+NoiseAt(Patch(planet,region),x,y,5);
    }
    private void AdvanceHazards()
    {
        foreach(var r in _rainfall.Values.Where(r=>r.Until<=Seconds).ToArray())_rainfall.Remove(r.Patch);
        foreach(var job in _shields.Values.Where(t=>!t.Ready && t.Finish<=Seconds).ToArray())
        {
            FreezeWork();
            _shields[job.Place]=job with{Ready=true};
            RescueNote(job.Place,0,"设防",job.Hands,job.Materials,job.Kind==Danger.Flood?"河堤合龙":"林间隔离带完成");
            InvalidateIndustry();
        }
        foreach(var c in _rescues.Values)
        {
            if(!c.Active)continue;
            if(c.InTransit>0 && c.StoppedAt==0 && c.AidEnd<=Seconds)ReceiveRelief(c);
            if(c.StageEnd>0 && c.StageEnd<=Seconds)ChangeRefuge(c);
        }
        if(_weatherAt>Seconds || Geological)return;
        long start=SocialEpoch+(Year-1)*YearSeconds;
        _weatherAt=Seconds-start>=360*DaySeconds?start+YearSeconds+12*DaySeconds:Seconds+12*DaySeconds;
        for(int k=0;k<_places.Count;k++)
        {
            var p=_places[k];
            if(!p.Active)continue;
            var c=CrisisAt(p.Id);
            var risk=RiskAt(p.PlanetId,p.RegionId);
            if(c is not {Active:true})
            {
                if(_lastHazardYear.TryGetValue(p.Id,out int year) && Year-year<2)continue;
                if(Math.Max(risk.Flood,risk.Fire)<85)continue;
                var kind=risk.Flood>=risk.Fire?Danger.Flood:Danger.Fire;
                bool guarded=Protection(p.Id) is {Ready:true} protection && protection.Kind==kind;
                // A built barrier can absorb an ordinary surge. Overtopping
                // is still possible during an unusually severe season.
                int strength=Math.Max(risk.Flood,risk.Fire);
                if(guarded && strength<96)continue;
                c=StartRescue(p,kind,guarded,strength);
            }
            if(c.Exposed)Spread(c,risk);
            if(c.Active)RunRecovery(c);
        }
    }

    private void Spread(Crisis c,ClimateRisk risk)
    {
        bool fire=c.Kind==Danger.Fire;
        int riskValue=fire?risk.Fire:risk.Flood;
        int age=(int)((Seconds-c.Start)/DaySeconds);
        c.Force=riskValue;
        if(c.Protected && !c.Breached && riskValue>=124)
        {
            c.Breached=true;
            _shields.Remove(c.Place);
            LogRescue(c,"防线失守",c.People,0,fire?"风干的树冠引燃隔离带内侧":"河水越过堤顶，老街需另择出路");
        }
        bool held=c.Protected && !c.Breached;
        int patch=Patch(c.Planet,c.Region);
        int h=Crisis.Rows,w=Crisis.Columns;
        byte[] old=c.Map;
        var next=new byte[old.Length];
        int cells=0;
        int downstream=Math.Max(0,Math.Min(70,(riskValue-54)*6/5));
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            int k=y*w+x;
            bool first=age==0 && (fire?x==0 && y is >=3 and <=7:x==w-1 && y is >=2 and <=12);
            bool live=old[k] is >0 and <4;
            bool adjacent=x>0 && old[k-1] is >0 and <4 || x<w-1 && old[k+1] is >0 and <4 ||
                y>0 && old[k-w] is >0 and <4 || y<h-1 && old[k+w] is >0 and <4;
            if(fire)
            {
                if(old[k]==4){next[k]=4;continue;}
                if(live)next[k]=old[k]==3 || riskValue<62?(byte)4:(byte)(old[k]+1);
                else if(first || adjacent && riskValue>=69 && age<160 &&
                    (!held || x<3) && NoiseAt(patch,x,y,100)<Math.Clamp(riskValue-4,40,98))
                    next[k]=1;
            }
            else
            {
                int level=downstream-GroundHeight(c.Planet,c.Region,x,y);
                if(held && x<20)level-=76;
                if(x<w-2 && old[k+2] is >0 and <4 && downstream>GroundHeight(c.Planet,c.Region,x+1,y))adjacent=true;
                if(first || (adjacent || live) && level>0 && age<165)
                    next[k]=(byte)Math.Clamp(1+level/15,1,3);
                else if(live && old[k]>1)next[k]=(byte)(old[k]-1);
            }
            if(next[k] is >0 and <4)cells++;
        }
        c.Cells=cells;c.Map=next;
        if(cells>c.Maximum)
        {
            c.Maximum=cells;
            int homes=(cells+5)/6;
            int harmRate=held?16:8;
            int harmed=Math.Min(c.People,Math.Max(1,(cells+harmRate-1)/harmRate));
            if(harmed>c.Injured)c.Injured=harmed;
            c.Homes=Math.Max(c.Homes,homes);
            var town=_places[c.Place-1];
            int loss=Math.Min(Math.Max(0,(homes+1)/2-c.LostStock),Math.Max(0,town.Stock-_received[c.Office,c.Region]));
            if(loss>0)
            {
                MoveGoods(c.Place,Goods.Grain,-loss,fire?"林火焚毁粮食":"洪水浸坏粮食");
                c.LostStock+=loss;
            }
        }
        if(fire)
        {
            int affected=next.Count(b=>b==4);
            c.Burned=Math.Max(c.Burned,Math.Min(risk.Wood,affected/9));
        }
        int mask=cells==0?0:(fire?(1<<0):(1<<1)) | (cells>=15?1<<4:0) | (cells>=36?1<<2:0);
        if(c.ClosedMask!=mask)
        {
            FreezeWork();
            c.ClosedMask=mask;InvalidateIndustry();
            CheckTradeRoads();CheckReliefRoads();
        }
        if(cells>0)
        {
            c.ClosedPeriods++;
            if(age%36==0)LogRescue(c,"灾情",c.Injured,cells,fire?"林缘火线扩展，按风向和植被蔓延":"沿低洼处入城，高地暂时安全");
        }
        else
        {
            c.Clear=Seconds;
            LogRescue(c,"消退",c.People,c.Homes,fire?"余火已熄，保留烧痕":"河水退去，检查旧街");
        }
    }
}
