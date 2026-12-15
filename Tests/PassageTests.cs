using Cosmos.Core;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static void ProveFlights(World w)
    {
        int index=1;
        foreach(var f in w.Fleet)
        {
            Equal(index++,f.Id,"航次连续");
            Check(w.ResolvePort(f.From)!=null,"发射地点");
            Check(f.OnBoard>=0 && f.Food>=0 && f.Parts>=0 && f.Deliveries is 0 or 1,"船上余额");
            Check(f.DeliveredPeople+f.OnBoard==f.Passengers &&
                f.DeliveredFood+f.Food+f.SpentFood+f.LostFood==f.LoadedFood &&
                f.DeliveredParts+f.Parts+f.BuiltParts+f.UsedParts+f.SurveyParts+f.StationParts==f.LoadedParts,"航次收支");
            if(f.Stage==FlightStage.Received)
                Check(f.Deliveries==1 && f.OnBoard==0 && f.Food==0 && f.Parts==0 && w.ResolvePort(f.To)!=null,"仅入库一次");
            if(f.Departed==0)continue;
            var rows=w.Sector(f.From.System).GoodsBook.Where(e=>e.At==f.Departed && e.Reason.StartsWith(f.CallSign,StringComparison.Ordinal)).ToList();
            Equal(f.LoadedFood,-rows.Where(e=>e.Item==Goods.Grain).Sum(e=>e.Delta),"起飞扣粮");
            Equal(f.LoadedParts,-rows.Where(e=>e.Item!=Goods.Grain).Sum(e=>e.Delta),"起飞扣装船材料");
            if(f.Deliveries==1)
            {
                var unload=w.Sector(f.To.System).GoodsBook.Where(e=>e.At==f.End && e.Reason.StartsWith(f.CallSign,StringComparison.Ordinal));
                Equal(f.DeliveredFood,unload.Where(e=>e.Item==Goods.Grain).Sum(e=>e.Delta),"目的地签收口粮");
                Equal(f.DeliveredParts,unload.Where(e=>e.Item==Goods.Boards).Sum(e=>e.Delta),"目的地签收材料");
            }
        }
        foreach(var local in w.Sectors)
        {
            Check(local.Seconds==w.Seconds,"星际时钟一致");
            ProveStores(local);
        }
    }

    private static string DistinctOffices()
    {
        var w=Story(StoryMap.Passage).Create(false);
        w.RunTo(575*Day);
        var destination=w.Colony!.Port;
        var a=w.Place(0,0)!;var b=w.ResolvePort(destination)!;
        Check(a.RegionId==b.RegionId && a.PlanetId==2 && b.PlanetId==3 && a.Id!=b.Id &&
            a.CivId!=b.CivId && w.Authority(a.CivId)==w.Authority(b.CivId),"同文明不同星球分开登记");
        Check(w.ResolvePort(destination with{Planet=2})==null && w.ResolvePort(destination with{System=1})==null &&
            w.ResolvePort(destination with{Town=1})==null,"完整地址拒绝串线");
        var first=w.Industry(a.CivId,0,1)!;var second=w.Industry(b.CivId,0,1)!;
        Check(first.Load>0 && second.Load>0 && first.Moving && second.Moving,"同秒有两辆货车装货");
        Check(!first.Workers.Select(p=>p.Id).Intersect(second.Workers.Select(p=>p.Id)).Any(),"司机与工号独立");
        var before=w.Digest();
        var preview=w.PreviewRoad(b.CivId,0,1,true)!;
        Check(before==w.Digest() && w.Confirm(preview) && !w.Confirm(preview),"同一车道只关一次");
        Check(!w.Industry(a.CivId,0,1)!.Closed && w.Industry(b.CivId,0,1)!.Closed,"道路各自封停");
        int count=w.Inventory(a.Id)!.Grain;
        Check(w.Confirm(w.PreviewAid(b.CivId,0,7)),"只向新城送粮");
        Equal(count,w.Inventory(a.Id)!.Grain,"母城库存原样");
        Equal(b.Stock+7,w.Inventory(b.Id)!.Grain,"补粮到对应地块");
        w.Step(62*Day);
        Check(w.Industry(a.CivId,0,1)!.Delivered>first.Delivered && w.Industry(b.CivId,0,1)!.Delivered==second.Delivered,"封锁时只影响本地交付");
        Check(Timeline.Copy(w).Digest()==w.Digest(),"同名地块路况重演");
        ProveFlights(w);
        return $"第 575 天两处 0 号农庄装载 {first.Load} 和 {second.Load}，司机 {first.Workers[0].Id} 和 {second.Workers[0].Id}。封路、赠粮各自独立。";
    }
    private static string LaunchRecord()
    {
        var story=Story(StoryMap.Passage);
        var w=story.Create(false);var late=story.Create(false);
        var ship=w.Mission(1)!;
        Check(ship.Stage==FlightStage.Building && ship.PortParts==8 && w.GroundSupport(1)==6 && w.Capital(0)==192,"立项占人占料");
        w.RunTo(32*Day);
        Check(w.Spaceport!.Available(w.Seconds) && ship.Due==52*Day && ship.GroundCrew==4,"天体位置决定发射时刻");
        w.RunTo(ship.Due-1);late.RunTo(w.Seconds);
        int people=w.Places[0].Population,food=w.Places[0].Stock,materials=w.Capital(0);
        Check(late.SetRoadClosed(0,0,4,true),"暂停装运");
        int beforeLate=late.Capital(0);
        w.Step(1);late.Step(1);
        Check(late.Mission(1) is {Departed:0,Missed:1,Stage:FlightStage.Window} && late.Places[0].Population==people &&
            late.Places[0].Stock==food && late.Capital(0)==beforeLate,"错过窗口无扣账");
        Check(w.PopulationAcrossStars==2000 && w.InFlightPopulation==160 && w.Places[0].Population==people-160 &&
            w.Places[0].Stock==food-39 && w.Capital(0)==materials-25 && ship.Stage==FlightStage.Ascent,"发射实际扣账");
        w.Step(25*60);Equal(FlightStage.Orbit,ship.Stage,"进入轨道");
        w.Step(6*3600);
        Check(ship.Stage==FlightStage.Docked && w.InOrbitSupplies(2)==2 && w.GroundSupport(1)==0,"交会并移交维护物资");
        w.RunTo(235*Day);
        Check(ship.ProbeAt>0 && ship.SurveyParts==1 && ship.LocalYield>0 && ship.SpentFood==8,"探测任务与在途口粮");
        w.RunTo(Year);
        Check(w.OrbitHistory.Any(o=>o.Kind=="OnStation") && w.InOrbitSupplies(2)==0,"在轨库存参与维护");
        Check(late.SetRoadClosed(0,0,4,false),"复通道路");
        long launch=late.Mission(1)!.Due;
        Check(launch>Year,"错过窗口需要等待");
        late.RunTo(launch);
        Equal(launch,late.Mission(1)!.Departed,"下个窗口出发");
        ProveFlights(w);ProveFlights(late);
        return "六人建场，四人调度，160 人携粮升空。近轨交会移交两份空间站维护材料。错过窗口只在下一次发射时扣款。";
    }
    private static string ColonyLedger()
    {
        var s=Story(StoryMap.Passage);var a=s.Create(false);var b=s.Create(true);
        a.RunTo(320*Day);
        Check(a.InFlightPopulation==0 && a.LandingPopulation==160 && a.Colony==null &&
            a.Settlements.All(t=>t.PlanetId!=3) && a.PopulationAcrossStars==2000,"着陆营地不提前收割");
        a.RunTo(Year);var f=a.Mission(1)!;
        var city=a.ResolvePort(a.Colony!.Port)!;
        Check(f.DeliveredPeople==160 && city.Population==160 && city.Stock==27 && a.Inventory(city.Id)!.Boards==10,"第一批居民和库存");
        Check(a.Reports[0].Rows.All(r=>r.PlanetId!=3) && a.Life(3).Stage==LifeStage.Settled && city.ParentId==1,"次年生产且保留原址");
        a.RunTo(10*Year);b.RunTo(10*Year);
        int recent=a.ResolvePort(a.Colony.Port)!.Population,fewer=b.ResolvePort(b.Colony!.Port)!.Population;
        Check(a.Colony.Supplies>=4 && b.Colony.Supplies==0 && recent>fewer && b.Colony.Independent &&
            !a.Colony.Independent && b.Authority(city.CivId)==city.CivId,"断供导致缺粮和自治");
        Check(a.Reports[5].Rows.Single(r=>r.CivId==city.CivId).Shortage==0 &&
            b.Reports[5].Rows.Single(r=>r.CivId==city.CivId).Shortage>0,"当地年结兑现短缺");
        Check(b.Confirm(b.PreviewPort(PortControl.Freight,true)!),"重新开航");
        b.RunTo(14*Year);
        Check(b.Colony.Supplies>0 && b.Colony.Independent,"补给恢复不会撤销既有自治");
        ProveFlights(a);ProveFlights(b);
        return $"第十年，定期补给的云崖有 {recent} 人，停止补给只余 {fewer} 人。复航后仍有独立议会。";
    }
    private static string LandingDelay()
    {
        var w=new World(Seed,CivSettings.Passage);
        w.RunTo(1076*Day);
        var ship=w.Mission(2)!;var p=w.ResolvePort(ship.To)!;
        Check(ship.Stage==FlightStage.Unloading && ship.Food==19,"已落地未入账");
        Check(w.SetRoadClosed(p.CivId,p.RegionId,4,true),"当地转运场手动封闭");
        w.Step(25*Day);
        Check(ship.Deliveries==0 && ship.Food==19 && !w.RoadClosed(0,0,4),"等候跨年不重复入账");
        using var disk=new DiskCase();
        var after=disk.Store.Load(disk.Store.Save(w,"当地封路等候"));
        foreach(var test in new[]{w,after})
        {
            Check(test.SetRoadClosed(p.CivId,p.RegionId,4,false),"转运场复通");
            test.Step(40*Day);
            Check(test.Mission(2) is {Deliveries:1,DeliveredFood:19,DeliveredParts:3} && test.Colony!.Supplies==1,"复通签收一次");
            ProveFlights(test);
        }
        Equal(w.Digest(),after.Digest(),"签收重演");
        return "19 份粮、3 份材料在当地跨年等候。读档复通后只签收一次。";
    }

    private static string LongDistance()
    {
        var story=Story(StoryMap.Crossing);
        var w=story.Create(false);var mute=story.Create(true);
        long d=w.SignalTime(0,1);
        w.RunTo(d-1);
        Check(w.HeardAbout(1,0)==null && w.HeardAbout(0,1)==null && w.Fleet.Count==0,"收信前双方未知");
        w.Step(1);var received=w.HeardAbout(1,0)!;
        Check(received.Learned==d && received.Measured==0 && received.Population==1000 && w.Places[0].Population!=1000 &&
            w.HeardAbout(0,1)==null && w.Fleet.Count==0,"只有接收者获知发出当时的状态");
        w.RunTo(2*d-1);Equal(0,w.Fleet.Count,"回信未到不能立项");
        w.Step(1);mute.RunTo(w.Seconds);
        Check(w.Mission(1)!.Ordered==w.Seconds && w.HeardAbout(0,1)!.Permitted &&
            mute.Fleet.Count==0 && mute.HeardAbout(0,1)==null && mute.Transmissions[1].Missed,"接收时刻生效，静默漏收");
        Check(mute.Confirm(mute.PreviewPort(PortControl.Receiver,true)!),"重联");
        mute.Step(2*d-1);Check(mute.Fleet.Count==0,"不能补读漏收消息");
        mute.Step(1);Check(mute.Fleet.Count==1,"重新询问取得新许可");
        w.RunTo(9*Year);
        var f=w.Mission(1)!;
        Check(f.Deliveries==1 && w.Transmissions.Last().InTransit && w.HeardAbout(0,1)!.Message==2,"实际靠岸和获知靠岸分开");
        w.RunTo(w.Transmissions.Last().Due);
        Check(w.HeardAbout(0,1)!.Message==3,"回执送达");
        ProveFlights(w);
        return "单程 1.2 年，来回 2.4 年。漏收后重联要重新询问，母城在回执抵达后才确认靠岸。";
    }
    private static string SixSocieties()
    {
        var w=Story(StoryMap.Constellation).Create(false);
        Check(w.SystemCount==3 && w.TotalDistricts==108 && w.Sectors.Sum(s=>s.Civilizations.Count)==6,"真实规模");
        int people=w.PopulationAcrossStars;
        for(int i=1;i<=40;i++)
        {
            // Surface reports omit births and deaths in the chartered dock,
            // ark and remote settlement. People transferred in are not births.
            int Abroad()=>w.Sectors.Sum(s=>(s.Haven?.Births??0)-(s.Haven?.Deaths??0)+
                (s.Ember is {} p?p.People.Count(a=>a.Alive)-p.Transfers.Count(t=>t.From<0):0));
            int before=Abroad();
            w.FinishYear();
            people+=w.Sectors.Sum(s=>s.Reports.Last().Rows.Sum(r=>r.Births-r.Deaths))+Abroad()-before;
            foreach(var sector in w.Sectors)
                if(sector.Ember is {} e)
                {
                    Equal(e.People.Count(a=>a.Alive),e.Home+e.Settled+e.Travellers+e.Colony,"在世居民去向");
                    Equal(e.People.Count(a=>a.Alive),e.Population,"原港与在途人口");
                }
            Equal(people,w.PopulationAcrossStars,"星际总人口");
            Check(w.Sectors.All(s=>s.ElapsedYears==i && s.Seconds==w.Seconds),"各区年界齐全");
        }
        Check(w.Fleet.Count==2 && w.Fleet.All(s=>s.Deliveries==1 && s.DeliveredPeople==32) &&
            w.Transmissions.Count==6 && w.Embassy.All(e=>e.Learned==w.Transmissions[e.Message-1].Due),"两船、两批回执");
        ProveFlights(w);
        return "三套 36 区同时推进 40 年，6 个文明，2 条星际航线各送达 32 人，逐星人口守恒。";
    }
    private static string FarReturn()
    {
        using var disk=new DiskCase();
        var w=Story(StoryMap.Constellation).Create(false);
        w.RunTo(6*Year);
        Check(w.Confirm(w.PreviewPort(PortControl.Receiver,false)!),"起飞后断联");
        long reconnect=55*Year;
        w.RunTo(reconnect);
        Check(w.Fleet.Count==2 && w.Fleet.All(f=>f.Deliveries==1) &&
            w.Transmissions.Count(s=>s.Kind==BeaconKind.DockReport && s.Missed)==2 &&
            w.HeardAbout(0,1)?.Message==3 && w.HeardAbout(0,2)?.Message==4,"当地签收，母城未知");
        Check(w.Confirm(w.PreviewPort(PortControl.Receiver,true)!),"再次收听");
        var outgoing=w.Transmissions.Where(s=>s.Sent==reconnect).ToArray();
        Check(outgoing.Length==2 && outgoing.All(s=>s.Kind==BeaconKind.Inquiry && s.From.System==0 && s.InTransit),
            "远端不能在本地切换接收的同秒补发");
        var reference=Timeline.Copy(w);reference.RunTo(60*Year);
        var stops=outgoing.SelectMany(s=>new[]{s.Due-1,s.Due,s.Due+s.Due-s.Sent-1,s.Due+s.Due-s.Sent}).Order().ToArray();
        foreach(long t in stops)
        {
            w.RunTo(t);
            foreach(var q in outgoing)
            {
                long receiptAt=q.Due+(q.Due-q.Sent);
                var response=w.Transmissions.SingleOrDefault(s=>s.AnswerTo==q.Id && s.Kind==BeaconKind.DockReport);
                Check(t<q.Due?response==null:response?.Sent==q.Due && response.Due==receiptAt,"查询到达前不能补发");
                var known=w.HeardAbout(0,q.To.System)!;
                Check(t<receiptAt?known.Message==q.AnswerTo:
                    known.Message==response!.Id && known.Learned==receiptAt && known.Measured==q.Due,
                    "回执送达时才更正记录");
            }
            var loaded=disk.Store.Load(disk.Store.Save(w,"长期断联"));
            Equal(w.Digest(),loaded.Digest(),"两段光程边界读档");
            loaded.RunTo(60*Year);
            Equal(reference.Digest(),loaded.Digest(),"查询不补发人或货");
        }
        Check(w.Fleet.Sum(f=>f.DeliveredPeople)==64 && w.Fleet.All(f=>f.Deliveries==1) &&
            w.Transmissions.Count==10 && w.Embassy.Count==8,"仅补回信号");
        ProveFlights(w);
        return "两艘船在途中与母城失联。49 年后重开，八个到达边界前后读档一致，查询和回执各飞一次，没有重复入籍。";
    }

    private static string FlightReplay()
    {
        using var disk=new DiskCase();
        int n=0;
        foreach(var id in new[]{StoryMap.Passage,StoryMap.Crossing,StoryMap.Constellation})
        {
            var s=Story(id);var w=s.Create(false);var result=s.Create(false);
            long end=id==StoryMap.Passage?3*Year:14*Year;
            result.RunTo(end);
            long[] dates=id==StoryMap.Passage?
                [1,32*Day,52*Day-1,52*Day,52*Day+1500,53*Day,142*Day,318*Day,319*Day,Year-1,Year,575*Day,1076*Day,1078*Day]:
                [1,Year,438*Day-1,438*Day,876*Day-1,876*Day,3*Year,5*Year,8*Year,9*Year,10*Year,12*Year];
            foreach(long at in dates)
            {
                w.RunTo(at);string hash=w.Digest();
                foreach(var sector in w.Sectors)
                {
                    _=sector.Resources(2,0);_=sector.Climate(3,0);_=sector.Industry(0,0,1);_=sector.Forecast();
                }
                Equal(hash,w.Digest(),"切镜头不改历史");
                var read=disk.Store.Load(disk.Store.Save(w,"飞行中"));
                Check(read.Digest()==hash && w.NextFlightEvent==read.NextFlightEvent && w.Logbook.SequenceEqual(read.Logbook),"任务编号和下一时刻");
                read.RunTo(end);n++;
                Check(read.Digest()==result.Digest() && read.AnnualDigests.SequenceEqual(result.AnnualDigests),"读回再推进");
            }
        }
        var old=Story(StoryMap.Floodplain).Create(false);old.RunTo(4*Year);
        var slot=disk.Store.Save(old,"留存灾害版");
        var branch=disk.Store.Load(disk.Store.ImportChapter(disk.Store,slot,"继续远航",7));
        Check(branch.HasPassage && branch.AnnualDigests.SequenceEqual(old.AnnualDigests) &&
            disk.Store.Load(slot).Digest()==old.Digest(),"旧规则按原年界接续");
        return $"{n} 个落盘时刻，包括发射前后一秒、在途、交会、登陆、回信和两条远航。旧灾害版原档及四年历史不变。";
    }
}
