using Godot;
using System;

internal sealed partial class ForgeKit
{
    // Datum Y=0 is the centre of mass frame. The polar cap is a regular half
    // metre grid so foundations can query the same diagonal as the rendered mesh.
    internal readonly record struct Strata(bool Moon,int Stage,int Seed)
    {
        internal float Radius=>Moon?58:28;
        internal const float Edge=18;
        internal static float PitRadius(float x,float z)
        {
            x-=1.3f;z-=1.2f;
            float a=Mathf.Atan2(x,z);
            return Mathf.Sqrt(x*x+1.31f*z*z)*(.973f+.066f*Mathf.Sin(3*a)+.037f*Mathf.Cos(5*a));
        }
        internal float Top(float x,float z)
        {
            float s=Seed*1.74f;
            float h=.48f*Mathf.Sin(.43f*x+.12f*z+s)+.31f*Mathf.Cos(.64f*z+.27f*x)
                +.19f*Mathf.Sin(.95f*x-.53f*z+s)+.087f*Mathf.Sin(2.54f*x+1.72f*z)+.07f*Mathf.Cos(3.09f*z-1.36f*x);
            float roll=.35f+Mathf.SmoothStep(6,18,Mathf.Max(Mathf.Abs(z),Mathf.Abs(x)));
            float crust=(Moon?.78f:1.39f)*h*roll;
            float r=PitRadius(x,z);
            float vein=(1-Mathf.SmoothStep(.8f,5.37f,r))*(1.3f+.73f*Mathf.Sin(x*1.72f+z*.52f)+h*.6f);
            float cut=0;
            for(int i=0;i<Stage;i++)
                cut+=1-Mathf.SmoothStep(2.42f+.84f*i,3.07f+.84f*i,r);
            // A scar reaches the next bench only after the corresponding mass
            // has left the lode. Never advance geometry on wall time.
            return Radius-(x*x+z*z)/(2.46f*Radius)+crust+vein*(1-Mathf.Min(1,cut))-.98f*cut;
        }
        internal float Ground(float x,float z)
        {
            float x0=Mathf.Floor(2*x)*.5f,z0=Mathf.Floor(2*z)*.5f,dx=2*(x-x0),dz=2*(z-z0);
            float b=Top(x0+.5f,z0),c=Top(x0,z0+.5f);
            return dx+dz<=1 ? Top(x0,z0)*(1-dx-dz)+b*dx+c*dz :
                Top(x0+.5f,z0+.5f)*(dx+dz-1)+b*(1-dz)+c*(1-dx);
        }
        internal Vector3 Surface(float x,float z)=>new(x,Ground(x,z),z);
        internal Basis Plane(float x,float z)
        {
            var u=(Surface(x+.21f,z)-Surface(x-.21f,z)).Normalized();
            var v=Surface(x,z+.21f)-Surface(x,z-.21f);
            var normal=v.Cross(u).Normalized();
            return new(u,normal,u.Cross(normal));
        }
        internal int Code=>(Moon?100:0)+Seed*10+Stage;
        internal static Strata From(int code)=>new(code>=100,code%10,code/10%10);
    }
}

internal sealed partial class OrbitalModels
{
    private sealed partial class Geometry
    {
        internal void GreySail(ForgeKit.Strata rock)
        {
            const int n=72;
            const float edge=ForgeKit.Strata.Edge;
            var cap=new Vector3[n+1,n+1];
            for(int j=0;j<=n;j++)
                for(int i=0;i<=n;i++)
                {
                    float x=i*.5f-edge,z=j*.5f-edge;
                    cap[i,j]=new(x,rock.Top(x,z),z);
                }
            var moon=rock.Moon;
            var cold=new Color(moon?"8b95a8":"5a4e4b");
            var hot=new Color(moon?"c6c1ba":"ae8664");
            var ore=new Color(moon?"96ced9":"e69d50");
            var scar=new Color(moon?"515464":"382625");
            void Facet(Vector3 a,Vector3 b,Vector3 c,bool polar)
            {
                var cross=(b-a).Cross(c-a);
                var p=(a+b+c)/3;
                Vector3 normal=cross.Normalized();
                if(polar?normal.Y<0:normal.Dot(p)<0)normal=-normal;
                float wave=.17f*Mathf.Sin(.42f*p.X-.61f*p.Z)+.16f*Mathf.Sin(.21f*p.Y+.4f*p.Z);
                float seam=.37f+.18f*Mathf.Cos(1.82f*p.Y+.48f*p.X+Mathf.Sin(p.Z))+wave;
                var tint=cold.Lerp(hot,Mathf.Clamp(seam,0,1));
                if(polar)
                {
                    float r=ForgeKit.Strata.PitRadius(p.X,p.Z);
                    if(r<3.21f+rock.Stage*.49f)
                    {
                        float q=.5f+.5f*Mathf.Cos(p.X*2.88f+p.Z*1.31f+6*wave);
                        tint=rock.Stage>0?scar.Lerp(tint,normal.Y*.84f):tint.Lerp(ore,q*q*.86f);
                        if(rock.Stage is >0 and <4&&q>.78f)tint=tint.Lerp(ore,.65f);
                    }
                }
                int h=_positions.Count;
                Put(a,normal,tint);Put(b,normal,tint);Put(c,normal,tint);
                if(cross.Dot(normal)>0)Triangle(h,h+2,h+1);else Triangle(h,h+1,h+2);
            }
            for(int j=0;j<n;j++)
                for(int i=0;i<n;i++)
                {
                    Facet(cap[i,j],cap[i+1,j],cap[i,j+1],true);
                    Facet(cap[i+1,j],cap[i+1,j+1],cap[i,j+1],true);
                }
            // Close the entire irregular body. The shared cap boundary is
            // exact. Narrow polar triangles grow into the equatorial ridges.
            var prev=new Vector3[4*n];
            for(int i=0;i<n;i++)
            {
                prev[i]=cap[i,0];prev[n+i]=cap[n,i];prev[2*n+i]=cap[n-i,n];prev[3*n+i]=cap[0,n-i];
            }
            var edgeRing=(Vector3[])prev.Clone();
            int rings=moon?25:18;
            for(int j=1;j<=rings;j++)
            {
                var next=new Vector3[4*n];
                for(int i=0;i<next.Length;i++)
                {
                    var p=edgeRing[i];
                    float a=Mathf.Atan2(p.X,p.Z);
                    float h=Mathf.Acos(p.Y/p.Length());
                    float t=j/(float)(rings+1),theta=Mathf.Lerp(h,Mathf.Pi,t);
                    float w=Mathf.Sin(theta),y=Mathf.Cos(theta);
                    float k=rock.Seed*.61f;
                    float lobes=.12f*Mathf.Cos(3*a+y*4.8f)+.078f*Mathf.Sin(5*a+k-y*3.8f)
                        +.074f*Mathf.Cos(a*7+theta*4.52f)+.038f*Mathf.Sin(a*12-theta*7+k);
                    float thickness=moon?.08f:1;
                    float q=Mathf.SmoothStep(0,.28f,t);
                    float r=Mathf.Lerp(p.Length(),rock.Radius*(1+thickness*(w*lobes+.12f*Mathf.Sin(theta*4))),q);
                    next[i]=new(Mathf.Sin(a)*w*r*(1+.27f*q*thickness),y*r,Mathf.Cos(a)*w*r);
                }
                for(int i=0;i<next.Length;i++)
                {
                    int b=(i+1)%next.Length;
                    Facet(prev[i],next[i],prev[b],false);Facet(next[i],next[b],prev[b],false);
                }
                prev=next;
            }
            for(int i=0;i<prev.Length;i++)
                Facet(prev[i],Vector3.Down*rock.Radius,prev[(i+1)%prev.Length],false);
        }
    }
}
