public partial class VistaSpace
{
    // Shared local coordinates keep the projected cloud shadows in step with the moving weather.
    private const string CloudCommon = """

vec2 cloudLayers(vec3 p) {
    float a = clock_time * .0058;
    p.xz = spin(p.xz, a + .058*sin(6.3*p.y + .22*sin(a*1.9)) + .016*sin(11.0*p.y-a));
    // One compact low-pressure cell, advected with the rest of the mid-latitude flow.
    vec3 pole = normalize(vec3(-.78,-.36,.51));
    float radial = max(0.0,2.0-2.0*dot(p,pole));
    float eddy = exp(-radial*315.0);
    if(radial < .028 && planet_id==2) {
        float twist = (2.08+.28*sin(a*3.5))*eddy;
        p = p*cos(twist)+cross(pole,p)*sin(twist)+pole*dot(pole,p)*(1.0-cos(twist));
    }
    // Meridian shear bends fronts without projecting a flat image onto the sphere.
    vec3 seed = vec3(3.53,17.79,5.21)*float(planet_id);
    vec3 drift = vec3(.23,-.31,.26)*a;
    vec3 w = p*3.6+seed;
    vec3 wind = vec3(noise3d(w+drift),noise3d(w.yzx+13.7-drift),noise3d(w.zxy-7.6+drift))-.5;
    vec3 q = p+.108*wind;
    float front = noise3d(q*vec3(4.1,9.7,4.1)+seed);
    q.y += .027*(front-.5);
    q.xz = spin(q.xz,.108*(front-.5));
    vec3 v = q*vec3(10.2,16.8,10.2)+seed;
    float bank = noise3d(v);
    // Small convective cells form within the moving front. Do not multiply large-scale
    // horizontal shear into every octave: it would stretch droplets into parallel streaks.
    vec3 b = (mix(p,q,.54)*vec3(23.1,33.7,23.1)+seed).yzx + .69*wind + drift*.48;
    float curl = noise3d(b);
    vec3 f = (p.zxy+wind.zxy*.069)*54.3 + vec3(.63,-.43,.37)*(curl-.5)+seed-drift*.61;
    float tufts = noise3d(f);
    vec3 cells = p*121.0+wind*5.1+drift*1.5+tufts*.91;
    float fringe = noise3d(cells);
    float grain = noise3d(cells.zxy*2.17-drift);
    float detail = mix(.5,noise3d(cells.yzx*4.79+drift*.67),smoothstep(145.0,530.0,screen_radius));
    float coverage = .218*front + .206*bank + .154*curl + .149*tufts + .122*fringe + .093*grain + .058*detail;
    // Only resolve the smallest billows when close enough for their footprint to span several pixels.
    if(screen_radius > 535.0) {
        vec3 tops = cells.zxy*9.73+vec3(detail,-grain,fringe)*.71;
        float edge = .038*(noise3d(tops)-.5)+.019*(noise3d(tops.yzx*2.07-drift)-.5);
        coverage += edge*smoothstep(535.0,1140.0,screen_radius);
    }
    if(planet_id==2) coverage += .057*eddy-.115*exp(-radial*16500.0);
    float stratus = smoothstep(.487,.683,coverage-.022*glaciation);
    float cirrus = smoothstep(.557,.823,.30*bank+.31*curl+.19*tufts+.11*fringe+.09*grain);
    if(planet_id==1) return vec2(.17*stratus,.23*cirrus);
    if(planet_id==3) return vec2(.63*stratus,.72*cirrus);
    return vec2(stratus,cirrus);
}

float cloudCover(vec3 p) {
    vec2 c = cloudLayers(p);
    return clamp(c.x+.31*c.y,0.0,1.0);
}

""";

    private const string WeatherShader = """

void fragment() {
    // Intersect a camera ray with both radii. The two sampled heights have distinct parallax,
    // going from small offsets at the nadir to long, nearly horizontal paths at the limb.
    vec3 ray = normalize(local_point-eye);
    vec3 foot = local_point-ray*dot(ray,local_point);
    float b2 = dot(foot,foot);
    float top = -sqrt(max(0.0,1.016*1.016-b2));
    float base = -sqrt(max(0.0,1.003*1.003-b2));
    float span = base-top;
    vec3 high = normalize(foot+ray*(top+span*.26));
    vec3 low = normalize(foot+ray*(top+span*.73));
    vec3 mid = normalize(high+low);
    vec2 upper = cloudLayers(high);
    vec2 lower = cloudLayers(low);
    float anvil = upper.x*smoothstep(.18,.87,upper.x);
    float veil = .34*upper.y+.81*anvil;
    float body = lower.x*(.91+.52*lower.x)+.14*lower.y;
    float path = min(2.7,span/.013);
    // Tangential rays lose contrast through the haze before the outer edge of the mesh.
    float fade = 1.0-smoothstep(.997*.997,1.006*1.006,b2);
    float extinction = (veil+body)*path*fade;
    float opacity = 1.0-exp(-extinction);

    // Slant illumination of elevated cloud tops and occlusion of lower billows by up-sun banks.
    float mu = dot(mid,star_direction);
    float alt = max(0.0,mu);
    float length_to_top = .012/(sqrt(alt*alt+.012)+alt);
    float shade = cloudCover(normalize(mid+star_direction*length_to_top));
    float face = clamp(.55+.65*(lower.x-shade)+.26*(upper.x-lower.x),.0,1.0);
    float lit = smoothstep(-.14,.11,mu);
    float gold = exp(-abs(mu+.03)*10.5);
    float diffuse = (.36+.59*sqrt(alt))*(.84+.29*face);
    float silver = smoothstep(.68,1.0,dot(ray,star_direction))*(1.0-.8*opacity);
    vec3 hue = vec3(1.0,.987,.961);
    if(planet_id==1) hue = vec3(1.0,.77,.52);
    if(planet_id==3) hue = vec3(.85,.96,1.0);
    vec3 light = hue*vec3(1.0,1.0-.35*gold,1.0-.59*gold);
    vec3 ambient = vec3(.016,.026,.054)+vec3(.045,.076,.116)*lit;
    vec3 col = ambient + light*((diffuse+.33*silver)*lit+.21*gold);
    col *= 1.0+smoothstep(535.0,1140.0,screen_radius)*(.094*(face-.55)-.036*shade);
    col *= clamp(.86+.14*sqrt(max(.0,stellar_flux)),.81,1.11);
    ALBEDO = min(col,vec3(1.0))*eclipse(local_point);
    ALPHA = opacity;
}

""";

    private const string AirShader = """

void fragment() {
    // Measure the length of the near-side atmosphere in planet radii. Rays that miss the solid
    // surface also see the far side of the shell. No screen-space rim or fixed-width outline.
    vec3 ray = normalize(local_point-eye);
    vec3 foot = local_point-ray*dot(ray,local_point);
    float b2 = dot(foot,foot);
    float enter = sqrt(max(.0,1.064*1.064-b2));
    float stop = sqrt(max(.0,1.0-b2));
    float travel = enter-stop;
    float far_side = smoothstep(1.0,1.004,b2);
    float toward = clamp(dot(ray,star_direction),-1.0,1.0);
    float phase_r = .84+.34*toward*toward;
    float phase_m = .144/pow(max(.118,1.49-1.4*toward),1.5);
    vec3 scatter = vec3(.24,.56,1.0);
    vec3 extinction = vec3(.043,.097,.203);
    float density = 1.13;
    if(planet_id==1) {
        scatter = vec3(1.0,.50,.27);
        extinction = vec3(.045,.12,.24);
        density = .63;
    }
    if(planet_id==3) {
        scatter = vec3(.24,.68,.93);
        extinction = vec3(.06,.12,.18);
        density = .83;
    }

    // Integrate extinction and single scattering with shorter steps near dense low altitudes.
    // The slant column towards the star includes the planet's shadow through the twilight band.
    vec3 sum = vec3(.0);
    float trans = 1.0;
    float last = enter;
    for(int i=1;i<=7;i++) {
        float fraction = 1.0-float(i)/7.0;
        float t = stop+travel*fraction*fraction;
        float ds = last-t;
        vec3 pos = foot-ray*((last+t)*.5);
        last = t;
        float r = length(pos);
        float h = max(.0,r-1.0);
        float mu = dot(pos,star_direction)/r;
        float under = min(.0,mu);
        float tangent = h-.5*r*under*under;
        float sun = smoothstep(-.0017,.0017,tangent+.35*max(.0,mu));
        float gas = exp(-h*126.0);
        float aerosol = gas*gas*gas;
        float column = exp(-126.0*max(.0,tangent))*inversesqrt(.0056+max(.0,mu)*max(.0,mu));
        column *= density*(1.0+.88*smoothstep(.0,.17,-mu));
        vec3 beam = exp(-extinction*column);
        vec3 color = scatter*phase_r*gas*10.3 + vec3(1.0,.90,.77)*(.43+phase_m)*aerosol*10.8;
        float near_limb = smoothstep(.90,1.0,b2);
        color *= 1.0+near_limb*(.24+.34*smoothstep(.18,.97,toward));
        float depth = density*ds*(1.0+far_side)*(gas*10.3+aerosol*4.3);
        float absorbed = 1.0-exp(-depth);
        vec3 source = color/max(.00001,gas*10.3+aerosol*4.3);
        sum += trans*absorbed*sun*beam*source;
        trans *= 1.0-absorbed;
    }
    float alpha = 1.0-trans;
    vec3 rgb = sum/max(.0001,alpha);
    rgb *= clamp(.88+.12*sqrt(max(.0,stellar_flux)),.76,1.15);
    ALBEDO = min(rgb,vec3(1.0));
    ALPHA = alpha*clamp(max(rgb.r,max(rgb.g,rgb.b))*3.0,.0,1.0);
}

""";
}
