using Cosmos.Core;
using Godot;
using System;
using System.Collections.Generic;

public partial class VistaVillage
{
    // Visual samples of a regional population. Only the simulation knows
    // quantities. Changing the camera or rebuilding this stand never harvests it.
    internal sealed class EcoPlot
    {
        public ResourceView State;
        public LoggingStand? Stand;
    }

    internal sealed class LoggingStand(Vector2[] trees,ushort[] cover,int[] backToFront)
    {
        public readonly Vector2[] Trees=trees;
        public readonly ushort[] Cover=cover;
        public readonly int[] BackToFront=backToFront;
        public int Mature,Young,Next;
        public Vector2 Edge=>Trees[Next];
        public static Vector2 WorkFloor(Vector2 trunk)=>trunk+new Vector2(8.7f,2);

        public void Refresh(in ResourceView state)
        {
            int n=Trees.Length,capacity=Math.Max(1,state.ForestMax);
            // Start the next operation where the previous one finished. The
            // youngest bare plots trail it, followed by recovering saplings.
            Next=(int)(state.TotalFelled%capacity*n/capacity);
            Mature=Math.Clamp((state.Forest*n+capacity/2)/capacity,state.Forest>0?1:0,n);
            Young=Math.Clamp((state.Saplings*n+capacity/2)/capacity,0,n-Mature);
        }

        public bool Contains(Vector2 at)
        {
            foreach(var p in Trees)
                if(Math.Abs(p.X-at.X)<9 && at.Y>=p.Y-25 && at.Y<=p.Y+4)return true;
            return false;
        }
    }

    private VistaLand.Parcel?[,]? _treeLots;
    private EcoPlot?[] _regionalFields=new EcoPlot?[24];
    private EcoPlot PrepareResources(Town town,VistaLand.Survey terrain)
    {
        if(!ReferenceEquals(_treeLots,_sites))
        {
            if(_regionalFields.Length<_sites!.GetLength(0))_regionalFields=new EcoPlot?[_sites.GetLength(0)];
            else Array.Clear(_regionalFields);
            _treeLots=_sites;
        }
        int key=Key(town.Civ,town.Region);
        if(_regionalFields[key]==null)
        {
            var local=_regionalFields[key]=new();
            if(_sites![key,0] is {} wood)local.Stand=ReserveTrees(terrain,wood);
        }
        var plot=_regionalFields[key]!;
        plot.State=_earth!.Resources(_planet,town.Region);
        plot.Stand?.Refresh(plot.State);
        return plot;
    }

    // Use the same surveyed land, roads and industrial reservations as haulage.
    // The complete skid path and a worker-width margin must both remain dry.
    private LoggingStand? ReserveTrees(VistaLand.Survey terrain,VistaLand.Parcel wood)
    {
        var origin=ResourceLanding(0);
        var start=wood.LocalPoint(origin);
        var centre=wood.Anchor??new Vector2(-101,-6);
        var lanes=new List<(Vector2 A,Vector2 Axis,float Factor)>();
        var neighbours=new List<VistaLand.Parcel>();
        foreach(var (lot,road) in _lanes)
        {
            if(lot!=wood && lot.Center.DistanceSquaredTo(wood.Center)<240*240)
                neighbours.Add(lot);
            var points=road.Path;
            for(int j=1;j<points.Length;j++)
            {
                var axis=points[j]-points[j-1];
                float factor=1/Math.Max(.01f,axis.LengthSquared());
                Vector2 to=wood.Center-points[j-1];
                if((to-axis*Math.Clamp(to.Dot(axis)*factor,0,1)).LengthSquared()<160*160)
                    lanes.Add((points[j-1],axis,factor));
            }
        }
        bool Clear(Vector2 p)
        {
            if(terrain.At(p)!=0 || terrain.OnTrail(p))return false;
            foreach(var (a,axis,factor) in lanes)
            {
                Vector2 d=p-a;
                if((d-axis*Math.Clamp(d.Dot(axis)*factor,0,1)).LengthSquared()<9*9)return false;
            }
            foreach(var other in neighbours)
            {
                var d=(p-other.Center)/other.Scale;
                if(Math.Abs(d.X)<80 && d.Y is >-57 and <48)return false;
                if(other.Adit is {} adit && d.DistanceSquaredTo(adit)<29*29)return false;
            }
            return true;
        }
        bool Accessible(Vector2 local)
        {
            var post=wood.LocalPoint(LoggingStand.WorkFloor(local));
            if(!Clear(post) || !Clear(post+Vector2.Right*3) || !Clear(post+Vector2.Left*3))return false;
            var root=wood.LocalPoint(local);
            var side=(root-start).Normalized().Orthogonal()*3.8f;
            int steps=(int)MathF.Ceiling(start.DistanceTo(root));
            for(int i=steps;i>=0;i--)
            {
                var p=start.Lerp(root,i/(float)steps);
                if(!Clear(p) || !Clear(p+side) || !Clear(p-side))return false;
            }
            return true;
        }

        var selected=new List<Vector2>();
        var candidates=new List<(Vector2 At,float Score)>();
        // Retain actual tree roots where available. Nursery rows fill the
        // breaks in sparse original cover, never across a stream or cliff.
        for(int id=1;id<terrain.Roots.Length;id++)
        {
            var p=(terrain.Roots[id]-wood.Center)/wood.Scale;
            if(p.X is >-71 or <-152 || Math.Abs(p.Y)>78 || p.DistanceSquaredTo(centre)>78*78)continue;
            candidates.Add((p,p.DistanceSquaredTo(centre)));
        }
        for(int i=0;i<7;i++)
        for(int j=-5;j<=5;j++)
        {
            int h=Hash((int)(wood.Center.X+wood.Center.Y*11)+i*127+j*13);
            var p=new Vector2(-70-i*13+h%6,j*13+(h>>5)%7-3);
            if(p.DistanceSquaredTo(centre)>78*78)continue;
            candidates.Add((p,1100+p.DistanceSquaredTo(centre)));
        }
        candidates.Sort((a,b)=>a.Score.CompareTo(b.Score));
        foreach(var (p,_) in candidates)
        {
            if(selected.Count>=22)break;
            bool crowded=false;
            foreach(var q in selected)
                if(p.DistanceSquaredTo(q)<12*12){crowded=true;break;}
            if(!crowded && Accessible(p))selected.Add(p);
        }
        if(selected.Count==0)
        {
            // A very narrow holding can only tend a small stand in its own
            // rear nursery. Keep its workers on the pre-surveyed flat apron.
            Vector2[] rows=[new(-58,-20),new(-55,-6),new(-41,-23),new(-31,-25)];
            foreach(var p in rows)
                if(Accessible(p))selected.Add(p);
            if(selected.Count==0)return null;
        }
        // Cut from the near, lower side towards the back. This preserves a
        // bare strip in front of the operator, not a canopy under their boots.
        selected.Sort((p,q)=>(q.X+q.Y*.36f).CompareTo(p.X+p.Y*.36f));
        var trees=selected.ToArray();
        var depth=new int[trees.Length];
        for(int i=0;i<trees.Length;i++)depth[i]=i;
        Array.Sort(depth,(a,b)=>trees[a].Y.CompareTo(trees[b].Y));
        var replace=new List<ushort>();
        for(int id=1;id<terrain.Roots.Length;id++)
        {
            var root=terrain.Roots[id];
            if(root.DistanceSquaredTo(start)>130*130)continue;
            foreach(var tree in trees)
            {
                var line=wood.LocalPoint(tree)-start;
                var d=root-start;
                if((d-line*Math.Clamp(d.Dot(line)/line.LengthSquared(),0,1)).LengthSquared()>9*9)continue;
                replace.Add((ushort)id);break;
            }
        }
        return new(trees,replace.ToArray(),depth);
    }

    internal (int Trees,int Saplings,int Stumps,Vector2 Edge) ForestProfile(Outpost f)
    {
        if(f.State.Kind!=0 || f.Ecology?.Stand is not {} grove)return (0,0,0,f.Center);
        return (grove.Mature,grove.Young,grove.Trees.Length-grove.Mature-grove.Young,
            f.Plot.LocalPoint(grove.Edge));
    }

    // The framing stays fixed at the middle of the parcel, including the
    // rear stand. A comparison between two dates cannot move the camera.
    internal Vector2 ResourceFocus(Outpost f)
    {
        if(f.State.Kind==0 && f.Ecology?.Stand is {} grove)
        {
            var bounds=new Rect2(new Vector2(62,28),Vector2.Zero);
            foreach(var tree in grove.Trees)bounds=bounds.Expand(tree+Vector2.Up*26).Expand(tree);
            return f.Plot.LocalPoint(bounds.GetCenter());
        }
        var reach=f.State.Kind==2?f.Plot.Adit:f.Plot.Anchor;
        return reach is {} point ? f.Plot.LocalPoint(point*.32f) : f.Center;
    }

    private void PaintStand(Outpost f,LoggingStand grove)
    {
        var trees=grove.Trees;
        // Old lines leave faint cart ruts through the cleared part of the grove.
        var landing=ResourceLanding(0);
        for(int j=1;j<=Math.Min(3,trees.Length-grove.Mature);j++)
        {
            var root=trees[(grove.Next+trees.Length-j)%trees.Length];
            DrawLine(landing,root,Dye(0x9c6e3e,.20f),5);
            DrawLine(landing,root,Dye(0xe5b761,.22f),2.4f);
        }
        if(grove.Mature>0)ResourceLink(f,grove.Edge);
        foreach(int n in grove.BackToFront)
        {
            var p=trees[n];
            int slot=(n-grove.Next+trees.Length)%trees.Length;
            int seed=Hash((int)(f.Center.X+f.Center.Y*17)+n*683);
            if(slot>=grove.Mature+grove.Young)
            {
                Oval(p.X,p.Y,6.6f,3,Dye(0xb48747,.55f));
                Stump(p.X,p.Y,3.1f+(seed%3)*.4f);
                L(p.X+4,p.Y+2,p.X+8,p.Y+1,Dye(0xe6c37d),1.2f);
                R(p.X-5,p.Y+2,2,1,Dye(0xfcda85));
                continue;
            }
            bool young=slot>=grove.Mature;
            float height=young?10+seed%6:21+seed%12;
            float wind=_quiet?0:MathF.Sin(_time*1.4f+seed%71)*height*.022f;
            DrawWoodTree(p,height,wind,young,seed);
        }
    }

    private void DrawWoodTree(Vector2 p,float h,float wind,bool young,int hsh)
    {
        Color shadow=Dye(0x233928,.39f);
        Color dark=Dye(young?0x32623au:0x1e4939u),mid=Dye(young?0x70aa40u:0x35834bu),
            sun=Dye(young?0xbddb55u:0x83bc4du);
        if(_earth!.Day is >=195 and <310 && (hsh&3)!=0 && !young)
        {
            dark=Dye(0x764a2c);mid=Dye(0xc67428);sun=Dye(0xffc543);
        }
        float x=p.X,y=p.Y;
        Oval(x+1.7f,y+.6f,h*.37f,h*.105f,shadow);
        L(x,y,x+wind,y-h*.74f,Dye(0x5c3c2c),young?1.8f:3.5f);
        if(!young)L(x-1,y-.5f,x-1+wind,y-h*.56f,Dye(0xd4964b),1.1f);
        if((hsh&3)==0 || young)
        {
            // Three shadowed whorls and a sunlit leading side.
            for(int i=0;i<3;i++)
            {
                float v=y-h*(.21f+i*.18f),w=h*(.33f-i*.063f),a=x+wind*(i+1)/3;
                float top=v-h*.435f;
                BatchPolygon([new(a-w,v),new(a,top),new(a+w,v),new(a,v+h*.055f)],dark);
                BatchPolygon([new(a-w*.92f,v-1),new(a,top),new(a+w*.46f,v-1.6f)],mid);
                BatchPolygon([new(a-w*.85f,v-1),new(a,top),new(a-w*.22f,v-2)],sun);
            }
        }
        else
        {
            float a=x+wind,b=y-h*.59f,w=h*.34f;
            Oval(a,b,w,w,dark);
            Oval(a+w*.6f,b+w*.22f,w*.61f,w*.68f,dark);
            Oval(a-w*.48f,b+w*.08f,w*.72f,w*.72f,mid);
            Oval(a+w*.19f,b-w*.26f,w*.75f,w*.78f,mid);
            Oval(a-w*.32f,b-w*.54f,w*.69f,w*.53f,sun);
            Oval(a-w*.79f,b-w*.06f,w*.36f,w*.25f,sun);
            R(a-3,b-w,3,1.4f,sun.Lightened(.35f));
            R(a+3,b-1,2,1.4f,sun);
        }
    }
}
