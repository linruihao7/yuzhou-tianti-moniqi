namespace Cosmos.Core;

public enum BeaconKind { Invitation, Clearance, Decline, DockReport, Inquiry }
public sealed record Beacon(int Id,BeaconKind Kind,PortAddress From,PortAddress To,long Sent,long Due,
    double Distance,int People,int Provisions,int AnswerTo,int Task,string Text,long Processed=0,bool Missed=false)
{
    public bool InTransit=>Processed==0;
    public bool Heard=>Processed>0 && !Missed;
    public double Progress(long now)=>Math.Clamp((now-Sent)/(double)(Due-Sent),0,1);
}
public sealed record PortNews(int Listener,int Subject,int Message,long Learned,long Measured,int Population,
    int Supplies,bool Permitted,int Trust,string Decision);

public sealed partial class World
{
    private readonly List<Beacon> _signals=[];
    private readonly List<PortNews> _accords=[];
    private long _nextBroadcast=long.MaxValue;
    public IReadOnlyList<Beacon> Transmissions=>_signals.AsReadOnly();
    public IReadOnlyList<PortNews> Embassy=>_accords.AsReadOnly();
    public PortNews? HeardAbout(int listener,int subject)=>_accords.LastOrDefault(n=>n.Listener==listener && n.Subject==subject);
    public bool LocallyGoverned(int receiver,int other)=>HeardAbout(receiver,other) is not {} report ||
        Seconds-report.Learned>=3*YearSeconds;
    public (double X,double Y) StellarLocation(int system)
    {
        _=Sector(system);
        double lightYear=YearSeconds/(double)SecondsPerUnit;
        return system switch{0=>(0,0),1=>(.96*lightYear,.72*lightYear),_=>(-.84*lightYear,1.44*lightYear)};
    }
    public double LightPath(int a,int b)
    {
        var p=StellarLocation(a);var q=StellarLocation(b);
        return Math.Sqrt(Math.Pow(p.X-q.X,2)+Math.Pow(p.Y-q.Y,2));
    }
    public long SignalTime(int a,int b)=>TravelSeconds(LightPath(a,b));
    private void BeginStarMail()
    {
        foreach(var other in _distant)
            Broadcast(BeaconKind.Invitation,AddressOf(1),other.AddressOf(1),0,0,"白湾想派出一艘移民船，能否接纳三十二人？");
    }
    private void Broadcast(BeaconKind kind,PortAddress from,PortAddress to,int answer,int ship,string text)
    {
        var local=ResolvePort(from);
        if(local is not {Active:true} || from.System==to.System)return;
        double path=LightPath(from.System,to.System);
        long arrive=Seconds+TravelSeconds(path);
        _signals.Add(new(_signals.Count+1,kind,from,to,Seconds,arrive,path,local.Population,local.Stock,answer,ship,text));
        _nextBroadcast=Math.Min(_nextBroadcast,arrive);
    }
    private void ProcessStarMail()
    {
        _nextBroadcast=long.MaxValue;
        int before=_signals.Count;
        for(int i=0;i<before;i++)
        {
            var s=_signals[i];
            if(!s.InTransit)continue;
            if(s.Due>Seconds){_nextBroadcast=Math.Min(_nextBroadcast,s.Due);continue;}
            var target=Sector(s.To.System);
            var here=ResolvePort(s.To);
            if(here is not {Active:true} || !target.CanTransmit(here.CivId) ||
                s.To.System==0 && !_listening)
            {
                _signals[i]=s with{Processed=Seconds,Missed=true};
                continue;
            }
            _signals[i]=s with{Processed=Seconds};
            // Local officials know their own store and the *sent* figures.
            // They never query the other system's current population or AI.
            var prior=HeardAbout(s.To.System,s.From.System);
            int trust=prior?.Trust??0;
            // Only heard reports establish a prior acknowledgement. A lost
            // report can still be confirmed by the first successful resend.
            bool duplicate=HasCorrections && s.Kind==BeaconKind.DockReport &&
                _signals.Any(other=>other.Id!=s.Id && other.Heard && other.Kind==BeaconKind.DockReport &&
                    other.Task==s.Task && other.From==s.From && other.To==s.To);
            bool admit=s.Kind switch
            {
                BeaconKind.Invitation=>here.Stock>=24 && (target.CrisisAt(here.Id) is not {Active:true}),
                BeaconKind.Decline=>false,_=>true
            };
            Flight? localArrival=null;
            if(s.Kind==BeaconKind.Inquiry && Mission(s.Task) is {Deliveries:1} confirmed &&
                confirmed.To.System==target.SystemNumber && confirmed.End<=Seconds)
                localArrival=confirmed;
            string result=s.Kind switch
            {
                BeaconKind.Invitation=>admit?"当地议会同意接纳，回信已发出":"当地粮食或人力紧张，婉拒来访",
                BeaconKind.Clearance=>"收到许可，安排船坞和发射窗口",
                BeaconKind.Decline=>"收到婉拒，暂缓出发",
                BeaconKind.Inquiry=>localArrival==null?"收到查询，本港还没有靠岸记录":"收到查询，核对本港记录后补发回执",
                BeaconKind.DockReport when duplicate=>"再次收到同一航次的靠岸回执，已核对原登记，信任不重复增加",
                _=>"收到靠岸回执，母城确认旅客已经安置"
            };
            _accords.Add(new(s.To.System,s.From.System,s.Id,Seconds,s.Sent,s.People,s.Provisions,admit,
                Math.Clamp(trust+(duplicate || s.Kind==BeaconKind.Inquiry?0:admit?8:-2),-100,100),result));
            target.CouncilNote(Seconds,"StarMail",here.CivId,here.CivId,here.Id,0,0,0,
                $"收到{Sector(s.From.System).SunName}第 {s.Id} 封来信。"+result);
            if(s.Kind==BeaconKind.Invitation)
                Broadcast(admit?BeaconKind.Clearance:BeaconKind.Decline,s.To,s.From,s.Id,0,
                    admit?"同意靠岸，请按航图前来。":"当地暂时无法接收移民。");
            if(localArrival is {} confirmedShip)WelcomeVoyagers(confirmedShip,s.Id);
            if(s.Kind==BeaconKind.Clearance && !_fleet.Any(t=>t.To.System==s.From.System))
                OrderFlight(FlightKind.Passage,s.To,s.From,s.Id);
        }
    }
    private void WelcomeVoyagers(Flight f,int inquiry=0)
    {
        Broadcast(BeaconKind.DockReport,f.To,f.From,inquiry>0?inquiry:f.Permission,f.Id,$"{f.CallSign}已经抵达，{f.Passengers} 人登记完成。");
    }
    private void Reconnect()
    {
        if(!IsDistant || !CanTransmit(0))return;
        foreach(var sector in _distant)
        {
            int id=sector.SystemNumber;
            // A receiver switch is local. Neither arrivals nor return signals
            // awaiting delivery are available to the officials on the home world.
            var outgoing=_signals.LastOrDefault(s=>s.From.System==0 && s.To.System==id);
            if(outgoing==null || Seconds<outgoing.Due+(outgoing.Due-outgoing.Sent))continue;
            var ship=_fleet.FirstOrDefault(f=>f.To.System==id);
            if(ship==null)
            {
                Broadcast(BeaconKind.Invitation,outgoing.From,outgoing.To,0,0,"恢复联络后重新询问靠岸许可。");
                continue;
            }
            if(ship.Departed==0 || HeardAbout(0,id)?.Message is not int ack ||
                _signals[ack-1].Kind==BeaconKind.DockReport)continue;
            var destination=_signals[ship.Permission-1].From;
            Broadcast(BeaconKind.Inquiry,ship.From,destination,ship.Permission,ship.Id,
                $"白湾恢复接收，请核对{ship.CallSign}的靠岸记录。");
        }
    }
}
