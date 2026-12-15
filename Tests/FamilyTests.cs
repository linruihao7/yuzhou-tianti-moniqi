using Cosmos.Core;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static string KinFollow()
    {
        using var folder=new DiskCase();
        var a=Story(StoryMap.Household).Create(false);
        var b=Story(StoryMap.Household).Create(true);
        var tracker=new FamilyAlbum(folder.Root,a);
        var founder=a.People[0];var h=a.Digest();
        tracker.Set(a,founder.Id,true);
        Check(tracker.Marked(a).Single()==founder && !tracker.Marked(b).Any(),"收藏只属于观察分支");
        var first=a.Industry(0,0,0)!.Workers.Single(w=>w.Id==founder.Worker);
        Check(first.Name==founder.Name && first.Role=="伐木工" && a.PersonAtWork(first.Id)==founder,"姓名对应真实班组");
        tracker.Set(a,founder.Id,false);Equal(h,a.Digest(),"关注、取消不改变模拟");
        tracker.Set(a,founder.Id,true);
        b.RunTo(100*Year);
        for(int i=0;i<100;i++)
        {
            var person=a.Person(founder.Id)!;
            if(person.Alive && person.Kind>=0)_=a.Industry(person.Office,person.Region,person.Kind);
            _=a.Descendants(person.Id).ToArray();
            var r=a.FinishYear();
            Check(r.Rows.Select(x=>(x.Births,x.Deaths,x.Incoming,x.Outgoing,x.Harvest)).SequenceEqual(
                b.Reports[i].Rows.Select(x=>(x.Births,x.Deaths,x.Incoming,x.Outgoing,x.Harvest))),"出生、死亡、迁徙、产量一致");
            Equal(a.AnnualDigests[i],b.AnnualDigests[i],"关注对照逐年一致");
        }
        var slot=folder.Store.Save(a,"一个家庭");
        var loaded=folder.Store.Load(slot);
        Check(new FamilyAlbum(folder.Root,loaded).Marked(loaded).Single()==a.Person(1) &&
            a.Digest()==b.Digest() && a.WorkHistory.SequenceEqual(b.WorkHistory),"收藏独立于模拟并可回查");
        return $"工号 {first.Id}，伐木工{first.Name}。百年关注、未关注逐年同摘要，读档后仍可查看收藏的生平，另一世界无此收藏。";
    }

    private static string KinCensus()
    {
        int years=0,named=0;
        foreach(var mode in new[]{CivSettings.Household,CivSettings.Partnership.Extend(4),
                     CivSettings.FarTide.Extend(4),CivSettings.River.Extend(4,StoryMap.River)})
        {
            var w=new World(Seed,mode);
            for(int i=0;i<100;i++)
            {
                int start=w.Civilizations.Sum(c=>c.Population);
                var r=w.FinishYear();
                Equal(start+r.Rows.Sum(t=>t.Births-t.Deaths),w.PioneerPopulation+w.Settlements.Sum(t=>t.Population),"含营地在途人口");
                foreach(var line in w.FamilyBooks.TakeLast(r.Rows.Count))
                {
                    var entry=r.Rows.Single(t=>t.CivId==line.Office && t.RegionId==line.Region);
                    Check(entry.Births==line.Births && entry.Deaths==line.Deaths &&
                          line.Opening+line.Births-line.Deaths+line.Arrivals-line.Departures==line.Closing &&
                          line.NamedHome<=line.Closing && line.NamedArrivals<=entry.Incoming && line.NamedDepartures<=entry.Outgoing,
                          "地区年报与具名人口");
                    Equal(line.NamedBorn,w.Biographies.Count(e=>e.Kind=="Birth" && e.Year==r.Year &&
                        e.Office==line.Office && e.Region==line.Region),"具名新生儿");
                    Equal(line.NamedDied,w.Biographies.Count(e=>e.Kind=="Death" && e.Year==r.Year &&
                        e.Office==line.Office && e.Region==line.Region),"具名离世");
                }
                Check(w.People.Where(p=>p.Alive && p.Journey==0).All(c=>w.Place(c.Office,c.Region)?.Id==c.Home),"无悬空住址");
                years++;
            }
            Check(w.People.Select(e=>e.Worker).Distinct().Count()==w.People.Count,"工号终身唯一");
            foreach(var child in w.People.Where(c=>c.Father>0))
            {
                Check(child.Father!=child.Mother && child.Father<child.Id && child.Mother<child.Id,"亲属拓扑无环");
                foreach(int parent in new[]{child.Father,child.Mother})
                {
                    var p=w.Person(parent)!;
                    Check(child.Born-p.Born>=20 && (p.Alive || p.Died>=child.Born) && w.ChildrenOf(p.Id).Contains(child),"出生顺序");
                }
                named++;
            }
        }
        Check(named>=5,"多个家庭实际繁衍");
        return $"四种开局合计 {years} 个年度，核对 {named} 个具名出生、当地人口与途中营地，亲属关系无环。";
    }
    private static string KinShifts()
    {
        var w=Story(StoryMap.Household).Create(false);
        int worker=w.People.First().Worker;
        w.RunTo(2*Year);
        var lead=w.PersonAtWork(worker)!;
        Check(lead.Service>0 && lead.Kind==0 && lead.Partner>0 && w.ChildrenOf(lead.Id).Any(),"伐木出勤、成家、子女");
        w.RunTo(6*Year);
        var after=w.PersonAtWork(worker)!;
        Check(w.Industry(after.Office,after.Region,1)==null,"到家当天还没有开工");
        w.Step(4*Day);
        var farm=w.Industry(after.Office,after.Region,1)!.Workers.Single(t=>t.Id==worker);
        Check(after.Kind==1 && after.Region==4 && after.Home!=lead.Home && after.Service>=lead.Service &&
            farm.Skill==after.Skill && w.Person(lead.Partner)!.Home==after.Home &&
            w.ChildrenOf(lead.Id).All(c=>c.Home==after.Home),"一家人同地迁入、工龄随人");
        w.RunTo(100*Year);
        Check(w.WorkHistory.GroupBy(p=>(p.Year,p.Worker)).All(g=>g.Count()==1) &&
            w.WorkHistory.GroupBy(p=>(p.Year,p.Place,p.Kind,p.Post)).All(g=>g.Count()==1),"同年同工号及同岗位不可重复计工");
        Check(w.WorkHistory.Where(x=>x.Sick).All(x=>x.Days==0 && x.Delivered==0) &&
            w.Biographies.Any(e=>e.Person==1 && e.Kind=="Sick") && w.Biographies.Any(e=>e.Person==1 && e.Kind=="Return") &&
            w.Biographies.Any(e=>e.Kind=="Idle"),"病休、复工和空岗");
        foreach(var p in w.People)
        {
            var duties=w.WorkHistory.Where(d=>d.Person==p.Id).ToArray();
            if(duties.Length>0)
                Equal(duties[0].TotalDays-duties[0].Days+duties.Sum(d=>(long)d.Days),p.Service,"累计只入一次");
        }
        return $"工号 {worker} 于第 3 年转农庄，第 6 年随家人迁至南谷。核对 {w.WorkHistory.Count} 条年度岗位，病休零工分、复岗工龄连续。";
    }
    private static string KinInheritance()
    {
        var w=Story(StoryMap.Household).Create(false);
        w.RunTo(57*Year);
        var p=w.Person(1)!;var child=w.ChildrenOf(p.Id).Single();
        var third=w.ChildrenOf(child.Id).Single();
        Check(!p.Alive && p.Died==57 && child.Alive && third.Generation==3 && third.Alive &&
            w.Descendants(1).Contains(third) && w.Places[p.FirstHome-1].Ended==18 &&
            w.Biographies.Any(e=>e.Person==third.Id && e.Kind=="Job"),"旧居、三代与后代岗位");
        var alone=w.People.First(m=>!m.Alive && m.Children==0);
        Check(!w.Descendants(alone.Id).Any() && w.Biographies.Any(e=>e.Person==alone.Id && e.Kind=="Death"),"无后代仍保留生平");
        return $"{p.Name}、{child.Name}、{third.Name} 三代可互查。旧址第 18 年废弃，始祖第 57 年离世。另核实 {alone.Name} 无后代。";
    }
    private static string KinReplay()
    {
        using var disk=new DiskCase();
        var s=Story(StoryMap.Household);
        var sample=s.Create(false);
        long[] cuts=[0,Year-1,Year,2*Year,3*Year,6*Year-1,6*Year,15*Year,18*Year,24*Year,40*Year,57*Year-1,57*Year];
        var final=s.Create(false);final.Step(58*Year);
        foreach(long t in cuts)
        {
            sample.RunTo(t);
            var c=disk.Store.Load(disk.Store.Save(sample,"林场三代"));
            Check(sample.Digest()==c.Digest() && sample.People.SequenceEqual(c.People) &&
                sample.Biographies.SequenceEqual(c.Biographies) && sample.WorkHistory.SequenceEqual(c.WorkHistory),"家庭与班组断点一致");
            c.RunTo(58*Year);
            Check(final.Digest()==c.Digest() && final.Biographies.SequenceEqual(c.Biographies),"生平事件、姓名和编号可重演");
        }
        var previous=Story(StoryMap.River).Create(false);
        previous.RunTo(18*Year);
        var original=disk.Store.Save(previous,"旧四方");
        var branch=disk.Store.Load(disk.Store.ImportChapter(disk.Store,original,"新家族",4));
        Check(branch.Rules=="K1.0" && branch.People.Any() && previous.AnnualDigests.SequenceEqual(branch.AnnualDigests)
            && previous.Settlements.SequenceEqual(branch.Settlements) && previous.Dispatches.SequenceEqual(branch.Dispatches)
            && branch.CouncilLog.SequenceEqual(previous.CouncilLog),"年初接续外交版");
        branch.Step(12*Year);
        Equal(branch.Digest(),Timeline.Copy(branch).Digest(),"接续后跨过并回仍能重演");
        return $"{cuts.Length} 个实盘断点到第 58 年重演逐条相同。另将自治中的外交档接续为家族分支，保留原信和全部年账。";
    }
}
