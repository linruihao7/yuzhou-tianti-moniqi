using Godot;
using System;

internal sealed partial class LakeKit
{
    // The lake is a separate curved water table intersecting the immutable
    // relief. Both surfaces sample exactly the same vertices and diagonal.
    private const int Half=158, CoreHalf=108, WetHalf=83;
    private const float Spacing=.30f;
    private static readonly Vector2[][] Roads=
    [
        [Town,new(-19,-3.4f),new(-17.3f,-1.4f),new(-15.5f,1.6f),new(-14.4f,4.3f),OldPort],
        [Town,new(-16,-10.7f),new(-11.7f,-14.5f),new(-6,-16.2f),new(1,-16.7f),
            new(8,-15.5f),new(14,-12.2f),new(17.2f,-9.8f),Farm],
        [Farm,new(20.1f,-4),new(20.7f,-.7f),new(19.8f,3.1f),new(16.7f,7.1f),NewPort]
    ];
    private static readonly Vector2[] Pads=[OldPort,NewPort,Town,Farm,Glacier];
    private static readonly float[] PadWidths=[2.28f,2.74f,3.98f,3.93f,2.79f];
    private static readonly float[] PadDepths=[1.48f,1.65f,2.3f,2.72f,2.08f];
    private static readonly float[] PadLevels=[2.86f,2.87f,3.65f,3.46f,5.43f];
    private static readonly float[] RoadLengths=MeasureRoads();
    private static float[] MeasureRoads()
    {
        var result=new float[Roads.Length];
        for(int r=0;r<Roads.Length;r++)
            for(int j=1;j<Roads[r].Length;j++)result[r]+=Roads[r][j-1].DistanceTo(Roads[r][j]);
        return result;
    }
    private static float Hash(int x,int y)
    {
        uint h=unchecked((uint)x*0x9E3779B1u+(uint)y*0x85EBCA77u+0x67981017u);
        h=unchecked((h^(h>>15))*0x7FEB352Du);
        return ((h^(h>>16))&0xffffff)*(1f/0xffffff);
    }
    private static float Soil(float x,float z)
    {
        int a=(int)MathF.Floor(x),b=(int)MathF.Floor(z);
        float u=x-a,v=z-b;
        u*=u*(3-2*u);v*=v*(3-2*v);
        return Mathf.Lerp(Mathf.Lerp(Hash(a,b),Hash(a+1,b),u),Mathf.Lerp(Hash(a,b+1),Hash(a+1,b+1),u),v);
    }
    private static float Curve(float x,float z)=>MathF.Sqrt(MathF.Max(.1f,Radius*Radius-x*x-z*z));
    private static float Height(float x,float z)
    {
        float square=x*x+z*z,dist=MathF.Sqrt(square),floor=Curve(x,z);
        if(dist>=97)return floor-1.2f;
        float block=Soil(x*.17f,z*.17f);
        float pebble=Soil(x*.73f,z*.73f);
        float u=(x+.16f*z+1.46f*MathF.Sin(.43f*z)+1.6f*(block-.5f))/18.21f;
        float v=(z-.73f*MathF.Sin(.47f*x)-.58f*MathF.Cos(.73f*x)+.81f*(pebble-.5f))/11.73f;
        float rim=u*u+v*v;
        float bed=.25f+2.61f*MathF.Min(rim,1.37f)+.52f*(block-.5f)+.15f*(pebble-.5f);
        // Submerged road between the village and the original wharf.
        float inlet=Mathf.SmoothStep(0,1,1-MathF.Abs(x+16)*.32f)*
            Mathf.SmoothStep(0,1,1-MathF.Abs(z-.7f)*.22f);
        bed=Mathf.Lerp(bed,.91f+.11f*block,inlet);
        float high=Mathf.SmoothStep(20,52,dist);
        if(high>0)
        {
            float warp=6.4f*Soil(.093f*x+17.4f,.081f*z)-2.7f;
            float sx=x+.3f*z+warp,sz=z+warp*.67f;
            float r1=1-MathF.Abs(2*Soil(.061f*sx,.055f*sz)-1);
            float r2=1-MathF.Abs(2*Soil(.136f*sx,.142f*sz)-1);
            float r3=1-MathF.Abs(2*Soil(.33f*sx,.25f*sz)-1);
            float jagged=1-MathF.Abs(2*Soil(1.11f*x,.93f*z)-1);
            float alpine=(.11f+.59f*r1*r1+.19f*r2+.08f*r3+.03f*jagged)*
                (19+16*Soil(x*.055f+2.4f,z*.032f));
            float pass=1-.81f*Mathf.SmoothStep(13,34,z);
            // Leave a view through the southern saddle and the northern pass.
            pass*=.45f+.55f*Mathf.SmoothStep(1,16,MathF.Abs(x-4+.11f*z));
            bed+=high*alpine*pass;
        }
        float y=floor+Mathf.Lerp(bed,-1.2f,Mathf.SmoothStep(71,97,dist));
        if(dist<43)
        {
            for(int i=0;i<Pads.Length;i++)
            {
                float dx=MathF.Abs(x-Pads[i].X)-PadWidths[i],dz=MathF.Abs(z-Pads[i].Y)-PadDepths[i];
                float edge=MathF.Max(dx,dz);
                if(edge<1.91f)y=Mathf.Lerp(Radius+PadLevels[i],y,Mathf.SmoothStep(0,1.91f,edge));
            }
        }
        return y;
    }
    private static Vector3 Seat(Vector2 p)=>new(p.X,Height(p.X,p.Y),p.Y);
    private static float AxisCoord(int i)
    {
        int n=Math.Abs(i)-CoreHalf;
        return n<=0?Spacing*i:MathF.CopySign(CoreHalf*Spacing+n*(Spacing+.021f*n),i);
    }
    private static ArrayMesh Relief(bool wet)
    {
        int half=wet?WetHalf:Half,side=half*2+1;
        var v=new Vector3[side*side];
        var n=new Vector3[v.Length];
        var uv=new Vector2[v.Length];
        var faces=new int[(side-1)*(side-1)*6];
        for(int j=0;j<side;j++)for(int i=0;i<side;i++)
        {
            float x=AxisCoord(i-half),z=AxisCoord(j-half);
            int k=j*side+i;
            float baseY=Curve(x,z),relief=Height(x,z);
            v[k]=new(x,wet?baseY:relief,z);
            uv[k]=new(relief-baseY,0);
        }
        int q=0;
        for(int j=0;j<side;j++)for(int i=0;i<side;i++)
        {
            int k=j*side+i;
            var left=v[i>0?k-1:k];var right=v[i+1<side?k+1:k];
            var top=v[j>0?k-side:k];var bottom=v[j+1<side?k+side:k];
            n[k]=(bottom-top).Cross(right-left).Normalized();
            if(!wet)
            {
                float cavity=(left.Y+right.Y+top.Y+bottom.Y)*.25f-v[k].Y;
                uv[k].Y=Math.Clamp(cavity,-.44f,.79f);
            }
            if(i+1==side||j+1==side)continue;
            faces[q++]=k;faces[q++]=k+1;faces[q++]=k+side;
            faces[q++]=k+side;faces[q++]=k+1;faces[q++]=k+1+side;
        }
        using var arrays=new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex]=v;
        arrays[(int)Mesh.ArrayType.Normal]=n;
        arrays[(int)Mesh.ArrayType.TexUV]=uv;
        arrays[(int)Mesh.ArrayType.Index]=faces;
        var mesh=new ArrayMesh{ResourceName=wet?"BasinWater":"NorthernRidges"};
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);
        return mesh;
    }

    // Render and wheel positions use the same piecewise linear road, down to
    // the vertical profile of each short section.
    internal static int Steps(int road)=>(int)MathF.Ceiling(RoadLengths[road]/.229f);
    internal static Vector3 RoadPoint(int road,int step)
    {
        var path=Roads[road];
        float length=RoadLengths[road]*step/Steps(road);
        for(int i=1;i<path.Length;i++)
        {
            var a=path[i-1];var b=path[i];
            float section=a.DistanceTo(b);
            if(length<=section||i==path.Length-1)
            {
                var p=a.Lerp(b,Math.Clamp(length/section,0,1));
                var point=Seat(p);
                // The new road is a raised causeway. Only the low old route can flood.
                if(road>0)point.Y=MathF.Max(point.Y,Curve(p.X,p.Y)+3.21f);
                return point+Vector3.Up*.127f;
            }
            length-=section;
        }
        return Seat(path[^1]);
    }
    private float WaterLevel=>Region.Lake?.93f+.021f*Region.Shore:0;
}

