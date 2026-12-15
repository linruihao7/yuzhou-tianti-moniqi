using Godot;
using Cosmos.Core;
using System;

public partial class VistaSpace
{
    // Only one projection for the entire system. Ten visual units span one orbit
    // of the home planet. Radii and lunar separation are exaggerated for legibility.
    private const float ChartUnits = 10f, LunarGap = 2.16f;
    private static readonly float[] Sizes = [2.26f, .91f, 1.27f, 1.20f, .326f];
    private readonly Vector3[] _positions = new Vector3[5];
    private readonly MeshInstance3D[] _orbits = new MeshInstance3D[5];
    private readonly ShaderMaterial[] _paths = new ShaderMaterial[5];
    private bool _inSystem;
    public float ChartRange { get; set; } = 29.65f;
    public bool ShowOrbits { get; set; } = true;
    public bool ChartVisible => _inSystem;
    internal Vector3 PositionInSystem(int id) => _positions[id];
    internal Vector3 RelativeToCamera(int id) => _centers[id];
    internal Vector3 CameraInSystem => _cameraOrigin;

    // A plane in each orbital frame carries a subpixel-filtered curve. The depth
    // buffer clips the curve behind the sun, planets and rocks, even at grazing angles.
    private const string PathShader = """
shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never;
uniform float strength;
uniform float phase;
uniform vec3 tint;
uniform bool selected;
varying vec2 orbit_point;
varying float dist;
void vertex() {
    orbit_point=VERTEX.xz;
    dist=-(MODELVIEW_MATRIX*vec4(VERTEX,1.)).z;
}
void fragment() {
    float r=length(orbit_point);
    float dx=abs(r-1.) / max(.000001,fwidth(r));
    float trail=mod(phase-atan(orbit_point.y,orbit_point.x)+6.2831853,6.2831853);
    float lit=exp(-1.72*trail);
    float fade = mix(1.14,.48,smoothstep(21.,54.,dist));
    float curve = exp(-dx*dx*(selected ? 1.24:1.73));
    float glow = .082*exp(-dx*dx*.063);
    float level = (selected ? .32:.19)+lit*.39;
    ALBEDO=tint;
    ALPHA=clamp(strength*level*fade*(curve+glow),0.,1.);
}
""";

    private void MakeOrbits()
    {
        using var builder=new SurfaceTool();
        builder.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 At(int i, float r) => new Vector3(Mathf.Cos(i*Mathf.Tau/256),0,Mathf.Sin(i*Mathf.Tau/256))*r;
        for(int i=0;i<256;i++)
        {
            var a=At(i,.63f); var b=At(i,1.37f);
            var c=At(i+1,.63f); var d=At(i+1,1.37f);
            builder.AddVertex(a); builder.AddVertex(b); builder.AddVertex(c);
            builder.AddVertex(c); builder.AddVertex(b); builder.AddVertex(d);
        }
        var mesh=builder.Commit();
        var shader=new Shader{Code=PathShader};
        for(int i=1;i<5;i++)
        {
            var mat=new ShaderMaterial { Shader=shader,RenderPriority=-6 };
            _paths[i]=mat;
            _orbits[i]=new MeshInstance3D { Mesh=mesh, MaterialOverride=mat,
                CastShadow=GeometryInstance3D.ShadowCastingSetting.Off, Visible=false };
            _scene.AddChild(_orbits[i]);
        }
    }

    private void HideSystem()
    {
        if (!_inSystem) return;
        _inSystem=false;
        _lensMat.SetShaderParameter("system_radius",0f);
        SetSystemSun(false,0,1);
        SetDebris(0,0);
        SetFirmament(0);
        for(int i=1;i<=4;i++) _orbits[i].Visible=false;
    }

    private void PresentSystem(World world,int camera,float zoom,Vector2 pan,Vector2 chart,
        Vector2 orbit,float t,float prime,float faceRadius)
    {
        _inSystem=true;
        var s=Size;
        var toClose=Mathf.SmoothStep(0,1,zoom);
        float lockOn=Mathf.SmoothStep(.04f,.81f,zoom);
        float join=Mathf.SmoothStep(.35f,1,zoom);
        float chartMix=1-Mathf.SmoothStep(.14f,.68f,zoom);
        float flux=(float)world.EffectiveLuminosity;
        float range=ChartRange*Mathf.Max(1,(float)world.Bodies[3].Radius/1.55f);
        float elevation=Mathf.Clamp(.44f+chart.Y,.107f,1.36f);
        var frame=new Basis(Vector3.Up,chart.X+3.43f)*new Basis(Vector3.Right,-elevation)*new Basis(Vector3.Back,.135f);
        var inverse=frame.Transposed();
        // The observer moves in the orbital scene. Panning translates the camera
        // in its own plane without rotating the celestial sphere.
        _focal=Mathf.Lerp(s.Y*1.025f,s.Y*1.36f,join);
        var axis = new Vector2(.505f,.408f)*s;
        axis=axis.Lerp(s*new Vector2(.668f,.49f),lockOn);
        _positions[0]=Vector3.Zero;
        for(int i=1;i<=4;i++)
        {
            var p=Space(world,i);
            if (i==4) p=(p-Space(world,2)).Normalized()*LunarGap;
            var displacement=new Vector3(p.X,0,p.Y)*(i==4?1:ChartUnits);
            var plane=i==4?new Basis(new Vector3(.83f,0,.556f).Normalized(),.30f):Basis.Identity;
            displacement=plane*displacement;
            var pivot=i==4?_positions[2]:Vector3.Zero;
            _positions[i]=pivot+displacement;
            var ring=_orbits[i];
            ring.Visible=ShowOrbits && chartMix>.002f;
            if(ring.Visible)
            {
                ring.Transform=new Transform3D(plane.Scaled(Vector3.One*displacement.Length()),pivot);
                _paths[i].SetShaderParameter("strength",chartMix*(i==4?.73f:1f));
                _paths[i].SetShaderParameter("phase",Mathf.Atan2(p.Y,p.X));
                _paths[i].SetShaderParameter("tint",i==_selected ? new Vector3(.47f,.86f,.93f) : new Vector3(.63f,.74f,.89f));
                _paths[i].SetShaderParameter("selected",i==_selected);
            }
            Orient(i,t,prime);
        }
        float finish=Sizes[camera]*Mathf.Sqrt(1+Mathf.Pow(_focal/faceRadius,2));
        float distance=range*Mathf.Pow(finish/range,toClose);
        Vector3 focus=_positions[camera]*lockOn;
        Vector3 slide=frame*new Vector3(-pan.X,pan.Y,0)*(range/_focal)*(1-lockOn);
        var eye=focus+frame.Z*distance+slide;
        PlaceCamera(axis,frame,eye);
        var portraitFrame=new Basis(Vector3.Up,orbit.X)*new Basis(Vector3.Right,orbit.Y);
        var alignment=frame*portraitFrame.Transposed();
        var referenceSun=new Vector3(-.804f,.433f,.387f).Normalized();
        // Only the shot transition reconciles the scenic moon with the clock in the chart.
        if (camera==2 && join>0)
        {
            Vector3 from=_positions[4]-_positions[2];
            Vector3 to=alignment*ScenicMoon(t)*Sizes[2];
            _positions[4]=_positions[2]+from.Slerp(to,join);
        }
        for(int i=0;i<5;i++)
        {
            bool near=i==camera || camera==2 && i==4;
            float radius=i==4 && camera==2 ? Mathf.Lerp(Sizes[4],Sizes[2]*.147f,join) : Sizes[i];
            // Fade distant context during the transition to the single-planet composition.
            if(!near) radius*=1-Mathf.SmoothStep(.37f,.74f,zoom);
            var local=inverse*(_positions[i]-eye);
            if(local.Z>=-.04f) radius=0;
            _worldRadii[i]=radius;
            _centers[i]=local;
            _points[i]=ToScreen(local);
            _radii[i]=_focal*radius/Mathf.Sqrt(Mathf.Max(.01f,local.Z*local.Z-radius*radius));
            if(near && i>0 && join>0)
                _localFrames[i]=Basis.Identity.Slerp(alignment,join).Orthonormalized()*_localFrames[i];
        }
        for(int i=1;i<=4;i++)
        {
            Vector3 sun=-_positions[i].Normalized();
            if((i==camera || camera==2 && i==4) && join>0)
                sun=sun.Slerp(alignment*referenceSun,join).Normalized();
            PaintGlobe(world,i,sun,t,true);
        }
        SetDebris(chartMix,(double)world.Seconds/World.YearSeconds);
        SetSystemSun(true,t,flux);
        _star.Visible=false;
        _sky.Size=_lens.Size=s;
        _skyMat.SetShaderParameter("canvas_size",s);
        _skyMat.SetShaderParameter("parallax",new Vector2(orbit.X,-orbit.Y));
        _skyMat.SetShaderParameter("portrait",1f);
        _skyMat.SetShaderParameter("clock_time",t);
        SetFirmament(1-Mathf.SmoothStep(.43f,.965f,zoom));
        _lensMat.SetShaderParameter("canvas_size",s);
        _lensMat.SetShaderParameter("source_pos",_points[0]);
        _lensMat.SetShaderParameter("system_radius",_radii[0]/s.Y);
        float visibility=1;
        for(int i=1;i<5;i++)
        {
            if (_worldRadii[i]<=0 || _centers[i].Z<=_centers[0].Z) continue;
            float d=_points[0].DistanceTo(_points[i]);
            float r=Math.Max(.1f,_radii[0]);
            float overlap=1-Mathf.SmoothStep(Math.Abs(r-_radii[i]),r+_radii[i],d);
            visibility*=1-overlap*Mathf.Min(1,Mathf.Pow(_radii[i]/r,2));
        }
        _lens.Visible=_systemSun.Visible && visibility>.001f;
        _lensMat.SetShaderParameter("power",.49f*visibility*Mathf.Clamp(_radii[0]/50f,0,1));
        QueueRedraw();
    }
}
