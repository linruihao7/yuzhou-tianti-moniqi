using Cosmos.Core;
using System.Security.Cryptography;
var dest=Path.GetFullPath(args.Single());
if(Directory.Exists(dest)||World.BuildVersion!="0.9.18")throw new IOException(dest);
var store=new SaveStore(dest);
Console.WriteLine($"远航版 {World.BuildVersion} {Chapter.Rules(7)} 格式{Chapter.Format(7)} 内核 {Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(World).Assembly.Location)))}");
void Capture(string title,Func<World> create){
    var w=create();
    var slot=store.Save(w,title);
    var restored=store.Load(slot);
    if(w.Digest()!=restored.Digest()||w.Digest()!=create().Digest())throw new Exception(title);
    Console.WriteLine($"{title} {slot.Rules} {w.Seed} {w.SystemCount}系 {w.Seconds}秒 {w.Digest()}");
}
foreach(var s in Observation.Library)Capture(s.Name,()=>s.Create(true));
foreach(var (title,opt) in new[]{("白湾起点",CivSettings.Partnership.Extend(7)),("远汐起点",CivSettings.FarTide.Extend(7)),("三系起点",CivSettings.Constellation)})Capture(title,()=>new World(20261212,opt));
