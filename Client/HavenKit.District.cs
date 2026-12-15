using Godot;
using System;

internal sealed partial class OrbitalModels
{
    private sealed partial class Geometry
    {
        // The local floor is radially outward. A seated observer looks along
        // the wheel's positive axle, through pressure glass on the same frame.
        private void Promenade(Color band,int index)
        {
            Box(new(0,-.067f,.534f),new(4.26f,.134f,1.37f),Slate);
            Box(new(0,.002f,1.046f),new(4.06f,.005f,.037f),Foil);
            for(int i=-4;i<=4;i++)
            {
                Box(new(.44f*i,.002f,.71f),new(.004f,.005f,.819f),Ink);
                Box(new(.44f*i,.002f,1.122f),new(.21f,.005f,.024f),Ivory);
            }
            Box(new(0,.68f,.132f),new(4.05f,1.39f,.146f),Ink);
            Box(new(0,1.42f,.24f),new(4.2f,.126f,.64f),Pearl);
            Box(new(0,1.34f,.38f),new(4.07f,.08f,.12f),band);
            for(int j=-3;j<=3;j++)
            {
                float x=j*.568f;
                var pane=(j+index)%3==0?new Color("5dcae3",.21f):new Color("f1b876",.21f);
                Box(new(x,.737f,.213f),new(.492f,.964f,.056f),pane);
                Box(new(x,.976f,.252f),new(.51f,.049f,.054f),Slate);
                Box(new(x,.744f,.255f),new(.033f,.995f,.041f),Rib);
                Box(new(x,.22f,.284f),new(.54f,.093f,.129f),Alloy);
                Box(new(x,.087f,1.18f),new(.021f,.176f,.029f),Alloy);
                if(!Mid)continue;
                Box(new(x,1.182f,.283f),new(.55f,.107f,.101f),Pearl);
                Box(new(x,-.074f,1.228f),new(.4f,.058f,.02f),j==0?Amber:Ice);
                if(!Fine)continue;
                for(int k=0;k<5;k++)
                    Box(new(x,.311f+.029f*k,.25f),new(.487f,.009f,.015f),AlloyBlue);
            }
            Box(new(0,.176f,1.18f),new(4.04f,.022f,.027f),AlloyBlue);
            for(int s=-1;s<=1;s+=2)
            {
                Box(new(s*2.02f,.62f,.292f),new(.137f,1.54f,.311f),Pearl);
                Beam(new(s*2.021f,0,1.11f),new(s*2.021f,1.29f,.34f),.086f,Alloy);
                Box(new(s*2.02f,.67f,.459f),new(.087f,.57f,.033f),band);
                for(int i=0;i<3;i++)
                    Box(new(s*2.032f,.56f+.093f*i,.481f),new(.047f,.048f,.024f),i<=index?Ice:Ink);
            }
        }
        private void DistrictTowers(Color band,int row)
        {
            // A residential crescent opposite its industrial heat sinks.
            for(int s=-1;s<=1;s+=2)
            {
                int n=(row+(s+1))%5;
                float h=1.84f+n*.6f;
                var p=new Vector3(s*.93f,0,1.07f);
                if(n%2==0)
                {
                    Box(p+Vector3.Back*(h*.5f),new(1.58f,1.84f,h),n==0?AlloyBlue:Ivory);
                    for(float z=.4f;z<h-.16f;z+=.44f)
                    {
                        Box(p+Vector3.Back*z,new(1.616f,1.879f,.22f),Ink);
                        if(!Mid)continue;
                        for(int k=-1;k<=1;k++)
                            Box(p+new Vector3(.41f*k,.95f,z),new(.29f,.047f,.125f),k==0?Aurum:Ice);
                    }
                    Box(p+Vector3.Back*h,new(1.42f,1.61f,.275f),band);
                }
                else
                {
                    Drum(0,h,.91f,.56f,Pearl,p,AlongZ,count:10);
                    for(float z=.43f;z<h-.12f;z+=.46f)
                    {
                        float r=.93f-z*.35f/h;
                        Drum(z,z+.2f,r,r-.015f,OceanGlass,p,AlongZ,count:10);
                        if(Mid)Drum(z,z+.061f,r+.019f,r+.019f,Ice,p,AlongZ,count:10);
                    }
                    Drum(h-.19f,h+.17f,.63f,.46f,band,p,AlongZ);
                }
                if(Mid)Beam(p+Vector3.Back*h,p+Vector3.Back*(h+.68f),.053f,Alloy);
            }
        }
        private void Outrigger(int style)
        {
            var paint=WorksPaint(style);
            switch(style)
            {
                case 0:
                    for(int s=-1;s<=1;s+=2)
                    {
                        Lattice(new(1.59f*s,0,1),new(1.59f*s,0,7.44f),.48f,.51f,6,Orange);
                        for(int j=0;j<3;j++)
                            Hold(new(.75f*s,0,2.34f+1.9f*j),new(1.45f,1.73f,1.76f),j==1?Frost:Safety,Basis.Identity);
                    }
                    Beam(new(-1.6f,0,7.35f),new(1.6f,0,7.35f),.27f,Foil);break;
                case 1:
                    Lattice(new(0,0,1),new(0,0,8.14f),.55f,.56f,8,Enamel);
                    for(int s=-1;s<=1;s+=2)
                    {
                        Vector3 p=new(s*3.28f,0,8.16f);
                        Beam(new(0,0,8.02f),p,.25f,Alloy);
                        Beam(new(0,0,5.79f),p,.14f,Foil);
                        Drum(-1.27f,1.29f,.79f,.77f,Pearl,p,AlongZ);
                        Ring(.82f,2.29f,.68f,.93f,Ink,p,AlongZ);
                        Drum(1.28f,1.49f,.686f,.686f,Lens,p,AlongZ);
                    }
                    break;
                case 2:
                    Beam(new(0,0,.97f),new(0,0,4.11f),.74f,Alloy);
                    Ring(-.55f,.55f,2.26f,3.02f,Moss,new(0,0,3.9f),count:Mid?48:16);
                    for(int i=0;i<8;i++)
                    {
                        var radial=Polar(i*Mathf.Pi/4);
                        var p=new Vector3(0,0,3.9f)+radial*2.69f;
                        if(i%2==0)Beam(new(0,0,3.9f),p,.23f,Enamel);
                        Drum(-.91f,.91f,.86f,.86f,Celadon,p,count:10);
                        Drum(.89f,1.08f,.86f,.72f,Pearl,p,count:10);
                        Drum(1.07f,1.29f,.71f,.39f,SeaLight,p,count:10);
                    }
                    break;
                case 3:
                    for(int s=-1;s<=1;s+=2)
                    {
                        var p=new Vector3(2.9f*s,0,5.8f);
                        Lattice(new(s*.96f,0,1),p,.88f,.85f,4,Foil);
                        Box(p,new(2.16f,1.12f,3.04f),Frost);
                        Box(p+Vector3.Up*.55f,new(1.66f,.19f,2.47f),Ink);
                        for(int j=-1;j<=1;j+=2)
                            Box(p+new Vector3(.78f*j,.69f,0),new(.125f,.133f,2.23f),Azure);
                        Ring(1.45f,1.95f,.39f,.69f,Foil,p,AlongZ);
                    }
                    break;
                case 4:
                    for(int k=-2;k<=2;k++)
                    {
                        var p=new Vector3(k*.79f,0,1.06f);
                        var joint=p+new Vector3(k*.36f,k%2==0?1.92f:-1.95f,2.44f);
                        var end=joint+new Vector3(k*.68f,k%2==0?-1.25f:1.25f,2.12f);
                        Beam(p,joint,.42f,Enamel);Beam(joint,end,.26f,CarbonSteel);
                        Drum(-.38f,.38f,.41f,.41f,paint,joint,AlongX);
                        Box(end,new(.84f,.73f,.93f),Alloy);
                        Box(end+Vector3.Back*.47f,new(.42f,.25f,.19f),Red);
                    }
                    break;
                default:
                    for(int s=-1;s<=1;s+=2)
                    {
                        var root=new Vector3(.74f*s,0,1);
                        var tip=new Vector3(4.02f*s,0,9.45f);
                        Beam(root,tip,.29f,Pearl);
                        for(int k=0;k<7;k++)
                        {
                            Vector3 p=root.Lerp(tip,(k+.5f)/7);
                            Box(p,new(2.9f+.31f*k,.139f,1.06f),k%2==0?Cobalt:AlloyBlue);
                            Box(p+Vector3.Up*.21f,new(2.21f+.27f*k,.15f,.96f),Frost);
                            Box(p+Vector3.Up*.33f,new(1.81f+.26f*k,.115f,.77f),SolarB);
                            Beam(p-Vector3.Up*.07f,p+Vector3.Up*.34f,.28f,Titanium);
                        }
                    }
                    break;
            }
        }
    }
}
