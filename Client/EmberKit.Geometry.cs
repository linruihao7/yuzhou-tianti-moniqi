using Godot;
using System;
using E=EmberKit.Form;
using H=HavenKit.Form;
using F=ForgeKit.Form;

internal sealed partial class EmberKit
{
    internal enum Form
    {
        Slip,Lock,Carriage,Furnace,HotRing,Collar,Slat,Keel,Torn,Built,Commemorative,
        Ship,Load,Boom,Joint,Tool,SailBus,Probe,Scanner,Skiff,Engine,Cockpit,
        Trunk,Wheel,WheelFrame,Cabin,Glass,Vane,Pack,Freight,Beacon,Dish,Relay,
        Rock,Quarry,Base,Drum,Foot,Leg,Brace,Glasshouse,Hall,Terminal,Shelter,
        Sensor,Monument,Person,Sleeve,Store,Pod,Stack,Spire,Shackle,Promontory,Liner
    }
}

internal sealed partial class OrbitalModels
{
    internal static ArrayMesh EmberMesh(E form,int level,int style)
    {
        int k=style%3;
        switch(form)
        {
            case E.Slip:return SpaceArt.Get($"DSlip_{k}",level);
            case E.Lock:return SpaceArt.Get("DDock",level);
            case E.Carriage:return SpaceArt.Get("DGantry",level);
            case E.Furnace:return SpaceArt.Get($"DFurnace_{k}",level);
            case E.HotRing:return SpaceArt.Get("DHotRing",level);
            case E.Collar:return SpaceArt.Get("DRotor",level);
            case E.Slat:return SpaceArt.Get($"DBlade_{k}",level);
            case E.Keel:return SpaceArt.Get($"DKeel_{style}",level);
            case E.Ship:return SpaceArt.Get($"FCarrier_{k}",level);
            case E.Load:return ForgeMesh(F.Load,level,k);
            case E.Boom:return ForgeMesh(F.Arm,level,0);
            case E.Tool:return ForgeMesh(F.Tip,level,0);
            case E.Joint:return ForgeMesh(F.Rotary,level,0);
            case E.SailBus:return SpaceArt.Get($"FBus_{k}",level);
            case E.Probe:return SpaceArt.Get($"FProbe_{k}",level);
            case E.Scanner:return SpaceArt.Get("FScanner_0",level);
            case E.Skiff:return SpaceArt.Get($"FFreighter_{style}",level);
            case E.Liner:return SpaceArt.Get($"FLiner_{style}",level);
            case E.Engine:return SpaceArt.Get($"FDrives_{k}",level);
            case E.Cockpit:return SpaceArt.Get($"FBridge_{k}",level);
            case E.Wheel:return SpaceArt.Get("CStator_2_0",level);
            case E.WheelFrame:return SpaceArt.Get("CFrame_2_0",level);
            case E.Cabin:return SpaceArt.Get($"CSector_3_{style%4}",level);
            case E.Glass:return SpaceArt.Get($"CGreenhouse_2_{style%4}",level);
            case E.Vane:return SpaceArt.Get($"DWing_{style*4}",level);
            case E.Pack:return SpaceArt.Get($"DCrate_{k}",level);
            case E.Freight:return HavenMesh(H.Freight,level,0,style);
            case E.Beacon:return SpaceArt.Get("FBeacon_0",level);
            case E.Dish:return SpaceArt.Get("DDish",level);
            case E.Relay:return SpaceArt.Get($"FRelay_{k}",level);
            case E.Rock:return ForgeMesh(F.Terrain,level,style);
            case E.Quarry:return SpaceArt.Get($"DQuarry_{k}",level);
            case E.Drum:return ForgeMesh(F.Drum,level,k);
            case E.Foot:return ForgeMesh(F.Foundation,level,0);
            case E.Leg:return ForgeMesh(F.Strut,level,0);
            case E.Brace:return ForgeMesh(F.Brace,level,0);
            case E.Base:return HavenMesh(H.Base,level,style,0);
            case E.Glasshouse:return HavenMesh(H.Glasshouse,level,style,0);
            case E.Hall:return HavenMesh(H.Lab,level,style,0);
            case E.Terminal:return HavenMesh(H.Terminal,level,style,0);
            case E.Shelter:return HavenMesh(H.Shelter,level,style,0);
            case E.Sensor:return HavenMesh(H.Sensor,level,style,0);
            case E.Person:return HavenMesh(H.Suit,level,style,1);
            case E.Sleeve:return HavenMesh(H.Sleeve,level,style,0);
            case E.Store:return HavenMesh(H.Shed,level,style,0);
            case E.Pod:return HavenMesh(H.Case,level,style,0);
            case E.Stack:return LakeMesh(LakeKit.Form.Yard,level,style);
            case E.Spire:return SpaceArt.Get($"CSignature_{style}",level);
        }
        var g=new Geometry(level);g.EmberExtra(form,style);return g.Finish();
    }

    private sealed partial class Geometry
    {
        // Mount points are in the drydock and ark drawings' own local units.
        internal void EmberExtra(E form,int style)
        {
            var trim=WorksPaint(style);
            switch(form)
            {
                case E.Promontory:EmberHeadland(style);break;
                case E.Trunk:
                    // Dockable spine through two counter-rotating pressure rings.
                    Vessel(-11.4f,10.7f,.91f,default,AlongX,trim);
                    for(int i=0;i<6;i++)
                    {
                        var a=new Basis(Vector3.Right,i*Mathf.Pi/3);
                        Beam(a.Z*.89f-a.X*10.1f,a.Z*.89f+a.X*10.3f,.13f,i%2==0?Ivory:Copper);
                        Vessel(-9.7f,-6.8f,.48f,a.Z*1.24f,AlongX,i%2==1?Frost:trim);
                        Vessel(5.7f,8.1f,.38f,a.Z*1.21f,AlongX,i%2==0?Frost:trim);
                    }
                    for(int sign=-1;sign<=1;sign+=2)
                    {
                        var p=new Vector3(-8.14f,.32f,sign*1.67f);
                        Lattice(p,p+Vector3.Back*(6.1f*sign),.27f,.41f,5,Rib);
                        for(int j=0;j<7;j++)
                        {
                            var q=p+Vector3.Back*((.55f+.82f*j)*sign);
                            Box(q,new(2.47f,.113f,.713f),j%2==0?Oxide:Safety);
                            if(!Mid)continue;
                            for(int l=-3;l<=3;l++)
                                Box(q+new Vector3(.348f*l,.075f,0),new(.12f,.056f,.69f),Copper);
                        }
                    }
                    break;
                case E.Shackle:
                    // A continuous lattice links the slip, foundry and locks.
                    for(int sign=-1;sign<=1;sign+=2)
                    {
                        Lattice(new(8.4f*sign,-2.34f,4),new(8.4f*sign,-2.34f,-15),.86f,.73f,10,Rib);
                        Lattice(new(8.4f*sign,-2.34f,4),new(10.76f*sign,0,4),.81f,.88f,3,trim);
                        Lattice(new(8.4f*sign,-2.34f,-15),new(1.1f*sign,-2.34f,-15),.87f,.89f,5,Foil);
                        Lattice(new(8.4f*sign,-2.34f,-15),new(10.73f*sign,0,-15),.94f,.92f,3,trim);
                        Beam(new(9.1f*sign,-2.08f,4),new(9.1f*sign,-2.08f,-15),.13f,Copper);
                        for(int j=0;j<9;j++)
                        {
                            var o=new Vector3(8.4f*sign,-1.91f,3.8f-j*2.26f);
                            Box(o,new(.59f,.27f,.39f),Slate);
                            Box(o+Vector3.Up*.15f,new(.44f,.08f,.25f),j%3==0?Amber:Ice);
                        }
                    }
                    break;
                case E.Torn:
                    for(int i=0;i<5;i++)
                    {
                        var p=new Vector3(i%2==0?.26f:-.24f,(i-2)*.23f,0);
                        var t=p+new Vector3(.24f*i,.34f-.17f*i,1.1f+.71f*(i%3));
                        Beam(p,t,.147f,i%2==0?Scorch:Rib);
                        Beam(t,t+new Vector3(.47f,.13f*i,.33f),.089f,Oxide);
                        if(Mid)Beam(p+Vector3.Up*.06f,t+Vector3.Left*.2f,.054f,Copper);
                    }
                    break;
                case E.Built:
                    // A new green splice leaves the original amputated sockets visible.
                    Lattice(new(0,0,0),new(0,0,4),.84f,.94f,5,Teal);
                    for(int i=0;i<4;i++)
                    {
                        var p=new Vector3(0,.52f,.43f+i);
                        Box(p,new(1.31f,.19f,.64f),Pearl);
                        Box(p+Vector3.Up*.106f,new(1.04f,.052f,.22f),SeaLight);
                    }
                    break;
                case E.Commemorative:
                    Ring(-.09f,.09f,1.46f,1.69f,Foil,count:Sides);
                    for(int i=0;i<12;i++)
                    {
                        var a=new Basis(Vector3.Up,i*Mathf.Pi/6);
                        Box(a.Z*1.58f,new(.31f,.27f,.34f),i%3==0?Ice:Ivory,a);
                    }
                    break;
                case E.Monument:
                    // Six different rooflines are keyed by the community style.
                    int wings=3+style%3;
                    float top=4.42f+.33f*style;
                    Drum(0,.47f,1.74f,1.61f,Rib,count:12);
                    Drum(.47f,top,.81f,.66f,Enamel,count:12);
                    for(int n=0;n<wings;n++)
                    {
                        var b=new Basis(Vector3.Up,n*Mathf.Tau/wings);
                        var p=b.Z*.96f;
                        Vessel(.36f,top-1.08f,.36f,p,Basis.Identity,trim);
                        Beam(p+b.Y*(top-1),b.Y*top,.14f,Copper);
                        for(int j=0;j<5;j++)Box(p+b.Z*.36f+b.Y*(.84f+j*.44f),new(.22f,.13f,.09f),Aurum,b);
                    }
                    for(int j=0;j<3;j++)Ring(top-.67f+j*.21f,top-.55f+j*.21f,.53f,.82f,SeaLight,count:12);
                    Drum(top,top+1.08f,.31f,.072f,Foil);
                    break;
                default:throw new ArgumentOutOfRangeException(nameof(form),form,null);
            }
        }
    }
}
