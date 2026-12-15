using Cosmos.Core;
using System.Text;
internal static class ArtAudit
{
    public static void Archive(string root,bool first)
    {
        string path=Path.Combine(root,"archive");
        var storage=new SaveStore(path);
        World w;
        if(first)
        {
            if(Directory.Exists(path))throw new Exception("请用空目录核验");
            w=new World(20261212,new CivSettings(Primordial:true).Extend());
            w.Step(30*World.MillionYears);
            if(!w.Confirm(w.PreviewInfluence(2,0,Influence.Echo)!))throw new Exception("回声未落地");
            w.RunTo(w.SocialEpoch+446*World.YearSeconds);
            storage.Save(w,"六年续跑前的白湾");
        }
        else w=storage.Load(storage.List().Single());
        var place=w.Place(0,0)!;
        var office=w.SchoolAt(place.Id)!;
        if(office.Second==PathKind.Common || office.Level!=4 || office.Holdouts<1)throw new Exception("混合飞升样本不符");
        string initial=w.Digest();
        w.Step(6*World.YearSeconds);
        string evidence=string.Join(" ",initial,w.Digest());
        string hashes=Path.Combine(root,"hashes.txt");
        if(first)File.WriteAllText(hashes,evidence);
        else if(File.ReadAllText(hashes)!=evidence)throw new Exception("接续世界不同");
        Console.WriteLine($"{World.BuildVersion} {office.Title} 参与={office.Participants} 保留={office.Holdouts} 446年与452年摘要 {evidence}");
    }
    public static void Sample(string root)
    {
        using var file=new StreamWriter(Path.Combine(root,"街区样本.csv"),false,new UTF8Encoding(true)){AutoFlush=true};
        file.WriteLine("世界,线索,学派,支线,试点,普及,飞升,融合,副线,观察年末,参与,保留,运行,摘要");
        foreach(int seed in new[]{20261212,20261213,8888,111,76539,172518,317,39,426,999})
        foreach(var clue in new Influence?[]{null,Influence.Echo,Influence.Joint,Influence.Bloom,Influence.Charter,Influence.Archive,Influence.Grove})
        {
            var w=new World(seed,new CivSettings(Primordial:true).Extend());
            w.Step(30*World.MillionYears);
            if(clue is {} k && (w.PreviewInfluence(2,0,k) is not {} edit || !w.Confirm(edit)))continue;
            foreach(int y in new[]{395,446,552})
            {
                w.RunTo(w.SocialEpoch+y*World.YearSeconds);
                if(w.Place(0,0) is not {} t || w.SchoolAt(t.Id) is not {} s)continue;
                int? Event(string kind)=>w.PathLog.FirstOrDefault(e=>e.Town==t.Id && e.Kind==kind)?.Year;
                file.WriteLine(string.Join(",",seed,clue?.ToString()??"-",s.Focus,s.Line,Event("试点"),Event("应用"),
                    Event("飞升"),Event("融合"),s.Second,y,s.Participants,s.Holdouts,s.Operating,w.Digest()));
            }
        }
    }
}
