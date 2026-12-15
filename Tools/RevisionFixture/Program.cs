using Cosmos.Core;
using System.Security.Cryptography;

// Bind against each original Windows package. Never open the player's save root.
var root=Path.GetFullPath(args.Single());
if(Directory.Exists(root))throw new IOException("A fresh fixture directory is required.");
var store=new SaveStore(root);
Console.WriteLine($"FIXTURE {World.BuildVersion} {Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(World).Assembly.Location)))}");
void Write(World world,string name)
{
    var slot=store.Save(world,name);
    if(store.Load(slot).Digest()!=world.Digest())throw new InvalidDataException(name);
    Console.WriteLine($"OLD {slot.Name} {slot.Rules} {slot.Seconds} {world.Digest()}");
}
#if VOYAGE
{
    foreach(var story in Observation.Library)
    {
        var w=story.Create(true);
        w.Step(45*World.DaySeconds);
        Write(w,story.Name);
    }
    foreach(int n in new[]{0,1})
    {
        var w=new World(20261212,CivSettings.Partnership.Extend());
        w.Step(n*World.YearSeconds);
        if(!w.Confirm(w.PreviewInspire(0)))throw new Exception("启迪");
        Write(w,"年初启迪"+n);
    }
}
#else
{
    var w=new World(20261212,new CivSettings(Primordial:true).Extend());
    w.Step(30*World.MillionYears);
    w.Step(2*World.YearSeconds);
    Write(w,"万象部落");
    w.Step(341*World.DaySeconds+7);
    if(!w.Confirm(w.PreviewInfluence(2,0,Influence.Frost)!))throw new Exception("霜冻");
    w.Step(30*World.DaySeconds);
    Write(w,"万象霜冻年中");
}
#endif
