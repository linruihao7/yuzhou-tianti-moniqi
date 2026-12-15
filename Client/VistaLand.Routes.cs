using System;
using Cosmos.Core;
using Godot;

public partial class VistaLand
{
    // The same continuous curves drive road ink, bridge crossings, and the feet of travellers.
    private readonly record struct Leg(int A,int B,Vector2 Outward,Vector2 Inward)
    {
        public Vector2 Point(float t) => Site(A).BezierInterpolate(Outward, Inward, Site(B), t);
    }
    private static class Tracks
    {
        internal static readonly Leg[] Roads = [
            new(0,1,new(1050,470),new(1150,610)),
            new(0,4,new(983,673),new(882,840)),
            new(1,4,new(1360,745),new(1170,669)),
            new(0,7,new(532,531),new(547,349)),
            new(1,2,new(1615,551),new(1703,511)),
            new(1,3,new(1117,462),new(1130,471)),
            new(1,5,new(1493,649),new(1411,706)),
            new(2,6,new(1786,581),new(1958,714)),
            new(3,7,new(1033,99),new(848,260)),
            new(4,5,new(1237,799),new(1417,887)),
            new(4,8,new(962,1181),new(721,1110)),
            new(4,9,new(1006,1058),new(1095,1162)),
            new(5,6,new(1752,783),new(1903,905)),
            new(5,10,new(1545,1002),new(1561,1070)),
            new(6,11,new(1916,891),new(2053,1039)),
            new(8,9,new(726,1274),new(815,1198)),
            new(9,10,new(1149,1284),new(1332,1201)),
            new(10,11,new(1639,1248),new(1811,1126))
        ];
        internal static readonly float[,] Length = new float[12,12];
        internal static readonly int[,] First = new int[12,12];
        static Tracks()
        {
            for(int a=0;a<12;a++)
            for(int b=0;b<12;b++)
                Length[a,b] = a==b ? 0 : float.PositiveInfinity;
            for(int i=0;i<Roads.Length;i++)
            {
                Leg r=Roads[i];
                float length=0;
                for(int s=0;s<24;s++) length+=r.Point(s/24f).DistanceTo(r.Point((s+1)/24f));
                Length[r.A,r.B]=Length[r.B,r.A]=length;
                First[r.A,r.B]=First[r.B,r.A]=i;
            }
            for(int k=0;k<12;k++)
            for(int a=0;a<12;a++)
            for(int b=0;b<12;b++)
            {
                float d=Length[a,k]+Length[k,b];
                if(d>=Length[a,b])continue;
                Length[a,b]=d;
                First[a,b]=First[a,k];
            }
        }
    }

    internal static float RouteLength(int from,int to)=>Tracks.Length[from,to];
    public static Vector2 Route(int from,int to,float t)
    {
        if(from==to || t<=0)return Site(from);
        if(t>=1)return Site(to);
        float distance=Tracks.Length[from,to]*t;
        while(from!=to)
        {
            Leg r=Tracks.Roads[Tracks.First[from,to]];
            float length=Tracks.Length[r.A,r.B];
            if(distance<=length) return r.Point(from==r.A ? distance/length : 1-distance/length);
            distance-=length;
            from=from==r.A ? r.B : r.A;
        }
        return Site(to);
    }

    // A temporary evacuation trail has no scheduled intercity traffic.
    // Include it for bridges and the ground shader only while it is in use.
    private int _regularLegs;
    internal static int TrailBits(int from,int to)
    {
        int bits=0;
        while(from!=to)
        {
            int i=Tracks.First[from,to];
            bits|=1<<i;
            Leg r=Tracks.Roads[i];
            from=from==r.A?r.B:r.A;
        }
        return bits;
    }
    internal void RescueRoads(int extra)
    {
        int roads=_regularLegs|extra;
        if(roads==_openLegs)return;
        _openLegs=roads;
        _material!.SetShaderParameter("used_trails",roads);
    }
    internal bool HasFootpath(int from,int to)=> (TrailBits(from,to)&~_openLegs)==0;

    private int _usedLegs, _routeReports, _routeOrders;
    private void RecordTrip(int from,int to)
    {
        while(from!=to)
        {
            int i=Tracks.First[from,to];
            _usedLegs |= 1<<i;
            Leg r=Tracks.Roads[i];
            from=from==r.A ? r.B : r.A;
        }
    }
    private void RefreshRoutes(World world,int planet)
    {
        if(_scene!=world || _planet!=planet || world.Reports.Count<_routeReports)
            _usedLegs=_routeReports=_routeOrders=0;
        else if(_routeReports==world.Reports.Count && _routeEvents==world.Events.Count && _routeDay==world.Day) return;
        // Newly travelled paths stay visible. Reconstructing from reports also handles save/load and rewinding.
        while(_routeReports<world.Reports.Count)
        {
            var report=world.Reports[_routeReports++];
            foreach(var row in report.Rows)
                if(row.PlanetId==planet && row.Outgoing>0 && row.TargetId>=0)
                    RecordTrip(row.RegionId,row.TargetId);
            foreach(var trip in report.Diplomacy)
                if(trip.PlanetId==planet && trip.Amount>0 && trip.Kind is "Food" or "Knowledge")
                    RecordTrip(trip.FromRegionId,trip.ToRegionId);
        }
        _routeEvents=world.Events.Count;
        _routeDay=world.Day;
        if(world.HasTrade)
        {
            var orders=world.Orders;
            var sites=world.Places;
            while(_routeOrders<orders.Count)
            {
                var order=orders[_routeOrders++];
                var from=sites[order.Seller-1];var to=sites[order.Buyer-1];
                if(from.PlanetId==planet && (order.Legs>1 || order.Trunk is Vehicle.Wagon or Vehicle.Rail))
                    RecordTrip(from.RegionId,to.RegionId);
            }
        }
        Array.Fill(_regionAge,-1);
        foreach(var s in world.Settlements)
            if(s.PlanetId==planet && s.Population>0)
            {
                int age=CityAges.At(world,s.CivId);
                if(age<=_regionAge[s.RegionId]) continue;
                _regionAge[s.RegionId]=age;
                _regionTheme[s.RegionId]=CityArchitecture.LocalTheme(world.Seed,age,planet,s.RegionId,s.CivId);
            }
        _openLegs=_usedLegs;
        if(planet==2)
            for(int i=0;i<3;i++)
            {
                var r=Tracks.Roads[i];
                if(_regionAge[r.A]>=0 || _regionAge[r.B]>=0) _openLegs|=1<<i;
            }
        _regularLegs=_openLegs;
        _material!.SetShaderParameter("used_trails",_openLegs);
    }

    private sealed partial class Painter
    {
        public byte[] TrailMask { get; private set; }=null!;
        public void BakeTrails()
        {
            // Run the same road painter, including its bridge and tree updates,
            // before publication. Keep both buffers until the main-thread upload.
            var objects=Art;
            Art=new byte[4*W*H];
            for(int i=0;i<Tracks.Roads.Length;i++)
            {
                var route=Tracks.Roads[i];
                Roads(route.A,route.B,(byte)(i+1));
            }
            TrailMask=Art;
            // Water and land are mutually exclusive. Reserve bit seven of
            // the trail id for inland water without adding another full atlas.
            for(int n=0;n<_freshwater.Length;n++)
                if(_freshwater[n])TrailMask[4*n+3]|=128;
            Art=objects;
        }
    }
}
