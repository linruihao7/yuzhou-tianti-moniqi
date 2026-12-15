using System;
using System.Collections.Generic;
using Godot;

public partial class VistaLand
{
    internal static Vector2 SupplyLanding(int kind)=>kind==0?new(-47,5):new(-59,16);

    // Contacts are in the site's local frame. A missing contact means that a
    // working yard needs to use its own nursery or well instead of a remote link.
    internal readonly record struct Habitat(Vector2? Forest,Vector2? Stream,int Fringe,int Clear,int RoadDistance,ushort TreeId);
    private sealed partial class Painter
    {
        private readonly bool[] _freshwater=new bool[W*H];
        private readonly List<Vector2> _roots=[Vector2.Zero];
        private static readonly Vector2[] Directions=BuildFan();
        private static Vector2[] BuildFan()
        {
            var result=new Vector2[21];
            for(int i=0;i<result.Length;i++)
                result[i]=Vector2.FromAngle(MathF.PI+(i%2==0?1:-1)*((i+1)/2)*.181f);
            return result;
        }

        private Habitat ReadHabitat(Vector2 center,float scale,byte[] relief,bool[] roads)
        {
            // Sample beyond the cleared footprint. A stand of trees inside the
            // footprint would disappear during construction and is not a timber source.
            Vector2? forest=null,stream=null;
            int fringe=0,clear=0,near=9;
            ushort treeId=0;
            int cell=Cell(center);
            for(int j=-8;j<=8;j++)
            for(int i=-8;i<=8;i++)
            {
                int slot=cell+j*Cols+i;
                if((uint)slot>=Cells)continue;
                if(roads[slot])near=Math.Min(near,Math.Max(Math.Abs(i),Math.Abs(j)));
                float r=i*i*.64f+j*j;
                if(r<15 || r>64)continue;
                var p=Grid(slot);
                int n=U(p.Y)*W+U(p.X);
                if(relief[n]!=0)continue;
                if(_grove[n]!=0)fringe++;else clear++;
            }
            int Index(Vector2 p)=>(int)(p.Y/Unit)*W+(int)(p.X/Unit);
            foreach(var dir in Directions)
            {
                if(forest==null && dir.X<-.35f)
                {
                    var start=center+SupplyLanding(0)*scale;
                    for(int d=4;d<=90;d+=3)
                    {
                        var at=start+dir*(scale*d);
                        int n=Index(at);
                        if(relief[n]!=0 || roads[Cell(at)])break;
                        if(_grove[n]==0)continue;
                        var trunk=_roots[_grove[n]];
                        var local=(trunk-center)/scale;
                        if(local.X> -88||local.X< -138 || Math.Abs(local.Y)>63)continue;
                        bool accessible=true;
                        for(int j=1;j<=20;j++)
                        {
                            var p=start.Lerp(trunk,j*.05f);
                            if(relief[Index(p)]!=0 || roads[Cell(p)]){accessible=false;break;}
                        }
                        if(!accessible)continue;
                        forest=local;treeId=_grove[n];break;
                    }
                }
                if(stream==null && dir.Y>-.36f)
                {
                    var start=center+SupplyLanding(1)*scale;
                    for(int d=1;d<=82;d++)
                    {
                        var at=start+dir*(scale*d);
                        var local=(at-center)/scale;
                        if(local.Y>86||local.X< -139||roads[Cell(at)])break;
                        byte tile=relief[Index(at)];
                        if(tile==0)continue;
                        if(tile==Survey.Freshwater && d>=12)
                        {
                            // Immerse the intake beyond the foamy edge. The entire
                            // submerged section must be inland water, including at a delta.
                            for(int j=1;j<=7;j++)
                            {
                                var water=at+dir*j;
                                int ix=Index(water);
                                if(relief[ix]!=Survey.Freshwater || roads[Cell(water)])break;
                                if(j>=3 && Bed[4*ix+3]>=5)
                                    stream=(water-center)/scale;
                            }
                        }
                        break;
                    }
                }
                if(forest!=null && stream!=null)break;
            }
            return new(forest,stream,fringe,clear,near,treeId);
        }

        private static bool LinkClips(Plot src,Vector2 local,Plot other)
        {
            for(int n=4;n<=10;n++)
            {
                var d=(src.Center+local*(src.Size*n*.1f)-other.Center).Abs();
                if(d.X<other.Size*72+6 && d.Y<other.Size*43+6)return true;
            }
            return false;
        }

        private static float SiteCost(int kind,Plot p,int distance)
        {
            var h=p.Habitat;
            int missing=77-p.Fertile;
            return kind switch
            {
                0=> (h.Forest!=null?-144:0)-Math.Min(64,h.Fringe)*1.15f+p.Trees*.23f,
                1=> (h.Stream!=null?-182:0)+p.Trees*1.1f+missing*1.75f,
                2 when p.Adit is {} mouth=>-288+Math.Abs(mouth.X+33)*2+Math.Abs(mouth.Y+58)*.72f,
                2=>p.Trees*.6f,
                3=> Math.Abs(h.Fringe-26)*1.5f+h.RoadDistance*6+missing*.52f,
                4=> h.RoadDistance*15+distance*.13f+p.Trees*.74f,
                5=> p.Trees*1.85f-h.Clear*.47f+missing*.4f,
                6=> distance*.48f+h.RoadDistance*7+missing*.55f-Math.Min(h.Fringe,20),
                7=> p.Trees*.67f-Math.Min(h.Fringe,32)*1.2f-h.RoadDistance*6,
                _=> p.Trees*1.5f-h.Clear*.33f+(1-p.Size)*170+h.RoadDistance*4
            };
        }
    }
}
