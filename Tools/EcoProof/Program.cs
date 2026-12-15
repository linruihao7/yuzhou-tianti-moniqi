using Cosmos.Core;
using System.Globalization;
using System.Text;

CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
const long Day=World.DaySeconds,Year=World.YearSeconds;
var root=Path.GetFullPath(args[0]);
Directory.CreateDirectory(root);
var folder=Path.Combine(root,"林场样档");
var disk=new SaveStore(folder);
var encoding=new UTF8Encoding(true);
var origin=new World(20261212,CivSettings.Partnership with { Ecological=true });
origin.Step(2*Year);
var prior=disk.List().Where(s=>!s.IsBackup).ToArray();
SaveSlot Sample(string name,Func<SaveSlot> create) =>
    prior.SingleOrDefault(s=>s.Name==name)??create();
var start=Sample("林场 · 封路之前",()=>disk.Save(origin,"林场 · 封路之前"));
if(disk.Load(start).Digest()!=origin.Digest())throw new Exception("样档来自其他规则，请另选目录");
var titles=new[]{"甲 · 始终通行","乙 · 满仓后复通"};
var slots=titles.Select(name=>Sample(name,()=>disk.Fork(start,name))).ToArray();
var paths=slots.Select(s=>Timeline.ReplayAt(disk.Load(s),origin.Seconds,0)).ToArray();
var b=paths[1];
if(!b.SetRoadClosed(0,0,0,true))throw new Exception("无法封路");
var trace=new List<string>{"分支,相对日,年,日,已封路,可采,幼林,树桩,已成熟,已采伐,场存,车载,已进城,累计满仓天,峰值,工号,车程"};
int full=-1,release=-1,arrive=-1,split=-1,previous=0,days=0;
var books=new[]{new Book(),new Book()};
for(int d=0;d<=5*365+90;d++){
    if(d!=0)foreach(var w in paths)w.Step(Day);
    var y=b.Industry(0,0,0)!;
    if(full<0 && y.Stock>=y.Capacity)full=d;
    if(release<0 && (full>=0?d==full+90:d==4*365)){
        if(!b.SetRoadClosed(0,0,0,false))throw new Exception("无法复通");
        release=d;
    }
    foreach(int i in new[]{0,1}){
        var w=paths[i];var s=w.Industry(0,0,0)!;var r=w.Resources(2,0);
        var z=books[i];
        if(d>0 && w.Day==1){
            z.Made+=s.LastProduced;z.Received+=s.LastDelivered;z.Full+=s.LastFullSeconds;
            z.Peak=Math.Max(z.Peak,s.LastPeakStock);
        }
        z.Peak=Math.Max(z.Peak,s.PeakStock);
        z.Goods=(z.Made+s.Produced,s.Stock,s.Load,z.Received+s.Delivered);
        var g=z.Goods;
        if(g.made+origin.Industry(0,0,0)!.Stock+origin.Industry(0,0,0)!.Load!=g.stock+g.load+g.received ||
            origin.Resources(2,0).Forest+r.TotalRegrown-origin.Resources(2,0).TotalRegrown!=r.Forest+g.made)
            throw new Exception($"分支累计不平 {i} {d}");
        trace.Add($"{(i==0?"甲":"乙")},{d},{w.Year},{w.Day},{s.Closed},{r.Forest},{r.Saplings},{r.Stumps},{r.TotalRegrown},{g.made},{g.stock},{g.load},{g.received},{(z.Full+s.FullSeconds)/Day:F5},{z.Peak},{s.Workers[0].Id},{s.Trip:F4}");
    }
    if(split<0 && books[0].Goods!=books[1].Goods)split=d;
    if(d==release)previous=books[1].Goods.received;
    if(release>=0 && d>release && arrive<0 && books[1].Goods.received>previous)arrive=d;
    days=d;
    if(release>=0 && d>=release+365)break;
}
File.WriteAllLines(Path.Combine(root,"林场逐日对照.csv"),trace,encoding);
Console.WriteLine($"PAIR full={full} release={release} arrival={arrive} split={split} duration={days} origin={origin.Digest()}");
foreach(int i in new[]{0,1}){
    var w=paths[i];
    Console.WriteLine(trace[trace.Count-2+i]);
    var saved=slots[i];
    if(saved.Seconds==origin.Seconds)saved=disk.Save(w,saved.Name,saved.Id,saved.RevisionId);
    var restored=disk.Load(saved);
    if(restored.Digest()!=w.Digest()||!restored.AnnualDigests.SequenceEqual(w.AnnualDigests)||
        saved.ParentRevisionId!=start.RevisionId)throw new Exception("分支重放失败");
    Console.WriteLine($"BRANCH_{i} {saved.Id} {w.Digest()}");
}
if(split<1||full<=split||release!=full+90||arrive<=release||books[1].Full+b.Industry(0,0,0)!.FullSeconds<90*Day)
    throw new Exception("分支未呈现完整过程");
var lines=new List<string>{"年,地区,林初,成熟,采伐,林末,幼林,矿初,开采,矿末,水初,雨雪,总用水,本区取水,水末,草场,鱼初,休养,捕捞,本区捕捞,已卸鱼,鱼末,本区收成,人口"};
var actual=new World(20261212,CivSettings.Partnership with {Ecological=true});
var hashes=new List<string>{"年,逐日摘要,快进摘要,访问地图摘要"};
var fast=Timeline.Copy(actual);var day=Timeline.Copy(actual);fast.Step(100*Year);
int empty=0,failed=0,restoredWater=0;
for(int i=0;i<100;i++){
    for(int j=0;j<365;j++)day.Step(Day);
    actual.Step(Year-1);
    var forecast=actual.Forecast();
    for(int p=1;p<=3;p++)for(int region=0;region<12;region++){
        var r=actual.Resources(p,region);
        var t=actual.Resources(p,region^1);
        if(r.Forest+r.Felled!=r.OpeningForest+r.Regrown||r.Ore+r.Mined!=r.OpeningOre ||
            r.Water+r.Draw!=r.OpeningWater+r.Rain||r.Fish+r.Catch!=r.OpeningFish+r.Recovery||
            r.LocalDraw+t.LocalDraw!=r.Draw||r.LocalLanded+t.LocalLanded!=r.Catch||
            Math.Min(Math.Min(r.Stumps,r.Forest),Math.Min(r.Water,r.Ore))<0||r.Fish<0)
            throw new Exception($"守恒异常 {i} {p} {region}");
        if(p!=2 || region>1)continue;
        if(r.Ore==0)empty++;
        if(r.LocalDraw<r.LocalNeed)failed++;
        if(r.Water>r.OpeningWater)restoredWater++;
        var pop=forecast.Rows.Where(s=>s.RegionId==region && s.PlanetId==p);
        lines.Add($"{i+1},{region},{r.OpeningForest},{r.Regrown},{r.Felled},{r.Forest},{r.Saplings},{r.OpeningOre},{r.Mined},{r.Ore},{r.OpeningWater},{r.Rain},{r.Draw},{r.LocalDraw},{r.Water},{r.Pasture},{r.OpeningFish},{r.Recovery},{r.Catch},{r.LocalCatch},{r.LocalLanded},{r.Fish},{pop.Sum(x=>x.Harvest)},{pop.Sum(x=>x.FinalPopulation)}");
    }
    actual.Step(1);
    if(day.AnnualDigests[i]!=fast.AnnualDigests[i]||day.AnnualDigests[i]!=actual.AnnualDigests[i])throw new Exception("百年摘要不符");
    hashes.Add($"{i+1},{day.AnnualDigests[i]},{fast.AnnualDigests[i]},{actual.AnnualDigests[i]}");
}
File.WriteAllLines(Path.Combine(root,"百年摘要.csv"),hashes,encoding);
File.WriteAllLines(Path.Combine(root,"白湾石脊年账.csv"),lines,encoding);
Console.WriteLine($"BUDGET_OK audits=3600 depleted={empty} water_limit={failed} water_recovered={restoredWater} years=100 {actual.Digest()}");
var tide=new World(20261212,CivSettings.FarTide with {Ecological=true});
tide.Step(120*Year);
Console.WriteLine($"ENDURANCE_RULES {tide.Digest()} radio={tide.RadioHistory.Count} messages={tide.Messages.Count}");
sealed class Book{
    public int Peak,Made,Received;
    public double Full;
    public (int made,int stock,int load,int received) Goods;
}
