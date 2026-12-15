using Cosmos.Core;
using Godot;
using System;

public partial class VistaVillage
{
    internal World? ArrivalAuthority {get;set;}
    // The schedule remains with the sender until the receiver signs. Using the
    // root timeline here allows a distant town to display an arriving vehicle
    // without giving that town access to its sender's live inventory.
    private World TravelLedger=>ArrivalAuthority??_earth!;
    internal readonly record struct Reception(Vector2 Start,Vector2 Vehicle,Vector2 End,bool Waiting,bool Road,
        Vector2 Ramp,float Size,Vector2 Facing);
    private (World World,int Body,int Town,int Fields,Vector2 Gate,Vector2 Site,float Size)? _lastApron;
    private (Vector2 Centre,float Size) ReceptionApron(int town,Vector2 gate)
    {
        if(_earth==null || _survey==null)return (gate,0);
        if(_lastApron is {} saved && _earth==saved.World && _planet==saved.Body && saved.Town==town &&
            saved.Fields==_fields.Count && saved.Gate==gate)return (saved.Site,saved.Size);
        bool Empty(Vector2 q,float size)
        {
            foreach(var local in _towns)
            {
                var delta=(q-local.Center).Abs();
                if(delta.X<158*local.Scale+19*size && delta.Y<91*local.Scale+17*size)return false;
            }
            foreach(var site in _fields)
            {
                var delta=(q-site.Center).Abs();
                if(delta.X<68*site.Plot.Scale+20*size && delta.Y<43*site.Plot.Scale+18*size)return false;
                if(q.DistanceTo(site.LoadingBay)<19*size+11 || q.DistanceTo(site.ReceivingBay)<19*size+11)return false;
                for(int i=1;i<site.Plot.Road.Length;i++)
                    if(SegmentDistance(q,site.Plot.Road[i-1],site.Plot.Road[i])<15*size+7)return false;
            }
            for(int j=-10;j<=5;j++)
            for(int i=-10;i<=10;i++)
            {
                var p=q+new Vector2(i*1.9f,j*2.2f)*size;
                if(_survey.At(p)!=0 || _survey.OnTrail(p) || _survey.HasTree(p))return false;
            }
            int length=(int)gate.DistanceTo(q);
            for(int step=2;step<length;step+=2)
            {
                var mid=q.Lerp(gate,step/(float)length);
                if(_survey.At(mid)!=0 || _survey.HasTree(mid))return false;
                foreach(var site in _fields)
                {
                    var delta=(mid-site.Center).Abs();
                    if(delta.X<61*site.Plot.Scale && delta.Y<33*site.Plot.Scale)return false;
                }
            }
            return true;
        }
        for(int n=0;n<3;n++)
        {
            float size=1-n*.175f;
            for(int reach=32;reach<=80;reach+=8)
            for(int turn=0;turn<24;turn++)
            {
                var q=gate+Vector2.FromAngle((turn+3)*Mathf.Tau/24)*reach;
                if(!Empty(q,size))continue;
                _lastApron=(_earth,_planet,town,_fields.Count,gate,q,size);
                return (q,size);
            }
        }
        // No ground is cleared over rock, trees, or buildings. In a tight
        // valley the shipment enters the yard without a second landing pad.
        _lastApron=(_earth,_planet,town,_fields.Count,gate,gate,0);
        return (gate,0);
    }
    internal Reception? ArrivalPoint(Flight f)
    {
        if(f.Kind==FlightKind.Founding || f.Stage!=FlightStage.Unloading || _earth==null ||
            f.To.System!=_earth.SystemNumber || f.To.Planet!=_planet)return null;
        var town=_earth.ResolvePort(f.To);
        bool wait=town is not {Active:true} || _earth.PassageClosed(town.CivId,town.RegionId,4);
        var depot=town==null?null:FieldAt(town.CivId,town.RegionId,4);
        float fraction=(float)f.Progress(_lastTick);
        if(depot is {} d && d.State.Level>0)
        {
            var lane=d.Haul;
            var gate=lane.Along(.06f);
            var pad=ReceptionApron(f.To.Town,gate);
            float step=wait?.06f:Mathf.Lerp(.06f,.96f,Mathf.SmoothStep(.20f,.97f,fraction));
            var facing=(lane.Along(Math.Min(1,step+.025f))-lane.Along(Math.Max(0,step-.025f))).Normalized();
            var point=lane.Along(step);
            if(pad.Size>0 && (wait || fraction<.2f))
            {
                point=pad.Centre.Lerp(gate,wait?.34f:Mathf.Lerp(.34f,1,Mathf.SmoothStep(.01f,.20f,fraction)));
                facing=(gate-pad.Centre).Normalized();
            }
            return new(pad.Centre,point,lane.Along(.96f),wait,true,gate,pad.Size,facing);
        }
        // A young settlement without a yard receives the cargo at the
        // gate of the main street. These are the same points used by Ground.
        if(town!=null && Home(town.CivId,town.RegionId) is {} t)
        {
            Vector2 start=t.Point(new(-132,3)),end=t.Point(new(-11,3));
            var pad=ReceptionApron(f.To.Town,start);
            return new(pad.Centre,start.Lerp(end,wait?0:Mathf.SmoothStep(.12f,.96f,fraction)),end,
                wait,false,start,pad.Size,(end-start).Normalized());
        }
        var location=VistaLand.Site(f.To.Region);
        return new(location,location,location,true,false,location,0,Vector2.Right);
    }
    // The cart is the visual position of the still-sealed manifest, never
    // another store, another worker credit, or a second delivery trigger.
    private void PaintArrival(Flight ship,Reception r,Transform2D view,Rect2 bounds)
    {
        bool passenger=ship.Kind==FlightKind.Passage;
        var ink=Dye(0x14273e);var edge=Dye(0x546578);var steel=Dye(0xabbec2);
        var stripe=passenger?Dye(0xe9924b):Dye(0x4daca5);
        var shell=Dye(0xf4ebd9);var glass=Tone(0x90e0ee);
        var signal=r.Waiting?Tone(0xff7949):Tone(0x98ffe7);
        var cargo=Dye(0xe3a054);
        if(r.Size>0 && bounds.HasPoint(view*r.Start))
        {
            DrawSetTransform(Vector2.Zero,0,Vector2.One);
            DrawLine(r.Start,r.Ramp,Dye(0x564838),6);
            DrawLine(r.Start,r.Ramp,Dye(0xbaa170),4);
            DrawSetTransform(r.Start,0,Vector2.One*r.Size);
            Oval(0,0,18,10,ink);Oval(0,-.5f,17,9,steel);Oval(0,-1,15,7,edge);
            for(int i=-1;i<=1;i+=2)
            {
                R(i*13-1,-5,2,7,stripe);R(i*14-1,-6,2,1,signal);R(i*12-1,3,2,1,signal);
            }
            Oval(1,1,16,5,Dye(0x18283a,.42f));
            // Landing skid and the rear hatch. The apron already belongs to
            // the real transfer route, and the hatch faces its start node.
            L(-13,1,12,1,ink,2);L(-8,1,-6,-7,steel,2);L(8,1,6,-7,steel,2);
            Q(ink,new(-12,-6),new(-10,-14),new(-6,-19),new(5,-19),new(11,-12),new(13,-5));
            Q(shell,new(-10,-8),new(-8,-14),new(-5,-18),new(4,-18),new(10,-11),new(11,-7));
            R(-11,-9,23,3,stripe);R(-7,-16,12,4,ink);R(-6,-15,5,2,glass);R(0,-15,4,2,glass);
            R(-4,-11,8,6,ink);L(-2,-5,0,1,edge,4);
            R(-1,-22,1,4,ink);R(-2,-23,3,2,signal);
            for(int i=0;i<3;i++)R(-3+i*.5f,-5+i*1.6f,4,1,shell);
        }
        if(!bounds.HasPoint(view*r.Vehicle))return;
        float side=r.Facing.X<0?-1:1;
        var direction=new Vector2(Math.Abs(r.Facing.X),r.Facing.Y);
        float grade=Math.Clamp(direction.Angle(),-.72f,.72f);
        DrawSetTransform(r.Vehicle,side*grade,new(side*.79f,.82f));
        Oval(1,3,13,4,Dye(0x14212c,.45f));
        R(-11,-2,22,6,ink);R(-10,-1,20,3,edge);
        for(int i=0;i<3;i++){R(-8+6*i,2,4,3,ink);R(-7+6*i,3,2,1,steel);}
        R(3,-9,7,10,ink);R(4,-8,5,6,shell);R(4,-7,5,3,glass);
        R(4,-11,3,2,signal);R(9,-2,2,2,Tone(0xffdd8b));
        if(passenger)
        {
            R(-11,-10,15,10,ink);R(-10,-9,13,8,shell);R(-10,-3,13,2,stripe);
            for(int i=0;i<3;i++){R(-9+4*i,-8,3,4,ink);R(-9+4*i,-8,2,3,glass);}
        }
        else
        {
            int crates=Math.Clamp((ship.Food+ship.Parts+5)/6,1,4);
            for(int i=0;i<crates;i++)
            {
                float x=-10+i%2*6,y=-6-i/2*5;
                R(x,y,6,6,ink);R(x+1,y+1,5,4,i==0?stripe:cargo);
                R(x+2,y+1,1,4,shell);
            }
        }
    }
}
