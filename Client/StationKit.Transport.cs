using Godot;
using System;
using F = StationKit.Form;

internal sealed partial class OrbitalModels
{
    private sealed partial class Geometry
    {
        private void TransportPart(F form,int style,int variant)
        {
            Color paint=WorksPaint(style);
            switch(form)
            {
                case F.Ship:
                    // Nose at z=0, service rack above the keel and nozzle lips
                    // facing +Z. There is no persistent cruise flame.
                    Mount(Vector3.Zero,AlongZ,1,()=>
                    {
                        Drum(0,.081f,.223f,.224f,Alloy);
                        Drum(.08f,.17f,.223f,.159f,Dark);
                        Drum(.169f,.43f,.152f,.309f,Enamel);
                        Drum(.429f,.635f,.312f,.301f,SlateBlue);
                        Drum(.634f,.76f,.3f,.217f,paint);
                        Drum(.76f,1.793f,.142f,.142f,Rib);
                        Drum(1.79f,2.15f,.293f,.309f,Ivory);
                        if(Mid)
                        {
                            for(int j=0;j<8;j++)
                            {
                                var b=new Basis(Vector3.Up,j*Mathf.Pi/4);
                                Box(b.Z*.311f+b.Y*.521f,new(.19f,.103f,.018f),j==0?Ice:Glass,b);
                                Box(b.Z*.298f+b.Y*1.942f,new(.13f,.276f,.046f),j%2==0?Foil:Slate,b);
                            }
                        }
                    });
                    for(int s=-1;s<=1;s+=2)
                    {
                        Beam(new(.209f*s,.091f,.53f),new(.209f*s,.091f,1.958f),.096f,Alloy);
                        Box(new(.194f*s,.314f,1.239f),new(.073f,.159f,1.44f),Ocher);
                        for(int j=0;j<3;j++)
                        {
                            float z=.62f+j*.57f;
                            Beam(new(.19f*s,.1f,z),new(.195f*s,.328f,z),.054f,Rib);
                            if(Mid) Beam(new(.15f*s,.151f,z),new(.205f*s,.321f,z+.19f),.032f,Enamel);
                        }
                        Box(new(.455f*s,-.047f,1.713f),new(.629f,.035f,.427f),SlateBlue);
                        if(Mid)
                            for(int k=0;k<7;k++)
                                Box(new((.329f+.064f*k)*s,-.046f,1.713f),new(.039f,.052f,.405f),Enamel);
                    }
                    if(!Mid) Drum(2.128f,2.41f,.229f,.286f,Rib,frame:AlongZ);
                    else Mount(Vector3.Back*2.43f,AlongZ.Transposed(),1,()=>
                    {
                        for(int i=0;i<3;i++) Bell(Polar(i*Mathf.Tau/3)*.159f,.119f,.308f);
                    });
                    break;
                case F.Crates:
                    for(int j=0;j<3;j++)
                    {
                        var p=new Vector3(0,.634f,.698f+j*.461f);
                        Box(p,new(.582f,.465f,.418f),j==1?paint:Ivory);
                        if(Mid)
                        {
                            Box(p+Vector3.Up*.235f,new(.536f,.025f,.347f),Slate);
                            for(int s=-1;s<=1;s+=2) Box(p+Vector3.Right*(s*.185f),new(.051f,.508f,.435f),Alloy);
                        }
                    }
                    break;
                case F.Robot:
                    Box(Vector3.Zero,new(.397f,.23f,.294f),Enamel);
                    Box(new(0,.119f,0),new(.376f,.071f,.25f),paint);
                    Box(new(0,-.036f,.148f),new(.311f,.126f,.04f),Dark);
                    for(int s=-1;s<=1;s+=2)
                    {
                        Box(new(.107f*s,-.036f,.176f),new(.068f,.042f,.019f),Ice);
                        Drum(-.154f,.146f,.061f,.082f,Rib,new(.198f*s,0,0));
                        if(Mid) Box(new(.271f*s,.065f,0),new(.185f,.036f,.314f),Solar);
                    }
                    break;
                case F.Boom:
                    // The linkage runs 0..1 along local Y. Only its length
                    // changes, the pins and driving collars stay circular.
                    for(int s=-1;s<=1;s+=2)
                        Box(new(.043f*s,.5f,0),new(.044f,.913f,.044f),s>0?Alloy:paint);
                    Box(new(0,.284f,0),new(.114f,.374f,.094f),Foil);
                    if(Mid) Box(new(0,.679f,0),new(.048f,.476f,.051f),Dark);
                    break;
                case F.Elbow:
                    Drum(-.079f,.079f,.082f,.082f,Slate,frame:AlongX);
                    Drum(-.087f,.087f,.053f,.053f,Enamel,frame:AlongX);
                    break;
                case F.Hand:
                    Box(new(0,.033f,0),new(.197f,.069f,.154f),paint);
                    for(int s=-1;s<=1;s+=2)
                        Box(new(.107f*s,-.024f,0),new(.044f,.143f,.135f),Alloy);
                    break;
                case F.Suit:
                    // Feet on y=0. This is a single identified worker, never a
                    // crowd proxy. The faceplate looks towards local +Z.
                    for(int s=-1;s<=1;s+=2)
                    {
                        Beam(new(.019f*s,.087f,0),new(.023f*s,.019f,.004f),.03f,Ivory);
                        Box(new(.023f*s,.012f,.007f),new(.036f,.024f,.051f),Slate);
                        Box(new(.021f*s,.052f,.017f),new(.026f,.019f,.012f),Rib);
                    }
                    Drum(.076f,.14f,.042f,.047f,Enamel,count:8);
                    Drum(.089f,.104f,.045f,.045f,paint,count:8);
                    Box(new(0,.117f,-.038f),new(.066f,.081f,.042f),Alloy);
                    Drum(.14f,.185f,.049f,.044f,Ivory,count:10);
                    Drum(.184f,.205f,.045f,.024f,Ivory,count:10);
                    Box(new(0,.17f,.037f),new(.067f,.044f,.027f),new Color("be742d",.49f));
                    break;
                case F.Sleeve:
                    Beam(Vector3.Zero,new(.004f,-.037f,.013f),.029f,Ivory);
                    Beam(new(.004f,-.037f,.013f),new(.003f,-.054f,.052f),.026f,Enamel);
                    Box(new(.003f,-.054f,.052f),Vector3.One*.027f,Rib);
                    break;
                default: throw new ArgumentOutOfRangeException(nameof(form));
            }
        }
    }
}
