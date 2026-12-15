namespace Cosmos.Core;

public sealed partial class World
{
    private void KeepSchedule(Works works)
    {
        int key=DistrictKey(works.Place.CivId,works.Place.RegionId);
        _currentWork[key]=works;
        _workAt=works.Start;_workCommand=NextCommandId;
        _visibleAt=-1;
    }

    private void StoreYear()
    {
        _industry.Clear();_cuts.Clear();
        foreach(var s in Settlements)
        {
            int key=DistrictKey(s.CivId,s.RegionId);
            if(_currentWork.TryGetValue(key,out var works))_industry[key]=works.Close();
        }
        InvalidateIndustry();
    }

    public SiteWork? Industry(int civ,int region,int kind)
    {
        if((uint)civ>=Civilizations.Count || (uint)region>=12 || (uint)kind>=9 || Geological)return null;
        int key=DistrictKey(civ,region);
        long start=SocialEpoch+(Year-1)*YearSeconds;
        if(_workAt!=start || _workCommand!=NextCommandId)
        {
            InvalidateIndustry();Forecast();
        }
        if(_visibleAt!=Seconds){_visibleWork.Clear();_visibleAt=Seconds;}
        int id=key*9+kind;
        if(_visibleWork.TryGetValue(id,out var cached))return cached;
        if(!_currentWork.TryGetValue(key,out var plan)||plan.Sites[kind] is not {} yard || Seconds<yard.Open)return null;
        return _visibleWork[id]=InspectYard(plan,yard,id);
    }
    internal WorkStage IndustrialStage(int civ,int region,int kind)=>
        _currentWork[DistrictKey(civ,region)].Sites[kind]!.Stage(Seconds);

    // The public field network is a projection for one annual forecast.
    // Existing loads may still arrive after a seam or forest runs out.
    internal LocalSupply ProjectedMaterials(Settlement place)
    {
        if(_workAt!=SocialEpoch+(Year-1)*YearSeconds || _workCommand!=NextCommandId)Forecast();
        if(!_currentWork.TryGetValue(DistrictKey(place.CivId,place.RegionId),out var works) ||
            works.Place.PlanetId!=place.PlanetId)return default;
        return new(works.Received(0),works.Received(2));
    }

    private SiteWork InspectYard(Works plan,Yard yard,int id)
    {
        var b=yard.Move(Seconds);
        var s=yard.Stage(Seconds);
        int k=yard.Kind;
        bool exhausted=b.Made>=yard.ExtractionLimit;
        bool enabled=s.Level>0 && yard.Enabled && b.Stock<yard.Limit && !exhausted;
        bool driving=s.Level>0 && !b.Closed && yard.Trips>0 && b.Leg>=.30;
        var staff=new ShiftWorker[yard.Hands];
        for(int i=0;i<staff.Length;i++)
        {
            var post=yard.Staff[i];
            bool driver=post.Wheel && s.Level>0;
            int worked=yard.Days(post,b,Seconds);
            string job=driver?"司机":s.Building && (s.Level==0||i==staff.Length-1)?"施工员":post.Handler?k==2?"装矿工":k==4?"理货工":"运粮工":Trades[k];
            int contribution=driver?b.Delivered:worked;
            staff[i]=new(post.Id,PersonAtWork(post.Id)?.Name??WorkerName(post.Id,Seed),job,worked,contribution,driver,post.Sick)
                {CareerDays=post.Person.Service+worked,Skill=post.Skill};
        }
        string reason=b.Closed?"道路封闭，货物原地等候":b.Stock>=yard.Limit?"场区满仓，等待发车":yard.Reason;
        if(Ecological && s.Level>0)
        {
            if(b.Stock>=yard.Limit)reason=b.Closed?"道路封闭，场内已满，停工等车":"场内已满，停工等车";
            else if(exhausted)
            {
                reason=yard.Shared?"本场共用配额已用尽":k==0?"没有可采林木":"矿脉已采尽";
                reason+=b.Closed?"，道路封闭":b.Stock+b.Load>0?"，正在清运":k==0?"，等待新林成熟":"，保留旧矿址";
            }
            else if(b.Closed && enabled)reason="道路封闭，仍可生产到满仓";
        }
        int patients=Math.Max(0,plan.Patients+Math.Max(1,plan.Place.Population/100)-
            (plan.Sites[6]?.Move(Seconds).Delivered??0)-(plan.Emergency?(plan.Sites[3]?.Move(Seconds).Delivered??0):0));
        if(StormClosed(plan.Place.CivId,plan.Place.RegionId,k))reason=RoadClosed(plan.Place.CivId,plan.Place.RegionId,k)?
            "灾情阻断，另有手动封路":"灾情阻断，等待通行";
        string effect=k switch
        {
            0 or 2=>$"年末预计入库 {plan.Received(k)} 份{Units[k]}",
            1=>$"预计收粮 {plan.Food} 份 · 需 {(plan.Place.Population+9)/10} 份",
            3=>plan.Emergency?$"已派送 {b.Delivered} 份救援物资":$"救援队待命 · 已补给 {b.Delivered} 份",
            4=>$"已转运 {b.Delivered} 份 · 上年 {yard.Initial.Received} 份",
            5=>$"已送出 {b.Delivered} 份 · 上年 {yard.Initial.Received} 份",
            6=>$"已巡诊 {b.Delivered} 人次 · 待诊 {patients}",
            7=>$"送回样本 {b.Delivered} 份",
            _=>$"已接送 {b.Delivered} 名旅客 · 支援 {plan.IncomingSupport} 岗"
        };
        if(s.Level==0)effect=$"建设班组 · 标准工期 {yard.Duration} 天";
        return new(k,staff,yard.Need,b.Stock,b.Load,b.Delivered,b.Made,Units[k],effect,reason,b.Closed,
            driving,b.Returning,b.Position,b.Trips,plan.Power,plan.Draw,patients,plan.Price)
        {
            IncomingSupport=plan.IncomingSupport,
            Runs=yard.Trips,Enabled=enabled,OpeningStock=yard.Initial.Stock,OpeningLoad=yard.Initial.Load,
            Capacity=yard.Limit,LastDelivered=yard.Initial.Received,LastProduced=yard.Initial.Made,
            Quota=Math.Max(b.Made,Math.Min(yard.Quota,yard.ExtractionLimit)),
            PeakStock=b.PeakStock,FullSeconds=b.FullSeconds,BatchNumber=b.BatchNumber,
            LastPeakStock=yard.Initial.PeakStock,LastFullSeconds=yard.Initial.FullSeconds
        };
    }

    // Opening balances and command cuts are immutable. Reading the UI never
    // creates one, and each save is verified by replaying the orders.
    private object IndustrySnapshot()=>Ecological?new { Work=WorkSnapshot(), Ecology=EcologySnapshot() }:WorkSnapshot();
    private object WorkSnapshot()=>new
    {
        Districts=_industry.OrderBy(p=>p.Key).Select(p=>new { Site=p.Key,Opening=p.Value }).ToArray(),
        Shifts=_cuts.OrderBy(p=>p.Key).Select(p=>new { Yard=p.Key,Cut=p.Value }).ToArray()
    };
    private void WriteIndustry(BinaryWriter writer)
    {
        writer.Write(_cuts.Count);
        foreach(var (key,cut) in _cuts.OrderBy(p=>p.Key))
        {
            var b=cut.Completed;
            writer.Write(key);writer.Write(cut.At);writer.Write(b.Stock);writer.Write(b.Load);
            writer.Write(b.Made);writer.Write(b.Delivered);writer.Write(b.Trips);writer.Write(b.Leg);
            writer.Write(b.Closed);writer.Write(b.ProductionSeconds);writer.Write(b.DriverSeconds);
            if(Ecological){writer.Write(b.PeakStock);writer.Write(b.FullSeconds);writer.Write(b.BatchNumber);}
        }
        writer.Write(_industry.Count);
        foreach(var (key,state) in _industry.OrderBy(p=>p.Key))
        {
            writer.Write(key);writer.Write(state.Founded);writer.Write(state.Patients);
            writer.Write(state.Price);writer.Write(state.Support);
            foreach(var c in state.Yards)
            {
                writer.Write(c.Stock);writer.Write(c.Load);writer.Write(c.Leg);
                writer.Write(c.Received);writer.Write(c.Made);writer.Write(c.Delay);
                if(Ecological){writer.Write(c.PeakStock);writer.Write(c.FullSeconds);}
                writer.Write(c.Roster?.Length??0);
                if(c.Roster!=null)foreach(var p in c.Roster){writer.Write(p.Id);writer.Write(p.Service);}
            }
        }
        if(Ecological)WriteEcology(writer);
    }
}
