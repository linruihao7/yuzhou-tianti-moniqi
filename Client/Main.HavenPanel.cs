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
    private static readonly string[] HavenRoutes=["母星优先","殖民拓展","太空定居","自动化","能源优先","深空探索","生态保护"];
    private static readonly string[] HavenRoles=["母星","矿业","农业","科研","转运","边远聚落"];
    private static readonly string[] HavenTrips=["迁居","换班","货运","撤离","返程"];
    private static readonly string[] HavenLegs=["预订","登船装货","航行","候泊","接近","锁定","交接","已到港","已撤销"];
    private static readonly string[] HavenModules=["铺设骨架","接通设施","试运行","投用","已封舱"];
    private static readonly string[] HavenGrades=["综合站","旋转居住站","环形太空港","轨道城市"];
    private string HavenPlace(int i)=>i switch{-2=>"已离世",-1=>"在途中",0=>"白湾",1=>"旋转城",2=>"碎银",3=>"远汐",_=>"暂无记录"};
    private string HavenTime(long t)=>t==0||t==long.MaxValue?"待定":t<CityLife.Start?"登站前":$"{(t-CityLife.Start)/World.YearSeconds+1} 年 {(t-CityLife.Start)%World.YearSeconds/World.DaySeconds+1} 日";
    private string HavenLine(HavenFlight t)=>HavenPlace(t.From)+" → "+HavenPlace(t.To);
    private void HavenEntrance(float w,float h)
    {
        float y=(Landed?135:CanWatchWeather?180:130)+(_world.Outpost==null?0:49);
        if(IsSurveySample||ActiveBay!=null)y+=52;
        if(CanSeeIce)y+=IceExample?98:49;
        if(CanSeeForge)y+=ForgeExample?98:49;
        Chip("hv:open","旋转城   M",new(w-200,y,176,41),VLight,"system");
        if(HavenExample)Chip("hv:exit","回原世界",new(w-200,y+49,176,41));
        if(CanSeeLake)
        {
            float row=y+(HavenExample?98:49);
            Chip("lk:open","远汐行星工程   F7",new(w-200,row,176,41),VLight,"down");
            if(LakeExample)Chip("lk:exit","回原世界",new(w-200,row+49,176,41));
            if(CanSeeEmber)
            {
                row+=LakeExample?98:49;
                Chip("em:open","恒星与远航   F8",new(w-200,row,176,41),VLight,"system");
                if(EmberExample)Chip("em:exit","回原世界",new(w-200,row+49,176,41));
            }
        }
        if(_havenTown&&Landed&&_body==CityLife.Source.Planet)
        {
            var p=Relative;float top=h-311;
            Plate(new(23,top,371,189),VGlass,VBorder,14);
            Caption(TownTitle(_world,CityLife.Source)+"   /   祖居",42,top+27,18,VPaper,284);
            Chip("hv:dismiss","×",new(346,top+9,36,35),VPlain);
            Caption(p!=null?$"{p.Name}    ·    出生在{HavenPlace(p.Birthplace)}":"等候第一户申请登站",42,top+68,17,VSea,325);
            Caption(p==null?"尚未发出船票":p.Alive?$"登记住处  {HavenPlace(p.Home)}    现在  {HavenPlace(p.Location)}":$"生前住在{HavenPlace(p.Home)}，可从家谱找到下一代。",42,top+103,15,VPale,321);
            Chip("hv:kin","回到家谱",new(42,top+129,164,42),VActive);
        }
    }
    private void DrawHaven(float w,float h)
    {
        if(_hideHud&&_lens==Lens.None)return;
        var a=CityLife;
        Shade(new(0,0,w,137),false);Shade(new(0,0,456,h),true);
        Chip("hv:chart","星系全景",new(23,22,137,42),0,"system");
        Chip("hv:home","回到祖居",new(168,22,137,42),0,"down");
        ClockBar(w);
        Chip("save","存档",new(w-270,22,102,42),0,"save");
        Chip("hv:exit",HavenExample?"回原世界":"退出跟随",new(w-156,22,132,42));
        float bottom=Math.Min(h-91,651);
        Plate(new(16,82,372,bottom-82),new Color("061722ed"),new Color("6f9da76b"),17);
        Caption(HavenGrades[Math.Clamp(a.Level-3,0,3)],35,113,21,VPaper,192);
        Caption("建城第 "+HavenTime(_world.Seconds),225,114,14,VSea,153);
        string[] names=["家人","航班","聚落","议会"];
        string[] keys=["family","dispatch","port","council"];
        int tab=_havenPage switch{HavenPage.Family or HavenPage.Chronicle=>0,HavenPage.Ticket or HavenPage.Dispatch=>1,HavenPage.Port or HavenPage.Structure=>2,_=>3};
        for(int i=0;i<4;i++)Chip("hv:"+keys[i],names[i],new(32+i*87,146,80,37),tab==i?VActive:0);
        switch(_havenPage)
        {
            case HavenPage.Family:HavenFamilyCard();break;
            case HavenPage.Chronicle:HavenChronicle();break;
            case HavenPage.Ticket:HavenTicketCard();break;
            case HavenPage.Port:HavenPortCard();break;
            case HavenPage.Structure:HavenStructure();break;
            case HavenPage.Council:HavenCouncil();break;
            case HavenPage.Supplies:HavenIntervene();break;
            case HavenPage.Dispatch:HavenFlights();break;
            case HavenPage.Preference:HavenPreference();break;
        }
        if(HavenExample)
        {
            Chip("hv:branch0","原航线",new(w-279,85,112,39),HavenSide==0?VActive:0);
            Chip("hv:branch1",_havenForked?"对照航线":"对照断供",new(w-159,85,135,39),HavenSide==1?VActive:0);
        }
        float y=HavenExample?137:84;
        void ViewButton(string key,string title,int row,bool active=false)=>Chip("hv:"+key,title,new(w-176,y+row*47,152,39),active?VActive:0);
        ViewButton("follow","跟随家人   F",0,_havenAuto&&!_havenPassenger);
        ViewButton("structure","看居住舱",1,_havenPage==HavenPage.Structure);
        ViewButton("orbit","行星轨道",2,_havenView==HV.Orbit);
        ViewButton("wide","全景总览",3,_havenView==HV.Wide);
        ViewButton("intervene","改变条件",4,_havenPage==HavenPage.Supplies);
        if(!a.SpareSupply||!a.Supply||!a.Life||!a.Power)
            Caption(!a.Power?"电力中断":!a.Life?"维生舱停用":!a.Supply?"母星停航":"零件停供",w-100,y+255,16,VGold,160,true,true);
        Chip("hv:next","下一件事   J",new(22,h-72,153,46),VLight,"",16);
        Chip("hv:year","过一年",new(182,h-72,91,46));
        Chip("hv:generation","家庭大事",new(280,h-72,109,46),VActive);
        float left=411,width=w-left-23;
        Plate(new(left,h-117,width,96),new Color("081723ed"),VBorder,14);
        var (title,explain)=HavenCaption();
        Caption(title,left+width/2,h-87,18,VGold,width-24,true);
        Caption(explain,left+width/2,h-51,15,VPale,width-24,true);
        Caption("拖动环绕    滚轮缩放    H 隐藏    Tab 查家谱",left+width/2,h-136,14,VPale,width,true,true);
        if(_lens!=Lens.None){_zones.Clear();DrawSheet(w,h);}
    }
    private (string,string) HavenCaption()
    {
        var a=CityLife;var person=Relative;
        if(_havenPage==HavenPage.Ticket&&Booking is {} t)
            return (HavenLine(t)+"    /    "+HavenLegs[(int)t.Leg],t.Arrived>0?"已完成交接。打开乘客履历，查看到港后的工作和住处。":
                t.Active?"跟的是这张票上的船。按 J 看下一次靠泊或交接。":"航班已取消，原船票保留在履历中。");
        if(_havenPage==HavenPage.Supplies)
            return ("改变条件后按 J 推进","运送中的货物会按原运单交接。重新开放航线后，缺口还要靠下一班船补齐。");
        if(_havenPage==HavenPage.Council||_havenPage==HavenPage.Preference)
            return ("地方议会    /    "+HavenRoutes[(int)a.Route],a.Choices.LastOrDefault()?.Reason??"议会还在等待首批安置和供给记录。");
        if(_havenPage==HavenPage.Structure)
            return ($"合港站    /    {a.Level} 级    ·    {a.Berths} 个泊位",a.MaintenanceDue?"维修告急。查看最后一班补给，追查缺件原因。":"转动镜头，对照静止的泊位与转动的住区。点亮着的窗找到居民。");
        if(_havenPage==HavenPage.Port)
            return (a.Sites[_havenSite].Name+"    /    "+HavenRoles[(int)a.Sites[_havenSite].Role],a.Sites[_havenSite].Reason is {Length:>0} reason?reason:a.Reason);
        if(person is {Alive:false})return (person.Name+" 的一生已经结束","家谱保留着最后的居所和船票。点下一代的名字，继续跟随他们。");
        if(person!=null&&person.Location==-1&&a.Flight(person.Ticket) is {} f)
            return (person.Name+"    /    "+HavenLine(f),"点「查看船票」可核对所乘的船、泊位和预计交接时间。");
        if(a.Births==0&&a.Level<4)return ("第一张去旋转城的船票","按 J 看一家人登船，在老站外安装温室。按空格连续观察。");
        if(person!=null&&person.Waiting)return (person.Name+" 正在候补","船位和避险舱有限，先等上一班抵达。打开「航班」查看队列。");
        if(person!=null&&person.Age(_world.Seconds)<16&&_havenPage==HavenPage.Family)return (person.Name+"    /    在轨道长大","点「个人履历」查出生记录，或点「家庭大事」等待家里下一次变化。");
        if(person!=null&&_havenPage==HavenPage.Family)
            return ($"{person.Name}    /    {person.Job}",a.Births<2?"按「家庭大事」等下一次出生或离别。点名字可换一个人跟随。":"查看船票，追到这一代人选择的落脚点。也可以回到最初的白湾。");
        return ($"在外居住 {a.Present} 人    ·    途中 {a.InTransit} 人    ·    候补 {a.Waiting} 人",a.Reason);
    }
}
