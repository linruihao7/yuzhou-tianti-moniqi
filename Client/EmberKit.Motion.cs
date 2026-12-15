using Cosmos.Core;
using Godot;
using System;
using System.Collections.Generic;

internal sealed partial class EmberKit
{
    private readonly Dictionary<Tag,EmberFlight> _flights=[];
    private Transform3D _dock,_mine;
    private ForgeKit.Strata _rock;
    private static float Ease(float t)=>Mathf.SmoothStep(0,1,t);
    private float Angle(long time,int days)=>Mathf.Tau*((time-P.Start)%(World.DaySeconds*days))/(World.DaySeconds*days);

    private Transform3D PlanetAt(int system,long time)
    {
        // The home planet and every actual remote World use the same epoch
        // and orientation as the chart. Survey-only destinations use schematic
        // circular orbits, never consulted by the interstellar ledger.
        float a;
        if(system==0||_world.SystemNumber==0&&system<_world.SystemCount)
        {
            var target=system==0?_world:_world.Sector(system);
            var planet=target.Bodies[system==0?P.Source.Planet:2];
            double period=planet.PeriodDays*World.DaySeconds;
            a=(float)(planet.Phase+Math.Tau*((time-planet.EpochSeconds)%period)/period);
        }
        else a=Angle(time,system==1?412:279)+system*1.74f;
        var frame=new Basis(Vector3.Right,-.092f*system)*new Basis(Vector3.Up,-a);
        var basis=frame*new Basis(Vector3.Back,.59f)*new Basis(Vector3.Up,Angle(time,system+7));
        return new(basis,Suns[system]+frame.X*_orbits[system]);
    }
    private Transform3D DockAt(long time)
    {
        var home=PlanetAt(0,time);
        // Scaled assembly frame. +Y points away from the parent planet, +X is
        // the outward approach to both construction locks.
        var frame=new Basis(Vector3.Back,.45f)*new Basis(Vector3.Up,Angle(time,29)+.47f)*
            new Basis(Vector3.Right,1.19f);
        return Scale(new(frame,home.Origin+frame.Y*12.4f),PortScale);
    }
    private static Transform3D Berth(int station)=>station switch
    {
        0=>At(14,0,4),1=>At(14,0,-15),_=>At(-14,0,4)*Turn(Mathf.Pi)
    };
    private static Transform3D Moored(int station)=>Berth(station)*At(6.6f,0,0)*Turn(Mathf.Pi);
    private static Transform3D CollectorAt(EmberCollector c,long time)
    {
        var basis=new Basis(Vector3.Right,-(float)c.Inclination)*
            new Basis(Vector3.Up,Mathf.Pi*.5f-(float)c.Angle(time));
        float radius=(float)c.Radius*SunRadius;
        return Scale(new(basis,basis.Z*radius),radius*Mathf.Tau/c.Slots*.3975f);
    }
    private Transform3D ServiceAt(EmberCollector panel,long time)
    {
        var seat=CollectorAt(panel,time);
        var ship=seat*At(0,0,.84f)*Turn(Mathf.Pi*.5f);
        ship.Basis=ship.Basis.Orthonormalized().Scaled(Vector3.One*PortScale);
        return ship*At(-6.6f,0,0);
    }
    private static Transform3D Crossing(Transform3D from,Transform3D to,float u,float height)
    {
        // Leave the planetary plane before crossing the star. Final alignment
        // uses the berth's own axes. The lift vanishes at both endpoints.
        var frame=from.InterpolateWith(to,u);
        var a=from.Origin+Vector3.Up*height;
        var b=to.Origin+Vector3.Up*height;
        frame.Origin=from.Origin.BezierInterpolate(a,b,to.Origin,u);
        var heading=from.Origin.BezierDerivative(a,b,to.Origin,u);
        float align=Ease(Mathf.Min(u,1-u)*7);
        if(heading.LengthSquared()>.001f)
        {
            float k=frame.Basis.X.Length();
            var axes=frame.Basis.Orthonormalized().Slerp(Forward(heading),align);
            frame.Basis=axes.Scaled(Vector3.One*k);
        }
        return frame;
    }
    private Transform3D BuilderAt(EmberBuilder b)
    {
        var dock=_dock*Moored(b.Index);
        if(b.Target<0||b.Target>=P.Collectors.Count)return dock;
        var panel=P.Collectors[b.Target];
        long until=b.Due==long.MaxValue?_now+b.Remaining:b.Due;
        float u=Ease((float)b.Progress(_now));
        var clear=At(-25,0,0);
        switch(b.Leg)
        {
            case EmberLeg.Launch:return dock*At(-25*u,0,0);
            case EmberLeg.Cruise:
                return Crossing(DockAt(b.Since)*Moored(b.Index)*clear,ServiceAt(panel,until)*clear,u,40+9*b.Index);
            case EmberLeg.Approach:return ServiceAt(panel,_now)*At(-25*(1-u),0,0);
            case EmberLeg.Lock:case EmberLeg.Unload:case EmberLeg.Assemble:case EmberLeg.Trial:
                return ServiceAt(panel,_now);
            case EmberLeg.Return:
                if(u<.12f)return ServiceAt(panel,_now)*At(-25*Ease(u/.12f),0,0);
                if(u>.88f)return dock*At(-25*Ease((1-u)/.12f),0,0);
                long inset=(long)((until-b.Since)*.12);
                return Crossing(ServiceAt(panel,b.Since+inset)*clear,DockAt(until-inset)*Moored(b.Index)*clear,
                    (u-.12f)/.76f,44+8*b.Index);
            default:return dock;
        }
    }
    private static float ShipScale(EmberFlight f)=>f.Kind switch
    {
        EmberTrip.Scout or EmberTrip.Relay=>.109f,EmberTrip.Ark or EmberTrip.Evacuate=>.112f,_=>PortScale
    };
    private Transform3D Endpoint(EmberFlight f,bool inbound,long time)
    {
        int system=inbound?f.To:f.From;
        if(f.Kind==EmberTrip.Return&&inbound&&P.Dock.Scrapped==0)
            return DockAt(time)*Moored(2);
        float offset=f.Kind switch
        {
            EmberTrip.Scout=>-.93f,EmberTrip.Relay=>-1.72f,EmberTrip.Ark=>.28f,
            EmberTrip.Evacuate=>1.14f,EmberTrip.Return=>2.05f,_=>-2.45f
        };
        var body=PlanetAt(system,time);
        var plane=new Basis(Vector3.Back,.34f)*new Basis(Vector3.Up,Angle(time,43)+offset)*
            new Basis(Vector3.Right,1.05f);
        return Scale(new(plane,body.Origin+plane.Y*(inbound?12.8f:14.3f)),ShipScale(f));
    }
    private Transform3D Voyage(EmberFlight f)
    {
        float u=(float)f.Progress(_now);
        if(u<=0)return Endpoint(f,false,_now);
        if(u>=1)return Endpoint(f,true,_now);
        // Departure and destination are evaluated at their own epochs, so a
        // colony still orbiting its star cannot drag a cruising ship along.
        long end=f.Departed+f.Duration;
        var start=Endpoint(f,false,f.Departed);
        var finish=Endpoint(f,true,end);
        float height=93+13*(int)f.Kind;
        var crossing=Crossing(start,finish,u,height);
        // Distance compression on the interstellar chart only. Fade out the
        // exaggeration before entering the local approach envelope.
        float scale=(_mode==View.Galaxy&&!Turntable)?Mathf.Lerp(1,4.7f,Ease(Mathf.Min(u,1-u)*17)):1;
        return Scale(crossing,scale);
    }
    private void Register(EmberFlight? f,Tag tag)
    {
        if(f==null)return;
        var flight=Voyage(f);
        _flights.Add(tag,f);
        bool live=f.Failed==0&&(f.Active||f.Kind==EmberTrip.Return&&P.Dock.Online||
            f.Kind==EmberTrip.Ark&&P.Colony>0||tag.Id==Part.Scout&&P.Relays[f.To-1].Online);
        float span=tag.Id switch{Part.Scout=>18,Part.Ark when f.Kind==EmberTrip.Ark=>30,_=>14};
        int nearest=f.Progress(_now)>.5?f.To:f.From;
        Set(tag,flight,span,live,nearest);
    }
    private void Locate()
    {
        _systems=_world.SystemCount==2?2:3;
        _flights.Clear();
        for(int i=0;i<_systems;i++)
        {
            _orbits[i]=i==0?(P.Stress?Mathf.Max(53,_swarm.Radius+28):53):i==1?47:57;
            _worlds[i]=PlanetAt(i,_now);
            Set(new(Part.Star,i),new(Basis.Identity,Suns[i]),SunRadius*2,true,i);
            var surface=Scale(_worlds[i]*At(0,PlanetRadius+.067f,0),.102f);
            if(i==0)Set(new(Part.Home),surface,26,P.Extinct==0,0,new(0,1.42f,0));
            if(i==1&&P.Founded>0)Set(new(Part.Colony),surface,26,P.Colony>0,1,new(0,1.42f,0));
        }
        _dock=DockAt(_now);
        if(P.Dock.Built>0&&P.Dock.Scrapped==0)
            Set(Resolve(Part.Dock,0),_dock,37,P.Dock.Online,0,new(0,0,-7.41f));
        bool moon=_world.Forge?.Silver==true;
        int benches=Math.Clamp((_world.Forge?.Pit??0)+Math.Min(3,P.Extracted/48),0,6);
        _rock=new(moon,benches,Style);
        var mineFrame=new Basis(Vector3.Up,Cycle(37)+2.31f)*new Basis(Vector3.Right,1.07f);
        var mineCentre=_worlds[0].Origin+mineFrame.Y*19.4f;
        _mine=Scale(new(mineFrame*new Basis(Vector3.Up,Cycle(8)),mineCentre),moon?.049f:.074f);
        Set(new(Part.Mine),_mine*At(0,_rock.Radius,0),23,P.Extinct==0&&P.Ore>0,0,new(-.67f,1.87f,0));
        foreach(var b in P.Builders)
        {
            if(b.Id==0)continue;
            Set(new(Part.Builder,b.Index),BuilderAt(b),14,b.Retired<=0&&b.Leg!=EmberLeg.Failed&&
                (P.Extinct<=0||b.Active&&b.Remaining==0));
        }
        for(int i=0;i<P.Relays.Count;i++)
        {
            var r=P.Relays[i];
            if(r.Built<=0)continue;
            var lane=new Basis(Vector3.Back,.31f)*new Basis(Vector3.Up,Cycle(51)+1.67f)*
                new Basis(Vector3.Right,1.31f);
            var point=_worlds[r.System].Origin+lane.Y*10.4f;
            var pole=(Suns[0]-point).Normalized();
            var frame=Forward(pole)*new Basis(Vector3.Back,-Mathf.Pi*.5f);
            Set(new(Part.Relay,i),Scale(new(frame,point),.34f),5.4f,r.Online,r.System);
        }
        Register(P.Scout,new(Part.Scout));Register(P.ThirdScout,new(Part.Scout,1));
        Register(P.Ark,new(Part.Ark));Register(P.Evacuees,new(Part.Ark,1));
        Register(P.Return,new(Part.Return));Register(P.Freighter,new(Part.Freighter));
        for(int i=0;i<P.Flights.Count;i++)
        {
            var f=P.Flights[i];
            if(f!=P.Freighter&&f.Kind is EmberTrip.Freight or EmberTrip.Supply)
                Register(f,new(Part.Freighter,i+1));
        }
    }
}
