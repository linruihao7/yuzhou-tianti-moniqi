using Cosmos.Core;
using Godot;
using System;
using System.Linq;

public partial class Main
{
    private enum Lens { None, Fields, Outpost, Town, Tools, Change, Menu, Journey, Story, Starts, ConfirmStart, Saves, Load, Ecology, Woodland, Frontier, Forks, Chapters, Journal, Paths }
    private bool UseChapters => !_testing || OS.GetCmdlineUserArgs().Any(s=>s is
        "--ember-check" or "--lake-check" or "--haven-check" or "--forge-check" or "--ice-check" or "--station-check" or "--survey-check" or "--weather-check" or "--bay-film" or "--pathscheck" or "--chaptercheck" or "--chapterfilm" or "--uhd" or "--pace" or "--pace-short" or "--qa07" or "--qa05" or "--realtime");
    private bool UseFrontier => UseChapters || OS.GetCmdlineUserArgs().Any(s => s is
        "--frontiercheck" or "--frontierfilm" or "--pace" or "--pace-short" or "--realtime");
    private bool UseEcology => UseFrontier || OS.GetCmdlineUserArgs().Any(s=>s is "--ecocheck" or "--ecofilm");
    private Control? _stage;
    private VistaSpace _sky = null!;
    private VistaLand _land = null!;
    private VistaVillage _towns = null!;
    private VistaHud _hud = null!;
    private World? _seenWorld;
    private int _seenBody, _seenArea, _lensSpeed, _follow = -1, _pickedPerson = -1;
    private int _lastYear, _lastEvents;
    private Lens _lens;
    private (int Region,int Civ,int Lot)? _property;
    private bool _observe, _openingSky, _newHere, _hideHud, _firstLanding = true;
    private bool InVista => _observe && _board == Board.None && !_restart && !Editing;
    private bool Landed => _surface && IsPlanet;
    private float _simTime, _wallTime, _zoomSky = 1, _targetSky = 1;
    private float _scaleLand = .97f, _targetLand = .97f, _transit, _fading;
    private Vector2 _look, _where, _skyShift, _pointer = new(-1,-1), _downAt;
    private int _launchPlanet = 2;
    private Vector2 _orbitView, _orbitGoal, _chartTilt, _chartAim;
    private float _rangeAim=29.65f;
    private bool _chartPaths=true;
    private bool Chart => !Landed && _targetSky<.36f;
    private bool _handOrbit;
    private float _sunrise=-1;
    private Vector2 _flightFrom;
    private const float DawnYaw=2.019f;
    private void FlyToSunrise()
    {
        _handOrbit=true;
        _targetSky=1.52f;
        _flightFrom=new Vector2(DawnYaw+Mathf.Wrap(_orbitView.X-DawnYaw,-Mathf.Pi,Mathf.Pi),_orbitView.Y);
        _orbitGoal=_orbitView=_flightFrom;
        _sunrise=ReduceFlash ? 7.7f : 0;
    }

    private void FlyCamera(float dt)
    {
        if (_sunrise<0) return;
        if (!LowOrbit || _transit>0 || _draggingWorld) { _sunrise=-1; return; }
        if (WaitingForChoice) return;
        _sunrise+=dt;
        // Aim just below the tangent to the globe before rising into direct sunlight.
        // The star stays at its physical direction throughout.
        var below=new Vector2(DawnYaw,-.267f);
        var above=new Vector2(DawnYaw+.087f,-.475f);
        _orbitGoal = _sunrise<=4.4f ? _flightFrom.Lerp(below,Mathf.SmoothStep(0,4.4f,_sunrise))
            : below.Lerp(above,Mathf.SmoothStep(4.4f,9.8f,_sunrise));
        if (_sunrise>=10.8f) _sunrise=-1;
    }
    private bool LowOrbit => _targetSky>=1.34f && !Landed && _body!=0 && _transit<=0;
    private float _orbitTime;
    private const float DescentDuration = 1.14f;
    private void ResetOrbit()
    {
        _orbitView=_orbitGoal=Vector2.Zero;
        _handOrbit=false;
        _sunrise=-1;
        _skyShift=Vector2.Zero;
    }
    private bool _draggingWorld, _cameraMoved;
    private string _pressedVista = "";
    private static readonly int[] Pace = [1,4,12];
    private static readonly Vector2 HomeView = new(1116, 608);
    private Vector2 MapPoint(Vector2 p) => (p - _look) * _scaleLand + Size / 2;
    private Vector2 Unproject(Vector2 p) => (p - Size / 2) / _scaleLand + _look;
    private string Place(int id) => _world.Regions(Planet)[id].Name;
    private Settlement? Town(int id)
    {
        Settlement? first=null;
        foreach(var t in _world.Settlements)
        {
            if(t.PlanetId!=Planet || t.RegionId!=id || t.Population<=0)continue;
            if(t.CivId==_focus)return t;
            first??=t;
        }
        return first;
    }
    private bool WaitingForChoice => _lens is Lens.Paths or Lens.Change or Lens.Tools or Lens.Menu or Lens.Story or Lens.Starts or Lens.ConfirmStart or Lens.Saves or Lens.Load or Lens.Woodland or Lens.Forks or Lens.Chapters;

    private void StartVista()
    {
        BeginWinter(Partnership);
        _stage = new Control { MouseFilter = MouseFilterEnum.Ignore, Name = "Observation", ClipContents = true };
        AddChild(_stage);
        _sky = new VistaSpace { MouseFilter = MouseFilterEnum.Ignore };
        _stage.AddChild(_sky);
        _land = new VistaLand { Visible = false };
        _towns = new VistaVillage { Visible = false };
        _stage.AddChild(_land);
        _stage.AddChild(_towns);
        _hud = new VistaHud { MouseFilter = MouseFilterEnum.Stop, Paint = DrawVista, InputAt = VistaInput };
        _stage.AddChild(_hud);
        _hud.MouseExited += () => { _pointer = new(-1,-1); _draggingWorld = false; _pressedVista = ""; };
        _observe = true;
        ShowOpeningSky();
    }

    private void ShowOpeningSky()
    {
        _firstLanding = true;
        _openingSky = true;
        _surface = _people = _lifeView = false;
        _world.Paused = true;
        Refresh();
        _choosingStart = _world.HasPaths;
    }

    private void ReturnToVista()
    {
        if (Locked || _stage == null) return;
        _observe = true;
        _firstLanding = _openingSky = false;
        _seenWorld = null;
        Refresh();
    }

    private void FullDesk()
    {
        _observe = false;
        _choosingStart = _openingSky = false;
        _lens = Lens.None;
        _world.Paused = true;
        _speed = 0;
        _follow = _pickedPerson = -1;
        _surface = IsPlanet;
        _people = !MultiWorld && !_world.Settings.Cooperation && _body == 2;
        _lifeView = _surface && !_people;
        LiveYear();
        Refresh();
    }

    private void SyncVista()
    {
        _atlas.Visible = _slider.Visible = _saveName.Visible = false;
        foreach (var key in _keys.Values) key.Visible = false;
        _stage!.Size = _sky.Size = _hud.Size = Size;
        if (_seenWorld != _world)
        {
            _choosingStart = false;
            _watchingWeather=_weatherHarbour=null;
            _surveyWorld=null;_contactKey="";
            _iceWorld=null;_iceTown=false;
            _forgeWorld=null;_forgeTown=false;
            _emberWorld=null;_emberUntil=0;
            if(!EmberExample&&_emberPreparing==null)ClearEmberExample();
            _lakeWorld=null;
            if(!LakeExample && _lakePreparing==null){_lakeTracks=null;_lakePark=null;Array.Clear(_lakeSlots);}
            _havenWorld=null;_havenTown=false;
            if(!HavenExample && _havenPreparing==null){_havenTracks=null;_havenPark=null;}
            if(!ForgeExample && _forgePreparing==null){_forgeTracks=null;_forgePark=null;}
            if(!IceExample && _icePreparing==null){_iceTracks=null;_icePark=null;}
            if(!IsStationStory && _buildingStation==null){_harbourBranches=null;_stationHome=null;}
            _groundOrder=null;_groundCrew=false;
            if(!IsSurveySample && _preparingSurvey==null){_sampleSurvey=null;_surveyHome=null;}
            if(ActiveBay==null)_weatherPair=null;
            ClearVoyage();
            ResetFamilyView();
            ResetFreightView();
            _followAid=false;_refugeWatch=_aidMode=0;
            if(Episode==null){_episode=null;_journalTopic=3;_journalPage=_journalScroll=_embassy=0;_neighbour=1;}
            _trial=null;
            _forks=null;_frontierId=0;_trailLock=false;_trailCache=default;
            if(_pinned is {} pin && pin.Branch!=_world.BranchId)_pinned=null;
            if (_seenWorld != null) _firstLanding = _openingSky = false;
            _seenWorld = _world;
            _property = null;
            _lens = Lens.None;
            _chosenTool = null;
            _lastYear = _world.Reports.Count;
            _lastEvents = _world.Events.Count;
            _seenBody = _body;
            _seenArea = Area;
            _simTime = (_world.Day - 1) * (18f / 365);
            _lensSpeed = 0;
            ResetOrbit();
            _chartTilt=_chartAim=Vector2.Zero;
            _rangeAim=_sky.ChartRange=29.65f;
            _chartPaths=true;
            _orbitTime=0;
            _zoomSky = _targetSky = 1;
            _transit = _fading = _effectLife = _bulletinLife = 0;
            _hideHud = false;
            _follow = _pickedPerson = -1;
            _newHere = true;
            _look = _where = _body == 2 && Area == 0 && !_world.Primordial ? HomeView : VistaLand.Site(Area);
            _scaleLand = _targetLand = .97f;
            _bulletin = "";
        }
        if (_seenBody != _body || _seenArea != Area)
        {
            _seenArea = Area;
            _seenBody = _body;
            _follow = _pickedPerson = -1;
            _look = _where = VistaLand.Site(Area);
            ResetOrbit();
            _targetSky = _zoomSky = 1;
            _lens = Lens.None;
        }
        if (_notice.Length > 0) { Tell(_notice); _notice = ""; }
        if (_world.Seconds > 0) _openingSky = false;
        if (Landed) _choosingStart = _firstLanding = _openingSky = false;
        if (_world.NextCommandId > 1) _choosingStart = false;
        _people = _lifeView = false;
        _stationSelected = false;
        LiveYear();
        SyncFeedback();
        RefreshScene();
        QueueRedraw();
    }

    private void RefreshScene()
    {
        if(_forgePanel is {Visible:true}&&!ForgeOpen){_forgePanel.Visible=false;_forgeViewport!.RenderTargetUpdateMode=SubViewport.UpdateMode.Disabled;}
        if(_havenPanel is {Visible:true}&&!HavenOpen){_havenPanel.Visible=false;_havenViewport!.RenderTargetUpdateMode=SubViewport.UpdateMode.Disabled;}
        if(_lakePanel is {Visible:true}&&!LakeOpen){_lakePanel.Visible=false;_lakeViewport!.RenderTargetUpdateMode=SubViewport.UpdateMode.Disabled;}
        if(_emberPanel is {Visible:true}&&!EmberOpen){_emberPanel.Visible=false;_emberPort!.RenderTargetUpdateMode=SubViewport.UpdateMode.Disabled;}
        if(EmberOpen){PresentEmber();return;}
        if(LakeOpen){PresentLake();return;}
        if(HavenOpen){PresentHaven();return;}
        if(ForgeOpen){PresentForge();return;}
        if(IceOpen){PresentIce();return;}
        if(_icePanel is {Visible:true}){_icePanel.Visible=false;_iceViewport!.RenderTargetUpdateMode=SubViewport.UpdateMode.Disabled;}
        if(WeatherOpen && !CanWatchWeather){_watchingWeather=null;_lensSpeed=_savedWeatherSpeed;_hideHud=false;}
        if(SurveyOpen){_sky.HideWeather();RefreshSurvey();return;}
        _sky.HideRegistry();
        if(WeatherOpen)
        {
            _sky.Visible=true;
            _land.Visible=_towns.Visible=false;
            _sky.WatchWeather(_world,_weatherView,_weatherSpin,_weatherZoom,ReduceFlash);
            _hud.QueueRedraw();
            return;
        }
        _sky.HideWeather();
        bool choosingArea=_lens is Lens.Paths or Lens.Change;
        if(_followFlight && !choosingArea)TrackVessel();
        _sky.Visible = !Landed;
        _land.Visible = _towns.Visible = Landed;
        if (Landed)
        {
            // An experiment has its own clock and worlds. Swapping its camera
            // never swaps the player's world, working slot, orders, or time.
            var trial=_lens==Lens.Woodland?_trial:null;
            var forks=_lens==Lens.Forks?_forks:null;
            var surface=forks?.Display??trial?.Display??VisibleSector;
            int planet=forks!=null?FrontierStory.Planet:trial?.Planet??Planet;
            float clock=forks?.Clock??trial?.Clock??_simTime;
            _towns.FrontierFocus=forks?.Focus??(_lens==Lens.Frontier?LiveFrontierFocus():0);
            float daylight = .5f + .5f * Mathf.Cos(clock * Mathf.Tau / 42f);
            daylight = Mathf.SmoothStep(.08f, .62f, daylight);
            _land.Present(surface, planet, clock, daylight, ReduceFlash, _lens==Lens.Change ? _chosenTool : null);
            _towns.ArrivalAuthority=VisitingStar?_world:null;
            _towns.Present(surface, planet, clock, daylight, ReduceFlash);
            if(_land.Terrain!=null)_towns.UpdateFields(_land.Terrain);
            if(surface.HasHazards)_land.RescueRoads(_towns.RescueTrails());
            _land.Earthworks(_towns.Fields,_towns.MineScars);
            _towns.DeliveryRoutes=_land;
            _towns.HighlightedRoute=_lens==Lens.Outpost&&!_hideHud?SelectedField?.Plot:null;
            if(!VisitingStar)FollowService();
            if(!choosingArea)KeepPadInFrame();
            if(_lens is Lens.Frontier or Lens.Forks)TrackFrontier();
            if(_lens==Lens.Journal && _journalTopic==4 && _followKin)TrackFamily();
            if(_lens==Lens.Journal && _journalTopic==5 && _followFreight)TrackFreight();
            if(_lens==Lens.Journal && _journalTopic==6 && _followAid)TrackRescue();
            if (_follow >= 0 && !choosingArea)
            {
                if (_towns.Inspect(_follow) is {} figure)
                {
                    _where = figure.Position + new Vector2(0, 4);
                    SelectSite(figure.Region);
                }
                else { _follow = _pickedPerson = -1; _lens = Lens.None; Tell("队伍已重新编组。点另一位居民继续观察。"); }
            }
            _land.Scale = _towns.Scale = Vector2.One * _scaleLand;
            _land.Position = _towns.Position = (Size / 2 - _look * _scaleLand);
        }
        else
        {
            float dive = _transit > 0 && !ReduceFlash ? Mathf.SmoothStep(.03f,.96f,1-_transit/DescentDuration) : 0;
            _sky.ShowOrbits=_chartPaths && !_hideHud;
            if(InSpaceTour)ShowOrbitCamera();
            else
            {
                _sky.Present(_world,_body,_zoomSky,_skyShift,_wallTime,ReduceFlash,_orbitView,_orbitTime,dive,_chartTilt);
                _sky.PopulateSky(_world);
            }
        }
        _hud.QueueRedraw();
    }

    private void SelectSite(int region)
    {
        if (region < 0 || region >= 12) return;
        _seenArea = _region[Planet] = region;
        if (Town(region) is {} village) _focus = village.CivId;
    }

    private void FocusPlanet(int id, bool close)
    {
        _openingSky = false;
        if(Tracking)Disengage();
        var priorPan=_skyShift;
        if (_body!=id) ResetOrbit();
        _sunrise=-1;
        _body = _seenBody = id;
        _surface = false;
        _seenArea = Area;
        _skyShift = Vector2.Zero;
        _targetSky = close ? 1 : 0;
        _follow = _pickedPerson = -1;
        _lens = Lens.None;
        _transit = 0;
        UpdateAmbience();
        RefreshScene();
    }

    private void Descend()
    {
        if (_transit > 0 || !IsPlanet) return;
        if(PathOpening){NewJourney(5);return;}
        _lens = Lens.None;
        _launchPlanet = _body;
        _targetSky = 1.7f;
        _skyShift = Vector2.Zero;
        _transit = ReduceFlash ? .01f : DescentDuration;
    }

    private void TouchDown()
    {
        _body = _seenBody = _launchPlanet;
        bool first = _firstLanding;
        _choosingStart = _firstLanding = false;
        _openingSky = false;
        _surface = true;
        int home = _world.Settlements.FirstOrDefault(x => x.PlanetId == Planet)?.RegionId ?? Area;
        if (Town(Area) == null && Town(home) != null) SelectSite(home);
        else SelectSite(Area);
        _follow = _pickedPerson = -1;
        _targetLand = .97f;
        _scaleLand = ReduceFlash ? .97f : .73f;
        _look = _where = Planet == 2 && Area == 0 && Town(1) != null ? HomeView : VistaLand.Site(Area);
        _fading = ReduceFlash ? 0 : .48f;
        _transit = 0;
        if (first) _world.Paused = false;
        _lens = Lens.None;
        _newHere = true;
        Refresh();
    }

    private void LiftOff()
    {
        _zoomSky = ReduceFlash ? 1 : 1.26f;
        _fading = ReduceFlash ? 0 : .32f;
        FocusPlanet(Planet,true);
    }

    private static long AccumulateSeconds(ref double fraction,double dt,double rate,int pace)
    {
        fraction+=dt*rate*pace;
        long whole=(long)Math.Floor(fraction+1e-7);
        fraction-=whole;
        return whole;
    }

    private void AdvanceVista(double frameSeconds)
    {
        float dt=(float)frameSeconds;
        _wallTime += dt;
        ReadyWeather();ReadySurvey();ReadyStation();ReadyIce();ReadyForge();ReadyHaven();ReadyLake();ReadyEmber();
        if(EmberOpen&&_emberUntil>0)RunEmberJump();
        if(_ecoNotice.Length>0 && (_ecoNoticeTime-=dt)<=0)_ecoNotice="";
        if(_lens==Lens.Woodland && _trial is {} trial)trial.Play(dt);
        if(_lens==Lens.Forks && _forks is {} forks)forks.Play(dt);
        _sky.ChartRange=Mathf.Lerp(_sky.ChartRange,_rangeAim,ReduceFlash ? 1 : 1-Mathf.Exp(-dt*8));
        _chartTilt=_chartTilt.Lerp(_chartAim,ReduceFlash?1:1-Mathf.Exp(-dt*16f));
        if (!Landed && !WaitingForChoice && (_openingSky || !_world.Paused))
            _orbitTime += dt*(ReduceFlash ? .35f : 1);
        FlyCamera(dt);
        if (_sunrise<0 && LowOrbit && _transit<=0 && !_draggingWorld && !WaitingForChoice && AutoCamera && !ReduceFlash && (_openingSky || !_world.Paused))
        {
            _handOrbit=true;
            _orbitGoal.X-=dt*.048f;
        }
        if (!_handOrbit && !ReduceFlash && AutoCamera)
        {
            float approach=Mathf.SmoothStep(0,15,_orbitTime);
            _orbitGoal=new Vector2(-.145f+.31f*approach,.075f-.122f*approach);
            _orbitView=_orbitGoal;
        }
        else _orbitView=_orbitView.Lerp(_orbitGoal,ReduceFlash?1:1-Mathf.Exp(-dt*17f));
        if (_transit > 0 && (_transit -= dt) <= 0) TouchDown();
        if (_fading > 0) _fading = Math.Max(0,_fading - dt);
        _bulletinLife = Math.Max(0,_bulletinLife - dt);
        _effectLife = Math.Max(0,_effectLife - dt);
        if (!_choosingStart && !_world.Paused && !WaitingForChoice && _transit <= 0)
        {
            double rate = _world.Geological ? World.MillionYears / 4.0 : World.YearSeconds / 18.0;
            if(IceOpen && !_world.Geological)rate=IceRate;
            if(ForgeOpen && !_world.Geological)rate=ForgeRate;
            if(HavenOpen && !_world.Geological)rate=World.DaySeconds*3.0;
            if(LakeOpen && !_world.Geological)rate=World.DaySeconds*(_lakeView==LakeKit.View.Close&&_lakeFocus is LakeKit.Part.Mirror or LakeKit.Part.Freighter?1.0:8.0);
            if(EmberOpen)rate=EmberRate;
            if(WeatherOpen && !_world.Geological)rate=World.DaySeconds;
            if(SurveyOpen && !_world.Geological)rate=(AtStation?1:3)*World.DaySeconds;
            bool geo = _world.Geological;
            if(!geo && _followFlight && _slowDocking && _world.HasPassage)
                AdvanceFlight(frameSeconds,Pace[_lensSpeed]);
            else
            {
                long whole=AccumulateSeconds(ref _fraction,frameSeconds,rate,Pace[_lensSpeed]);
                _simTime += dt * Pace[_lensSpeed];
                var beforeIce=_world.Ice?.Phase;
                bool forging=ForgeOpen && !Works.Finished;
                bool visiting=EmberOpen&&EmberExample&&Beacon.Dock.Surveyed==0;
                if(visiting&&Beacon.Return!=null)whole=Math.Min(whole,Math.Max(1,_world.NextEmberEvent-_world.Seconds));
                _world.Advance(SafeDuration(whole));
                if(visiting&&Beacon.Dock.Surveyed!=0)EmberDecision();
                if(forging && _world.Forge is {Finished:true})_world.Paused=true;
                if(IceOpen && Mission.Finished && Mission.Phase!=beforeIce)_world.Paused=true;
                if(WeatherOpen && _world.WeatherSatellite is {} watching &&
                   (_weatherView==WeatherView.Delivery && watching.Loaded>0 ||
                    _weatherView==WeatherView.Booster && (watching.Recovered || watching.Lost)))ChangeShot(WeatherView.Chase);
            }
            if (geo && !_world.Geological)
            {
                DiscoverCity();
                _newHere = true;
                _lensSpeed = 0;
                _simTime = 0;
                SyncVista();
            }
            else if (!geo && _world.Geological)
            {
                LastCityLost();
                SyncVista();
            }
        }
        if (_lastYear != _world.Reports.Count || _lastEvents != _world.Events.Count)
        {
            if (_lastYear != _world.Reports.Count)
            {
                _lastYear = _world.Reports.Count;
                if (_lastYear > 0) YearMessage(_world.Reports[^1]);
            }
            _lastEvents = _world.Events.Count;
            SyncFeedback();
        }
        float blend = 1 - MathF.Exp(-dt * 8f);
        _zoomSky = _transit>0 && !ReduceFlash ? Mathf.Lerp(_zoomSky,1.7f,Mathf.Min(1,Mathf.SmoothStep(0,.99f,1-_transit/DescentDuration)*dt*5)) :
            (_targetSky==0 || (_targetSky>=1 && _zoomSky<.9999f)) ? Mathf.MoveToward(_zoomSky,_targetSky,ReduceFlash ? 2 : dt*.945f) :
            Mathf.Lerp(_zoomSky, _targetSky, _targetSky>1.3f || _zoomSky>1.3f ? 1-Mathf.Exp(-3.55f*dt) : blend);
        _scaleLand = Mathf.Lerp(_scaleLand, _targetLand, blend);
        _look = _look.Lerp(_where, _follow >= 0 ? 1-MathF.Exp(-dt*12.8f) : blend);
        RefreshScene();
    }

    private void Tour(int id, bool follow)
    {
        if (_towns.Inspect(id) is not {} who) return;
        _newHere = false;
        _lens = Lens.Journey;
        _pickedPerson = id;
        _follow = follow ? id : -1;
        SelectSite(who.Region);
        _where = who.Position;
        _targetLand = Math.Max(2.16f,_targetLand);
        if (!AutoCamera && !follow) { _where = _look; _targetLand = _scaleLand; }
    }

    private void Visit(int area, bool move)
    {
        SelectSite(area);
        _property = null;
        _newHere = false;
        _follow = _pickedPerson = -1;
        _lens = Lens.Town;
        if (move && AutoCamera)
        {
            _where = VistaLand.Site(area) + new Vector2(76,0);
            _targetLand = Mathf.Clamp(_targetLand,1.35f,2.35f);
        }
    }
}
