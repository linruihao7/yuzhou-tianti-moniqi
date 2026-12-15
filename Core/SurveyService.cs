namespace Cosmos.Core;

public sealed partial class World
{
    private void ApplySolarStorm()
    {
        _stormDue=long.MaxValue;
        _repairDue=StormEnd;
        var weather=WeatherSatellite!;
        WeatherOffline=true;
        WeatherNote(weather,"恒星活动停机","带电粒子扫过近轨，气象星切断载荷供电，暂停观测。");
        SurveyNote(weather.Order.Part(OrbitalPart.Weather),"近轨日暴，气象星停电。");
        foreach(var craft in _surveyFleet)
        {
            // Only the home orbital band is affected. Interplanetary craft
            // past departure and equipment already retired do not restart.
            if(!craft.Active||craft.Kind is not (OrbitalPart.Radio or OrbitalPart.Mapper))continue;
            craft.Offline=true;craft.Status="日暴停机";
            SurveyNote(craft.Id,craft.Name+"进入安全姿态，中断服务。");
        }
    }
    private bool PaySurveyService(int cost,string reason)
    {
        if(SurveyPort() is not {} port||SurveyObstacle(port,cost,1).Length!=0)return false;
        TakeSupplies(port.CivId,port.Id,cost,"巡天"+reason,Seconds);
        PublishCapital(port.CivId);
        SurveyCost+=cost;
        return true;
    }
    private void RepairSurvey()
    {
        _repairDue=long.MaxValue;
        var weather=WeatherSatellite!;
        if(WeatherOffline&&!weather.Retired&&PaySurveyService(1,"气象星检修"))
        {
            SurveySpent++;WeatherOffline=false;
            WeatherNote(weather,"恢复观测","地面站完成检修，气象星等待下次过境。");
            SurveyNote(weather.Order.Part(OrbitalPart.Weather),"气象星检修用料 1 份，重新供电。");
        }
        foreach(var craft in _surveyFleet)
        {
            if(!craft.Offline||craft.RetiredAt!=0||!PaySurveyService(1,craft.Name+"检修"))continue;
            SurveySpent++;
            craft.Offline=false;craft.RepairAt=Seconds;craft.Status="已修复";
            SurveyNote(craft.Id,craft.Name+"检修用料 1 份，恢复服务。");
        }
        if((WeatherOffline&&!weather.Retired)||_surveyFleet.Any(c=>c.Offline&&c.RetiredAt==0))
        {
            SurveyReason="日暴已过，等待母港供电、人员和检修材料。";
            if(SurveyPort()!=null)_repairDue=Seconds+OrbitalMotion.Period;
        }
    }
    private void RetireSurvey(SurveyCraft craft)
    {
        craft.RetiredAt=Seconds;craft.Status="退役留轨";
        SurveyNote(craft.Id,craft.Name+"寿命耗尽，停止服务并留在原轨道。");
        RequestSalvage();
    }
    private void RequestSalvage()
    {
        // Another retirement cannot bring forward an in-flight rendezvous
        // or admit a return cargo before its own transfer completes.
        if(Survey(OrbitalPart.Cleaner) is not {Visible:true})
            _salvageDue=Math.Min(_salvageDue,Seconds+10*DaySeconds);
        NextSurveyEvent=Math.Min(NextSurveyEvent,_salvageDue);
    }
    private OrbitalId? NextWreck()
    {
        foreach(var craft in _surveyFleet)
            if(craft.RetiredAt!=0&&craft.CollectedAt==0)return craft.Id;
        var weather=WeatherSatellite!;
        return weather.RetiredAt>0&&WeatherCollectedAt==0?weather.Order.Part(OrbitalPart.Weather):null;
    }
    private void AdvanceSalvage()
    {
        _salvageDue=long.MaxValue;
        var cleaner=Survey(OrbitalPart.Cleaner);
        if(cleaner is not {Visible:true})
        {
            if(NextWreck() is not {} id)return;
            int cost=cleaner==null?3:1;
            if(!PaySurveyService(cost,"清理船出动"))
            {
                SurveyReason="等待原港通车、供电和清理船用料，退役星仍在轨。";
                if(SurveyPort()!=null)_salvageDue=Seconds+OrbitalMotion.Period;
                return;
            }
            SurveySpent++; // one propellant unit per sortie
            var origin=WeatherSatellite!.Order;
            if(cleaner==null)
            {
                var first=Manifest.First(origin.Source,origin.BuilderCiv,++_weatherBatch,Seconds);
                cleaner=new SurveyCraft(first,OrbitalPart.Cleaner,id.Builder.Planet,Seconds,0,cost,2);
                _surveyFleet.Add(cleaner);
            }
            else
            {
                cleaner.Order=cleaner.Order.Reuse(origin.Source,origin.BuilderCiv,++_weatherBatch,Seconds);
                cleaner.Cost+=cost;
                cleaner.Launch=Seconds;cleaner.DeliveredAt=0;
            }
            cleaner.Victim=id;
            cleaner.VictimEpoch=Survey(id.Part)?.Launch??WeatherSatellite.Orbit;
            cleaner.Arrival=_salvageDue=Seconds+20*DaySeconds;
            cleaner.Status="接近"+SurveyCraft.Label(id.Part);
            SurveyNote(cleaner.Id,$"清理船第 {cleaner.Order.Sortie} 次出动，领用 {cost} 份材料，"+cleaner.Status+"。",cleaner.Order.Sortie);
            return;
        }
        var target=cleaner.Victim!.Value;
        var satellite=Survey(target.Part);
        if(cleaner.InHold==0)
        {
            if(satellite!=null)
            {
                satellite.CollectedAt=Seconds;satellite.Status="离轨回收";
                cleaner.InHold=satellite.Parts;satellite.Parts=0;
            }
            else
            {
                WeatherCollectedAt=Seconds;cleaner.InHold=2;
                WeatherNote(WeatherSatellite!,"离轨回收","气象星已收入清理船，原轨道不再有该物体。");
            }
            cleaner.Status="返航待检";
            _salvageDue=Seconds+10*DaySeconds;
            SurveyNote(target,SurveyCraft.Label(target.Part)+$"离轨，{cleaner.InHold} 份旧料装入清理船，尚未入库。",cleaner.Order.Sortie);
            return;
        }
        var port=SurveyPort();
        if(port==null||PassageClosed(port.CivId,port.RegionId,4)||!GroundStationReady(port))
        {
            cleaner.Status="等待母港签收";
            if(port!=null)_salvageDue=Seconds+OrbitalMotion.Period;
            return;
        }
        int amount=cleaner.InHold;
        MoveGoods(port.Id,Goods.Carry,amount,"巡天"+SurveyCraft.Label(target.Part)+"回收入库",lot:cleaner.Order.Batch);
        PublishCapital(port.CivId);
        if(satellite!=null)
        {
            satellite.DeliveredAt=Seconds;satellite.Recovered=amount;satellite.Status="已回收入库";
        }
        else
        {
            WeatherDeliveredAt=Seconds;
            WeatherNote(WeatherSatellite!,"已回收入库","气象星回收件检验合格，2 份旧料入库。");
        }
        cleaner.DeliveredAt=Seconds;cleaner.Status="在港待命";
        cleaner.InHold=0;cleaner.Recovered+=amount;
        Salvaged+=amount;
        SurveyNote(cleaner.Id,$"{SurveyCraft.Label(target.Part)}旧料 {amount} 份通过检验，原港签收入库。",cleaner.Order.Sortie);
        if(NextWreck()!=null)_salvageDue=Seconds+10*DaySeconds;
    }
}
