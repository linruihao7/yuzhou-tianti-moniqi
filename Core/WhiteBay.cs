namespace Cosmos.Core;

/// <summary>白湾预设。地理随机流独立于时间推进、文明和客户端显示。</summary>
internal static class WhiteBay
{
    private static readonly string[][] Names =
    [
        ["风蚀台", "熔湾", "烟岭", "赤冠", "回音盆地", "昼岩", "橘盐滩", "薄暮口", "铜脉", "灰脊", "黑砂海", "流火原"],
        ["白湾", "石脊", "雾岬", "霜原", "南谷", "麦野", "青川", "月沼", "松岚", "灯屿", "白鹭滩", "暮林"],
        ["云崖", "极辉", "冰墙", "长夜屿", "星河口", "浮海", "蓝湖", "寂风湾", "镜洋", "雪脊", "寒峡", "冰穹"]
    ];

    public static double Period(double radius) => 365 * Math.Pow(radius, 1.5);

    public static Body[] Bodies(ref SeedStream random) =>
    [
        new(0, "岁灯", -1, 0, 0, 0, 0, 0),
        new(1, "烬砂", 0, .62, Period(.62), 2.5, 0, random.Next(2, 6)),
        new(2, "岬海", 0, 1, Period(1), -.7, 0, 0),
        new(3, "远汐", 0, 1.55, Period(1.55), 4.1, 0, random.Next(6, 10)),
        new(4, "碎银", 2, .003, 27.3, .65, 0, 0)
    ];

    public static IReadOnlyList<Region> Regions(int planetId, ref SeedStream random)
    {
        var rows = new Region[12];
        for (int id = 0; id < rows.Length; id++)
        {
            int latitude = id / 4, longitude = id % 4;
            var neighbors = new List<int>(4)
            {
                latitude * 4 + (longitude + 3) % 4,
                latitude * 4 + (longitude + 1) % 4
            };
            if (latitude > 0) neighbors.Add(id - 4);
            if (latitude < 2) neighbors.Add(id + 4);
            neighbors.Sort();

            double offset = (latitude == 1 ? 4 : -5) + random.Next(-3, 3);
            double water = planetId switch
            {
                1 => random.Next(5, 28) / 100.0,
                2 => random.Next(50, 100) / 100.0,
                _ => random.Next(25, 90) / 100.0
            };
            int capacity = random.Next(70, 130);
            // 白湾与石脊的环境固定一致，便于对照库存差异。
            if (planetId == 2 && id < 2) (offset, water, capacity) = (-6, 1, 120);
            if (planetId == 2 && id == 4) (offset, water, capacity) = (4, .92, 115);
            rows[id] = new Region(id, Names[planetId - 1][id], offset, water, capacity,
                neighbors.AsReadOnly());
        }
        return Array.AsReadOnly(rows);
    }
}

/// <summary>固定 SplitMix64 算法，确保地理参数不依赖运行时内置随机数实现。</summary>
internal struct SeedStream(ulong seed)
{
    public ulong State { get; private set; } = seed;

    public int Next(int min, int maxInclusive)
    {
        unchecked
        {
            var z = State += 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            z ^= z >> 31;
            return min + (int)(z % (ulong)(maxInclusive - min + 1));
        }
    }
}
