namespace Cosmos.Core;

public sealed partial class World
{
    private readonly int[] _stationSupply=new int[3];
    public int InOrbitSupplies(int planet){CheckPlanet(planet);return _stationSupply[planet-1];}
    private void MoveFlight(Flight f)
    {
        switch(f.Stage)
        {
            case FlightStage.Building: PreparePad(f);break;
            case FlightStage.Window: Depart(f);break;
            case FlightStage.Ascent:
                Transition(f,FlightStage.Orbit,Seconds+6*3600,"进入近地轨道，正在追赶中继站");
                break;
            case FlightStage.Orbit:
                if(Station(f.From.Planet).Active)
                {
                    f.StationParts=2;
                    _stationSupply[f.From.Planet-1]+=f.StationParts;
                    Transition(f,FlightStage.Docked,Seconds+2*DaySeconds,"交会完成，两份设施材料留在空间站用于维护");
                }
                else
                    Transition(f,FlightStage.Docked,Seconds+2*DaySeconds,"空间站离线，保留物资，使用船上导航");
                break;
            case FlightStage.Docked:
                f.CoastAt=Seconds;f.CoastEnd=Seconds+(f.CruiseSeconds>0?f.CruiseSeconds:CruiseDuration(f));
                f.SurveyParts=1;
                Transition(f,FlightStage.Survey,Seconds+(f.CoastEnd-Seconds)*2/3,
                    "一份器材组成先行探测器，飞船按既定航线继续前进");
                break;
            case FlightStage.Survey:
                f.ProbeAt=Seconds;
                f.LocalYield=Sector(f.To.System).Climate(f.To.Planet,f.To.Region).Harvest;
                Transition(f,FlightStage.Cruise,f.CoastEnd,"探测器回传着陆区读数，船上校正航向");
                break;
            case FlightStage.Cruise:
                Transition(f,FlightStage.Approach,Seconds+DaySeconds,"进入目的地轨道，核对降落信标",true);
                break;
            case FlightStage.Approach:
                Transition(f,FlightStage.Descent,Seconds+45*60,"离轨下降，准备着陆",true);
                break;
            case FlightStage.Descent:
                f.Touched=Seconds;f.NextMeal=long.MaxValue;
                if(f.Kind==FlightKind.Founding)
                {
                    f.BuiltParts=8;
                    f.SpentFood+=Math.Min(4,f.Food);
                    Transition(f,FlightStage.Camp,Seconds+24*DaySeconds,
                        "卸下八份材料，在营地建水站、温室和信标，口粮先供施工",true);
                }
                else
                    Transition(f,FlightStage.Unloading,Seconds+2*DaySeconds,"货舱已落地，等待当地接收",true);
                break;
            case FlightStage.Camp:
                long opening=Geological?Seconds+DaySeconds:SocialEpoch+Year*YearSeconds;
                Transition(f,FlightStage.Unloading,opening,"首批设施启用。居民暂住营地，在年初登记生产",true);
                break;
            case FlightStage.Unloading:
                if(f.Kind==FlightKind.Founding)FoundOutpost(f);
                else ReceiveShip(f);
                break;
        }
    }
    private void FoundOutpost(Flight f)
    {
        if(f.Deliveries!=0 || _township!=null || f.Parts<0 || f.Food<0 || f.OnBoard<=0)
            throw new InvalidOperationException("殖民登记异常。");
        int planet=f.To.Planet,region=f.To.Region;
        if(Geological)BeginSociety();
        string name=Regions(planet)[region].Name+"分城";
        int office=NewOffice(planet,name);
        var c=Civilizations.ToArray();
        c[office]=new(office,name,f.OnBoard,0,0,0,1,true);
        Civilizations=Array.AsReadOnly(c);
        var settlement=new Settlement(office,region,f.OnBoard,0,0){PlanetId=planet,LastAction="Landing"};
        Settlements=Array.AsReadOnly(Settlements.Append(settlement).ToArray());
        var town=RegisterTown(settlement,f.From.Town,Year,"第一批移民在原着陆点建城");
        RegisterStores();
        Enrol(office,f.Leader,Year,Authority(f.Leader));
        var life=_biospheres[planet-1];
        if(life.Stage!=LifeStage.Settled)
            _biospheres[planet-1]=life with{Stage=LifeStage.Settled,RegionId=region,CivId=office,Waiting=false,Dormant=false};
        // Equipment and people transfer once. A young settlement inherits
        // knowledge, never its parent's treasury or a free relay.
        var tech=Vacant(office) with{Storage=true,Irrigation=true,Workshop=true,
            Observatory=false,ObservatoryRegion=-1,Communication=false,OrbitalEngineering=false};
        _developments[office]=DescribeDevelopment(tech,settlement.Population,false);
        var change=new DevelopmentEvent(_developmentHistory.Count+1,Seconds,Year,office,planet,region,"Expand",
            $"{f.CallSign}的登陆者在原营地建城，开始本地生产",-1,0,0,0,0,0,0,null){CivName=name};
        _developmentHistory.Add(change);RememberDevelopment(change);
        _seasons=null;
        InvalidateIndustry();
        f.To=AddressOf(town.Id);
        _township=new(f.To,f.Leader,f.Id,f.Touched,Seconds,Seconds,0,0,0);
        HandOver(f,town,true);
        CouncilNote(Seconds,"Landing",f.Leader,office,town.Id,f.Passengers,f.DeliveredFood,f.DeliveredParts,
            $"收到 {f.Passengers} 位移民。沿用母城文明，仓库和班组独立登记");
        _seekPassage=Seconds+60*DaySeconds;
    }
    private void ReceiveShip(Flight f)
    {
        var receiver=Sector(f.To.System);
        if(ResolvePort(f.To) is not {Active:true} p)
        {
            // No aliases to a replacement town. The expedition waits for
            // an actual neighbouring host rather than creating a ghost depot.
            var host=receiver.Places.FirstOrDefault(a=>a.Active && a.PlanetId==f.To.Planet &&
                receiver.Regions(a.PlanetId)[a.RegionId].Neighbors.Contains(f.To.Region));
            if(host==null)
            {
                Transition(f,FlightStage.Unloading,Seconds+90*DaySeconds,"原城已迁出，等候附近聚落接收",true);
                return;
            }
            f.To=receiver.AddressOf(host.Id);
            Transition(f,FlightStage.Unloading,Seconds+30*DaySeconds,"原城迁出，改送同星球邻镇",true);
            return;
        }
        if(receiver.PassageClosed(p.CivId,p.RegionId,4))
        {
            Transition(f,FlightStage.Unloading,Seconds+12*DaySeconds,"当地转运场封闭，物资留在船上",true);
            return;
        }
        HandOver(f,p,false);
        if(f.Kind==FlightKind.Supply && _township is {} town && town.Port==f.To)
            _township=town with{LastDelivery=Seconds,Supplies=town.Supplies+1,
                Food=town.Food+f.DeliveredFood,Parts=town.Parts+f.DeliveredParts};
        if(f.Kind==FlightKind.Passage)WelcomeVoyagers(f);
    }
    private void HandOver(Flight f,FrontierPlace destination,bool founded)
    {
        var receiving=Sector(f.To.System);
        if(f.Deliveries!=0 || f.Parts<0 || f.Food<0 || !destination.Active ||
            receiving.AddressOf(destination.Id)!=f.To || receiving.Seconds!=Seconds)
            throw new InvalidOperationException("跨星球交付未能核对。");
        if(!founded)receiving.ChangeResidents(destination.Id,f.OnBoard);
        receiving.MoveGoods(destination.Id,Goods.Grain,f.Food,$"{f.CallSign}送达口粮");
        receiving.MoveGoods(destination.Id,Goods.Boards,f.Parts,$"{f.CallSign}卸下建材");
        receiving.PublishCapital(destination.CivId);
        f.Deliveries=1;f.DeliveredFood=f.Food;f.DeliveredParts=f.Parts;f.DeliveredPeople=f.Passengers;
        Transition(f,FlightStage.Received,0,$"{f.DeliveredPeople} 人登记，入库 {f.DeliveredFood} 份粮、{f.DeliveredParts} 份材料",true);
    }
}
