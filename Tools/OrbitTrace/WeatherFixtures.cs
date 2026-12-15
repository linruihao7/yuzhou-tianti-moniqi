using Cosmos.Core;
using System.Reflection;

// Isolated copies only. The released game never references this test executable.
// Supply the example's clock and external queue occupancy, but let the installed
// client core compute acquisition, reception, decoding and the port's decision.
internal static class WeatherFixtures
{
    const BindingFlags PrivateInstance=BindingFlags.Instance|BindingFlags.NonPublic;
    static void Schedule(WeatherMission m,string field,long time) =>
        typeof(WeatherMission).GetProperty(field)!.SetValue(m,time);

    public static void Run(World source)
    {
        var mission=source.WeatherSatellite!;
        var order=mission.Order;
        var rival=Timeline.ReplayAt(source,order.Ordered-1);
        var stations=(RelayState[])typeof(World).GetField("_stations",PrivateInstance)!.GetValue(rival)!;
        stations[1]=rival.Station(2) with {Status="Building",OwnerId=order.BuilderCiv,RegionId=order.Source.Region};
        rival.RunTo(order.Ordered);
        var bid=rival.WeatherBids.Single(b=>b.Town==order.Source.Town);
        if(bid.Available||!bid.Reason.Contains("中继工程")||rival.WeatherSatellite!=null||
           rival.GoodsBook.Any(e=>e.Reason=="气象星专仓预留"))
            throw new InvalidDataException($"relay conflict: {rival.WeatherReason} / {bid}");
        Console.WriteLine($"RELAY_BUSY town={bid.Town} reserved=0 {bid.Reason}");

        var missed=Timeline.Copy(source);
        missed.RunTo(mission.IgnitionDue-1);
        if(!missed.SetRoadClosed(order.BuilderCiv,order.Source.Region,4,true))throw new InvalidDataException("block");
        missed.RunTo(mission.IgnitionDue+2*OrbitalMotion.Period);
        if(missed.WeatherSatellite is not {Missed:3,Cancelled:true,Returned:8,Launch:0})throw new InvalidDataException("windows");
        Console.WriteLine("THREE_MISSES "+missed.WeatherReason);

        int? risk=null;
        foreach(long arrival in new long[]{240,360})
        {
            var w=Timeline.Copy(source);
            var m=w.WeatherSatellite!;
            w.RunTo(order.Ordered+19*World.DaySeconds);
            long zero=m.NextAction-120;
            w.RunTo(zero+120);
            if(m.Observed!=zero+120||m.Sent!=0)throw new InvalidDataException("sampling");
            risk??=m.SeaState;
            Schedule(m,nameof(m.NextAction),zero+180);
            w.RunTo(zero+180);
            if(m.Sent!=zero+180||m.Received!=0)throw new InvalidDataException("transmission");
            Schedule(m,nameof(m.ArrivalDue),zero+arrival);
            Schedule(m,nameof(m.NextAction),m.ArrivalDue);
            w.RunTo(zero+240);
            if(m.Received!=0)Schedule(m,nameof(m.NextAction),m.Received+30);
            w.RunTo(zero+300);
            if(m.Decision!=0 || m.SeaState!=risk)throw new InvalidDataException("early decision");
            // The example uses a 300 s booking deadline instead of the ordinary 1.5 day wait.
            typeof(World).GetMethod("BookWeatherVoyage",PrivateInstance)!.Invoke(w,[m,w.ResolvePort(order.Source)]);
            bool onTime=arrival==240;
            if(m.Decision!=zero+300 || m.Sheltered!=onTime ||
               (onTime ? m.Received!=zero+240||m.Decoded!=zero+270||m.KnownAt!=m.Observed :
                         m.Received!=0||m.Decoded!=0||m.KnownAt!=0))
                throw new InvalidDataException("delayed news affected a prior decision");
            Console.WriteLine($"CONTROLLED sample={m.Observed-zero} send={m.Sent-zero} due={m.ArrivalDue-zero} receivedBy300={m.Received>0} knownBy300={m.KnownAt==m.Observed} decision={m.Decision-zero} risk={m.SeaState} held={m.HeldBoats}");
        }
    }
}
