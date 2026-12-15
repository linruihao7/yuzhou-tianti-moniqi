using Cosmos.Core;
using Godot;
using System;
using System.Linq;

public partial class Main
{
    private static readonly string[] StationStyles=["工业桁架","科研长臂","生态温室","贸易集散","自动化","先进工程"];
    private static readonly string[] StationLevels=["建设中","单舱实验站","组合站","综合站","旋转居住站","环形太空港","轨道城市"];
    private static readonly string[] StationBranches=["按时供货","错过窗口","停止供货","从立项看"];
    private static string PhaseName(StationPhase phase)=>phase switch {
        StationPhase.Reserved=>"等候发运",StationPhase.Loading=>"工厂装船",StationPhase.Outbound=>"在途",
        StationPhase.Queued=>"等待泊位",StationPhase.Approach=>"接近",StationPhase.Aligning=>"对准泊位",
        StationPhase.Locked=>"已锁定",StationPhase.Unloading=>"卸货",StationPhase.Departing=>"脱离",
        StationPhase.Returning=>"返航",StationPhase.Home=>"回港",_=>"已撤单"};
    private static string CabinState(StationModule m)=>m.Disconnected?"隔离":m.Damaged?"损坏":m.Stage switch {
        StationStage.Empty=>"空接口",StationStage.Stored=>"等安装",StationStage.Extending=>"伸臂",
        StationStage.Aligning=>"对位",StationStage.Fastening=>"紧固",StationStage.Testing=>"试运行",
        StationStage.Online=>m.Powered?"运行":"断电",StationStage.Sealed=>"封舱",_=>"停用"};
    private static string CrewWhere(StationWorker p)=>p.Location switch {
        StationLocation.Outbound=>"接驳中",StationLocation.OnDuty=>"在岗",StationLocation.Returning=>"返航",
        _=>p.Returned>0?"已返乡":"在家"};
    private string StationCargoName(StationTrip t)=>t.Kind switch {
        StationCargo.Module=>Port.Part(t.Part).Name,StationCargo.Crew=>"换班",StationCargo.Supply=>"补给",
        StationCargo.Repair=>"维修",_=>"撤离"};
    private string TripTime(long due)=>due<=_world.Seconds || due==long.MaxValue?"待排期":
        due-_world.Seconds<World.DaySeconds?"今天":$"约 {Math.Ceiling((due-_world.Seconds)/(double)World.DaySeconds)} 天后";
    private void DrawStation(float w,float h)
    {
        if(_hideHud)return;
        var s=Port;
        Shade(new(0,0,w,162),false);Shade(new(0,0,443,h),true);
        if(_stationModel>0)
        {
            Chip("st:frame","返回在建站",new(24,24,158,44),VActive,"down",15);
            Caption($"造型预览     /     {_stationModel} 级  {StationLevels[_stationModel]}",216,46,21,VPaper,440);
            Caption(_stationModel>=4?"后续规划模型   ·   暂无服务":"独立样件   ·   不写入当前历史",216,82,15,VGold,433);
            Chip("st:style",StationStyles[_stationStyle]+"  ›",new(w-378,24,181,44));
            Chip("st:level","下一级  ›",new(w-181,24,157,44),VLight);
            Caption("拖动环绕    ·    滚轮缩放    ·    H 隐藏界面",w*.5f,h-38,16,VPale,501,true,true);
            return;
        }
        Chip("st:all","在轨目标",new(24,22,132,42),0,"down",15);
        Chip("st:system","星系全景",new(166,22,132,42),0,"system",15);
        ClockBar(w);
        Chip("save","存档",new(w-271,22,103,42),0,"save");
        Chip(IsStationStory?"st:home":"st:back",IsStationStory?"回原世界":"回原镜头",new(w-157,22,133,42));
        if(IsStationStory)
        {
            float baseX=(w+326)/2-256;
            for(int j=0;j<4;j++)Chip("st:branch"+j,StationBranches[j],new(baseX+j*129,82,121,37),
                j==HarbourSide?VActive:0,"",14);
        }
        Caption(TownTitle(_world,s.Source)+"一号站",28,103,24,VPaper,211);
        Caption(s.Abandoned?"封存留轨":StationLevels[s.Level],289,103,15,s.Abandoned?VGold:VSea,110,true);
        Caption($"泊位 {s.Berths}    ·    在岗 {s.OnDuty} 人    ·    口粮 {s.Food}    ·    备件 {s.Spares}",29,139,14,VPale,326);
        for(int k=0;k<3;k++)Chip("st:tab"+k,k==0?"舱段":k==1?"到港船":"轮班",new(24+k*110,165,105,34),k==_stationPage?VActive:0,"",15);
        float y=210;
        void Row(int id,string title,string state,bool good)
        {
            Chip("st:part"+id,title,new(24,y,193,31),id==_stationSelection?VActive:VPlain,"",15);
            Caption(state,230,y+16,14,good?VSea:VGold,121,false,true);
            y+=33;
        }
        if(_stationBook)DrawStationLedger();
        else if(_stationPage==0)
        {
            foreach(var part in s.Modules)
                Row((int)part.Part,$"0{part.Socket+1}    {part.Name}",CabinState(part),part.Active);
        }
        else if(_stationPage==1)
        {
            foreach(var t in s.Trips.OrderByDescending(t=>t.Active).ThenByDescending(t=>t.Id).Take(7))
                Row(StationKit.ShipId(t.Id),$"船次 {t.Id}   {StationCargoName(t)}",PhaseName(t.Phase),t.Delivered>0);
        }
        else
        {
            foreach(var p in s.Crew.OrderByDescending(p=>p.Returned==0).ThenByDescending(p=>p.Departed).DistinctBy(p=>p.PersonId).Take(6))
                Row(StationKit.WorkerId(p.PersonId),p.Name+"   "+s.Part(p.Part).Name,CrewWhere(p),p.Location==StationLocation.OnDuty);
            if(s.Crew.Count==0)Caption("生活舱尚未接收班组",36,236,15,VMist,291);
        }
        float tray=h-260;
        var m=SelectedModule;var trip=PartFlight;var worker=StationPerson;
        Plate(new(24,tray,342,169),VGlass,VBorder);
        Caption(worker?.Name??(SelectedDockTrip!=null?"船次 "+trip?.Id+"   ·   "+StationCargoName(trip!):m.Name),42,tray+28,21,VPaper,207);
        var status=worker!=null?CrewWhere(worker):SelectedDockTrip!=null?PhaseName(trip!.Phase):CabinState(m);
        Caption(status,300,tray+28,15,m.Active?VSea:VGold,115,true);
        string from=trip!=null?TownTitle(_world,trip.Source):TownTitle(_world,s.Source);
        string info=worker!=null?$"家乡 {TownTitle(_world,worker.Home==s.Source.Town?s.Source:s.Partner)}    ·    岗位 {s.Part(worker.Part).Name}":
            trip==null?$"接头 {m.Socket+1}    ·    等待工厂排产":$"{from}    ·    订单 {trip.OrderId}    ·    货批 {trip.Manifest.Batch}";
        Caption(info,42,tray+62,15,VPale,304);
        string detail=worker!=null?$"居民 {worker.PersonId}    ·    站内 {s.OnDuty} 人    在途 {s.InTransit} 人":
            m.Active?$"用电 {m.Draw}    散热 {m.Heat}    可用容量 {m.Capacity}    产出 {m.Output}":
            trip==null?"暂无在途货物":trip.Delivered>0?$"已交付 {m.Material} 份    ·    检修 {m.RepairCount} 次":
            trip.Phase==StationPhase.Cancelled?"已撤单，预留解除":$"{PhaseName(trip.Phase)}    ·    载货 {trip.Cargo}    ·    {TripTime(trip.Due)}";
        Caption(detail,42,tray+91,14,VMist,308);
        if(worker!=null)
            Chip("st:family","去看家门",new(39,tray+114,143,39),VActive);
        else if(trip!=null)
            Chip("st:factory","追到工厂",new(39,tray+114,143,39),VActive);
        if(worker==null && trip is {Active:true,Delivered:0})
            Chip("st:ship","跟随货船",new(193,tray+114,156,39),0);
        else if(worker==null && CanIsolate(m))
            Chip("st:isolate",m.Disconnected?"恢复管路":"隔离此舱",new(193,tray+114,156,39));
        else Chip("st:focus","近看位置",new(193,tray+114,156,39));
        Chip("st:jump","下一关键事件   J",new(24,h-74,193,47),VLight,"watch",16);
        Chip("st:step","逐项推进",new(228,h-74,138,47));
        Chip("st:frame","全站   Home",new(w-162,144,138,37),_inspectStation?0:VActive,"",14);
        Chip("st:design","六级造型",new(w-162,190,138,37),0,"",14);
        Chip("st:book",_stationBook?"返回清单":"出资与运行",new(w-162,236,138,37),_stationBook?VActive:0,"",14);
        if(!IsStationStory || s.Abandoned)
            Chip("st:supply",s.Supply==StationSupply.Stopped?"恢复供货":"停止供货",new(w-162,282,138,37),0,"",14);
        if(IsStationStory)Chip("st:replay","重看故事",new(w-162,s.Abandoned?328:282,138,37),0,"",14);
        DrawDockNews(w,h);
        if(_lens!=Lens.None){_zones.Clear();DrawSheet(w,h);}
    }

    private void DrawStationLedger()
    {
        var s=Port;
        void Line(int i,string label,string text)
        {
            Caption(label,35,226+i*33,14,VMist,112);
            Caption(text,153,226+i*33,15,i==6?VGold:VPaper,206);
        }
        Line(0,"材料出资",TownTitle(_world,s.Source)+" "+s.OwnerPaid+"    "+TownTitle(_world,s.Partner)+" "+s.PartnerPaid);
        Line(1,"安装与备料",$"已装 {s.Installed}   待装 {s.Stored}   备件 {s.Spares}");
        Line(2,"供电与热量",$"用电 {s.Power}   散热 {s.Heat}   储能 {s.Battery}");
        Line(3,"科研与观测",$"实验 {s.Research}   观测 {s.Observations}");
        Line(4,"通信与货运",$"转发 {s.Signals}   转运 {s.Throughput}");
        Line(5,"人员去向",$"通勤 {s.InTransit}   换班 {s.Rotations} 次");
        Line(6,"原有中继",_world.Station(s.Source.Planet).Visible?
            _world.Station(s.Source.Planet).Active?"独立维护   ·   在线":"保留旧站   ·   离线":"两站分别立项");
    }

    private void DrawDockNews(float w,float h)
    {
        var s=Port;var t=PartFlight;var m=SelectedModule;
        float x=(w+351)*.5f;
        string head=StationPerson is {} worker?worker.Name+"   ·   "+CrewWhere(worker):
            s.Abandoned?"最后一班人已撤离，站体留在原轨道":
            s.Supply==StationSupply.Stopped?"停止供货   ·   "+(s.Conserving?"已暂停非必要服务":"优先消耗站内储备"):
            t is {Missed:>0,Phase:StationPhase.Reserved}?$"{m.Name}错过发射窗口   ·   {TripTime(t.Window)}再发":
            t is {Active:true,Delivered:0}?$"{StationCargoName(t)}   ·   {PhaseName(t.Phase)}   ·   {TripTime(t.Due)}":
            m.Active?m.Name+"已投入使用":m.Name+"   ·   "+CabinState(m);
        string story=t is {Missed:>0,Phase:StationPhase.Reserved} && s.Supply==StationSupply.Delayed?
            "第三段还在地面。点「追到工厂」查看货单，或按 J 等补发。":_world.StationReason;
        if(!s.Abandoned && s.Supply!=StationSupply.Stopped && m.Active &&
           m.Part is StationPart.Laboratory or StationPart.Telescope or StationPart.Antenna &&
           s.Reports.LastOrDefault() is {} msg)
        {
            bool certified=m.Part==StationPart.Laboratory;
            var received=certified?s.LastCertificate:s.LastFix;
            story=msg.Failure.Length>0?msg.Failure:msg.InTransit?"测量已发出，母港仍在等待，暂不能提前备货。":
                msg.Received!=0 && msg.Decoded==0?"母港已收报，等待解译。":
                received>0 && _world.Seconds-received<=48*World.DaySeconds?
                    certified?"母港收到了合格报告，维修备料从四天缩到两天。":"母港取得最新测距，补给备货从四天缩到两天。":
                "母港暂无有效报告，仍按四天备货。";
        }
        var width=Math.Min(755,w-405);
        Plate(new(x-width/2,h-120,width,92),new Color("06131ce8"),VBorder,14);
        Caption(head,x,h-91,19,VGold,width-36,true);
        Caption(story,x,h-55,15,VPale,width-28,true);
        Caption($"开工后第 {1+(_world.Seconds-s.ProposedAt)/World.DaySeconds} 天     ·     每秒 {Pace[_lensSpeed]} 天     ·     拖动环绕     H 隐藏",x,h-141,14,VMist,width-12,true,true);
    }

    private void DrawStationReturn(float w,float h)
    {
        if(Landed && (_groundOrder!=null || _groundCrew))
        {
            var t=_groundOrder;
            var origin=_groundCrew?(StationPerson?.Home==Port.Partner.Town?Port.Partner:Port.Source):t!.Source;
            var point=MapPoint(SourcePoint(origin,_groundCrew));
            var pos=new Vector2(Mathf.Clamp(point.X,219,w-219),Mathf.Clamp(point.Y-100,201,h-218));
            string office=_groundCrew?"家门":_towns.FieldAt(origin.Town==Port.Source.Town?Port.Owner:Port.Ally,origin.Region,4)!=null?"装配与转运枢纽":"城内工坊";
            if(Planet==origin.Planet && point.X>0 && point.X<w && point.Y>0 && point.Y<h)
            {
                Stroke(point,pos+new Vector2(0,31),VGold);
                _hud.DrawCircle(point,4,VGold);
                Plate(new(pos-new Vector2(157,29),new Vector2(314,58)),VGlass,VBorder);
                Caption(TownTitle(_world,origin)+"   ·   "+office,pos.X,pos.Y-10,16,VPaper,295,true);
                Caption(_groundCrew?StationPerson?.Name+"   ·   "+CrewWhere(StationPerson!):
                    $"订单 {t!.OrderId}    货批 {t.Manifest.Batch}    {StationCargoName(t)}    {PhaseName(t.Phase)}",pos.X,pos.Y+12,13,VSea,298,true);
            }
        }
        float y=Landed?135:CanWatchWeather?180:130;
        if(IsSurveySample || ActiveBay!=null)y+=52;
        Chip("st:return",_groundOrder!=null||_groundCrew?"回原舱口    U":"空间站    U",new(w-200,y,176,41),VActive,"system",15);
        if(IsStationStory)Chip("st:home","回原世界",new(w-200,y+48,176,41));
    }
}
