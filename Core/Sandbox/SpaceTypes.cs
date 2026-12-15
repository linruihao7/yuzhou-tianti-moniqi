namespace Cosmos.Core.Sandbox;

public enum StarSystemPreset : byte
{
    SingleStar = 0,
    BinaryStars = 1,
    BlackHoleSystem = 2,
    EmptyVoid = 3
}

public enum CelestialKind : byte
{
    Star = 0,
    HomePlanet = 1,
    RockyPlanet = 2,
    GasGiant = 3,
    IceWorld = 4,
    Moon = 5,
    BlackHole = 6,
    NebulaRemnant = 7
}

public enum SpaceCraftKind : byte
{
    Station = 0,
    ColonyArk = 1,
    Warship = 2,
    Harvester = 3
}

public enum SpacePower : byte
{
    SpawnStar = 0,
    SpawnRockyPlanet = 1,
    SpawnGasGiant = 2,
    SpawnIceWorld = 3,
    SpawnBlackHole = 4,
    SpawnAsteroidBelt = 5,
    SpawnSpaceStation = 6,
    SpawnSpaceFleet = 7,
    LaunchColonyArk = 8,
    ThrowAsteroid = 9,
    SolarFlare = 10,
    OrbitalStrike = 11,
    TriggerSupernova = 12,
    GravityPulse = 13,
    BuildDysonRing = 14,
    OrbitalSupply = 15
}

public enum SpaceEventKind : byte
{
    BodySpawned = 0,
    PlanetImpact = 1,
    BodyDevoured = 2,
    SupernovaBlast = 3,
    SolarFlareBurst = 4,
    OrbitalBeamFired = 5,
    RocketLaunched = 6,
    StationBuilt = 7,
    PlanetColonized = 8,
    SpaceBattle = 9,
    CraftDestroyed = 10,
    DysonCompleted = 11,
    SupplyDropped = 12,
    ClimateShift = 13
}

public sealed class CelestialBody
{
    public int Id { get; init; }
    public string Name { get; set; } = "";
    public CelestialKind Kind { get; set; }
    public bool Alive { get; set; } = true;

    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }
    public float Vx { get; set; }
    public float Vy { get; set; }
    public float Vz { get; set; }

    public float Mass { get; set; }
    public float Radius { get; set; }
    public float SpinAngle { get; set; }
    public float SpinSpeed { get; set; }
    public float Temperature { get; set; }
    public uint ColorRgba { get; set; }
    public uint SecondaryColorRgba { get; set; }
    public bool HasRings { get; set; }
    private int dysonStage;
    public int DysonStage
    {
        get => dysonStage;
        set => dysonStage = Math.Clamp(value, 0, 5);
    }
    public bool HasDysonRing
    {
        get => DysonStage > 0;
        set => DysonStage = value ? Math.Max(1, DysonStage) : 0;
    }

    public ushort OwnerKingdomId { get; set; }
    public AscensionPath OwnerPath { get; set; }
    public uint OwnerColorRgba { get; set; }
    public int ColonyPopulation { get; set; }
    public int ColonyLevel { get; set; }
    public float DefenseHp { get; set; }
    public float MaxDefenseHp { get; set; }
    public float FlareCooldown { get; set; }
}

public sealed class SpaceAsteroid
{
    public int Id { get; init; }
    public bool Alive { get; set; } = true;
    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }
    public float Vx { get; set; }
    public float Vy { get; set; }
    public float Vz { get; set; }
    public float Radius { get; set; }
    public bool Rogue { get; set; }
    public int TargetBodyId { get; set; }
}

public sealed class SpaceCraft
{
    public int Id { get; init; }
    public SpaceCraftKind Kind { get; set; }
    public ushort KingdomId { get; set; }
    public AscensionPath Path { get; set; }
    public uint ColorRgba { get; set; }
    public bool Alive { get; set; } = true;

    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }
    public float Vx { get; set; }
    public float Vy { get; set; }
    public float Vz { get; set; }
    public float Yaw { get; set; }

    public float Hp { get; set; }
    public float MaxHp { get; set; }
    public float AttackDamage { get; set; }
    public float FireCooldown { get; set; }

    public int HostBodyId { get; set; }
    public int TargetBodyId { get; set; }
    public int TargetCraftId { get; set; }
    public float OrbitAngle { get; set; }
    public float OrbitRadius { get; set; }
    public float CargoOre { get; set; }
}

public readonly record struct SpaceBeam(
    float FromX, float FromY, float FromZ,
    float ToX, float ToY, float ToZ,
    uint ColorRgba, float Width, float Life, float MaxLife,
    bool IsOrbitalStrike);

public readonly record struct SpaceEvent(
    SpaceEventKind Kind,
    float X, float Y, float Z,
    float Magnitude,
    uint ColorRgba,
    string Label);

public readonly record struct SpacePowerResult(
    bool Applied,
    int SpawnedId,
    string Message);

public readonly record struct SpaceStats(
    int Bodies,
    int Stars,
    int BlackHoles,
    int Asteroids,
    int Colonies,
    int Stations,
    int Fleets,
    int SpacefaringKingdoms,
    float HomePlanetFlux,
    bool HomePlanetAlive,
    int DysonRings);
