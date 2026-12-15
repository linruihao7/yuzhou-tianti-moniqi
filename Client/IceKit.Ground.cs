using Godot;
using System;
using Form = IceKit.Form;

internal sealed partial class OrbitalModels
{
    private sealed partial class Geometry
    {
        internal void IceSurfacePart(Form form,int variant)
        {
            switch(form)
            {
                case Form.Descent: IcePlatform(variant); break;
                case Form.Shoe:
                    Drum(0,.07f,.31f,.31f,Rib);
                    Drum(.07f,.164f,.31f,.127f,Foil);
                    Drum(.154f,.232f,.119f,.103f,Slate);
                    break;
                case Form.Piston: case Form.Stay: case Form.Link:
                    // Y is normalized along a telescoping member. The sockets,
                    // cylinder, boot and piston stay coaxial at every extension.
                    float r=form==Form.Piston?.103f:form==Form.Stay?.043f:.054f;
                    Drum(0,1,r*.64f,r*.64f,Alloy,count:8);
                    Drum(.01f,.65f,r,r,form==Form.Stay?Slate:Ochre,count:8);
                    if(Mid)
                    {
                        Drum(.045f,.11f,r*1.29f,r*1.29f,Slate,count:8);
                        Drum(.56f,.68f,r*1.22f,r*1.22f,Foil,count:8);
                        Drum(.91f,1.01f,r*1.18f,r*1.18f,Rib,count:8);
                    }
                    break;
                case Form.Door:
                    Box(new(0,-.47f,0),new(.084f,.94f,1.82f),Ivory);
                    Box(new(.046f,-.42f,0),new(.024f,.61f,1.49f),Slate);
                    if(Mid) for(int i=-2;i<=2;i++)
                        Box(new(.061f,-.42f,i*.28f),new(.034f,.56f,.238f),i==0?Ochre:Alloy);
                    Beam(new(0,0,-1),new(0,0,1),.093f,Foil);
                    break;
                case Form.Ascent: ReturnCanister(); break;
                case Form.Seal:
                    Drum(-.12f,.13f,.147f,.147f,Ochre);
                    Ring(.081f,.126f,.145f,.171f,Alloy);
                    Drum(.128f,.17f,.133f,.115f,Ice);
                    break;
                case Form.Sample:
                    Drum(-.148f,.148f,.072f,.072f,Ice);
                    Drum(.114f,.17f,.093f,.093f,Yellow);
                    Drum(-.17f,-.114f,.093f,.093f,Copper);
                    break;
                case Form.Ruin:
                    Drum(-.67f,.27f,1.34f,1.14f,Scorch,count:7);
                    for(int i=0;i<9;i++)
                    {
                        var b=new Basis(Vector3.Up,Mathf.Tau*i/9);
                        var d=b*new Basis(Vector3.Right,i%2==0?.84f:-.47f);
                        Box(b.Z*(.96f+.16f*(i%3)),new(.57f,1.43f,.22f),i%2==0?Rib:Ochre,d);
                        Beam(b.Z*.48f,b.Z*1.78f+b.Y*(.15f*(i%4)),.093f,Carbon);
                    }
                    Drum(.17f,.72f,.58f,.44f,Scorch,count:8);
                    break;
                case Form.Buggy: IceCrawler(); break;
                case Form.Tyre: IceWheel(); break;
                case Form.Turret:
                    Drum(-.065f,.06f,.128f,.128f,Foil);
                    Box(new(0,.159f,0),new(.242f,.204f,.493f),Enamel);
                    Box(new(.117f,.168f,0),new(.049f,.179f,.456f),Carbon);
                    foreach(int s in new[]{-1,1})
                    {
                        var o=new Vector3(0,.168f,s*.121f);
                        Ring(.14f,.231f,.058f,.089f,Ochre,o,AlongX);
                        Drum(.135f,.204f,.061f,.061f,Lens,o,AlongX);
                    }
                    break;
                case Form.Drill:
                    Drum(0,.235f,.022f,.048f,Alloy);
                    Drum(.186f,.425f,.083f,.083f,Slate);
                    Drum(.27f,.39f,.09f,.09f,Apricot);
                    if(Mid) for(int i=0;i<4;i++)
                        Drum(.035f+i*.034f,.05f+i*.034f,.037f,.045f,Copper,count:7);
                    break;
                default: throw new ArgumentOutOfRangeException(nameof(form));
            }
        }
        private void IcePlatform(int style)
        {
            // The rover is slung in the open bay. Arch clear height is 1.85 m.
            Drum(1.85f,2.06f,1.49f,1.56f,Carbon,count:8);
            Drum(2.04f,2.68f,1.56f,1.48f,GoldClad,count:8);
            Drum(2.68f,2.84f,1.51f,1.37f,Porcelain,count:8);
            Drum(2.8f,3.15f,.78f,.69f,Rib);
            Ring(3.06f,3.18f,.55f,.79f,Ochre);
            for(int s=-1;s<=1;s+=2)
            {
                for(int t=-1;t<=1;t+=2)
                {
                    var o=new Vector3(.98f*s,2.28f,.98f*t);
                    Box(o,new(.44f,.78f,.44f),Rib);
                    Drum(.34f,.56f,.244f,.219f,Ivory,o);
                    Drum(-.62f,-.31f,.26f,.132f,Carbon,o);
                    Ring(-.64f,-.58f,.223f,.288f,Copper,o);
                    Box(o+new Vector3(.195f*s,.36f,.156f*t),new(.154f,.103f,.176f),Ice);
                }
                var tank=new Vector3(0,2.33f,s*1.39f);
                Drum(-.72f,.72f,.31f,.31f,Enamel,tank,AlongX);
                for(int t=-1;t<=1;t+=2)
                {
                    Ring(-.056f,.056f,.292f,.333f,Orange,tank+new Vector3(t*.52f,0,0),AlongX);
                    Beam(new(1.17f,1.98f,.65f*t),new(1.28f,1.94f,.93f*t),.108f,Slate);
                }
                if(Mid)
                {
                    var p=new Vector3(s*1.46f,2.37f,0);
                    Box(p,new(.15f,.45f,.78f),Carbon);
                    for(int i=-3;i<=3;i++)
                        Box(p+new Vector3(.08f*s,0,.096f*i),new(.054f,.37f,.072f),Alloy);
                }
                var post=new Vector3(-1.19f,2.58f,.75f*s);
                Mast(post,post+Vector3.Up*(s>0?1.49f:1.03f),.073f);
                if(s>0)
                    Dish(post+Vector3.Up*1.49f,new Basis(Vector3.Right,.69f),2.21f);
                else
                    Drum(1,1.24f,.094f,.072f,Amber,post);
            }
            for(int i=0;i<2+style;i++)
                Box(new(.31f-i*.3f,2.89f,1.13f),new(.25f,.19f,.3f),i%2==0?Teal:Ivory);
        }
        private void ReturnCanister()
        {
            // Lower heat shield, detachable ascent body and upper capture ring.
            Drum(0,.15f,.58f,.74f,Carbon);
            Drum(.14f,.24f,.75f,.75f,Copper);
            Drum(.22f,.92f,.735f,.53f,Porcelain);
            Drum(.87f,1.16f,.56f,.46f,Ochre);
            Drum(1.15f,1.44f,.44f,.32f,Alloy);
            Drum(1.42f,1.52f,.345f,.345f,Slate);
            Ring(1.52f,1.62f,.254f,.387f,Foil);
            if(Mid) for(int i=0;i<8;i++)
            {
                var b=new Basis(Vector3.Up,Mathf.Tau*i/8);
                var d=b*new Basis(Vector3.Right,-.28f);
                Box(b.Z*.61f+b.Y*.717f,new(.23f,.216f,.048f),i%2==1?Slate:Cerulean,d);
                Box(b.Z*.525f+b.Y*1.02f,new(.19f,.065f,.047f),i%3==0?Ice:Rib,d);
            }
        }
        private void IceCrawler()
        {
            Box(new(0,.574f,0),new(1.43f,.206f,.953f),Slate);
            Box(new(-.039f,.763f,0),new(1.434f,.244f,1.04f),GoldClad);
            Box(new(0,.92f,0),new(1.59f,.073f,1.123f),Ivory);
            Panel(new(-.354f,.971f,0),.816f,.96f,Basis.Identity,Solar);
            Drum(.946f,1.3f,.063f,.05f,Alloy,new(.375f,0,0));
            Drum(.944f,1.046f,.096f,.092f,Ochre,new(.375f,0,0));
            Box(new(.719f,.739f,0),new(.106f,.196f,.93f),Carbon);
            for(int s=-1;s<=1;s+=2)
            {
                Box(new(.778f,.773f,.36f*s),new(.039f,.103f,.16f),Ice);
                Box(new(.27f,.81f,.53f*s),new(.48f,.136f,.046f),Enamel);
                Box(new(.29f,.84f,.559f*s),new(.24f,.043f,.02f),Ochre);
                if(Mid)
                {
                    Box(new(-.427f,.755f,.548f*s),new(.55f,.194f,.08f),Carbon);
                    for(int j=0;j<6;j++) Box(new(-.65f+j*.092f,.763f,.593f*s),new(.053f,.154f,.033f),Alloy);
                }
            }
            Mast(new(-.57f,.94f,-.48f),new(-.61f,1.35f,-.52f),.025f);
            Dish(new(-.61f,1.35f,-.52f),new Basis(Vector3.Right,-.55f),.71f);
            Drum(-.138f,.138f,.099f,.099f,Ochre,new(.748f,.75f,0),AlongZ);
        }
        private void IceWheel()
        {
            // The tyre envelope is exactly 0.28 m. Inlaid lugs and the spokes
            // are asymmetric so a static hub is distinguishable from a rolling rim.
            int n=Fine?48:Mid?24:12;
            Ring(-.092f,.092f,.188f,.28f,Carbon,default,AlongZ,n);
            Drum(-.073f,.073f,.081f,.081f,Foil,default,AlongZ);
            for(int s=-1;s<=1;s+=2)
            {
                var b=s>0?AlongZ:AlongZ.Transposed();
                Ring(.083f,.105f,.163f,.204f,Alloy,default,b,n);
                Drum(.06f,.128f,.082f,.062f,Ochre,default,b);
                for(int i=0;i<7;i++)
                {
                    var d=new Basis(Vector3.Back,Mathf.Tau*i/7);
                    Beam(d.X*.047f+b.Y*.048f,d.X*.178f+d.Y*.029f+b.Y*.094f,.034f,i==0?Ochre:Enamel);
                }
            }
            if(Mid)
                for(int i=0;i<24;i++)
                {
                    var a=new Basis(Vector3.Back,Mathf.Tau*i/24);
                    Box(a.Y*.266f,new(.034f,.018f,.198f),i%6==0?Alloy:Slate,a*new Basis(Vector3.Up,.33f));
                }
        }
    }
}
