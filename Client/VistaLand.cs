using System;
using System.Threading.Tasks;
using System.Collections.Generic;
using Cosmos.Core;
using Godot;

/// <summary>One continuous map. Art, climate sampling and animations never consume a world random stream.</summary>
public partial class VistaLand : Node2D
{
    private static readonly Vector2[] Sites = [
        new(820,610), new(1440,520), new(1915,430), new(1140,189),
        new(1130,910), new(1540,845), new(2005,795), new(720,285),
        new(552,1170), new(978,1263), new(1500,1235), new(1940,1140)
    ];

    public static Vector2 Site(int region) => Sites[Math.Clamp(region, 0, Sites.Length - 1)];

    private const int W = 1600, H = 1000;
    private const float Unit = 1.5f;
    private ShaderMaterial? _material;
    private ImageTexture? _weather;
    private float _age, _light;
    private bool _lowFlash, _alive, _dock;
    private int _planet, _microbe = -1;
    private double _flux;
    private World? _scene;
    private LifeStage _stage;
    private float _freeze;
    private bool _settled, _growing, _harbor;
    private List<SpanBridge> _bridges = [];
    private Vector2 _pierLamp;

    private static ImageTexture Pixels(byte[] array, int width, int height)
    {
        using var image = Image.CreateFromData(width, height, false, Image.Format.Rgba8, array);
        return ImageTexture.CreateFromImage(image);
    }

    // Only procedural data is prepared on a worker. Scene and texture operations
    // stay on the main thread, and the painter is released after upload.
    private Task<Painter>? _terrainJob;
    private ShaderMaterial? _upload;
    private int _stageToUpload;
    private static Task<Painter>? _initialTerrain;
    internal static void PrimeFirstLanding()
    {
        _initialTerrain??=Task.Run(() =>
        {
            var painter = new Painter();
            painter.Bake();
            painter.ChartShoals();
            painter.BakeTrails();
            painter.Land.Prime();
            return painter;
        });
    }

    public override void _Ready()
    {
        PrimeFirstLanding();
        _terrainJob=_initialTerrain;
        _initialTerrain=null;
    }

    // While still in orbit, upload one full-size atlas per frame. An early
    // landing drains any remaining stages before showing the surface.
    public override void _Process(double delta)
    {
        if(_terrainJob is {IsCompletedSuccessfully:true})UploadAtlas();
    }

    private void UploadAtlas()
    {
        var painter = _terrainJob!.GetAwaiter().GetResult();
        if(_stageToUpload++==0)
        {
            _upload=new ShaderMaterial { Shader = new Shader { Code = LandShader } };
            _upload.SetShaderParameter("objects",Pixels(painter.Art,W,H));
            _upload.SetShaderParameter("mist",Pixels(painter.Sky,256,256));
            return;
        }
        if(_stageToUpload==2)
        {
            _upload!.SetShaderParameter("trails",Pixels(painter.TrailMask,W,H));
            return;
        }
        SetProcess(false);
        _terrainJob = null;
        _bridges = painter.Bridges;
        _shoals = painter.Shoals;
        _fishingLanes=painter.FishingLanes;
        Terrain=painter.Land;
        _pierLamp = painter.PierLamp;
        _material = _upload;
        _upload = null;
        var substrate = new Sprite2D {
            Position = new Vector2(1200,750), Texture = Pixels(painter.Bed, W, H),
            TextureFilter = TextureFilterEnum.Nearest, Scale = Vector2.One * (4 * Unit),
            Material = _material, ShowBehindParent = true
        };
        AddChild(substrate);
    }

    public void Present(World world, int planet, float seconds, float daylight, bool reduceFlash, Preview? preview = null)
    {
        while (_material == null) UploadAtlas();
        planet = Math.Clamp(planet,1,3);
        RefreshRoutes(world,planet);
        var biosphere = world.Biospheres[planet-1];
        _age = seconds;
        _light = Math.Clamp(daylight,0,1);
        _lowFlash = reduceFlash;
        _alive = biosphere.Stage >= LifeStage.Complex && !biosphere.Dormant;
        _microbe = biosphere.Stage == LifeStage.Microbes && !biosphere.Dormant ? biosphere.RegionId : -1;
        _dock = false;
        bool settled = false;
        foreach (var home in world.Settlements)
        {
            if (home.PlanetId != planet || home.Population <= 0) continue;
            settled = true;
            if (home.RegionId == 0 && _regionAge[0] >= 1 ||
                world.Ecological && planet==2 && home.RegionId==1 && _regionAge[1]>=1)_dock=true;
        }
        var climate = world.Climate(planet,0,preview);
        _freeze = (float)Math.Clamp((7-climate.Temperature)/16,0,1);
        bool seasonBoundary=ReadWaters(world,planet);
        if (seasonBoundary || _scene != world || planet != _planet || _flux != climate.Flux || _stage != biosphere.Stage ||
            _settled != settled || _growing != _alive || _harbor != _dock)
        {
            _scene = world; _planet = planet; _flux = climate.Flux; _stage = biosphere.Stage;
            _settled = settled;
            _growing = _alive; _harbor = _dock;
            BakeClimate(world,preview);
        }
        float season = world.Geological ? .5f : (world.Day - 1)/365f;
        _material!.SetShaderParameter("clock",seconds);
        _material.SetShaderParameter("daylight",_light);
        _material.SetShaderParameter("season",season);
        _material.SetShaderParameter("sector",world.SystemNumber);
        bool iceCoast=world.HasPassage && planet==3 && (world.IsDeparture || world.Colony!=null);
        _material.SetShaderParameter("ice_coast",iceCoast);
        float growth=iceCoast && world.Colony is {} c?
            Math.Clamp((float)(world.Seconds-c.Founded)/(World.YearSeconds*8),0,1):0;
        _material.SetShaderParameter("cultivation",growth);
        _material.SetShaderParameter("quiet",reduceFlash);
        QueueRedraw();
    }

    // Bilateral blending keeps snow lines continuous, while every site still samples its own temperature.
    private void BakeClimate(World world, Preview? preview)
    {
        const int width = 80, height = 50;
        var bytes = new byte[width*height*4];
        Span<float> cold = stackalloc float[12];
        Span<float> dry = stackalloc float[12];
        Span<float> level = stackalloc float[12], pasture = stackalloc float[12];
        for (int n=0; n<12; n++)
        {
            var c = world.Climate(_planet,n,preview);
            cold[n] = (float)Math.Clamp((8.4-c.Temperature)/17.5,0,1);
            dry[n] = (float)Math.Clamp((c.Temperature-25)/19,0,1);
            if(_eco)
            {
                var terrain=world.Resources(_planet,n);
                level[n]=terrain.Water/(float)Math.Max(1,terrain.WaterMax);
                pasture[n]=terrain.Pasture*.01f;
            }
        }
        for (int y=0; y<height; y++)
        for (int x=0; x<width; x++)
        {
            Vector2 p = new(30*x+15,30*y+15);
            float ice=0, sun=0, sum=0, grass=0, lake=0, local=0;
            for (int n=0; n<Sites.Length; n++)
            {
                float q = 100000/(18000+p.DistanceSquaredTo(Sites[n]));
                q *= q;
                ice += cold[n]*q;
                sun += dry[n]*q;
                sum += q;
                if(_eco)
                {
                    float weight=q*q;
                    lake+=weight*level[n];grass+=weight*pasture[n];local+=weight;
                }
            }
            int i = (y*width+x)*4;
            bytes[i]=(byte)Math.Clamp(255*ice/sum,0,255);
            bytes[i+1]=(byte)Math.Clamp(255*sun/sum,0,255);
            bytes[i+2]=_eco?(byte)Math.Clamp(255*grass/local,0,255):(byte)0;
            bytes[i+3]=_eco?(byte)Math.Clamp(255*lake/local,0,255):(byte)255;
        }
        using var image = Image.CreateFromData(width,height,false,Image.Format.Rgba8,bytes);
        if (_weather == null) _weather = ImageTexture.CreateFromImage(image);
        else _weather.Update(image);
        _material!.SetShaderParameter("weather",_weather);
        _material.SetShaderParameter("incident",(float)_flux);
        _material.SetShaderParameter("biome",_planet);
        _material.SetShaderParameter("growing",_alive);
        _material.SetShaderParameter("ecological",_eco);
        _material.SetShaderParameter("harbor",_dock && _planet == 2);
    }

    private static float Wave(float a) => MathF.Sin(a * MathF.Tau);
    private Color Sun(string hex) => new Color(hex).Lerp(new Color(hex)*new Color("536894"),1-_light);

    public override void _Draw()
    {
        if (_material == null) return;
        if (_settled) DrawTransport();
        if (_microbe >= 0)
        {
            var origin = Site(_microbe);
            for(int i=1; i<=46; i++)
            {
                var p = origin + new Vector2(Wave(.4721f*i)*i*2.3f,Wave(.1569f*i)*i*1.4f);
                var r = (6+3*Wave(i*.77f+_age*.06f));
                DrawCircle(p,r*2,new Color("44b57844"));
                DrawCircle(p,r,new Color("78df9499"));
                DrawCircle(p-Vector2.One,r*.44f,new Color("d4fa9dbb"));
            }
        }
        if (_alive && _planet == 2 && _freeze < .83f)
        {
            int swimming=ShoalsVisible();
            for(int s=0;s<ShoalCount;s++)
            for(int i=0;i<ShoalSize && s+i*ShoalCount<swimming;i++)
            {
                var fish=FishAt(s,i,_age);
                DrawLine(fish.Head,fish.Tail,new Color("133e5a8f"),2.7f);
                DrawLine(fish.Tail,fish.Fin,new Color("1a4362a6"),1.5f);
            }
            if (_dock && !_eco)
            {
                Boat(427+61*Wave(_age*.018f+.19f),638+26*Wave(_age*.018f-.06f),1.05f,1);
                Boat(321+60*Wave(_age*.021f),684+22*Wave(_age*.021f+.25f),.8f,2);
            }
            for (int i=0; i<11; i++)
            {
                float phase = i*.05f + _age*.011f;
                var p = new Vector2(663 + 248*Wave(phase), 560 + 145*Wave(phase*1.8f+i*.02f));
                float d = 3.3f+1.6f*Wave(i*.31f), wing = d*(.42f+.55f*Wave(i*.22f+_age*1.6f));
                Vector2 a=p+new Vector2(-d,-wing), b=p+new Vector2(d,-wing);
                DrawLine(a+Vector2.Down,p+Vector2.Down,new Color("23465888"),1.5f);
                DrawLine(p+Vector2.Down,b+Vector2.Down,new Color("23465888"),1.5f);
                DrawLine(a,p,Sun("fffde6"),1.8f);
                DrawLine(p,b,Sun("fffde6"),1.8f);
            }
            if(_light < .7f && _freeze < .28f)
            {
                for(int i=0;i<98;i++)
                {
                    var group = Site((i%3) switch { 2=>4, var n=>n });
                    float phase=i*.618f;
                    var at=group+new Vector2(
                        249*Wave(phase)+15*Wave(phase+_age*.06f),
                        162*Wave(phase+.25f)+6*Wave(phase+_age*.1f));
                    float glow=(.7f-_light)*(_lowFlash ? .42f : Math.Max(0,.28f+Wave(phase+.19f*_age)));
                    if(glow<=0)continue;
                    DrawCircle(at,4,new Color(.90f,1,.37f,glow*.21f));
                    DrawCircle(at,1.15f,new Color(1,1,.62f,glow));
                }
            }
        }
        if(_eco && _planet==2 && _dock)DrawFishery();
        if(_light<.88f && _settled && _planet==2)
        {
            if(_dock) LightPost(_pierLamp);
        }
        if (_freeze > .14f && !_lowFlash)
        {
            int count = (int)(_freeze*510);
            for (int i=0; i<count; i++)
            {
                var p = new Vector2((i*131.73f+_age*11+22*Wave(i+_age*.13f))%2440, (i*729.74f+_age*(20+i%11))%1510);
                DrawRect(new Rect2(p,Vector2.One*(1.3f+i%3*.57f)),new Color(1,1,1,.48f));
            }
        }
    }

    private void LightPost(Vector2 p)
    {
        float lit=(.88f-_light)*(_lowFlash?1:1+.06f*Wave(p.X+.89f*_age));
        DrawCircle(p,15,new Color(1,.58f,.15f,.075f*lit));
        DrawCircle(p,9,new Color(1,.58f,.15f,.15f*lit));
        DrawCircle(p,5,new Color(1,.69f,.23f,.3f*lit));
        DrawRect(new Rect2(p-new Vector2(1.5f,2),new Vector2(3,4)),new Color(1,.88f,.56f,lit));
    }

    private void Boat(float x,float y,float s,int n)
    {
        var p = new Vector2(x,y+Wave(n+_age*.3f)*1.5f);
        Vector2 At(float a,float b) => p + new Vector2(a*s,b*s);
        DrawLine(At(-23,3), At(18,3),new Color("133e6399"),5*s);
        DrawLine(At(-17,1),At(14,1),Sun("75442f"),6*s);
        DrawLine(At(-20,-2),At(17,-2),Sun("d08a48"),3*s);
        DrawLine(At(-1,-1),At(-1,-29),Sun("704732"),2*s);
        DrawColoredPolygon([At(-3,-28),At(-16,-9),At(-3,-6)], Sun("f8daa1"));
        DrawColoredPolygon([At(1,-26),At(14,-17),At(16,-6),At(1,-7)],Sun("fff5d3"));
        DrawColoredPolygon([At(-1,-31),At(8,-29),At(-1,-26)],Sun("db5851"));
        DrawLine(At(-26,6),At(-7,6),new Color("d9ffffaa"),2*s);
        DrawLine(At(9,5),At(24+Wave(_age*.3f)*5,5),new Color("d9ffffaa"),1.5f*s);
    }
}
