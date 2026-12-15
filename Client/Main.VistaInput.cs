using Cosmos.Core;
using Godot;
using System;
using System.Linq;

public partial class Main
{
    private void VistaInput(InputEvent e)
    {
        if (_transit > 0 || _preparingWeather!=null || _preparingSurvey!=null || _buildingStation!=null || _icePreparing!=null || _forgePreparing!=null || _havenPreparing!=null || _lakePreparing!=null || _emberPreparing!=null) return;
        if(_helio!=null)return;
        if (e is InputEventMouseMotion move)
        {
            _pointer = move.Position;
            if (_draggingWorld && !_cameraMoved && _pointer.DistanceTo(_downAt) > 5) _cameraMoved = true;
            if (_draggingWorld && _cameraMoved)
            {
                _sunrise=-1;
                if(EmberOpen)DragEmber(move);
                else if(LakeOpen)
                {
                    _lakeTurn-=move.Relative*.0058f;
                    _lakeTurn.X=Mathf.Wrap(_lakeTurn.X,-Mathf.Pi,Mathf.Pi);
                    _lakeTurn.Y=Math.Clamp(_lakeTurn.Y,-1.52f,1.52f);
                    _lakeFollow=false;
                }
                else if(HavenOpen)
                {
                    _havenTurn-=move.Relative*.0058f;
                    _havenTurn.Y=Math.Clamp(_havenTurn.Y,-1.52f,1.52f);
                }
                else if(ForgeOpen)
                {
                    _forgeTurn-=move.Relative*.0058f;
                    _forgeTurn.Y=Math.Clamp(_forgeTurn.Y,-1.52f,1.52f);
                }
                else if(IceOpen)
                {
                    _iceTurn-=move.Relative*.0058f;
                    _iceTurn.Y=Math.Clamp(_iceTurn.Y,-1.5f,1.5f);
                }
                else if(SurveyOpen)
                {
                    _telescope-=move.Relative*.0058f;
                    _telescope.Y=Math.Clamp(_telescope.Y,-1.55f,1.55f);
                }
                else if(WeatherOpen)
                {
                    _weatherSpin-=move.Relative*.0058f;
                    _weatherSpin.Y=Math.Clamp(_weatherSpin.Y,-1.75f,2.4f);
                }
                else if (InSpaceTour)
                {
                    _trackSpin-=move.Relative*.0048f;
                    float max=_voyageLens==OrbitLens.Signals?.75f:Mathf.Pi;
                    _trackSpin.X=Mathf.Clamp(_trackSpin.X,-max,max);
                    _trackSpin.Y=Mathf.Clamp(_trackSpin.Y,-1.06f,1.06f);
                }
                else if (Landed)
                {
                    _followFlight=false;_farResident=-1;
                    _follow = -1;
                    _ride=false;_watchWorker=-1;
                    _trailLock=false;_followAid=_followKin=_followFreight=false;
                    _look = _where = ClampLook(_look - move.Relative / _scaleLand);
                    _land.Position = _towns.Position = Size / 2 - _look * _scaleLand;
                }
                else if (_targetSky>.4f)
                {
                    _handOrbit=true;
                    _orbitGoal-=move.Relative*(1.42f/Mathf.Max(240,_sky.Radius(_body)));
                    _orbitGoal.Y=Mathf.Clamp(_orbitGoal.Y,-1.29f,1.29f);
                }
                else if ((move.ButtonMask & MouseButtonMask.Middle)!=0)
                    _skyShift = (_skyShift + move.Relative).Clamp(-Size * .34f,Size * .34f);
                else
                {
                    _chartAim.X+=move.Relative.X*.005f;
                    _chartAim.Y=Mathf.Clamp(_chartAim.Y-move.Relative.Y*.004f,-.33f,.91f);
                }
            }
            _hud.MouseDefaultCursorShape = _cameraMoved && _draggingWorld ? CursorShape.Drag :
                VistaHit(_pointer) != "" || (Landed ? _towns.PickFlight(Unproject(_pointer))!=null || _towns.RefugeAt(Unproject(_pointer))!=null || _towns.ConvoyAt(Unproject(_pointer))!=null || PickFrontier(Unproject(_pointer))!=0 || ShiftAt(Unproject(_pointer))!=null || _towns.Hit(Unproject(_pointer),13 / _scaleLand) >= 0 || _towns.OutpostAt(Unproject(_pointer)) != null || _towns.BuildingAt(Unproject(_pointer)) != null : InSpaceTour?_sky.VesselAt(_pointer):SkyHit(_pointer) >= 0)
                    ? CursorShape.PointingHand : CursorShape.Arrow;
            return;
        }
        if (e is not InputEventMouseButton m) return;
        _pointer = m.Position;
        if (m.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
        {
            if(m.Pressed && _lens==Lens.Paths && _pathBrush && !World.IsLocal(_power))
                _pathRange=Math.Clamp(_pathRange+(m.ButtonIndex==MouseButton.WheelUp?1:-1),1,3);
            if (m.Pressed && !WaitingForChoice) ZoomAt(m.ButtonIndex == MouseButton.WheelUp, _pointer);
            return;
        }
        if (m.ButtonIndex == MouseButton.Right)
        {
            if (m.Pressed) VistaBack();
            return;
        }
        if (m.ButtonIndex is not (MouseButton.Left or MouseButton.Middle)) return;
        string target = VistaHit(m.Position);
        if (m.Pressed)
        {
            _downAt = _pointer;
            _pressedVista = target;
            _cameraMoved = false;
            _draggingWorld = target == "" && !WaitingForChoice;
            return;
        }
        _draggingWorld = false;
        if(_lens==Lens.Paths && _pathBrush && _pressedVista=="" && target=="" && m.ButtonIndex==MouseButton.Left)
        {
            SelectSite(Enumerable.Range(0,12).MinBy(i=>VistaLand.Site(i).DistanceSquaredTo(Unproject(_downAt))));
            if(!World.IsLocal(_power) && _pointer.DistanceTo(_downAt)>20)
                _pathRange=_pointer.DistanceTo(_downAt)>145?3:2;
            _pressedVista="";
            return;
        }
        if (_cameraMoved || m.ButtonIndex == MouseButton.Middle || target != _pressedVista) return;
        _pressedVista = "";
        if (target != "") { VistaAct(target); return; }
        if (_hideHud) { _hideHud = false; return; }
        if (_lens==Lens.Forks) return;
        if (WaitingForChoice) { VistaBack(); return; }
        if(EmberOpen){PickEmber(_pointer);return;}
        if(CanSeeEmber&&!Landed&&_sky.PickEmber(_pointer) is int number&&number>=0)
        {
            OpenEmber();EmberLook(EmberKit.View.Close,EmberKit.Part.Collector,number);RefreshScene();return;
        }
        if(LakeOpen){PickLake(_pointer);return;}
        if(HavenOpen){PickHaven(_pointer);return;}
        if(CanSeeLake && !Landed && _sky.PickLake(_pointer) is {} equipment)
        {
            OpenLake();InspectLake(EquipmentPart(equipment.Kind),equipment.Index);return;
        }
        if(CanSeeHaven && !Landed && _sky.PickHaven(_pointer) is var h && h!=HavenKit.Part.None)
        {
            int focus=_sky.HavenIndex;OpenHaven();SelectHaven(h,focus);return;
        }
        if(ForgeOpen){PickForge(_pointer);return;}
        if(CanSeeForge && !Landed && _sky.PickForge(_pointer) is var forgeHit && forgeHit!=ForgeKit.Part.None)
        {
            var index=_sky.ForgeIndex;OpenForge();SelectForge(forgeHit,index);return;
        }
        if(IceOpen){PickIce(_pointer);return;}
        if(CanSeeIce && !Landed && !SurveyOpen && _sky.PickIceShip(_pointer)){OpenIce();return;}
        if(InSpaceTour)
        {
            if(_voyageLens==OrbitLens.Flight && _sky.VesselAt(_pointer))FlightAction("track");
            else if(_voyageLens==OrbitLens.Night && _sky.Pick(_pointer)==_voyagePlace.Planet)FlightAction("harbour");
            return;
        }
        if(WeatherOpen){ChooseVehicle(_pointer);return;}
        if(SurveyOpen || !Landed && CanSurvey)
        {
            if(AtStation)
            {
                if(_sky.PickContact(_pointer)==DockKey)SelectHardware(_sky.StationHit);
                return;
            }
            if(_sky.PickContact(_pointer) is {} hit)
            {
                if(SurveyOpen)SurveyAction(hit);else OpenSurvey(hit);
                return;
            }
            if(SurveyOpen)return;
        }
        if(VisitingStar)
        {
            if(_towns.PickFlight(Unproject(_pointer)) is {} inbound){FollowVessel(inbound);return;}
            int resident=_towns.Hit(Unproject(_pointer),Mathf.Max(7,14/_scaleLand));
            if(resident>=0)VisitFarResident(resident);
            else {_farResident=-1;_lens=Lens.Journal;_journalTopic=7;_journalPage=2;}
            return;
        }
        if (!Landed)
        {
            int body = SkyHit(_pointer);
            if (body < 0) return;
            if (_body == body && _targetSky > .4f && IsPlanet) Descend();
            else FocusPlanet(body,true);
            return;
        }
        Vector2 pos = Unproject(_pointer);
        if(_towns.PickFlight(pos) is {} vessel){FollowVessel(vessel);return;}
        if(Tracking)Disengage();
        if(_towns.RefugeAt(pos) is {} scene){OpenRefuge(scene.Crisis,scene.Mode);return;}
        if(_towns.ConvoyAt(pos) is {} order){OpenFreight(order);return;}
        long frontier=PickFrontier(pos);
        if(frontier!=0){OpenFrontier(frontier);return;}
        if(ShiftAt(pos) is {} worker){WatchShift(worker);return;}
        if (_towns.CarrierAt(pos) is {} vehicle){WatchVehicle(vehicle);return;}
        int actor = _towns.Hit(pos, Mathf.Max(7,14 / _scaleLand));
        if (actor >= 0) { Tour(actor,true); return; }
        if (_towns.OutpostAt(pos) is {} facility){FieldFocus(facility);return;}
        int dock=EcologyVisible&&Planet==2?_land.FisheryAt(pos):-1;
        if (dock>=0)
        {
            SelectSite(dock);
            OpenEcology(3);
            return;
        }
        if (_towns.BuildingAt(pos) is {} building)
        {
            Visit(building.Region,false);
            _focus=building.Civ;
            _property=building;
            return;
        }
        int nearest = Enumerable.Range(0,12).MinBy(i => VistaLand.Site(i).DistanceSquaredTo(pos));
        Visit(nearest,false);
    }

    private int SkyHit(Vector2 p) => _sky.Pick(p);

    private static Vector2 ClampLook(Vector2 point) => point.Clamp(new Vector2(72,70),new Vector2(2328,1430));

    private void ZoomAt(bool up,Vector2 at)
    {
        if(EmberOpen){ZoomEmber(up);return;}
        if(LakeOpen){_lakeZoom=Math.Clamp(_lakeZoom*(up?.88f:1.14f),.45f,3.2f);return;}
        if(HavenOpen){_havenZoom=Math.Clamp(_havenZoom*(up?.88f:1.14f),.45f,3.2f);return;}
        if(ForgeOpen){_forgeZoom=Math.Clamp(_forgeZoom*(up?.88f:1.14f),.45f,3.2f);return;}
        if(IceOpen){_iceZoom=Math.Clamp(_iceZoom*(up?.876f:1.14f),.45f,3);return;}
        if(SurveyOpen){_magnify=Math.Clamp(_magnify*(up?1.14f:1/1.14f),.47f,_wideSurvey?1.98f:2.42f);return;}
        if(WeatherOpen){_weatherZoom=Math.Clamp(_weatherZoom*(up?1.14f:1/1.14f),.55f,2.85f);return;}
        if(InSpaceTour)
        {
            _shipZoom=Math.Clamp(_shipZoom*(up?1.13f:1/1.13f),.67f,_voyageLens==OrbitLens.Signals?1.38f:1.81f);
            return;
        }
        if (!Landed)
        {
            _sunrise=-1;
            if (Chart)
            {
                _rangeAim=Mathf.Clamp(_rangeAim*(up ? .866f : 1/.866f),20.5f,50f);
                return;
            }
            float before = _targetSky;
            _targetSky = Mathf.Clamp(_targetSky + (up ? .2f : -.2f), 0, _body==0 ? 1.17f:1.54f);
            if (up && IsPlanet && before >= 1.53f) Descend();
            if (_targetSky<.98f) { _openingSky = false; _targetSky=0; }
            _skyShift *= .75f;
            return;
        }
        if (!up && _targetLand < .49f) { if(Tracking)FlightAction("lights");else LiftOff(); return; }
        float amount = Mathf.Clamp(_targetLand * (up ? 1.24f : .80645f), .47f, MaxSurfaceZoom);
        if (_follow < 0 && !_ride && _watchWorker<0)
            _where = ClampLook(_where + (at - Size / 2) * (1 / _targetLand - 1 / amount));
        _targetLand = amount;
    }

    private void VistaBack()
    {
        if(_lens==Lens.Paths){_lens=Lens.None;_pathBrush=false;_chosenTool=null;return;}
        if(_lens==Lens.Chapters){_lens=_returnLens;return;}
        if (_lens==Lens.Forks) { EndForks(); return; }
        if (_lens==Lens.Woodland) { EndTrial(); return; }
        if (_hideHud) { _hideHud = false; return; }
        if (_lens == Lens.Change) { _chosenTool = null; if(Landed && _world.HasPaths && !_world.Geological)PathAction("tab4");else _lens = Lens.Tools; return; }
        if (_lens == Lens.Load) { _lens = Lens.Saves; return; }
        if (_lens == Lens.ConfirmStart) { _lens = Lens.Starts; return; }
        if(_lens==Lens.Outpost && (_ride||_watchWorker>=0) && SelectedField is {} site)
        {FieldFocus(site);return;}
        if(EmberOpen && _lens==Lens.None){EmberBack();return;}
        if(LakeOpen && _lens==Lens.None){LakeBack();return;}
        if(HavenOpen && _lens==Lens.None){HavenBack();return;}
        if(ForgeOpen && _lens==Lens.None){ForgeBack();return;}
        if(IceOpen && _lens==Lens.None){IceBack();return;}
        if(SurveyOpen && _lens==Lens.None){CloseSurvey();return;}
        if(WeatherOpen && _lens==Lens.None){LeaveWeather();return;}
        if(Tracking && _lens==Lens.None){Disengage();return;}
        if(Tracking && _lens==Lens.Journal && Landed && !VisitingStar)Disengage();
        if (_lens != Lens.None || _follow >= 0)
        {
            if (_pickedPerson >= 0) _targetLand = Math.Min(_targetLand,1.28f);
            _follow = _pickedPerson = -1;
            _lens = Lens.None;
        }
        else if (Landed) LiftOff();
        else if (LowOrbit) VistaAct("center");
        else if (_targetSky > .05f) FocusPlanet(_body,false);
        else FocusPlanet(2,true);
    }

    private void VistaKey(InputEventKey key)
    {
        if (_transit > 0) return;
        if(EmberKey(key)||LakeKey(key)||HavenKey(key)||ForgeKey(key)||IceKey(key)||StationKey(key)||SurveyKey(key)||WeatherKey(key))return;
        if (key.Keycode == Key.Escape) { VistaBack(); return; }
        if(_lens==Lens.Paths)
        {
            if(key.Keycode==Key.Enter && _pathBrush)PathAction("accept");
            if(key.Keycode==Key.K)VistaBack();
            return;
        }
        if(key.Keycode==Key.K && Landed && !WaitingForChoice && _world.HasPaths && !_world.Geological)
        {PathAction("tab0");return;}
        if(_lens==Lens.Chapters)return;
        if (_lens==Lens.Forks)
        {
            if(key.Keycode==Key.Space)ForkAction("forkPlay");
            if(key.Keycode is Key.Left or Key.Right)ForkAction(key.Keycode==Key.Left?"forkA":"forkB");
            return;
        }
        if (_lens==Lens.Woodland)
        {
            if(key.Keycode==Key.Space)TrialAction("ecoPlay");
            if(key.Keycode is Key.Left or Key.Right)TrialAction(key.Keycode==Key.Left?"ecoA":"ecoB");
            return;
        }
        if (key.Keycode == Key.H) { if (!WaitingForChoice) _hideHud = !_hideHud; return; }
        if (key.Keycode == Key.F1) { VistaAct("prefs"); return; }
        if (key.Keycode == Key.S && key.CtrlPressed) { VistaAct("save"); return; }
        if (_lens == Lens.Change)
        {
            if (key.Keycode == Key.Enter) VistaAct("applyChange");
            if (key.Keycode == Key.Left) AdjustChange(-1);
            if (key.Keycode == Key.Right) AdjustChange(1);
            return;
        }
        if (WaitingForChoice) return;
        if(Tracking)
        {
            if(key.Keycode==Key.N){FlightAction("panel");return;}
            if(key.Keycode==Key.Home){FlightAction("reset");return;}
            if(key.Keycode is Key.Tab or Key.Enter){FlightAction("home");return;}
            if(key.Keycode==Key.J && _world.IsDeparture){ToNextScene();return;}
            if(key.Keycode is not (Key.Key1 or Key.Key2 or Key.Key3 or Key.Space))
            {
                if(VisitingStar || InSpaceTour)return;
                Disengage();
            }
        }
        switch (key.Keycode)
        {
            case Key.Key1: VistaAct("rate0"); break;
            case Key.Key2: VistaAct("rate1"); break;
            case Key.Key3: VistaAct("rate2"); break;
            case Key.Space: VistaAct("pause"); break;
            case Key.Tab: case Key.Enter: VistaAct(Landed ? "up" : "land"); break;
            case Key.R when LowOrbit: VistaAct("sunrise"); break;
            case Key.V when !Landed && _body!=0: VistaAct(LowOrbit ? "center" : "low"); break;
            case Key.F when Landed: VistaAct(_lens==Lens.Outpost?"watchWorker":"watch"); break;
            case Key.N when Landed && _world.HasCouncil: VistaAct("jour:journal");break;
            case Key.N when !Landed && UseChapters: VistaAct("jour:gallery");break;
            case Key.B when Landed: VistaAct("fields"); break;
            case Key.E when EcologyVisible: VistaAct("eco"); break;
            case Key.T when FrontierVisible: VistaAct("front"); break;
            case Key.F2: VistaAct("desk"); break;
            case Key.J: VistaAct("skip"); break;
            case Key.G when Chart: VistaAct("tracks"); break;
            case Key.Home: VistaAct(Chart ? "survey" : "center"); break;
        }
    }

    private int _nextStart;
    private void NewJourney(int index)
    {
        _choosingStart = _firstLanding = _openingSky = _hideHud = false;
        _lens = Lens.None;
        _transit = 0;
        _nextStart = index;
        switch (index)
        {
            case 0: BeginWinter(Partnership); break;
            case 1: StartOrigin(false,_world.Seed); break;
            case 2: StartOrigin(true,_world.Seed); break;
            case 5:
                StartOrigin(true,TribeSeed);
                Leap(2);
                if (!_world.Geological && _world.Settlements.FirstOrDefault(s=>s.Population>0) is {} first)
                {
                    _body = first.PlanetId;
                    _surface = true;
                    SelectSite(first.RegionId);
                    _simTime = 0;
                    _look = _where = VistaLand.Site(first.RegionId) + new Vector2(0,-24);
                    _targetLand = _scaleLand = Mathf.Clamp(Size.Y/306f,1.6f,3.45f);
                    _fading = ReduceFlash ? 0 : .47f;
                    _lensSpeed = 0;
                    Tell(_world.HasPaths?"点居民跟随，按 K 看科技与飞升":"点建筑看等级，点居民跟随，4× 加快发展");
                }
                break;
            case 3: case 4: StartTide(_world.Seed,CivSettings.FarTide with { Cautious = index == 4 }); return;
        }
        _world.Paused = _world.Geological;
        _newHere = true;
        Refresh();
    }

    private void VistaAct(string id)
    {
        if (id == "hold" || _transit > 0) return;
        if(id=="helio"){OpenHelio();return;}
        if(id.StartsWith("em:")){EmberAction(id[3..]);return;}
        if(EmberOpen&&_emberUntil>0)_emberUntil=0;
        if(id.StartsWith("lk:")){LakeAction(id[3..]);return;}
        if(id.StartsWith("hv:")){HavenAction(id[3..]);return;}
        if(id.StartsWith("fg:")){ForgeAction(id[3..]);return;}
        if(id.StartsWith("ice:")){IceAction(id[4..]);return;}
        if(id.StartsWith("st:")){StationAction(id[3..]);return;}
        if(id.StartsWith("sv:")){SurveyAction(id[3..]);return;}
        if(id.StartsWith("wx:")){WeatherAction(id[3..]);return;}
        if(id.StartsWith("path:")){PathAction(id[5..]);return;}
        if(id=="quickBay" && PathOpening){_choosingStart=_openingSky=false;Descend();return;}
        if(_choosingStart && !WaitingForChoice)
        {
            if(id=="playBay")
            {
                _choosingStart=_firstLanding=_openingSky=false;
                _world.Paused=false;
                Tell("双城合作已开始 · 按空格暂停");
                return;
            }
            if(id=="pause" || id.StartsWith("rate"))
            {
                Tell("请先在岬海选择从部落开始或快速体验双城合作");
                return;
            }
        }
        if(id.StartsWith("jour:")){ChapterAction(id[5..]);return;}
        if (_lens==Lens.Forks) { ForkAction(id); return; }
        if (id.StartsWith("front") && FrontierVisible && !WaitingForChoice) { FrontierAction(id); return; }
        if (_lens==Lens.Woodland) { TrialAction(id); return; }
        if (id.StartsWith("eco") && EcologyVisible && !WaitingForChoice) { EcologyAction(id); return; }
        if (WaitingForChoice && id is "tracks" or "survey" or "near" or "far" or "watch" or "up" or "center" or "pause" or "life" or "land" or "bay" or "low" or "sunrise" or "system" or "home"
            || WaitingForChoice && (id.StartsWith("region") || id.StartsWith("planet") || id.StartsWith("rate")))
        { VistaBack(); return; }
        if (id is "save" or "prefs" or "more" or "past" or "nature")
        {
            _chosenTool = null;
            _hideHud = false;
            _follow = _pickedPerson = -1;
            _bulletinLife = 0;
        }
        if((id=="fields"||id.StartsWith("field")) && WaitingForChoice)return;
        if(id.Length==6&&id.StartsWith("field")&&char.IsDigit(id[5]))
        {
            if(_towns.FieldAt(_fieldCiv,Area,id[5]-'0') is {} destination)FieldFocus(destination);
            return;
        }
        if (id.StartsWith("read")) { _loadIndex = id[^1]-'0'; _lens = Lens.Load; return; }
        if (id.StartsWith("planet")) { FocusPlanet(id[^1]-'0',true); return; }
        if (id.StartsWith("region")) { Visit(int.Parse(id[6..]),true); return; }
        if (id.StartsWith("rate")) { _lensSpeed = id[^1]-'0'; _world.Paused = _openingSky = false; return; }
        if (id.StartsWith("start") && id.Length == 6) { _nextStart = id[^1]-'0'; _lens = Lens.ConfirmStart; return; }
        if (id.StartsWith("change")) { ChooseChange(id[6..]); return; }
        switch (id)
        {
            case "save": case "quick": case "loadConfirmed": VistaArchive(id); break;
            case "bay": case "land": if (IsPlanet) Descend(); else FocusPlanet(2,true); break;
            case "up": LiftOff(); break;
            case "sunrise":
                if (_sunrise>=0) { _sunrise=-1; _orbitGoal=_orbitView; }
                else FlyToSunrise();
                break;
            case "low":
                _handOrbit=true;
                _orbitGoal=_orbitView;
                _targetSky=1.52f;
                _skyShift=Vector2.Zero;
                break;
            case "system": FocusPlanet(_body,false); break;
            case "tracks": _chartPaths=!_chartPaths; break;
            case "survey":
                _chartAim=_skyShift=Vector2.Zero;
                _rangeAim=29.65f;
                break;
            case "pause": _firstLanding = _openingSky = false; _world.Paused = !_world.Paused; break;
            case "far": ZoomAt(false,Size / 2); break;
            case "near": ZoomAt(true,Size / 2); break;
            case "center":
                if (!Landed)
                {
                    _handOrbit=true;
                    _sunrise=-1;
                    _orbitView.X=Mathf.Wrap(_orbitView.X,-Mathf.Pi,Mathf.Pi);
                    _orbitGoal=_skyShift=_chartAim=Vector2.Zero;
                    _targetSky=1;
                    break;
                }
                _lens = Lens.None;
                _follow = _pickedPerson = -1;
                _where = Planet == 2 && Town(0) != null && Town(1) != null ? HomeView : VistaLand.Site(Area);
                _targetLand = .97f;
                break;
            case "home":
                if (_world.Settlements.FirstOrDefault(s=>s.Population>0) is {} resident)
                {
                    _body = _seenBody = resident.PlanetId;
                    _region[Planet] = resident.RegionId;
                    _launchPlanet = Planet;
                    TouchDown();
                }
                break;
            case "watch":
                int n = _towns.PickResident(Area);
                if (n < 0)
                {
                    var nearest = _world.Settlements.Where(s => s.PlanetId == Planet).MinBy(s => _look.DistanceSquaredTo(VistaLand.Site(s.RegionId)));
                    if (nearest != null) n = _towns.PickResident(nearest.RegionId);
                }
                if (n >= 0) Tour(n,true); else Visit(Area,false);
                break;
            case "stop": _follow = -1; break;
            case "follow": Tour(_pickedPerson,true); break;
            case "fields": if(Landed)FieldOverview();break;
            case "fieldHome": ClearFieldTracking();Visit(Area,false);_where=VistaLand.Site(Area)+new Vector2(85,-12);_targetLand=1.85f;break;
            case "watchWorker":
                if(_lens==Lens.Outpost && SelectedField is {} watched)ToggleShift(watched);
                break;
            case "nextWorker":
                if(_lens==Lens.Outpost && SelectedField is {} crew)NextShift(crew);
                break;
            case "blockRoad":
                if(_lens==Lens.Outpost && SelectedField is {} road)ToggleFieldRoad(road);
                break;
            case "ride":
                if(_lens==Lens.Outpost && SelectedField is {} run)
                {
                    if(_ride)FieldFocus(run);
                    else WatchVehicle(run);
                }
                break;
            case "nextField":
                for(int j=1;j<=FieldNetwork.Count;j++)
                    if(_towns.FieldAt(_fieldCiv,Area,(_fieldKind+j)%FieldNetwork.Count) is {} spot)
                    {FieldFocus(spot);break;}
                break;
            case "landmark":
                if(Town(Area) is {} t) _property=(Area,t.CivId,-1);
                break;
            case "nextLot":
                if(_property is {} p)
                {
                    int next=_towns.NextBuilding(p.Civ,p.Region,p.Lot);
                    _property=(p.Region,p.Civ,next);
                    if(AutoCamera && _towns.InspectBuilding(p.Civ,p.Region,next) is {} b)
                        _where=ClampLook(b.Foot+new Vector2(105/Math.Max(1,_targetLand),-20));
                }
                break;
            case "local": Visit(Area,true); break;
            case "journey":
                int moving = _towns.PickMigrant();
                if (moving < 0) moving = _towns.PickCourier();
                if (moving >= 0) Tour(moving,true); else _lens = Lens.Story;
                _bulletinLife = 0;
                break;
            case "close": VistaBack(); break;
            case "dismiss": _newHere = false; _bulletinLife = 0; break;
            case "tribeRoll": RollTribeSeed(); break;
            case "tribeReset": SelectTribeSeed(DefaultTribeSeed); break;
            case "tribe": if (PathOpening || _openingSky && _world.Seconds==0 && _lens==Lens.None) NewJourney(5); break;
            case "startConfirmed": NewJourney(_nextStart); break;
            case "more": _lens = _lens == Lens.Menu ? Lens.None : Lens.Menu; break;
            case "scenes": _lens = Lens.Starts; break;
            case "past": _lens = Lens.Story; break;
            case "nature": _lens = Lens.Tools; _follow = _pickedPerson = -1; break;
            case "weaker": AdjustChange(-1); break;
            case "stronger": AdjustChange(1); break;
            case "resetChange": ResetChange(); break;
            case "applyChange": CommitChange(); break;
            case "hide": _lens = Lens.None; _hideHud = true; break;
            case "desk": FullDesk(); break;
            case "habitat":
                if (AvailableHabitat() is {} site)
                {
                    _body = _seenBody = site.Body;
                    _look = _where = VistaLand.Site(site.Region); Visit(site.Region,true);
                    RefreshScene();
                }
                else Tell("目前没有适合播种的地方，先试着改变阳光。");
                break;
            default:
                _lens = Lens.None;
                _chosenTool = null;
                _follow = _pickedPerson = -1;
                switch (id)
                {
                    case "history": OpenChronicle(); break;
                    case "library": EnterArchive(Shelf.Saves); break;
                    case "prefs": OpenAccess(); break;
                    case "skip": OpenJump(); break;
                    case "research": OpenResearch(); break;
                    case "relay": OpenRelay(0,_focus); break;
                    case "radio": OpenRadio(); break;
                    case "life": Leap(2); break;
                    case "report": _reportIndex = Math.Max(0,_world.Reports.Count-1); OpenBoard(Board.Report); break;
                }
                break;
        }
        _hud.QueueRedraw();
    }

    private SaveSlot[] _recent = [];
    private int _loadIndex;
    private string _quickMessage = "";
    private bool _quickWarning;

    private void VistaArchive(string id)
    {
        _lens = Lens.Saves;
        _quickWarning = false;
        try
        {
            if (id == "loadConfirmed")
            {
                var slot = _recent[_loadIndex];
                Adopt(Store.Load(slot),slot);
                if(slot.EmberFocus!=null && EmberOpen){Tell("已恢复恒星际旅程和观察机位。");return;}
                if(slot.LakeFocus!=null && LakeOpen){Tell("已回到湖岸工程的保存位置。");return;}
                if(slot.HavenFocus!=null && HavenOpen){Tell("已回到存档中的旋转城，点击继续观察。");return;}
                if(slot.Name.StartsWith("跟拍气象星 · ") && CanWatchWeather)EnterWeather();
                if(slot.Name.StartsWith("锻星 ") && _world.Forge!=null)RestoreForge(slot.Name);

                if(slot.Name.StartsWith("探冰 ") && _world.Ice!=null)RestoreIce(slot.Name);
                if(slot.Name.StartsWith("合港 ") && _world.Outpost!=null && int.TryParse(slot.Name.Split(' ')[1],out var selection))
                    EnterStation(selection);
                if(slot.Name.StartsWith("巡天 ") && CanSurvey)OpenSurvey(slot.Name.Split(' ')[1]);
                Tell("已读取存档，点继续让时间前进");
                return;
            }
            if (id == "quick")
            {
                string name = _world.IsDeparture?_world.IsDistant?"远航":"移民船":_world.Settings.Interstellar ? "远汐" : _world.Primordial ? "原初" :
                    _world.Settings.Cooperation ? "双城" : "白湾";
                if(WeatherOpen)name="跟拍气象星";
                if(ForgeOpen)name=$"锻星 {(int)_forgeView} {(int)_forgeFocus} {_forgeIndex} {(_forgeAuto?1:0)}";
                if(HavenOpen)name="旋城 · "+(Relative?.Name??"家庭档案");
                if(LakeOpen)name="湖岸 · "+LakeLineName;
                if(EmberOpen)name="重光 · "+EmberLineName;
                if(IceOpen)name=$"探冰 {(int)_iceView} {(int)_iceFocus} {_iceReader} {(_iceAuto?1:0)}";
                if(SurveyOpen)name=AtStation?"合港 "+_stationSelection:"巡天 "+_contactKey;
                _activeSlot = Store.Save(_world,name+" · "+When(_world).Replace(" ",""),
                    null,null,HavenOpen?HavenSaveTitle():null,LakeOpen?LakeSaveTitle():null,EmberOpen?EmberSaveTitle():null);
            }
            _recent = Store.List().Where(s=>s.Valid && !s.IsBackup && s.Kind!="Auto").OrderByDescending(s=>s.SavedAt).Take(3).ToArray();
            _quickMessage = id=="quick" ? "已保存。之前的存档仍然保留。" :
                _recent.Length==0 ? "还没有手动保存的世界" : "最近保存的世界";
        }
        catch (Exception error) when (DiskProblem(error))
        {
            _quickMessage = "操作失败，当前世界保留。请查看全部存档。";
            _quickWarning = true;
        }
    }
}
