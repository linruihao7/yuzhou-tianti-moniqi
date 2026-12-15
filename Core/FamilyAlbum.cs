using System.Text.Json;

namespace Cosmos.Core;

/// <summary>Observer preferences intentionally live outside saves and their
/// command streams. The same slot revision keeps the same branch key.</summary>
public sealed class FamilyAlbum
{
    public sealed record Bookmark(int Id,int Worker,int Born,int Origin,string Name)
    {
        public bool RefersTo(Resident p)=>Id==p.Id && Worker==p.Worker && Born==p.Born &&
            Name==p.Name && Origin==p.FirstHome;
    }
    public string Branch {get;}
    public string PathName {get;}
    private readonly SortedDictionary<int,Bookmark> _pins=[];
    public FamilyAlbum(string directory,World world)
    {
        Branch=world.BranchId;
        if(!Guid.TryParseExact(Branch,"N",out _))throw new ArgumentException("分支无效。");
        PathName=Path.Combine(directory,"家族-"+Branch+".album");
        if(!File.Exists(PathName))return;
        if(new FileInfo(PathName).Length>1_048_576)throw new InvalidDataException("收藏簿超过大小限制。");
        try
        {
            foreach(var b in JsonSerializer.Deserialize<Bookmark[]>(File.ReadAllBytes(PathName))??[])
                if(b!=null && b.Id>0)_pins[b.Id]=b;
        }
        catch(JsonException ex){throw new InvalidDataException("收藏簿格式不完整，旧文件保留。",ex);}
    }
    public bool Contains(Resident who)=>_pins.TryGetValue(who.Id,out var b) && b.RefersTo(who);
    public IEnumerable<Resident> Marked(World world)
    {
        if(world.BranchId!=Branch)yield break;
        foreach(var pin in _pins.Values)if(world.Person(pin.Id) is {} p && pin.RefersTo(p))yield return p;
    }
    public void Set(World world,int id,bool value)
    {
        if(world.BranchId!=Branch || world.Person(id) is not {} p)throw new ArgumentException("该人物不在这条历史中。");
        if(value==Contains(p))return;
        var copy=new SortedDictionary<int,Bookmark>(_pins);
        if(value)copy[p.Id]=new(p.Id,p.Worker,p.Born,p.FirstHome,p.Name);else copy.Remove(id);
        Directory.CreateDirectory(Path.GetDirectoryName(PathName)!);
        string temp=PathName+"."+Guid.NewGuid().ToString("N")+".tmp";
        File.WriteAllBytes(temp,JsonSerializer.SerializeToUtf8Bytes(copy.Values));
        File.Move(temp,PathName,true);
        _pins.Clear();
        foreach(var entry in copy)_pins.Add(entry.Key,entry.Value);
    }
}
