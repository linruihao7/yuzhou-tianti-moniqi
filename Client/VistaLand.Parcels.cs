using System;
using System.Collections.Generic;
using Cosmos.Core;
using Godot;

public partial class VistaLand
{
    internal sealed record Parcel(Vector2 Center,float Scale,Vector2[] Road,Vector2? Adit)
    {
        public Vector2 Gate=>(Road[0]-Center)/Scale;
        public Vector2? Anchor {get; init;}
        public Habitat Habitat {get; init;}
        public Vector2 LocalPoint(Vector2 local)=>Center+local*Scale;
        public float Length { get; }=Measure(Road);
        // Start at the forecourt so traffic never drives through the building.
        public static Parcel Connect(Vector2 center,float scale,List<Vector2> road,Vector2? adit,Survey map,List<Plot> reserved)
        {
            float Edge(Vector2 p)=>((p-center)/new Vector2(61*scale,32*scale)).LengthSquared();
            for(int i=1;i<road.Count;i++)
            {
                if(Edge(road[i])<1)continue;
                Vector2 a=road[i-1],b=road[i];
                for(int j=0;j<9;j++)
                {
                    var m=(a+b)*.5f;
                    if(Edge(m)<1)a=m;else b=m;
                }
                road.RemoveRange(0,i);
                road.Insert(0,a);
                break;
            }
            // Ease the corners once, before drawing the road, clearing the trees or
            // scheduling a vehicle. A narrow pass keeps its original surveyed line.
            var curve=new List<Vector2>{road[0]};
            bool Passable(Vector2 from,Vector2 to)
            {
                var delta=to-from;
                var side=delta.Normalized().Orthogonal();
                int count=(int)Math.Ceiling(delta.Length());
                for(int i=0;i<=count;i++)
                {
                    var at=from+delta*(i/(float)Math.Max(count,1));
                    if(Edge(at)<.96f)return false;
                    for(int dx=-6;dx<=6;dx++)
                        if(map.At(at+dx*side)!=0)return false;
                    foreach(var plot in reserved)
                    {
                        if(plot.Center==center)continue;
                        var d=(at-plot.Center).Abs();
                        if(d.X<plot.Size*69+5 && d.Y<plot.Size*36+5)return false;
                    }
                }
                return true;
            }
            var bend=new Vector2[6];
            for(int j=1;j<road.Count-1;j++)
            {
                var corner=road[j];
                var incoming=road[j-1]-corner;var outgoing=road[j+1]-corner;
                var a=corner+incoming.LimitLength(43)*.46f;
                var b=corner+outgoing.LimitLength(43)*.46f;
                bool clear=true;
                for(int n=0;n<bend.Length;n++)
                {
                    float t=n/(float)(bend.Length-1);
                    bend[n]=a.Lerp(corner,t).Lerp(corner.Lerp(b,t),t);
                    if(n>0 && !Passable(bend[n-1],bend[n])){clear=false;break;}
                }
                if(clear)curve.AddRange(bend);else curve.Add(corner);
            }
            curve.Add(road[^1]);
            return new(center,scale,curve.ToArray(),adit);
        }
        internal static float Measure(Vector2[] points)
        {
            float r=0;
            for(int i=1;i<points.Length;i++)r+=points[i].DistanceTo(points[i-1]);
            return r;
        }
        public Vector2 Along(float progress)=>Along(Road,Length,progress);
        internal static Vector2 Along(Vector2[] Road,float Length,float progress)
        {
            float distance=Length*Math.Clamp(progress,0,1);
            for(int i=1;i<Road.Length;i++)
            {
                float step=Road[i].DistanceTo(Road[i-1]);
                if(step>0 && distance<=step)return Road[i-1].Lerp(Road[i],distance/step);
                distance-=step;
            }
            return Road[^1];
        }
    }

    internal Survey? Terrain {get;private set;}
    internal readonly record struct Plot(int Cell,Vector2 Center,float Size,int Trees,int Fertile,Vector2? Adit,bool Corner,Habitat Habitat,Vector2? Anchor=null);
    internal readonly record struct RockFace(int Cell,byte R,byte G,byte B);
    internal sealed record Survey(List<Plot> SitesAvailable,bool[] Roads,byte[] Edges,byte[] Relief,
        ushort[] Grove,int Trees,List<RockFace> Exposures)
    {
        internal Vector2[] Roots {get;init;}=[];
        internal bool OnTrail(Vector2 p)=>Painter.NearTrail(this,p);
        internal const byte Solid=1,Mountain=2,Freshwater=3,InlandPier=4;
        internal bool HasTree(Vector2 p)
        {
            int x=(int)MathF.Floor(p.X/Unit),y=(int)MathF.Floor(p.Y/Unit);
            return (uint)x<W && (uint)y<H && Grove[y*W+x]!=0;
        }
        internal byte At(Vector2 p)
        {
            int x=(int)MathF.Floor(p.X/Unit),y=(int)MathF.Floor(p.Y/Unit);
            return (uint)x<W && (uint)y<H?Relief[y*W+x]:Solid;
        }
        // Settlement keys are in foundation order. Allocation is append-only:
        // later towns reserve around earlier ones and never change their roads.
        // Keep the two common starting layouts and at most one longer prefix.
        private Reservation? _cape, _bay, _last;
        internal int[] TreePixels {get;private set;}=[];
        internal int[] TreeOffsets {get;private set;}=[];
        internal void Prime()
        {
            // Index visible trunks, crowns and shadows once after BakeTrails.
            // Repainting a road only needs pixels of the felled trees.
            var cursor=new int[Trees+1];
            for(int n=0;n<Grove.Length;n++)
                if(Grove[n]!=0 && Relief[n]==0)cursor[Grove[n]]++;
            TreeOffsets=new int[Trees+2];
            for(int id=1;id<=Trees;id++)
            {
                TreeOffsets[id+1]=TreeOffsets[id]+cursor[id];
                cursor[id]=TreeOffsets[id];
            }
            TreePixels=new int[TreeOffsets[^1]];
            for(int n=0;n<Grove.Length;n++)
                if(Grove[n]!=0 && Relief[n]==0)TreePixels[cursor[Grove[n]]++]=4*n;
            _cape=Painter.Allocate(this,[0],null);
            _bay=Painter.Allocate(this,[0,13],_cape);
        }
        internal Parcel?[,] Allocate(int[] regions)
        {
            Reservation? prefix=null;
            foreach(var prior in new[]{_cape,_bay,_last})
                if(prior!=null && prior.Owners.Length>(prefix?.Owners.Length??0)
                    && regions.AsSpan().StartsWith(prior.Owners))prefix=prior;
            if(prefix!=null && prefix.Owners.Length==regions.Length)return prefix.Lots;
            _last=Painter.Allocate(this,regions,prefix);
            return _last.Lots;
        }
    }

    private sealed record Reservation(int[] Owners,Parcel?[,] Lots,List<Plot> Taken,int[] Toll,bool[] Roadside);

    private sealed partial class Painter
    {
        public Survey Land=null!;
        private const int Spacing=12,Cols=200,Rows=125,Cells=Cols*Rows;
        private static Vector2 Grid(int i)=>new(i%Cols*Spacing,i/Cols*Spacing);
        private static int Cell(Vector2 p)=>(int)MathF.Round(p.X/Spacing)+(int)MathF.Round(p.Y/Spacing)*Cols;
        internal static bool NearTrail(Survey survey,Vector2 p)
        {
            int cell=Cell(p);
            return (uint)cell>=Cells || survey.Roads[cell];
        }
        // Kept separately from the visible layer. Trees and scree can hide a ridge pixel.
        private readonly bool[] _slopes=new bool[W*H];
        private readonly ushort[] _grove=new ushort[W*H];
        private readonly List<RockFace> _exposures=[];
        private ushort _treeId;
        private static readonly int[] Steps=[1,-1,Cols,-Cols,Cols+1,Cols-1,-Cols+1,-Cols-1];

        private void PlanOutskirts()
        {
            var mainRoad=new bool[Cells];
            foreach(var path in Tracks.Roads)
                for(int i=0;i<=230;i++)mainRoad[Cell(path.Point(i/230f))]=true;
            // A summed area table rejects the entire footprint even when an isolated river
            // bend or cliff happens to fall between the nodes of the routing grid.
            var relief=new byte[W*H];
            const int stride=W+1;
            var blocked=new int[stride*(H+1)];
            for(int y=0;y<H;y++)
            {
                int count=0;
                for(int x=0;x<W;x++)
                {
                    int n=y*W+x;
                    if(_slopes[n])relief[n]=Survey.Mountain;
                    else if(Art[4*n+3]==Pier && Bed[4*n+3]>=120)relief[n]=Survey.InlandPier;
                    else if(Bed[4*n+3]<120)relief[n]=_freshwater[n]?Survey.Freshwater:Survey.Solid;
                    if(relief[n]!=0)count++;
                    blocked[(y+1)*stride+x+1]=count+blocked[y*stride+x+1];
                }
            }
            bool Flat(int x,int y,int w,int h)
            {
                int l=x-w,r=x+w+1,t=(y-h)*stride,b=(y+h+1)*stride;
                return l>=0 && r<=W && t>=0 && b<=H*stride &&
                    blocked[b+r]-blocked[b+l]-blocked[t+r]+blocked[t+l]==0;
            }
            // A portal needs continuous, visible rock behind it, with a dry approach.
            // No nearby face means an open cut, never a mountain drawn for decoration.
            Vector2? Portal(int x,int y,float scale)
            {
                int half=Math.Max(3,U(10*scale));
                ReadOnlySpan<int> offsets=[-33,-27,-38,-21,-15,-9,0,12,24];
                foreach(int offset in offsets)
                {
                    int col=x+U(offset*scale);
                    for(int row=y-U(41*scale);row>=y-U(83*scale);row--)
                    {
                        byte ground=relief[row*W+col];
                        if(ground==0)continue;
                        if(ground!=Survey.Mountain)break;
                        bool face=true;
                        for(int q=-half;q<=half;q++)
                        {
                            int back=(row-half)*W+col+q;
                            if(!_slopes[back]||!_slopes[back-half*W]||relief[(row+half)*W+col+q] is Survey.Solid or Survey.Freshwater or Survey.InlandPier)
                            {face=false;break;}
                        }
                        if(face)return new Vector2(col-x,row-y)*Unit/scale;
                        break;
                    }
                }
                return null;
            }
            var dry=new bool[Cells];
            var candidates=new List<Plot>();
            float[] scales=[.81f,.75f,.69f,.63f,.57f,.51f,.45f];
            for(int i=0;i<Cells;i++)
            {
                var p=Grid(i);
                int u=U(p.X),v=U(p.Y);
                if(!Flat(u,v,4,4))continue;
                dry[i]=true;
                if(p.X<100||p.X>2300||p.Y<140||p.Y>1390||mainRoad[i])continue;
                bool corner=false;
                float max=.81f;
                foreach(var town in Sites)
                {
                    var d=(town-p).Abs();
                    if(d.X>=224||d.Y>=152)continue;
                    // The southern edge is the city wall while the upper edge also
                    // carries tall roofs. Follow the corners instead of a square buffer.
                    float wall=(d.X-161)/72f;
                    float verge=(d.Y-(p.Y>town.Y?94:113))/40f;
                    float limit=Math.Max(wall,verge);
                    if(d.X>=151 && d.Y>=111 && p.Y<town.Y && limit<.70f)
                    {
                        corner=true;
                        limit=Math.Max(limit,Math.Min(.75f,(d.X+d.Y-218)/83f));
                    }
                    max=Math.Min(max,limit);
                }
                if(max<.44f)continue;
                int tree=0,grass=0;
                for(int y=-3;y<=3;y++)
                for(int x=-5;x<=5;x++)
                {
                    int j=i+y*Cols+x;
                    int px=((v+y*8)*W+u+x*8)*4+3;
                    if(Art[px]==Wood)tree++;
                    if(Bed[px]==Grass)grass++;
                    if(mainRoad[j])
                        max=Math.Min(max,Math.Max((Math.Abs(x)*Spacing-5)/68f,(Math.Abs(y)*Spacing-5)/35f));
                }
                foreach(float scale in scales)
                {
                    if(scale>max||!Flat(u,v,(int)Math.Ceiling(72*scale/Unit)+2,(int)Math.Ceiling(40*scale/Unit)+2))continue;
                    var point=Portal(u,v,scale);
                    candidates.Add(new(i,p,scale,tree,grass,point,corner,ReadHabitat(p,scale,relief,mainRoad)));
                    break;
                }
            }
            var edges=new byte[Cells];
            for(int i=0;i<Cells;i++)
            {
                if(!dry[i])continue;
                for(int step=0;step<Steps.Length;step++)
                {
                    int j=i+Steps[step];
                    if((uint)j>=Cells||!dry[j]||Math.Abs(j%Cols-i%Cols)>1)continue;
                    bool pass=true;
                    for(int n=1;n<4;n++)
                    {
                        var at=Grid(i).Lerp(Grid(j),n*.25f);
                        if(!Flat(U(at.X),U(at.Y),4,4)){pass=false;break;}
                    }
                    if(pass)edges[i]|=(byte)(1<<step);
                }
            }
            Land=new(candidates,mainRoad,edges,relief,_grove,_treeId,_exposures){Roots=_roots.ToArray()};
        }

        // Only actual settlements reserve ground. Earlier foundations choose
        // first; later migrations cannot take away an established work site.
        public static Reservation Allocate(Survey survey,int[] regions,Reservation? prefix)
        {
            int rows=prefix?.Lots.GetLength(0)??24;
            foreach(int owner in regions)rows=Math.Max(rows,owner+1);
            var lots=new Parcel?[rows,FieldNetwork.Count];
            if(prefix!=null)Array.Copy(prefix.Lots,lots,prefix.Lots.Length);
            var candidates=survey.SitesAvailable;
            var taken=prefix==null?new List<Plot>():new List<Plot>(prefix.Taken);
            float[] angles=[-2.5f,2.44f,-1.06f,.42f,2.94f,-.18f,1.67f,-1.85f,.95f];
            var toll=prefix==null?new int[Cells]:(int[])prefix.Toll.Clone();
            var roadside=prefix==null?new bool[Cells]:(bool[])prefix.Roadside.Clone();
            var distance=new int[Cells];var next=new int[Cells];
            var targets=new bool[Cells];
            var queue=new PriorityQueue<int,int>();
            foreach(int owner in regions.AsSpan(prefix?.Owners.Length??0))
            {
                int region=owner%12;
                var home=Sites[region];
                int start=Cell(home);
                void FindRoutes(int remaining=0)
                {
                    queue.Clear();Array.Fill(distance,int.MaxValue);distance[start]=0;next[start]=-1;
                    queue.Enqueue(start,0);
                    while(queue.TryDequeue(out int u,out int score))
                    {
                        if(score!=distance[u])continue;
                        // Positive costs fix a cell's predecessor on removal.
                        // The second pass only needs the selected sites.
                        if(remaining>0 && targets[u])
                        {
                            targets[u]=false;
                            if(--remaining==0)break;
                        }
                        for(int n=0;n<Steps.Length;n++)
                        {
                            if((survey.Edges[u]&(1<<n))==0)continue;
                            int j=u+Steps[n];
                            int candidate=score+(n<4?10:14)+toll[j]+(survey.Roads[j]?0:4);
                            if(candidate>=distance[j])continue;
                            distance[j]=candidate;next[j]=u;queue.Enqueue(j,candidate);
                        }
                    }
                }
                FindRoutes();
                var plan=new Plot[FieldNetwork.Count];
                // Reserve rare geological sites before placing buildings that can go anywhere.
                foreach(int k in new int[]{2,1,0,6,4,3,5,7,8})
                {
                    var dir=Vector2.FromAngle(angles[k]+region*.56f);
                    var aim=home+dir*new Vector2(264,196);
                    Plot best=default;
                    float minimum=float.PositiveInfinity;
                    foreach(var choice in candidates)
                    {
                        if(distance[choice.Cell]==int.MaxValue || roadside[choice.Cell])continue;
                        var cost=distance[choice.Cell]*.6f+choice.Center.DistanceTo(aim)*.46f
                            +(1-choice.Size)*225+(choice.Corner && k!=2?65:0);
                        cost+=SiteCost(k,choice,distance[choice.Cell]);
                        if(cost>=minimum)continue;
                        bool occupied=false;
                        foreach(var prior in taken)
                        {
                            var separation=(choice.Center-prior.Center).Abs();
                            float size=prior.Size+choice.Size;
                            float headroom=prior.Adit is {} neck && prior.Center.Y>choice.Center.Y?
                                Math.Max(0,-neck.Y-20)*prior.Size:0;
                            if(separation.X<72*size+8&&separation.Y<53*size+8+headroom){occupied=true;break;}
                            if(prior.Anchor is {} priorContact && LinkClips(prior,priorContact,choice))
                            {occupied=true;break;}
                        }
                        if(occupied)continue;
                        Vector2? contact=k switch {0=>choice.Habitat.Forest,1=>choice.Habitat.Stream,_=>null};
                        if(contact is {} anchor)
                        {
                            bool conflict=false;
                            foreach(var plot in taken)
                                if(LinkClips(choice,anchor,plot)){conflict=true;break;}
                            if(conflict)continue;
                        }
                        best=choice with { Anchor=contact };minimum=cost;
                    }
                    if(best.Size==0)continue;
                    if(k!=2)best=best with { Adit=null };
                    taken.Add(best);
                    plan[k]=best;
                    if(best.Anchor is {} tap)
                    {
                        var end=best.Center+tap*best.Size;
                        for(int m=4;m<=10;m++)toll[Cell(best.Center.Lerp(end,m*.1f))]+=125;
                    }
                    for(int y=-3;y<=3;y++)for(int x=-5;x<=5;x++)
                    {
                        if(Math.Abs(x)*Spacing>72*best.Size+6||Math.Abs(y)*Spacing>42*best.Size+6)continue;
                        toll[best.Cell+y*Cols+x]=160;
                    }
                }
                // Route a second time with all nine footprints in place. Reserve the
                // resulting corridors for subsequent settlements on the same island.
                int destinations=0;
                foreach(var target in plan)
                    if(target.Size>0){targets[target.Cell]=true;destinations++;}
                if(destinations>0)FindRoutes(destinations);
                for(int k=0;k<plan.Length;k++)
                {
                    var plot=plan[k];
                    if(plot.Size==0)continue;
                    var line=new List<Vector2>();
                    int delta=0;
                    for(int c=plot.Cell;c!=-1;c=next[c])
                    {
                        var p=Grid(c);var diff=(p-Sites[region]).Abs();
                        if(diff.X<=125 && diff.Y<=66){line.Add(p);break;}
                        for(int y=-3;y<=3;y++)for(int x=-5;x<=5;x++)
                        {
                            int j=c+y*Cols+x;
                            if((uint)j<Cells)roadside[j]=true;
                        }
                        if(c==plot.Cell||delta!=next[c]-c)line.Add(p);
                        delta=next[c]-c;
                    }
                    lots[owner,k]=Parcel.Connect(plot.Center,plot.Size,line,plot.Adit,survey,taken) with
                    {
                        Anchor=plot.Anchor,Habitat=plot.Habitat
                    };
                }
            }
            return new((int[])regions.Clone(),lots,taken,toll,roadside);
        }
    }
}
