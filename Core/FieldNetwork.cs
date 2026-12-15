namespace Cosmos.Core;

/// <summary>One annual production entry, split into local material sources.
/// Delivery batches and services use that entry, never credit a second inventory.</summary>
public readonly record struct LocalSupply(int Timber,int Ore)
{
    public int Total=>Timber+Ore;
    public static int Production(int harvest,int demand,bool workshop)=>harvest<=demand?0:workshop?20:5;
    public static LocalSupply From(int harvest,int demand,bool workshop,bool mining)
    {
        int total=Production(harvest,demand,workshop);
        if(total==0)return default;
        int ore=mining ? (workshop?14:2) : 0;
        return new(total-ore,ore);
    }
}

public readonly record struct FieldState(int Kind,int Level,int Target,float Progress,
    bool Working,bool Active,int Runs,string Task,string Cargo,string Output,string Reason)
{
    public string Name=>FieldNetwork.Names[Kind];
    public string Status=>Working ? Level==0?"建设中":"扩建中" : Active?Task:"暂停";
    public string Phase=>Progress<.3f?"整平场地":Progress<.73f?"搭建主体":"安装设备";
}

public sealed class FieldNetwork
{
    public const int Count=9;
    public static readonly IReadOnlyList<string> Names=Array.AsReadOnly(new[]{
        "林场","农庄","矿场","军事基地","货运枢纽","发电站","医疗中心","科研园区","星际港"});
    public static readonly IReadOnlyList<int> Gates=Array.AsReadOnly(new[]{0,1,2,3,4,4,3,5,6});
    private static readonly int[] Delay=[0,3,15,22,7,78,133,21,55];
    private readonly long[] _opened=new long[Count];
    private readonly int[] _duration=new int[Count];
    private readonly int[] _headStart=new int[Count];
    private readonly SettlementReport _budget;
    private readonly LocalSupply? _materials;
    private readonly World? _owner;
    private readonly int _civ,_region;
    private readonly long _revision;
    internal long Opening(int kind)=>_opened[kind];
    internal int Duration(int kind)=>_duration[kind];
    internal int HeadStart(int kind)=>_headStart[kind];
    internal bool PortOnline=>(_existingPort||Age>=7)&&_relay.Active;
    internal double LastGate(int kind)=>kind==8?_portUpgrade:1020;
    private readonly DevelopmentState _tech;
    private readonly RelayState _relay;
    private readonly int _population;
    private readonly long _epoch;
    private readonly double _portUpgrade;
    private readonly bool _existingPort,_researchOnHold;
    public int Age {get;}
    public bool Emergency=>_budget.Shortage>0;
    public FieldNetwork(World world,Settlement site,CityArchitecture city,YearReport forecast)
        : this(world,site,city)
    {
        _owner=world;_revision=world.NextCommandId;
        if(world.Ecological)_materials=world.ProjectedMaterials(site);
        _budget=forecast.Rows.First(r=>r.PlanetId==site.PlanetId && r.RegionId==site.RegionId && r.CivId==site.CivId);
        _researchOnHold=forecast.Rows.Any(r=>r.CivId==site.CivId && r.Shortage>0);
    }
    internal FieldNetwork(World world,Settlement site,CityArchitecture city)
    {
        _budget=null!;
        _civ=site.CivId;_region=site.RegionId;
        Age=city.Age;
        _epoch=world.SocialEpoch;
        _population=site.Population;
        _tech=world.Development(site.CivId);
        _relay=world.Station(site.PlanetId);
        for(int k=0;k<Count;k++)
        {
            if(k==8 && world.HasPassage && !world.Settings.Interstellar)
            {
                // An orbital relay alone is not demand for a surface terminal.
                // Only the town paying for this launch gets a construction site.
                if(world.Spaceport is not {} pad || world.Place(site.CivId,site.RegionId)?.Id!=pad.Base.Town ||
                    site.PlanetId!=pad.Base.Planet || site.RegionId!=pad.Base.Region)
                { _opened[k]=long.MaxValue;continue; }
                _duration[k]=(int)((pad.Ready-pad.Started)/World.DaySeconds);
                _opened[k]=pad.Started;
                continue;
            }
            if(Gates[k]>Age){_opened[k]=long.MaxValue;continue;}
            long gate=Gates[k]<=city.First?city.Founded:
                CityAges.ChangedAt(world,site.CivId,Gates[k],city.Founded)??city.Founded;
            // Mature starting scenarios already settled their immediate countryside.
            // An actual new colony must always start construction from the beginning.
            bool preset=!world.Primordial && city.Founded==_epoch && Gates[k]<=city.First;
            int hash=city.Variant(Gates[k],32+k);
            _duration[k]=57+hash%38;
            _opened[k]=gate+(preset?0:Delay[k])*World.DaySeconds;
            _headStart[k]=preset?160+Math.Min(3,city.First-Gates[k])*450:0;
        }
        _existingPort=world.Settings.Interstellar && _relay.Visible && _relay.LaunchYear==0 &&
            _relay.OwnerId==site.CivId && _relay.OwnerName==world.Civilizations[site.CivId].Name;
        _portUpgrade=_existingPort?1020:Age<7?double.PositiveInfinity:Math.Max(1020,Days(8,
            CityAges.ChangedAt(world,site.CivId,7,city.Founded)??city.Founded));
    }
    private double Days(int kind,long seconds)=>seconds<_opened[kind] ? -1 :
        _headStart[kind]+(seconds-_opened[kind])/(double)World.DaySeconds;
    public int Level(int kind,long seconds)
    {
        double days=Days(kind,seconds);
        int length=_duration[kind];
        if(days<length)return 0;
        if(days<410+length)return 1;
        if(days<(kind==8?_portUpgrade:1020)+length)return 2;
        return 3;
    }
    public LocalSupply Supply(long seconds)=>_materials??LocalSupply.From(_budget.Harvest,_budget.Demand,
        _tech.Workshop,Level(2,seconds)>0);
    public FieldState? At(int kind,long seconds)
    {
        var field=Scheduled(kind,seconds);
        if(_owner==null || _revision!=_owner.NextCommandId || _owner.Seconds!=seconds || field is not {} f)return field;
        if(_owner.Industry(_civ,_region,kind) is not {} work)return null;
        var phase=_owner.IndustrialStage(_civ,_region,kind);
        bool active=phase.Level>0 && work.Enabled;
        return f with {
            Level=phase.Level,Working=phase.Building,Target=phase.Level+(phase.Building?1:0),
            Progress=phase.Progress,Active=active,Runs=active?work.Runs:0,
            Output=work.Effect,Reason=work.Reason.Length==0?f.Reason:work.Reason
        };
    }
    private FieldState? Scheduled(int kind,long seconds)
    {
        if((uint)kind>=Count || seconds<_opened[kind])return null;
        var b=_budget;
        int level=Level(kind,seconds);
        double next=level==0?0:level==1?410:kind==8?_portUpgrade:1020;
        bool work=level<3 && Days(kind,seconds)>=next;
        float progress=work ? Math.Clamp((float)((Days(kind,seconds)-next)/_duration[kind]),0,1):1;
        if(level==0)return new(kind,0,1,progress,true,false,0,"施工中","建材",
            $"首期工程  ·  {_duration[kind]} 天","居民正铺设通路，建成后开始作业。");
        int season=_owner?.SeasonAt(seconds)??(int)((seconds-_epoch)/World.DaySeconds%365)*4/365;
        int power=Level(5,seconds),hub=Level(4,seconds);
        bool emergency=Emergency;
        var output=Supply(seconds);
        // A local dispatch timetable: freight yards consolidate trips and the
        // power plant enables extra shifts. Relief and care have priority.
        int runs=1+(level>=2?1:0)+(hub>=2?1:0)+(power>=2?1:0);
        string task,cargo,detail,reason;
        bool active=true;
        switch(kind)
        {
            case 0:
                active=output.Timber>0; task="加工木料";cargo="木材";
                detail=$"本年预计供材 {output.Timber} 份";
                reason=active?"城里用木材建造和维护工坊。":"本地收成无盈余，暂停采木。";break;
            case 1:
                active=b.Harvest>0;
                task=season switch{0=>"春耕",1=>"灌溉",2=>"收割",_=>"冬储"};
                cargo=season<2?"农具":"粮食";
                detail=$"本地预计收成 {b.Harvest} 份  ·  需要 {b.Demand} 份";
                reason=active?emergency?"收成不足，优先送粮进城。":"作物随季节生长，年末结算收成。":"本季绝收，等待环境恢复。";break;
            case 2:
                active=output.Ore>0;task="采矿装车";cargo="矿料";
                detail=$"预计矿料 {output.Ore} 份  ·  木材 {output.Timber} 份";
                reason=active?$"合计 {output.Total} 份材料，送往城内工坊。":"本地收成无盈余，矿班停工。";break;
            case 3:
                task=emergency?"出勤救援":"驻营训练";cargo=emergency?"救援物资":"补给";
                detail=emergency?$"当地仍缺 {b.Shortage} 份粮":"营房值勤  ·  日常集训";
                reason=emergency?"居民缺粮，驻地增派救援班次。":"平时训练，短缺时改为救援。";
                if(emergency)runs+=2; break;
            case 4:
                task=emergency?"调运补给":"装卸货物";cargo=emergency?"救济品":output.Total>0?"材料":"日用品";
                detail=$"材料库存 {_tech.Materials} 份";
                reason=hub>=2?"枢纽已扩建，各处增开一班运输。":"扩建至二级可增加运输班次。";break;
            case 5:
                task="并网供能";cargo="设备";detail=$"已接入电网  ·  {Math.Max(0,ActiveSites(seconds)-1)} 处设施";
                reason=power>=2?"电站支持各处增开一班运输。":"升至二级后可为加班运输供能。";break;
            case 6:
                task=emergency?"紧急巡诊":"日常巡诊";cargo="医疗用品";
                detail=$"服务本地 {_population} 位居民";
                reason=emergency?"出现缺粮，增派巡诊车。":"平时巡诊，缺粮时增加出车次数。";
                if(emergency)runs+=2;break;
            case 7:
                active=!_researchOnHold;task=_tech.ProjectId<0?"观测分析":"技术研究";cargo="样本";
                detail=_tech.ProjectId<0?"研究项目已完成":$"{_tech.Project}  ·  {_tech.Progress} / {_tech.Required} 点";
                reason=active?"与城内研究人员交换样本和数据。":"本文明有聚落缺粮，暂停研究。";break;
            default:
                active=(Age>=7||_existingPort)&&_relay.Active;task="飞船起降";cargo="旅客";
                detail=active?"中继站在线  ·  港口开放":_relay.Visible?"中继站离线":$"中继工程 {_relay.Invested} / 100";
                reason=active?"地面接驳车往返于城镇和星际港。":"等待本站参与的中继工程上线。";break;
        }
        return new(kind,level,work?level+1:level,progress,work,active,active?runs:0,task,cargo,detail,reason);
    }

    // Integrate each extra shift from the day its building actually opens.
    // A mid-journey upgrade should speed the carrier up without teleporting it.
    public double Cycles(FieldState state,long seconds)
    {
        double Shifts(int kind,int delay)=>Math.Max(0,Days(kind,seconds)-delay-_duration[kind])/365;
        double regular=Shifts(state.Kind,0);
        return regular*(Emergency && state.Kind is 3 or 6?3:1)+Shifts(state.Kind,410)+Shifts(4,410)+Shifts(5,410);
    }

    private int ActiveSites(long seconds)
    {
        int n=0;
        for(int i=0;i<Count;i++)if(Level(i,seconds)>0)n++;
        return n;
    }
}
