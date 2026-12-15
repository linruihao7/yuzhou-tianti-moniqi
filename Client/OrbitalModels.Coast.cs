using Godot;

internal sealed partial class OrbitalModels
{
    private sealed partial class Geometry
    {
        // Local tangent frame of the launch site. The ring mesh falls below
        // the parent sphere at its rim, so there is no hanging water plane.
        private static float Sea(float x, float z) => Mathf.Sqrt(112f*112f-x*x-z*z)-112.23f;
        private void Coast()
        {
            var shore = new Color("75908a");
            var rock = new Color("596e70");
            int sectors = Fine ? 64 : Mid ? 40 : 24;
            int rings = Fine ? 13 : 9;
            var water = new Color("21858f", .5f);
            var deep = new Color("214d77", .5f);
            for (int i=0; i<=rings; ++i)
            {
                float radius = i*26f/rings;
                float y = Sea(radius,0) + (i==rings ? -.19f : .114f);
                for (int j=0; j<=sectors; ++j)
                {
                    var p = Polar(Mathf.Tau*j/sectors)*radius + Vector3.Up*y;
                    var n = (p+Vector3.Up*112.23f).Normalized();
                    float ripple = Mathf.Sin(p.Z*2+p.X*.66f)*.042f;
                    int here = _positions.Count;
                    Put(p,n,water.Lerp(deep,Mathf.Clamp((radius-3)/17+ripple,0,1)));
                    if (i==0 || j==0) continue;
                    int prev = here-sectors-1;
                    Triangle(prev,here,here-1);
                    if (i>1) Triangle(prev,here-1,prev-1);
                }
            }
            // A continuous raised strip under the road and the concrete apron.
            // Join the lower rock skirt to the actual waterline at both shores.
            (float x,float back,float front)[] strip = [
                (-13.2f,-.34f,1.43f),(-12,-1.34f,2.98f),(-8.85f,-1.72f,3.19f),
                (-7.3f,-2.2f,2.84f),(-4.85f,-2.24f,2.8f),(-3.29f,-1.6f,2.72f),
                (-2.61f,-2.84f,2.65f),(1.72f,-2.94f,2.67f),(2.94f,-2.67f,1.56f),
                (3.52f,-1.58f,.86f),(3.84f,-.74f,-.03f)];
            Vector3 Edge(int i, int s) => new(strip[i].x,-.046f,s<0 ? strip[i].back : strip[i].front);
            Vector3 Foot(Vector3 p, int s) => new(p.X,Sea(p.X,p.Z)-.26f,p.Z+s*.48f);
            for (int i=1; i<strip.Length; ++i)
            {
                Face(Edge(i-1,-1),Edge(i,-1),Edge(i,1),Edge(i-1,1), Vector3.Up,shore);
                for (int s=-1; s<=1; s+=2)
                {
                    var a=Edge(i-1,s); var b=Edge(i,s);
                    var n=(b-a).Cross(Foot(a,s)-a).Normalized();
                    Face(a,b,Foot(b,s),Foot(a,s),n*(-s),rock);
                    int blocks = Mathf.CeilToInt(a.DistanceTo(b)/.47f);
                    if (!Mid) continue;
                    for (int k=0; k<blocks; ++k)
                    {
                        var p=a.Lerp(b,(k+.5f)/blocks);
                        float yaw=Mathf.Atan2(a.Z-b.Z,b.X-a.X);
                        var axis=new Basis(Vector3.Up,yaw);
                        Box(p+axis.Z*(s*.04f),new(a.DistanceTo(b)/blocks-.012f,.118f,.168f),
                            (i+k)%3==0 ? Alloy : new Color("9caba6"),axis);
                        var toe=p+axis.Z*(s*.267f);
                        toe.Y=Sea(toe.X,toe.Z)+.093f;
                        Box(toe,new(.47f,.317f,.372f), (i+k)%2==0 ? rock : Rib,
                            axis*new Basis(Vector3.Right,.44f*s)*new Basis(Vector3.Up,k*.81f));
                    }
                }
            }
            for (int s=-1; s<=1; s+=2)
            {
                int i=s<0 ? 0 : strip.Length-1;
                var a=Edge(i,-1);var b=Edge(i,1);
                Face(a,b,Foot(b,1),Foot(a,-1),Vector3.Right*s,rock);
            }

            // Set the centre of the recovery deck flush with the vehicle datum.
            var landing = new Vector3(-2.95f,0,3.8f);
            Drum(-.57f,0,1.167f,1.075f,Slate,landing,count:Sides);
            Ring(-.068f,.009f,.964f,1.088f,Alloy,landing,count:Sides);
            Ring(.001f,.009f,.786f,.846f,Yellow,landing,count:Sides);
            Box(new(-2.95f,-.061f,2.61f),new(.633f,.115f,.679f),Rib);
            for (int i=0; i<8; ++i)
            {
                var b=new Basis(Vector3.Up,i*Mathf.Pi/4);
                Box(landing+b.Z*.693f+b.Y*.006f,new(.063f,.012f,.139f),Ivory,b);
                if (Mid) Box(landing+b.Z*1.038f+b.Y*.018f,new(.131f,.029f,.063f),Amber,b);
            }
            Factory();
            Quay();
            // Outer headland and a separate bank of rocky islands.
            for (int i=0; i<9; ++i)
                Headland(-15.9f+3.57f*i,-12.1f+Mathf.Sin(i*2.3f)*1.77f,
                    3.21f+.59f*Mathf.Cos(i*1.3f),1.68f+1.16f*Mathf.Sin(i*1.43f+.14f),i);
            for (int i=0; i<4; ++i)
                Headland(12.2f+i*.82f,-4.6f+3.44f*i,2.89f,1.62f+.67f*Mathf.Cos(i*2.4f),i+17);
            if (!Fine) return;
            for (int i=0; i<157; ++i)
            {
                float x=16*Mathf.Cos(i*2.33f),z=10*Mathf.Sin(i*8.11f);
                if (z>-3.1f && z<3.2f && x<4) continue;
                var p=new Vector3(x,Sea(x,z)+.13f,z);
                Box(p,new(.18f+.25f*(1+Mathf.Sin(i)),.013f,.027f),
                    i%4==0 ? new Color("8dcad1") : new Color("5cabbc"),
                    new Basis(Vector3.Up,.16f*Mathf.Sin(i*5.24f))*new Basis(Vector3.Back,-x/112));
            }
        }

        private void Headland(float x,float z,float radius,float height,int seed)
        {
            int n=Mid ? 11 : 7;
            var centre=new Vector3(x,Sea(x,z),z);
            var summit=centre+new Vector3(radius*.24f,height,-radius*.17f);
            var shale=new Color("617d80");var moss=new Color("46756b");
            Vector3 Point(int i,float ring)
            {
                float a=Mathf.Tau*(i%n)/n;
                float r=radius*(1+.15f*Mathf.Cos(3*a+seed)+.1f*Mathf.Sin(4*a-seed));
                float h=ring==1 ? -1.06f : height*(.34f+.17f*Mathf.Cos(a*4+seed));
                return centre + new Vector3(r*ring*Mathf.Sin(a),h,r*ring*Mathf.Cos(a));
            }
            for (int k=0;k<n;k++)
            {
                var a=Point(k,1);var b=Point(k+1,1);
                var p=Point(k,.61f);var q=Point(k+1,.61f);
                Face(a,b,q,p,(b-a).Cross(p-a).Normalized(),shale);
                var normal=(q-p).Cross(summit-p).Normalized();
                int j=_positions.Count;
                var tint=moss.Lerp(shale,.38f+.3f*Mathf.Cos(seed+k));
                Put(p,normal,tint);Put(summit,normal,tint);Put(q,normal,tint);
                Triangle(j,j+1,j+2);
            }
        }

        private void Factory()
        {
            Box(new(-10.27f,-.077f,1.447f),new(3.04f,.143f,2.178f),Rib);
            Box(new(-10.463f,.722f,1.412f),new(2.72f,1.485f,2.282f),Enamel);
            Box(new(-10.463f,1.256f,1.412f),new(2.742f,.269f,2.308f),Teal);
            Box(new(-10.463f,1.492f,1.412f),new(2.92f,.115f,2.465f),Slate);
            Box(new(-9.089f,.558f,1.6f),new(.043f,1.119f,1.321f),Dark);
            Box(new(-8.988f,1.134f,1.6f),new(.371f,.073f,1.59f),Yellow);
            if (!Mid) return;
            for (int k=0;k<7;++k)
            {
                Box(new(-11.63f+k*.387f,1.246f,2.576f),new(.288f,.155f,.027f),Glass);
                Box(new(-9.057f,.076f+k*.151f,1.6f),new(.02f,.136f,1.277f),Rib);
            }
            for (int k=0;k<3;++k)
            {
                Box(new(-11.36f+k*.872f,1.589f,1.283f),new(.628f,.163f,1.476f),Alloy);
                Box(new(-11.36f+k*.872f,1.68f,1.283f),new(.54f,.028f,1.368f),Glass);
            }
        }

        private void Quay()
        {
            Box(new(-6.06f,-.065f,-.74f),new(2.51f,.074f,2.723f),Rib);
            var foot=new Vector3(-5.529f,0,-1.137f);
            Drum(-.045f,.144f,.392f,.35f,Slate,foot);
            Drum(.132f,.831f,.179f,.123f,Yellow,foot);
            Box(foot+new Vector3(0,.916f,.096f),new(.518f,.323f,.866f),Orange);
            Box(foot+new Vector3(.173f,1.139f,-.125f),new(.257f,.305f,.396f),Glass);
            Box(foot+new Vector3(.173f,1.313f,-.125f),new(.313f,.048f,.464f),Ivory);
            var tip=foot+new Vector3(.0f,1.92f,-2.346f);
            var joint=foot+new Vector3(0,1.026f,-.286f);
            var upper=foot+new Vector3(0,1.722f,.146f);
            Beam(joint,tip,.137f,Yellow);
            Beam(foot+Vector3.Up,upper,.094f,Slate);
            Beam(tip,upper,.029f,Slate);
            Beam(tip,tip-Vector3.Up*.881f,.016f,Black);
            Box(tip-Vector3.Up*.909f,new(.103f,.128f,.102f),Orange);
            for (int i=0; i<4; ++i)
            {
                var p=new Vector3(-8.411f+i*.93f,.156f,-.427f+(i%2)*.73f);
                Box(p,new(.856f,.394f,.461f),i%2==0 ? Teal : Orange);
                if (Mid)
                    for (int k=0; k<7; ++k)
                        Box(p+new Vector3(k*.121f-.363f,0,.232f),new(.029f,.379f,.018f),Alloy);
            }
            if (!Mid) return;
            for (int side=-1;side<=1;side+=2)
            {
                for (int i=0; i<6; ++i)
                {
                    var p=new Vector3(-8.51f+i*1.075f,0,1.6f+side*.743f);
                    Box(p,new(.653f,.107f,.091f),new Color("b3b5a6"));
                    if (side>0 || i%2!=0) continue;
                    Drum(-.056f,.508f,.031f,.028f,Slate,p);
                    Drum(.501f,.58f,.042f,.042f,Amber,p);
                }
                Beam(joint+Vector3.Right*(side*.139f),tip,.037f,Yellow);
            }
        }
    }
}
