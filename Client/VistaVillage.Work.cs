using System;
using Cosmos.Core;
using Godot;

public partial class VistaVillage
{
    private int Season => _earth!.Season;
    private int CurrentShift(Resident p) => Season + (_light < .45f ? 4 : 0)
        + (_time < p.ArrivalUntil ? 8 : 0) + (_time - p.Home.VisitAt < 6 ? 16 : 0)
        + (p.Role==Trade.Builder ? 32*BuildTask(p.Home) : 0);

    private int BuildTask(Town t)
    {
        for(int i=-6;i<t.Homes;i++)
        {
            if(i==-6 && t.Age<4) continue;
            if(t.Building(i,_lastTick).Working) return i;
        }
        for(int i=0;i<Shops.Length;i++)
            if(ShopVisible(t,i) && t.Building(12+i,_lastTick).Working) return 12+i;
        return -10;
    }

    private void Walk(Resident p, float dt)
    {
        if (dt <= 0) return;
        if (p.Shift != CurrentShift(p)) Assign(p);
        if (p.Rest > 0)
        {
            p.Rest -= dt;
            if (p.Rest > 0) return;
            p.Stage = (p.Stage + 1) % 4;
            if (p.Stage == 0) p.Trips++;
            Assign(p);
        }
        var delta = p.Goal - p.Pos;
        float length = delta.Length();
        if (length < .5f)
        {
            p.Pos = p.Goal;
            if (++p.NextStop < p.Stops.Count)
            {
                p.Goal = p.Stops[p.NextStop];
                return;
            }
            p.Rest = .38f + (p.Id * 13 % 17) * .051f;
            p.Walking = false;
            return;
        }
        float pace = (18 + p.Id * 7 % 12) * p.Home.Scale;
        if (p.Home.Budget?.Shortage > 0) pace *= 1.15f;
        float moved = Math.Min(length, pace * dt);
        p.Pos += delta * (moved / length);
        p.Walking = true;
        if (Math.Abs(delta.X) > .2f) p.Face = Math.Sign(delta.X);
        p.Gait += moved * .38f;
    }

    private void Assign(Resident p)
    {
        Town town = p.Home;
        p.Shift = CurrentShift(p);
        var plan = town.Budget;
        var door = Dwellings[p.House] + new Vector2(0,6);
        var lane = new Vector2((p.Id * 3 % 13) - 6, (p.Id * 7 % 11) - 5);
        var farm = Rows[(p.Id + p.Trips) % Rows.Length] + new Vector2((p.Id * 13 % 34)-17,0);
        bool damaged = (plan?.Harvest ?? town.Climate.Harvest) <= 0;
        bool autumn = Season == 2, winter = Season == 3;
        bool thin = plan?.Shortage > 0;
        var kit = town.Tech;
        bool aid = town.Visit == "Aid" && _time - town.VisitAt < 6;
        bool signal = town.Visit == "Signal" && _time - town.VisitAt < 6;
        bool inspire = town.Visit == "Inspire" && _time - town.VisitAt < 6;
        string harvest = damaged ? "照目前的天气，今年将会绝收" : $"今年预计收获 {plan?.Harvest ?? 0} 份粮食";
        string stores = town.Place.Stock == 0 ? "粮仓已经见底" : $"粮仓里还有 {town.Place.Stock} 份粮食";
        var target = p.Stage switch { 0 => door, 1 => Plaza, 2 => farm, _ => Plaza };
        p.Cargo = Load.None;
        if (_time < p.ArrivalUntil)
        {
            target = door;
            p.Cargo = Load.Hammer;
            p.Doing = $"正在{_earth!.Regions(_planet)[town.Region].Name}安家";
            p.Reason = $"刚带着 {p.People} 人从{_earth.Regions(_planet)[p.From].Name}迁来";
        }
        else if (inspire && p.Role is Trade.Builder or Trade.Watcher)
        {
            target = kit.ProjectId == 3 ? Sky : kit.ProjectId == 2 ? Shop : Hall;
            p.Cargo = Load.Journal;
            p.Doing = "和工匠讨论新的想法";
            p.Reason = $"{kit.Project}研究增加了 {town.Amount} 点";
        }
        else if (signal && p.Role is Trade.Watcher or Trade.Miller or Trade.Farmer)
        {
            target = kit.Observatory ? Sky : Plaza;
            p.Cargo = Load.Journal;
            p.Doing = kit.Observatory ? "记录刚才的闪光" : "和邻居谈论天上的光";
            p.Reason = kit.Observatory ? "观测台正在核对光序" : "这里有人看见了闪光";
        }
        else if (aid && p.Role is Trade.Driver or Trade.Porter or Trade.Keeper)
        {
            target = p.Stage % 2 == 0 ? Plaza : Depot;
            p.Cargo = p.Stage % 2 == 0 ? Load.None : Load.Grain;
            p.Doing = "帮忙把新粮搬进仓库";
            p.Reason = $"刚收到 {town.Amount} 粮，现有 {town.Place.Stock} 粮";
        }
        else if (p.Role==Trade.Builder && BuildTask(town) is int task && task!=-10)
        {
            target=task switch { -1=>Hall,-2=>Depot,-3=>Mill,-4=>Market,-5=>Plaza,-6=>Shop,
                _=>(task>=12 ? Shops[task-12].Door : Dwellings[task])+new Vector2(0,6) };
            p.Cargo=Load.Hammer;
            p.Doing=task switch { -1=>"在中心广场建造新地标",-2=>"改建粮仓",-3=>"更新生产设施",
                -4=>"整修商铺",-5=>"铺设广场",-6=>"改建工坊",_=>"翻建街边的住宅" };
            var build=town.Building(task,_lastTick);
            if (task>=12) p.Doing="翻建街边的店屋";
            p.Reason=$"{CityAges.Title(_earth!,town.Age)}   ·   {build.Target} 级{build.Phase}";
        }
        else if (town.Age==0)
        {
            target=p.Role switch {
                Trade.Farmer=>p.Stage<2?farm:Depot, Trade.Miller=>p.Stage<2?Mill:Depot,
                Trade.Builder=>p.Stage<2?Hall:door, Trade.Keeper=>p.Stage<2?Depot:Plaza,
                Trade.Watcher=>p.Stage<2?Sky:Plaza, _=>p.Stage<2?Market:Depot };
            p.Doing=p.Role switch {
                Trade.Farmer=>p.Stage<2?"在灌木丛里采集食物":"把采来的食物带回营地",
                Trade.Miller=>"在木架上晾晒食物",Trade.Builder=>"给住处加固支架",Trade.Keeper=>"清点过冬的食物",
                Trade.Watcher=>"沿营地巡看",_=>"往营地搬运食物" };
            p.Cargo=p.Role==Trade.Builder?Load.Wood:p.Role==Trade.Watcher?Load.None:Load.Bundle;
            p.Reason=thin?"营地还缺 "+plan!.Shortage+" 份食物":harvest;
        }
        else switch (p.Role)
        {
            case Trade.Farmer:
                target = p.Stage switch { 0 => door, 1 => Plaza, 2 => winter ? Shop : farm,
                    _ => autumn && !damaged ? Depot : winter ? Mill : farm + new Vector2(15,4) };
                p.Cargo = autumn && !damaged && p.Stage == 3 ? Load.Grain : winter ? Load.Hammer : Load.Hoe;
                p.Doing = damaged ? "查看受损的庄稼" : p.Stage == 0 ? "收好农具回家" :
                    Season == 0 ? "给春田翻土播种" : Season == 1 ? (town.Climate.Cold ? "护住受寒的幼苗" : "给麦田除草") :
                    winter ? "趁农闲修补工具" :
                    p.Stage == 3 ? "把新麦送往粮仓" : "在田间收割";
                p.Reason = harvest;
                break;
            case Trade.Driver:
            case Trade.Porter:
                bool reserve = town.Place.Stock > 0 && (winter || plan?.Used > 0 || thin);
                target = p.Stage switch
                {
                    0 => reserve ? Depot : Mill,
                    1 => Plaza,
                    2 => reserve ? door : autumn && !damaged ? farm : Market,
                    _ => reserve ? Plaza : Depot
                };
                if (reserve && p.Stage is 1 or 2 || !damaged && autumn && p.Stage == 3)
                    p.Cargo = Load.Grain;
                p.Doing = reserve ? p.Stage is 1 or 2 ? "把存粮送到人家" : "赶回粮仓领粮" :
                    thin ? "去集市打听粮食" : !damaged && autumn && p.Stage == 3 ? "把新粮送去入库" :
                    p.Role == Trade.Driver ? "在集市和粮仓间赶车" : "帮街坊搬运日用品";
                p.Reason = thin ? $"按目前的收成还缺 {plan!.Shortage} 粮" : stores;
                break;
            case Trade.Miller:
                target = p.Stage switch { 0 => Mill, 1 => Plaza, 2 => Depot, _ => Mill };
                p.Cargo = p.Stage == 3 && town.Place.Stock > 0 ? Load.Grain : Load.None;
                p.Doing = town.Place.Stock == 0 ? "清理空磨盘" : p.Stage == 3 ? "把谷物带去磨坊" : "检查磨坊的储粮";
                p.Reason = stores;
                break;
            case Trade.Builder:
                bool relay = town.Tower.RegionId == town.Region && town.Tower.Status == "Building";
                target = p.Stage switch
                {
                    0 => Shop, 1 => Plaza, 2 => relay ? Sky : kit.ProjectId == 3 ? Sky : kit.ProjectId == 2 ? Shop : door, _ => Hall
                };
                p.Cargo = p.Stage is 1 or 2 ? Load.Wood : Load.Hammer;
                p.Doing = relay ? "把木料送往工地" : thin ? "给住户补屋顶" :
                    kit.ProjectId == 2 && kit.Progress > 0 ? "搭建工坊" :
                    kit.Workshop ? "从工坊领材料" : "修整农具";
                p.Reason = relay ? $"已投入 {town.Tower.Invested} 份材料" :
                    kit.ProjectId < 0 ? $"城里有 {kit.Materials} 份材料" :
                    kit.CanInspire || kit.Progress > 0 ? $"{kit.Project}研究 {kit.Progress}/{kit.Required}" : kit.Missing.Split('，')[0];
                break;
            case Trade.Keeper:
                target = p.Stage switch { 0 => Depot, 1 => Hall, 2 => Market, _ => Depot };
                p.Cargo = Load.Journal;
                p.Doing = thin ? "向议事厅报告粮食缺口" : plan?.Used > 0 ? "核对开仓用粮" : "清点粮仓";
                p.Reason = thin ? $"预计还缺 {plan!.Shortage} 粮" : stores;
                break;
            default:
                target = p.Stage switch { 0 => Sky, 1 => Hall, 2 => Mill, _ => Sky };
                p.Cargo = _light < .45f ? Load.Lamp : Load.Journal;
                p.Doing = kit.Observatory && kit.ObservatoryRegion == town.Region ? "将观测结果带回镇上" :
                    _light < .45f ? "提灯巡夜" : town.Climate.Cold ? "沿村边查看霜冻" : "巡视进村的路";
                p.Reason = kit.Observatory ? "观测台会留存天空记录" : town.Climate.Cold ? "气温低，庄稼易受冻" : "守望田野和村庄";
                break;
        }
        if (town.Age>=4 && _time>=p.ArrivalUntil && !inspire && !signal && !aid)
        {
            if (p.Role==Trade.Miller)
            {
                p.Doing=p.Stage==2 ? "为仓库检查供能" : town.Age>=6?"维护清洁能源设备":"检查动力设备";
                p.Cargo=Load.Hammer; p.Reason="维持街区和生产设施的运转";
            }
            else if (p.Role==Trade.Farmer && town.Age>=5)
                p.Doing=damaged?"检查受损的种植区":p.Stage==0?"收工回家":p.Stage==3&&autumn?"运送温室收成":"照看温室作物";
            else if (p.Role==Trade.Driver && p.Doing.Contains("赶车")) p.Doing="到集市和仓库间配送";
            else if (p.Role==Trade.Builder && p.Doing.Contains("木料")) p.Doing="把构件运往中继站工地";
        }
        if (target == Sky || target == Shop || target == Mill || target == Depot || target == Hall || target == Market)
            target += new Vector2(0,7);
        town.Roads.Plan(p,target + lane);
    }
}
