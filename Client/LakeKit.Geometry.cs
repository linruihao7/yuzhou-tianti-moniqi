using Godot;
using System;
using LF=LakeKit.Form;

internal sealed partial class OrbitalModels
{
    internal static ArrayMesh LakeMesh(LF form,int lod,int variant)
    {
        // Do not merge moving frames into the imported, baked rigid sections.
        // Variant is part of the cache key. Equipment number and power are not.
        switch(form)
        {
            case LF.Keel:return SpaceArt.Get($"DKeel_{variant}",lod);
            case LF.Panel:return SpaceArt.Get($"DWing_{variant}",lod);
            case LF.Receiver:return SpaceArt.Get("HRelay",lod);
            case LF.Antenna:return SpaceArt.Get("DDish",lod);
            case LF.Scanner:return SpaceArt.Get("FScanner_0",lod);
            case LF.Welder:return SpaceArt.Get($"FCleaner_{variant}",lod);
            case LF.Vessel:return SpaceArt.Get($"FFreighter_{variant}",lod);
            case LF.Refinery:return SpaceArt.Get($"DFurnace_{variant}",lod);
            case LF.Mine:return SpaceArt.Get($"DQuarry_{variant}",lod);
            case LF.Greenhouse:return SpaceArt.Get($"CGreenhouse_2_{variant}",lod);
            case LF.House:return SpaceArt.Get($"CSector_3_{variant}",lod);
            case LF.Worker:return HavenMesh(HavenKit.Form.Suit,lod,variant,0);
            case LF.Sleeve:return HavenMesh(HavenKit.Form.Sleeve,lod,variant,0);
            case LF.Pallet:return HavenMesh(HavenKit.Form.Freight,lod,0,variant);
        }
        var geometry=new Geometry(lod);
        geometry.Engineering(form,variant);
        return geometry.Finish();
    }
    private sealed partial class Geometry
    {
        private static readonly Color MirrorGold=new("f8cd87",.36f),MirrorSilver=new("c6efff",.36f),
            GoldLeaf=new("fac363",.78f),ColdAlloy=new("758799",.79f),Porous=new("324456",.78f);
        internal void Engineering(LF form,int design)
        {
            int style=design%6;
            var paint=WorksPaint(style);
            switch(form)
            {
                case LF.Frame:MirrorRack(style,paint);break;
                case LF.Petal:MirrorTiles(style);break;
                case LF.Canopy:ShadeYoke(style,paint);break;
                case LF.Louver:ShadePlate(style);break;
                case LF.Magnet:MagneticRing(style,paint,design>=6);break;
                case LF.Girder:
                    Lattice(new(-6.807f,-.12f,0),new(6.807f,-.12f,0),.83f,1.23f,Mid?8:3,ColdAlloy);
                    Box(new(0,.34f,0),new(.37f,.18f,1.31f),Orange);
                    break;
                case LF.Arc:IndustrialArc(style,paint);break;
                case LF.Plant:Switchyard(style,paint);break;
                case LF.Repair:
                    for(int i=0;i<=design;i++)
                    {
                        var p=new Vector3(.18f*i,-.12f,.16f*i);
                        Box(p,new(.21f,.43f,.78f),Scorch,new Basis(Vector3.Up,.4f));
                        Box(p+Vector3.Down*.188f,new(.115f,.12f,.55f),Orange);
                    }
                    break;
                case LF.Berth:
                    Drum(-.43f,-.07f,2.2f,2.49f,Slate,count:Sides);
                    Drum(-.079f,0,.61f,.48f,Enamel);
                    Ring(-.09f,-.014f,1.46f,1.58f,Foil,count:Sides);
                    for(int i=0;i<6;i++)
                    {
                        var b=new Basis(Vector3.Up,i*Mathf.Pi/3);
                        Box(b.Z*2.29f-b.Y*.19f,new(.32f,.33f,.27f),Ice,b);
                        Lattice(b.Z*.47f-b.Y*1.51f,b.Z*2.02f-b.Y*.39f,.16f,.27f,3,paint);
                    }
                    Drum(-1.81f,-.31f,.57f,.73f,Alloy);
                    break;
                default:LakeWorks(form,design);break;
            }
        }
        // The mirror uses a common two-axis attitude at the central bearing.
        // Spokes, captive pinions and the rings are visible before cladding.
        private void MirrorRack(int style,Color band)
        {
            int arms=6+style%3;
            int n=Fine?72:Mid?36:18;
            Ring(-.47f,-.06f,1.24f,1.69f,Alloy,count:n);
            Ring(-.84f,-.35f,1.09f,1.38f,GoldLeaf,count:n);
            Drum(-1.14f,.08f,1.16f,.88f,Slate,count:Sides);
            Ring(-.32f,-.14f,4.75f,4.94f,ColdAlloy,count:n);
            Ring(-.54f,-.42f,4.66f,4.75f,GoldLeaf,count:n);
            for(int i=0;i<arms;i++)
            {
                var b=new Basis(Vector3.Up,i*Mathf.Tau/arms);
                float radius=style%3==2&&i%2==0?8.08f:6.58f;
                var tip=b.Z*radius-b.Y*.24f;
                Lattice(b.Z*1.27f-b.Y*.52f,tip,.36f,.38f,Mid?5:2,i%2==0?band:Alloy);
                Beam(b.Z*1.07f-b.Y*1.18f,tip-b.Y*.17f,.089f,Enamel);
                Box(tip,new(.52f,.299f,.83f),i%2==0?GoldLeaf:Alloy,b);
                if(i%2==0)
                {
                    Beam(tip,b.Z*(radius+.99f)-b.Y*.19f,.133f,Enamel);
                    Box(b.Z*(radius+.92f)-b.Y*.19f,new(.47f,.42f,.56f),Slate,b);
                    Box(b.Z*(radius+1.19f)-b.Y*.19f,new(.37f,.29f,.092f),Ice,b);
                }
                if(!Mid)continue;
                var tank=b.Z*3.69f-b.Y*.61f;
                Drum(-.61f,.61f,.198f,.198f,Porous,tank,b*AlongZ);
                for(int side=-1;side<=1;side+=2)
                    Ring(.54f*side-.03f,.54f*side+.03f,.19f,.24f,Copper,tank,b*AlongZ,12);
                if(Fine)for(int j=0;j<8;j++)
                    Box(b.Z*(2.41f+j*.4f)-b.Y*.65f,new(.27f,.135f,.066f),j%3==1?band:ColdAlloy,b);
            }
            if(style%3!=0)
            {
                var brace=new Basis(Vector3.Up,.32f);
                for(int s=-1;s<=1;s+=2)
                {
                    var p=brace.X*7.92f*s-brace.Y*.81f;
                    Lattice(brace.X*3.44f*s-brace.Y*.54f,p,.41f,.42f,5,band);
                    Drum(-.88f,.13f,.43f,.35f,ColdAlloy,p);
                    if(style%3==2)Ring(-.33f,.11f,.44f,.61f,Foil,p);
                }
            }
        }
        private void MirrorTiles(int style)
        {
            // Pointed hexagonal first surface and independent ceramic backing.
            // The 0.058 m seams remain open all the way through the carrier.
            const float r=1.54f,step=2.723f;
            for(int i=-2;i<=2;i++)for(int j=-2;j<=2;j++)
            {
                if(Math.Abs(i+j)>2)continue;
                if(style%3==1&&Math.Abs(i)==2&&j==0)continue;
                var pos=new Vector3((i+.5f*j)*step,.079f,.8660254f*j*step);
                var optic=(style%3==0&&i!=0||style%3==1&&j!=0||style%3==2&&i+j!=0)?MirrorGold:MirrorSilver;
                Drum(-.188f,.021f,r*.951f,r,Porous,pos,count:6);
                Drum(.018f,.078f,r,r*.997f,GoldLeaf,pos,count:6);
                Drum(.076f,.104f,r*.976f,r*.966f,optic,pos,count:6);
                if(!Mid)continue;
                Ring(-.242f,-.182f,r*.64f,r*.69f,Alloy,pos,count:6);
                for(int k=0;k<6;k++)
                {
                    var axis=new Basis(Vector3.Up,k*Mathf.Tau/6);
                    var pin=pos+axis.Z*(r-.043f)+axis.Y*.064f;
                    Box(pin,new(.083f,.057f,.153f),Alloy,axis);
                    Beam(pos+Vector3.Down*.211f,pos+axis.Z*r*.89f+Vector3.Down*.204f,.054f,Alloy);
                    if(!Fine)continue;
                    Drum(-.021f,.055f,.023f,.027f,Slate,pin,count:6);
                    var mid=new Basis(Vector3.Up,(k+.5f)*Mathf.Tau/6);
                    Box(pos+mid.Z*1.298f+mid.Y*.112f,new(.35f,.019f,.03f),Titanium,mid);
                }
            }
        }
        private void ShadeYoke(int style,Color paint)
        {
            for(int s=-1;s<=1;s+=2)
            {
                var z=Vector3.Back*(s*5.83f);
                var x=Vector3.Right*(s*6.73f);
                Lattice(z-Vector3.Right*6.82f,z+Vector3.Right*6.82f,.55f,.47f,Mid?12:4,paint);
                Lattice(x-Vector3.Back*6.02f,x+Vector3.Back*6.02f,.51f,.38f,Mid?10:4,Alloy);
                var end=x+z;
                Box(end,new(.8f,.8f,.74f),Enamel);
                Box(end+Vector3.Up*.41f,new(.53f,.08f,.49f),Aurum);
                Beam(end,end+Vector3.Right*.86f*s,.17f,Slate);
                Box(end+Vector3.Right*.83f*s,new(.25f,1.28f,.85f),Copper);
                if(style%3==1)
                    Box(x+Vector3.Right*.38f*s,new(.74f,.43f,5.73f),Enamel);
                if(style%3==2)
                    Lattice(z+Vector3.Up*.14f,z+Vector3.Up*1.82f,.82f,.74f,4,Foil);
                if(!Mid)continue;
                for(int j=-4;j<=4;j++)
                {
                    var p=z+Vector3.Right*(j*1.415f);
                    Drum(-.37f,.37f,.16f,.16f,GoldLeaf,p,AlongZ);
                    Box(p+Vector3.Up*.29f,new(.163f,.093f,.22f),j==0?Amber:Ice);
                }
            }
            Lattice(new(-6.81f,-.97f,0),new(6.81f,-.97f,0),.29f,.49f,Mid?8:3,Slate);
            for(int s=-1;s<=1;s+=2)Beam(new(6.73f*s,0,0),new(6.73f*s,-1.08f,0),.23f,Alloy);
        }
        private void ShadePlate(int style)
        {
            Drum(-5.73f,5.73f,.061f,.061f,Alloy,default,AlongZ);
            for(int j=-2;j<=2;j++)
            {
                var c=new Vector3(0,0,2.198f*j);
                Box(c,new(1.33f,.117f,2.14f),Slate);
                Box(c+Vector3.Up*.068f,new(1.271f,.041f,2.057f),j%2==0?Solar:SolarB);
                Box(c+Vector3.Down*.064f,new(1.19f,.056f,1.97f),ColdAlloy);
                if(!Mid)continue;
                for(int s=-1;s<=1;s+=2)
                    Box(c+Vector3.Right*(s*.639f),new(.053f,.152f,2.18f),style%2==1?GoldLeaf:Alloy);
                int count=Fine?12:4;
                for(int k=0;k<count;k++)
                    Box(c+new Vector3(0,.095f,(k+.5f)*2/count-1),new(1.23f,.012f,.009f),Grid);
            }
        }
        private void MagneticRing(int style,Color band,bool frame)
        {
            int clamps=8+2*(style%3),n=Fine?96:Mid?48:24;
            Ring(-.63f,.63f,6.2f,6.56f,ColdAlloy,count:n);
            for(int s=-1;s<=1;s+=2)
            {
                float h=.71f*s;
                Ring(h-.18f,h+.18f,5.97f,6.79f,Enamel,count:n);
                if(frame)continue;
                Ring(h-.078f,h+.078f,5.77f,5.98f,Azure,count:n);
                Ring(h-.08f,h+.08f,6.77f,6.93f,GoldLeaf,count:n);
            }
            if(!frame)
            {
                int count=Fine?9:Mid?5:2;
                for(int j=0;j<count;j++)
                {
                    float h=(j+.025f)*1.22f/count-.61f;
                    Ring(h,h+1.16f/count,5.86f,6.85f,j%2==0?Copper:GoldLeaf,count:n);
                }
            }
            for(int i=0;i<clamps;i++)
            {
                var b=new Basis(Vector3.Up,i*Mathf.Tau/clamps);
                var v=b.Z*6.32f;
                Box(v,new(.81f,1.87f,1.33f),Dark,b);
                Box(v+b.Z*.55f,new(.94f,1.52f,.65f),band,b);
                Box(v+b.Z*.883f,new(.62f,.92f,.042f),i%2==0?Ice:Amber,b);
                if(style%3==1&&i%2==1)
                    Lattice(v+b.Z*.94f,v+b.Z*2.31f,.4f,1.08f,2,GoldLeaf);
                if(style%3==2&&i%3==0)
                    Box(v+b.Y*1.25f,new(.63f,1.41f,1.18f),Enamel,b);
                if(!Mid)continue;
                for(int s=-1;s<=1;s+=2)
                {
                    var lockPin=v+b.X*.33f*s;
                    Drum(-1.03f,1.03f,.103f,.103f,Alloy,lockPin);
                    Box(lockPin+Vector3.Up*1.02f,new(.188f,.069f,.43f),Ivory,b);
                }
            }
        }
        private void IndustrialArc(int style,Color band)
        {
            const float da=Mathf.Pi/(LakeKit.Bays*6);
            float x=LakeKit.BeltRadius*Mathf.Sin(da),y=LakeKit.BeltRadius*(Mathf.Cos(da)-1);
            // Every bay ends at the exact angular boundary of its own sector.
            // No continuous support torus is hidden under incomplete sectors.
            var centre=Vector3.Up*y;
            var left=centre-Vector3.Right*x;var right=centre+Vector3.Right*x;
            Lattice(left,right,.94f,1.69f,Fine?12:Mid?6:3,band);
            for(int s=-1;s<=1;s+=2)
            {
                var track=new Vector3(0,y+.37f,s*1.07f);
                Box(track,new(2*x,.39f,.43f),Slate);
                Box(track+Vector3.Up*.211f,new(2*x,.138f,.338f),s==1?Azure:Aurum);
                Box(track+Vector3.Back*.217f*s,new(2*x,.179f,.093f),s==1?Ice:Amber);
                if(Mid)for(int i=-3;i<=3;i++)
                {
                    var baseAt=track+Vector3.Right*i*1.82f;
                    Box(baseAt,new(.21f,.53f,.49f),i%3==0?Enamel:Alloy);
                    Box(baseAt+Vector3.Back*s*.241f,new(.39f,.22f,.12f),i==0?Red:Aurum);
                }
            }
            Box(new(0,y,0),new(.84f,1.19f,2.98f),ColdAlloy);
            if(style%3==2)Beam(left+Vector3.Down*.49f,right+Vector3.Down*.49f,.37f,Enamel);
            if(style%3==1)Box(new(0,y+.73f,0),new(4.13f,.51f,1.68f),Ivory);
        }
        private void Switchyard(int style,Color band)
        {
            Box(new(0,.34f,0),new(7.8f,.72f,4.36f),Slate);
            for(int s=-1;s<=1;s+=2)
            {
                var bay=new Vector3(0,.95f,2.17f*s);
                Box(bay,new(7.54f,1.08f,.8f),Enamel);
                Box(bay+Vector3.Back*s*.43f,new(7.34f,.54f,.095f),Ink);
                for(int j=-5;j<=5;j++)
                    Box(bay+new Vector3(j*.63f,.04f,s*.49f),new(.48f,.29f,.065f),j%3==0?Aurum:Azure);
                var tank=new Vector3(s*3.25f,.88f,0);
                Vessel(-1.61f,1.61f,.57f,tank,AlongZ,band);
                if(Mid)Lattice(tank,tank+Vector3.Up*(style%3+1.79f),.39f,.43f,4,band);
            }
        }
    }
}
