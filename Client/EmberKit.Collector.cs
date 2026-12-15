using Godot;
using System;
using System.Collections.Generic;

internal sealed partial class OrbitalModels
{
    private static readonly Dictionary<(string,int,int),ArrayMesh> EmberCollectors=[];
    internal static ArrayMesh CollectorMesh(string key,int level,int family)
    {
        var id=(key,level,family);
        if(EmberCollectors.TryGetValue(id,out var original))return original;
        // Add the service attachments to the same draw call as the baked
        // collector. Its two UV channels and indexed triangles stay untouched.
        var g=new Geometry(level);
        g.CollectorFittings(family);
        var result=g.AttachCollector(SpaceArt.Get(key,level));
        EmberCollectors.Add(id,result);return result;
    }

    private sealed partial class Geometry
    {
        internal ArrayMesh AttachCollector(ArrayMesh original)
        {
            using var source=original.SurfaceGetArrays(0);
            var points=source[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var normals=source[(int)Mesh.ArrayType.Normal].AsVector3Array();
            var colors=source[(int)Mesh.ArrayType.Color].AsColorArray();
            var indices=source[(int)Mesh.ArrayType.Index].AsInt32Array();
            var chart=Fine?source[(int)Mesh.ArrayType.TexUV].AsVector2Array():[];
            var baked=source[(int)Mesh.ArrayType.TexUV2].AsVector2Array();
            int origin=points.Length,n=origin+_positions.Count;
            int first=indices.Length;
            Array.Resize(ref points,n);Array.Resize(ref normals,n);Array.Resize(ref colors,n);
            Array.Resize(ref chart,n);Array.Resize(ref baked,n);Array.Resize(ref indices,first+_indices.Count);
            _positions.CopyTo(points,origin);_normals.CopyTo(normals,origin);_colors.CopyTo(colors,origin);
            for(int i=0;i<_indices.Count;i++)indices[first+i]=origin+_indices[i];
            // Rebuild the attribute list. SurfaceGetArrays also returns
            // renderer-generated tangents for the old vertex count.
            using var output=new Godot.Collections.Array();
            output.Resize((int)Mesh.ArrayType.Max);
            output[(int)Mesh.ArrayType.Vertex]=points;
            output[(int)Mesh.ArrayType.Normal]=normals;
            output[(int)Mesh.ArrayType.Color]=colors;
            output[(int)Mesh.ArrayType.Index]=indices;
            if(Fine)output[(int)Mesh.ArrayType.TexUV]=chart;
            output[(int)Mesh.ArrayType.TexUV2]=baked;
            var mesh=new ArrayMesh();mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,output);
            return mesh;
        }

        internal void CollectorFittings(int family)
        {
            var paint=WorksPaint(family);
            foreach(int sign in new[]{-1,1})
            {
                var point=new Vector3(0,sign*.57f,.076f);
                switch(family)
                {
                    case 0:
                        // Outboard trusses with slung coolant canisters.
                        var rack=new Vector3(.47f*sign,.69f*sign,.145f);
                        Beam(point,rack,.061f,paint);
                        Beam(new(.897f*sign,.49f*sign,.071f),rack,.037f,Copper);
                        if(Mid)Vessel(-.25f,.25f,.079f,rack,AlongX,paint);
                        break;
                    case 1:
                        // Pole instrument on a long baseline and its return stub.
                        var tip=new Vector3(0,sign*.988f,.174f);
                        Beam(point,tip,.049f,Enamel);
                        Box(tip,new(.32f,.061f,.063f),paint);
                        if(Mid)
                        {
                            Beam(point+Vector3.Right*.061f,tip+Vector3.Right*.127f,.021f,Foil);
                            Drum(.023f,.131f,.041f,.124f,Copper,tip,AlongZ,count:8);
                            Drum(.132f,.14f,.084f,.05f,Ice,tip,AlongZ,count:8);
                        }
                        break;
                    case 2:
                        // Pressure loop and paired fluid lines.
                        var hub=new Vector3(0,sign*.702f,.12f);
                        if(!Mid){Box(hub,new(.35f,.24f,.126f),Teal);break;}
                        Ring(-.06f,.057f,.115f,.181f,Teal,hub,AlongZ,count:16);
                        Ring(.057f,.068f,.129f,.165f,SeaLight,hub,AlongZ,count:16);
                        foreach(int side in new[]{-1,1})
                            Beam(hub+Vector3.Right*(side*.16f),new(side*.41f,sign*.44f,.084f),.036f,Enamel);
                        break;
                    case 3:
                        // Opposing docking forks.
                        for(int end=-1;end<=1;end+=2)
                        {
                            var socket=new Vector3(end*.372f,sign*.784f,.1f);
                            Beam(point,socket,.065f,Enamel);
                            if(Mid)Drum(-.089f,.143f,.076f,.099f,paint,socket,AlongZ,count:8);
                            if(Fine)Ring(.142f,.161f,.049f,.083f,Amber,socket,AlongZ,count:12);
                        }
                        break;
                    case 4:
                        // Folded manipulators on the port and starboard rims.
                        var pedestal=new Vector3(.93f*sign,.33f*sign,.078f);
                        var elbow=pedestal+new Vector3(.133f*sign,.307f*sign,.18f);
                        var hand=elbow+new Vector3(-.261f*sign,.068f*sign,.059f);
                        Beam(pedestal,elbow,.058f,paint);Beam(elbow,hand,.06f,Copper);
                        if(Mid)Drum(-.073f,.062f,.079f,.079f,Alloy,elbow,AlongZ,count:8);
                        if(Fine)Box(hand,new(.096f,.095f,.089f),Ice);
                        break;
                    default:
                        // A tapered bank of secondary radiators.
                        Beam(point,point+Vector3.Up*(.27f*sign),.065f,Foil);
                        for(int j=0;j<(Mid?3:1);j++)
                        {
                            var blade=point+new Vector3(0,sign*(.077f+.088f*j),.031f*j);
                            Box(blade,new(1.34f-j*.293f,.054f,.096f),j==1?Copper:AlloyBlue);
                            if(Fine)Box(blade+Vector3.Back*.057f,new(.8f-j*.24f,.017f,.026f),Aurum);
                        }
                        break;
                }
            }
        }
    }
}
