using System.Numerics;
using System.Runtime.CompilerServices;
using V = System.Numerics.Vector3;

// Deterministic CPU visibility bake in the part's rest space. Each rigid part has
// its own tree, so moving the radiator or unloading a crate leaves no ghost.
sealed class Occlusion
{
    private readonly record struct Triangle(V A,V AB,V AC,V Centre);
    private readonly record struct Box(V Min,V Max,int First,int End);
    private readonly Triangle[] _faces;
    private readonly List<Box> _nodes=[];
    private readonly Box[] _boxes;
    private readonly float _bias,_range;
    private static readonly IComparer<Triangle>[] Axes=Enumerable.Range(0,3)
        .Select(i=>Comparer<Triangle>.Create((a,b)=>a.Centre[i].CompareTo(b.Centre[i]))).ToArray();
    public Occlusion(V[] vertices,int[] indices,float size)
    {
        _range=.098f*size;
        _bias=.00012f*size;
        _faces=new Triangle[indices.Length/3];
        for(int i=0,j=0;i<_faces.Length;i++,j+=3)
        {
            V a=vertices[indices[j]],b=vertices[indices[j+1]],c=vertices[indices[j+2]];
            _faces[i]=new(a,b-a,c-a,(a+b+c)/3);
        }
        Split(0,_faces.Length);
        _boxes=_nodes.ToArray();
    }
    private int Split(int begin,int end)
    {
        int slot=_nodes.Count;
        _nodes.Add(default);
        V lo=new(float.PositiveInfinity),hi=-lo,min=lo,max=hi;
        for(int i=begin;i<end;i++)
        {
            ref var f=ref _faces[i];
            lo=V.Min(lo,V.Min(f.A,f.A+V.Min(f.AB,f.AC)));
            hi=V.Max(hi,V.Max(f.A,f.A+V.Max(f.AB,f.AC)));
            min=V.Min(min,f.Centre);
            max=V.Max(max,f.Centre);
        }
        // Preorder, stackless: skip to End on miss, First < 0 marks an inner node.
        if(end-begin<=5)_nodes[slot]=new(lo,hi,begin,end);
        else
        {
            V span=max-min;
            int axis=span.X>=span.Y?0:1;
            if(span.Z>span[axis])axis=2;
            Array.Sort(_faces,begin,end-begin,Axes[axis]);
            Split(begin,(begin+end)/2);
            Split((begin+end)/2,end);
            _nodes[slot]=new(lo,hi,-1,_nodes.Count);
        }
        return slot;
    }
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private float Hit(V p,V d)
    {
        V inv=V.One/(d+new V(1e-20f));
        float best=_range;
        for(int i=0;i<_boxes.Length;)
        {
            ref readonly var node=ref _boxes[i++];
            V b=(node.Min-p)*inv,e=(node.Max-p)*inv;
            V l=V.Min(b,e),h=V.Max(b,e);
            if(MathF.Max(MathF.Max(l.X,l.Y),MathF.Max(0,l.Z))>
               MathF.Min(MathF.Min(h.X,h.Y),MathF.Min(best,h.Z)))
            {
                if(node.First<0)i=node.End;
                continue;
            }
            if(node.First<0)continue;
            for(int j=node.First;j<node.End;j++)
            {
                ref readonly var f=ref _faces[j];
                V pp=V.Cross(d,f.AC);
                float det=V.Dot(f.AB,pp);
                if(MathF.Abs(det)<1e-13f)continue;
                V s=p-f.A;
                float u=V.Dot(s,pp)/det;
                if(u<0||u>1)continue;
                V q=V.Cross(s,f.AB);
                float v=V.Dot(d,q)/det;
                if(v<0||u+v>1)continue;
                float t=V.Dot(f.AC,q)/det;
                if(t>_bias*.2f && t<best)best=t;
            }
        }
        float x=best/_range;
        return (1-x)/(1+2*x);
    }
    // Cosine-weighted low discrepancy hemispheres in the local tangent frame.
    public static V[] Directions(int count) => Enumerable.Range(0,count).Select(i=>{
        float t=(i+.5f)/count,r=MathF.Sqrt(t),phi=i*2.39996323f;
        return new V(r*MathF.Cos(phi),r*MathF.Sin(phi),MathF.Sqrt(1-t));
    }).ToArray();
    public byte Sample(V p,V n,V[] directions,float turn=0)
    {
        var a=V.Normalize(V.Cross(MathF.Abs(n.Y)<.92f?V.UnitY:V.UnitX,n));
        var b=V.Cross(n,a);
        var (s,c)=MathF.SinCos(turn);
        V u=a*c+b*s,v=b*c-a*s;
        float sum=0;
        p+=n*_bias;
        foreach(var d in directions)sum+=Hit(p,d.X*u+d.Y*v+d.Z*n);
        return (byte)Math.Clamp((int)(sum*(255f/directions.Length)+.5f),0,255);
    }
}
