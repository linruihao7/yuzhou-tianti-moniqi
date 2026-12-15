using Godot;
using System;
using F = StationKit.Form;

// Authored parts use the same local attachments, indexed faces and power
// shader as the articulated tools, occupants and seed-dependent damage.
internal sealed partial class OrbitalModels
{
    internal static ArrayMesh StationMesh(F form,int style,int variant,int marks,int lod)
    {
        if(form==F.Ship)return SpaceFleet.Shuttle(lod,style,variant);
        if(SpaceDock.Station(form,style,variant,marks,lod) is {} module)return module;
        var g = new Geometry(lod);
        g.StationPart(form,style,variant,marks);
        return g.Finish();
    }

    internal static ArrayMesh StationWire(ArrayMesh m)
    {
        Vector3[] v=Faces.GetValue(m,static mesh=>mesh.GetFaces());
        var c=new Color[v.Length];
        for(int j=0;j<v.Length;j+=3)
        {
            c[j]=new(1,0,0); c[j+1]=new(0,1,0); c[j+2]=new(0,0,1);
        }
        using var data=new Godot.Collections.Array();
        data.Resize((int)Mesh.ArrayType.Max);
        data[(int)Mesh.ArrayType.Vertex]=v;
        data[(int)Mesh.ArrayType.Color]=c;
        var wire=new ArrayMesh();
        wire.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,data);
        return wire;
    }

    internal static float StationHit(ArrayMesh m,Vector3 o,Vector3 d)
    {
        float t=float.PositiveInfinity;
        var box=m.GetAabb();
        var delta=box.GetCenter()-o;
        float along=Mathf.Max(0,delta.Dot(d)/d.LengthSquared());
        if((delta-d*along).LengthSquared()>box.Size.LengthSquared()*.25f) return t;
        var v=Faces.GetValue(m,static mesh=>mesh.GetFaces());
        for(int j=0;j<v.Length;j+=3)
        {
            var a=v[j];
            var b=v[j+1]-a;
            var c=v[j+2]-a;
            var h=d.Cross(c);
            float det=b.Dot(h);
            // Godot renders clockwise faces. Reject back-facing hits too.
            if(det>=-1e-13f) continue;
            var s=o-a;
            float u=s.Dot(h)/det;
            if(u<0 || u>1) continue;
            var q=s.Cross(b);
            float w=d.Dot(q)/det;
            if(w<0 || u+w>1) continue;
            float hit=c.Dot(q)/det;
            if(hit>=0 && hit<t) t=hit;
        }
        return t;
    }

    private sealed partial class Geometry
    {
        private static readonly Color Moss = new("48a68d",.48f), Mint = new("b4efad",.24f),
            SlateBlue = new("647ca2",.74f), Ocher = new("d58542"), Scorch = new("342932");
        private static Color WorksPaint(int s) => s switch
        {
            0=>Orange, 1=>new("348eb0"), 2=>new("32ab82"), 3=>Yellow, 4=>new("c5553d"), _=>new("6c85ca")
        };

        internal void StationPart(F form,int style,int variant,int marks)
        {
            var stripe=WorksPaint(style);
            switch(form)
            {
                case F.Keel: Spindle(style,marks); break;
                case F.Hatch: Collar(variant==0?Foil:stripe); break;
                case F.Hull: Section(variant,style,marks); break;
                case F.Rails: Scaffold(variant,style); break;
                case F.Wing: FieldArray(style,marks); break;
                case F.Instrument:
                    if(variant==3)
                        Mount(Vector3.Zero,new Basis(Vector3.Right,Mathf.Pi),1.66f,()=>Telescope(style%3));
                    else Dish(Vector3.Zero,Basis.Identity,3.7f);
                    break;
                case F.Latches:
                    for(int k=0;k<6;k++)
                    {
                        var b=new Basis(Vector3.Up,k*Mathf.Tau/6);
                        Box(b.Z*.296f+b.Y*.009f,new(.077f,.137f,.047f),k%2==0?Foil:stripe,b);
                    }
                    break;
                case F.Breach: Patch(true,variant,marks); break;
                case F.Repair: Patch(false,variant,marks); break;
                case F.Bearing: Stator(variant==1,style); break;
                case F.Rotor: Crown(variant,style); break;
                case F.Yard: Drydock(style); break;
                case F.District: District(style,marks); break;
                default: TransportPart(form,style,variant); break;
            }
        }

        // The datum y=0 is the mating face. The gasket is recessed, with the
        // three interlocking dogs terminating at the outer rim, not beyond it.
        private void Collar(Color band)
        {
            if(!Mid)
            {
                Drum(-.27f,-.07f,.25f,.32f,Alloy,count:8);
                Drum(-.07f,0,.32f,.32f,band,count:8);
                return;
            }
            Drum(-.27f,-.11f,.235f,.3f,Rib);
            Drum(-.18f,-.075f,.31f,.305f,band);
            Drum(-.075f,-.022f,.27f,.26f,Dark);
            Ring(-.085f,0,.235f,.316f,Alloy);
            Ring(-.038f,-.008f,.153f,.205f,Slate);
            Drum(-.023f,-.01f,.151f,.151f,SlateBlue);
            for(int i=0;i<8;i++)
            {
                var a=new Basis(Vector3.Up,i*Mathf.Pi/4);
                Box(a.Z*.321f-a.Y*.058f,new(.073f,.11f,.042f),i%2==0?Foil:Enamel,a);
                if(Fine)
                    Box(a.Z*.264f-a.Y*.0035f,new(.045f,.006f,.023f),i==0?Ice:Dark,a);
            }
            if(Fine)
            {
                Box(new(0,-.006f,0),new(.014f,.01f,.29f),Dark);
                Box(new(0,-.005f,.09f),new(.096f,.009f,.012f),Foil);
            }
        }

        // Local Y points aft-to-fore, from the rear datum to the forward port.
        private void Spindle(int style,int marks)
        {
            var accent=WorksPaint(style);
            Drum(0,.22f,.301f,.46f,Rib);
            Drum(.2f,.88f,.463f,.46f,Enamel,count:10);
            Drum(.85f,1.44f,.241f,.24f,Slate);
            Drum(1.42f,2.4f,.48f,.486f,Enamel,count:12);
            Drum(2.39f,2.61f,.485f,.42f,accent);
            Drum(2.61f,3.11f,.42f,.42f,Ivory);
            Drum(3.1f,3.25f,.42f,.269f,SlateBlue);
            Mount(new(0,3.5f,0),Basis.Identity,1,()=>Collar(Foil));
            for(int i=0;i<6;i++)
            {
                var b=new Basis(Vector3.Up,i*Mathf.Tau/6);
                var r=b.Z*.37f;
                Beam(r+b.Y*.77f,r+b.Y*1.51f,.057f,Alloy);
                if(Mid)
                {
                    Beam(r+b.Y*.88f,Polar((i+1)*Mathf.Tau/6)*.37f+b.Y*1.45f,.032f,accent);
                    Box(b.Z*.414f+b.Y*2.9f,new(.27f,.154f,.064f),Dark,b);
                    Box(b.Z*.452f+b.Y*2.9f,new(.175f,.084f,.022f),i%3==0?Amber:Ice,b);
                    Box(b.Z*.46f+b.Y*.52f,new(.24f,.42f,.035f),i==1?Ocher:Rib,b);
                }
            }
            if(Mid)
            {
                foreach(float y in new[]{.25f,.75f,1.44f,2.38f,2.69f,3.07f})
                {
                    float r=y>2.5f?.435f:.493f;
                    Ring(y-.025f,y+.025f,r-.041f,r,y<1?Copper:Alloy);
                }
            }
            // Single-sided whip, paired compact photovoltaic blankets and rear
            // radiator fins belong to the launch bus, even before expansion.
            var tip=new Vector3(-.82f,2.77f,-1.23f);
            Mast(new(-.23f,2.77f,-.27f),tip,.036f);
            if(Mid)
            {
                Dish(tip,new Basis(Vector3.Right,-1.05f),1.22f);
                Beam(new(-.23f,2.59f,-.27f),tip,.018f,Rib);
            }
            for(int s=-1;s<=1;s+=2)
            {
                Beam(new(.37f*s,2.94f,0),new(1.55f*s,2.94f,0),.063f,Alloy);
                Panel(new(1.07f*s,2.94f,0),1.07f,.62f,Basis.Identity,Solar);
                if(Mid) Beam(new(.58f*s,2.94f,-.3f),new(1.59f*s,2.94f,-.3f),.03f,accent);
            }
            PortSignature(style,marks);
        }

        private void PortSignature(int style,int marks)
        {
            var paint=WorksPaint(style);
            int n=2+marks%2;
            // These six alternatives share only the hardpoints at the aft bus.
            // The entire +X half-plane is reserved for the greenhouse tunnel.
            switch(style)
            {
                case 0:
                    for(int s=-1;s<=1;s+=2)
                    {
                        Beam(new(-.28f,.34f,s*.2f),new(-1.76f,.34f,s*.2f),.068f,Alloy);
                        Beam(new(-.28f,.71f,s*.2f),new(-1.76f,.71f,s*.2f),.068f,Alloy);
                        for(int i=0;i<3;i++)
                        {
                            Box(new(-.68f-i*.414f,.53f,.23f*s),new(.33f,.292f,.33f),i==1?paint:Enamel);
                            if(Mid) Beam(new(-.5f-i*.414f,.34f,.424f*s),new(-.86f-i*.414f,.71f,.424f*s),.034f,Rib);
                        }
                    }
                    break;
                case 1:
                    for(int s=-1;s<=1;s+=2)
                    {
                        Vector3 p=new(-.56f,.5f,s*1.85f);
                        Mast(new(0,.51f,s*.38f),p,.059f);
                        Beam(new(-.3f,.35f,s*.26f),p,.032f,Alloy);
                        var b=new Basis(Vector3.Back,Mathf.Pi/2);
                        Drum(-.21f,.21f,.176f,.26f,Ivory,p,b);
                        Ring(.2f,.45f,.201f,.268f,Slate,p,b);
                        if(Mid) Drum(.203f,.23f,.2f,.2f,Lens,p,b);
                    }
                    break;
                case 2:
                    var axis=new Vector3(-1.14f,.54f,0);
                    Beam(new(-.24f,.54f,0),axis,.187f,Rib);
                    Ring(-.17f,.17f,.61f,.79f,Moss,axis,count:Mid?32:12);
                    for(int i=0;i<8;i++)
                    {
                        var z=Polar(i*Mathf.Pi/4);
                        if((i&1)==0) Beam(axis,axis+z*.73f,.071f,Ivory);
                        Drum(-.24f,.24f,.18f,.18f,i%2==0?Ivory:Moss,axis+z*.71f);
                    }
                    break;
                case 3:
                    for(int s=-1;s<=1;s+=2)
                    {
                        var b=new Basis(Vector3.Right,s*Mathf.Pi/2);
                        var o=new Vector3(-.86f,.5f,0);
                        Beam(new(-.24f,.5f,0),o,.28f,Rib);
                        Drum(0,1.12f,.23f,.213f,Enamel,o,b);
                        Mount(o+b.Y*1.38f,b,1,()=>Collar(paint));
                    }
                    break;
                case 4:
                    for(int s=-1;s<=1;s+=2)
                        for(int i=0;i<n;i++)
                        {
                            var p=new Vector3(-.49f-.48f*i,.47f,.42f*s);
                            Beam(new(-.18f,.54f,0),p,.11f,Slate);
                            var tip=p+new Vector3(-.16f,0,s*(.43f+.15f*i));
                            Beam(p,tip,.072f,paint);
                            Box(tip,new(.216f,.253f,.25f),Enamel);
                            if(Mid)
                                for(int t=-1;t<=1;t+=2)
                                    Beam(tip+Vector3.Right*(t*.095f),tip+new Vector3(.067f*t,0,.41f*s),.039f,Rib);
                        }
                    break;
                case 5:
                    for(int i=0;i<3;i++)
                    {
                        float w=1.39f-.24f*i;
                        float y=.29f+i*.23f;
                        Beam(new(-.25f,y,0),new(-1.83f,y,0),.074f,paint);
                        for(int s=-1;s<=1;s+=2)
                        {
                            var b=new Basis(Vector3.Up,s*.26f);
                            Box(new(-1,y,.5f*w*s),new(.92f,.049f,w),i==1?SlateBlue:Ivory,b);
                            if(Mid)
                                for(int j=1;j<8;j++)
                                    Box(new Vector3(-1,y+.026f,.5f*w*s)+b.Z*((j-4)*w/8),new(.87f,.012f,.027f),Rib,b);
                        }
                    }
                    break;
            }
        }
    }
}
