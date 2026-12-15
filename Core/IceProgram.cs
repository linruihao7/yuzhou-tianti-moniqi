namespace Cosmos.Core;

public sealed partial class World
{
    private object IceSnapshot()=>new {Ice,NextIceEvent,IceReason};

    // An ordinary world reaches this proposal by the same annual gate as
    // the story. Orders, station services and the crew are never injected.
    public static World IceStory()
    {
        var w=new World(20261212,CivSettings.Partnership.Extend(13));
        for(int i=0;i<750&&w.Ice==null&&!w.Geological;i++)w.FinishYear();
        if(w.Ice==null)throw new InvalidOperationException(w.IceReason);
        w.Paused=true;
        return w;
    }

    private void CloseIceYear(YearReport report)
    {
        if(Ice==null&&Outpost is {LastFix:>0,LastCertificate:>0})
            NextIceEvent=report.EndSeconds;
    }

    private void AdvanceIce()
    {
        NextIceEvent=long.MaxValue;
        if(Ice==null)ProposeIce();
        if(Ice is not {} m)return;
        if(m.Due<=Seconds)AdvanceIceFlight(m);
        // The station clock runs first. A report due in the same second
        // checks the actual receiving office before any adoption takes place.
        for(int index=0;index<m.Mail.Count;index++)
            if(m.Mail[index].Next<=Seconds)ReadIceReport(m,index);
        ScheduleIce(m);
        if(NextIceEvent<=Seconds)throw new InvalidOperationException("探冰事件未越过当前秒。");
    }

    private void ScheduleIce(IceMission m)
    {
        long next=m.Due;
        foreach(var r in m.Reports)next=Math.Min(next,r.Next);
        NextIceEvent=next;
    }

    private void IceNote(IceMission m,string reason,OrbitalId? craft=null)
    {
        m.Reason=IceReason=reason;
        int prev=m.Log.Count;
        m.Log.Add(new(prev+1,prev,Seconds,m.Phase,craft??m.Mother,reason));
    }

    private void IceStage(IceMission m,IcePhase phase,long days,string reason,OrbitalId? craft=null)
    {
        m.Phase=phase;m.Since=Seconds;m.Due=days<=0?long.MaxValue:Seconds+days*DaySeconds;
        IceNote(m,reason,craft);
    }

    private bool IceAssigned(int person)=>Ice is {Finished:false,Returned:0} m&&person>0&&person==m.GuideId;
    private int IceStaff(int town)=>Ice is {} m&&m.Source.Town==town?
        (IceAssigned(m.GuideId)?1:0)+(m.Phase is IcePhase.Reserved or IcePhase.Loading?2:0):0;

    private void ProposeIce()
    {
        if(Geological||Outpost is not {Level:3} s||s.Supply==StationSupply.Stopped||
           !s.Part(StationPart.Antenna).Active||!s.Part(StationPart.Dock).Active||
           Seconds-Math.Min(s.LastFix,s.LastCertificate)>96*DaySeconds||
           ResolvePort(s.Source) is not {Active:true} city||city.CivId!=s.Owner)
        {
            IceReason="等待合港站恢复测距、通信、试验和转运";
            return;
        }
        string obstacle=StationObstacle(city,4,0);
        if(obstacle.Length>0){IceReason=obstacle+"，下个年界复议";return;}
        var order=new Manifest(new(s.Source,++_weatherBatch,OrbitalPart.Mothership),s.Source,s.Owner,1,_weatherBatch,Seconds);
        var m=Ice=new IceMission(this,order,s.Ally,Seconds);
        // These are physical, subsurface specimens. The region's agricultural
        // water factor is separate, and the council can only read a decoded copy.
        var near=Regions(3)[1];var far=Regions(3)[11];
        m.Sites=Array.AsReadOnly<IceSite>([
            new(0,near.Id,near.Name,8,15+StyleOf(Seed,near.Id,8,12),38+StyleOf(Seed,1,5,23),6),
            new(1,far.Id,far.Name,31,70+StyleOf(Seed,far.Id,8,18),46+StyleOf(Seed,11,5,22),9),
            new(2,0,"灰帆北脊",42,6+StyleOf(Seed,5,3,9),80+StyleOf(Seed,5,2,18),11)
        ]);
        SetIceGoal(m,IceKind.Landing);
        // This gate runs at the first second of the year, before the first
        // production interval. A real local specialist changes shift. The
        // annual allocator will replace the vacated seat once, not log the
        // same worker in the yard and on the spacecraft simultaneously.
        var guide=_living.Select(i=>Person(i)!).Where(p=>p.Home==city.Id&&p.Journey==0&&!p.Retired&&!p.Sick&&
            p.Age(ElapsedYears) is >=18 and <=45&&!StationAssigned(p.Id))
            .OrderByDescending(p=>p.Kind==7).ThenByDescending(p=>p.Generation).ThenBy(p=>p.Id).FirstOrDefault();
        if(guide!=null)
        {
            m.GuideId=guide.Id;
            if(guide.Kind>=0)
            {
                _assignments.Remove((Address(guide.Office,guide.Region)*9+guide.Kind,guide.Position));
                guide=Remember(guide with{Kind=-1,Position=-1});
                InvalidateIndustry();
            }
            Memo(guide,"IceGuide","年度交班，转入深空测绘与考察组，保留原家庭和工号",at:Seconds);
        }
        foreach(int civ in new[]{m.Owner,m.Ally})ChooseIceSite(m,civ,0);
        IceNote(m,"合港站交付测距与试验记录，两处冰原尚无本地报告。议会明日审议航线。");
    }

    private static void SetIceGoal(IceMission m,IceKind kind)
    {
        m.Kind=kind;
        m.Target=kind==IceKind.Sample?5:3;
        m.Site=m.Target==5?2:1;
        m.Deposit=m.Remaining=1000+m.Sites[m.Site].Ore*10;
    }

    private int IceValue(IceMission m,IceControl control)=>control switch
    {
        IceControl.Relay=>m.Relay?1:0, IceControl.Share=>m.Shared?1:0,
        IceControl.Power=>m.Powered?1:0, IceControl.Landing=>m.Landing,
        IceControl.Mission=>(int)m.Kind, IceControl.Fuel=>m.Fuel,
        IceControl.Window=>m.Window, IceControl.Risk=>m.Risk, IceControl.Life=>m.Life,
        IceControl.Rover=>m.RoverPolicy,_=>throw new ArgumentOutOfRangeException(nameof(control))
    };

    public bool CanSetIce(IceControl control,int value)
    {
        if(!HasIce||SystemNumber!=0||Ice is not {} m||!Enum.IsDefined(control)||value<0||value==IceValue(m,control))return false;
        return control switch
        {
            IceControl.Relay or IceControl.Power or IceControl.Share=>value<=1,
            IceControl.Landing=>value<=1&&m.Phase<IcePhase.Descent,
            IceControl.Rover=>value<=3&&m.Phase<IcePhase.Deploy,
            _=>m.Phase==IcePhase.Planned&&value<=(control switch
            {
                IceControl.Mission=>(int)IceKind.Crew,IceControl.Fuel=>12,IceControl.Window=>30,
                IceControl.Risk=>100,IceControl.Life=>240,_=>-1
            })
        };
    }

    public WorldEvent SetIce(IceControl control,int value)
    {
        RequireRootTimeline();
        if(!CanSetIce(control,value))throw new InvalidOperationException("此刻不能更改这项探冰指令。");
        var m=Ice!;
        int previous=IceValue(m,control);
        string text=control switch
        {
            IceControl.Relay=>value==1?"恢复中继，重试原编号缓存":"暂停中继，本地留存新报告",
            IceControl.Share=>value==1?"向合作方转发已解译的报告":"暂停共享，已发出的报告继续在途",
            IceControl.Power=>value==1?"接回探测电源":"切断探测电源，保留返航保障",
            IceControl.Landing=>value==1?"锁定首选陡坡走廊":"启用四足落点复核与备降",
            IceControl.Mission=>"优先评审"+IceName((IceKind)value),
            IceControl.Fuel=>$"推进剂限额 {value} 单位",
            IceControl.Window=>$"出发窗口推迟 {value} 天",
            IceControl.Risk=>$"航路风险 {value}%",
            IceControl.Life=>$"维生保障上限 {value} 天",
            _=>value switch {1=>"限电，优先折返",2=>"电池故障，余电耗尽后停驶",3=>"低电等待日照",_=>"正常巡视"}
        };
        Record(3,"IceControl",text,previous,value,_nextCommand++,(int)control);
        switch(control)
        {
            case IceControl.Relay:m.Relay=value==1;break;
            case IceControl.Share:m.Shared=value==1;break;
            case IceControl.Power:m.Powered=value==1;break;
            case IceControl.Landing:m.Landing=value;break;
            case IceControl.Mission:SetIceGoal(m,(IceKind)value);break;
            case IceControl.Fuel:m.Fuel=value;break;
            case IceControl.Window:
                m.Window=value;
                if(Seconds>=m.Start+DaySeconds)m.Due=Math.Max(Seconds+1,m.Start+(1+value)*DaySeconds);
                break;
            case IceControl.Risk:m.Risk=value;break;
            case IceControl.Life:m.Life=value;break;
            case IceControl.Rover:m.RoverPolicy=value;break;
        }
        IceNote(m,text);
        if(control==IceControl.Share&&m.Shared)
            foreach(var r in m.Mail.Where(r=>r.Receiver==m.Owner&&r.Valid(Seconds)).ToArray())ShareIce(m,r);
        if(control is IceControl.Power or IceControl.Relay&&value==1)
            for(int i=0;i<m.Mail.Count;i++)
            {
                var r=m.Mail[i];
                if(r is {Sent:0,Attempts:>0,Failure.Length:0}&&r.Next>Seconds+1)
                    m.Mail[i]=r with{Next=Seconds+1};
            }
        ScheduleIce(m);
        return _events[^1];
    }

    private static string IceName(IceKind kind)=>kind switch
    {
        IceKind.Flyby=>"飞越测候",IceKind.Orbit=>"环绕测绘",IceKind.Landing=>"远汐着陆",
        IceKind.Sample=>"灰帆采样返回",_=>"载人考察"
    };
}
