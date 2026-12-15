using Cosmos.Core;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static World LivingBay(bool grow=true) =>
        new(Seed,CivSettings.Partnership with { Ecological=true,NaturalPopulation=grow });

    private static SiteWork BayWork(World w,int kind=0) =>
        w.Industry(0,0,kind)??throw new InvalidOperationException($"找不到白湾{FieldNetwork.Names[kind]}");

    private static void ResourceBalance(ResourceView r)
    {
        Equal(r.OpeningForest+r.Regrown,r.Felled+r.Forest,"年初成熟林和年内成熟量去向");
        Equal(r.ForestMax+r.TotalRegrown,r.TotalFelled+r.Forest,"历年累计木材");
        Equal(r.OpeningOre,r.Mined+r.Ore,"矿藏守恒");
        Equal(r.OpeningWater+r.Rain,r.Draw+r.Water,"共有水源守恒");
        Equal(r.OpeningFish+r.Recovery,r.Catch+r.Fish,"捕捞与补充守恒");
        Check(r is {Forest:>=0,Saplings:>=0,Stumps:>=0,Ore:>=0,Water:>=0,Fish:>=0,Pasture:>=0 and <=100},
            "资源下界或草场上界");
        Check(r.Water<=r.WaterMax && r.LocalDraw<=r.LocalNeed && r.Fish<=r.FishMax &&
            r.LocalCatch>=r.LocalLanded && r.Catch>=r.Landed,"未透支水源、鱼群及渔获");
    }

    private static string EcologyLedger()
    {
        Check(World.ShareResource(10,(4,8),(7,8)).SequenceEqual(new[]{5,5}),"两场各申请八份，共享十份");
        Check(World.ShareResource(9,(7,8),(4,8)).SequenceEqual(new[]{4,5}),"尾份按稳定编号分配");
        Check(World.ShareResource(9,(4,8),(7,8)).SequenceEqual(new[]{5,4}),"交换申请顺序不改归属");
        Throws<ArgumentException>(()=>World.ShareResource(10,(3,8),(3,8)),"拒绝同场重复申请");
        Check(World.RemainingQuota(10,(4,3,5),(7,0,8)).SequenceEqual(new[]{2,5}),
            "先完成三份的林场不能因无关指令额外占用另一场配额");
        Check(World.RemainingQuota(10,(7,0,12),(4,7,1)).SequenceEqual(new[]{3,0}),
            "新一轮需求改变时不得倒扣已经完工的七份");
        var w=LivingBay();
        w.RunTo(2*Year);
        var open=w.Resources(2,0);
        var initial=BayWork(w);
        Check(initial is {Produced:0,Quota:>0},"第三年白湾存在可采配额");
        var original=w.Digest();
        var preview=w.PreviewRoad(0,0,0,true)!;
        for(int i=0;i<12;i++)
        {
            _=w.Forecast(preview);
            _=w.Forecast(w.PreviewLight(.65));
            _=BayWork(w);
            Equal(open,w.Resources(2,0),"预演与读取不得增加或减少林木");
        }
        Equal(original,w.Digest(),"预览不改账");
        int batches=0;
        bool onSite=false,loaded=false,arrived=false;
        for(int day=0;day<365;day++)
        {
            var r=w.Resources(2,0);
            ResourceBalance(r);
            var y=BayWork(w);
            CheckCargo(y);
            Equal(y.Produced,r.Felled,"完工批次才扣成熟木");
            Equal(0L,w.Resources(3,0).TotalFelled,"远汐同号地区保持独立");
            if(y.BatchNumber>batches){Check(y.Produced>0,"批次实际完工");batches=y.BatchNumber;}
            if(y.Stock>0 && y.Delivered==0)onSite=true;
            if(y.Load>0 && y.Delivered==0)loaded=true;
            if(y.Delivered>0)arrived=true;
            if(day<364)w.Step(Day);
        }
        Check(onSite && loaded && arrived && batches>0,"场存、在途和送达须有不同实测时点");
        int expected=BayWork(w,0).Delivered+BayWork(w,2).Delivered;
        w.Step(Day);
        Equal(expected,w.DevelopmentHistory.Where(d=>d.Year==3 && d.CivId==0 &&
            d.RegionId==0 && d.Kind=="Material").Sum(d=>d.Produced),"送达时只入一次材料账");
        EcologyMidyear();
        return $"双场各申请 8，实发 5 + 5。白湾第 3 年完工 {batches} 批木材，送达木矿共 {expected} 份。逐日核对两地、12 轮预览，以及同秒启迪、封路、调光的重演。";
    }

    private static void EcologyMidyear()
    {
        var settings=new CivSettings { Ecological=true };
        var watched=new World(Seed,settings);
        var unseen=new World(Seed,settings);
        foreach(var w in new[]{watched,unseen})
        {
            // Populate only one world's read caches before either year's
            // opening actions. Neither action changes agricultural technology.
            if(w==watched){_=w.Resources(2,0);_=w.Forecast(w.PreviewInspire(0));}
            Submit(w,w.PreviewLight(1.12));
            Submit(w,w.PreviewInspire(0));
            w.Step(91*Day);
            if(w==watched)
            {
                var town=w.Settlements.First(s=>s.CivId==0 && s.RegionId==0);
                var fields=new FieldNetwork(w,town,new CityArchitecture(w,town),w.Forecast());
                Equal("灌溉",fields.At(1,w.Seconds)!.Value.Task,"农庄与生态夏季起点对齐");
                Equal(1,w.Resources(2,0).Season,"夏季从第 92 天开始");
            }
            Submit(w,w.PreviewInspire(0));
            Check(CityAges.At(w,0)>=2,"年中跨入古典阶段");
            w.Step(145*Day+789);
            var previous=w.Resources(2,0);
            var stock=BayWork(w);
            if(w==watched)
            {
                _=w.Forecast(w.PreviewLight(.6));
                _=w.Forecast(w.PreviewRoad(0,0,0,true));
            }
            Check(w.SetRoadClosed(0,0,0,true),"年中切断道路");
            Submit(w,w.PreviewLight(.6));
            Submit(w,w.PreviewAid(0,0,3));
            Equal(previous,w.Resources(2,0),"同秒干涉不改已发生的自然收支");
            Equal(stock.Produced,BayWork(w).Produced,"已完成批次不回退");
            w.Step(7*Day);
            Check(w.SetRoadClosed(0,0,0,false),"恢复年中交通");
            Submit(w,w.PreviewLight(1.12));
            w.RunTo(4*Year+117);
        }
        SameState(watched,unseen,"年中启迪、封路、调光和重演不依赖预览");
        SameState(watched,Timeline.Copy(watched),"同秒操作回放");
    }

    private static string EcologyReopen()
    {
        using var disk=new DiskCase();
        var w=LivingBay();
        w.RunTo(2*Year);
        var free=Timeline.Copy(w);
        Check(w.SetRoadClosed(0,0,0,true),"封闭林道");
        for(int days=0;days<3*365 && BayWork(w).Stock<BayWork(w).Capacity;days++)w.Step(Day);
        var full=BayWork(w);
        Check(full.Closed && full.PeakStock==full.Capacity && !full.Enabled && full.Stock==full.Capacity,
            "有条件地继续生产，满仓后停工");
        long at=w.Seconds;
        var read=disk.Store.Load(disk.Store.Save(w,"白湾满仓"));
        long logged=w.Resources(2,0).TotalFelled;
        w.Step(100*Day);
        read.Step(100*Day);
        Equal(logged,w.Resources(2,0).TotalFelled,"满仓未再采伐");
        var stopped=BayWork(w);
        double fullDays=(stopped.FullSeconds+(at/Year==w.Seconds/Year?0:stopped.LastFullSeconds))/Day;
        Check(fullDays>=100 && stopped.Delivered==0 && stopped.Stock==full.Stock,"封路停工时长和在途守恒");
        SameState(w,read,"满仓跨年后重演");
        Check(w.SetRoadClosed(0,0,0,false),"林道复通");
        var restored=disk.Store.Load(disk.Store.Save(w,"复通后"));
        for(int i=0;i<365;i++)
        {
            w.Step(Day);
            CheckCargo(BayWork(w));
        }
        restored.RunTo(w.Seconds);free.RunTo(w.Seconds);
        SameState(w,restored,"复通续跑");
        Check(BayWork(w).LastDelivered+BayWork(w).Delivered>0 &&
            BayWork(w).Stock<full.Stock,"积压木料上路并进城");
        Check(free.Resources(2,0).TotalFelled>w.Resources(2,0).TotalFelled,"相同起点的复通代价");
        Check(w.Resources(2,0).TotalRegrown>0,"曾采林地有幼树成熟");
        return $"从第 3 年同一时刻出发，第 {at/Year+1} 年第 {(at%Year)/Day+1} 天场存 {full.Stock} 满仓，复通前满仓 {fullDays:F2} 天。同刻累计采木通行 {free.Resources(2,0).TotalFelled}、复通 {w.Resources(2,0).TotalFelled}，再生 {w.Resources(2,0).TotalRegrown}。";
    }

    private static string EcologyMine()
    {
        using var disk=new DiskCase();
        var w=LivingBay(false);
        int initial=w.Resources(2,0).Ore;
        for(int i=0;i<35 && w.Resources(2,0).Ore>14;i++)w.FinishYear();
        Check(w.Resources(2,0).Ore is >0 and <=14,"矿层将尽");
        Check(w.SetRoadClosed(0,0,2,true),"最后一批矿料封路");
        for(int i=0;i<6 && w.Resources(2,0).Ore!=0;i++)w.FinishYear();
        var remaining=BayWork(w,2);
        Check(w.Resources(2,0).Ore==0 && remaining.Stock>0 && !remaining.Enabled,"有限矿藏耗尽，旧货留场");
        Check(remaining.Required==1 && remaining.Workers is [{Driver:true}],"停采后仅派司机清运");
        int year=w.Year;
        var copy=disk.Store.Load(disk.Store.Save(w,"矿尽封路"));
        SameState(w,copy,"矿脉耗尽读档");
        Check(copy.SetRoadClosed(0,0,2,false),"清运复通");
        int delivered=0;
        for(int i=0;i<5;i++)
        {
            copy.FinishYear();
            var mine=BayWork(copy,2);
            Equal(0,mine.LastProduced,"停采期间不能新增矿料");
            Equal(0,copy.Resources(2,0).Ore,"矿料不可再生");
            delivered+=mine.LastDelivered;
        }
        Equal(remaining.Load+remaining.Stock,delivered,"只送清场余矿");
        Equal(0,BayWork(copy,2).Stock+BayWork(copy,2).Load,"场区和车载清零");
        Check(BayWork(copy,2) is {Workers.Length:0,Required:0,Runs:0},"旧货清空后矿场不再占人手");
        var bay=copy.Settlements.First(s=>s.CivId==0 && s.RegionId==0);
        var projection=new FieldNetwork(copy,bay,new CityArchitecture(copy,bay),copy.Forecast());
        Equal(0,projection.Supply(copy.Seconds).Ore,"已采尽且无旧货的矿场不预报新增矿料");
        SameState(copy,Timeline.Copy(copy),"清场后重演");
        return $"白湾矿脉初始 {initial} 份，第 {year} 年初已耗尽，复通后清运 {delivered} 份，连续五年新增为零。"+RevisitMine(disk.Store);
    }

    // Use real climate inputs and voluntary moves. No edited population or
    // resource values, and no test-only restoration path.
    private static string RevisitMine(SaveStore store)
    {
        var w=new World(Seed,CivSettings.FarTide with
            {Ecological=true,BayStock=0,ValleyCapacity=3000,BayPreference=1});
        for(int i=0;i<15 && w.Resources(2,0).Ore>0;i++)w.FinishYear();
        Equal(0,w.Resources(2,0).Ore,"远汐世界白湾初代矿已采尽");
        Check(w.SetRoadClosed(0,0,2,true),"弃矿前关闭矿道");
        // White Bay rounds to zero yield, while South Valley is still above
        // the cold threshold and can accept displaced residents.
        Submit(w,w.PreviewLight(.7001));
        for(int i=0;i<80 && !w.Ruins.Any(r=>r.PlanetId==2 && r.RegionId==0);i++)w.FinishYear();
        var ruin=w.Ruins.First(r=>r.PlanetId==2 && r.RegionId==0);
        Check(w.Settlements.Any(s=>s.CivId==0 && s.RegionId==4),"南谷保留迁出人口");
        Equal(0,w.Resources(2,0).Ore,"无人矿脉余量");
        var resumed=store.Load(store.Save(w,"无人白湾"));
        Submit(resumed,resumed.PreviewLight(1.375));
        for(int i=0;i<60 && !resumed.Settlements.Any(s=>s.CivId==0 && s.RegionId==0);i++)
            resumed.FinishYear();
        var renewal=resumed.DevelopmentHistory.First(d=>d.PlanetId==2 && d.RegionId==0 &&
            d.Kind=="Expand" && d.Year>ruin.Year);
        resumed.Step(200*Day);
        var rebuilt=BayWork(resumed,2);
        Equal(0,resumed.Resources(2,0).Ore,"新矿场不得刷新旧矿");
        Check(!rebuilt.Closed && rebuilt.Workers.Length==0 && rebuilt.Required==0,
            "新的聚落不继承旧封路，空矿停止派工");
        Check(rebuilt is {Produced:0,OpeningLoad:0,OpeningStock:0},"不继承已消亡班组的货物");
        SameState(resumed,store.Load(store.Save(resumed,"矿区已重建")),"矿区重建后读档");
        return $"另在远汐世界第 {ruin.Year} 年白湾弃置，第 {renewal.Year} 年重建，原封路失效，空矿未再派工。";
    }

    private static string EcologyWaters()
    {
        var w=LivingBay(false);
        bool dry=false,recovered=false,atSea=false,landed=false,closedSeason=false;
        int minGrass=100,maxDraw=0,landings=0;
        for(int year=1;year<=24;year++)
        {
            int start=w.Settlements.First(t=>t.CivId==0 && t.RegionId==0).Stock;
            for(int season=0;season<4;season++)
            {
                foreach(int day in new[]{0,20,54,55,90})
                {
                    w.RunTo((year-1)*Year+(season*91+day)*Day);
                    var a=w.Resources(2,0);
                    var b=w.Resources(2,1);
                    ResourceBalance(a);ResourceBalance(b);
                    Equal(a.Basin,b.Basin,"上下游同流域");
                    Equal(a.Water,b.Water,"两城水位相同");
                    Equal(a.Fish,b.Fish,"两港共享鱼群");
                    Equal(a.Draw,a.LocalDraw+b.LocalDraw,"取水只扣一次");
                    Equal(a.Catch,a.LocalCatch+b.LocalCatch,"总渔获由两港平分或按需领取");
                    Equal(a.Landed,a.LocalLanded+b.LocalLanded,"只计入各城靠岸渔获");
                    if(day==20 && a.AtSea+b.AtSea>0)atSea=true;
                    if(day==55 && a.QuotaFishing>0 && a.AtSea==0)landed=true;
                    if(season==3 && a.QuotaFishing+b.QuotaFishing==0 && a.Recovery>0)closedSeason=true;
                    if(a.LocalDraw<a.LocalNeed)dry=true;
                    if(dry && a.Pasture>minGrass && a.LocalDraw==a.LocalNeed)recovered=true;
                    minGrass=Math.Min(minGrass,a.Pasture);
                    maxDraw=Math.Max(maxDraw,a.Draw);
                    Equal(start,w.Settlements.First(t=>t.CivId==0 && t.RegionId==0).Stock,"海上及待结渔获不得提前入年度粮仓");
                }
            }
            var dock=w.Resources(2,0);
            var farm=BayWork(w,1);
            var row=Row(w.FinishYear(),0,0);
            Equal(farm.Delivered+dock.LocalLanded,row.Harvest,"收粮只计送达的庄稼和已卸货渔获");
            landings+=dock.LocalLanded;
        }
        Check(dry && recovered && atSea && landed && closedSeason,"枯水、恢复、捕捞、靠岸与冬季休渔");
        return $"两城 24 年 480 个时点，流域年度最大取水 {maxDraw}，最低草场 {minGrass}%，白湾合计卸鱼 {landings} 份。";
    }

    private static string EcologyCentury()
    {
        var fast=LivingBay();
        var daily=LivingBay();
        fast.RunTo(100*Year);
        int checks=0;
        for(int year=1;year<=100;year++)
        {
            for(int day=0;day<365;day++)
            {
                if(day%91==0)
                {
                    for(int p=1;p<=3;p++)
                    for(int i=0;i<12;i++)
                    {
                        var view=daily.Resources(p,i);
                        ResourceBalance(view);
                        Equal((p-1)*12+i,view.PatchId,"跨行星地块寻址");
                        checks++;
                    }
                }
                daily.Step(Day);
            }
            Equal(fast.AnnualDigests[year-1],daily.AnnualDigests[year-1],$"生态第 {year} 年逐日与快进");
        }
        SameState(fast,daily,"生态双城百年");
        return $"36 区共 {checks} 份资源账，36,500 次逐日推进与一次快进的 100 份年度摘要一致。末年 {daily.Digest()}。";
    }
}
