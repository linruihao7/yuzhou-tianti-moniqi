using System;
using System.Linq;
using Cosmos.Core;
using Godot;

public partial class Main
{
    private enum OrbitLens { Free, Ground, Flight, Night, Signals }
    private OrbitLens _voyageLens;
    private int _shipId,_route=1,_farResident=-1;
    private bool _followFlight,_slowDocking=true;
    private PortAddress _voyagePlace;
    private Vector2 _trackSpin;
    private float _shipZoom=1;
    private FlightStage? _lastLeg;
    private long _lastTrack;
    private bool Tracking=>_world.HasPassage && _voyageLens!=OrbitLens.Free;
    private bool InSpaceTour=>Tracking && !Landed;
    private bool VisitingStar=>Tracking && Landed && _voyagePlace.System>0;
    private Flight? TrackedShip=>_world.Mission(_shipId);
    private PortAddress HomePort=>_world.Spaceport?.Base??_world.AddressOf(1);
    private PortAddress OtherPort=>TrackedShip?.To??(_world.IsDistant?_world.Sector(_route).AddressOf(1):
        _world.Colony?.Port??new PortAddress(0,3,0,0));
    private World VisibleSector=>VisitingStar?_world.Sector(_voyagePlace.System):_world;
    private void ClearVoyage()
    {
        _voyageLens=OrbitLens.Free;_lastLeg=null;_lastTrack=-1;_farResident=-1;
        _followFlight=false;_voyagePlace=default;
        _shipId=0;_route=1;
        _trackSpin=Vector2.Zero;_shipZoom=1;
    }
    private void PrepareVoyage(int prefer=0)
    {
        _followAid=_followKin=_followFreight=false;
        ShowJournal(7);_journalPage=0;
        if(_world.Mission(prefer) is {} original)
            FollowVessel(original);
        else if(_world.IsDistant && _world.Fleet.Count==0)
        {
            _followFlight=true;
            SetVoyageView(OrbitLens.Signals,HomePort,true);
            _journalPage=3;
        }
        else if((_world.Fleet.FirstOrDefault(x=>x.Active)??_world.Mission(1)) is {} selected)
            FollowVessel(selected);
    }
    private void FollowVessel(Flight ship)
    {
        if(ship.To.System>0)_route=ship.To.System;
        _shipId=ship.Id;_followFlight=true;_lastLeg=null;
        ClearChapterFocus();
        _journalTopic=7;_journalScroll=0;
        if(_journalPage==3)_journalPage=0;
        _lens=Lens.Journal;_hideHud=false;
        TrackVessel(true);
    }
    private void SetVoyageView(OrbitLens mode,PortAddress place,bool refocus=false)
    {
        if(_voyageLens==mode && _voyagePlace==place && !refocus)return;
        var prior=_voyageLens;
        _voyageLens=mode;_voyagePlace=place;_farResident=-1;
        ClearChapterFocus();
        _body=_seenBody=place.Planet;_region[Planet]=_seenArea=place.Region;
        if(_world.ResolvePort(place) is {} p && place.System==0)_focus=p.CivId;
        _surface=mode is OrbitLens.Free or OrbitLens.Ground;
        _firstLanding=_openingSky=false;
        _transit=_fading=0;
        if(prior!=mode || refocus)
        {
            _trackSpin=Vector2.Zero;_shipZoom=1;
            _zoomSky=_targetSky=1;
        }
        if(Landed)
        {
            bool source=place==HomePort;
            float scale=mode==OrbitLens.Free?1.37f:source?2.30f:
                TrackedShip is {Stage:FlightStage.Unloading,Kind:not FlightKind.Founding}?3.28f:
                TrackedShip is {Stage:FlightStage.Camp or FlightStage.Unloading,Kind:FlightKind.Founding}?2.87f:1.89f;
            _scaleLand=_targetLand=scale;
            _look=_where=ClampLook(VistaLand.Site(place.Region)+new Vector2(172/scale,-8));
        }
        UpdateAmbience();
    }
    private void TrackVessel(bool force=false)
    {
        if(!_followFlight || !_world.HasPassage)return;
        if(_world.IsDistant && TrackedShip==null)
        {
            if(_world.Fleet.FirstOrDefault(f=>f.To.System==_route) is not {} chosen)return;
            _shipId=chosen.Id;_journalPage=0;
        }
        if(TrackedShip is not {} ship)return;
        if(!force && _lastLeg==ship.Stage && _lastTrack<=_world.Seconds)return;
        _lastLeg=ship.Stage;_lastTrack=_world.Seconds;
        bool left=ship.Departed>0 && ship.Stage!=FlightStage.Ascent;
        bool touched=ship.Touched>0;
        var address=touched || ship.Stage is FlightStage.Approach or FlightStage.Descent?ship.To:ship.From;
        var mode=left && !touched?OrbitLens.Flight:OrbitLens.Ground;
        SetVoyageView(mode,address,force || ship.Stage==FlightStage.Received);
        if(touched && ship.Stage==FlightStage.Received && _journalPage==0)_journalPage=2;
    }
    private void VisitFarResident(int id)
    {
        if(!VisitingStar || _towns.Inspect(id) is not {} person)return;
        _farResident=id;_followFlight=false;
        _targetLand=Math.Max(2.57f,_targetLand);
        _where=ClampLook(person.Position+new Vector2(_lens==Lens.Journal?168/_targetLand:0,0));
    }
    private void KeepPadInFrame()
    {
        if(VisitingStar && _farResident>=0)
        {
            if(_towns.Inspect(_farResident)!=null)VisitFarResident(_farResident);
            else _farResident=-1;
        }
        if(!Tracking || !Landed || !_followFlight || TrackedShip is not {} f)return;
        if(_towns.ArrivalPoint(f) is {} receiving)
        {
            _where=ClampLook(receiving.Vehicle+new Vector2((_lens==Lens.Journal?173:0)/_scaleLand,-8));
            return;
        }
        if(f.Stage is not (FlightStage.Building or FlightStage.Window or FlightStage.Ascent))return;
        var pad=_towns.LaunchPoint(f);
        var off=_lens==Lens.Journal?173:0;
        _look=_where=ClampLook(pad+new Vector2(off/_scaleLand,-20));
    }
    private void ShowOrbitCamera()
    {
        var centre=new Vector2((Size.X-(_lens==Lens.Journal?369:0))*.5f,Size.Y*.502f+8);
        if(_voyageLens==OrbitLens.Flight && TrackedShip is {} ship)
            _sky.ShowTransfer(_world,ship,centre,_trackSpin,_shipZoom,_orbitTime,ReduceFlash);
        else if(_voyageLens==OrbitLens.Night)
            _sky.ShowLights(_world.Sector(_voyagePlace.System),_voyagePlace,centre,_trackSpin,_shipZoom,_orbitTime);
        else if(_voyageLens==OrbitLens.Signals)
            _sky.ShowSignals(_world,centre,_trackSpin,_shipZoom,_orbitTime);
    }
    private void Disengage(bool ground=false)
    {
        _followFlight=false;
        if(!Tracking)return;
        if(ground || VisitingStar || !Landed)
            SetVoyageView(OrbitLens.Free,HomePort,true);
        else _voyageLens=OrbitLens.Free;
        _shipZoom=1;_trackSpin=Vector2.Zero;
    }
    private void SelectRoute(int star)
    {
        _route=Math.Clamp(star,1,_world.SystemCount-1);
        _shipId=_world.Fleet.FirstOrDefault(s=>s.To.System==_route)?.Id??0;
        _journalPage=3;_journalScroll=0;_journalTopic=7;_lens=Lens.Journal;
        _followFlight=_shipId==0;
        SetVoyageView(OrbitLens.Signals,HomePort);
    }
    private void FlightAction(string key)
    {
        if(!_world.HasPassage || WaitingForChoice)return;
        if(key=="panel")
        {
            if(_lens==Lens.Journal)_lens=Lens.None;
            else ShowJournal(7);
            return;
        }
        if(key=="free"){Disengage();_lens=Lens.None;return;}
        if(key=="watch" && VisitingStar)
        {
            if(_farResident>=0)_farResident=-1;
            else VisitFarResident(_towns.PickResident(_voyagePlace.Region));
            return;
        }
        if(key=="resume")
        {
            PrepareVoyage(_shipId);return;
        }
        if(key=="dock" && _world.Colony is {} colony)
        {
            _shipId=colony.FirstShip;_voyagePlace=colony.Port;
            FlightAction("harbour");return;
        }
        if(key=="stop")
        {
            _followFlight=false;
            if(_voyageLens==OrbitLens.Flight)SetVoyageView(OrbitLens.Ground,HomePort,true);
            return;
        }
        if(key=="reset"){_shipZoom=1;_trackSpin=Vector2.Zero;return;}
        if(key=="slow"){_slowDocking=!_slowDocking;return;}
        if(key=="ship" && _world.Fleet.Count>0)
        {
            _shipId=_shipId%_world.Fleet.Count+1;
            _journalPage=0;FollowVessel(TrackedShip!);
            return;
        }
        if(key=="track" && (TrackedShip??_world.Mission(1)) is {} captain)
        {
            FollowVessel(captain);
            return;
        }
        if(key=="mail" && _world.IsDistant){SelectRoute(_route);return;}
        if(key.StartsWith("star") && _world.IsDistant)
        {
            int dest=key[4]-'0';
            if(dest==0){FlightAction("home");return;}
            SelectRoute(dest);
            return;
        }
        if(key=="probe"){_journalTopic=7;_lens=Lens.Journal;_journalPage=1;return;}
        if(key is "home" or "coast" or "lights" or "visit" or "harbour")
        {
            _followFlight=false;
            var place=key=="home"?HomePort:key=="harbour"?_voyagePlace:OtherPort;
            SetVoyageView(key=="lights"?OrbitLens.Night:OrbitLens.Ground,place,true);
            if(key=="visit"){Disengage();_lens=Lens.None;return;}
            _journalTopic=7;_lens=Lens.Journal;_journalPage=key=="home"?0:2;
            return;
        }
        if(key is not ("supply" or "receiver"))return;
        var line=key=="supply"?PortControl.Freight:PortControl.Receiver;
        bool turnOn=key=="supply"?!_world.Resupply:!_world.Receiving;
        if(_world.PreviewPort(line,turnOn) is {} change && _world.CanConfirm(change) &&
            SnapshotBefore(change) && _world.Confirm(change))
        {
            _world.Paused=true;
            Tell(_world.Events[^1].Text);
            RefreshScene();
        }
    }

    // Split at the next phase, spending only the real time up to it. A large
    // frame cannot skip a 25-minute ascent or carry a day-rate into descent.
    // Same World.Advance and integer event schedule at 60 and at 240 Hz.
    private void AdvanceFlight(double dt,int pace)
    {
        double left=dt*pace;
        long start=_world.Seconds;
        while(left>1e-12 && !_world.Paused)
        {
            var f=TrackedShip;
            double rate=World.YearSeconds/18d;
            if(f is {Active:true} && f.Due>f.Since)
            {
                double watch=f.Stage switch
                {
                    FlightStage.Ascent=>5,FlightStage.Orbit=>6,FlightStage.Docked=>4,
                    FlightStage.Approach=>4,FlightStage.Descent=>5,FlightStage.Camp=>5,
                    FlightStage.Building=>4,FlightStage.Window=>2.4,_=>0
                };
                if(watch>0)rate=Math.Min(rate,(f.Due-f.Since)/watch);
            }
            long end=f?.Active==true?f.Due:_world.NextFlightEvent;
            double remaining=(end-_world.Seconds-_fraction)/rate;
            if(remaining>0 && remaining<=left+1e-11)
            {
                long step=SafeDuration(end-_world.Seconds);
                if(step<=0)break;
                _world.Advance(step);_fraction=0;
                left=Math.Max(0,left-remaining);
                TrackVessel();
            }
            else
            {
                _world.Advance(SafeDuration(AccumulateSeconds(ref _fraction,left,rate,1)));
                break;
            }
        }
        _simTime+=(float)((_world.Seconds-start)*(18.0/World.YearSeconds));
    }
}
