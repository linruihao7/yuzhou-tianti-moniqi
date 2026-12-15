internal sealed partial class HavenKit
{
    // The colour alpha channel is a material class, never transparency. Even
    // unpowered glass and the depth/wire inspection modes write the same depth.
    private const string ClearShell="""
        shader_type spatial;
        render_mode unshaded,cull_back;
        void fragment(){
            float edge=pow(1.-clamp(dot(NORMAL,VIEW),0.,1.),3.);
            float glint=pow(max(0.,dot(normalize(vec3(-.6,.61,.52)),NORMAL)),80.);
            ALBEDO=vec3(.27,.69,.89)+glint*vec3(.67,.28,.11);
            ALPHA=.069+edge*.48+glint*.34;
        }
        """;
    private const string Grain="""
        float seed(vec3 p){
            p=fract(p*vec3(.1031,.1030,.0973));p+=dot(p,p.yzx+33.33);return fract((p.x+p.y)*p.z);
        }
        float grain(vec3 p){
            vec3 b=floor(p);vec3 f=fract(p);f=f*f*(3.-2.*f);
            vec3 x=vec3(1.,0.,0.),y=x.yxz,z=x.yzx;
            return mix(mix(mix(seed(b),seed(b+x),f.x),mix(seed(b+y),seed(b+x+y),f.x),f.y),
                       mix(mix(seed(b+z),seed(b+x+z),f.x),mix(seed(b+y+z),seed(b+x+y+z),f.x),f.y),f.z);
        }

        """;
    private const string Hardware="""
        shader_type spatial;
        render_mode cull_back;
        uniform bool lit;
        uniform bool terrain;
        uniform int inspection;
        """+SpaceFinish.Surface+"""
        varying vec3 point;
        void vertex(){point=VERTEX;coat_point=VERTEX;coat_axis=NORMAL;}
        """+Grain+"""
        void fragment(){
            vec3 tint=COLOR.rgb;
            bool lamp=COLOR.a<.3;
            bool metal=COLOR.a>.61&&COLOR.a<.89;
            bool glass=!lamp&&COLOR.a<.59;
            if(lamp&&!lit)tint=vec3(.036,.083,.154);
            float rim=pow(1.-clamp(dot(NORMAL,VIEW),0.,1.),3.0);
            float brush=seed(floor(point*vec3(97.,143.,115.)));
            if(terrain){
                float hill=grain(point*.51)+.61*grain(point*1.17);
                float rough=grain(point*4.74+hill*3.76);
                float vein=abs(fract(grain(point*vec3(1.52,5.72,1.52))*.41+hill)-.5);
                tint*=.43+.36*hill+.37*rough+.137*grain(point*24.);
                tint+=vec3(.143,.183,.23)*(1.-smoothstep(.008,.074,vein));
            }
            if(!OUTPUT_IS_SRGB)tint=pow(tint,vec3(2.2));
            ALBEDO=tint*(.89+brush*.024);
            METALLIC=metal?.47:.046;
            ROUGHNESS=glass?.166:(metal?.41+.047*brush:.62+.036*brush);
            if(inspection==0&&!terrain)coat(UV,UV2,COLOR.a,mat3(VIEW_MATRIX)*mat3(MODEL_MATRIX),ALBEDO,NORMAL,ROUGHNESS);
            if(lamp&&lit)EMISSION=tint*1.06;
            if(glass||metal)EMISSION+=vec3(.047,.097,.158)*rim*(glass?1.1:.36);
            if(inspection>0){
                METALLIC=0.;SPECULAR=0.;ALBEDO=inspection==3?vec3(.62):vec3(0.);EMISSION=vec3(0.);
                if(inspection==1)EMISSION=vec3(1./(1.+max(0.,-VERTEX.z)*.044));
                if(inspection==2){
                    vec3 b=smoothstep(vec3(0.),max(fwidth(COLOR.rgb)*.79,vec3(.000001)),COLOR.rgb);
                    EMISSION=mix(vec3(.64,.92,1.),vec3(.006,.017,.039),min(b.x,min(b.y,b.z)));
                }
            }
        }

        """;
    private const string Umbra="""
        void light(){
            if(LIGHT_COLOR.b>LIGHT_COLOR.r)
                DIFFUSE_LIGHT+=max(0.,dot(NORMAL,LIGHT))*ATTENUATION*LIGHT_COLOR/PI;
        }
        """;
    private const string CloudWorld="""
        shader_type spatial;
        render_mode unshaded,cull_back;
        uniform vec3 sun;
        uniform float spin;
        uniform int inspection;
        varying vec3 point;
        void vertex(){point=VERTEX;}
        """+Grain+"""
        float fbm(vec3 v){
            return grain(v)*.49+grain(2.07*v+11.)*.26+grain(4.13*v+21.)*.15+grain(8.43*v)*.10;
        }
        void fragment(){
            vec3 n=normalize(point);
            float a=cos(spin),b=sin(spin);
            vec3 p=vec3(n.x*a+n.z*b,n.y,n.z*a-n.x*b);
            float mass=fbm(p*6.4);
            float inlet=fbm(p*26.+mass*4.);
            float edge=.72*mass+.28*inlet;
            float shell=smoothstep(.52,.56,edge);
            float facing=dot(n,sun);
            float dawn=smoothstep(-.08,.22,facing);
            float haze=pow(1.-clamp(dot(NORMAL,VIEW),0.,1.),3.6);
            vec3 water=mix(vec3(.015,.095,.202),vec3(.041,.48,.55),smoothstep(.31,.546,edge));
            vec3 green=mix(vec3(.094,.21,.164),vec3(.57,.46,.31),smoothstep(.34,.77,inlet));
            float twist=fbm(p*vec3(6.,17.,6.));
            float front=fbm(p*vec3(17.,31.,17.)+twist*5.);
            float wisp=fbm(p*106.+front*4.);
            float clouds=smoothstep(.468,.73,front*.73+wisp*.27);
            vec3 day=mix(mix(water,green,shell),vec3(.972,.963,.95),clouds);
            float town=step(.87,grain(p*516.))*smoothstep(.54,.56,edge)*(1.-smoothstep(.58,.66,edge));
            vec3 night=vec3(.014,.048,.103)+clouds*vec3(.024,.047,.071)+town*(1.-clouds)*vec3(1.,.66,.33);
            vec3 sky=mix(night,day*(.27+.54*sqrt(max(0.,facing))),dawn);
            sky+=mix(vec3(.085,.21,.48),vec3(.25,.63,.98),dawn)*haze*.73;
            ALBEDO=sky;
            if(inspection==1)ALBEDO=vec3(1./(1.+max(0.,-VERTEX.z)*.044));
            if(inspection==2)ALBEDO=vec3(.024,.043,.074);
            if(inspection==3)ALBEDO=vec3(.27+.25*facing);
        }
        """;
    private const string Firmament="""
        shader_type spatial;
        render_mode unshaded,cull_front,depth_draw_never;
        varying vec3 point;
        uniform vec3 sun;
        void vertex(){point=VERTEX;}
        """+Grain+"""
        void fragment(){
            vec3 p=normalize(point);
            float dust=grain(p*6.7)+.51*grain(p*16.3);
            float height=abs(dot(p,normalize(vec3(.49,.76,.33)))+.27*(dust-.74));
            float density=exp(-height*6.3);
            vec3 colour=vec3(.009,.02,.048)+vec3(.061,.094,.154)*density*dust;
            for(int i=0;i<3;i++){
                vec3 v=p*(i==0?137.:(i==1?285.:503.));
                float roll=seed(floor(v));
                float size=length(fract(v)-.5);
                float star=smoothstep(.969-.08*density,.9997,roll)*(1.-smoothstep(.027,.174,size));
                colour+=star*mix(vec3(.42,.62,1.),vec3(1.,.85,.61),fract(roll*96.));
            }
            float cosine=max(0.,dot(p,sun));
            ALBEDO=colour+vec3(1.,.74,.45)*(.10*pow(cosine,20.)+.51*pow(cosine,385.)+step(.99987,cosine));
        }
        """;
}
