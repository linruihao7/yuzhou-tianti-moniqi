using Godot;

public partial class VistaSpace
{
    private ColorRect _firmament = null!;
    private ShaderMaterial _firmamentMat = null!;

    private void MakeFirmament(ImageTexture noise)
    {
        _firmament = Layer(new Shader { Code = ShaderBase + FirmamentShader }, out _firmamentMat);
        _firmament.ShowBehindParent = true;
        _firmament.Visible = false;
        _firmamentMat.SetShaderParameter("volume_map", noise);
    }

    private void SetFirmament(float opacity)
    {
        _sky.Visible = opacity < 1f;
        _firmament.Visible = opacity > 0;
        if (!_firmament.Visible) return;
        _firmament.Size = Size;
        _firmamentMat.SetShaderParameter("sky_mix", Mathf.Clamp(opacity, 0, 1));
        _firmamentMat.SetShaderParameter("sky_rect", Size);
        _firmamentMat.SetShaderParameter("sky_axis", _principal);
        _firmamentMat.SetShaderParameter("sky_focus", _focal);
        _firmamentMat.SetShaderParameter("sky_right", _cameraFrame.X);
        _firmamentMat.SetShaderParameter("sky_up", _cameraFrame.Y);
        _firmamentMat.SetShaderParameter("sky_back", _cameraFrame.Z);
    }

    private const string FirmamentShader = """
uniform float sky_mix;
uniform vec2 sky_rect;
uniform vec2 sky_axis;
uniform float sky_focus;
uniform vec3 sky_right;
uniform vec3 sky_up;
uniform vec3 sky_back;

// Each star is a fixed direction on one of six overlapping hemispheres.
// Inverse tangent metric corrects foreshortening near the edges of each chart.
vec3 sky_points(vec3 d, float freq, vec2 seed, float density, float width, float pixels) {
    float facing = abs(d.z);
    if (facing <= .31) return vec3(0.);
    vec2 uv = d.xy*freq;
    vec2 cell = floor(uv);
    vec4 rnd = textureLod(volume_map,(cell+seed+sign(d.z)*vec2(37.,59.)+.5)/256.,0.);
    float value = max(0.,(rnd.a-1.+density)/density);
    if (value <= 0.) return vec3(0.);
    vec2 offset = fract(uv)-(.19+.62*rnd.rg);
    float depth = dot(offset,d.xy)/facing;
    float size = width*(.79+.26*value);
    float scale = pixels/(size*freq);
    float r2 = (dot(offset,offset)+depth*depth)*scale*scale;
    float spot = exp(-1.33*r2);
    if (width>.82) spot += .084*exp(-.22*r2)+.018*exp(-.034*r2);
    vec3 temp = mix(vec3(.54,.72,1.),vec3(1.,.97,.88),smoothstep(.12,.76,rnd.b));
    temp = mix(temp,vec3(1.,.66,.39),smoothstep(.79,1.,rnd.b));
    float strength = value*(.13+.87*value*value);
    return temp * strength * spot * smoothstep(.31,.76,facing);
}

vec3 sky_stars(vec3 d, float freq, float density, float width, float pixels) {
    vec2 base = vec2(freq,2.*freq);
    return sky_points(d,    freq,base+vec2(75.,11.),density,width,pixels)
         + sky_points(d.yzx,freq,base+vec2(19.,92.),density,width,pixels)
         + sky_points(d.zxy,freq,base+vec2(88.,66.),density,width,pixels);
}

// Evaluate continuous density fields on the unit sphere. All angular scales
// share a single view direction, even when surveying across a full revolution.
vec3 stellar_disc(vec3 d, float pixels, float res) {
    vec3 north = normalize(vec3(.39,.85,-.35));
    vec3 core = normalize(vec3(-.28,-.26,-.92));
    vec3 mid = d - north*dot(d,north);
    vec3 p = mid + north*(2.1*dot(d,north));
    float gas = surface(5.8*p+vec3(16.1,3.5,35.3));
    float wisps = surface(14.5*p+vec3(52.4,37.2,4.3)+1.38*gas);
    float knots = surface(39.7*p+vec3(6.4,18.9,43.2)+2.6*wisps);
    float grains = surface(108.*d+vec3(13.4,53.2,22.1));
    float lat = dot(d,north)+.095*(gas-.5)+.035*(wisps-.5);
    float halo = exp(-abs(lat)*7.6);
    float disc = exp(-abs(lat+.015)*16.8);
    float arm = exp(-abs(lat-.051-.047*(wisps-.5))*31.);
    float centre = exp(-11.*max(0.,1.-dot(d,core)));
    float clumps = smoothstep(.25,.77,.48*gas+.31*wisps+.21*knots);
    float bulge = centre * exp(-lat*lat*58.);
    float radiance = (.074*halo+.15*disc+.061*arm+.084*bulge)
                    * (.27+1.46*clumps)*(.62+.77*grains);

    float filament = surface(24.*p+vec3(41.7,7.4,28.7)+2.8*gas);
    float streak = surface(82.*p+vec3(15.2,19.7,29.3)+2.9*filament);
    float rift = exp(-abs(lat+.10*(filament-.5)+.029*(knots-.5))*36.);
    float opacity = smoothstep(.33,.83,.51*filament+.32*streak+.32*rift);
    vec3 transmittance = exp(-vec3(1.64,2.17,2.80)*opacity*(.36+.88*halo));
    vec3 haze = mix(vec3(.39,.57,.9),vec3(1.,.81,.57),clamp(centre*.93+.34*disc,0.,1.));
    vec3 diffuse = haze*radiance + vec3(.017,.032,.075)*gas*(.38+.82*halo);
    vec3 dim = sky_stars(d,138.,.59,.64*res,pixels);
    vec3 members = sky_stars(d,66.,.43,.76*res,pixels);
    vec3 resolved = dim*(.23+.86*halo+.69*disc)+members*(.62+.41*halo);
    vec3 foreground = sky_stars(d,26.,.35,1.04*res,pixels)
                     +1.48*sky_stars(d,11.,.18,1.43*res,pixels);
    return vec3(.004,.009,.021) + transmittance*(diffuse+resolved)+foreground;
}

void fragment() {
    vec2 screen = UV*sky_rect-sky_axis;
    vec3 d = normalize(sky_right*screen.x-sky_up*screen.y-sky_back*sky_focus);
    float pixels = inversesqrt(max(.0000000001,length(dFdx(d))*length(dFdy(d))));
    float res = max(1.,1./(720.*SCREEN_PIXEL_SIZE.y));
    d.xz = spin(d.xz,3.30);
    vec3 sky = stellar_disc(d,pixels,res);
    float lens = 1.-.32*smoothstep(.05,.56,dot(UV-.5,UV-.5));
    float grain = textureLod(volume_map,FRAGCOORD.xy/256.,0.).a-.5;
    COLOR = vec4(sky*lens+grain*.004,sky_mix);
}
""";
}
