using System.Diagnostics;
using System.Text;
using Cosmos.Core;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static string Light()
    {
        var world = new World(Seed);
        var before = world.Digest();
        var preview = world.PreviewLight(1.1);
        Check(preview.IsLight, "恒星预览类型");
        Near(1.0, preview.OldValue, "预览原光度");
        Near(1.1, preview.Value, "预览新光度");
        for (var planet = 1; planet <= 3; planet++)
        {
            var radius = world.Bodies.Single(b => b.Id == planet).Radius;
            var dFlux = .1 * .94 / (radius * radius);
            for (var region = 0; region < 12; region++)
            {
                var current = world.Climate(planet, region);
                var projected = world.Climate(planet, region, preview);
                Near(dFlux, projected.Flux - current.Flux, $"行星 {planet} 区 {region} 受光变化");
                Near(40 * dFlux, projected.Temperature - current.Temperature, $"行星 {planet} 区 {region} 温差");
            }
        }
        Equal(before, world.Digest(), "预览不可写入");
        Check(world.Confirm(preview), "确认调光");
        Near(1.1 * .94, world.EffectiveLuminosity, "基础与自然光度叠乘");
        for (var planet = 1; planet <= 3; planet++)
        {
            var radius = world.Bodies.Single(b => b.Id == planet).Radius;
            Near(1.1 * .94 / (radius * radius), world.Climate(planet, 0).Flux, "确认后的实际受光");
        }
        world.Step(2 * Year);
        Near(1.1, world.EffectiveLuminosity, "自然恢复须保留玩家调光");

        var cold = new World(Seed);
        Check(cold.Climate(2, 0).Cold, "T=6.6 应处于寒潮");
        foreach (var (temp, expectedCold) in new[] { (7.5, true), (8.5, false), (7.5, false), (6.5, true) })
        {
            var light = (1 + (temp - 9) / 40) / .94;
            var change = cold.PreviewLight(light);
            var projected = cold.Climate(2, 0, change);
            Near(temp, projected.Temperature, "寒潮预览温标");
            Equal(expectedCold, projected.Cold, "寒潮预览滞回");
            Check(cold.Confirm(change), "提交滞回验证调光");
            Equal(expectedCold, cold.Climate(2, 0).Cold, "寒潮滞回");
        }
        return "将基础光度由 1.00 调至 1.10，三颗行星的 36 区均按光度与半径平方反比更新。复核寒潮进入、解除及中间温标的滞回。";
    }

    private static string Regions()
    {
        var world = new World(Seed);
        var initial = world.Digest();
        for (var p = 1; p <= 3; p++)
        {
            var regions = world.Regions(p);
            Equal(12, regions.Count, $"行星 {p} 区域总数");
            for (var i = 0; i < 12; i++)
            {
                var region = regions.Single(r => r.Id == i);
                Check(!string.IsNullOrWhiteSpace(region.Name), $"行星 {p} 区域 {i} 名称");
                Check(double.IsFinite(region.Water) && region.Water >= 0, "水分系数");
                Check(double.IsFinite(region.Offset) && region.Capacity >= 0, "地区修正和产能");
                var row = i / 4;
                var expected = new List<int> { row * 4 + (i + 3) % 4, row * 4 + (i + 1) % 4 };
                if (row > 0) expected.Add(i - 4);
                if (row < 2) expected.Add(i + 4);
                Check(expected.Order().SequenceEqual(region.Neighbors.Order()), $"行星 {p} 区 {i} 邻接错误");
                var climate = world.Climate(p, i);
                Equal(climate.Temperature is >= 5 and <= 30 && region.Water >= .4, climate.Habitable, "宜居标记");
            }
        }
        foreach (var id in new[] { 0, 1 })
        {
            var region = world.Regions(2).Single(r => r.Id == id);
            Near(-6, region.Offset, "固定农地地区修正");
            Near(1, region.Water, "固定农地水分系数");
            Equal(120, region.Capacity, "固定农地产能");
        }
        Equal(initial, world.Digest(), "只读地表查询");
        return "每颗行星 3 带 × 4 区。逐一区分东西环接、南北边界与中间纬带，核对宜居条件和两处固定农地。";
    }

    private static string Harvest()
    {
        var table = new StringBuilder();
        table.AppendLine("| 试验 | 受光 | 温标 | 收成 | 援粮 | 动用储备 | 余粮 | 缺口 |")
             .AppendLine("|---|---:|---:|---:|---:|---:|---:|---:|");
        void Scenario(string name, int region, bool dim, double radius, int aid, int harvest, int used, int left, int gap)
        {
            var world = new World(Seed);
            if (!dim) world.Step(2 * Year);
            if (radius != 1)
                Check(world.Confirm(world.PreviewOrbit(2, radius)), "算例调轨");
            var climate = world.Climate(2, region);
            var farm = world.Farm(region, aid: aid);
            var flux = (dim ? .94 : 1) / (radius * radius);
            Near(flux, climate.Flux, $"{name} 受光");
            Near(9 + 40 * (flux - 1), climate.Temperature, $"{name} 温标");
            Equal(harvest, climate.Harvest, $"{name} 环境收成");
            Equal(1000, farm.Population, $"{name} 人口");
            Equal(100, farm.Demand, $"{name} 年需求");
            Equal(region == 0 ? 24 : 150, farm.Initial, $"{name} 年初储备");
            Equal(harvest, farm.Harvest, $"{name} 收成");
            Equal(aid, farm.Aid, $"{name} 援粮");
            Equal(used, farm.Used, $"{name} 开仓");
            Equal(left, farm.Remaining, $"{name} 余粮");
            Equal(gap, farm.Shortage, $"{name} 缺口");
            Equal(farm.Initial + farm.Harvest + farm.Aid, farm.Remaining + farm.Demand - farm.Shortage, $"{name} 收支平衡");
            table.AppendLine($"| {name} | {climate.Flux:F3} | {climate.Temperature:F2} | {farm.Harvest} | {farm.Aid} | {farm.Used} | {farm.Remaining} | {farm.Shortage} |");
        }
        Scenario("正常年", 0, false, 1, 0, 120, 0, 44, 0);
        Scenario("A　自然变暗", 0, true, 1, 0, 96, 4, 20, 0);
        Scenario("B　调远", 0, true, 1.08, 0, 42, 24, 0, 34);
        Scenario("C　调远并援粮", 0, true, 1.08, 60, 42, 0, 26, 0);
        Scenario("B　石脊对照", 1, true, 1.08, 0, 42, 58, 92, 0);
        return table.AppendLine().Append("年初人口固定为 1,000。正常年取自然恢复后，援粮仅用于模拟算例。").ToString();
    }

    private static string Benchmark()
    {
        var world = new World(Seed);
        var peakError = 0.0;
        var minTemp = double.PositiveInfinity;
        var maxTemp = double.NegativeInfinity;
        int samples = 0;
        var timer = Stopwatch.StartNew();
        for (var day = 1; day <= 10000; day++)
        {
            world.Step(Day);
            Equal(day * Day, world.Seconds, "逐日时钟");
            var light = day < 730 ? .94 : 1.0;
            Near(light, world.EffectiveLuminosity, "逐日光度");
            foreach (var body in world.Bodies)
            {
                if (body.Id == 0) continue;
                var (x, y) = world.Position(body.Id);
                var (px, py) = world.Position(body.ParentId);
                var radius = Math.Sqrt((x - px) * (x - px) + (y - py) * (y - py));
                var expectedRadius = body.Id switch { 1 => .62, 2 => 1, 3 => 1.55, 4 => .003, _ => double.NaN };
                var error = Math.Abs(radius - expectedRadius);
                if (!(error <= Tolerance)) throw new InvalidOperationException($"第 {day} 日 {body.Name} 半径偏差 {error:R}");
                peakError = Math.Max(peakError, error);
                if (body.Id == 4) continue;
                var flux = light / (expectedRadius * expectedRadius);
                foreach (var r in world.Regions(body.Id))
                {
                    var climate = world.Climate(body.Id, r.Id);
                    var t = 15 + 40 * (flux - 1) + body.Atmosphere + r.Offset;
                    var comfort = Math.Max(0, 1 - Math.Abs(t - Math.Clamp(t, 9, 24)) / 12);
                    var harvest = (int)Math.Round(r.Capacity * comfort * r.Water, MidpointRounding.AwayFromZero);
                    if (!(Math.Abs(flux - climate.Flux) <= Tolerance
                          && Math.Abs(t - climate.Temperature) <= Tolerance
                          && Math.Abs(comfort - climate.Comfort) <= Tolerance
                          && harvest == climate.Harvest))
                        throw new InvalidOperationException($"第 {day} 日 {body.Name} {r.Name} 受光、温标、适温系数或收成偏离公式");
                    minTemp = Math.Min(minTemp, climate.Temperature);
                    maxTemp = Math.Max(maxTemp, climate.Temperature);
                    samples++;
                }
            }
        }
        timer.Stop();
        Equal(360000, samples, "逐日环境采样数");
        Equal(27, world.AnnualDigests.Count, "万日内年度结算次数");
        return $"采样 {samples:N0} 个区域日，复核 40,000 次母子距离。最大半径绝对误差 {peakError:E3}，温标范围 {minTemp:F2} 至 {maxTemp:F2}。含断言用时 {timer.Elapsed.TotalMilliseconds:F1} ms。\n\n终点摘要 {world.Digest()}。";
    }
}
