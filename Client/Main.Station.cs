using Cosmos.Core;
using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

public partial class Main
{
    private const string DockKey=SkyContact.Dock;
    private Task<World[]>? _buildingStation;
    private World[]? _harbourBranches;
    private readonly SaveSlot?[] _dockSaves=new SaveSlot?[4];
    private Parked? _stationHome;
    private bool _stationBook;
    private int _stationSelection=6,_stationStyle,_stationModel,_stationPage;
    private bool _inspectStation;
    private StationTrip? _groundOrder;
    private bool _groundCrew;
    private bool AtStation=>SurveyOpen && _contactKey==DockKey && !_wideSurvey && _world.Outpost!=null;
    private int HarbourSide=>_harbourBranches==null?-1:Array.IndexOf(_harbourBranches,_world);
    private bool IsStationStory=>_stationHome!=null && HarbourSide>=0;
    private OrbitalStation Port=>_world.Outpost!;
    private static string TownTitle(World w,PortAddress p)=>w.Regions(p.Planet)[p.Region].Name;
    private StationWorker? StationPerson=>Port.Crew.FirstOrDefault(p=>StationKit.WorkerId(p.PersonId)==_stationSelection);
    private StationTrip? SelectedDockTrip=>_stationSelection>=1000?
        Port.Trips.FirstOrDefault(f=>StationKit.ShipId(f.Id)==_stationSelection):
        _stationSelection<0?Port.Trips.LastOrDefault(f=>f.Id==StationPerson?.TripId):null;
    private StationModule SelectedModule=>Port.Part(SelectedDockTrip?.Part??StationPerson?.Part??
        (_stationSelection is >=0 and <7?(StationPart)_stationSelection:StationPart.Greenhouse));
    private StationTrip? PartFlight=>SelectedDockTrip??Port.Trips.FirstOrDefault(t=>t.Id==SelectedModule.TripId)
        ??Port.Trips.LastOrDefault(t=>t.Kind==StationCargo.Module && t.Part==SelectedModule.Part);

    private static World[] PrepareStationHistory()
    {
        var origin=World.StationStory();
        var normal=Timeline.Copy(origin);
        normal.Paused=true;
        var late=Timeline.Copy(origin);
        late.SetStationSupply(StationSupply.Delayed);
        var s=late.Outpost!;
        for(int i=0;i<1500;i++)
        {
            if(s.Part(StationPart.Dock).Active && s.Trips.Any(t=>t.Part==StationPart.Greenhouse && t.Missed>0 && t.Phase==StationPhase.Reserved))break;
            if(late.NextStationEvent<=late.Seconds || late.NextStationEvent==long.MaxValue || s.OpenedAt!=0 || s.Abandoned)
                throw new InvalidOperationException("这次未等到温室的补发窗口");
            late.RunTo(late.NextStationEvent);
        }
        normal.RunTo(late.Seconds);
        var stop=Timeline.Copy(late);
        stop.SetStationSupply(StationSupply.Stopped);
        origin.RunTo(origin.Outpost!.ProposedAt+4*World.DaySeconds);
        return [normal,late,stop,origin];
    }
    private void ReadyStation()
    {
        if(_buildingStation is not {IsCompleted:true} task)return;
        _buildingStation=null;
        if(!task.IsCompletedSuccessfully)
        {
            Tell("港口未开工 · "+task.Exception?.GetBaseException().Message);
            if(!IsStationStory)_stationHome=null;
            return;
        }
        if(_stationHome?.World!=_world && !IsStationStory)return;
        _harbourBranches=task.Result;
        Array.Clear(_dockSaves);
        SwapHarbour(1,true);
    }
    private void SwapHarbour(int index,bool start=false)
    {
        if(_harbourBranches==null || (!start && !IsStationStory))return;
        var next=_harbourBranches[index];
        if(next==_world){_world.Paused=true;return;}
        if(!start)
        {
            _dockSaves[HarbourSide]=_activeSlot;
            // The construction history has its own cursor. The comparison tracks share a date.
            if(index!=3 && HarbourSide!=3 && _world.Seconds>next.Seconds)next.RunTo(_world.Seconds);
            _world.Paused=true;
        }
        next.Paused=true;
        SetChapterWorld(next,new("少到的一节舱段",1,next.Settings),_dockSaves[index],null);
        _body=2;_surface=false;SyncVista();
        _zoomSky=_targetSky=1;
        EnterStation(index==3?0:6);
    }
    private void FrameHarbour()
    {
        _stationModel=0;
        _telescope=new(.58f,-.94f);_magnify=1.08f;
        _stationBook=false;
        _inspectStation=false;
    }
    private void EnterStation(int selection)
    {
        if(_world.Outpost==null)return;
        _groundOrder=null;_groundCrew=false;
        OpenSurvey(DockKey);
        _stationSelection=selection;
        _stationPage=selection<0?2:selection>=1000?1:0;
        _stationStyle=VistaSpace.BuildStyle(_world,Port);
        RefreshScene();
    }
    private void SelectHardware(int id,bool zoom=true)
    {
        if(_stationModel>0)return;
        if(id is >=7 and <1000)return;
        _stationBook=false;
        _stationSelection=id;
        _stationPage=id<0?2:id>=1000?1:0;
        _inspectStation=zoom;
        _magnify=1;
        if(zoom)
        {
            _telescope=id switch { 1=>new(-.93f,-.4f),4=>new(-.2f,.7f),5=>new(2.54f,-.38f),
                6=>new(1.98f,-.27f),_=>new(.58f,-.43f)};
        }
        RefreshScene();
    }
    private void UpdateStationFollow()
    {
        if(_stationModel!=0)return;
        if(_stationSelection>=1000 && SelectedDockTrip is {} t && t.Kind==StationCargo.Module &&
            (!t.Active || t.Delivered>0 && _world.Seconds-t.Delivered<=World.DaySeconds/2))
        {
            _stationSelection=(int)t.Part;
            _stationPage=0;_inspectStation=false;
        }
    }
    private void StepHarbour(bool landmark)
    {
        _world.Paused=true;
        int prior=Port.Level,turns=Port.Rotations;
        var s=Port;var socket=SelectedModule;
        var phase=socket.Stage;
        var trip=PartFlight;var before=trip?.Phase;
        bool conserved=s.Conserving;
        var who=StationPerson;
        var where=who?.Location;
        long end=_world.Seconds+120*World.DaySeconds;
        int events=_world.StationHistory.Count;
        for(int safety=0;safety<500;safety++)
        {
            long next=_world.NextStationEvent;
            if(next<=_world.Seconds || next>end || next==long.MaxValue)break;
            _world.RunTo(next);
            if(!landmark || s.Abandoned || s.Conserving!=conserved || prior!=s.Level || turns!=s.Rotations ||
                who!=null && who.Location!=where || socket.Stage!=phase || trip?.Phase!=before ||
                _world.StationHistory.Count>events+5)break;
        }
        _lastYear=_world.Reports.Count;_lastEvents=_world.Events.Count;
        _fraction=0;
        if(HarbourSide==3 && _world.StationHistory.LastOrDefault() is {} e && _stationPage==0)
            _stationSelection=(int)e.Part;
        RefreshScene();
    }
    private void VisitBuilder(bool crew)
    {
        var t=PartFlight;
        var who=crew?StationPerson??Port.Crew.FirstOrDefault():null;
        if(t==null && who==null)return;
        PortAddress address=who==null?t!.Source:who.Home==Port.Partner.Town?Port.Partner:Port.Source;
        _groundOrder=t;
        _groundCrew=crew;
        _surveyWorld=null;_world.Paused=true;_hideHud=false;
        _body=address.Planet;_surface=true;_region[_body]=address.Region;
        _follow=_pickedPerson=-1;_lens=Lens.None;
        SyncVista();
        _newHere=false;
        _scaleLand=_targetLand=3.1f;
        var point=SourcePoint(address,who!=null);
        _look=_where=ClampLook(point-new Vector2(89/_scaleLand,0));
        _bulletinLife=0;
        RefreshScene();
    }
    private Vector2 SourcePoint(PortAddress origin,bool home)
    {
        var town=_towns.FrontierPoint(origin.Town)??VistaLand.Site(origin.Region);
        if(home)return town;
        var office=origin.Town==Port.Source.Town?Port.Owner:Port.Ally;
        return _towns.FieldAt(office,origin.Region,4)?.Center??town;
    }
    private bool CanIsolate(StationModule m)=>m.OnlineAt>0 && m.Part!=StationPart.Core &&
        !(m.Part==StationPart.Habitat && (Port.OnDuty+Port.InTransit>0 || Port.Trips.Any(t=>t.Active && t.Kind==StationCargo.Crew)));
    private void StationAction(string cmd)
    {
        if(cmd=="start")
        {
            if(!_choosingStart || _buildingStation!=null || _world.Seconds!=0)return;
            _stationHome=Park();
            _buildingStation=Task.Run(PrepareStationHistory);return;
        }
        if(_world.Outpost==null)return;
        if(cmd=="home" && IsStationStory)
        {
            var p=_stationHome!;_stationHome=null;_harbourBranches=null;
            _surveyWorld=null;_groundOrder=null;_groundCrew=false;_hideHud=false;
            RestoreParked(p);return;
        }
        if(cmd=="return"){int keep=_stationSelection;EnterStation(keep);SelectHardware(keep);return;}
        if(cmd=="open"){EnterStation(6);return;}
        if(cmd=="dismiss"){_groundOrder=null;_groundCrew=false;return;}
        if(!AtStation)return;
        if(cmd.StartsWith("part") && int.TryParse(cmd[4..],out int id)){SelectHardware(id);return;}
        if(cmd.StartsWith("branch")){SwapHarbour(cmd[6]-'0');return;}
        if(cmd.StartsWith("tab")){_stationBook=false;_stationPage=cmd[3]-'0';return;}
        switch(cmd)
        {
            case "all":_stationModel=0;SurveyAction("wide");return;
            case "system":_stationModel=0;CloseSurvey(true);return;
            case "back":_stationModel=0;CloseSurvey();return;
            case "frame":FrameHarbour();break;
            case "focus":SelectHardware(_stationSelection);return;
            case "jump":StepHarbour(true);return;
            case "book":_stationBook=!_stationBook;break;
            case "replay":
                if(IsStationStory && _buildingStation==null){_world.Paused=true;_buildingStation=Task.Run(PrepareStationHistory);}
                return;
            case "step":StepHarbour(false);return;
            case "factory":VisitBuilder(false);return;
            case "family":VisitBuilder(true);return;
            case "ship":if(PartFlight is {} f)SelectHardware(StationKit.ShipId(f.Id));return;
            case "isolate":
                _world.Paused=true;
                if(CanIsolate(SelectedModule))_world.SetStationModule(SelectedModule.Part,SelectedModule.Disconnected);break;
            case "supply":
                _world.Paused=true;
                _world.SetStationSupply(Port.Supply==StationSupply.Stopped?StationSupply.Normal:StationSupply.Stopped);break;
            case "design":FrameHarbour();_world.Paused=true;_stationModel=Math.Max(1,Port.Level);break;
            case "style":_stationStyle=(_stationStyle+1)%6;break;
            case "level":_stationModel=_stationModel%6+1;break;
        }
        RefreshScene();
    }
    private bool StationKey(InputEventKey k)
    {
        if(_buildingStation!=null)
        {
            if(k.Keycode==Key.Escape){_buildingStation=null;if(!IsStationStory)_stationHome=null;}
            return true;
        }
        if(_lens!=Lens.None)return false;
        if(!AtStation)
        {
            if(k.Keycode!=Key.U || _world.Outpost==null || WeatherOpen || !CanSurvey)return false;
            EnterStation(_stationSelection);return true;
        }
        if(k.Keycode==Key.H){_hideHud=!_hideHud;return true;}
        if(_stationModel>0)
        {
            if(k.Keycode==Key.Escape)StationAction("frame");
            return true;
        }
        switch(k.Keycode)
        {
            case Key.U:case Key.Escape:if(_hideHud)_hideHud=false;else StationAction("back");return true;
            case Key.J:StationAction("jump");return true;
            case Key.F:StationAction("focus");return true;
            case Key.Home:StationAction("frame");return true;
            default:return false;
        }
    }
}
