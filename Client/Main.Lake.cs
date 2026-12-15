using Cosmos.Core;
using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;
using LP=LakeKit.Part;
using LV=LakeKit.View;

public partial class Main
{
    private enum LakePage { Basin, Orbit, Cargo, People, Council, History }
    private LakeKit? _lakeKit;
    private TextureRect? _lakePanel;
    private SubViewport? _lakeViewport;
    private Parked? _lakePark;
    private World? _lakeWorld;
    private Task<World[]>? _lakePreparing;
    private World[]? _lakeTracks;
    private readonly SaveSlot?[] _lakeSlots=new SaveSlot?[3];
    private readonly bool[] _lakeChanged=new bool[3];
    private LakePage _lakePage;
    private LV _lakeView;
    private LP _lakeFocus;
    private int _lakeIndex,_lakeHistory,_lakeSpeed;
    private Vector2 _lakeTurn;
    private float _lakeZoom=1;
    private bool _lakeFollow,_lakeGuides,_lakeDetails;
    private bool LakeOpen=>_lakeWorld==_world&&_world.Lake!=null;
    private int LakeSide=>_lakeTracks==null?-1:Array.IndexOf(_lakeTracks,_world);
    private bool LakeExample=>_lakePark!=null&&LakeSide>=0;
    private bool CanSeeLake=>_world.Lake!=null&&!Tracking&&!_choosingStart&&!WaitingForChoice&&!SurveyOpen&&!IceOpen&&!WeatherOpen&&!ForgeOpen&&!HavenOpen;
    private LakeProgram Basin=>_world.Lake!;
    private static readonly string[] LakeLines=["自然","持续工程","十年停机"];
    private string LakeLineName=>LakeExample?LakeLines[LakeSide]+(_lakeChanged[LakeSide]?" · 已干预":""):Basin.Sunset?"十年停机":Basin.Policy switch{0=>"自然",1=>"工程",2=>"保护",_=>"自主"};
    private static World[] LakeHistories()
    {
        // Only the initial condition is shared. Each subsequent command and
        // annual result belongs to one timeline, including the sunset order.
        var warm=World.LakeStory();
        var plain=Timeline.Copy(warm);
        var stop=Timeline.Copy(warm);
        plain.SetLake(LakeControl.Policy,0);
        warm.SetLake(LakeControl.Policy,1);
        stop.SetLake(LakeControl.Policy,1);
        stop.SetLake(LakeControl.Sunset,1);
        return [plain,warm,stop];
    }
    private void ReadyLake()
    {
        if(_lakePreparing is not {IsCompleted:true} task)return;
        _lakePreparing=null;
        if(!task.IsCompletedSuccessfully)
        {
            _lakePark=null;
            Tell("暂时无法定位冰原 · "+task.Exception?.GetBaseException().Message);
            return;
        }
        if(_lakePark?.World!=_world)return;
        _lakeTracks=task.Result;
        Array.Clear(_lakeSlots);Array.Clear(_lakeChanged);
        SwitchLake(1,true);
    }
    private void SwitchLake(int side,bool start=false)
    {
        if(_lakeTracks==null||side<0||side>2||(!start&&(!LakeExample||side==LakeSide)))return;
        var next=_lakeTracks[side];
        if(!start)
        {
            _lakeSlots[LakeSide]=_activeSlot;
            _world.Paused=true;
            if(next.Seconds<_world.Seconds)next.RunTo(_world.Seconds);
        }
        next.Paused=true;
        SetChapterWorld(next,new("冰原上出现的第一片湖",3,next.Settings),_lakeSlots[side],null);
        _body=3;_surface=false;
        SyncVista();
        OpenLake(start);
        if(!start)
        {
            // A missing module is meaningful. Never substitute the component at
            // a different address for a component that was never installed.
            if(!_lakeKit!.Has(_lakeFocus,_lakeIndex))
                LakeCamera(_lakeView is LV.Orbit or LV.Close?LV.Orbit:LV.Shore,LP.Lake);
            RefreshScene();
        }
    }
    private void OpenLake(bool reset=true)
    {
        if(_world.Lake==null)return;
        if(reset)_lakeSpeed=_lensSpeed;
        _lakeWorld=_world;_world.Paused=true;_lens=Lens.None;_hideHud=false;
        _lensSpeed=0;_fraction=0;_bulletinLife=0;_lakeHistory=0;
        if(reset)
        {
            _lakePage=LakePage.Basin;_lakeGuides=_lakeDetails=false;
            LakeCamera(LV.Shore,LP.Lake);
        }
        _lakeFollow=false;
        RefreshScene();
    }
    private void LeaveLake(bool returnHome)
    {
        _lakeWorld=null;_world.Paused=true;_lensSpeed=_lakeSpeed;
        _lens=Lens.None;_hideHud=false;
        if(returnHome&&LakeExample)
        {
            var park=_lakePark!;
            _lakeTracks=null;_lakePark=null;Array.Clear(_lakeSlots);
            RestoreParked(park);return;
        }
        FocusPlanet(3,false);
        if(!returnHome)_zoomSky=_targetSky=0;
        RefreshScene();
    }
    private void LakeCamera(LV view,LP part,int i=0)
    {
        _lakeFocus=part;_lakeIndex=i;_lakeView=view;
        _lakeTurn=Vector2.Zero;_lakeZoom=1;_lakeFollow=false;
    }
    private static LP EquipmentPart(LakePart p)=>p switch{
        LakePart.Coil=>LP.Coil,LakePart.Shade=>LP.Shade,LakePart.Belt=>LP.Belt,_=>LP.Mirror};
    private void LakeAutoTarget()
    {
        var a=Basin;
        LP p;int index=0;
        if(a.Building!=null){p=EquipmentPart(a.Building.Kind);index=a.Building.Index;}
        else if(a.Flight is {Loaded:true})p=LP.Freighter;
        else if(a.Region.NewPort)p=LP.NewPort;
        else if(a.Region.Lake)p=LP.Lake;
        else if(a.Mirrors>0)p=LP.Mirror;
        else p=LP.OldPort;
        if(_lakeFocus!=p||_lakeIndex!=index||_lakeView!=LV.Close)LakeCamera(LV.Close,p,index);
        _lakeFollow=true;
    }
    private void PresentLake()
    {
        if(_lakeViewport==null)
        {
            _lakeViewport=new SubViewport{OwnWorld3D=true,Size=GetWindow().Size,Msaa3D=Viewport.Msaa.Msaa2X};
            _stage!.AddChild(_lakeViewport);_lakeKit=new LakeKit(_lakeViewport);
            _lakePanel=new TextureRect{Texture=_lakeViewport.GetTexture(),ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode=TextureRect.StretchModeEnum.Scale,MouseFilter=MouseFilterEnum.Ignore};
            _stage.AddChild(_lakePanel);_stage.MoveChild(_lakePanel,_hud.GetIndex());
        }
        _sky.Visible=_land.Visible=_towns.Visible=false;
        _lakePanel!.Visible=true;_lakePanel.Size=Size;
        var size=GetWindow().Size;
        if(size.X>0&&size.Y>0&&_lakeViewport.Size!=size)_lakeViewport.Size=size;
        _lakeViewport.RenderTargetUpdateMode=SubViewport.UpdateMode.Always;
        if(_lakeFollow)LakeAutoTarget();
        else if(_lakeFocus==LP.Freighter&&Basin.Vessel==0)LakeCamera(LV.Orbit,LP.Lake);
        var pan=_hideHud?Vector2.Zero:new Vector2(size.X*.097f,-size.Y*.012f);
        _lakeKit!.Guides=_lakeGuides&&!_hideHud;
        _lakeKit.Sync(_world,_lakeView,_lakeFocus,_lakeTurn.X,_lakeTurn.Y,_lakeZoom,pan,_lakeIndex);
        _hud.QueueRedraw();
    }
    private void PickLake(Vector2 point)
    {
        var hit=_lakeKit!.Pick(point*(Vector2)_lakeViewport!.Size/Size);
        if(hit==LP.None)return;
        InspectLake(hit,_lakeKit.LastIndex);
    }
    private void InspectLake(LP part,int index=0)
    {
        _lakePage=part switch{
            LP.Mirror or LP.Shade or LP.Coil or LP.Belt=>LakePage.Orbit,
            LP.Ice or LP.Freighter=>LakePage.Cargo,
            LP.Town or LP.OldPort or LP.NewPort or LP.Farm=>LakePage.People,
            _=>LakePage.Basin};
        _lakeDetails=false;
        LakeCamera(part==LP.Lake?LV.Shore:LV.Close,part,index);
        RefreshScene();
    }
    private string LakeSaveTitle()=>$"湖岸 {(int)_lakeView} {(int)_lakeFocus} {_lakeIndex} {(int)_lakePage} {Mathf.RoundToInt(_lakeTurn.X*1000)} {Mathf.RoundToInt(_lakeTurn.Y*1000)} {Mathf.RoundToInt(_lakeZoom*1000)}";
    private void RestoreLake(string? focus)
    {
        if(_world.Lake==null||focus==null)return;
        var words=focus.Split(' ');
        if(words.Length!=8||words[0]!="湖岸")return;
        Span<int> args=stackalloc int[7];
        for(int i=0;i<7;i++)if(!int.TryParse(words[i+1],out args[i]))return;
        if(!Enum.IsDefined((LV)args[0])||!Enum.IsDefined((LP)args[1])||!Enum.IsDefined((LakePage)args[3]))return;
        OpenLake();
        _lakePage=(LakePage)args[3];
        var p=(LP)args[1];
        if(p==LP.Lake||_lakeKit!.Has(p,args[2]))
        {
            LakeCamera((LV)args[0],p,args[2]);
            _lakeTurn=new Vector2(args[4],args[5])*.001f;
            _lakeZoom=args[6]*.001f;
        }
        RefreshScene();
    }
}
