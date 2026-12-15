using Cosmos.Core;

internal static partial class Program
{
    private static readonly List<string> Registry=[],Memoirs=[],Duties=[],Census=[];

    private static void InspectFamily(World a,World b)
    {
        var founder=a.Person(1)!;
        var child=a.ChildrenOf(founder.Id).First();
        var third=a.ChildrenOf(child.Id).First();
        Require(a.Digest()==b.Digest() && a.People.SequenceEqual(b.People) &&
            a.WorkHistory.SequenceEqual(b.WorkHistory) && a.Biographies.SequenceEqual(b.Biographies) &&
            a.FamilyBooks.SequenceEqual(b.FamilyBooks),"跟随改变居民历史");
        Require(a.Biographies.Any(e=>e.Year==6 && e.Person==founder.Id && e.Kind=="Move" && e.Region==4) &&
            a.WorkHistory.Any(d=>d.Person==third.Id && d.Kind==7 && d.Days>0) &&
            a.Places.Any(t=>t.Id==founder.FirstHome && t.Ended==18) && founder.Died==57,"三代与故居");
        Console.WriteLine($"KIN_OK family={founder.Name}/{child.Name}/{third.Name} migration=6 abandoned=18 death=57 generation={third.Generation} births={a.FamilyBooks.Sum(e=>e.NamedBorn)} deaths={a.FamilyBooks.Sum(e=>e.NamedDied)} duty={a.WorkHistory.Count} same=True");
    }
    private static void AuditFamily(string label,World w)
    {
        if(!w.HasFamilies)return;
        Require(w.People.Select(p=>p.Worker).Distinct().Count()==w.People.Count &&
            !w.WorkHistory.GroupBy(r=>(r.Worker,r.Year)).Any(g=>g.Count()>1) &&
            !w.WorkHistory.GroupBy(r=>(r.Place,r.Kind,r.Post,r.Year)).Any(g=>g.Count()>1),"工号或岗位重复");
        foreach(var p in w.People)
        {
            Require(p.Father<p.Id && p.Mother<p.Id && (p.Partner==0 || w.Person(p.Partner)?.Partner==p.Id),"亲属关系");
            Registry.Add(Row(label,p.Id,p.Name,p.Worker,p.Family,p.Generation,p.Born,p.Died,p.FirstHome,p.Home,
                p.Partner,p.Mother,p.Father,p.Children,p.LastWorkplace,p.LastTrade,p.Service,p.Delivered));
        }
        foreach(var e in w.Biographies)
            Memoirs.Add(Row(label,e.Id,e.Year,e.At,e.Person,e.Worker,e.Office,e.Planet,e.Region,e.Home,e.Relative,e.Kind,e.Text));
        foreach(var d in w.WorkHistory)
        {
            Require((!d.Sick || d.Days==0 && d.Delivered==0) && w.Person(d.Person)?.Worker==d.Worker,"病休或工号错配");
            Duties.Add(Row(label,d.Year,d.Person,d.Worker,d.Place,d.Office,d.Region,d.Kind,d.Post,d.Days,d.TotalDays,d.Delivered,d.Driver,d.Sick));
        }
        foreach(var e in w.FamilyBooks)
        {
            Require(e.NamedBorn<=e.Births && e.NamedDied<=e.Deaths && e.NamedHome<=e.Closing &&
                e.NamedArrivals<=e.Arrivals && e.NamedDepartures<=e.Departures,"实名人口超出地区账");
            Census.Add(Row(label,e.Year,e.Planet,e.Office,e.Region,e.Opening,e.Births,e.Deaths,e.Arrivals,e.Departures,
                e.Closing,e.NamedBorn,e.NamedDied,e.NamedArrivals,e.NamedDepartures,e.NamedHome));
        }
    }
    private static void WriteFamily()
    {
        Write("家谱","世界,人物,姓名,工号,家庭,代数,出生年,死亡年,故居,末次住处,伴侣,母亲,父亲,子女数,最后工作地,最后岗位,累计出勤天,累计运量",Registry);
        Write("人物逐年","世界,事件,年,模拟秒,人物,工号,政区,星球,地区,住所,相关人,类型,事由",Memoirs);
        Write("逐岗出勤","世界,年,人物,工号,聚落,政区,地区,设施,岗位,出勤天,累计天,本年运量,司机,病休",Duties);
        Write("逐城人口","世界,年,星球,政区,地区,期初,出生,死亡,迁入,迁出,期末,具名出生,具名死亡,具名迁入,具名迁出,具名在住",Census);
    }
}
