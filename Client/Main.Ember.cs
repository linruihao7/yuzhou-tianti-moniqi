using Cosmos.Core;
using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EP=EmberKit.Part;
using EV=EmberKit.View;

public partial class Main
{
    private readonly record struct EmberLens(EV Eye,EP Part,int Index,Vector2 Spin,float Range,Vector2 Shift);
    private enum EmberPage { Overview, Solar, Voyage, Legacy, Council, Colony, Messages, Record }
    private sealed class EmberTrack(World state)
    {
        public readonly World World=state;
        public SaveSlot? Slot;
        public EmberLens? Last;
        public EmberPage Page;
        public bool Changed;
    }
    private static readonly string[] EmberLines=["自主","只建巨构","只造方舟","故港重光","不扩张"];
    private EmberKit? _emberKit;
    private SubViewport? _emberPort;
    private TextureRect? _emberPanel;
    private World? _emberWorld;
    private Parked? _emberPark;
    private Task<EmberTrack[]>? _emberPreparing;
    private EmberTrack[]? _emberTracks;
    private readonly List<EmberLens> _emberStack=[];
    private EmberLens _emberLens=new(EV.System,EP.Star,0,Vector2.Zero,1,Vector2.Zero);
    private EmberPage _emberPage;
    private long _emberUntil;
    private int _emberLog,_emberSpeed;
    private bool _emberFollow,_emberGuides,_emberDetail;
    private bool EmberOpen=>_world.Ember!=null&&_emberWorld==_world;
    private int EmberSide=>_emberTracks==null?-1:Array.FindIndex(_emberTracks,t=>t.World==_world);
    private bool EmberExample=>_emberPark!=null&&EmberSide>=0;
    private bool CanSeeEmber=>_world.Ember!=null&&!EmberOpen&&!LakeOpen&&CanSeeLake;
    private EmberProgram Beacon=>_world.Ember!;
    private string EmberLineName=>EmberExample?EmberLines[EmberSide]+(_emberTracks![EmberSide].Changed?" *":""):EmberLines[Beacon.Policy];
    private double EmberRate=>_emberLens.Eye==EV.Close&&_emberLens.Part is EP.Collector or EP.Builder?World.DaySeconds*2d:World.YearSeconds/5d;
    private static EmberTrack[] PrepareEmber()
    {
        var first=World.EmberStory();
        var tracks=new EmberTrack[5];
        // Fork BEFORE any preference or reservation is submitted.
        for(int i=0;i<tracks.Length;i++)
        {
            var w=i==tracks.Length-1?first:Timeline.Copy(first);
            w.Paused=true;
            if(w.CanSetEmber(EmberControl.Policy,i))w.SetEmber(EmberControl.Policy,i);
            tracks[i]=new(w);
        }
        return tracks;
    }
    private void ClearEmberExample()
    {
        _emberTracks=null;_emberPark=null;_emberStack.Clear();
    }
    private void ReadyEmber()
    {
        if(_emberPreparing is not {IsCompleted:true} work)return;
        _emberPreparing=null;
        if(_emberPark?.World!=_world||!work.IsCompletedSuccessfully)
        {
            ClearEmberExample();
            Tell("无法定位建造年代  "+work.Exception?.GetBaseException().Message);return;
        }
        _emberTracks=work.Result;
        SwitchEmber(3,true);
    }
    private void SwitchEmber(int i,bool first=false)
    {
        if(_emberTracks==null||i<0||i>=_emberTracks.Length||(!first&&(!EmberExample||i==EmberSide)))return;
        if(!first)
        {
            var old=_emberTracks[EmberSide];
            old.Slot=_activeSlot;old.Last=_emberLens;old.Page=_emberPage;
            old.World.Paused=true;
        }
        var track=_emberTracks[i];
        var next=track.World;
        next.Paused=true;
        SetChapterWorld(next,new("熄灭后又亮起的码头",2,next.Settings),track.Slot,null);
        _body=2;_surface=false;SyncVista();
        OpenEmber(track.Last,track.Page);
    }
    private void OpenEmber(EmberLens? restore=null,EmberPage page=EmberPage.Overview)
    {
        if(_world.Ember==null)return;
        if(!EmberOpen)_emberSpeed=_lensSpeed;
        _world.Paused=true;_emberWorld=_world;_lens=Lens.None;_hideHud=false;_fraction=0;_bulletinLife=0;
        _emberUntil=0;_emberFollow=_emberGuides=_emberDetail=false;_emberStack.Clear();
        _emberPage=page;_emberLog=0;_lensSpeed=0;
        _emberLens=restore??new(EV.System,EP.Star,0,Vector2.Zero,1,Vector2.Zero);
        RefreshScene();
    }
    private void LeaveEmber(bool home)
    {
        _emberWorld=null;_world.Paused=true;_emberUntil=0;_lens=Lens.None;_hideHud=false;
        _lensSpeed=_emberSpeed;
        if(home&&EmberExample)
        {
            var park=_emberPark!;ClearEmberExample();RestoreParked(park);return;
        }
        FocusPlanet(2,false);_zoomSky=_targetSky=0;RefreshScene();
    }
    private void PresentEmber()
    {
        if(_emberPort==null)
        {
            _emberPort=new SubViewport{OwnWorld3D=true,Size=GetWindow().Size,Msaa3D=Viewport.Msaa.Msaa2X};
            _stage!.AddChild(_emberPort);_emberKit=new EmberKit(_emberPort);
            _emberPanel=new TextureRect{Texture=_emberPort.GetTexture(),ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode=TextureRect.StretchModeEnum.Scale,MouseFilter=MouseFilterEnum.Ignore};
            _stage.AddChild(_emberPanel);_stage.MoveChild(_emberPanel,_hud.GetIndex());
        }
        _sky.Visible=_land.Visible=_towns.Visible=false;
        _emberPanel!.Visible=true;_emberPanel.Size=Size;
        var size=GetWindow().Size;
        if(size.X>0&&size.Y>0&&_emberPort.Size!=size)_emberPort.Size=size;
        _emberPort.RenderTargetUpdateMode=SubViewport.UpdateMode.Always;
        if(_emberFollow)FollowEmber();
        if((_emberLens.Part==EP.Collector&&(_emberLens.Index>=Beacon.Collectors.Count||!EmVisible(Beacon.Collectors[_emberLens.Index])))||
            (_emberLens.Part is EP.Dock or EP.Ruin&&Beacon.Dock.Scrapped>0))
        {
            var gone=_emberLens.Part==EP.Collector;
            EmberLook(gone?EV.System:EV.Ground,gone?EP.Star:EP.Home,0,false);
            if(gone)_emberPage=EmberPage.Solar;
        }
        if(_emberLens.Part is EP.Dock or EP.Ruin)_emberLens=_emberLens with{Part=EmberPortPart};
        var l=_emberLens;
        var offset=_hideHud?Vector2.Zero:new Vector2(.082f,-.013f);
        _emberKit!.Guides=_emberGuides&&!_hideHud;
        _emberKit.Sync(_world,l.Eye,l.Part,l.Spin.X,l.Spin.Y,l.Range,(offset+l.Shift)*(Vector2)_emberPort.Size,l.Index);
        _hud.QueueRedraw();
    }
    private string EmberSaveTitle()
    {
        var l=_emberLens;
        static int Q(float x)=>Mathf.RoundToInt(x*1000);
        return $"重光 {(int)l.Eye} {(int)l.Part} {l.Index} {Q(l.Spin.X)} {Q(l.Spin.Y)} {Q(l.Range)} {Q(l.Shift.X)} {Q(l.Shift.Y)} {(int)_emberPage}";
    }
    private void RestoreEmber(string? title)
    {
        if(title==null||_world.Ember==null)return;
        var words=title.Split(' ');
        if(words.Length!=10||words[0]!="重光")return;
        Span<int> n=stackalloc int[9];
        for(int i=0;i<9;i++)if(!int.TryParse(words[i+1],out n[i]))return;
        if(!Enum.IsDefined((EV)n[0])||!Enum.IsDefined((EP)n[1])||!Enum.IsDefined((EmberPage)n[8]))return;
        var lens=new EmberLens((EV)n[0],(EP)n[1],n[2],new Vector2(n[3],n[4])*.001f,Math.Clamp(n[5]*.001f,.25f,4f),new Vector2(n[6],n[7])*.001f);
        OpenEmber(lens,(EmberPage)n[8]);
    }
}
