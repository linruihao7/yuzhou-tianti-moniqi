using Cosmos.Core;
using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

public partial class Main
{
    private sealed record BayPair(World Online,World Quiet,Parked Home)
    {
        public SaveSlot?[] Saved {get;}=new SaveSlot?[2];
        public int Side(World w)=>w==Online?0:w==Quiet?1:-1;
    }
    private BayPair? _weatherPair;
    private BayPair? ActiveBay=>_weatherPair is {} pair && pair.Side(_world)>=0?pair:null;
    private Task<BayPair>? _preparingWeather;
    private World? _watchingWeather;
    private WeatherView _weatherView;
    private Vector2 _weatherSpin;
    private float _weatherZoom=1;
    private bool _whyWeather;
    private int _savedWeatherSpeed;
    private World? _weatherHarbour;
    private bool WeatherOpen=>_watchingWeather==_world && _world.WeatherSatellite!=null;
    private bool CanWatchWeather=>_world.HasOrbital && !Tracking && _world.WeatherSatellite!=null && (!_world.HasSurvey||_world.WeatherCollectedAt==0);
    private static BayPair PrepareWeather(Parked home)
    {
        // No set-piece vehicle. Re-run a normal, unedited game up to the first order.
        var a=new World(20261212,CivSettings.Partnership.Extend());
        for(int i=0;i<750 && !a.Geological && a.WeatherSatellite==null;i++)a.FinishYear();
        if(a.WeatherSatellite==null)throw new InvalidOperationException(a.WeatherReason);
        var b=Timeline.Copy(a);
        a.Paused=b.Paused=true;
        if(b.PreviewPort(PortControl.Weather,false) is not {} p || !b.Confirm(p))
            throw new InvalidOperationException("无法建立下传对照");
        return new(a,b,home);
    }
    private void ReadyWeather()
    {
        if(_preparingWeather is not {IsCompleted:true} task)return;
        _preparingWeather=null;
        if(!task.IsCompletedSuccessfully){Tell("白湾计划暂缓 · "+task.Exception?.GetBaseException().Message);return;}
        if(task.Result.Home.World!=_world)return;
        _weatherPair=task.Result;
        SwitchWeather(0,true);
    }
    private void SwitchWeather(int side,bool start=false)
    {
        if(_weatherPair is not {} pair)return;
        var other=side==0?pair.Online:pair.Quiet;
        if(!start)
        {
            if(ActiveBay==null || _world==other)return;
            pair.Saved[1-side]=_activeSlot;
            other.RunTo(_world.Seconds);
        }
        other.Paused=true;
        var oldView=_weatherView;
        var oldSpin=_weatherSpin;
        float oldZoom=_weatherZoom;
        SetChapterWorld(other,new("白湾的第一颗气象卫星",1,other.Settings),pair.Saved[side],null);
        _body=2;_surface=true;_region[2]=other.WeatherSatellite!.Order.Source.Region;
        _watchingWeather=null;
        SyncVista();
        EnterWeather();
        if(!start){_weatherView=oldView;_weatherSpin=oldSpin;_weatherZoom=oldZoom;}
        RefreshScene();
    }
    private void EnterWeather()
    {
        if(!CanWatchWeather)return;
        _savedWeatherSpeed=_lensSpeed;
        _watchingWeather=_world;_world.Paused=true;
        _weatherHarbour=null;
        _lens=Lens.None;_hideHud=_whyWeather=false;
        _lensSpeed=0;_bulletinLife=0;
        _follow=_pickedPerson=-1;
        ChangeShot(_world.WeatherSatellite!.Cancelled?WeatherView.Shore:WeatherView.Chase);
        RefreshScene();
    }
    private void ChangeShot(WeatherView view)
    {
        _weatherView=view;
        _weatherSpin=view switch {WeatherView.Horizon=>Vector2.Zero,WeatherView.Delivery=>new(-.56f,-.11f),
            WeatherView.Overview=>new(.12f,-.22f),_=>new(-.48f,0)};
        _weatherZoom=1;
    }
    private void LeaveWeather(bool harbour=false)
    {
        _world.Paused=true;
        _watchingWeather=null;_hideHud=false;_lens=Lens.None;
        _lensSpeed=_savedWeatherSpeed;
        if(harbour)
        {
            _body=_seenBody=2;_surface=true;
            _weatherHarbour=_world;
            SelectSite(_world.WeatherSatellite!.Order.Source.Region);
            _scaleLand=_targetLand=2.38f;
            _where=_look=_land.FisheryFocus(Area);
            _newHere=false;_bulletinLife=0;
        }
        RefreshScene();
    }
    private void WeatherAction(string action)
    {
        if(action=="start")
        {
            if(_preparingWeather!=null || !_choosingStart || _world.Seconds!=0)return;
            var home=Park();
            _preparingWeather=Task.Run(()=>PrepareWeather(home));
            return;
        }
        if(action=="return" && ActiveBay is {} story)
        {
            _watchingWeather=null;_weatherPair=null;
            RestoreParked(story.Home);
            return;
        }
        if(action=="open"){EnterWeather();return;}
        if(action=="dismiss"){_weatherHarbour=null;return;}
        if(action=="compare" && ActiveBay is {} current)
        {
            SwitchWeather(1-current.Side(_world));
            LeaveWeather(true);
            return;
        }
        if(action=="catch" && _world.WeatherSatellite is {} forecast)
        {
            if(forecast.NextFishing>_world.Seconds && forecast.NextFishing<long.MaxValue)
            {
                _world.Paused=true;
                _world.RunTo(forecast.NextFishing);
                _fraction=0;
            }
            LeaveWeather(true);return;
        }
        if(!WeatherOpen || _world.WeatherSatellite is not {} m)return;
        switch(action)
        {
            case "leave":LeaveWeather();return;
            case "port":LeaveWeather(true);return;
            case "A":SwitchWeather(0);return;
            case "B":SwitchWeather(1);return;
            case "why":_whyWeather=!_whyWeather;break;
            case "pad":ChangeShot(WeatherView.Shore);break;
            case "sky":ChangeShot(WeatherView.Horizon);break;
            case "body":ChangeShot(WeatherView.Chase);break;
            case "globe":ChangeShot(WeatherView.Overview);break;
            case "truck":ChangeShot(WeatherView.Delivery);_whyWeather=true;break;
            case "stage":ChangeShot(WeatherView.Booster);break;
            case "link":
                if(ActiveBay==null && _world.PreviewPort(PortControl.Weather,!_world.WeatherLink) is {} edit)
                    _world.Confirm(edit);
                break;
            case "next":
                long target=_world.NextWeatherEvent;
                if(target>_world.Seconds && target<long.MaxValue)
                {
                    _world.Paused=true;_world.RunTo(target);_fraction=0;
                    if(_weatherView==WeatherView.Delivery && m.Loaded>0 ||
                       _weatherView==WeatherView.Booster && (m.Recovered||m.Lost))ChangeShot(WeatherView.Chase);
                }
                break;
        }
        RefreshScene();
    }
    private bool WeatherKey(InputEventKey key)
    {
        if(_preparingWeather!=null)
        {
            if(key.Keycode==Key.Escape)_preparingWeather=null;
            return true;
        }
        if(_lens==Lens.None && key.Keycode==Key.O && CanWatchWeather)
        {
            if(WeatherOpen)LeaveWeather();else EnterWeather();
            return true;
        }
        if(!WeatherOpen || _lens!=Lens.None)return false;
        switch(key.Keycode)
        {
            case Key.H:_hideHud=!_hideHud;break;
            case Key.Escape:if(_hideHud)_hideHud=false;else if(_whyWeather)_whyWeather=false;else LeaveWeather();break;
            case Key.Space:VistaAct("pause");break;
            case Key.Key1:case Key.Key2:case Key.Key3:VistaAct("rate"+(int)(key.Keycode-Key.Key1));break;
            case Key.J:WeatherAction("next");break;
            case Key.Home:case Key.F:WeatherAction("body");break;
            case Key.Tab:WeatherAction("port");break;
            case Key.S when key.CtrlPressed:VistaAct("save");break;
            case Key.F1:VistaAct("prefs");break;
        }
        return true;
    }
    private void ChooseVehicle(Vector2 pixel)
    {
        switch(_sky.WeatherPick(pixel))
        {
            case OrbitalPart.Truck:WeatherAction("truck");break;
            case OrbitalPart.Stand:WeatherAction("pad");break;
            case OrbitalPart.Carrier when _world.WeatherSatellite!.Split>0:WeatherAction("stage");break;
            case null:break;
            default:WeatherAction("body");break;
        }
    }
    private void WeatherNotice(float w,float h)
    {
        if(_world.WeatherSatellite is not {} m || !Landed || Planet!=2)return;
        if(_weatherHarbour!=_world)
        {
            if(m.Orbit==0 && !m.Cancelled && !_world.Paused)
                Caption("白湾正在准备发射，按 O 跟随",w-477,102,15,VSea,265,false,true);
            return;
        }
        float y=85;
        Plate(new(24,y,374,155),VGlass,VBorder,14);
        Caption(_world.WeatherLink?"气象站在线   /   渔港":"下传中断   /   渔港",42,y+25,17,VGold,283);
        Chip("wx:dismiss","",new(353,y+7,37,35),VPlain,"close");
        bool settled=m.LastFishing>0 && m.LastFishing>=m.Decision;
        string outcome=settled?$"出海 {m.LastSailed} 艘    海况风险 {m.LastRisk} / 100":
            m.Decision==0?"等待船队安排出海":m.Sheltered?$"收到大风预警，{m.HeldBoats} 艘渔船留港":
            m.KnownAt!=m.Observed?"未收到新预警，保持原出航计划":"渔港按海况预报安排出海";
        Caption(outcome,42,y+56,16,VPale,338);
        Caption($"累计受损 {m.DamagedBoats} 艘   ·   修船已用 {m.RepairCost} 份材料",42,y+85,15,VMist,331);
        var boat=_land.FishingBoat(m.Order.Source.Region);
        var marker=MapPoint(boat);
        if(boat!=Vector2.Zero && marker.X>140 && marker.X<w-130 && marker.Y>206 && marker.Y<h-107)
        {
            string label=_world.Regions(2)[m.Order.Source.Region].Name+"船队";
            Plate(new(marker.X-67,marker.Y-104,134,33),VGlass,VBorder);
            Caption(label,marker.X,marker.Y-88,14,VGold,122,true);
            Stroke(new(marker.X,marker.Y-71),new(marker.X,marker.Y-59),VGold);
        }
        if(m.NextFishing<long.MaxValue)Chip("wx:catch","看到出海结果",new(40,y+104,151,38),VActive);
        if(ActiveBay is {} sample)Chip("wx:compare",sample.Online==_world?"看 B 断链":"看 A 接收",new(203,y+104,173,38),VLight);
    }
    private void DrawWeather(float w,float h)
    {
        if(_hideHud || _world.WeatherSatellite is not {} m)return;
        var sample=ActiveBay;
        Shade(new(0,0,w,111),false);
        Chip("wx:leave",Landed?"回到地面":"回原镜头",new(24,22,123,42),0,"down");
        if(sample!=null)
        {
            Chip("wx:A","A  接收",new(157,22,96,42),sample.Online==_world?VActive:0);
            Chip("wx:B","B  断链",new(261,22,96,42),sample.Quiet==_world?VActive:0);
            Chip("wx:return","回原世界",new(w-154,22,130,42));
        }
        else if(!m.Retired)Chip("wx:link",_world.WeatherLink?"关掉下传站":"恢复下传站",new(157,22,164,42),_world.WeatherLink?0:VActive);
        ClockBar(w);
        Chip("save","存档",new(w-263,22,98,42),0,"save");
        string stamp=$"第 {_world.Day} 日   ·   慢看   每秒 {Pace[_lensSpeed]} 天";
        Caption(stamp,w/2,84,14,VMist,427,true,true);
        float bottom=h-82;
        float panel=_whyWeather?405:178;
        float y=bottom-panel-16;
        float left=25;
        Plate(new(left,y,368,panel),new("071522e7"),VBorder,15);
        Caption("白湾   /   第一颗气象卫星",left+18,y+24,14,VGold,246);
        Chip("wx:why",_whyWeather?"收起":"查履历",new(left+257,y+9,99,33),VActive,"",14);
        string state=_weatherView switch {WeatherView.Delivery=>"运送星体组件",WeatherView.Shore=>"白湾发射场",WeatherView.Horizon=>"海岸仰望",
            WeatherView.Booster=>"分离的助推级",WeatherView.Overview=>"岬海全景",_=>m.Status};
        Caption(state,left+18,y+62,23,VPaper,329);
        string known=m.Retired?"载荷已停机，可继续查看履历":
            m.LastFishing>0 && m.LastFishing>=m.Decision && m.Decision>=m.Observed?$"本季出海 {m.LastSailed} 艘  ·  累计受损 {m.DamagedBoats} 艘":
            m.Decision>0 && m.Decision>=m.Observed?(m.Sheltered?$"收到大风预警，{m.HeldBoats} 艘渔船留港":m.Received>0?"渔港按预报安排出航":"没有新预报，按原计划出海"):
            m.Received>0?"海况已送达，等待渔港决定":m.Observed>0?"已观测海况，渔港还没有收到":m.Orbit>0?"要等飞过白湾上空才能观测":
            m.Loaded>0?"白湾需要在出航前获知海况":$"工厂调出 {m.Cost} 份材料，送往海岸";
        Caption(m.Cancelled?_world.WeatherReason:known,left+18,y+99,15,VPale,331);
        string due=_world.NextWeatherEvent==long.MaxValue?"本次任务已结束":$"下个节点还有 {Math.Max(0,(_world.NextWeatherEvent-_world.Seconds)/(double)World.DaySeconds):0.##} 天";
        Caption(due,left+18,y+132,15,VMist,329);
        Caption((_world.WeatherLink?"下传站在线":"下传站关闭")+(m.Orbit>0?m.Powered&&!_world.WeatherOffline?"   ·   供电正常":"   ·   供电中断":""),left+18,y+157,14,VSea,320);
        if(_whyWeather)
        {
            Stroke(new(left+18,y+185),new(left+350,y+185),VBorder);
            Caption(_world.PortName(m.Order.Source)+"   ·   城址 "+m.Order.Source.Town+"   ·   货批 "+m.Order.Batch,left+18,y+209,14,VMist,331);
            Caption($"运载器 {m.Order.Vessel.Serial}    航次 {m.Order.Sortie}    材料 {m.Cost}    返厂 {m.Returned}",left+18,y+236,14,VPale,331);
            float line=y+266;
            foreach(var item in _world.WeatherHistory.Where(e=>e.Batch==m.Order.Batch).TakeLast(3))
            {
                string note=$"+{(item.At-m.Order.Ordered)/(double)World.DaySeconds:0.#} 日   "+item.Text;
                int splitAt=Math.Min(22,note.Length);
                Caption(note[..splitAt],left+18,line,14,VSea,335);
                if(splitAt<note.Length)Caption(note[splitAt..],left+18,line+20,14,VPale,331);
                line+=47;
            }
        }
        float right=w-176;
        void Shot(string key,string label,int row,WeatherView mode)=>
            Chip("wx:"+key,label,new(right,bottom-57-row*49,150,41),_weatherView==mode?VActive:0);
        Shot("pad","发射场",3,WeatherView.Shore);
        Shot("sky","海岸仰望",2,WeatherView.Horizon);
        Shot("globe","行星全景",1,WeatherView.Overview);
        Shot("body",m.Orbit>0?"跟随卫星":"跟随火箭",0,WeatherView.Chase);
        if(m.Split>0 && !m.Recovered && !m.Lost)Shot("stage","看助推级",4,WeatherView.Booster);
        else if(m.Launch==0 && !m.Cancelled)Shot("truck","跟随货车",4,WeatherView.Delivery);
        if(_world.NextWeatherEvent!=long.MaxValue)Chip("wx:next","等到下一件事   J",new(25,bottom,213,51),VLight,"watch",16);
        if(m.NextFishing<long.MaxValue && m.NextFishing==_world.NextWeatherEvent)
            Chip("wx:catch","去渔港看出海结果",new(408,bottom,193,51),VActive);
        Chip("wx:port","回渔港",new(248,bottom,145,51),0,"down",16);
        Caption("拖动环绕    ·    滚轮靠近    ·    H 隐藏    ·    空格暂停",w-28-288,bottom+27,15,VMist,565,true,true);
        if(_lens!=Lens.None){_zones.Clear();DrawSheet(w,h);}
    }
}


