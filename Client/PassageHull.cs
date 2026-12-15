using Godot;
using System;

// Batch the entire rigid part into one mesh. Cabin glass, illuminated windows,
// painted metal and radiator cells each get a different response to the sun.
internal sealed class PassageHull : IDisposable
{
    private readonly SurfaceTool _mesh=new();
    private static readonly Color Shell=new("e2dfd4"),Hull=new("8f9faf"),Joint=new("354459"),
        Rail=new("657488"),Carbon=new("172237"),Copper=new("e08837"),Trim=new("f3bb66"),
        Light=new("fff3c4",.35f),Aqua=new("96fcff",.35f),Glass=new("183b58",.65f),
        Cells=new("224682",.65f),Grid=new("6186ab",.65f),Turquoise=new("41aaab");
    internal const float ShipNose=1.61f,PortLip=1.25f;

    private PassageHull()=>_mesh.Begin(Mesh.PrimitiveType.Triangles);
    public void Dispose()=>_mesh.Dispose();
    private void Point(Vector3 p,Vector3 n,Color c)
    {
        _mesh.SetNormal(n);_mesh.SetColor(c);_mesh.AddVertex(p);
    }
    private void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 n,Color tint)
    {
        if((b-a).Cross(c-a).Dot(n)>0)(b,d)=(d,b);
        Point(a,n,tint);Point(b,n,tint);Point(c,n,tint);
        Point(a,n,tint);Point(c,n,tint);Point(d,n,tint);
    }
    private void Cube(Vector3 o,Vector3 size,Color tint,Basis? axes=null)
    {
        var frame=axes??Basis.Identity;
        var x=frame.X*size.X/2;var y=frame.Y*size.Y/2;var z=frame.Z*size.Z/2;
        void Side(Vector3 n,Vector3 u,Vector3 v)
            =>Face(o+n-u-v,o+n+u-v,o+n+u+v,o+n-u+v,n.Normalized(),tint);
        Side(x,y,z);Side(-x,y,z);
        Side(y,x,z);Side(-y,x,z);
        Side(z,x,y);Side(-z,x,y);
    }
    private void Rod(Vector3 a,Vector3 b,float width,Color tint)
    {
        var d=(b-a).Normalized();
        var y=(Mathf.Abs(d.Y)<.93f?Vector3.Up:Vector3.Back).Cross(d).Normalized();
        Cube((a+b)/2,new(a.DistanceTo(b),width,width),tint,new Basis(d,y,d.Cross(y)));
    }
    private static Vector3 Polar(float a,float r)=>new(0,r*Mathf.Cos(a),r*Mathf.Sin(a));
    private void Drum(float from,float to,float r0,float r1,Color tint,float y=0,float z=0,int n=24)
    {
        var along=Vector3.Right;
        var a=new Vector3(from,y,z);var b=new Vector3(to,y,z);
        for(int k=0;k<n;k++)
        {
            float u=k*Mathf.Tau/n,v=(k+1)*Mathf.Tau/n;
            var p=a+Polar(u,r0);var q=a+Polar(v,r0);var r=b+Polar(v,r1);var s=b+Polar(u,r1);
            var normal=(Polar((u+v)*.5f,to-from)+along*(r0-r1)).Normalized();
            Face(p,q,r,s,normal,tint);
            Point(a,-along,tint);Point(p,-along,tint);Point(q,-along,tint);
            Point(b,along,tint);Point(r,along,tint);Point(s,along,tint);
        }
    }
    private void Rim(float x,float radius,float chord,float depth,Color col,int n)
    {
        for(int i=0;i<n;i++)
        {
            float a=Mathf.Tau*i/n;
            Cube(Polar(a,radius)+Vector3.Right*x,new(depth,chord,2.01f*radius*Mathf.Tan(Mathf.Pi/n)),col,
                new Basis(Vector3.Right,a));
        }
    }
    private void Windows(float x,float radius,int count,float length)
    {
        for(int i=0;i<count;i++)
        {
            float a=Mathf.Tau*i/count;
            var frame=new Basis(Vector3.Right,a);
            Cube(Polar(a,radius)+Vector3.Right*x,new(length+.026f,.025f,radius*.36f),Carbon,frame);
            Cube(Polar(a,radius+.014f)+Vector3.Right*x,new(length,.005f,radius*.24f),
                i%5==1?Glass:i%4==0?Aqua:Light,frame);
        }
    }
    // Photovoltaic faces with a visible frame on both sides. Their truss
    // stands clear of the rotating habitat and of the docking tunnel.
    private void Wing(Vector3 root,int sign,float w,float span,int banks,float rake)
    {
        var frame=new Basis(Vector3.Up,rake);
        var y=frame.Y*sign;var x=frame.X;var z=frame.Z;
        Rod(root,root+y*(span+.11f),.038f,Rail);
        for(int i=0;i<banks;i++)
        {
            float h=span/banks;
            var mid=root+y*(h*(i+.5f)+.07f);
            Cube(mid,new(w,.97f*h,.028f),Hull,frame);
            for(int s=-1;s<=1;s+=2)
            {
                var p=mid+z*(s*.016f);
                Cube(p,new(w-.03f,h*.91f,.007f),i%2==0?Cells:Glass,frame);
                for(int k=-3;k<=3;k++)
                    Cube(p+x*(k*w/8)+z*(s*.006f),new(k==0?.012f:.004f,h*.91f,.003f),Grid,frame);
                for(int k=-1;k<=1;k++)
                    Cube(p+y*(k*h*.23f)+z*(s*.006f),new(w-.04f,.005f,.003f),Grid,frame);
            }
        }
    }
    internal static ArrayMesh BuildShip(bool freight)
    {
        using var b=new PassageHull();
        var accent=freight?Turquoise:Copper;
        // From left to right: drive yoke, service module, solar mast, living
        // quarters (or cargo racks), cupola, docking collar.
        b.Drum(-1.245f,-1.10f,.302f,.32f,Joint);
        b.Drum(-1.12f,-.85f,.32f,.28f,Hull);
        b.Drum(-1.095f,-1.04f,.332f,.324f,accent);
        b.Drum(-.865f,-.63f,.288f,.285f,Joint);
        b.Drum(-.795f,-.755f,.294f,.294f,Trim);
        for(int i=0;i<6;i++)
        {
            float a=Mathf.Tau*i/6+.24f;
            var o=Polar(a,.195f);var h=Polar(a,.31f);
            b.Drum(-1.504f,-1.235f,.111f,.077f,Carbon,o.Y,o.Z,16);
            b.Drum(-1.482f,-1.460f,.115f,.111f,Rail,o.Y,o.Z,16);
            b.Drum(-1.515f,-1.501f,.078f,.092f,Aqua,o.Y,o.Z,16);
            b.Drum(-1.09f,-.815f,.062f,.067f,Rail,h.Y,h.Z,10);
            b.Drum(-.804f,-.10f,.068f,.068f,Shell,h.Y,h.Z,12);
            b.Drum(-.35f,-.303f,.073f,.073f,accent,h.Y,h.Z,12);
            b.Drum(-.101f,-.043f,.067f,.026f,Hull,h.Y,h.Z,12);
        }
        b.Drum(-.683f,-.11f,.259f,.257f,Hull);
        b.Drum(-.109f,.102f,.248f,.237f,Carbon);
        for(int s=-1;s<=1;s+=2)
        {
            b.Rod(new(-.61f,.1f*s,0),new(-.6f,.50f*s,0),.093f,Joint);
            b.Rod(new(-.32f,.31f*s,0),new(-.6f,.50f*s,0),.024f,Hull);
            b.Cube(new(-.60f,.482f*s,0),new(.126f,.158f,.123f),accent);
            b.Wing(new(-.60f,.499f*s,0),s,.61f,.99f,3,-.27f);
            b.Rod(new(.0f,.16f*s,0),new(.0f,.47f*s,0),.032f,Joint);
            b.Cube(new(.1f,.471f*s,0),new(.32f,.067f,.095f),Rail);
            b.Cube(new(.19f,.498f*s,0),new(.065f,.022f,.075f),Aqua);
        }
        b.Drum(-.025f,.144f,.24f,.36f,Hull);
        b.Drum(.123f,.904f,.35f,.35f,freight?Rail:Shell);
        for(int k=0;k<4;k++)
        {
            float x=.115f+k*.222f;
            b.Drum(x,x+.029f,.366f,.366f,k==0?accent:Rail);
            if(freight)
            {
                for(int i=0;i<8;i++)
                {
                    float a=i*Mathf.Tau/8;
                    var axis=new Basis(Vector3.Right,a);
                    b.Cube(Polar(a,.33f)+Vector3.Right*(x+.124f),new(.179f,.127f,.234f),
                        (i+k)%4==0?Trim:(i+k)%3==0?Shell:Turquoise,axis);
                }
            }
            else b.Windows(x+.12f,.35f,14,.124f);
        }
        b.Drum(.897f,.988f,.356f,.354f,accent);
        b.Drum(.987f,1.183f,.342f,.31f,Shell);
        b.Drum(1.119f,1.246f,.329f,.25f,Glass);
        b.Drum(1.235f,1.381f,.265f,.147f,Shell);
        b.Drum(1.371f,1.49f,.163f,.13f,Rail);
        b.Drum(1.461f,1.50f,.165f,.166f,Trim);
        b.Drum(1.498f,ShipNose,.124f,.137f,Carbon);
        b.Drum(1.565f,ShipNose-.012f,.147f,.147f,Shell);
        b.Drum(ShipNose-.011f,ShipNose,.09f,.09f,Joint);
        for(int i=0;i<8;i++)
        {
            float a=i*Mathf.Tau/8;
            b.Rod(Vector3.Right*1.082f+Polar(a,.346f),Vector3.Right*1.274f+Polar(a,.232f),.024f,Shell);
            b.Cube(Vector3.Right*1.158f+Polar(a,.316f),new(.03f,.012f,.092f),Aqua,new Basis(Vector3.Right,a));
        }
        return b._mesh.Commit();
    }
    internal static ArrayMesh BuildHub()
    {
        using var b=new PassageHull();
        b.Drum(-PortLip,-1.204f,.187f,.187f,Trim);
        b.Drum(-1.212f,-1.02f,.163f,.188f,Joint);
        b.Drum(-1.043f,-.83f,.249f,.245f,Shell);
        b.Drum(-.85f,-.42f,.182f,.194f,Rail);
        b.Drum(-.48f,-.25f,.287f,.298f,Turquoise);
        b.Drum(-.274f,.51f,.335f,.335f,Shell);
        b.Drum(.49f,.78f,.286f,.19f,Joint);
        b.Drum(.722f,1.64f,.214f,.213f,Shell);
        b.Drum(1.53f,1.68f,.258f,.269f,Copper);
        b.Drum(1.671f,1.84f,.25f,.181f,Hull);
        b.Drum(1.839f,2.42f,.065f,.024f,Rail);
        b.Drum(2.40f,2.463f,.048f,.032f,Aqua);
        b.Windows(-.956f,.25f,10,.084f);
        b.Windows(.323f,.336f,12,.147f);
        for(int i=0;i<6;i++)
        {
            float a=i*Mathf.Pi/3;
            var o=Polar(a,.338f);
            b.Drum(.683f,1.33f,.10f,.117f,Hull,o.Y,o.Z,12);
            b.Drum(.826f,.917f,.114f,.12f,Copper,o.Y,o.Z,12);
            b.Drum(1.33f,1.423f,.117f,.05f,Shell,o.Y,o.Z,12);
            b.Rod(new(-.79f,o.Y*.54f,o.Z*.54f),new(-.344f,o.Y*.96f,o.Z*.96f),.032f,Shell);
        }
        for(int s=-1;s<=1;s+=2)
        {
            b.Rod(new(1.36f,.25f*s,0),new(1.36f,2.34f*s,0),.073f,Hull);
            b.Rod(new(1.52f,.224f*s,0),new(1.36f,1.09f*s,0),.043f,Copper);
            b.Rod(new(1.65f,1.12f*s,0),new(1.25f,2.46f*s,0),.030f,Rail);
            for(int k=0;k<2;k++)
            {
                var baseAt=new Vector3(1.16f+.73f*k,.65f*s,-.08f*k);
                b.Wing(baseAt,s,.635f,1.94f,5,.18f);
            }
        }
        return b._mesh.Commit();
    }
    internal static ArrayMesh BuildHabitat()
    {
        using var b=new PassageHull();
        b.Rim(.015f,1.168f,.143f,.248f,Hull,56);
        b.Rim(-.058f,1.224f,.087f,.176f,Shell,56);
        b.Rim(.105f,1.22f,.058f,.07f,Copper,56);
        b.Rim(-.104f,1.105f,.064f,.068f,Turquoise,56);
        b.Rim(.042f,.818f,.042f,.096f,Joint,44);
        for(int i=0;i<12;i++)
        {
            float a=i*Mathf.Tau/12;
            var turn=new Basis(Vector3.Right,a);
            b.Rod(Polar(a,.276f),Polar(a,1.136f),i%3==0?.116f:.051f,Shell);
            b.Rod(Polar(a+.12f,.803f),Polar(a,1.141f),.022f,Rail);
            b.Rod(Polar(a-.12f,.803f),Polar(a,1.141f),.022f,Rail);
            b.Cube(Polar(a,1.174f),new(.372f,.231f,.191f),Joint,turn);
            b.Cube(Polar(a,1.198f)-Vector3.Right*.052f,new(.328f,.198f,.157f),i%3==0?Trim:Shell,turn);
            b.Cube(Polar(a,1.226f)-Vector3.Right*.219f,new(.024f,.057f,.139f),Aqua,turn);
            for(int k=1;k<6;k++)
            {
                float angle=a+.0872f*k;
                b.Cube(Polar(angle,1.158f)-Vector3.Right*.136f,new(.023f,.046f,.068f),
                    k==2 || k==4?Light:Glass,new Basis(Vector3.Right,angle));
            }
        }
        return b._mesh.Commit();
    }
    internal static ArrayMesh BuildScout()
    {
        using var b=new PassageHull();
        b.Drum(-.138f,.164f,.13f,.132f,Trim,0,0,8);
        b.Drum(.144f,.24f,.126f,.064f,Shell,0,0,8);
        b.Drum(.213f,.264f,.051f,.063f,Glass,0,0,12);
        b.Drum(-.22f,-.138f,.059f,.043f,Joint);
        for(int s=-1;s<=1;s+=2)b.Wing(new(0,.114f*s,0),s,.20f,.348f,2,.12f);
        return b._mesh.Commit();
    }
}
