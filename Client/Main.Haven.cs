using Cosmos.Core;
using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HP=HavenKit.Part;
using HV=HavenKit.View;

public partial class Main
{
    private enum HavenPage { Family, Ticket, Port, Council, Supplies, Structure, Chronicle, Dispatch, Preference }
    private World? _havenWorld;
    private Parked? _havenPark;
    private World[]? _havenTracks;
    private Task<World[]>? _havenPreparing;
    private readonly SaveSlot?[] _havenSlots=new SaveSlot?[2];
    private HavenKit? _havenKit;
    private SubViewport? _havenViewport;
    private TextureRect? _havenPanel;
    private HavenPage _havenPage;
    private HP _havenFocus;
    private HV _havenView;
    private Vector2 _havenTurn;
    private float _havenZoom=1;
    private bool _havenAuto=true,_havenGuides,_havenTown,_havenPassenger;
    private int _havenIndex,_havenSpeed,_havenPerson,_havenFlight,_havenSite=1,_havenModule,_havenLine,_havenLetter,_havenPageNo;
    private HavenProgram CityLife=>_world.Haven!;
    private int HavenSide=>_havenTracks==null?-1:Array.IndexOf(_havenTracks,_world);
    private bool HavenExample=>_havenPark!=null&&HavenSide>=0;
    private bool HavenOpen=>_havenWorld==_world&&_world.Haven!=null;
    private bool CanSeeHaven=>_world.Haven!=null&&!Tracking&&!_choosingStart&&!WaitingForChoice&&!SurveyOpen&&!IceOpen&&!WeatherOpen&&!ForgeOpen;
    private HavenPerson? Relative=>CityLife.Person(_havenPerson);
    private HavenFlight? Booking=>CityLife.Flight(_havenFlight);
    private int PersonIndex(HavenPerson person)=>CityLife.People.TakeWhile(p=>p.Id!=person.Id).Count();
    private static World[] HavenHistories()
    {
        var baseline=World.HavenStory();
        return [baseline,Timeline.Copy(baseline)];
    }
    private void ReadyHaven()
    {
        if(_havenPreparing is not {IsCompleted:true} task)return;
        _havenPreparing=null;
        if(!task.IsCompletedSuccessfully)
        {
            Tell("家庭故事暂不可用 · "+task.Exception?.GetBaseException().Message);
            if(!HavenExample)_havenPark=null;
            return;
        }
        if(_havenPark?.World!=_world&&!HavenExample)return;
        _havenTracks=task.Result;Array.Clear(_havenSlots);
        SwitchHaven(0,true);
    }
    // Create the interruption at the moment the two histories first diverge.
    // Later visits only catch up elapsed time. A repair remains a repair.
    private bool _havenForked;
    private void SwitchHaven(int side,bool start=false)
    {
        if(_havenTracks==null||side<0||side>=_havenTracks.Length||(!start&&!HavenExample))return;
        int old=HavenSide,person=_havenPerson;
        if(start)_havenForked=false;
        if(!start)
        {
            if(side==old)return;
            _world.Paused=true;_havenSlots[old]=_activeSlot;
            if(!_havenForked)
            {
                var branch=Timeline.Copy(_world);
                if(!branch.CanSetHaven(HavenControl.Parts,0)){Tell("当前无法另开断供对照，请先恢复零件供应。");return;}
                branch.SetHaven(HavenControl.Parts,0);
                _havenTracks[side]=branch;_havenForked=true;
            }
        }
        var next=_havenTracks[side];
        if(!start&&next.Seconds<_world.Seconds)next.RunTo(_world.Seconds);
        next.Paused=true;
        SetChapterWorld(next,new("出生在旋转城的孩子",1,next.Settings),_havenSlots[side],null);
        _body=2;_surface=false;SyncVista();OpenHaven();
        if(!start)
        {
            // A person born independently after the fork may have the same integer ID.
            var before=_havenTracks[old].Haven!.Person(person);
            var after=CityLife.Person(person);
            if(before!=null&&after!=null&&before.Name==after.Name&&before.Born==after.Born&&
                before.Mother==after.Mother&&before.Father==after.Father)WatchHavenPerson(person);
            else Tell("这条历史里找不到同一人，已回到第一代。");
            _havenPage=HavenPage.Port;_havenSite=1;
            RefreshScene();
        }
    }
    private void OpenHaven()
    {
        if(_world.Haven==null)return;
        bool same=_havenLink==_world;
        if(!HavenOpen)_havenSpeed=_lensSpeed;
        _havenWorld=_havenLink=_world;_havenTown=false;_world.Paused=true;_lens=Lens.None;_hideHud=false;
        _lensSpeed=0;_bulletinLife=0;_fraction=0;_havenPageNo=0;
        if(!same){
            _havenFlight=0;_havenPerson=CityLife.Founder;_havenSite=1;_havenModule=_havenLine=_havenLetter=0;
            _havenAuto=true;_havenGuides=false;_havenPassenger=false;_havenPage=HavenPage.Family;
        }
        if(_havenAuto)FollowHaven(true);
        RefreshScene();
    }
    private World? _havenLink;
    private string HavenSaveTitle()=>$"旋城 {_havenPerson} {_havenFlight} {(int)_havenView} {(int)_havenFocus} {_havenIndex} {(_havenAuto?1:0)} {(int)_havenPage} {_havenSite}";
    private void RestoreHaven(string name)
    {
        int prefix=name.IndexOf("旋城 ",StringComparison.Ordinal);
        if(prefix<0||_world.Haven==null)return;
        var s=name[(prefix+3)..].Split(' ');
        if(s.Length<8)return;
        Span<int> v=stackalloc int[8];
        for(int i=0;i<v.Length;i++)if(!int.TryParse(s[i],out v[i])||v[i]<0)return;
        if(!Enum.IsDefined((HV)v[2])||!Enum.IsDefined((HP)v[3])||!Enum.IsDefined((HavenPage)v[6])||v[7]>3)return;
        if(CityLife.Person(v[0])==null)return;
        var p=(HP)v[3];int index=v[4];
        int limit=p switch{
            HP.None=>0,HP.Person=>CityLife.People.Count,HP.Module or HP.Window=>CityLife.Modules.Count,
            HP.Ship=>CityLife.Flights.Count,HP.Berth=>CityLife.Berths,HP.Site or HP.Landmark or HP.Store=>4,_=>1};
        if(index>=limit||((p is HP.Site or HP.Landmark or HP.Store)&&index<2))return;
        _havenLink=null;OpenHaven();
        _havenPerson=v[0];
        _havenFlight=CityLife.Flight(v[1])?.Id??0;
        _havenPage=(HavenPage)v[6];_havenSite=v[7];
        if(p is HP.Module or HP.Window)_havenModule=Math.Min(index,Math.Max(0,CityLife.Modules.Count-1));
        _havenPassenger=_havenPage==HavenPage.Ticket&&v[5]==1;
        HavenCamera(p,index,(HV)v[2],v[5]==1);RefreshScene();
    }
    private void LeaveHaven(bool home,bool system=false)
    {
        _havenWorld=null;_havenTown=false;_world.Paused=true;_lensSpeed=_havenSpeed;_lens=Lens.None;_hideHud=false;
        if(home&&HavenExample)
        {
            var park=_havenPark!;_havenTracks=null;_havenPark=null;_havenLink=null;RestoreParked(park);return;
        }
        if(system){FocusPlanet(2,false);_zoomSky=_targetSky=0;}
        RefreshScene();
    }
    private void HavenTown()
    {
        var p=CityLife.Source;LeaveHaven(false);
        _body=p.Planet;_surface=true;_region[_body]=p.Region;_pickedPerson=_follow=-1;
        SyncVista();_havenTown=true;_forgeTown=_iceTown=false;_newHere=false;_scaleLand=_targetLand=2.15f;
        _look=_where=ClampLook(SourcePoint(p,false)-new Vector2(70,0));_bulletinLife=0;RefreshScene();
    }
    private void HavenCamera(HP part,int index=0,HV view=HV.Close,bool follow=false)
    {
        _havenAuto=follow;_havenView=view;_havenFocus=part;_havenIndex=index;
        _havenTurn=Vector2.Zero;_havenZoom=1;
    }
    private void FollowHaven(bool force=false)
    {
        var p=Relative;var a=CityLife;
        HP part=HP.City;int index=0;
        var flight=_havenPassenger?Booking:p!=null?a.Flight(p.Ticket):null;
        if(flight is {Loaded:true}&&(_havenPassenger||flight.Person==_havenPerson))
        {
            part=HP.Ship;index=flight.Id-1;
            _havenFlight=flight.Id;
        }
        else if(_havenPassenger&&flight!=null)
        {
            int site=flight.Arrived>0?flight.To:flight.From;
            if(site>=2){part=HP.Site;index=site;}
            else if(flight.Arrived>0&&a.Person(flight.Person) is {Alive:true,Location:1} rider)
            {part=HP.Person;index=PersonIndex(rider);}
        }
        else if(p!=null)
        {
            if(p.Alive&&p.Location>0){part=HP.Person;index=PersonIndex(p);}
            else if(!p.Alive&&p.Home>=2){part=HP.Site;index=p.Home;}
        }
        if(force||part!=_havenFocus||index!=_havenIndex)HavenCamera(part,index,HV.Close,true);
    }
    private void PresentHaven()
    {
        if(_havenViewport==null)
        {
            _havenViewport=new SubViewport{OwnWorld3D=true,Size=GetWindow().Size,Msaa3D=Viewport.Msaa.Msaa2X};
            _stage!.AddChild(_havenViewport);_havenKit=new HavenKit(_havenViewport);
            _havenPanel=new TextureRect{Texture=_havenViewport.GetTexture(),ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode=TextureRect.StretchModeEnum.Scale,MouseFilter=MouseFilterEnum.Ignore};
            _stage.AddChild(_havenPanel);_stage.MoveChild(_havenPanel,_hud.GetIndex());
        }
        _sky.Visible=_land.Visible=_towns.Visible=false;
        _havenPanel!.Visible=true;_havenPanel.Size=Size;
        var size=GetWindow().Size;
        if(size.X>0&&size.Y>0&&_havenViewport.Size!=size)_havenViewport.Size=size;
        _havenViewport.RenderTargetUpdateMode=SubViewport.UpdateMode.Always;
        if(_havenAuto)FollowHaven();
        else if(_havenFocus==HP.Ship&&CityLife.Flights.ElementAtOrDefault(_havenIndex) is not {Loaded:true})
            FollowHaven(true);
        var pan=_hideHud?Vector2.Zero:new Vector2(size.X*.079f,-size.Y*.02f);
        _havenKit!.Sync(_world,_havenView,_havenFocus,_havenTurn.X,_havenTurn.Y,_havenZoom,_havenGuides&&!_hideHud,pan,_havenIndex);
        _hud.QueueRedraw();
    }
    private void PickHaven(Vector2 point)
    {
        var hit=_havenKit!.Pick(point*(Vector2)_havenViewport!.Size/Size);
        if(hit!=HP.None)SelectHaven(hit,_havenKit.LastIndex);
    }
    private void SelectHaven(HP p,int i)
    {
        if(p==HP.Ship&&CityLife.Flights.ElementAtOrDefault(i) is {} trip)WatchHavenTicket(trip.Id);
        else if(p==HP.Person&&CityLife.People.ElementAtOrDefault(i) is {} resident)WatchHavenPerson(resident.Id);
        else if(p is HP.Site or HP.Store or HP.Landmark){_havenSite=i;_havenPage=HavenPage.Port;HavenCamera(p,i);}
        else
        {
            if(p is HP.Module or HP.Window)_havenModule=i;
            _havenPage=HavenPage.Structure;HavenCamera(p,i);
        }
        RefreshScene();
    }
}
