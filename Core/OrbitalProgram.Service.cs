namespace Cosmos.Core;

public sealed partial class World
{
    // Keep each decision until its fishing year is closed. Rebuilding a
    // seasonal forecast must neither undo spring fishing nor replay a catch.
    private sealed record WeatherBooking(long Start,int Office,int Region,int Town,int Boats,bool Repair=false)
    {
        public long AtSea=>Repair?long.MaxValue:Start+20*DaySeconds;
    }
    private static long DecisionDue(WeatherMission m)=>m.Observed+3*DaySeconds/2;
    private int OffshoreRisk(int region,int season,int fishingYear)
    {
        int patch=Patch(2,region);
        int exposure=(int)Math.Round(Regions(2)[region].Water*22);
        int wind=NoiseAt(patch/2,fishingYear,203+season,43);
        int squall=IsAffected(2,region,Influence.Storm)?30:WeatherPower(2,region)/2;
        return Math.Clamp(exposure+wind+(season switch
        {
            1=>24+squall,2=>8+squall,_=>14+squall
        }),0,100);
    }

    private void AdvanceWeatherService(WeatherMission m)
    {
        if(Seconds>=m.ServiceEnd)
        {
            m.RetiredAt=Seconds;m.NextAction=long.MaxValue;
            WeatherNote(m,"在轨退役","八年设计寿命已满，停用载荷，保留在轨遗迹和地面档案。");
            if(HasSurvey)RequestSalvage();
            return;
        }
        var p=ResolvePort(m.Order.Source)!;
        if(m.Observed==0||m.Decision>=m.Observed)
        {
            if(!m.Powered||!OrbitalMotion.Covers(Seconds,m.Orbit))
            {
                m.NextAction=Math.Min(m.ServiceEnd,OrbitalMotion.NextPass(Seconds,m.Orbit));
                WeatherNote(m,"等待过境","供电或渔区覆盖不足，本圈未采集。");
                return;
            }
            m.Samples++;
            m.Observed=Seconds;
            if(m.FirstObserved==0)m.FirstObserved=Seconds;
            m.Sent=m.Received=m.Decoded=m.ArrivalDue=m.Decision=0;
            m.HeldBoats=0;m.Sheltered=false;
            m.Expires=Seconds+2*DaySeconds;
            m.SeasonBooked=Season switch{0=>1,1=>2,_=>0};
            long start=SocialEpoch+(Year-1)*YearSeconds;
            m.FishingSeason=start+(m.SeasonBooked==0?YearSeconds:m.SeasonBooked*91*DaySeconds);
            m.SeaState=OffshoreRisk(p.RegionId,m.SeasonBooked,Year+(m.SeasonBooked==0?1:0));
            m.NextAction=Seconds+DaySeconds/2;
            WeatherNote(m,"过境采集",$"太阳翼供电，观测海况风险 {m.SeaState}/100，等待下传。");
        }
        else if(Seconds==DecisionDue(m))
            BookWeatherVoyage(m,p);
        else if(m.Sent==0)
        {
            if(!WeatherLink||!m.Powered||!OrbitalMotion.Covers(Seconds,m.Orbit)||!GroundStationReady(p))
            {
                m.NextAction=DecisionDue(m);
                WeatherNote(m,"下传中断",!WeatherLink?"链路关闭，观测保留在星上。":"覆盖或供电不足，渔港未收到新报告。");
            }
            else
            {
                // Lock the travel time once, at send, using the actual slant
                // range to the ground station in the port-relative frame.
                double range=(OrbitalMotion.Position(Seconds,m.Orbit)-new OrbitalVector(0,1,0)).Length;
                m.Sent=Seconds;m.Transmissions++;
                m.NextAction=m.ArrivalDue=Seconds+(long)Math.Ceiling(range*1.4*DaySeconds);
                WeatherNote(m,"正在下传","已发送海况，地面站尚未收到。");
            }
        }
        else if(m.Received==0)
        {
            if(Seconds>=m.Expires||!WeatherLink||!GroundStationReady(p))
            {
                m.NextAction=DecisionDue(m);
                WeatherNote(m,"未收到报告","收信时链路中断、地面站停用或报告过期，保留上次海况。");
            }
            else
            {
                m.Received=Seconds;
                if(m.FirstReceived==0)m.FirstReceived=Seconds;
                m.NextAction=Seconds+DaySeconds/4;
                WeatherNote(m,"地面站收信","地面站收到报告，正在解译海况。");
            }
        }
        else
        {
            m.Decoded=Seconds;
            if(Seconds<m.Expires){m.KnownSea=m.SeaState;m.KnownAt=m.Observed;}
            m.NextAction=DecisionDue(m);
            WeatherNote(m,"预报送港",$"渔港解译本次海况，风险 {m.KnownSea}/100，等待船队排班。");
        }
        m.NextAction=Math.Min(m.NextAction,m.ServiceEnd);
    }

    private void BookWeatherVoyage(WeatherMission m,FrontierPlace p)
    {
        m.Decision=Seconds;
        if(m.FirstDecision==0)m.FirstDecision=Seconds;
        bool current=m.KnownAt==m.Observed&&m.Decoded>0&&Seconds<m.Expires;
        bool operable=p.Active&&p.CivId==m.Order.BuilderCiv&&p.Population>=100&&
            !Geological&&CrisisAt(p.Id) is not {Active:true}&&p.Stock>=Math.Max(2,p.Population/100);
        m.Sheltered=current&&m.KnownSea>=45&&operable;
        m.HeldBoats=m.Sheltered?Math.Min(2,(p.Population+499)/500):0;
        if(p.Active&&p.CivId==m.Order.BuilderCiv&&!Geological)
        {
            if(m.HeldBoats>0)FreezeWork();
            var booking=new WeatherBooking(m.FishingSeason,p.CivId,p.RegionId,p.Id,m.HeldBoats);
            _weatherBookings.Add(booking);
            m.NextFishing=Math.Min(m.NextFishing,booking.AtSea);
            _seasons=null;InvalidateIndustry();
        }
        string note=!operable?"渔港停用、避灾或口粮不足，按当地生存安排作业。":
            !current?"未收到有效预警，沿用原出航计划。":
            m.Sheltered?$"收到大风预警，下个渔季 {m.HeldBoats} 艘船留港避风。":"海况允许，渔船按原计划出航。";
        WeatherNote(m,m.Sheltered?"留港避风":"维持原安排",note);
        // One survey per fishing season, with no winter sailing. The next
        // operating window is the first covered pass in the planning period.
        long planFrom=m.FishingSeason+(m.SeasonBooked==2?91:0)*DaySeconds;
        m.NextAction=OrbitalMotion.NextPass(Math.Max(Seconds,planFrom),m.Orbit);
    }

    private void ResolveWeatherFishing(WeatherMission m)
    {
        var trip=_weatherBookings.Single(b=>b.AtSea==Seconds);
        m.NextFishing=_weatherBookings.Where(b=>b.AtSea>Seconds).Select(b=>b.AtSea).DefaultIfEmpty(long.MaxValue).Min();
        if(Geological||TradePlace(trip.Town) is not {Active:true} town||town.CivId!=trip.Office)return;
        // A berth can be shared. Charge only this office's boats that actually
        // caught fish under the existing shared stock and recruitment limits.
        var hauls=Seasons().BoatHauls;
        int sailed=hauls==null?0:hauls[trip.Region*(hauls.GetLength(0)/2)+trip.Office,Season];
        int sea=OffshoreRisk(trip.Region,Season,Year);
        m.LastFishing=Seconds;m.LastSailed=sailed;m.LastRisk=sea;
        int damaged=sea<60?0:Math.Min(sailed,1+(sea-60)/20);
        if(damaged==0)
        {
            WeatherNote(m,m.Status,sailed==0?"本季没有渔船在外海作业。":$"本季 {sailed} 艘渔船完成捕捞，无需大修。");
            return;
        }
        FreezeWork();
        int parts=Math.Min(damaged,Inventory(town.Id)?.Available??0);
        if(parts>0)
        {
            TakeSupplies(town.CivId,town.Id,parts,"风浪受损渔船修理",Seconds);
            PublishCapital(town.CivId);
        }
        // Winter is already closed. Count only displaced fishing seasons.
        // Missing parts require a second season for manual repairs.
        long following=NextFishingSeason(trip.Start);
        _weatherBookings.Add(trip with{Start=following,Boats=damaged,Repair=true});
        if(parts<damaged)
            _weatherBookings.Add(trip with{Start=NextFishingSeason(following),Boats=damaged-parts,Repair=true});
        m.DamagedBoats+=damaged;m.RepairCost+=parts;m.RepairSeasons+=2*damaged-parts;
        _seasons=null;InvalidateIndustry();
        WeatherNote(m,m.Status,$"海况风险 {sea}/100，{sailed} 艘出海、{damaged} 艘受损。领用 {parts} 份修船材料，下季停航检修。");
    }
    private long NextFishingSeason(long start)=>start+(SeasonAt(start)==2?183:91)*DaySeconds;
}
