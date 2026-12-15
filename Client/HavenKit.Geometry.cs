using Godot;
using System;
using HF=HavenKit.Form;

internal sealed partial class OrbitalModels
{
    internal static ArrayMesh HavenMesh(HF id,int lod,int style,int variant)
    {
        if(SpaceFleet.Civil(id,lod,style,variant) is {} vessel)return vessel;
        // Keep the exact axes used by the window camera, cargo sockets and physics.
        // Repeated geometry is cached per rig; all scene instances share the meshes.
        if(id==HF.Signature)return SpaceArt.Get($"CSignature_{style}",lod);
        if(id==HF.Street)return SpaceArt.Get($"CStreet_3_{variant}",lod);
        if(id is HF.Frame or HF.Stator or HF.Sector or HF.Greenhouse)
            return SpaceArt.Get($"C{id}_{(style==2?2:3)}_{variant}",lod);
        var geometry=new Geometry(lod);
        geometry.HavenPart(id,style,variant);
        return geometry.Finish();
    }
    private sealed partial class Geometry
    {
        private static readonly Color Pearl=new("eeeadd"),Ink=new("202d42"),Aurum=new("ffd791",.24f),
            OceanGlass=new("108596",.48f),Celadon=new("58b798",.48f),SeaLight=new("75f7bc",.24f),
            AlloyBlue=new("788ea7",.77f),FireClay=new("aa5034"),SunGlass=new("efab43",.44f);
        internal void HavenPart(HF form,int style,int variant)
        {
            var band=WorksPaint(style);
            switch(form)
            {
                case HF.Original: LegacySpine(style,variant);break;
                case HF.Stator:
                    float span=variant==0?2.39f:6.53f;
                    Drum(-1.21f,span,.84f,.84f,Alloy,count:Sides);
                    Drum(-1.05f,1.04f,1.28f,1.28f,Slate,count:Sides);
                    for(int i=-1;i<=1;i+=2)
                    {
                        Drum(i*1.03f-.11f,i*1.03f+.11f,1.52f,1.52f,band,count:Sides);
                        Drum(i*1.31f-.15f,i*1.31f+.15f,1.03f,1.03f,Pearl,count:Sides);
                    }
                    for(int i=0;i<8;i++)
                    {
                        var b=new Basis(Vector3.Up,i*Mathf.Pi/4);
                        Beam(b.Z*.88f+b.Y*1.24f,b.Z*.88f+b.Y*span,.12f,i%2==0?Copper:Enamel);
                    }
                    break;
                case HF.Frame: HabitatWheel(variant,band);break;
                case HF.Sector: HabitatShell(band,variant,false);break;
                case HF.Greenhouse: HabitatShell(band,variant,true);break;
                case HF.Street: DistrictTowers(band,variant);break;
                case HF.Signature: Outrigger(style);break;
                case HF.Gallery: Promenade(band,variant);break;
                case HF.Scar:
                    for(int i=-1;i<=1;i++)
                    {
                        var p=new Vector3(i*.19f,-.27f,1.12f);
                        Box(p,new(.16f,1.27f,.12f),variant==0?Alloy:Scorch,new Basis(Vector3.Back,-.4f));
                        if(variant==1)Box(p+Vector3.Back*.08f,new(.09f,.17f,.06f),Red);
                    }
                    break;
                case HF.Pier: PassengerPier(band);break;
                case HF.Light:
                    for(int s=-1;s<=1;s+=2)
                    {
                        var p=new Vector3(s*2.55f,-.44f,1.67f);
                        Box(p,new(.29f,.35f,.42f),Dark);
                        Box(p+Vector3.Back*.22f,new(.18f,.24f,.066f),variant==0?SeaLight:variant==1?Amber:Red);
                        Box(p+Vector3.Up*.19f,new(.21f,.08f,.36f),variant==0?OceanGlass:variant==1?Amber:Red);
                    }
                    break;
                case HF.Crane:
                    Drum(-.22f,.18f,.31f,.26f,Slate);
                    for(int s=-1;s<=1;s+=2)
                    {
                        Beam(new(.18f*s,.1f,0),new(.18f*s,.38f,-1.24f),.17f,band);
                        Beam(new(.18f*s,.38f,-1.24f),new(.18f*s,-.27f,-2.14f),.122f,Alloy);
                    }
                    Drum(-.31f,.31f,.19f,.19f,Foil,new(0,.38f,-1.24f),AlongX);
                    Box(new(0,-.27f,-2.14f),new(.58f,.29f,.4f),Frost);
                    break;
                default:HavenOutpost(form,style,variant);break;
            }
        }

        // The retained generation uses the original station's actual keel,
        // pressure vessels, science instruments, greenhouse and wing patterns.
        private void LegacySpine(int style,int marks)
        {
            var band=WorksPaint(style);
            var up=HavenKit.GalleryAxes;
            Mount(new(0,7.18f,0),up,1.29f,()=>
            {
                Mount(new(0,0,-1.92f),AlongZ,1,()=>Spindle(style,marks));
                for(int i=1;i<=6;i++)
                {
                    Vector3 at=i switch
                    {
                        1=>new(-.73f,0,0),2=>new(.73f,0,0),3=>new(0,.73f,0),
                        4=>new(0,-.73f,0),5=>new(0,0,-1.92f),_=>new(.73f,0,-1.4f)
                    };
                    var b=i switch
                    {
                        1=>AlongX.Transposed(),2 or 6=>AlongX,4=>new Basis(Vector3.Right,Mathf.Pi),
                        5=>AlongZ.Transposed(),_=>Basis.Identity
                    };
                    Mount(at,b,1,()=>Section(i,style,marks));
                    if(i<=2)Mount(at+b.Y*1.8f,new Basis(Vector3.Right,.32f)*new Basis(Vector3.Up,i==1?Mathf.Pi:0),
                        1,()=>FieldArray(style,marks));
                    if(i is 3 or 4)Mount(at+b.Y*(i==3?1.48f:1.05f),b,1,
                        ()=>StationPart(StationKit.Form.Instrument,style,i,marks));
                }
            });
            Drum(9.18f,11.36f,.49f,.62f,Copper);
            Drum(10.85f,11.48f,1.73f,1.66f,Pearl,count:Sides);
            Ring(11.14f,11.36f,1.59f,1.79f,Ink,count:Sides);
            Ring(11.22f,11.29f,1.76f,1.8f,Ice,count:Sides);
            Drum(2.19f,2.76f,.84f,.39f,AlloyBlue);
            Box(new(0,10.37f,2.31f),new(5.3f,.36f,1.63f),Titanium);
            Lattice(new(0,10.1f,0),new(0,10.1f,2.77f),.55f,.61f,4,band);
            for(int s=-1;s<=1;s+=2)
            {
                Beam(new(0,9.64f,0),new(s*2.47f,10.27f,2.84f),.11f,Alloy);
                Box(new(0,10.25f,2.32f+.64f*s),new(5.3f,.11f,.21f),band);
            }
        }
        private void PassengerPier(Color band)
        {
            var root=new Vector3(0,-1.62f,-8.05f);
            Lattice(root,new(0,-.91f,-1.33f),.71f,.92f,7,band);
            Drum(-8.23f,-1.79f,.41f,.39f,Enamel,new(0,-.99f,0),AlongZ);
            Box(new(0,-.98f,-.22f),new(5.52f,.66f,3.99f),Rib);
            Box(new(0,-.64f,-.15f),new(5.18f,.114f,3.48f),Ink);
            for(int s=-1;s<=1;s+=2)
            {
                Lattice(new(2.53f*s,-1.27f,-2.18f),new(2.53f*s,-1.27f,1.65f),.48f,.36f,4,Enamel);
                Box(new(1.76f*s,-.551f,-.14f),new(.117f,.089f,3.52f),band);
                for(int i=-2;i<=2;i++)
                    Box(new(1.39f*s,-.546f,i*.68f),new(.096f,.091f,.33f),Ice);
            }
            Drum(-.65f,-.27f,.92f,.61f,Alloy,count:Sides);
            Mount(Vector3.Zero,Basis.Identity,1.96f,()=>Collar(Foil));
            if(Mid)for(int i=0;i<12;i++)
            {
                var b=new Basis(Vector3.Up,i*Mathf.Pi/6);
                Box(b.Z*.97f-b.Y*.49f,new(.26f,.12f,.15f),i%2==0?Ivory:Foil,b);
            }
        }
        private void HabitatWheel(int index,Color band)
        {
            int n=HavenKit.Sectors(index);
            float r=HavenKit.RingRadius(index);
            Ring(-.82f,.82f,1.31f,1.88f,AlloyBlue,count:Mid?56:24);
            Ring(-.47f,.47f,1.79f,2.02f,Pearl,count:Mid?56:24);
            for(int sign=-1;sign<=1;sign+=2)
            {
                float h=.59f*sign;
                Ring(h-.091f,h+.091f,r-.38f,r+.25f,Titanium,count:n*2);
                Ring(h-.081f,h+.081f,1.82f,1.97f,Foil,count:Mid?56:24);
            }
            for(int i=0;i<n;i++)
            {
                var b=new Basis(Vector3.Up,i*Mathf.Tau/n);
                var p=b.Z*r;
                var q=Polar((i+1)*Mathf.Tau/n)*r;
                Beam(p-b.Y*.57f,q+b.Y*.57f,.15f,band);
                Beam(p+b.Y*.57f,q-b.Y*.57f,.11f,Alloy);
                if(i%4!=0)continue;
                Lattice(b.Z*1.83f,p,1.01f,.69f,Mid?8:4,band);
                Beam(b.Z*2.08f+b.X*.63f,p-b.Z*.41f,.18f,Enamel);
                Beam(b.Z*2.08f-b.X*.63f,p-b.Z*.41f,.18f,Alloy);
                if(!Mid)continue;
                for(int k=-1;k<=1;k+=2)
                {
                    var a=b.Z*2+b.Y*.56f*k;
                    var end=p+b.Y*.56f*k;
                    Beam(a,end,.17f,Enamel);
                    for(int j=0;j<6;j++)
                        Box(a.Lerp(end,(j+.5f)/6),new(.24f,.094f,.33f),j%2==1?Rib:Azure,b);
                }
            }
        }
        // Chamfered pressure boxes. Facets join across both short ends so
        // even the open arcs and removed segments show a solid pressure wall.
        private void Shell(float width,float height,float depth,Color wall,Color edges)
        {
            float h=height*.5f,d=depth*.5f,w=width*.5f;
            Vector3[] ring=[new(0,h,d*.66f),new(0,h*.72f,d),new(0,-h*.72f,d),new(0,-h,d*.66f),
                new(0,-h,-d*.66f),new(0,-h*.72f,-d),new(0,h*.72f,-d),new(0,h,-d*.66f)];
            var x=Vector3.Right*w;
            for(int i=0;i<8;i++)
            {
                var a=ring[i];var b=ring[(i+1)%8];
                Face(a-x,a+x,b+x,b-x,(b-a).Cross(Vector3.Right).Normalized(),i%2==0?edges:wall);
            }
            foreach(int side in new[]{-1,1})
            {
                var n=Vector3.Right*side;
                for(int j=0;j<3;j++)
                    Face(x*side+ring[0],x*side+ring[j*2+1],x*side+ring[j*2+2],x*side+ring[j*2+3],n,Titanium);
            }
        }
        private void HabitatShell(Color band,int variation,bool glass)
        {
            Shell(4.41f,2.88f,2.14f,glass?Celadon:variation==2?AlloyBlue:Pearl,glass?Moss:Rib);
            for(int side=-1;side<=1;side+=2)
            {
                Box(new(0,0,1.088f*side),new(4.37f,1.21f,.072f),glass?OceanGlass:Ink);
                Box(new(0,-.73f,1.09f*side),new(4.37f,.18f,.082f),band);
                for(int i=-3;i<=3;i++)
                {
                    var find=new Vector3(i*.57f,.15f,1.131f*side);
                    var lamp=(i+variation)%3==0?Ice:Aurum;
                    Box(find,new(.39f,.361f,.04f),glass?SeaLight:lamp);
                    if(!Mid)continue;
                    Box(find-Vector3.Up*.53f,new(.4f,.16f,.042f),i%2==0?Glass:lamp);
                    Box(find+Vector3.Right*.28f+Vector3.Down*.16f,new(.049f,1.14f,.106f),AlloyBlue);
                    if(Fine)Box(find+Vector3.Back*.026f*side,new(.04f,.37f,.022f),CarbonSteel);
                }
                Box(new(0,side*1.46f,0),new(4.07f,.131f,1.26f),glass?OceanGlass:AlloyBlue);
                for(int i=-3;i<=3;i++)
                    Box(new(i*.54f,side*1.54f,0),new(.41f,.067f,.85f),glass?Mint:i%2==1?Aurum:Glass);
                for(int j=-1;j<=1;j+=2)
                    Box(new(j*2.11f,0,side*1.086f),new(.127f,1.52f,.14f),Enamel);
            }
            for(int side=-1;side<=1;side+=2)
            {
                var p=new Vector3(side*2.14f,0,0);
                Drum(0,.42f,.76f,.66f,CarbonSteel,p,side==1?AlongX:AlongX.Transposed(),8);
                if(Mid)Box(p,new(.128f,3.01f,1.61f),band);
            }
        }
    }
}
