namespace Cosmos.Core;

public enum Influence
{
    Rain, Dry, Spring, Channel, Woods, Marsh, Fish, Crop, Vein, Pass, Warm, Frost, Storm, Crates,
    Echo, Joint, Bloom, Archive, Grove, Charter, Hold, Clear
}
public sealed record LandscapeChange(long Command,int Patch,Influence Kind,long Start,long Until,int Strength);
public sealed record FoodDrop(long Command,int Place,int Driver,int Units,long Started,long Due,long Deadline,bool Moving);
public static class InfluenceInfo
{
    public static readonly IReadOnlyList<string> Labels=Array.AsReadOnly(new[]{
        "局地降雨","减少降水","引出山泉","疏通河道","种植林木","恢复湿地","放归鱼群","引入作物","露出矿脉","开通山口","局地升温","霜冻","雷雨",
        "投放粮箱","两岸回声","精密关节","潮汐异植","失传手稿","林地旧志","自治公约","保持时代","恢复自然"});
    public static string Label(Influence k)=>Labels[(int)k];
    public static string Detail(Influence k)=>k switch
    {
        Influence.Rain=>"雨水进入共用水系，缓解缺水。过量会增加洪险",
        Influence.Dry=>"少雨会减少径流，也会提高林火风险",
        Influence.Spring=>"补给地下水。水库有上限，多余的水外流",
        Influence.Channel=>"从邻近流域分走来水，供水区将少一份径流",
        Influence.Woods=>"栽下树苗，成材需多个生长季，占用林地",
        Influence.Marsh=>"增加蓄水和防灾能力，部分农地退出耕作",
        Influence.Fish=>"增加鱼群。捕捞仍需要渔船、渔场和开渔期",
        Influence.Crop=>"适应良好的试验田可增产，也需要额外用水",
        Influence.Vein=>"增加可采矿体，必须由矿工和车辆实际送达",
        Influence.Pass=>"打通山间便道，采运与货运增加班次",
        Influence.Warm=>"升温改善寒地，过热会使耕作和居住更困难",
        Influence.Frost=>"低温改变生长条件，已有粮仓仍能支撑居民",
        Influence.Storm=>"带来降水和雷击火险，留意附近的林地",
        Influence.Crates=>"指派当地居民提货。断路会等待，逾期会损耗",
        Influence.Echo=>"守夜人可能追查回声，探索感知或记忆传承",
        Influence.Joint=>"机工可能研究机械搬运或义体维护",
        Influence.Bloom=>"养护者可能研究潮滩适应或共生种植",
        Influence.Archive=>"学徒可能发展公共档案或数字心智",
        Influence.Grove=>"带来湿地保护与生态迁居的经验",
        Influence.Charter=>"鼓励常规公共救济与贸易，不要求飞升",
        Influence.Hold=>"暂停这个文明的时代突破，生产和社会照常运转",
        _=>"结束当前天气干涉，已结算的季节与损失保留"
    };
}
public sealed partial class World
{
    private readonly List<LandscapeChange> _landEdits=[];
    private readonly List<FoodDrop> _supplies=[];
    public IReadOnlyList<LandscapeChange> LandscapeChanges=>_landEdits.AsReadOnly();
    public IReadOnlyList<FoodDrop> FoodDrops=>_supplies.AsReadOnly();
    public static bool IsClue(Influence k)=>k is >=Influence.Echo and <=Influence.Charter;
    public static bool IsWeather(Influence k)=>k is Influence.Rain or Influence.Dry or Influence.Storm or Influence.Warm or Influence.Frost;
    public static bool IsLocal(Influence k)=>IsClue(k)||k is Influence.Crates or Influence.Hold;
    private static PathKind Clue(Influence k)=>k==Influence.Charter?PathKind.Common:(PathKind)(1+(int)k-(int)Influence.Echo);
    public bool IsAffected(int planet,int region,Influence k)=>_landEdits.Any(e=>e.Patch==Patch(planet,region)&&e.Kind==k&&e.Until>Seconds);
    public int[] AffectedRegions(int planet,int region,int span)
    {
        var cells=Regions(planet);
        return new[]{region}.Concat(cells[region].Neighbors.Order().Take(Math.Clamp(span-1,0,2))).ToArray();
    }
    public Preview? PreviewInfluence(int planet,int region,Influence k,int amount=1,int span=1,int civ=-1)
    {
        if(!HasPaths || Geological || (uint)(planet-1)>=3 || (uint)region>=12 || !Enum.IsDefined(k)
            || amount is <1 or >3 || span is <1 or >3)return null;
        if(HasCorrections && LandscapeLimitReached(planet,region,k,span))return null;
        if(IsLocal(k))
        {
            var p=_places.FirstOrDefault(t=>t.Active && t.PlanetId==planet && t.RegionId==region && (civ<0||civ==t.CivId));
            if(p==null)return null;
            civ=p.CivId;span=1;
            if(k==Influence.Crates && _supplies.Any(d=>d.Place==p.Id))return null;
            if(IsClue(k) && ((_schools.GetValueOrDefault(p.Id)?.UsedClues??0)&(1<<(int)Clue(k)))!=0)return null;
            if(k!=Influence.Crates)amount=1;
        }
        else civ=-1;
        if(k==Influence.Clear&&!AffectedRegions(planet,region,span).Any(i=>_landEdits.Any(e=>e.Patch==Patch(planet,i)&&IsWeather(e.Kind)&&e.Until>Seconds)))return null;
        int old=k==Influence.Hold && FrozenEra(civ)?1:0;
        return new Preview(_nextCommand,Seconds,planet,old,1-old,amount){Owner=_identity,Kind="Influence",
            Facility=(int)k,RegionId=region,CivId=civ,Amount=amount,Pattern=span};
    }
    public static string InfluenceText(Preview p)
    {
        var k=(Influence)p.Facility!.Value;
        if(k==Influence.Hold)return p.Value==1?"保持本时代":"解除时代限制";
        if(IsClue(k))return "留下"+InfluenceInfo.Label(k);
        if(k==Influence.Crates)return "投下 "+(p.Amount*30)+" 份粮，等待领取";
        return InfluenceInfo.Label(k)+" · "+p.Pattern+" 区"+(IsWeather(k)?" · "+WeatherDays(p.Amount)+" 天":"");
    }
    public static int WeatherDays(int n)=>n==1?30:n==2?90:365;
    private void EndWeather(int patch)
    {
        for(int i=0;i<_landEdits.Count;i++)
            if(_landEdits[i] is {} e && e.Patch==patch && IsWeather(e.Kind) && e.Until>Seconds)
                _landEdits[i]=e with{Until=Seconds};
    }
    private void SetRainShift(Preview p)
    {
        int patch=Patch(p.TargetId,p.RegionId);
        EndWeather(patch);
        if(p.Amount!=0)_landEdits.Add(new(p.Id,patch,p.Amount>0?Influence.Rain:Influence.Dry,Seconds,Seconds+90*DaySeconds,2));
        if(HasCorrections)RefreshCold();
        _seasons=null;InvalidateIndustry();
    }
    private void CommitInfluence(Preview p)
    {
        var k=(Influence)p.Facility!.Value;
        if(IsLocal(k))
        {
            var town=Place(p.CivId,p.RegionId)!;
            if(!_schools.ContainsKey(town.Id))NewSchool(town);
            var s=_schools[town.Id];
            if(k==Influence.Hold)
            {
                if(p.Value==1)_holdEra.Add(p.CivId);else _holdEra.Remove(p.CivId);
                PublishPathState(p.CivId);
            }
            else if(k==Influence.Crates)
            {
                _supplies.Add(new(p.Id,town.Id,0,30*p.Amount,Seconds,Seconds+DaySeconds,Seconds+180*DaySeconds,false));
            }
            else
            {
                // A new clue can reopen an unfinished inquiry. An installed
                // technology must survive a change of opinion.
                bool reconsider=s.Level==1 && s.Focus!=Clue(k);
                _schools[town.Id]=s with{UsedClues=s.UsedClues|(1<<(int)Clue(k)),Level=reconsider?0:s.Level,
                    NextReview=s.Level<=1?Year+1:s.NextReview,Reason=s.Level<=1?"新线索，等待本地师徒评议":"记录线索，保留现有服务"};
            }
            PathNote(town,"干涉",InfluenceText(p),s.Mentor,p.Id);
        }
        else foreach(int i in AffectedRegions(p.TargetId,p.RegionId,p.Pattern))
        {
            int key=Patch(p.TargetId,i);
            if(IsWeather(k)||k==Influence.Clear){EndWeather(key);_rainfall.Remove(key);}
            if(k!=Influence.Clear)
            {
                long days=IsWeather(k)?WeatherDays(p.Amount):k is Influence.Spring or Influence.Crop or Influence.Channel?365*3:
                    k is Influence.Pass or Influence.Marsh?365*20:365;
                _landEdits.Add(new(p.Id,key,k,Seconds,Seconds+days*DaySeconds,p.Amount));
            }
            foreach(var town in _places.Where(t=>t.Active&&t.RegionId==i&&t.PlanetId==p.TargetId))
                PathNote(town,"干涉",InfluenceText(p),0,p.Id);
        }
        if(HasCorrections && (IsWeather(k)||k==Influence.Clear))RefreshCold();
        _seasons=null;InvalidateIndustry();
    }
    private void PublishPathState(int id)
    {
        var d=Development(id);
        _developments[id]=DescribeDevelopment(d,Civilizations[id].Population,d.FedYears==0 && Settlements.Any(s=>s.CivId==id&&s.HungryYears>0));
    }

    private int WeatherPower(int planet,int region)
    {
        int patch=Patch(planet,region);
        var e=_landEdits.LastOrDefault(a=>a.Patch==patch && IsWeather(a.Kind) && a.Until>Seconds);
        return e?.Kind switch{Influence.Rain or Influence.Storm=>36,Influence.Dry=>-36,_=>0};
    }
    private int LocalWeather(int planet,int region,Preview? preview)
    {
        int key=Patch(planet,region);
        var k=_landEdits.LastOrDefault(a=>a.Patch==key && IsWeather(a.Kind)&&a.Until>Seconds)?.Kind;
        if(preview is {Kind:"Influence",Facility:int i} && preview.TargetId==planet && IsWeather((Influence)i) &&
            AffectedRegions(planet,preview.RegionId,preview.Pattern).Contains(region))k=(Influence)i;
        return k switch{Influence.Frost=>-11,Influence.Warm=>8,_=>0};
    }
    private int WetlandProtection(int planet,int region)=>(IsAffected(planet,region,Influence.Marsh)?18:0)
        +(_schools.Values.Any(s=>s.Region==region && s.Operating && s.Focus==PathKind.Habitat &&
            s.Line==0 && TradePlace(s.Place)?.PlanetId==planet)?10:0);
    private bool OpenPass(int planet,int region)=>IsAffected(planet,region,Influence.Pass);

    private long _landChecked=-1;
    private long NextPathEvent=>!HasPaths || Geological?long.MaxValue:
        Math.Min(_supplies.Count==0?long.MaxValue:_supplies.Min(x=>x.Due),
            _landEdits.Where(e=>e.Until>_landChecked && e.Until>=Seconds).Select(e=>e.Until).DefaultIfEmpty(long.MaxValue).Min());
    private bool ExpiresAt(long at)
    {
        if(at>_landChecked)
            foreach(var e in _landEdits)if(e.Until==at)return true;
        return false;
    }
    private void UpdateDrops()
    {
        if(ExpiresAt(Seconds))
        {
            if(!HasCorrections)FreezeWork();
            else { RefreshCold();_seasons=null; }
            InvalidateIndustry();_landChecked=Seconds;
        }
        for(int i=_supplies.Count-1;i>=0;i--)
        {
            var drop=_supplies[i];
            if(Seconds<drop.Due)continue;
            var t=TradePlace(drop.Place);
            if(t is not {Active:true} || Seconds>=drop.Deadline)
            {
                if(t!=null)PathNote(t,"损耗","道路或人手受限，粮箱过期",drop.Driver,drop.Command);
                _supplies.RemoveAt(i);continue;
            }
            bool blocked=PassageClosed(t.CivId,t.RegionId,1) || PassageClosed(t.CivId,t.RegionId,4);
            var driver=Person(drop.Driver);
            if(driver is not {Alive:true,Sick:false} || driver.Home!=t.Id || driver.Journey!=0)
            {
                driver=_living.Select(Person).FirstOrDefault(p=>p is {Sick:false,Journey:0,Retired:false} &&
                    p.Home==t.Id && p.Age(ElapsedYears)>=16 && p.Kind<0) ??
                    _living.Select(Person).FirstOrDefault(p=>p is {Sick:false,Journey:0,Retired:false} &&
                        p.Home==t.Id && p.Age(ElapsedYears)>=16);
                drop=drop with{Driver=driver?.Id??0,Moving=false};
            }
            if(blocked || driver==null)
            {
                if(drop.Moving||Seconds==drop.Started+DaySeconds)PathNote(t,"等候",blocked?"粮箱受阻，等道路恢复":"无人领取，等待接班",drop.Driver,drop.Command);
                _supplies[i]=drop with{Moving=false,Due=Math.Min(drop.Deadline,Seconds+7*DaySeconds)};
            }
            else if(!drop.Moving)
            {
                long days=HasService(t.CivId,t.RegionId,PathKind.Mind,0) || OpenPass(t.PlanetId,t.RegionId)?8:18;
                _supplies[i]=drop with{Moving=true,Due=Math.Min(drop.Deadline,Seconds+days*DaySeconds)};
                PathNote(t,"提货",driver.Name+"出发领取 "+drop.Units+" 份粮",driver.Id,drop.Command);
            }
            else
            {
                MoveGoods(t.Id,Goods.Grain,drop.Units,"领取外来粮箱");
                _received[t.CivId,t.RegionId]+=drop.Units;
                PathNote(t,"送达",driver.Name+"交来 "+drop.Units+" 份粮",driver.Id,drop.Command);
                _supplies.RemoveAt(i);
            }
        }
    }
}
