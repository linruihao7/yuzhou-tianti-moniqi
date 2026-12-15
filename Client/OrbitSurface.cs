public partial class VistaSpace
{
    // OrbitalBase and CloudCommon precede this opaque SphereMesh material. Every
    // position, light ray and normal below is in the spinning globe's local frame.
    private const string SurfaceShader = """

varying float ground_visibility;

vec3 crust_warp(vec3 a) {
    return vec3(noise3d(a*3.1),noise3d(a*3.15+7.3),noise3d(a*3.04-8.4))-.48;
}

// Low frequencies of surface() without fragment derivatives. Use the same
// landforms for mesh displacement and for the horizon along a ray to the sun.
float crust_shape(vec3 a) {
    float sum = .032;
    float amp = .52;
    for (int i=0; i<4; i++) {
        sum += amp*noise3d(a);
        a = vec3(.8*a.x+.6*a.z, .36*a.x+.8*a.y-.48*a.z, -.48*a.x+.6*a.y+.64*a.z)*2.06 + vec3(12.73,36.81,3.19);
        amp *= .501;
    }
    return sum;
}

float terrain_altitude(vec3 p) {
    vec3 a = p + vec3(7.36,13.27,2.12)*float(planet_id);
    vec3 warp = crust_warp(a);
    float plains = crust_shape(a*2.37+.78*warp);
    float hills = crust_shape(a*14.1+1.64*warp);
    float ridge = pow(max(0.,1.-abs(hills-.50)*3.),3.);
    float relief = plains + .1775*(hills-.49) + .015*ridge;
    float ground = planet_id == 1 ? .29 : (planet_id == 3 ? .454 : .519);
    return .00242 * clamp((relief-ground)*(planet_id == 1 ? 2.1 : 3.6),0.,1.);
}

// Scatter impacts in a volume around the moon. Project them onto the tangent
// plane so the craters stay round across the poles and have no longitude seam.
// The four channels are elevation, albedo, rim shadow and the analytic slope
// along the sun ray. A slope computed in screen space made small rims shimmer.
vec4 impacts(vec3 p, float frequency) {
    vec3 s = p*frequency;
    vec3 cell = floor(s);
    vec3 f = fract(s);
    float mu = dot(p,star_direction);
    vec3 tangent = star_direction - p*mu;
    float cosine = max(.001,length(tangent));
    vec4 result = vec4(0.);
    for (int k=0; k<8; k++) {
        vec3 offset = vec3(float(k&1),float((k>>1)&1),float(k>>2));
        vec3 id = cell+offset;
        vec4 seed = textureLod(volume_map,(id.xy+id.z*vec2(37.,17.)+.5)/256.,0.);
        vec3 v = f-offset-.72*(seed.xyz-.5);
        float altitude = dot(v,p);
        float radius = .15+.239*seed.a;
        vec3 delta = (v-p*altitude)/radius;
        float r = length(delta);
        if (r<1.46 && abs(altitude)<.37) {
            float amount = (1.-smoothstep(.15,.37,abs(altitude)))*(.51+.49*seed.g);
            float bowl = 1.-smoothstep(.27,.98,r);
            float lip = exp(-pow(abs(r-.99)*6.5,2.));
            float center = (1.-smoothstep(.04,.29,r))*smoothstep(.24,.37,radius);
            float relief = -.83*bowl+.43*lip+.28*center;
            float along = dot(delta,tangent)/cosine;
            float distance_to_rim = sqrt(max(0.,1.-r*r+along*along))-along;
            float shade = 1.-smoothstep(-.035,.046,distance_to_rim*mu - .15*(.43-relief)*cosine);
            result.x += amount*radius*relief;
            result.y += amount*(.122*lip-.075*bowl+.067*center);
            result.z = max(result.z,amount*shade*(1.-smoothstep(.72,.98,r)));
            float t = clamp((r-.27)/.71,0.,1.);
            float c = clamp((r-.04)/.25,0.,1.);
            float gradient = .83*6.*t*(1.-t)/.71-.43*84.5*(r-.99)*lip;
            gradient -= .28*24.*c*(1.-c)*smoothstep(.24,.37,radius);
            result.w += amount*gradient*dot(delta,tangent)/max(.001,r);
        }
    }
    return result;
}

void vertex() {
    vec3 p = normalize(VERTEX*vec3(1.,-1.,1.));
    float high = 0.;
    ground_visibility = 1.;
    if (planet_id == 4) {
        high = clamp(impacts(p,2.67).x*.010 + impacts(p,6.7).x*.004,-.004,.0024);
    } else {
        high = terrain_altitude(p);
        float mu = dot(p,star_direction);
        if (mu > -.05 && mu < .34) {
            float distance_to_sample = .006;
            float occlusion = 0.;
            for (int j=0; j<3; j++) {
                vec3 ray = p*(1.+high) + star_direction*distance_to_sample;
                float clearance = length(ray)-1.-terrain_altitude(normalize(ray));
                occlusion = max(occlusion,1.-smoothstep(-.00026,.00003,clearance));
                distance_to_sample *= 2.36;
            }
            ground_visibility -= occlusion*smoothstep(-.05,.0,mu)*(1.-smoothstep(.22,.34,mu));
        }
    }
    VERTEX *= 1.+high;
    local_point = VERTEX*vec3(1.,-1.,1.);
}

// With one distant sun only the gradient along its projected direction contributes
// to insolation. Evaluate this gradient on the planet, independent of pixel quads.
float relief_profile(vec3 a, vec3 warp) {
    float plains = crust_shape(a*2.37+.78*warp);
    float hills = crust_shape(a*14.1+1.64*warp);
    float ridge = pow(max(0.,1.-abs(hills-.50)*3.),3.);
    return .009*plains+.0023*hills+.00063*ridge;
}
float ground_slope(vec3 a, vec3 warp, vec3 tangent, float detail) {
    float stride = mix(.014,.0033,detail);
    vec3 step_dir = tangent*stride;
    float rise = relief_profile(a+step_dir,warp)-relief_profile(a-step_dir,warp);
    float incline = rise/(2.*stride);
    return incline*inversesqrt(1.+incline*incline*49.);
}
float irradiance(float incidence) {
    return .5*(incidence+sqrt(incidence*incidence+.0027));
}

// Long wind swells carry a shorter cross-sea. Only resolved waves perturb
// the reflection. The rest widen the sun's image instead of sparkling.
vec3 sea_light(vec3 p, vec3 to_eye, vec3 sun, float detail, float slope_noise) {
    vec3 wind = normalize(vec3(.82,-.17,.46));
    vec3 crosswind = normalize(vec3(-.31,.29,.95));
    vec3 stream = p*31. + wind*clock_time*.31;
    float swell = noise3d(stream) - .5;
    float ripple = noise3d(stream*2.32 - crosswind*clock_time*.38 + .83*swell) - .5;
    float chop = noise3d(stream*3.35+1.8*ripple+crosswind*clock_time*.55)-.5;
    vec3 perturbed = normalize(p + detail*(wind*(swell*.088+ripple*.054+chop*.026) + crosswind*(ripple*.082+.054*slope_noise)));
    vec3 half_ray = sun+to_eye;
    half_ray *= inversesqrt(max(.0001,dot(half_ray,half_ray)));
    float nv = clamp(dot(perturbed,to_eye),0.,1.);
    float nh = clamp(dot(perturbed,half_ray),0.,1.);
    float nl = max(0.,dot(p,sun));
    float fr = .021 + .979*pow(1.-nv,5.);
    float glitter = .215*pow(nh,22.)+.51*pow(nh,79.)+.74*pow(nh,mix(174.,416.,detail));
    glitter *= 1.+detail*(.23*chop+.32*slope_noise);
    float trail = min(1.,.84+5.*fr)*smoothstep(0.,.30,nl);
    vec3 sky = mix(vec3(.018,.043,.085),vec3(.31,.415,.585),sqrt(fr));
    vec3 sunlight = mix(vec3(1.,.66,.40),vec3(1.,.95,.83),smoothstep(.04,.47,nl));
    return sky*sqrt(nl) + sunlight*glitter*trail;
}

// Place individual lamps in a thin volume on the coastline. The inverse local
// projection measures distances in pixels, so even on a low pass the lights
// remain small. Between scales, old lights stay in place as new ones resolve.
float shore_lights(vec3 p, vec3 pixel_x, vec3 pixel_y, float pixels, float cells) {
    float spacing = pixels/cells;
    float weight = smoothstep(2.3,5.6,spacing);
    if (weight<.001) return 0.;
    vec3 q = p*cells;
    vec3 cell = floor(q);
    vec3 f = fract(q);
    float brightness = 0.;
    for (int k=0; k<8; k++) {
        vec3 corner = vec3(float(k&1),float((k>>1)&1),float(k>>2));
        vec3 id = cell + corner;
        vec4 site = textureLod(volume_map,(id.xy+id.z*vec2(37.,17.)+.5)/256.,0.);
        vec3 v = f-corner-.68*(site.xyz-.5);
        float intensity = 1.-smoothstep(.18,.415,abs(dot(v,p)));
        intensity *= 1.-smoothstep(.42,.65,length(v));
        vec2 delta = vec2(dot(v,pixel_x),dot(v,pixel_y))/cells;
        float r2 = dot(delta,delta);
        float point_light = 1.32*exp(-r2*1.13)+.142*exp(-r2*.134);
        brightness += intensity*point_light*(.42+.65*site.a);
    }
    return brightness*weight;
}

void fragment() {
    vec3 p = normalize(local_point);
    vec3 to_eye = normalize(eye-local_point);
    vec3 sun = star_direction;
    float mu = dot(p,sun);
    float nv = clamp(dot(p,to_eye),0.,1.);
    float direct = max(0.,mu);
    float daylight = smoothstep(-.09,.18,mu);
    float flux = sqrt(clamp(stellar_flux,.34,1.55));
    float resolved = smoothstep(20.,180.,screen_radius)*smoothstep(.03,.47,nv);
    vec3 a = p + vec3(7.36,13.27,2.12)*float(planet_id);
    vec3 warp = crust_warp(a);
    float plains = surface(a*2.37 + .78*warp);
    float hills = surface(a*14.1 + 1.64*warp);
    float fine = surface(a*93.7);
    float detail = .71*(hills-.49)+.29*(fine-.51);
    float ridge = pow(max(0.,1.-abs(hills-.50)*3.),3.);
    float height = plains + detail*.25 + .015*ridge;
    float snowline = abs(p.y) + detail*.41;
    float frost = smoothstep(.80-.41*glaciation,.90-.40*glaciation,snowline);
    vec3 col;
    if (planet_id == 4) {
        vec4 large = impacts(p,2.67);
        vec4 medium = impacts(p,6.7)*(.29+.71*resolved);
        vec4 small = impacts(p,17.4)*resolved;
        float slope = .137*large.w + .132*medium.w + .098*small.w;
        float incidence = irradiance(mu-slope)*smoothstep(-.065,.048,mu);
        float lit = sqrt(incidence)*(.98-.71*max(large.z,max(medium.z,small.z)));
        float basalt = smoothstep(.315,.658,plains+.13*detail);
        vec3 rock = mix(vec3(.31,.31,.34),vec3(.72,.68,.63),basalt);
        rock += .31*detail + large.y + medium.y + small.y + .13*(fine-.5);
        col = rock*(vec3(.048,.057,.081)+lit*flux) + vec3(.013,.020,.035)*(1.-nv);
    } else {
        float coast_width = mix(.031,.0072,resolved);
        float land = smoothstep(.5195-coast_width,.5195+coast_width,height);
        float mountains = smoothstep(.53,.72,height + .064*ridge);
        float slope = ground_slope(a,warp,sun-p*mu,resolved)*(.48+.69*mountains);
        vec3 base;
        vec3 reflectance = vec3(0.);
        if (planet_id == 2) {
            float dryness = noise3d(a*3.1+warp*.71+vec3(9.4,11.1,.22));
            float sand = smoothstep(.56,.81,dryness + .12*sin(p.y*9.) + .10*detail);
            float shelf = smoothstep(.406,.535,height);
            float lagoon = smoothstep(.488,.524,height);
            vec3 ocean = mix(vec3(.011,.067,.119),vec3(.021,.162,.226),shelf);
            ocean = mix(ocean,vec3(.107,.357,.354),lagoon);
            ocean += vec3(.012,.044,.058)*(plains+detail);
            float snow = smoothstep(.675,.792,height + .074*ridge);
            vec3 plants = mix(vec3(.062,.161,.091),vec3(.43,.432,.242),clamp(.095+hills*.69+detail*1.1,0.,1.));
            vec3 solid = mix(plants,vec3(.70,.536,.383)+detail*.3,sand);
            solid = mix(solid,vec3(.455,.382,.31)+.19*detail,mountains*.83);
            solid = mix(solid,vec3(.82,.847,.86),snow);
            solid += .096*(fine-.46)+.052*(ridge-.44);
            float beach = 1.-smoothstep(.519,.541,height);
            solid = mix(solid,vec3(.64,.595,.418),beach*.55);
            base = mix(ocean,solid,land);
            reflectance = sea_light(p,to_eye,sun,resolved,fine-.5)*(1.-land)*(1.-frost);
            slope *= max(land,.28*frost);
        } else if (planet_id == 1) {
            float strata = sin(height*79.4+detail*17.)*resolved;
            vec3 rust = mix(vec3(.315,.104,.056),vec3(.845,.441,.19),smoothstep(.24,.68,height));
            base = mix(rust,vec3(.95,.71,.43),smoothstep(.524,.704,hills+.034*strata));
            base += .019*strata+.064*ridge+.18*detail;
            frost *= .52;
        } else {
            float crack = exp(-abs(plains+.26*detail-.523)*107.)*resolved;
            base = mix(vec3(.014,.097,.20),vec3(.12,.42,.53),smoothstep(.24,.68,height));
            base = mix(base,vec3(.71,.825,.90)+detail*.28,smoothstep(.46,.552,height+.15*abs(p.y)));
            base += ridge*.054-.16*crack;
            frost *= .61;
        }
        base = mix(base,vec3(.80,.856,.909)+detail*.24,frost);

        // Intersect the light ray with the base of the independent cloud shell.
        // This also offsets a cloud's shadow correctly at a grazing sun angle.
        float along = dot(local_point,sun);
        float ray = sqrt(max(0.,along*along+1.009*1.009-dot(local_point,local_point)))-along;
        float cover = cloudCover(normalize(local_point+sun*ray));
        float cloud_light = 1.-.40*cover;
        float incidence = irradiance(mu-slope);
        float sky_light = .088*daylight+.18*sqrt(direct);
        float diffuse = sqrt(incidence)*smoothstep(-.055,.095,mu)*(.78+.22*direct);
        float beam = diffuse*mix(.29,1.,ground_visibility);
        vec3 tint = mix(vec3(1.,.661,.463),vec3(1.045,1.009,.962),smoothstep(.025,.372,mu));
        vec3 bounce = vec3(.040,.065,.119)+vec3(.47,.62,.87)*sky_light*flux;
        col = base*(bounce+tint*beam*cloud_light*flux)+reflectance*cloud_light*flux;
        col += vec3(.003,.009,.022)*(1.-daylight);

        if(city_count>0 && mu<.05) {
            float px = 1./max(90.,screen_radius);
            float dark = (1.-smoothstep(-.17,.045,mu))*(1.-.50*cover)*smoothstep(.04,.31,nv);
            for(int i=0;i<12;i++) {
                if(i>=city_count)break;
                vec4 site=city_sites[i];
                vec3 offset=p-site.xyz;
                float d2=dot(offset,offset);
                float reach=.027+.043*min(1.4,site.w);
                if(d2>7.*reach*reach)continue;
                float r2=d2/(reach*reach);
                float scatter=noise3d(offset*197.+vec3(8.,29.,-9.));
                float mask=exp(-r2*(1.+1.2*scatter));
                float grain=noise3d(offset*447.+vec3(2.,7.,3.));
                float windows=smoothstep(.53,.76,grain+.19*(scatter-.42));
                float core=exp(-d2/max(.000036,3.2*px*px));
                float lamps=(.26+1.16*site.w)*mask*(.13+1.7*windows)*(.39+.99*scatter);
                col+=dark*(vec3(1.,.58,.234)*lamps+vec3(1.27,1.1,.74)*core);
            }
        } else if (city_count<0 && towns>0.) {
            vec3 dx = dFdx(p);
            vec3 dy = dFdy(p);
            vec3 u = cross(dy,p);
            vec3 v = cross(p,dx);
            float det = dot(dx,u);
            float inv = sign(det)/max(abs(det),.0000000001);
            float pixels = sqrt(abs(inv));
            float group = .69*noise3d(a*18.+vec3(3.1,1.6,7.4))+.31*noise3d(a*91.);
            float coast = exp(-abs(height-.541)*23.);
            float ground = planet_id == 2 ? land*(.19+.81*coast) : .28;
            float city = smoothstep(.435,.718,group)*ground*towns;
            float dark = 1.-smoothstep(-.22,.01,mu);
            float visibility = city*dark*(1.-frost)*(1.-.60*cover)*smoothstep(.04,.31,nv);
            if (visibility>.001) {
                float lamps = shore_lights(p,u*inv,v*inv,pixels,49.7);
                lamps += shore_lights(p,u*inv,v*inv,pixels,178.4);
                lamps += shore_lights(p,u*inv,v*inv,pixels,661.1);
                col += vec3(1.,.597,.263)*visibility*(.023+1.27*lamps);
            }
        }
    }
    float peak = max(col.r,max(col.g,col.b));
    float shoulder = max(0.,peak-.735);
    col *= (.735+.265*(1.-exp(-shoulder*3.774)))/max(.735,peak);
    ALBEDO = max(col,vec3(0.))*eclipse(local_point);
}
""";
}
