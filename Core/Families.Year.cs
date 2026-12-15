using System.Security.Cryptography;
using System.Text.Json;

namespace Cosmos.Core;

public sealed partial class World
{
    private int _sealedMemo;
    private void CloseHouseholds(YearReport report)
    {
        if(!Settings.NaturalPopulation)return;
        int firstDuty=_duties.Count,firstBook=_census.Count;
        var departed=new List<Resident>();
        var previous=_living.Select(i=>_registry[i-1]).ToArray();
        var moves=new Dictionary<int,int>();
        var arrivals=new Dictionary<int,int>();
        var born=new Dictionary<int,int>();
        var died=new Dictionary<int,int>();
        // Close only posts actually occupied. Retired and unfilled slots add
        // no phantom worker-days or output to a settlement.
        var served=new HashSet<int>();
        foreach(var work in _currentWork.OrderBy(x=>x.Key).Select(x=>x.Value))
            foreach(var yard in work.Sites)
            {
                if(yard==null || yard.Open>=work.End)continue;
                var batch=yard.Move(work.End);
                for(int index=0;index<yard.Hands;index++)
                {
                    var post=yard.Staff[index];
                    if(PersonAtWork(post.Id) is not {} p)continue;
                    if(!p.Alive || p.Journey!=0 || p.Retired || work.Place.CivId!=p.Office ||
                       work.Place.RegionId!=p.Region || !served.Add(p.Id) || p.Service!=post.Person.Service)
                        throw new InvalidOperationException($"工号 {p.Worker} 跨区或重复出勤。");
                    int duty=yard.Days(post,batch,work.End);
                    int trips=post.Wheel?batch.Delivered:0;
                    if(post.Sick && (duty>0 || trips>0))throw new InvalidOperationException("病休仍有贡献。");
                    if(post.Sick!=p.Sick)Memo(p,post.Sick?"Sick":"Return",post.Sick?"因病休养，本班没有出勤":"休养后回到班组");
                    if(p.LastTrade!=yard.Kind || p.LastWorkplace!=p.Home || p.LastDuty>0 && p.LastDuty+1<ElapsedYears)
                        Memo(p,"Job",$"在{Regions(p.Planet)[p.Region].Name}担任{(post.Wheel?"司机":Trades[yard.Kind])}，沿用工号 {p.Worker}");
                    long total=post.Person.Service+duty;
                    if(p.Skill!=Math.Min(20,total/60))
                        Memo(p,"Learn",$"本年出勤 {duty} 天，熟练度升到 {Math.Min(20,total/60)} 级");
                    _duties.Add(new(Year,p.Id,p.Worker,p.Home,p.Office,p.Region,yard.Kind,index,duty,total,trips,post.Wheel,post.Sick));
                    Remember(p with {Service=total,Delivered=p.Delivered+trips,LastTrade=yard.Kind,LastWorkplace=p.Home,
                        LastDuty=ElapsedYears,Sick=post.Sick,Kind=yard.Kind,Position=index});
                }
            }
        foreach(var p in previous)
        {
            if(p.Journey!=0 || p.Retired || p.Kind<0 || served.Contains(p.Id))continue;
            if(p.LastDuty==ElapsedYears-1 || p.LastDuty==0 && p.Kind>=0)
                Memo(p,"Idle","原岗位暂无空缺，等待下轮排班");
            Remember(p with {Kind=-1,Position=-1,Sick=false});
        }
        // A closing town can already be present in the ruins list. Work by
        // last year's register until deaths and transfers have been applied.
        var groups=previous.Where(p=>p.Journey==0 && p.Home>0).GroupBy(p=>Address(p.Office,p.Region))
            .ToDictionary(g=>g.Key,g=>g.Select(p=>p.Id).ToArray());
        foreach(var row in report.Rows.Where(r=>r.Population>0))
        {
            int key=Address(row.CivId,row.RegionId);
            var home=groups.GetValueOrDefault(key)??[];
            var members=home.Select(i=>Person(i)!).ToList();
            int must=Math.Max(0,members.Count-(row.Population-row.Deaths));
            int aged=members.Count(p=>p.Age(ElapsedYears)>=p.ExpectedLife);
            int victims=Math.Min(row.Deaths,Math.Max(must,aged));
            foreach(var p in members.OrderByDescending(p=>p.Age(ElapsedYears)-p.ExpectedLife).ThenBy(p=>p.Id).Take(victims))
            {
                var gone=Remember(p with {Died=ElapsedYears,Kind=-1,Position=-1,Sick=false});
                Memo(gone,"Death",$"{p.Name}在{Regions(p.Planet)[p.Region].Name}离世，享年 {gone.Age(ElapsedYears)} 岁");
                departed.Add(gone);
            }
            died[key]=victims;
            members.RemoveAll(p=>!Person(p.Id)!.Alive);
            if(row.Outgoing>0 && members.Count>0)
            {
                int sent=0;
                int required=Math.Max(0,members.Count-(row.Population-row.Deaths-row.Outgoing));
                bool trail=row.Choice.Kind=="Pioneer";
                int journey=trail?_trails[row.CivId]!.Crew.Id:0;
                var destination=trail?null:Place(row.CivId,row.TargetId);
                var houses=members.GroupBy(p=>p.Family).OrderBy(g=>g.Key).ToArray();
                foreach(var family in houses)
                {
                    int room=row.Outgoing-sent;
                    if(room<=0)break;
                    bool canMove=family.Any(p=>p.Age(ElapsedYears) is >=16 and <52);
                    bool volunteer=canMove && (!HasStation||!family.Any(p=>StationAssigned(p.Id))) && family.All(p=>p.LastMove==0 || ElapsedYears-p.LastMove>=4)
                        && (row.Shortage>0 || family.Any(p=>p.Preference is 0 or 1 or 2 or 8));
                    if(sent>=required && (!volunteer || family.Count()>room))continue;
                    int take=family.Count()<=room?family.Count():Math.Min(room,Math.Max(0,required-sent));
                    foreach(var p in family.OrderByDescending(p=>p.Age(ElapsedYears)>=16).ThenBy(p=>p.Id).Take(take))
                    {
                        Relocate(p,destination,journey,row.TargetId,trail?"跟拓荒队出发":"原居地缺粮，迁往邻区",arrivals);
                        sent++;
                    }
                }
                if(sent<required)throw new InvalidOperationException("迁出登记不足。");
                moves[key]=sent;
            }
            int capacity=row.Population-row.Deaths-row.Outgoing;
            if(capacity==0 || Place(row.CivId,row.RegionId) is not {} town)continue;
            // Only residents who stayed can start a family against this year's
            // birth allowance. Newcomers are registered below.
            var adults=members.Select(p=>Person(p.Id)!).Where(p=>p.Alive && p.Home==town.Id).ToList();
            int spare=capacity-adults.Count;
            int left=row.Births;
            foreach(var member in adults.ToArray())
            {
                var parent=Person(member.Id)!;
                int age=parent.Age(ElapsedYears);
                if(age==16)Memo(parent,"Grown","开始离家学习手艺");
                if(parent.Id!=parent.Family && parent.Generation==1 || parent.Father==0 && parent.Generation==1 &&
                   (parent.LastTrade!=0 && parent.LastTrade!=1 || parent.Position==0))continue;
                if(age<21 || age>38)continue;
                if(parent.Partner==0)
                {
                    var companion=adults.Where(c=>c.Id!=parent.Id && c.Family!=parent.Family && c.Partner==0 &&
                        Person(c.Id)!.Partner==0 && c.Father==0 && c.Mother==0 && c.Children==0 &&
                        Math.Abs(c.Age(ElapsedYears)-age)<=7).OrderBy(c=>c.Id).FirstOrDefault();
                    if(companion==null && spare>0 && parent.Generation>1)
                    {
                        // Identify one previously untracked local adult, without
                        // adding a birth, opening a new position or changing headcount.
                        companion=AddPerson(town,checked(_nextEmployeeId++),Math.Max(20,age-1),-1,-1);
                        spare--;
                        Memo(companion,"Enroll","从当地原有居民名册转入家庭记录");
                    }
                    if(companion!=null)
                    {
                        parent=Remember(parent with {Partner=companion.Id,Married=ElapsedYears});
                        companion=Remember(companion with {Partner=parent.Id,Married=ElapsedYears,Family=parent.Family});
                        Memo(parent,"Family","与"+companion.Name+"成家",companion.Id);
                        Memo(companion,"Family","与"+parent.Name+"成家",parent.Id);
                    }
                }
                if(left<=0 || parent.Partner==0 || parent.Married>=ElapsedYears || parent.Children>0 ||
                   Person(parent.Partner) is not {Alive:true} partner || partner.Home!=town.Id ||
                   partner.Age(ElapsedYears)<20 || partner.Age(ElapsedYears)>42)continue;
                var baby=AddPerson(town,checked(_nextEmployeeId++),0,-1,-1,parent.Family,parent.Generation+1,partner.Id,parent.Id);
                Remember(parent with {Children=parent.Children+1,LastChild=ElapsedYears});
                Remember(partner with {Children=partner.Children+1,LastChild=ElapsedYears});
                Memo(parent,"Child","家里迎来了"+baby.Name,baby.Id);
                Memo(partner,"Child","家里迎来了"+baby.Name,baby.Id);
                Memo(baby,"Birth",$"在{TownLabel(town)}出生，计入当地 {row.Births} 名新生儿",parent.Id);
                left--;
            }
            born[key]=row.Births-left;
        }

        foreach(var p in previous.Where(c=>c.Journey>0))
        {
            var receipt=_receipts[p.Journey-1];
            if(receipt.EndYear==0)continue;
            int region=receipt.NewPlaceId>0?receipt.Target:receipt.Origin;
            var destination=Place(p.Office,region)??throw new InvalidOperationException("家人到达时缺少接纳聚落。");
            Relocate(p,destination,0,region,receipt.NewPlaceId>0?"营地建成，正式定居":"拓荒折返原居地",arrivals);
        }
        foreach(var work in _currentWork.OrderBy(x=>x.Key).Select(x=>x.Value))
            if(Place(work.Place.CivId,work.Place.RegionId) is {} city && !_visitedHomes.Contains(city.Id))
                RegisterCrew(work,city,report.EndSeconds);
        if(HasPaths)
        {
            // Transfer apprentices from untracked residents. Keep the same
            // head count and record their new worker IDs before the census.
            var homes=_living.Select(i=>Person(i)!).Where(r=>r.Home>0 && r.Journey==0).ToLookup(r=>r.Home);
            foreach(var row in report.Rows.Where(r=>r.FinalPopulation>=12))
            {
                if(Place(row.CivId,row.RegionId) is not {Active:true} city)continue;
                var home=homes[city.Id];
                int room=row.FinalPopulation-home.Count();
                int missing=4-home.Count(p=>!p.Retired && p.Age(ElapsedYears) is >=16 and <=55);
                for(int j=0;j<Math.Min(room,missing);j++)
                {
                    int age=17+StyleOf(Seed,city.Id,report.Year*7+j,17);
                    var recruit=AddPerson(city,checked(_nextEmployeeId++),age,-1,-1);
                    if(HasService(city.CivId,city.RegionId,PathKind.Digital,1) &&
                        departed.FirstOrDefault(p=>p.Home==city.Id && p.LastTrade>=0) is {} old)
                    {
                        recruit=Remember(recruit with {Preference=old.LastTrade});
                        Memo(recruit,"Archive","从"+old.Name+"的档案中学习原岗位，独立积累工龄",old.Id);
                    }
                    Memo(recruit,"Enroll","从当地现有居民中登记学徒，加入下一轮排班");
                }
            }
        }
        PlanFamilyPosts();
        var residents=_living.Select(i=>Person(i)!).Where(p=>p.Journey==0 && p.Home>0)
            .GroupBy(p=>Address(p.Office,p.Region)).ToDictionary(g=>g.Key,g=>g.Count());
        foreach(var r in report.Rows)
        {
            int key=Address(r.CivId,r.RegionId);
            int live=residents.GetValueOrDefault(key),b=born.GetValueOrDefault(key),d=died.GetValueOrDefault(key);
            int enter=arrivals.GetValueOrDefault(key),exit=moves.GetValueOrDefault(key);
            if(live>r.FinalPopulation || b>r.Births || d>r.Deaths || enter>r.Incoming || exit>r.Outgoing)
                throw new InvalidOperationException($"家族与人口账不一致 {Year} / {r.CivId} / {r.RegionId}。");
            _census.Add(new(Year,r.CivId,r.PlanetId,r.RegionId,r.Population,r.Births,r.Deaths,r.Incoming,r.Outgoing,
                r.FinalPopulation,b,d,enter,exit,live));
        }
        foreach(var t in _trails)if(t!=null && _living.Count(i=>Person(i)!.Journey==t.Crew.Id)>t.Crew.People)
            throw new InvalidOperationException("拓荒队中家庭人数超额。");
        _closedPeople+=departed.Count;
        using var buffer=new MemoryStream();
        buffer.Write(_kinHash);
        JsonSerializer.Serialize(buffer,new{Gone=departed,Work=_duties.GetRange(firstDuty,_duties.Count-firstDuty),
            Events=_biographies.GetRange(_sealedMemo,_biographies.Count-_sealedMemo),Books=_census.GetRange(firstBook,_census.Count-firstBook)});
        _kinHash=SHA256.HashData(buffer.GetBuffer().AsSpan(0,(int)buffer.Length));
        _sealedMemo=_biographies.Count;
    }

    private void Relocate(Resident p,FrontierPlace? to,int trip,int region,string reason,Dictionary<int,int> incoming)
    {
        if(trip==0 && to==null)throw new InvalidOperationException("迁居没有落点。");
        var moved=Remember(p with {Home=to?.Id??0,Region=region,Journey=trip,LastMove=ElapsedYears,
            Kind=-1,Position=-1,Sick=false});
        string location=Regions(p.Planet)[region].Name;
        Memo(moved,trip>0?"Depart":"Move",reason+" · "+location);
        if(trip==0)
        {
            int key=Address(p.Office,region);
            incoming[key]=incoming.GetValueOrDefault(key)+1;
        }
    }

    private void PlanFamilyPosts()
    {
        // Assignments reserve existing numbered seats. Production continues to
        // use Yard.Assign, including illness and skills, exactly once.
        var used=new HashSet<(int Site,int Kind,int Shift)>();
        foreach(int id in _living)
        {
            var p=Person(id)!;
            if(p.Journey!=0 || p.Home<=0 || p.Retired || p.Age(ElapsedYears)<16 || HasStation&&StationAssigned(p.Id))continue;
            if(p.Age(ElapsedYears)>=61+StyleOf(Seed,p.Id,2,5))
            {
                Memo(p,"Retire","结束轮班，回到家中");
                Remember(p with {Retired=true,Kind=-1,Position=-1,Sick=false});
                continue;
            }
            int age=CityAges.At(this,p.Office);
            int old=p.Kind;
            bool driver=p.Position==0 || old<0 && p.Worker>0 && p.LastTrade>=0 && p.Delivered>0;
            bool obsolete=old==2 && Landscape().Land[Patch(p.Planet,p.Region)].Ore==0 ||
                old==0 && Landscape().Land[Patch(p.Planet,p.Region)].Trees<12;
            int first=p.LastMove==ElapsedYears || obsolete || old<0?p.Preference:old;
            if(old<0 && HasPaths && SchoolAt(p.Home) is {Operating:true,Level:4} tradition &&
                PersonPath(p.Id)==tradition.Focus)
                first=tradition.Focus switch {PathKind.Machine=>4,PathKind.Mind=>6,PathKind.Living=>1,
                    PathKind.Habitat=>0,PathKind.Digital=>7,_=>first};
            int selected=-1,slot=-1;
            int hands=Math.Max(2,_places[p.Home-1].Population/3);
            foreach(int k in new[]{first,old,1,6,0,4,5,2,7,3,8})
            {
                if(k<0 || k>=9 || age<FieldNetwork.Gates[k] || k==2 &&
                    Landscape().Land[Patch(p.Planet,p.Region)].Ore==0)continue;
                int available=hands;
                foreach(int before in Priority)
                {
                    if(k==before)break;
                    if(age>=FieldNetwork.Gates[before])available-=Crews[before];
                }
                if(available<(driver?1:2))continue;
                if(p.Kind==k && p.Position>=0 && p.Position<available && used.Add((p.Home,k,p.Position))){selected=k;slot=p.Position;break;}
                for(int j=driver?0:1;j<(driver?1:Math.Min(available,Crews[k]));j++)
                {
                    if(!used.Add((p.Home,k,j)))continue;
                    selected=k;slot=j;break;
                }
                if(selected>=0)break;
            }
            if(selected!=old && selected>=0)
                Memo(p,"Assign",$"{(old<0?"新岗位":"换岗")} · {FieldNetwork.Names[selected]}{(slot==0?"司机":Trades[selected])}");
            Remember(p with {Kind=selected,Position=slot,Jobs=p.Jobs+(selected!=old && selected>=0?1:0)});
        }
    }
}
