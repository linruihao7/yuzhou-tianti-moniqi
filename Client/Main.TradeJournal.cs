using System;
using System.Linq;
using Cosmos.Core;
using Godot;

public partial class Main
{
    private int _watchFreight,_tradePlace;
    private bool _followFreight;
    private void ResetFreightView(){_watchFreight=_tradePlace=0;_followFreight=false;}

    private string MarketName(int id)
    {
        if(TrailPlace(id) is not {} place)return "旧址";
        return _world.Regions(place.PlanetId)[place.RegionId].Name;
    }

    private static string CargoUse(Goods item)=>item switch
    {
        Goods.Ore=>"打制工具",Goods.Timber=>"制作建材",Goods.Boards=>"城镇建设",
        Goods.Tools=>"维修设备",Goods.Rations=>"开袋供餐",_=>"仓储"
    };
    private string TradeDate(long at)=>SocialDate(at);

    private bool InSight(Order o)=>TrailPlace(o.Seller)?.PlanetId==Planet;
    private Order? TrackedOrder()
    {
        if(_world.Freight(_watchFreight) is {} chosen && InSight(chosen))return chosen;
        return _world.Carriers.FirstOrDefault(InSight)??_world.Orders.LastOrDefault(InSight);
    }
    private int TradeTown()
    {
        if(_tradePlace>0 && TrailPlace(_tradePlace)?.PlanetId==Planet)return _tradePlace;
        return _world.Warehouses.FirstOrDefault(d=>d.Planet==Planet && d.Region==Area)?.Place??
            _world.Warehouses.FirstOrDefault(d=>d.Planet==Planet)?.Place??0;
    }
    private void StartFreightWatch()
    {
        if(_journalTopic!=5)return;
        _tradePlace=1;
        _watchFreight=1;
        UpdateFreightWatch();
    }
    private void UpdateFreightWatch()
    {
        if(_world.Seconds<=384*World.DaySeconds)_watchFreight=1;
        else if(_world.Carriers.FirstOrDefault(InSight) is {} live)_watchFreight=live.Id;
        _tradePlace=1;
        if(_world.Seconds>384*World.DaySeconds)
        {
            _followFreight=false;
            _journalPage=_world.Seconds<=497*World.DaySeconds?2:1;
            CentreStory(0,1.78f);
        }
        else if(TrackedOrder() is {} o)OpenFreight(o);
        else {_journalPage=0;_followFreight=false;FrameStory();}
    }
    private void OpenFreight(Order order)
    {
        ShowJournal(5);
        _tradePlace=order.Buyer;
        _watchFreight=order.Id;
        _followFreight=true;
        _targetLand=order.Stage==ContractStage.Moving?3.7f:order.InTransit?2.86f:1.73f;
        TrackFreight();
    }
    private Vector2? ShipmentPosition(Order o)
    {
        if(_towns.DeliveryPoint(o) is {} p)return p;
        int id=o.Stage==ContractStage.Delivered?o.Buyer:o.Seller;
        return TrailPlace(id) is {} place && place.PlanetId==Planet?VistaLand.Site(place.RegionId):null;
    }
    private void TrackFreight()
    {
        if(TrackedOrder() is not {} o || ShipmentPosition(o) is not {} p){_followFreight=false;return;}
        var place=TrailPlace(o.Stage==ContractStage.Delivered?o.Buyer:o.Seller);
        if(place!=null)SelectSite(place.RegionId);
        _where=ClampLook(p+new Vector2(170/Math.Max(_targetLand,.4f),-8));
    }
    private bool StoryGate(int office,int region,int kind,bool close)
    {
        if(_world.PreviewRoad(office,region,kind,close) is not {} edit || !_world.CanConfirm(edit) || !SnapshotBefore(edit))return false;
        return _world.Confirm(edit);
    }
    private void TradeAction(string key)
    {
        if(key is "mill" or "list"){_journalPage=key=="mill"?2:3;_journalScroll=0;return;}
        if(key=="gate" && _world.Scene==StoryMap.Junction)
        {
            bool close=!_world.RoadClosed(0,1,2);
            if(StoryGate(0,1,2,close))
            {
                _world.Paused=true;
                RefreshScene();
                Tell(close?"石脊的矿道已关闭。留意在途的矿石。":"矿道复通。看看港口多久能修好。");
            }
            return;
        }
        if(key=="town" || key=="visit")
        {
            int id=TradeTown();
            if(key=="town")
            {
                var all=_world.Warehouses.Where(r=>r.Planet==Planet).Select(r=>r.Place).ToArray();
                if(all.Length>0)id=all[(Array.IndexOf(all,id)+1)%all.Length];
            }
            _tradePlace=id;_journalScroll=0;_followFreight=false;
            if(TrailPlace(id) is {} t)CentreStory(t.RegionId,1.88f);
            return;
        }
        if(key.StartsWith("show") && int.TryParse(key[4..],out int n) && _world.Freight(n) is {} entry && InSight(entry))
            OpenFreight(entry);
        if(TrackedOrder() is not {} current)return;
        switch(key)
        {
            case "live":
                OpenFreight(_world.Carriers.FirstOrDefault(InSight)??_world.Orders.Last(InSight));break;
            case "prev":if(_world.Orders.LastOrDefault(o=>o.Id<current.Id && InSight(o)) is {} prev)OpenFreight(prev);break;
            case "next":if(_world.Orders.FirstOrDefault(o=>o.Id>current.Id && InSight(o)) is {} next)OpenFreight(next);break;
            case "track":if(_followFreight)_followFreight=false;else OpenFreight(current);break;
        }
    }

    private void DrawTrade()
    {
        JPages("运单","仓库","加工","往来");
        if(_journalPage is 1 or 2){DrawFactory(_journalPage==2);return;}
        if(_journalPage==3){DrawOrders();return;}
        bool junction=_world.Scene==StoryMap.Junction;
        if(TrackedOrder() is {} order)
        {
            var o=order;
            string from=MarketName(o.Seller),to=MarketName(o.Buyer);
            JLine($"{from}  →  {to}",161,VPaper,20);
            JLine($"第 {o.Id} 单    {o.Item.Label()} × {o.Amount}    用于{CargoUse(o.Item)}",194,VGold,16);
            JLine($"{o.Mode.Label()}   {o.Leg+1} / {o.Legs} 段    {o.Stage.Label()}   第 {1+Math.Max(0,(o.Active?_world.Seconds:o.Closed)-o.Signed)/World.DaySeconds} 天",224,o.Stage==ContractStage.Delayed?StopRed:VSea);
            JLine($"单价 {o.UnitPrice}    运费 {o.Freight}    合计 {o.Value}",251);
            string time=o.Active?$"原定 {TradeDate(o.PlanArrival)} 到达":$"{TradeDate(o.Closed)} {o.Stage.Label()}";
            JLine(time+"   ·   "+(o.Legs==1?"直达":"两次转运"),279,VMist,14);
            JParagraph(o.Reason,309,VPale);
            if(_world.Orders.Any(t=>t.Id<o.Id && InSight(t)))JChip("trade:prev","上一单",0,353,84);
            if(_world.Orders.Any(t=>t.Id>o.Id && InSight(t)))JChip("trade:next","下一单",90,353,84);
            JChip("trade:track",_followFreight?"松开镜头":o.Active?"跟随这批货":"看交割地点",180,353,130,VActive);
        }
        else
        {
            JLine(junction?"白湾需要工具修船":"还没有跨城运单",167,VPaper,20);
            JParagraph(junction?"港口的工坊要先收到矿石，才能打出工具。":"等城镇有人手又能互通时，买卖双方会比较报价。",211);
            if(junction)
            {
                JParagraph(_world.RoadClosed(0,1,2)?"石脊矿道已封。南谷有备用矿，路上要换两次车。":"石脊有矿，有铁路。试试左上角的另一条分支。",282,VGold);
                JLine("点左上角的日期，看看谁接下订单。",363,VSea,15);
            }
        }
        JChip("trade:live","找在途货物",0,412,147,VLight);
        if(junction)DrawTradeGate(412);
        else JChip("trade:list","所有订单",156,412,154,VMuted);
    }

    private void DrawTradeGate(float y)
    {
        if(_world.Scene!=StoryMap.Junction)return;
        bool closed=_world.RoadClosed(0,1,2);
        if(_world.PreviewRoad(0,1,2,!closed)==null){JLine("矿道已停用",y+18,VMist,14,156,154);return;}
        JChip("trade:gate",closed?"恢复石脊矿道":"封闭石脊矿道",156,y,154,closed?VActive:VMuted);
    }

    private void DrawFactory(bool runs)
    {
        int id=TradeTown();
        if(_world.Inventory(id) is not {} d){JLine("这里还没有仓库。",175);return;}
        JChip("trade:visit",MarketName(id)+" · 定位",0,146,160,VActive);
        JChip("trade:town","切换城镇",167,146,143);
        if(!runs)
        {
            JLine($"木材   {d.Timber}         建材   {d.Boards}          旧料   {d.Carry}",209);
            JLine($"矿石   {d.Ore}         工具   {d.Tools}",238);
            JLine($"原粮   {d.Grain}         口粮   {d.Rations}",267);
            int held=_world.Carriers.Where(o=>o.Seller==id && o.Held).Sum(o=>o.Amount);
            JLine($"另有预留 {held}    到货 {d.ReceivedLoads} 批    转运 {d.Handled} 件",297,VMist,14);
            int missing=d.RequestedTools-d.UsedTools;
            JLine($"维修已用 {d.UsedTools} / {d.RequestedTools} 件工具",332,VGold,17);
            JLine(missing==0?"当前没有积压。":$"还缺 {missing} 件。"+(d.RepairsDue?"设备带病运转。":"正在等下一批。"),363,missing==0?VSea:StopRed);
            JLine($"已付运费 {d.FreightCost}    ·    在途货物尚未入库",388,VMist,14);
            JChip("trade:mill","查加工批次",0,414,147,VLight);
            DrawTradeGate(414);
            return;
        }
        var lots=_world.Manufacturing.Where(t=>t.Place==id).Reverse().ToArray();
        JLine($"可用人手  {_world.FreeHands(id)}     可用电力  {_world.AvailablePower(id)}",209,VSea,15);
        int j=0;
        foreach(var lot in lots.Skip(3*_journalScroll).Take(3))
        {
            float y=241+59*j++;
            string subject=lot.Input==0?lot.Product.Label()+"线":lot.Ingredient.Label()+" × "+lot.Input+" → "+lot.Product.Label();
            JLine($"#{lot.Id}    {subject}    {lot.Reason}",y,lot.Pending?VGold:VPaper,15);
            string result=lot.Pending?$"{lot.Employees} 人   用电 {lot.Kilowatts}    在制 {lot.Input}":
                lot.Input>0?$"成品 {lot.Output}   损耗 {lot.Waste}   经手 {lot.Employees} 人":TradeDate(lot.Started)+"  暂未投料";
            JLine(result,y+24,VMist,14);
        }
        if(lots.Length==0)JParagraph("等工坊接到需求，就能从这里查看每一批原料的去向。",259,VMist);
        JPager(lots.Length,3,"加工记录");
    }

    private void DrawOrders()
    {
        var orders=_world.Orders.Where(InSight).Reverse().ToArray();
        if(orders.Length==0)JLine("这里还没有成交记录。",173,VMist);
        int j=0;
        foreach(var o in orders.Skip(_journalScroll*6).Take(6))
        {
            string line=$"#{o.Id}  {MarketName(o.Seller)} → {MarketName(o.Buyer)}   {o.Item.Label()} × {o.Amount}   {o.Stage.Label()}";
            JChip("trade:show"+o.Id,line,0,150+44*j++,310,o.Active?VActive:VMuted);
        }
        JPager(orders.Length,6,"全部运单");
    }
    private void DrawWaybill(float w,float h)
    {
        if(_journalPage!=0 || TrackedOrder() is not {} o || ShipmentPosition(o) is not {} pos)return;
        var p=MapPoint(pos);
        var chip=new Rect2(p.X-100,p.Y-114,200,32);
        if(p.X<110 || p.X>w-483 || p.Y>h-80 || p.Y<185 || Episode!=null && chip.Intersects(new(20,76,337,100)))return;
        var c=o.Stage is ContractStage.Delayed or ContractStage.Returning?StopRed:VGold;
        Stroke(chip.GetCenter()+Vector2.Down*16,p-Vector2.Down*19,new(c,.75f),1.6f);
        _hud.DrawArc(p,32,-2.7f,-.4f,21,c,2.4f,true);
        _hud.DrawArc(p,32,.4f,2.7f,21,c,2.4f,true);
        Plate(chip,new("071924ee"),new(c,.67f),8);
        Caption($"{o.Mode.Label()}   ·   {o.Item.Label()} × {o.Amount}   {o.Stage.Label()}",chip.GetCenter().X,chip.GetCenter().Y,14,c,189,true);
    }
}
