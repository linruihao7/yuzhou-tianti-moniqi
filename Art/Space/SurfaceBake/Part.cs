using System.IO.Compression;
using System.Runtime.InteropServices;
using V = System.Numerics.Vector3;
using UV = System.Numerics.Vector2;

sealed class Part(string key,int offset,int nv,int nt)
{
    public readonly string Key=key;
    public readonly int Start=offset;
    public readonly int Lod=key[^1]-'0';
    public readonly V[] Points=new V[nv],Normals=new V[nv];
    public readonly int[] Faces=new int[nt*3];
    public readonly byte[] Colour=new byte[4*nv],Dark=new byte[nv];
    public readonly UV[] Coords=key.EndsWith("_L2",StringComparison.Ordinal)?new UV[nv]:[];
    public readonly List<Patch> Patches=[];
    private static readonly V[][] Samples=[Occlusion.Directions(12),Occlusion.Directions(24),Occlusion.Directions(48)];
    public float Size { get; private set; }
    public void Read(Stream file)
    {
        using var z=new ZLibStream(file,CompressionMode.Decompress,true);
        z.ReadExactly(MemoryMarshal.AsBytes(Points.AsSpan()));
        z.ReadExactly(MemoryMarshal.AsBytes(Normals.AsSpan()));
        z.ReadExactly(Colour);
        z.ReadExactly(MemoryMarshal.AsBytes(Faces.AsSpan()));
        if(z.ReadByte()!=-1)throw new InvalidDataException(Key);
        V span=Points.Aggregate(V.Max)-Points.Aggregate(V.Min);
        Size=MathF.Max(span.X,MathF.Max(span.Y,span.Z));
        if(!float.IsFinite(Size)||Size<=0)throw new InvalidDataException(Key);
        if(Lod==2)FindIslands();
    }
    // glTF splits the vertex stream on sharp edges and material boundaries.
    // Only flatten coplanar islands. Smooth surfaces keep their vertex bake;
    // no triangle, vertex or joint needs to be added to the runtime geometry.
    private void FindIslands()
    {
        int[] root=Enumerable.Range(0,Points.Length).ToArray();
        int Root(int a)
        {
            while(root[a]!=a){root[a]=root[root[a]];a=root[a];}
            return a;
        }
        for(int i=0;i<Faces.Length;i+=3)
        {
            int a=Root(Faces[i]);
            root[Root(Faces[i+1])]=a;
            root[Root(Faces[i+2])]=a;
        }
        foreach(var group in Enumerable.Range(0,Faces.Length/3).GroupBy(i=>Root(Faces[i*3])))
        {
            if(Colour[group.Key*4+3]<76)continue;
            var n=Normals[group.Key];
            var t=V.Normalize(V.Cross(MathF.Abs(n.Y)<.85f?V.UnitY:V.UnitX,n));
            var b=V.Cross(n,t);
            var origin=Points[group.Key];
            bool flat=true;
            UV min=new(float.MaxValue),max=-min;
            foreach(var f in group)
            {
                for(int i=3*f;i<3*f+3;i++)
                {
                    int k=Faces[i];
                    if(V.Dot(n,Normals[k])<.99995f||MathF.Abs(V.Dot(n,Points[k]-origin))>Size*1e-5f)
                    {flat=false;break;}
                    UV q=new(V.Dot(Points[k]-origin,t),V.Dot(Points[k]-origin,b));
                    min=UV.Min(min,q);max=UV.Max(max,q);
                }
                if(!flat)break;
            }
            if(!flat)continue;
            UV extent=max-min;
            if(MathF.Min(extent.X,extent.Y)<.009f*Size||extent.X*extent.Y<.00068f*Size*Size)continue;
            Patches.Add(new(this,group.ToArray(),origin+min.X*t+min.Y*b,t,b,n,extent));
        }
    }
    public void Trace(byte[] atlas)
    {
        var tree=new Occlusion(Points,Faces,Size);
        // Start slightly inside each fan rather than exactly on a T-junction.
        V[] inset=new V[Points.Length];
        int[] count=new int[Points.Length];
        for(int i=0;i<Faces.Length;i+=3)
        {
            V centre=(Points[Faces[i]]+Points[Faces[i+1]]+Points[Faces[i+2]])/3;
            for(int j=i;j<i+3;j++){int k=Faces[j];inset[k]+=centre-Points[k];count[k]++;}
        }
        for(int i=0;i<Points.Length;i++)
        {
            if(count[i]==0)throw new InvalidDataException(Key);
            if(Colour[4*i+3]<76)continue;
            V delta=inset[i]/count[i];
            delta-=V.Dot(delta,Normals[i])*Normals[i];
            // Long tanks have rings only at the ends. Sample inside their span:
            // both end rings may disappear entirely into neighbouring couplings.
            float insetLength=delta.Length()/Size;
            float reach=MathF.Min(.23f,.045f+.65f*insetLength);
            V p=Points[i]+delta*MathF.Min(reach,.074f/(insetLength+1e-12f));
            Dark[i]=tree.Sample(p,Normals[i],Samples[Lod]);
        }
        foreach(var patch in Patches)patch.Trace(tree,atlas);
    }
    public byte[] Pack()
    {
        using var ms=new MemoryStream();
        using(var zip=new ZLibStream(ms,CompressionLevel.Optimal,true))
        {
            zip.Write(Dark);
            using var bw=new BinaryWriter(zip);
            foreach(var coord in Coords)
            {
                bw.Write(checked((ushort)MathF.Round(coord.X*16)));
                bw.Write(checked((ushort)MathF.Round(coord.Y*16)));
            }
        }
        return ms.ToArray();
    }
}

sealed class Patch(Part part,int[] tris,V origin,V t,V b,V n,UV extent)
{
    public const int Width=4096;
    private static readonly V[] Rays=Occlusion.Directions(24);
    private int _x,_y,_w,_h;
    public int Rows=>_h+3;
    public int Columns=>_w+3;
    public void SetDensity(float density)
    {
        _w=Math.Max(2,(int)MathF.Ceiling(extent.X*density/part.Size));
        _h=Math.Max(2,(int)MathF.Ceiling(extent.Y*density/part.Size));
    }
    public static float Pack(Part[] parts)
    {
        var all=parts.SelectMany(p=>p.Patches).ToArray();
        for(float scale=1;scale>.01f;scale*=.94f)
        {
            foreach(var p in parts)
            {
                float density=scale*(p.Key[0]=='H'?376:p.Key[0]=='C'?278:212);
                foreach(var patch in p.Patches)patch.SetDensity(density);
            }
            int x=0,y=0,height=0;
            foreach(var patch in all.OrderByDescending(a=>a.Rows))
            {
                if(x+patch.Columns>Width){x=0;y+=height;height=0;}
                patch._x=x+1;patch._y=y+1;
                x+=patch.Columns;
                height=Math.Max(height,patch.Rows);
            }
            if(y+height<=Width)return scale;
        }
        throw new InvalidDataException("AO atlas full");
    }
    public void Trace(Occlusion tree,byte[] atlas)
    {
        // Rasterize the local chart at texel centres with an exact one-pixel
        // bilinear gutter. No atlas mip chain: the shader fades to vertex AO.
        UV unit=new(_w/extent.X,_h/extent.Y);
        UV Local(int k)
        {
            V v=part.Points[k]-origin;
            var q=UV.Clamp(new UV(V.Dot(v,t),V.Dot(v,b))*unit,UV.Zero,new UV(_w,_h));
            part.Coords[k]=q+new UV(_x+.5f,_y+.5f);
            return q;
        }
        int stride=Columns;
        int[] raster=new int[Rows*stride];
        foreach(int tri in tris)
        {
            UV a=Local(part.Faces[3*tri]),c=Local(part.Faces[3*tri+1]),d=Local(part.Faces[3*tri+2]);
            UV e=c-a,f=d-a;
            float det=e.X*f.Y-e.Y*f.X;
            if(MathF.Abs(det)<.000001f)continue;
            UV lo=UV.Min(a,UV.Min(c,d)),hi=UV.Max(a,UV.Max(c,d));
            for(int y=(int)lo.Y;y<=MathF.Ceiling(hi.Y);y++)
            for(int x=(int)lo.X;x<=MathF.Ceiling(hi.X);x++)
            {
                int idx=(y+1)*stride+x+1;
                if(raster[idx]>0)continue;
                UV s=new UV(x,y)-a;
                float u=(s.X*f.Y-s.Y*f.X)/det,v=(s.Y*e.X-s.X*e.Y)/det;
                if(u<-.0001f||v<-.0001f||u+v>1.0001f)continue;
                UV q=UV.Lerp(new UV(x,y),(a+c+d)/3,.002f)/unit;
                float turn=((x*37+y*113)&255)*.02454369f;
                raster[idx]=1+tree.Sample(origin+t*q.X+b*q.Y,n,Rays,turn);
            }
        }
        for(int y=0;y<Rows;y++)
        for(int x=0;x<Columns;x++)
        {
            int sample=raster[y*stride+x],sum=0,count=0;
            for(int r=Math.Max(y-1,0);r<=Math.Min(y+1,Rows-1);r++)
            for(int c=Math.Max(x-1,0);c<=Math.Min(x+1,Columns-1);c++)
            {
                int k=raster[r*stride+c];
                if(k>0){sum+=k;count++;}
            }
            if(count==0)continue;
            int value=sample==0?sum/count:(sum+sample*8)/(count+8);
            atlas[(_y+y-1)*Width+_x+x-1]=(byte)(value-1);
        }
    }
}
