namespace Cosmos.Core;

public sealed partial class World
{
    private static string LakePartName(LakePart kind)=>kind switch
    {
        LakePart.Mirror=>"反射镜",LakePart.Shade=>"遮阳板",LakePart.Coil=>"磁场线圈",_=>"环带工段"
    };
    // Transfer spendable material into one project depot. A reservation
    // remains there until the launch crew seals it into the freighter.
    private void ImportLake(LakeProgram p,int target)
    {
        p.NextSupply=Seconds+30*DaySeconds;
        if(ResolvePort(p.Source) is not {Active:true} city||city.CivId!=p.Owner||Inventory(city.Id) is not {} store||
            StationObstacle(city,2,0).Length!=0||!Haven!.Supply||!Haven.SpareSupply)return;
        int count=0;
        foreach(var item in new[]{Goods.Carry,Goods.Boards,Goods.Tools})
        {
            int take=Math.Min(store.Amount(item),target-count);
            if(take>0){MoveGoods(city.Id,item,-take,"湖岸专仓备件");count+=take;}
            if(count>=target)break;
        }
        PublishCapital(city.CivId);
        p.Imported+=count;p.Depot+=count;
        LakeNote(p,"Depot",$"从{PortName(p.Source)}工坊拨付 {count} 份构件，暂存发射专仓。");
    }

    private void DispatchLake(LakeProgram p)
    {
        p.Running=p.Decision!=0&&p.Power&&p.Vessel!=0&&Haven!.Power;
        if(p.Flight is {Leg:LakeLeg.Reserved} order&&(!p.Running||order.Kind==LakeCargo.Ice&&(!p.Ice||p.Decision!=1)))
        {
            order.Leg=LakeLeg.Cancelled;order.Since=Seconds;order.Due=long.MaxValue;p.Flight=null;
            if(order.Kind==LakeCargo.Ice)p.NextIce=Seconds;
            LakeNote(p,"Cancel",$"航次 {order.Id} 尚未装货，取消预留。",flight:order.Id);
        }
        // A suspended optical frame stays in its own orbital slot. Release
        // the construction tender so protection can move industry off-world.
        if(p.Building is {} b)
        {
            bool building=p.Running&&(p.Decision==1||b.Kind==LakePart.Belt);
            if(!building&&b.Due!=long.MaxValue)
            {
                b.Remaining=Math.Max(1,b.Due-Seconds);b.Due=long.MaxValue;
                LakeNote(p,"Seal",$"{LakePartName(b.Kind)} {b.Index+1} 号封存，保留已安装的构件。",b.Id,b.Flight);
            }
            else if(building&&b.Due==long.MaxValue)
            {
                b.Due=Seconds+b.Remaining;b.Remaining=0;
                LakeNote(p,"Resume",$"{LakePartName(b.Kind)} {b.Index+1} 号从原工位复工。",b.Id,b.Flight);
            }
            if(b.Due<=Seconds)AssembleLake(p,b);
            if(p.Decision==2&&b.Kind!=LakePart.Belt)p.Building=null;
        }
        if(!p.Running)return;
        if(p.Decision==1&&p.Building==null&&p.Equipment.FirstOrDefault(a=>a.Stage!=LakeStage.Online) is {} parked)
        {
            p.Building=parked;
            parked.Due=Seconds+parked.Remaining;parked.Remaining=0;
            LakeNote(p,"Resume",$"{LakePartName(parked.Kind)} {parked.Index+1} 号重新接入施工船。",parked.Id,parked.Flight);
        }
        MaintainLake(p);
        int target=p.Decision==1?13:6+p.Equipment.Count(a=>a.Kind!=LakePart.Belt);
        int needed=2*(target-p.Equipment.Count)-p.Stock;
        if(p.Building==null&&p.Stock>=2&&p.Equipment.Count<target)
        {
            // Only one rig. All component consignments and part prices are
            // even, so each frame can be traced to one delivery manifest.
            var source=p.Trips.First(t=>t.PartsLeft>=2);source.PartsLeft-=2;
            p.Stock-=2;p.Installed+=2;
            LakePart kind=p.Decision==2?LakePart.Belt:p.Mirrors<3?LakePart.Mirror:
                p.Coils<2?LakePart.Coil:p.Shades<2?LakePart.Shade:LakePart.Belt;
            int index=p.Equipment.Count(a=>a.Kind==kind);
            p.Building=new(p.Equipment.Count+1,kind,index,source.Id,Seconds,p.Style);
            p.Equipment.Add(p.Building);
            LakeNote(p,"Frame",$"航次 {source.Id} 的 2 份构件装成{LakePartName(kind)} {index+1} 号骨架。",p.Building.Id,source.Id);
        }
        if(p.Flight!=null)return;
        if(p.Ice&&p.Decision==1&&p.Surveyed>0&&p.NextIce<=Seconds&&p.IceReserve>1)
        {
            int amount=Math.Min(p.IceReserve,p.Region.Ice+p.Region.Water<96?12:5);
            BookLakeShip(p,LakeCargo.Ice,amount,p.Region.NewPort?1:0);
            p.NextIce=p.Anniversary-16*DaySeconds;
            if(p.NextIce<=Seconds)p.NextIce+=YearSeconds;
        }
        else if(needed>0)
        {
            if(p.Depot<2&&p.NextSupply<=Seconds)ImportLake(p,needed-p.Depot);
            int load=Math.Min(Math.Min(needed,8),p.Depot/2*2);
            if(load>=2)BookLakeShip(p,LakeCargo.Parts,load,2);
        }
    }

    private void BookLakeShip(LakeProgram p,LakeCargo kind,int quantity,int port)
    {
        var t=new LakeFlight(p.Trips.Count+1,++_weatherBatch,kind,quantity,port,Seconds);
        p.Trips.Add(t);p.Flight=t;
        LakeNote(p,"Reserve",$"货船 {p.Vessel} 预约航次 {t.Id}，{(kind==LakeCargo.Ice?"西部冰川":"母港专仓")}保留 {quantity} 份。",flight:t.Id);
    }
    private void LakeLegAt(LakeFlight t,LakeLeg next,int days)
    {
        t.Leg=next;t.Since=Seconds;t.Due=days>0?Seconds+days*DaySeconds:long.MaxValue;
    }
    private void MoveLakeShip(LakeProgram p,LakeFlight t)
    {
        bool ice=t.Kind==LakeCargo.Ice;
        if(ice&&t.Loaded&&t.Leg>=LakeLeg.Cruise)
        {
            var r=p.Region;
            if(t.Leg==LakeLeg.Cruise){t.Loss=1;p.Loss++;}
            if(!r.OldPort&&!r.NewPort)
            {
                LakeLegAt(t,LakeLeg.Waiting,0);t.Due=r is {RoadBlocked:true}?p.RoadDue:Seconds+DaySeconds;
                LakeNote(p,"Wait",$"旧路停运，航次 {t.Id} 在轨等待新泊位，冰仍在密封舱。",flight:t.Id);
                return;
            }
            int port=r.NewPort?1:0;
            if(t.Destination!=port||t.Leg==LakeLeg.Waiting)
            {
                t.Destination=port;t.Locked=0;p.Reroutes++;
                LakeLegAt(t,LakeLeg.Approach,3);
                LakeNote(p,"Reroute",$"航次 {t.Id} 改道{(port==1?"高岸新港":"原港")}，重新申请靠泊。",flight:t.Id);
                return;
            }
        }
        switch(t.Leg)
        {
            case LakeLeg.Reserved:
                if(!ice&&(!Haven!.Supply||!Haven.SpareSupply)){t.Due=Seconds+10*DaySeconds;return;}
                if(ice)p.IceReserve-=t.Units;else p.Depot-=t.Units;
                if(p.IceReserve<0||p.Depot<0)throw new InvalidOperationException("湖岸装载超出已勘探余量或仓位。");
                t.LoadedAt=Seconds;LakeLegAt(t,LakeLeg.Loading,2);
                LakeNote(p,"Load",$"航次 {t.Id} 封舱，装入 {t.Units} 份{(ice?"冰":"构件")}，目的地尚未入账。",flight:t.Id);
                break;
            case LakeLeg.Loading:
                t.Departed=Seconds;LakeLegAt(t,LakeLeg.Cruise,ice?24:42);
                LakeNote(p,"Depart",$"航次 {t.Id} 离港，运向{(ice?"冰原港":"远汐轨道")}。",flight:t.Id);
                break;
            case LakeLeg.Cruise:
                LakeLegAt(t,LakeLeg.Approach,3);break;
            case LakeLeg.Approach:t.Locked=Seconds;LakeLegAt(t,LakeLeg.Locked,1);break;
            case LakeLeg.Locked:LakeLegAt(t,LakeLeg.Unload,2);break;
            case LakeLeg.Unload:
                if(!t.Loaded||t.Locked==0)throw new InvalidOperationException("货船尚未锁定或交割了同一批货。");
                int receipt=t.Cargo;
                if(ice){p.Region.Ice+=receipt;p.Delivered+=receipt;p.Region.Revision++;}
                else{t.PartsLeft=receipt;p.Stock+=receipt;}
                t.Arrived=Seconds;LakeLegAt(t,LakeLeg.Arrived,1);
                LakeNote(p,"Delivery",$"航次 {t.Id} 卸下 {receipt} 份{(ice?"冰":"构件")}，途中损失 {t.Loss} 份。",flight:t.Id);
                break;
            case LakeLeg.Arrived:LakeLegAt(t,LakeLeg.Return,ice?12:42);break;
            case LakeLeg.Return:LakeLegAt(t,LakeLeg.Complete,0);p.Flight=null;break;
            default:throw new InvalidOperationException("湖岸运输阶段不合法。");
        }
    }

    private void AssembleLake(LakeProgram p,LakeAsset a)
    {
        a.Since=Seconds;
        if(a.Stage==LakeStage.Frame)
        {
            a.Stage=LakeStage.Calibration;a.Due=Seconds+8*DaySeconds;
            LakeNote(p,"Calibrate",$"{LakePartName(a.Kind)} {a.Index+1} 号进入校准，尚无产出。",a.Id,a.Flight);
            return;
        }
        a.Stage=LakeStage.Online;a.Online=a.Serviced=Seconds;a.Due=long.MaxValue;
        a.ServiceDue=Seconds+10*YearSeconds;p.Building=null;
        switch(a.Kind)
        {
            case LakePart.Mirror:p.Mirrors++;break;
            case LakePart.Shade:p.Shades++;break;
            case LakePart.Coil:p.Coils++;break;
            case LakePart.Belt:p.Sections.Add(new(a.Index+1,a.Id));break;
        }
        LakeNote(p,"Online",$"{LakePartName(a.Kind)} {a.Index+1} 号校准完毕，接入独立支路。",a.Id,a.Flight);
    }
    private void MaintainLake(LakeProgram p)
    {
        p.NextService=long.MaxValue;
        foreach(var a in p.Equipment)
        {
            if(a.Stage!=LakeStage.Online)continue;
            if(a.ServiceDue<=Seconds&&p.Spares>0)
            {
                p.Spares--;p.Maintenance++;a.Repairs++;a.Serviced=Seconds;a.ServiceDue=Seconds+10*YearSeconds;
                p.Work.Add(new(Seconds,a.Id,0,1,0,"用本地加工的备件检修"));
                LakeNote(p,"Repair",$"{LakePartName(a.Kind)} {a.Index+1} 号消耗 1 份备件，原编号继续服役。",a.Id);
            }
            if(a.ServiceDue>Seconds)p.NextService=Math.Min(p.NextService,a.ServiceDue);
        }
        if(p.Decision==2&&p.Segments>=3&&p.SurfaceIndustry)
        {
            p.SurfaceIndustry=false;
            LakeNote(p,"Protect","三段轨道工位已投用。关停冰原加工场，保留原生冰川和港区居住地。");
        }
    }
}
