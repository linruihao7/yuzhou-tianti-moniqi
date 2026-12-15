namespace Cosmos.Core;

// A berth belongs to a town incarnation. A reused vehicle retains its birth
// address even when a later manifest leaves a different berth.
public enum OrbitalPart { Stand, Carrier, Upper, Weather, Fairing, Truck, Radio, Mapper, Scout, Probe, Relay, Passenger, Cleaner, Station, Freighter, Mothership, IceProbe, Lander, Rover, Capsule, ForgeHull, OreCarrier, HavenShuttle }
public readonly record struct OrbitalId(PortAddress Builder,int Serial,OrbitalPart Part)
{
    public string Code=>$"{Builder.Code} · {Part}-{Serial}";
}
public sealed record Manifest(OrbitalId Vessel,PortAddress Source,int BuilderCiv,int Sortie,int Batch,long Ordered)
{
    public OrbitalId Part(OrbitalPart part)=>new(Source,Batch,part);
    public string Trip=>$"{Vessel.Code}/{Sortie}";
    public string Cargo=>$"{Source.Code}/B{Batch}";
    public Manifest Reuse(PortAddress port,int civ,int batch,long at)
    {
        if(batch<=0 || (port==Source && batch==Batch) || at<=Ordered)throw new ArgumentException("复飞需有新批次和较晚的签发时刻。");
        return new(Vessel,port,civ,checked(Sortie+1),batch,at);
    }
    public static Manifest First(PortAddress port,int civ,int batch,long at)
    {
        if(batch<=0 || port.Town<1 || port.Planet<1 || port.System<0 || civ<0 || at<0)throw new ArgumentOutOfRangeException(nameof(batch));
        return new(new(port,batch,OrbitalPart.Carrier),port,civ,1,batch,at);
    }
}
