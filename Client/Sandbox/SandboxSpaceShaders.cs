using System;
using Godot;

namespace Cosmos.Client.Sandbox;

/// <summary>
/// Astronomical optical multi-shell shaders for Phase 3.5 3D Space Visuals:
/// - Deep Milky Way cosmos sky dome (anti-aliased 3-tier pinpoint stars + galactic dust lane)
/// - Boiling convection Star photosphere + volumetric filamentous Corona loops (adapted from HelioGallery / VistaSpace)
/// - Optical Gravitational-Lensing Black Hole (warped Einstein photon halo + volumetric swirling accretion disk, zero ugly cones!)
/// - Smooth Multi-Shell Optical Planets:
///   * Live 2D->3D Home Planet with sunlit day/night terminator, ocean specular sheen, independent drifting Cloud shell, and Rayleigh Fresnel atmosphere
///   * Geological Rocky Colony with delicate fine-scale craters & warm nocturnal city-light webs (zero warty displacement!)
///   * Silky banded Gas Giant with delicate storm vortex + high-frequency translucent Cassini-gap planetary rings with planet shadow!
///   * Serene pearlescent Ice World with fine hairline glowing cryo-rifts
/// </summary>
public static class SandboxSpaceShaders
{
    private const string Noise3DCommon = """
float hash3(vec3 q) {
    q = fract(q * vec3(0.1031, 0.1030, 0.0973));
    q += dot(q, q.yxz + 33.33);
    return fract((q.x + q.y) * q.z);
}
float noise_cell(vec3 q) {
    vec3 p = floor(q), f = fract(q);
    f = f * f * (3.0 - 2.0 * f);
    vec3 x = vec3(1.0, 0.0, 0.0), y = x.yxz, z = x.yzx;
    return mix(
        mix(mix(hash3(p), hash3(p + x), f.x), mix(hash3(p + y), hash3(p + x + y), f.x), f.y),
        mix(mix(hash3(p + z), hash3(p + x + z), f.x), mix(hash3(p + y + z), hash3(p + x + y + z), f.x), f.y),
        f.z);
}
float fbm3(vec3 p) {
    float sum = 0.0;
    float amp = 0.52;
    for (int i = 0; i < 5; i++) {
        sum += amp * noise_cell(p);
        p = p * 2.07 + vec3(13.1, 7.7, 29.3);
        amp *= 0.49;
    }
    return sum;
}
""";

    public const string SkyDomeCode = """
shader_type spatial;
render_mode unshaded, cull_front;
uniform float clock = 0.0;
varying vec3 sky_dir;
void vertex() { sky_dir = VERTEX; }
""" + Noise3DCommon + """
void fragment() {
    vec3 d = normalize(sky_dir);
    float gas = noise_cell(6.8 * d) + 0.42 * noise_cell(d * 15.5);
    float band = exp(-7.2 * abs(dot(d, normalize(vec3(0.32, 0.84, 0.14))) + 0.24 * (gas - 0.72)));
    float dust = smoothstep(0.45, 0.88, noise_cell(d * 11.0 + vec3(3.2, 1.8, 5.4)));
    vec3 c = vec3(0.007, 0.015, 0.036) + gas * band * vec3(0.048, 0.072, 0.132) * (1.0 - 0.48 * dust);
    c += band * smoothstep(0.55, 0.92, gas) * vec3(0.042, 0.024, 0.058);

    // 3 crisp anti-aliased pinpoint star layers
    for (int i = 0; i < 3; i++) {
        float freq = i == 0 ? 118.0 : (i == 1 ? 310.0 : 580.0);
        vec3 p = d * freq;
        vec3 cell = floor(p);
        float pick = hash3(cell);
        vec3 jitter = (vec3(hash3(cell + 1.3), hash3(cell + 5.7), hash3(cell + 9.1)) - 0.5) * 0.55;
        float r = length(fract(p) - 0.5 - jitter);
        float thresh = (i == 0 ? 0.968 : (i == 1 ? 0.960 : 0.955)) - band * 0.035;
        float a = smoothstep(thresh, 1.0, pick) * (1.0 - smoothstep(0.02, 0.18, r));
        float tw = 0.86 + 0.14 * sin(clock * 1.9 + pick * 75.0);
        vec3 st = mix(vec3(0.56, 0.78, 1.0), vec3(1.0, 0.86, 0.62), fract(pick * 217.3));
        c += a * tw * st * (i == 0 ? 1.45 : (i == 1 ? 0.95 : 0.58));
    }
    ALBEDO = c;
}
""";

    // Authentic fluid convection photosphere (adapted from HelioGallery.Sky.cs with customizable star tint!)
    public const string StarPhotosphereCode = """
shader_type spatial;
render_mode unshaded, cull_back;
uniform float clock = 0.0;
uniform vec3 star_tint = vec3(1.0, 0.82, 0.48);
varying vec3 point;
void vertex() { point = VERTEX; }
""" + Noise3DCommon + """
void fragment() {
    vec3 n = normalize(point);
    float limb = pow(clamp(dot(NORMAL, VIEW), 0.0, 1.0), 0.55);
    vec3 p = n * 6.2 + clock * vec3(0.012, 0.018, 0.024);
    float flow = noise_cell(p) + 0.54 * noise_cell(p * 2.42 + 8.0);
    float cells = noise_cell(4.2 * p + flow * 4.8);
    float footprint = max(length(dFdx(p)), length(dFdy(p)));
    float plasma = mix(noise_cell(16.0 * p + cells * 1.3 + clock * 0.09), 0.5, smoothstep(0.039, 0.14, footprint));
    float dust = mix(noise_cell(p * 42.0 + cells), 0.5, smoothstep(0.016, 0.05, footprint));
    float streak = 0.41 * flow + 0.37 * cells + 0.34 * plasma + 0.20 * dust;
    float hot = smoothstep(0.28, 1.24, streak);
    vec3 cool_col = star_tint * vec3(0.92, 0.28, 0.06);
    vec3 hot_col = mix(star_tint, vec3(1.0, 0.98, 0.86), 0.72);
    vec3 c = mix(cool_col, hot_col, hot);
    c *= mix(star_tint * vec3(1.0, 0.52, 0.24), vec3(1.0), limb);
    c *= 0.82 + 0.22 * smoothstep(0.28, 0.48, flow + cells * 0.11);
    ALBEDO = c;
}
""";

    // Authentic volumetric filamentous solar corona loops (vertex scaled 1.56x to match outer corona shell!)
    public const string StarCoronaCode = """
shader_type spatial;
render_mode unshaded, cull_back, depth_draw_never, blend_add;
uniform float clock = 0.0;
uniform vec3 eye_local = vec3(0.0, 0.0, 10.0);
uniform vec3 corona_tint = vec3(1.0, 0.52, 0.16);
varying vec3 point;
void vertex() { point = VERTEX * 1.56; }
""" + Noise3DCommon + """
void fragment() {
    vec3 ray = normalize(point - eye_local);
    vec3 proj = point - ray * dot(ray, point);
    float radius = length(proj);
    float h = max(0.0, radius - 1.0);
    vec3 n = proj / max(0.001, radius);
    float turn = noise_cell(n * 5.8 + clock * 0.025);
    vec3 strand = n * 24.0 + turn * 4.5 + h * vec3(3.0, -1.0, -5.0);
    float edge = noise_cell(strand + clock * 0.055);
    float outer = noise_cell(2.5 * strand + h * 7.2 - clock * 0.075);
    float loops = abs(h - 0.15 * smoothstep(0.36, 0.90, turn) * edge);
    float light = 0.65 * exp(-20.0 * h) * (0.85 + outer)
                + 0.38 * exp(-5.8 * h) * (0.50 + edge)
                + 0.78 * exp(-95.0 * loops) * smoothstep(0.24, 0.60, outer);
    ALBEDO = mix(corona_tint, corona_tint * vec3(1.0, 0.45, 0.18), edge) * 1.25;
    ALPHA = clamp(light * smoothstep(0.992, 1.012, radius) * (1.0 - smoothstep(0.34, 0.55, h)), 0.0, 1.0);
}
""";

    // Optical Gravitational-Lensing Black Hole (oriented cleanly to camera via LookAt in C#!)
    public const string BlackHoleLensBillboardCode = """
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, blend_add;
uniform float clock = 0.0;
varying vec2 quad_uv;
void vertex() {
    quad_uv = UV * 2.0 - 1.0;
}
float hash2(vec2 p) {
    p = fract(p * vec2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return fract(p.x * p.y);
}
float n2(vec2 p) {
    vec2 i = floor(p), f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    return mix(mix(hash2(i), hash2(i + vec2(1.0, 0.0)), f.x),
               mix(hash2(i + vec2(0.0, 1.0)), hash2(i + vec2(1.0, 1.0)), f.x), f.y);
}
void fragment() {
    vec2 p = quad_uv;
    float c0 = cos(0.22), s0 = sin(0.22);
    p = vec2(p.x * c0 - p.y * s0, p.x * s0 + p.y * c0);
    float r = length(p);
    if (r > 1.0) discard;

    // Shadow core matches the black event horizon sphere (~0.305 of quad radius)
    float shadow_r = 0.305;
    float photon_ring = exp(-abs(r - shadow_r) * 58.0) * 1.35 + exp(-max(0.0, r - shadow_r) * 16.0) * 0.28;

    // Warped upper & lower gravitational lensing Einstein halo (Interstellar Gargantua silhouette!)
    float warp_r = length(vec2(p.x * 0.90, p.y * 1.08));
    float lensed_arc = exp(-abs(warp_r - 0.405) * 20.0) * smoothstep(0.06, 0.38, abs(p.y)) * (1.0 - smoothstep(0.50, 0.92, r));
    float ang = atan(p.y, p.x);
    vec2 arc_uv = vec2(cos(ang - clock * 0.65), sin(ang - clock * 0.65));
    float swirl_arc = 0.72 + 0.28 * n2(arc_uv * 2.6 + vec2(warp_r * 8.0));

    // Wide tilted swirling equatorial accretion disk with periodic seamless spiral turbulence + Doppler beaming!
    vec2 dp = vec2(p.x, p.y * 3.8);
    float dr = length(dp);
    float disk_band = smoothstep(0.26, 0.35, dr) * (1.0 - smoothstep(0.58, 0.98, dr));
    float d_ang = atan(dp.y, dp.x);
    float sp1 = d_ang - clock * 1.15 + dr * 9.5;
    float sp2 = d_ang * 2.0 - clock * 1.85 + dr * 16.0;
    float streaks = 0.56 + 0.44 * n2(vec2(cos(sp1), sin(sp1)) * 2.4 + vec2(dr * 9.0, 2.3));
    float streaks2 = 0.66 + 0.34 * n2(vec2(cos(sp2), sin(sp2)) * 3.8 + vec2(dr * 15.0, 7.1));
    float doppler = 0.74 + 0.52 * clamp(-p.x * 1.5 + 0.18, -0.45, 0.75);
    float disk = disk_band * streaks * streaks2 * doppler;

    float outer_haze = exp(-max(0.0, r - 0.31) * 5.4) * 0.14;

    vec3 col_core = vec3(1.0, 0.92, 0.74);
    vec3 col_mid = vec3(1.0, 0.50, 0.14);
    vec3 col_outer = vec3(0.46, 0.24, 0.86);

    float heat = clamp(1.0 - smoothstep(0.30, 0.86, dr), 0.0, 1.0);
    vec3 disk_col = mix(col_outer, col_mid, smoothstep(0.0, 0.62, heat));
    disk_col = mix(disk_col, col_core, smoothstep(0.55, 1.0, heat) * streaks);

    vec3 total = col_core * photon_ring * 0.86
               + mix(col_mid, col_core, 0.45) * lensed_arc * swirl_arc * 0.92
               + disk_col * disk * 1.28
               + vec3(0.36, 0.20, 0.74) * outer_haze;

    float front_disk = disk * smoothstep(-0.03, 0.05, p.y);
    float mask = smoothstep(shadow_r - 0.012, shadow_r + 0.014, r);
    total = total * mask + disk_col * front_disk * (1.0 - mask) * 1.22;

    float alpha = clamp(max(max(total.r, total.g), total.b), 0.0, 1.0) * (1.0 - smoothstep(0.84, 1.0, r));
    ALBEDO = total;
    ALPHA = alpha;
}
""";

    // Live 2D->3D Home Planet surface shader with true sunlit day/night terminator, ocean sheen & organic night city glow!
    public const string HomePlanetSurfaceCode = """
shader_type spatial;
render_mode unshaded, cull_back;
uniform sampler2D terrain_tex : filter_linear, repeat_enable;
uniform vec3 star_dir_world = vec3(1.0, 0.2, 0.0);
uniform float city_glow = 0.65;
varying vec3 local_p;
varying vec3 world_n;
varying vec3 world_v;
void vertex() {
    local_p = VERTEX;
    world_n = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
    world_v = normalize(CAMERA_POSITION_WORLD - (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz);
}
""" + Noise3DCommon + """
void fragment() {
    vec4 tex = texture(terrain_tex, UV);
    vec3 col = tex.rgb;
    float tag = tex.a * 255.0;
    bool is_water = tag < 105.0;
    bool is_emissive = tag > 185.0 && tag < 240.0;

    vec3 n = normalize(world_n);
    vec3 l = normalize(star_dir_world);
    vec3 v = normalize(world_v);
    float ndl = dot(n, l);
    float day = smoothstep(-0.14, 0.24, ndl);
    float diffuse = max(0.0, ndl);
    float twilight = exp(-abs(ndl + 0.02) * 12.0) * 0.22;

    vec3 h = normalize(l + v);
    float spec = is_water ? pow(max(0.0, dot(n, h)), 42.0) * 0.45 * day : 0.0;

    float rim = pow(1.0 - clamp(dot(n, v), 0.0, 1.0), 3.2);
    vec3 lit = col * (0.09 + 0.98 * pow(diffuse, 0.78))
             + vec3(0.95, 0.44, 0.18) * twilight * col
             + vec3(1.0, 0.96, 0.88) * spec
             + vec3(0.22, 0.56, 0.96) * rim * (0.14 + 0.48 * day);

    // Organic warm night-side civilization light clusters (no grid dots!)
    if (!is_water && !is_emissive && city_glow > 0.01) {
        float night = smoothstep(0.08, -0.22, ndl);
        vec3 p = normalize(local_p);
        float region = smoothstep(0.55, 0.78, fbm3(p * 8.5 + vec3(3.1, 1.7, 5.4)));
        float spark = smoothstep(0.68, 0.90, noise_cell(p * 48.0));
        lit += vec3(1.0, 0.78, 0.38) * night * region * spark * city_glow * 0.85;
    }

    if (is_emissive) lit = mix(lit, col * 1.45, 0.85);

    ALBEDO = lit;
}
""";

    // Independent drifting translucent cloud shell (for HomePlanet & habitable colonies)
    public const string PlanetCloudShellCode = """
shader_type spatial;
render_mode unshaded, cull_back, depth_draw_never;
uniform float clock = 0.0;
uniform vec3 star_dir_world = vec3(1.0, 0.2, 0.0);
uniform float coverage = 0.48;
varying vec3 local_p;
varying vec3 world_n;
void vertex() {
    local_p = VERTEX;
    world_n = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}
""" + Noise3DCommon + """
void fragment() {
    vec3 p = normalize(local_p);
    float ang = clock * 0.035;
    vec3 q = vec3(p.x * cos(ang) - p.z * sin(ang), p.y * 1.45, p.x * sin(ang) + p.z * cos(ang));
    float warp = fbm3(q * 3.1 + vec3(2.4, 0.0, 7.1));
    float wisp = fbm3(q * 5.8 + vec3(warp * 1.4, -warp * 0.7, warp * 1.1));
    float mask = smoothstep(1.0 - coverage, 0.92, wisp);
    float ndl = dot(normalize(world_n), normalize(star_dir_world));
    float day = smoothstep(-0.18, 0.26, ndl);
    float dusk = exp(-abs(ndl + 0.02) * 10.0) * 0.35;
    vec3 col = mix(vec3(0.08, 0.12, 0.22), vec3(0.96, 0.98, 1.0), day);
    col += vec3(0.98, 0.48, 0.20) * dusk;
    ALBEDO = col;
    ALPHA = mask * 0.62;
}
""";

    // Optical Rayleigh Fresnel atmospheric rim shell (sun-direction aware!)
    public const string PlanetAtmoRimCode = """
shader_type spatial;
render_mode unshaded, cull_back, blend_add, depth_draw_never;
uniform vec3 atmo_tint = vec3(0.28, 0.68, 1.0);
uniform vec3 star_dir_world = vec3(1.0, 0.2, 0.0);
uniform float strength = 0.78;
varying vec3 world_n;
varying vec3 world_v;
void vertex() {
    world_n = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
    world_v = normalize(CAMERA_POSITION_WORLD - (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz);
}
void fragment() {
    vec3 n = normalize(world_n);
    vec3 v = normalize(world_v);
    float ndv = clamp(abs(dot(n, v)), 0.0, 1.0);
    // Feathery NASA-style Rayleigh glow that peaks near the planet limb and softly dissolves at the outer shell boundary!
    float fres = pow(1.0 - ndv, 2.8) * smoothstep(0.0, 0.42, ndv) * 1.45;
    float sun_side = smoothstep(-0.35, 0.55, dot(n, normalize(star_dir_world)));
    vec3 col = mix(atmo_tint * vec3(1.15, 0.65, 0.45), atmo_tint, sun_side);
    ALBEDO = col * 1.18;
    ALPHA = fres * strength * (0.14 + 0.86 * sun_side);
}
""";

    // Smooth Astronomical Surface Shader for Rocky / GasGiant / IceWorld / Moon (ZERO bumpy vertex warts!)
    public const string OpticalPlanetCode = """
shader_type spatial;
render_mode unshaded, cull_back;
uniform int planet_kind = 0; // 0=Rocky, 1=GasGiant, 2=IceWorld, 3=Moon
uniform vec3 primary_col = vec3(0.62, 0.46, 0.36);
uniform vec3 secondary_col = vec3(0.32, 0.24, 0.20);
uniform vec3 colony_col = vec3(1.0, 0.78, 0.38);
uniform vec3 star_dir_world = vec3(1.0, 0.2, 0.0);
uniform float colony_level = 0.0;
uniform float seed_val = 1.0;
uniform float clock = 0.0;
varying vec3 local_p;
varying vec3 world_n;
varying vec3 world_v;
void vertex() {
    local_p = VERTEX;
    world_n = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
    world_v = normalize(CAMERA_POSITION_WORLD - (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz);
}
""" + Noise3DCommon + """
void fragment() {
    vec3 p = normalize(local_p);
    vec3 n = normalize(world_n);
    vec3 l = normalize(star_dir_world);
    vec3 v = normalize(world_v);
    float ndl = dot(n, l);
    float day = smoothstep(-0.14, 0.24, ndl);
    float diffuse = pow(max(0.0, ndl), 0.82);
    float rim = pow(1.0 - clamp(dot(n, v), 0.0, 1.0), 3.4);

    vec3 albedo = primary_col;
    float spec_amt = 0.0;
    vec3 emissive = vec3(0.0);

    if (planet_kind == 1) {
        // Silky Jovian / Saturnian banded gas giant with delicate shear turbulence
        float shear = fbm3(vec3(p.x * 3.5 + seed_val, p.y * 8.0, p.z * 3.5 - seed_val)) - 0.5;
        float lat = p.y * 11.5 + shear * 1.45 + seed_val;
        float band1 = 0.5 + 0.5 * sin(lat);
        float band2 = 0.5 + 0.5 * cos(lat * 2.35 + shear * 2.4);
        float fine = fbm3(vec3(p.x * 12.0 + clock * 0.02, p.y * 28.0, p.z * 12.0));
        albedo = mix(secondary_col, primary_col, clamp(band1 * 0.65 + band2 * 0.22 + fine * 0.22, 0.0, 1.0));
        albedo = mix(albedo, vec3(0.95, 0.88, 0.76), smoothstep(0.76, 0.94, band2) * 0.35);
        // Subtle oval storm eye
        vec3 storm_c = normalize(vec3(0.65, -0.28, 0.70));
        float sd = length(p - storm_c);
        float storm = exp(-sd * sd * 38.0);
        albedo = mix(albedo, vec3(0.86, 0.44, 0.26), storm * 0.65);
    } else if (planet_kind == 2) {
        // Serene Europa-like pearlescent ice crust with delicate hairline cyan cryo-rifts!
        float sheet = fbm3(p * 3.8 + seed_val);
        float ridge_a = abs(fbm3(p * 5.8 + vec3(seed_val, 2.1, 4.3)) - 0.5);
        float ridge_b = abs(fbm3(p * 9.2 + vec3(8.4, seed_val, 1.2)) - 0.5);
        float crack = smoothstep(0.026, 0.004, min(ridge_a, ridge_b));
        albedo = mix(secondary_col, primary_col, clamp(0.32 + sheet * 0.85, 0.0, 1.0));
        albedo = mix(albedo, vec3(0.38, 0.82, 0.98), crack * 0.52);
        spec_amt = 0.42 * (1.0 - crack * 0.4);
        emissive = vec3(0.16, 0.56, 0.86) * crack * 0.24;
    } else {
        // Subtle geological rocky planet / moon (smooth marble-like macro relief, zero warty pits!)
        float macro = fbm3(p * 3.8 + seed_val);
        float meso = fbm3(p * 11.0 + vec3(seed_val * 2.3, 4.1, 1.7));
        float basin = smoothstep(0.26, 0.68, macro * 0.75 + meso * 0.25);
        albedo = mix(secondary_col, primary_col, basin);
        // Subtle fine polar dust/frost cap
        albedo = mix(albedo, vec3(0.84, 0.86, 0.90), smoothstep(0.82, 0.96, abs(p.y)) * 0.32);
        // Gentle micro-shading contrast (no ugly deep black pits!)
        float micro = (meso - 0.5) * 0.18;
        albedo *= (1.0 + micro);
    }

    vec3 h = normalize(l + v);
    float spec = spec_amt * pow(max(0.0, dot(n, h)), 36.0) * day;
    vec3 lit = albedo * (0.08 + 0.96 * diffuse)
             + vec3(1.0, 0.96, 0.90) * spec
             + mix(primary_col, vec3(0.55, 0.78, 1.0), 0.5) * rim * (0.08 + 0.26 * day)
             + emissive;

    // Delicate luminous nocturnal colony city-light webs (visible gracefully on the dark hemisphere!)
    if (colony_level > 0.5) {
        float night = smoothstep(0.12, -0.24, ndl);
        float cluster = smoothstep(0.56, 0.78, fbm3(p * 7.5 + seed_val));
        float web = smoothstep(0.62, 0.86, noise_cell(p * 42.0 + seed_val));
        float glow = clamp(0.45 + colony_level * 0.22, 0.45, 1.45);
        lit += colony_col * night * cluster * web * glow * 1.15;
    }

    ALBEDO = lit;
}
""";

    // High-frequency silky Saturnian Planetary Ring Shader with Cassini division & real Planet Shadow!
    public const string PlanetaryRingCode = """
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never;
uniform vec3 ring_col_a = vec3(0.88, 0.78, 0.62);
uniform vec3 ring_col_b = vec3(0.62, 0.58, 0.54);
uniform vec3 star_dir_world = vec3(1.0, 0.2, 0.0);
uniform vec3 planet_center_world = vec3(0.0);
uniform float planet_radius = 4.5;
varying vec2 ring_p;
varying vec3 world_pos;
void vertex() {
    ring_p = UV * 2.0 - 1.0;
    world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}
void fragment() {
    float r = length(ring_p);
    if (r < 0.48 || r > 1.0) discard;

    // Normalized radial coordinate across the ring disk (0..1)
    float u = (r - 0.48) / 0.52;
    float inner_fade = smoothstep(0.0, 0.09, u);
    float outer_fade = 1.0 - smoothstep(0.86, 1.0, u);

    // Classic Cassini division & delicate Encke gap!
    float cassini = 1.0 - 0.88 * exp(-pow((u - 0.62) / 0.045, 2.0));
    float encke = 1.0 - 0.65 * exp(-pow((u - 0.83) / 0.014, 2.0));

    // Silky concentric fine ringlets
    float ringlets = 0.62
        + 0.22 * sin(u * 92.0)
        + 0.12 * sin(u * 235.0 + 1.4)
        + 0.08 * cos(u * 410.0);
    float density = clamp(inner_fade * outer_fade * cassini * encke * ringlets, 0.0, 1.0);

    // Cast accurate crisp-edged shadow of the planet onto its own ring plane!
    vec3 rel = world_pos - planet_center_world;
    vec3 l = normalize(star_dir_world);
    float along = dot(rel, l);
    float shadow = 1.0;
    if (along < 0.0) {
        float perp = length(rel - l * along);
        shadow = mix(0.10, 1.0, smoothstep(planet_radius * 0.94, planet_radius * 1.05, perp));
    }

    vec3 col = mix(ring_col_b, ring_col_a, smoothstep(0.15, 0.78, u) * (0.7 + 0.3 * sin(u * 48.0)));
    ALBEDO = col * shadow * 1.25;
    ALPHA = density * 0.86;
}
""";
}
