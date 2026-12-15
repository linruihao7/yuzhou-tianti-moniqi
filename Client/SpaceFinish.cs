using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;

// Surface data is bound to the exact archive it was traced from, including
// offsets and vertex order. No material instances per ship or per LOD.
internal static partial class SpaceFinish
{
    private readonly record struct Block(int Count,int Lod,float Size,long Offset,int Length);
    private static readonly Dictionary<(char,int),Block> Blocks=[];
    private static readonly Dictionary<string,byte[]> Digests=[];
    private static readonly Stream Data=Resource("cavity");
    private static readonly long AtlasStart;
    private const int Width=4096;
    private static readonly ImageTexture?[] Sheets=new ImageTexture?[4];
    private static Stream Resource(string name)=>typeof(SpaceFinish).Assembly.GetManifestResourceStream("Surface."+name)
        ??throw new InvalidDataException("Missing surface bake "+name);
    static SpaceFinish()
    {
        using var input=new BinaryReader(Data,System.Text.Encoding.ASCII,true);
        if(input.ReadInt32()!=0x31564143)throw new InvalidDataException("Surface header");
        int sets=input.ReadInt32();
        for(int i=0;i<sets;i++)Digests.Add(input.ReadString(),input.ReadBytes(32));
        int blocks=input.ReadInt32();
        for(int i=0;i<blocks;i++)
        {
            char prefix=(char)input.ReadByte();
            int start=input.ReadInt32(),nv=input.ReadInt32(),lod=input.ReadInt32();
            float size=input.ReadSingle();
            int length=input.ReadInt32();
            if(length<1||nv<=0||size<=0||!float.IsFinite(size))throw new InvalidDataException("Surface index");
            Blocks.Add((prefix,start),new(nv,lod,size,Data.Position,length));
            Data.Position+=length;
        }
        if(input.ReadInt32()!=Width)throw new InvalidDataException("Contact map size");
        AtlasStart=Data.Position;
    }
    internal static void CheckArchive(string set,Stream stream)
    {
        if(!CryptographicOperations.FixedTimeEquals(SHA256.HashData(stream),Digests[set]))
            throw new InvalidDataException("Rebake surface for "+set+" using Tools/BakeSpace.ps1");
        stream.Position=0;
    }
    internal static void Attach(Godot.Collections.Array arrays,string key,int start,int lod,byte[] rgba)
    {
        Block block=Blocks[(key[0],start)];
        if(lod!=block.Lod||block.Count*4!=rgba.Length)throw new InvalidDataException("Surface part "+key);
        Data.Position=block.Offset;
        using var zip=new ZLibStream(Data,CompressionMode.Decompress,true);
        int n=block.Count;
        var shadow=new byte[n];
        zip.ReadExactly(shadow);
        var finish=new Vector2[n];
        float scale=lod==2?(key[0]=='C'?4.85f:4.35f)/block.Size:lod-2;
        bool collector=key is "HCollector" or "HRelay";
        for(int i=0,j=0;i<n;i++,j+=4)
        {
            // Distinguish photovoltaics from windows with the original palette.
            bool solar=rgba[j]==25&&rgba[j+1]==55&&rgba[j+2]==104 ||
                collector&&rgba[j]==19&&rgba[j+1]==59&&rgba[j+2]==89;
            finish[i]=new(shadow[i]/255f+(solar?(collector?4f:2f):0f),scale);
        }
        arrays[(int)Mesh.ArrayType.TexUV2]=finish;
        if(lod==2)
        {
            var encoded=new ushort[2*n];
            zip.ReadExactly(System.Runtime.InteropServices.MemoryMarshal.AsBytes(encoded.AsSpan()));
            var chart=new Vector2[n];
            for(int i=0,j=0;i<n;i++,j+=2)
                chart[i]=new Vector2(encoded[j],encoded[j+1])*(1f/(Width*16));
            arrays[(int)Mesh.ArrayType.TexUV]=chart;
        }
        if(zip.ReadByte()!=-1||Data.Position<block.Offset+block.Length)throw new InvalidDataException(key);
    }
    private static void LoadSheets()
    {
        Data.Position=AtlasStart;
        using(var z=new ZLibStream(Data,CompressionMode.Decompress,true))
        {
            byte[] pixels=new byte[Width*Width];
            z.ReadExactly(pixels);
            if(z.ReadByte()!=-1)throw new InvalidDataException("Contact map");
            using var image=Image.CreateFromData(Width,Width,false,Image.Format.R8,pixels);
            Sheets[0]=ImageTexture.CreateFromImage(image);
        }
        using var stream=Resource("plating");
        using var zip=new ZLibStream(stream,CompressionMode.Decompress);
        int side=1024;
        for(int i=1;i<=3;i++)
        {
            if(i==2)side=512;
            var tile=new byte[side*side*4];
            zip.ReadExactly(tile);
            using var image=Image.CreateFromData(side,side,false,Image.Format.Rgba8,tile);
            if(image.GenerateMipmaps()!=Error.Ok)throw new InvalidDataException("Surface mipmaps");
            Sheets[i]=ImageTexture.CreateFromImage(image);
        }
        if(zip.ReadByte()!=-1)throw new InvalidDataException("Detail maps");
    }
    private static readonly List<WeakReference<ShaderMaterial>> ProofMaterials=[];
    internal static readonly bool Comparing=Array.IndexOf(OS.GetCmdlineUserArgs(),"--finish-pairs")>=0;
    internal static ShaderMaterial Bind(ShaderMaterial paint)
    {
        if(Sheets[0]==null)LoadSheets();
        paint.SetShaderParameter("contact_map",Sheets[0]!);
        paint.SetShaderParameter("panel_map",Sheets[1]!);
        paint.SetShaderParameter("alloy_map",Sheets[2]!);
        paint.SetShaderParameter("cell_map",Sheets[3]!);
        if(Comparing)ProofMaterials.Add(new(paint));
        return paint;
    }
    internal static void ReferenceFrame(bool plain)
    {
        foreach(var weak in ProofMaterials)
            if(weak.TryGetTarget(out var paint)&&GodotObject.IsInstanceValid(paint))
                paint.SetShaderParameter("plain_reference",plain);
    }
}
