using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

if(args.Length!=2)throw new ArgumentException("SurfaceBake <Client> <staging dir>");
string client=args[0],staging=args[1];
var watch=Stopwatch.StartNew();
using(var tile=File.Create(Path.Combine(staging,"plating.sbf")))
using(var z=new ZLibStream(tile,CompressionLevel.Optimal))
{
    for(int family=0;family<3;family++)
    {
        byte[] data=Plating.Create(family);
        int side=family==0?1024:512;
        if(data.Length!=side*side*4)throw new InvalidDataException("Wrong tile resolution");
        for(int channel=0;channel<4;channel++)
        {
            int min=255,max=0;
            for(int j=channel;j<data.Length;j+=4){min=Math.Min(min,data[j]);max=Math.Max(max,data[j]);}
            if(max-min<12)throw new InvalidDataException($"Flat tile {family}/{channel}");
        }
        z.Write(data);
        Console.WriteLine($"PLATING {family} {Convert.ToHexString(SHA256.HashData(data))}");
    }
}
var hashes=new Dictionary<string,byte[]>();
var work=new List<Part>();
foreach(string set in new[]{"habitat","drydock","flotilla","helium"})
{
    string overridePath=Path.Combine(staging,set+".spa");
    string path=File.Exists(overridePath)?overridePath:Path.Combine(client,set+".spa");
    using var stream=File.OpenRead(path);
    hashes.Add(set,SHA256.HashData(stream));
    stream.Position=0;
    using var reader=new BinaryReader(stream,Encoding.ASCII,true);
    if(reader.ReadUInt32()!=0x31545241)throw new InvalidDataException(set);
    int count=reader.ReadInt32();
    var unique=new Dictionary<int,Part>();
    for(int i=0;i<count;i++)
    {
        string key=reader.ReadString();
        int nv=reader.ReadInt32(),nt=reader.ReadInt32(),start=reader.ReadInt32();
        reader.ReadInt32();
        if(unique.TryGetValue(start,out var old))
        {
            if(old.Lod!=key[^1]-'0')throw new InvalidDataException(key+" shared LOD");
            continue;
        }
        unique.Add(start,new Part(key,start,nv,nt));
    }
    long origin=stream.Position;
    foreach(var part in unique.Values)
    {
        stream.Position=origin+part.Start;
        part.Read(stream);
        work.Add(part);
    }
    Console.WriteLine($"{set} entries={count} unique={unique.Count}");
}
var parts=work.ToArray();
var scale=Patch.Pack(parts);
var atlas=new byte[Patch.Width*Patch.Width];
Console.WriteLine($"AO_PLAN charts={parts.Sum(p=>p.Patches.Count)} resolution={scale:F3} capacity={parts.SelectMany(p=>p.Patches).Sum(p=>p.Rows*p.Columns)} vertices={parts.Sum(p=>p.Points.Length)}");
int done=0;
Parallel.ForEach(parts.OrderByDescending(p=>p.Patches.Sum(c=>c.Rows*c.Columns)+p.Points.Length),
    new ParallelOptions{MaxDegreeOfParallelism=3},p=>{
        p.Trace(atlas);
        int completed=Interlocked.Increment(ref done);
        if(completed%25==0)Console.WriteLine($"AO_TRACE {completed}/{parts.Length} {watch.Elapsed.TotalSeconds:F1}s");
    });
using var file=File.Create(Path.Combine(staging,"cavity.sbf"));
using var writer=new BinaryWriter(file,Encoding.ASCII,true);
writer.Write("CAV1"u8);
writer.Write(hashes.Count);
foreach(var (set,hash) in hashes){writer.Write(set);writer.Write(hash);}
writer.Write(parts.Length);
int mapped=0;
foreach(var p in parts)
{
    var data=p.Pack();
    writer.Write((byte)p.Key[0]);
    writer.Write(p.Start);
    writer.Write(p.Points.Length);
    writer.Write(p.Lod);
    writer.Write(p.Size);
    writer.Write(data.Length);
    writer.Write(data);
    mapped+=p.Coords.Count(c=>c.X>0);
}
writer.Write(Patch.Width);
using(var z=new ZLibStream(file,CompressionLevel.Optimal,true))z.Write(atlas);
int shaded=atlas.Count(i=>i>10);
if(mapped==0||shaded<1000)throw new InvalidDataException("Empty contact map");
foreach(var g in parts.GroupBy(p=>p.Key[0]))
{
    var dark=g.SelectMany(p=>p.Dark).ToArray();
    if(dark.Max()<60)throw new InvalidDataException("Empty AO "+g.Key);
    Console.WriteLine($"AO_SET {g.Key} vertices={dark.Length} occluded={dark.Count(i=>i>10)} charts={g.Sum(p=>p.Patches.Count)}");
}
Console.WriteLine($"AO_DONE {watch.Elapsed.TotalSeconds:F1}s mapped={mapped} shaded={shaded} bytes={file.Length}");
