using Godot;
using System;

// Share the established photosphere, prominence and galactic dust fields
// with the playing world's planet camera, including the derivative filters.
public partial class VistaSpace
{
    internal static string EmberSun(bool halo)=>halo?
        "shader_type spatial;\nrender_mode unshaded,cull_front,depth_draw_never,blend_mix;\n"+SunFunctions+EmberCorona:
        "shader_type spatial;\nrender_mode unshaded,cull_back,depth_draw_opaque;\n"+SunFunctions+PhotosphereCode;
    // Draw the far side of the shell. The corona remains visible when the
    // camera moves inside it, but near collectors still occlude the glare.
    private const string EmberCorona="""
        void fragment(){
            vec3 ray=normalize(stellar_position-eye);
            vec3 tangent=stellar_position-ray*dot(ray,stellar_position);
            float r=length(tangent);
            float h=max(0.,r-1.);
            vec3 d=tangent/max(.001,r);
            float t=clock_time*.036;
            float plume=.69*noise3d(5.8*d+vec3(21.,7.,t))+.31*noise3d(14.7*d.zxy);
            float ridge=.62*noise3d(38.*d+plume*6.+vec3(3.,16.,t))+.38*noise3d(79.*d+plume);
            float flare=noise3d(d*109.+h*vec3(21.,-17.,7.)+ridge*3.);
            float jets=exp(-max(0.,h-.095*ridge)*26.)*(.29+1.04*flare);
            float arch=.21*smoothstep(.33,.81,plume)*ridge;
            float loops=exp(-abs(h-arch)*68.)*(.21+.74*flare);
            float inner=exp(-5.7*h)*(.49+plume*.73);
            float outer=exp(-2.67*h)*(.17+.31*ridge);
            float amount=jets+loops+inner+outer;
            ALBEDO=stellar_tint*mix(vec3(1.,.39,.076),vec3(1.,.67,.33),smoothstep(.05,.73,h));
            ALPHA=clamp(.61*amount*sqrt(stellar_flux),0.,.71)*(1.-smoothstep(1.13,1.61,h));
        }
        """;
    internal static readonly string EmberNoise="""
        shader_type spatial;
        render_mode unshaded,cull_back;
        uniform sampler2D volume_map : repeat_enable, filter_linear;

        """+ShaderBase[ShaderBase.IndexOf("vec2 spin",StringComparison.Ordinal)..]+"\n";
    // Gas and dust are diffuse fields. Keep long wavelengths here and leave
    // the fine structure to the native-pixel directional star filter.
    private static readonly string FarDust=ShaderBase[ShaderBase.IndexOf("vec2 spin",StringComparison.Ordinal)..
        ShaderBase.IndexOf("float field",StringComparison.Ordinal)]+"""
        float surface(vec3 p) {
            return .52*noise3d(p)+.26*noise3d(p.zxy*2.1+vec3(12.73,36.81,3.19))
                    +.13*noise3d(p.yzx*4.23)+.045;
        }

        """;
    internal static readonly string EmberSky="""
        shader_type spatial;
        render_mode unshaded,cull_front,depth_draw_opaque;
        uniform sampler2D volume_map : repeat_enable, filter_linear;
        uniform float resolution;
        varying vec3 direction;
        void vertex(){direction=VERTEX;}

        """+FarDust+"\n"+
        FirmamentShader[FirmamentShader.IndexOf("vec3 sky_points",StringComparison.Ordinal)..
            FirmamentShader.IndexOf("void fragment()",StringComparison.Ordinal)]
            .Replace("surface(108.*d","noise3d(108.*d",StringComparison.Ordinal)
            .Replace("surface(82.*p","noise3d(82.*p",StringComparison.Ordinal)+"""
        void fragment(){
            vec3 d=normalize(direction);
            float pixels=inversesqrt(max(.0000000001,length(dFdx(d))*length(dFdy(d))));
            d.xz=spin(d.xz,3.30);
            vec3 field_color=stellar_disc(d,pixels,max(1.,resolution));
            vec2 screen=SCREEN_UV-.5;
            ALBEDO=field_color*(1.0-.24*smoothstep(.08,.53,dot(screen,screen)));
        }
        """;
}

internal sealed partial class EmberKit
{
    private static ImageTexture Volume()
    {
        var cells=new byte[256*256*4];
        new Random(218716).NextBytes(cells);
        for(int y=0;y<256;y++)
        for(int x=0;x<256;x++)
            cells[(y*256+x)*4+1]=cells[(((y+17)&255)*256+((x+37)&255))*4];
        using var image=Image.CreateFromData(256,256,false,Image.Format.Rgba8,cells);
        return ImageTexture.CreateFromImage(image);
    }
    private const string ChartFinish="""
        shader_type spatial;
        render_mode unshaded,cull_back;
        """+SpaceFinish.Surface+"""
        varying vec3 light;
        varying vec2 state;
        void vertex(){
            coat_point=VERTEX;coat_axis=NORMAL;
            light=mat3(VIEW_MATRIX)*normalize(-MODEL_MATRIX[3].xyz);
            state=INSTANCE_CUSTOM.xy;
        }
        void fragment(){
            vec3 metal=COLOR.rgb;
            float rough=.5;
            coat(UV,UV2,COLOR.a,mat3(VIEW_MATRIX)*mat3(MODEL_MATRIX),metal,NORMAL,rough);
            float key=max(0.,dot(light,NORMAL));
            float rim=pow(1.-clamp(dot(NORMAL,VIEW),0.,1.),3.);
            vec3 day=metal*(vec3(.51,.71,.94)+vec3(.98,.81,.47)*key);
            vec3 cold=metal*vec3(.44,.38,.37);
            ALBEDO=mix(day,cold,state.y)+vec3(.17,.23,.28)*rim;
            if(COLOR.a<.30)ALBEDO=mix(vec3(.018,.034,.05),metal,state.x);
        }
        """;
    private const string Hardware="""
        shader_type spatial;
        render_mode cull_back;
        uniform int inspection;
        uniform float range_scale;
        uniform bool panels=false;
        """+SpaceFinish.Surface+"""
        varying vec4 state;
        varying float eclipsed;
        void vertex(){
            state=INSTANCE_CUSTOM;
            eclipsed=INSTANCE_CUSTOM.b;
            coat_point=VERTEX;
            coat_axis=NORMAL;
        }
        void fragment(){
            vec3 tint=COLOR.rgb;
            bool lamp=COLOR.a<.3;
            bool glass=COLOR.a>=.3&&COLOR.a<.6;
            bool alloy=COLOR.a>.6&&COLOR.a<.9;
            float edge=pow(1.-clamp(dot(NORMAL,VIEW),0.,1.),3.);
            float rust=state.g;
            float seam=.5+.5*sin(coat_point.x*2.7+3.*sin(coat_point.y*1.9)+coat_point.z*3.4);
            float scuff=seam*.24+.76;
            tint=mix(tint,mix(vec3(.12,.141,.167),vec3(.52,.28,.147),seam*.37),rust*scuff);
            if(lamp&&state.r<.5)tint=vec3(.035,.054,.072);
            if(!OUTPUT_IS_SRGB)tint=pow(tint,vec3(2.2));
            ALBEDO=tint;
            ROUGHNESS=min(1.,(glass?.208:(alloy?.34:.52))+.34*rust);
            METALLIC=alloy?.39:(glass?.17:.053);
            if(inspection==0){
                coat(UV,UV2,COLOR.a,mat3(VIEW_MATRIX)*mat3(MODEL_MATRIX),ALBEDO,NORMAL,ROUGHNESS);
                vec3 axis=normalize(mat3(INV_VIEW_MATRIX)*NORMAL);
                float sky=.54+.46*axis.y;
                EMISSION=ALBEDO*(vec3(.079,.123,.201)+sky*vec3(.088,.096,.111));
                if(lamp&&state.r>.5)EMISSION=tint*(panels?1.82:(state.a>.5?2.13:1.53));
                if((alloy||glass)&&rust<.9)
                    EMISSION+=vec3(.062,.143,.249)*edge*(glass?1.:.53);
                if(panels&&state.r>.5){
                    float fineness=1.-smoothstep(.01,.11,length(fwidth(coat_point)));
                    if(glass)EMISSION+=vec3(.019,.077,.151);
                    if(alloy)EMISSION+=vec3(.183,.145,.109)*(1.-fineness);
                    float sheen=pow(max(0.,dot(NORMAL,VIEW)),9.);
                    if(glass)EMISSION+=vec3(.014,.039,.10)*sheen;
                }
            }
            else if(inspection==3){
                ALBEDO=vec3(.65);METALLIC=0.;ROUGHNESS=.65;SPECULAR=0.;
            }
            else{
                METALLIC=0.;SPECULAR=0.;ALBEDO=vec3(0.);
                if(inspection==1){
                    float z=max(0.,-VERTEX.z)/max(range_scale,.001);
                    EMISSION=vec3(1.-smoothstep(.43,1.44,z));
                }else{
                    vec3 bary=smoothstep(vec3(0.),max(vec3(.00001),fwidth(COLOR.rgb)),COLOR.rgb);
                    EMISSION=mix(vec3(.65,.93,1.),vec3(.006,.016,.038),min(bary.x,min(bary.y,bary.z)));
                }
            }
        }
        void light(){
            // A blue fill is indirect skylight. Exclude every direct light at
            // a planet eclipse even on compatibility renderers ignoring masks.
            if(inspection>=3||inspection==0){
                bool bounce=LIGHT_COLOR.b>LIGHT_COLOR.r&&LIGHT_IS_DIRECTIONAL;
                if(eclipsed<.5||bounce){
                    float lambert=max(0.,dot(NORMAL,LIGHT));
                    vec3 key=ATTENUATION*LIGHT_COLOR/PI;
                    DIFFUSE_LIGHT+=key*lambert;
                    float shine=pow(max(0.,dot(NORMAL,normalize(LIGHT+VIEW))),
                        mix(118.,5.,ROUGHNESS));
                    SPECULAR_LIGHT+=key*shine*(1.-ROUGHNESS)*.73*lambert;
                }
            }
        }
        """;

    private const string Planet="""
        varying vec3 local_at;
        uniform vec3 sun;
        uniform float front;
        uniform float input_flux;
        uniform bool settled;
        uniform int world;
        uniform int inspection;
        void vertex(){local_at=VERTEX;}
        void fragment(){
            vec3 p=normalize(local_at);
            vec3 n=normalize(mat3(INV_VIEW_MATRIX)*NORMAL);
            float mu=dot(sun,n);
            float day=smoothstep(-.143,.203,mu);
            float shade=.19+.88*max(mu,0.);
            float side=1.-clamp(dot(VIEW,NORMAL),0.,1.);
            vec3 drift=p*4.3+vec3(7.,world==1?21.:8.,15.);
            float folded=surface(drift);
            float height=surface(drift*1.38+folded*1.87);
            float rough=surface(drift*7.2+height);
            float coast=smoothstep(.486,.507,height);
            float beach=smoothstep(.467,.505,height)-smoothstep(.506,.523,height);
            vec3 sea=mix(vec3(.018,.066,.16),vec3(.067,.35,.51),smoothstep(.33,.486,height));
            vec3 woods=world==1?vec3(.13,.37,.33):vec3(.31,.32,.157);
            vec3 land=mix(woods,vec3(.63,.49,.34),smoothstep(.28,.71,rough));
            if(world==2)land=vec3(.53,.27,.17);
            vec3 albedo=mix(sea,land,coast)+beach*vec3(.13,.12,.073);
            float glacier=smoothstep(.78,.93,abs(p.y)*.83+.36*rough+.12*(height-.5));
            albedo=mix(albedo,vec3(.74,.87,.90),glacier);
            float gleam=pow(max(0.,dot(reflect(-sun,n),mat3(INV_VIEW_MATRIX)*VIEW)),53.);
            vec3 q=p;
            q.xz=spin(q.xz,front+.36*sin(p.y*4.1+front*.27));
            float cloud=surface(q*8.4+vec3(14.,42.,11.)+drift*.17);
            float cirrus=surface(q*37.+cloud*3.);
            float cover=smoothstep(.467,.74,cloud*.77+.23*cirrus);
            vec3 daylit=mix(albedo+gleam*vec3(.84,.63,.39)*(1.-coast),vec3(.96,.93,.89),cover*.94);
            float towns=smoothstep(.68,.85,surface(p*97.))*beach;
            vec3 glow=settled?vec3(1.,.51,.14)*towns*(1.-cover):vec3(0.);
            vec3 dark=vec3(.014,.028,.071)+albedo*.068+glow;
            vec3 air=world==2?vec3(.98,.42,.24):vec3(.26,.59,1.);
            vec3 horizon=air*pow(side,3.8)*(.29+.72*day);
            vec3 twilight=vec3(.42,.21,.12)*exp(-abs(mu+.02)*15.)*side;
            ALBEDO=mix(dark,daylit*shade*input_flux,day)+horizon+twilight;
            if(inspection!=0)ALBEDO=vec3(.16+.58*max(0.,mu));
        }
        """;
    private const string Limb="""
        shader_type spatial;
        render_mode unshaded,cull_back,blend_add,depth_draw_never;
        uniform vec3 sun;
        void fragment(){
            vec3 n=normalize(mat3(INV_VIEW_MATRIX)*NORMAL);
            float height=max(0.,dot(VIEW,NORMAL));
            float day=smoothstep(-.26,.44,dot(sun,n));
            float band=smoothstep(.01,.317,height)*(1.-smoothstep(.319,.58,height));
            ALBEDO=mix(vec3(.11,.26,.74),vec3(.39,.77,1.),day);
            ALPHA=(.13+.46*day)*band*band;
        }
        """;
}
