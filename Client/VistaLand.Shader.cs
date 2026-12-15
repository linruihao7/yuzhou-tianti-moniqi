public partial class VistaLand
{
    // The sprite covers four world extents so dragging out beyond a headland reveals uninterrupted water.
    private const string LandShader = """
shader_type canvas_item;
render_mode unshaded;
uniform sampler2D objects : filter_nearest, repeat_disable;
uniform sampler2D works : filter_nearest, repeat_disable;
uniform bool developed = false;
uniform sampler2D trails : filter_nearest, repeat_disable;
uniform int used_trails;
uniform sampler2D weather : filter_linear, repeat_disable;
uniform sampler2D mist : filter_linear, repeat_enable;
uniform float clock;
uniform float daylight;
uniform float season;
uniform float incident;
uniform bool quiet;
uniform bool growing;
uniform bool ecological;
uniform bool harbor;
uniform int biome;
uniform int sector;
uniform bool ice_coast;
uniform float cultivation;
varying vec4 tint;
void vertex() {
    tint = COLOR;
}
void fragment() {
    vec2 uv = (UV-0.5) * 4.0 + 0.5;
    vec2 p = floor(uv * vec2(1600.0,1000.0));
    vec4 base = texture(TEXTURE, uv);
    vec4 obj = texture(objects, uv);
    vec4 local_climate = texture(weather,uv);
    float d = base.a * 255.0;
    float f = obj.a * 255.0;
    vec2 wind = vec2(clock*0.012,clock*0.006);
    float clouds = texture(mist, p/vec2(1140.0,720.0) - wind).r;
    float puff = texture(mist, p/vec2(230.0,155.0) - wind*3.0).r;
    float g = texture(mist,p/256.0).r;
    float snow_noise = texture(mist,p/vec2(380.0,345.0)).r;
    float autumn = smoothstep(0.46,0.72,season)*(1.0-smoothstep(0.79,0.95,season));
    float winter = smoothstep(0.75,0.98,season) + (1.0-smoothstep(0.0,0.11,season));
    float chill = clamp(local_climate.x + winter*0.065,0.0,1.0);
    float heat = local_climate.y;
    float frost = chill - .3 + (snow_noise-.5)*.8 + (g-.5)*.33 + .04*(texture(mist,p/vec2(37.0,22.0)).r-.5);
    float ice = smoothstep(0.03,0.33,frost);
    bool water = d<120.0;
    bool rock = f>160.0;
    bool grass = d>210.0;
    bool path = f>65.0 && f<82.0 && harbor;
    bool foliage = f>82.0 && f<156.0 && growing;
    vec3 c = base.rgb;
    if(water) {
        vec2 edge = min(uv, 1.0-uv);
        float extent = smoothstep(0.0,0.042,min(edge.x,edge.y));
        c = mix(vec3(0.094,0.345,0.506),c,extent);
        d = mix(110.0,d,extent);
        float crest = sin(d*0.79 - clock*1.9 + (g-0.5)*1.5);
        vec2 waves = texture(mist,(p*vec2(0.61,2.6))/256.0 + wind*vec2(-2.0,1.6)).gb;
        vec2 ripple = texture(mist,(p*vec2(.93,3.7))/256.0 + wind*vec2(0.9,-1.3)).gb;
        c += (waves.x+ripple.x-1.0)*0.036;
        c += vec3(.22,.32,.33)*smoothstep(0.60,0.82,crest)*(1.0-smoothstep(3.0,14.0,d))*(.42+.36*puff);
        float sun = smoothstep(.782,.9,waves.x*.6+ripple.x*.4);
        c += vec3(.5,.56,.49)*sun*(quiet ? .28 : .73);
        float current = sin(p.y*.55+p.x*.08-clock*2.11+3.5*puff);
        c += vec3(.13,.18,.16)*smoothstep(.86,.97,current)*smoothstep(.59,.9,ripple.x)*(quiet ? .33 : .72);
        c = mix(c, vec3(.32,.52,.67)+c*.41, step(2.5,float(biome))*.65);
        c = mix(c, vec3(.53,.74,.81)+vec3(.27)*waves.x, smoothstep(.55,.94,chill+.15*(g-.4))*.86);
        if(biome==1) c = mix(c,vec3(.39,.19,.19)+.48*c,0.67);
        if(ecological && texture(trails,uv).a>.49) {
            // Only the river's shallow shelf is exposed at low water.
            // The town, bridge deck and open sea never move with the banks.
            float low = 1.0-local_climate.a;
            float margin = low*low*9.5 + (.5-puff)*1.6;
            float ford = 1.0-smoothstep(margin-1.8,margin+1.2,d);
            vec3 silt = mix(vec3(.45,.34,.18), vec3(.83,.71,.45), .31+.57*g);
            silt = mix(silt,vec3(.64,.76,.77),ice*.82);
            c = mix(c, silt, ford);
            c += vec3(.15,.25,.22)*max(0.,1.-abs(d-margin-1.))*low;
            if (ford>.65) foliage=false;
        }
    } else if(grass) {
        if(!growing) {
            float h=dot(c,vec3(.33,.57,.1));
            c = mix(vec3(.39,.30,.30),vec3(.86,.71,.51),smoothstep(.4,.81,h));
            if(biome==3) c = mix(vec3(.36,.48,.59),vec3(.82,.9,.93),h);
        } else {
            c = mix(c,c*vec3(1.12,.91,.74),autumn*.86);
            c = mix(c,c*vec3(1.31,.84,.56),heat);
            if(ecological) {
                float bald = 1.0-smoothstep(.04,.83,local_climate.b+.22*(puff-.5)+.18*(g-.5));
                c = mix(c, vec3(.71,.55,.33)*(.85+.29*g), bald*.82);
                if(f<110.0 && bald>.23+.65*g) foliage=false;
            }
            if(biome==3) c=mix(c,c*vec3(.7,1.0,1.18),.67);
        }
        c=mix(c,vec3(.49,.59,.69)+c*.42,ice*.98);
    }
    if(ice_coast) {
        // A founding charter cannot green an entire ice coast in one frame.
        // Keep the same rock ledges, shore and frost patterns across the census.
        float stone=texture(mist,(p+vec2(17.,73.))/vec2(92.,54.)).r;
        float pebble=texture(mist,(p+.5)/256.).b;
        float tide=texture(mist,p*vec2(.0024,.0057)+vec2(.23,.37)).r;
        float rim=texture(mist,p*vec2(.008,.051)+vec2(.18,.41)).g;
        float ledge=.56*stone+.39*tide+.05*rim+.07*(pebble-.5);
        if(grass) {
            vec3 scree=mix(vec3(.295,.344,.405),vec3(.61,.655,.675),smoothstep(.27,.68,ledge));
            float lip=smoothstep(.42,.445,ledge)*(1.-smoothstep(.458,.49,ledge));
            scree+=vec3(.085,.08,.065)*lip;
            vec3 snow=mix(vec3(.57,.693,.754),vec3(.858,.902,.914),clamp(g+rim*.28,0.,1.));
            float amount=smoothstep(.40,.59,ledge+.154*chill+.056*winter);
            c=mix(scree,snow,amount);
            c+=vec3(.067,.064,.058)*(pebble-.45)+.039*(rim-.38);
            if(pebble>.963 && stone<.56)c*=.72;
            if(pebble<.058 && ledge<.57)c+=.126;
            float moss=smoothstep(.45,.705,.58*puff+.42*stone+.24*(g-.5));
            c=mix(c,vec3(.49,.601,.445)*(.75+.44*g),moss*cultivation*.53);
        }
        foliage=foliage && cultivation>.001;
    }
    vec3 ground = c;
    if(rock || path || foliage) {
        c = obj.rgb;
        if(path) {
            c=mix(c,vec3(.85,.89,.93),ice*.4);
        }
        if(foliage) {
            if(!quiet && obj.g>.46) {
                float gust = sin(clock*1.67 + p.x*.033 - p.y*.024) * .40 + 1.65 * (puff-.43);
                vec4 leaf = texture(objects,uv + vec2(0.000625,0.0)*floor(gust+.5));
                if (leaf.a>.32 && leaf.a<.61) c = leaf.rgb;
            }
            c=mix(c,c*vec3(1.82,.87,.60),autumn*(.45+.55*g));
            c=mix(c,c*vec3(1.5,.87,.67),heat);
            c=mix(c,vec3(.55,.66,.76)+c*.38,ice*smoothstep(.23,.54,c.g));
            c+=.027*(puff-.5);
            if(ice_coast) {
                vec3 lichen=mix(vec3(.08,.216,.21),vec3(.713,.798,.787),c.g);
                c=mix(ground,lichen,smoothstep(.01,1.,cultivation));
            }
        }
        if(rock) {
            if(biome==1 || heat>.35) c=mix(c,c*vec3(1.31,.76,.48),max(heat,0.61));
            c=mix(c,vec3(.74,.85,.92),ice*.46);
        }
    }
    if(developed && !water) {
        vec4 cut = texture(works,uv);
        if(cut.a>.5) {
            c = mix(cut.rgb,vec3(.74,.85,.92),ice*.46);
        } else if(cut.r>0.0) {
            float grain = mix(texture(mist, (p+0.5)/256.0).b, texture(mist, (p*.24+.5)/256.0).g,.45);
            vec3 dust = mix(vec3(.69,.535,.315),vec3(.53,.485,.39),cut.b);
            dust *= .81+.15*puff+.29*grain;
            if(cut.b>.35 && grain>.84) dust+=vec3(.14,.13,.12);
            dust = mix(dust,vec3(.67,.75,.79),.59*ice);
            vec3 under = mix(ground,dust,cut.g*.94);
            c = mix(c,under,smoothstep(.075,.92,cut.r));
        }
    }
    if(used_trails!=0 && !water) {
        vec4 trail=texture(trails,uv);
        int n=int(trail.a*255.0+.5)&127;
        if(n>0 && (used_trails & (1 << (n-1)))!=0) c=mix(trail.rgb,vec3(.85,.89,.93),ice*.4);
    }
    if(biome==1) c*=vec3(1.08,.90,.76);
    if(sector==1)c*=water?vec3(.94,1.14,.935):vec3(1.11,.96,.82);
    if(sector==2)c*=water?vec3(.74,.92,1.14):vec3(.84,.985,1.08);
    float warm=clamp((incident-.94)*3.3,ice_coast?-.29:-1.0,1.0);
    c*=vec3(1.0+.22*warm,1.0+.088*warm,1.0-.14*warm);
    float shadow=smoothstep(.47,.73,clouds+.16*(puff-.45));
    c*=mix(vec3(1.035,1.025,1.0),vec3(.72,.81,.87),shadow);
    c=mix(c*vec3(.36,.49,.72)+vec3(.017,.039,.085),c,daylight);
    c*=mix(vec3(1.0),vec3(1.11,.96,.86),4.0*daylight*(1.0-daylight));
    COLOR=vec4(c,1.0)*tint;
}
""";
}
