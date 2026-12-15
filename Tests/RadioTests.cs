using Cosmos.Core;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static World FarTide(bool cautious = false) =>
        new(Seed, CivSettings.FarTide with { Cautious = cautious });

    private static string InterstellarOpening()
    {
        var world = FarTide();
        Check(world.Paused && world.Seconds == 0 && world.Settings.Interstellar && !world.Geological,
            "预设应停在社会开局秒");
        Equal(2, world.Civilizations.Count(c => c.Alive), "活跃文明");
        Equal(2, world.Settlements.Count, "初始聚落");
        foreach (var (civ, planet, region) in new[] { (0, 2, 0), (1, 3, 4) })
        {
            Equal(planet, world.HomePlanet(civ), "两颗不同母星");
            Equal(planet, Village(world, civ, region).PlanetId, "聚落归属");
            Check(world.Climate(planet, region).Habitable, "工业城应在宜居带");
            Check(world.Development(civ) is { Stage: "工业", Workshop: true, Observatory: true,
                Communication: true, OrbitalEngineering: true }, "工业和轨道前置");
            var station = world.Station(planet);
            Check(station.Active && station.OwnerId == civ && !station.Joint && world.CanTransmit(civ),
                "两座站分别为各自文明所有");
        }
        var winter = new World(Seed);
        Check(world.Bodies[3].Atmosphere > winter.Bodies[3].Atmosphere, "远汐温室增强");
        Check(!world.Relations.Contacted && !world.RadioRelations.Contacted, "送达前尚未接触");
        Check(winter.Messages.Count == 0 && Partnership().Messages.Count == 0 && Primordial().Messages.Count == 0,
            "只有跨行星开局自带异星通信");
        Throws<ArgumentException>(() => new World(Seed, CivSettings.Partnership with { Interstellar = true }),
            "同星与双星预设互斥");
        Throws<ArgumentException>(() => new World(Seed, CivSettings.FarTide with { Primordial = true }),
            "地质开局不能自带两座工业城");
        Rejected(() => new World(Seed, CivSettings.FarTide with { FirstTransmissionSeconds = -1 }), "首次发射不得早于开局");
        SameState(world, FarTide(), "重开跨星预设");
        world.Step(10 * Year);
        Check(world.DiplomacyHistory.Count == 0 && world.Civilizations.All(c => c.Alive),
            "两地持续定居，不能跨星转移本地口粮");
        var early = Primordial(20261302);
        Submit(early, early.PreviewOrbit(1, .92));
        Submit(early, early.PreviewOrbit(3, 1.08));
        Submit(early, early.PreviewLight(.85));
        foreach (int planet in new[] { 1, 2, 3 }) Submit(early, early.PreviewSeed(planet, 4));
        early.Step(4 * Million);
        while (early.Messages.Count == 0 && early.Reports.Count < 60)
        {
            Check(!early.CanTransmit(0) || !early.CanTransmit(1), "两地建站前不得提前发信");
            early.FinishYear();
        }
        var natural = early.Messages.Single();
        Check(natural is { FromPlanetId: 1, ToPlanetId: 2 } && early.CanTransmit(0) && early.CanTransmit(1),
            "原初模式的两个独立文明在建成中继站后也能自动通信");
        VerifyRoute(early, natural);
        var naturalSend = Timeline.Steps(early).Single(e => e.Kind == "Send");
        Check(naturalSend.IsAnnual && naturalSend.Year == early.Reports.Count && naturalSend.Seconds == early.Seconds,
            "原初文明的首次发射属于建站当年年结");
        SameState(early, Timeline.ReplayAt(early, naturalSend), "原初发射时刻按轨道与地质纪年还原");
        early.RunTo(natural.ArrivalSeconds);
        Check(early.RadioRelations.Contacted && early.SkyHistory.Count == 0 && early.Memories.Count == 0,
            "原初模式无需玩家发光");
        return $"白湾在岬海，星河口在增强温室的远汐。两地均有工坊、观测台、独立在轨站和通信资格。相同种子重开后初态一致，十年未发生跨星调粮。另用原初种子 20261302 调轨、调光并播种，两地自主建站后在社会第 {early.Reports.Count} 年末发出了第一封信。";
    }

    private static void VerifyRoute(World world, RadioMessage message)
    {
        Equal(world.Seconds, message.SentSeconds, "应在发射当秒验证");
        var from = world.Position(message.FromPlanetId);
        var to = world.Position(message.ToPlanetId);
        Near(from.X, message.FromX, "发射星 X");
        Near(from.Y, message.FromY, "发射星 Y");
        Near(to.X, message.ToX, "接收星 X");
        Near(to.Y, message.ToY, "接收星 Y");
        double distance = Math.Sqrt(Math.Pow(from.X - to.X, 2) + Math.Pow(from.Y - to.Y, 2));
        Near(distance, message.Distance, "坐标直线距离");
        // 同侧和对侧的理论距离恰为整秒。单独用精确秒数断言这两个边界。
        long expected = Math.Abs(distance - .55) < 1e-13 ? 275 : Math.Abs(distance - 2.55) < 1e-13
            ? 1275 : (long)Math.Ceiling(500 * distance);
        Equal(world.Seconds + expected, message.ArrivalSeconds, "固定光程向上取整");
        Equal(message.ArrivalSeconds, world.NextMessageSeconds, "队列只看未处理消息");
        Check(message.Id > 0 && message.FromName == world.Civilizations[message.FromCivId].Name &&
              message.ToName == world.Civilizations[message.ToCivId].Name &&
              message.FromPlanetId == world.HomePlanet(message.FromCivId) &&
              message.ToPlanetId == world.HomePlanet(message.ToCivId), "发射时冻结收发双方");
    }

    private static string MessageQueue()
    {
        var world = FarTide();
        var sent = world.Messages.Single();
        Check(sent is { FromPlanetId: 2, FromRegionId: 0, FromCivId: 0, ToPlanetId: 3, ToRegionId: 4, ToCivId: 1,
            SentSeconds: 0, ArrivalSeconds: 275, Pattern: 0, ReplyToId: null, Status: "InFlight" }, "首封原始信号");
        VerifyRoute(world, sent);
        var first = world.RadioHistory.Single();
        Check(sent.Source == "Interstellar" && first.Source == sent.Source, "文明发信保留跨星来源标记");
        Check(first.Kind == "Send" && first.MessageId == sent.Id && first.Seconds == 0 &&
            first.PlanetId == 2 && first.CivId == 0 && first.PreviousId is null, "首笔发出记录关联");
        string frozen = world.Digest();
        world.Advance(Year);
        Equal(frozen, world.Digest(), "暂停不消耗消息");
        world.Step(274);
        Equal(sent, world.Messages.Single(), "送达前一秒仍在途");
        Check(!world.RadioRelations.Contacted && world.RadioHistory.Count == 1, "不可提前交付");
        world.Step(1);
        Equal(sent with { Status = "Delivered" }, world.Messages.Single(), "只提交一次，不重写原始数据");
        var delivery = world.RadioHistory.Last();
        Check(delivery.Kind == "Deliver" && delivery.MessageId == sent.Id && delivery.Seconds == 275 &&
            delivery.CivId == 1 && delivery.PlanetId == 3 && delivery.PreviousId == first.Id, "送达时刻和上一条证据");
        Equal(long.MaxValue, world.NextMessageSeconds, "在途队列已空");
        world.Step(0);
        world.RunTo(Year - 1);
        Check(world.RadioHistory.Count == 2 && world.Messages.Count == 1 && world.Reports.Count == 0,
            "议会决定不能提前，已送达的信不能再投递");
        world.Step(1);
        var reply = world.Messages[1];
        Check(reply is { FromCivId: 1, ToCivId: 0, FromPlanetId: 3, ToPlanetId: 2, Status: "InFlight" } &&
            reply.SentSeconds == Year && reply.ReplyToId == sent.Id && reply.Id > sent.Id, "回信独立编号并关联原信");
        VerifyRoute(world, reply);
        world.RunTo(reply.ArrivalSeconds - 1);
        Equal(reply, world.Messages[1], "回传送达前一秒");
        world.Step(1);
        Equal(reply with { Status = "Delivered" }, world.Messages[1], "回传准确送达");
        Equal(long.MaxValue, world.NextMessageSeconds, "回信送达后无残留队列");
        var kinds = new[] { "Send", "Deliver", "Reply", "Return", "Receive" };
        Check(world.RadioHistory.Select(e => e.Kind).SequenceEqual(kinds), "年度决定与回传区分");
        for (int i = 1; i < world.RadioHistory.Count; i++)
        {
            var last = world.RadioHistory[i - 1];
            var current = world.RadioHistory[i];
            Check(current.Id > last.Id && current.PreviousId == last.Id && current.Seconds >= last.Seconds,
                "每条接触历史可逆向找到上一步");
            Equal(i < 3 ? sent.Id : reply.Id, current.MessageId, "信件与接触事件交叉引用");
        }
        return $"第 0 秒发出，275 秒送达，第 {Year} 秒年度决定并回传，第 {reply.ArrivalSeconds} 秒收到回信。逐笔核对坐标、来源、目标与上一条证据，暂停及交付前一秒未误触发。";
    }

    private static string LightTravel()
    {
        foreach (var (opposite, distance, delay) in new[] { (false, .55, 275L), (true, 2.55, 1275L) })
        {
            var world = new World(Seed, CivSettings.FarTide with { Opposite = opposite });
            var a = world.Position(2);
            var b = world.Position(3);
            Near(0, a.X * b.Y - a.Y * b.X, "两颗行星共线");
            Near(opposite ? -1.55 : 1.55, a.X * b.X + a.Y * b.Y, "两颗行星相对方向");
            var sent = world.Messages.Single();
            VerifyRoute(world, sent);
            Near(distance, sent.Distance, "发射距离");
            Equal(delay, World.TravelSeconds(distance), "共线传播秒数");
            Equal(delay, sent.ArrivalSeconds, "真实队列中的共线时延");
            world.Step(delay - 1);
            Check(world.Messages.Single().Status == "InFlight", "共线到达前仍在途");
            world.Step(1);
            Equal(delay, world.RadioHistory.Single(e => e.Kind == "Deliver").Seconds, "当天精确送达");
        }
        Equal(1L, World.TravelSeconds(.0001), "不足一秒仍有延迟");
        Equal(276L, World.TravelSeconds(.550001), "不可截断非整秒");
        Equal(275L, World.TravelSeconds(.549999), "非整秒按上界交付");
        foreach (double input in new[] { -.1, double.NaN, double.PositiveInfinity })
            Rejected(() => World.TravelSeconds(input), "非法光程");
        return "分别在真实预设中核对共线坐标和交付秒。同侧 0.55 延迟 275 秒，对侧 2.55 延迟 1,275 秒。距离 0.550001 时向上取至 276 秒。";
    }

    private static string FrozenRoute()
    {
        var world = FarTide();
        var sent = world.Messages.Single();
        world.Step(99);
        Submit(world, world.PreviewOrbit(3, 1.5));
        Equal(sent, world.Messages.Single(), "改轨不能重新估算在途时间");
        world.RunTo(275);
        Equal(275L, world.RadioHistory.Single(e => e.Kind == "Deliver").Seconds, "调轨后按原定时刻交付");
        world.RunTo(Year);
        var reply = world.Messages.Last();
        VerifyRoute(world, reply);
        var baseline = FarTide();
        baseline.RunTo(Year);
        Check(reply.ReplyToId == sent.Id && reply.ArrivalSeconds != baseline.Messages.Last().ArrivalSeconds &&
            reply.Distance != sent.Distance, "回传必须按新的发射坐标计算");
        Submit(world, world.PreviewOrbit(2, 1.08));
        world.RunTo(reply.ArrivalSeconds);
        Equal(reply with { Status = "Delivered" }, world.Messages.Last(), "回程估值同样不得变动");
        SameState(world, Timeline.Copy(world), "往返均在途中调轨");
        return $"首封飞行中将远汐半径调至 1.50，仍在第 275 秒送达。年末按新坐标估得回程 {reply.Distance:F6}，延迟 {reply.ArrivalSeconds - Year} 秒。期间将岬海调至 1.08，仍按该估值送达。";
    }
}
