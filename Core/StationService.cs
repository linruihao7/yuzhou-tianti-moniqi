namespace Cosmos.Core;

public sealed partial class World
{
    // The crew register names an existing member of the home population.
    // A free seat in the workforce becomes a named resident only if no idle
    // adult is already indexed. Ground staff excludes the seat until return.
    private void SendStationCrew(OrbitalStation s,int delay)
    {
        var city=ResolvePort(s.Source)!;
        Resident? p=null;
        int known=0;
        foreach(int id in _living)
        {
            var candidate=Person(id)!;
            if(candidate.Home!=city.Id)continue;
            known++;
            if(p==null&&candidate.Journey==0&&candidate.Kind<0&&!candidate.Retired&&!candidate.Sick&&!IceAssigned(id)&&!HavenAssigned(id)&&
               candidate.Age(ElapsedYears) is >=18 and <=45&&!s.Roster.Any(prior=>prior.PersonId==id))
                p=candidate;
        }
        if(p==null)
        {
            if(known>=city.Population)return;
            p=AddPerson(city,checked(_nextEmployeeId++),23+StyleOf(Seed,city.Id,_stationTripId,12),-1,-1);
            Memo(p,"Enroll","从本城现有居民中登记空闲工程员，列入轮班名册",at:Seconds);
        }
        var trip=ReserveStationTrip(s,s.Source,0,StationCargo.Crew,StationPart.Habitat,1,Math.Clamp(6-s.Food,0,3),delay);
        trip.PassengerId=p.Id;
        s.Roster.Add(new(p,StationPart.Laboratory){TripId=trip.Id});
        Memo(p,"StationRoster","在家待命，准备从发射中心前往合港站",at:Seconds);
    }

    private void ReceiveStationCrew(OrbitalStation s,StationTrip t)
    {
        if(t.Kind==StationCargo.Crew)
        {
            var arrival=s.Roster.Single(p=>p.TripId==t.Id);
            arrival.Location=StationLocation.OnDuty;arrival.Started=Seconds;t.Aboard=0;
            Memo(Person(arrival.PersonId)!,"StationDuty","合港站交接班，负责实验、观测与转运巡检",at:Seconds);
            if(_stationService==long.MaxValue)_stationService=Seconds+24*DaySeconds;
            if(s.Roster.FirstOrDefault(p=>p!=arrival&&p.Location==StationLocation.OnDuty) is {} prior)
            {
                BoardReturn(prior,t);
                s.Rotations++;
            }
        }
        if(t.Kind==StationCargo.Evacuation)
        {
            var leaving=s.Roster.Single(p=>p.PersonId==t.PassengerId&&p.Location==StationLocation.OnDuty);
            BoardReturn(leaving,t);
        }
        if(t.Kind==StationCargo.Repair)RepairStation(s);
        if(s.Food>1&&s.Conserving&&s.OnDuty>0)
        {
            s.Conserving=false;
            StationNote("补给入仓，恢复轮班与非关键服务。");
        }
    }

    private void BoardReturn(StationWorker rider,StationTrip t)
    {
        rider.TripId=t.Id;rider.Location=StationLocation.Returning;t.Aboard=1;
        Memo(Person(rider.PersonId)!,"StationReturn",t.Kind==StationCargo.Evacuation?"站存不足，封舱撤离":"完成交接，乘班车返乡",at:Seconds);
    }

    private void RefreshStation(OrbitalStation s)
    {
        foreach(var m in s.Modules)
        {
            if(m.OnlineAt==0)continue;
            bool critical=m.Part is StationPart.Core or StationPart.Habitat;
            bool off=s.Abandoned||m.Damaged||m.Disconnected||!critical&&s.Conserving;
            var stage=s.Abandoned||m.Disconnected||m.Damaged?StationStage.Sealed:
                off?StationStage.Offline:StationStage.Online;
            if(m.Stage!=stage){m.Stage=stage;m.Since=Seconds;}
            m.Powered=!off;
        }
        if(!s.Part(StationPart.Antenna).Active&&_stationLetter!=long.MaxValue&&s.Letters[^1] is {Received:0} interrupted)
        {
            s.Letters[^1]=interrupted with{Failure="站内通信中断，本轮报告未送达"};
            _stationLetter=long.MaxValue;
            StationNote("通信舱隔离，在途报告失效，恢复后须重新观测。",StationPart.Antenna);
        }
        if(!s.Part(StationPart.Dock).Active)
        {
            foreach(var t in s.Flights.Where(t=>t.Berth==1&&t.Delivered==0))
            {
                t.Berth=-1;t.LockedAt=0;
                StationPhaseAt(t,StationPhase.Queued,0,"取消二号泊位预约，原船保留货物，重新申请主泊位。");
            }
            AdmitStationShips(s);
        }
    }

    private void AbandonStation(OrbitalStation s)
    {
        if(s.Abandoned)return;
        s.Abandoned=true;s.AbandonedAt=Seconds;s.Conserving=true;
        _stationReview=_stationService=long.MaxValue;
        foreach(var m in s.Modules)if(m.Due!=long.MaxValue)m.Due=long.MaxValue;
        RefreshStation(s);
        StationNote("人员已撤回，封存各舱，留存原结构、货批与维修记录。");
    }

    private void RestockStation(OrbitalStation s)
    {
        if(s.Supply==StationSupply.Stopped)return;
        if(s.Abandoned)
        {
            if(ResolvePort(s.Source) is not {Active:true} home||StationObstacle(home,1,3).Length!=0)
            {
                _stationReview=Seconds+OrbitalMotion.Period;
                return;
            }
            s.Abandoned=false;s.Conserving=false;
            foreach(var m in s.Modules)
                if(m.Stage is StationStage.Extending or StationStage.Aligning or StationStage.Fastening or StationStage.Testing)
                {m.Due=Seconds+DaySeconds;m.Since=Seconds;}
            RefreshStation(s);
            StationNote("母城恢复保障，原站号重新启用，复核留存的构件与接头。");
        }
        foreach(var m in s.Modules.Where(m=>m.Stage==StationStage.Empty))
        {
            var prior=s.Flights.Single(t=>t.Id==m.TripId);
            if(prior.Phase!=StationPhase.Cancelled)continue;
            if(ResolvePort(prior.Source) is not {Active:true} city||city.CivId!=prior.Manifest.BuilderCiv||StationObstacle(city,4,0).Length!=0)
            {
                _stationReview=Seconds+OrbitalMotion.Period;
                continue;
            }
            OrderSections(s,prior.Source,2,m.Part);
        }
        var source=ResolvePort(s.Source);
        if(source is not {Active:true}||source.CivId!=s.Owner)return;
        bool incoming=s.Flights.Any(t=>t.Active&&t.Delivered==0&&t.Kind==StationCargo.Crew);
        var worker=s.Roster.FirstOrDefault(p=>p.Location==StationLocation.OnDuty);
        bool rotation=worker==null||Seconds-worker.Started>=144*DaySeconds;
        if(!incoming&&rotation&&s.Part(StationPart.Habitat).Active&&StationObstacle(source,1,3).Length==0)
        {
            SendStationCrew(s,2);
            incoming=true;
        }
        if(worker==null&&!incoming)_stationReview=Seconds+OrbitalMotion.Period;
        if(worker==null)return;
        var failed=s.Modules.FirstOrDefault(m=>m.Damaged);
        if(failed!=null&&!s.Flights.Any(t=>t.Active&&t.Kind==StationCargo.Repair)&&StationObstacle(source,1,0).Length==0)
            ReserveStationTrip(s,s.Source,0,StationCargo.Repair,failed.Part,1,0,Preparation(s.LastCertificate));
        if(s.Food<=2&&!incoming&&!s.Flights.Any(t=>t.Active&&t.Kind==StationCargo.Supply))
        {
            foreach(var port in new[]{s.Partner,s.Source})
            {
                if(ResolvePort(port) is not {Active:true} p||p.CivId!=(port==s.Source?s.Owner:s.Ally)||StationObstacle(p,0,2).Length!=0)continue;
                ReserveStationTrip(s,port,0,StationCargo.Supply,StationPart.Dock,0,2,Preparation(s.LastFix));
                break;
            }
        }
    }

    private void RepairStation(OrbitalStation s)
    {
        foreach(var m in s.Modules.Where(m=>m.Damaged))
        {
            if(s.Spares==0||s.OnDuty==0)break;
            s.Spares--;s.UsedParts++;m.Damaged=false;m.RepairCount++;
            StationNote(m.Name+"消耗一份备件，修复受损接头并复测。",m.Part);
        }
        RefreshStation(s);
    }

    private void OperateStation(OrbitalStation s)
    {
        _stationService=Seconds+24*DaySeconds;
        if(s.OnDuty==0)
        {
            if(!s.Flights.Any(t=>t.Active))AbandonStation(s);
            return;
        }
        _stationTick++;
        // The accounting interval is one revolution. One worker consumes one
        // grain unit per three orbits. Emergency return does not need a new lot.
        if(_stationTick%3==0&&s.Food>0){s.Food--;s.Consumed++;}
        if(s.Food<=1&&!s.Conserving)
        {
            s.Conserving=true;
            StationNote("议会优先保留生活舱与核心舱，暂停科研、通信和中转。");
        }
        if(s.Food==0&&!s.Flights.Any(t=>t.Kind==StationCargo.Evacuation&&t.Active))
        {
            foreach(var t in s.Flights.Where(t=>t.Kind==StationCargo.Crew&&t.Phase<=StationPhase.Loading))
                CancelStationTrip(s,t);
            foreach(var person in s.Roster.Where(p=>p.Location==StationLocation.OnDuty))
            {
                var trip=ReserveStationTrip(s,s.Source,0,StationCargo.Evacuation,StationPart.Habitat,0,0,1);
                trip.PassengerId=person.PersonId;
            }
            StationNote("站内口粮耗尽，取消轮班，派出应急接驳船。");
        }
        if(_stationTick%4==0&&s.Part(StationPart.Laboratory) is {Active:true} lab)
        {
            lab.Damaged=true;
            StationNote("实验室接头失压，隔离该区，申请一份备件。",lab.Part);
        }
        RepairStation(s);
        if(s.Supply!=StationSupply.Stopped&&s.Food>0)RestockStation(s);

        // Totals cover one full orbit, including eclipse. Battery is charged
        // only from the remainder after loads and never billed as another load.
        int generated=s.Part(StationPart.Core).Active?10:0;
        int used=s.Power;
        int accepted=Math.Min(4-s.Battery,generated-used);
        s.Generated+=generated;s.UsedPower+=used;s.Battery+=accepted;s.Curtailed+=generated-used-accepted;
        if(s.Food==0||s.OnDuty==0)return;
        int target=Survey(OrbitalPart.Scout)?.Target??0;
        if(target>0)
        {
            StationResult(s,StationPart.Telescope,target,1);
            if(ChartedRegions>0)StationResult(s,StationPart.Laboratory,target,1);
        }
        if(s.Part(StationPart.Antenna).Active&&ResolvePort(s.Source) is {Active:true})
        {
            bool observed=target>0&&s.Part(StationPart.Telescope).Active;
            bool certified=target>0&&ChartedRegions>0&&s.Part(StationPart.Laboratory).Active&&s.Installed>0&&s.Heat<=10;
            var port=Position(s.Source.Planet);
            var star=observed?Position(target):port;
            double range=Math.Sqrt(Math.Pow(port.X-star.X,2)+Math.Pow(port.Y-star.Y,2));
            s.Letters.Add(new(s.Letters.Count+1,s.Source,observed?target:0,range,observed,certified,Seconds));
            _stationLetter=Seconds+DaySeconds/4;
        }
    }

    // Dispatch uses only decoded local information. While a current fix or
    // test certificate is missing, the port performs two days of its own checks.
    private int Preparation(long measured)=>measured>0&&Seconds-measured<=48*DaySeconds?2:4;

    private void AdvanceStationReport(OrbitalStation s)
    {
        var report=s.Letters[^1];
        _stationLetter=long.MaxValue;
        if(report.Sent==0)
        {
            if(!s.Part(StationPart.Antenna).Active||s.OnDuty==0||s.Food==0)
                report=report with{Failure="无可用发送工位"};
            else
            {
                double distance=(OrbitalMotion.Position(Seconds,s.ProposedAt)-new OrbitalVector(0,1,0)).Length/24000;
                _stationLetter=Seconds+DaySeconds/4+TravelSeconds(distance);
                report=report with{Sent=Seconds,Due=_stationLetter};
                StationResult(s,StationPart.Antenna,s.Source.Town,1);
            }
        }
        else if(ResolvePort(report.Receiver) is not {Active:true} receiver||receiver.CivId!=s.Owner||
                !GroundStationReady(receiver)||!Receiving)
            report=report with{Failure="原城地面站停用或拒收，未采纳本轮资料"};
        else if(report.Received==0)
        {
            report=report with{Received=Seconds};
            _stationLetter=Seconds+DaySeconds/4;
        }
        else
        {
            report=report with{Decoded=Seconds};
            if(report.Observed&&report.Range>0)s.LastFix=report.Measured;
            if(report.Certified)s.LastCertificate=report.Measured;
        }
        if(report.Failure.Length>0)StationNote(report.Failure,StationPart.Antenna);
        s.Letters[^1]=report;
    }

    private void StationResult(OrbitalStation s,StationPart part,int target,int amount)
    {
        var m=s.Part(part);
        if(!m.Active||target<=0||s.Food==0||s.Roster.FirstOrDefault(p=>p.Location==StationLocation.OnDuty) is not {} operatorOnDuty)return;
        m.Output+=amount;
        s.Results.Add(new(++_stationOutputs,Seconds,part,operatorOnDuty.PersonId,target,amount));
        switch(part)
        {
            case StationPart.Dock:s.Throughput+=amount;break;
            case StationPart.Telescope:s.Observations+=amount;break;
            case StationPart.Laboratory:s.Research+=amount;break;
            case StationPart.Antenna:s.Signals+=amount;break;
        }
    }
}
