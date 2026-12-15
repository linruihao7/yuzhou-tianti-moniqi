using Godot;

internal sealed partial class OrbitalModels
{
    private sealed partial class Geometry
    {
        private void Scaffold(int slot,int style)
        {
            float length=slot==0?3.5f:slot==4?1.11f:1.72f;
            float r=slot==0?.49f:.34f;
            var paint=WorksPaint(style);
            for(int i=0;i<4;i++)
            {
                var b=new Basis(Vector3.Up,(i+.5f)*Mathf.Pi/2);
                var p=b.Z*r;
                var q=b.X*r;
                Beam(p,p+b.Y*length,.043f,Alloy);
                if(Mid)
                    for(int k=0;k<3;k++)
                    {
                        float y=length*k/3;
                        Beam(p+b.Y*y,q+b.Y*(y+length/3),.025f,k==0?paint:Rib);
                        Beam(p+b.Y*(y+length/3),q+b.Y*(y+length/3),.034f,Alloy);
                    }
            }
            Ring(0,.067f,.23f,r+.01f,Rib);
            Ring(length-.067f,length,r*.71f,r+.01f,paint);
        }

        // All free ends terminate inside the same 1.80-unit shipping envelope.
        // Instruments and arrays attach to the exposed end after the locks close.
        private void Section(int slot,int style,int marks)
        {
            var trim=WorksPaint(style);
            Drum(0,.17f,.298f,.258f,Rib);
            Drum(.16f,.27f,.254f,.369f,Alloy);
            if(slot is 3 or 4)
            {
                float h=slot==3?1.36f:1.05f;
                Drum(.245f,.54f,.378f,.315f,Ivory);
                Drum(.52f,h,.116f,.122f,Slate);
                for(int k=0;k<4;k++)
                {
                    var axis=Polar((k+.5f)*Mathf.Pi/2);
                    Beam(axis*.26f+Vector3.Up*.49f,axis*.225f+Vector3.Up*h,.049f,Alloy);
                    if(Mid) Beam(axis*.26f+Vector3.Up*.49f,axis*.073f+Vector3.Up*h,.027f,Copper);
                }
                Drum(h-.16f,h-.04f,.243f,.233f,trim);
                Drum(h-.041f,h,.256f,.213f,Rib);
                return;
            }
            float end=slot==5?1.44f:1.59f;
            int sides=slot==6?12:slot==1?10:8;
            Color skin=slot==6?Moss:slot==5?SlateBlue:Ivory;
            Drum(.26f,end,.375f,.375f,skin,frame:new Basis(Vector3.Up,Mathf.Pi/sides),count:sides);
            if(slot==5)
            {
                Drum(1.4f,1.58f,.37f,.268f,Enamel);
                Mount(Vector3.Up*1.8f,Basis.Identity,1,()=>Collar(trim));
            }
            else
            {
                Drum(1.58f,1.73f,.376f,.248f,Alloy);
                Drum(1.726f,1.799f,.251f,.22f,slot==6?Moss:Rib);
            }
            if(!Mid)
            {
                if(slot==5)
                    for(int s=-1;s<=1;s+=2) Box(new(s*.65f,.79f,0),new(.73f,.97f,.45f),Enamel);
                return;
            }
            for(int k=0;k<sides;k++)
            {
                var b=new Basis(Vector3.Up,k*Mathf.Tau/sides);
                var a=b.Z*(.375f*Mathf.Cos(Mathf.Pi/sides));
                if(slot==6)
                {
                    // Curved rows of individually framed grow lights, with
                    // different glazing and pipework on the dark side.
                    for(int j=0;j<3;j++)
                    {
                        var p=a+b.Y*(.513f+.417f*j);
                        Box(p,new(.171f,.387f,.036f),j==0?Glass:Moss,b);
                        Box(p+b.Z*.019f,new(.114f,.302f,.009f),(j+k)%3==0?Moss:Mint,b);
                        if(Fine)
                            for(int m=-1;m<=1;m++) Box(p+b.Z*.027f+b.Y*(m*.094f),new(.157f,.015f,.009f),Moss,b);
                    }
                    Beam(a+b.X*.088f+b.Y*.25f,a+b.X*.088f+b.Y*1.59f,.032f,Enamel);
                    continue;
                }
                if(slot==5 && (k==2 || k==6))
                {
                    Beam(a+b.Y*.84f,b.Z*1.12f+b.Y*.84f,.227f,Rib);
                    for(int j=0;j<3;j++)
                    {
                        var p=b.Z*.755f+b.Y*(.454f+j*.392f);
                        Box(p,new(.51f,.326f,.711f),j==0?trim:Enamel,b);
                        Box(p+b.Z*.36f,new(.41f,.257f,.013f),Slate,b);
                        if(Fine)
                            for(int d=-1;d<=1;d++) Box(p+b.Z*.373f+b.X*(d*.118f),new(.06f,.218f,.021f),Rib,b);
                    }
                    continue;
                }
                float w=1.83f*.375f*Mathf.Sin(Mathf.Pi/sides);
                var o=a+b.Y*((.26f+end)*.5f);
                Box(o,new(w,end-.38f,.04f),k%3==0?Enamel:skin,b);
                if(slot==2 && (k&1)==1)
                {
                    Box(o+b.Z*.056f,new(w*.86f,.859f,.12f),Slate,b);
                    for(int m=-3;m<=3;m++)
                        Box(o+b.Z*.119f+b.Y*(m*.115f),new(w*.83f,.068f,.025f),m==-2?trim:Alloy,b);
                }
                else
                    for(int j=0;j<3;j++)
                    {
                        var p=o+b.Y*((j-1)*.295f)+b.Z*.026f;
                        Box(p,new(w*.73f,.167f,.028f),Dark,b);
                        Box(p+b.Z*.017f,new(w*.52f,.105f,.011f),((k+j+marks)&3)==0?Glass:k%2==0?Ice:Amber,b);
                    }
            }
            foreach(float y in new[]{.271f,end-.029f})
                Ring(y-.037f,y+.037f,.337f,.404f,y>.5f?Alloy:trim);
            if(slot==6)
                for(int j=0;j<2;j++)
                    Ring(.694f+j*.417f,.737f+j*.417f,.364f,.408f,Enamel);
            if(Fine)
            {
                // Record a stable construction seam on one face of each batch.
                var f=new Basis(Vector3.Up,((marks>>(slot*2))&7)*Mathf.Tau/sides);
                Box(f.Z*.408f+f.Y*.382f,new(.153f,.089f,.017f),Copper,f);
                for(int j=-1;j<=1;j++)
                    Box(f.Z*.419f+f.Y*.382f+f.X*(j*.042f),new(.018f,.067f,.012f),Ivory,f);
            }
        }

        private void Patch(bool broken,int slot,int marks)
        {
            float r=slot==0?.493f:.416f;
            float y=slot==0?2.31f:slot==3||slot==4?.37f:1.22f;
            for(int j=0;j<3;j++)
            {
                var b=new Basis(Vector3.Up,(j*2.09f+.19f*((marks>>slot)&3)));
                var p=b.Z*r+b.Y*y;
                Box(p,new(.276f,.33f,.077f),broken?Scorch:Ocher,b);
                for(int i=-1;i<=1;i++)
                {
                    var strip=b*new Basis(Vector3.Back,broken?.31f*i:0);
                    Box(p+b.X*(.081f*i)+b.Z*(broken?.124f:.044f),new(.056f,.327f,broken?.176f:.02f),
                        broken?(i==0?Dark:Copper):Alloy,strip);
                }
            }
        }

        private void FieldArray(int style,int marks)
        {
            // The X shaft rotates through the solar elevation. Keep all blade
            // roots outside the cargo corridor, even in the folded edge view.
            var trim=WorksPaint(style);
            float reach=2.91f+.057f*(marks%4);
            Drum(-.03f,.227f,.177f,.123f,trim,frame:AlongX);
            Beam(new(0,0,0),new(reach+.12f,0,0),.082f,Alloy);
            int leaves=style==1?3:style==4?5:4;
            float step=reach/leaves;
            for(int i=0;i<leaves;i++)
            {
                float x=.11f+step*(i+.5f);
                float width=style switch
                {
                    0=>1.51f,1=>i==0?.41f:1.03f,2=>1.74f-.31f*Mathf.Abs(i-1.5f),
                    3=>i%2==0?1.36f:1.81f,4=>i==4?.59f:1.06f,_=>2.05f-.227f*i
                };
                if(style is 0 or 3 or 4)
                {
                    for(int side=-1;side<=1;side+=2)
                        Panel(new(x,0,side*(width*.298f+.079f)),step-.05f,width*.55f,
                            Basis.Identity,i%2==0?Solar:SolarB);
                    Beam(new(x,0,-.23f),new(x,0,.23f),.042f,Rib);
                }
                else Panel(new(x,0,0),step-.041f,width,Basis.Identity,i%2==0?SolarB:Solar);
                if(Mid)
                {
                    for(int side=-1;side<=1;side+=2)
                        Beam(new(x-step*.45f,-.02f,side*width*.44f),new(x+step*.45f,-.062f,0),.023f,Rib);
                    Box(new(x,-.043f,0),new(.18f,.044f,.156f),trim);
                }
            }
        }

        private void Stator(bool front,int style)
        {
            // The non-rotating inner race is keyed to the axial pressure tube.
            // Leave the outer cargo racks and the clear docking bore untouched.
            var stripe=WorksPaint(style);
            Ring(-.196f,.196f,1.16f,1.226f,Rib,count:Mid?48:24);
            if(front)
            {
                Drum(-.4f,.164f,.267f,.31f,Enamel);
                Mount(Vector3.Up*.42f,Basis.Identity,1,()=>Collar(stripe));
            }
            for(int i=0;i<4;i++)
            {
                var axis=new Basis(Vector3.Up,Mathf.Pi*(.25f+.5f*i));
                Beam(axis.Z*.272f,axis.Z*1.184f,.146f,Alloy);
                if(!Mid) continue;
                for(int s=-1;s<=1;s+=2)
                    Beam(axis.Z*.373f+axis.Y*(s*.156f),axis.Z*1.178f,.057f,Enamel);
                Box(axis.Z*1.183f,new(.26f,.414f,.09f),stripe,axis);
            }
        }

        private void Crown(int tier,int style)
        {
            float r=tier==4?4.72f:tier==5?6.01f:7.1f;
            int n=tier==4?12:tier==5?24:36;
            Color paint=WorksPaint(style);
            Ring(-.24f,.24f,1.23f,1.42f,Alloy,count:Mid?48:24);
            Ring(-.093f,.093f,r-.18f,r+.17f,SlateBlue,count:n*2);
            for(int i=0;i<n;i++)
            {
                var b=new Basis(Vector3.Up,i*Mathf.Tau/n);
                var p=b.Z*r;
                if(i%(n/6)==0)
                {
                    Beam(b.Z*1.4f,p,.166f,Enamel);
                    if(Mid)
                    {
                        Beam(b.Z*1.29f+b.X*.31f,p,.075f,Rib);
                        Beam(b.Z*1.29f-b.X*.31f,p,.075f,Rib);
                    }
                }
                float length=2*(r-.29f)*Mathf.Tan(Mathf.Pi/n)*.94f;
                Box(p,new(length,.65f,.589f),i%4==0?paint:Enamel,b);
                if(!Mid) continue;
                Box(p+b.Y*.332f,new(length*.84f,.057f,.462f),i%2==0?Slate:Moss,b);
                Box(p+b.Z*.31f,new(length*.73f,.234f,.052f),Slate,b);
                for(int k=-2;k<=2;k++)
                    Box(p+b.Z*.342f+b.X*(k*length*.14f),new(length*.082f,.105f,.016f),k==1?Amber:Ice,b);
                if(Fine)
                    for(int s=-1;s<=1;s+=2)
                        Box(p+b.X*(s*length*.441f),new(.064f,.691f,.611f),Rib,b);
            }
        }

        private void Drydock(int style)
        {
            for(int j=0;j<6;j++)
            {
                var b=new Basis(Vector3.Up,Mathf.Tau*j/6);
                var p=b.Z*6.91f;
                Beam(b.Z*6.1f,p,.204f,Alloy);
                for(int s=-1;s<=1;s+=2)
                {
                    var a=p+b.X*(s*.48f);
                    Beam(p,a,.161f,Rib);
                    Beam(a,a+b.Y*1.95f,.124f,WorksPaint(style));
                    if(Mid)
                        for(int k=0;k<4;k++)
                            Box(a+b.Y*(k*.47f),new(.23f,.361f,.58f),Enamel,b);
                }
            }
        }

        private void District(int style,int marks)
        {
            for(int i=0;i<32;i++)
            {
                var b=new Basis(Vector3.Up,i*Mathf.Tau/32);
                float h=.56f+((marks>>(i%24))&7)*.174f;
                var p=b.Z*7.26f;
                if(i<16)
                {
                    Drum(0,h,.316f,.188f,Enamel,p,b*AlongZ);
                    if(Mid)
                        for(float j=.17f;j<h;j+=.25f)
                            Drum(j,j+.079f,.314f-.127f*j/h,.31f-.127f*j/h,i%2==0?Ice:Amber,p,b*AlongZ);
                }
                else
                {
                    Box(p+b.Z*.456f,new(.931f,1.047f,.9f),i%2==0?WorksPaint(style):SlateBlue,b);
                    for(int j=-1;j<=1;j++)
                        Box(p+b.Z*1.04f+b.X*(j*.31f),new(.17f,.863f,.33f),Alloy,b);
                }
            }
        }
    }
}
