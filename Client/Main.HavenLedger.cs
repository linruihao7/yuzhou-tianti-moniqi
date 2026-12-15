using Cosmos.Core;
using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HP=HavenKit.Part;
using HV=HavenKit.View;

public partial class Main
{
    private void HavenText(string s,float y,int size=16,Color? color=null)
        =>Caption(s,35,y,size,color??VPale,333);
    private void HavenLink(string key,string text,float x,float y,float width,int button=0,int size=15)
        =>Chip("hv:"+key,text,new(x,y,width,40),button,"",size);
    private void HavenFamilyCard()
    {
        var a=CityLife;
        var p=Relative;
        if(p==null){HavenText("等候第一户迁出",225);return;}
        HavenText(p.Name+"   ·   "+(p.Alive?p.Age(_world.Seconds)+" 岁":"已离世   终年 "+p.Age(_world.Seconds)+" 岁"),216,20,VPaper);
        HavenText(p.Alive?$"{p.Job}   ·   {(p.Location==-1?"在途":HavenPlace(p.Location))}{(p.Waiting?"    候补":"")}":$"离世于建城第 {HavenTime(p.Died)}",252,16,VSea);
        HavenText($"出生  {HavenPlace(p.Birthplace)}    居所  {HavenPlace(p.Home)}",283,15);
        HavenText(p.PreviousHome==0&&p.Birthplace==1&&p.Home==1?$"出生后一直住在旋转城    已出勤 {p.Shifts} 班":$"上次住处  {HavenPlace(p.PreviousHome)}    已出勤 {p.Shifts} 班",312,14,VMist);
        _hud.DrawLine(new(47,358),new(47,460),new Color("628486"),1.6f);
        void Node(int row,int id,string label)
        {
            float y=338+row*49;
            var member=a.Person(id);
            _hud.DrawCircle(new(47,y+20),5,member==p?VGold:member==null?VBorder:VSea);
            Caption(label,64,y+20,14,VMist,78);
            if(member!=null)
                HavenLink("who/"+id,member.Name+" · "+(member.Alive?HavenPlace(member.Location):"生平"),135,y,233,member==p?VActive:0);
            else Caption(row==1?"等候孩子出生":"尚未出生",150,y+20,14,VMist,202);
        }
        Node(0,a.Founder,"第一代");Node(1,a.Child,"第二代");Node(2,a.Grandchild,"第三代");
        if(a.Person(p.Partner) is {} partner && partner.Id!=a.Founder&&partner.Id!=a.Child&&partner.Id!=a.Grandchild)HavenLink("who/"+partner.Id,"伴侣  "+partner.Name,34,490,162);
        else if(p.Id!=a.Mate&&a.Person(a.Mate) is {} first)HavenLink("who/"+a.Mate,"第一代  "+first.Name,34,490,162);
        else HavenLink("home","回祖居",34,490,162);
        HavenLink("log","个人履历",205,490,163);
        var trip=a.Flight(p.Ticket)??a.Flights.LastOrDefault(t=>t.Person==p.Id);
        if(trip!=null)HavenLink("ticket","查看船票   #"+trip.Id+"    "+HavenLine(trip),34,548,334,VActive);
        else HavenText("还没有乘船记录",567,15,VMist);
    }
    private void HavenChronicle()
    {
        var a=CityLife;var p=Relative;
        if(p==null)return;
        var log=a.History.Where(e=>e.Person==p.Id).Reverse().ToList();
        _havenLine=Math.Clamp(_havenLine,0,Math.Max(0,(log.Count-1)/4));
        HavenText(p.Name+"    /    个人履历",214,19,VPaper);
        var names=new[]{a.Person(p.Father)?.Name,a.Person(p.Mother)?.Name}.Where(n=>n!=null).ToArray();
        HavenText(names.Length>0?"父母  "+string.Join("  ·  ",names):$"祖居  {TownTitle(_world,a.Source)}   ·   居民 {p.Id}",247,15,VSea);
        if(log.Count==0)HavenText("尚未登船，暂时没有航行记录",311,15,VMist);
        int i=0;
        foreach(var e in log.Skip(_havenLine*4).Take(4))
        {
            float y=285+64*i++;
            Caption(HavenTime(e.At),35,y,14,VMist,171);
            if(e.Flight>0&&a.Flight(e.Flight)!=null)
                Chip("hv:event"+e.Id+"/"+e.Flight,"船票  #"+e.Flight,new(230,y-15,138,30),VActive,"",13);
            HavenText(e.Text,y+28,14);
        }
        if(_havenLine>0)HavenLink("newer","较新",34,552,92);
        if((_havenLine+1)*4<log.Count)HavenLink("older","早年",134,552,92);
        HavenLink("family","回到家谱",236,552,132,VActive);
    }
    private void HavenTicketCard()
    {
        var a=CityLife;
        if(Booking is not {} t){HavenFlights();return;}
        HavenText($"船票  #{t.Id}   ·   {HavenTrips[(int)t.Type]}",214,20,VPaper);
        HavenText(HavenLine(t),252,20,VSea);
        HavenText($"接驳船 {t.Ship}  ·  船籍 {t.Vessel.Serial}  ·  {HavenLegs[(int)t.Leg]}",287,16);
        HavenText((t.Leg==HavenLeg.Cancelled?"原订":t.Departed==0&&!t.Loaded?"预订":"装载")+$"   粮食 {t.Food}    零件 {t.Parts}    运价 {t.Freight}",319,15);
        HavenText("开票    "+HavenTime(t.Ordered),358,15,VMist);
        HavenText("启程    "+(t.Departed==0?"尚未离港":HavenTime(t.Departed)),387,15,VMist);
        HavenText("对接    "+(t.Locked==0?"未锁定":HavenTime(t.Locked))+(t.Berth>=0?$"    {t.Berth+1} 号泊位":""),416,15,VMist);
        HavenText(t.Arrived>0?"签收    "+HavenTime(t.Arrived):t.Active?"下一步  "+HavenTime(t.Due):"已撤销，保留记录",447,15,VSea);
        if(a.Person(t.Person) is {} passenger)HavenLink("who/"+t.Person,"乘客  "+passenger.Name,34,484,179,VActive);
        else HavenLink("site/"+t.To,"查收货方",34,484,179,VActive);
        HavenLink("dispatch","全部班次",221,484,147);
        if(a.Flights.Count(f=>f.Person==t.Person)>1)
        {
            HavenLink("earlierTrip","上一张",34,546,162);
            HavenLink("laterTrip","下一张",205,546,163);
        }
        else if(t.Person>0)HavenLink("site/"+t.To,"去目的地   ·   "+HavenPlace(t.To),34,546,334);
    }
    private void HavenFlights()
    {
        var a=CityLife;
        HavenText($"在办 {a.Active} 班    途中 {a.InTransit} 人    候补 {a.Waiting} 人",214,17,VPaper);
        int i=0;
        foreach(var t in a.Flights.Reverse().Skip(6*_havenPageNo).Take(6))
        {
            string who=a.Person(t.Person)?.Name??HavenTrips[(int)t.Type];
            HavenLink("trip/"+t.Id,$"#{t.Id}   {who}   {HavenLine(t)}  {HavenLegs[(int)t.Leg]}",34,241+49*i++,334,t.Active?VActive:0,14);
        }
        if(_havenPageNo>0)HavenLink("prior","新班次",34,548,96);
        Caption($"{_havenPageNo+1} / {Math.Max(1,(a.Flights.Count+5)/6)}",202,568,15,VMist,119,true);
        if((_havenPageNo+1)*6<a.Flights.Count)HavenLink("later","早班次",269,548,99);
    }
    private void HavenPortCard()
    {
        var a=CityLife;var s=a.Sites[_havenSite];
        for(int i=1;i<=3;i++)HavenLink("site/"+i,HavenPlace(i),34+114*(i-1),201,106,_havenSite==i?VActive:0);
        HavenText(s.Name+"   /   "+HavenRoles[(int)s.Role],272,19,VPaper);
        HavenText($"常住 {s.Residents} 人    在场 {s.Population} 人    当班 {s.Workers} 人",308,15);
        HavenText($"粮仓 {s.Food} 份    零件 {s.Parts} 份    仓棚 {s.Stores} 座",340,15,VSea);
        HavenText($"缺粮 {s.NeedFood} 份    缺件 {s.NeedParts} 份    候运 {s.Waiting} 班",372,15,s.NeedFood+s.NeedParts>0?VGold:VPale);
        if(_havenSite==1)
        {
            HavenText(a.MaintenanceDue?"维修告急":a.ExpansionPaused?"扩建暂停":a.DockActive?"港口正常作业":"船坞暂歇",408,17,VGold);
            HavenText($"维生容量 {a.Capacity} 人    待修 {a.Unrepaired}    储电 {a.Battery}",440,15);
            HavenLink("structure","舱室与住户",34,474,162,VActive);HavenLink("dispatch","查进出港",205,474,163);
        }
        else
        {
            HavenText($"采矿 {s.Mined}    收成 {s.Harvest}    研究 {s.Research}",408,15);
            HavenText(s.Active?"生产与贸易按现场条件调整":"尚未建站，正在等待人手、材料和运输",440,14,VMist);
            if(s.Active)
            {
                HavenLink("stores","查看仓棚",34,474,162,VActive);HavenLink("works","生产设施",205,474,163);
            }
        }
        var shipment=a.Flights.LastOrDefault(t=>t.To==_havenSite&&t.Parts+t.Food>0);
        if(shipment!=null)HavenLink("trip/"+shipment.Id,"最近补给   #"+shipment.Id+"    "+HavenLegs[(int)shipment.Leg],34,544,334,VActive);
        else HavenLink("dispatch","查看航班",34,544,334);
    }
    private void HavenStructure()
    {
        var a=CityLife;
        HavenText($"旋转住区    ·    {a.Population} 人在场",215,19,VPaper);
        HavenText($"在岗 {a.OnDuty} 人    维生容量 {a.Capacity} 人",248,15,VSea);
        for(int i=0;i<a.Modules.Count;i++)
        {
            var m=a.Modules[i];
            HavenLink("module/"+i,$"{m.Level} 级  {HavenGrades[m.Level-3]}    {HavenModules[(int)m.Stage]}   {m.Occupants}/{m.Capacity}",34,271+49*i,334,_havenModule==i?VActive:0,15);
        }
        if(a.Modules.ElementAtOrDefault(_havenModule) is {} part)
        {
            var occupant=a.People.FirstOrDefault(p=>p.Alive&&p.Location==1&&p.Module==part.Level);
            if(occupant!=null)HavenLink("who/"+occupant.Id,"跟随  "+occupant.Name,34,427,162,VActive);
            else Caption("这扇窗暂时无人",35,447,15,VGold,159);
            if(part.Stage!=HavenStage.Frame)HavenLink("window","靠近舷窗",205,427,163);
            if(part.Stage==HavenStage.Sealed&&a.MaintenanceDue&&a.Flight(a.SuspendedFlight) is {Leg:HavenLeg.Cancelled,Parts:>0} stopped)
                HavenLink("trip/"+stopped.Id,$"缺件封舱   ·   查停航船 #{stopped.Id}",34,482,334,VActive);
            else
            {
                int n=0;
                foreach(var lot in part.Lots)
                {
                    float width=334f/part.Lots.Count;
                    HavenLink("trip/"+lot.Flight,$"建材 #{lot.Flight}  ·  {lot.Units} 份",34+n++*width,482,width-3,0,14);
                }
            }
        }
        else HavenText("旧站仍在运转，等待第一批新舱到港。",330,15,VMist);
        HavenLink("city","看整座城",34,548,162);HavenLink("focusPort","固定泊位",205,548,163);
    }
}
