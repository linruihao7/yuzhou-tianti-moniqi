using Godot;
using System;
using FF=ForgeKit.Form;

internal sealed partial class OrbitalModels
{
    private sealed partial class Geometry
    {
        private void OrbitIndustry(FF id,int style)
        {
            var band=Foundry(style);
            switch(id)
            {
                case FF.Carrier: case FF.Load: case FF.Keel: case FF.Bridge: case FF.Drives: case FF.Payload:
                    HullSection(id,style);break;
                case FF.Slip: BuildingSlip(style);break;
                case FF.Gantry: TranslationCrane(band);break;
                case FF.Depot:
                    Vessel(-4.94f,5.34f,2.03f,default,AlongX,band);
                    for(int s=-1;s<=1;s+=2)
                    {
                        var p=new Vector3(0,0,3.3f*s);
                        Lattice(p-Vector3.Right*4.74f,p+Vector3.Right*4.74f,.94f,1.17f,6,band);
                        for(int j=-1;j<=1;j+=2)
                        {
                            float x=j*3.22f;
                            Lattice(new(x,0,0),new(x,0,s*4.82f),.86f,.84f,4,Foil);
                            Vessel(-2.46f,2.11f,.66f,new(x,0,s*4.73f),Basis.Identity,Nord);
                        }
                    }
                    Vessel(-3.72f,3.46f,1.16f,new(4.84f,0,0),Basis.Identity,Copper);
                    break;
                case FF.Furnace:
                    Drum(-3.92f,3.47f,2.22f,2.22f,CarbonSteel,count:16);
                    Drum(3.41f,4.23f,2.21f,1.31f,Alloy,count:16);
                    Drum(-5.11f,-3.86f,1.23f,2.24f,band,count:16);
                    for(int k=0;k<6;k++)
                    {
                        var b=new Basis(Vector3.Up,k*Mathf.Tau/6);
                        var p=b.Z*2.29f;
                        Beam(p-Vector3.Up*3.56f,p+Vector3.Up*3.63f,.18f,band);
                        Vessel(3.81f,6.31f,.38f,b.Z*1.36f,Basis.Identity,Copper);
                        Beam(b.Z*1.36f+Vector3.Up*4.52f,b.Z*2.21f+Vector3.Up*2.81f,.19f,Alloy);
                        if(k%3==1)continue;
                        for(int j=0;j<3+style%3;j++)
                        {
                            float y=-2.75f+j*1.48f;
                            var c=b.Z*5.33f+b.Y*y;
                            Box(c,new(1.96f,.21f,5.68f),j==1?Oxide:Slate,b);
                            Beam(c-b.Z*3.22f,c+b.Z*2.94f,.19f,Copper);
                            if(Mid)for(int l=-6;l<=6;l++)
                                Box(c+b.Z*(l*.41f)+b.Y*.119f,new(1.83f,.068f,.16f),j==1?Copper:Rib,b);
                        }
                    }
                    break;
                case FF.HotRing:
                    for(int i=-2;i<=2;i++)
                    {
                        float y=i*1.29f;
                        Ring(y-.25f,y+.25f,2.16f,2.48f,Oxide,count:20);
                        Ring(y-.136f,y+.136f,2.46f,2.53f,Heated,count:20);
                    }
                    break;
                case FF.Farm:
                    Lattice(new(-9.22f,0,0),new(9.22f,0,0),1.13f,1.13f,12,band);
                    for(int j=-1;j<=1;j++)
                    {
                        Vessel(-2.14f,2.14f,1.04f,new(j*2.19f,0,0),Basis.Identity,Nord);
                        for(int d=-1;d<=1;d+=2)
                            Drum(-1.54f,1.41f,.39f,.39f,Alloy,new(j*2.19f,0,1.16f*d));
                    }
                    for(int d=-1;d<=1;d+=2)
                    {
                        Drum(-1.91f,1.91f,.58f,.58f,CarbonSteel,new(7.72f*d,0,0),AlongZ);
                        Ring(-.26f,.24f,.49f,.76f,Foil,new(7.72f*d,0,0),AlongZ);
                    }
                    break;
                case FF.Blade:
                    Lattice(default,new(0,0,11.84f),.32f,.32f,10,Titanium);
                    for(int j=0;j<6;j++)
                    {
                        float z=1.58f+j*1.86f;
                        float w=style%3==0?4.63f:style%3==1?4.93f-j*.39f:j%2==0?3.56f:5.2f;
                        Beam(new(-w,0,z),new(w,0,z),.076f,Foil);
                        for(int d=-1;d<=1;d+=2)
                        {
                            var p=new Vector3((w*.5f+.24f)*d,0,z);
                            Mount(p,Basis.Identity,4,()=>Panel(default,w/4,.428f,Basis.Identity,j%2==0?Solar:SolarB));
                        }
                    }
                    break;
                case FF.Pump:
                    Vessel(-4.92f,4.94f,1.22f,default,Basis.Identity,band);
                    for(int j=0;j<5+style%3;j++)
                    {
                        var b=new Basis(Vector3.Up,j*Mathf.Tau/(5+style%3));
                        var p=b.Z*2.67f;
                        Vessel(-3.97f,3.76f,1.07f,p,Basis.Identity,j%2==0?Nord:Foil);
                        for(int d=-1;d<=1;d+=2)
                            Beam(p+b.Y*(3.62f*d),b.Y*(4.57f*d),.23f,Copper);
                    }
                    Ring(-.49f,.49f,3.32f,3.88f,Titanium,count:28);
                    Ring(-.17f,.17f,3.86f,3.91f,Azure,count:28);
                    Drum(3.78f,4.29f,.61f,.52f,Alloy,default,AlongZ);
                    break;
                case FF.Hub:
                    Vessel(-10.62f,10.62f,2.86f,default,Basis.Identity,band);
                    for(int i=-1;i<=1;i+=2)
                    {
                        float y=6.22f*i;
                        Ring(y-.52f,y+.52f,10.51f,13.46f,Titanium,count:64);
                        Ring(y-.35f,y+.35f,13.46f,13.57f,Nord,count:64);
                        for(int j=0;j<8;j++)
                        {
                            var b=new Basis(Vector3.Up,j*Mathf.Pi/4);
                            Lattice(b.Y*y,b.Y*y+b.X*12.17f,.84f,.86f,6,band);
                            Beam(b.Y*y+b.X*12.17f,b.X*15.32f,.54f,Alloy);
                            if(i>0)Lattice(b.X*2.13f,b.X*21.52f,1.78f,2.2f,9,Foil);
                        }
                    }
                    break;
                case FF.Rotor:
                    Ring(-.62f,.62f,4.43f,6.71f,Enamel,count:32);
                    Ring(-.25f,.25f,6.63f,6.79f,Cobalt,count:32);
                    for(int j=0;j<12;j++)
                    {
                        var b=new Basis(Vector3.Up,j*Mathf.Pi/6);
                        Beam(b.X*1.22f,b.X*4.98f,.31f,Foil);
                        Box(b.Z*6.77f,new(1.81f,.27f,.15f),j%2==0?Ice:Amber,b);
                    }
                    break;
                case FF.Bay:
                    // Each pressure module is separately indexed and instanced.
                    if(!Mid)
                    {
                        Box(default,new(2.11f,1.83f,1.91f),Frost);
                        Box(Vector3.Right*.91f,new(.38f,1.88f,1.94f),band);
                        break;
                    }
                    Drum(-1.12f,1.11f,1.04f,1.04f,Frost,default,AlongX,8);
                    Drum(.52f,.89f,1.067f,1.067f,band,default,AlongX,8);
                    Drum(-.98f,-.83f,1.06f,1.06f,Rib,default,AlongX,8);
                    Box(new(1.13f,0,0),new(.11f,.72f,.96f),Slate);
                    Box(new(1.22f,.18f,0),new(.09f,.18f,.73f),Azure);
                    if(Fine)for(int j=-1;j<=1;j++)
                        Box(new(-.31f,.99f,j*.21f),new(.73f,.16f,.18f),Cobalt);
                    break;
                case FF.Dock: DockFace(band);break;
                default: throw new ArgumentOutOfRangeException(nameof(id));
            }
        }
        private void DockFace(Color band)
        {
            Drum(-3.71f,-2.09f,1.23f,1.85f,Enamel,default,AlongX,12);
            Drum(-2.13f,-1.31f,1.87f,1.57f,band,default,AlongX,12);
            Drum(-1.32f,-.42f,1.57f,.81f,Slate,default,AlongX,12);
            Drum(-.43f,-.09f,.8f,.7f,Copper,default,AlongX);
            Ring(-.14f,0,.37f,.574f,Foil,default,AlongX);
            for(int i=0;i<6;i++)
            {
                var b=new Basis(Vector3.Right,i*Mathf.Tau/6);
                Box(b.Z*1.52f-b.X*1.06f,new(.58f,.38f,.34f),Titanium,b);
                Box(b.Z*1.52f-b.X*.73f,new(.11f,.26f,.19f),i%2==0?Amber:Ice,b);
                if(Mid)Beam(b.Z*.63f-b.X*.22f,b.Z*1.49f-b.X*1.43f,.089f,Alloy);
            }
        }
    }
}
