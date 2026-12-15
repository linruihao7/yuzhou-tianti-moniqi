using Godot;
using System;
using FF=ForgeKit.Form;

internal sealed partial class ForgeKit
{
    internal enum Form
    {
        Terrain,Foundation,Strut,Brace,Arm,Rotary,Drum,Crate,Tip,Quarry,Pad,Spur,Stock,
        Tower,Cable,Terminal,Climber,Sling,Depot,Furnace,HotRing,Farm,Blade,Pump,Pipe,
        Slip,Gantry,Keel,Bridge,Drives,Payload,Carrier,Load,Hub,Bay,Dock,Rotor
    }
}

internal sealed partial class OrbitalModels
{
    internal static ArrayMesh ForgeMesh(FF form,int lod,int style)
    {
        if(SpaceFleet.Foundry(form,lod,style) is {} vessel)return vessel;
        if(SpaceDock.Industry(form,lod,style) is {} facility)return facility;
        var g=new Geometry(lod);
        g.ForgePart(form,style);
        return g.Finish();
    }
    private sealed partial class Geometry
    {
        private static readonly Color Oxide=new("a34724"), Safety=new("fa782d"),
            Nord=new("137789"), Frost=new("e6ece8"), Titanium=new("8992a4",.75f),
            Cobalt=new("315683",.75f), CarbonSteel=new("333e52",.75f), Laurel=new("89b7a3"),
            Heated=new("ff5528",.2f), Azure=new("56dff0",.2f);
        private static Color Foundry(int style)=> (style%3) switch{0=>Safety,1=>Nord,_=>Yellow};

        // A four-chord space frame. Internal diaphragms and alternating web
        // bars let a viewer see through an empty slip, rack or lift tower.
        private void Lattice(Vector3 a,Vector3 b,float height,float width,int count,Color stripe)
        {
            var unit=(b-a).Normalized();
            var side=unit.Cross(Mathf.Abs(unit.Y)<.86f?Vector3.Up:Vector3.Back).Normalized();
            var vertical=side.Cross(unit);
            float r=Mathf.Min(height,width)*.116f;
            for(int i=0;i<4;i++)
            {
                Vector3 Offset(int j)=>side*((j%4<2?1:-1)*width*.5f)+vertical*(((j+1)%4<2?1:-1)*height*.5f);
                var k=Offset(i);var v=Offset(i+1);
                Beam(a+k,b+k,r,i%2==0?stripe:Alloy);
                for(int j=0;j<count;j++)
                {
                    var s=a.Lerp(b,j/(float)count);
                    var e=a.Lerp(b,(j+1)/(float)count);
                    if(Mid||j==0)Beam(s+k,s+v,r*.71f,Rib);
                    Beam(s+(j%2==0?k:v),e+(j%2==0?v:k),r*.58f,i%2==1?stripe:Enamel);
                }
                Beam(b+k,b+v,r*.76f,Rib);
            }
        }
        private void Vessel(float lo,float hi,float r,Vector3 origin,Basis basis,Color accent)
        {
            Drum(lo,lo+r*.52f,r*.42f,r,Frost,origin,basis);
            Drum(lo+r*.52f,hi-r*.52f,r,r,Enamel,origin,basis);
            Drum(hi-r*.52f,hi,r,r*.42f,Alloy,origin,basis);
            for(int j=1;j<4;j++)
            {
                float h=Mathf.Lerp(lo,hi,j*.25f);
                Drum(h-r*.082f,h+r*.082f,r*1.039f,r*1.039f,j==2?accent:CarbonSteel,origin,basis);
            }
            if(!Mid)return;
            for(int s=-1;s<=1;s+=2)
                Beam(origin+basis.Y*(lo+r*.36f)+basis.Z*(s*r),origin+basis.Y*(hi-r*.36f)+basis.Z*(s*r),.087f*r,Copper);
        }
        private void Hold(Vector3 p,Vector3 size,Color stripe,Basis b)
        {
            Box(p,size*.96f,stripe,b);
            for(int s=-1;s<=1;s+=2)
            {
                Box(p+b.X*(s*size.X*.437f),new(size.X*.082f,size.Y,size.Z),s>0?Frost:CarbonSteel,b);
                if(!Mid)continue;
                Box(p+b.X*(s*size.X*.48f),new(.06f,size.Y*.68f,size.Z*.73f),Rib,b);
                Box(p+b.Z*(s*size.Z*.485f),new(size.X*.36f,size.Y*.49f,.046f),Ivory,b);
                Box(p+b.Z*(s*size.Z*.503f),new(size.X*.19f,size.Y*.29f,.031f),Cobalt,b);
                if(!Fine)continue;
                for(int j=-6;j<=6;j++)
                {
                    if(Math.Abs(j)<3)continue;
                    Box(p+b.X*(size.X*.061f*j)+b.Z*(s*size.Z*.482f),new(size.X*.018f,size.Y*.88f,.039f),stripe,b);
                }
            }
        }
        internal void ForgePart(FF id,int style)
        {
            Color band=Foundry(style);
            switch(id)
            {
                case FF.Terrain: GreySail(ForgeKit.Strata.From(style)); break;
                case FF.Foundation:
                    Drum(0,.17f,.08f,.41f,Dark);Drum(.16f,.34f,.42f,.38f,Foil);
                    Drum(.32f,.55f,.27f,.16f,Alloy);
                    for(int s=0;s<4;s++)
                    {
                        var a=new Basis(Vector3.Up,s*Mathf.Pi*.5f);
                        Box(a.Z*.36f+a.Y*.23f,new(.112f,.12f,.25f),Safety,a);
                    }
                    break;
                case FF.Strut: case FF.Brace: case FF.Arm: case FF.Pipe:
                {
                    float r=id switch{FF.Brace=>.065f,FF.Arm=>.217f,FF.Pipe=>.11f,_=>.157f};
                    Drum(0,1,r*.74f,r*.74f,id==FF.Pipe?Copper:Alloy,count:8);
                    Drum(.05f,.58f,r,r,id==FF.Arm?Safety:Slate,count:8);
                    Drum(.53f,.61f,r*1.12f,r*1.12f,Foil,count:8);
                    if(id==FF.Arm)
                    {
                        Box(new(0,.46f,.22f),new(.27f,.79f,.16f),Enamel);
                        Box(new(0,.26f,-.24f),new(.27f,.53f,.13f),Cobalt);
                        Drum(.87f,.98f,.23f,.23f,CarbonSteel);
                    }
                    break;
                }
                case FF.Rotary:
                    Drum(-.39f,.39f,.4f,.4f,Slate,default,AlongZ);
                    Drum(-.42f,.42f,.32f,.32f,Safety,default,AlongZ);
                    Drum(-.46f,.46f,.19f,.19f,Frost,default,AlongZ);
                    break;
                case FF.Drum:
                    Drum(.2f,.79f,.4f,.52f,Dark);Drum(.57f,.69f,.57f,.59f,Orange);
                    for(int i=0;i<7;i++)
                    {
                        var a=new Basis(Vector3.Up,i*Mathf.Tau/7);
                        Beam(a.Z*.43f,a.Z*.52f+a.Y*.43f,.136f,Foil);
                    }
                    Drum(.66f,1.18f,.36f,.21f,Rib);break;
                case FF.Crate: Hold(Vector3.Zero,new(2.31f,1.25f,1.49f),band,Basis.Identity);break;
                case FF.Tip:
                    Drum(-.31f,.31f,.28f,.28f,Dark,default,AlongZ);
                    Drum(-.32f,.32f,.19f,.19f,Foil,default,AlongZ);
                    Box(Vector3.Down*.24f,new(.86f,.17f,.74f),Nord);break;
                case FF.Quarry: Quarry(band,style);break;
                case FF.Pad: TransferDock(band);break;
                case FF.Spur: Lattice(new(0,0,0),new(0,1,0),.76f,.73f,6,Enamel);break;
                case FF.Stock:
                    Drum(0,1.86f,1.04f,.86f,Oxide,count:10);
                    Drum(1.83f,2.09f,.86f,.74f,Ocher,count:10);
                    break;
                case FF.Tower: LiftHead(false,band);break;
                case FF.Terminal: LiftHead(true,band);break;
                case FF.Cable:
                    for(int k=-1;k<=1;k+=2)
                    {
                        Drum(0,1,.079f,.079f,Copper,new(k*.88f,0,0),count:8);
                        Drum(0,1,.061f,.061f,Alloy,new(k*.88f,0,.17f),count:8);
                        for(int j=1;j<8;j++)
                        {
                            float y=j*.125f;
                            Drum(y-.002f,y+.002f,.151f,.154f,j%2==1?Amber:Alloy,new(k*.88f,0,0),count:8);
                        }
                    }
                    break;
                case FF.Climber: LiftCar(band);break;
                case FF.Sling:
                    Hold(Vector3.Zero,new(1.84f,1.37f,1.15f),Safety,Basis.Identity);break;
                default: OrbitIndustry(id,style);break;
            }
        }
        private void Quarry(Color band,int style)
        {
            Box(Vector3.Zero,new(5.58f,.37f,5.27f),Rib);
            for(int s=-1;s<=1;s+=2)
            {
                Lattice(new(-2.68f,.01f,2.57f*s),new(2.63f,.01f,2.57f*s),.55f,.27f,5,Foil);
                Box(new(-2.54f,.61f,1.39f*s),new(.23f,.89f,1.75f),band);
                Box(new(1.93f,.36f,s*2.48f),new(.78f,.16f,.27f),Amber);
            }
            // An open hopper with a flared lip and a belt reaching the bore.
            var bin=new Vector3(-.83f,.19f,.17f);
            Drum(0,.72f,.51f,.94f,CarbonSteel,bin,count:10);
            Ring(.68f,2.43f,1.08f,1.21f,band,bin,count:10);
            Ring(2.36f,2.62f,1.09f,1.34f,Alloy,bin,count:10);
            for(int s=-1;s<=1;s+=2)
            {
                var p=bin+new Vector3(0,0,1.22f*s);
                Beam(p,p+new Vector3(0,2.59f,0),.18f,Dark);
            }
            var cab=new Vector3(.03f,1,-1.82f);
            Box(cab,new(2.36f,1.42f,1.28f),Frost);
            Box(cab+Vector3.Up*.31f,new(2.39f,.46f,1.29f),Glass);
            Box(cab+Vector3.Up*.71f,new(2.49f,.14f,1.34f),band);
            for(int j=0;j<=style%3;j++)
            {
                var at=new Vector3(-2.13f,.11f,-1.83f+j*.74f);
                Drum(0,2.61f,.22f,.19f,Alloy,at);
                Drum(2.53f,2.72f,.2f,.23f,Amber,at);
            }
            Drum(.17f,1,.84f,.79f,Dark,new(1.54f,0,.72f));
            Drum(.87f,1.21f,.8f,.68f,band,new(1.54f,0,.72f));
            if(Fine)for(int j=0;j<12;j++)
            {
                float x=-2.29f+j*.375f;
                Box(new(x,.207f,2.08f),new(.065f,.055f,.42f),Foil);
            }
        }
        private void TransferDock(Color band)
        {
            Box(default,new(8.88f,.51f,5.84f),Slate);
            for(int s=-1;s<=1;s+=2)
            {
                Lattice(new(-4.42f,0,2.82f*s),new(4.42f,0,2.82f*s),.74f,.34f,8,band);
                Box(new(0,.28f,1.35f*s),new(8.65f,.09f,.37f),Alloy);
                for(int k=-3;k<=3;k++)
                {
                    Box(new(k*1.27f,.35f,2.73f*s),new(.76f,.087f,.16f),k==0?Azure:Ivory);
                    if(Fine)Box(new(k*1.27f,.28f,.81f*s),new(.064f,.08f,.94f),Rib);
                }
                for(int k=-1;k<=1;k+=2)
                {
                    var a=new Vector3(k*3.24f,0,1.13f*s);
                    Drum(.32f,1.89f,.21f,.133f,CarbonSteel,a);
                    Drum(1.84f,2.1f,.21f,.22f,Foil,a);
                }
            }
            Ring(.262f,.34f,1.42f,1.63f,Foil);
        }
        private void LiftHead(bool top,Color band)
        {
            if(!top)
            {
                Box(Vector3.Zero,new(6.4f,.56f,5.6f),Rib);
                Ring(.2f,.78f,1.52f,2.46f,Enamel);
                for(int i=-1;i<=1;i+=2)
                {
                    var b=new Vector3(2.44f*i,0,0);
                    var t=new Vector3(1.51f*i,6.4f,0);
                    Lattice(b,t,.79f,1.17f,5,band);
                    Vessel(.34f,3.74f,.56f,b+Vector3.Back*1.42f,Basis.Identity,Copper);
                    Box(t,new(.83f,.57f,1.36f),band);
                    Beam(t,new(.88f*i,6.4f,0),.21f,Titanium);
                }
                return;
            }
            Ring(-.31f,.79f,1.72f,3.69f,Slate);
            Ring(.36f,.92f,1.64f,3.72f,band);
            for(int i=-1;i<=1;i+=2)
            {
                var t=new Vector3(i*2.63f,0,0);
                Beam(t,new(.88f*i,0,0),.21f,Alloy);
                Vessel(-2.34f,3.28f,.94f,t,Basis.Identity,band);
                Lattice(t,t+Vector3.Back*7,.89f,.82f,5,Foil);
                for(int j=0;j<3;j++)
                {
                    var p=t+Vector3.Back*(6.04f+j*.89f)+Vector3.Right*i*2.51f;
                    Mount(p,Basis.Identity,3,()=>Panel(default,1.75f,.283f,Basis.Identity,Solar));
                }
            }
            Beam(new(-2.64f,0,-2.31f),new(2.64f,0,-2.31f),.45f,CarbonSteel);
        }
        private void LiftCar(Color band)
        {
            Box(new(0,0,-.53f),new(2.4f,2.19f,.79f),Frost);
            Box(new(0,.44f,-.54f),new(2.51f,.47f,.83f),Glass);
            for(int s=-1;s<=1;s+=2)
            {
                var p=Vector3.Right*.88f*s;
                Ring(-1.31f,1.36f,.22f,.34f,band,p);
                for(int j=-1;j<=1;j+=2)
                {
                    Ring(j*1.22f-.14f,j*1.22f+.14f,.21f,.42f,Rib,p);
                    Box(p+new Vector3(0,j*1.01f,.29f),new(.44f,.21f,.18f),Azure);
                }
            }
        }
    }
}

