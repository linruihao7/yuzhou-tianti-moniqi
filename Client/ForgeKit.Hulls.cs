using Godot;
using System;
using FF=ForgeKit.Form;

internal sealed partial class OrbitalModels
{
    private sealed partial class Geometry
    {
        // The carrier and the ship under construction share a shipwright's
        // standards. Nose port x=+6.60, four cradle studs and a ventral hold.
        private void HullSection(FF id,int style)
        {
            var band=Foundry(style);
            if(id is FF.Keel or FF.Carrier)
            {
                Lattice(new(-4.58f,.54f,0),new(4.24f,.54f,0),.68f,1.57f,8,band);
                for(int s=-1;s<=1;s+=2)
                {
                    Beam(new(-4.41f,.87f,s*.83f),new(4.04f,.87f,s*.83f),.14f,Titanium);
                    Box(new(0,.18f,s*.92f),new(5.83f,.21f,.35f),Enamel);
                    for(int d=-1;d<=1;d+=2)
                    {
                        var point=new Vector3(d*3.24f,0,s*1.13f);
                        Beam(point+Vector3.Up*.75f,point-Vector3.Up*1.39f,.28f,Alloy);
                        Beam(point+Vector3.Up*.11f,point+new Vector3(-d*.76f,.71f,-s*.32f),.18f,Slate);
                        Drum(-1.52f,-1.32f,.31f,.23f,Dark,point,count:8);
                        if(Mid)Drum(-1.28f,-1.04f,.21f,.19f,band,point,count:8);
                    }
                }
                if(id==FF.Keel)return;
            }
            if(id is FF.Bridge or FF.Carrier)
            {
                // Prow deck with a recessed, continuous band of bridge windows.
                Drum(2.78f,3.32f,.98f,1.5f,Titanium,default,AlongX,10);
                Drum(3.3f,4.66f,1.52f,1.52f,Frost,default,AlongX,10);
                Drum(4.63f,4.93f,1.54f,1.54f,band,default,AlongX,10);
                Drum(4.92f,5.56f,1.48f,1.19f,CarbonSteel,default,AlongX,10);
                Drum(5.54f,6.1f,1.21f,.68f,Frost,default,AlongX,10);
                Drum(6.08f,6.42f,.67f,.52f,Dark,default,AlongX);
                Ring(6.34f,6.6f,.37f,.56f,Foil,default,AlongX);
                for(int i=0;i<10;i++)
                {
                    var b=new Basis(Vector3.Right,(i+.5f)*Mathf.Tau/10);
                    var gl=b*new Basis(Vector3.Up,-.421f);
                    Box(b.Z*1.313f+b.X*5.23f,new(.421f,.637f,.073f),i%3==0?Azure:Lens,gl);
                    if(!Mid)continue;
                    var p=b.Z*1.46f+b.X*3.99f;
                    Box(p,new(1.06f,.79f,.095f),i%4==2?band:Rib,b);
                    Box(p+b.Z*.063f,new(.94f,.71f,.062f),Enamel,b);
                    if(Fine)
                    {
                        Box(p+b.Z*.11f-b.X*.21f,new(.31f,.48f,.045f),Slate,b);
                        for(int j=-2;j<=2;j++)
                            Box(p+b.Z*.14f-b.X*.21f+b.Y*(.077f*j),new(.23f,.025f,.022f),Alloy,b);
                    }
                }
                var fairing=new Vector3(.11f,1.05f,0);
                Vessel(-2.83f,2.94f,.44f,fairing,AlongX,band);
                for(int j=0;j<=style%3;j++)
                {
                    var p=new Vector3(1.43f-.58f*j,1.25f,0);
                    Drum(.08f,.92f,.041f,.034f,Alloy,p,count:6);
                    Drum(.87f,.99f,.064f,.059f,Amber,p,count:6);
                }
                if(id==FF.Bridge)return;
            }
            if(id is FF.Drives or FF.Carrier)
            {
                int count=style%3+2;
                Drum(-4.94f,-3.35f,1.48f,1.37f,Enamel,default,AlongX,10);
                Drum(-4.97f,-4.43f,1.53f,1.53f,band,default,AlongX,10);
                for(int j=0;j<count;j++)
                {
                    var b=new Basis(Vector3.Right,Mathf.Tau*j/count);
                    var p=b.Z*.93f;
                    Drum(-5.54f,-4.91f,.31f,.58f,Rib,p,AlongX);
                    Sweep(-6.58f,.647f,-5.51f,.31f,CarbonSteel,Small,p,AlongX);
                    Sweep(-5.52f,.279f,-6.58f,.58f,Black,Small,p,AlongX);
                    Ring(-6.59f,-6.42f,.58f,.69f,Copper,p,AlongX);
                    if(Mid)for(int k=0;k<3;k++)
                    {
                        float x=-6.31f+.25f*k,r=.58f-.078f*k;
                        Ring(x,x+.058f,r-.04f,r+.047f,Titanium,p,AlongX);
                    }
                }
                for(int s=-1;s<=1;s+=2)
                {
                    for(int j=0;j<2+style%2;j++)
                    {
                        var a=new Basis(Vector3.Right,-s*(.11f+.41f*j));
                        var c=new Vector3(-3.91f,.15f,s*1.17f)+a.Z*s*1.04f;
                        Box(c,new(1.34f,.094f,2.32f),j==0?Cobalt:Rib,a);
                        if(Mid)for(int k=-3;k<=3;k++)
                            Box(c+a.X*(k*.18f)+a.Y*.053f,new(.098f,.044f,2.23f),Titanium,a);
                    }
                    Beam(new(-4.2f,.15f,s*1.25f),new(-4.2f,.15f,s*3.41f),.13f,Enamel);
                    Box(new(-4.19f,.15f,s*3.44f),new(.31f,.19f,.14f),s==1?Azure:Red);
                }
                return;
            }
            if(id==FF.Payload)
            {
                for(int s=-1;s<=1;s+=2)
                {
                    Vessel(-2.51f,2.51f,.66f,new(0,-.59f,.75f*s),AlongX,band);
                    if(Mid)for(int j=-1;j<=1;j++)
                        Box(new(j*1.34f,-.53f,1.421f*s),new(.73f,.32f,.13f),Copper);
                }
            }
            else if(id==FF.Load)
            {
                for(int s=-1;s<=1;s+=2)
                    Hold(new(s*1.206f,0,0),new(2.34f,1.29f,2.27f),s>0?band:Ocher,Basis.Identity);
            }
        }
        private void BuildingSlip(int style)
        {
            var band=Foundry(style);
            // Cantilever comb open in +X. No upright, servicing trolley or
            // overhead conduit crosses the envelope of the departing ship.
            for(int s=-1;s<=1;s+=2)
            {
                Lattice(new(-11.54f,-2.32f,4.24f*s),new(11.54f,-2.32f,4.24f*s),1.04f,.91f,12,band);
                Beam(new(-11.77f,-1.72f,4.24f*s),new(11.84f,-1.72f,4.24f*s),.18f,Alloy);
                for(int j=-2;j<=2;j++)
                {
                    float x=j*4.32f;
                    var v=new Vector3(x,-2.27f,4.24f*s);
                    if(j%2==0&&(s<0||j!=0))
                    {
                        var up=new Vector3(x,3.89f,4.78f*s);
                        Lattice(v,up,.59f,.68f,5,j==0?Frost:band);
                        Box(up,new(1.14f,.72f,.93f),Rib);
                        Box(up+Vector3.Up*.39f,new(.89f,.15f,.49f),Amber);
                        if(s<0)
                        {
                            var panel=new Vector3(x,2.04f,-6.92f);
                            Beam(v+Vector3.Up*3,panel,.24f,Foil);
                            for(int n=-1;n<=1;n++)
                                Mount(panel+Vector3.Right*n*1.34f,Basis.Identity,3,()=>Panel(default,.421f,1.43f,Basis.Identity,SolarB));
                        }
                    }
                    else if(j%2!=0)
                        Hold(v+new Vector3(0,-1.32f,s*.42f),new(3.22f,1.53f,1.66f),band,Basis.Identity);
                    if(s==1)Lattice(v,v+Vector3.Forward*8.48f,.72f,.64f,7,Rib);
                }
                for(int j=-1;j<=1;j+=2)
                {
                    var v=new Vector3(j*3.24f,-2.14f,s*1.13f);
                    Beam(v,new(j*3.24f,-2.14f,s*4.31f),.37f,Alloy);
                    Drum(0,.62f,.29f,.34f,band,v);
                }
                if(Mid)for(int i=-8;i<=8;i++)
                    Box(new(i*1.29f,-2.14f,4.82f*s),new(.36f,.16f,.21f),i%2==0?Azure:Amber);
            }
            Vessel(-10.33f,10.34f,1.09f,new(0,-3.45f,0),AlongX,band);
            for(int k=0;k<=style%3;k++)
                Vessel(-4.83f,4.83f,.56f,new(0,-4.44f,(k-1)*1.35f),AlongX,Copper);
        }
        private void TranslationCrane(Color band)
        {
            Lattice(new(0,3.84f,-4.79f),new(0,3.84f,4.79f),.69f,.71f,8,band);
            for(int s=-1;s<=1;s+=2)
            {
                var t=new Vector3(0,3.89f,4.78f*s);
                if(s<0)Beam(t,new(0,-1.67f,4.24f*s),.43f,Rib);
                Box(t,new(.91f,.94f,.91f),band);
                Box(t+Vector3.Right*.49f,new(.11f,.54f,.54f),Ivory);
            }
            Box(new(0,3.26f,0),new(1.32f,.61f,1.54f),Alloy);
            for(int j=-2;j<=2;j++)Box(new(j*.22f,2.93f,0),new(.094f,.17f,1.27f),j%2==0?Ice:Dark);
        }
    }
}
