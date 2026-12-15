using Cosmos.Core;
using System.Globalization;
using System.Text;

namespace Cosmos.Tests;

internal static class LakeLogicTests
{
    private const long Day=World.DaySeconds,Year=World.YearSeconds;
    private static void Check(bool ok,string cause)
    {
        if(!ok)throw new InvalidOperationException("湖岸 · "+cause);
    }
    private static void Audit(World w)
    {
        var p=w.Lake!;var r=p.Region;var d=p.Dry;var h=w.Haven!;
        Check(w.NextLakeEvent>w.Seconds&&p.Last<=w.Seconds&&p.Face(w.Seconds)==p.Facing,"时钟倒退或镜片越过地平线仍在反射");
        Check(r.Input+d.Input==r.Light+d.Light+r.Shadow+d.Shadow+r.Lost+d.Lost&&
            r.Light>=0&&d.Light>=0&&r.Reflected==d.Diverted-d.Lost&&d.Reflected==r.Diverted-r.Lost&&
            (p.MirrorOn&&p.Facing||r.Reflected+d.Reflected==0),"供光与受光地不平，越过背面或停机仍收光");
        Check(p.InitialReserve==p.IceReserve+p.Loss+p.InTransit+p.Delivered&&p.IceReserve>=0&&
            r.InitialIce+p.Delivered+r.Frozen==r.Ice+r.Melted&&r.Water+r.Escaped+r.Taken+r.Frozen==r.Melted+r.Recovered&&
            d.Water==0&&d.Ice==0&&!d.Lake&&!d.Farm&&d.Harvest==0,"采冰、运输、回收与逸散不平，或旱谷凭空得水");
        int movingParts=p.Flight is {Kind:LakeCargo.Parts} t?t.Cargo:0;
        Check(p.Depot>=0&&p.Stock>=0&&p.Imported==p.Depot+p.HullCost+p.Installed+p.Stock+movingParts&&
            p.Installed==p.Assets.Sum(a=>a.Parts)&&p.Stock==p.Flights.Sum(f=>f.PartsLeft)&&
            p.Spares+p.Maintenance==p.Production+p.SurfaceOutput&&p.Ore+p.Spares+p.Maintenance==p.InitialOre&&
            p.GasUsed+p.GasReserve==p.GasSupplied&&r.Atmosphere+r.Leaked==r.InitialAir+p.GasUsed,
            "母港构件、密封舱、装配、维护、气藏或矿料不平");
        Check(p.Generation>=p.Use&&p.Generation>=0&&p.Use>=0&&
            p.Segments==p.Assets.Count(a=>a.Stage==LakeStage.Online&&a.Kind==LakePart.Belt)&&
            p.Belt.All(b=>b.Powered==p.Assets[b.Asset-1].Powered&&(b.Powered||b.Output==0))&&
            (p.Running||!p.MirrorOn&&!p.ShadeOn&&!p.CoilOn&&!p.Aurora&&p.Belt.All(b=>!b.Powered)),
            "配电超额、未建先用或断电后仍生产");
        Check(p.Residents.Distinct().Count()==r.Population&&r.Population==h.Sites[3].Population&&
            p.Residents.All(id=>h.Person(id) is {Alive:true,Location:3})&&!(r.OldPort&&r.NewPort)&&
            (r.OldResidents==0||r.NewResidents==0)&&h.Departures+h.Births-h.Deaths-h.Returns==h.Present+h.InTransit&&
            h.Harvest+h.ImportedFood==h.FoodAccounted,"门牌登记与旋城船票、常住人口、农场产量不符");
    }
    private static void AuditHistory(World w)
    {
        Audit(w);
        var p=w.Lake!;
        Check(-w.GoodsBook.Where(e=>e.Reason=="湖岸专仓备件"&&e.Office==p.Owner&&e.Place==p.Source.Town).Sum(e=>e.Delta)==p.Imported,
            "没有对应到原母港的库存扣减");
        Check(p.Flights.Select(f=>f.Batch).Distinct().Count()==p.Flights.Count&&
            p.Flights.All(f=>f.Arrived==0||f.Ordered<f.LoadedAt&&f.LoadedAt<f.Departed&&f.Departed<f.Locked&&f.Locked<f.Arrived)&&
            p.Flights.Where(t=>t.Kind==LakeCargo.Ice&&t.Arrived>0).Sum(t=>t.Units-t.Loss)==p.Delivered&&
            p.Flights.Where(t=>t.Kind==LakeCargo.Parts&&t.Arrived>0).All(t=>t.Units==t.PartsLeft+p.Assets.Where(a=>a.Flight==t.Id).Sum(a=>a.Parts))&&
            p.Assets.All(a=>p.Flights[a.Flight-1] is {Kind:LakeCargo.Parts,Arrived:>0} f&&f.Arrived<=a.Started&&
                (a.Online==0||a.Started<a.Online)),"货船批次重复、卸载前入库或同一批构件重复装配");
        Check(p.Moves.All(m=>w.Haven!.Person(m.Person) is {} person&&person.Name==m.Name&&
            w.Haven.Flight(m.Flight) is {Arrived:>0,To:3} t&&t.Arrived<=m.At)&&
            p.Choices.All(c=>c.Candidates.Count==3&&c.Candidates.Any(a=>a.Policy==0&&a.Eligible)&&
            c.Candidates.Any(a=>a.Eligible&&a.Policy==c.Decision)),"居民、原船票或议案缺少证据");
        Check(p.History.Select((a,i)=>a.Id==i+1&&a.Previous==i).All(x=>x)&&
            p.Services.Sum(a=>a.Parts)==p.Maintenance&&p.Services.Sum(a=>a.Gas)==p.GasUsed,"前置事件或检修记录缺失");
        foreach(var pair in p.Years.Chunk(2))
        {
            var a=pair[0];var b=pair[1];var m=a.Meter;var n=b.Meter;
            Check(a.Year==b.Year&&a.At==b.At&&a.At==p.Start+a.Year*Year&&a.RegionId==0&&b.RegionId==1&&
                m.Seconds==Year&&n.Seconds==Year&&m.Input+n.Input==m.Light+n.Light+m.Shadow+n.Shadow+m.Lost+n.Lost&&
                m.Generated==m.Used+m.Discarded&&m.Discarded>=0&&m.Exposure<=m.Unshielded&&m.Storm==20*Day&&
                a.Ice+a.Water+a.Escaped+a.Taken==p.Region.InitialIce+a.Delivered+a.Recovered&&
                p.InitialReserve==a.IceReserve+a.Delivered+a.InTransit+a.Loss&&a.OldResidents+a.NewResidents==a.Population,
                $"第 {a.Year} 年分区收光、暴露、供电、人口或质量不平");
        }
    }

    private static void Advance(World w,long to,Proof? proof=null)
    {
        var p=w.Lake!;
        while(w.Seconds<to)
        {
            long next=Math.Min(to,w.NextLakeEvent);
            if(proof!=null&&w.Seconds<p.Start+2*Year)
                proof.Interval(w.Seconds,next,p);
            w.RunTo(next);Audit(w);
        }
    }

    private static void Controls(World opening,Proof? proof)
    {
        var light=LakeLight.Project(100,100,2,1);
        Check(light.Shadow==25&&light.Taken==10&&light.Reflected==8&&light.Loss==2&&100-light.Shadow+light.Reflected==83,
            "双阵列各遮 15 重叠 5，供给区扣 10，湖盆应收 83");
        var c=Timeline.Copy(opening);var p=c.Lake!;var r=p.Region;long start=p.Start;
        c.SetLake(LakeControl.Policy,1);c.RunTo(start+2*Year);
        Check(p.Segments==6&&p.Belt.All(s=>s.Powered),"六段未完成或未通电");
        c.SetLake(LakeControl.Grid,1);
        int[] before=p.Belt.Select(b=>b.Production).ToArray();
        proof?.Power("隔离后",c);
        Check(p.Belt.All(s=>s.Powered==(s.Id!=3)),"第三段支路影响其他工段");
        c.RunTo(start+3*Year);
        Check(p.Belt.All(s=>s.Production-before[s.Id-1]==(s.Id==3?0:1)),"断电支路仍在产出或邻段被拖停");
        proof?.Power("一年后",c);
        c.SetLake(LakeControl.Grid,0);proof?.Power("恢复",c);
        long annual=start+3*Year;
        c.RunTo(annual+75*Day+127);
        int wet=r.Water,air=r.Atmosphere,shielded=r.Exposure;
        Check(p.Storm&&p.Aurora&&p.CoilOn,"磁暴期有电无极光");
        c.SetLake(LakeControl.Shield,0);
        Check(r.Exposure>shielded&&!p.Aurora&&r.Water==wet&&r.Atmosphere==air,"线圈改变水或大气，或未降低暴露");
        proof?.Trial("同秒关线圈",c);
        c.SetLake(LakeControl.Shield,1);proof?.Trial("同秒开线圈",c);
        long off=c.Seconds;
        c.SetLake(LakeControl.Power,0);
        Check(!p.Running&&!p.CoilOn&&!p.Aurora&&r.Exposure==100,"断电后防护残留");
        proof?.Trial("同秒停机",c);
        long down=23*Day+923;
        c.RunTo(off+down);c.SetLake(LakeControl.Power,1);
        while(!p.Facing)c.RunTo(c.NextLakeEvent);
        c.SetLake(LakeControl.Sunshade,1);
        Check(p.Facing&&r.Shadow==25&&r.Reflected==24&&r.Light==99,"遮阳板重叠或反射效率算错");
        proof?.Trial("双板三镜",c);
        c.SetLake(LakeControl.Aim,2);Check(!p.Facing&&r.Reflected+p.Dry.Reflected==0,"偏向背面仍生效");
        proof?.Trial("背面",c);
        c.SetLake(LakeControl.Aim,0);
        long at=c.Seconds;
        var preview=c.PreviewLight(1.1);
        Check(r.Input==100&&c.Confirm(preview)&&r.Input==110,"恒星调光预览污染累计值或提交后未生效");
        c.Step(12345);Check(c.Confirm(c.PreviewLight(1)),"调光复位失败");
        c.RunTo(annual+Year);
        var sum=p.Years[^2].Meter;
        Check(at<annual+Year-12345&&sum.Powered==Year-down&&sum.Input==100*Year+10*12345&&
            sum.Protected==Year-down&&sum.Shadow>0,"年度中途切电、调光和遮阳没有按生效秒累计");
        AuditHistory(c);

        var dry=Timeline.Copy(opening);
        dry.SetLake(LakeControl.Aim,1);dry.SetLake(LakeControl.Policy,1);dry.RunTo(start+10*Year);
        Check(dry.Lake!.Dry.Heat>60&&!dry.Lake.Dry.Lake&&dry.Lake.Dry.Water==0&&!dry.Lake.Region.Lake,"无水旱谷只靠加热形成湖泊");
        AuditHistory(dry);proof?.Trial("旱谷加热十年",dry);
        var closed=Timeline.Copy(opening);
        closed.SetLake(LakeControl.Policy,1);closed.SetLake(LakeControl.Ice,0);closed.RunTo(start+10*Year);
        Check(closed.Lake is {Delivered:0,Region:{Lake:false,Heat:>60},FirstLake:0},"停止运冰后靠少量原生雪水形成持久湖泊");
        AuditHistory(closed);proof?.Trial("十年只升温",closed);

        var eco=Timeline.Copy(opening);eco.SetLake(LakeControl.Drought,1);eco.RunTo(start+2*Year);
        Check(eco.Lake is {Decision:2,SurfaceIndustry:false,Segments:6,Mirrors:0,Delivered:0,Region:{Native:100}}&&
            eco.Lake.Choices[0].Candidates[1].Reason.Contains("干风",StringComparison.Ordinal),"单改干风未触发议会保护与工业外迁");
        AuditHistory(eco);proof?.Trial("自主遇干风",eco);proof?.Choices("干风",eco.Lake!);

        var pause=Timeline.Copy(opening);pause.RunTo(start+66*Day);var held=pause.Lake!.Building!;
        Check(held is {Stage:LakeStage.Frame}&&pause.Lake.Decision==1,"无干预议会未选择工程");
        pause.SetLake(LakeControl.Power,0);pause.Step(20*Day);
        Check(held!.Stage==LakeStage.Frame&&held.Due==long.MaxValue&&held.Online==0,"停机时施工继续");
        pause.SetLake(LakeControl.Power,1);pause.SetLake(LakeControl.Policy,2);pause.RunTo(start+2*Year);
        Check(held.Online==0&&pause.Lake.Segments==6&&!pause.Lake.SurfaceIndustry,"封存旧镜架后施工船仍被占用");
        pause.SetLake(LakeControl.Policy,1);pause.RunTo(start+4*Year);
        Check(held.Online>start+2*Year&&pause.Lake.Mirrors==3&&pause.Lake.Assets.Count==13&&
            pause.Lake.Assets.DistinctBy(a=>(a.Kind,a.Index)).Count()==13,"复工生成重复镜架或覆盖原编号");
        AuditHistory(pause);proof?.Trial("中途改保护再复工",pause);
    }

    public static string Run()=>CheckAll(null);
    public static string Run(string output)=>CheckAll(new Proof(output));
    private static void IndependentSystems(Proof proof)
    {
        var root=new World(20261212,CivSettings.Constellation.Extend(16,StoryMap.Constellation));
        for(int i=0;i<200;i++)root.FinishYear();
        var replay=Timeline.Copy(root);
        Check(root.SystemCount==3&&root.TotalDistricts==108&&root.NextCommandId==1&&
            root.Sectors.All(s=>s.HasLake&&s.Lake is {FirstLake:>0,Relocated:>0})&&
            root.Sectors.Select(s=>s.Lake!.Id).Distinct().Count()==3,"三恒星未各自形成湖岸、缺少居民或混用项目号");
        foreach(var sector in root.Sectors)
        {
            AuditHistory(sector);
            var peer=replay.Sector(sector.SystemNumber);var p=sector.Lake!;
            Check(p.Source.System==sector.SystemNumber&&sector.Seconds==root.Seconds&&
                (sector.SystemNumber==0||!sector.CanSetLake(LakeControl.Power,p.Power?0:1))&&
                sector.AnnualDigests.Count==200&&sector.AnnualDigests.SequenceEqual(peer.AnnualDigests)&&
                sector.Digest()==peer.Digest(),"三恒星的本地地址、调度权限或年度重演不符");
            proof.System(sector,peer);
        }
    }

    private static void MixedControls(Proof proof)
    {
        // Interleave station and engineering orders, including retargeting
        // while a vessel is sealed or a frame has been put into storage.
        HavenControl[] station=[HavenControl.Power,HavenControl.Protection,HavenControl.Supply,HavenControl.Parts,
            HavenControl.Water,HavenControl.Signal];
        for(int seed=43210;seed<43215;seed++)
        {
            var w=World.LakeStory();var rng=new Random(seed);int local=0,shared=0;
            for(int i=0;i<480;i++)
            {
                w.Step((rng.Next(70)+1)*Day+rng.Next(0,86400));
                if(rng.Next(16)==0)
                {
                    var line=station[rng.Next(station.Length)];
                    w.SetHaven(line,w.CanSetHaven(line,1)?1:0);shared++;
                }
                else
                {
                    var command=(LakeControl)rng.Next(9);
                    int value=rng.Next(command switch{LakeControl.Policy=>4,LakeControl.Aim=>3,_=>2});
                    if(w.CanSetLake(command,value)){w.SetLake(command,value);local++;}
                }
                if(i%20==0)AuditHistory(w);
            }
            AuditHistory(w);
            var copy=Timeline.Copy(w);
            Check(local>0&&shared>0&&local+shared==w.NextCommandId-1&&w.AnnualDigests.SequenceEqual(copy.AnnualDigests)&&
                w.Digest()==copy.Digest(),"交叉干预后的年度历史或终点重演不符");
            proof.Mixed(seed,local,shared,w,copy);
        }
    }
    private static string CheckAll(Proof? proof)
    {
        var opening=World.LakeStory();var initial=opening.Lake!;
        long start=initial.Start;
        Check(opening.Paused&&opening.Seconds==start&&initial.Policy==3&&initial.Choices.Count==0&&
            initial.Assets.Count==0&&initial.Region.Population>0&&!opening.CanSetLake(LakeControl.Policy,4)&&
            !opening.CanSetLake(LakeControl.Aim,-1)&&!opening.CanSetLake(LakeControl.Aim,3),"故事未暂停在表决前或指令越界");
        var warm=Timeline.Copy(opening);var w=warm.Lake!;
        warm.SetLake(LakeControl.Policy,1);
        Advance(warm,start+342*Day,proof);
        Check(w.Segments==3&&w.Belt.Count==3&&w.Assets.Count(a=>a.Kind==LakePart.Belt&&a.Online>0)==3,
            "三段时期提前投用完整工业带");
        proof?.Power("三段初建",warm);
        Advance(warm,start+4*Year+20*Day,proof);
        Check(w.FirstLake==start+4*Year&&w.Region is {Lake:true,RoadBlocked:true,NewPort:false,OldPort:false}&&
            w.Flight is {Leg:LakeLeg.Waiting,Loaded:true,Arrived:0},"成湖前水热不足或旧港淹没后货物直接入库");
        int delivered=w.Delivered,aboard=w.InTransit;
        Advance(warm,start+4*Year+60*Day);
        Check(w.Relocated>w.FirstLake&&w.Region.NewPort&&w.Region.NewResidents>0&&w.Region.OldResidents==0&&
            w.Reroutes>0&&w.Delivered==delivered+aboard&&w.Moves.Any(x=>x.From==0&&x.To==1&&x.Person==warm.Haven!.Farmer),
            "迁居、改道或到港没有对应到原船和居民");
        warm.RunTo(start+10*Year);AuditHistory(warm);
        Check(w.Region is {Water:>50,Green:>60,Farm:true,Harvest:>0}&&w.Years[3].Water==0,"持续维护未出现农田或旱谷生水");
        var stop=Timeline.Copy(opening);var s=stop.Lake!;
        stop.SetLake(LakeControl.Policy,1);stop.SetLake(LakeControl.Sunset,1);stop.RunTo(start+10*Year);
        Check(s.Years.SequenceEqual(w.Years)&&!s.Power&&!s.Running&&!s.Sunset&&s.History.Count(a=>a.Kind=="Sunset")==1&&
            !stop.CanSetLake(LakeControl.Sunset,1),"第十年停机影响了既有历史，或预约重复触发");
        stop.RunTo(start+16*Year);AuditHistory(stop);
        Check(s.Receded>s.Relocated&&s.Region is {Lake:false,Farm:false,OldPort:true,NewPort:false,NewPortBuilt:true}&&
            s.Moves.Any(m=>m.From==1&&m.To==0)&&s.Assets.All(a=>!a.Powered),"停机后没有退湖、迁回或遗址");
        var natural=Timeline.Copy(opening);natural.SetLake(LakeControl.Policy,0);natural.RunTo(start+10*Year);
        var n=natural.Lake!;
        Check(n.Assets.Count==0&&n.Imported==0&&n.Flights.Count==0&&n.Region.Ice==n.Region.InitialIce&&
            n.Years.All(y=>y.Meter.Input==y.Meter.Light&&y.Meter.Powered==0&&!y.Lake&&y.Meter.Exposure==y.Meter.Unshielded),
            "无工程基线被改写");
        AuditHistory(natural);Controls(opening,proof);
        if(proof!=null)
        {
            foreach(var (name,world) in new[]{("自然",natural),("维持",warm),("停机",stop)})
            {
                world.RunTo(start+100*Year);AuditHistory(world);proof.Branch(name,world);
            }
            Check(w.Region.Lake&&!s.Region.Lake&&!n.Region.Lake&&w.Moves.Any(m=>m.Generation>=3&&m.To==1),
                "百年三线或旋城第三代迁入核对失败");
            IndependentSystems(proof);
            MixedControls(proof);
            proof.Write();
        }
        return $"原港 {w.Moves[0].Name} 第 {(w.Relocated-start)/Day} 天迁至新港，第 10 年湖水 {w.Years[18].Water} 份，停机线第 {(s.Receded-start)/Year} 年退湖。三段配电、光水气守恒、旱谷、干风、保护与复工通过。";
    }

    private sealed class Proof(string output)
    {
        private sealed class Csv(string header)
        {
            private readonly StringBuilder _text=new StringBuilder().AppendLine(header);
            internal void Row(params object[] values)
            {
                static string Cell(object v)=>"\""+(Convert.ToString(v,CultureInfo.InvariantCulture)??"").Replace("\"","\"\"")+"\"";
                _text.AppendLine(string.Join(",",values.Select(Cell)));
            }
            internal void Save(string path)=>File.WriteAllText(path,_text.ToString(),new UTF8Encoding(true));
        }
        private readonly Csv _years=new("历史,工程年,世界秒,冰线,冰量,水量,积温,岸线,成湖,宜居,作物,实际收成累计,人口,原港居民,新港居民,原港在用,新港在用,旧路阻断,植被,原生环境,修订号");
        private readonly Csv _meter=new("历史,工程年,世界秒,地区,有效秒,恒星输入,遮光,调入,调出含损耗,损耗,收到光量,未防护暴露,实际暴露,防护秒,磁暴秒,维持秒,取水累计,回收累计,逸散累计,融化累计,冻结累计,冰原余量,运输损耗累计,在途,已卸累计,存冰,液水,积温,湿度,云层,植被,大气,气藏,大气流失累计");
        private readonly Csv _trips=new("历史,船体,航次,批号,载荷,数量,预订秒,装船秒,出发秒,锁定秒,交割秒,原目的港,实际港,航段,损耗,在途,签收,未装配构件");
        private readonly Csv _moves=new("历史,世界秒,居民号,姓名,代次,原址,去向,旋城船票,缘由");
        private readonly Csv _energy=new("历史,工程年,世界秒,发电,用电,弃电,投用段数,产出累计,检修累计,决策");
        private readonly Csv _assets=new("历史,工程号,建造文明,天体,资产号,类别,区段,来源航次,投入材料,开工秒,投产秒,最近维护秒,维修次数,供电,状态");
        private readonly Csv _repairs=new("历史,世界秒,资产号,消耗备件,消耗原料气,任务");
        private readonly Csv _council=new("历史,世界秒,指定路线,实际路线,缺水,缺粮,维护,生态代价,撤离人数,候选,得分,可行,依据,决议");
        private readonly Csv _spans=new("起始秒含,结束秒不含,秒数,在役镜,指向,几何可达,湖盆入射,湖盆遮光,湖盆调入,湖盆受光,旱谷入射,旱谷调出,旱谷损耗,旱谷受光,磁暴,线圈,湖盆暴露,发电,消耗");
        private readonly Csv _grid=new("阶段,世界秒,已建段数,段号,资产,母线,走廊,支路供电,当前产率,已作业秒,累计产出");
        private readonly Csv _trials=new("试验,世界秒,实际路线,运行,镜片,照向,遮阳板,磁暴,线圈,极光,暴露,湖盆受光,积温,液水,成湖,旱谷受光,旱谷积温,旱谷液水,地表工业,环带工段");
        private readonly Csv _systems=new("恒星系号,恒星,种子,文明号,工程号,工程年,世界秒,工程起点秒,首次成湖秒,首次迁居秒,路线,湖水,冰量,原址人口,新址人口,岸线,投用段数,年度摘要,重演摘要,终点摘要,终点重演");
        private readonly Csv _mixed=new("干预种子,湖岸指令,旋城指令,总指令,核对工程年,世界秒,航次,迁居履历,已装资产,水量,存冰,备件,摘要,重演摘要");

        internal void System(World sector,World peer)
        {
            var p=sector.Lake!;
            string digest=sector.Digest(),replayed=peer.Digest();
            foreach(var y in p.Years.Where(y=>y.RegionId==0))
            {
                int i=(int)(y.At/Year)-1;
                _systems.Row(sector.SystemNumber,sector.SunName,sector.Seed,p.Owner,p.Id,y.Year,y.At,p.Start,p.FirstLake,
                    p.Relocated,y.Decision,y.Water,y.Ice,y.OldResidents,y.NewResidents,y.Shore,y.Segments,sector.AnnualDigests[i],
                    peer.AnnualDigests[i],digest,replayed);
            }
        }
        internal void Mixed(int seed,int local,int shared,World w,World copy)
        {
            var p=w.Lake!;
            _mixed.Row(seed,local,shared,local+shared,p.YearsElapsed,w.Seconds,p.Flights.Count,p.Moves.Count,
                p.Assets.Count,p.Region.Water,p.Region.Ice,p.Spares,w.Digest(),copy.Digest());
        }

        internal void Branch(string name,World world)
        {
            var p=world.Lake!;
            foreach(var y in p.Years)
            {
                var m=y.Meter;
                _meter.Row(name,y.Year,y.At,y.RegionId==0?"冰原":"旱谷",m.Seconds,m.Input,m.Shadow,m.Reflected,m.Diverted,m.Lost,
                    m.Light,m.Unshielded,m.Exposure,m.Protected,m.Storm,m.Powered,y.Taken,y.Recovered,y.Escaped,y.Melted,
                    y.Frozen,y.IceReserve,y.Loss,y.InTransit,y.Delivered,y.Ice,y.Water,y.Heat,y.Humidity,y.Cloud,y.Green,
                    y.Atmosphere,y.GasReserve,y.Leaked);
                if(y.RegionId!=0)continue;
                _years.Row(name,y.Year,y.At,y.IceLine,y.Ice,y.Water,y.Heat,y.Shore,y.Lake,y.Habitable,y.Crops,
                    y.Harvest,y.Population,y.OldResidents,y.NewResidents,y.OldPort,y.NewPort,y.RoadBlocked,y.Green,y.Native,y.Revision);
                _energy.Row(name,y.Year,y.At,m.Generated,m.Used,m.Discarded,y.Segments,y.Production,y.Maintenance,y.Decision);
            }
            foreach(var t in p.Flights)_trips.Row(name,p.Vessel,t.Id,t.Batch,t.Kind,t.Units,t.Ordered,t.LoadedAt,t.Departed,
                t.Locked,t.Arrived,t.Original,t.Destination,t.Leg,t.Loss,t.Cargo,t.Arrived>0?t.Units-t.Loss:0,t.PartsLeft);
            foreach(var m in p.Moves)_moves.Row(name,m.At,m.Person,m.Name,m.Generation,m.From,m.To,m.Flight,m.Reason);
            foreach(var a in p.Assets)_assets.Row(name,p.Id,p.Owner,p.Body,a.Id,a.Kind,a.Index+1,a.Flight,a.Parts,
                a.Started,a.Online,a.Serviced,a.Repairs,a.Powered,a.Stage);
            foreach(var s in p.Services)_repairs.Row(name,s.At,s.Asset,s.Parts,s.Gas,s.Reason);
            Choices(name,p);
        }
        internal void Choices(string name,LakeProgram p)
        {
            foreach(var c in p.Choices)foreach(var a in c.Candidates)_council.Row(name,c.At,c.Policy,c.Decision,c.Water,c.Food,
                c.Cost,c.Ecology,c.Evacuate,a.Policy,a.Score,a.Eligible,a.Reason,c.Reason);
        }
        internal void Interval(long begin,long end,LakeProgram p)
        {
            var a=p.Region;var b=p.Dry;
            _spans.Row(begin,end,end-begin,p.Mirrors,p.Aim,p.Facing,a.Input,a.Shadow,a.Reflected,a.Light,b.Input,b.Diverted,
                b.Lost,b.Light,p.Storm,p.CoilOn,a.Exposure,p.Generation,p.Use);
        }
        internal void Power(string step,World w)
        {
            var p=w.Lake!;
            foreach(var b in p.Belt)_grid.Row(step,w.Seconds,p.Segments,b.Id,b.Asset,b.Bus,b.Corridor,b.Powered,b.Output,b.Work,b.Production);
        }
        internal void Trial(string step,World w)
        {
            var p=w.Lake!;var a=p.Region;var b=p.Dry;
            _trials.Row(step,w.Seconds,p.Decision,p.Running,p.Mirrors,p.Aim,p.Shades,p.Storm,p.CoilOn,p.Aurora,a.Exposure,
                a.Light,a.Heat,a.Water,a.Lake,b.Light,b.Heat,b.Water,p.SurfaceIndustry,p.Segments);
        }
        internal void Write()
        {
            Directory.CreateDirectory(output);
            foreach(var (name,table) in new[]{("三线百年",_years),("分区环境",_meter),("航次",_trips),("迁居",_moves),("供电",_energy),
                ("资产",_assets),("维护",_repairs),("议会",_council),("照射时段",_spans),("区段停电",_grid),("对照试验",_trials),
                ("三恒星自然发展",_systems),("交叉干预",_mixed)})
                table.Save(Path.Combine(output,name+".csv"));
        }
    }
}
