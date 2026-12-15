using Cosmos.Core;
using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Kind=OrbitalModels.SurveyKind;

public partial class Main
{
    private Task<World>? _preparingSurvey;
    private World? _surveyWorld,_sampleSurvey;
    private Parked? _surveyHome;
    private readonly List<SkyContact> _contacts=[];
    private int _beforeSurvey;
    private int _contactPage;
    private bool _wideSurvey;
    private string _contactKey="";
    private Vector2 _telescope;
    private float _magnify=1;
    private bool SurveyOpen=>_surveyWorld==_world;
    private bool IsSurveySample=>_sampleSurvey==_world && _surveyHome!=null;
    private bool CanSurvey=>!Tracking && !_choosingStart && !WaitingForChoice && SkyContact.Any(_world);
    private const int ContactPageSize=6;

    private static World PrepareSurvey()
    {
        var w=new World(20261212,CivSettings.Partnership.Extend());
        for(int i=0;i<750 && w.WeatherSatellite==null && !w.Geological;i++)w.FinishYear();
        if(w.WeatherSatellite is not {} m)throw new InvalidOperationException(w.WeatherReason);
        w.RunTo(m.Order.Ordered+19*World.DaySeconds);
        if(m.Orbit==0)throw new InvalidOperationException(w.WeatherReason);
        w.RunTo(m.Orbit+164*World.DaySeconds);
        if(w.Survey(OrbitalPart.Mapper)==null)throw new InvalidOperationException(w.SurveyReason);
        w.Paused=true;
        return w;
    }
    private void ReadySurvey()
    {
        if(_preparingSurvey is not {IsCompleted:true} task)return;
        _preparingSurvey=null;
        if(!task.IsCompletedSuccessfully){Tell("巡天计划暂缓 · "+task.Exception?.GetBaseException().Message);_surveyHome=null;return;}
        if(_surveyHome?.World!=_world)return;
        _sampleSurvey=task.Result;
        SetChapterWorld(task.Result,new("白湾上空的三颗卫星",1,task.Result.Settings),null,null);
        _body=2;_surface=false;
        SyncVista();
        _zoomSky=_targetSky=1;
        OpenSurvey();
    }
    private void ResetTelescope(bool wide)
    {
        _wideSurvey=wide;_magnify=1;
        _telescope=wide?new(.08f,-.16f):new(-.48f,-.63f);
    }
    private void OpenSurvey(string? key=null)
    {
        if(!CanSurvey||WeatherOpen)return;
        SkyContact.Collect(_world,_contacts);
        if(_contacts.Count==0){Tell("现在没有可跟随的航天器");return;}
        if(!SurveyOpen)_beforeSurvey=_lensSpeed;
        _surveyWorld=_world;_world.Paused=true;_lens=Lens.None;
        _hideHud=false;_lensSpeed=0;_bulletinLife=0;
        int index=Math.Max(0,_contacts.FindIndex(c=>c.Key==(key??_contactKey)));
        _contactPage=index/ContactPageSize;
        _contactKey=_contacts[index].Key;
        ResetTelescope(key==null);
        if(AtStation)FrameHarbour();
        RefreshScene();
    }
    private void CloseSurvey(bool system=false)
    {
        _world.Paused=true;_lensSpeed=_beforeSurvey;_hideHud=false;
        _surveyWorld=null;_lens=Lens.None;
        if(system){FocusPlanet(2,false);_zoomSky=0;}
        RefreshScene();
    }
    private void RefreshSurvey()
    {
        SkyContact.Collect(_world,_contacts);
        if(_contacts.Count==0){CloseSurvey();return;}
        if(!_contacts.Any(c=>c.Key==_contactKey))
        {
            int i=Math.Max(0,_contacts.FindIndex(c=>c.Type==Kind.Cleaner));
            _contactKey=_contacts[i].Key;_contactPage=i/ContactPageSize;
            ResetTelescope(false);
        }
        _contactPage=Math.Min(_contactPage,(_contacts.Count-1)/ContactPageSize);
        _sky.Visible=true;_land.Visible=_towns.Visible=false;
        if(AtStation)UpdateStationFollow();
        _sky.StationFocus=AtStation && _inspectStation?_stationSelection:int.MinValue;
        _sky.StationDemo=AtStation?_stationModel:0;
        _sky.StationStyle=_stationStyle;
        _sky.TrackSky(_world,_contactKey,_wideSurvey,_telescope,_magnify);
        _hud.QueueRedraw();
    }
    private void FollowContact(string key)
    {
        int index=_contacts.FindIndex(c=>c.Key==key);
        if(index<0)return;
        _contactKey=key;_contactPage=index/ContactPageSize;
        ResetTelescope(false);
        if(AtStation)FrameHarbour();
    }
    private void StepSurvey(bool landmark)
    {
        long now=_world.Seconds;
        var w=_world;
        long next=w.HasSurvey?w.NextSurveyEvent:long.MaxValue;
        var scout=w.HasSurvey?w.Survey(OrbitalPart.Scout):null;
        var radio=w.HasSurvey?w.Survey(OrbitalPart.Radio):null;
        if(landmark && scout==null && radio!=null)
        {
            w.Paused=true;
            long until=now+40*World.DaySeconds;
            while(next>_world.Seconds && next<=until)
            {
                w.RunTo(next);
                if(w.Survey(OrbitalPart.Scout)!=null || w.SolarStorm || w.NextSurveyEvent>until)break;
                next=w.NextSurveyEvent;
            }
        }
        if(landmark && scout!=null)
        {
            var cleanup=w.Survey(OrbitalPart.Cleaner);
            foreach(long at in new[]{w.StormAt,w.StormEnd,scout.Release,scout.Arrival,radio?.ServiceEnd??0,
                cleanup?.Launch??0,cleanup?.Arrival??0,cleanup?.DeliveredAt??0})
                if(at>now && at<long.MaxValue){next=at;break;}
        }
        if(next<=now || next==long.MaxValue)return;
        _world.Paused=true;
        if(next>w.Seconds)w.RunTo(next);
        _fraction=0;
        _lastYear=w.Reports.Count;_lastEvents=w.Events.Count;
        SkyContact.Collect(w,_contacts);
        var current=w.Survey(OrbitalPart.Scout);
        if(current!=null)
        {
            var focus=next==current.Launch?Kind.Scout:
                next==current.Release || next==current.Arrival?Kind.Probe:
                next==w.StormAt||next==w.StormEnd||next==radio?.ServiceEnd?Kind.Communication:
                w.Survey(OrbitalPart.Cleaner) is {Active:true}?Kind.Cleaner:(Kind?)null;
            if(focus!=null && _contacts.FirstOrDefault(c=>c.Type==focus) is {Key:not null} fresh)
                FollowContact(fresh.Key);
        }
    }
    private void SurveyAction(string action)
    {
        if(action=="start")
        {
            if(_preparingSurvey!=null || !_choosingStart || _world.Seconds!=0)return;
            _surveyHome=Park();_preparingSurvey=Task.Run(PrepareSurvey);return;
        }
        if(action=="home" && IsSurveySample)
        {
            var home=_surveyHome!;
            _sampleSurvey=_surveyWorld=null;_surveyHome=null;_hideHud=false;
            RestoreParked(home);return;
        }
        if(action=="open"){OpenSurvey();return;}
        if(!SurveyOpen)
        {
            if(action.StartsWith("pick-"))OpenSurvey(action[5..]);
            return;
        }
        if(action.StartsWith("pick-"))action=action[5..];
        switch(action)
        {
            case "leave":CloseSurvey();return;
            case "system":CloseSurvey(true);return;
            case "wide":ResetTelescope(true);break;
            case "focus":ResetTelescope(false);if(AtStation)FrameHarbour();break;
            case "next":StepSurvey(false);break;
            case "event":StepSurvey(true);break;
            case "page":_contactPage=(_contactPage+1)%((_contacts.Count+ContactPageSize-1)/ContactPageSize);break;
            case "weather":CloseSurvey();EnterWeather();return;
            default:FollowContact(action);break;
        }
        RefreshScene();
    }
    private bool SurveyKey(InputEventKey k)
    {
        if(_preparingSurvey!=null)
        {
            if(k.Keycode==Key.Escape){_preparingSurvey=null;_surveyHome=null;}
            return true;
        }
        if(_lens!=Lens.None)return false;
        if(!SurveyOpen)
        {
            if(k.Keycode!=Key.I || !CanSurvey || WeatherOpen)return false;
            OpenSurvey();return true;
        }
        switch(k.Keycode)
        {
            case Key.H:_hideHud=!_hideHud;break;
            case Key.I:case Key.Escape:if(_hideHud)_hideHud=false;else CloseSurvey();break;
            case Key.Space:VistaAct("pause");break;
            case Key.Key1:case Key.Key2:case Key.Key3:VistaAct("rate"+(int)(k.Keycode-Key.Key1));break;
            case Key.J:SurveyAction("event");break;
            case Key.F:SurveyAction("focus");break;
            case Key.Home:SurveyAction("wide");break;
            case Key.S when k.CtrlPressed:VistaAct("save");break;
            case Key.F1:VistaAct("prefs");break;
        }
        return true;
    }
    private void MarkSpacecraft(float w,float h)
    {
        if(!SurveyOpen)SkyContact.Collect(_world,_contacts);
        foreach(var craft in _contacts)
        {
            if(!_sky.VisibleContact(craft.Key,out var p))continue;
            if(p.Y<77||p.Y>h-60||_zones.Any(z=>z.Rect.Grow(9).HasPoint(p)))continue;
            bool chart=!SurveyOpen && Chart;
            Color color=craft.Retired?VGold:craft.Powered?VSea:VMist;
            float side=p.X>w*.76f?-1:1;
            if(SurveyOpen && p.X<w*.56f)side=-1;
            float gap=chart?7:18;
            foreach(var sign in new[]{1,-1})
            {
                var direction=new Vector2(side*sign,p.Y>h*.48f?-.82f:.82f).Normalized();
                var tip=p+direction*(chart?60:46);
                var center=tip+new Vector2(56*sign*side,0);
                var box=new Rect2(center-new Vector2(55,15),new(110,30));
                if(box.Position.X<(SurveyOpen||!chart?396:15)||box.End.X>w-15||box.Position.Y<108||box.End.Y>h-102||
                    _zones.Any(z=>z.Rect.Grow(6).Intersects(box)))continue;
                if(chart && Enumerable.Range(0,5).Any(i=>box.Grow(_sky.Radius(i)+10).HasPoint(_sky.Center(i))))continue;
                Stroke(p+direction*gap,tip,new Color(color,.76f));
                Plate(box,new Color("061426d6"),new Color(color,.32f),8);
                Caption(craft.Name,center.X,center.Y,14,color,103,true,true);
                _zones.Add((box,"sv:pick-"+craft.Key));
                break;
            }
        }
    }
    private void DrawSurvey(float w,float h)
    {
        if(_hideHud || _contacts.Count==0)return;
        var c=_contacts.FirstOrDefault(x=>x.Key==_contactKey);
        if(c.Key==null)c=_contacts[0];
        Shade(new(0,0,w,110),false);
        Shade(new(0,0,352,h),true);
        Chip("sv:leave",Landed?"返回地表":"回原镜头",new(24,22,133,42),0,"down");
        Chip("sv:system","星系全景",new(168,22,136,42),0,"system");
        ClockBar(w);
        Chip("save","存档",new(w-269,22,102,42),0,"save");
        if(IsSurveySample)Chip("sv:home","回原世界",new(w-157,22,133,42));
        Caption($"第 {_world.Day} 日   ·   每秒 {Pace[_lensSpeed]*3} 天   ·   空格暂停",w*.5f,86,14,VMist,440,true,true);
        Caption($"在轨追踪     /     {_contacts.Count} 个目标",28,108,17,VGold,264);
        if(_contacts.Count>ContactPageSize)Chip("sv:page","翻页",new(248,90,76,36),0,"",14);
        int limit=Math.Min(_contacts.Count,(_contactPage+1)*ContactPageSize);
        for(int i=_contactPage*ContactPageSize;i<limit;i++)
        {
            var f=_contacts[i];
            float y=134+(i%ContactPageSize)*43;
            Chip("sv:"+f.Key,f.Name,new(24,y,182,37),f.Key==c.Key?VActive:VPlain,"",16);
            Caption(f.Retired?"退役":f.State,217,y+18,14,f.Retired?VGold:VMist,115);
        }
        float bottom=h-78;
        float panel=bottom-222;
        Plate(new(24,panel,368,207),VGlass,VBorder);
        Caption(c.Name,42,panel+33,22,VPaper,230);
        Caption(c.Retired?"停止服务":c.Powered?"供电正常":"暂无供电",320,panel+33,14,c.Powered?VSea:VGold,115,true);
        string location=c.Destination>0?(c.Transit<1?$"飞向{_world.Bodies[c.Destination].Name}   ·   {c.Transit*100:0.0}%":_world.Bodies[c.Destination].Name+"近轨"):_world.Bodies[c.Body].Name+"近轨";
        Caption(location+"   /   "+c.State,42,panel+69,16,VPale,336);
        string effect=c.Type switch {
            Kind.Communication=>$"转发 {_world.SurveySent} 封   ·   送达 {_world.SurveyReceived} 封",
            Kind.Mapping=>$"已经勘图 {_world.ChartedRegions} 个地区",
            Kind.Weather=>_world.WeatherSatellite is {FirstReceived:>0}?"渔港已收到第一份预报":"等待预警到达渔港",
            Kind.Scout=>c.Carrying?"携带探测器，接近目标后释放":"探测器已脱离，可独立跟随",
            Kind.Probe=>"来自探路船   ·   独立绕飞观测",
            Kind.Cleaner=>$"已入库 {_world.Salvaged} 份回收材料",
            Kind.Outpost=>"点「近看目标」查看各舱和补给船",
            Kind.Relay=>c.Powered?"承担当地通信中继":"维护暂停，无法提供通信",_=>"沿原航程运送人员或物资"};
        Caption(effect,42,panel+102,15,VSea,330);
        Stroke(new(42,panel+127),new(372,panel+127),VBorder);
        Caption("来源   "+c.Origin,42,panel+150,14,VMist,326);
        Caption(_world.HasSurvey?$"巡天支出 {_world.SurveyCost} 份材料   ·   回收 {_world.Salvaged} 份":"旧航程沿用原账本",42,panel+181,14,VMist,331);
        if(_world.HasSurvey)
        {
            if(_world.SolarStorm)Caption("太阳风暴    ·    受影响设备暂停服务",w*.59f,131,19,VGold,535,true,true);
            if(!_wideSurvey && _world.SurveyHistory.LastOrDefault() is {} e)
                Caption(e.Text,w*.64f,bottom-41,16,VPale,w-475,true,true);
        }
        Chip("sv:wide","查看全景",new(w-172,113,148,41),_wideSurvey?VActive:0);
        Chip("sv:focus","近看目标",new(w-172,163,148,41),_wideSurvey?0:VActive);
        if(c.Type==Kind.Weather && CanWatchWeather)Chip("sv:weather","去看渔港",new(w-172,213,148,41));
        if(_world.HasSurvey && _world.NextSurveyEvent<long.MaxValue)
        {
            Chip("sv:event","下一关键事件   J",new(24,bottom,189,48),VLight,"watch",16);
            Chip("sv:next","逐项推进",new(224,bottom,150,48));
        }
        if(_wideSurvey)MarkSpacecraft(w,h);
        Caption("点航天器跟随    ·    拖动环绕    ·    滚轮缩放    ·    H 隐藏界面",w-333,bottom+24,15,VMist,602,true,true);
        if(_lens!=Lens.None){_zones.Clear();DrawSheet(w,h);}
    }
}
