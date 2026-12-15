namespace Cosmos.Core;

public sealed partial class World
{
    private static readonly IcePoint[] IceWaypoints=
    [
        new(2.8,0), new(3,3.6), new(5,4.3), new(9,4.3), new(11,3.6), new(11,0)
    ];

    private void DeployIceRover(IceMission m)
    {
        m.DeployedAt=Seconds;
        m.StepIndex=0;
        m.To=IceWaypoints[0];
        int charge=m.RoverPolicy switch {1=>7,2=>3,3=>7,_=>14};
        m.Generated=m.Battery=charge;
        IceStage(m,IcePhase.Deploy,1,"轮组接地，巡视车驶出着陆器。",m.Rover);
    }

    private void DriveIceRover(IceMission m)
    {
        // m.StepIndex is the waypoint being approached. Retracing the same
        // surveyed segments needs exactly StepIndex units at a waypoint.
        bool sampling=m.Phase==IcePhase.Sampling;
        bool returning=m.Phase==IcePhase.Retrace;
        m.From=m.To;
        if(m.WaitingSun)
        {
            int sunlight=m.Powered?10:0;
            int charge=Math.Min(sunlight,14-m.Battery);
            m.Battery+=charge;m.Generated+=sunlight;m.Curtailed+=sunlight-charge;
            m.WaitingSun=false;
            m.Track.Add(new(Seconds,m.To,m.Battery,"日照充电"));
        }
        else
        {
            int used=sampling?2:1;
            if(used>m.Battery)throw new InvalidOperationException("巡视车透支电量。");
            m.Draw+=used;m.Battery-=used;
            m.Track.Add(new(Seconds,m.To,m.Battery,sampling?"取样":returning?"折返":"巡视"));
            if(!returning&&!sampling&&m.StepIndex==1)SurveyIcePoint(m,IceSource.Rover);
        }

        if(sampling)
        {
            if(m.Sampled!=0||m.OnRover!=0)throw new InvalidOperationException("重复扣取同一矿点。");
            m.OnRover=Math.Min(m.Remaining,m.Capacity-(m.Crew==null?0:2));
            m.Remaining-=m.OnRover;m.Sampled=Seconds;
            SurveyIcePoint(m,IceSource.Core);
            returning=true;
        }
        if(returning&&m.StepIndex==0)
        {
            IceStage(m,IcePhase.Unload,1,"巡视车抵达舱旁，向接收架交接样品。",m.Rover);
            return;
        }
        if(m.Battery==0)
        {
            if(m.Crew!=null)WaitIceReturn(m,"巡视车耗尽电力，母船按原窗口撤回人员。");
            else IceStage(m,IcePhase.Stranded,0,"巡视车电量耗尽，失去联络，保留最后位置。",m.Rover);
            return;
        }

        int needed=m.StepIndex+2;
        if(!returning&&m.RoverPolicy!=2&&m.Battery<needed)
        {
            if(m.RoverPolicy==3&&m.Powered)
            {
                m.WaitingSun=true;
                IceStage(m,IcePhase.Traverse,2,"余电不足以往返，停车等待日照。",m.Rover);
                return;
            }
            returning=true;
        }
        if(!returning&&m.StepIndex==IceWaypoints.Length-1)
        {
            IceStage(m,IcePhase.Sampling,2,"车轮锁定，取样臂伸向原矿点。",m.Rover);
            return;
        }

        string reason=returning?m.Sampled==0?"余电优先用于折返。":"携带岩芯沿原路返回。":"沿安全坡面驶向下一处标记。";
        if(!returning&&m.StepIndex==0&&!IceTerrain.Drivable(m.From,IceWaypoints[^1]))
            reason="前方坡度超限，转向山脊北侧绕行。";
        m.StepIndex+=returning?-1:1;
        m.To=IceWaypoints[m.StepIndex];
        if(!IceTerrain.Drivable(m.From,m.To))throw new InvalidOperationException("巡视路线越过陡坡。");
        IceStage(m,returning?IcePhase.Retrace:IcePhase.Traverse,1,reason,m.Rover);
    }
}
