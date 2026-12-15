using System;
using System.Collections.Generic;
using System.Linq;
using Cosmos.Core;
using Godot;

/// <summary>
/// A living projection of settlement accounts. A named resident represents a fraction of an
/// existing settlement, never another person, another grant or another crop in the simulation.
/// </summary>
public partial class VistaVillage : Node2D
{
    private enum Trade { Farmer, Driver, Builder, Miller, Porter, Keeper, Watcher }
    private enum Journey { None, Resettle, Food, Knowledge }
    private enum Load { None, Grain, Hoe, Wood, Hammer, Journal, Bundle, Lamp }

    private sealed class Town(Settlement site, Vector2 center, float scale)
    {
        public readonly Settlement Place = site;
        public readonly Vector2 Center = center;
        public readonly float Scale = scale;
        public int Region => Place.RegionId;
        public int Civ => Place.CivId;
        public Vector2 Stretch => new(Civ == 0 ? Scale : -Scale, Scale);
        public Vector2 Point(Vector2 local) => Center + local * Stretch;
        public readonly List<Resident> People = [];
        public readonly Streets Roads = new();
        public DevelopmentState Tech = null!;
        public SettlementReport? Budget;
        public Climate Climate;
        public RelayState Tower = null!;
        public string Visit = "";
        public float VisitAt = -100, FoundedAt = -100;
        public int Amount;
        public int Age;
        public CityArchitecture Buildings = null!;
        public Tradition? Art;
        public FieldNetwork? Network;
        public FrontierPlace? Register;
        public bool Rebuilt,FromLanding;
        public long PioneeredAt=-1;
        public int OpenDays(long seconds)=>PioneeredAt<0?int.MaxValue:
            (int)Math.Clamp((seconds-PioneeredAt)/World.DaySeconds,0,365);
        public int FirstStyle => Buildings.First;
        public BuildingState Building(int lot, long seconds)
        {
            bool added=lot>=12 ? Age==Shops[lot-12].Age :
                lot>=0 && lot>=HomeCount(Math.Max(0,Age-1)) || lot==-6 && Age==4;
            var state=Buildings.At(lot,seconds,added);
            int day=OpenDays(seconds);
            if(day>=180)return state;
            int start=lot switch
            {
                0 or 1 or -2 or -5=>-1, -1=>0,-3=>12,-4=>23,-6=>33,
                _=>30+(lot*29+Region*7)%108
            };
            if(start<0)return state with {Level=1,Working=false,Waiting=false};
            if(day>=start+42)return state;
            return state with {Level=0,Target=1,Progress=Math.Max(0,(day-start)/42f),
                Working=day>=start,Waiting=day<start};
        }
        public int HomeCount(int age) => Math.Clamp((Place.Population + 109) / 110 +
            (age switch { 0 => 0, 1 => 1, 2 => 2, 3 => 3, 4 => 4, 5 => 6, _ => 7 }), 1,
            age == 0 ? 5 : age < 4 ? 7 : Dwellings.Length);
        public int Homes => HomeCount(Age);
    }

    private sealed class Resident(int id, string name, Trade trade)
    {
        public readonly int Id = id;
        public readonly string Name = name;
        public readonly Trade Role = trade;
        public Town Home = null!;
        public Vector2 Pos, Goal, Offset;
        public readonly List<Vector2> Stops = [];
        public int NextStop;
        public int People, Index, House;
        public int Stage, Trips, Shift;
        public float ArrivalUntil = -1;
        public float Rest, Gait, Face = 1;
        public bool Walking;
        public string Doing = "", Reason = "";
        public Load Cargo;
        public Journey Journey;
        public int From, To, Delivery;
        public float Began, Duration, Side;
        public bool Returning;
    }

    // Same street addresses across centuries. Sites 0 and 1 survive as the old quarter.
    private static readonly Vector2[] Dwellings =
    [
        new(-127,-10), new(119,-10), new(-57,-56), new(47,-57),
        new(-112,-56), new(73,42), new(-79,36), new(-130,31),
        new(128,35), new(-81,72), new(75,71), new(-23,-72)
    ];
    private static readonly Vector2 Plaza = new(3, 4), Depot = new(72,-12), Shop = new(-27,54), Market = new(29,47);
    private static readonly Vector2 Mill = new(-79,-9), Hall = new(0,-34), Sky = new(91,-57);
    private static readonly Vector2[] Rows = [new(-115,56), new(-25,81), new(115,57)];
    private static readonly Trade[] Jobs =
    [
        Trade.Farmer, Trade.Driver, Trade.Builder, Trade.Porter, Trade.Miller, Trade.Keeper,
        Trade.Watcher, Trade.Farmer, Trade.Porter, Trade.Farmer, Trade.Builder, Trade.Miller,
        Trade.Farmer, Trade.Porter, Trade.Keeper, Trade.Farmer, Trade.Builder, Trade.Porter,
        Trade.Farmer, Trade.Keeper, Trade.Farmer, Trade.Watcher, Trade.Miller, Trade.Builder
    ];
    private static readonly string[] Given =
    [
        "阿禾","木笙","青槐","小满","柳芽","石榴","星野","清河","云舟","初晴","洛川","岚月",
        "阿穗","柚子","南风","白露","石青","甘霖","陆遥","椿雨","小溪","知远","海棠","杏林",
        "晴川","谷雨","阿陶","北辰","松岚","冬青","河洛","露草","麦青","灯夏","若谷","梨花",
        "石竹","茉莉","春生","长河","千帆","晓星","锦葵","云雀","橡子","舟宁","春芽","玄石"
    ];

    private World? _earth;
    private int _planet, _yearCount = -1, _eventCount, _nextId, _nextName;
    private long _lastTick;
    private float _time, _light = 1f;
    private bool _quiet;
    private readonly List<Town> _towns = [];
    private readonly Dictionary<int, Resident> _roster = [];

    public int Count => _roster.Values.Count(AtHome) + _assigned.Count;
    public int MovingCount => _roster.Values.Count(p => p.Journey != Journey.None);
    private bool AtHome(Resident p)=>_homeShares.GetValueOrDefault(p.Id,p.People)>0;
    public int HouseholdPopulation(int id) => _homeShares.GetValueOrDefault(id,
        _roster.GetValueOrDefault(id)?.People ?? (_assigned.ContainsKey(id)?1:0));
    public int ResidentPopulation(int region) => _roster.Values.Where(p => p.Home.Region == region)
        .Sum(p => HouseholdPopulation(p.Id)) + _assigned.Values.Count(w=>w.Site.Region==region);
    public int PickCourier() => _roster.Values.FirstOrDefault(p => p.Journey == Journey.Food && AtHome(p))?.Id ?? -1;
    public int PickMigrant() => _roster.Values.FirstOrDefault(p => p.Journey == Journey.Resettle && AtHome(p))?.Id ?? -1;
    public int PickResident(int region)
    {
        var members = _roster.Values.Where(p => p.Home.Region == region && AtHome(p)).ToArray();
        // Direct selection should be reproducible by clicking the visible person.
        var visible=members.Where(p=>Hit(Pin(p),7)==p.Id).ToArray();
        return (visible.FirstOrDefault(p=>p.Journey!=Journey.None) ??
            visible.FirstOrDefault(p=>p.Role==Trade.Farmer) ?? visible.FirstOrDefault() ??
            members.FirstOrDefault())?.Id ?? -1;
    }

    public int Hit(Vector2 worldPosition, float tolerance)
    {
        int nearest=-1;
        float range=Math.Max(tolerance,7),depth=float.NegativeInfinity;
        var cover=SurfaceAt(worldPosition);
        foreach(var p in _roster.Values)
        {
            if(!AtHome(p))continue;
            var delta=worldPosition-Pin(p);
            float distance=delta.Length();
            if(distance>Math.Max(range,12))continue;
            float foot=p.Pos.Y+p.Offset.Y;
            if(cover is {} wall && wall.Depth>foot)continue;
            var scale=PersonScale(p);
            if(Math.Abs(delta.X)<=4.7f*scale && delta.Y>=-10*scale && delta.Y<=8*scale)
            {
                if(foot<depth)continue;
                nearest=p.Id;
                depth=foot;
            }
            else if(float.IsNegativeInfinity(depth) && cover==null && distance<=range && !Obscured(p,Pin(p)))
            {
                nearest=p.Id;
                range=distance;
            }
        }
        return nearest;
    }

    private static Vector2 Pin(Resident p) => p.Pos + p.Offset + Vector2.Up * (8 * PersonScale(p));
    private static float PersonScale(Resident p) => p.Journey == Journey.None
        ? Math.Max(.69f, (p.Home.Age>=4?.87f:1.03f) * p.Home.Scale) : 1.15f;
    public (Vector2 Position, int Region, string Name, string Activity, string Detail)? Inspect(int id)
    {
        if (!_roster.TryGetValue(id, out var p) || !AtHome(p)) return null;
        string job = p.Role switch
        {
            Trade.Farmer => "农夫", Trade.Driver => "车夫", Trade.Porter => "挑夫",
            Trade.Builder => "木匠", Trade.Miller => "磨坊主", Trade.Keeper => "仓管",
            _ => p.Home.Tech.Observatory ? "观星人" : "巡夜人"
        };
        if(p.Home.Age==0) job=p.Role switch
        {
            Trade.Builder=>"搭帐人", Trade.Watcher=>"守夜人", Trade.Miller=>"晒粮人",
            Trade.Farmer=>"采集者", Trade.Keeper=>"保管人", _=>"搬运人"
        };
        else if(p.Home.Age>=4) job=p.Role switch
        {
            Trade.Builder=>p.Home.Age>=6?"工程师":"建筑工", Trade.Watcher=>"观测员",
            Trade.Miller=>"设备技师", Trade.Driver=>"司机", Trade.Porter=>"配送员",
            Trade.Keeper=>"仓库管理员", _=>p.Home.Age>=5?"温室种植员":"农场主"
        };
        return (Pin(p), p.Home.Region, p.Name + " · " + job, p.Doing, p.Reason);
    }

    private int _flightCount=-1,_shipLog=-1;
    public void Present(World world, int planet, float seconds, float daylight, bool reduceFlash)
    {
        if (planet is < 1 or > 3) return;
        bool fresh = !ReferenceEquals(_earth, world) || _planet != planet ||
            _lastTick > world.Seconds || seconds < _time;
        var dt = fresh ? 0 : Math.Max(0, seconds - _time);
        _earth = world;
        _planet = planet;
        _lastTick = world.Seconds;
        _time = seconds;
        _light = Math.Clamp(daylight, 0, 1);
        _quiet = reduceFlash;
        if (fresh)
        {
            _towns.Clear();
            _roster.Clear();
            _nextId = 1;
            _nextName = 0;
            _yearCount = -1;
            _eventCount = world.Events.Count;
        }
        bool newYear = _yearCount != world.Reports.Count || _towns.Count != world.Settlements.Count(s => s.PlanetId == planet && s.Population > 0);
        bool action = _eventCount != world.Events.Count;
        if(world.HasPassage && (_flightCount!=world.Fleet.Count || _shipLog!=world.Logbook.Count))
        {
            _flightCount=world.Fleet.Count;_shipLog=world.Logbook.Count;
            action=true;
        }
        if (newYear || action)
        {
            CacheAddresses(world);
            Reconcile(world, fresh, newYear);
            _yearCount = world.Reports.Count;
            _eventCount = world.Events.Count;
        }
        UpdatePioneers(world);
        foreach (var person in _roster.Values)
        {
            if (person.Journey != Journey.None) Travel(person);
            else Walk(person, Math.Min(dt, 3f));
        }
        if (dt > 0 || fresh)
            foreach (var town in _towns) GiveWay(town, fresh ? 1 : Math.Min(1, dt * 7));
        QueueRedraw();
    }

    private static int CrewCount(int n) => n <= 0 ? 0 : Math.Clamp((n + 49) / 50, Math.Min(n, 4), 24);
    private static int Share(int total, int groups, int index) => total / groups + (index < total % groups ? 1 : 0);
    private static int Key(int civ, int region) => civ * 12 + region;
    private Town? Home(int civ, int region) => _towns.FirstOrDefault(t => t.Civ == civ && t.Region == region);

    private Resident MakePerson(int index)
    {
        int n = _nextName++;
        string name = Given[n % Given.Length];
        if (n >= Given.Length) name = "叶林苏顾温陆江桑秦白"[(n / Given.Length - 1) % 10] + name;
        return new Resident(_nextId++, name, Jobs[index % Jobs.Length]);
    }

    private void Reconcile(World world, bool fresh, bool newYear)
    {
        // Keep the same leaders through an ordinary year, and carry a real family across the
        // road when it migrates. Balancing the remainder never changes the world's population.
        _fieldTick=-1;
        // A town can change scale or ownership before the next draw. Never
        // resolve input against a façade from the previous settlement layout.
        _surfaces.Clear();
        if(fresh)_approaches.Clear();
        _treeRoadClearance.Clear();
        _assigned.Clear();
        _homeShares.Clear();
        var old = _towns.ToDictionary(t => Key(t.Civ,t.Region));
        _towns.Clear();
        _roster.Clear();
        var forecast = world.Geological ? null : world.Forecast();
        var report = world.Reports.LastOrDefault();
        if (world.Geological || report?.EndSeconds < world.SocialEpoch) report = null;
        var sites = world.Settlements.Where(s => s.PlanetId == _planet && s.Population > 0).ToArray();
        foreach (var place in sites)
        {
            var key = Key(place.CivId,place.RegionId);
            bool shared = sites.Count(s => s.RegionId == place.RegionId) > 1 ||
                world.Frontier && PlotCount(place.RegionId)>1;
            float scale = shared ? .51f*PlotScale(place.RegionId) : Math.Clamp(.68f + place.Population / 3125f, .69f, 1.02f);
            var center = VistaLand.Site(place.RegionId) + (world.Frontier?PlotOffset(place.RegionId,place.CivId):shared ? new Vector2(place.CivId == 0 ? -87 : 87, 0) : Vector2.Zero);
            int age = world.TownAge(place.CivId,place.RegionId);
            var town = new Town(place, center, scale)
            {
                Age = age,
                Register = world.Frontier ? world.Place(place.CivId,place.RegionId) : null,
                Rebuilt = world.Frontier && _oldPlaces[place.RegionId]!=null,
                Buildings = new CityArchitecture(world,place),
                Tech = world.Development(place.CivId),
                Tower = world.Station(_planet),
                Budget = forecast?.Rows.FirstOrDefault(r => r.PlanetId == place.PlanetId && r.CivId == place.CivId && r.RegionId == place.RegionId),
                Climate = world.Climate(_planet, place.RegionId)
            };
            town.Art=ReadTradition(world,town);
            if(town.Register is {} origin && (origin.ParentId>0 || town.Rebuilt) && world.Year==origin.Founded+1)
                town.PioneeredAt=world.Seconds-(world.Seconds-world.SocialEpoch)%World.YearSeconds;
            if(world.Colony is {} colony && colony.Port.System==world.SystemNumber && colony.Port.Planet==_planet &&
                town.Register?.Id==colony.Port.Town)
            {
                // Never reset the building clock at the next census. A landing
                // is registered at the boundary, while pioneers arrive before it.
                town.PioneeredAt=colony.Founded;
                town.FromLanding=true;
            }
            if (old.TryGetValue(key, out var last) && last.Register?.Id!=town.Register?.Id)
                old.Remove(key);
            if (old.TryGetValue(key, out var prior))
            {
                town.Visit = prior.Visit;
                town.VisitAt = prior.VisitAt;
                town.FoundedAt = prior.FoundedAt;
                town.Amount = prior.Amount;
            }
            if(town.Budget!=null)town.Network=new FieldNetwork(world,place,town.Buildings,forecast!);
            town.Roads.LayOut(town);
            _towns.Add(town);
        }

        var transfers = new Dictionary<int,List<(int From,int People,List<Resident> Group)>>();
        if (newYear && report != null)
        {
            foreach (var move in report.Rows.Where(r => r.PlanetId == _planet && r.Outgoing > 0 &&
                r.TargetId >= 0 && r.Choice.Kind!="Pioneer"))
            {
                var dest = Key(move.CivId,move.TargetId);
                if (!transfers.TryGetValue(dest, out var batches)) transfers[dest] = batches = [];
                var crew = new List<Resident>();
                int count = CrewCount(move.Outgoing);
                if (!fresh && old.TryGetValue(Key(move.CivId,move.RegionId), out var from))
                {
                    // Keep a range of skills both here and at the destination. The first
                    // farmer leaves with the group and can be followed into the new home.
                    int free = Math.Max(0, from.People.Count - CrewCount(move.FinalPopulation - move.Incoming));
                    var volunteers = from.People.GroupBy(p => p.Role)
                        .SelectMany(group => group.Select((p,i) => (person:p, rank: p.Role == Trade.Farmer && i == 0 ? -1 :
                            i + (i == group.Count() - 1 ? 24 : 0) + (p.Role == Trade.Driver ? 48 : 0))))
                        .OrderBy(entry => entry.rank).Select(entry => entry.person)
                        .Take(Math.Min(count, free)).ToArray();
                    foreach (var p in volunteers) { crew.Add(p); from.People.Remove(p); }
                }
                batches.Add((move.RegionId,move.Outgoing,crew));
            }
        }

        foreach (var town in _towns)
        {
            var key = Key(town.Civ,town.Region);
            old.TryGetValue(key,out var prior);
            transfers.TryGetValue(key,out var batches);
            int settled = town.Place.Population - (batches?.Sum(b => b.People) ?? 0);
            int locals = !newYear && prior != null ? prior.People.Count : CrewCount(settled);
            for (int i = 0; i < locals; ++i)
            {
                var p = prior?.People.ElementAtOrDefault(i);
                bool arriving = p == null;
                p ??= MakePerson(i);
                int size = !newYear && !arriving ? p.People : Share(settled,locals,i);
                AddResident(town,p,size,arriving);
                if (newYear && p.Journey != Journey.None)
                {
                    p.Journey = Journey.None;
                    p.Pos = town.Point(Plaza);
                }
            }
            if (batches == null) continue;
            foreach (var batch in batches)
            {
                int groups = CrewCount(batch.People);
                for (int i = 0; i < groups; i++)
                {
                    var p = batch.Group.ElementAtOrDefault(i) ?? MakePerson(i);
                    AddResident(town,p,Share(batch.People,groups,i),true);
                    BeginJourney(p, Journey.Resettle, batch.From, town.Region, batch.People, i, fresh);
                    if (settled == 0 && town.People.Count == 1 && !world.Frontier)
                        town.FoundedAt = p.Began + p.Duration;
                }
            }
        }

        if (newYear && report != null)
        {
            foreach (var delivery in report.Diplomacy)
            {
                if (delivery.PlanetId != _planet || delivery.Amount <= 0 || delivery.Kind is not ("Food" or "Knowledge")) continue;
                var origin = Home(delivery.FromCivId,delivery.FromRegionId);
                var driver = origin?.People.Where(p => p.Journey == Journey.None)
                    .OrderBy(p => p.Role == Trade.Driver ? 0 : 1).FirstOrDefault();
                if (driver != null) BeginJourney(driver,delivery.Kind == "Food" ? Journey.Food : Journey.Knowledge,
                    delivery.FromRegionId,delivery.ToRegionId,delivery.Amount,0,fresh);
            }
        }

        for (int i = _eventCount; i < world.Events.Count; ++i)
        {
            var e = world.Events[i];
            if (e.CommandId == null || e.Kind is not ("Aid" or "Signal" or "Inspire")) continue;
            foreach (var town in _towns)
            {
                if (e.TargetId != _planet || e.RegionId != town.Region || e.CivId >= 0 && e.CivId != town.Civ) continue;
                town.Visit = e.Kind;
                town.VisitAt = _time;
                town.Amount = e.Amount;
            }
        }
        foreach (var p in _roster.Values)
        {
            if (p.Journey != Journey.None) continue;
            if(p.Home.Roads.Piers.Count>0)
            {
                Vector2 at=(p.Pos-p.Home.Center)/p.Home.Stretch;
                if(!p.Home.Roads.OnDeck(at,-1))p.Pos=p.Home.Point(p.Home.Roads.Entrance(at));
            }
            p.Rest = 0;
            Assign(p);
        }
    }

    private void AddResident(Town town, Resident p, int n, bool create)
    {
        p.Home = town;
        p.People = n;
        p.Index = town.People.Count;
        p.House = (p.Id + p.Id / 6 + 2) % town.Homes;
        if (create)
        {
            p.Stage = (p.Id * 3) % 4;
            p.Gait = p.Id * 2.9f;
            p.Pos = town.Point(town.Roads.Entrance(new Vector2((p.Id * 71) % 251 - 125, (p.Id * 47) % 111 - 26)));
        }
        town.People.Add(p);
        _roster.Add(p.Id,p);
    }

    private void BeginJourney(Resident p, Journey trip, int from, int to, int amount, int i, bool restoring)
    {
        p.From = from;
        p.To = to;
        p.Delivery = amount;
        p.Journey = trip;
        p.Side = trip == Journey.Resettle ? i % 2 == 0 ? -3f : 3f : 0;
        p.Duration = trip == Journey.Resettle ? 8.5f : 6.5f;
        float age = restoring ? (_earth!.Day - 1) * 18 / 365f : 0;
        p.Began = _time - age - (trip == Journey.Resettle ? Math.Max(0, 1.9f - .42f * i) : .98f);
        p.Returning = false;
        p.Doing = "";
        p.Rest = 0;
        p.Offset = Vector2.Zero;
    }

    private void Travel(Resident p)
    {
        float phase = Math.Max(0,(_time - p.Began) / p.Duration);
        bool returning = p.Journey != Journey.Resettle && phase >= 1;
        if (phase >= (p.Journey == Journey.Resettle ? 1 : 2))
        {
            if (p.Journey == Journey.Resettle) p.ArrivalUntil = p.Began + p.Duration + 2.6f;
            p.Journey = Journey.None;
            p.Returning = false;
            p.Pos = p.Home.Center;
            p.Stage = 0;
            p.Rest = 0;
            Assign(p);
            return;
        }
        float t = returning ? 2 - phase : phase;
        var road = VistaLand.Route(p.From,p.To,t);
        var ahead = VistaLand.Route(p.From,p.To,Math.Clamp(t+.003f,0,1));
        var tangent = (ahead - road).Normalized();
        if (Math.Abs(tangent.X) > .02f) p.Face = Math.Sign(tangent.X) * (returning ? -1 : 1);
        p.Pos = road + new Vector2(-tangent.Y,tangent.X) * p.Side;
        p.Gait = phase * 54 + p.Id;
        p.Walking = true;
        if (p.Returning == returning && p.Doing != "") return;
        var world = _earth!;
        var name = world.Regions(_planet)[p.To].Name;
        string from = world.Regions(_planet)[p.From].Name;
        p.Returning = returning;
        p.Cargo = returning ? Load.None : p.Journey switch
        {
            Journey.Food => Load.Grain, Journey.Resettle => Load.Bundle, _ => Load.Journal
        };
        if (returning)
        {
            p.Doing = $"正返回{from}";
            p.Reason = p.Journey == Journey.Food ? $"已给{name}送去 {p.Delivery} 粮" : $"已把技术传给{name}";
        }
        else if (p.Journey == Journey.Resettle)
        {
            p.Doing = $"带着 {p.People} 人前往{name}";
            p.Reason = $"{from}缺粮，共 {p.Delivery} 人迁出";
        }
        else
        {
            p.Doing = p.Journey == Journey.Food ? $"给{name}送去 {p.Delivery} 份粮食" : $"前往{name}传授技术";
            p.Reason = p.Journey == Journey.Food ? $"{from}分出余粮，补上邻村的缺口" : $"{from}与{name}交流研究";
        }
    }
}
