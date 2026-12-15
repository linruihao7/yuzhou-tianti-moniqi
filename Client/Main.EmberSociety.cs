using Cosmos.Core;
using Godot;
using System;
using System.Linq;
using EP=EmberKit.Part;
using EV=EmberKit.View;

public partial class Main
{
    private void EmCouncil()
    {
        var p=Beacon;
        if(_emberDetail)
        {
            if(p.Choices.LastOrDefault() is {} c)
            {
                EmNote(0,$"上次表决   ·   {EmberDate(c.At)}",VGold);
                EmRow(1,"能源缺口 / 风险",$"{c.Gap}   /   {c.Risk}");
                EmRow(2,"材料 / 运输船",$"{c.Capacity}   /   {c.Ships}");
                EmRow(3,"合作意愿",c.Cooperation+" 点");
                var selected=c.Candidates.FirstOrDefault(q=>q.Policy==c.Decision);
                EmRow(4,"议会选择",EmberWays[c.Decision],VSea);
                EmNote(5,selected?.Reason??c.Reason);
            }
            else
            {
                EmNote(0,"还没有表决",VGold);
                EmNote(1,"即使能源短缺，议会也要先核实");
                EmNote(2,"材料、船位、维护和合建条件。");
            }
            if(p.Interrupted==0&&p.Extinct==0)EmToggle(EmberControl.Sunset,"预约停修",p.Sunset,0,0);
            if(p.Offline==0&&p.Founded==0)EmToggle(EmberControl.Blackout,"预约断联",p.Blackout,1,0);
            EmToggle(EmberControl.Shipping,"运输",p.Shipping,0,1);
            if(p.Extinct==0)EmToggle(EmberControl.Partner,"共同出资",p.Partner,1,1);
            EmButton("tab/7","议会年表",0,2);EmMore("为何这样选");return;
        }
        EmNote(0,p.Extinct>0?"原港议会已经解散":"工程方向   ·   "+EmberWays[p.Policy],VGold);
        EmRow(1,"议会决定",p.Choices.Count==0?"等待表决":EmberWays[p.Decision]);
        EmRow(2,"建设方式",p.Choices.Count==0?"等待表决":p.Joint?"共同出资":p.Decision==4?"暂缓":"独立出资");
        EmRow(3,"检修",p.Extinct>0?"已结束":!p.Maintenance?"已暂停":p.Interrupted>0?"已恢复":p.Sunset?"已预约中断":"已开启");
        EmRow(4,"通信",p.Reconnected>0?"已重联":!p.Signal?"离线":p.Blackout?"预约断联 49 年":"正常");
        EmNote(5,p.Extinct>0?"后续事务由当地处理":"改变意向后仍须满足施工条件。",VSea);
        if(p.Extinct==0)
            for(int i=0;i<5;i++)EmButton("set/Policy/"+i,EmberWays[i],i%2,i/2,p.Policy==i);
        EmMore("为何这样选");
    }
    private void EmColony()
    {
        var p=Beacon;
        if(!_emberDetail)
        {
            EmNote(0,p.Founded>0?"远方殖地   ·   自主生活":"等待方舟抵达",VGold);
            EmRow(1,"建立时间",EmberDate(p.Founded));
            EmRow(2,"居民",p.Colony+" 人",VSea);
            EmRow(3,"粮食 / 存料",$"{p.ColonyFood}   /   {p.ColonyStock}");
            EmRow(4,"矿料开采",p.ColonyMined+" 份");
            EmNote(5,p.Local.LastOrDefault(r=>r.System==1)?.Decision??"观察不改变当地的知识。");
        }
        else
        {
            EmNote(0,"星际贸易   ·   按签收结算",VGold);
            EmRow(1,"已订约 / 签收",$"{p.Trades.Count}   /   {p.Trades.Count(f=>f.Received>0)}");
            var trade=p.Trades.LastOrDefault();
            EmRow(2,"最新合同",trade==null?"待重联":"#"+trade.Contract);
            EmRow(3,"最新货运",p.Freighter==null?"未发出":EmberPhases[(int)p.Freighter.Leg]);
            EmRow(4,"起运 / 签收",p.Freighter is {} f?$"{f.Units}   /   {f.Delivered}":"—");
            EmNote(5,p.Signal?"可通过中继交换合同。":"失联时仍按当地库存生产。");
        }
        if(p.Founded>0)
        {
            EmVisit(EP.Colony,"殖地轨道",0,0,0,EV.Orbit);
            EmVisit(EP.Colony,"走进殖地",1,0,0,EV.Ground);
        }
        else EmVisit(EP.Star,"远方恒星系",0,0,1,EV.System);
        var supply=p.Flights.FirstOrDefault(x=>x.Kind==EmberTrip.Supply);
        if(supply!=null&&(_emberDetail||p.Freighter==null))
            EmVisit(EP.Freighter,"追查补给船",0,1,supply==p.Freighter?0:1+p.Flights.TakeWhile(x=>x!=supply).Count());
        else if(p.Freighter!=null)EmVisit(EP.Freighter,"跟随货船",0,1);
        if(p.Ark!=null)EmVisit(EP.Ark,"回看方舟",1,1);
        EmButton("tab/6","联络状态",0,2);EmMore("查看贸易");
    }
    private void EmMessages()
    {
        var p=Beacon;
        if(_emberDetail)
        {
            int at=p.Messages.Count-1-_emberLog;
            EmberMessage? m=at>=0?p.Messages[at]:null;
            EmNote(0,m==null?"暂无来信":$"来信 #{m.Id}  ·  "+(m.Received>0?"已收到":m.Arrived>0?"到站待领":"传输中"),VGold);
            if(m!=null)
            {
                EmRow(1,"发出",EmberDate(m.Sent));EmRow(2,"预计抵达",EmberDate(m.Due));
                EmRow(3,"实际接收",EmberDate(m.Received),VSea);
                EmNote(4,m.Received==0?"收件方仍看不到内容。":m.Text);
                EmNote(5,m.Failure.Length>0?m.Failure:m.Adopted>0?"已经采用":"尚未采用");
            }
            if(at>0)EmButton("mail/1","上一封",0,0);
            if(_emberLog>0)EmButton("mail/0","下一封",1,0);
        }
        else
        {
            EmNote(0,!p.Signal?"接收端离线":p.Reconnected>0?"已重新取得联系":"恒星际通信",VGold);
            EmRow(1,"已发 / 已收",$"{p.Messages.Count}   /   {p.Messages.Count(m=>m.Received>0)}");
            EmRow(2,"在途 / 待领",$"{p.Messages.Count(m=>m.Arrived==0)}   /   {p.Messages.Count(m=>m.Arrived>0&&m.Received==0)}");
            EmRow(3,"失联始于",EmberDate(p.Offline));
            EmRow(4,"复联时间",EmberDate(p.Reconnected),VSea);
            EmRow(5,"第三系消息",EmberDate(p.ThirdContact));
            for(int i=0;i<p.Relays.Count;i++)if(p.Relays[i].Built>0)
                EmVisit(EP.Relay,i==0?"第二系中继":"第三系中继",i,0,i);
        }
        EmVisit(EP.Star,"第二恒星",0,1,1,EV.System);if(_world.SystemCount!=2)EmVisit(EP.Star,"第三恒星",1,1,2,EV.System);
        EmToggle(EmberControl.Signal,"通信",p.Signal,0,2);EmMore("查收件记录");
    }
    private void EmRecord()
    {
        var log=Beacon.History;
        if(log.Count==0)EmNote(0,"议案、建造和来信会记在这里。",VGold);
        for(int i=0;i<4;i++)
        {
            int at=log.Count-1-_emberLog-i;
            if(at<0)break;
            var e=log[at];
            string id=e.Asset!=0?"设备 #"+e.Asset:e.Person!=0?"居民 #"+e.Person:e.Flight!=0?"航次 #"+e.Flight:"事件 #"+e.Id;
            Caption(EmberDate(e.At)+"   ·   "+id,34,252+i*69,14,VSea,308);
            LakeText(e.Text,275+i*69,2,14);
        }
        if(_emberLog+4<log.Count)EmButton("prev","较早记录",0,2);
        if(_emberLog>0)EmButton("new","较新记录",1,2);
    }
}
