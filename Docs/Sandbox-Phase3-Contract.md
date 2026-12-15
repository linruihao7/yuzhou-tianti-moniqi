# 阶段三接口契约：3D 自由星系创世 + 地表太空无缝联动

- **命名空间**：`Cosmos.Core.Sandbox`
- **目标**：在纯 C# 层新增确定性 3D 星系模拟内核（`SpaceTypes.cs`、`SpaceSystem.cs`），与现有 2D 地表世界 `SandboxWorld` 实时双向联动，支撑 Godot 4 前端（`SandboxSpaceView.cs`、`SandboxSpaceHud.cs`）无缝在「2D 地表」与「3D 星系」之间自由切换与“搞事”。
- **硬约束**：
  - 零 Godot 依赖、零静态全局可变状态、全确定性 SplitMix64（独立 `ulong` 状态）。
  - `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`，.NET 8 / C# 12，0 警告 0 错误。
  - 所有 Phase 1 + Phase 2 公开 API 与 406 万断言测试 100% 保持兼容！

---

## 一、核心枚举与数据结构 (`Core/Sandbox/SpaceTypes.cs`)

```csharp
namespace Cosmos.Core.Sandbox;

public enum StarSystemPreset : byte
{
    SingleStar = 0,       // 经典恒星系：中央黄矮星 + 炙热内行星 + 母星(带卫星) + 气态环星 + 外围冰星 + 小行星带
    BinaryStars = 1,      // 双星系统：互相绕转的蓝/橙双恒星 + 宜居母星 + 岩石/气态行星
    BlackHoleSystem = 2,  // 黑洞奇点系：中央吸积黑洞 + 伴生恒星 + 母星 + 濒危行星
    EmptyVoid = 3         // 纯空宇宙画布：仅留母星，完全由玩家自由安放恒星/行星/黑洞
}

public enum CelestialKind : byte
{
    Star = 0,
    HomePlanet = 1,       // 对应 2D SandboxWorld 的母星（Id 固定为 1）
    RockyPlanet = 2,
    GasGiant = 3,
    IceWorld = 4,
    Moon = 5,
    BlackHole = 6,
    NebulaRemnant = 7     // 超新星爆发后残余星云核
}

public enum SpaceCraftKind : byte
{
    Station = 0,          // 轨道空间站 / 船坞（对应 Blender DYard / DWheel_1）
    ColonyArk = 1,        // 跨星殖民方舟（对应 Blender FLiner_0）
    Warship = 2,          // 太空主力战舰（对应 Blender FCarrier_0）
    Harvester = 3         // 轨道采矿/侦察舰（对应 Blender FShuttle_0 / FScanner_0）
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
    public int Id { get; init; }                  // 1-based; HomePlanet is always 1 when present
    public string Name { get; set; } = "";
    public CelestialKind Kind { get; set; }
    public bool Alive { get; set; } = true;

    // 3D position & velocity (XZ is primary ecliptic plane, Y is subtle orbital inclination)
    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }
    public float Vx { get; set; }
    public float Vy { get; set; }
    public float Vz { get; set; }

    public float Mass { get; set; }               // Gravitational parameter
    public float Radius { get; set; }             // Visual & collision radius in space units
    public float SpinAngle { get; set; }
    public float SpinSpeed { get; set; }
    public float Temperature { get; set; }        // Kelvin-ish / surface visual temp (e.g. 288 habitable, 5800 star)
    public uint ColorRgba { get; set; }
    public uint SecondaryColorRgba { get; set; }  // Ring / atmosphere / corona tint
    public bool HasRings { get; set; }
    public bool HasDysonRing { get; set; }        // Star megastructure

    // Colony / Civilization ownership (HomePlanet reflects dominant surface kingdom; other planets can be colonized!)
    public ushort OwnerKingdomId { get; set; }
    public AscensionPath OwnerPath { get; set; }
    public uint OwnerColorRgba { get; set; }
    public int ColonyPopulation { get; set; }
    public int ColonyLevel { get; set; }          // 0 = uncolonized, 1..5 = outpost -> starforge world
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
    public bool Rogue { get; set; }               // Player-hurled flaming impactor
    public int TargetBodyId { get; set; }         // Optional homing assist for player ThrowAsteroid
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

    public int HostBodyId { get; set; }           // Orbiting station host or launch origin
    public int TargetBodyId { get; set; }         // Destination planet for ColonyArk / Warship / Harvester
    public int TargetCraftId { get; set; }
    public float OrbitAngle { get; set; }
    public float OrbitRadius { get; set; }
    public float CargoOre { get; set; }
}

public readonly record struct SpaceBeam(
    float FromX, float FromY, float FromZ,
    float ToX, float ToY, float ToZ,
    uint ColorRgba,
    float Width,
    float Life,
    float MaxLife,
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
```

---

## 二、3D 星系模拟内核 (`Core/Sandbox/SpaceSystem.cs`)

### 1. 常量与硬上限
- `public const int BodyCap = 48;`
- `public const int AsteroidCap = 120;`
- `public const int SpaceCraftCap = 64;`
- `public const int SpaceBeamCap = 48;`
- `public const float WorldExtent = 180f;` (空间坐标柔和边界，超出 `240f` 的逃逸小行星清除，行星柔和限制以防数值溢出)
- `public const float GravityG = 12.0f;` (星系引力常数，尺度清晰：恒星质量 ~`80..150`，母星轨道半径 ~`38`，轨道周期约 ~`45..60` 模拟秒，观赏性极佳！)
- `public const float FixedDelta = 0.05f;` (固定 20Hz，与 `SandboxWorld` 一致)

### 2. 公开属性与只读集合
```csharp
public sealed class SpaceSystem
{
    public int Seed { get; private set; }
    public StarSystemPreset Preset { get; private set; }
    public double ElapsedSeconds { get; private set; }
    public float HomePlanetFlux { get; private set; } = 1.0f; // 1.0 = 宜居，>1.75 酷热，<0.42 严寒

    public IReadOnlyList<CelestialBody> Bodies { get; }
    public IReadOnlyList<SpaceAsteroid> Asteroids { get; }
    public IReadOnlyList<SpaceCraft> Crafts { get; }
    public IReadOnlyList<SpaceBeam> Beams { get; }
```

### 3. 核心公开方法
1. **`public void Generate(int seed, StarSystemPreset preset = StarSystemPreset.SingleStar)`**
   - 清空全部状态，重置 SplitMix64 RNG，按预设生成 3D 星系：
     - 除 `EmptyVoid` 外均有稳定轨道的中央恒星（或双星 / 黑洞+伴星）。
     - **所有预设都生成 `Id = 1` 的 `HomePlanet`（母星，半径 `2.8f`，初始处于舒适宜居轨道，如 `r = 38f`）**，带正确切向圆轨道初速度 `v = sqrt(G * M_star / r)`，确保开局稳定优雅公转！
     - `SingleStar`：中央黄矮星 (`r=7.2f, M=120`) + 灼热内岩星 (`r=1.7f, dist=20`) + **母星** (`r=2.8f, dist=38`) + 母星月球 (`r=0.9f`) + 外围红岩星 (`r=2.2f, dist=56`) + 发光星环气态巨星 (`r=4.6f, dist=82, HasRings=true`) + 外环冰封星 (`r=2.3f, dist=110`) + 约 36 颗环形小行星带（`dist=66..73`）。
     - `BinaryStars`：双恒星互绕 + 母星绕双星质心大轨道 (`dist=52`) + 2 颗伴星 + 气态巨星。
     - `BlackHoleSystem`：中央吸积黑洞 (`M=155, r=4.2f`) + 绕转蓝巨星 + 母星 + 2 颗行星 + 密集小行星碎片环。
     - `EmptyVoid`：仅在 `(0, 0, 0)` 放置母星（静止），让玩家随手从零搭建恒星系！
2. **`public void Step(float simDeltaSeconds, SandboxWorld? surface = null)`**
   - 固定 20Hz 累加步进（非法 `NaN/Infinity/<=0` 直接忽略）。
   - 每步执行：
     - **N-Body 柔和引力积分**（恒星与黑洞为主引力源，行星之间也受柔和引力扰动，带 `softening = 1.6f` 与最大速度上限 `60f` 防止任何数值爆炸）。
     - **天体碰撞与黑洞吞噬**：
       - 黑洞吞噬进入 `bh.Radius * 1.45f` 的其他天体（增长质量、发射 `BodyDevoured`）或小行星。
       - 两颗非恒星天体碰撞：较大天体吸收质量、较小天体碎裂（若撞击到 `HomePlanet` 且 `surface != null`，在地表触发 2~3 处真实 `GodPower.Meteor` 陨石轰击！）。
       - 小行星撞击行星：发射 `PlanetImpact`，若撞击 `HomePlanet` 且 `surface != null`，在地表随机陆地触发真实 `GodPower.Meteor`！
     - **地表 → 太空同步 (`SyncSurfaceToSpace`)**：
       - 扫描 `surface.Kingdoms`：凡存活且 `Era >= 7` 或拥有存活 `BuildingKind.Launchpad` 的王国均为太空文明！
       - 更新 `HomePlanet` 的 `OwnerKingdomId / OwnerPath / OwnerColorRgba`（取最强的太空文明或人口最多王国）。
       - 每个太空文明自动在母星轨道建造 1 座 `SpaceCraftKind.Station`（发射 `StationBuilt`），并周期性从母星发射 `ColonyArk`（奔赴未殖民行星建立殖民地，`PlanetColonized`）、`Warship`（巡航或在王国处于战争状态 `surface.AreAtWar` 时主动跨星猎杀敌舰/轰炸敌方殖民地，生成 `SpaceBeam` 与 `SpaceBattle`）、`Harvester`（开采小行星带，返航母星为对应王国补充 `Ore` 与 `TechProgress`！）。
       - 每座太空殖民地与戴森光环每 5 秒为所属王国在地表回传矿石与科技收益（直接叠加至其首府城池 `Ore` 及王国 `TechProgress` — 注意通过公开安全入口或 `SandboxWorld` 辅助方法执行！）。
     - **太空 → 地表气候反馈 (`SyncSpaceToSurface`)**：
       - 根据 `HomePlanet` 到最近恒星（或所有活恒星总辐射）的距离计算 `HomePlanetFlux`（初始轨道基准 ≈ `1.0f`）。
       - 若 `HomePlanetFlux > 1.75f`：每 3 秒在 `surface` 施加一轮 `GodPower.HeatWave`（并偶尔触发 `ClimateShift` 公告 `"母星逼近恒星，地表陷入酷热！"`）。
       - 若 `HomePlanetFlux < 0.42f`：每 3 秒在 `surface` 施加一轮 `GodPower.ColdSnap`（公告 `"母星远离恒星，冰河纪元降临！"`）。
3. **`public SpacePowerResult ApplyPower(SpacePower power, float x, float y, float z, float vx = 0f, float vy = 0f, float vz = 0f, SandboxWorld? surface = null)`**
   - 所有 16 种 `SpacePower` 的即时响应入口：
     - `SpawnStar` / `SpawnRockyPlanet` / `SpawnGasGiant` / `SpawnIceWorld` / `SpawnBlackHole`：在 `(x, y, z)` 生成天体；若 `vx==0 && vz==0` 且场景中存在更大引力源（恒星/黑洞），自动赋予精确切向圆轨道速度让新行星立刻优雅绕转！（若玩家拖拽传入了初速度 `(vx, vy, vz)`，直接使用玩家甩出的速度！）
     - `SpawnAsteroidBelt`：围绕最近恒星（或点击点）在当前半径环带生成 18~24 颗绕转小行星（受 `AsteroidCap` 限制）。
     - `SpawnSpaceStation` / `SpawnSpaceFleet` / `LaunchColonyArk`：优先归属地表最强太空王国（若地表尚未进入时代 7，则直接归属人口最多的存活王国，确保玩家在 3D 太空随时能爽玩舰队和殖民！若地表无王国，使用默认星联配色）。
     - `ThrowAsteroid`：发射一颗带火焰尾迹的 `Rogue=true` 小行星飞向最近点击行星（或沿拖拽方向）。
     - `SolarFlare`：令最近恒星爆发耀斑（发射 `SolarFlareBurst` + 径向光束；若 `HomePlanet` 存活且 `surface != null`，立即对母星地表施加多处 `HeatWave` 与 `Wildfire`！）。
     - `OrbitalStrike`：对点击点最近的行星发射高能轨道光束（`IsOrbitalStrike=true`）；若目标是 `HomePlanet` 且 `surface != null`，直接在 2D 地表触发真实 `Meteor` + `Lightning` 轰击并留坑起火！若目标是敌方殖民地，直接重创其防御并降级/摧毁殖民地！
     - `TriggerSupernova`：将最近恒星引爆为 `NebulaRemnant`（发射 `SupernovaBlast`），释放强径向冲击波推开附近行星轨道！
     - `GravityPulse`：在 `(x, y, z)` 释放引力震荡波，剧烈扰动周围行星与小行星轨道速度！
     - `BuildDysonRing`：为最近恒星套上璀璨戴森光环（`HasDysonRing = true`，发射 `DysonCompleted`），大幅提升全星系科技与殖民产出！
     - `OrbitalSupply`：向母星（或最近殖民行星）空投星际资源舱（发射 `SupplyDropped`；若目标是母星且 `surface != null`，直接在 2D 地表撒下 `SprinkleOre` + `InspireSpark` + `BlessUnit`，快速助推地表王国冲向太空纪元！）。
4. **辅助查询接口**：
   - `public CelestialBody? GetBody(int id)`
   - `public CelestialBody? HomePlanet => GetBody(1) is { Alive: true, Kind: CelestialKind.HomePlanet } b ? b : null;`
   - `public CelestialBody? PickBody(float x, float y, float z, float maxRadius = 8f)`
   - `public SpaceCraft? PickCraft(float x, float y, float z, float maxRadius = 6f)`
   - `public int DrainEvents(List<SpaceEvent> destination)`
   - `public SpaceStats GetStats()`

---

## 三、对 `SandboxWorld` 的最小兼容扩展

在 `Core/Sandbox/SandboxWorld.cs`（不破坏任何现有方法签名与确定性）仅新增 1 个轻量化公开联动入口供 `SpaceSystem` 调用：
- `public bool DeliverSpaceTribute(ushort kingdomId, int bonusOre, int bonusTech)`：向指定存活王国的首府城池补充矿石并推进科技进度（含上限保护与同步 `SyncKingdomCities`）。

---

## 四、测试与性能硬指标 (`Tests/SandboxTests/Program.cs`)
- 新增 Phase 3 自动化回归与压力测试：
  1. `SpacePresetsAndOrbits`: 4 种星系预设均能稳定生成并运行 400 Tick 无飞出/无 NaN，母星公转轨迹闭合平滑。
  2. `SpacePowersAll16`: 16 种 `SpacePower` 全覆盖，黑洞吞噬、小行星撞击、戴森光环、超新星爆发、引力震荡均有可验证状态变化与事件。
  3. `SpaceSurfaceBidirectionalBridge`: Era 7 地表王国自动发射空间站/殖民方舟/战舰；殖民地回传矿石/科技提升地表王国数据；`OrbitalStrike` / `ThrowAsteroid` 撞击母星真实在地表产生陨石坑与火灾；`OrbitalSupply` 真实推进地表科技；母星过热/过冷真实改变地表温度！
  4. `SpaceDeterminism`: 相同种子 + 相同 `SpacePower` 操作序列两份实例逐字节序列化一致。
  5. `SpaceStress2000Ticks`: 2,000 Tick 满载多黑洞+超新星+小行星带+多舰队激战压测，所有上限严格遵守（`Bodies <= 48`, `Asteroids <= 120`, `Crafts <= 64`, `Beams <= 48`），零 NaN/Infinity，单步 `< 1 ms`。
