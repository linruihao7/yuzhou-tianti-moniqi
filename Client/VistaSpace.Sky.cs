public partial class VistaSpace
{
    // The red and green components come from consecutive planes of the same repeatable field.
    private const string ShaderBase = """
shader_type canvas_item;
render_mode unshaded;
uniform sampler2D volume_map : repeat_enable, filter_linear;
uniform float clock_time = 0.0;
uniform float disc_scale = 1.31;
uniform float screen_radius = 100.0;

vec2 spin(vec2 p, float a) {
    return vec2(p.x*cos(a)-p.y*sin(a),p.x*sin(a)+p.y*cos(a));
}
float noise2d(vec2 p) {
    vec2 cell = floor(p);
    vec2 f = fract(p);
    return textureLod(volume_map,(cell + f*f*(3.0 - 2.0*f) + .5) / 256.0, 0.0).r;
}
float noise3d(vec3 p) {
    vec3 cell = floor(p);
    vec3 f = fract(p);
    vec3 v = f*f*(3.0 - 2.0*f);
    vec2 uv = cell.xy + cell.z*vec2(37.0,17.0) + v.xy;
    vec2 samples = textureLod(volume_map,(uv+.5)/256.0,0.0).rg;
    return mix(samples.x,samples.y,v.z);
}
float field(vec2 p) {
    float power_sum = .0;
    float amp = .52;
    for (int i=0; i<7; i++) {
        power_sum += amp*noise2d(p);
        p = vec2(p.x*1.61 - p.y*1.29, p.x*1.29 + p.y*1.61) + vec2(57.4, 13.2);
        amp *= .491;
    }
    return power_sum;
}
float surface(vec3 p) {
    float sum = 0.0;
    float amp = .52;
    // Suppress subpixel ridges, especially on the foreshortened limb and system map.
    float footprint = max(length(dFdx(p)),length(dFdy(p)));
    for (int i=0; i<7; i++) {
        sum += amp*mix(noise3d(p),.5,smoothstep(.62,2.1,footprint));
        p = vec3(.8*p.x+.6*p.z, .36*p.x+.8*p.y-.48*p.z, -.48*p.x+.6*p.y+.64*p.z)*2.06 + vec3(12.73,36.81,3.19);
        amp *= .501;
        footprint *= 2.06;
    }
    return sum;
}
""";

    private const string DeepSkyShader = """
uniform vec2 canvas_size;
uniform vec2 parallax;
uniform bool still_sky = false;
uniform float portrait;

// A cylindrical panorama stays well-conditioned through arbitrarily many revolutions.
// Positive yaw looks left. The orbit camera supplies minus pitch, the map a screen pan.
const float SKY_WIDTH = 2.56;
vec2 sky_chart(vec2 xy, float amount) {
    vec3 ray = normalize(vec3(xy,1.48));
    ray.yz = spin(ray.yz,parallax.y*amount*(1.-2.*portrait));
    float turn = fract(parallax.x/6.283185307+.5)-.5;
    float yaw = SKY_WIDTH*turn + (amount-.275)*1.48*sin(6.283185307*turn);
    return vec2(1.48*atan(ray.x,ray.z)-yaw,1.48*asin(clamp(ray.y,-1.,1.)));
}

// Each layer represents one magnitude range. Blur the pinpoints by the pixel footprint
// at low resolutions so dragging the camera cannot make individual stars blink.
vec3 pinpoints(vec2 chart, float frequency, float coverage, float size_720, float exposure) {
    vec2 coords = chart*frequency;
    float columns = round(frequency*SKY_WIDTH);
    coords.x = chart.x*columns/SKY_WIDTH;
    vec2 cell = floor(coords);
    cell.x = mod(cell.x,columns);
    vec4 h = textureLod(volume_map,(cell+.5)/256.0,0.0);
    vec2 delta = (fract(coords)-.16-.68*h.rg)*canvas_size.y/frequency;
    float luminosity = clamp((h.a+coverage-1.0)/coverage,0.0,1.0);
    float intensity = luminosity*(.28+.72*luminosity*luminosity);
    float width = max(.63,size_720*canvas_size.y/720.0)*(.9+.21*luminosity);
    float d2 = dot(delta,delta)/(width*width);
    float psf = exp(-d2*1.29);
    if (size_720>.75) {
        psf += .070*exp(-d2*.16) + .019*exp(-d2*.035);
    }
    vec3 tint = mix(vec3(.57,.74,1.),vec3(1.,.95,.86),smoothstep(.12,.77,h.b));
    tint = mix(tint,vec3(1.,.67,.42),smoothstep(.81,1.0,h.b));
    return tint*psf*intensity*exposure;
}

vec3 galaxy(vec2 far_sky, vec2 foreground, vec3 faint, vec3 clusters) {
    vec2 p = spin(far_sky,.49);

    // A broad disc of old stars, with an asymmetric central bulge and two irregular arms.
    // Keep the diffuse starlight and its resolved members on the same shell.
    vec2 warp = vec2(field(p*3.6+vec2(35.5,32.4)),
                     field(p*4.3+vec2(58.8,67.3)))-.51;
    float latitude = p.y + .044*sin(3.7*p.x+.34) + warp.y*.16;
    float belt = exp(-abs(latitude)*4.4);
    float arm = exp(-abs(latitude+.14*warp.x+.036)*12.);
    float second = exp(-abs(latitude-.21*warp.y-.082)*15.);
    vec2 hub = vec2((p.x+.23)*2.85,(latitude-.013)*6.1);
    float bulge = exp(-dot(hub,hub));
    vec2 gas = p*vec2(3.7,6.8) + warp*1.37;
    float cloud = field(gas+vec2(14.6,36.1));
    float knots = field(gas*2.87 + cloud*.46 + vec2(11.6,7.1));
    float filaments = smoothstep(.21,.86,cloud*.57+knots*.43+warp.y*.14);
    float light = (.34*arm+.20*second+.14*bulge)*(.24+1.56*filaments);
    float haze = (.14+.86*belt)*(.3+.7*cloud);

    // Dark molecular clouds absorb blue light more strongly than the warm stellar bulge.
    // The displaced dust lane crosses in front of the brightest regions of the galaxy.
    vec2 dust_plane = spin(foreground,.49);
    float wisps = field(dust_plane*vec2(8.6,13.7)+warp*1.58 + vec2(4.12,2.9));
    float shallow = field(dust_plane*vec2(27.1,54.4)+warp*3.8+wisps*.75);
    float rift = exp(-abs(latitude-.024*sin(p.x*12.)+.22*warp.x-.014)*21.);
    float depth = smoothstep(.41,.78,wisps*.61 + shallow*.39 + rift*.25);
    vec3 transmission = exp(-vec3(1.65,2.12,2.72)*depth*(.57+.78*belt));
    vec3 space = vec3(.005,.011,.024) + vec3(.012,.023,.043)*haze;
    vec3 veil = vec3(.061,.10,.165)*haze;
    float warm = clamp(.77*bulge+.35*arm+.31*warp.x+.17,0.,1.);
    vec3 glow = mix(vec3(.52,.68,.91),vec3(1.,.85,.68),warm);
    float emission = smoothstep(.59,.79,cloud+.16*warp.x)*smoothstep(.40,.79,knots);
    veil += vec3(.17,.068,.054)*emission*belt;

    float unresolved = noise2d(p*463.7)*noise2d(p*621.6);
    vec3 grains = faint*(.17+1.18*belt+light*3.3) + clusters*(.58+.68*belt);
    return space + transmission*(veil + glow*light*(.85+.6*unresolved) + grains);
}
void fragment() {
    vec2 screen = (UV-.5)*canvas_size/canvas_size.y;
    vec2 far_sky = sky_chart(screen,.216);
    vec2 dust = sky_chart(screen,.229);
    float offset = round(far_sky.x/SKY_WIDTH)*SKY_WIDTH;
    far_sky.x -= offset;
    dust.x -= offset;
    vec3 faint = pinpoints(far_sky,139.,.52,.49,.45);
    vec3 clusters = pinpoints(far_sky+3.12,82.,.49,.66,.74);
    vec3 space = galaxy(far_sky,dust,faint,clusters);
    // Crossfade the two overlapping edges of the dust field. Point sources are
    // already periodic, so they retain their exact positions across the seam.
    float seam = abs(far_sky.x)-.5*SKY_WIDTH;
    if (seam>-.26) {
        vec2 next = vec2(sign(far_sky.x)*SKY_WIDTH,0.);
        vec3 other = galaxy(far_sky-next,dust-next,faint,clusters);
        space = mix(space,other,smoothstep(-.26,.26,seam));
    }
    // Nearby stars have independent angular positions and remain visible across the rift.
    vec2 middle = sky_chart(screen,.254);
    vec2 close = sky_chart(screen,.302);
    space += pinpoints(middle+vec2(1.2,3.48),38.,.41,.76,.91);
    space += pinpoints(close+vec2(4.2,8.64),17.,.28,1.02,1.28);
    space += pinpoints(close+vec2(.17,3.67),7.5,.17,1.5,1.69);

    float side = (1.-smoothstep(.03,.47,UV.x))*(1.-smoothstep(.11,.54,abs(UV.y-.46)));
    float vignette = 1.-smoothstep(.09,.57,dot(UV-.5,UV-.5))*.45;
    float dither = textureLod(volume_map,FRAGCOORD.xy/256.0,0.0).a;
    COLOR = vec4(space*vignette*(1.-.54*portrait*side)+(dither-.5)*.006,1.);
}
""";

    private const string SolarShader = """
uniform float stellar_flux;
uniform vec2 spin_view;
void fragment() {
    vec2 p = (UV*2.0-1.0)*disc_scale;
    float r = length(p);
    float mu = sqrt(max(0.,1.-r*r));
    float px = 1./max(1.,screen_radius);
    float detail = smoothstep(15.,125.,screen_radius);
    float energy = clamp(stellar_flux,.32,1.7);
    float time = clock_time*.018;

    // Advect the granulation on a rotating photosphere, keeping it foreshortened at the limb.
    vec3 n = vec3(p,mu);
    n.yz = spin(n.yz,-spin_view.y);
    n.xz = spin(n.xz,time*(1.0-.18*n.y*n.y)-spin_view.x);
    float cells = surface(n*6.7+vec3(16.7,31.6,time*.9));
    float fine = surface(n*vec3(41.,49.,46.)+vec3(4.6,time*2.4,13.8)+cells*.31);
    float pores = noise3d(n*132.+fine*.62+vec3(time,12.,4.));
    float spots = (1.-smoothstep(.20,.30,cells+.13*(fine-.5)))*detail;
    float hot = smoothstep(.24,.79,fine*.66+cells*.18+pores*.16);
    float mantle = .36+.51*mu+(hot-.5)*(.16+.57*detail);
    vec3 body = mix(vec3(1.,.51,.14),vec3(1.,.97,.78),clamp(mantle,0.,1.));
    body = mix(body,vec3(.53,.20,.06),.58*spots);
    body *= .86+.14*min(1.,energy);
    body += vec3(.05,.075,.06)*(1.-detail);

    // Large curved streamers, chromospheric loops and a very wide, dim outer corona.
    // A gradual roll-off, in units of the available border, avoids a circular cutoff.
    vec2 dir = p/max(.02,r);
    float edge = max(0.,r-1.);
    float plume = field(dir*2.72 + vec2(7.52+time,-.4*edge));
    vec2 flow = spin(dir,edge*(plume-.46)*.68);
    float strands = field(flow*(11.6+1.7*edge) + vec2(.57*plume,17.3-time));
    float threads = smoothstep(.27,.83,.56*plume+.44*strands);
    float flare = max(0.,plume-.49);
    float loop = exp(-abs(edge-flare*.41)*(30.+32.*detail))*flare*threads;
    float opacity = exp(-edge*19.)*(.49+.18*threads) + loop*.96;
    opacity += exp(-edge*3.65)*(.16+.30*threads*threads);
    opacity += (.088+.11*threads)/((1.+edge*.75)*(1.+edge*.75));
    float border = clamp(edge/max(.01,disc_scale-1.),0.,1.);
    opacity *= (1.-smoothstep(.19,1.,border))*sqrt(energy);
    vec3 corona = mix(vec3(1.,.37,.105),vec3(1.,.62,.24),exp(-edge*2.8));
    corona += vec3(0.,.08,.05)*threads;
    float limb = 1.-smoothstep(1.-px*.86,1.+px*.86,r);
    COLOR = vec4(mix(corona,body,limb),mix(min(1.,opacity),1.,limb));
}
""";

    private const string LensShader = """
shader_type canvas_item;
render_mode blend_add, unshaded;
uniform vec2 canvas_size;
uniform vec2 source_pos;
uniform float power;
uniform float system_radius;
void fragment(){
    vec2 p = (UV*canvas_size-source_pos)/canvas_size.y;
    float r = length(p);
    // Smooth light scattering at sunrise. The camera supplies the visible solar fraction.
    float bloom = .70*exp(-r*53.) + .24*exp(-r*21.);
    float halo = .185*exp(-r*9.5)+.047*exp(-r*3.7);
    float haze = exp(-length(p*vec2(5.4,20.5)));
    vec3 sunlight = vec3(1.,.88,.69)*bloom + vec3(1.,.62,.31)*halo;
    sunlight += vec3(1.,.77,.55)*haze*.072;
    if(system_radius>0.) {
        float surface=max(0.,r-system_radius);
        vec3 warmth=vec3(1.,.57,.23);
        sunlight+=warmth*(.45*exp(-surface*17.)+.20*exp(-surface*5.2));
        sunlight+=vec3(.55,.68,1.)*.083*exp(-abs(p.y)*88.-abs(p.x)*3.1);
        sunlight*=.28+.72*smoothstep(system_radius*.91,system_radius*1.16,r);
    }
    COLOR = vec4(sunlight,power);
}
""";
}
