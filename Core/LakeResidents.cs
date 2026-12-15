namespace Cosmos.Core;

public sealed partial class World
{
    // A port is a district of Haven site 3, never an additional source
    // of people. A person in flight has no active waterfront address.
    private void CensusLake(LakeProgram p)
    {
        var h=Haven!;var r=p.Region;
        int port=r.NewPort||!r.OldPort&&r.NewResidents>0?1:0;
        for(int i=p.Names.Count-1;i>=0;i--)
        {
            int id=p.Names[i];var member=h.Person(id)!;
            if(member.Location==3)continue;
            p.Names.RemoveAt(i);
            p.Roll.Add(new(Seconds,id,member.Name,member.Generation,port,member.Alive?-1:-2,member.Ticket,
                member.Alive?"离港登船":"在冰原离世，保留原址记录"));
        }
        foreach(var member in h.Roster)
        {
            if(member.Location!=3||p.Names.Contains(member.Id))continue;
            p.Names.Add(member.Id);
            p.Roll.Add(new(Seconds,member.Id,member.Name,member.Generation,-1,port,member.Ticket,
                Seconds==p.Start?"承接旋城冰原基地名册":"原航次签收，登记湖岸门牌"));
            if(Seconds>p.Start)LakeNote(p,"Arrival",$"{member.Name}凭原船票 {member.Ticket} 抵达冰原，登记{(port==0?"原港":"新港")}住址。",person:member.Id);
        }
        r.OldResidents=port==0?p.Names.Count:0;r.NewResidents=port==1?p.Names.Count:0;
    }
    private void HavenChangedAtLake(LakeProgram p,bool changed)
    {
        if(Haven!.Sites[3].Population!=p.Region.Population||changed||
           p.Names.Any(id=>Haven.Person(id)!.Location!=3))CensusLake(p);
        if(!changed)return;
        AccrueLake(p);
        if(p.Choices.Count>0)ReviewLake(p);
        DispatchLake(p);RefreshLake(p);ScheduleLake(p);
    }
    private void OpenLakePort(LakeProgram p)
    {
        var r=p.Region;var h=Haven!;
        int to=r.Lake?1:0;int from=1-to;
        r.RoadBlocked=r.Lake;r.NewPort=r.Lake;r.OldPort=!r.Lake;
        if(r.NewPort)r.NewPortBuilt=true;
        p.RoadDue=long.MaxValue;r.Revision++;
        LakeNote(p,"Road",r.Lake?"高岸通车，旧址停止取水与卸货。居民沿新路搬迁。":"原港恢复通行，高岸仓棚留作遗址。");
        foreach(var id in p.Names)
        {
            if(r.Lake&&p.Relocated==0)p.Relocated=Seconds;
            var member=h.Person(id)!;
            string text=r.Lake?$"{member.Name}从被水淹没的原港迁到高岸新港。":$"{member.Name}随水岸后退，沿修复道路迁回原港。";
            p.Roll.Add(new(Seconds,id,member.Name,member.Generation,from,to,member.Ticket,text));
            Memo(Person(id)!,"LakeMove",text,at:Seconds);
            LakeNote(p,"Move",text,person:id);
        }
        CensusLake(p);
        OperateHavenSite(h,h.Sites[3],false);AssignHaven(h);
    }
}
