namespace Cosmos.Core;

public sealed partial class World
{
    private static void SwitchForgeModules(ForgeProgram f,bool active)
    {
        for(int i=0;i<f.Sections.Count;i++)
            if(f.Sections[i].Active!=active)f.Sections[i]=f.Sections[i] with{Active=active};
    }

    // A shift settles one irradiance interval for the whole plant. The
    // battery is filled only from that interval's surplus. Radiated heat
    // comes out of the heat inventory, never from the electricity twice.
    private void PowerForge(ForgeProgram f)
    {
        int scale=f.Busy?32:1;
        long day=(Seconds-f.Start)/DaySeconds;
        f.Shadow=f.Eclipse||day%19 is 0 or 1;
        int generation=f.Shadow?0:(int)Math.Round(12*EffectiveLuminosity)*scale;
        int draw=4*scale,capacity=12*scale;
        int available=f.Battery+generation;
        f.Generated+=generation;
        f.Powered=f.Power&&available>=draw;
        if(f.Powered)
        {
            f.Draw+=draw;available-=draw;
            f.Heat+=draw;f.HeatOutput+=draw;
        }
        f.Curtailed+=Math.Max(0,available-capacity);
        f.Battery=Math.Min(capacity,available);
        int loss=Math.Min(f.Heat,scale*5);
        f.Heat-=loss;f.Radiated+=loss;
        SwitchForgeModules(f,f.Powered);
        if(!f.Powered)return;
        int prep=f.Fuel?Math.Min(f.Feed,2*scale):0;
        f.Feed-=prep;f.Produced+=prep;f.Tank+=prep;
    }

    private void OperateForge(ForgeProgram f)
    {
        f.Due=Seconds+DaySeconds;f.Mining=false;
        if(f.IncomingDrums>0&&f.FeedDue<=Seconds)
        {
            f.Feed+=f.IncomingDrums*32;
            f.InitialFeed+=f.IncomingDrums*32;
            ForgeNote(f,$"补料单 {f.FeedManifest} 签收 {f.IncomingDrums} 桶，只记制备原料。",f.FeedManifest);
            f.IncomingDrums=0;f.FeedDue=0;
        }
        PowerForge(f);
        if(!f.Powered)HoldForgeShips(f);
        else ResumeForgeShips(f);
        AdvanceForgeShips(f);
        // A sealed return pod already in free flight does not require the
        // furnace's power supply to reach the receiving workshop.
        ReceiveForgeTools(f);
        if(!f.Powered)
        {
            ForgeWait(f,!f.Power?"工业母线断电，设备停机，原批次和在制品保留。":"食期储能耗尽，设备停机等候日照。");
            if((!f.Power||f.Eclipse)&&f.Fleet.All(s=>s.Due==long.MaxValue)&&f.Descent==0&&f.IncomingDrums==0)
                f.Due=long.MaxValue;
            return;
        }
        MineForge(f);
        ShiftForgeLift(f);
        DispatchForge(f);
        RefineForge(f);
        AssembleForge(f);
        if(!f.Finished)ResolveForgeOrders(f);
    }

    private void RefineForge(ForgeProgram f)
    {
        foreach(var b in f.Lots)
        {
            if(b.Location!=ForgeLocation.Furnace)continue;
            if(++b.SmeltSteps<3)continue;
            b.Refined=Seconds;b.Location=ForgeLocation.Metal;
            // Each sealed smelt yields whole billets. Fractions are retained
            // in this lot's tailings. Two short heats cannot pool fractions.
            b.Metal=b.Assay;b.Tailings=b.Extracted-b.Metal;
            int heat=b.Extracted;
            f.Heat+=heat;f.HeatOutput+=heat;
            ForgeNote(f,$"货批 {b.Id} 分离完毕，{b.Extracted} 份矿得到 {b.Metal} 份金属、{b.Tailings} 份尾料。",b.Id);
        }
        int free=(f.Busy?8:1)-f.Lots.Count(b=>b.Location==ForgeLocation.Furnace);
        foreach(var b in f.Lots)
        {
            if(free==0)break;
            if(b.Location!=ForgeLocation.Warehouse||b.Delivered>=Seconds)continue;
            b.Location=ForgeLocation.Furnace;b.FurnaceAt=Seconds;free--;
            if(f.Phase==ForgePhase.Storage)f.Phase=ForgePhase.Smelting;
            ForgeNote(f,$"取出货批 {b.Id} 的 {b.Extracted} 份矿，封入分离炉，尾料单独回收。",b.Id);
        }
    }

    private void AssembleForge(ForgeProgram f)
    {
        if(f.Build==6){ReturnForgeTools(f);return;}
        if(f.Build==5)
        {
            if(f.Phase==ForgePhase.Inspection)
            {
                if(++f.Trials<2)return;
                f.TrialAt=Seconds;
                ForgeStage(f,ForgePhase.Trial,"密封和推力测试通过，原船离坞试航。");
                return;
            }
            if(++f.Trials<5)return;
            f.Build=6;f.RegisteredAt=Seconds;
            ForgeStage(f,ForgePhase.Delivery,$"{f.Hull.Code} 试航通过，原建造号转为船籍，核查工坊补货单。");
            if(f.Demand&&!f.Busy&&f.Ore>=5&&CurrentForgeNeed(f)>0)
            {
                f.Reordered=true;
                RequestForgeLot(f,5);
            }
            return;
        }
        if(f.Build==4)
        {
            f.Build=5;
            ForgeStage(f,ForgePhase.Inspection,"舾装完成，封舱检查连接和供电。");
            return;
        }
        foreach(var b in f.Lots)
        {
            if(b.Metal==0||b.Refined>=Seconds)continue;
            int produce=Math.Min(b.Metal,6-f.Product-f.Parts);
            if(produce<=0)break;
            b.Metal-=produce;b.Parts+=produce;b.Location=ForgeLocation.Parts;
            f.Fabrication+=produce;
            if(f.Phase==ForgePhase.Smelting)f.Phase=ForgePhase.Parts;
            ForgeNote(f,$"货批 {b.Id} 加工成 {produce} 份带炉号的构件坯料，待船台领用。",b.Id);
            return;
        }
        if(f.Build==2&&!f.Engine)
        {
            ForgeWait(f,"动力接口缺件，保留已装好的龙骨和船身，不能离坞。");return;
        }
        int stage=f.Build+1;
        (int cost,ForgePhase phase,string name)=stage switch
        {
            1=>(1,ForgePhase.Keel,"龙骨"),2=>(2,ForgePhase.Hull,"船身"),
            3=>(2,ForgePhase.Engine,"动力"),_=>(1,ForgePhase.Payload,"载荷")
        };
        if(f.Parts<cost)return;
        int left=cost;
        foreach(var b in f.Lots)
        {
            if(b.Parts==0)continue;
            int amount=Math.Min(left,b.Parts);
            b.Parts-=amount;b.Installed+=amount;left-=amount;
            if(b.Parts==0)b.Location=ForgeLocation.Hull;
            f.Fittings.Add(new(f.Fittings.Count+1,b.Id,amount,stage,Seconds,f.Hull,name));
            if(left==0)break;
        }
        f.Build=stage;
        int source=f.Fittings[^1].Batch;
        ForgeStage(f,phase,$"船台装好{name}，用料 {cost} 份。沿构件号可追到货批 {source}。",batch:source);
    }

    private int CurrentForgeNeed(ForgeProgram f)=>ResolvePort(f.Source) is {Active:true} town&&town.CivId==f.Owner?
        ForgeNeed(Inventory(town.Id)):0;

    private void ReturnForgeTools(ForgeProgram f)
    {
        if(f.Ground+f.Descent>=3||f.Metal==0||!f.Demand)return;
        int need=Math.Min(3-f.Ground-f.Descent,CurrentForgeNeed(f));
        if(need==0)return;
        foreach(var b in f.Lots)
        {
            if(b.Metal==0||b.Refined>=Seconds||b.DropAt!=0)continue;
            int units=Math.Min(b.Metal,need);
            b.Metal-=units;b.Descent=units;b.DropAt=Seconds+3*DaySeconds;
            if(b.Metal==0)b.Location=ForgeLocation.Descent;
            ForgeNote(f,$"已登记的新船接下工坊补货单，送出 {units} 份工具，返回舱在途。",b.Id);
            break;
        }
    }

    private void ReceiveForgeTools(ForgeProgram f)
    {
        foreach(var b in f.Lots)
        {
            if(b.Descent==0||b.DropAt>Seconds)continue;
            if(ResolvePort(f.Source) is not {Active:true} town||town.CivId!=f.Owner||!GroundStationReady(town))
            {
                b.Metal+=b.Descent;b.Descent=0;b.Location=ForgeLocation.Metal;
                ForgeNote(f,"收货港不能接收，返回舱交还原批材料。",b.Id);continue;
            }
            MoveGoods(town.Id,Goods.Tools,b.Descent,"锻星工坊签收",lot:b.Id);
            PublishCapital(f.Owner);
            b.Ground+=b.Descent;b.Descent=0;
            if(b.Metal==0)b.Location=ForgeLocation.Ground;
            ForgeNote(f,$"{PortName(f.Source)}工坊实收 {b.Ground} 份工具，已入地表仓。",b.Id);
        }
    }

    private void ResolveForgeOrders(ForgeProgram f)
    {
        if(f.Active>0||f.Descent>0||f.IncomingDrums>0||f.Stored+f.Work+f.Platform+f.LiftCargo>0)return;
        if(f.Lots.Any(b=>b.Location is ForgeLocation.Seam or ForgeLocation.Bin))
        {
            if((!f.Shipping||!f.Warehouse||f.Maintenance||!f.Fuel&&f.Tank<(f.Elevator?3:4))&&
               f.Fleet.All(s=>s.Due==long.MaxValue)&&f.Lots.All(b=>b.Location!=ForgeLocation.Seam)&&
               f.Build is 0 or 6)
            {
                f.Mining=false;
                f.Due=long.MaxValue;
            }
            return;
        }
        if(f.Build==6)
        {
            if(Seconds==f.RegisteredAt||f.Metal>0&&f.Demand&&f.Ground<3&&CurrentForgeNeed(f)>0&&
               f.Lots.Any(b=>b.Metal>0&&b.DropAt==0))return;
            ForgeStage(f,ForgePhase.Complete,$"船身已登记，{f.Ground} 份工具送回地表。回到{f.BodyName}可复查矿坑。",0);
        }
        else if(f.Product+f.Parts+f.Metal<6)
        {
            ForgeStage(f,f.Evacuated?ForgePhase.Exhausted:ForgePhase.Cancelled,
                f.Evacuated?"矿脉枯竭，封矿撤场。剩余金属不足，船台停工，保留半成品。":"未发运订单已撤销，货物留在原处，港区停止派船。",0);
        }
        else if(f.Build==2&&!f.Engine)f.Due=long.MaxValue;
    }
}
