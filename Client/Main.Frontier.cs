using Cosmos.Core;
using Godot;
using System;
using System.Linq;

public partial class Main
{
    // The map has two namespaces. Positive keys belong to towns including
    // old sites, negative keys to expeditions including temporary camps.
    private long _frontierId;
    private bool _trailLock;
    private int _frontierTab, _surveyIndex, _newsIndex;
    private string _trailNotice="";
    private long _trailNoticeAt=-1;
    private bool FrontierVisible=>Landed && _world.Frontier && !_world.Geological;
    private FrontierTrip? SelectedTrip=>_frontierId<0?_world.Expeditions.FirstOrDefault(t=>t.Id==-_frontierId):null;
    private FrontierPlace? TrailPlace(int id)
    {
        var all=_world.Places;
        return id>0 && id<=all.Count?all[id-1]:null;
    }
    private FrontierPlace? TrailOrigin=>SelectedTrip is {} t?TrailPlace(t.ParentId):TrailPlace((int)_frontierId);
    private long PickFrontier(Vector2 pos)=>FrontierVisible && !WaitingForChoice?
        _towns.FrontierHit(pos,Mathf.Max(3,8/_scaleLand)):0;

    private FrontierPlace? LocalFrontier()
    {
        var p=Town(Area);
        return p!=null?_world.Place(p.CivId,Area):
            _world.Places.LastOrDefault(a=>a.PlanetId==Planet && a.RegionId==Area);
    }

    private void OpenFrontier(long id=0,int tab=0)
    {
        _hideHud=_newHere=false;_bulletinLife=0;
        _follow=_pickedPerson=-1;_property=null;
        ClearFieldTracking();
        var party=_world.Expeditions.FirstOrDefault(t=>t.PlanetId==Planet && (t.Origin==Area||t.Target==Area))
            ??_world.Expeditions.FirstOrDefault(t=>t.PlanetId==Planet);
        if(id==0)id=party!=null?-party.Id:LocalFrontier()?.Id??
            _world.Places.FirstOrDefault(a=>a.Active && a.PlanetId==Planet)?.Id??
            _world.Places.LastOrDefault(a=>a.PlanetId==Planet)?.Id??0;
        _lens=Lens.Frontier;
        _frontierId=id;
        _frontierTab=tab;
        _surveyIndex=_newsIndex=0;
        _trailNotice="";
        if(TrailOrigin is {} origin)
        {
            SelectSite(origin.RegionId);
            _focus=origin.CivId;
        }
        if(tab==0 && id>0 && TrailOrigin is {Active:false})_frontierTab=2;
        _trailLock=true;
        ZoomFrontier();
        RefreshScene();
    }

    private long LiveFrontierFocus()
    {
        if(_trailNoticeAt!=_world.Seconds)_trailNotice="";
        if(_frontierId<0 && SelectedTrip==null)
        {
            var finish=_world.FrontierLog.LastOrDefault(e=>e.TripId==-_frontierId && e.Kind is "Found" or "Return");
            _frontierId=finish?.PlaceId??LocalFrontier()?.Id??0;
            _trailNotice=finish?.Text??"队伍已结束行程。";
            _trailNoticeAt=_world.Seconds;
            if(TrailOrigin is {} here)
            {
                SelectSite(here.RegionId);_focus=here.CivId;
                if(_trailLock)ZoomFrontier();
            }
        }
        if(_frontierTab==1 && TrailOrigin is {} home)return home.Id;
        return _frontierId;
    }

    private void ZoomFrontier()
    {
        _targetLand=_frontierTab==1?.88f:SelectedTrip is {} t?
            t.Stage is TrailStage.Travel or TrailStage.Return?3.2f:4.1f:
            TrailOrigin is { Active:false }?3.5f:2.02f;
    }

    private void TrackFrontier()
    {
        if(_lens==Lens.Forks && _forks is {} forks)
        {
            var anchor=forks.Anchor(_towns);
            _targetLand=anchor.Zoom;
            _where=ClampLook(anchor.Focus+new Vector2(179/_targetLand,-5));
            return;
        }
        if(!_trailLock || _frontierId==0)return;
        var point=_towns.FrontierPoint(_towns.FrontierFocus)??VistaLand.Site(Area);
        if(_frontierTab==1 && TrailOrigin is { Active:true } origin &&
            TrailOptions(origin).FirstOrDefault(s=>s.Available) is {} site)
        {
            point=point.Lerp(VistaLand.Site(site.RegionId),.5f);
            _targetLand=Mathf.Clamp(Math.Min((Size.X-474)/(2*Math.Abs(point.X-VistaLand.Site(site.RegionId).X)+210),
                (Size.Y-211)/(2*Math.Abs(point.Y-VistaLand.Site(site.RegionId).Y)+180)),.47f,1.28f);
        }
        _where=ClampLook(point+new Vector2(173/_targetLand,-7));
    }

    private (int Place,long Date,long Change) _trailCache;
    private FrontierSite[] _options=[];
    private FrontierSite[] TrailOptions(FrontierPlace p)
    {
        var key=(p.Id,_world.Seconds/World.DaySeconds,_world.NextCommandId);
        if(_trailCache!=key)
        {
            _trailCache=key;
            _options=p.Active?_world.Survey(p.CivId,p.RegionId).OrderByDescending(s=>s.Available)
                .ThenByDescending(s=>s.Score).ThenBy(s=>s.RegionId).ToArray():[];
        }
        return _options;
    }

    private void FrontierAction(string id)
    {
        var p=TrailOrigin;
        switch(id)
        {
            case "front":if(_lens==Lens.Frontier)VistaBack();else OpenFrontier();break;
            case "frontHome":OpenFrontier(LocalFrontier()?.Id??0);break;
            case "frontTeam":
                var next=_world.Expeditions.FirstOrDefault(t=>t.PlanetId==Planet && t.ParentId==p?.Id)
                    ??_world.Expeditions.FirstOrDefault(t=>t.PlanetId==Planet);
                if(next!=null)OpenFrontier(-next.Id);
                else OpenFrontier();
                break;
            case "frontParent":
                int from=SelectedTrip?.ParentId??p?.ParentId??0;
                if(from>0)OpenFrontier(from);
                break;
            case "frontFollow":
                _trailLock=!_trailLock;
                if(_trailLock)ZoomFrontier();
                break;
            case "frontOther":
                var ids=_world.Expeditions.Where(t=>t.PlanetId==Planet).Select(t=>-(long)t.Id)
                    .Concat(_world.Places.Where(a=>a.PlanetId==Planet && a.Active).Select(a=>(long)a.Id))
                    .Concat(_world.Places.Where(a=>a.PlanetId==Planet && !a.Active).Reverse().Select(a=>(long)a.Id)).ToArray();
                if(ids.Length>0)OpenFrontier(ids[(Array.IndexOf(ids,_frontierId)+1)%ids.Length]);
                break;
            case "frontStatus":case "frontSurvey":case "frontHistory":
                _frontierTab=id=="frontSurvey"?1:id=="frontHistory"?2:0;
                _surveyIndex=_newsIndex=0;_trailLock=true;
                ZoomFrontier();break;
            case "frontCandidate":_surveyIndex++;break;
            case "frontEvent":_newsIndex++;break;
            case "frontOld":
                if(p!=null)
                {
                    var places=_world.Places.Where(t=>t.PlanetId==p.PlanetId && t.RegionId==p.RegionId)
                        .Reverse().Select(t=>t.Id).ToArray();
                    if(places.Length>0)OpenFrontier(places[(Array.IndexOf(places,p.Id)+1)%places.Length],2);
                }
                break;
            case "frontFast":SkipFrontier();break;
            case "frontStory":BeginForks();break;
        }
        _hud.QueueRedraw();
    }

    // Explicit live advance. The route itself and all costs remain in the
    // simulation. A quiet world can advance at most ten years per click.
    private void SkipFrontier()
    {
        _world.Paused=true;_fraction=0;
        if(_frontierId>0 && _world.Expeditions.FirstOrDefault(t=>t.ParentId==_frontierId) is {} existing)
            OpenFrontier(-existing.Id);
        var trip=SelectedTrip;
        long start=_world.Seconds;
        var town=TrailOrigin;
        int count=_world.FrontierLog.Count;
        bool changed=false;
        _trailNotice="";
        for(int i=0;i<(trip==null?10:730);i++)
        {
            long span=trip==null?World.YearSeconds-(_world.Seconds-_world.SocialEpoch)%World.YearSeconds:World.DaySeconds;
            span=SafeDuration(span);
            if(span<=0)break;
            _world.Step(span);
            if(_world.Geological){LastCityLost();SyncVista();return;}
            if(trip!=null)
            {
                if(SelectedTrip?.Stage==trip.Stage)continue;
                changed=true;
                break;
            }
            if(_world.Expeditions.FirstOrDefault(t=>t.PlanetId==Planet && (town==null||t.Origin==town.RegionId)) is {} party)
            {
                OpenFrontier(-party.Id);changed=true;break;
            }
            if(_world.FrontierLog.Skip(count).LastOrDefault(e=>e.PlanetId==Planet &&
                (e.PlaceId==town?.Id || e.RegionId==town?.RegionId) && e.Kind is "Abandon" or "Trade" or "Found" or "Return" or "Survey" or "Retrain") is {} news)
            {
                if(news.PlaceId>0)OpenFrontier(news.PlaceId);
                _trailNotice=news.Text;changed=true;break;
            }
        }
        _simTime+=(_world.Seconds-start)*(18f/World.YearSeconds);
        _lastYear=_world.Reports.Count;_lastEvents=_world.Events.Count;
        _bulletinLife=0;
        if(!changed)_trailNotice="这段时间没有新的动向。";
        _trailNoticeAt=_world.Seconds;
        _trailLock=true;ZoomFrontier();
        SyncFeedback();RefreshScene();
    }
}
