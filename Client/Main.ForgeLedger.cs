using Cosmos.Core;
using Godot;
using System;
using System.Linq;
using FP=ForgeKit.Part;

public partial class Main
{
    private void ForgeTraceCard()
    {
        var m=Works;
        var b=ForgeLot;
        if(b==null)
        {
            Caption("谁要这批货？",33,218,18,VGold,318);
            Caption($"{TownTitle(_world,m.Source)}    缺 {m.Need} 份工具",33,258,16,VPaper,318);
            if(_world.ForgeBids.LastOrDefault() is {} bid)
                Caption($"方案评分 {bid.Score}    维持现状 {bid.Wait}",33,295,15,VSea,318);
            IceParagraph(m.Reason,33,340,317,5,15,VPale);
            Caption("开采订单签发后可以追溯每批矿料。",33,503,14,VMist,317);
            Chip("fg:mine","去矿脉看看",new(33,550,319,42),VActive);
            return;
        }
        int ix=m.Batches.TakeWhile(x=>x.Id!=b.Id).Count()+1;
        Caption($"货批 {b.Id}   ·   {ForgeLocations[(int)b.Location]}",33,217,17,VGold,224);
        Chip("fg:prevLot","‹",new(268,197,38,37));Chip("fg:nextLot","›",new(314,197,38,37));
        Caption($"{m.BodyName} {b.Mine}  /  第 {ix} 批，共 {m.Batches.Count} 批",33,257,15,VPaper,320);
        Caption($"申请 {b.Requested} 份    获配 {b.Mass} 份    已采 {b.Extracted} 份",33,289,14,VSea,319);
        string haul=b.Loaded==0?"等待装船":$"运船 {b.Ship}   第 {b.Trip} 趟   {ForgeDate(b.Loaded)}装船";
        Caption(haul,33,321,14,VPale,319);
        int refined=b.Metal+b.Parts+b.Installed+b.Descent+b.Ground;
        Caption(b.Refined==0?"尚未精炼":$"金属 {refined} 份     尾料 {b.Tailings} 份",33,352,15,VPaper,320);
        var piece=m.Pieces.ElementAtOrDefault(_forgePiece);
        if(piece?.Batch!=b.Id)piece=m.Pieces.FirstOrDefault(a=>a.Batch==b.Id);
        if(piece!=null)
        {
            Caption($"构件 {piece.Id}  ·  {piece.Name}  ·  {piece.Mass} 份",33,389,15,VGold,320);
            Caption("船籍 "+piece.Hull.Code.Replace("ForgeHull","锻星"),33,420,13,VPale,319);
        }
        else Caption($"已装船 {b.Installed} 份    已送达地表 {b.Ground} 份",33,398,15,VSea,319);
        var records=m.History.Where(x=>x.Batch==b.Id).Reverse().ToArray();
        if(records.Length>0)
        {
            var entry=records[Math.Min(_forgeLog,records.Length-1)];
            Caption($"{ForgeDate(entry.At)}  ·  记录 {entry.Id}",33,462,14,VMist,230);
            if(_forgeLog+1<records.Length)Chip("fg:older","‹",new(269,444,38,35));
            if(_forgeLog>0)Chip("fg:later","›",new(314,444,38,35));
            IceParagraph(entry.Text,33,497,319,2,14,VPale,22);
        }
        Chip("fg:mine","回到矿源",new(33,554,140,42),VActive);
        if(m.Pieces.Count>0)Chip("fg:piece","下一件构件",new(184,554,168,42));
        else if(m.Ships.Count>0)Chip("fg:fleet","追踪货船",new(184,554,168,42));
    }
    private void ForgeFleetCard()
    {
        var m=Works;
        Caption($"在航 {m.Active}    排队 {m.Queue}    泊位 {m.Berths}",33,214,16,VGold,320);
        if(m.Ships.Count==0)
        {
            IceParagraph("运输船还没到位。等待基地装配完成，再看哪艘船接下这笔订单。",33,272,316,4,16,VPale,28);return;
        }
        int pageCount=(m.Ships.Count+5)/6;
        int a=Math.Clamp(_forgeFleet,0,pageCount-1)*6;
        for(int i=a;i<Math.Min(a+6,m.Ships.Count);i++)
        {
            var s=m.Ships[i];
            string place=s.Berth>=0?$"泊位 {s.Berth+1}":s.Batch>0?$"货批 {s.Batch}":"空载";
            Chip("fg:ship"+i,$"船 {s.Id}   {ForgeLegs[(int)s.Leg]}   {place}   {s.Cargo} 份",
                new(33,244+(i-a)*42,319,36),_forgeIndex==i&&_forgeFocus is FP.Ship or FP.Ferry?VActive:0,"",14);
        }
        var chosen=m.Ships[Math.Clamp(_forgeIndex,0,m.Ships.Count-1)];
        Caption($"船 {chosen.Id}   燃料 {chosen.Fuel}   已派 {chosen.Trips} 趟   检修 {chosen.Repairs} 次",33,510,14,VSea,319);
        if(m.Ships.Count>1)
        {
            Chip("fg:previous","上一页",new(33,548,100,39));Chip("fg:more","下一页",new(252,548,100,39));
            Caption($"{a/6+1} / {pageCount}",192,568,15,VPaper,100,true);
        }
        else
        {
            Caption("船籍 "+chosen.Vessel.Code.Replace("OreCarrier","运矿"),33,300,13,VPale,319);
            Caption($"下一次交接    {ForgeDate(chosen.Due)}",33,340,15,VMist,319);
            Caption($"已预约 {m.Reserved} 份   母港占用 {m.Stored}/{m.Capacity}",33,382,15,VPale,319);
            IceParagraph(m.Reason,33,430,314,3,14,VGold,22);
            Chip("fg:trace","查看这批矿料",new(33,548,319,40),VActive);
        }
    }
    private static readonly (ForgeControl Key,string Label,string On,string Off)[] ForgeButtons=[
        (ForgeControl.Power,"供电","接通","切断"),(ForgeControl.Eclipse,"日照","食期","直射"),
        (ForgeControl.Shipping,"航线","开放","停航"),(ForgeControl.Warehouse,"接收仓","开放","满仓"),
        (ForgeControl.Engine,"动力件","供应","缺件"),(ForgeControl.Maintenance,"检修","进坞","待命"),
        (ForgeControl.Demand,"订单","接单","停单"),(ForgeControl.Elevator,"电梯","申请","货船")];
    private void ForgeServiceCard()
    {
        var m=Works;
        Caption(m.Finished?"本次运单已结束":"点击一个条件，观察后果",33,214,16,VGold,319);
        for(int i=0;i<ForgeButtons.Length;i++)
        {
            var (key,label,on,off)=ForgeButtons[i];
            bool enabled=ForgeOn(m,key);
            bool ok=_world.CanSetForge(key,enabled?0:1);
            string text=label+"  "+(enabled?on:off);
            var box=new Rect2(33+i%2*164,247+i/2*50,155,41);
            if(ok)Chip("fg:toggle"+key,text,box,enabled?VActive:0,"",14);
            else Caption(text,box.GetCenter().X,box.GetCenter().Y,14,VMist,150,true);
        }
        string hint=m.LiftReason.Length>0&&m.ElevatorRequested?m.LiftReason:
            m.Finished?"切换另一条历史，可以对照同一时间的矿场和船厂。":
            !m.Demand?"停止接新单。已经装船的货物会完成交接。":
            "操作会暂停时间，按空格观察变化。灰字为当前无法变更的条件。";
        IceParagraph(hint,33,472,318,3,14,VPale,23);
        Chip("fg:energy","查看电力与燃料",new(33,552,319,42),VActive);
    }
    private void ForgePowerCard()
    {
        var m=Works;
        Caption(m.Powered?"设备运转中":"等待电力",33,216,18,VGold,314);
        Caption($"发电 {m.Generated}    耗电 {m.Draw}    存电 {m.Battery}",33,259,15,VPaper,319);
        Caption($"弃电 {m.Curtailed}    余热 {m.Heat}    散热 {m.Radiated}",33,291,14,VPale,319);
        Caption($"燃料罐 {m.Tank}    已用 {m.FuelUsed}    原料 {m.Feed}",33,334,15,VSea,319);
        if(m.Fills.LastOrDefault() is {} f)
        {
            Caption($"船 {f.Ship}   最近加注 {f.After-f.Before} 份",33,372,14,VPale,319);
            Caption($"站罐 {f.TankBefore} → {f.TankAfter}    船舱 {f.Before} → {f.After}",33,401,14,VPale,319);
        }
        if(m.Elevator)Caption($"爬升 {m.Climber:P0}     缆上 {m.LiftCargo} 份",33,448,15,VGold,319);
        else IceParagraph(m.LiftReason,33,441,319,2,14,VMist);
        if(!m.Busy&&m.Installed>=3)
        {
            Chip("fg:focusSolar","太阳能站",new(33,493,153,40));
            Chip("fg:focusFuel","加注站",new(196,493,156,40));
        }
        if(_world.CanSetForge(ForgeControl.Fuel,m.Fuel?0:1))
            Chip("fg:toggleFuel",m.Fuel?"停止制油":"恢复制油",new(33,551,153,43));
        Chip("fg:services","运行条件",new(196,551,156,43),VActive);
    }
}
