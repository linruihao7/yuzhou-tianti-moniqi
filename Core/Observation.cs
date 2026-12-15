namespace Cosmos.Core;

/// <summary>The two histories always run the game itself. The initial change
/// travels through the public command log, just like a player intervention.</summary>
public sealed record Observation(StoryMap Map,int Chapter,string Name,string Subject,string First,string Second,
    string Intro,string Question,string Hint,CivSettings Settings,int Seed,int[] Checkpoints)
{
    public static IReadOnlyList<Observation> Library { get; } = Array.AsReadOnly<Observation>([
        new(StoryMap.River,3,"四方河谷","河谷来信","开放借道","白湾封路",
            "白湾粮仓有余，三座上游聚落同时告急。","一条路能改变谁的冬天？",
            "看第一年的分粮，再跟随白鹭滩的去向。",CivSettings.River,20261212,[1,2,17,18,19,24,25,26,50,100]),
        new(StoryMap.Household,4,"林场一家人","一封家书","关注家人","自由发展",
            "白湾的老林场越来越冷。一家人该留下吗？","那位伐木工的后人住在哪里？",
            "跟着工号去看换岗、迁居和孩子长大。",CivSettings.Household,20261212,[1,2,3,6,15,16,18,24,40,41,57,65,100]),
        new(StoryMap.Junction,5,"山路上的工具","一批矿石","矿镇直达","矿道封闭",
            "石脊向白湾供矿。封矿后，南谷的商队能否及时赶到？","港里有船，为什么修不好？",
            "点货车跟随矿石，看看转运、运价和工坊的变化。",CivSettings.Junction,20261212,[1,2,3,4,5,6,9,12,18,25,50,100]),
        new(StoryMap.Floodplain,6,"白湾涨水","一场秋汛","旧街临河","提前筑堤",
            "水从东面的河道漫进白湾。老街上的人往哪里走？","洪水退去，大家还能回来吗？",
            "跟着撤离队上高地，点救援车查口粮，再看旧街。",CivSettings.Floodplain,20261212,[1,2,3,4,5,6,10,25,50,100]),
        new(StoryMap.Forest,6,"风中的火线","林间自救","保留密林","开隔离带",
            "白湾的山林迎来旱季。石脊的车队能及时送来粮食吗？","一条林间空地能护住多少人？",
            "看火线如何随地形和雨水变化，跟随救援班组。",CivSettings.Forest,20261212,[1,2,3,4,5,6,10,25,50,100]),
        new(StoryMap.Passage,7,"第一艘移民船","从白湾到云崖","定期补给","停止补给",
            "白湾有了发射场。首批移民要在远汐的冰缘过冬。","离开母城的 160 人，后来住在哪儿？",
            "点飞船跟随升空，再点新城灯光回到营地。",CivSettings.Passage,20261212,[1,2,3,4,5,6,8,10,15,20,50,100]),
        new(StoryMap.Crossing,7,"一封靠岸许可","两颗恒星","接收回信","关闭接收",
            "岁灯已向流萤发出请求。答复飞来之前，船队只能等。","为什么有了答复，白湾却还没出发？",
            "点亮起的信号看光程，再跟船去栖湖。",CivSettings.Crossing,20261212,[1,2,3,4,6,8,9,10,12,16,25,50,100]),
        new(StoryMap.Constellation,7,"三颗恒星","六文明实验","两条航线","关闭接收",
            "岁灯、流萤、长炬。六个文明各自生活，消息在星间赶路。","两座新港，谁先等到来客？",
            "切换目的地，比较两封回信和两艘船。",CivSettings.Constellation,20261212,[1,2,3,4,6,8,9,10,12,14,16,25,50,100]),
    ]);

    public World Create(bool alternative)
    {
        var world=new World(Seed,Settings);
        if(alternative && !Apply(world))throw new InvalidOperationException("观察场景的初始条件不成立。");
        world.Paused=true;
        return world;
    }
    public bool Apply(World world) => world.Scene==Map && Map switch
    {
        StoryMap.Passage=>world.PreviewPort(PortControl.Freight,false) is {} hold && world.Confirm(hold),
        StoryMap.Crossing or StoryMap.Constellation=>world.PreviewPort(PortControl.Receiver,false) is {} off && world.Confirm(off),
        StoryMap.Floodplain or StoryMap.Forest=>world.PreviewGuard(1,Map==StoryMap.Floodplain?Danger.Flood:Danger.Fire) is {} guard && world.Confirm(guard),
        StoryMap.River=>world.SetRoadClosed(0,0,4,true),
        StoryMap.Junction=>world.SetRoadClosed(0,1,2,true),
        StoryMap.Household=>world.HasFamilies, // a viewing choice, no command or change to history
        _=>false
    };
    public long NextStop(World world)
    {
        if(Chapter==7)
        {
            // Supply reviews and onboard meals are accounting boundaries, not camera
            // stops. Keep jumps anchored to an actual change in the observable journey.
            long next=long.MaxValue;
            foreach(var f in world.Fleet)if(f.Active && f.Due>world.Seconds)next=Math.Min(next,f.Due);
            foreach(var letter in world.Transmissions)if(letter.InTransit)next=Math.Min(next,letter.Due);
            const long day=World.DaySeconds;
            if(Map==StoryMap.Passage && world.Seconds<4*World.YearSeconds)
            {
                foreach(long d in new[]{12,32,52,142,331,365,485,575,1095,1460})
                    if(d*day>world.Seconds){next=Math.Min(next,d*day);break;}
            }
            else
            {
                foreach(int y in Checkpoints)
                    if(y*World.YearSeconds>world.Seconds){next=Math.Min(next,y*World.YearSeconds);break;}
                if(world.IsDistant && world.Seconds==0)next=Math.Min(next,180*day);
                if(Map==StoryMap.Passage && world.Seconds>=4*World.YearSeconds)
                    next=Checkpoints.Where(v=>v*World.YearSeconds>world.Seconds)
                        .Select(v=>v*World.YearSeconds).DefaultIfEmpty(long.MaxValue).First();
            }
            foreach(var ship in world.Fleet)
            {
                if(Map==StoryMap.Passage && world.Seconds>=4*World.YearSeconds)break;
                if(ship.Stage is not (FlightStage.Ascent or FlightStage.Orbit or FlightStage.Descent) &&
                    !(ship.Stage==FlightStage.Unloading && ship.Kind!=FlightKind.Founding))continue;
                long midway=ship.Since+(ship.Due-ship.Since)/2;
                if(midway>world.Seconds)next=Math.Min(next,midway);
            }
            if(next>world.Seconds && next<long.MaxValue)return next;
        }
        if(Map is StoryMap.Forest or StoryMap.Floodplain)
        {
            int[] dates=Map==StoryMap.Floodplain?
                [36,264,288,294,300,312,324,348,365,389,411,449,461,730,1006,1042,1095,1131,1460]:
                [36,120,156,162,168,180,192,216,252,276,300,312,365,730,898,970,1095,1460];
            foreach(int d in dates)if(d*World.DaySeconds>world.Seconds)return d*World.DaySeconds;
        }
        if(Map==StoryMap.Junction)
            foreach(int day in new[]{10,16,43,68,104,159,247,310,365,384,478,497})
                if(day*World.DaySeconds>world.Seconds)return day*World.DaySeconds;
        foreach(int year in Checkpoints)
            if(year*World.YearSeconds>world.Seconds)return year*World.YearSeconds;
        return (world.Seconds/World.YearSeconds+1)*World.YearSeconds;
    }
}
