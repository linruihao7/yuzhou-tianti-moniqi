using Godot;
using Cosmos.Core;
using System;
using System.Collections.Generic;

internal sealed partial class OrbitalModels
{
    internal static ArrayMesh IceField()
    {
        var g=new Geometry(2);
        g.Ridge();
        return g.Finish();
    }
    internal static ArrayMesh IceTracks(bool patch)
    {
        var g=new Geometry(0);
        g.Lanes(patch);
        return g.Finish();
    }
    private sealed partial class Geometry
    {
        internal void Lanes(bool patch)
        {
            if(patch)
            {
                for(int i=-1;i<=1;i+=2)
                {
                    Box(new(i*9,0,0),new(.84f,.39f,18.5f),Ice);
                    Box(new(0,0,i*9),new(18.5f,.39f,.84f),Ice);
                }
                return;
            }
            foreach(float r in new[]{282f,256f})
                for(int j=0;j<160;j++)
                {
                    var a=Polar(j*Mathf.Tau/160);
                    var b=Polar((j+.71f)*Mathf.Tau/160);
                    Beam(a*r,b*r,.51f,Ice);
                }
        }
        internal void Ridge()
        {
            // Continuous tessellation with a dense centre under the four pads
            // and all six wheel tracks. Only the distant skyline is invented.
            static List<float> GridAxis(float a,float b)
            {
                var values=new List<float>();
                for(int i=34;i>0;i--)values.Add(a-.18f*i-.082f*i*i);
                int n=(int)((b-a)*8);
                for(int i=0;i<=n;i++)values.Add(a+i/8f);
                for(int i=1;i<=34;i++)values.Add(b+.18f*i+.082f*i*i);
                return values;
            }
            var xs=GridAxis(-3,15);
            var zs=GridAxis(-7,7);
            float Height(float x,float z)
            {
                float distance=Mathf.Sqrt(x*x+z*z);
                float h=(float)IceTerrain.Height(x,z);
                if(distance<=16)return h;
                float u=Mathf.SmoothStep(16,61,distance);
                float f=1.2f*Mathf.Sin(.23f*x+.094f*z)+2.3f*Mathf.Sin(.076f*z+.13f*x)
                    +1.85f*Mathf.Cos(.061f*x-.13f*z)+Mathf.Sin(x*.97f+z*.61f);
                return h+u*(1+Mathf.Abs(4-f)*.84f+1.42f*Mathf.Sin(z*.39f));
            }
            foreach(float z in zs)
                foreach(float x in xs)
                {
                    float h=Height(x,z);
                    var normal=new Vector3(Height(x-.09f,z)-Height(x+.09f,z),.18f,Height(x,z-.09f)-Height(x,z+.09f)).Normalized();
                    Put(new(x,h,z),normal,Enamel);
                }
            int w=xs.Count;
            for(int j=0;j<zs.Count-1;j++)
                for(int i=0;i<w-1;i++)
                {
                    int a=j*w+i;
                    Triangle(a,a+1,a+w);
                    Triangle(a+w,a+1,a+w+1);
                }
            // Frost pinnacles and fractured boulders lie entirely outside the
            // landing/drive envelope. Every outcrop has its own buried base.
            var rng=new Random(394162);
            float Next()=>rng.NextSingle();
            for(int k=0;k<305;k++)
            {
                float x=Next()*104-49,z=Next()*104-52;
                if(x>-5&&x<17&&Mathf.Abs(z)<8)continue;
                float size=.14f+Next()*Next()*2.06f;
                float h=size*(.49f+Next()*1.42f);
                var origin=new Vector3(x,Height(x,z)-.22f*size,z);
                var b=new Basis(Vector3.Up,Next()*Mathf.Tau)*new Basis(Vector3.Back,Next()*.88f-.44f);
                int n=4+rng.Next(4);
                var tips=new Vector3[n];
                var baseRing=new Vector3[n];
                float tilt=.7f*Next()-.35f;
                for(int j=0;j<n;j++)
                {
                    var d=Polar(Mathf.Tau*(j+.28f*Next())/n);
                    d.X*=1.24f;
                    d.Z*=.64f;
                    baseRing[j]=origin+b*(d*size+Vector3.Down*size*.66f);
                    tips[j]=origin+b*(d*(size*(.39f+.46f*Next()))+Vector3.Up*h*(.7f+.23f*Next()+tilt*d.X));
                }
                var summit=origin+b*new Vector3(.2f*size,h*1.03f,0);
                for(int j=0;j<n;j++)
                {
                    int i=(j+1)%n;
                    var normal=(baseRing[i]-baseRing[j]).Cross(tips[j]-baseRing[j]).Normalized();
                    Face(baseRing[j],baseRing[i],tips[i],tips[j],normal,Grid);
                    int first=_positions.Count;
                    normal=(tips[i]-tips[j]).Cross(summit-tips[j]).Normalized();
                    Put(tips[j],normal,Ivory);Put(summit,normal,Ivory);Put(tips[i],normal,Ivory);
                    Triangle(first,first+1,first+2);
                }
            }
        }
    }
}

internal sealed partial class IceKit
{
    private const string WorldNoise="""
    shader_type spatial;
    render_mode cull_back;
    varying vec3 p;
    varying vec3 surf;
    uniform int inspection;
    uniform bool rock;
    void vertex(){ p=VERTEX; surf=NORMAL; }
    float hash3(vec3 q){
        q=fract(q*vec3(0.1031,0.1030,0.0973));
        q+=dot(q,q.yzx+33.33);
        return fract((q.x+q.y)*q.z);
    }
    float flake(vec3 q){
        vec3 k=floor(q),f=fract(q);
        f=f*f*(3.0-2.0*f);
        vec3 e=vec3(1,0,0);
        float a=mix(mix(hash3(k),hash3(k+e),f.x),mix(hash3(k+e.yxz),hash3(k+e.xxy),f.x),f.y);
        k.z+=1.0;
        float b=mix(mix(hash3(k),hash3(k+e),f.x),mix(hash3(k+e.yxz),hash3(k+e.xxy),f.x),f.y);
        return mix(a,b,f.z);
    }
    float folds(vec3 q){
        return 0.53*flake(q)+0.26*flake(q*2.08+4.0)+0.13*flake(q*4.21)+0.08*flake(q*8.94);
    }
    """;
    private const string WorldIce="""
    uniform vec3 starlight;
    void fragment(){
        vec3 n=normalize(p);
        float base=folds(n*4.5);
        float broken=folds(n*17.0+base*4.0);
        float dust=flake(n*133.0+broken*4.0);
        float ice=smoothstep(0.36,0.68,0.52*base+0.33*broken+0.15*dust+0.18*abs(n.y));
        float leads=abs(fract((broken+base*0.32)*5.9+0.14*dust)-0.5);
        vec3 water=mix(vec3(0.015,0.071,0.166),vec3(0.074,0.44,0.59),broken);
        vec3 shelf=mix(vec3(0.38,0.75,0.81),vec3(0.93,0.97,1.0),dust);
        vec3 land=mix(water,shelf,ice);
        land*=0.76+0.24*smoothstep(0.0,0.085,leads);
        if(rock) land=mix(vec3(0.17,0.13,0.13),vec3(0.79,0.65,0.53),ice*0.41+broken*0.47+dust*0.12);
        float light=dot(n,starlight);
        float edge=pow(1.0-clamp(dot(normalize(NORMAL),VIEW),0.0,1.0),3.5);
        vec3 limb=rock?vec3(0.09,0.055,0.042):vec3(0.24,0.64,1.0);
        vec3 outcol=land*(0.087+0.92*smoothstep(-0.11,0.91,light));
        outcol+=limb*edge*(0.21+0.79*smoothstep(-0.26,0.55,light));
        if(inspection==1)outcol=vec3(1.0/(1.0+max(0.0,-VERTEX.z)*0.08));
        if(inspection==2)outcol=vec3(0.018,0.052,0.085);
        if(inspection==3)outcol=vec3(0.25+0.37*light);
        EMISSION=outcol;
        ALBEDO=vec3(0);SPECULAR=0.0;
    }
    """;
    private const string Snow="""
    void fragment(){
        float frost=folds(p*vec3(0.89,1.07,1.75));
        float grains=flake(p*39.0);
        float layer=folds(p*vec3(.62,2.24,.54)+frost*2.42);
        float slope=1.0-smoothstep(0.61,0.99,normalize(surf).y);
        float split=abs(fract(folds(p*0.34)*3.5+frost*0.24)-0.5);
        vec3 crust=mix(vec3(0.30,0.48,0.56),vec3(0.71,0.79,0.81),smoothstep(0.21,0.79,frost));
        vec3 rift=mix(vec3(0.032,0.11,0.17),vec3(0.28,0.52,0.61),layer);
        vec3 paint=mix(crust,rift,clamp(slope*0.89+0.36*(1.0-smoothstep(0.0,0.032,split)),0.0,1.0));
        if(rock)paint=mix(vec3(0.23,0.19,0.19),vec3(0.74,0.63,0.49),frost*0.85+0.15*layer);
        float haze=smoothstep(20.0,107.0,length(p.xz));
        ALBEDO=paint*(0.89+0.18*grains)*(1.0-haze*0.48);
        ROUGHNESS=0.75-0.29*slope;
        SPECULAR=0.21;
        EMISSION=vec3(0.14,0.23,0.32)*haze;
        if(inspection==1 || inspection==2){
            ALBEDO=vec3(0);SPECULAR=0.0;
            EMISSION=inspection==1?vec3(1.0/(1.0+max(0.0,-VERTEX.z)*0.08)):vec3(0.025,0.067,0.108);
        }
    }
    """;
    private const string SkyProgram="""
    shader_type spatial;
    render_mode unshaded,cull_front,depth_draw_never;
    uniform vec3 starlight;
    uniform vec3 up_axis;
    uniform bool surface_scene;
    uniform bool rock;
    varying vec3 r;
    void vertex(){ r=VERTEX; }
    float rnd(vec3 p){
        p=fract(p*0.1031);
        p+=dot(p,p.zxy+31.32);
        return fract((p.x+p.y)*p.z);
    }
    void fragment(){
        vec3 d=normalize(r);
        float belt=pow(max(0.0,1.0-abs(dot(d,normalize(vec3(-0.28,0.43,0.85))))),6.0);
        vec3 tone=vec3(0.011,0.023,0.061)+vec3(0.042,0.077,0.121)*belt;
        float star=0.0;
        for(int i=0;i<2;i++){
            vec3 u=d*(i==0?173.0:362.0);
            vec3 bin=floor(u);
            float seed=rnd(bin);
            float dist=length(fract(u)-0.5);
            star+=smoothstep(0.95,0.998,seed)*(1.0-smoothstep(0.03,0.22,dist));
        }
        tone+=star*vec3(0.85,0.89,1.0);
        float h=dot(up_axis,d);
        if(surface_scene&&!rock){
            float haze=exp(-max(0.0,h)*4.4);
            tone=mix(tone,vec3(0.15,0.41,0.63),haze);
            tone+=vec3(0.61,0.36,0.21)*exp(-abs(h)*10.0);
        }
        float sun=max(0.0,dot(d,starlight));
        tone+=vec3(1.0,0.69,0.35)*(0.18*pow(sun,24.0)+0.73*pow(sun,435.0)+step(0.9997,sun));
        ALBEDO=tone;
    }
    """;
}
