using Cosmos.Core;
using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;
using FP=ForgeKit.Part;
using FV=ForgeKit.View;

public partial class Main
{
    private enum ForgePage { Watch, Trace, Fleet, Services, Scenarios, Power }
    private World? _forgeWorld;
    private Parked? _forgePark;
    private World[]? _forgeTracks;
    private Task<World[]>? _forgePreparing;
    private readonly SaveSlot?[] _forgeSlots=new SaveSlot?[5];
    private ForgePage _forgePage;
    private ForgeKit? _forgeKit;
    private SubViewport? _forgeViewport;
    private TextureRect? _forgePanel;
    private FP _forgeFocus;
    private FV _forgeView;
    private Vector2 _forgeTurn;
    private float _forgeZoom=1;
    private bool _forgeAuto=true,_forgeGuides,_forgeTown;
    private int _forgeIndex,_forgeSpeed,_forgeBatch,_forgeFleet,_forgePiece,_forgeLog;
    private ForgeProgram Works=>_world.Forge!;
    private int ForgeSide=>_forgeTracks==null?-1:Array.IndexOf(_forgeTracks,_world);
    private bool ForgeExample=>_forgePark!=null&&ForgeSide>=0;
    private bool ForgeOpen=>_forgeWorld==_world&&_world.Forge!=null;
    private bool CanSeeForge=>_world.Forge!=null&&!Tracking&&!_choosingStart&&!WaitingForChoice&&!SurveyOpen&&!IceOpen&&!WeatherOpen;
    private double ForgeRate=>World.DaySeconds*(Works.Busy?.8:Works.Phase is ForgePhase.Haul or ForgePhase.Launch?1.6:.65);
    private static World[] ForgeHistories()
    {
        var start=World.ForgeStory();
        var histories=new World[5];histories[0]=start;
        for(int i=1;i<histories.Length;i++)
        {
            var w=Timeline.Copy(start);w.SetForge(ForgeControl.Scenario,i);
            histories[i]=w;
        }
        return histories;
    }
    private void ReadyForge()
    {
        if(_forgePreparing is not {IsCompleted:true} task)return;
        _forgePreparing=null;
        if(!task.IsCompletedSuccessfully)
        {
            Tell("工业故事暂不可用 · "+task.Exception?.GetBaseException().Message);
            if(!ForgeExample)_forgePark=null;
            return;
        }
        if(_forgePark?.World!=_world&&!ForgeExample)return;
        _forgeTracks=task.Result;Array.Clear(_forgeSlots);
        SwitchForge(0,true);
    }
    private void SwitchForge(int i,bool start=false)
    {
        if(_forgeTracks==null||i<0||i>=_forgeTracks.Length||(!start&&!ForgeExample))return;
        int old=ForgeSide;
        if(!start)
        {
            _world.Paused=true;_forgeSlots[old]=_activeSlot;
            if(i==old){_forgePage=ForgePage.Watch;return;}
        }
        var next=_forgeTracks[i];
        if(!start&&old<2&&i<2&&next.Seconds<_world.Seconds)next.RunTo(_world.Seconds);
        next.Paused=true;
        SetChapterWorld(next,new("一块矿石的去向",1,next.Settings),_forgeSlots[i],null);
        _body=2;_surface=false;SyncVista();OpenForge();
    }
    private void OpenForge()
    {
        if(_world.Forge==null)return;
        if(!ForgeOpen)_forgeSpeed=_lensSpeed;
        _forgeWorld=_world;_forgeTown=false;_world.Paused=true;_lens=Lens.None;_hideHud=false;
        _lensSpeed=0;_bulletinLife=0;_forgeBatch=_forgePiece=_forgeFleet=_forgeLog=0;
        _forgeAuto=true;_forgeGuides=false;_forgePage=ForgePage.Watch;_fraction=0;
        FollowForge(true);RefreshScene();
    }
    private void RestoreForge(string name)
    {
        OpenForge();
        var s=name.Split(' ');
        if(s.Length<5||!int.TryParse(s[1],out int v)||!int.TryParse(s[2],out int p)||!int.TryParse(s[3],out int i)
            ||!Enum.IsDefined((FV)v)||!Enum.IsDefined((FP)p)||i<0||i>127)return;
        ForgeCamera((FP)p,i,(FV)v,s[4]=="1");
        RefreshScene();
    }
    private void LeaveForge(bool home,bool system=false)
    {
        _forgeWorld=null;_forgeTown=false;_world.Paused=true;_lensSpeed=_forgeSpeed;_lens=Lens.None;_hideHud=false;
        if(home&&ForgeExample)
        {
            var park=_forgePark!;_forgeTracks=null;_forgePark=null;RestoreParked(park);return;
        }
        if(system){FocusPlanet(2,false);_zoomSky=_targetSky=0;}
        RefreshScene();
    }
    private void ForgeTown()
    {
        var p=Works.Source;LeaveForge(false);
        _body=p.Planet;_surface=true;_region[_body]=p.Region;_pickedPerson=_follow=-1;
        SyncVista();_forgeTown=true;_newHere=false;_scaleLand=_targetLand=2.15f;
        _look=_where=ClampLook(SourcePoint(p,false)-new Vector2(70,0));_bulletinLife=0;RefreshScene();
    }
    private void ForgeCamera(FP p,int index=0,FV view=FV.Close,bool follow=false)
    {
        _forgeAuto=follow;_forgeView=view;_forgeFocus=p;_forgeIndex=index;
        _forgeTurn=Vector2.Zero;_forgeZoom=1;
    }
    private FP ForgeOrigin=>Works.Silver?FP.Silver:FP.Rock;
    private void FollowForge(bool force=false)
    {
        var m=Works;
        FP p=ForgeOrigin;
        if(m.Busy)p=m.Installed<2?ForgeOrigin:m.Ships.Count>0&&m.Active>0?FP.Ship:FP.Port;
        else if(m.Phase is ForgePhase.Exhausted or ForgePhase.Cancelled)p=FP.Mine;
        else if(m.Build>0&&m.Build<6)p=FP.Hull;
        else if(m.Work>0||m.Phase==ForgePhase.Smelting)p=FP.Refinery;
        else if(m.LiftCargo>0)p=FP.Climber;
        else if(m.Ships.Any(x=>x.Active&&x.Cargo>0))p=FP.Ferry;
        else if(m.Platform>0)p=FP.Base;
        else if(m.Stored>0)p=FP.Depot;
        else if(m.Build==6&&!m.Mining)p=FP.Hull;
        else if(m.Metal>0||m.Parts>0)p=FP.Yard;
        else if(m.Installed>0)p=FP.Mine;
        int i=p==FP.Ship?Math.Max(0,m.Ships.TakeWhile(s=>!s.Active).Count()):0;
        if(force||p!=_forgeFocus||i!=_forgeIndex)ForgeCamera(p,i,FV.Close,true);
    }
    private void PresentForge()
    {
        if(_forgeViewport==null)
        {
            _forgeViewport=new SubViewport{OwnWorld3D=true,Size=GetWindow().Size,Msaa3D=Viewport.Msaa.Msaa2X};
            _stage!.AddChild(_forgeViewport);_forgeKit=new ForgeKit(_forgeViewport);
            _forgePanel=new TextureRect{Texture=_forgeViewport.GetTexture(),ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode=TextureRect.StretchModeEnum.Scale,MouseFilter=MouseFilterEnum.Ignore};
            _stage.AddChild(_forgePanel);_stage.MoveChild(_forgePanel,_hud.GetIndex());
        }
        _sky.Visible=_land.Visible=_towns.Visible=false;
        _forgePanel!.Visible=true;_forgePanel.Size=Size;
        var size=GetWindow().Size;
        if(size.X>0&&size.Y>0&&_forgeViewport.Size!=size)_forgeViewport.Size=size;
        _forgeViewport.RenderTargetUpdateMode=SubViewport.UpdateMode.Always;
        if(_forgeAuto)FollowForge();
        var pan=_hideHud?Vector2.Zero:new Vector2(size.X*.074f,-size.Y*.014f);
        _forgeKit!.Sync(_world,_forgeView,_forgeFocus,_forgeTurn.X,_forgeTurn.Y,_forgeZoom,_forgeGuides&&!_hideHud,pan,_forgeIndex);
        _hud.QueueRedraw();
    }
    private void PickForge(Vector2 point)
    {
        var hit=_forgeKit!.Pick(point*(Vector2)_forgeViewport!.Size/Size);
        if(hit!=FP.None)SelectForge(hit,_forgeKit.LastIndex);
    }
    private void SelectForge(FP p,int i=0)
    {
        ForgeCamera(p,i);
        if(p is FP.Ship or FP.Ferry)
        {
            _forgeFleet=i/6;
            if(Works.Ships.ElementAtOrDefault(i) is {Batch:>0} s)_forgeBatch=s.Batch;
            _forgePage=ForgePage.Fleet;
        }
        else if(p==FP.Hull&&Works.Pieces.Count>0)TracePiece(0);
        else if(p is FP.Solar or FP.Fuel or FP.Refinery or FP.Lift or FP.Climber)_forgePage=ForgePage.Power;
        else if(p==FP.Module&&Works.Modules.ElementAtOrDefault(i) is {Batch:>0} section)
        {_forgeBatch=section.Batch;_forgePage=ForgePage.Trace;}
        else _forgePage=ForgePage.Watch;
        RefreshScene();
    }
    private void TracePiece(int index)
    {
        var pieces=Works.Pieces;
        if(pieces.Count>0)
        {
            _forgePiece=(index%pieces.Count+pieces.Count)%pieces.Count;
            _forgeBatch=pieces[_forgePiece].Batch;
        }
        _forgePage=ForgePage.Trace;_forgeLog=0;
    }
    private void ForgeBack()
    {
        if(_hideHud)_hideHud=false;
        else if(_forgePage!=ForgePage.Watch)_forgePage=ForgePage.Watch;
        else LeaveForge(true);
    }
    private static bool ForgeStep(World w,bool single)
    {
        var a=w.Forge!;
        if(a.Finished)return false;
        var snapshot=(a.Phase,a.Installed,a.Build,a.Pit,a.Active,a.Queue,a.Transit,a.Work,a.LiftSteps,a.Ships.FirstOrDefault()?.Leg);
        var horizon=w.Seconds+World.DaySeconds*16;
        for(int k=0;k<96;k++)
        {
            long next=w.NextForgeEvent;
            if(next<=w.Seconds||next>horizon)return k!=0;
            w.RunTo(next);
            if(single||a.Finished||snapshot!=(a.Phase,a.Installed,a.Build,a.Pit,a.Active,a.Queue,a.Transit,a.Work,a.LiftSteps,a.Ships.FirstOrDefault()?.Leg))return true;
        }
        return true;
    }
}
