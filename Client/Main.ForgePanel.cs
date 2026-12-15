using Cosmos.Core;
using Godot;
using System;
using System.Linq;
using FP=ForgeKit.Part;
using FV=ForgeKit.View;

public partial class Main
{
    private static readonly string[] ForgeStages=["议会审议","预留建材","设备起飞","铺设设施","开采矿脊","运往母港","仓库交接","精炼矿料","加工部件","铺设龙骨","拼合船体","安装动力","挂载货舱","舾装检验","离坞试航","送回母城","交付完毕","矿源枯竭","撤销订单"];
    private static readonly string[] ForgeRoutes=["灰帆造船","矿脉枯竭","碎银航线","太空电梯","繁忙港"];
    private static readonly string[] ForgeLegs=["待命","装货","升空","交接","航行","排队","进港","锁定","卸货","离港","返空","检修"];
    private static readonly string[] ForgeLocations=["矿脊","料仓","爬升器","中转台","船上","母港仓库","在炉","金属锭","零件","船体","返地中","母城","已撤单"];
    private static readonly string[] ForgeObjects=["全景","灰帆","采掘场","碎银","中转台","货运枢纽","精炼厂","太阳能站","燃料站","造船厂","在建船","运输船","太空电梯","爬升器","母港","货船","舱段","泊位"];
    private ForgeBatch? ForgeLot=>Works.Trace(_forgeBatch)??Works.Batches.FirstOrDefault();
    private string ForgeDate(long t)=>t<Works.Start||t==long.MaxValue?"待定":$"第 {(t-Works.Start)/World.DaySeconds+1} 天";
    private string ForgeFocusName=>_forgeFocus switch
    {
        FP.Hull when Works.Build>=6=>"试航新船",
        FP.Mine when Works.Evacuated=>"封矿旧址",
        FP.Ship or FP.Module or FP.Berth=>$"{ForgeObjects[(int)_forgeFocus]}  {_forgeIndex+1:00}",
        _=>ForgeObjects[(int)_forgeFocus]
    };
    private void ForgeEntrance(float w,float h)
    {
        float y=(Landed?135:CanWatchWeather?180:130)+(_world.Outpost==null?0:49);
        if(IsSurveySample||ActiveBay!=null)y+=52;
        if(CanSeeIce)y+=IceExample?98:49;
        Chip("fg:open","太空工业   L",new(w-200,y,176,41),VLight,"system");
        if(ForgeExample)Chip("fg:exit","回原世界",new(w-200,y+49,176,41));
        if(_forgeTown&&Landed&&_body==Works.Source.Planet)
        {
            var a=Works;float top=h-309;
            Plate(new(23,top,376,185),VGlass,VBorder,14);
            Caption(TownTitle(_world,a.Source)+"  /  工坊收货",41,top+26,17,VPaper,303);
            Chip("fg:dismiss","×",new(350,top+9,37,35),VPlain);
            Caption($"签收工具 {a.Ground} 份    返回途中 {a.Descent} 份",41,top+62,16,VSea,340);
            var lot=a.Batches.LastOrDefault(v=>v.Descent+v.Ground>0);
            Caption(lot==null?"等候船厂完成试航和补货":$"来源  {a.BodyName} {lot.Mine}  ·  货批 {lot.Id}",41,top+98,15,VPale,331);
            Chip("fg:receipt","查看补货单",new(41,top+126,169,41),VActive);
        }
        if(!Landed&&_sky.ForgeShipPixel is {} p && p.X>140&&p.X<w-280&&p.Y>116&&p.Y<h-145&&
            !_zones.Any(z=>z.Rect.Intersects(new Rect2(p.X-100,p.Y-50,200,55))))
            Chip("fg:carrier","跟随矿运船",new(p.X-76,p.Y-44,152,31),VActive,"",13);
    }
    private void DrawForge(float w,float h)
    {
        if(_hideHud&&_lens==Lens.None)return;
        var m=Works;
        Shade(new(0,0,w,138),false);Shade(new(0,0,458,h),true);
        Chip("fg:system","星系全景",new(23,22,132,42),0,"system");
        Chip("fg:home","返回母城",new(164,22,132,42),0,"down");
        ClockBar(w);
        Chip("save","存档",new(w-270,22,102,42),0,"save");
        Chip("fg:exit",ForgeExample?"回原世界":"退出跟随",new(w-156,22,132,42));
        Plate(new(16,82,356,h-173),new Color("071722de"),new Color("54748176"),16);
        Caption(ForgeRoutes[(int)m.Scenario],34,113,22,VPaper,198);
        Caption(ForgeDate(_world.Seconds),247,113,15,VSea,107);
        string[] tabs=["跟随","溯源","船队","调度"];
        string[] tabKey=["watch","trace","fleet","services"];
        for(int i=0;i<4;i++)
            Chip("fg:"+tabKey[i],tabs[i],new(31+i*83,146,76,37),i==(int)_forgePage?VActive:0);
        switch(_forgePage)
        {
            case ForgePage.Watch:ForgeWatchCard();break;
            case ForgePage.Trace:ForgeTraceCard();break;
            case ForgePage.Fleet:ForgeFleetCard();break;
            case ForgePage.Services:ForgeServiceCard();break;
            case ForgePage.Scenarios:ForgeStories();break;
            case ForgePage.Power:ForgePowerCard();break;
        }
        if(ForgeExample)
        {
            Chip("fg:branch0","灰帆造船",new(w-380,84,112,39),ForgeSide==0?VActive:0);
            Chip("fg:branch1","矿脉枯竭",new(w-260,84,112,39),ForgeSide==1?VActive:0);
            Chip("fg:stories","更多场景",new(w-140,84,116,39),_forgePage==ForgePage.Scenarios?VLight:0);
        }
        float top=ForgeExample?143:84;
        Chip("fg:follow","自动跟随   F",new(w-174,top,150,39),_forgeAuto?VActive:0);
        Chip("fg:near","设备近景",new(w-174,top+47,150,39),!_forgeAuto&&_forgeView==FV.Close?VActive:0);
        Chip("fg:orbit","环绕天体",new(w-174,top+94,150,39),_forgeView==FV.Orbit?VActive:0);
        Chip("fg:wide","港区全景",new(w-174,top+141,150,39),_forgeView==FV.Wide?VActive:0);
        if(!m.Finished)
        {
            Chip("fg:next","下一件事   J",new(23,h-73,202,47),VLight,"watch",16);
            Chip("fg:step","逐项推进",new(235,h-73,130,47));
        }
        else
        {
            Chip("fg:from",m.Build>0?"从新船追溯矿源":"查最后一批货",new(23,h-73,208,47),VLight);
            Chip("fg:mine","回看矿坑",new(241,h-73,124,47));
        }
        float width=Math.Min(w-419,820),left=(w+374-width)/2;
        Plate(new(left,h-116,width,92),VGlass,VBorder,15);
        string what=ForgeStages[(int)m.Phase];
        string why=m.Phase==ForgePhase.Planned?"按空格播放，跟着第一批矿料走。也可以按 J 逐步观察。":m.Reason;
        if(m.Phase==ForgePhase.Complete&&m.Pieces.Count>0)why="点击船身查构件，沿货批回矿场，看开采后留下的缺口。";
        if(!m.Finished&&m.LiftCargo>0)what="电梯转运";
        if(!m.Finished&&m.Mining)what="采掘作业";
        if(m.Phase==ForgePhase.Mining&&m.Mining)why=$"采掘第 {m.Shifts} 班，已开采 {m.Extracted} 份。装满料仓后等待出港窗口。";
        if(m.LiftCargo>0)why=$"爬升器带着 {m.LiftCargo} 份矿料，已走完 {m.Climber:P0}。到站前不能提货。";
        if(!m.Finished&&!m.Power)why="已切断供电。打开「调度」恢复供电，继续观察。";
        Caption(what+"    /    "+ForgeFocusName,left+width/2,h-87,18,VGold,width-24,true);
        Caption(why,left+width/2,h-51,15,VPale,width-24,true);
        Caption("拖动环绕    滚轮缩放    H 隐藏    Tab 查货批",left+width/2,h-137,14,VPale,width,true,true);
        if(_lens!=Lens.None){_zones.Clear();DrawSheet(w,h);}
    }
    private void ForgeWatchCard()
    {
        var m=Works;
        if(m.Busy&&m.Installed>=2)
        {
            Caption("母港泊位",33,216,18,VGold,314);
            Caption($"执勤 {m.Active} 艘    等待 {m.Queue} 艘",33,251,16,VPaper,318);
            for(int i=0;i<8;i++)
            {
                var vessel=m.Ships.FirstOrDefault(s=>s.Berth==i);
                string txt=(i+1).ToString("00")+"  "+(vessel==null?"空泊位":ForgeLegs[(int)vessel.Leg]);
                int index=vessel==null?-1:m.Ships.TakeWhile(s=>s!=vessel).Count();
                Chip(index<0?"fg:berth"+i:"fg:ship"+index,txt,new(33+(i%2)*164,280+(i/2)*49,156,40),index<0?VMuted:VActive);
            }
            Caption($"{m.Modules.Count} 个舱段  ·  {m.Ships.Count} 艘货船",33,499,16,VSea,320);
            Chip("fg:fleet","查看所有班次",new(33,535,320,45),VActive);
            return;
        }
        Caption($"{m.BodyName}   ·   矿脉 {m.Mine}",33,216,18,VGold,315);
        Caption(m.Survey>0?$"余矿 {m.Ore} / {m.Deposit}     已采 {m.Extracted} 份":"待现场勘探确认储量",33,249,15,VPaper,318);
        _hud.DrawRect(new(33,272,318,6),new Color("253d48"));
        _hud.DrawRect(new(33,272,m.Survey>0?318f*m.Ore/Math.Max(1,m.Deposit):0,6),VSea);
        var stages=new (FP Part,string Label,string State,bool Ready)[]{
            (m.Installed>0?FP.Mine:ForgeOrigin,"矿场",m.Evacuated?"已封矿":$"料仓 {m.Bin}/{m.BinCapacity}",true),
            (m.LiftCargo>0?FP.Climber:FP.Ferry,m.LiftCargo>0?"电梯":"货船",$"在途 {m.Transit} 份",m.Ships.Count>0||m.LiftCargo>0),
            (FP.Depot,"母港",$"入仓 {m.Stored} 份",m.Installed>=2),
            (FP.Refinery,"精炼厂",$"在炉 {m.Work} 份",m.Installed>=3),
            (m.Build>0?FP.Hull:FP.Yard,"船坞",$"装船 {m.Product} 份",m.Installed>=4)};
        for(int i=0;i<stages.Length;i++)
        {
            var row=stages[i];float y=299+i*47;
            if(row.Ready)Chip("fg:focus"+row.Part,row.Label,new(33,y,115,38),_forgeFocus==row.Part?VActive:0);
            else Caption(row.Label,90,y+19,15,VMist,102,true);
            Caption(row.Ready?row.State:"等待部署",166,y+19,15,row.Ready?VPaper:VMist,183);
        }
        if(m.Silver&&m.Installed>0)Chip(m.Elevator?"fg:focusLift":"fg:focusBase",m.Elevator?"查看电梯":"中转台",new(33,549,152,42),VActive);
        Chip("fg:energy","能源与加注",new(m.Silver?195:33,549,m.Silver?158:320,42),VActive);
    }
    private void ForgeStories()
    {
        string[] brief=["从矿脊跟到船台","余矿只够十份","卫星表面转运","观察爬升器","八个泊位"];
        Caption("切换观察场景",33,217,18,VGold,318);
        for(int i=0;i<5;i++)
        {
            Chip("fg:story"+i,ForgeRoutes[i],new(33,249+i*53,130,42),i==ForgeSide?VActive:0);
            Caption(brief[i],175,270+i*53,14,VPale,179);
        }
        Caption("前两条历史会追到同一天。",33,534,14,VSea,320);
        Chip("fg:restart","重新开始全部场景",new(33,561,320,41));
    }
}
