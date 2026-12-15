using Cosmos.Core;
using System.Security.Cryptography;
using System.Text;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static string Clock()
    {
        var world = new World(Seed);
        Equal(Day, World.DaySeconds, "一日秒数");
        Equal(Year, World.YearSeconds, "一年秒数");
        Equal(Seed, world.Seed, "种子");
        Equal(0L, world.Seconds, "初始时刻");
        Check(world.Paused, "开局应暂停");
        var before = world.Digest();
        world.Advance(10 * Year);
        Equal(before, world.Digest(), "暂停时不应快进");
        Equal(0, world.AnnualDigests.Count, "暂停时不应触发结算");
        Equal(1, world.Year, "开局年份");
        Equal(1, world.Day, "开局日");
        Equal(1, world.Events.Count, "开局自然事件");
        Near(.94, world.NaturalFactor, "开局自然系数");
        world.Step(Day);
        Equal(Day, world.Seconds, "暂停单步一天");
        Equal(2, world.Day, "单步后日历");
        Check(world.Paused, "单步不应解除暂停");
        world.Step(Year - Day - 1);
        Equal(365, world.Day, "跨年前一秒");
        Equal(0, world.AnnualDigests.Count, "提前结算");
        world.Step(1);
        Equal(2, world.Year, "跨年");
        Equal(1, world.Day, "跨年日");
        Equal(world.Digest(), world.AnnualDigests.Single(), "年度摘要时刻");
        Near(.94, world.NaturalFactor, "第二年自然系数");
        world.Paused = false;
        world.Advance(Year - 1);
        Near(.94, world.NaturalFactor, "第二年最后一秒");
        Equal(1, world.Events.Count, "恢复前事件数");
        world.Advance(1);
        Equal(3, world.Year, "第三年开始");
        Near(1, world.NaturalFactor, "第三年恢复");
        Near(9, world.Climate(2, 0).Temperature, "白湾恢复温标");
        Equal(2, world.Events.Count, "自然恢复事件数");
        Equal(2 * Year, world.Events[^1].Seconds, "自然恢复事件时刻");
        Equal(2, world.AnnualDigests.Count, "年度摘要总数");
        return $"暂停、单步、跨年到秒均已核对。光度系数在第 {world.Seconds:N0} 秒恢复至 {world.NaturalFactor:F2}。";
    }

    private static string Replay()
    {
        string[] Run(int yearsPerStep)
        {
            var world = new World(Seed) { Paused = yearsPerStep == 0 };
            if (yearsPerStep == 0)
            {
                for (var i = 0; i < 36500; i++)
                {
                    world.Step(Day);
                    _ = world.Position(i % 5);
                    _ = world.Climate(i % 3 + 1, i % 12);
                }
            }
            else
            {
                for (var i = 0; i < 100; i += yearsPerStep)
                    world.Advance(yearsPerStep * Year);
            }
            Equal(100 * Year, world.Seconds, "100 年终点");
            Equal(100, world.AnnualDigests.Count, "100 年记录数");
            var result = world.AnnualDigests.ToArray();
            Equal(100, result.Distinct().Count(), "各年摘要须包含时间");
            Equal(world.Digest(), result[^1], "终点摘要");
            return result;
        }

        var daily = Run(0);
        var yearly = Run(1);
        var decade = Run(10);
        for (var i = 0; i < 100; i++)
        {
            Equal(daily[i], yearly[i], $"第 {i + 1} 年日步与年步");
            Equal(daily[i], decade[i], $"第 {i + 1} 年日步与十年快进");
        }
        var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", daily))));
        var original = new World(Seed);
        var alternate = new World(Seed + 1);
        Check(original.Digest() != alternate.Digest(), "换种子后摘要应能区分两局");
        Check(Enumerable.Range(1, 3).Any(id => original.Regions(id).Zip(alternate.Regions(id))
            .Any(pair => pair.First.Water != pair.Second.Water || pair.First.Offset != pair.Second.Offset)),
            "变更种子后应有不同的地理参数");
        return $"按日单步并交替读取天体与区域、按年推进、每次快进 10 年，三种路径逐年一致。\n\n100 条摘要以 LF 连接后的 SHA-256 为 {fingerprint}。";
    }

    private static void CheckOrbit(World world, Body body, double x, double y, double epsilon = Tolerance)
    {
        var actual = world.Position(body.Id);
        Near(x, actual.X, $"{body.Name} X，时刻 {world.Seconds}", epsilon);
        Near(y, actual.Y, $"{body.Name} Y，时刻 {world.Seconds}", epsilon);
    }

    private static string Bodies()
    {
        var world = new World(Seed);
        string[] names = ["岁灯", "烬砂", "岬海", "远汐", "碎银"];
        int[] parents = [-1, 0, 0, 0, 2];
        double[] radii = [0, .62, 1, 1.55, .003];
        Equal(5, world.Bodies.Count, "天体数");
        for (var i = 0; i < names.Length; i++)
        {
            var body = world.Bodies.Single(b => b.Id == i);
            Equal(names[i], body.Name, $"天体 {i}");
            Equal(parents[i], body.ParentId, $"{body.Name} 母体");
            Near(radii[i], body.Radius, $"{body.Name} 半径");
            if (i is >= 1 and <= 3)
                Near(365 * Math.Pow(radii[i], 1.5), body.PeriodDays, $"{body.Name} 周期");
            if (i == 4)
                Check(body.PeriodDays > 0 && double.IsFinite(body.PeriodDays), "碎银需有独立公转周期");
        }
        Near(1, world.Luminosity, "岁灯起始光度");
        Near(0, world.Bodies.Single(b => b.Id == 2).Atmosphere, "岬海大气修正");
        return $"岁灯、烬砂、岬海、远汐和碎银各有独立编号。碎银绕岬海半径 {world.Bodies.Single(b => b.Id == 4).Radius:F3}。";
    }

    private static string Orbits()
    {
        var world = new World(Seed);
        var atStart = world.Bodies.ToDictionary(b => b.Id, b => world.Position(b.Id));
        foreach (var t in new[] { 1L, Year / 4, Year, 1_000 * Day, 100 * Year + Day + 13 })
        {
            world.Step(t - world.Seconds);
            foreach (var body in world.Bodies)
            {
                if (body.Id == 0)
                {
                    CheckOrbit(world, body, 0, 0);
                    continue;
                }
                // 从初始坐标做局部向量旋转，独立验证按目标时刻求值的轨道。
                var parent = world.Position(body.ParentId);
                var dx = atStart[body.Id].X - atStart[body.ParentId].X;
                var dy = atStart[body.Id].Y - atStart[body.ParentId].Y;
                var (sin, cos) = Math.SinCos(Math.Tau * t / (body.PeriodDays * Day));
                CheckOrbit(world, body, parent.X + dx * cos - dy * sin, parent.Y + dx * sin + dy * cos);
            }
        }
        return "在第 1 秒、四分之一年、1 年、1,000 日及百年后逐体复算二维坐标。卫星按局部周期绕实时母星运动。";
    }
}
