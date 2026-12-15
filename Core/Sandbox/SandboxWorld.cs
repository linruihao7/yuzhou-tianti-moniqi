namespace Cosmos.Core.Sandbox;

public sealed partial class SandboxWorld
{
    public const int DefaultWidth = 256;
    public const int DefaultHeight = 160;
    public const int ChunkSize = 16;
    public const byte SeaLevel = 95;

    private const int UnitCap = 600;
    private const int BuildingCap = 450;
    private const int CityCap = 48;
    private const int KingdomCap = 32;
    private const int ShipCap = 32;
    private const int ProjectileCap = 80;
    private const int VolcanoCap = 24;
    private const int CloudCap = 24;
    private const int MeteorCap = 16;

    // Retained for compatibility with the Phase 1 Found implementation.
    private const int TribeCap = KingdomCap;

    private const float FixedDelta = .05f;
    private const int TicksPerSecond = 20;
    private const int DiplomacySize = KingdomCap + 1;
    private const int PeaceCooldownTicks = 30 * TicksPerSecond;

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

    private readonly Tile[] tiles;
    private readonly bool[] dirty;

    // City and kingdom IDs are one-based and stable until Generate().
    // Dead entries remain addressable for historical references.
    private readonly List<SandboxSettlement> settlements = new(CityCap);
    private readonly List<SandboxKingdom> kingdoms = new(KingdomCap);

    private readonly List<SandboxBuilding> buildings = new(BuildingCap);
    private readonly List<SandboxUnit> units = new(UnitCap);
    private readonly List<SandboxShip> ships = new(ShipCap);
    private readonly List<SandboxProjectile> projectiles = new(ProjectileCap);

    private readonly List<FallingMeteor> meteors = new(MeteorCap);
    private readonly List<ActiveVolcano> volcanoes = new(VolcanoCap);
    private readonly List<RainCloudEntity> clouds = new(CloudCap);

    private readonly List<WarRecord> activeWars = [];
    private readonly List<BattleHotspot> battleHotspots = [];

    private readonly Queue<SandboxEvent> events = new();
    private readonly Dictionary<int, SandboxBuilding> occupied = [];

    private readonly double[] lastStroke =
        new double[(int)GodPower.SpawnArmy + 1];

    // Zero means peace. Positive values are one-based activeWars indices.
    private readonly int[,] warSlots =
        new int[DiplomacySize, DiplomacySize];

    private readonly bool[,] alliances =
        new bool[DiplomacySize, DiplomacySize];

    // Autonomous diplomacy respects truces. Direct player commands may
    // override them.
    private readonly long[,] truceUntil =
        new long[DiplomacySize, DiplomacySize];

    private ulong state;
    private int nextId;
    private int tick;
    private double remainder;

    public IReadOnlyList<SandboxSettlement> Settlements { get; }
    public IReadOnlyList<SandboxBuilding> Buildings { get; }
    public IReadOnlyList<SandboxUnit> Units { get; }
    public IReadOnlyList<FallingMeteor> Meteors { get; }
    public IReadOnlyList<ActiveVolcano> Volcanoes { get; }
    public IReadOnlyList<RainCloudEntity> Clouds { get; }

    public IReadOnlyList<SandboxKingdom> Kingdoms { get; }
    public IReadOnlyList<SandboxShip> Ships { get; }
    public IReadOnlyList<SandboxProjectile> Projectiles { get; }
    public IReadOnlyList<WarRecord> ActiveWars { get; }
    public IReadOnlyList<BattleHotspot> BattleHotspots { get; }

    public ReadOnlySpan<Tile> TilesSpan => tiles;

    public SandboxWorld(
        int width = DefaultWidth,
        int height = DefaultHeight)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

        Width = width;
        Height = height;

        ChunksX = 1 + (width - 1) / ChunkSize;
        ChunksY = 1 + (height - 1) / ChunkSize;

        tiles = new Tile[checked(width * height)];
        dirty = new bool[checked(ChunksX * ChunksY)];

        Settlements = settlements.AsReadOnly();
        Buildings = buildings.AsReadOnly();
        Units = units.AsReadOnly();
        Meteors = meteors.AsReadOnly();
        Volcanoes = volcanoes.AsReadOnly();
        Clouds = clouds.AsReadOnly();

        Kingdoms = kingdoms.AsReadOnly();
        Ships = ships.AsReadOnly();
        Projectiles = projectiles.AsReadOnly();
        ActiveWars = activeWars.AsReadOnly();
        BattleHotspots = battleHotspots.AsReadOnly();

        Generate(0, MapTemplate.BlankOcean, false);
    }

    // Called by Generate() before creating the new terrain or starter tribes.
    private void ResetPhase2()
    {
        kingdoms.Clear();
        ships.Clear();
        projectiles.Clear();
        activeWars.Clear();
        battleHotspots.Clear();

        Array.Clear(warSlots);
        Array.Clear(alliances);
        Array.Clear(truceUntil);

        active.Clear();

        ResetCampaignExtras();
    }

    // Implemented in WarAndDiplomacy.cs.
    // These hooks do not consume RNG or allocate when no implementation
    // is present during the staged Phase 1 to Phase 2 integration.
    partial void ResetCampaignExtras();

    partial void StepCampaign();

    partial void ApplyCampaignPower(
        GodPower power,
        int x,
        int y,
        int radius,
        ref int affected);

    partial void RebelCity(
        SandboxSettlement city,
        ref bool succeeded);

    // SplitMix64. Every simulation random choice uses this world-local stream.
    private int Next(int bound)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(bound);

        unchecked
        {
            ulong z = state += 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return (int)((z ^ (z >> 31)) % (uint)bound);
        }
    }

    public bool InBounds(int x, int y) =>
        (uint)x < Width && (uint)y < Height;

    private int Index(int x, int y) => y * Width + x;

    public ref readonly Tile GetTile(int x, int y)
    {
        if (!InBounds(x, y))
            throw new ArgumentOutOfRangeException(nameof(x), $"({x}, {y})");

        return ref tiles[Index(x, y)];
    }

    // All post-generation tile writes go through this method.
    private ref Tile Edit(int i)
    {
        int cx = i % Width / ChunkSize;
        int cy = i / Width / ChunkSize;

        dirty[cy * ChunksX + cx] = true;

        return ref tiles[i];
    }

    public void MarkAllChunksDirty() => Array.Fill(dirty, true);

    public int ConsumeDirtyChunks(List<(int Cx, int Cy)> destination)
    {
        destination.Clear();

        for (int i = 0; i < dirty.Length; i++)
        {
            if (!dirty[i]) continue;

            destination.Add((i % ChunksX, i / ChunksX));
            dirty[i] = false;
        }

        return destination.Count;
    }

    private void Emit(
        SandboxEventKind kind,
        float x,
        float y,
        float magnitude,
        string label,
        uint color = 0xffbc58ff)
    {
        events.Enqueue(new(kind, x, y, magnitude, color, label));
    }

    public int DrainEvents(List<SandboxEvent> destination)
    {
        destination.Clear();

        while (events.TryDequeue(out var e))
            destination.Add(e);

        return destination.Count;
    }

    private static bool IsSoldier(UnitRole role) =>
        role is UnitRole.Warrior
            or UnitRole.Mech
            or UnitRole.Psion
            or UnitRole.BioBeast
            or UnitRole.Drone
            or UnitRole.Guardian;

    private static bool IsSoldier(SandboxUnit unit) =>
        unit.Kind == UnitKind.Human && IsSoldier(unit.Role);

    private static bool IsPlagueImmune(SandboxUnit unit) =>
        unit.Blessed || unit.Role == UnitRole.Mech;

    public WorldStats GetStats()
    {
        int humans = 0;
        int animals = 0;
        int soldiers = 0;
        int infected = 0;
        int burning = 0;
        int activeCities = 0;
        int activeBuildings = 0;
        int activeVolcanoes = 0;
        int activeKingdoms = 0;
        int activeShips = 0;
        int maxEra = 0;

        foreach (ref readonly var t in TilesSpan)
        {
            if (t.Fire != 0) burning++;
        }

        // Embarked units remain in the unit list and are counted once.
        foreach (var u in units)
        {
            if (!u.Alive) continue;

            if (u.Kind == UnitKind.Human)
            {
                humans++;

                if (IsSoldier(u.Role))
                    soldiers++;
            }
            else
            {
                animals++;
            }

            if (u.Infected)
                infected++;
        }

        foreach (var city in settlements)
        {
            if (!city.Alive) continue;

            activeCities++;
            maxEra = Math.Max(maxEra, city.Era);
        }

        foreach (var b in buildings)
        {
            if (b.Alive) activeBuildings++;
        }

        foreach (var v in volcanoes)
        {
            if (v.Active) activeVolcanoes++;
        }

        foreach (var kingdom in kingdoms)
        {
            if (!kingdom.Alive) continue;

            activeKingdoms++;
            maxEra = Math.Max(maxEra, kingdom.Era);
        }

        foreach (var ship in ships)
        {
            if (ship.Alive) activeShips++;
        }

        return new WorldStats(
            Year,
            humans,
            animals,
            activeCities,
            activeBuildings,
            burning,
            infected,
            activeVolcanoes,
            clouds.Count,
            activeKingdoms,
            activeWars.Count,
            soldiers,
            activeShips,
            maxEra);
    }

    private static float D2(float x, float y) => x * x + y * y;

    private static float Distance2(SandboxUnit u, int x, int y) =>
        D2(u.X - x - .5f, u.Y - y - .5f);

    public SandboxUnit? PickUnit(
        float tileX,
        float tileY,
        float maxRadius = 2.5f)
    {
        if (!float.IsFinite(tileX) ||
            !float.IsFinite(tileY) ||
            float.IsNaN(maxRadius) ||
            maxRadius < 0)
            return null;

        float best = maxRadius * maxRadius;
        SandboxUnit? result = null;

        foreach (var u in units)
        {
            if (!u.Alive) continue;

            float d = D2(u.X - tileX, u.Y - tileY);

            if (d <= best)
            {
                best = d;
                result = u;
            }
        }

        return result;
    }

    private SandboxSettlement? GetCity(ushort cityId)
    {
        if (cityId == 0 || cityId > settlements.Count)
            return null;

        var city = settlements[cityId - 1];

        return city.Id == cityId ? city : null;
    }

    public SandboxSettlement? PickSettlement(int tileX, int tileY)
    {
        if (!InBounds(tileX, tileY))
            return null;

        var city = GetCity(tiles[Index(tileX, tileY)].SettlementId);

        return city is { Alive: true } ? city : null;
    }

    public SandboxBuilding? PickBuilding(int tileX, int tileY) =>
        InBounds(tileX, tileY) &&
        occupied.TryGetValue(Index(tileX, tileY), out var b) &&
        b.Alive
            ? b
            : null;

    public SandboxKingdom? GetKingdom(ushort kingdomId)
    {
        if (kingdomId == 0 || kingdomId > kingdoms.Count)
            return null;

        var kingdom = kingdoms[kingdomId - 1];

        return kingdom.Id == kingdomId ? kingdom : null;
    }

    public SandboxKingdom? PickKingdom(int tileX, int tileY)
    {
        var city = PickSettlement(tileX, tileY);

        if (city is null)
            return null;

        var kingdom = GetKingdom(city.KingdomId);

        return kingdom is { Alive: true } ? kingdom : null;
    }

    private SandboxSettlement? CapitalOf(SandboxKingdom kingdom)
    {
        var capital = GetCity(kingdom.CapitalCityId);

        if (capital is { Alive: true } &&
            capital.KingdomId == kingdom.Id)
            return capital;

        foreach (var city in settlements)
        {
            if (city.Alive && city.KingdomId == kingdom.Id)
                return city;
        }

        return null;
    }

    private SandboxKingdom? NearestKingdom(int x, int y, int radius)
    {
        SandboxKingdom? result = null;
        float best = (float)radius * radius;

        foreach (var city in settlements)
        {
            if (!city.Alive) continue;

            var kingdom = GetKingdom(city.KingdomId);

            if (kingdom is not { Alive: true })
                continue;

            float d = D2(city.CenterX - x, city.CenterY - y);

            if (d > best)
                continue;

            if (d == best && result != null && kingdom.Id >= result.Id)
                continue;

            best = d;
            result = kingdom;
        }

        // A surviving army may temporarily have no controlled city.
        foreach (var u in units)
        {
            if (!u.Alive ||
                u.Kind != UnitKind.Human ||
                u.KingdomId == 0)
                continue;

            var kingdom = GetKingdom(u.KingdomId);

            if (kingdom is not { Alive: true, CityCount: 0 })
                continue;

            float d = Distance2(u, x, y);

            if (d > best)
                continue;

            if (d == best && result != null && kingdom.Id >= result.Id)
                continue;

            best = d;
            result = kingdom;
        }

        return result;
    }

    private bool IsLivingPair(ushort a, ushort b) =>
        a != b &&
        a != 0 &&
        b != 0 &&
        a <= KingdomCap &&
        b <= KingdomCap &&
        GetKingdom(a) is { Alive: true } &&
        GetKingdom(b) is { Alive: true };

    public bool AreAtWar(ushort kingdomA, ushort kingdomB) =>
        IsLivingPair(kingdomA, kingdomB) &&
        warSlots[kingdomA, kingdomB] != 0;

    public bool AreAllied(ushort kingdomA, ushort kingdomB) =>
        IsLivingPair(kingdomA, kingdomB) &&
        alliances[kingdomA, kingdomB] &&
        warSlots[kingdomA, kingdomB] == 0;

    public IReadOnlyList<ushort> GetEnemies(ushort kingdomId)
    {
        if (GetKingdom(kingdomId) is not { Alive: true })
            return Array.Empty<ushort>();

        List<ushort>? result = null;

        // Stable ascending ID order.
        foreach (var other in kingdoms)
        {
            if (!other.Alive ||
                other.Id == kingdomId ||
                warSlots[kingdomId, other.Id] == 0)
                continue;

            result ??= [];
            result.Add(other.Id);
        }

        if (result is null)
            return Array.Empty<ushort>();

        return result.AsReadOnly();
    }

    public IReadOnlyList<ushort> GetAllies(ushort kingdomId)
    {
        if (GetKingdom(kingdomId) is not { Alive: true })
            return Array.Empty<ushort>();

        List<ushort>? result = null;

        foreach (var other in kingdoms)
        {
            if (!other.Alive ||
                other.Id == kingdomId ||
                !alliances[kingdomId, other.Id] ||
                warSlots[kingdomId, other.Id] != 0)
                continue;

            result ??= [];
            result.Add(other.Id);
        }

        if (result is null)
            return Array.Empty<ushort>();

        return result.AsReadOnly();
    }

    private bool SetAlliance(ushort a, ushort b, bool allied)
    {
        if (!IsLivingPair(a, b))
            return false;

        if (allied && warSlots[a, b] != 0)
            return false;

        if (alliances[a, b] == allied)
            return false;

        alliances[a, b] = allied;
        alliances[b, a] = allied;

        return true;
    }

    private bool HasActiveTruce(ushort a, ushort b) =>
        IsLivingPair(a, b) && truceUntil[a, b] > tick;

    private bool HasEnemies(ushort kingdomId)
    {
        if (GetKingdom(kingdomId) is not { Alive: true })
            return false;

        foreach (var other in kingdoms)
        {
            if (other.Alive &&
                other.Id != kingdomId &&
                warSlots[kingdomId, other.Id] != 0)
                return true;
        }

        return false;
    }

    public bool DeclareWar(ushort kingdomA, ushort kingdomB)
    {
        if (!IsLivingPair(kingdomA, kingdomB) ||
            warSlots[kingdomA, kingdomB] != 0)
            return false;

        var a = kingdoms[kingdomA - 1];
        var b = kingdoms[kingdomB - 1];

        alliances[kingdomA, kingdomB] = false;
        alliances[kingdomB, kingdomA] = false;

        truceUntil[kingdomA, kingdomB] = 0;
        truceUntil[kingdomB, kingdomA] = 0;

        activeWars.Add(new WarRecord(
            kingdomA,
            kingdomB,
            Year,
            0));

        int slot = activeWars.Count;

        warSlots[kingdomA, kingdomB] = slot;
        warSlots[kingdomB, kingdomA] = slot;

        var location = CapitalOf(b) ?? CapitalOf(a);

        Emit(
            SandboxEventKind.WarDeclared,
            location?.CenterX ?? Width / 2,
            location?.CenterY ?? Height / 2,
            1,
            $"{a.Name}向{b.Name}宣战",
            a.ColorRgba);

        return true;
    }

    public bool MakePeace(ushort kingdomA, ushort kingdomB)
    {
        if (!IsLivingPair(kingdomA, kingdomB))
            return false;

        int slot = warSlots[kingdomA, kingdomB];

        if (slot == 0)
            return false;

        var a = kingdoms[kingdomA - 1];
        var b = kingdoms[kingdomB - 1];
        var war = activeWars[slot - 1];

        RemoveWarAt(slot - 1);

        long until = (long)tick + PeaceCooldownTicks;

        truceUntil[kingdomA, kingdomB] = until;
        truceUntil[kingdomB, kingdomA] = until;

        var location = CapitalOf(a) ?? CapitalOf(b);

        Emit(
            SandboxEventKind.PeaceSigned,
            location?.CenterX ?? Width / 2,
            location?.CenterY ?? Height / 2,
            war.Casualties,
            $"{a.Name}与{b.Name}签订和平协议",
            0x82e6b0ffu);

        return true;
    }

    private void RemoveWarAt(int index)
    {
        var removed = activeWars[index];

        ushort a = removed.KingdomA;
        ushort b = removed.KingdomB;

        warSlots[a, b] = 0;
        warSlots[b, a] = 0;

        activeWars.RemoveAt(index);

        // Preserve chronological iteration order after removal.
        for (int i = index; i < activeWars.Count; i++)
        {
            var war = activeWars[i];

            warSlots[war.KingdomA, war.KingdomB] = i + 1;
            warSlots[war.KingdomB, war.KingdomA] = i + 1;
        }

        foreach (var city in settlements)
        {
            if (!city.Alive) continue;

            if ((city.KingdomId == a && city.CapturingKingdomId == b) ||
                (city.KingdomId == b && city.CapturingKingdomId == a))
            {
                city.CapturingKingdomId = 0;
                city.CaptureProgress = 0f;
            }
        }

        // Combat AI validates the next target against current relations.
        // Clear outstanding military targets immediately on peace.
        foreach (var unit in units)
        {
            if (!unit.Alive ||
                unit.Enraged ||
                (unit.KingdomId != a && unit.KingdomId != b))
                continue;

            if (unit.Task is not (UnitTask.Fight or UnitTask.March))
                continue;

            unit.TargetUnitId = 0;
            unit.TargetX = unit.X;
            unit.TargetY = unit.Y;
            unit.Task = UnitTask.Idle;
        }
    }

    private void RecordWarCasualty(ushort a, ushort b)
    {
        if (a == 0 ||
            b == 0 ||
            a > KingdomCap ||
            b > KingdomCap ||
            a == b)
            return;

        int slot = warSlots[a, b];

        if (slot == 0)
            return;

        var war = activeWars[slot - 1];

        if (war.Casualties < int.MaxValue)
        {
            activeWars[slot - 1] = war with
            {
                Casualties = war.Casualties + 1
            };
        }
    }

    private void ClearKingdomRelations(ushort kingdomId)
    {
        if (kingdomId == 0 || kingdomId > KingdomCap)
            return;

        for (int i = activeWars.Count - 1; i >= 0; i--)
        {
            var war = activeWars[i];

            if (war.KingdomA == kingdomId ||
                war.KingdomB == kingdomId)
                RemoveWarAt(i);
        }

        for (int i = 0; i < DiplomacySize; i++)
        {
            alliances[kingdomId, i] = false;
            alliances[i, kingdomId] = false;

            truceUntil[kingdomId, i] = 0;
            truceUntil[i, kingdomId] = 0;

            warSlots[kingdomId, i] = 0;
            warSlots[i, kingdomId] = 0;
        }
    }

    public bool TriggerCityRebellion(ushort cityId)
    {
        var city = GetCity(cityId);

        if (city is not { Alive: true })
            return false;

        var kingdom = GetKingdom(city.KingdomId);

        if (kingdom is not { Alive: true } ||
            kingdoms.Count >= KingdomCap)
            return false;

        if (kingdom.CityCount <= 1 &&
            (city.Population < 6 || settlements.Count >= CityCap))
            return false;

        bool succeeded = false;

        RebelCity(city, ref succeeded);

        if (succeeded)
            RefreshKingdomTotals();

        return succeeded;
    }

    // This is the only helper that copies visual and technological
    // ownership information from a kingdom to one of its cities.
    private void SyncCity(
        SandboxSettlement city,
        SandboxKingdom kingdom)
    {
        bool changedColor = city.ColorRgba != kingdom.ColorRgba;

        city.KingdomId = kingdom.Id;
        city.ColorRgba = kingdom.ColorRgba;
        city.Era = kingdom.Era;
        city.TechProgress = kingdom.TechProgress;
        city.IsCapital = kingdom.CapitalCityId == city.Id;

        // Territory tiles retain their city ID. Cached territory colors
        // must still be invalidated after conquest or rebellion.
        if (changedColor)
            MarkAllChunksDirty();
    }

    private void SyncKingdomCities(SandboxKingdom kingdom)
    {
        foreach (var city in settlements)
        {
            if (city.Alive && city.KingdomId == kingdom.Id)
                SyncCity(city, kingdom);
        }
    }

    public bool DeliverSpaceTribute(ushort kingdomId, int bonusOre, int bonusTech)
    {
        if (bonusOre < 0 || bonusTech < 0 || (bonusOre == 0 && bonusTech == 0))
            return false;

        if (GetKingdom(kingdomId) is not { Alive: true } kingdom ||
            CapitalOf(kingdom) is not { Alive: true } capital)
            return false;

        capital.Ore = (int)Math.Min(int.MaxValue, (long)capital.Ore + bonusOre);
        kingdom.TechProgress = (int)Math.Min(int.MaxValue, (long)kingdom.TechProgress + bonusTech);
        SyncKingdomCities(kingdom);
        return true;
    }

    // Rebuild derived counts from the authoritative city and unit lists.
    // This does not advance time, consume RNG or remove historical entries.
    private void RefreshKingdomTotals()
    {
        if (kingdoms.Count == 0)
            return;

        foreach (var kingdom in kingdoms)
        {
            kingdom.TotalPopulation = 0;
            kingdom.TotalSoldiers = 0;
            kingdom.CityCount = 0;
            kingdom.TerritoryTiles = 0;
        }

        foreach (var city in settlements)
        {
            city.Population = 0;
            city.Soldiers = 0;

            if (!city.Alive)
            {
                city.IsCapital = false;
                continue;
            }

            var kingdom = GetKingdom(city.KingdomId);

            if (kingdom is null)
                continue;

            kingdom.CityCount++;
            kingdom.TerritoryTiles += city.TerritoryTiles;
        }

        foreach (var kingdom in kingdoms)
        {
            if (!kingdom.Alive)
                continue;

            var capital = CapitalOf(kingdom);

            kingdom.CapitalCityId = capital?.Id ?? 0;
        }

        foreach (var city in settlements)
        {
            if (!city.Alive) continue;

            var kingdom = GetKingdom(city.KingdomId);

            if (kingdom != null)
                SyncCity(city, kingdom);
        }

        foreach (var u in units)
        {
            if (!u.Alive || u.Kind != UnitKind.Human)
                continue;

            var kingdom = GetKingdom(u.KingdomId);

            if (kingdom is null)
                continue;

            bool soldier = IsSoldier(u.Role);

            kingdom.TotalPopulation++;

            if (soldier)
                kingdom.TotalSoldiers++;

            var home = GetCity(u.SettlementId);

            if (home is not { Alive: true } ||
                home.KingdomId != u.KingdomId)
                continue;

            home.Population++;

            if (soldier)
                home.Soldiers++;
        }
    }

    public void Step(float realDeltaSeconds)
    {
        if (Paused ||
            !float.IsFinite(realDeltaSeconds) ||
            !float.IsFinite(TimeScale))
            return;

        float delta = Math.Clamp(realDeltaSeconds, 0f, .1f);
        float scale = Math.Clamp(TimeScale, 0f, 8f);

        StepSimulation(delta * scale);
    }

    public void StepSimulation(float simDeltaSeconds)
    {
        if (!float.IsFinite(simDeltaSeconds) ||
            simDeltaSeconds <= 0f)
            return;

        if (simDeltaSeconds > (int.MaxValue - tick) / 20.0)
            throw new ArgumentOutOfRangeException(nameof(simDeltaSeconds));

        remainder += simDeltaSeconds;

        // Fixed 20 Hz updates keep simulation order independent of
        // rendering frequency and real-time playback speed.
        while (remainder >= .05 - 1e-10)
        {
            remainder -= .05;

            if (remainder < 0 && remainder > -1e-10)
                remainder = 0;

            tick++;
            ElapsedSeconds = tick * .05;

            WeatherAndDisasters();

            if (tick % 4 == 0)
                Cells();

            PeopleAndAnimals();

            // Phase 2 performs military decisions, movement, combat,
            // naval operations, diplomacy and final ownership accounting.
            StepCampaign();
        }

        ElapsedSeconds = tick * .05 + remainder;
    }

    private IEnumerable<int> Disk(int x, int y, int radius)
    {
        if (radius < 0)
            yield break;

        long r = radius;
        long rr = r * r;

        int minY = (int)Math.Max(0L, y - r);
        int maxY = (int)Math.Min(Height - 1L, y + r);
        int minX = (int)Math.Max(0L, x - r);
        int maxX = (int)Math.Min(Width - 1L, x + r);

        for (int j = minY; j <= maxY; j++)
        {
            long dy = (long)j - y;
            long dy2 = dy * dy;

            for (int i = minX; i <= maxX; i++)
            {
                long dx = (long)i - x;

                if (dx * dx + dy2 <= rr)
                    yield return Index(i, j);
            }
        }
    }
}
