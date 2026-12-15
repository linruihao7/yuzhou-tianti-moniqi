using System.Text.Json;
using Cosmos.Core;

const int seed = 20261212;
string dir = args.Single();
var disk = new SaveStore(dir);
var rows = new List<string> { "开局,文件,校验,时刻,起点摘要,十年摘要,物流检查,产出,送达,场存,在途" };
foreach (var (name, settings) in new (string,CivSettings)[] {
    ("白湾双城",CivSettings.Partnership), ("远汐来信",CivSettings.FarTide),
    ("从部落开始",new(Primordial:true)), ("白湾寒潮",new())
})
{
    var w = new World(seed,settings);
    if (w.Primordial) w.Step(30*World.MillionYears);
    if (w.Geological) throw new Exception("未定居");
    var slot=disk.List().SingleOrDefault(x=>x.Name==name) ?? disk.Save(w,name);
    var back=disk.Load(slot);
    if (w.Digest()!=back.Digest()) throw new Exception("起点不符");
    using var file=JsonDocument.Parse(File.ReadAllBytes(disk.PathFor(slot.Id)));
    string checksum=file.RootElement.GetProperty("Checksum").GetString()!;
    long n=0,made=0,received=0,stock=0,cargo=0;
    for(int year=0;year<10;year++){
        back.Step(World.YearSeconds-1);
        foreach(var s in back.Settlements)
        foreach(int k in new[]{0,1,2})
        {
            if(back.Industry(s.CivId,s.RegionId,k) is not {} b)continue;
            if (b.Stock+b.Load+b.Delivered!=b.OpeningStock+b.OpeningLoad+b.Produced)
                throw new Exception("物流不平");
            n++;made+=b.Produced;received+=b.Delivered;
            if(year==9){stock+=b.Stock;cargo+=b.Load;}
        }
        back.Step(1);
    }
    rows.Add($"{name},{slot.Id},{checksum},{w.Seconds},{w.Digest()},{back.Digest()},{n},{made},{received},{stock},{cargo}");
    Console.WriteLine($"M7.2 {name} {n} checks {back.Digest()}");
}
var path=Path.Combine(dir,"起点.csv");
if(File.Exists(path)){
    if(!File.ReadLines(path).SequenceEqual(rows))throw new Exception("流畅版基准已变化");
}else File.WriteAllLines(path,rows,new System.Text.UTF8Encoding(true));
