using Cosmos.Core;

internal static partial class Program
{
    private static readonly List<string> Sailings=[],Course=[],Messages=[],HomeHistory=[],DoubleLoad=[];
    private static void AuditFlights(string label,World w)
    {
        foreach(var f in w.Fleet)
        {
            var origin=w.Sector(f.From.System);
            var target=w.Sector(f.To.System);
            Require(w.ResolvePort(f.From)!=null && f.OnBoard>=0 && f.Food>=0 && f.Parts>=0 &&
                f.Deliveries<=1 && f.Passengers==f.DeliveredPeople+f.OnBoard &&
                f.LoadedParts==f.UsedParts+f.SurveyParts+f.StationParts+f.BuiltParts+f.Parts+f.DeliveredParts &&
                f.LoadedFood==f.SpentFood+f.LostFood+f.Food+f.DeliveredFood,"飞行中收支不平");
            if(f.Departed>0)
            {
                var goods=origin.GoodsBook.Where(e=>e.At==f.Departed && e.Reason.StartsWith(f.CallSign,StringComparison.Ordinal)).ToArray();
                Require(goods.Where(g=>g.Item==Goods.Grain).Sum(g=>g.Delta)==-f.LoadedFood &&
                    goods.Where(g=>g.Item!=Goods.Grain).Sum(g=>g.Delta)==-f.LoadedParts,"出发时货物不平");
            }
            if(f.Deliveries==1)
            {
                var delivered=target.GoodsBook.Where(e=>e.Place==f.To.Town && e.At==f.End &&
                    e.Reason.StartsWith(f.CallSign,StringComparison.Ordinal)).ToArray();
                Require(w.ResolvePort(f.To)!=null && f.OnBoard+f.Parts+f.Food==0 &&
                    delivered.Where(e=>e.Item==Goods.Grain).Sum(e=>e.Delta)==f.DeliveredFood &&
                    delivered.Where(e=>e.Item==Goods.Boards).Sum(e=>e.Delta)==f.DeliveredParts,"抵达时货物不平");
            }
            if(f.Kind==FlightKind.Passage)Require(w.Transmissions.Any(s=>s.Id==f.Permission && s.Heard &&
                s.Kind==BeaconKind.Clearance && s.Due<=f.Ordered),"许可未到便出发");
            Sailings.Add(Row(label,f.Id,f.CallSign,f.From.Code,f.To.Code,f.Permission,f.Ordered,f.Departed,f.Touched,
                f.End,f.Passengers,f.OnBoard,f.DeliveredPeople,f.LoadedFood,f.SpentFood,f.Food,f.LostFood,f.DeliveredFood,
                f.PortParts,f.LoadedParts,f.UsedParts,f.StationParts,f.SurveyParts,f.BuiltParts,f.Parts,f.DeliveredParts,
                f.Deliveries,f.Missed,f.Leg));
        }
        foreach(var e in w.Logbook)
            Course.Add(Row(label,e.Number,e.Task,e.At,e.At/(double)D,e.AtPlace.Code,e.Stage.ToString(),e.People,e.Grain,e.Parts,e.Text));
        foreach(var s in w.Transmissions)
        {
            var n=w.Embassy.SingleOrDefault(n=>n.Message==s.Id);
            Require(s.Due-s.Sent==World.TravelSeconds(s.Distance) && (s.Heard?n!=null && n.Learned==s.Due &&
                s.Due==s.Processed && n.Measured==s.Sent && n.Population==s.People && n.Supplies==s.Provisions:n==null),
                "来信与接收者当时所知不符");
            Messages.Add(Row(label,s.Id,s.AnswerTo,s.Task,s.Kind.ToString(),s.From.Code,s.To.Code,s.Distance,s.Sent,s.Due,
                s.Processed,s.Missed,n?.Learned,n?.Measured,n?.Population,n?.Supplies,n?.Trust,s.Text,n?.Decision));
        }
    }
    private static void InspectFlights(Observation story,World a,World b)
    {
        if(a.IsDistant)
        {
            int count=story.Map==StoryMap.Crossing?2:3;
            Require(a.SystemCount==count && a.Fleet.Count==count-1 && a.Fleet.All(f=>f.DeliveredPeople==32) &&
                b.Fleet.Count==0 && b.Transmissions.Count(t=>t.Missed)==count-1 &&
                a.Sectors.All(s=>s.ElapsedYears==100 && s.Settlements.Count>=2),"双星与多星往来");
            Console.WriteLine($"CROSSING_OK story={story.Name} systems={a.SystemCount} regions={a.TotalDistricts} initial={count*2} received={a.Fleet.Count} silent={b.Fleet.Count} letters={a.Transmissions.Count}");
            return;
        }
        Require(a.Colony is {Supplies:>0} && b.Colony is {Supplies:0,Independent:true},"补给差异");
        foreach(bool stop in new[]{false,true})
        {
            var w=story.Create(stop);
            for(int i=1;i<=20;i++)
            {
                var report=w.FinishYear();
                var colony=w.Colony!;
                var p=w.ResolvePort(colony.Port)!;
                var row=report.Rows.FirstOrDefault(r=>r.CivId==p.CivId && r.RegionId==p.RegionId);
                var m=w.Places[0];
                HomeHistory.Add(Row(story.Name,stop,i,w.PopulationAcrossStars,m.Population,m.Stock,
                    p.Population,p.Stock,row?.Harvest,row?.Demand,row?.Shortage,row?.Deaths,colony.Supplies,
                    colony.Food,colony.Parts,colony.Independent, w.Authority(p.CivId),w.InFlightPopulation,w.LandingPopulation));
                if(i==6)Require(stop?row!.Shortage>0:row!.Shortage==0,"失去供给后的实际短缺");
            }
        }
        var pair=story.Create(false);
        pair.RunTo(575*D);
        var origin=pair.Places[0];var landed=pair.ResolvePort(pair.Colony!.Port)!;
        Require(pair.Authority(origin.CivId)==pair.Authority(landed.CivId) &&
            origin.RegionId==landed.RegionId && landed.PlanetId!=origin.PlanetId,"同文明两星球");
        for(int t=0;t<=62;t++)
        {
            if(t==1)Require(pair.SetRoadClosed(landed.CivId,0,1,true),"当地断路");
            if(t>0)pair.Step(D);
            foreach(var p in new[]{origin,landed})
            {
                var work=pair.Industry(p.CivId,0,1)!;
                var port=pair.AddressOf(p.Id);
                var driver=work.Workers.First(e=>e.Driver);
                if(t==0)Require(work.Moving && work.Load>0,"两地未同时装货");
                Require(work.Closed==(t!=0 && p.Id==landed.Id),"道路串线");
                DoubleLoad.Add(Row(t+575,port.Code,pair.Authority(p.CivId),p.CivId,driver.Id,driver.Name,
                    work.Stock,work.Load,work.Delivered,work.Closed,pair.Inventory(p.Id)!.Grain));
            }
        }
        Console.WriteLine($"VOYAGE_OK story={story.Name} first={a.Mission(1)!.DeliveredPeople} checkpoints={DoubleLoad.Count} supplies={a.Colony!.Supplies} isolated={b.Colony!.Supplies}");
    }
    private static void CheckOrdinaryPorts()
    {
        var runs=new List<string>();
        int colonies=0;
        foreach(int seed in new[]{20261212,20261213,8888,111,76539,172518,317,39,245,426,56,999})
        {
            var world=new World(seed,CivSettings.Partnership.Extend(7)); // 0.9.18 preset and original 130-year baseline
            Require(world.Scene==StoryMap.Ordinary && world.Fleet.Count==0 && world.Spaceport==null &&
                !world.Station(2).Active,"普通开局携带预设飞船");
            int relay=0;
            for(int y=1;y<=130;y++)
            {
                world.RunTo(y*Y);
                if(relay==0 && world.Station(2).Active)relay=y;
            }
            var ship=world.Mission(1);
            var town=world.Colony;
            var copy=new World(seed,world.Settings);
            copy.RunTo(130*Y);
            Require(copy.Digest()==world.Digest() && copy.AnnualDigests.SequenceEqual(world.AnnualDigests),
                "自由发展与快进结果不符");
            if(ship!=null)Require(ship.Kind==FlightKind.Founding && ship.Ordered>0 && ship.PortParts==8 &&
                world.Spaceport?.Base==ship.From,"未实际支付建造费用");
            if(town!=null)
            {
                colonies++;
                Require(ship?.DeliveredPeople==160 && ship.Deliveries==1 && ship.End==town.Founded &&
                    world.ResolvePort(town.Port)!=null,"自然形成的殖民地缺少乘客或城址");
            }
            AuditFlights("普通世界 "+seed,world);
            runs.Add(Row(seed,130,relay,ship?.Ordered,ship?.Departed,ship?.Touched,town?.Founded,
                town?.Port.Code,world.Fleet.Count,town?.Supplies,world.PopulationAcrossStars,world.Digest()));
        }
        Require(colonies>0 && colonies<runs.Count,"所有种子走向相同");
        Write(World.ReleaseChapter>=8?"远航版自由发展回归":"自由发展","种子,观察年数,中继启用年,首单秒,首发秒,首次着陆秒,建城秒,新城地址,累计立项,累计补给,总人口,终态摘要",runs);
        Console.WriteLine($"FREE_PORT_OK seeds={runs.Count} years=130 colonies={colonies} same=True");
    }

    private static void WriteFlights()
    {
        CheckOrdinaryPorts();
        Write("逐船交付","世界,航次,船名,起点,终点,许可,立项秒,发射秒,着陆秒,结束秒,登船,待入籍,入籍,装粮,消耗,余粮,损耗,粮入库,港口施工,装料,发射,空间站,探测器,建营,余料,料入库,签收次数,错失窗口,状态",Sailings);
        Write("飞行记录","世界,流水,航次,模拟秒,经过天数,地址,阶段,人数,随船粮,随船材料,事项",Course);
        Write("同号地区","经过天数,完整地址,文明,政区,司机,姓名,场存,装车,送达,封路,城内粮食",DoubleLoad);
        Write("补给对照","世界,暂停补给,年份,总人口,母城人口,母城粮,新城人口,新城粮,收成,需求,缺粮,死亡,累计补给,送达粮,送达料,自治,新城所属,飞行中,营地",HomeHistory);
        Write("来信与决定","世界,信件编号,回复哪封,航次,类别,发件地,收件地,距离,发出秒,应到秒,处理秒,漏收,接收知道秒,原始数据秒,当时人口,当时库存,信任,信件,决定",Messages);
    }
}
