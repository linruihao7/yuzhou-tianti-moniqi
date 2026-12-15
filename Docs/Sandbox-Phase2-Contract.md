# Phase 2 Contract: Multi-Kingdom Expansion, Real-Time War, Naval Invasions, Rebellions & 8-Era × 6-Ascension Differentiation

This contract cleanly extends `Docs/Sandbox-Phase1-Contract.md` inside namespace `Cosmos.Core.Sandbox`.
- Target framework: `.NET 8.0`, C# 12, `<Nullable>enable</Nullable>`, `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`.
- Pure C# only inside `Core/Sandbox/`. Strictly deterministic via world-local SplitMix64 RNG.
- Preserve all Phase 1 behavior & invariants (every Phase 1 test must continue passing or be strictly upgraded without weakening any check).

## 1. New & Extended Enums (`Core/Sandbox/SandboxTypes.cs`)

### Extended `GodPower` (append values 26..35, total = 36)
```csharp
    // Phase 2 — Diplomacy, War & Chaos (Civilization category)
    TriggerWar = 26,
    EnforcePeace = 27,
    InciteRebellion = 28,
    RageCurse = 29,
    SpawnArmy = 35,
    // Phase 2 — Ascension Catalysts (Miracle category)
    SeedMechanical = 30,
    SeedPsionic = 31,
    SeedGenetic = 32,
    SeedDigital = 33,
    SeedEcological = 34,
```
(Exact numeric values: `TriggerWar = 26`, `EnforcePeace = 27`, `InciteRebellion = 28`, `RageCurse = 29`, `SeedMechanical = 30`, `SeedPsionic = 31`, `SeedGenetic = 32`, `SeedDigital = 33`, `SeedEcological = 34`, `SpawnArmy = 35`.)

### Extended `BuildingKind` (append values 7..11, total = 12)
```csharp
    Barracks = 7,
    Harbor = 8,
    Academy = 9,
    Monolith = 10,
    Launchpad = 11
```

### Extended `UnitTask` (append values 9..12)
```csharp
    March = 9,
    Fight = 10,
    Settle = 11,
    BoardShip = 12
```

### Extended `SandboxEventKind` (append values 15..24)
```csharp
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
```

### New Phase 2 Enums
```csharp
public enum AscensionPath : byte
{
    Conventional = 0, // 常规军工
    Mechanical = 1,   // 机械飞升
    Psionic = 2,      // 灵能飞升
    Genetic = 3,      // 基因飞升
    Digital = 4,      // 数字飞升
    Ecological = 5    // 生态共生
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
```

## 2. Extended & New Data Models (`Core/Sandbox/SandboxTypes.cs`)

### `SandboxKingdom` (New Nation/Empire entity)
```csharp
public sealed class SandboxKingdom
{
    public ushort Id { get; init; }
    public string Name { get; set; } = "";
    public uint ColorRgba { get; set; }
    public ushort CapitalCityId { get; set; }
    public int Era { get; set; } // 0..7: 原始部落, 农耕村落, 古典城邦, 中世纪王国, 工业帝国, 现代联邦, 未来巨城, 太空纪元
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
```

### Extended `SandboxSettlement` (now represents a City belonging to a `SandboxKingdom`)
Keep ALL Phase 1 properties unchanged AND add:
```csharp
    public ushort KingdomId { get; set; }
    public bool IsCapital { get; set; }
    public int Soldiers { get; set; }
    public float CaptureProgress { get; set; }     // 0..1 when enemy soldiers hold city center
    public ushort CapturingKingdomId { get; set; }
```
Note: `Settlement.ColorRgba` and `Settlement.Era` MUST stay synchronized with its owning `SandboxKingdom` (`ColorRgba` and `Era`), so territory rendering and existing Phase 1 code work seamlessly and automatically change color upon city conquest or rebellion!

### Extended `SandboxUnit`
Keep ALL Phase 1 properties unchanged AND add:
```csharp
    public ushort KingdomId { get; set; }
    public UnitRole Role { get; set; } = UnitRole.Civilian;
    public float AttackDamage { get; set; } = 8f;
    public float AttackRange { get; set; } = 1.6f;
    public float AttackCooldown { get; set; }
    public int Kills { get; set; }
    public byte Level { get; set; } = 1; // 1..5
    public bool Enraged { get; set; }
    public int TargetUnitId { get; set; }
```

### New `SandboxShip`
```csharp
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
    public int Passengers { get; set; } // Count of soldiers/settlers carried aboard
    public bool CarryingSettlers { get; set; }
    public byte Era { get; set; }
    public AscensionPath Path { get; set; }
    public bool Alive => Hp > 0f;
}
```

### New `SandboxProjectile` (real-time visible combat shots)
```csharp
public sealed class SandboxProjectile
{
    public int Id { get; init; }
    public ProjectileKind Kind { get; init; }
    public ushort SourceKingdomId { get; init; }
    public float StartX { get; init; }
    public float StartY { get; init; }
    public float TargetX { get; init; }
    public float TargetY { get; init; }
    public float Progress { get; set; } // 0..1
    public uint ColorRgba { get; init; }
}
```

### New `WarRecord` & `BattleHotspot`
```csharp
public readonly record struct WarRecord(ushort KingdomA, ushort KingdomB, int StartedYear, int Casualties);

public readonly record struct BattleHotspot(float X, float Y, float Intensity, ushort KingdomA, ushort KingdomB);
```

### Extended `WorldStats`
Add Phase 2 fields WITH default values (`= 0`) at the end so Phase 1 tuple/constructor calls keep working cleanly, or update both cleanly:
```csharp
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
```

## 3. New Public API on `SandboxWorld` (`Core/Sandbox/SandboxWorld.cs`)

Keep ALL Phase 1 members intact AND add:
```csharp
    public IReadOnlyList<SandboxKingdom> Kingdoms { get; }
    public IReadOnlyList<SandboxShip> Ships { get; }
    public IReadOnlyList<SandboxProjectile> Projectiles { get; }
    public IReadOnlyList<WarRecord> ActiveWars { get; }
    public IReadOnlyList<BattleHotspot> BattleHotspots { get; }

    public SandboxKingdom? GetKingdom(ushort kingdomId);
    public SandboxKingdom? PickKingdom(int tileX, int tileY);
    public bool AreAtWar(ushort kingdomA, ushort kingdomB);
    public bool AreAllied(ushort kingdomA, ushort kingdomB);
    public IReadOnlyList<ushort> GetEnemies(ushort kingdomId);
    public IReadOnlyList<ushort> GetAllies(ushort kingdomId);

    // Direct Diplomacy controls (also callable from UI Inspect Card!)
    public bool DeclareWar(ushort kingdomA, ushort kingdomB);
    public bool MakePeace(ushort kingdomA, ushort kingdomB);
    public bool TriggerCityRebellion(ushort cityId);
```

## 4. Phase 2 Gameplay Mechanics & Hard Invariants

1. **8 Eras (`0..7`) & 6 Sci-Fi Ascension Paths**:
   - Era milestones:
     - `0`: 原始部落 (start)
     - `1`: 农耕村落 (`>= 3` buildings, `TechProgress >= 35`)
     - `2`: 古典城邦 (`>= 6` buildings, `TechProgress >= 85`)
     - `3`: 中世纪王国 (`TechProgress >= 150`)
     - `4`: 工业帝国 (`TechProgress >= 230`)
     - `5`: 现代联邦 (`TechProgress >= 320`)
     - `6`: 未来巨城 (`TechProgress >= 430`)
     - `7`: 太空纪元 (`TechProgress >= 560` — unlocks `Launchpad` building!)
   - **Ascension Differentiation**:
     - Each kingdom tracks affinity across the 5 non-conventional paths (`Mechanical`, `Psionic`, `Genetic`, `Digital`, `Ecological`).
     - When a kingdom reaches `Era >= 3` and has sufficient affinity (either catalyzed by player `Seed*` brushes OR naturally accumulated from biome/events/random seed — e.g. mountain/ore -> Mechanical, crystal/lightning -> Psionic, lush forest/water -> Ecological, large pop/plague survival -> Genetic, high academy tech -> Digital), it awakens its `AscensionPath` (`Ascended = true`) and emits `SandboxEventKind.AscensionAwakened`!
     - Player `SeedMechanical/SeedPsionic/SeedGenetic/SeedDigital/SeedEcological` brushes immediately set/boost that kingdom's affinity, advance `TechProgress += 60`, awaken the chosen path (or shift immediately if `Era >= 2`), and emit `AscensionAwakened` (or `InspirePulse` if Era < 2 while locking path direction)!
     - **Path Gameplay Bonuses**:
       - `Mechanical`: Soldiers upgrade to `Mech` (high HP `190`, high laser damage `24`, immune to `Plague`!).
       - `Psionic`: Soldiers upgrade to `Psion` (long-range `6.5` tile violet lightning bolts, AOE stun/knockback, fast shield regen!).
       - `Genetic`: Soldiers upgrade to `BioBeast` (fast HP regeneration `3.5/s`, high melee damage, faster population birth rate!).
       - `Digital`: Soldiers upgrade to `Drone` (fast movement speed `3.2`, rapid plasma fire, +50% kingdom tech speed!).
       - `Ecological`: Soldiers upgrade to `Guardian` (purifies nearby scorched/plague tiles into lush grass/trees as they walk, heals nearby allies!).
       - `Conventional`: Strong `Warrior` (balanced HP `140`, ranged shells at Era >= 4, cheaper barracks & warships!).

2. **Multi-City Colonization & Harbors / Naval Ships**:
   - Cities near water (`ShallowWater` / `DeepWater` within 2 tiles of owned territory) can construct a `BuildingKind.Harbor` on a coastal walkable tile.
   - Kingdoms with `Population >= 14` and `< 4` cities (global city cap `<= 48`, kingdom cap `<= 32`) periodically dispatch a `UnitRole.Settler` overland (or a `Transport` ship with `CarryingSettlers = true` across water!) to unclaimed walkable land `>= 18` tiles from existing cities to found a **colony city** belonging to the same `KingdomId`, emitting `CityFounded`!
   - When at war with an overseas kingdom (no easy overland walk or separated by water), a coastal city with a `Harbor` spawns a `Transport` or `Warship` (global ship cap `<= 32`), loads soldiers, sails across water tiles to the enemy coastline, and disembarks soldiers onto enemy beaches (`ShipLaunched`)! `Warship`s also fire shells/lasers at enemy coastal targets & enemy ships!

3. **Real-Time War, Diplomacy, Siege & Conquest**:
   - **Autonomous Diplomacy**: Kingdoms periodically evaluate neighbors. `Aggressive` kingdoms or bordering rivals with territorial tension may declare war (`DeclareWar` -> emits `WarDeclared`). Long wars with heavy exhaustion may sign peace (`MakePeace` -> emits `PeaceSigned`). Non-hostile neighbors can form alliances (`AreAllied`).
   - **God Power Interventions**:
     - `TriggerWar`: Picks the kingdom nearest `(centerX, centerY)` (within 36 tiles) and declares war on its nearest alive non-war rival kingdom!
     - `EnforcePeace`: Ends all active wars involving kingdoms with cities/units in radius (or nearest kingdom within 36 tiles) and emits `PeaceSigned`.
     - `InciteRebellion`: Finds a city within 28 tiles of `(centerX, centerY)`. If the kingdom has multiple cities, the chosen city breaks away into a brand-new `SandboxKingdom` with a fresh color & name and declares war on its former sovereign (`RebellionStarted`)! If the kingdom only has 1 city with `>= 6` population, half its territory/settlers split off at the city's edge into a rebel rival kingdom and immediately clash!
     - `RageCurse`: Marks units in radius `Enraged = true`, buffs their damage (`+50%`), causes them to aggressively attack ANY nearby unit (even same kingdom!), emits `RageTriggered`.
     - `SpawnArmy`: Finds nearest alive kingdom within 36 tiles (or creates a new tribe if none exists) and spawns 5–6 combat units matching that kingdom's `AscensionPath` & `Era`!
   - **Active Combat & City Capture**:
     - Cities with `Barracks` (or during wartime) recruit a fraction of their humans (~35–50%) into military roles (`Warrior` or ascension specialist).
     - Soldiers march (`UnitTask.March`) toward enemy cities/units, engage in melee or ranged combat (`UnitTask.Fight`), spawn visible `SandboxProjectile`s (cap `<= 80`), deal damage, gain `Kills` & `Level (1..5)`, and record `BattleHotspot`s (auto-decaying over 2s for UI crossed-swords icons!).
     - When enemy soldiers outnumber defenders near an enemy city center (`<= 6` tiles), `CaptureProgress` rises; at `>= 1.0f`, the city switches `KingdomId`, `ColorRgba`, and surviving civilian affiliation to the conquering kingdom (`CityCaptured`)! If a kingdom loses its last city & soldiers, `Alive = false` (`KingdomFallen`).

4. **Strict Invariants & Performance**:
   - Caps: `UnitCap = 600`, `BuildingCap = 450`, `CityCap = 48`, `KingdomCap = 32`, `ShipCap = 32`, `ProjectileCap = 80`, `VolcanoCap = 24`, `CloudCap = 24`, `MeteorCap = 16`.
   - Every `SandboxSettlement.KingdomId` MUST reference an existing `SandboxKingdom` (`Id == KingdomId`). Every alive city's `ColorRgba` and `Era` MUST match its kingdom.
   - Zero NaN/Infinity coordinates; all units, ships, projectiles strictly inside world bounds.
   - Deterministic replay MUST remain 100% bit-for-bit identical across runs even with active multi-kingdom wars, ships, rebellions, and projectiles.
   - 2,000-tick saturated war + disaster stress test MUST stay fast (`< 8.33 ms/step`, targeting `< 1.0 ms/step`).
