namespace Cosmos.Core.Sandbox;

public enum MapTemplate : byte
{
    Continents = 0,
    Archipelago = 1,
    Pangaea = 2,
    RingWorld = 3,
    BlankOcean = 4
}

public enum TerrainKind : byte
{
    DeepWater = 0,
    ShallowWater = 1,
    Sand = 2,
    Plains = 3,
    Grassland = 4,
    Forest = 5,
    Desert = 6,
    Tundra = 7,
    Hills = 8,
    Mountain = 9,
    SnowPeak = 10,
    Scorched = 11,
    Lava = 12,
    Obsidian = 13,
    Crater = 14,
    Farmland = 15,
    Road = 16
}

public enum OreKind : byte
{
    None = 0,
    Stone = 1,
    Iron = 2,
    Gold = 3,
    Crystal = 4
}

public enum GodPower : byte
{
    // Terrain
    RaiseLand = 0,
    LowerLand = 1,
    RaiseMountain = 2,
    PaintGrass = 3,
    PaintDesert = 4,
    PaintSnow = 5,
    PaintLava = 6,
    Demolish = 7,

    // Life
    PlantForest = 8,
    SprinkleOre = 9,
    SpawnHerbivore = 10,
    SpawnPredator = 11,

    // Civilization
    SpawnTribe = 12,
    BlessUnit = 13,
    SpawnSettlers = 14,

    // Nature
    RainCloud = 15,
    HeatWave = 16,
    ColdSnap = 17,
    FertileBloom = 18,

    // Disaster
    Lightning = 19,
    Meteor = 20,
    Volcano = 21,
    Wildfire = 22,
    Plague = 23,

    // Miracle
    InspireSpark = 24,
    TimeQuake = 25,

    // Phase 2 — Diplomacy, war and chaos
    TriggerWar = 26,
    EnforcePeace = 27,
    InciteRebellion = 28,
    RageCurse = 29,

    // Phase 2 — Ascension catalysts
    SeedMechanical = 30,
    SeedPsionic = 31,
    SeedGenetic = 32,
    SeedDigital = 33,
    SeedEcological = 34,

    // Phase 2 — Military intervention
    SpawnArmy = 35
}

public enum UnitKind : byte
{
    Human = 0,
    Deer = 1,
    Wolf = 2
}

public enum UnitTask : byte
{
    Idle = 0,
    Wander = 1,
    GatherWood = 2,
    GatherFood = 3,
    GatherOre = 4,
    Build = 5,
    Flee = 6,
    Hunt = 7,
    Extinguish = 8,
    March = 9,
    Fight = 10,
    Settle = 11,
    BoardShip = 12
}

public enum BuildingKind : byte
{
    Campfire = 0,
    Tent = 1,
    Hut = 2,
    Farmhouse = 3,
    Granary = 4,
    Watchtower = 5,
    Workshop = 6,
    Barracks = 7,
    Harbor = 8,
    Academy = 9,
    Monolith = 10,
    Launchpad = 11
}

public enum CloudKind : byte
{
    Rain = 0,
    Storm = 1,
    Snow = 2,
    PlagueMist = 3
}

public enum SandboxEventKind : byte
{
    LightningStrike = 0,
    MeteorLaunch = 1,
    MeteorImpact = 2,
    VolcanoCreated = 3,
    VolcanoErupt = 4,
    LavaObsidian = 5,
    TribeFounded = 6,
    BuildingCompleted = 7,
    BuildingDestroyed = 8,
    UnitSpawned = 9,
    UnitBlessed = 10,
    PlagueOutbreak = 11,
    EraUp = 12,
    QuakeWave = 13,
    InspirePulse = 14,
    WarDeclared = 15,
    PeaceSigned = 16,
    RebellionStarted = 17,
    CityCaptured = 18,
    CityFounded = 19,
    AscensionAwakened = 20,
    ShipLaunched = 21,
    BattleClash = 22,
    RageTriggered = 23,
    KingdomFallen = 24
}

public enum AscensionPath : byte
{
    Conventional = 0,
    Mechanical = 1,
    Psionic = 2,
    Genetic = 3,
    Digital = 4,
    Ecological = 5
}

public enum UnitRole : byte
{
    Civilian = 0,
    Warrior = 1,
    Mech = 2,
    Psion = 3,
    BioBeast = 4,
    Drone = 5,
    Guardian = 6,
    Settler = 7
}

public enum KingdomTrait : byte
{
    Balanced = 0,
    Aggressive = 1,
    Scholarly = 2,
    Expansionist = 3
}

public enum ShipKind : byte
{
    Transport = 0,
    Warship = 1
}

public enum ProjectileKind : byte
{
    Arrow = 0,
    Shell = 1,
    Laser = 2,
    PsionicBolt = 3,
    BioSpit = 4,
    DronePulse = 5,
    VineShard = 6
}

public struct Tile
{
    public byte Height;
    public TerrainKind Terrain;
    public byte Moisture;
    public sbyte Temperature;
    public byte Fire;
    public byte TreeDensity;
    public OreKind Ore;
    public byte LavaHeat;
    public byte Freeze;
    public ushort SettlementId;
    public byte Plague;
    public byte Variant;

    public bool IsWater =>
        Height < SandboxWorld.SeaLevel &&
        Terrain is TerrainKind.DeepWater or TerrainKind.ShallowWater;

    public bool IsWalkable =>
        !IsWater &&
        Terrain != TerrainKind.Lava &&
        Terrain != TerrainKind.Mountain &&
        Terrain != TerrainKind.SnowPeak;
}

public sealed class SandboxKingdom
{
    public ushort Id { get; init; }
    public string Name { get; set; } = "";
    public uint ColorRgba { get; set; }
    public ushort CapitalCityId { get; set; }

    // 0=原始部落, 1=农耕村落, 2=古典城邦, 3=中世纪王国
    // 4=工业帝国, 5=现代联邦, 6=未来巨城, 7=太空纪元
    public int Era { get; set; }

    public AscensionPath Path { get; set; } = AscensionPath.Conventional;
    public bool Ascended { get; set; }
    public KingdomTrait Trait { get; set; }
    public int TechProgress { get; set; }
    public int TotalPopulation { get; set; }
    public int TotalSoldiers { get; set; }
    public int CityCount { get; set; }
    public int TerritoryTiles { get; set; }
    public int Kills { get; set; }
    public int WarsWon { get; set; }
    public bool Alive { get; set; } = true;
}

public sealed class SandboxSettlement
{
    public ushort Id { get; init; }
    public string Name { get; set; } = "";
    public uint ColorRgba { get; set; }
    public int CenterX { get; set; }
    public int CenterY { get; set; }
    public int Era { get; set; }
    public int StyleIndex { get; set; }
    public int Wood { get; set; }
    public int Stone { get; set; }
    public int Food { get; set; }
    public int Ore { get; set; }
    public int TechProgress { get; set; }
    public int Population { get; set; }
    public int TerritoryTiles { get; set; }
    public bool Alive { get; set; } = true;

    // Phase 2
    public ushort KingdomId { get; set; }
    public bool IsCapital { get; set; }
    public int Soldiers { get; set; }
    public float CaptureProgress { get; set; }
    public ushort CapturingKingdomId { get; set; }
}

public sealed class SandboxBuilding
{
    public int Id { get; init; }
    public ushort SettlementId { get; init; }
    public BuildingKind Kind { get; set; }
    public int TileX { get; init; }
    public int TileY { get; init; }
    public byte Level { get; set; } = 1;
    public float Hp { get; set; }
    public float MaxHp { get; set; }
    public float BuildProgress { get; set; }
    public bool Burning { get; set; }
    public bool Alive => Hp > 0f;
}

public sealed class SandboxUnit
{
    public int Id { get; init; }
    public UnitKind Kind { get; init; }
    public ushort SettlementId { get; set; }
    public string Name { get; set; } = "";
    public float X { get; set; }
    public float Y { get; set; }
    public float Vx { get; set; }
    public float Vy { get; set; }
    public float TargetX { get; set; }
    public float TargetY { get; set; }
    public UnitTask Task { get; set; }
    public float Hp { get; set; }
    public float MaxHp { get; set; }
    public float Age { get; set; }
    public bool Blessed { get; set; }
    public bool Infected { get; set; }
    public bool Burning { get; set; }
    public sbyte Facing { get; set; } = 1;
    public float AnimPhase { get; set; }

    // Phase 2
    public ushort KingdomId { get; set; }
    public UnitRole Role { get; set; } = UnitRole.Civilian;
    public float AttackDamage { get; set; } = 8f;
    public float AttackRange { get; set; } = 1.6f;
    public float AttackCooldown { get; set; }
    public int Kills { get; set; }
    public byte Level { get; set; } = 1;
    public bool Enraged { get; set; }
    public int TargetUnitId { get; set; }

    public bool Alive => Hp > 0f;
}

public sealed class SandboxShip
{
    public int Id { get; init; }
    public ushort KingdomId { get; set; }
    public ushort HomeCityId { get; set; }
    public ShipKind Kind { get; init; }
    public float X { get; set; }
    public float Y { get; set; }
    public float TargetX { get; set; }
    public float TargetY { get; set; }
    public float Hp { get; set; }
    public float MaxHp { get; set; }
    public int Passengers { get; set; }
    public bool CarryingSettlers { get; set; }
    public byte Era { get; set; }
    public AscensionPath Path { get; set; }

    public bool Alive => Hp > 0f;
}

public sealed class SandboxProjectile
{
    public int Id { get; init; }
    public ProjectileKind Kind { get; init; }
    public ushort SourceKingdomId { get; init; }
    public float StartX { get; init; }
    public float StartY { get; init; }
    public float TargetX { get; init; }
    public float TargetY { get; init; }
    public float Progress { get; set; }
    public uint ColorRgba { get; init; }
}

public sealed class FallingMeteor
{
    public int Id { get; init; }
    public float StartX { get; init; }
    public float StartY { get; init; }
    public float TargetX { get; init; }
    public float TargetY { get; init; }
    public float Progress { get; set; }
    public int Radius { get; init; }
}

public sealed class ActiveVolcano
{
    public int Id { get; init; }
    public int TileX { get; init; }
    public int TileY { get; init; }
    public float Cooldown { get; set; }
    public bool Active { get; set; } = true;
}

public sealed class RainCloudEntity
{
    public int Id { get; init; }
    public CloudKind Kind { get; init; }
    public float X { get; set; }
    public float Y { get; set; }
    public float Vx { get; set; }
    public float Vy { get; set; }
    public float Radius { get; init; }
    public float RemainingSeconds { get; set; }
}

public readonly record struct WarRecord(
    ushort KingdomA,
    ushort KingdomB,
    int StartedYear,
    int Casualties);

public readonly record struct BattleHotspot(
    float X,
    float Y,
    float Intensity,
    ushort KingdomA,
    ushort KingdomB);

public readonly record struct SandboxEvent(
    SandboxEventKind Kind,
    float X,
    float Y,
    float Magnitude,
    uint ColorRgba,
    string Label);

public readonly record struct BrushResult(
    bool Applied,
    int TilesAffected,
    int EntitiesAffected,
    string Feedback);

public readonly record struct WorldStats(
    int Year,
    int TotalHumans,
    int TotalAnimals,
    int ActiveTribes,
    int TotalBuildings,
    int BurningTiles,
    int InfectedUnits,
    int ActiveVolcanoes,
    int ActiveClouds,
    int ActiveKingdoms = 0,
    int ActiveWars = 0,
    int TotalSoldiers = 0,
    int ActiveShips = 0,
    int MaxEra = 0);
