using Cosmos.Core;
using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;
using IP=IceKit.Part;
using IV=IceKit.View;

public partial class Main
{
    private enum IcePage { Flight, Atlas, Mail, Mission, Routes }
    private World? _iceWorld;
    private Parked? _icePark;
    private World[]? _iceTracks;
    private Task<World[]>? _icePreparing;
    private readonly SaveSlot?[] _iceSlots=new SaveSlot?[5];
    private bool _iceTown,_iceAuto=true;
    private int _iceReader,_iceReport,_iceSpeed;
    private IP _iceFocus;
    private IV _iceView;
    private IcePage _icePage;
    private Vector2 _iceTurn;
    private float _iceZoom=1;
    private IceKit? _iceKit;
    private SubViewport? _iceViewport;
    private TextureRect? _icePanel;
    private IceMission Mission=>_world.Ice!;
    private int IceSide=>_iceTracks==null?-1:Array.IndexOf(_iceTracks,_world);
    private bool IceExample=>_icePark!=null&&IceSide>=0;
    private bool IceOpen=>_iceWorld==_world&&_world.Ice!=null;
    private bool CanSeeIce=>_world.Ice!=null&&!Tracking&&!_choosingStart&&!WaitingForChoice&&!SurveyOpen&&!WeatherOpen;
    private double IceRate=>World.DaySeconds*(Mission.Phase is IcePhase.Descent or IcePhase.Sampling or IcePhase.Deploy or IcePhase.Release?.32:
        Mission.Phase is IcePhase.Outbound or IcePhase.Returning or IcePhase.ReturnWindow?3:1);

    private static World[] IceHistories()
    {
        var origin=World.IceStory();
        var tracks=Enumerable.Range(0,5).Select(i=>i==0?origin:Timeline.Copy(origin)).ToArray();
        tracks[1].SetIce(IceControl.Relay,0);
        tracks[2].SetIce(IceControl.Landing,1);
        tracks[3].SetIce(IceControl.Mission,(int)IceKind.Sample);
        tracks[4].SetIce(IceControl.Mission,(int)IceKind.Crew);
        return tracks;
    }
    private void ReadyIce()
    {
        if(_icePreparing is not {IsCompleted:true} task)return;
        _icePreparing=null;
        if(!task.IsCompletedSuccessfully)
        {
            Tell("探索准备失败 · "+task.Exception?.GetBaseException().Message);
            if(!IceExample)_icePark=null;
            return;
        }
        if(_icePark?.World!=_world && !IceExample)return;
        _iceTracks=task.Result;Array.Clear(_iceSlots);SwitchIce(0,true);
    }
    private void SwitchIce(int which,bool start=false)
    {
        if(_iceTracks==null||(!start&&!IceExample))return;
        var past=IceSide;
        if(!start)
        {
            _world.Paused=true;
            _iceSlots[past]=_activeSlot;
            if(which==past){_icePage=IcePage.Flight;return;}
        }
        var w=_iceTracks[which];
        if(!start&&past<2&&which<2&&w.Seconds<_world.Seconds)w.RunTo(_world.Seconds);
        w.Paused=true;
        SetChapterWorld(w,new("远汐的两处冰原",1,w.Settings),_iceSlots[which],null);
        _body=2;_surface=false;SyncVista();
        OpenIce();
    }
    private void OpenIce()
    {
        if(_world.Ice==null)return;
        if(SurveyOpen)CloseSurvey();
        if(!IceOpen)_iceSpeed=_lensSpeed;
        _iceWorld=_world;_world.Paused=true;_hideHud=false;_lens=Lens.None;
        _lensSpeed=0;_bulletinLife=0;_iceReader=0;_iceReport=0;_icePage=IcePage.Flight;
        _iceTown=false;_iceAuto=true;
        FollowIce(true);RefreshScene();
    }
    private void RestoreIce(string name)
    {
        var parts=name.Split(' ');
        OpenIce();
        if(parts.Length<5||!int.TryParse(parts[1],out int v)||!int.TryParse(parts[2],out int p)||
           !int.TryParse(parts[3],out int r)||!Enum.IsDefined((IP)p)||!Enum.IsDefined((IV)v))return;
        _iceReader=Math.Clamp(r,0,2);
        IceCamera((IV)v,(IP)p,parts[4]=="1");
        RefreshScene();
    }
    private void LeaveIce(bool home,bool system=false)
    {
        _iceWorld=null;_world.Paused=true;_lensSpeed=_iceSpeed;_lens=Lens.None;
        _hideHud=_iceTown=false;
        if(home&&IceExample)
        {
            var park=_icePark!;_icePark=null;_iceTracks=null;RestoreParked(park);return;
        }
        if(system){FocusPlanet(2,false);_zoomSky=0;}
        RefreshScene();
    }
    private void HomeIceReport()
    {
        var origin=Mission.Source;
        LeaveIce(false);
        _body=origin.Planet;_surface=true;_region[_body]=origin.Region;
        _pickedPerson=_follow=-1;_newHere=false;
        SyncVista();_iceTown=true;
        _newHere=false;_scaleLand=_targetLand=2.35f;
        _look=_where=ClampLook(SourcePoint(origin,false)-new Vector2(70,0));
        _bulletinLife=0;RefreshScene();
    }
    private void IceCamera(IV view,IP focus,bool follow=false)
    {
        _iceView=view;_iceFocus=focus;_iceAuto=follow;_iceTurn=Vector2.Zero;_iceZoom=1;
    }
    private void FollowIce(bool reset=false)
    {
        var m=Mission;
        (IV v,IP p)=m.Phase switch
        {
            IcePhase.Capture or IcePhase.Mapping=>(IV.Orbit,m.Separated?IP.Probe:IP.Mother),
            IcePhase.Release or IcePhase.Descent=>(IV.Close,IP.Lander),
            IcePhase.Landed or IcePhase.Deploy or IcePhase.Wreck=>(IV.Ground,IP.Lander),
            IcePhase.Traverse or IcePhase.Sampling or IcePhase.Retrace or IcePhase.Unload or IcePhase.Stranded=>(IV.Ground,IP.Rover),
            IcePhase.Ascent or IcePhase.Dock=>(IV.Close,IP.Capsule),
            _=>(IV.Close,IP.Mother)
        };
        if(reset||v!=_iceView||p!=_iceFocus)IceCamera(v,p,true);
    }
    private void PresentIce()
    {
        if(_iceViewport==null)
        {
            _iceViewport=new SubViewport{OwnWorld3D=true,Size=GetWindow().Size,Msaa3D=Viewport.Msaa.Msaa2X};
            _stage!.AddChild(_iceViewport);
            _iceKit=new IceKit(_iceViewport);
            _icePanel=new TextureRect{Texture=_iceViewport.GetTexture(),ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode=TextureRect.StretchModeEnum.Scale,MouseFilter=MouseFilterEnum.Ignore};
            _stage.AddChild(_icePanel);_stage.MoveChild(_icePanel,_hud.GetIndex());
        }
        _sky.Visible=_land.Visible=_towns.Visible=false;
        _icePanel!.Visible=true;_icePanel.Size=Size;
        Vector2I sz=GetWindow().Size;
        if(sz.X>0&&sz.Y>0&&_iceViewport.Size!=sz)_iceViewport.Size=sz;
        _iceViewport.RenderTargetUpdateMode=SubViewport.UpdateMode.Always;
        if(_iceAuto)FollowIce();
        _iceKit!.Sync(Mission,_world.Seconds,_iceView,_iceFocus,_iceTurn.X,_iceTurn.Y,_iceZoom,
            !_hideHud&&_iceView==IV.Orbit,_hideHud?Vector2.Zero:new Vector2(sz.X*.062f,-sz.Y*.012f));
        _hud.QueueRedraw();
    }
    private void PickIce(Vector2 pointer)
    {
        var hit=_iceKit!.Pick(pointer*(Vector2)_iceViewport!.Size/Size);
        if(hit is IP.None or IP.Planet)return;
        SelectIce(hit);
    }
    private void SelectIce(IP part)
    {
        var view=part is IP.Rover or IP.Site || part==IP.Lander && (Mission.Landed>0||Mission.Phase==IcePhase.Wreck)
            ?IV.Ground:IV.Close;
        IceCamera(view,part);_icePage=IcePage.Flight;
        RefreshScene();
    }
    private void IceBack()
    {
        if(_hideHud)_hideHud=false;
        else if(_icePage!=IcePage.Flight)_icePage=IcePage.Flight;
        else LeaveIce(true);
    }
    private static bool IceStep(World w,bool signal)
    {
        var m=w.Ice!;
        if(m.Finished&&!m.Reports.Any(r=>r.Adopted==0&&r.Failure.Length==0))return false;
        var phase=m.Phase;int choices=m.Decisions.Count,scans=m.Scans.Count;
        int known=m.Reports.Count(r=>r.Decoded>0);
        long end=w.Seconds+180*World.DaySeconds;
        for(int i=0;i<1000;i++)
        {
            var next=w.NextIceEvent;
            if(next<=w.Seconds||next>end||next==long.MaxValue)return i>0;
            w.RunTo(next);
            if(signal||m.Phase!=phase||m.Scans.Count!=scans||choices!=m.Decisions.Count||known!=m.Reports.Count(r=>r.Decoded>0))return true;
        }
        return true;
    }
    private void IceAction(string cmd)
    {
        if(cmd=="start"&&_choosingStart&&_icePreparing==null)
        {
            _icePark=Park();_icePreparing=Task.Run(IceHistories);return;
        }
        if(_world.Ice==null)return;
        if(cmd=="exit"){LeaveIce(true);return;}
        if(cmd=="open"){OpenIce();return;}
        if(cmd=="townoff"){_iceTown=false;return;}
        if(!IceOpen)return;
        if(cmd.StartsWith("go")&&int.TryParse(cmd[2..],out int side)){SwitchIce(side);return;}
        if(cmd.StartsWith("part")&&int.TryParse(cmd[4..],out int id)){SelectIce((IP)id);return;}
        switch(cmd)
        {
            case "system":LeaveIce(false,true);return;
            case "home":HomeIceReport();return;
            case "follow":_iceAuto=true;FollowIce(true);_icePage=IcePage.Flight;break;
            case "orbit":IceCamera(IV.Orbit,IP.Mother);_icePage=IcePage.Flight;break;
            case "ground":IceCamera(IV.Ground,Mission.Deployed?IP.Rover:IP.Site);_icePage=IcePage.Flight;break;
            case "flight":_icePage=IcePage.Flight;break;
            case "atlas":_icePage=IcePage.Atlas;break;
            case "mail":_icePage=IcePage.Mail;_iceReport=0;break;
            case "mission":_icePage=IcePage.Mission;break;
            case "routes":_icePage=IcePage.Routes;_world.Paused=true;break;
            case "restart":if(IceExample&&_icePreparing==null)_icePreparing=Task.Run(IceHistories);break;
            case "reader0":case "reader1":case "reader2":_iceReader=cmd[^1]-'0';_iceReport=0;break;
            case "prior":_iceReport++;break;
            case "later":_iceReport=Math.Max(0,_iceReport-1);break;
            case "step":case "next":
                _world.Paused=true;
                if(!IceStep(_world,cmd=="step"))_icePage=IcePage.Atlas;
                _lastYear=_world.Reports.Count;_lastEvents=_world.Events.Count;_fraction=0;break;
            case "relay":IceOrder(IceControl.Relay,Mission.Relay?0:1);break;
            case "share":IceOrder(IceControl.Share,Mission.Shared?0:1);break;
            case "power":IceOrder(IceControl.Power,Mission.Powered?0:1);break;
            case "rover":IceOrder(IceControl.Rover,(Mission.RoverPolicy+1)%4);break;
            case "kind":IceOrder(IceControl.Mission,((int)Mission.Kind+1)%5);break;
            case "fuel":IceOrder(IceControl.Fuel,Mission.Fuel>5?4:12);break;
            case "window":IceOrder(IceControl.Window,Mission.Window==0?10:0);break;
            case "risk":IceOrder(IceControl.Risk,Mission.Risk>70?12:98);break;
            case "life":IceOrder(IceControl.Life,Mission.Life<100?240:10);break;
        }
        RefreshScene();
    }
    private void IceOrder(IceControl control,int value)
    {
        _world.Paused=true;
        if(_world.CanSetIce(control,value))_world.SetIce(control,value);
    }
    private bool IceKey(InputEventKey k)
    {
        if(_icePreparing!=null)
        {
            if(k.Keycode==Key.Escape){_icePreparing=null;if(!IceExample)_icePark=null;}
            return true;
        }
        if(_lens!=Lens.None)return false;
        if(!IceOpen)
        {
            if(k.Keycode!=Key.P||!CanSeeIce)return false;
            OpenIce();return true;
        }
        switch(k.Keycode)
        {
            case Key.H:_hideHud=!_hideHud;return true;
            case Key.Escape:case Key.P:IceBack();return true;
            case Key.J:IceAction("next");return true;
            case Key.F:case Key.Home:IceAction("follow");return true;
            case Key.Tab:IceAction(_icePage==IcePage.Flight?"atlas":"flight");return true;
            case Key.Space:case Key.Key1:case Key.Key2:case Key.Key3:case Key.F1:case Key.F2:return false;
            case Key.S when k.CtrlPressed:return false;
            default:return true;
        }
    }
}
