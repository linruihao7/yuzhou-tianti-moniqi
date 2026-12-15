using Godot;
using System;
using Form = IceKit.Form;

internal sealed partial class IceKit
{
    internal enum Form
    {
        Bus, Array, Dish, Yoke, Probe, Paddle, Sounder, Receiver,
        Descent, Shoe, Piston, Stay, Door, Ascent, Sample, Seal, Ruin,
        Buggy, Tyre, Turret, Drill, Link, Tracks, LandingZone
    }
}

// Only fixed bodies come from the library. Keep each steering axis, piston,
// ground contact and sample in its own original mechanical frame.
internal sealed partial class OrbitalModels
{
    internal static ArrayMesh IceMesh(Form form,int level,int variant)
    {
        if (SpaceFleet.Ice(form,level,variant) is {} vessel) return vessel;
        var g = new Geometry(level);
        g.IcePart(form,variant);
        return g.Finish();
    }

    private sealed partial class Geometry
    {
        private static readonly Color Ochre = new("dc6226"), Cerulean = new("167f9a"),
            Carbon = new("233041"), Apricot = new("ffac43"), Porcelain = new("fff9e8");
        internal void IcePart(Form form,int variant)
        {
            switch (form)
            {
                case Form.Bus: DeepCruiser(variant); break;
                case Form.Array: LightHarvester(variant); break;
                case Form.Dish: SteerableDish(6.2f); break;
                case Form.Receiver: SteerableDish(2.62f); break;
                case Form.Yoke: LongBoom(); break;
                case Form.Probe: PolarScanner(); break;
                case Form.Paddle: ScannerWing(); break;
                case Form.Sounder: SlitCamera(); break;
                default: IceSurfacePart(form,variant); break;
            }
        }

        private void DeepCruiser(int style)
        {
            Color band=style==0?Ochre:style==1?Teal:Yellow;
            // Spine, twin engine banks and hollow, ribbed nozzle jackets.
            Drum(-6.86f,-4.62f,1.53f,1.73f,Enamel,default,AlongX,12);
            Drum(-5.52f,-4.1f,1.8f,1.32f,band,default,AlongX,12);
            Drum(-4.11f,-2.7f,1.39f,.86f,Slate,default,AlongX,12);
            for (int k=0;k<4;k++)
            {
                var b=new Basis(Vector3.Right,Mathf.Pi*(.25f+.5f*k));
                var p=b.Z*.95f;
                Drum(-7.51f,-6.8f,.39f,.61f,Rib,p,AlongX);
                Ring(-7.41f,-7.16f,.34f,.53f,Foil,p,AlongX);
                Sweep(-8.98f,.66f,-7.44f,.32f,Carbon,Small,p,AlongX);
                Sweep(-7.44f,.29f,-8.98f,.59f,Black,Small,p,AlongX);
                Ring(-9,-8.79f,.6f,.69f,Copper,p,AlongX);
                if (Mid)
                    for(int j=0;j<4;j++)
                    {
                        float x=-8.64f+.27f*j,r=.6f-.059f*j;
                        Ring(x,x+.05f,r-.043f,r+.04f,Rib,p,AlongX);
                    }
            }
            for(int sign=-1;sign<=1;sign+=2)
            {
                Beam(new(-5.72f,0,0),new(-5.72f,0,sign*2.3f),.42f,Slate);
                Drum(1.5f,2.24f,.48f,.35f,Copper,new(-5.72f,0,0),sign>0?AlongZ:AlongZ.Transposed());
                // Radiator shelves angle up and out aft of the deployment channel.
                for(int j=0;j<2+style;j++)
                {
                    var b=new Basis(Vector3.Right,-sign*(.45f+.32f*j));
                    var p=new Vector3(-1.76f,.06f,sign*1.05f)+b.Z*sign*1.05f;
                    Beam(new(-1.76f,0,0),p,.17f,Rib);
                    Box(p,new(1.79f,.115f,2.24f),j==0?Cerulean:SlateBlue,b);
                    if(Mid)
                        for(int i=-3;i<=3;i++)
                            Box(p+b.X*(i*.24f)+b.Y*.064f,new(.14f,.031f,2.15f),Alloy,b);
                }
                var start=new Vector3(-3.17f,0,.86f*sign);
                var end=new Vector3(4.33f,0,.86f*sign);
                for (int s=-1;s<=1;s+=2)
                {
                    var edge=Vector3.Up*(s*.53f);
                    Beam(start+edge,end+edge,.185f,Alloy);
                    for(int j=0;j<7;j++)
                    {
                        var a=start.Lerp(end,j/7f);
                        var z=start.Lerp(end,(j+1)/7f);
                        Beam(a+edge,z-edge,.095f,j%2==0?Enamel:Foil);
                        if(Mid) Beam(a+edge,a-edge,.08f,Rib);
                    }
                }
                // Twin side tanks, feed lines and the descent-frame restraints.
                var tank=new Vector3(0,0,1.26f*sign);
                Drum(-.57f,3.29f,.46f,.46f,Porcelain,tank,AlongX);
                Drum(-.83f,-.56f,.13f,.46f,band,tank,AlongX);
                Drum(3.28f,3.57f,.46f,.21f,Foil,tank,AlongX);
                for(int k=0;k<3;k++)
                {
                    float x=-.34f+1.61f*k;
                    Ring(x,x+.15f,.44f,.49f,Slate,tank,AlongX);
                    if(Mid) Box(tank+new Vector3(x,-.05f,.467f*sign),new(.09f,.11f,.058f),Ice);
                }
                Beam(new(-.04f,-.46f,sign*.85f),new(1,-1.24f,sign*.32f),.15f,Copper);
                Beam(new(2.04f,-.46f,sign*.85f),new(1,-1.24f,sign*.32f),.15f,Copper);
            }
            Drum(-3.11f,4.51f,.34f,.34f,Slate,default,AlongX);
            Drum(-1.4f,-.28f,.58f,.34f,Rib,new(1,0,0));
            Ring(-1.4f,-1.21f,.32f,.69f,Foil,new(1,0,0));
            Drum(.11f,.94f,.49f,.41f,Alloy,new(1,0,0));
            Drum(.82f,.94f,.57f,.57f,band,new(1,0,0));
            Drum(.88f,2.18f,.26f,.19f,Copper,new(-3.25f,0,0));
            // Faceted bridge with recessed glass and an annular nose port.
            Drum(3.69f,4.52f,1.08f,1.54f,Alloy,default,AlongX,10);
            Drum(4.51f,6.64f,1.54f,1.54f,Porcelain,default,AlongX,10);
            Drum(6.61f,6.96f,1.57f,1.55f,band,default,AlongX,10);
            Drum(6.95f,7.48f,1.5f,1.24f,Dark,default,AlongX,10);
            Drum(7.46f,8.23f,1.28f,.69f,Enamel,default,AlongX,10);
            Drum(8.2f,8.43f,.65f,.45f,Slate,default,AlongX);
            Ring(8.27f,8.67f,.46f,.61f,Foil,default,AlongX);
            for(int i=0;i<10;i++)
            {
                var b=new Basis(Vector3.Right,(i+.5f)*Mathf.Tau/10);
                var f=b*new Basis(Vector3.Up,-.45f);
                Box(b.Z*1.322f+b.X*7.2f,new(.383f,.58f,.066f),i%4==0?Ice:Lens,f);
                if(!Mid) continue;
                var bay=b.Z*1.484f+b.X*5.46f;
                Box(bay,new(1.39f,.842f,.099f),i%3==0?band:Rib,b);
                Box(bay+b.Z*.065f,new(1.27f,.72f,.072f),Enamel,b);
                Box(bay+b.Z*.11f-b.X*.34f,new(.27f,.54f,.022f),Slate,b);
                if(Fine) for(int j=-2;j<=2;j++)
                    Box(bay+b.Z*.128f-b.X*.34f+b.Y*(j*.089f),new(.2f,.014f,.027f),Alloy,b);
            }
            if(Mid)
                foreach(float x in new[]{-6.75f,-6.44f,-5.97f,4.55f,6.32f})
                    Ring(x,x+.097f,1.525f,1.598f,Rib,default,AlongX,20);
        }

        private void LightHarvester(int style)
        {
            // One rotary leaf. Adjacent rows leave sight lines through the truss.
            Beam(Vector3.Zero,new(0,0,6.52f),.12f,Rib);
            Drum(-.3f,.4f,.24f,.19f,Foil,default,AlongZ);
            for(int i=0;i<4;i++)
            {
                float t=1.01f+i*1.54f;
                Beam(new(-1.91f,0,t),new(1.91f,0,t),.072f,Alloy);
                for(int s=-1;s<=1;s+=2)
                {
                    float l=style==1&&i==3?1.24f:1.86f;
                    var o=new Vector3((.12f+l*.5f)*s,0,t);
                    Mount(o,Basis.Identity,3,()=>Panel(Vector3.Zero,l/3,.482f,Basis.Identity,i%2==0?Solar:SolarB));
                    if(Mid)
                    {
                        Box(o+new Vector3(0,.044f,.65f),new(l,.038f,.049f),Foil);
                        Box(o+new Vector3(0,-.085f,-.66f),new(l,.079f,.065f),Slate);
                    }
                }
            }
        }

        private void SteerableDish(float s)
        {
            Drum(-.043f*s,.012f*s,.045f*s,.034f*s,Rib);
            Ring(-.026f*s,-.01f*s,.029f*s,.054f*s,Foil);
            Dish(Vector3.Zero,Basis.Identity,s);
        }

        private void LongBoom()
        {
            Drum(-.18f,.18f,.249f,.249f,Slate,default,AlongZ);
            var tip=new Vector3(2.71f,0,0);
            Beam(default,tip,.12f,Ochre);
            Beam(new(0,.19f,0),tip,.076f,Enamel);
            Box(tip,new(.53f,.39f,.63f),Ivory);
            for(int s=-1;s<=1;s+=2)
            {
                var p=tip+new Vector3(0,0,s*.17f);
                Ring(-.55f,-.17f,.094f,.142f,Slate,p);
                Drum(-.44f,-.19f,.097f,.097f,Lens,p);
            }
        }

        private void PolarScanner()
        {
            Bays(-.33f,.47f,.69f,8,Ochre);
            Drum(-.49f,-.32f,.42f,.69f,Foil);
            Drum(.44f,.65f,.66f,.43f,Porcelain);
            Drum(.64f,.89f,.37f,.26f,Rib);
            Drum(.88f,1.29f,.131f,.125f,GoldClad);
            Beam(new(0,0,-.85f),new(0,0,.85f),.15f,Slate);
            for(int s=-1;s<=1;s+=2)
            {
                var tip=new Vector3(-1.59f,.22f,.54f*s);
                Mast(new(-.48f,.31f,.33f*s),tip,.049f);
                Box(tip,new(.24f,.211f,.21f),Cerulean);
                Box(tip+Vector3.Left*.126f,new(.044f,.115f,.134f),Ice);
            }
        }
        private static readonly Color GoldClad = new("e19b30",.75f);

        private void ScannerWing()
        {
            Beam(default,new(0,0,2.49f),.076f,Alloy);
            for(int j=0;j<3;j++)
                Panel(new(0,0,.52f+.79f*j),1.46f,.754f,Basis.Identity,j==1?Solar:SolarB);
        }
        private void SlitCamera()
        {
            Drum(-.21f,.21f,.25f,.25f,Slate,default,AlongZ);
            Box(new(.62f,0,0),new(1.37f,.16f,.21f),Foil);
            Box(new(1.28f,-.064f,0),new(.56f,.54f,.67f),Enamel);
            Ring(-.69f,-.32f,.211f,.26f,Dark,new(1.28f,0,0));
            Ring(-.68f,-.62f,.21f,.271f,Ochre,new(1.28f,0,0));
            Drum(-.56f,-.32f,.21f,.21f,Lens,new(1.28f,0,0));
        }
    }
}
