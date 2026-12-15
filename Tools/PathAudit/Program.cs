using Cosmos.Core;
using System.Text;
using System.Security.Cryptography;

string root=Path.GetFullPath(args[0]);
Directory.CreateDirectory(root);
if(args.Contains("--save-art") || args.Contains("--read-art"))
{
    ArtAudit.Archive(root,args.Contains("--save-art"));return;
}
if(args.Contains("--art")){ArtAudit.Sample(root);return;}
if(args.Contains("--powers")){PowerAudit.Verify(root);return;}
using var log=new StreamWriter(Path.Combine(root,"自然开局.csv"),false,new UTF8Encoding(true)){AutoFlush=true};
using var detail=new StreamWriter(Path.Combine(root,"各镇路线.csv"),false,new UTF8Encoding(true)){AutoFlush=true};
log.WriteLine("组别,种子,首村,农耕,古典,中世,工业,现代,航天准备,首次入轨,常速分钟,终年,首村首选,首村当前,提议,试点,应用,拒绝,飞升,交流,融合,停运,恢复,岗位参与,保留原身,暂停年数,末态,首航数,摘要");
detail.WriteLine("种子,地区,城址,年,事件,当事人,内容");
int[] bay=[20261212,20261213,8888,111,76539,172518,317,39,426,999,20261211,20261214];
World Open(int seed){var w=new World(seed,new CivSettings(Primordial:true).Extend()); w.Step(30*World.MillionYears);return w;}
int good=0;
void Measure(int seed,bool main)
{
    var w=Open(seed);var p=w.Settlements.First();int id=p.CivId;
    var ages=new int[8];
    int y=0,stall=0,prev=0;string initial="";
    var region=w.Regions(p.PlanetId)[p.RegionId].Name;
    int town=w.Place(id,p.RegionId)?.Id??0;
    while(y<800 && !w.Geological && w.Civilizations[id].Alive)
    {
        y++;w.Step(World.YearSeconds);if(w.Geological)break;
        var age=CityAges.At(w,id);
        if(age<0)break;
        if(ages[age]==0)ages[age]=y;
        if(town==0)town=w.Place(id,p.RegionId)?.Id??0;
        if(initial=="" && w.SchoolAt(town) is {Level:>0} focus)initial=Paths.Name(focus.Focus);
        int mark=w.Development(id).Progress+age*2000+w.Station(p.PlanetId).Invested;
        if(mark==prev && age<7)stall++;prev=mark;
        if(ages[7]>0 && y>=ages[7]+(main?12:4))break;
    }
    if(w.NextCommandId!=1)throw new Exception("自然样本带有干涉");
    if(main && ages[7] is >=400 and <=600)good++;
    int Count(string kind)=>w.PathLog.Count(x=>x.Kind==kind);
    var d=w.Development(id);
    string note=ages[7]>0?w.SpaceMilestone(id):!w.Civilizations[id].Alive?"消亡":d.Project+" "+d.Progress+" "+d.Missing+" "+w.PracticeReason(id);
    log.WriteLine(string.Join(",",main?"白湾":"跨地形",seed,region,string.Join(",",ages.Skip(1)),ages[7]*.3m,y,initial,
        w.SchoolAt(town)?.Title??"原址已迁",Count("选路"),Count("试点"),Count("应用"),Count("表决"),Count("飞升"),Count("交流"),Count("融合"),
        Count("停运"),Count("恢复"),w.Schools.Sum(s=>s.Participants),w.Schools.Sum(s=>s.Holdouts),stall,note,w.Fleet.Count,w.Digest()));
    foreach(var e in w.PathLog.Where(e=>e.Kind is "选路" or "应用" or "表决" or "飞升" or "融合" or "试点" or "交流"))
        detail.WriteLine($"{seed},{w.Regions(e.Planet)[e.Region].Name},{e.Town},{e.Year},{e.Kind},{e.Person},{e.Text}");
    Console.WriteLine($"seed={seed} start={region} year={y} orbit={ages[7]} {initial} {note}");
}
Console.WriteLine("CORE "+Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(World).Assembly.Location))));
foreach(int seed in bay)Measure(seed,true);
var buckets=new Dictionary<int,List<int>>();
for(int seed=70101;seed<=70500;seed++)
{
    var w=Open(seed);
    if(w.Geological || w.Settlements.First().PlanetId!=2)continue;
    int row=w.Settlements.First().RegionId;
    if(!buckets.ContainsKey(row))buckets[row]=[];
    buckets[row].Add(seed);
}
var other=buckets.Values.SelectMany(list=>list.Select((v,i)=>(v,i))).OrderBy(v=>v.i).ThenBy(r=>r.v).Take(36).ToArray();
foreach(var s in other)Measure(s.v,false);
Console.WriteLine($"PATH_AUDIT bay={good}/12 extra={other.Length} sites={buckets.Count}");
if(good<9 || other.Length!=36)Environment.ExitCode=1;
