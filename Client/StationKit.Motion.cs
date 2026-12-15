using Cosmos.Core;
using Godot;
using System;
using System.Collections.Generic;

internal sealed partial class StationKit
{
    private readonly Dictionary<int,Transform3D> _traffic = new();
    private readonly Dictionary<int,Transform3D> _sections = new();
    private readonly Dictionary<int,int> _locked = new();
    private bool _usingArm;
    private float _gripError;
    private static float Ease(float x) => Mathf.SmoothStep(0,1,Mathf.Clamp(x,0,1));
    private static float Cycle(long now,int period) => (float)(now%period)*(Mathf.Tau/period);

    private void ResetPose()
    {
        Begin();
        _sections.Clear();
        _locked.Clear();
        _traffic.Clear();
        _usingArm = false;
        _gripError = 0;
    }

    internal void Pose(OrbitalStation s,long seconds,float solarAngle=0)
    {
        ResetPose();
        var core=s.Modules[0];
        bool solid=core.Installed;
        Span=s.Modules[5].Installed?12.4f:s.Modules[1].Installed || s.Modules[2].Installed?11.8f:5.2f;
        if(!solid)
        {
            // A numbered construction cradle is the target of the first cargo.
            // No pressure body, utility panels or cabin lights before receipt.
            if(core.Stage!=StationStage.Empty)
                Put(0,Form.Rails,Seats[0]);
            if(core.Stage!=StationStage.Empty || HasApproach(s))
            {
                Put(0,Form.Hatch,new(ToPort,Docks[0]));
                _anchors[0]=Docks[0];
            }
        }
        for(int i=0;i<s.Modules.Count;i++)
        {
            var m=s.Modules[i];
            if(solid && i!=0) Socket(i,m.Powered);
            if(m.Installed)
                Installed(i,m.Powered && !m.Damaged,m.Active,seconds,solarAngle,
                    m.Damaged || m.Stage==StationStage.Sealed,m.RepairCount);
            else if(m.Stage is >= StationStage.Stored and <=StationStage.Fastening)
                Assemble(m,seconds);
        }
        if(solid && !_usingArm)
            IdleArm(core.Active);
        for(int i=s.Trips.Count-1;i>=0;i--)
        {
            var t=s.Trips[i];
            if(t.Phase is >=StationPhase.Outbound and <=StationPhase.Returning) Flight(t,seconds);
        }
        for(int i=0;i<s.Crew.Count;i++)
        {
            var worker=s.Crew[i];
            if(worker.Location==StationLocation.Home) continue;
            int place=(int)worker.Part;
            if(worker.Location==StationLocation.OnDuty)
            {
                var port=Seats[place];
                // Pressurised observation ledge. The named worker stands on
                // the hull with both boots at the exterior maintenance rail.
                var n=place switch
                {
                    0=>new Vector3(.70f,.71f,0).Normalized(),
                    3=>Vector3.Back,
                    4=>Vector3.Back,
                    5=>Vector3.Up,
                    _=>new Vector3(0,.79f,.614f).Normalized()
                };
                float h=place==0?.51f:place is 3 or 4?.358f:place==2?.493f:.422f;
                var foot=place==0?new Vector3(0,0,.64f):port.Origin+port.Basis.Y*(place is 3 or 4?.366f:.93f);
                var right=n.Cross(Vector3.Right).Normalized();
                var pose=new Transform3D(new Basis(right,n,right.Cross(n)),foot+n*h);
                Person(worker.PersonId,pose,seconds);
            }
            else if(_traffic.TryGetValue(worker.TripId,out var boat))
                Person(worker.PersonId,boat.TranslatedLocal(new(0,.324f,.473f)),seconds);
        }
        Finish();
    }

    private static bool HasApproach(OrbitalStation s)
    {
        for(int i=0;i<s.Trips.Count;i++)
            if(s.Trips[i].Phase is >=StationPhase.Outbound and <=StationPhase.Returning) return true;
        return false;
    }

    private void Socket(int i,bool live)
    {
        Put(i,Form.Hatch,Seats[i],live,i);
        _anchors[i]=Seats[i].Origin;
    }

    private void Installed(int i,bool powered,bool running,long seconds,float solarAngle,bool fault=false,int repaired=0)
    {
        var body=Seats[i];
        _sections.Add(i,body);
        Put(i,i==0?Form.Keel:Form.Hull,body,powered,i);
        _anchors[i]=i==0?Vector3.Zero:body.Origin+body.Basis.Y*(i==4?.58f:.93f);
        if(i!=0 && _lod!=0) Put(i,Form.Latches,body,powered);
        if(fault) Put(i,Form.Breach,body,false,i);
        if(repaired>0) Put(i,Form.Repair,body.RotatedLocal(Vector3.Up,.73f),false,i);
        if(i is 1 or 2)
        {
            var b=new Basis(Vector3.Right,running?solarAngle:-.64f);
            if(i==1)b*=Reverse;
            Put(i,Form.Wing,new(b,body.Origin+body.Basis.Y*1.8f),powered);
        }
        if(i is 3 or 4)
        {
            float sweep=running?.285f*Mathf.Sin(Cycle(seconds,i==3?73500:54160)):0;
            var head=body.TranslatedLocal(Vector3.Up*(i==3?1.48f:1.05f))
                .RotatedLocal(Vector3.Right,sweep);
            Put(i,Form.Instrument,head,powered,i);
            _anchors[i]=head.Origin+head.Basis.Y*(i==3?.465f:.026f);
        }
    }

    // A study in silhouette uses no world, service, trip or resident objects.
    internal void Preview(int level,long seconds=0)
    {
        if(level<1 || level>6) throw new ArgumentOutOfRangeException(nameof(level));
        ResetPose();
        Span=level switch {1=>5.2f,2=>11.8f,3=>12.4f,4=>13.4f,5=>16f,_=>19.5f};
        for(int i=0;i<7;i++)
        {
            if(i!=0) Socket(i,true);
            if(i==0 || level>=3 || level==2 && i is 1 or 2 or 6) Installed(i,true,true,seconds,.37f);
        }
        if(level>=4)
        {
            // The spokes stop at a bearing outside the fixed dock's storage
            // bays. The central visiting corridor never rotates with a wheel.
            var rotor=new Transform3D(ToPort*new Basis(Vector3.Up,Cycle(seconds,1260)),new(0,0,-2.8f));
            Put(5,Form.Bearing,new(ToPort,rotor.Origin));
            Put(5,Form.Rotor,rotor,false,level==4?4:5);
            if(level>=5) Put(5,Form.Yard,rotor,false);
            if(level==6)
            {
                var city=new Transform3D(ToPort*new Basis(Vector3.Up,-Cycle(seconds,1880)),new(0,0,1.98f));
                Put(0,Form.Bearing,new(ToPort,city.Origin),false,1);
                Put(0,Form.Rotor,city,false,6);
                Put(0,Form.District,city,false);
            }
        }
        Finish();
    }

    private void Person(int person,Transform3D pose,long seconds)
    {
        int id=WorkerId(person);
        _anchors[id]=pose*new Vector3(0,.116f,0);
        Put(id,Form.Suit,pose,true);
        if(_lod==0) return;
        for(int s=-1;s<=1;s+=2)
        {
            var a=pose.TranslatedLocal(new(.047f*s,.128f,0));
            Put(id,Form.Sleeve,a.RotatedLocal(Vector3.Right,-.45f+s*.31f*Mathf.Sin(Cycle(seconds,1379))),true);
        }
    }

    // Entry and departure have distinct corridors. All phases reduce to one
    // absolute transform, including the wait before a berth has been assigned.
    private static Transform3D Voyage(StationTrip t,long seconds)
    {
        float u=Ease((float)t.Progress(seconds));
        bool rear=t.LastBerth==1;
        var target=new Transform3D(rear?Reverse:Basis.Identity,Docks[rear?1:0]);
        float side=(t.Id&1)==0?1:-1;
        // Adjacent arrivals never share a holding lane. Sixteen distinct
        // positions spread out above the centreline, away from departing ships.
        int lane=(t.Id/2)%8;
        var hold=new Vector3(side*(2.66f+2.31f*(lane%4)),1.12f+2.54f*(lane/4),7.04f);
        var drift=new Basis(Vector3.Up,.29f*side);
        switch(t.Phase)
        {
            case StationPhase.Outbound:
                return new(drift,hold+new Vector3(0,1,10)*(1-u));
            case StationPhase.Queued: return new(drift,hold);
            case StationPhase.Approach:
            {
                // To berth two, pass round the starboard wing tip before
                // changing hemispheres. The last metre is purely axial.
                Vector3 end=target*new Vector3(0,0,1.05f);
                var b=drift.Slerp(target.Basis,u*.94f);
                if(!rear) return new(b,hold.Lerp(end,u));
                var a=new Vector3(8.1f*side,1.35f,5.98f);
                var z=new Vector3(a.X,a.Y,-7.4f);
                return new(b,u<.25f?hold.Lerp(a,4*u):u<.65f?
                    a.Lerp(z,(u-.25f)/.4f):z.Lerp(end,(u-.65f)/.35f));
            }
            case StationPhase.Aligning:
                return new(drift.Slerp(target.Basis,.94f+.06f*u),target*new Vector3(0,0,1.05f*(1-u)));
            case StationPhase.Departing:
                return target.TranslatedLocal(new(0,-2.32f*Ease((u-.27f)/.73f),2.61f*u));
            case StationPhase.Returning:
                return target.TranslatedLocal(new(side*6*u,-2.32f-4*u,2.61f+12*u));
            default: return target;
        }
    }

    private void Flight(StationTrip t,long seconds)
    {
        var ship=Voyage(t,seconds);
        int id=ShipId(t.Id);
        _traffic.Add(t.Id,ship);
        _anchors[id]=ship*new Vector3(0,.085f,1.14f);
        Put(id,Form.Ship,ship,true);
        if(t.Phase is StationPhase.Locked or StationPhase.Unloading) _locked.Add(t.Berth,t.Id);
        if(t.Cargo<=0) return;
        float u=t.Phase==StationPhase.Unloading?Ease((float)t.Progress(seconds)):0;
        if(t.Kind!=StationCargo.Module)
        {
            Put(id,Form.Crates,ship.TranslatedLocal(new(.87f*u,.14f*u,-1.1f*u)));
            return;
        }
        var packed=ship*new Transform3D(ToPort,new(0,.79f,.35f));
        int i=(int)t.Part;
        Transform3D start=Stow(i);
        // The launch rack holds the telescoping load, including a short
        // folded keel. After release use the exact same rigid-body mesh.
        var pose=packed.InterpolateWith(start,u);
        pose.Origin+=Vector3.Up*(1.06f*Mathf.Sin(u*Mathf.Pi));
        Freight(id,i,pose,0);
    }

    private static Transform3D Stow(int i)
    {
        // Seven separate transfer saddles, outside the axial ship corridor.
        Vector3 r=i switch
        {
            0=>new(-1.8f,1.64f,1.94f),1=>new(-2.7f,.73f,1.93f),
            2=>new(2.7f,.73f,1.93f),3=>new(-1.1f,2.38f,2.13f),
            4=>new(-2.14f,-1.97f,1.93f),5=>new(-2.38f,1.79f,2.82f),
            _=>new(2.26f,1.74f,1.93f)
        };
        return new(ToPort,r);
    }

    private void Freight(int id,int i,Transform3D pose,float opening)
    {
        if(i==0)
        {
            // A nested launch frame extends its rails as it unfolds. Pressure
            // cladding, antennas and arrays appear only on final fastening.
            var b=pose.Basis;
            b.Y*=.49f+.51f*opening;
            Put(id,Form.Rails,new(b,pose.Origin),false,0);
        }
        else Put(id,Form.Hull,pose,false,i);
    }

    private void Assemble(StationModule module,long seconds)
    {
        int i=(int)module.Part;
        float u=Ease((float)module.Progress(seconds));
        var slot=Seats[i];
        var rack=Stow(i);
        var prefit=slot.TranslatedLocal(Vector3.Up*(i==0?-.94f:.86f));
        var pose=rack;
        float opening=0;
        if(module.Stage==StationStage.Extending)
        {
            // Lift clear of the rail before yawing towards the socket. Cross
            // the starboard spar above it on the way to the aft greenhouse.
            var high=prefit;
            if(i==6) high.Origin+=Vector3.Up*1.86f;
            pose=rack.InterpolateWith(high,u);
            if(i==0)pose.Origin+=Vector3.Left*(1.05f*Mathf.Sin(u*Mathf.Pi));
            if(i==5)
            {
                // Take the aft dock around the telescope, not down through
                // the pressurised centre of the station. Turn the cup over
                // the wing before bringing it back down behind the keel.
                var over=new Transform3D(ToPort.Transposed(),new(-3.25f,3.35f,.84f));
                var behind=over.Translated(new(0,0,-4.15f));
                pose=u<.33f?rack.InterpolateWith(over,u/.33f):u<.67f?
                    over.InterpolateWith(behind,(u-.33f)/.34f):behind.InterpolateWith(prefit,(u-.67f)/.33f);
            }
            opening=u;
        }
        if(module.Stage==StationStage.Aligning)
        {
            pose=prefit;
            if(i==6)pose.Origin+=Vector3.Up*(1.86f*(1-u));
            else pose=pose.InterpolateWith(slot,.73f*u);
            opening=1;
        }
        if(module.Stage==StationStage.Fastening)
        {
            pose=prefit.InterpolateWith(slot,i==6?u:.73f+.27f*u);
            if(_lod>0)
                Put(i,Form.Latches,slot.TranslatedLocal(Vector3.Up*(1-u)*.08f),false);
            opening=1;
        }
        Freight(i,i,pose,opening);
        if(i!=0 || module.Stage!=StationStage.Stored)
            _anchors[i]=pose*new Vector3(0,i==0?1.6f:.78f,0);
        if(module.Stage==StationStage.Stored)
        {
            // Stop the load at the cradle, with the hand parked and folded.
            if(i!=0) Put(i,Form.Rails,pose,false,i);
            return;
        }
        _usingArm=true;
        // The wrist pad is constrained to the load's service key. The mobile
        // repair tug carries both links, and never pushes through the throat.
        var side=i==5?Vector3.Back:Vector3.Right;
        Vector3 n=pose.Basis*side;
        var grip=pose*new Vector3(0,i==0?.76f:i is 3 or 4?.37f:.86f,0)+n*(i==0?.35f:i==5?.382f:.391f);
        var lift=pose.Basis.Y;
        var basePoint=grip+n*(.892f+.24f*Mathf.Sin(u*Mathf.Pi))+lift*.37f;
        var joint=grip+n*.52f+lift*.52f;
        var axes=new Basis(lift,n,lift.Cross(n));
        Put(i,Form.Robot,new(axes,basePoint),true);
        Link(i,basePoint,joint);
        Link(i,joint,grip);
        Put(i,Form.Elbow,new(axes,joint),true);
        Put(i,Form.Hand,new(axes,grip),true);
        _gripError=grip.DistanceTo(_pieces[_count-1].Pose.Origin);
    }

    private void IdleArm(bool powered)
    {
        var seat=new Vector3(.358f,.596f,1.237f);
        Put(0,Form.Robot,new(Basis.Identity,seat),powered);
        if(_lod==0) return;
        Vector3 mid=seat+new Vector3(.248f,.226f,-.038f);
        Vector3 hand=seat+new Vector3(-.149f,.217f,-.078f);
        Link(0,seat,mid);
        Link(0,mid,hand);
        Put(0,Form.Elbow,new(Basis.Identity,mid),powered);
        Put(0,Form.Hand,new(Basis.Identity,hand),powered);
    }

    private void Link(int id,Vector3 a,Vector3 b)
    {
        var x=(Mathf.Abs((b-a).Normalized().Y)<.95f?Vector3.Up:Vector3.Back).Cross(b-a).Normalized();
        var basis=new Basis(x,b-a,x.Cross(b-a).Normalized());
        Put(id,Form.Boom,new(basis,a));
    }
}
