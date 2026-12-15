namespace Cosmos.Core;

/// <summary>Distances in parent radii. The port is at +Y at the epoch.
/// Keep the stellar origin separate until subtracting the observer.</summary>
public readonly record struct OrbitalVector(double X,double Y,double Z)
{
    public static OrbitalVector operator +(OrbitalVector a,OrbitalVector b)=>new(a.X+b.X,a.Y+b.Y,a.Z+b.Z);
    public static OrbitalVector operator -(OrbitalVector a,OrbitalVector b)=>new(a.X-b.X,a.Y-b.Y,a.Z-b.Z);
    public static OrbitalVector operator *(OrbitalVector a,double k)=>new(a.X*k,a.Y*k,a.Z*k);
    public double Dot(OrbitalVector b)=>X*b.X+Y*b.Y+Z*b.Z;
    public double Length=>Math.Sqrt(Dot(this));
}
public readonly record struct OrbitalFrame(OrbitalVector SystemOrigin,OrbitalVector BodyCenter,double Radius,OrbitalVector Anchor)
{
    public OrbitalVector SystemPoint(OrbitalVector local)=>BodyCenter+(Anchor+local)*Radius;
    public static OrbitalFrame At(World world,int planet,OrbitalVector anchor)
    {
        var p=world.Position(planet);
        // A chart unit here is only for converting the observer's coordinates.
        // Neither the display size nor the camera enters radio or flight time.
        var star=world.StellarLocation(world.SystemNumber);
        return new(new(star.X,0,star.Y),new(p.X,0,p.Y),1.0/24000,anchor);
    }
    public OrbitalVector Relative(OrbitalVector local,OrbitalFrame observer,OrbitalVector eye)=>
        (SystemOrigin-observer.SystemOrigin)+(BodyCenter-observer.BodyCenter)+
        ((Anchor+local)*Radius-(observer.Anchor+eye)*observer.Radius);
}
public static class OrbitalMotion
{
    // This is a social-time approximation, like the existing 23-day relay.
    // Phase is relative to the port meridian. Never cast the geological epoch to float.
    public const long Period=24*World.DaySeconds;
    public const double Radius=1.31;
    public static double Phase(long now,long orbit)=>Math.Tau*((now-orbit)%Period)/(double)Period;
    public static OrbitalVector Radial(double angle)=>new(Math.Sin(angle)*.94,Math.Cos(angle),Math.Sin(angle)*Math.Sqrt(1-.94*.94));
    public static OrbitalVector Position(long now,long orbit)=>Radial(Phase(now,orbit))*Radius;
    public static bool Covers(long now,long orbit)=>Position(now,orbit).Y>=1.06;
    public static bool Sunlit(long now,long orbit)
    {
        var r=Position(now,orbit);
        var along=r.Dot(new(-.48,.8,.36));
        return along>=0||Radius*Radius-along*along>=1;
    }
    public static long NextPass(long now,long orbit)=>now<orbit?orbit:checked(orbit+((now-orbit)/Period+1)*Period);
}
