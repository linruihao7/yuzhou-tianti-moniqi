using Cosmos.Core;
using Godot;
using System;

internal sealed partial class ForgeKit
{
    internal sealed partial class Rig
    {
        internal const float LiftHeight=48;
        private Transform3D _lift,_pad,_quarry;
        private bool IsLift=>Program.Elevator&&Program.Installed>=1;
        private Part Natural=>Program.Silver?Part.Silver:Part.Rock;
        private static Transform3D Spin(ForgeProgram f,long now)
        {
            long period=(f.Silver?18:6)*3600;
            float a=Mathf.Tau*((now-f.Start)%period)/(float)period;
            // The mine is on the equator of the elevator test moon. In both
            // cases every surface attachment is below this one rotating frame.
            return new(new Basis(Vector3.Up,-.62f)*new Basis(Vector3.Back,a+.19f),Vector3.Zero);
        }
        internal void Locate(ForgeProgram f,long now,Transform3D body,Transform3D port,Vector3 home,float homeRadius,bool chart=false,int preview=-1)
        {
            Program=f;Time=now;Port=port;PlanetCenter=home;PlanetRadius=homeRadius;Chart=chart;
            _style=preview<0?Math.Abs(f.Style%6):preview%6;
            Rock=new(f.Silver,f.Pit,_style);
            Planet=body*Spin(f,now);
            Ground=Planet*At(0,Rock.Radius,0);
            for(int i=0;i<Bodies.Length;i++)Bodies[i].Present=false;
            Set(new(Natural),Planet);
            Set(new(Part.Mine),Ground,new(-2.76f,.97f,0));
            _quarry=Ground*At(-7.21f,2.23f,0);
            _pad=Ground*At(10.27f,1.26f,-4.76f);
            if(f.Installed>=1)Set(new(Part.Base),_pad);
            _lift=Ground*At(8.16f,1.58f,7.21f);
            Tip=_lift*At(0,LiftHeight,0);
            if(f.Silver&&f.Platform>0)Set(new(Part.Base),RelayPad);
            if(IsLift)
            {
                Set(new(Part.Lift),_lift,new(0,LiftHeight*.5f,0));
                Set(new(Part.Climber),_lift*At(0,2.54f+(LiftHeight-4.86f)*(float)f.Climber,0));
            }
            if(f.Installed>=2)
            {
                Set(new(f.Busy?Part.Port:Part.Depot),port);
                for(int i=0;i<f.Berths;i++)Set(new(Part.Berth,i),port*Socket(f.Busy,i),new(-1.73f,0,0));
                for(int i=0;i<f.Modules.Count;i++)
                {
                    var m=f.Modules[i];
                    var frame=port;
                    if(f.Busy)
                    {
                        int rank=i/8;
                        float angle=(m.Berth+(rank%4-1.5f)/4)*Mathf.Pi/4;
                        frame*=new Transform3D(new Basis(Vector3.Up,angle),default);
                        frame*=At(rank/4%2==0?10.38f:13.24f,rank<8?7.68f:-7.68f,0);
                    }
                    else frame*=At(i<2?-1.64f:1.64f,1.23f,i%2==0?-3.27f:3.27f);
                    Set(new(Part.Module,i),frame);
                }
            }
            var field=f.Busy?port*At(0,-32,-101):port;
            if(f.Installed>=3)
            {
                Set(new(Part.Solar),field*At(9,10,-43));
                Set(new(Part.Refinery),field*At(-16,-1,-25));
                Set(new(Part.Fuel),field*At(-37,-4,-23));
            }
            if(f.Installed>=4)
            {
                var slip=field*At(32,3,-12);
                Set(new(Part.Yard),slip);
                if(f.Build>0)
                {
                    float trial=f.Build==6?1:!f.Trial?0:Ease((now-f.TrialAt)/(3f*World.DaySeconds));
                    Set(new(Part.Hull),slip*At(32*trial,6*trial*trial,0));
                }
            }
            for(int i=0;i<f.Ships.Count;i++)
            {
                var ship=f.Ships[i];
                var pose=Voyage(ship,i);
                if(Chart&&!f.Busy&&ship.Leg is ForgeLeg.Cruise or ForgeLeg.Return)
                {
                    // As with the exaggerated planet radii, enlarge an isolated
                    // freighter on the system chart only. Ease back to the
                    // exact socket scale before arrival and all local work.
                    float u=(float)ship.Progress(Time);
                    float free=Ease(Mathf.Min(u,1-u)/.24f);
                    pose=Scale(pose,Mathf.Lerp(1,.081f/pose.Basis.X.Length(),free));
                }
                Set(new(f.Busy?Part.Ship:Part.Ferry,i),pose);
            }
        }
        private static Transform3D Socket(bool busy,int berth)=>busy?
            new Transform3D(new Basis(Vector3.Up,Mathf.Pi*.25f*berth),default)*At(24,0,0):
            new Transform3D(Reverse,new(-7.5f,0,0));
        private Transform3D SourcePad=>IsLift?Tip*At(0,.04f,-7.24f):_pad;
        private Transform3D RelayPad=>IsLift?SourcePad:_pad*At(0,36,-15);
        private Transform3D Voyage(ForgeShip s,int i)
        {
            bool busy=Program.Busy;
            var op=busy?new Transform3D(new Basis(Vector3.Up,i%8*Mathf.Pi*.25f),default):Transform3D.Identity;
            float row=i/8;
            var lane=op*new Transform3D(Reverse,new(52+row*3,6+row*10,(row-1.5f)*8));
            var baseFrame=new Transform3D(Port.Basis,Planet.Origin);
            var home=busy?baseFrame*At(0,72,0)*lane:SourcePad*At(0,3.62f,0);
            var start=Program.Silver?RelayPad*At(0,3.62f,0):home;
            int b=s.Berth<0?Math.Max(0,s.LastBerth):s.Berth;
            var dock=Port*Socket(busy,b)*new Transform3D(Reverse,Vector3.Right*6.6f);
            var approach=dock*At(-16,0,0);
            var queue=busy?Port*lane:approach;
            var exit=dock*At(-17,-8,0);
            float t=(float)s.Progress(Time);
            switch(s.Leg)
            {
                case ForgeLeg.Climbing:
                    // Keep the launch column beside the orbital transfer deck.
                    // Cross above its four studs, then seat all four landing
                    // feet vertically. Both pads share the same rotating frame.
                    var high=home*At(0,42,0);
                    var over=start*At(0,6,0);
                    if(t<.62f)return home.InterpolateWith(high,Ease(t/.62f));
                    if(t<.86f)return high.InterpolateWith(over,Ease((t-.62f)/.24f));
                    return over.InterpolateWith(start,Ease((t-.86f)/.14f));
                case ForgeLeg.Transfer:return start;
                case ForgeLeg.Cruise:
                    if(busy)
                    {
                        // The outbound convoy keeps the same relative slots
                        // until the port explicitly books each berth.
                        float u=Ease(t);
                        return home.InterpolateWith(queue,u)*At(0,56*Mathf.Sin(Mathf.Pi*u),0);
                    }
                    return Crossing(AtEpoch(start,s.Since),queue,t);
                case ForgeLeg.Queue:return queue;
                case ForgeLeg.Approach:
                    if(!busy)return approach.InterpolateWith(dock,Ease(t));
                    if(t<.58f)
                    {
                        // Follow the outer holding circle before the straight
                        // final. A chord here would cut through the hub.
                        float a=i%8*Mathf.Pi*.25f;
                        float delta=Mathf.AngleDifference(a,b*Mathf.Pi*.25f);
                        float u=Ease(t/.58f);
                        var line=Port*new Transform3D(new Basis(Vector3.Up,a+delta*u),default);
                        return line*new Transform3D(Reverse,new(Mathf.Lerp(52+row*3,46.6f,u),(6+row*10)*(1-u),(row-1.5f)*8*(1-u)));
                    }
                    return approach.InterpolateWith(dock,Ease((t-.58f)/.42f));
                case ForgeLeg.Lock:case ForgeLeg.Unload:return dock;
                case ForgeLeg.Depart:return dock.InterpolateWith(exit,Ease(t));
                case ForgeLeg.Return:
                    if(s.LastBerth<0)exit=queue;
                    if(!busy)return Crossing(exit,AtEpoch(home,s.Due),t);
                    // Departure traffic peels off below the approach cone.
                    // Use the entire ring as a moving frame so adjacent ships
                    // do not converge on the centre of a curved transfer.
                    var align=Port*At(0,-30-row*10,0)*lane;
                    var across=baseFrame*At(0,-68-row*10,0)*lane;
                    if(t<.16f)return exit.InterpolateWith(align,Ease(t/.16f));
                    if(t<.74f)return align.InterpolateWith(across,Ease((t-.16f)/.58f));
                    return across.InterpolateWith(home,Ease((t-.74f)/.26f));
                default:return home;
            }
        }
        private Transform3D AtEpoch(Transform3D p,long epoch)
        {
            // A released ship must not inherit the mine's subsequent spin.
            var reference=Planet*Spin(Program,Time).AffineInverse();
            return reference*Spin(Program,epoch)*Planet.AffineInverse()*p;
        }
        private Transform3D Crossing(Transform3D from,Transform3D to,float t)
        {
            float u=Ease(t);
            var leg=to.Origin-from.Origin;
            float d=leg.Length();
            var rise=from.Basis.Y.Normalized()*(d*.34f);
            var end=to.Basis.Y.Normalized()*(d*.27f);
            var p=from.InterpolateWith(to,u);
            var bend=Vector3.Up*.22f;
            // Keep departure nearly normal to a rotating surface and align
            // with the holding lane before releasing the approach authority.
            var a=from.Origin+rise+leg*.02f+d*bend*.13f;
            var b=to.Origin+end+d*bend-leg*.14f;
            p.Origin=from.Origin.BezierInterpolate(a,b,to.Origin,u);
            return p;
        }
        private void Legs(Tag tag,Transform3D deck,float x,float z,float w,float depth,bool retired)
        {
            var l=Planet.AffineInverse()*deck;
            for(int side=-1;side<=1;side+=2)
                for(int end=-1;end<=1;end+=2)
                {
                    float x0=x+w*side,z0=z+depth*end;
                    var foot=Rock.Surface(x0,z0);var b=Rock.Plane(x0,z0);
                    Put(tag,Form.Foundation,Planet*new Transform3D(b,foot));
                    if(retired)continue;
                    var seat=foot+b.Y*.47f;
                    var joint=l*new Vector3(side*(w-.52f),0,end*(depth-.42f));
                    Put(tag,Form.Strut,Planet*Rod(seat,joint));
                    Put(tag,Form.Brace,Planet*Rod(seat,joint+new Vector3(-1.37f*side,0,0)));
                    Put(tag,Form.Brace,Planet*Rod(seat,joint+new Vector3(0,0,-1.21f*end)));
                }
        }
        private void Surface()
        {
            var f=Program;
            // In the system scene the existing natural moon already owns its
            // depth surface. The little asteroid has no other scene instance.
            if(!Chart||!f.Silver)Put(new(Natural),Form.Terrain,Planet,false,Rock.Code);
            if(f.Installed<1)return;
            var mine=new Tag(Part.Mine);var stand=new Tag(Part.Base);
            Legs(mine,_quarry,-7.21f,0,2.84f,3.16f,f.Evacuated);
            if(!f.Evacuated)
            {
                Put(mine,Form.Quarry,_quarry,f.Powered,_style);
                int bin=f.Bin;
                if(bin>0)
                {
                    float u=Mathf.Clamp(bin/(float)f.BinCapacity,.19f,1);
                    Put(mine,Form.Stock,_quarry*At(-.83f,.91f,.17f)*new Transform3D(Basis.Identity.Scaled(new(1,.85f*u,1)),default));
                }
                float swing=f.Mining&&f.Powered?Mathf.Sin(((Time-f.Start)%World.DaySeconds)*Mathf.Tau*2/World.DaySeconds):0;
                var shoulder=new Vector3(-5.67f,Rock.Radius+3.45f,.72f);
                var elbow=new Vector3(-3.11f,Rock.Radius+6.12f+swing*.4f,.88f);
                var tip=Rock.Surface(1.27f+swing*1.62f,1.24f);
                var wrist=tip+Vector3.Up*1.08f;
                Put(mine,Form.Arm,Planet*Rod(shoulder,elbow));
                Put(mine,Form.Arm,Planet*Rod(elbow,wrist));
                Put(mine,Form.Brace,Planet*Rod(elbow+new Vector3(0,.17f,.43f),wrist+new Vector3(0,.14f,.32f)));
                Put(mine,Form.Rotary,Planet*new Transform3D(Basis.Identity,elbow));
                Put(mine,Form.Rotary,Planet*new Transform3D(Basis.Identity,wrist));
                Put(mine,Form.Drum,Planet*new Transform3D(new Basis(Vector3.Up,swing*14),tip));
            }
            Legs(stand,_pad,10.27f,-4.76f,4.61f,3.12f,false);
            Put(stand,Form.Pad,_pad,f.Powered,_style);
            if(f.Silver)
            {
                Put(stand,Form.Pad,RelayPad,f.Powered,_style);
                if(f.Platform>0)Put(stand,Form.Load,RelayPad*At(0,1.23f,0),false,_style);
            }
            if(!IsLift)return;
            var tag=new Tag(Part.Lift);var car=new Tag(Part.Climber);
            Legs(tag,_lift,8.16f,7.21f,3.22f,2.94f,false);
            Put(tag,Form.Tower,_lift,f.Powered,_style);
            Put(tag,Form.Cable,_lift*Rod(Vector3.Zero,Vector3.Up*LiftHeight),f.Powered);
            Put(tag,Form.Terminal,Tip,f.Powered,_style);
            Put(tag,Form.Spur,Tip*Rod(new(0,0,-2.31f),new(0,0,-6.33f)));
            var pose=Bodies[car.Slot].Pose;
            Put(car,Form.Climber,pose,f.Powered,_style);
            if(f.LiftCargo>0)Put(car,Form.Sling,pose*At(0,-.18f,.93f));
        }
    }
}
