using System.Text.Json;
using System.Text.Json.Serialization;

namespace Cosmos.Core;

// A fork changes rules *after* its last inherited yearly digest. Earlier years
// retain the previous chain, even when a later campaign is saved and rewound.
public enum StoryMap { Ordinary, River, Household, Junction, Floodplain, Forest, Passage, Constellation, Crossing }
public sealed record Chapter(int Number, int AfterYears, Chapter? Previous = null)
{
    // A named save can include old commands issued on the first second of a year.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public long AfterCommand { get; init; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool FromEcology { get; init; }
    public static string Rules(int number) => number switch
    {
        3 => "D1.0", 4 => "K1.0", 5 => "T1.0", 6 => "H1.0", 7 => "V1.0", 8 => "R1.0", 9 => "R1.1",
        10 => "S1.0", 11 => "S1.1", 12 => "S2.0", 13 => "S3.0", 14 => "S4.0", 15 => "S5.0",
        16 => "S6.0", 17 => "S7.0",
        _ => throw new ArgumentOutOfRangeException(nameof(number))
    };
    public static int Format(int number) => number + 4;
    public static bool Matches(int format, string? rules) =>
        format >= 7 && format <= World.ReleaseChapter + 4 && Rules(format - 4) == rules;
    public Chapter? At(int years)
    {
        Chapter? era=this;
        while (era!=null && era.AfterYears>years) era=era.Previous;
        return era;
    }
}

public sealed partial record CivSettings
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public Chapter? History { get; init; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public StoryMap Scene { get; init; }

    public CivSettings Extend(int through=World.ReleaseChapter, StoryMap scene=StoryMap.Ordinary) =>
        this with { Ecological=true, Frontier=true, History=new(through,0), Scene=scene };
    public static CivSettings River => Partnership.Extend(3,StoryMap.River) with
        { BayStock=164,RidgeStock=0,ValleyCapacity=1400 };

    private void ValidateHistory()
    {
        if(!Enum.IsDefined(Scene)) throw new ArgumentOutOfRangeException(nameof(Scene));
        int limit=World.ReleaseChapter+1, oldest=0, years=int.MaxValue;
        for(var c=History;c!=null;c=c.Previous)
        {
            if(!Frontier || c.Number<3 || c.Number>=limit || c.AfterYears<FrontierYears || c.AfterYears>years)
                throw new ArgumentException("扩展的规则或起算年份不合法。",nameof(History));
            if(c.AfterCommand<0 || c.AfterCommand!=0 && (c.Number<9 || Scene!=StoryMap.Ordinary) ||
               c.FromEcology && (c.AfterCommand==0 || c.Previous!=null || FrontierYears!=c.AfterYears))
                throw new ArgumentException("接续指令边界不合法。",nameof(History));
            limit=oldest=c.Number;
            years=c.AfterYears;
        }
        int minimum=Scene switch { StoryMap.River=>3,StoryMap.Household=>4,StoryMap.Junction=>5,
            StoryMap.Forest or StoryMap.Floodplain=>6,StoryMap.Passage or StoryMap.Crossing or StoryMap.Constellation=>7,_=>0 };
        if(minimum>0 && (oldest<minimum || years!=0 || Primordial || Interstellar))
            throw new ArgumentException("场景与开局规则不匹配。",nameof(Scene));
    }
}

public sealed partial class World
{
    public const int ReleaseChapter=17;
    public const string BuildVersion="0.16.0";
    public const string EditionName="重光版";
    public bool HasEmber => Phase>=17 && HasLake;
    public bool HasLake => Phase>=16 && HasHaven;
    public bool HasHaven => Phase>=15 && HasForge;
    public bool HasForge => Phase>=14 && HasIce;
    public bool HasIce => Phase>=13 && HasStation;
    public bool HasStation => Phase>=12 && HasSurvey;
    public bool HasSurvey => Phase>=11 && HasOrbital;
    private bool SupportsOrbitalSociety => !Settings.Interstellar && (Scene==StoryMap.Ordinary || Phase>=15 && IsDistant);
    public bool HasOrbital => Phase>=10 && SupportsOrbitalSociety;
    public bool HasCorrections => Phase>=9;
    public bool HasPaths => Phase>=8 && SupportsOrbitalSociety;
    public int Phase => Settings.History?.At(_annualDigests.Count)?.Number ?? 0;
    public bool HasCouncil => Phase>=3;
    public StoryMap Scene => Settings.Scene;
    public static string SaveDirectory(int phase) => phase switch
    {
        3=>"saves-council",4=>"saves-kin",5=>"saves-trade",6=>"saves-hazards",7=>"saves-passage",8=>"saves-paths",
        9=>"saves-revision",10=>"saves-orbital",11=>"saves-survey",12=>"saves-station",13=>"saves-ice",
        14=>"saves-forge",15=>"saves-haven",16=>"saves-lake",17=>"saves-ember",_=>"saves-frontier"
    };

    // Each local administration has a permanent id and precisely one home
    // planet. Territories and colonial offices never share an industry slot.
    private void AllocateOffices(int count)
    {
        int n=_homePlanets.Length;
        if(count<=n)return;
        Array.Resize(ref _homePlanets,count);
        Array.Resize(ref _proposals,count);
        Array.Resize(ref _developments,count);
        Array.Resize(ref _skyTrial,count);
        Array.Resize(ref _addresses,count*12);
        Array.Resize(ref _markets,count*12);
        Array.Resize(ref _trails,count);
        Array.Resize(ref _equipped,count);
        Array.Resize(ref _refunded,count);
        Array.Resize(ref _refundAt,count);
        var aid=new int[count,12];
        Array.Copy(_received,aid,_received.Length);
        _received=aid;
        for(int i=n;i<count;i++)
        {
            _proposals[i]=EmptyProposal(i);
            _developments[i]=Vacant(i);
            _homePlanets[i]=2;
        }
        Proposals=Array.AsReadOnly(_proposals);
        Developments=Array.AsReadOnly(_developments);
    }

    private int NewOffice(int planet,string name)
    {
        int id=Civilizations.Count;
        AllocateOffices(id+1);
        _homePlanets[id]=planet;
        Civilizations=Array.AsReadOnly(Civilizations.Append(new CivStatus(id,name,0,0,0,0,0,false)).ToArray());
        return id;
    }

    private void PrepareChapterOpening()
    {
        if(IsDeparture)PreparePassage();
        if(Scene==StoryMap.River) PrepareRiver();
        if(Scene==StoryMap.Household) PrepareForestHome();
        if(Scene==StoryMap.Junction) PrepareJunction();
        if(Scene is StoryMap.Floodplain or StoryMap.Forest)PrepareHazards();
    }

    internal void CompleteUpgrade(CivSettings rules,Chapter boundary)
    {
        if(Geological || _annualDigests.Count!=boundary.AfterYears || NextCommandId!=boundary.AfterCommand+1 ||
           Seconds!=SocialEpoch+boundary.AfterYears*YearSeconds || Phase>=boundary.Number ||
           rules.History?.At(_annualDigests.Count)!=boundary || Settings.History!=boundary.Previous)
            throw new InvalidDataException("接续指令未落在约定的年初。");
        int prior=Phase;
        Settings=rules;
        StartChapter(prior);
    }

    private void StartChapter(int prior)
    {
        if(Phase==prior)return;
        if(prior<3 && HasCouncil) BeginCouncil();
        if(prior<4 && HasFamilies) BeginFamilies();
        if(prior<5 && HasTrade) BeginTrade();
        if(prior<6 && HasHazards)BeginHazards();
        if(prior<7 && HasPassage)BeginPassage();
        if(prior<8 && HasPaths)BeginPaths(prior);
        if(prior<9 && HasCorrections && HasPassage)RecheckLaunchWindows();
        // The old year has already closed. Let an inherited, finished ship
        // submit its first proposal after the verified fork, before the next
        // annual review. The boundary itself must not consume any stock.
        if(prior<15 && HasHaven && Forge is {Phase:ForgePhase.Complete})
            NextHavenEvent=Seconds+1;
        if(prior<16 && HasLake && Haven!=null)
            NextLakeEvent=Seconds+1;
        if(prior<17 && HasEmber && Lake!=null)
            NextEmberEvent=Seconds+1;
        InvalidateIndustry();
    }

    private long NextChapterTime
    {
        get
        {
            long next=Math.Min(NextPathEvent,NextCourier);
            if(HasTrade)next=Math.Min(next,NextMarket);
            if(HasHazards)next=Math.Min(next,NextDisaster);
            if(HasPassage)next=Math.Min(next,NextFlightTime);
            if(HasOrbital)next=Math.Min(next,NextOrbitalTime);
            if(HasIce)next=Math.Min(next,NextIceEvent);
            if(HasForge)next=Math.Min(next,NextForgeEvent);
            if(HasHaven)next=Math.Min(next,NextHavenEvent);
            if(HasLake)next=Math.Min(next,NextLakeEvent);
            if(HasEmber)next=Math.Min(next,NextEmberEvent);
            return next;
        }
    }
    private void AdvanceChapterClock()
    {
        if(HasPaths)UpdateDrops();
        if(NextCourier<=Seconds)DeliverCouriers();
        if(HasHazards && NextDisaster<=Seconds)AdvanceHazards();
        if(HasTrade && NextMarket<=Seconds)AdvanceMarket();
        if(HasPassage && NextFlightTime<=Seconds)AdvanceFlights();
        if(HasOrbital && NextOrbitalTime<=Seconds)AdvanceOrbital();
        if(HasIce && NextIceEvent<=Seconds)AdvanceIce();
        if(HasForge && NextForgeEvent<=Seconds)AdvanceForge();
        if(HasHaven && NextHavenEvent<=Seconds)AdvanceHaven();
        if(HasLake && NextLakeEvent<=Seconds)AdvanceLake();
        if(HasEmber && NextEmberEvent<=Seconds)AdvanceEmber();
    }

    private void AfterChapterYear(YearReport report)
    {
        UpdateCouncil(report);
        if(HasFamilies) ReassignHomes();
        if(HasTrade)CloseStores(report);
        if(HasHazards)CloseHazardYear(report);
        if(HasPaths)ClosePaths(report);
        if(HasOrbital)CloseOrbitalYear(report);
        if(HasIce)CloseIceYear(report);
        if(HasForge)CloseForgeYear(report);
        if(HasHaven)CloseHavenYear(report);
        if(HasLake)CloseLakeYear(report);
        if(HasEmber)CloseEmberYear(report);
    }

    private object ChapterSnapshot()
    {
        object value=CivicSnapshot();
        if(HasFamilies)value=new{Civic=value,Kin=HouseholdSnapshot()};
        if(HasTrade)value=new{Society=value,Trade=TradeSnapshot()};
        if(HasHazards)value=new{Society=value,Hazards=HazardSnapshot()};
        if(HasPassage)value=new{Society=value,Voyage=FlightState(true)};
        if(HasPaths)value=new{Society=value,Paths=PathSnapshot()};
        if(HasOrbital)value=new{Society=value,Orbital=OrbitalSnapshot()};
        if(HasIce)value=new{Society=value,Ice=IceSnapshot()};
        if(HasForge)value=new{Society=value,Forge=ForgeSnapshot()};
        if(HasHaven)value=new{Society=value,Haven=HavenSnapshot()};
        if(HasLake)value=new{Society=value,Lake=LakeSnapshot()};
        if(HasEmber)value=new{Society=value,Ember=EmberSnapshot()};
        return value;
    }
    private object CivicSnapshot() => new
    {
        Works=IndustrySnapshot(),Places,Expeditions,FrontierLog,FrontierBalances,
        Council=CouncilSnapshot()
    };

    private void WriteChapters(BinaryWriter w)
    {
        w.Write(Phase);w.Write((int)Scene);
        for(var c=Settings.History!.At(_annualDigests.Count);c!=null;c=c.Previous)
        { w.Write(c.Number);w.Write(c.AfterYears);if(c.Number>=9){w.Write(c.AfterCommand);w.Write(c.FromEcology);} }
        w.Write(0);
        WriteCouncil(w);
        if(HasFamilies)WriteFamilies(w);
        if(HasTrade)WriteTrade(w);
        if(HasHazards)WriteHazards(w);
        if(HasPassage)WritePassage(w);
        if(HasPaths)WritePaths(w);
        if(HasOrbital)w.Write(JsonSerializer.Serialize(OrbitalSnapshot(HasHaven)));
        if(HasIce)w.Write(JsonSerializer.Serialize(IceSnapshot()));
        if(HasForge)w.Write(JsonSerializer.Serialize(ForgeSnapshot()));
        if(HasHaven)WriteHaven(w);
        if(HasLake)WriteLake(w);
        if(HasEmber)WriteEmber(w);
    }

    // Includes internal station clocks and serials as well as visible cargo,
    // crew, reports and modules. Compare at the fork, before any S3 activity.
    internal bool InheritsStation(World old) => !old.HasStation || HasStation &&
        JsonSerializer.Serialize(OrbitalSnapshot())==JsonSerializer.Serialize(old.OrbitalSnapshot());

    internal bool InheritsIce(World old) => !old.HasIce || HasIce &&
        JsonSerializer.Serialize(IceSnapshot())==JsonSerializer.Serialize(old.IceSnapshot());

    internal bool InheritsForge(World old) => !old.HasForge || HasForge &&
        JsonSerializer.Serialize(ForgeSnapshot())==JsonSerializer.Serialize(old.ForgeSnapshot());

    internal bool InheritsHaven(World old) => !old.HasHaven || HasHaven &&
        JsonSerializer.Serialize(HavenSnapshot())==JsonSerializer.Serialize(old.HavenSnapshot());

    internal bool InheritsLake(World old) => !old.HasLake || HasLake &&
        JsonSerializer.Serialize(LakeSnapshot())==JsonSerializer.Serialize(old.LakeSnapshot());
}

public sealed partial class SaveStore
{
    // Open the source with its own decoder before choosing a branch. Keep a
    // running manifest intact, even at New Year, until all flights have closed.
    public SaveSlot ImportNamed(SaveStore source,SaveSlot expected,string name)
    {
        var verified=source.Read(expected);
        if(verified.Slot.IsBackup || verified.Slot.Kind=="Auto")
            throw new InvalidDataException("请选择命名档案。");
        if(verified.World.Scene!=StoryMap.Ordinary)return ForkFrom(verified,name);
        return Upgrade(verified,name,World.ReleaseChapter);
    }

    // The source is always opened with its own decoder. No histories are
    // edited in place. Validate the inherited digest sequence before writing.
    public SaveSlot ImportChapter(SaveStore source,SaveSlot expected,string name,int through=World.ReleaseChapter)
        => Upgrade(source.Read(expected),name,through);

    private SaveSlot Upgrade((SaveSlot Slot,World World) verified,string name,int through)
    {
        var (parent,old)=verified;
        if(!old.Frontier && parent.Rules!=World.EcologyRules || old.Phase>=through || through>World.ReleaseChapter || through<3 ||
            old.Geological || old.Settlements.Count==0)
            throw new InvalidDataException("请选择较早版本在年初暂停时的聚落档案。原档已保留。");
        bool opening=(old.Seconds-old.SocialEpoch)%World.YearSeconds==0;
        // S1.0 has no survey ledger, even for retired satellites. S1.1
        // can cross the boundary once orders, flights and returns are closed.
        // A probe already at its destination is not an outstanding shipment.
        bool orbitalCommitment=through>=11 && old.WeatherSatellite is {Cancelled:false} weather &&
            (!old.HasSurvey || weather.Orbit==0 || weather.Transit>0 || weather.Inspection>0 ||
             weather.ArrivalDue>old.Seconds || old.SurveyReserved>0 ||
             old.SurveyLoaded>0 || old.SurveyMail.Any(m=>m.InTransit) ||
             old.SurveyFleet.Any(c=>c.Arrival>old.Seconds || c.InHold>0 ||
                 c.Kind==OrbitalPart.Cleaner && c.DeliveredAt==0));
        bool stationCommitment=through>=13 && old.Outpost is {} station &&
            (station.Trips.Any(t=>t.Active) || station.Modules.Any(m=>m.Due!=long.MaxValue) ||
             station.Reports.Any(r=>r.InTransit));
        // A finished mission may still have unsent reports or pending receipts.
        // The expiry clock on an already adopted record is safe to inherit.
        bool iceCommitment=through>=14 && old.Ice is {} ice &&
            (!ice.Finished || ice.Reports.Any(r=>r.InTransit || r.Adopted==0 && r.Next!=long.MaxValue));
        bool forgeCommitment=through>=15 && old.Forge is {} forge &&
            (!forge.Finished || forge.Active>0 || forge.Transit>0 || forge.Descent>0 ||
             forge.Reserved>0 || forge.ConstructionTransit>0 || forge.LiftCargo>0 || old.NextForgeEvent!=long.MaxValue);
        // Regular reviews continue indefinitely. Only unfinished work, active
        // manifests and undecided letters prevent a clean transfer to S6.
        bool havenCommitment=through>=16 && old.Haven is {} haven &&
            (haven.Active>0 || haven.Modules.Any(m=>m.Stage is HavenStage.Frame or HavenStage.Connecting or HavenStage.Trial) ||
             haven.Letters.Any(m=>m.Adopted==0 && m.Failure.Length==0));
        // The first proposal, a cargo still on its way, a partly assembled
        // mirror or an outstanding relocation must close under S6 rules.
        bool lakeCommitment=through>=17 && old.Lake is {} lake &&
            (lake.Choices.Count==0 || lake.Flight!=null || lake.Building!=null || lake.RoadDue!=long.MaxValue);
        if(through>=10 && (!opening || old.Scene!=StoryMap.Ordinary || old.Settings.Interstellar ||
            old.Fleet.Any(f=>f.Active) || orbitalCommitment || stationCommitment || iceCommitment || forgeCommitment ||
            havenCommitment || lakeCommitment))
            return ForkFrom(verified,name);
        if(!opening)throw new InvalidDataException("请在聚落年初接续。原档已保留。");
        long last=through>=9 && old.Scene==StoryMap.Ordinary
            ? old.Events.LastOrDefault(e=>e.Seconds==old.Seconds && e.CommandId.HasValue)?.CommandId??0 : 0;
        var rules=old.Settings with { Frontier=true,FrontierYears=old.Frontier?old.Settings.FrontierYears:old.Reports.Count,
            History=new(through,old.Reports.Count,old.Settings.History){AfterCommand=last,FromEcology=last>0 && !old.Frontier} };
        var copy=Timeline.ReplayCommands(old.Seed,rules,old.Events,old.Seconds,
            expectedEpoch:old.SocietyStart,expectedReports:old.Reports.Count);
        if(copy.Phase!=through || !old.AnnualDigests.SequenceEqual(copy.AnnualDigests) ||
           old.NextCommandId!=copy.NextCommandId || !old.Settlements.SequenceEqual(copy.Settlements) ||
           !old.Civilizations.SequenceEqual(copy.Civilizations) || old.Frontier && !old.Places.SequenceEqual(copy.Places) ||
           !old.Expeditions.SequenceEqual(copy.Expeditions) || !copy.InheritsStation(old) || !copy.InheritsIce(old) ||
           !copy.InheritsForge(old) || !copy.InheritsHaven(old) || !copy.InheritsLake(old) ||
           through>=12 && (!old.Stations.SequenceEqual(copy.Stations) ||
               !old.OrbitHistory.SequenceEqual(copy.OrbitHistory) ||
               !old.Developments.Select(d=>d.Materials).SequenceEqual(copy.Developments.Select(d=>d.Materials))))
            throw new InvalidDataException("年界聚落、队伍或历史不一致，接续已停止。原件未改。");
        copy.SetMetadata(NewId(),parent.Id,parent.RevisionId,old.OpeningRadius);
        copy.Paused=true;
        return Write(copy,name,null,"Branch",havenFocus:parent.HavenFocus,lakeFocus:parent.LakeFocus);
    }
}
