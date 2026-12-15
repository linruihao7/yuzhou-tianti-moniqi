using Cosmos.Core;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static void ProveStores(World w)
    {
        var stock=new Dictionary<(int Town,Goods Item),int>();
        foreach(var e in w.GoodsBook)
        {
            var key=(e.Place,e.Item);
            if(e.Item!=Goods.Grain)Equal(stock.GetValueOrDefault(key),e.Before,"实物期初");
            Check(e.After>=0 && e.After==e.Before+e.Delta,"出入库逐笔相符");
            stock[key]=e.After;
        }
        foreach(var room in w.Warehouses)
        foreach(var kind in Enum.GetValues<Goods>().Where(x=>x!=Goods.Grain))
            Equal(stock.GetValueOrDefault((room.Place,kind)),room.Amount(kind),"实物结存");
        foreach(var civ in w.Civilizations.Where(c=>c.Alive))
            Equal(w.Capital(civ.Id),w.Development(civ.Id).Materials,"材料仅为成品和旧料之和");
        foreach(var lot in w.Manufacturing)
            Check(lot.Pending?lot.Input>0 && lot.Output==0 && lot.Waste==0:lot.Input==lot.Output+lot.Waste,"投入、在制、产出和损耗");
        var byOrder=w.GoodsBook.Where(e=>e.Contract>0).ToLookup(e=>e.Contract);
        foreach(var order in w.Orders)
        {
            var sequence=byOrder[order.Id];
            Equal(order.Active?-order.Amount:0,sequence.Sum(x=>x.Delta),"库存与在途相抵");
            Equal(1,sequence.Count(x=>x.Delta<0),"只预留一次");
            Equal(order.Active?0:1,sequence.Count(x=>x.Delta>0),"不能重复卸货");
        }
    }

    private static string InventorySplit()
    {
        using var disk=new DiskCase();
        var legacy=Story(StoryMap.Household).Create(false);
        legacy.Step(5*Year);
        var k=disk.Store.Save(legacy,"旧林场");
        var branch=disk.Store.Load(disk.Store.ImportChapter(disk.Store,k,"转入分类账",5));
        Equal(legacy.Developments.Sum(d=>d.Materials),branch.Warehouses.Sum(t=>t.Carry),"未知来源全部单列");
        Check(branch.Warehouses.All(t=>t.Available==t.Carry && t.Ore+t.Timber==0),"无重复建账");
        branch.RunTo(30*Year);
        ProveStores(branch);
        Check(branch.Places.Any(t=>!t.Active) && branch.GoodsBook.Any(e=>e.Reason=="撤城接收"),"撤城前后的新旧仓库");
        var original=disk.Store.Load(k);
        Equal(legacy.Digest(),original.Digest(),"原档不动");
        var world=Story(StoryMap.Junction).Create(false);
        Equal(70,world.Warehouses.Sum(x=>x.Available+x.Timber+x.Ore),"开局只分一次");
        world.FinishYear();
        foreach(var p in world.Places.Where(t=>t.Active && t.Founded<=1))
        {
            foreach(var (kind,goods) in new[]{(0,Goods.Timber),(2,Goods.Ore)})
            {
                var yard=world.Industry(p.CivId,p.RegionId,kind);
                if(yard==null)continue;
                Equal(yard.LastDelivered,world.GoodsBook.Where(e=>e.Year==1 && e.Place==p.Id && e.Item==goods &&
                    e.Reason is "林场送达" or "矿场送达").Sum(e=>e.Delta),"只计上一年运抵货物");
            }
        }
        ProveStores(world);
        return $"家族版第五年接续，{legacy.Developments.Sum(d=>d.Materials)} 份旧料全部归档，废弃林场转移实物后逐项核对。";
    }
    private static string MillBatches()
    {
        var w=Story(StoryMap.Junction).Create(false);
        w.Step(18*Day);
        var pending=w.Factories.First(t=>t.Product==Goods.Boards);
        Check(w.SetRoadClosed(0,0,5,true),"停止燃料供应");
        w.Step(60*Day);
        Check(w.Manufacturing[pending.Id-1] is{Pending:true,Output:0},"停电时在制品没有凭空完成");
        Check(w.SetRoadClosed(0,0,5,false),"恢复供电");
        w.Step(40*Day);
        var done=w.Manufacturing[pending.Id-1];
        Check(!done.Pending && done.Waste>0 && done.Output>0,"恢复后原批次完成");
        w.RunTo(10*Year);
        ProveStores(w);
        foreach(var g in new[]{Goods.Boards,Goods.Tools,Goods.Rations})
            Check(w.Manufacturing.Any(b=>b.Product==g && b.Output>0 && b.Employees>0 && b.Waste>0),"实际加工 "+g);
        Check(w.Manufacturing.Any(k=>k.Reason=="等待矿石") && w.GoodsBook.Any(e=>e.Reason=="港口修护"),"缺料等待与工具用途");
        return $"{w.Manufacturing.Count} 条生产或等待记录，待机保留投入，复工有实际损耗，三种成品都有真实投入。";
    }
    private static string TradeReserve()
    {
        var s=Story(StoryMap.Junction);
        var w=s.Create(false);
        w.Step(11*Day);
        var first=w.Orders.First();
        int town=first.Seller;
        var stock=w.Inventory(town)!;
        Check(first is {Held:true,Item:Goods.Ore} && w.Held(town,Goods.Ore)==first.Amount,"只锁定待装货物");
        var digest=w.Digest();
        var quotes=w.Offers(1,Goods.Ore,99).Where(q=>q.Seller==town).ToArray();
        Check(quotes.Sum(q=>q.Offered)<=stock.Ore && w.Digest()==digest,"在途和预留不能重复报价");
        Check(w.SetRoadClosed(0,1,2,true),"装货前封路");
        Equal(ContractStage.Cancelled,w.Freight(first.Id)!.Stage,"取消");
        Equal(stock.Ore+first.Amount,w.Inventory(town)!.Ore,"货物退回原仓库");
        Check(!w.SetRoadClosed(0,1,2,true),"相同命令不再记账");
        ProveStores(w);
        w.RunTo(4*Year);
        ProveStores(w);
        Check(w.Orders.Any(o=>o.Seller==3 && o.Item==Goods.Ore && o.Stage==ContractStage.Delivered),"改向备用仓库采购");
        return $"首单预留 {first.Amount} 份，未装车全数释放。改由南谷交付，报价、借粮和撤单分别核算。";
    }
    private static string TradeJourney()
    {
        var s=Story(StoryMap.Junction);
        var delayed=s.Create(false);
        delayed.Step(35*Day);
        var order=delayed.Orders.First();
        double t=order.Progress(delayed.Seconds);
        Check(delayed.SetRoadClosed(0,1,2,true),"运输中封路");
        delayed.Step(11*Day);
        Check(delayed.Freight(order.Id) is {Stage:ContractStage.Delayed} stuck &&
            Math.Abs(stuck.Progress(delayed.Seconds)-t)<1e-8,"货在原地等待");
        delayed.SetRoadClosed(0,1,2,false);
        delayed.Step(55*Day);
        Equal(order.PlanArrival+11*Day,delayed.Freight(order.Id)!.Closed,"通路后从原位置恢复");
        var back=s.Create(false);
        back.Step(38*Day);back.SetRoadClosed(0,1,2,true);back.Step(260*Day);
        Check(back.Orders[0].Stage==ContractStage.Defaulted && back.Waybills.Any(b=>b.Stage==ContractStage.Returning),"超时随原车折返");
        ProveStores(back);
        var alt=s.Create(true);alt.Step(Year);
        Check(alt.Orders[0].InTransit && alt.Waybills.Count(e=>e.Order==1 && e.Stage==ContractStage.Transfer)==2,"跨年两次转运");
        alt.Step(100*Year);
        Check(Enum.GetValues<Vehicle>().All(v=>alt.Waybills.Any(e=>e.Mode==v && e.Stage==ContractStage.Moving)),"四种运输都承接有效订单");
        ProveStores(alt);
        return "核对在途封闭 11 日、逾期折返、跨年换乘。商队、列车、商船、货机均有实际运单。";
    }
    private static string TradeReload()
    {
        using var disk=new DiskCase();
        var s=Story(StoryMap.Junction);
        var direct=s.Create(false);var alt=s.Create(true);
        var final=s.Create(true);final.RunTo(4*Year);
        long[] cuts=[9,10,14,20,42,104,113,247,256,364,365,383,384,385];
        foreach(long day in cuts)
        {
            alt.RunTo(day*Day);
            var restored=disk.Store.Load(disk.Store.Save(alt,"山路订单"));
            Check(alt.Digest()==restored.Digest() && alt.Orders.SequenceEqual(restored.Orders) &&
                alt.Manufacturing.SequenceEqual(restored.Manufacturing),"装卸与在制品可读回");
            restored.RunTo(4*Year);
            Check(restored.Digest()==final.Digest() && restored.GoodsBook.SequenceEqual(final.GoodsBook) &&
                restored.Waybills.SequenceEqual(final.Waybills),"送达后只有一份");
        }
        direct.RunTo(3*Year);alt.RunTo(3*Year);
        Check(direct.Inventory(1)!.UsedTools>alt.Inventory(1)!.UsedTools &&
            alt.Orders[0].Freight>direct.Orders[0].Freight && alt.Orders[0].Closed>direct.Orders[0].Closed,"下游真实缺工具");
        alt.SetRoadClosed(0,1,2,false);
        alt.RunTo(7*Year);
        var h=alt.Inventory(1)!;
        Check(h.UsedTools==h.RequestedTools,"复通后消化积压");
        ProveStores(alt);
        Equal(alt.Digest(),Timeline.Copy(alt).Digest(),"商路复通命令复演");
        return $"逐日切片 {cuts.Length} 份，第一单运费 {direct.Orders[0].Freight} 对 {alt.Orders[0].Freight}，复通至第七年末使用 {h.UsedTools} 份工具。";
    }
}
