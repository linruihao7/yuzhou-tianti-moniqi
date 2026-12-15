namespace Cosmos.Core;

public sealed partial class World
{
    // Sample only at real allocation boundaries. Weather is integrated over
    // the preceding interval, including the last 92 days of the old year.
    private bool InSeason(int patch,Influence kind,long at)=>_landEdits.Any(x=>x.Patch==patch &&
        x.Kind==kind && x.Start<=at && x.Until>at);
    private int LocalRain(int pair,int q,long at)
    {
        int p=pair*2;
        var dice=new SeedStream(unchecked((ulong)Seed ^ (0x9E3779B97F4A7C15UL*(ulong)(pair+1))));
        int phase=(int)(((long)Year-1+dice.Next(0,7))%9);
        int anomaly=phase switch{0 or 1=>27,2 or 3=>154,_=>100};
        var cells=Regions(p/12+1);
        int water=(int)Math.Round(50*(cells[p%12].Water+cells[p%12+1].Water));
        var earth=Landscape().Land;
        int warmth=(earth[p].Vigor+earth[p+1].Vigor)/2;
        int rain=Rainfall[q]*water*anomaly*(100+warmth)/2_000_000;
        long interval=(q==0?92:91)*DaySeconds,extra=0;
        foreach(var e in _landEdits)
        {
            if(e.Patch/2!=pair || e.Start>at)continue;
            if(e.Kind==Influence.Spring && e.Until>at)rain+=8;
            if(e.Kind==Influence.Marsh && e.Until>at)rain+=2;
            long duration=Math.Max(0,Math.Min(e.Until,at)-Math.Max(e.Start,at-interval));
            extra+=duration*(e.Kind switch{Influence.Rain=>24,Influence.Storm=>37,Influence.Dry=>-25,
                Influence.Warm=>-5,Influence.Frost=>-9,_=>0});
        }
        return Math.Max(0,rain+(int)(extra/interval));
    }
    private int RoutedRain(int pair,int q,long at)
    {
        // One upstream and one downstream connection per basin. A canal can
        // redirect at most half of upstream runoff. No chain copies the flow.
        int before=pair/6*6+(pair+5)%6,after=pair/6*6+(pair+1)%6;
        bool Channel(int x)=>InSeason(2*x,Influence.Channel,at)||InSeason(2*x+1,Influence.Channel,at);
        int own=LocalRain(pair,q,at);
        return own-(Channel(before)?own/2:0)+(Channel(pair)?LocalRain(after,q,at)/2:0);
    }
    private void CloseLand(YearReport report)
    {
        long begin=report.EndSeconds-YearSeconds;
        foreach(var e in _landEdits.Where(x=>x.Start>=begin && x.Start<report.EndSeconds))
        {
            foreach(var p in _places.Where(t=>t.Active && Patch(t.PlanetId,t.RegionId)==e.Patch))
            {
                var row=report.Rows.FirstOrDefault(r=>r.CivId==p.CivId && r.RegionId==p.RegionId);
                if(row==null)continue;
                var basin=Landscape().Waters[e.Patch/2];
                var land=Landscape().Land[e.Patch];
                string record=e.Kind switch{
                    Influence.Fish=>$"水系鱼群 {basin.Fish}",Influence.Woods=>$"苗圃 {land.Nursery}，幼林 {land.Young}",
                    Influence.Vein=>$"剩余矿量 {land.Ore}",_=>$"流域余水 {basin.Water}，收获 {row.Harvest}，需求 {row.Demand}"};
                PathNote(p,"年结",InfluenceInfo.Label(e.Kind)+"后 · "+record,0,e.Command);
            }
        }
        _landEdits.RemoveAll(x=>x.Until<=report.EndSeconds-92*DaySeconds);
    }
}
