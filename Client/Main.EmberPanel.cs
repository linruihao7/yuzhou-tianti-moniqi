using Cosmos.Core;
using Godot;
using System;
using System.Linq;
using EP=EmberKit.Part;
using EV=EmberKit.View;

public partial class Main
{
    private static readonly string[] EmberTabs=["焦点","集光","方舟","旧港","议会","殖地","来信","年表"];
    private static readonly string[] EmberPhases=["待命","预留","装船","发射","航行","进港","锁定","卸载","拼装","试运转","返航","已抵达","失联"];
    private static readonly string[] EmberWays=["自主决议","建戴森群","向外移民","双线发展","不再扩张"];
    private static readonly string[] EmberLegacies=["由后代选择","保护原状","拆解回收","恢复运营"];
    private static readonly string[] EmberScales=["恒星际","恒星系","轨道","近景","地表"];
    private static readonly int[] EmberYears=[1,10,50,100,250,500,1000];
    private int EmberNextYear=>EmberYears.FirstOrDefault(y=>_world.Seconds<Beacon.Start+y*World.YearSeconds);
    private string EmberDate(long t)
    {
        if(t<=0||t==long.MaxValue)return "尚未发生";
        long day=(t-Beacon.Start)/World.DaySeconds;
        return day<0?$"立项前 {(-day+364)/365} 年":$"{day/365} 年 {day%365+1} 日";
    }
    private void EmRow(int row,string left,string right,Color? ink=null)
    {
        float y=257+row*32;
        Caption(left,34,y,14,VMist,117);
        Caption(right,155,y,16,ink??VPale,190);
    }
    private void EmNote(int row,string info,Color? ink=null)=>Caption(info,34,257+row*32,15,ink??VPale,309);
    private void EmButton(string key,string label,int col,int row,bool on=false)
        =>Chip("em:"+key,label,new(32+col*160,446+row*42,151,36),on?VActive:0,"",14);
    private void EmVisit(EP part,string label,int col,int row,int index=0,EV eye=EV.Close)
        =>EmButton($"go/{eye}/{part}/{index}",label,col,row,_emberLens.Eye==eye&&_emberLens.Part==part&&_emberLens.Index==index);
    private void EmToggle(EmberControl c,string label,bool on,int col,int row)
        {
        if(_world.CanSetEmber(c,on?0:1))EmButton($"set/{c}/{(on?0:1)}",label+(on?"  开":"  关"),col,row,on);
        else Caption(label+"  已结束",37+col*160,464+row*42,14,VMist,148);
    }
    private void EmMore(string label,int col=1,int row=2)=>EmButton("more",_emberDetail?"返回概览":label,col,row,_emberDetail);
    private void DrawEmber(float w,float h)
    {
        if(_hideHud&&_lens==Lens.None)return;
        var p=Beacon;
        Shade(new(0,0,w,128),false);Shade(new(0,0,390,h),true);
        Chip("em:chart","母星星图",new(19,22,137,42),0,"system");
        Chip("em:follow",_emberFollow?"停止跟随":"跟随作业   F",new(165,22,151,42),_emberFollow?VActive:0);
        ClockBar(w);
        Chip("save","存档",new(w-267,22,101,42),0,"save");
        Chip("em:exit",EmberExample?"回原世界":"结束观察",new(w-153,22,133,42));
        if(EmberExample)
        {
            Plate(new(w-557,80,537,49),VGlass,VBorder,12);
            for(int i=0;i<5;i++)Chip("em:line/"+i,EmberLines[i]+(_emberTracks![i].Changed?" *":""),new(w-551+106*i,86,101,37),i==EmberSide?VLight:VPlain,"",14);
        }
        Plate(new(17,81,342,502),new Color("071622ef"),new Color("81c8c84b"),16);
        Caption("故港纪年   /   "+EmberDate(_world.Seconds),34,110,19,VPaper,307);
        Caption(EmberLineName+"    ·    "+EmberScales[(int)_emberLens.Eye]+"视角",34,140,14,VSea,307);
        for(int i=0;i<8;i++)
            Chip("em:tab/"+i,EmberTabs[i],new(32+i%4*79,160+i/4*38,74,33),i==(int)_emberPage?VActive:0,"",14);
        switch(_emberPage)
        {
            case EmberPage.Solar:EmSolar();break;
            case EmberPage.Voyage:EmVoyage();break;
            case EmberPage.Legacy:EmLegacy();break;
            case EmberPage.Colony:EmColony();break;
            case EmberPage.Messages:EmMessages();break;
            case EmberPage.Council:EmCouncil();break;
            case EmberPage.Record:EmRecord();break;
            default:EmOverview();break;
        }
        float y=EmberExample?146:86;
        void Route(int i,string key,string name,bool on=false)=>Chip("em:"+key,name,new(w-166,y+i*44,146,37),on?VActive:0,"",14);
        var l=_emberLens;
        Route(0,"go/Galaxy/Star","恒星际",l.Eye==EV.Galaxy);
        Route(1,"go/System/Star","母星系",l.Eye==EV.System&&l.Index==0);
        Route(2,"go/Orbit/Home","近地轨道",l.Eye==EV.Orbit);
        Route(3,"go/Ground/Home","故港地表",l.Eye==EV.Ground&&l.Part==EP.Home);
        Route(4,"guides",_emberGuides?"关闭航路   G":"显示航路   G",_emberGuides);
        if(_emberStack.Count>0)Route(5,"back","返回上个机位");
        bool busy=_emberUntil>0;
        Chip(busy?"em:stop":"em:next",busy?"停止推进  J":"下一件事  J",new(18,h-105,165,43),VLight,"",16);
        int next=EmberNextYear;
        Chip(next>0?"em:mark/"+next:"em:plus/100",next>0?$"到 {next} 年":"过一百年",new(193,h-105,165,43),VActive);
        Chip("em:step","下一刻",new(18,h-54,105,34));
        Chip("em:plus/1","过一年",new(132,h-54,106,34));
        Chip("em:plus/10","过十年",new(247,h-54,111,34));
        const float x=375;
        float width=w-x-19;
        Plate(new(x,h-121,width,101),new Color("071622e8"),VBorder,15);
        var (title,why,action)=EmberTip();
        Caption(title,x+18,h-97,18,VGold,width-35);
        Caption(why,x+18,h-67,15,VPale,width-35);
        Caption(busy?"正在按事件顺序推进，按 J 停在当前时刻。":action,x+18,h-40,14,VSea,width-35);
        const string controls="拖动环绕    中键平移    滚轮缩放    Tab 切换    H 隐藏";
        Plate(new(x+width/2-225,h-160,450,33),new Color("061524c9"),VBorder,14);
        Caption(controls,x+width/2,h-144,14,VPale,436,true,true);
        if(_lens!=Lens.None){_zones.Clear();DrawSheet(w,h);}
    }

    private EmberFlight? EmberSelectedFlight()
    {
        var p=Beacon;int n=_emberLens.Index;
        return _emberLens.Part switch{
            EP.Scout=>n==0?p.Scout:p.ThirdScout,
            EP.Ark=>n==0?p.Ark:p.Evacuees,
            EP.Return=>p.Return,
            EP.Freighter=>n==0?p.Freighter:p.Flights.ElementAtOrDefault(n-1),
            _=>null};
    }
    private (string,string,string) EmberTip()
    {
        var p=Beacon;var d=p.Dock;
        if(_emberPage==EmberPage.Solar&&_emberLens.Part==EP.Builder)
        {
            var vessel=p.Builders[_emberLens.Index];
            return ($"施工船 {vessel.Index+1}   ·   "+(vessel.Remaining>0?"等候补给":EmberPhases[(int)vessel.Leg]),
                $"批次 #{vessel.Batch}    船上构件 {vessel.Cargo} 份    目标轨位 {(vessel.Target<0?"待分配":(vessel.Target+1).ToString())}",
                "按 J 追踪发射、接近和拼装。点「能量去向」可以中断运输。");
        }
        if(_emberPage==EmberPage.Solar&&EmSelectedPanel is {} u)
            return ($"集光板 #{u.Id}  ·  第 {u.Plane+1} 轨道族  ·  第 {u.Sector+1} 区   ·   建造者 #{u.Builder}   ·   归属 #{u.Owner}",
                $"构件批次 #{u.Batch}    开工 {EmberDate(u.Started)}    首次接入 {EmberDate(u.Connected)}    检修 {u.Repairs} 次",
                u.Failed>0?"发电已中止，缺口会保留到维修或替换。":"点「环内观察」看相邻板间距，点「能量去向」查看接收站实收。");
        if(_emberPage==EmberPage.Messages)return ("观察者可以先到，情报要等信号",
            "到达、接收与采用分别记账。接收端离线期间不会读到新内容。","切换接收链路，在「年表」追查重联和合同。");
        if(_emberPage==EmberPage.Council&&p.Choices.LastOrDefault() is {} c)
            return ("议会选择  ·  "+EmberWays[c.Decision],c.Reason,_emberDetail?string.Join("     ",c.Candidates.Select(q=>EmberWays[q.Policy]+"  "+(q.Eligible?q.Score+" 分":"受限"))):"点「为何这样选」查看能源、船位、物料和协作条件。");
        if(_emberPage is EmberPage.Voyage or EmberPage.Colony&&EmberSelectedFlight() is {} trip)
        {
            var label=trip.Kind switch{EmberTrip.Ark=>"世代方舟",EmberTrip.Return=>"返航调查船",EmberTrip.Freight=>"贸易船",
                EmberTrip.Supply=>"补给船",EmberTrip.Evacuate=>"撤离船",EmberTrip.Relay=>"中继部署船",_=>"探路船"};
            string[] systems=["故港","第二恒星","第三恒星"];
            var end=trip.Failed>0?"失联 "+EmberDate(trip.Failed):trip.Arrived>0?"抵达 "+EmberDate(trip.Arrived):
                trip.Departed>0?"飞行进度 "+Math.Round(trip.Progress(_world.Seconds)*100)+"%":"尚未出发";
            return ($"{label} #{trip.Ship}  ·  {systems[trip.From]} → {systems[trip.To]}  ·  {EmberPhases[(int)trip.Leg]}",
                $"启航 {EmberDate(trip.Departed)}    {end}    货物 {trip.Cargo} 份    交付 {trip.Delivered} 份",
                trip.Kind==EmberTrip.Ark?$"船上出生 {trip.Births} 人、死亡 {trip.Deaths} 人。点「家族去向」追查后代。":"观察船只不代表母港已收到回信。到「来信」查收件时间。");
        }
        if(d.Relit>0)return ("旧港再度亮起",$"旧港 #{d.Id} 的原建造记录保留，运营权已在 {EmberDate(d.Relit)} 交接。","点「旧港」追到矿场和建造家庭，可沿上个机位返回。");
        if(d.Scrapped>0||d.Protected>0)return (d.Scrapped>0?"拆解完毕，旧址保留":"旧港列入保护",p.Reason,"在「旧港」核对原址与运营史，或切回远方聚落。");
        if(d.Surveyed>0)return ("后代已完成遗址调查","现在可以在「旧港」里选择保护、回收，或让码头重新运转。",$"在 {EmberDate(d.Surveyed+60*World.DaySeconds)} 执行。不干预时，由当地居民决定。");
        if(d.Found>0)return ("返航者发现未知设施","看见旧址后仍需接近并调查，才能辨认建造者。","按 J 等待下一次接近或调查。");
        if(p.Offline>0&&p.Reconnected==0)return ("两个家园暂时失联","远方仍按本地食物、矿料和人口生活。旧命令必须在送达后重新核验。","在「殖地」查看本地决定，或到「来信」检查滞留消息。");
        if(d.Dark>0)return ("故港灯光熄灭","设备留在原处。没有维护时，停转和失压仍会继续。","到「旧港」回访码头，或跟随后代返航。");
        if(p.Founded>0)return ("远星已有自己的城市","居民、物资和决定都在当地结算。","点「殖地」查看生产或切到远星地表。");
        if(p.Ark is {Departed:>0,Arrived:0,Failed:0})return ("方舟已经出发","旅途中有真实的家庭、出生和死亡，抵达时按幸存者交接。","点「方舟」跟船，或在右侧看恒星际全景。");
        if(p.Choices.Count==0)return ("熄灭后又亮起的码头","从一座码头出发，看第一块集光板和一艘跨代远航的方舟。","先按 J 看议会表决。右上角每条历史各自保留进度。");
        if(p.Decision==4)return ("议会暂不扩张",p.Reason,"查看议会的备选方案，或切到另一条历史。");
        if(p.FirstPower>0)return ("第一批电力已经送达",p.Reason,"在「集光」中查每一块板的来历，或按 J 等下一次重要变化。");
        return ("正在准备首批任务",p.Reason,"按 F 跟随正在作业的船。按 J 等下一件事，按「下一刻」逐步查看。");
    }
}
