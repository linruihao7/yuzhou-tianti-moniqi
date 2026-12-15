using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;

// Meshes are shared by the chart, local cameras and the picking/inspection paths.
// The archive contains independent zlib blocks, so a distant body never inflates a
// high detail hull. Display names, identities and simulation are not part of a mesh.
internal static class SpaceArt
{
    private sealed class Entry(int vertices,int triangles,int offset,int bytes)
    {
        internal readonly int Triangles=triangles, Start=offset, Bytes=bytes, Vertices=vertices;
        internal ArrayMesh? Mesh;
    }
    private sealed class Library
    {
        private readonly Dictionary<(string,int),Entry> _index=[];
        private readonly Stream _stream;
        private readonly long _origin;
        internal Library(string set)
        {
            _stream=typeof(SpaceArt).Assembly.GetManifestResourceStream("SpaceArt."+set)
                ??throw new InvalidDataException("Missing embedded Blender set "+set);
            SpaceFinish.CheckArchive(set,_stream);
            using var head=new BinaryReader(_stream,System.Text.Encoding.ASCII,true);
            if(head.ReadInt32()!=0x31545241)throw new InvalidDataException(set);
            int count=head.ReadInt32();
            var shared=new Dictionary<int,Entry>();
            for(int i=0;i<count;i++)
            {
                string name=head.ReadString();
                int nv=head.ReadInt32(),nt=head.ReadInt32(),start=head.ReadInt32(),size=head.ReadInt32();
                if(!shared.TryGetValue(start,out var entry))
                    shared.Add(start,entry=new(nv,nt,start,size));
                _index.Add((name[..^3],name[^1]-'0'),entry);
            }
            _origin=_stream.Position;
        }
        internal ArrayMesh Fetch(string key,int lod)
        {
            if(!_index.TryGetValue((key,lod),out var e))throw new InvalidDataException($"Missing {key} LOD {lod}");
            if(e.Mesh!=null)return e.Mesh;
            _stream.Position=_origin+e.Start;
            using var zip=new ZLibStream(_stream,CompressionMode.Decompress,true);
            var positions=new Vector3[e.Vertices];
            var normals=new Vector3[e.Vertices];
            var rgba=new byte[checked(e.Vertices*4)];
            var colors=new Color[e.Vertices];
            var indices=new int[checked(e.Triangles*3)];
            zip.ReadExactly(MemoryMarshal.AsBytes(positions.AsSpan()));
            zip.ReadExactly(MemoryMarshal.AsBytes(normals.AsSpan()));
            zip.ReadExactly(rgba);
            zip.ReadExactly(MemoryMarshal.AsBytes(indices.AsSpan()));
            if(zip.ReadByte()!=-1||_stream.Position<_origin+e.Start+e.Bytes)throw new InvalidDataException(key);
            for(int i=0,j=0;i<colors.Length;i++,j+=4)
                colors[i]=Color.Color8(rgba[j],rgba[j+1],rgba[j+2],rgba[j+3]);
            using var arrays=new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex]=positions;
            arrays[(int)Mesh.ArrayType.Normal]=normals;
            arrays[(int)Mesh.ArrayType.Color]=colors;
            arrays[(int)Mesh.ArrayType.Index]=indices;
            SpaceFinish.Attach(arrays,key,e.Start,lod,rgba);
            var mesh=new ArrayMesh{ResourceName=key+"_L"+lod};
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);
            return e.Mesh=mesh;
        }
        internal string Validate(string name)
        {
            int[] totals=new int[3];int keys=0;
            foreach(var ((id,lod),entry) in _index)
            {
                if(lod!=2)continue;
                keys++;
                for(int i=0;i<3;i++)
                {
                    var mesh=Fetch(id,i);
                    int n=mesh.SurfaceGetArrayIndexLen(0)/3;
                    if(i>0 && n<=_index[(id,i-1)].Triangles)throw new InvalidDataException("LOD order "+id);
                    if(n!=_index[(id,i)].Triangles||n<4||!mesh.GetAabb().HasVolume()||!ReferenceEquals(mesh,Fetch(id,i)))
                        throw new InvalidDataException($"Invalid geometry {id}/{i}");
                    totals[i]+=n;
                }
            }
            if(keys*3!=_index.Count||totals[0]>=totals[1]||totals[1]>=totals[2])throw new InvalidDataException(name);
            return $"{name} models={keys} lod0={totals[0]} lod1={totals[1]} lod2={totals[2]}";
        }
    }
    private static readonly Dictionary<char,Library> Sets=[];
    private static Library For(char prefix)
    {
        if(!Sets.TryGetValue(prefix,out var lib))
            Sets.Add(prefix,lib=new(prefix switch{'C'=>"habitat",'D'=>"drydock",'F'=>"flotilla",'H'=>"helium",_=>throw new ArgumentException(prefix.ToString())}));
        return lib;
    }
    internal static ArrayMesh Get(string key,int lod)=>For(key[0]).Fetch(key,lod);
    // A sky sphere follows the camera. At full zoom-out its near surface
    // must still lie behind the farthest satellite, even with an offset HUD.
    internal static void Backdrop(Camera3D camera,MeshInstance3D sky,float range,float radius,float far)
    {
        float shell=Mathf.Max(radius,1.08f*range+980);
        camera.Far=Mathf.Max(far,shell+64);
        sky.Scale=Vector3.One*(shell/radius);
    }
    internal static void Verify()
    {
        foreach(char c in "CDFH")GD.Print("SPACE_LIBRARY "+For(c).Validate(c.ToString()));
    }
}
