namespace Cosmos.Core.Sandbox;

public sealed partial class SandboxWorld
{
    public const int DefaultWidth = 256;
    public const int DefaultHeight = 160;
    public const int ChunkSize = 16;
    public const byte SeaLevel = 95;

    public int Width { get; }
    public int Height { get; }
    public int ChunksX { get; }
    public int ChunksY { get; }
    public int Seed { get; private set; }
    public MapTemplate Template { get; private set; }
    public double ElapsedSeconds { get; private set; }
    public int Year => 1 + (int)(ElapsedSeconds / 15.0);
    public float DayTime => (float)((ElapsedSeconds / 90.0) % 1.0);
    public float Season => (float)((ElapsedSeconds / 60.0) % 1.0);
    public bool Paused { get; set; }
    public float TimeScale { get; set; } = 1f;

    private const int UnitCap = 600, BuildingCap = 400, TribeCap = 32;
    private readonly Tile[] tiles;
    private readonly bool[] dirty;
    private readonly List<SandboxSettlement> settlements = [];
    private readonly List<SandboxBuilding> buildings = [];
    private readonly List<SandboxUnit> units = [];
    private readonly List<FallingMeteor> meteors = [];
    private readonly List<ActiveVolcano> volcanoes = [];
    private readonly List<RainCloudEntity> clouds = [];
    private readonly Queue<SandboxEvent> events = new();
    private readonly Dictionary<int, SandboxBuilding> occupied = [];
    private readonly double[] lastStroke = new double[26];
    private ulong state;
    private int nextId, tick;
    private double remainder;
    public IReadOnlyList<SandboxSettlement> Settlements { get; }
    public IReadOnlyList<SandboxBuilding> Buildings { get; }
    public IReadOnlyList<SandboxUnit> Units { get; }
    public IReadOnlyList<FallingMeteor> Meteors { get; }
    public IReadOnlyList<ActiveVolcano> Volcanoes { get; }
    public IReadOnlyList<RainCloudEntity> Clouds { get; }
    public ReadOnlySpan<Tile> TilesSpan => tiles;

    public SandboxWorld(int width = DefaultWidth, int height = DefaultHeight)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        Width = width;
        Height = height;
        ChunksX = 1 + (width - 1) / ChunkSize;
        ChunksY = 1 + (height - 1) / ChunkSize;
        tiles = new Tile[checked(width * height)];
        dirty = new bool[ChunksX * ChunksY];
        Settlements = settlements.AsReadOnly();
        Buildings = buildings.AsReadOnly();
        Units = units.AsReadOnly();
        Meteors = meteors.AsReadOnly();
        Volcanoes = volcanoes.AsReadOnly();
        Clouds = clouds.AsReadOnly();
        Generate(0, MapTemplate.BlankOcean, false);
    }

    // SplitMix64. All random choices consume this world-local stream.
    private int Next(int bound)
    {
        unchecked
        {
            ulong z = state += 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return (int)((z ^ (z >> 31)) % (uint)bound);
        }
    }

    public bool InBounds(int x, int y) => (uint)x < Width && (uint)y < Height;
    private int Index(int x, int y) => y * Width + x;
    public ref readonly Tile GetTile(int x, int y)
    {
        if (!InBounds(x, y)) throw new ArgumentOutOfRangeException(nameof(x), $"({x}, {y})");
        return ref tiles[Index(x, y)];
    }

    // All post-generation tile writes go through this method.
    private ref Tile Edit(int i)
    {
        dirty[i / Width / ChunkSize * ChunksX + i % Width / ChunkSize] = true;
        return ref tiles[i];
    }

    public void MarkAllChunksDirty() => Array.Fill(dirty, true);

    public int ConsumeDirtyChunks(List<(int Cx, int Cy)> destination)
    {
        destination.Clear();
        for (int i = 0; i < dirty.Length; ++i)
        {
            if (!dirty[i]) continue;
            destination.Add((i % ChunksX, i / ChunksX));
            dirty[i] = false;
        }
        return destination.Count;
    }

    private void Emit(SandboxEventKind kind, float x, float y, float magnitude, string label,
        uint color = 0xffbc58ff)
    {
        events.Enqueue(new(kind, x, y, magnitude, color, label));
    }

    public int DrainEvents(List<SandboxEvent> destination)
    {
        destination.Clear();
        while (events.TryDequeue(out var e)) destination.Add(e);
        return destination.Count;
    }

    public WorldStats GetStats()
    {
        int burning = 0;
        foreach (ref readonly var t in TilesSpan) if (t.Fire != 0) burning++;
        return new(Year, units.Count(u => u.Alive && u.Kind == UnitKind.Human),
            units.Count(u => u.Alive && u.Kind != UnitKind.Human), settlements.Count(s => s.Alive),
            buildings.Count(b => b.Alive), burning, units.Count(u => u.Alive && u.Infected),
            volcanoes.Count(v => v.Active), clouds.Count);
    }

    private static float D2(float x, float y) => x * x + y * y;
    private static float Distance2(SandboxUnit u, int x, int y) => D2(u.X - x - .5f, u.Y - y - .5f);
    public SandboxUnit? PickUnit(float tileX, float tileY, float maxRadius = 2.5f)
    {
        if (maxRadius < 0) return null;
        float best = maxRadius * maxRadius;
        SandboxUnit? result = null;
        foreach (var u in units)
        {
            float d = D2(u.X - tileX, u.Y - tileY);
            if (u.Alive && d <= best) { best = d; result = u; }
        }
        return result;
    }

    public SandboxSettlement? PickSettlement(int tileX, int tileY)
    {
        if (!InBounds(tileX, tileY)) return null;
        ushort id = GetTile(tileX, tileY).SettlementId;
        return settlements.Find(s => s.Alive && s.Id == id);
    }

    public SandboxBuilding? PickBuilding(int tileX, int tileY) =>
        InBounds(tileX, tileY) && occupied.TryGetValue(Index(tileX, tileY), out var b) && b.Alive ? b : null;

    public void Step(float realDeltaSeconds)
    {
        if (Paused || !float.IsFinite(realDeltaSeconds) || !float.IsFinite(TimeScale)) return;
        StepSimulation(Math.Clamp(realDeltaSeconds, 0, .1f) * Math.Clamp(TimeScale, 0, 8));
    }

    public void StepSimulation(float simDeltaSeconds)
    {
        if (!float.IsFinite(simDeltaSeconds) || simDeltaSeconds <= 0) return;
        if (simDeltaSeconds > (int.MaxValue - tick) / 20.0)
            throw new ArgumentOutOfRangeException(nameof(simDeltaSeconds));
        // Fixed 20 Hz updates keep entity motion and terrain coupled at every speed.
        remainder += simDeltaSeconds;
        while (remainder >= .05 - 1e-10)
        {
            remainder -= .05;
            tick++;
            ElapsedSeconds = tick * .05;
            WeatherAndDisasters();
            if (tick % 4 == 0) Cells();
            PeopleAndAnimals();
        }
        ElapsedSeconds = tick * .05 + remainder;
    }

    private IEnumerable<int> Disk(int x, int y, int radius)
    {
        long r = radius;
        for (int j = (int)Math.Max(0, y - r); j <= Math.Min(Height - 1, y + r); j++)
        for (int i = (int)Math.Max(0, x - r); i <= Math.Min(Width - 1, x + r); i++)
            if ((long)(i - x) * (i - x) + (long)(j - y) * (j - y) <= r * r)
                yield return Index(i, j);
    }
}
