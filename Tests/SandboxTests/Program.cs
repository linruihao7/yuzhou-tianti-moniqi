#if SANDBOX_TESTS
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using Cosmos.Core.Sandbox;
using static Cosmos.Core.Sandbox.GodPower;
using static Cosmos.Core.Sandbox.SandboxEventKind;

namespace Cosmos.SandboxTests;

internal static class Program
{
    private static int assertions;

    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
        assertions++;
    }

    private static int Main()
    {
        try
        {
            var total = Stopwatch.StartNew();
            Maps();
            Clocks();
            Determinism();
            Brushes();
            Disasters();
            Tribes();
            KingdomsAndColonization();
            DiplomacyAndWars();
            LandCombatAndConquest();
            NavalAndHarbors();
            RebellionAndRage();
            ErasAndAscensions();
            Phase2Determinism();
            Stress();
            Phase2WarStress();
            assertions += SpaceTests.RunAll();
            Console.WriteLine($"PASS {assertions:N0} checks in {total.Elapsed.TotalSeconds:F3}s");
            return 0;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(e);
            return 1;
        }
    }

    private static SandboxWorld Field(int width = 65, int height = 49)
    {
        var w = new SandboxWorld(width, height);
        w.Generate(-123, MapTemplate.BlankOcean, false);
        w.ApplyBrush(PaintGrass, width / 2, height / 2, Math.Max(width, height));
        return w;
    }

    private static List<SandboxEvent> Events(SandboxWorld w)
    {
        List<SandboxEvent> events = [];
        Check(w.DrainEvents(events) == events.Count, "event count");
        return events;
    }

    private static bool Has(SandboxWorld w, SandboxEventKind kind) =>
        Events(w).Any(e => e.Kind == kind);

    private static bool Soldier(SandboxUnit u) =>
        u.Role is UnitRole.Warrior or UnitRole.Mech or UnitRole.Psion or
            UnitRole.BioBeast or UnitRole.Drone or UnitRole.Guardian;

    private static SandboxSettlement Found(SandboxWorld w, int x, int y)
    {
        int before = w.Settlements.Count;
        Check(w.ApplyBrush(SpawnTribe, x, y, 1).Applied, "tribe brush");
        Check(w.Settlements.Count == before + 1, "new city expected");
        var s = w.Settlements[^1];
        Check(s.IsCapital && s.KingdomId != 0 && w.GetKingdom(s.KingdomId)?.CapitalCityId == s.Id,
            "capital registration");
        return s;
    }

    private static void Supply(SandboxSettlement s)
    {
        s.Wood = 500;
        s.Stone = 500;
        s.Food = 500;
        s.Ore = 100;
    }

    private static void Reinforce(SandboxWorld w, SandboxSettlement s, int population)
    {
        for (int i = 0; i < 40 && s.Population < population; i++)
            Check(w.ApplyBrush(SpawnSettlers, s.CenterX, s.CenterY, 1).Applied, "reinforcement");
        Check(s.Population >= population, "reinforcement population");
    }

    private static bool Until(SandboxWorld w, Func<bool> condition, int ticks)
    {
        for (int i = 0; i < ticks && !condition(); i++) w.StepSimulation(.05f);
        return condition();
    }

    private static void Place(SandboxUnit u, int x, int y)
    {
        u.X = u.TargetX = x + .5f;
        u.Y = u.TargetY = y + .5f;
        u.Vx = u.Vy = 0f;
        u.Task = UnitTask.Idle;
        u.TargetUnitId = 0;
    }

    private static void Maps()
    {
        foreach (var template in Enum.GetValues<MapTemplate>())
        foreach (int seed in new[] { 0, -47, int.MinValue, 12345678 })
        {
            var w = new SandboxWorld();
            w.Generate(seed, template);
            bool ocean = template == MapTemplate.BlankOcean;
            var a = w.TilesSpan.ToArray();
            int water = a.Count(t => t.IsWater);
            Check(a.All(t => Enum.IsDefined(t.Terrain) && Enum.IsDefined(t.Ore) &&
                t.Temperature is >= -50 and <= 120 && (t.Height < 95) ==
                (t.Terrain is TerrainKind.DeepWater or TerrainKind.ShallowWater)), "tile validity");
            Check(ocean ? water == a.Length : water > 0 && water < a.Length * .98, $"distribution {template}");
            Check(ocean || a.Select(t => t.Terrain).Distinct().Count() >= 5, "biome diversity");
            Check(w.Settlements.Count == (ocean ? 0 : 2), "starter count");
            Check(w.Kingdoms.Count == w.Settlements.Count, "starter kingdoms");
            foreach (var s in w.Settlements)
                Check(s.Population is >= 5 and <= 7 && s.TerritoryTiles > 0 &&
                    w.PickBuilding(s.CenterX, s.CenterY)?.Kind == BuildingKind.Campfire &&
                    w.PickKingdom(s.CenterX, s.CenterY)?.Id == s.KingdomId, "starter");
            if (template == MapTemplate.RingWorld)
                Check(w.GetTile(128, 80).IsWater && !w.GetTile(207, 80).IsWater, "ring shape");
            if (template == MapTemplate.Pangaea)
                Check(!w.GetTile(128, 80).IsWater && w.GetTile(0, 0).IsWater, "pangaea shape");
            w.Generate(seed, template, false);
            Check(w.Units.Count + w.Buildings.Count + w.Settlements.Count + w.Kingdoms.Count == 0, "no starters");
            Check(w.Ships.Count + w.Projectiles.Count + w.ActiveWars.Count + w.BattleHotspots.Count == 0,
                "campaign reset");
            List<(int Cx, int Cy)> chunks = [];
            Check(w.ConsumeDirtyChunks(chunks) == w.ChunksX * w.ChunksY, "generation dirty");
            Check(w.ConsumeDirtyChunks(chunks) == 0 && chunks.Count == 0, "dirty drain");
            w.MarkAllChunksDirty();
            Check(w.ConsumeDirtyChunks(chunks) == chunks.Distinct().Count() && chunks.Count == 160, "all dirty");
        }
        Console.WriteLine("PASS Maps");
    }

    private static void Clocks()
    {
        var w = Field();
        w.Paused = true;
        w.Step(.1f);
        w.StepSimulation(.5f);
        Check(Math.Abs(w.ElapsedSeconds - .5) < .0001, "pause and direct stepping");
        w.Paused = false;
        w.TimeScale = 99;
        w.Step(12);
        w.Step(float.NaN);
        w.Step(-2);
        w.TimeScale = -1;
        w.Step(.1f);
        Check(Math.Abs(w.ElapsedSeconds - 1.3) < .0001, "delta and time scale clamp");
        w.StepSimulation(14);
        Check(w.Year == 2 && w.DayTime is > 0 and < 1 && w.Season is > 0 and < 1, "calendar");
        double before = w.ElapsedSeconds;
        w.StepSimulation(float.NaN);
        w.StepSimulation(float.PositiveInfinity);
        w.StepSimulation(-1);
        Check(w.ElapsedSeconds == before, "invalid simulation deltas");
        Console.WriteLine("PASS Clocks");
    }

    private static string Entities(SandboxWorld w) => JsonSerializer.Serialize(new
    {
        w.Seed, w.Template, w.ElapsedSeconds, w.Settlements, w.Kingdoms,
        w.Units, w.Buildings, w.Meteors, w.Clouds, w.Volcanoes,
        w.Ships, w.Projectiles, w.ActiveWars, w.BattleHotspots,
        Relations = w.Kingdoms.Select(k => new
        {
            k.Id, Enemies = w.GetEnemies(k.Id), Allies = w.GetAllies(k.Id)
        })
    });

    private static void SameWorld(SandboxWorld a, SandboxWorld b)
    {
        Check(a.GetStats() == b.GetStats(), "statistics replay");
        Check(Entities(a) == Entities(b), "entity and diplomacy replay");
        Check(MemoryMarshal.AsBytes(a.TilesSpan).SequenceEqual(MemoryMarshal.AsBytes(b.TilesSpan)),
            "bitwise tile replay");
        Check(Events(a).SequenceEqual(Events(b)), "event replay");
    }

    private static void Determinism()
    {
        var a = new SandboxWorld();
        var b = new SandboxWorld();
        a.Generate(-177);
        b.Generate(-177);
        for (int i = 0; i < 520; i++)
        {
            if (i % 5 == 0)
            {
                BrushResult Command(SandboxWorld w) => w.ApplyBrush((GodPower)(i / 5 % 26),
                    i * 37 % 256, i * 19 % 160, i % 9 + 1, i % 2 == 0);
                Check(Command(a) == Command(b), "Phase 1 brush replay");
            }
            a.Step(.05f);
            b.Step(.05f);
            if (i % 20 == 19) SameWorld(a, b);
        }
        a.Generate(-177);
        var c = new SandboxWorld();
        c.Generate(-177);
        SameWorld(a, c);
        Console.WriteLine("PASS Determinism");
    }

    private static void Dirty(SandboxWorld w, Action change)
    {
        List<(int Cx, int Cy)> chunks = [];
        w.ConsumeDirtyChunks(chunks);
        Tile[] before = w.TilesSpan.ToArray();
        change();
        int n = w.ConsumeDirtyChunks(chunks);
        var set = chunks.ToHashSet();
        Check(n == set.Count && chunks.All(c => (uint)c.Cx < w.ChunksX && (uint)c.Cy < w.ChunksY),
            "chunk bounds");
        ReadOnlySpan<Tile> old = before;
        for (int i = 0; i < before.Length; i++)
            if (!MemoryMarshal.AsBytes(old.Slice(i, 1)).SequenceEqual(
                MemoryMarshal.AsBytes(w.TilesSpan.Slice(i, 1))))
                Check(set.Contains((i % w.Width / 16, i / w.Width / 16)), $"unmarked tile {i}");
        Check(w.ConsumeDirtyChunks(chunks) == 0, "double drain");
    }

    private static void Brushes()
    {
        Check(Enum.GetValues<GodPower>().Select(p => (int)p).SequenceEqual(Enumerable.Range(0, 36)),
            "36 contiguous powers");
        Check(Enum.GetValues<BuildingKind>().Length == 12 && Enum.GetValues<UnitTask>().Length == 13 &&
            Enum.GetValues<SandboxEventKind>().Length == 25, "extended enums");
        foreach (var power in Enum.GetValues<GodPower>())
        {
            var w = Field();
            const int x = 16, y = 16;
            if (power == PaintGrass) w.ApplyBrush(PaintDesert, x, y, 4);
            if (power == Demolish) w.ApplyBrush(PlantForest, x, y, 4);
            if (power is BlessUnit or Plague or InspireSpark or SpawnSettlers or TimeQuake ||
                (int)power >= 26)
                Found(w, x, y);
            if (power is TriggerWar or EnforcePeace) Found(w, 48, y);
            if (power == EnforcePeace) Check(w.DeclareWar(1, 2), "peace setup");
            if (power == InciteRebellion) Reinforce(w, w.Settlements[0], 8);
            if (power == BlessUnit) w.ApplyBrush(Plague, x, y, 6);
            if (power == FertileBloom) w.ApplyBrush(PaintDesert, x, y, 3);
            int old = w.Units.Count;
            Events(w);
            BrushResult result = default;
            Dirty(w, () => result = w.ApplyBrush(power, x, y, 4));
            Tile t = w.GetTile(x, y);
            Check(result.Applied && result.EntitiesAffected + result.TilesAffected > 0, $"result {power}");
            Check(power switch
            {
                RaiseLand => t.Height > 110,
                LowerLand => t.IsWater,
                RaiseMountain => t.Terrain == TerrainKind.Mountain,
                PaintGrass => t.Terrain == TerrainKind.Grassland,
                PaintDesert => t.Terrain == TerrainKind.Desert,
                PaintSnow => t.Freeze > 0 && t.Temperature < 0,
                PaintLava => t.LavaHeat > 0,
                Demolish => t.TreeDensity == 0,
                PlantForest => t.TreeDensity > 0,
                SprinkleOre => t.Ore != OreKind.None,
                SpawnHerbivore => w.Units.Single().Kind == UnitKind.Deer,
                SpawnPredator => w.Units.Single().Kind == UnitKind.Wolf,
                SpawnTribe => w.Settlements.Count == 1 && w.Kingdoms.Count == 1,
                BlessUnit => w.Units.All(u => u.Blessed && !u.Infected) && Has(w, UnitBlessed),
                SpawnSettlers => w.Units.Count > old,
                RainCloud => w.Clouds.Count == 1 && t.Moisture == 255,
                HeatWave => t.Temperature > 22,
                ColdSnap => t.Temperature < 0 && t.Freeze > 0,
                FertileBloom => t.Moisture > 100 && t.TreeDensity > 0,
                Lightning => t.Terrain == TerrainKind.Scorched && Has(w, LightningStrike),
                Meteor => w.Meteors.Count == 1 && Has(w, MeteorLaunch),
                Volcano => w.Volcanoes.Count == 1 && Has(w, VolcanoCreated),
                Wildfire => t.Fire > 0,
                Plague => w.Units.All(u => u.Infected) && t.Plague > 0 && Has(w, PlagueOutbreak),
                InspireSpark => w.Settlements[0].TechProgress > 0 && w.Buildings[0].Level > 1 && Has(w, InspirePulse),
                TimeQuake => t.Height != 110 && w.Units.Any(u => u.Vx != 0 || u.Vy != 0) && Has(w, QuakeWave),
                TriggerWar => w.AreAtWar(1, 2) && Has(w, WarDeclared),
                EnforcePeace => w.ActiveWars.Count == 0 && Has(w, PeaceSigned),
                InciteRebellion => w.Kingdoms.Count == 2 && w.AreAtWar(1, 2) && Has(w, RebellionStarted),
                RageCurse => w.Units.All(u => u.Enraged) && Has(w, RageTriggered),
                SpawnArmy => w.Units.Count - old is 5 or 6 && w.Units.Skip(old).All(Soldier),
                SeedMechanical or SeedPsionic or SeedGenetic or SeedDigital or SeedEcological =>
                    w.Kingdoms[0].TechProgress == 60 &&
                    (int)w.Kingdoms[0].Path == (int)power - 29 &&
                    !w.Kingdoms[0].Ascended && Has(w, InspirePulse),
                _ => false
            }, $"effect {power}");

            foreach (var (a, b) in new[] { (0, 0), (64, 48) })
            {
                foreach (int r in new[] { int.MinValue, -1, 0, 3, int.MaxValue })
                    Dirty(w, () => w.ApplyBrush(power, a, b, r));
                Check(!w.ApplyBrush(power, -1, b, 5).Applied && !w.ApplyBrush(power, a, 49, 5).Applied, "outside");
            }
        }
        foreach (var p in new[] { Meteor, Volcano, RainCloud })
        {
            var w = Field();
            Check(w.ApplyBrush(p, 8, 8, 2).Applied, "fresh");
            for (int i = 0; i < 60; i++) Check(!w.ApplyBrush(p, 24, 24, 2, true).Applied, "stroke throttle");
            w.StepSimulation(.3f);
            Check(w.ApplyBrush(p, 24, 24, 2, true).Applied, "stroke recovery");
        }
        Check(!Field().ApplyBrush((GodPower)255, 1, 1, 1).Applied, "undefined power");
        Console.WriteLine("PASS Brushes (36 powers)");
    }

    private static void Disasters()
    {
        var w = new SandboxWorld(49, 49);
        w.ApplyBrush(PaintLava, 0, 0, 0);
        Tile obs = w.GetTile(0, 0);
        Check(obs.Terrain == TerrainKind.Obsidian && obs.Height >= 101 && obs.Fire == 0 &&
            Has(w, LavaObsidian), "lava on water");
        w.ApplyBrush(PaintGrass, 16, 16, 0);
        w.ApplyBrush(PaintLava, 16, 16, 0);
        Dirty(w, () => w.StepSimulation(.2f));
        Check(w.GetTile(15, 16).Terrain == TerrainKind.Obsidian && Has(w, LavaObsidian), "flow into water");

        w = Field();
        w.ApplyBrush(PaintLava, 20, 20, 0);
        w.ApplyBrush(RainCloud, 20, 20, 1);
        Check(w.GetTile(20, 20).Terrain == TerrainKind.Obsidian && Has(w, LavaObsidian), "rain cooling");
        w = Field();
        w.ApplyBrush(PlantForest, 16, 16, 12);
        Found(w, 16, 16);
        var camp = w.Buildings.Single();
        foreach (var u in w.Units) Place(u, 42, 38);
        foreach (var (x, y) in new[] { (17, 16), (16, 15), (16, 17), (15, 16) })
            w.ApplyBrush(Wildfire, x, y, 0);
        Check(!camp.Burning, "camp initially unlit");
        bool spread = false;
        for (int i = 0; i < 14; i++)
        {
            Dirty(w, () => w.StepSimulation(.2f));
            spread |= camp.Burning;
        }
        Check(spread && camp.Hp < 100, "forest to camp");
        Check(w.GetTile(15, 16).Terrain == TerrainKind.Scorched && w.GetTile(15, 16).TreeDensity == 0,
            "forest burned down");
        foreach (var p in new[] { ColdSnap, RainCloud })
        {
            w = Field();
            Found(w, 16, 16);
            w.ApplyBrush(Wildfire, 16, 16, 5);
            Check(w.Buildings[0].Burning, "burning structure");
            w.ApplyBrush(p, 16, 16, 6);
            Check(w.GetStats().BurningTiles == 0 && !w.Buildings[0].Burning, $"extinguish {p}");
        }

        w = Field();
        Found(w, 16, 16);
        camp = w.Buildings.Single();
        var victim = w.Units[0];
        w.ApplyBrush(Meteor, 16, 16, 6);
        Check(Has(w, MeteorLaunch) && w.GetTile(16, 16).Terrain == TerrainKind.Grassland, "delayed impact");
        w.StepSimulation(.5f);
        Check(w.Meteors.Single().Progress is > 0 and < 1, "in flight");
        Dirty(w, () => w.StepSimulation(.31f));
        Check(w.Meteors.Count == 0 && Has(w, MeteorImpact), "impact");
        Check(w.GetTile(16, 16).LavaHeat > 0 && w.GetTile(17, 16).Terrain == TerrainKind.Crater &&
            w.GetTile(17, 16).Height < 110 && w.GetTile(22, 16).Height > 110 && w.GetStats().BurningTiles > 0,
            "crater geometry");
        Check(camp.Hp < 100 && victim.Hp < 100 && (victim.Vx != 0 || victim.Vy != 0), "blast damage");

        w = Field();
        w.ApplyBrush(Volcano, 16, 16, 3);
        Check(w.GetTile(16, 16).LavaHeat > 0 && w.GetTile(17, 16).Terrain == TerrainKind.Mountain, "cone");
        Check(!w.ApplyBrush(Volcano, 21, 16, 2).Applied, "vent exclusion");
        for (int i = 0; i < 45; i++) Dirty(w, () => w.StepSimulation(.2f));
        Check(Events(w).Count(e => e.Kind == VolcanoErupt) >= 2, "repeated eruptions");
        w.ApplyBrush(Demolish, 16, 16, 4);
        w.StepSimulation(7);
        Check(w.Volcanoes.Count == 0 && !Has(w, VolcanoErupt), "vent removed");
        Console.WriteLine("PASS Disasters");
    }

    private static void Tribes()
    {
        foreach (var cure in new[] { RainCloud, BlessUnit, FertileBloom })
        {
            var w = Field();
            w.ApplyBrush(SpawnHerbivore, 16, 16, 0);
            w.ApplyBrush(SpawnHerbivore, 17, 16, 0);
            w.ApplyBrush(Plague, 16, 16, 0);
            Check(w.GetStats().InfectedUnits == 1, "local infection");
            w.StepSimulation(.51f);
            Check(w.GetStats().InfectedUnits == 2 && w.Units[0].Hp < 100, "contagion");
            w.ApplyBrush(cure, 16, 16, 4);
            Check(w.GetStats().InfectedUnits == 0 && w.GetTile(16, 16).Plague == 0, "cure");
            if (cure == BlessUnit) Check(w.Units.All(u => u.Blessed && u.Hp == u.MaxHp), "full healing");
        }

        var a = Field();
        var s = Found(a, 10, 10);
        Check(Has(a, TribeFounded) && a.PickSettlement(10, 10) == s && s.Population is >= 5 and <= 7, "found");
        int start = s.Population;
        a.ApplyBrush(SpawnTribe, 28, 10, 0);
        Check(a.Settlements.Count == 1 && s.Population - start is 2 or 3, "reinforce at 18");
        a.ApplyBrush(SpawnTribe, 29, 10, 0);
        Check(a.Settlements.Count == 2 && s.ColorRgba != a.Settlements[1].ColorRgba, "new at 19");

        static SandboxWorld Village()
        {
            var w = Field();
            w.ApplyBrush(PlantForest, 14, 16, 3);
            w.ApplyBrush(SprinkleOre, 16, 16, 9);
            Found(w, 16, 16);
            return w;
        }
        var fast = Village();
        var normal = Village();
        s = fast.Settlements[0];
        int population = s.Population, land = s.TerritoryTiles, wood = s.Wood, food = s.Food;
        fast.ApplyBrush(InspireSpark, 16, 16, 2);
        var eras = new List<int> { 0 };
        for (int i = 0; i < 25; i++)
        {
            Dirty(fast, () => fast.StepSimulation(1));
            normal.StepSimulation(1);
            if (eras[^1] != s.Era) eras.Add(s.Era);
        }
        Check(s.TerritoryTiles > land && s.TerritoryTiles == fast.TilesSpan.ToArray().Count(t => t.SettlementId == s.Id),
            "territory accounting");
        Check(s.Population > population && s.Wood > wood && s.Food > food && s.Ore > 0, "growth and harvest");
        Check(fast.Buildings.Take(7).Select(b => b.Kind).SequenceEqual(Enum.GetValues<BuildingKind>().Take(7)) &&
            fast.Buildings.All(b => fast.GetTile(b.TileX, b.TileY).SettlementId == b.SettlementId &&
                fast.GetTile(b.TileX, b.TileY).IsWalkable && b.BuildProgress == 1), "construction");
        Check(fast.TilesSpan.ToArray().Any(t => t.Terrain == TerrainKind.Farmland), "farming");
        Check(fast.TilesSpan.ToArray().Any(t => t.Terrain == TerrainKind.Road), "village roads");
        Check(eras.SequenceEqual(new[] { 0, 1, 2 }) && normal.Settlements[0].Era == 0 &&
            Events(fast).Count(e => e.Kind == EraUp) == 2, "accelerated progression");
        normal.StepSimulation(65);
        Check(normal.Settlements[0].Era == 2, "natural progression");
        Console.WriteLine("PASS Tribes");
    }

    private static void Accounting(SandboxWorld w)
    {
        int[] territory = new int[49];
        foreach (ref readonly var t in w.TilesSpan)
        {
            if (t.SettlementId == 0) continue;
            Check(t.SettlementId <= w.Settlements.Count && t.IsWalkable &&
                w.Settlements[t.SettlementId - 1].Alive, "valid territory owner");
            territory[t.SettlementId]++;
        }
        foreach (var s in w.Settlements)
        {
            var k = w.GetKingdom(s.KingdomId);
            Check(k != null && k.Id == s.KingdomId, "city kingdom reference");
            Check(s.TerritoryTiles == territory[s.Id], "exact city territory");
            if (!s.Alive) continue;
            Check(k!.Alive && s.Era == k.Era && s.ColorRgba == k.ColorRgba &&
                s.TechProgress == k.TechProgress && s.IsCapital == (s.Id == k.CapitalCityId), "city synchronization");
            var residents = w.Units.Where(u => u.Alive && u.Kind == UnitKind.Human &&
                u.SettlementId == s.Id && u.KingdomId == s.KingdomId).ToArray();
            Check(s.Population == residents.Length && s.Soldiers == residents.Count(Soldier), "city census");
        }
        foreach (var k in w.Kingdoms)
        {
            var cities = w.Settlements.Where(s => s.Alive && s.KingdomId == k.Id).ToArray();
            var people = w.Units.Where(u => u.Alive && u.Kind == UnitKind.Human && u.KingdomId == k.Id).ToArray();
            Check(k.CityCount == cities.Length && k.TerritoryTiles == cities.Sum(s => s.TerritoryTiles),
                "kingdom territory sum");
            Check(k.TotalPopulation == people.Length && k.TotalSoldiers == people.Count(Soldier), "kingdom census");
            if (cities.Length > 0)
            {
                Check(cities.Count(s => s.IsCapital) == 1, "one capital");
                Check(cities.Sum(s => s.Population) == people.Count(u => u.SettlementId != 0) &&
                    cities.Sum(s => s.Soldiers) == people.Count(u => u.SettlementId != 0 && Soldier(u)),
                    "city population and soldier sums");
            }
        }
    }

    private static SandboxWorld ColonyWorld()
    {
        var w = Field(110, 72);
        var s = Found(w, 45, 35);
        Supply(s);
        Reinforce(w, s, 18);
        Events(w);
        Check(Until(w, () => w.Units.Any(u => u.Role == UnitRole.Settler), 420), "settler dispatched");
        Check(Until(w, () => w.Settlements.Count >= 2, 500), "settler founded colony");
        return w;
    }

    private static void KingdomsAndColonization()
    {
        var w = ColonyWorld();
        var a = w.Settlements[0];
        var b = w.Settlements[1];
        int dx = a.CenterX - b.CenterX, dy = a.CenterY - b.CenterY;
        Check(a.KingdomId == b.KingdomId && w.Kingdoms.Count == 1 && w.Kingdoms[0].CityCount >= 2,
            "multi-city kingdom");
        Check(dx * dx + dy * dy >= 324 && !b.IsCapital && b.Population >= 1 &&
            w.PickBuilding(b.CenterX, b.CenterY)?.Kind == BuildingKind.Campfire && Has(w, CityFounded),
            "colony distance, residents and camp");
        Check(w.PickKingdom(b.CenterX, b.CenterY) == w.Kingdoms[0], "colony inspection");
        Accounting(w);
        int tech = w.Kingdoms[0].TechProgress;
        w.ApplyBrush(InspireSpark, a.CenterX, a.CenterY, 100);
        Check(w.Kingdoms[0].TechProgress == tech + 90, "one inspiration per kingdom");
        var c = Found(w, 99, 60);
        Check(c.KingdomId != a.KingdomId && c.ColorRgba != a.ColorRgba, "distinct sovereigns");
        Check(w.GetKingdom(0) == null && w.GetKingdom(ushort.MaxValue) == null &&
            w.PickKingdom(-1, 0) == null && w.PickKingdom(0, 0) == null, "invalid kingdom lookups");
        Accounting(w);
        Console.WriteLine("PASS KingdomsAndColonization");
    }

    private static void DiplomacyAndWars()
    {
        var w = Field(120, 55);
        Found(w, 12, 25);
        Found(w, 42, 25);
        Found(w, 96, 25);
        Events(w);
        Check(!w.DeclareWar(1, 1) && !w.DeclareWar(0, 2) && !w.MakePeace(1, 3), "invalid diplomacy");
        Check(w.DeclareWar(1, 2) && !w.DeclareWar(2, 1) && Has(w, WarDeclared), "war declaration");
        Check(w.AreAtWar(1, 2) && w.AreAtWar(2, 1) && !w.AreAllied(1, 2) &&
            w.GetEnemies(1).SequenceEqual(new ushort[] { 2 }) &&
            w.GetEnemies(2).SequenceEqual(new ushort[] { 1 }), "war symmetry");
        Check(w.DeclareWar(1, 3) && w.DeclareWar(2, 3), "three-way war");
        Check(w.MakePeace(1, 2) && Has(w, PeaceSigned) && !w.AreAtWar(2, 1) &&
            w.AreAtWar(1, 3) && w.AreAtWar(2, 3), "war slot reindex");
        Check(w.ApplyBrush(EnforcePeace, 96, 25, 1).EntitiesAffected == 2 &&
            w.ActiveWars.Count == 0, "all local wars ended");
        Check(w.ApplyBrush(TriggerWar, 12, 25, 0).Applied && w.AreAtWar(1, 2), "nearest rival");
        Check(w.ApplyBrush(EnforcePeace, 12, 25, 1).Applied && w.ActiveWars.Count == 0, "forced peace");
        foreach (var k in w.Kingdoms) k.Trait = KingdomTrait.Aggressive;
        w.StepSimulation(29);
        Check(!w.AreAtWar(1, 2) && !w.AreAtWar(1, 3) && !w.AreAtWar(2, 3), "autonomous truce cooldown");
        Check(w.DeclareWar(1, 2), "player overrides truce");
        foreach (var u in w.Units.Where(u => u.KingdomId == 2)) u.Hp = 0f;
        w.StepSimulation(.05f);
        Check(!w.Kingdoms[1].Alive && Has(w, KingdomFallen) && !w.AreAtWar(1, 2) &&
            w.GetEnemies(2).Count == 0 && !w.GetEnemies(1).Contains((ushort)2), "fallen kingdom cleanup");
        Check(!w.DeclareWar(1, 2) && w.GetAllies(0).Count == 0, "dead kingdom rejected");
        Accounting(w);
        Console.WriteLine("PASS DiplomacyAndWars");
    }

    private static void LandCombatAndConquest()
    {
        var w = Field(100, 49);
        var home = Found(w, 15, 24);
        var target = Found(w, 55, 24);
        uint oldColor = target.ColorRgba;
        int old = w.Units.Count;
        Check(w.ApplyBrush(SpawnArmy, 15, 24, 2).Applied, "army raised");
        var army = w.Units.Skip(old).ToArray();
        Check(army.Length is 5 or 6 && army.All(u => u.Role == UnitRole.Warrior &&
            u.MaxHp == 140f && u.KingdomId == home.KingdomId), "conventional soldiers");
        foreach (var u in army) Place(u, 52, 24);
        var defenders = w.Units.Where(u => u.KingdomId == 2).ToArray();
        foreach (var u in defenders) { Place(u, 55, 24); u.Hp = 12f; }
        var survivor = defenders[^1];
        Place(survivor, 80, 24);
        survivor.Hp = 100f;
        Check(w.DeclareWar(1, 2), "conquest declaration");
        Events(w);
        bool shot = false, clash = false, siege = false, fighting = false;
        for (int i = 0; i < 160 && target.KingdomId == 2; i++)
        {
            w.StepSimulation(.05f);
            shot |= w.Projectiles.Any(p => p.SourceKingdomId == 1 && p.Kind == ProjectileKind.Arrow);
            clash |= w.BattleHotspots.Any(h => h.Intensity is > 0f and <= 1f);
            siege |= target.CaptureProgress is > 0f and < 1f && target.CapturingKingdomId == 1;
            fighting |= army.Any(u => u.Task == UnitTask.Fight);
        }
        var events = Events(w);
        Check(shot && clash && siege && fighting, "ranged combat, hotspot and progressive siege");
        Check(events.Any(e => e.Kind == BattleClash) && events.Any(e => e.Kind == CityCaptured) &&
            events.Any(e => e.Kind == KingdomFallen), "conquest events");
        Check(target.KingdomId == 1 && target.ColorRgba != oldColor && target.ColorRgba == home.ColorRgba &&
            target.Era == home.Era && w.PickKingdom(55, 24)?.Id == 1, "conquest ownership flip");
        Check(survivor.Alive && survivor.KingdomId == 1 && survivor.SettlementId == target.Id,
            "surviving civilian transfer");
        Check(!w.Kingdoms[1].Alive && w.ActiveWars.Count == 0 && w.Kingdoms[0].WarsWon >= 1,
            "last city lost");
        Check(army.Sum(u => u.Kills) >= 1 && army.All(u => u.Level is >= 1 and <= 5), "combat experience");
        w.StepSimulation(2.2f);
        Check(w.Projectiles.Count == 0 && w.BattleHotspots.Count == 0, "combat visual expiry");
        Accounting(w);

        var march = Field(85, 40);
        Found(march, 12, 20);
        Found(march, 64, 20);
        march.ApplyBrush(SpawnArmy, 12, 20, 1);
        march.DeclareWar(1, 2);
        march.StepSimulation(3);
        Check(march.Units.Any(u => u.KingdomId == 1 && Soldier(u) && u.X > 15f &&
            u.Task == UnitTask.March), "overland march");
        Console.WriteLine("PASS LandCombatAndConquest");
    }

    private static SandboxWorld Islands(bool enemy = true)
    {
        var w = new SandboxWorld(80, 40);
        w.Generate(741, MapTemplate.BlankOcean, false);
        w.ApplyBrush(PaintGrass, 16, 20, 7);
        w.ApplyBrush(PaintGrass, 56, 20, 7);
        var a = Found(w, 16, 20);
        Supply(a);
        Reinforce(w, a, enemy ? 10 : 16);
        if (enemy)
        {
            var b = Found(w, 56, 20);
            Supply(b);
            Reinforce(w, b, 10);
        }
        foreach (var s in w.Settlements) w.ApplyBrush(InspireSpark, s.CenterX, s.CenterY, 1);
        w.StepSimulation(12);
        return w;
    }

    private static void NavalAndHarbors()
    {
        var w = Islands();
        var harbors = w.Buildings.Where(b => b.Kind == BuildingKind.Harbor).ToArray();
        Check(harbors.Length == 2, "two harbors");
        foreach (var b in harbors)
            Check(w.GetTile(b.TileX, b.TileY).IsWalkable &&
                new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }.Any(d =>
                    w.GetTile(b.TileX + d.Item1, b.TileY + d.Item2).IsWater), "coastal harbor");
        Check(w.GetTile(36, 20).IsWater && w.DeclareWar(1, 2), "cross-strait war");
        Events(w);
        w.StepSimulation(4);
        Check(w.Ships.Count == 2 && w.Ships.Any(s => s.Kind == ShipKind.Transport) &&
            w.Ships.Any(s => s.Kind == ShipKind.Warship) && Has(w, ShipLaunched), "naval launches");
        Check(w.Ships.All(s => s.Passengers > 0 && !s.CarryingSettlers) &&
            w.Units.Count(u => u.Task == UnitTask.BoardShip) == w.Ships.Sum(s => s.Passengers),
            "embarkation accounting");
        var transport = w.Ships.Single(s => s.Kind == ShipKind.Transport);
        float startX = transport.X;
        bool sailed = false, landed = false, navalShot = false;
        for (int i = 0; i < 300; i++)
        {
            w.StepSimulation(.05f);
            foreach (var ship in w.Ships)
                Check(w.GetTile((int)ship.X, (int)ship.Y).IsWater, "ship exclusively on water");
            sailed |= Math.Abs(transport.X - startX) > 3f;
            navalShot |= w.Projectiles.Any(p => p.Kind is ProjectileKind.Shell or ProjectileKind.Laser);
            landed |= w.Units.Any(u => u.KingdomId == 1 && Soldier(u) && u.X >= 49f &&
                u.Task != UnitTask.BoardShip && w.GetTile((int)u.X, (int)u.Y).IsWalkable);
            if (sailed && landed && navalShot) break;
        }
        Check(sailed && landed && navalShot, "sailing, naval fire and amphibious landing");
        Accounting(w);

        var colony = Islands(false);
        Check(Until(colony, () => colony.Ships.Any(s => s.CarryingSettlers &&
            s.Kind == ShipKind.Transport && s.Passengers == 1), 200), "settler transport");
        Check(Until(colony, () => colony.Settlements.Count == 2, 400), "overseas colony");
        Check(colony.Settlements[1].CenterX >= 49 && colony.Settlements[1].KingdomId == 1 &&
            Has(colony, CityFounded), "overseas founding event");
        Accounting(colony);
        Console.WriteLine("PASS NavalAndHarbors");
    }

    private static void RebellionAndRage()
    {
        var w = Field();
        var s = Found(w, 30, 24);
        Reinforce(w, s, 10);
        int population = w.Units.Count, territory = s.TerritoryTiles;
        Events(w);
        Check(!w.TriggerCityRebellion(0) && !w.TriggerCityRebellion(ushort.MaxValue), "invalid rebellion");
        Check(w.TriggerCityRebellion(s.Id), "direct rebellion");
        var rebel = w.Settlements[1];
        Check(w.Kingdoms.Count == 2 && rebel.KingdomId != s.KingdomId &&
            rebel.ColorRgba != s.ColorRgba && w.AreAtWar(1, 2) && Has(w, RebellionStarted), "civil war");
        Check(w.Units.Count == population && rebel.Population == population / 2 &&
            s.TerritoryTiles + rebel.TerritoryTiles == territory && rebel.TerritoryTiles > 0,
            "single-city split conserves residents and territory");
        Accounting(w);

        w = ColonyWorld();
        var colony = w.Settlements[1];
        int cityCount = w.Settlements.Count;
        Events(w);
        Check(w.ApplyBrush(InciteRebellion, colony.CenterX, colony.CenterY, 1).Applied &&
            w.Settlements.Count == cityCount && colony.KingdomId == 2 && colony.IsCapital &&
            w.AreAtWar(1, 2) && Has(w, RebellionStarted), "colony independence");
        Accounting(w);

        w = Field();
        Found(w, 20, 20);
        foreach (var u in w.Units) Place(u, 35, 20);
        var attacker = w.Units[0];
        var victim = w.Units[1];
        Place(attacker, 20, 20);
        Place(victim, 21, 20);
        float damage = attacker.AttackDamage;
        Events(w);
        Check(w.ApplyBrush(RageCurse, 20, 20, 0).EntitiesAffected == 1 && Has(w, RageTriggered),
            "localized rage");
        Check(attacker.Enraged && !victim.Enraged && attacker.AttackDamage == damage * 1.5f, "rage multiplier");
        w.ApplyBrush(RageCurse, 20, 20, 0);
        Check(attacker.AttackDamage == damage * 1.5f, "rage does not stack");
        w.StepSimulation(.25f);
        Check(victim.Hp < victim.MaxHp && attacker.KingdomId == victim.KingdomId &&
            attacker.TargetUnitId == victim.Id && w.ActiveWars.Count == 0, "friendly fire");
        Console.WriteLine("PASS RebellionAndRage");
    }

    private static void ErasAndAscensions()
    {
        var w = Field(95, 65);
        var s = Found(w, 45, 32);
        Supply(s);
        var k = w.Kingdoms[0];
        Check(k.Era == 0 && !k.Ascended && k.Path == AscensionPath.Conventional, "starting era");
        Events(w);
        w.StepSimulation(34);
        Check(k.Era == 0 && k.TechProgress == 34, "era 1 lower boundary");
        w.StepSimulation(1);
        Check(k.Era == 1 && k.TechProgress == 35, "era 1 milestone");
        w.StepSimulation(49);
        Check(k.Era == 1 && k.TechProgress == 84, "era 2 lower boundary");
        w.StepSimulation(1);
        Check(k.Era == 2 && k.TechProgress == 85, "era 2 milestone");
        w.StepSimulation(65);
        Check(k.Era == 3 && k.TechProgress == 150 && k.Ascended &&
            k.Path != AscensionPath.Conventional, "autonomous ascension at era 3");
        Check(!w.Buildings.Any(b => b.Kind == BuildingKind.Launchpad), "launchpad locked");
        int[] thresholds = [0, 35, 85, 150, 230, 320, 430, 560];
        for (int era = 4; era <= 7; era++)
        {
            k.TechProgress = thresholds[era] - 1;
            w.StepSimulation(1);
            Check(k.Era == era && s.Era == era && k.TechProgress >= thresholds[era], $"era {era}");
            if (era < 7) Check(!w.Buildings.Any(b => b.Kind == BuildingKind.Launchpad), "early launchpad");
        }
        w.StepSimulation(4);
        var history = Events(w);
        Check(history.Where(e => e.Kind == EraUp).Select(e => (int)e.Magnitude)
            .SequenceEqual(Enumerable.Range(1, 7)), "all seven era transitions");
        Check(history.Any(e => e.Kind == AscensionAwakened) &&
            w.Buildings.Any(b => b.Kind == BuildingKind.Launchpad) && w.GetStats().MaxEra == 7,
            "space era and launchpad");
        Accounting(w);

        var paths = new[]
        {
            (SeedMechanical, AscensionPath.Mechanical, UnitRole.Mech),
            (SeedPsionic, AscensionPath.Psionic, UnitRole.Psion),
            (SeedGenetic, AscensionPath.Genetic, UnitRole.BioBeast),
            (SeedDigital, AscensionPath.Digital, UnitRole.Drone),
            (SeedEcological, AscensionPath.Ecological, UnitRole.Guardian)
        };
        foreach (var (power, path, role) in paths)
        {
            w = Field();
            s = Found(w, 25, 23);
            Supply(s);
            w.ApplyBrush(InspireSpark, 25, 23, 1);
            w.StepSimulation(12);
            k = w.Kingdoms[0];
            Check(k.Era == 2 && !k.Ascended, $"pre-catalyst {path}");
            w.ApplyBrush(SpawnArmy, 25, 23, 1);
            var army = w.Units.Where(Soldier).ToArray();
            Check(army.Length >= 5 && army.All(u => u.Role == UnitRole.Warrior), "pre-upgrade warriors");
            int tech = k.TechProgress;
            Events(w);
            Check(w.ApplyBrush(power, 25, 23, 2).Applied && k.Ascended && k.Path == path &&
                k.TechProgress == tech + 60 && Has(w, AscensionAwakened), $"catalyst {path}");
            Check(army.All(u => u.Role == role), $"existing army upgrade {role}");
            w.ApplyBrush(SpawnArmy, 25, 23, 1);
            Check(w.Units.Where(Soldier).All(u => u.Role == role), $"new army specialization {role}");
            w.StepSimulation(3);
            Check(w.Buildings.Any(b => b.Kind == BuildingKind.Monolith) &&
                w.Buildings.Any(b => b.Kind == BuildingKind.Academy) &&
                w.Buildings.Any(b => b.Kind == BuildingKind.Barracks), $"advanced buildings {path}");
            var unit = army[0];
            if (path == AscensionPath.Mechanical)
            {
                Check(unit.MaxHp == 190f && unit.AttackDamage == 24f, "mech attributes");
                w.ApplyBrush(Plague, 25, 23, 12);
                w.StepSimulation(1);
                Check(w.Units.Where(Soldier).All(u => !u.Infected) &&
                    w.Units.Any(u => !Soldier(u) && u.Infected), "mech plague immunity and civilian exposure");
            }
            if (path is AscensionPath.Psionic or AscensionPath.Genetic)
            {
                if (path == AscensionPath.Psionic) Check(unit.AttackRange == 6.5f, "psionic range");
                unit.Hp = 50f;
                w.StepSimulation(1);
                Check(Math.Abs(unit.Hp - (path == AscensionPath.Psionic ? 56f : 53.5f)) < .01f,
                    $"regeneration {path}");
            }
            if (path == AscensionPath.Digital)
            {
                tech = k.TechProgress;
                w.StepSimulation(10);
                Check(k.TechProgress - tech == 15, "digital 50 percent technology bonus");
            }
            if (path == AscensionPath.Ecological)
            {
                w.ApplyBrush(Lightning, 40, 23, 2);
                w.ApplyBrush(ColdSnap, 40, 23, 3);
                w.ApplyBrush(Plague, 40, 23, 0);
                Check(w.GetTile(40, 23).Terrain == TerrainKind.Scorched && w.GetTile(40, 23).Plague > 0,
                    "purification setup");
                Place(unit, 40, 23);
                unit.Hp = 60f;
                Dirty(w, () => w.StepSimulation(.5f));
                Check(w.GetTile(40, 23).Terrain == TerrainKind.Grassland &&
                    w.GetTile(40, 23).TreeDensity >= 100 && w.GetTile(40, 23).Plague == 0 &&
                    unit.Hp > 60f && !unit.Infected, "guardian purification and healing");
            }
            Accounting(w);
        }

        w = Field();
        s = Found(w, 20, 20);
        Supply(s);
        w.ApplyBrush(SeedPsionic, 20, 20, 0);
        Check(!w.Kingdoms[0].Ascended && w.Kingdoms[0].Path == AscensionPath.Psionic, "early affinity lock");
        w.StepSimulation(26);
        Check(w.Kingdoms[0].Ascended && w.Kingdoms[0].Path == AscensionPath.Psionic, "locked awakening");
        w.ApplyBrush(SeedMechanical, 20, 20, 0);
        Check(w.Kingdoms[0].Path == AscensionPath.Mechanical &&
            w.Units.Where(Soldier).All(u => u.Role == UnitRole.Mech), "immediate path shift");
        Console.WriteLine("PASS ErasAndAscensions");
    }

    private static void Phase2Determinism()
    {
        var a = Islands();
        var b = Islands();
        foreach (var w in new[] { a, b })
        {
            w.ApplyBrush(SeedMechanical, 16, 20, 1);
            w.ApplyBrush(SeedPsionic, 56, 20, 1);
            w.ApplyBrush(SpawnArmy, 16, 20, 1);
            w.ApplyBrush(SpawnArmy, 56, 20, 1);
            w.DeclareWar(1, 2);
        }
        SameWorld(a, b);
        bool ship = false, projectile = false, hotspot = false;
        for (int i = 0; i < 520; i++)
        {
            if (i == 320)
                Check(a.ApplyBrush(InciteRebellion, 16, 20, 1) ==
                    b.ApplyBrush(InciteRebellion, 16, 20, 1), "rebellion replay");
            if (i == 380)
                Check(a.ApplyBrush(RageCurse, 56, 20, 5) == b.ApplyBrush(RageCurse, 56, 20, 5), "rage replay");
            if (i == 440)
                Check(a.ApplyBrush(Meteor, 36, 8, 4) == b.ApplyBrush(Meteor, 36, 8, 4), "meteor replay");
            a.StepSimulation(.05f);
            b.StepSimulation(.05f);
            ship |= a.Ships.Count > 0;
            projectile |= a.Projectiles.Count > 0;
            hotspot |= a.BattleHotspots.Count > 0;
            if (i % 10 == 9) SameWorld(a, b);
        }
        Check(ship && projectile && hotspot, "replay exercised naval combat");
        a.Generate(741, MapTemplate.BlankOcean, false);
        var fresh = new SandboxWorld(80, 40);
        fresh.Generate(741, MapTemplate.BlankOcean, false);
        SameWorld(a, fresh);
        Check(a.Kingdoms.Count + a.Ships.Count + a.ActiveWars.Count + a.Projectiles.Count +
            a.BattleHotspots.Count == 0, "complete campaign regeneration");
        Console.WriteLine("PASS Phase2Determinism");
    }

    private static void Validate(SandboxWorld w, bool census)
    {
        Check(w.Units.Count <= 600 && w.Buildings.Count <= 450 && w.Settlements.Count <= 48 &&
            w.Kingdoms.Count <= 32 && w.Ships.Count <= 32 && w.Projectiles.Count <= 80 &&
            w.Volcanoes.Count <= 24 && w.Clouds.Count <= 24 && w.Meteors.Count <= 16, "all entity caps");
        bool Inside(float x, float y) =>
            x >= .5f && x <= w.Width - .5f && y >= .5f && y <= w.Height - .5f;

        int humans = 0, animals = 0, soldiers = 0, infected = 0;
        foreach (var u in w.Units)
        {
            Check(Inside(u.X, u.Y) && Inside(u.TargetX, u.TargetY) && float.IsFinite(u.Vx) &&
                float.IsFinite(u.Vy) && float.IsFinite(u.AnimPhase) && float.IsFinite(u.Hp) &&
                float.IsFinite(u.AttackCooldown) && u.Level is >= 1 and <= 5, "unit motion and attributes");
            if (!u.Alive) continue;
            if (u.Kind == UnitKind.Human) humans++;
            else animals++;
            if (Soldier(u)) soldiers++;
            if (u.Infected) infected++;
        }
        foreach (var ship in w.Ships)
            Check(Inside(ship.X, ship.Y) && Inside(ship.TargetX, ship.TargetY) &&
                float.IsFinite(ship.Hp) && ship.Passengers >= 0 &&
                w.GetTile((int)ship.X, (int)ship.Y).IsWater, "ship bounds");
        foreach (var p in w.Projectiles)
            Check(Inside(p.StartX, p.StartY) && Inside(p.TargetX, p.TargetY) &&
                p.Progress is >= 0f and <= 1f && Enum.IsDefined(p.Kind), "projectile bounds");
        foreach (var h in w.BattleHotspots)
            Check(Inside(h.X, h.Y) && h.Intensity is > 0f and <= 1f, "hotspot bounds");
        foreach (var s in w.Settlements)
            Check(w.InBounds(s.CenterX, s.CenterY) && s.CaptureProgress is >= 0f and <= 1f &&
                w.GetKingdom(s.KingdomId) is { } k && (!s.Alive ||
                (s.ColorRgba == k.ColorRgba && s.Era == k.Era && k.Alive)), "city ownership and bounds");
        foreach (var b in w.Buildings) Check(w.InBounds(b.TileX, b.TileY), "building bounds");
        foreach (var v in w.Volcanoes) Check(w.InBounds(v.TileX, v.TileY), "volcano bounds");
        foreach (var c in w.Clouds) Check(Inside(c.X, c.Y), "cloud bounds");
        foreach (var m in w.Meteors)
            Check(Inside(m.StartX, m.StartY) && Inside(m.TargetX, m.TargetY) &&
                m.Progress is >= 0f and <= 1f, "meteor bounds");
        foreach (var war in w.ActiveWars)
            Check(w.AreAtWar(war.KingdomA, war.KingdomB) && w.AreAtWar(war.KingdomB, war.KingdomA) &&
                !w.AreAllied(war.KingdomA, war.KingdomB) && war.Casualties >= 0, "war consistency");
        if (!census) return;
        var stats = w.GetStats();
        int burning = 0;
        foreach (ref readonly var t in w.TilesSpan) if (t.Fire != 0) burning++;
        Check(stats.Year == w.Year && stats.TotalHumans == humans && stats.TotalAnimals == animals &&
            stats.TotalSoldiers == soldiers && stats.InfectedUnits == infected && stats.BurningTiles == burning &&
            stats.ActiveTribes == w.Settlements.Count(s => s.Alive) &&
            stats.ActiveKingdoms == w.Kingdoms.Count(k => k.Alive) &&
            stats.ActiveWars == w.ActiveWars.Count && stats.ActiveShips == w.Ships.Count(s => s.Alive) &&
            stats.TotalBuildings == w.Buildings.Count(b => b.Alive) &&
            stats.ActiveVolcanoes == w.Volcanoes.Count(v => v.Active) && stats.ActiveClouds == w.Clouds.Count &&
            stats.MaxEra == w.Kingdoms.Where(k => k.Alive).Select(k => k.Era).DefaultIfEmpty(0).Max(),
            "independent WorldStats census");
    }

    private static void Stress()
    {
        var w = Field(256, 160);
        for (int i = 0; i < 40; i++) w.ApplyBrush(SpawnTribe, 12 + i % 10 * 24, 12 + i / 10 * 26, 1);
        for (int i = 0; i < 630; i++) w.ApplyBrush(SpawnHerbivore, 3 + i % 250, 135, 1);
        for (int i = 0; i < 40; i++)
        {
            w.ApplyBrush(Meteor, 4 + i * 5, 110, 3);
            w.ApplyBrush(RainCloud, 5 + i, 80, 2);
            w.ApplyBrush(Volcano, 3 + i % 25 * 10, 145 + i / 25 * 10, 2);
        }
        Check(w.Units.Count == 600 && w.Settlements.Count == 32 && w.Kingdoms.Count == 32 &&
            w.Meteors.Count == 16 && w.Clouds.Count == 24 && w.Volcanoes.Count == 24, "Phase 1 saturated caps");
        var sw = new Stopwatch();
        for (int i = 0; i < 2000; i++)
        {
            if (i % 5 == 0) w.ApplyBrush((GodPower)(i / 5 % 26), i * 17 % w.Width, i * 13 % w.Height, 4);
            sw.Start();
            w.StepSimulation(.05f);
            sw.Stop();
            Validate(w, i % 100 == 0);
        }
        double mean = sw.Elapsed.TotalMilliseconds / 2000;
        Console.WriteLine($"Phase 1 stress: 2,000 ticks, {mean:F3} ms/step");
        Check(mean < 1000.0 / 120, "Phase 1 simulation budget");
    }

    private static void Phase2WarStress()
    {
        var w = new SandboxWorld(256, 160);
        w.Generate(20261215, MapTemplate.BlankOcean, false);
        for (int i = 0; i < 32; i++)
        {
            int x = 16 + i % 8 * 32, y = 16 + i / 8 * 32;
            w.ApplyBrush(PaintGrass, x, y, 7);
            var s = Found(w, x, y);
            Supply(s);
            w.ApplyBrush(InspireSpark, x, y, 1);
        }
        w.StepSimulation(12);
        Check(w.Buildings.Count(b => b.Kind == BuildingKind.Harbor) == 32, "32 operational harbors");
        foreach (var s in w.Settlements)
        {
            Check(w.ApplyBrush((GodPower)(30 + (s.Id - 1) % 5), s.CenterX, s.CenterY, 1).Applied,
                "stress catalyst");
            Check(w.ApplyBrush(SpawnArmy, s.CenterX, s.CenterY, 1).Applied, "stress army");
        }
        for (ushort id = 1; id <= 31; id += 2)
            Check(w.DeclareWar(id, (ushort)(id + 1)), "paired naval war");
        w.StepSimulation(4);
        Check(w.Kingdoms.Count == 32 && w.ActiveWars.Count == 16 && w.Ships.Count == 32 &&
            w.Kingdoms.All(k => k.Ascended) && w.Kingdoms.Select(k => k.Path).Distinct().Count() == 5,
            "fully populated naval and ascension scenario");
        for (int i = 0; i < 600 && w.Units.Count < 600; i++)
        {
            var s = w.Settlements[i % 32];
            w.ApplyBrush(SpawnHerbivore, s.CenterX, s.CenterY, 0);
        }
        for (int i = 0; i < 24; i++)
        {
            w.ApplyBrush(RainCloud, 5 + i * 10, 126, 2);
            w.ApplyBrush(Volcano, 8 + i % 12 * 21, 137 + i / 12 * 15, 2);
            if (i < 16) w.ApplyBrush(Meteor, 8 + i * 15, 130, 3);
        }
        Check(w.Units.Count == 600 && w.Ships.Count == 32 && w.Volcanoes.Count == 24 &&
            w.Clouds.Count == 24 && w.Meteors.Count == 16, "saturated Phase 2 caps");
        Check(!w.ApplyBrush(SpawnArmy, 16, 16, 1).Applied &&
            !w.ApplyBrush(Meteor, 16, 16, 3).Applied, "saturated brush rejection");
        Validate(w, true);
        Accounting(w);
        Events(w);

        int maxShots = 0, maxBattles = 0, captures = 0;
        var sw = new Stopwatch();
        for (int i = 0; i < 2000; i++)
        {
            if (i % 80 == 0)
            {
                int n = i / 80;
                w.ApplyBrush(Meteor, 8 + n * 17 % 240, 130, 3);
                w.ApplyBrush(RainCloud, 8 + n * 23 % 240, 125, 3);
            }
            if (i % 100 == 50)
            {
                var s = w.Settlements[(i / 100) % 32];
                if (s.Alive)
                {
                    w.ApplyBrush(SpawnArmy, s.CenterX, s.CenterY, 1);
                    w.ApplyBrush(TriggerWar, s.CenterX, s.CenterY, 1);
                }
            }
            sw.Start();
            w.StepSimulation(.05f);
            sw.Stop();
            maxShots = Math.Max(maxShots, w.Projectiles.Count);
            maxBattles = Math.Max(maxBattles, w.BattleHotspots.Count);
            Validate(w, i % 20 == 0 || i == 1999);
            if (i % 200 == 199)
            {
                Accounting(w);
                captures += Events(w).Count(e => e.Kind == CityCaptured);
            }
        }
        double mean = sw.Elapsed.TotalMilliseconds / 2000;
        Console.WriteLine($"Phase 2 war stress: 2,000 ticks, {mean:F3} ms/step, " +
            $"peak shots={maxShots}, peak battles={maxBattles}, captures={captures}");
        Check(maxShots > 0 && maxBattles > 0, "stress exercised active combat");
        Check(mean < 1000.0 / 120, "Phase 2 simulation budget");
    }
}
#endif
