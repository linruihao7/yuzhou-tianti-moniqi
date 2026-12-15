using Cosmos.Core;
using Godot;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

public partial class Main
{
    private void Flow(int frames, float dt = 1f/30)
    {
        for(int n=0; n<frames; n++) AdvanceVista(dt);
    }


    private async Task VistaScreens(string? folder, string[] args)
    {
        Check(_testing && _archivePath.Contains("test-runs") && AudioServer.GetDriverName()=="Dummy","private vista run");
        if(folder!=null && args.Contains("--space-review")){await SpaceReview(folder,args.Contains("--speed"));return;}
        if(folder!=null && args.Contains("--ember-check")){await CheckEmber(folder,args);return;}
        if(folder!=null && args.Contains("--lake-check")){await CheckLake(folder,args.Contains("--lake-film"),args.Contains("--lake-speed"));return;}
        if(folder!=null && args.Contains("--haven-check")){await CheckHaven(folder,args.Contains("--haven-film"),args.Contains("--haven-speed"));return;}
        if(folder!=null && args.Contains("--forge-check")){await CheckForge(folder,args.Contains("--forge-film"),args.Contains("--forge-speed"));return;}
        if(folder!=null && args.Contains("--ice-check")){await CheckIce(folder,args.Contains("--ice-film"),args.Contains("--ice-speed"));return;}
        if(folder!=null && args.Contains("--station-check")){await CheckStation(folder,args.Contains("--station-film"),args.Contains("--station-speed"));return;}
        if(folder!=null && args.Contains("--survey-check")){await CheckSurvey(folder,args.Contains("--survey-film"),args.Contains("--survey-speed"));return;}
        if(folder!=null && args.Contains("--weather-check")){await CheckWeather(folder,args.Contains("--weather-film"));return;}
        if(folder!=null && args.Contains("--bay-film")){await BayFilm(folder);return;}
        if(folder!=null && args.Contains("--pathscheck")){await CheckPaths(folder);return;}
        if(folder!=null && args.Contains("--uhd")){await CheckUhd(folder,args.Contains("--uhd-long"));return;}
        if(folder!=null && args.Contains("--chaptercheck")) { await CheckChapters(folder,args.Contains("--chapterfilm"));return; }
        if (folder!=null && args.Contains("--frontiercheck")) { await FrontierChecks(folder); return; }
        if (folder!=null && args.Contains("--ecocheck")) { await EcologyChecks(folder); return; }
        if (folder!=null && args.Contains("--ecofilm")) { await EcologyFilm(folder); return; }
        if (folder!=null && (args.Contains("--pace") || args.Contains("--pace-short")))
        {
            await PaceBenchmark(folder,args.Contains("--pace-short"),args.Contains("--pace-bay"),args.Contains("--pace-mature"),false,args.Contains("--pace-expanded"));
            return;
        }
        if (folder!=null && args.Contains("--fields")) { await FieldScreens(folder); return; }
        if (folder!=null && args.Contains("--surface")) { await SurfaceChecks(folder); return; }
        if (folder!=null && args.Contains("--cities")) { await CityScreens(folder); return; }
        if (folder!=null && args.Contains("--styles")) { await ArchitectureScreens(folder); return; }
        if (folder!=null && args.Contains("--chart")) { await ChartFilm(folder,args.Contains("--proof")); return; }
        if (folder!=null && args.Contains("--film")) { await VistaFilm(folder); return; }
        if (folder!=null && args.Contains("--realtime")) { await VistaRuntime(folder); return; }
        _archivePath = Path.Combine(_archivePath,"观察模式");
        _store = null;
        _leftSlot = _rightSlot = _picked = null;
        _group = 0;
        Task Frame(string name) => folder==null ? Task.CompletedTask : Capture(Path.Combine(folder,name+".png"));
        async Task Hit(string key)
        {
            if (folder==null) { VistaAct(key); return; }
            _hud.QueueRedraw();
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            var at = Spot(key);
            Check(VistaHit(at)==key,"unobstructed "+key+" in "+_lens);
            Click(at);
        }
        void KeyPress(Key code,bool ctrl=false)
        {
            foreach(bool down in new[]{true,false})
                GetViewport().PushInput(new InputEventKey { Keycode=code, Pressed=down, CtrlPressed=ctrl },true);
        }
        void CheckCounts()
        {
            for(int i=0;i<12;i++)
                Check(_towns.ResidentPopulation(i)==_world.Settlements.Where(t=>t.PlanetId==Planet && t.RegionId==i).Sum(t=>t.Population),"resident count "+i);
        }
        void ToYear(int years)
        {
            int steps=0;
            while (_world.Reports.Count<years && !_world.Paused && steps++<950) Flow(1,.08f);
            Check(_world.Reports.Count==years,"automatic progress to "+years);
        }

        Flow(15);
        Check(!Landed && InVista && _openingSky && _world.Paused && _world.Seconds==0 && _world.Settings.Cooperation,"cold start");
        if (folder!=null)
        {
            for(int i=0;i<3;i++) await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        }
        await Frame("01-orbit");
        if (args.Contains("--orbit-shots"))
        {
            async Task Look(string name,float yaw,float pitch,float zoom,int id=2)
            {
                _handOrbit=true;
                _orbitGoal=_orbitView=new Vector2(yaw,pitch);
                if (_body!=id) { FocusPlanet(id,true); _handOrbit=true; _orbitGoal=_orbitView=new Vector2(yaw,pitch); }
                _targetSky=zoom;
                Flow(50);
                for(int n=0;n<3;n++) await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                await Frame(name);
            }
            await Look("21-low",.17f,-.1f,1f);
            await Look("22-side",1.1f,.23f,1.08f);
            await Look("23-dark",1.64f,.41f,1f);
            await Look("24-limb",.43f,-.41f,1.3f);
            await Look("31-clouds",-.37f,.10f,1.52f);
            await Look("32-sunrise",1.97f,-.52f,1.52f);
            await Look("33-twilight",.57f,.12f,1.52f);
            await Look("25-dawn",-1.1f,-.16f,1f);
            await Look("26-lunar",.22f,0,1,4);
            await Look("27-sun",0,0,1,0);
            await Look("28-rust",0,0,1,1);
            await Look("29-ice",0,0,1,3);
            await Look("30-far",0,0,0,2);
            return;
        }
        var coast=_sky.BayAnchor();
        var center=_sky.Center(2);
        string startDigest=_world.Digest();
        Check(_sky.BayVisible() && _sky.MoonExposed && _sky.Pick(coast)==2,"bay marker and lunar depth");
        float high=_sky.EyeAltitude;
        OrbitDrag(center,new Vector2(141,-8));
        Flow(26);
        Check(!Landed && _handOrbit && _sky.Center(2).DistanceTo(center)<1 &&
            _sky.BayAnchor().DistanceTo(coast)>52 && !_sky.MoonExposed,"fixed center, moving coast and occulted moon");
        await Frame("20-rotate");
        await Hit("low");
        Flow(57);
        Check(LowOrbit && _sky.EyeAltitude<.47f && high>2 && _sky.Pick(Size/2)==2,"tangent and orbit camera");
        await Frame("21-clouds");
        await Hit("sunrise");
        Flow(145);
        Check(!_sky.SunAboveHorizon && !_sky.BayVisible(),"star behind planet, no backside pin");
        await Frame("22-night");
        Flow(78);
        Check(_sky.SunAboveHorizon && _world.Digest()==startDigest,"sunrise without edits");
        await Frame("23-sunrise");
        KeyPress(Key.H);
        Flow(10);
        await Frame("24-horizon");
        KeyPress(Key.H);
        await Hit("center");
        Flow(54);
        Check(!LowOrbit && _sky.BayVisible(),"orbit home");
        _orbitTime=0;
        ResetOrbit();
        Flow(15);
        GD.Print("ORBIT_OK  perspective=3D  fixed-center=1  coast=moved  moon=occluded  horizon=low  sun=hidden+risen  world=unchanged");
        Click(_sky.Center(2));
        Flow(64);
        Check(Landed && !_world.Paused && _towns.Count>=8,"planet click starts live map");
        CheckCounts();
        await Frame("02-coast");
        int first = _towns.PickResident(0);
        var before = _towns.Inspect(first)!.Value.Position;
        Click(MapPoint(before));
        Check(_follow==first && _lens==Lens.Journey,"select by position");
        Flow(56);
        var actor = _towns.Inspect(first)!.Value;
        Check(actor.Position.DistanceTo(before)>1 && (MapPoint(actor.Position)-Size/2).Length()<30,"resident movement + camera");
        await Frame("03-village");
        KeyPress(Key.Space);
        long paused = _world.Seconds;
        Flow(15);
        Check(_world.Paused && _world.Seconds==paused && actor.Position==_towns.Inspect(first)!.Value.Position,"freeze movement");
        KeyPress(Key.Space);
        await Hit("center");
        Flow(40);
        await Hit("region0");
        Flow(26);
        Check(_follow<0 && _lens==Lens.Town && Area==0 && LocalHarvest()==96,"select town");
        await Frame("05-town");
        string same = _world.Digest();
        await Hit("nature");
        await Frame("06-tools");
        await Hit("changeLight");
        for(int j=0;j<5;j++) await Hit("weaker");
        Flow(4);
        Check(_chosenTool is {IsLight:true} && LocalHarvest(_chosenTool)==21 && _world.Digest()==same,"live preview safety");
        await Frame("07-change");
        await Hit("close");
        await Hit("close");
        Check(_world.Digest()==same && Store.List().Count==0,"no speculative snapshot");
        await Hit("center");
        await Hit("rate1");
        ToYear(1);
        await Hit("rate0");
        Check(_towns.PickCourier()>=0 && _world.Relations.FoodTotal==4,"no intervention food trip");
        Flow(66);
        await Frame("08-trip");
        await Hit("journey");
        Check(_follow==_towns.PickCourier(),"select a real shipment");
        Flow(26);
        await Frame("09-courier");
        await Hit("center");
        await Hit("rate2");
        ToYear(13);
        var reference = new World(_world.Seed,CivSettings.Partnership with { Ecological=_world.Ecological });
        reference.Step(_world.Seconds);
        Check(_world.Station(2) is {Active:true, Joint:true} && reference.Digest()==_world.Digest(),"observation cannot affect development");
        CheckCounts();
        await Frame("10-station");
        await Hit("past");
        await Frame("11-stories");
        await Hit("close");
        await Hit("up");
        await Hit("system");
        Flow(55);
        Check(!Landed && _zoomSky<.05f,"system zoom");
        await Frame("04-system");
        bool resume=!_world.Paused;
        if(resume) KeyPress(Key.Space);
        Flow(3);
        string frozen=_world.Digest();
        Check(_sky.ChartVisible && _sky.ShowOrbits && Chart,"physical chart");
        Vector2 prior = _sky.Center(2);
        Vector3 worldPoint=_sky.PositionInSystem(2), eye=_sky.CameraInSystem;
        float initialRadius=_sky.Radius(0);
        var position=_world.Position(2);
        Check(worldPoint.DistanceTo(new Vector3((float)position.X*10,0,(float)position.Y*10))<.001f,"system follows the simulation");
        OrbitDrag(new Vector2(217,113), new Vector2(131,41));
        Flow(27);
        Check(!Landed && _sky.Center(2).DistanceTo(prior)>8 && eye.DistanceTo(_sky.CameraInSystem)>5 &&
              worldPoint.DistanceTo(_sky.PositionInSystem(2))<.001f,"camera orbits fixed bodies");
        await Frame("25-chart");
        ZoomAt(true,Size/2);
        Flow(28);
        Check(_sky.Radius(0)>initialRadius*1.1f && Chart,"dolly stays in the chart");
        KeyPress(Key.G);
        Flow(3);
        Check(!_sky.ShowOrbits,"hide guides");
        KeyPress(Key.G);
        KeyPress(Key.H);
        Flow(4);
        Check(!_sky.ShowOrbits && _hideHud,"hide entire interface");
        await Frame("26-space");
        KeyPress(Key.H);
        KeyPress(Key.Home);
        Flow(45);
        Check(_sky.ShowOrbits && Math.Abs(_sky.Radius(0)-initialRadius)<.1f,"recenter the chart");
        // View the outer planet between the observer and star, then behind the star.
        var outer=_sky.PositionInSystem(3);
        float face=Mathf.Pi/2-Mathf.Atan2(outer.Z,outer.X)-3.43f;
        _chartTilt=_chartAim=new Vector2(face,-.33f);
        Flow(3);
        Check(_sky.Pick(_sky.Center(3))==3 && _sky.RelativeToCamera(3).Z>_sky.RelativeToCamera(0).Z,"foreground transit");
        await Frame("27-transit");
        _chartTilt=_chartAim=new Vector2(face+Mathf.Pi,-.33f);
        Flow(3);
        Check(_sky.Pick(_sky.Center(3))!=3 && _sky.RelativeToCamera(3).Z<_sky.RelativeToCamera(0).Z,"occluded far planet");
        Check(_world.Digest()==frozen,"chart does not edit world");
        _chartTilt=_chartAim=Vector2.Zero;
        if(resume) KeyPress(Key.Space);
        Flow(4);
        GD.Print("CHART_OK  world=locked  view=orbit+dolly  depth=front+back  controls=G+H+Home");
        await Hit("planet2");
        Flow(38);
        await Hit("land");
        Flow(48);
        Check(Landed,"return from system");
        KeyPress(Key.S,true);
        Check(_lens==Lens.Saves,"save shortcut");
        await Hit("quick");
        Check(_recent.Length==1 && !_quickWarning,"save in new slot");
        string saved = _world.Digest();
        await Frame("12-saves");
        await Hit("close");
        await Hit("nature"); await Hit("changeOrbit"); await Hit("applyChange");
        Check(_world.Events[^1].Kind=="Orbit" && _world.Digest()!=saved && Store.List().Any(s=>s.Kind=="Auto"),"commit with snapshot");
        await Hit("save"); await Hit("read0"); await Hit("loadConfirmed");
        Check(_world.Digest()==saved && _world.Paused && InVista,"restore from quick slot");
        KeyPress(Key.F1);
        Check(_board==Board.Access,"help in vista");
        Press("option0On");
        await Frame("13-help");
        Press("exitBoard");
        await Frame("14-large");
        if(folder!=null)CheckMapLabels(false);
        ChangeAccessSize(false);
        KeyPress(Key.F2);
        Check(!InVista && _keys["backVista"].Visible,"open details");
        Press("backVista");
        Check(InVista && _world.Digest()==saved,"return from details");
        await Hit("more"); await Hit("scenes");
        await Frame("15-starts");
        await Hit("start1");
        await Hit("startConfirmed");
        Check(Landed && !_world.Settings.Cooperation && _world.Seconds==0,"white bay preset");
        await Hit("nature"); await Hit("changeOrbit"); await Hit("stronger"); await Hit("stronger"); await Hit("applyChange");
        Check(Math.Abs(_world.Bodies[2].Radius-1.08)<1e-6,"set orbit with two adjustments");
        ToYear(1);
        Check(_towns.PickMigrant()>=0,"migrants follow real relocation");
        CheckCounts();
        Flow(45);
        await Frame("16-move");
        await Hit("journey");
        Check(_follow==_towns.PickMigrant(),"follow migrants");
        Flow(210);
        CheckCounts();
        await Frame("17-arrival");
        NewJourney(0);
        foreach (string kind in new[]{"Inspire","Aid","Signal","Light"})
        {
            VistaAct("nature"); VistaAct("change"+kind); VistaAct("applyChange");
            Check(InVista && _world.Events[^1].Kind==kind,"apply "+kind);
        }
        NewJourney(2);
        Check(_world.Geological && CanPlant,"empty habitat");
        VistaAct("nature"); VistaAct("changeSeed"); VistaAct("applyChange");
        Check(_world.Life(2).Stage==LifeStage.Microbes,"seed microbes");
        await Frame("18-life");
        VistaAct("life");
        Check(!_world.Geological && _world.Paused && _towns.Count>0,"jump to civilization");
        CheckCounts();
        foreach(int branch in new[]{3,4})
        {
            NewJourney(branch);
            Check(_board==Board.Radio && _world.Settings.Cautious==(branch==4),"radio preset");
            CloseBoard();
            Check(InVista && IsPlanet,"return from radio");
        }
        GD.Print("VISTA_OK  planet=1click  residents=pick+follow+pause+population  food=4  launch=13  edit=6  archive=save+restore  migration=follow  stories=5  F1+F2+CtrlS");
    }

    private void OrbitDrag(Vector2 at,Vector2 movement)
    {
        var dest=at+movement;
        GetViewport().PushInput(new InputEventMouseButton {Position=at, GlobalPosition=at, ButtonIndex=MouseButton.Left,
            ButtonMask=MouseButtonMask.Left, Pressed=true},true);
        GetViewport().PushInput(new InputEventMouseMotion {Position=dest, GlobalPosition=dest, ButtonMask=MouseButtonMask.Left,
            Relative=movement},true);
        GetViewport().PushInput(new InputEventMouseButton {Position=dest, GlobalPosition=dest, ButtonIndex=MouseButton.Left,
            Pressed=false},true);
    }

    // Inputs are dispatched only to Godot. Each image is taken from the game's own viewport.
    private async Task VistaFilm(string folder)
    {
        for(int wait=0;wait<3;wait++) await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        Vector2 start = new(801,355);
        for (int i=0;i<624;i++)
        {
            void Choose(string id) => Click(Spot(id));
            if(i==64)
                GetViewport().PushInput(new InputEventMouseButton {Position=start,GlobalPosition=start,Pressed=true,
                    ButtonIndex=MouseButton.Left,ButtonMask=MouseButtonMask.Left},true);
            if(i>=65 && i<=141)
            {
                float t=Mathf.SmoothStep(64,141,i), prev=Mathf.SmoothStep(64,141,i-1);
                Vector2 path=new(106,-9);
                Vector2 point=start+path*t;
                GetViewport().PushInput(new InputEventMouseMotion {Position=point,GlobalPosition=point,
                    Relative=path*(t-prev),ButtonMask=MouseButtonMask.Left},true);
                if (i==141) GetViewport().PushInput(new InputEventMouseButton {Position=point,GlobalPosition=point,
                    Pressed=false,ButtonIndex=MouseButton.Left},true);
            }
            switch(i)
            {
                case 147: Check(!_sky.MoonExposed,"film moon behind planet"); Choose("low"); break;
                case 241: Choose("sunrise"); break;
                case 256: VistaAct("hide"); break;
                case 445: Check(_sky.SunAboveHorizon,"film sunrise"); break;
                case 478: VistaBack(); break;
                case 506: Choose("land"); break;
                case 602: Check(Landed && _towns.Count>0,"film landing"); break;
            }
            AdvanceVista(1f/24);
            await Capture(Path.Combine(folder,$"demo-{i:000}.png"));
        }
        GD.Print("FILM_OK  624 frames  24 fps  Godot viewport only");
    }

    private async Task VistaRuntime(string folder)
    {
        _testing = false;
        ulong last = 0;
        var durations = new System.Collections.Generic.List<double>();
        try
        {
            for (int i=0;i<1620;i++)
            {
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                ulong now = Time.GetTicksUsec();
                if (last>0) durations.Add((now-last)*.001);
                last = now;
                switch(i)
                {
                    case 98: OrbitDrag(_sky.Center(2),new Vector2(96,10)); break;
                    case 174: Click(Spot("low")); break;
                    case 301: Check(LowOrbit,"runtime low camera"); Click(Spot("sunrise")); break;
                    case 478: Click(Spot("center")); break;
                    case 570: Click(_sky.Center(2)); break;
                    case 692: Check(Landed && _world.Seconds>0,"runtime landing"); Click(Spot("watch")); break;
                    case 806: Check(_follow>=0,"runtime follow"); Click(Spot("center")); break;
                    case 850: Click(Spot("rate1")); break;
                    case 1143: Check(_world.Reports.Count>0,"runtime automatic year"); Click(Spot("up")); break;
                    case 1210: Click(Spot("system")); break;
                    case 1300: Check(Chart && _sky.ChartVisible,"runtime chart"); OrbitDrag(new Vector2(208,111),new Vector2(171,-31)); break;
                    case 1365: ZoomAt(true,Size/2); break;
                    case 1450: Click(Spot("tracks")); break;
                    case 1510: Check(!_sky.ShowOrbits && Chart,"runtime path toggle"); VistaAct("survey"); break;
                }
            }
            File.WriteAllLines(Path.Combine(folder,"frames.csv"),new[]{"frame,ms"}.Concat(durations.Select((ms,i)=>$"{i+1},{ms:F3}")));
            durations.Sort();
            GD.Print($"VISTA_RUNTIME_OK  frames={durations.Count}  mean_ms={durations.Average():F2}  p95_ms={durations[(int)(durations.Count*.95)]:F2}  max_ms={durations[^1]:F2}  completedYears={_world.Reports.Count}");
        }
        finally { _testing = true; }
    }
}
