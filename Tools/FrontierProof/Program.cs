using Cosmos.Core;
using System.Globalization;
using System.Text;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
const long Day = World.DaySeconds, Year = World.YearSeconds;
var dir = Path.GetFullPath(args[0]);
Directory.CreateDirectory(dir);
void Confirm(bool test, string label)
{
    if(!test) throw new InvalidOperationException(label);
}
var utf8 = new UTF8Encoding(true);
void Write(string name, IEnumerable<string> rows) => File.WriteAllLines(Path.Combine(dir,name+".csv"),rows,utf8);
string Safe(string s) => s.Replace(',', '，').Replace('\r',' ').Replace('\n',' ');
string Name(World w,int r) => r<0?"—":w.Regions(2)[r].Name;
var start = FrontierStory.Start();
var store = new SaveStore(Path.Combine(dir,"矿镇样档"));
var slots = store.List().Where(x=>!x.IsBackup).ToArray();
var root = slots.SingleOrDefault(s=>s.Name=="矿镇 · 勘察前")??store.Save(start,"矿镇 · 勘察前");
Confirm(store.Load(root).Digest()==start.Digest(),"起点与既有样档不同，请单独保存该规则的样档。");
int motherId=start.Place(0,0)!.Id;
var labels = new[]{"A 自然发展","B 矿场封路","C 异地封路"};
var table = new List<string>{"分支,已结算年,母城编号,母城人口,母城余粮,母城余矿,母城产业,母城选择,迁出,队伍,队员,目的地号,目的地,新城编号,新城人口,新城余粮,新城产业,本文明在住,本文明在途,本文明总人口,母城原因"};
var bills = new List<string>{"分支,队号,文明,星球,原乡,落点,出发年,入籍年,人数,口粮,耗粮,入库,工具,消耗,退回,结局,新城编号"};
var log = new List<string>{"分支,模拟秒,年,文明,星球,地区,城号,队号,类型,说明"};
var survey = new List<string>{"分支,母城,落点,水量,木矿,容纳,路程天,风险,得分,可选,取舍"};
var books = new List<string>{"分支,年,期初世界人口,出生,死亡,期末在住,期末在途,期末总人口,活跃聚落,累计旧址,期末摘要"};
var routes = new World[3];
var outcomes=new List<string>[] {new(),new(),new()};
int found=0, split=-1;
for(int i=0;i<3;i++)
{
    var parent=slots.SingleOrDefault(s=>s.Name==labels[i])??store.Fork(root,labels[i]);
    var w=routes[i]=Timeline.ReplayAt(store.Load(parent),start.Seconds,0);
    Confirm(w.Digest()==start.Digest()&&parent.ParentRevisionId==root.RevisionId,"同源重演");
    if(i==1)Confirm(FrontierStory.Change(w),"矿场通路无法关闭");
    if(i==2)Confirm(w.SetRoadClosed(1,1,0,true),"异地对照通路不可用");
    var a=labels[i].Substring(0,1);
    foreach(var s in w.Survey(0,0))
        survey.Add($"{a},{motherId},{Name(w,s.RegionId)},{s.Water},{s.Resources},{s.Capacity},{s.Distance},{s.Risk},{s.Score},{s.Available},{Safe(s.Reason)}");
    int target=-1;
    World? ending=null;
    for(int n=0;n<14;n++)
    {
        int opening=w.Civilizations.Sum(c=>c.Population);
        var report=w.FinishYear();
        if(n==5)ending=Timeline.Copy(w);
        var first=report.Rows.FirstOrDefault(r=>r.CivId==0&&r.RegionId==0);
        var trip=w.Expeditions.FirstOrDefault(t=>t.ParentId==motherId);
        if(trip!=null && target<0)target=trip.Target;
        var origin=w.Place(0,0);
        var dest=target<0?null:w.Place(0,target);
        var civ=w.Civilizations[0];
        int resident=w.Settlements.Where(s=>s.CivId==0).Sum(s=>s.Population);
        int away=w.Expeditions.Where(s=>s.CivId==0).Sum(s=>s.People);
        int home=w.Settlements.Sum(s=>s.Population),outdoors=w.Expeditions.Sum(t=>t.People);
        int births=report.Rows.Sum(s=>s.Births),deaths=report.Rows.Sum(s=>s.Deaths);
        Confirm(home+outdoors==opening+births-deaths && w.Civilizations.Sum(x=>x.Population)==home+outdoors &&
            resident+away==civ.Population && outdoors==w.PioneerPopulation,$"人口去向 {a} {report.Year}");
        Confirm(report.Rows.All(r=>r.Outgoing<=r.Population*3/10 && r.Remaining>=0 &&
            (r.Population>0 || r.Harvest==0)),"迁出超限、余粮为负或落点提前收成");
        Confirm(w.Places.Count(x=>x.Active)==w.Settlements.Count && w.Places.Select(s=>s.Id).Distinct().Count()==w.Places.Count,"地点登记或旧址编号重复");
        var choice=first?.Choice;
        outcomes[i].Add((choice?.Kind??"无")+":"+(first?.TargetId??-1)+":"+(first?.Outgoing??0));
        if(dest?.ParentId==motherId && i==0 && found==0)found=report.Year;
        table.Add($"{a},{report.Year},{origin?.Id??0},{origin?.Population??0},{origin?.Stock??0},{w.Resources(2,0).Ore},{origin?.Trade.Label()??"旧址"},{choice?.Name??"—"},{first?.Outgoing??0},{trip?.Id??0},{trip?.People??0},{target},{Name(w,target)},{dest?.Id??0},{dest?.Population??0},{dest?.Stock??0},{dest?.Trade.Label()??"—"},{resident},{away},{civ.Population},{Safe(choice?.Reason??"")}");
        books.Add($"{a},{report.Year},{opening},{births},{deaths},{home},{outdoors},{home+outdoors},{w.Settlements.Count},{w.Places.Count(s=>!s.Active)},{w.Digest()}");
    }
    foreach(var b in w.FrontierBalances)
    {
        if(b.EndYear>0)Confirm(b.Food==b.FoodUsed+b.FoodDelivered && b.Tools==b.ToolsUsed+b.ToolsReturned &&
            b.FoodDelivered>=0 && b.ToolsReturned>=0 && b.FoodUsed>=0 && b.ToolsUsed>=0,"补给收支不平");
        bills.Add($"{a},{b.TripId},{b.CivId},{b.PlanetId},{b.Origin},{b.Target},{b.DepartYear},{b.EndYear},{b.People},{b.Food},{b.FoodUsed},{b.FoodDelivered},{b.Tools},{b.ToolsUsed},{b.ToolsReturned},{b.Result},{b.NewPlaceId}");
    }
    foreach(var e in w.FrontierLog)
        log.Add($"{a},{e.Seconds},{e.Year},{e.CivId},{e.PlanetId},{e.RegionId},{e.PlaceId},{e.TripId},{e.Kind},{Safe(e.Text)}");
    // The playable story stops six years after the split. Keep matching saves,
    // and report a further eight years of changes separately in the annual ledger.
    if(parent.Seconds==start.Seconds)parent=store.Save(ending!,parent.Name,parent.Id,parent.RevisionId);
    var check=store.Load(parent);
    Confirm(check.Digest()==ending!.Digest(),"演示第六年与磁盘档案不一致");
    Console.WriteLine($"PLAYABLE_{a} digest={check.Digest()}");
    check.Step(8*Year);
    Confirm(check.Digest()==w.Digest()&&check.FrontierBalances.SequenceEqual(w.FrontierBalances)&&
        check.AnnualDigests.SequenceEqual(w.AnnualDigests),"分支落盘不一致");
    Console.WriteLine($"ROUTE {a} start={root.Id} slot={parent.Id} first={outcomes[i][0]} crews={w.FrontierBalances.Count} towns={w.Places.Count} digest={w.Digest()}");
}
Write("矿镇逐年对照",table);
Write("拓荒队收支",bills);
Write("拓荒记录",log);
Write("勘察比较",survey);
Write("世界人口核对",books);
for(int n=0;n<outcomes[0].Count;n++) if(outcomes[0][n]!=outcomes[1][n]){split=n;break;}
Confirm(split>=0 && found>0 && outcomes[0][split]==outcomes[2][split] && routes[0].FrontierBalances.Any(t=>t.Origin==0 && t.CivId==0 && t.NewPlaceId>0),
    "矿镇未出现自然分歧、独立建城或阴性对照改变了决定");
Console.WriteLine($"MINING_PAIR_OK opening={start.Year} mother={motherId} ore={start.Resources(2,0).Ore} split={start.Year+split} A={outcomes[0][split]} B={outcomes[1][split]} C={outcomes[2][split]} founded={found}");

var traces=new List<string>{"年,逐日,快进,访问地图,世界人口,在途,在住城镇,旧址"};
var towns=new List<string>{"年,编号,母城,文明,星球,地区,地名,创建,停止,人数,余粮,产业,余矿,可采木,流域余水,草场,鱼群,原因"};
var closedTowns=new List<string>{towns[0]};
var closedYears=new List<string>{"年,世界人口,在途,在住城镇,旧址,摘要"};
var counter=FrontierStory.Create();
var day=FrontierStory.Create();
var fast=FrontierStory.Create();
var map=FrontierStory.Create();
fast.Step(100*Year);
long audits=0;
for(int i=0;i<100;i++)
{
    int opening=map.Civilizations.Sum(c=>c.Population);
    for(int d=0;d<365;d++)day.Step(Day);
    for(int k=0;k<4;k++)
    {
        map.Step(k==3?92*Day-1:91*Day);
        var pre=map.Digest();
        foreach(var t in map.Settlements)
        {
            _=map.Survey(t.CivId,t.RegionId);
            _=map.Place(t.CivId,t.RegionId);
        }
        _=map.Expeditions;
        _=map.Forecast();
        Confirm(map.Digest()==pre,"观察改变世界");
        for(int p=1;p<=3;p++)for(int j=0;j<12;j++)
        {
            var r=map.Resources(p,j);var sibling=map.Resources(p,j^1);
            Confirm(r.OpeningForest+r.Regrown==r.Forest+r.Felled && r.OpeningOre==r.Ore+r.Mined &&
                r.OpeningWater+r.Rain==r.Draw+r.Water && r.OpeningFish+r.Recovery==r.Catch+r.Fish &&
                r.LocalDraw+sibling.LocalDraw==r.Draw && r.LocalLanded+sibling.LocalLanded+r.AtSea+sibling.AtSea==r.Catch,
                $"自然资源守恒 年{i+1} 季{k} 星{p} 地区{j}");
            audits++;
        }
    }
    map.Step(1);
    var rep=map.Reports[i];
    int total=map.Civilizations.Sum(c=>c.Population);
    Confirm(total==map.Settlements.Sum(s=>s.Population)+map.PioneerPopulation &&
        total==opening+rep.Rows.Sum(x=>x.Births-x.Deaths),"百年人口收支");
    Confirm(day.AnnualDigests[i]==fast.AnnualDigests[i] && day.AnnualDigests[i]==map.AnnualDigests[i] &&
        day.Digest()==map.Digest(),$"三路重演在第 {i+1} 年不一致");
    traces.Add($"{i+1},{day.AnnualDigests[i]},{fast.AnnualDigests[i]},{map.AnnualDigests[i]},{total},{map.PioneerPopulation},{map.Settlements.Count},{map.Places.Count(x=>!x.Active)}");
    if(i==FrontierStory.OpeningYear-1)
        Confirm(counter.Digest()==start.Digest() && FrontierStory.Change(counter),"百年地图分支");
    int previousCount=counter.Civilizations.Sum(c=>c.Population);
    var closedReport=counter.FinishYear();
    int bCount=counter.Civilizations.Sum(c=>c.Population);
    Confirm(bCount==previousCount+closedReport.Rows.Sum(r=>r.Births-r.Deaths) &&
        bCount==counter.PioneerPopulation+counter.Settlements.Sum(h=>h.Population),"封路百年人口");
    if(i<FrontierStory.OpeningYear-1)Confirm(map.Digest()==counter.Digest(),"干涉前两图不同");
    if(i+1==FrontierStory.OpeningYear+13)Confirm(map.Digest()==routes[0].Digest() &&
        counter.Digest()==routes[1].Digest(),"百年对照偏离同源历史");
    closedYears.Add($"{i+1},{bCount},{counter.PioneerPopulation},{counter.Settlements.Count},{counter.Places.Count(x=>!x.Active)},{counter.Digest()}");
    foreach(var (history,places) in new[]{(map,towns),(counter,closedTowns)})
    foreach(var t in history.Places)
    {
        var r=history.Resources(t.PlanetId,t.RegionId);
        places.Add($"{i+1},{t.Id},{t.ParentId},{t.CivId},{t.PlanetId},{t.RegionId},{history.Regions(t.PlanetId)[t.RegionId].Name},{t.Founded},{t.Ended},{t.Population},{t.Stock},{t.Trade.Label()},{r.Ore},{r.Forest},{r.Water},{r.Pasture},{r.Fish},{Safe(t.Reason)}");
    }
}
Confirm(fast.Digest()==map.Digest(),"最终摘要");
Write("百年摘要",traces);
Write("百年聚落图",towns);
Write("封路百年聚落图",closedTowns);
Write("封路百年摘要",closedYears);
Confirm(Timeline.Copy(counter).Digest()==counter.Digest(),"封路百年重演不符");
Console.WriteLine($"CENTURY_B_OK years=100 places={counter.Places.Count} digest={counter.Digest()}");
Console.WriteLine($"CENTURY_OK years=100 land_audits={audits} balances={map.FrontierBalances.Count} places={map.Places.Count} digest={map.Digest()}");
var tide=new World(FrontierStory.Seed,CivSettings.FarTide with { Ecological=true,Frontier=true });
tide.Step(120*Year);
Console.WriteLine($"ENDURANCE_RULES {tide.Digest()} radio={tide.RadioHistory.Count} messages={tide.Messages.Count}");
FrontierSweep.Run();
