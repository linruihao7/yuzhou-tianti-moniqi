using Cosmos.Core;

internal static partial class Program
{
    private static readonly List<string> GoodsFlow=[],Orders=[],Runs=[],Legs=[],Warehouses=[],Repair=[];
    private static void AuditTrade(string label,World world)
    {
        if(!world.HasTrade)return;
        var stock=new Dictionary<(int Town,Goods Item),int>();
        var shipments=world.GoodsBook.Where(e=>e.Contract>0).ToLookup(e=>e.Contract);
        foreach(var entry in world.GoodsBook)
        {
            var key=(entry.Place,entry.Item);
            Require(entry.Before+entry.Delta==entry.After && entry.After>=0 &&
                (entry.Item==Goods.Grain || stock.GetValueOrDefault(key)==entry.Before),"库存不平 "+label+entry.Id);
            stock[key]=entry.After;
            GoodsFlow.Add(Row(label,entry.Id,entry.At,entry.Year,entry.Place,entry.Office,entry.Item.Label(),entry.Delta,
                entry.Before,entry.After,entry.Reason,entry.Contract,entry.Lot));
        }
        foreach(var w in world.Warehouses)
        {
            foreach(var item in Enum.GetValues<Goods>().Where(g=>g!=Goods.Grain))
                Require(w.Amount(item)==stock.GetValueOrDefault((w.Place,item)),"结存不一致");
            Warehouses.Add(Row(label,w.Place,w.Office,w.Planet,w.Region,w.Timber,w.Ore,w.Boards,w.Tools,w.Carry,
                w.Grain,w.Rations,w.RequestedTools,w.UsedTools,w.MissedTools,w.FreightCost,w.Handled,w.OperatingDays));
        }
        foreach(var o in world.Orders)
        {
            var entries=shipments[o.Id];
            Require(entries.Sum(e=>e.Delta)==(o.Active?-o.Amount:0) && entries.Count(e=>e.Delta>0)==(o.Active?0:1),"在途不平");
            Orders.Add(Row(label,o.Id,o.Seller,o.Buyer,o.Item.Label(),o.Amount,o.UnitPrice,o.Freight,o.Signed,o.Dispatched,
                o.PlanArrival,o.Closed,o.Driver,o.Trunk.Label(),o.Legs,o.Stage.Label(),o.Reason));
        }
        foreach(var leg in world.Waybills)
            Legs.Add(Row(label,leg.Id,leg.Order,leg.At,leg.Place,leg.Segment+1,leg.Mode.Label(),leg.Units,leg.Stage.Label(),leg.Paid,leg.Reason));
        foreach(var t in world.Manufacturing)
        {
            Require(t.Pending?t.Output+t.Waste==0:t.Input==t.Output+t.Waste,"加工批次不平");
            Runs.Add(Row(label,t.Id,t.Place,t.Office,t.Started,t.Due,t.Finished,t.Ingredient.Label(),t.Product.Label(),t.Input,
                t.Pending?t.Input:0,t.Output,t.Waste,t.Employees,t.Kilowatts,t.Reason));
        }
    }
    private static void InspectTrade(Observation story,World a,World b)
    {
        var direct=a.Orders[0];var inland=b.Orders[0];
        Require(direct.Closed==68*D && inland.Closed==384*D && inland.Legs==3 &&
            b.Waybills.Count(x=>x.Order==1 && x.Stage==ContractStage.Transfer)==2,"转运时间");
        var reopen=story.Create(true);var normal=story.Create(false);var cut=story.Create(true);
        for(int y=1;y<=10;y++)
        {
            if(y==4)Require(reopen.SetRoadClosed(0,1,2,false),"复通操作");
            foreach(var (world,name) in new[]{(normal,"直达"),(cut,"矿道封闭"),(reopen,"三年后复通")})
            {
                world.FinishYear();
                var room=world.Inventory(1)!;
                Repair.Add(Row(name,y,room.RequestedTools,room.UsedTools,room.RequestedTools-room.UsedTools,room.MissedTools,
                    room.OperatingDays,room.FreightCost,world.Inventory(3)!.Handled,room.RepairsDue));
            }
            if(y==1)Require(normal.Inventory(1)!.UsedTools>0 && cut.Inventory(1)!.UsedTools==0,"首年维修因缺工具暂停");
            if(y==7)Require(!reopen.Inventory(1)!.RepairsDue && reopen.Inventory(1)!.RequestedTools==reopen.Inventory(1)!.UsedTools,"未消化积压");
        }
        Require(Timeline.Copy(reopen).Digest()==reopen.Digest(),"复通重演");
        AuditTrade("三年后复通",reopen);
        Console.WriteLine($"TRADE_OK quote={direct.Freight}/{inland.Freight} delivery_days={direct.Closed/D}/{inland.Closed/D} transfers=2 opened=3 catchup_by=7 orders={a.Orders.Count+b.Orders.Count} legs={a.Waybills.Count+b.Waybills.Count}");
    }
    private static void WriteTrade()
    {
        Write("实物流水","世界,记录,秒,年,聚落,政区,品类,变动,期初,期末,原因,订单,批次",GoodsFlow);
        Write("逐单核账","世界,单号,卖方,买方,品类,数量,单价,运费,预留秒,发出秒,预计秒,结案秒,承运员,干线,总段数,状态,结果",Orders);
        Write("逐段运单","世界,记录,订单,时刻,接洽聚落,第几段,运输,数量,状态,实付运费,说明",Legs);
        Write("工坊批次","世界,批次,城址,政区,投料秒,预计秒,入库秒,原料,成品,投入,在制,产出,损耗,在岗人数,用电,状态",Runs);
        Write("分类库存","世界,城址,政区,星球,地区,木材,矿石,建材,工具,旧料,原粮,口粮,工具需求,已使用,当季缺口累计,实付运费,累计装卸,运转天数",Warehouses);
        if(Repair.Count>0)Write("复通对照","世界,年末,累计需求,使用,待修,当季缺口累计,运转天数,付运费,南谷装卸,次年减班",Repair);
    }
}
