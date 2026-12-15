using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

public partial class VistaVillage
{
    // The public road continues through the gate. Heavy traffic only uses the
    // stretch between the loading apron and its assigned receiving platform.
    internal sealed class FreightLane(Vector2[] path)
    {
        public readonly Vector2[] Path=path;
        public Vector2[] Approach=[];
        public readonly float Length=VistaLand.Parcel.Measure(path);
        public Vector2 Along(float progress)=>VistaLand.Parcel.Along(Path,Length,progress);
        // Preserve the two ledger events while allowing a shorter route to
        // clear the junction first. This map is monotonic in both directions.
        private float _pace=1;
        internal float Progress(float t)=>t/(t+(1-t)*_pace);
        internal Vector2 Position(float t)=>Along(Progress(t));
        // Once a preceding lane has its final pace, later lanes test the
        // same 121 instants against it for every candidate speed.
        private Vector2[]? _crossings;
        private Vector2[] CrossingPositions()
        {
            if(_crossings!=null)return _crossings;
            _crossings=new Vector2[121];
            for(int i=0;i<_crossings.Length;i++)_crossings[i]=Position(i/120f);
            return _crossings;
        }
        internal bool Stagger(Dictionary<VistaLand.Parcel,FreightLane>.ValueCollection prior)
        {
            var footprint=new Rect2(Path[0],Vector2.Zero);
            foreach(var pt in Path)footprint=footprint.Expand(pt);
            footprint=footprint.Grow(18);
            var crossing=new List<Vector2[]>();
            foreach(var lane in prior)
                for(int j=1;j<lane.Path.Length;j++)
                    if(footprint.Intersects(new Rect2(lane.Path[j-1],lane.Path[j]-lane.Path[j-1]).Abs(),true))
                    {crossing.Add(lane.CrossingPositions());break;}
            if(crossing.Count==0)return true;
            ReadOnlySpan<float> options=[1,1.2f,.83f,1.5f,.67f,2,.5f,3,.33f,5,.2f];
            int least=int.MaxValue;
            float chosen=1;
            foreach(var pace in options)
            {
                _pace=pace;
                int overlaps=0;
                for(int i=0;i<=120 && overlaps<least;i++)
                {
                    float fraction=i/120f;
                    var at=Position(fraction);
                    foreach(var other in crossing)
                        if(Together(at,other[i],17,12.5f))overlaps++;
                }
                if(overlaps>=least)continue;
                least=overlaps;chosen=pace;
                if(least==0)break;
            }
            _pace=chosen;
            return least==0;
        }
    }

    private readonly Dictionary<VistaLand.Parcel,FreightLane> _lanes=new(ReferenceEqualityComparer.Instance);
    private readonly record struct Footprint(int Owner,Vector2 Center,float Scale);
    private readonly List<Footprint> _footprints=[];
    private VistaLand.Parcel?[,]? _freightPlots;
    private sealed record SurveyedRoad(Vector2[] Road,Vector2[] Samples,bool[] Obstructed)
    {
        public readonly Dictionary<Vector2,bool> Frontage=[];
    }
    private readonly Dictionary<VistaLand.Parcel,SurveyedRoad> _surveyedRoads=new(ReferenceEqualityComparer.Instance);
    internal VistaLand.Parcel? HighlightedRoute;
    private static bool Together(Vector2 a,Vector2 b,float width=18,float height=13)
    {
        var d=(a-b).Abs();
        return d.X<width && d.Y<height;
    }

    private static bool InYard(Vector2 at,VistaLand.Parcel p)
    {
        var d=at-p.Center;
        return Math.Abs(d.X)<64*p.Scale+9 && d.Y<34*p.Scale+13 && d.Y> -54*p.Scale-4;
    }

    private static float TownClearance(Vector2 at,Town town)
    {
        var d=at-town.Center;
        return Math.Max(Math.Abs(d.X)-166*town.Scale-11,
            d.Y>0?d.Y-99*town.Scale-12:-d.Y-112*town.Scale-5);
    }

    // Short lines claim the closest slots. Longer lines form an ordered
    // queue upstream, also leaving room for traffic on the joining branch.
    private void PlanFreight(VistaLand.Survey terrain)
    {
        // Changes in census can move the city wall. Reuse lanes only when
        // every footprint, the plot matrix and the tie-breaking order agree.
        bool sameOrder=ReferenceEquals(_freightPlots,_sites) && _footprints.Count==_towns.Count;
        bool unchanged=sameOrder;
        for(int i=0;sameOrder && i<_towns.Count;i++)
        {
            var t=_towns[i];
            var next=new Footprint(Key(t.Civ,t.Region),t.Center,t.Scale);
            sameOrder=_footprints[i].Owner==next.Owner;
            unchanged&=_footprints[i]==next;
        }
        if(unchanged)return;
        _footprints.Clear();
        foreach(var t in _towns)_footprints.Add(new(Key(t.Civ,t.Region),t.Center,t.Scale));
        // ClearRoofs considers neighbours in town order. Rebuild its survey
        // on a reordered settlement list even when the plot matrix is reused.
        if(!sameOrder)
        {
            _surveyedRoads.Clear();
            _approaches.Clear();
        }
        _freightPlots=_sites;
        _lanes.Clear();
        var sites=new List<(VistaLand.Parcel Plot,Town Town)>();
        foreach(var town in _towns)
            for(int k=0;k<Cosmos.Core.FieldNetwork.Count;k++)
                if(_sites![Key(town.Civ,town.Region),k] is {} plot)sites.Add((plot,town));
        var reserved=new List<Vector2>();
        foreach(var (p,town) in sites.OrderBy(v=>v.Plot.Length))
        {
            bool Available(Vector2 at)
            {
                foreach(var bay in reserved)if(Together(at,bay,20,15))return false;
                return true;
            }
            bool OutsideTowns(Vector2 at)
            {
                foreach(var t in _towns)if(TownClearance(at,t)<0)return false;
                return true;
            }
            // Follow the survey, allowing the verge to move a few units to
            // clear a neighbouring roof instead of ending the line at its wall.
            if(!_surveyedRoads.TryGetValue(p,out var strip))
            {
                var adjusted=ClearRoofs(p,sites,terrain);
                float length=VistaLand.Parcel.Measure(adjusted);
                var samples=new Vector2[(int)length+1];
                var blocked=new bool[samples.Length];
                for(int d=0;d<samples.Length;d++)
                {
                    samples[d]=VistaLand.Parcel.Along(adjusted,length,d/length);
                    foreach(var lot in sites)
                        if(InYard(samples[d],lot.Plot)){blocked[d]=true;break;}
                }
                _surveyedRoads.Add(p,strip=new(adjusted,samples,blocked));
            }
            bool Flat(Vector2 at)
            {
                foreach(var lot in sites)if(InYard(at,lot.Plot))return false;
                for(int i=-1;i<=1;i++)
                for(int j=-1;j<=1;j++)
                    if(terrain.At(at+new Vector2(5*i,5*j))!=0)return false;
                return true;
            }
            bool Safe(Vector2 at)
            {
                if(!strip.Frontage.TryGetValue(at,out bool clear))
                    strip.Frontage[at]=clear=Flat(at);
                return clear && OutsideTowns(at);
            }
            var road=strip.Road;
            int begin=-1,end=-1;
            for(int d=0;d<strip.Samples.Length;d++)
            {
                var at=strip.Samples[d];
                if(strip.Obstructed[d] || !OutsideTowns(at))
                {
                    if(end-begin>=21)break;
                    begin=end=-1;
                    continue;
                }
                if(!Available(at))continue;
                if(begin<0)begin=d;
                end=d;
            }
            Vector2[] route;
            if(end-begin>=21)
            {
                var path=new List<Vector2>{strip.Samples[begin]};
                float along=0;
                for(int i=1;i<road.Length;i++)
                {
                    along+=road[i-1].DistanceTo(road[i]);
                    if(along>begin+.05f && along<end-.05f)path.Add(road[i]);
                }
                path.Add(strip.Samples[end]);
                route=path.ToArray();
            }
            else
            {
                // In narrow strips a straight trip to the gate would be on top
                // of a roof. Turn the apron along the lot's street-facing edge.
                route=SideLane(p,town,Safe,Available);
            }
            var lane=new FreightLane(route);
            if(!lane.Stagger(_lanes.Values))
            {
                // If there is no safe passing order at this junction, try a
                // second frontage outside the previously assigned lanes.
                bool Unused(Vector2 at)
                {
                    foreach(var other in _lanes.Values)
                        for(int i=1;i<other.Path.Length;i++)
                            if(SegmentDistance(at,other.Path[i-1],other.Path[i])<19*19)return false;
                    foreach(var lot in sites)if(InYard(at,lot.Plot))return false;
                    return OutsideTowns(at) && Available(at);
                }
                var second=SideLane(p,town,pt=>Safe(pt) && Unused(pt),Available);
                if(Unused(second[0]) && Unused(second[^1]))
                {
                    var alternate=new FreightLane(second);
                    if(alternate.Stagger(_lanes.Values))lane=alternate;
                }
            }
            reserved.Add(lane.Path[0]);reserved.Add(lane.Path[^1]);
            _lanes.Add(p,lane);
        }
    }

    private static Vector2[] ClearRoofs(VistaLand.Parcel p,List<(VistaLand.Parcel Plot,Town Town)> sites,
        VistaLand.Survey terrain)
    {
        var path=p.Road;
        // Roof avoidance shifts only Y. A disjoint X range cannot become
        // relevant later in the loop, even after another roof moved the road.
        float left=path[0].X,right=left;
        foreach(var pt in path){left=Math.Min(left,pt.X);right=Math.Max(right,pt.X);}
        foreach(var (other,_) in sites)
        {
            if(ReferenceEquals(p,other))continue;
            float reach=64*other.Scale+10;
            if(right<other.Center.X-reach-1 || left>other.Center.X+reach+1)continue;
            float roof=other.Center.Y-60*other.Scale-5;
            // Include a short transition either side of the fascia. If there
            // is no space, leave the surveyed lane for the ordinary bay search.
            float shift=0;
            for(int i=1;i<path.Length;i++)
            {
                var pt=Geometry2D.GetClosestPointToSegment(other.Center,path[i-1],path[i]);
                if(Math.Abs(pt.X-other.Center.X)>reach || pt.Y>other.Center.Y-30*other.Scale)continue;
                shift=Math.Max(shift,pt.Y-roof);
            }
            if(shift<6*other.Scale+1 || shift>26)continue;
            var adjusted=(Vector2[])path.Clone();
            bool valid=true;
            for(int i=1;i<path.Length;i++)
            {
                var at=path[i];
                float over=Math.Abs(at.X-other.Center.X)-reach;
                if(over>28 || at.Y>other.Center.Y-25*other.Scale)continue;
                adjusted[i].Y-=shift*(1-Mathf.SmoothStep(0,28,over));
            }
            for(int i=1;i<path.Length && valid;i++)
            {
                if(path[i]==adjusted[i] && path[i-1]==adjusted[i-1])continue;
                var a=adjusted[i-1];var b=adjusted[i];
                var side=(b-a).Normalized().Orthogonal();
                for(float x=0;x<=a.DistanceTo(b);x++)
                for(int y=-6;y<=6;y++)
                    if(terrain.At(a.MoveToward(b,x)+side*y)!=0){valid=false;break;}
            }
            if(valid)path=adjusted;
        }
        return path;
    }

    private static Vector2[] SideLane(VistaLand.Parcel p,Town town,
        Func<Vector2,bool> safe,Func<Vector2,bool> available)
    {
        var gate=p.Road[0];
        Vector2[]? best=null;
        float score=float.PositiveInfinity;
        var bounds=new Rect2(p.Center-new Vector2(64*p.Scale+10,63*p.Scale+5),
            new Vector2(128*p.Scale+20,97*p.Scale+19));
        // On a given side and offset the 25 starts and their intermediate
        // points share 75 slots at two-unit spacing. Never reuse the answer
        // across a rounding difference, another side or a different census.
        Span<(Vector2 At,int Status)> checks=stackalloc (Vector2,int)[75];
        int Test(Span<(Vector2 At,int Status)> table,int slot,Vector2 at)
        {
            ref var saved=ref table[slot];
            if(saved.Status==0 || saved.At!=at)saved=(at,!safe(at)?1:available(at)?3:2);
            return saved.Status;
        }
        // A delivery van can use the side frontage in either direction.
        for(int edge=0;edge<4;edge++)
        {
            var axis=edge<2?Vector2.Right:Vector2.Down;
            var normal=edge<2?Vector2.Down:Vector2.Right;
            if(edge%2==0)normal=-normal;
            for(int offset=0;offset<=30;offset+=5)
            {
                checks.Clear();
                var mid=bounds.GetCenter()+normal*(bounds.Size*.5f+Vector2.One*offset);
                for(int index=-12;index<=12;index++)
                {
                    var a=mid+axis*index*4;
                    float cost=a.DistanceTo(gate)+offset;
                    int slot=37+2*index;
                    if(cost>=score || Test(checks,slot,a)!=3)continue;
                    for(int sign=-1;sign<=1;sign+=2)
                    {
                        for(int n=1;n<=13;n++)
                        {
                            var b=a+axis*sign*n*2;
                            int status=Test(checks,slot+sign*n,b);
                            if(status==1)break;
                            if(n<9||status!=3)continue;
                            float value=cost+Math.Abs(TownClearance(b,town))+
                                .65f*b.DistanceTo(p.Road[^1])+(13-n)*3;
                            if(value>=score)continue;
                            score=value;best=[a,b];
                        }
                    }
                }
            }
        }
        // On confined islands preserve the surveyed route over dry land.
        return best??[p.Along(.38f),p.Along(.72f)];
    }

    // Closures or unequal shifts can desynchronise two normally matched
    // services. Give a stopped vehicle priority, then yield on the approach.
    // Never move a load between vehicles or advance a delivery in this pass.
    private readonly List<int> _traffic=[];
    private void QueueAtJunctions()
    {
        _traffic.Clear();
        for(int i=0;i<_fields.Count;i++)
            if(_fields[i].HasCarrier)_traffic.Add(i);
        _traffic.Sort((i,j)=>
        {
            var a=_fields[i];var b=_fields[j];
            int order=a.Moving.CompareTo(b.Moving);
            if(order==0)order=a.Haul.Length.CompareTo(b.Haul.Length);
            return order!=0?order:i.CompareTo(j);
        });
        for(int i=1;i<_traffic.Count;i++)
        {
            int index=_traffic[i];
            var f=_fields[index];
            if(!f.Moving)continue;
            bool Clear(Vector2 at)
            {
                for(int j=0;j<i;j++)
                    if(Together(at,_fields[_traffic[j]].Vehicle,16.5f,12))return false;
                return true;
            }
            float arc=f.Haul.Progress(f.Trip);
            if(Clear(f.Vehicle))continue;
            float step=(f.Return?1:-1)/f.Haul.Length;
            for(int n=1;n<=f.Haul.Length;n++)
            {
                float next=arc+n*step;
                if(next<0||next>1)break;
                if(!Clear(f.Haul.Along(next)))continue;
                _fields[index]=f with {Hold=next};
                break;
            }
        }
    }

    private void DrawBay(Outpost field,bool receiving)
    {
        Vector2 at=receiving?field.ReceivingBay:field.LoadingBay;
        bool old=field.Age<4;
        DrawSetTransform(at,0,Vector2.One);
        if(old)
        {
            // A packed-earth wagon stop with sleepers and short hitching posts.
            Oval(0,1,11,5.8f,Dye(0x8c6b48));
            Oval(0,.5f,10.7f,5.2f,Dye(0xd2ae72));
            for(int i=-1;i<=1;i++)
            {
                R(i*5-2,-3.5f,4.7f,7.5f,Dye(i==0?0xdebc81u:0xe7ca8fu));
                R(i*5-2,3,4.7f,1,Dye(0xb69460));
            }
            for(int s=-1;s<=1;s+=2)
            {
                float x=s*8.7f;
                R(x-1,-5,2,4,Dye(0x674737));R(x-1,-5,2,1,Dye(0xf2d388));
                if(receiving)R(x-1,-3,2,1,Dye(0xbc683a));
            }
            RouteBerth(field,receiving);
            return;
        }
        var lip=Dye(0x42505a);
        var surface=Dye(0x79858d);
        var paint=Dye(receiving?0xffcf79u:0xcae4e0u);
        R(-10,-4.5f,20,10,lip);R(-9.5f,-4,19,8.5f,surface);
        for(int s=-1;s<=1;s+=2)
        {
            R(s*8.5f-.5f,-3,1,6,paint);
            R(s<0?-9:5,3,4,.85f,paint);
            R(s<0?-9:5,-3.7f,4,.85f,paint);
        }
        RouteBerth(field,receiving);
        if(!receiving)return;
        for(int i=-1;i<=1;i++)
            L(i*3-1,1,i*3+1,-1,paint,1);
    }
}
