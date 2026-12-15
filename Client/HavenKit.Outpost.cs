using Godot;
using System;
using HF=HavenKit.Form;

internal sealed partial class OrbitalModels
{
    private sealed partial class Geometry
    {
        internal void HavenOutpost(HF form,int style,int variant)
        {
            var band=WorksPaint(style);
            switch(form)
            {
                case HF.Liner:case HF.Freighter:
                    Orbiter(form==HF.Liner,band);break;
                case HF.Freight:
                    for(int i=-1;i<=1;i++)Hold(new Vector3(i*.79f,.96f,0),new(.76f,.73f,1.34f),
                        variant==1?Teal:Safety,Basis.Identity);break;
                case HF.Cradle: Nursery(style);break;
                case HF.Canopy: Cushion(new(0,.13f,0),new(.166f,.132f,.106f),Ice,true);break;
                case HF.Suit:
                    ResidentSuit(band);
                    if(Mid)
                    {
                        Box(new(0,.123f,.042f),new(.053f,.022f,.015f),Slate);
                        for(int j=0;j<4;j++)
                            Box(new(-.019f+j*.013f,.124f,.052f),new(.008f,.008f,.006f),j==variant?Amber:Ice);
                        Ring(.141f,.148f,.042f,.052f,Dark);
                        Box(new(.039f,.169f,0),new(.026f,.035f,.041f),Rib);
                        if(Fine)Box(new(-.011f,.186f,.052f),new(.033f,.004f,.002f),Foil);
                    }
                    break;
                case HF.Sleeve:TransportPart(StationKit.Form.Sleeve,style,0);break;
                case HF.Ground:case HF.GroundIce:
                    GreySail(ForgeKit.Strata.From(style));
                    if(form==HF.GroundIce)
                    {
                        var blue=new Color("9db9cb");
                        for(int i=0;i<_colors.Count;i++)_colors[i]=_colors[i].Lerp(blue,.57f);
                    }
                    break;
                case HF.Foot:ForgePart(ForgeKit.Form.Foundation,0);break;
                case HF.Leg:ForgePart(ForgeKit.Form.Strut,0);break;
                case HF.Base:
                    Box(Vector3.Down*.23f,new(22.61f,.46f,16.34f),Rib);
                    for(int side=-1;side<=1;side+=2)
                    {
                        Lattice(new(11.06f*side,-.31f,-8.12f),new(11.06f*side,-.31f,8.12f),.74f,.38f,12,Enamel);
                        Box(new(side*2.98f,.01f,-2.11f),new(.13f,.04f,10.64f),Foil);
                        Box(new(side*6.89f,.025f,6.32f),new(6.12f,.05f,.15f),Enamel);
                        Box(new(side*3.13f,.021f,-2.11f),new(.077f,.044f,10.64f),Dark);
                        for(int j=-4;j<=4;j++)
                        {
                            Box(new(side*2.56f,.018f,-2.15f+j*1.04f),new(.127f,.036f,.46f),Ivory);
                            Box(new(side*(6.89f+j*.59f),.021f,5.71f),new(.22f,.042f,.65f),Foil,new Basis(Vector3.Up,.46f));
                        }
                        for(int j=0;j<3;j++)
                        {
                            var edge=new Vector3(10.33f*side,.33f,j*3.75f-4.17f);
                            Box(edge,new(.67f,.66f,2.11f),Slate);
                            Box(edge+Vector3.Up*.35f,new(.73f,.126f,2.19f),AlloyBlue);
                            Box(edge+Vector3.Back*1.08f,new(.45f,.19f,.08f),Aurum);
                        }
                        for(int k=-4;k<=4;k++)
                        {
                            Box(new(k*2.33f,.068f,7.95f*side),new(.93f,.136f,.17f),k%2==0?Aurum:Ice);
                            Box(new(side*10.91f,.16f,k*1.88f),new(.21f,.32f,.32f),band);
                        }
                    }
                    var pad=new Vector3(0,0,4.04f);
                    Drum(0,.093f,3.21f,3.18f,Ink,pad,count:48);
                    Ring(.08f,.12f,2.66f,2.81f,Foil,pad,count:48);
                    Drum(.082f,.21f,.93f,.77f,Titanium,pad);
                    for(int j=0;j<12;j++)
                    {
                        var b=new Basis(Vector3.Up,j*Mathf.Pi/6);
                        Box(pad+b.Z*2.41f+b.Y*.113f,new(.3f,.051f,.29f),j%3==0?Ice:Frost,b);
                    }
                    if(Mid)for(int k=-3;k<=3;k++)
                    {
                        Box(new(-7.22f,.011f,k*2.01f),new(6.84f,.022f,.03f),Dark);
                        Box(new(7.22f,.011f,k*2.01f),new(6.31f,.022f,.03f),Dark);
                    }
                    break;
                case HF.Shed:
                    for(int side=-1;side<=1;side+=2)
                    {
                        for(int t=-1;t<=1;t+=2)
                            Beam(new(2.47f*side,0,1.11f*t),new(2.47f*side,2.02f,1.11f*t),.18f,Alloy);
                        Lattice(new(-2.44f,1.79f,1.11f*side),new(2.44f,1.79f,1.11f*side),.34f,.27f,6,band);
                        Box(new(2.49f*side,.82f,0),new(.12f,1.64f,2.15f),Pearl);
                    }
                    Box(new(0,2.07f,0),new(5.39f,.19f,2.79f),AlloyBlue);
                    Box(new(0,1.73f,1.31f),new(3.17f,.11f,.087f),Aurum);
                    break;
                case HF.Food:case HF.Case:
                    Hold(Vector3.Zero,new(1.124f,1.02f,.939f),form==HF.Food?Moss:Orange,Basis.Identity);break;
                case HF.Extractor:
                    for(int side=-1;side<=1;side+=2)
                    {
                        Lattice(new(side*2.27f,.06f,0),new(side*.91f,5.67f,0),.73f,1.26f,7,Safety);
                        Vessel(0,2.51f,.66f,new(side*1.48f,0,1.43f),Basis.Identity,Oxide);
                    }
                    Box(new(0,5.66f,0),new(2.61f,.73f,1.58f),Ivory);
                    Drum(.16f,5.82f,.43f,.28f,Copper);
                    Drum(0,1.1f,1.36f,.67f,CarbonSteel);
                    for(int j=0;j<6;j++)Drum(1.53f+j*.57f,1.69f+j*.57f,.58f,.52f,Alloy);
                    Box(new(0,6.11f,0),new(1.76f,.19f,.27f),Amber);break;
                case HF.Glasshouse:
                    for(int n=-1;n<=1;n++)
                    {
                        var row=new Vector3(n*1.91f,.85f,0);
                        Drum(-2.17f,2.17f,.89f,.89f,Celadon,row,AlongZ,12);
                        Box(new(n*1.91f,.33f,0),new(1.71f,.66f,4.46f),Pearl);
                        for(int j=-3;j<=3;j++)
                            Ring(j*.68f-.08f,j*.68f+.08f,.87f,.97f,j%2==0?Pearl:SeaLight,row,AlongZ,12);
                        Box(row+new Vector3(0,0,2.14f),new(.81f,.97f,.27f),OceanGlass);
                        Box(row+new Vector3(0,.23f,2.288f),new(.64f,.19f,.08f),Mint);
                    }
                    break;
                case HF.Sensor:
                    Drum(0,.91f,.27f,.23f,Alloy);
                    Dish(new(0,.9f,0),new Basis(Vector3.Right,.79f),11.43f);break;
                case HF.Shelter:case HF.Lab:case HF.Terminal:
                    Box(new(0,1.13f,0),new(4.8f,2.26f,3.79f),Pearl);
                    Box(new(0,1.47f,0),new(4.84f,.79f,3.84f),Ink);
                    Box(new(0,2.31f,0),new(5.08f,.18f,4.01f),band);
                    for(int j=-3;j<=3;j++)Box(new(j*.62f,1.45f,1.95f),new(.41f,.44f,.09f),j%2==0?Ice:Amber);
                    if(form==HF.Terminal)for(int side=-1;side<=1;side+=2)
                    {
                        var p=new Vector3(side*1.76f,2.43f,0);
                        Lattice(p,p+Vector3.Up*3.86f,.53f,.51f,5,Foil);
                        Box(p+Vector3.Up*3.94f,new(.7f,.35f,.89f),Amber);
                    }
                    break;
                default:throw new ArgumentOutOfRangeException(nameof(form),form,null);
            }
        }
        private void ResidentSuit(Color band)
        {
            for(int s=-1;s<=1;s+=2)
            {
                var hip=new Vector3(.019f*s,.091f,0);
                var knee=new Vector3(.021f*s,.057f,.004f);
                var foot=new Vector3(.023f*s,.019f,0);
                Beam(hip,knee,.031f,Pearl);
                Beam(knee,foot,.03f,Enamel);
                Box(new(.023f*s,.012f,.007f),new(.036f,.024f,.051f),Slate);
                Box(knee+Vector3.Back*.014f,new(.026f,.019f,.012f),Rib);
                if(!Mid)continue;
                Box(new(.023f*s,.003f,.007f),new(.037f,.006f,.052f),Ink);
                Box(new(.023f*s,.016f,.033f),new(.032f,.011f,.004f),AlloyBlue);
                Drum(.029f,.036f,.019f,.019f,band,foot-Vector3.Up*.019f,count:8);
                Box(knee+new Vector3(0,0,.021f),new(.016f,.009f,.003f),Alloy);
                var pad=new Vector3(.048f*s,.13f,0);
                Drum(-.013f,.014f,.023f,.019f,band,pad,AlongX,count:10);
            }
            Drum(.073f,.14f,.042f,.047f,Enamel,count:12);
            Drum(.088f,.102f,.046f,.046f,band,count:12);
            Box(new(0,.117f,-.038f),new(.066f,.081f,.042f),Alloy);
            Box(new(0,.086f,.041f),new(.026f,.014f,.011f),Ink);
            Drum(.137f,.154f,.046f,.047f,Rib,count:16);
            Drum(.149f,.165f,.048f,.052f,Ivory,count:16);
            Drum(.165f,.186f,.052f,.049f,Ivory,count:16);
            Drum(.186f,.201f,.049f,.037f,Ivory,count:16);
            Drum(.201f,.208f,.037f,.017f,Ivory,count:16);
            // Recessed visor, curved ceramic helmet and two opaque gold
            // glass ridges. They share the helmet frame in every camera.
            var visor=new Vector3(0,.174f,.037f);
            int first=_positions.Count;
            Drum(-.022f,.015f,.046f,.044f,Ink,visor,AlongZ,count:16);
            Drum(.015f,.021f,.041f,.037f,new Color("a45b25",.45f),visor,AlongZ,count:16);
            Drum(.021f,.026f,.037f,.026f,new Color("da8731",.45f),visor,AlongZ,count:16);
            for(int i=first;i<_positions.Count;i++)
            {
                var v=_positions[i];
                v.Y=visor.Y+(v.Y-visor.Y)*.62f;
                _positions[i]=v;
                var n=_normals[i];n.Y/=.62f;_normals[i]=n.Normalized();
            }
            if(!Mid)return;
            for(int s=-1;s<=1;s+=2)
            {
                var joint=new Vector3(s*.049f,.172f,.001f);
                Drum(-.009f,.009f,.018f,.018f,Slate,joint,AlongX);
                Drum(-.01f,.01f,.012f,.012f,Pearl,joint,AlongX);
                Box(new(.034f*s,.117f,.03f),new(.009f,.041f,.01f),band);
            }
            Box(visor+new Vector3(-.009f,.011f,.0264f),new(.021f,.004f,.0016f),Aurum);
            Box(visor+new Vector3(.009f,.011f,.0264f),new(.006f,.004f,.0016f),Aurum);
        }
        private void Orbiter(bool passenger,Color paint)
        {
            Drum(-2.83f,1.61f,.77f,.845f,Pearl,frame:AlongX,count:Sides);
            Drum(1.59f,2.18f,.85f,.96f,paint,frame:AlongX);
            Drum(2.18f,2.87f,.96f,.72f,Frost,frame:AlongX);
            Drum(2.86f,3.24f,.746f,.51f,OceanGlass,frame:AlongX);
            Drum(3.24f,3.46f,.51f,.31f,Ink,frame:AlongX);
            Ring(3.39f,3.53f,.24f,.39f,Foil,frame:AlongX);
            Drum(-1.11f,-.49f,.49f,.64f,Slate);
            Mount(Vector3.Down*HavenKit.FerryFoot,new Basis(Vector3.Right,Mathf.Pi),1.44f,()=>Collar(Alloy));
            Drum(-3.04f,-2.47f,.91f,.87f,Rib,frame:AlongX);
            Ring(-2.69f,-2.58f,.86f,.917f,Copper,frame:AlongX);
            Ring(-2.25f,-2.13f,.76f,.837f,AlloyBlue,frame:AlongX);
            Ring(1.25f,1.36f,.76f,.869f,AlloyBlue,frame:AlongX);
            if(Mid)for(int side=-1;side<=1;side+=2)
            {
                var seat=new Vector3(-.11f,.64f,side*.56f);
                Beam(seat+Vector3.Left*1.24f,seat+Vector3.Right*1.48f,.096f,AlloyBlue);
                Box(new(-2.06f,.42f,side*.63f),new(.57f,.23f,.17f),Titanium);
                for(int i=-1;i<=1;i++)
                    Box(new(-2.07f+.131f*i,.42f,side*.721f),new(.078f,.171f,.03f),Ink);
                for(int i=-3;i<=3;i++)
                    Box(new(i*.39f,-.49f,side*.628f),new(.344f,.126f,.12f),i==-3?paint:Alloy);
                Box(new(-1.92f,.21f,2.39f*side),new(.41f,.063f,.22f),Slate);
            }
            for(int n=0;n<3;n++)
            {
                var p=new Basis(Vector3.Right,n*Mathf.Tau/3).Z*.53f;
                Sweep(-3.76f,.442f,-2.98f,.19f,AlloyBlue,Small,p,AlongX);
                Sweep(-2.98f,.14f,-3.76f,.37f,Black,Small,p,AlongX);
                Ring(-3.8f,-3.68f,.375f,.47f,Copper,p,AlongX);
            }
            for(int sign=-1;sign<=1;sign+=2)
            {
                Box(new(-1.89f,.03f,1.44f*sign),new(1.31f,.136f,1.78f),Cobalt);
                Box(new(-1.92f,.05f,2.39f*sign),new(1.47f,.31f,.28f),Enamel);
                Box(new(-1.41f,.08f,2.54f*sign),new(.31f,.16f,.12f),sign>0?Red:Ice);
                if(Mid)for(int j=-3;j<=3;j++)
                    Box(new(-1.9f+j*.17f,.112f,1.46f*sign),new(.122f,.04f,1.69f),AlloyBlue);
                if(passenger)
                {
                    Box(new(.33f,.07f,.78f*sign),new(2.74f,.61f,.14f),Ink);
                    for(int k=-3;k<=3;k++)
                    {
                        var point=new Vector3(.33f+k*.36f,.117f,.857f*sign);
                        Box(point,new(.246f,.312f,.07f),k%3==0?Ice:Aurum);
                        if(Fine)Box(point+Vector3.Up*.197f,new(.31f,.053f,.16f),Alloy);
                    }
                }
                else
                {
                    Lattice(new(-1.72f,.09f,.82f*sign),new(1.44f,.06f,.82f*sign),.38f,.19f,6,paint);
                    Vessel(-1.18f,1.21f,.263f,new(0,-.46f,.74f*sign),AlongX,paint);
                }
            }
            if(Mid)for(int i=0;i<8;i++)
            {
                var b=new Basis(Vector3.Right,i*Mathf.Pi/4);
                var t=b.Z*.93f+Vector3.Right*2.44f;
                Box(t,new(.39f,.45f,.062f),Ink,b);
                Box(t+b.Z*.037f,new(.31f,.39f,.041f),Lens,b);
            }
        }
    }
}
