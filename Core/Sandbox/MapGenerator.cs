namespace Cosmos.Core.Sandbox;

public sealed partial class SandboxWorld
{
    public void Generate(int seed, MapTemplate template = MapTemplate.Continents, bool spawnStarterTribes = true)
    {
        if (!Enum.IsDefined(template)) throw new ArgumentOutOfRangeException(nameof(template));
        Seed = seed;
        Template = template;
        state = unchecked((ulong)(long)seed);
        nextId = tick = 0;
        remainder = ElapsedSeconds = 0;
        units.Clear();
        settlements.Clear();
        buildings.Clear();
        occupied.Clear();
        meteors.Clear();
        clouds.Clear();
        volcanoes.Clear();
        events.Clear();
        ResetPhase2();
        Array.Fill(lastStroke, double.NegativeInfinity);
        var noise = new float[64, 64];
        for (int j = 0; j < 64; j++)
        for (int i = 0; i < 64; i++) noise[i, j] = Next(2001) * .001f - 1;

        float Noise(float x, float y)
        {
            int i = (int)x, j = (int)y;
            float a = Smooth(x - i), b = Smooth(y - j);
            return (noise[i, j] * (1 - a) + noise[i + 1, j] * a) * (1 - b)
                 + (noise[i, j + 1] * (1 - a) + noise[i + 1, j + 1] * a) * b;
        }
        static float Smooth(float t) => t * t * (3 - 2 * t);
        for (int y = 0; y < Height; y++)
        for (int x = 0; x < Width; x++)
        {
            float u = (x + .5f) / Width, v = (y + .5f) / Height;
            float dx = 2 * u - 1, dy = 2 * v - 1;
            float r = MathF.Sqrt(D2(dx, dy));
            float fine = Noise(33 * u, 25 * v) * 19;
            float relief = Noise(11 * u, 8 * v) * 46 + fine;
            float h = template switch
            {
                MapTemplate.Continents => 146 - 74 * r * r + Noise(u * 5, v * 4) * 86 + relief,
                MapTemplate.Archipelago => 69 + Noise(u * 15, v * 11) * 101 + fine - 42 * Math.Max(0, r - .85f),
                MapTemplate.Pangaea => 228 - 180 * r + relief * .7f,
                MapTemplate.RingWorld => 174 - 373 * Math.Abs(r - .62f) + relief * .55f,
                _ => 37 + relief * .5f
            };
            var tile = new Tile
            {
                Height = Byte((int)h),
                Moisture = Byte((int)(130 + 124 * Noise(12 + 8 * u, 12 + 6 * v)) + Next(33) - 16),
                Temperature = (sbyte)Math.Clamp((int)(37 - 50 * Math.Abs(dy) - Math.Max(0, h - 150) * .32f), -50, 50),
                Variant = (byte)Next(256)
            };
            tile.Terrain = Biome(tile);
            if (tile.Terrain == TerrainKind.Forest) tile.TreeDensity = (byte)(100 + Next(156));
            if (tile.Temperature < 0) tile.Freeze = 120;
            if (!tile.IsWater && Next(20) == 0) tile.Ore = (OreKind)(1 + Next(4));
            tiles[Index(x, y)] = tile;
        }
        MarkAllChunksDirty();
        if (!spawnStarterTribes || template == MapTemplate.BlankOcean) return;
        foreach (int anchor in new[] { Width / 4, 3 * (Width / 4) })
        {
            int best = -1;
            float score = float.MaxValue;
            for (int i = 0; i < tiles.Length; i++)
            {
                if (!tiles[i].IsWalkable) continue;
                int x = i % Width, y = i / Width;
                if (Nearest(x, y, 18) != null) continue;
                float d = D2(x - anchor, y - Height / 2);
                if (tiles[i].Terrain is TerrainKind.Plains or TerrainKind.Grassland) d -= 150;
                if (d < score) { best = i; score = d; }
            }
            if (best >= 0) Found(best % Width, best / Width, false);
        }
    }

    private static byte Byte(int value) => (byte)Math.Clamp(value, 0, 255);
    private static TerrainKind Biome(Tile t) => t.Height switch
    {
        < 69 => TerrainKind.DeepWater,
        < SeaLevel => TerrainKind.ShallowWater,
        < 102 => TerrainKind.Sand,
        >= 222 => TerrainKind.SnowPeak,
        >= 196 => TerrainKind.Mountain,
        >= 172 => TerrainKind.Hills,
        _ when t.Temperature < 1 => TerrainKind.Tundra,
        _ when t.Moisture < 68 => TerrainKind.Desert,
        _ when t.Moisture >= 165 => TerrainKind.Forest,
        _ when t.Moisture >= 110 => TerrainKind.Grassland,
        _ => TerrainKind.Plains
    };
}
