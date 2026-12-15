using System;
using System.Collections.Generic;
using Godot;

public partial class VistaVillage
{
    private sealed record Access(Town Town,VistaLand.Parcel? Plot,Vector2 Bay,Vector2[] Outer,Vector2[] Approach);
    private readonly Dictionary<(int Owner,int Kind),Access> _approaches=[];
    private readonly List<Access> _links=[];
    private readonly List<(Vector2 Root,float Size)> _roots=[];
    private readonly Dictionary<(Vector2 Root,float Size),bool> _treeRoadClearance=[];
    private bool BlockedTree(Vector2 root,float size)
    {
        var key=(root,size);
        if(!_treeRoadClearance.TryGetValue(key,out bool blocked))
            _treeRoadClearance[key]=blocked=NearTraffic(root,size);
        return blocked;
    }

    private void PrepareAccess()
    {
        int previous=_links.Count;
        _links.Clear();
        foreach(var t in _towns)
        {
            Vector2[] Add(int kind,VistaLand.Parcel? plot,Vector2 bay,Vector2[] outer)
            {
                var key=(Key(t.Civ,t.Region),kind);
                if(!_approaches.TryGetValue(key,out var lane) ||
                    !ReferenceEquals(lane.Plot,plot) || lane.Bay!=bay ||
                    lane.Town.Center!=t.Center || lane.Town.Scale!=t.Scale || lane.Town.Age!=t.Age ||
                    (lane.Town.Roads.Piers.Count>0)!=(t.Roads.Piers.Count>0))
                {
                    var approach=plot==null?DockPath(t,bay):ApproachEnd(t,plot.Road,bay);
                    if(plot!=null)approach=FitToLand(t,approach);
                    lane=new Access(t,plot,bay,outer,approach);
                    _approaches[key]=lane;
                    _treeRoadClearance.Clear();
                }
                else if(lane.Town!=t || !ReferenceEquals(lane.Outer,outer))
                {
                    // A new census replaces Town objects even if the gate,
                    // the public road and the receiving bay are unchanged.
                    if(!ReferenceEquals(lane.Outer,outer))_treeRoadClearance.Clear();
                    _approaches[key]=lane=lane with {Town=t,Outer=outer};
                }
                _links.Add(lane);
                return lane.Approach;
            }
            foreach(var f in _fields)
                if(f.Region==t.Region && f.Civ==t.Civ)
                    f.Haul.Approach=Add(f.State.Kind,f.Plot,f.ReceivingBay,f.Haul.Path);
            // White Bay's landing is fixed in atlas space, even as the city grows.
            if(t.Region==0 && t.Age>=4 && t.Scale>.6f)Add(-1,null,new(603,617),[]);
        }
        if(previous!=_links.Count)_treeRoadClearance.Clear();
    }

    // Keep the surveyed common route as far as the actual town boundary. Where
    // several bays share one road the last stretch to the gate is also shared.
    // Never shorten the drivable section on the field side of the receiving bay.
    private static Vector2[] ApproachEnd(Town t,Vector2[] road,Vector2 bay)
    {
        float west=t.Age>=2?-177:-160;
        float east=-west+(t.Scale<.6f ? 174/t.Scale:0);
        float north=t.Age>=2?-108:-94,south=t.Age>=2?111:97;
        bool Inside(Vector2 p)
        {
            var d=(p-t.Center)/t.Stretch;
            return d.X>=west && d.X<=east && d.Y>=north && d.Y<=south;
        }
        // A side bay can be just off the survey centreline. Rejoin at the
        // closest point, then follow its bends until the perimeter road.
        int start=1;
        float distance=float.PositiveInfinity;
        var closest=bay;
        for(int i=1;i<road.Length;i++)
        {
            var a=road[i-1];var v=road[i]-a;
            float u=Math.Clamp((bay-a).Dot(v)/Math.Max(.0001f,v.LengthSquared()),0,1);
            var p=a+u*v;
            if(p.DistanceSquaredTo(bay)>=distance)continue;
            closest=p;
            distance=p.DistanceSquaredTo(bay);
            start=i;
        }
        // Short frontage lanes need not double back towards the yard just to
        // touch its old centreline. Join the perimeter from the actual bay.
        var local=(bay-t.Center)/t.Stretch;
        if(distance>1 && local.X>=west-60 && local.X<=east+60 &&
            local.Y>=north-60 && local.Y<=south+60)return GatePath(t,bay);
        var line=new List<Vector2>{bay};
        if(!Inside(bay))
        for(int i=start-1;i<road.Length;i++)
        {
            var a=line[^1];var b=i==start-1?closest:road[i];
            bool reached=Inside(b);
            if(reached)
                for(int n=0;n<13;n++)
                {
                    var mid=(a+b)*.5f;
                    if(Inside(mid))b=mid;else a=mid;
                }
            if(line[^1].DistanceSquaredTo(b)>.001f)line.Add(b);
            if(reached)break;
        }
        var gate=GatePath(t,line[^1]);
        for(int i=1;i<gate.Length;i++)line.Add(gate[i]);
        return line.ToArray();
    }

    private static Vector2[] DockPath(Town t,Vector2 pier)
    {
        float side=Math.Sign((pier.X-t.Center.X)/t.Stretch.X);
        // The planks meet the crosswalk squarely instead of passing over
        // the asphalt. The right bank is a mirror of the left one.
        return [pier,t.Point(new(side*177,3)),t.Point(new(side*137,3))];
    }

    private static Vector2[] GatePath(Town t,Vector2 at)
    {
        var d=(at-t.Center)/t.Stretch;
        var points=new List<Vector2>(7){at};
        void Via(float x,float y)
        {
            var p=t.Point(new(x,y));
            if(points[^1].DistanceSquaredTo(p)>.001f)points.Add(p);
        }
        bool early=t.Age<2,wet=t.Roads.Piers.Count>0;
        float rim=early?160:177,north=early?-94:-108,south=early?97:111;
        float side=d.X>=0?1:-1;
        float flank=side*rim;
        if(t.Scale<.6f && d.X>171)
        {
            // Neighbours face one another on a shared lot. Turn outside the
            // pair and enter the narrow street between the mirrored districts.
            flank=87/t.Scale;
            if(d.X>330 && d.Y>north && d.Y<south)Via(d.X,d.Y>3?south:north);
            Via(flank,d.Y>3?south:north);
        }
        else if(d.Y>=80 && Math.Abs(d.X)<139 && t.Age<4)
        {
            // Fortified towns use the opening in the southern curtain. A
            // wetland settlement meets the lower arm of the plank walkway.
            Via(wet?11:0,Math.Max(south,d.Y));
            if(wet)Via(11,48);
            else Via(0,t.Age<2?4:82);
            return points.ToArray();
        }
        else if(d.Y< -64 && Math.Abs(d.X)<rim-1)
        {
            Via(d.X,Math.Min(d.Y,north));
            Via(flank,Math.Min(d.Y,north));
        }
        else if(d.Y>68 && Math.Abs(d.X)<rim-1)
        {
            Via(d.X,Math.Max(d.Y,south));
            Via(flank,Math.Max(d.Y,south));
        }
        else Via(flank,d.Y);
        Via(flank,wet?4:3);
        Via(side*(wet?149:137),wet?4:3);
        if(early && !wet)Via(Plaza.X,Plaza.Y);
        return points.ToArray();
    }

    private void PaintAccess(Town t)
    {
        DrawSetTransform(Vector2.Zero,0,Vector2.One);
        bool wet=t.Roads.Piers.Count!=0;
        for(int pass=0;pass<3;pass++)
        foreach(var link in _links)
        {
            if(link.Town!=t)continue;
            bool dock=link.Plot==null;
            float width=dock?7:t.Age>=4?8:5;
            var edge=Dye(dock?0xad9155u:wet?0x654532u:t.Age>=4?0x364454u:0x806442u);
            var track=Dye(dock?0xd1ac67u:wet?LocalPalette(t).Road:t.Age>=4?0x78818au:0xdbc283u);
            float size=pass==0?width+2:width;
            var pigment=pass==0?edge:track;
            var path=link.Approach;
            if(pass==2)
            {
                if(t.Age<4)continue;
                if(dock)
                {
                    var crossing=path[1];
                    bool junction=false;
                    foreach(var other in _links)
                        if(other.Town==t && other.Plot!=null &&
                            other.Approach[^1].DistanceTo(path[^1])<.1f){junction=true;break;}
                    if(!junction)continue;
                    DrawRect(new Rect2(crossing-new Vector2(5,4),new Vector2(10,8)),Dye(0x78818a));
                    for(int k=-2;k<=2;k++)
                        DrawRect(new Rect2(crossing+new Vector2(1.9f*k-.5f,-3),new Vector2(1,6)),Dye(0xf9edce));
                }
                else
                {
                    var stripe=t.Age>=6?Tone(0x95edff,.85f):Dye(0xe5d19d);
                    // Anchor repeated marks to map space, so a shared road
                    // receives one stripe even with several merging lanes.
                    for(int i=1;i<path.Length;i++)
                    {
                        var a=path[i-1];var b=path[i];
                        var delta=(a-b).Abs();
                        if(Math.Min(delta.X,delta.Y)>.02f)continue;
                        bool vertical=delta.Y>delta.X;
                        var unit=vertical?Vector2.Down:Vector2.Right;
                        float from=Math.Min(a.Dot(unit),b.Dot(unit)),to=Math.Max(a.Dot(unit),b.Dot(unit));
                        for(float u=MathF.Ceiling((from+3)/17)*17;u+10<=to;u+=17)
                        {
                            var start=a+unit*(u-a.Dot(unit));
                            DrawLine(start,start+unit*7,stripe,1.15f);
                        }
                    }
                }
                continue;
            }
            // FitToLand has already rounded the bends. Submit the entire
            // edge once rather than tessellating a disc at every sample.
            if(path.Length<2)continue;
            DrawPolyline(path,pigment,size);
            if(pass==0 || !wet && !dock)continue;
            for(int i=1;i<path.Length;i++)
            {
                var a=path[i-1];var b=path[i];
                var unit=(b-a).Normalized();
                var side=unit.Orthogonal()*(width*.5f);
                for(float u=2;u<b.DistanceTo(a);u+=4)
                {
                    var p=a+unit*u;
                    DrawLine(p-side,p+side,edge,.85f);
                }
            }
        }
        DrawSetTransform(t.Center,0,t.Stretch);
    }

    private static float SegmentDistance(Vector2 p,Vector2 a,Vector2 b)
    {
        var v=b-a;
        float u=Math.Clamp((p-a).Dot(v)/Math.Max(.0001f,v.LengthSquared()),0,1);
        return p.DistanceSquaredTo(a+u*v);
    }

    private bool NearTraffic(Vector2 foot,float size)
    {
        var crown=foot-Vector2.Down*(20*size);
        foreach(var f in _fields)
        {
            if(SegmentDistance(foot,f.Plot.Road[0],f.LoadingBay)<36)return true;
            var a=(foot-f.LoadingBay).Abs();
            var b=(foot-f.ReceivingBay).Abs();
            if(a.X<14 && a.Y<10 || b.X<14 && b.Y<10)return true;
            var site=(foot-f.Center).Abs();
            if(site.X<65*f.Plot.Scale+4 && site.Y<40*f.Plot.Scale+3)return true;
            if(f.Ecology!=null && f.State.Kind==2 &&
                Math.Abs(crown.X-f.Center.X)<65*f.Plot.Scale+14*size &&
                Math.Abs(crown.Y-f.Center.Y)<39*f.Plot.Scale+14*size)return true;
        }
        bool Close(Vector2[] line,float half)
        {
            float trunk=half+Math.Max(2,3*size);
            float top=half+13*size;
            for(int i=1;i<line.Length;i++)
            {
                var a=line[i-1];var b=line[i];
                if(SegmentDistance(foot,a,b)<trunk*trunk || SegmentDistance(crown,a,b)<top*top)return true;
            }
            return false;
        }
        foreach(var link in _links)
        {
            float half=link.Plot==null?4.5f:link.Town.Age>=4?5:3.5f;
            if(Close(link.Outer,half) || Close(link.Approach,half))return true;
        }
        return false;
    }

    // Test the finished bend including both verges. The atlas records the
    // dock's dry footpath separately from its over-water jetty and the sea.
    private int GroundFlags(Vector2 a,Vector2 b,int half)
    {
        int flags=0,n=Math.Max(1,(int)MathF.Ceiling(a.DistanceTo(b)));
        var side=(b-a).Normalized().Orthogonal();
        for(int i=0;i<=n;i++)
        {
            var p=a.Lerp(b,i/(float)n);
            for(int j=-half;j<=half;j++)
            {
                byte soil=_survey!.At(p+side*j);
                flags|=soil switch
                {
                    0=>0,VistaLand.Survey.Mountain=>2,VistaLand.Survey.InlandPier=>4,_=>1
                };
            }
        }
        return flags;
    }

    private int RoadFlags(Vector2[] path,int half)
    {
        int flags=0;
        for(int i=1;i<path.Length;i++)flags|=GroundFlags(path[i-1],path[i],half);
        return flags;
    }

    private Vector2[] FitToLand(Town town,Vector2[] path)
    {
        int half=town.Age>=4?5:4;
        if((RoadFlags(path,half)&3)!=0)path=DryAccess(town,path,half);
        // Round only genuine street corners. Already eased portions of the
        // surveyed road and all unobstructed straight sections stay identical.
        var eased=new List<Vector2>(path.Length+6){path[0]};
        for(int i=1;i<path.Length-1;i++)
        {
            var b=path[i];
            var incoming=path[i-1]-b;
            var outgoing=path[i+1]-b;
            if(incoming.Normalized().Dot(outgoing.Normalized())<-.87f){eased.Add(b);continue;}
            var a=b+incoming.LimitLength(22)*.45f;
            var c=b+outgoing.LimitLength(22)*.45f;
            for(int j=0;j<=5;j++)
            {
                float u=j*.2f;
                eased.Add(a.Lerp(b,u).Lerp(b.Lerp(c,u),u));
            }
        }
        eased.Add(path[^1]);
        var result=eased.ToArray();
        return (RoadFlags(result,half)&3)==0?result:path;
    }

    // Usually the atlas's reserved settlement area contains the whole join.
    // At an inlet, detour just the obstructed section between dry waypoints.
    private Vector2[] DryAccess(Town town,Vector2[] path,int half)
    {
        int first=0,last=path.Length-1;
        while(first<last && (GroundFlags(path[first],path[first+1],half)&3)==0)first++;
        Vector2 origin=path[first],target=path[last];
        if(town.Age>=4)
        {
            // At full size a rectangular perimeter can graze a headland. Use
            // a nearer opening in the built avenue or a north/south street.
            // Only the narrow continuation beyond the unloading apron moves.
            // Do not carry the join all the way to a rocky outer corner
            // before turning. Branch from the first nearby dry approach.
            for(int i=0;i<first;i++)
            {
                var local=((path[i]-town.Center)/town.Stretch).Abs();
                if(local.X>206 || local.Y>161)continue;
                first=i;
                origin=path[i];
                break;
            }
            var d=(origin-town.Center)/town.Stretch;
            float side=d.X<0?-1:1;
            Vector2 entry,elbow;
            if(d.Y< -56 || Math.Abs(d.X)<147 && d.Y>88)
            {
                float stop=d.Y>0?78:-60;
                entry=town.Point(new(side*50,stop));
                elbow=town.Point(new(side*50,d.Y>0?99:-83));
            }
            else
            {
                float y=Math.Clamp(d.Y,3,town.Age==5?68:51);
                entry=town.Point(new(side*(y<15?137:151),y));
                elbow=town.Point(new(side*155,y));
            }
            var shortWay=new List<Vector2>(path[..(first+1)]);
            if(origin.DistanceSquaredTo(elbow)>.01f)shortWay.Add(elbow);
            shortWay.Add(entry);
            var clipped=shortWay.ToArray();
            if((RoadFlags(clipped,half)&3)==0)return clipped;
            target=entry;
        }
        bool Free(Vector2 a,Vector2 b)
        {
            var d=(b-town.Center)/town.Stretch;
            bool gate=Math.Abs(d.Y-3)<8 || town.Age<4 && d.Y>45 && Math.Abs(d.X)<17;
            if(town.Age>=4)
            {
                gate|=Math.Abs(Math.Abs(d.X)-50)<6 && (d.Y>=70 || d.Y<=-56);
                if(!gate && Math.Abs(d.X)<147 && d.Y> -78 && d.Y<94)return false;
            }
            else if(!gate && Math.Abs(d.X)<165 && d.Y> -87 && d.Y<99)return false;
            return (GroundFlags(a,b,half)&3)==0;
        }
        var open=new PriorityQueue<Vector2,float>();
        var parent=new Dictionary<Vector2,Vector2>{{origin,origin}};
        var dist=new Dictionary<Vector2,float>{{origin,0}};
        open.Enqueue(origin,0);
        while(open.TryDequeue(out var p,out _) && parent.Count<5000)
        {
            if(p.DistanceTo(target)<8 && (GroundFlags(p,target,half)&3)==0)
            {
                var reverse=new List<Vector2>();
                for(var q=p;q!=origin;q=parent[q])reverse.Add(q);
                reverse.Reverse();
                var joined=new List<Vector2>(path[..(first+1)]);
                joined.AddRange(reverse);
                joined.Add(target);
                return joined.ToArray();
            }
            for(int y=-1;y<=1;y++)
            for(int x=-1;x<=1;x++)
            {
                if(x==0 && y==0)continue;
                var next=p+new Vector2(x*4,y*4);
                float cost=dist[p]+next.DistanceTo(p);
                if(dist.TryGetValue(next,out float prior) && cost>=prior || !Free(p,next))continue;
                parent[next]=p;
                dist[next]=cost;
                open.Enqueue(next,cost+next.DistanceTo(target));
            }
        }
        return path;
    }

    internal (int Links,int Wet,int Slope,int Crossings) StreetTerrainAudit()
    {
        int count=0,wet=0,slope=0,crossings=0;
        foreach(var link in _links)
        {
            if(link.Plot==null)continue;
            count++;
            int flags=RoadFlags(link.Approach,link.Town.Age>=4?5:4);
            if((flags&1)!=0)wet++;
            if((flags&2)!=0)slope++;
            if((flags&4)!=0)crossings++;
        }
        return(count,wet,slope,crossings);
    }

    internal (int Links,int Trees,int Conflicts,int Hidden,int PickedHidden) StreetAudit()
    {
        int links=0,conflicts=0,hidden=0,picked=0;
        foreach(var link in _links)
        {
            if(link.Plot==null || link.Outer.Length==0 || link.Approach.Length<2 ||
                link.Outer[^1].DistanceTo(link.Approach[0])>=.05f)continue;
            var t=link.Town;
            var end=(link.Approach[^1]-t.Center)/t.Stretch;
            bool joined=t.Roads.Piers.Count>0?t.Roads.OnDeck(end):
                t.Age<2?end.DistanceTo(Plaza)<5:
                Math.Abs(end.Y-3)<5 && Math.Abs(end.X)<152 ||
                t.Age<4 && Math.Abs(end.X)<5 && end.Y>75 && end.Y<90 ||
                t.Age>=4 && (Math.Abs(Math.Abs(end.X)-50)<6 && end.Y>=-62 && end.Y<=82 ||
                    Math.Abs(Math.Abs(end.X)-151)<6 && end.Y>12 && end.Y<84);
            if(joined)links++;
        }
        foreach(var tree in _roots)
            if(NearTraffic(tree.Root,tree.Size))conflicts++;
        foreach(var layer in _layers)
        {
            if(layer.Person is not {} p || !Obscured(p,Pin(p)))continue;
            hidden++;
            if(Hit(Pin(p),7)==p.Id)picked++;
        }
        return(links,_roots.Count,conflicts,hidden,picked);
    }
}
