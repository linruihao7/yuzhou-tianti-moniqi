# Phase 1 Contract: `Cosmos.Core.Sandbox` (`Core/Sandbox` ↔ `Client/Sandbox`)

This document is the single source of truth between the **Simulation Core (`Core/Sandbox/` + `Tests/SandboxTests/`, owned by Codex)** and the **Presentation/UI Client (`Client/Sandbox/`, owned by Main Coordinator)**.

- Target framework: `.NET 8.0`, C# 12, `<Nullable>enable</Nullable>`, `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`.
- Pure C# only inside `Core/Sandbox/` (zero `Godot` dependencies).
- Deterministic simulation driven by explicit seed (`ulong` splitmix/xoshiro internal RNG stream; never `System.Random.Shared`).
- Zero breaking edits to existing `Core/*.cs` files.

## 1. Namespace & Enums (`Core/Sandbox/SandboxTypes.cs`)

Namespace: `Cosmos.Core.Sandbox`

```csharp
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
    TimeQuake = 25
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
    Extinguish = 8
}

public enum BuildingKind : byte
{
    Campfire = 0,
    Tent = 1,
    Hut = 2,
    Farmhouse = 3,
    Granary = 4,
    Watchtower = 5,
    Workshop = 6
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
    InspirePulse = 14
}
```

## 2. Data Structures (`Core/Sandbox/SandboxTypes.cs`)

```csharp
public struct Tile
{
    public byte Height;          // 0..255; <95 water, >=95 land
    public TerrainKind Terrain;
    public byte Moisture;        // 0..255
    public sbyte Temperature;    // -50..120
    public byte Fire;            // 0..255 (>0 burning)
    public byte TreeDensity;     // 0..255 (>0 trees present)
    public OreKind Ore;
    public byte LavaHeat;        // 0..255
    public byte Freeze;          // 0..255 (>0 snow/ice cover)
    public ushort SettlementId;  // 0 = unclaimed
    public byte Plague;          // 0..255
    public byte Variant;         // 0..255 deterministic visual variation
    public bool IsWater => Height < SandboxWorld.SeaLevel && Terrain is TerrainKind.DeepWater or TerrainKind.ShallowWater;
    public bool IsWalkable => !IsWater && Terrain != TerrainKind.Lava && Terrain != TerrainKind.Mountain && Terrain != TerrainKind.SnowPeak;
}

public sealed class SandboxSettlement
{
    public ushort Id { get; init; }
    public string Name { get; set; } = "";
    public uint ColorRgba { get; set; } // 0xRRGGBBAA
    public int CenterX { get; set; }
    public int CenterY { get; set; }
    public int Era { get; set; }         // 0=原始部落, 1=农耕村落, 2=古典城邦
    public int StyleIndex { get; set; }  // 0..2 regional visual style
    public int Wood { get; set; }
    public int Stone { get; set; }
    public int Food { get; set; }
    public int Ore { get; set; }
    public int TechProgress { get; set; }
    public int Population { get; set; }
    public int TerritoryTiles { get; set; }
    public bool Alive { get; set; } = true;
}

public sealed class SandboxBuilding
{
    public int Id { get; init; }
    public ushort SettlementId { get; init; }
    public BuildingKind Kind { get; set; }
    public int TileX { get; init; }
    public int TileY { get; init; }
    public byte Level { get; set; } = 1; // 1..3
    public float Hp { get; set; }
    public float MaxHp { get; set; }
    public float BuildProgress { get; set; } // 0..1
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
    public sbyte Facing { get; set; } = 1; // -1 or +1
    public float AnimPhase { get; set; }
    public bool Alive => Hp > 0f;
}

public sealed class FallingMeteor
{
    public int Id { get; init; }
    public float StartX { get; init; }
    public float StartY { get; init; }
    public float TargetX { get; init; }
    public float TargetY { get; init; }
    public float Progress { get; set; } // 0..1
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
    int ActiveClouds);
```

## 3. `SandboxWorld` Public API (`Core/Sandbox/SandboxWorld.cs`)

```csharp
public sealed class SandboxWorld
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

    public SandboxWorld(int width = DefaultWidth, int height = DefaultHeight);
    public void Generate(int seed, MapTemplate template = MapTemplate.Continents, bool spawnStarterTribes = true);
    public bool InBounds(int x, int y);
    public ref readonly Tile GetTile(int x, int y);
    public ReadOnlySpan<Tile> TilesSpan { get; }

    public BrushResult ApplyBrush(GodPower power, int centerX, int centerY, int radius, bool isStrokeContinuation = false);
    public void Step(float realDeltaSeconds);
    public void StepSimulation(float simDeltaSeconds);

    public IReadOnlyList<SandboxSettlement> Settlements { get; }
    public IReadOnlyList<SandboxBuilding> Buildings { get; }
    public IReadOnlyList<SandboxUnit> Units { get; }
    public IReadOnlyList<FallingMeteor> Meteors { get; }
    public IReadOnlyList<ActiveVolcano> Volcanoes { get; }
    public IReadOnlyList<RainCloudEntity> Clouds { get; }

    public WorldStats GetStats();
    public SandboxUnit? PickUnit(float tileX, float tileY, float maxRadius = 2.5f);
    public SandboxSettlement? PickSettlement(int tileX, int tileY);
    public SandboxBuilding? PickBuilding(int tileX, int tileY);

    public int ConsumeDirtyChunks(List<(int Cx, int Cy)> destination);
    public void MarkAllChunksDirty();
    public int DrainEvents(List<SandboxEvent> destination);
}
```

## 4. Behavioral Rules & Hard Invariants

1. **Chunk dirty tracking**: EVERY mutation to any tile MUST mark its `(x / ChunkSize, y / ChunkSize)` chunk dirty. `Generate()` marks all chunks dirty.
2. **Lava + Water = Obsidian**: Whenever lava flows into or is painted over water (`DeepWater` / `ShallowWater`), or water/rain cools hot lava significantly, the tile converts to `Obsidian` (raising height to at least `SeaLevel + 6`), emits `LavaObsidian`, and extinguishes fire.
3. **Fire physics**: Fire spreads probabilistically to flammable neighbors (`Forest`, `Grassland`, `Plains`, `Farmland`, or tiles with `TreeDensity > 0` / wooden buildings), burns trees/buildings, leaves `Scorched` terrain, and is immediately extinguished by `RainCloud`, water, or `ColdSnap`.
4. **Meteor**: `ApplyBrush(GodPower.Meteor, ...)` spawns a `FallingMeteor` (rate-limited when `isStrokeContinuation` is true so holding mouse doesn't spam 60 meteors/sec — e.g., ignore if already spawned within 0.25s or only launch on fresh press / sparse ticks) and emits `MeteorLaunch`. When `Progress >= 1f`, impact carves a depressed `Crater` core (`Height` lowered, rim slightly raised), places hot `Lava` in the center, ignites surrounding ring, damages/pushes nearby units & buildings, and emits `MeteorImpact`.
5. **Lightning**: Instant strike at `(centerX, centerY)`: chars center tile, ignites adjacent flammable tiles, damages/knocks back nearby units & buildings, can fuse `Sand` into `OreKind.Crystal` or `OreKind.Iron` with small chance, emits `LightningStrike`.
6. **Volcano**: `ApplyBrush(GodPower.Volcano, ...)` builds a volcanic cone (`Mountain` rim + `Lava` vent at center), registers an `ActiveVolcano` (avoiding duplicates within 5 tiles), and emits `VolcanoCreated`. Every few simulation seconds, active volcanoes erupt: spewing lava onto adjacent lower/rim tiles, igniting nearby trees, and emitting `VolcanoErupt`. `Demolish` removes volcanoes in radius.
7. **Tribes, Buildings & Units**:
   - `SpawnTribe`: Finds walkable land near `(centerX, centerY)`. If no alive settlement within 18 tiles, founds a new `SandboxSettlement` with a Chinese tribe name & vibrant distinct `ColorRgba`, places a `Campfire`, claims nearby walkable tiles (`SettlementId`), spawns 5–7 `Human` settlers, emits `TribeFounded`. If within 18 tiles of an existing settlement, reinforces it with 2–3 settlers.
   - Humans gather wood/food/ore, construct `Tent` → `Hut` → `Farmhouse` → `Granary` → `Watchtower` → `Workshop` on owned walkable land, farm nearby plains into `Farmland`, flee from lava/fire/wolves, extinguish fires on settlement buildings, reproduce when `Food >= 18` and population below housing cap (and global unit cap <= 600 for smooth performance), and advance `Era` (`0 → 1 → 2`) as buildings/tech accumulate (emitting `EraUp`).
   - `InspireSpark` boosts nearby settlement `TechProgress` & building levels, emitting `InspirePulse`.
   - `BlessUnit` sets `Blessed = true`, restores full HP, cures `Infected`, emits `UnitBlessed`.
   - `Plague` infects nearby units & leaves tile plague residue; infected units lose HP slowly and can infect adjacent units; `BlessUnit`, `RainCloud`, or `FertileBloom` cures infection and cleans tile plague.
   - `TimeQuake` applies outward radial knockback (`Vx, Vy`) to units in radius and creates subtle height ripples, emitting `QuakeWave`.
8. **Entity & Performance Caps**:
   - Soft caps to guarantee smooth >120 FPS even under heavy player spamming: max 600 units, max 400 buildings, max 32 settlements, max 24 volcanoes, max 24 rain clouds, max 16 simultaneous falling meteors.
   - Zero NaN/Infinity coordinates; all unit positions strictly clamped within `[0.5f, Width - 0.5f]` and `[0.5f, Height - 0.5f]`.
   - `Step(dt)` safely clamps `realDeltaSeconds` (e.g., `<= 0.1f`) and handles `Paused` / `TimeScale` (`0..8f`).
9. **Determinism**: Two `SandboxWorld` instances with the same `Seed`, `Template`, brush commands, and step sequence MUST produce identical `WorldStats` and tile states.
