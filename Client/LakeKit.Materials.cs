internal sealed partial class LakeKit
{
    private const string Noise="""

        float lseed(vec3 p){
            p=fract(p*vec3(.1031,.1030,.0973));p+=dot(p,p.yzx+33.33);return fract((p.x+p.y)*p.z);
        }
        float lnoise(vec3 p){
            vec3 i=floor(p),f=fract(p);f=f*f*(3.-2.*f);
            vec3 x=vec3(1.,0.,0.),y=x.yxz,z=x.yzx;
            return mix(mix(mix(lseed(i),lseed(i+x),f.x),mix(lseed(i+y),lseed(i+x+y),f.x),f.y),
                       mix(mix(lseed(i+z),lseed(i+x+z),f.x),mix(lseed(i+y+z),lseed(i+x+y+z),f.x),f.y),f.z);
        }
        float lfbm(vec3 p){
            return lnoise(p)*.51+lnoise(p*2.08+17.13)*.26+lnoise(p*4.31+33.51)*.15+lnoise(p*9.21)*.08;
        }
        vec3 lineview(vec3 bary){
            vec3 w=smoothstep(vec3(0.),max(fwidth(bary)*.82,vec3(.000001)),bary);
            return mix(vec3(.65,.93,1.),vec3(.006,.016,.038),min(w.x,min(w.y,w.z)));
        }

        """;
    private const string Hardware="""
        shader_type spatial;
        render_mode cull_back;
        uniform bool lit;
        uniform bool shade;
        uniform vec3 sun;
        uniform int inspection;
        """+SpaceFinish.Surface+Noise+"""
        varying vec3 world_at;
        void vertex(){
            coat_point=VERTEX;coat_axis=NORMAL;world_at=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
        }
        void fragment(){
            vec3 base=COLOR.rgb;
            float a=COLOR.a;
            bool lamp=a<.30;
            bool optic=a>.345&&a<.375;
            bool glass=a>=.39&&a<.59;
            bool metal=a>.61&&a<.90;
            float rim=pow(1.-clamp(dot(NORMAL,VIEW),0.,1.),3.);
            float polish=lseed(floor(coat_point*vec3(157.,83.,203.)));
            if(lamp&&!lit)base=vec3(.034,.071,.094);
            if(!OUTPUT_IS_SRGB)base=pow(base,vec3(2.2));
            ALBEDO=base*(.94+.017*polish);
            ROUGHNESS=glass?.174:(metal?.35:.61)+.042*polish;
            METALLIC=metal?.51:.035;
            if(inspection==0){
                coat(UV,UV2,a,mat3(VIEW_MATRIX)*mat3(MODEL_MATRIX),ALBEDO,NORMAL,ROUGHNESS);
                if(lamp&&lit)EMISSION=base*1.21;
                if(glass||metal)EMISSION+=vec3(.047,.102,.157)*rim*(glass?1.05:.38);
                if(optic){
                    vec3 ray=mat3(INV_VIEW_MATRIX)*reflect(-VIEW,NORMAL);
                    vec3 radial=normalize(world_at);
                    float disk=dot(ray,-radial);
                    float rimhit=smoothstep(.68,.739,disk);
                    float cloud=lfbm(ray*9.7+radial*3.8);
                    float band=abs(fract((coat_point.x+coat_point.z*.137)*3.73)-.5);
                    float groove=(1.-smoothstep(.002,.024,band))*(1.-smoothstep(.011,.127,length(fwidth(coat_point))));
                    float row=floor(coat_point.z/2.358+.5);
                    float facet=lseed(vec3(floor(coat_point.x/2.723-.5*row+.5),row,2.));
                    float sweep=smoothstep(-1.,1.,sin(.28*coat_point.x+.41*coat_point.z+facet*.79+2.7*ray.x));
                    float polish_arc=pow(sweep,3.);
                    vec3 reflection=mix(vec3(.057,.114,.235),vec3(.31,.56,.72)+cloud*vec3(.53,.37,.23),rimhit);
                    reflection+=vec3(.19,.31,.53)*exp(-abs(disk-.717)*38.);
                    float flare=pow(max(0.,dot(ray,sun)),164.);
                    float angle=.5+.5*dot(ray,vec3(.77,.42,-.47));
                    vec3 foil=mix(base*vec3(1.,.86,.64),vec3(.35,.742,1.),.28*angle+.13*rim);
                    if(base.b>.85)foil=vec3(.43,.78,1.);
                    ALBEDO=foil*(.76-.14*groove);ROUGHNESS=.154;METALLIC=.46;
                    EMISSION=reflection*foil*(shade?.22:.69)+(shade?vec3(0.):vec3(1.,.91,.67)*flare);
                    EMISSION+=foil*(shade?.067:.37)*(.38+.7*polish_arc+.34*facet);
                    EMISSION+=vec3(.21,.19,.13)*polish_arc*(shade?.17:1.);
                }
            }else if(inspection==3){
                METALLIC=0.;SPECULAR=0.;ALBEDO=vec3(.66);ROUGHNESS=.72;
            }else{
                ALBEDO=vec3(0.);METALLIC=0.;SPECULAR=0.;
                EMISSION=inspection==1?vec3(1./(1.+max(0.,-VERTEX.z)*.053)):lineview(COLOR.rgb);
            }
        }

        """;
    private const string Umbra="""
        void light(){
            if(LIGHT_COLOR.b>LIGHT_COLOR.r)
                DIFFUSE_LIGHT+=max(0.,dot(NORMAL,LIGHT))*ATTENUATION*LIGHT_COLOR/PI;
        }
        """;
    private const string Uniforms="""
        shader_type spatial;
        render_mode cull_back;
        uniform int inspection;
        uniform float phase;
        uniform float snow;
        uniform float green;
        uniform float tide;
        uniform vec3 sun;
        uniform vec3 spot_a;
        uniform vec3 spot_b;
        uniform vec3 spot_c;
        uniform vec3 eclipse_a;
        uniform vec3 eclipse_b;
        varying vec3 loc;
        varying vec3 slope;
        void vertex(){loc=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;slope=NORMAL;}
        """+Noise+"""
        float footprint(vec3 pt){
            vec3 delta=loc-pt;
            return exp(-dot(delta,delta)*.045);
        }
        float transit(vec3 pt){
            // Circular penumbra in the plane perpendicular to stellar rays.
            vec3 r=loc-pt;
            vec3 q=r-sun*dot(r,sun);
            return step(.5,length(pt))*(1.-smoothstep(4.6,7.4,length(q)))*(1.-smoothstep(19.,35.,length(r)));
        }
        vec3 projected(vec3 paint){
            float penumbra=max(transit(eclipse_a),transit(eclipse_b));
            float reflected=footprint(spot_a)+footprint(spot_b)+footprint(spot_c);
            return paint*(1.-.46*penumbra)+reflected*vec3(.225,.137,.046);
        }
        vec3 ice_palette(vec3 eye){
            vec3 n=normalize(loc);
            float u=dot(n,sun);
            float dusk=smoothstep(-.09,.25,u);
            float mass=lfbm(n*4.31);
            float valleys=lfbm(n*15.73+3.8*mass);
            float coast=mass*.58+.42*valleys+.12*abs(n.z);
            float crust=lnoise(n*137.+valleys*4.);
            float fracture=abs(fract(5.6*valleys+1.28*mass+.21*crust)-.5);
            float snowcap=smoothstep(.39,.68,coast+.069*crust);
            vec3 shelf=mix(vec3(.21,.49,.61),vec3(.916,.958,.987),crust*.48+.52*snowcap);
            vec3 firn=mix(vec3(.023,.074,.142),vec3(.154,.418,.51),valleys);
            vec3 body=mix(firn,shelf,snowcap);
            body*=.79+.21*smoothstep(.016,.108,fracture);
            float valley=1.-smoothstep(.138,.38,length(n-vec3(1.,0.,0.)));
            body=mix(body,mix(vec3(.183,.12,.09),vec3(.86,.61,.37),valleys*.67+.33*crust),valley);
            vec3 colour=body*(.093+.87*smoothstep(-.17,.91,u));
            float edge=pow(1.-clamp(dot(n,eye),0.,1.),3.7);
            colour+=vec3(.18,.51,.93)*edge*(.27+.58*dusk);
            return colour;
        }
        vec3 debug_colour(vec3 bary,float dist){
            if(inspection==2)return lineview(bary);
            if(inspection==1)return vec3(1./(1.+max(0.,dist)*.013));
            return vec3(.23+.49*max(dot(normalize(slope),sun),0.));
        }

        """;
    private const string Ground=Uniforms+"""
        void fragment(){
            if(inspection>0){
                ALBEDO=vec3(0.);SPECULAR=0.;EMISSION=debug_colour(COLOR.rgb,-VERTEX.z);
            }else{
                vec3 n=normalize(slope);
                float altitude=UV.x;
                float d=length(loc.xz);
                float facing=dot(n,normalize(loc));
                float age=lfbm(loc*vec3(.19,.41,.31));
                float lamina=lnoise(loc*vec3(1.12,5.92,1.39)+age*3.1);
                float chips=lnoise(loc*4.91+lamina*.47);
                float grit=lnoise(loc*25.73);
                float veins=abs(fract(lnoise(loc*.64+age*1.07)*1.44+lamina*.12)-.5);
                float cleft=1.-smoothstep(.006,.028,veins);
                float granules=.76+.21*chips+.11*grit;
                float exposure=clamp((1.-facing)*2.38,0.,1.);
                float cavity=clamp(1.-UV.y*1.09,.36,1.17);
                vec3 rock=mix(vec3(.102,.13,.16),vec3(.54,.45,.381),age*.73+lamina*.27);
                rock*=.65+.74*lamina;
                float snowline=mix(10.6,.37,snow);
                float cover=smoothstep(snowline-2.1,snowline+.9,altitude+age*4.3-1.89);
                cover=max(cover,snow*(1.-smoothstep(2.1,5.4,altitude)));
                cover=cover*(1.-.88*exposure);
                float layer=lfbm(loc*vec3(.49,1.91,.81)+2.78*age);
                float ridge=abs(fract(4.1*layer+.23*age)-.5);
                float pack=smoothstep(.31,.72,.61*age+.31*layer+.18*chips);
                vec3 frost=mix(vec3(.128,.339,.458),vec3(.626,.715,.763),pack);
                frost*=.86+.19*smoothstep(.007,.086,ridge)+.11*grit;
                frost=mix(frost,vec3(.043,.177,.239),cleft*(.13+.39*(1.-smoothstep(2.1,6.5,altitude))));
                vec3 turf=mix(vec3(.081,.19,.132),vec3(.473,.557,.189),age*.45+lamina*.55);
                turf*=.83+.18*chips+.18*grit;
                float meadow=green*(1.-smoothstep(22.,40.,d))*(1.-smoothstep(5.1,8.9,altitude))*(1.-exposure)*
                    smoothstep(tide+.11,tide+.81,altitude)*smoothstep(.19,.57,age+.23*lamina);
                vec3 earth=mix(rock*vec3(.81,.93,1.08),turf,meadow);
                cover=max(cover,smoothstep(26.,48.,d)*smoothstep(3.87,8.1,altitude)*(.92-.58*exposure));
                if(tide>0.){
                    float strand=1.-smoothstep(.015,.37,abs(tide-altitude));
                    earth=mix(earth,vec3(.78,.685,.525)*(.67+.41*chips),strand);
                }
                vec3 colour=mix(earth,frost,cover)*cavity*granules;
                float sunlit=smoothstep(-.15,.24,dot(normalize(loc),sun));
                float mist=smoothstep(21.,74.,d)*.65;
                colour*=1.-.066*sunlit;
                ALBEDO=colour*(1.-mist*.79);
                ROUGHNESS=.82-cover*.33;
                SPECULAR=.21;
                EMISSION=mix(vec3(.014,.038,.088),vec3(.358,.545,.734),sunlit)*mist;
                EMISSION+=projected(vec3(0.))*vec3(1.13,.82,.53);
                ALBEDO*=1.-.48*max(transit(eclipse_a),transit(eclipse_b));
                // Blend into the same globe shader before the relief dips
                // below its sphere. Warp the seam with the geological field.
                if(d>36.){
                    float outer=smoothstep(42.,77.,d+11.*(age-.5));
                    float distance_fade=smoothstep(198.,282.,length(CAMERA_POSITION_WORLD));
                    outer*=max(distance_fade,smoothstep(64.,79.,d));
                    ALBEDO*=1.-outer;
                    SPECULAR*=1.-outer;
                    EMISSION=mix(EMISSION,ice_palette(normalize(CAMERA_POSITION_WORLD-loc)),outer);
                }
                if(tide>0.)EMISSION+=vec3(.12,.22,.21)*(1.-smoothstep(.016,.106,abs(altitude-tide)));
            }
        }
        """;
    private const string Water=Uniforms+"""
        void fragment(){
            if(inspection>0){
                ALBEDO=vec3(0.);SPECULAR=0.;EMISSION=debug_colour(COLOR.rgb,-VERTEX.z);
            }else{
                vec2 drift=vec2(cos(phase),sin(phase));
                vec3 p=vec3(loc.x*.94,loc.z*3.61,drift.y);
                float a=lnoise(p+drift.x);
                float b=lnoise(p*2.87-drift.y);
                float c=lnoise(p*11.29+drift.x);
                vec3 wn=normalize(slope+vec3((b-.5)*.073,0.,(a-.5)*.13+(c-.5)*.069));
                vec3 ray=mat3(INV_VIEW_MATRIX)*VIEW;
                vec3 sky=reflect(-ray,wn);
                float fresnel=pow(1.-clamp(dot(wn,ray),0.,1.),3.3);
                float light=smoothstep(-.16,.27,dot(normalize(loc),sun));
                float depth=max(0.,tide-UV.x);
                float shore=1.-smoothstep(.04,1.02,depth+.11*(b-.5));
                float foam=1.-smoothstep(.017,.147,depth+.067*(c-.5));
                vec3 base=mix(vec3(.012,.208,.326),vec3(.069,.672,.739),shore*.83+.14*a);
                base+=vec3(.018,.073,.083)*smoothstep(.32,.78,b);
                float ripple=lfbm(vec3(sky.x*6.4,sky.z*7.39,sky.y*4.8));
                float skyline=smoothstep(.099,.24,sky.y-.42*ripple);
                vec3 colour=mix(base,mix(vec3(.086,.184,.209),vec3(.59,.768,.926),skyline),fresnel*.85);
                colour+=pow(max(dot(sky,sun),0.),138.)*vec3(1.,.83,.51);
                colour+=vec3(.43,.58,.54)*foam*(.33+.54*b);
                colour+=vec3(.13,.17,.16)*max(0.,c-.72);
                ALBEDO=vec3(0.);SPECULAR=0.;
                EMISSION=projected(colour*(.28+.72*light));
            }
        }
        """;
    private const string Globe=Uniforms+"""
        void fragment(){
            vec3 colour=ice_palette(normalize(CAMERA_POSITION_WORLD-loc));
            ALBEDO=vec3(0.);SPECULAR=0.;
            EMISSION=inspection>0?(inspection==2?vec3(.017,.036,.071):debug_colour(COLOR.rgb,-VERTEX.z)):
                projected(colour);
        }
        """;
}
