using Cosmos.Core;
using Godot;
using System;
using System.Linq;
using EP=EmberKit.Part;
using EV=EmberKit.View;

public partial class Main
{
    private static bool EmVisible(EmberCollector item)=>item.Built>0&&item.Scrapped==0&&item.Retired==0;
    private EmberCollector? EmSelectedPanel
    {
        get
        {
            var parts=Beacon.Collectors;
            int i=_emberLens.Part==EP.Collector?_emberLens.Index:parts.Count-1;
            return i>=0&&i<parts.Count&&EmVisible(parts[i])?parts[i]:parts.LastOrDefault(EmVisible);
        }
    }
    private void EmOverview()
    {
        var p=Beacon;
        EmNote(0,p.Choices.Count==0?"准备首次表决    ·    按 J 旁听":p.Extinct>0?"故港议会已解散":"议会决定   ·   "+EmberWays[p.Decision],VGold);
        EmRow(1,"已接入 / 在列",$"{p.Online}   /   {p.Collectors.Count}",VSea);
        EmRow(2,"母港接收功率",p.Output+" 份");
        EmRow(3,"港区 / 旅客",p.Dock.Built==0?"等待人员入驻":$"{p.Home+p.Settled} 人   /   {p.Travellers} 人");
        EmRow(4,"远方聚落",p.Founded>0?p.Colony+" 人":"尚未建立");
        EmRow(5,"旧港",EmberDockState());
        if(p.Collectors.FirstOrDefault(EmVisible) is {} first)EmVisit(EP.Collector,"首块在轨板",0,0,first.Index);
        else EmButton("tab/4","去看表决",0,0,true);
        if(p.Ark!=null)EmVisit(EP.Ark,"跟随方舟",1,0);
        else if(p.Scout!=null)EmVisit(EP.Scout,"跟随探路船",1,0);
        else EmButton("tab/2","查看远航",1,0);
        if(p.Dock.Built>0&&p.Dock.Scrapped==0)EmVisit(EmberPortPart,"去看码头",0,1);
        else EmVisit(EP.Home,"回故港地表",0,1,0,EV.Ground);
        EmVisit(EP.Mine,"追到矿场",1,1,0,EV.Ground);
        EmVisit(EP.Star,"第二恒星",0,2,1,EV.System);
        if(_world.SystemCount!=2)EmVisit(EP.Star,"第三恒星",1,2,2,EV.System);
    }
    private void EmSolar()
    {
        var p=Beacon;var c=EmSelectedPanel;
        if(_emberDetail)
        {
            if(p.Power.LastOrDefault() is {} g)
            {
                EmNote(0,"上一次结算   ·   "+EmberDate(g.At),VGold);
                EmRow(1,"截光 / 转换",$"{g.Input}   /   {g.Conversion}");
                EmRow(2,"外送 / 储能",$"{g.Sent}   /   {g.Stored}");
                EmRow(3,"链路损失",g.Loss.ToString());
                EmRow(4,"实用 / 拒收",$"{g.Used}   /   {g.Rejected}",VSea);
                EmRow(5,"废热",g.Heat+" 份");
            }
            else EmNote(0,"并网后可查首笔收支",VGold);
            EmToggle(EmberControl.Receiver,"接收",p.Receiver,0,0);
            EmToggle(EmberControl.Maintenance,"检修",p.Maintenance,1,0);
            EmToggle(EmberControl.Shipping,"运输",p.Shipping,0,1);
            EmToggle(EmberControl.Partner,"合资",p.Partner,1,1);
            EmToggle(EmberControl.Recycling,"方舟再生",p.Recycling,0,2);
        }
        else
        {
            EmNote(0,c==null?"等待第一批构件":$"板 #{c.Id}  ·  "+(c.Scrapped>0?"已拆解":c.Retired>0?"已退役":c.Failed>0?"故障":c.Online?"已并网":c.Built>0?"试运行":"装配中"),VGold);
            EmRow(1,"并网 / 在列",$"{p.Online}   /   {p.Collectors.Count}",VSea);
            EmRow(2,"入射 / 遮挡",$"{p.Light}‰   /   {p.Shade}‰");
            EmRow(3,"实收功率",p.Output+" 份");
            EmRow(4,"安装 / 备件",$"{p.Installed}   /   {p.Stock}");
            var b=p.Builders[_emberLens.Part==EP.Builder&&_emberLens.Index==1?1:0];
            EmRow(5,"施工船 "+(b.Index+1),EmberPhases[(int)b.Leg]+(b.Batch>0?" · 批次 "+b.Batch:""));
            if(c!=null)
            {
                int count=p.Collectors.Count;
                int Adjacent(int step)
                {
                    int n=c.Index;
                    do n=(n+step+count)%count;while(!EmVisible(p.Collectors[n]));
                    return n;
                }
                EmVisit(EP.Collector,"上一块",0,0,Adjacent(-1));
                EmVisit(EP.Collector,"下一块",1,0,Adjacent(1));
                EmVisit(EP.Collector,"环内观察",0,1,c.Index,EV.Orbit);
                var broken=p.Collectors.FirstOrDefault(t=>t.Failed>0&&t.Retired==0&&t.Scrapped==0);
                if(broken!=null)EmVisit(EP.Collector,"定位故障",1,1,broken.Index);
                else EmVisit(EP.Collector,"查看支架",1,1,c.Index);
            }
            else
            {
                EmVisit(EP.Mine,"原料产地",0,0,0,EV.Ground);
                if(p.Dock.Built>0&&p.Dock.Scrapped==0)EmVisit(EmberPortPart,"出货码头",1,0);
            }
            var m=p.Builders[(_emberLens.Part==EP.Builder&&_emberLens.Index==0)?1:0];
            if(m.Id>0)EmVisit(EP.Builder,"施工船 "+(m.Index+1),0,2,m.Index);
        }
        EmMore("能量去向");
    }

    private static string EmWhere(EmberPerson a)=>!a.Alive?"已故":a.Location switch{
        EmberPlace.Dock=>"母港",EmberPlace.Colony=>"远方殖地",EmberPlace.Ark=>"方舟",EmberPlace.Return=>"返航船",EmberPlace.Home=>"旧址新城",_=>"失联"};
    private void EmVoyage()
    {
        var p=Beacon;
        if(_emberDetail)
        {
            int j=0;
            foreach(int id in new[]{p.Pioneer,p.Heir,p.Returnee})
            {
                var person=p.People.FirstOrDefault(k=>k.Id==id);
                EmNote(j*2,new[]{"出发者","后代","返乡者"}[j]+(person==null?"  ·  尚未登记":$"  ·  {person.Name}   #{person.Id}"),VGold);
                if(person!=null)EmNote(j*2+1,$"家系 {person.Family}    第 {person.Generation} 代    {EmWhere(person)}",VSea);
                j++;
            }
        }
        else
        {
            EmRow(0,"探路船",p.Scout==null?"尚未派出":EmberPhases[(int)p.Scout.Leg],VGold);
            EmRow(1,"方舟",p.Ark==null?"尚未派出":EmberPhases[(int)p.Ark.Leg]+$"  #{p.Ark.Ship}");
            EmRow(2,"在途 / 定居",$"{p.Travellers} 人   /   {p.Colony} 人",VSea);
            EmRow(3,"船粮 / 备件",$"{p.ArkFood}   /   {p.ArkParts}");
            EmRow(4,"磨损 / 故障",$"{p.ArkWear}   /   {p.Faults}");
            EmRow(5,"返乡",p.Return==null?"尚未出航":EmberPhases[(int)p.Return.Leg]);
        }
        if(p.Scout!=null)EmVisit(EP.Scout,"首艘探路船",0,0);
        if(p.ThirdScout!=null)EmVisit(EP.Scout,"第三系探路",1,0,1);
        if(p.Ark!=null)EmVisit(EP.Ark,"看世代方舟",0,1);
        if(p.Return!=null)EmVisit(EP.Return,"看返航船",1,1);
        else if(p.Evacuees!=null)EmVisit(EP.Ark,"撤离船",1,1,1);
        EmButton("tab/6","追查来信",0,2);EmMore("家族去向");
    }
    private string EmberDockState()
    {
        var d=Beacon.Dock;
        return d.Scrapped>0?"拆解后留址":d.Relit>0?"恢复运营":d.Protected>0?"封存保护":d.Surveyed>0?"调查完成":
            d.Found>0?"发现未知设施":d.Dark>0?"熄灭":d.Online?"运营中":d.Built>0?"待通电":"待建设";
    }
    private void EmLegacy()
    {
        var p=Beacon;var d=p.Dock;
        if(_emberDetail)
        {
            EmRow(0,"原矿场",p.MineName,VGold);
            EmRow(1,"建设批次",d.Batch>0?"#"+d.Batch:"未投料");
            EmRow(2,"建设家系",d.Family>0?"#"+d.Family:"待登记");
            EmRow(3,"初建者",d.Built>0?"#"+d.Builder:"等待建港");
            EmRow(4,"现运营者",d.Online?"#"+d.Operator:"无",VSea);
            EmRow(5,"首次停运",EmberDate(d.Dark));
            EmVisit(EP.Mine,"回到采矿地",0,0,0,EV.Ground);
            EmButton("tab/2","追查船员",1,0);
            EmVisit(EP.Home,"原港旧城",0,1,0,EV.Ground);
            if(p.Founded>0)EmVisit(EP.Colony,"回访后来者",1,1,0,EV.Ground);
        }
        else
        {
            EmNote(0,"旧港   ·   "+EmberDockState()+(d.Surveyed==0?"   ·   调查后可处置":""),VGold);
            EmRow(1,"剩余能源 / 气压",$"{d.Charge}   /   {d.Pressure}");
            EmRow(2,"磨损 / 回收",$"{d.Wear}   /   {p.Salvage}");
            EmRow(3,"撤空",EmberDate(p.Extinct));
            EmRow(4,"调查",EmberDate(d.Surveyed));
            EmRow(5,"处置意向",EmberLegacies[p.Legacy],VSea);
            if(d.Surveyed>0&&d.Protected==0&&d.Relit==0&&d.Scrapped==0)
            {
                for(int i=0;i<4;i++)
                    if(p.Legacy==i||_world.CanSetEmber(EmberControl.Legacy,i))
                        EmButton($"set/Legacy/{i}",EmberLegacies[i],i%2,i/2,p.Legacy==i);
            }
            else
            {
                EmVisit(EP.Home,"原港旧城",0,0,0,EV.Ground);
                if(p.Return!=null)EmVisit(EP.Return,"后代返乡",1,0);
            }
        }
        if(d.Built>0&&d.Scrapped==0)EmVisit(EmberPortPart,d.Online?"码头近景":"查看遗址",0,2);
        else EmVisit(EP.Home,"母星地表",0,2,0,EV.Ground);
        EmMore("建造与接管");
    }
}
