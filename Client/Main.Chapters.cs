using Cosmos.Core;
using Godot;
using System;
using System.IO;
using System.Linq;

public partial class Main
{
    private sealed record Parked(World World,Opening Opening,SaveSlot? Slot,SaveSlot? Rewind,int Body,int[] Areas,
        bool Surface,bool Sky,bool First,Vector2 Look,float Zoom,float SkyZoom,int Speed,double Fraction,
        int Focus,EcoPin? Pin,float Clock,bool ChoosingStart);
    private sealed record StoryPair(Observation Story,World A,World B,Parked Original)
    {
        public SaveSlot?[] Active { get; } = new SaveSlot?[2];
        public SaveSlot?[] Rewind { get; } = new SaveSlot?[2];
        public int Index(World w)=>w==A?0:w==B?1:-1;
    }
    private StoryPair? _episode;
    private StoryPair? Episode=>_episode is {} s && s.Index(_world)>=0?s:null;
    private int _chapterCard=5,_journalTopic=3,_journalPage,_journalScroll,_embassy,_neighbour=1;
    private Lens _returnLens;

    // Reuse verified catalogues on a second import. SaveStore still hashes
    // every file and replays any selected revision in an independent world.
    private readonly System.Collections.Generic.Dictionary<string,SaveStore> _earlierStores=new();
    private SaveStore EarlierStore(string path)
    {
        if(!_earlierStores.TryGetValue(path,out var store))_earlierStores.Add(path,store=new(path));
        return store;
    }

    private void ImportEarlierChapters()
    {
        int count=0,retained=0,recovered=0,prior=0,skipped=0;
        try
        {
            var known=Store.List().Where(x=>x.Valid).Select(x=>x.ParentRevisionId).ToHashSet();
            for(int n=1;n<World.ReleaseChapter;n++)
            {
                string name=n==1?"saves-ecology":World.SaveDirectory(n);
                string path=_testing?Path.Combine(_archivePath,name):ProjectSettings.GlobalizePath("user://"+name);
                if(!Directory.Exists(path))continue;
                var old=EarlierStore(path);
                var slots=old.List();
                var primary=slots.Where(s=>s.Valid && !s.IsBackup).Select(s=>s.Id).ToHashSet();
                var backup=slots.Where(s=>s.Valid && s.IsBackup && s.Kind!="Auto").Select(s=>s.Id).ToHashSet();
                foreach(var slot in slots)
                {
                    if(slot.Kind=="Auto" || slot.IsBackup && primary.Contains(slot.Id) ||
                       !slot.IsBackup && !slot.Valid && backup.Contains(slot.Id))continue;
                    if(!slot.Valid){skipped++;continue;}
                    if(known.Contains(slot.RevisionId)){prior++;continue;}
                    try
                    {
                        var branch=slot.IsBackup
                            ? Store.RecoverNamedBackup(old,slot,Clip("备份恢复 · "+slot.Name,310,14))
                            : Store.ImportNamed(old,slot,Clip("接续 · "+slot.Name,310,14));
                        if(slot.IsBackup)recovered++;
                        else if(branch.Rules==slot.Rules)retained++;
                        else count++;
                        known.Add(slot.RevisionId);
                    }
                    catch(InvalidDataException){skipped++;}
                }
            }
            _group=0;
            ReadShelf();
            Say($"升级 {count} 份，沿用旧规则 {retained} 份，从备份恢复 {recovered} 份，已接续 {prior} 份。跳过 {skipped} 份无聚落或无法核对的档案。原件保留。",skipped>0);
        }
        catch(Exception e) when(DiskProblem(e)){ReadShelf();Say("读取中止，原档不变。"+e.Message,true);}
        Refresh();
    }

    private void ClearChapterFocus()
    {
        _follow=_pickedPerson=_watchWorker=-1;
        _trailLock=_ride=_newHere=false;
        _property=null;
        _bulletinLife=0;
    }

    private void ShowJournal(int topic=0)
    {
        if(!_world.HasCouncil || !Landed && !InSpaceTour)return;
        if(Tracking && topic!=0 && topic!=7)Disengage();
        if(Tracking && topic==0)topic=7;
        int currentWorker=_watchWorker;
        ClearChapterFocus();
        if(topic==0 && currentWorker>=0 && _world.PersonAtWork(currentWorker) is {} known)
        {topic=4;_kinSelection=known.Id;_kinFocusPlace=0;_followKin=true;}
        if(topic!=0 || _journalTopic>_world.Phase)
        {
            _journalTopic=Math.Clamp(topic,3,_world.Phase);
            _journalPage=_journalScroll=0;
        }
        if(_embassy>=_world.Civilizations.Count || !_world.Civilizations[_embassy].Alive)
            _embassy=_world.Civilizations.FirstOrDefault(c=>c.Alive && _world.HomePlanet(c.Id)==Planet)?.Id??0;
        if(_neighbour==_embassy || _neighbour>=_world.Civilizations.Count)
            _neighbour=_world.Civilizations.FirstOrDefault(c=>c.Id!=_embassy && c.Alive)?.Id??(_embassy==0?1:0);
        _lens=Lens.Journal;
        _hideHud=false;
    }

    private void ShowGallery()
    {
        _returnLens=_lens;
        _lens=Lens.Chapters;
        _hideHud=false;
        _chapterCard=Math.Clamp(_chapterCard,0,Observation.Library.Count-1);
    }

    private Parked Park()=>new(_world,_opening,_activeSlot,_rewindSlot,_body,(int[])_region.Clone(),_surface,
        _openingSky,_firstLanding,_look,_scaleLand,_zoomSky,_lensSpeed,_fraction,_focus,_pinned,_simTime,_choosingStart);

    private void SetChapterWorld(World world,Opening opening,SaveSlot? slot,SaveSlot? rewind)
    {
        ReleaseViews();ClearPending();ClearChronicle();
        _activeSlot=slot;_rewindSlot=rewind;
        _world=world;_opening=opening;
        _previousWinter=null;
        _notice=_jumpNotice="";
        _fraction=_remaining=0;
        _resume=_restart=_resources=_people=_stationSelected=_lifeView=false;
        _preview=null;_board=Board.None;
        _focus=_speed=0;
        Array.Clear(_region);
        ClearChapterFocus();
    }

    private void BeginEpisode(int card)
    {
        var story=Observation.Library[card];
        _episode=new(story,story.Create(false),story.Create(true),Episode?.Original??Park());
        _journalScroll=_journalPage=_embassy=0;_neighbour=1;
        SwitchEpisode(0,true);
    }

    private void SwitchEpisode(int side,bool start=false)
    {
        if(_episode is not {} s)return;
        var other=side==0?s.A:s.B;
        if(!start && _world==other)return;
        int prefer=start?0:_shipId;
        var pos=_look;
        var scale=_scaleLand;
        if(!start)
        {
            int index=s.Index(_world);
            if(index<0)return;
            s.Active[index]=_activeSlot;s.Rewind[index]=_rewindSlot;
            other.RunTo(_world.Seconds);
        }
        other.Paused=true;
        int region=start?0:Area,body=start?2:Planet;
        SetChapterWorld(other,new(s.Story.Name,1,other.Settings),s.Active[side],s.Rewind[side]);
        _body=body;_surface=true;_region[body]=region;
        SyncVista();
        ShowJournal(start?s.Story.Chapter:0);
        if(start)FrameStory();
        else {_look=_where=pos;_scaleLand=_targetLand=scale;}
        if(other.IsDeparture && _journalTopic==7)PrepareVoyage(prefer);
        if(other.Scene==StoryMap.Junction)StartFreightWatch();
        if(other.Scene is StoryMap.Floodplain or StoryMap.Forest && _journalTopic==6)NextRescue();
        if(other.Scene==StoryMap.Household)
        {
            _kinSelection=1;_followKin=side==0;
            if(side==0 && other.Person(1) is {} forester)
            {
                if(start)MarkKin(forester,true);
                SelectMember(forester);
            }
        }
        RefreshScene();
    }

    private void FrameStory()
    {
        _scaleLand=_targetLand=Math.Clamp((Size.Y-210)/1180,.42f,.87f);
        _look=_where=new(1130+169/_scaleLand,704);
    }

    private void LeaveEpisode()
    {
        if(Episode?.Original is not {} p)return;
        _episode=null;
        RestoreParked(p);
    }
    private void RestoreParked(Parked p)
    {
        SetChapterWorld(p.World,p.Opening,p.Slot,p.Rewind);
        _body=p.Body;_surface=p.Surface;
        p.Areas.CopyTo(_region,0);
        SyncVista();
        _firstLanding=p.First;_openingSky=p.Sky;_choosingStart=p.ChoosingStart;
        _look=_where=p.Look;_scaleLand=_targetLand=p.Zoom;
        _zoomSky=_targetSky=p.SkyZoom;_lensSpeed=p.Speed;
        _fraction=p.Fraction;_focus=p.Focus;_pinned=p.Pin;_simTime=p.Clock;
        _lens=Lens.None;
        RefreshScene();
    }

    private void ToNextScene()
    {
        var story=Episode?.Story??(_world.IsDeparture?Observation.Library.FirstOrDefault(a=>a.Map==_world.Scene):null);
        if(story==null)return;
        long dest=story.NextStop(_world);
        _world.Paused=true;
        _world.RunTo(dest);
        _fraction=0;_lastYear=_world.Reports.Count;_lastEvents=_world.Events.Count;
        _simTime=(float)((_world.Seconds% (World.YearSeconds*7))*18d/World.YearSeconds);
        _journalScroll=0;
        _bulletinLife=0;
        if(_world.Scene==StoryMap.River)
            _journalPage=_world.Reports.Count>=17?2:1;
        if(_world.Scene==StoryMap.Junction && _journalTopic==5)UpdateFreightWatch();
        if(_world.Scene is StoryMap.Floodplain or StoryMap.Forest && _journalTopic==6)NextRescue();
        SyncFeedback();LiveYear();
        if(_journalTopic==7 && _world.IsDeparture)
        {
            TrackVessel();_lens=Lens.Journal;_hideHud=false;
        }
        else ShowJournal();
        RefreshScene();
    }

    private void CentreStory(int region,float scale=1.32f)
    {
        SelectSite(region);
        ClearChapterFocus();
        _where=ClampLook(VistaLand.Site(region)+new Vector2(165/scale,-10));
        _targetLand=scale;
    }

    private void ChapterAction(string key)
    {
        if(key.StartsWith("flight:")){FlightAction(key[7..]);return;}
        if(key.StartsWith("aid:")){RescueAction(key[4..]);return;}
        if(key.StartsWith("trade:")){TradeAction(key[6..]);return;}
        if(key.StartsWith("family:")){FamilyAction(key[7..]);return;}
        if(key.StartsWith("card")){_chapterCard=int.Parse(key[4..]);return;}
        if(key.StartsWith("topic")){ShowJournal(int.Parse(key[5..]));return;}
        if(key.StartsWith("page")){_journalPage=int.Parse(key[4..]);_journalScroll=0;return;}
        if(key.StartsWith("go")){CentreStory(int.Parse(key[2..]));return;}
        switch(key)
        {
            case "firstship":_chapterCard=5;ShowGallery();break;
            case "gallery":ShowGallery();break;
            case "back":_lens=_returnLens;break;
            case "enter":BeginEpisode(_chapterCard);break;
            case "A":SwitchEpisode(0);break;
            case "B":SwitchEpisode(1);break;
            case "leave":LeaveEpisode();break;
            case "step":ToNextScene();break;
            case "overview":if(Tracking)Disengage();_followAid=_followFreight=_followKin=false;FrameStory();break;
            case "journal":if(_lens==Lens.Journal)VistaBack();else ShowJournal();break;
            case "earlier":_journalScroll++;break;
            case "later":_journalScroll=Math.Max(0,_journalScroll-1);break;
            default: CouncilAction(key);break;
        }
    }
}
