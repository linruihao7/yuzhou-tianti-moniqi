namespace Cosmos.Core;

public sealed record SurveyEntry(long At,OrbitalId Id,string Text,int Number,int Previous,int Sortie);
public sealed record SurveyBid(long At,OrbitalPart Kind,int Score,int Wait,bool Accepted,string Reason);
public sealed record SurveyChart(int Planet,int Region,string Name,double Water,int Capacity,long Measured,long Learned,int Message);
public sealed record SurveyLetter(int Number,OrbitalId Sender,int Region,long Measured,long Sent=0,long Due=0,
    long Received=0,long Decoded=0,string Failure="",double Distance=0)
{
    public bool InTransit=>Sent>0&&Received==0&&Failure.Length==0;
}

// Launch, Release and Arrival share the mother ship's epoch even after a
// payload detaches. A craft exists in the fleet only from physical separation.
public sealed class SurveyCraft
{
    internal SurveyCraft(Manifest order,OrbitalPart kind,int target,long launch,long arrival,int cost,int parts)
    {
        Order=order;
        Id=order.Part(kind);
        Target=target;
        Launch=launch;Arrival=arrival;
        Cost=cost;Parts=parts;
    }
    public OrbitalId Id {get;}
    public Manifest Order {get;internal set;}
    public OrbitalId? Parent {get;internal init;}
    public OrbitalId? Victim {get;internal set;}
    public OrbitalPart Kind=>Id.Part;
    public string Name=>Label(Kind);
    internal static string Label(OrbitalPart kind)=>kind switch
    {
        OrbitalPart.Radio=>"通信星",OrbitalPart.Mapper=>"测绘星",OrbitalPart.Scout=>"探路船",
        OrbitalPart.Probe=>"绕飞探测器",OrbitalPart.Cleaner=>"清理船",_=>"气象星"
    };
    public string Status {get;internal set;}="在轨服务";
    public int Home=>Id.Builder.Planet;
    public int Target {get;}
    public long Launch {get;internal set;}
    public long Release {get;internal init;}
    public long Arrival {get;internal set;}
    public long ServiceEnd {get;internal init;}=long.MaxValue;
    public long RetiredAt {get;internal set;}
    public long CollectedAt {get;internal set;}
    public long DeliveredAt {get;internal set;}
    public long RepairAt {get;internal set;}
    public long KnownAt {get;internal set;}
    public bool Offline {get;internal set;}
    public bool Visible=>CollectedAt==0&&(Kind!=OrbitalPart.Cleaner||DeliveredAt==0);
    public bool Active=>Visible&&RetiredAt==0&&!Offline;
    public bool Powered=>Active;
    // Cost paid by the originating manifest. The detached probe carries
    // one of its parent's parts, never a second purchase at separation.
    public int Cost {get;internal set;}
    public int Parts {get;internal set;}
    public int Recovered {get;internal set;}
    public int InHold {get;internal set;}
    public double Progress(long now)=>Arrival<=Launch?1:Math.Clamp((now-Launch)/(double)(Arrival-Launch),0,1);

    private static OrbitalVector Track(long now,long epoch,int days,double radius,double tilt)
    {
        long period=days*World.DaySeconds;
        double phase=Math.Tau*((now-epoch)%period)/period;
        double along=Math.Sin(phase);
        return new OrbitalVector(along*Math.Cos(tilt),Math.Cos(phase),along*Math.Sin(tilt))*radius;
    }
    private static OrbitalVector LowOrbit(OrbitalPart kind,long now,long epoch)=>kind switch
    {
        OrbitalPart.Radio=>Track(now,epoch,37,1.64,-.42),
        OrbitalPart.Mapper=>Track(now,epoch,28,1.46,1.32),
        _=>OrbitalMotion.Position(now,epoch)
    };
    internal long VictimEpoch {get;set;}
    // Local planet radii. The client interpolates the two moving body
    // centres by Progress, then adds this offset in the same local frame.
    public OrbitalVector Position(long now)
    {
        if(Kind==OrbitalPart.Cleaner&&Victim is {} victim)
        {
            var target=LowOrbit(victim.Part,now,VictimEpoch);
            // Close radially on the target. The captured body leaves the
            // entity list exactly at the rendezvous and rides in the hold.
            double r=now<Arrival?Progress(now):Math.Clamp(1-(now-Arrival)/(10d*World.DaySeconds),0,1);
            return target*((1+(target.Length-1)*r)/target.Length);
        }
        if(Kind is OrbitalPart.Radio or OrbitalPart.Mapper)
            return LowOrbit(Kind,now,Launch);
        var carrier=Track(now,Arrival,52,1.92,-.66);
        if(Kind!=OrbitalPart.Probe)return carrier;
        double t=Math.Clamp((now-Release)/(double)(Arrival-Release),0,1);
        double blend=t*t*(3-2*t);
        // Separate along the normal to the flight plane. Before release
        // the child's position and velocity match the parent exactly.
        var probe=Track(now,Arrival,21,1.28,1.1);
        return carrier*(1-blend)+probe*blend;
    }
}
