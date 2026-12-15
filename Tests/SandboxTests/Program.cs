#if SANDBOX_TESTS
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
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
            Maps();
            Clocks();
            Determinism();
            Brushes();
            Disasters();
            Tribes();
            Stress();
            Console.WriteLine($"PASS {assertions} checks");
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

    private static bool Has(SandboxWorld w, SandboxEventKind kind) => Events(w).Any(e => e.Kind == kind);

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
            Check(ocean ? w.Settlements.Count == 0 : w.Settlements.Count == 2, "starter count");
            foreach (var s in w.Settlements)
                Check(s.Population is >= 5 and <= 7 && s.TerritoryTiles > 0 &&
                    w.PickBuilding(s.CenterX, s.CenterY)?.Kind == BuildingKind.Campfire, "starter");
            if (template == MapTemplate.RingWorld)
                Check(w.GetTile(128, 80).IsWater && !w.GetTile(207, 80).IsWater, "ring shape");
            if (template == MapTemplate.Pangaea)
                Check(!w.GetTile(128, 80).IsWater && w.GetTile(0, 0).IsWater, "pangaea shape");
            w.Generate(seed, template, false);
            Check(w.Units.Count + w.Buildings.Count + w.Settlements.Count == 0, "no starters");
            List<(int Cx, int Cy)> chunks = [];
            Check(w.ConsumeDirtyChunks(chunks) == w.ChunksX * w.ChunksY, "generation dirty");
            Check(w.ConsumeDirtyChunks(chunks) == 0 && chunks.Count == 0, "dirty drain");
            w.MarkAllChunksDirty();
            Check(w.ConsumeDirtyChunks(chunks) == chunks.Distinct().Count() && chunks.Count == 160, "all dirty");
        }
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
    }

    private static string Entities(SandboxWorld w) => JsonSerializer.Serialize(new
    {
        w.Settlements, w.Units, w.Buildings, w.Meteors, w.Clouds, w.Volcanoes, w.ElapsedSeconds
    });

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
                Check(Command(a) == Command(b), "brush replay");
            }
            a.Step(.05f);
            b.Step(.05f);
            if (i % 20 != 19) continue;
            Check(a.GetStats() == b.GetStats() && Entities(a) == Entities(b), "entity replay");
            Check(a.TilesSpan.ToArray().SequenceEqual(b.TilesSpan.ToArray()), "tile replay");
            Check(Events(a).SequenceEqual(Events(b)), "event replay");
        }
        a.Generate(-177);
        var c = new SandboxWorld();
        c.Generate(-177);
        Check(Entities(a) == Entities(c) && a.TilesSpan.ToArray().SequenceEqual(c.TilesSpan.ToArray()), "regeneration");
    }

    private static void Dirty(SandboxWorld w, Action change)
    {
        List<(int Cx, int Cy)> chunks = [];
        w.ConsumeDirtyChunks(chunks);
        Tile[] before = w.TilesSpan.ToArray();
        change();
        int n = w.ConsumeDirtyChunks(chunks);
        var set = chunks.ToHashSet();
        Check(n == set.Count && chunks.All(c => (uint)c.Cx < w.ChunksX && (uint)c.Cy < w.ChunksY), "chunk bounds");
        for (int i = 0; i < before.Length; i++)
            if (!before[i].Equals(w.TilesSpan[i]))
                Check(set.Contains((i % w.Width / 16, i / w.Width / 16)), $"unmarked tile {i}");
        Check(w.ConsumeDirtyChunks(chunks) == 0, "double drain");
    }

    private static void Brushes()
    {
        Check(Enum.GetValues<GodPower>().Length == 26, "power count");
        foreach (var power in Enum.GetValues<GodPower>())
        {
            var w = Field();
            const int x = 16, y = 16;
            if (power == PaintGrass) w.ApplyBrush(PaintDesert, x, y, 4);
            if (power == Demolish) w.ApplyBrush(PlantForest, x, y, 4);
            if (power is BlessUnit or Plague or InspireSpark or SpawnSettlers or TimeQuake)
                w.ApplyBrush(SpawnTribe, x, y, 1);
            if (power == BlessUnit) w.ApplyBrush(Plague, x, y, 6);
            if (power == FertileBloom) w.ApplyBrush(PaintDesert, x, y, 3);
            int old = w.Units.Count;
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
                SpawnTribe => w.Settlements.Count == 1,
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
        w.ApplyBrush(SpawnTribe, 16, 16, 1);
        var camp = w.Buildings.Single();
        foreach (var u in w.Units) { u.X = u.TargetX = 42.5f; u.Y = u.TargetY = 38.5f; }
        w.ApplyBrush(Wildfire, 17, 16, 0);
        w.ApplyBrush(Wildfire, 16, 15, 0);
        w.ApplyBrush(Wildfire, 16, 17, 0);
        w.ApplyBrush(Wildfire, 15, 16, 0);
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
            w.ApplyBrush(SpawnTribe, 16, 16, 0);
            w.ApplyBrush(Wildfire, 16, 16, 5);
            Check(w.Buildings[0].Burning, "burning structure");
            w.ApplyBrush(p, 16, 16, 6);
            Check(w.GetStats().BurningTiles == 0 && !w.Buildings[0].Burning, $"extinguish {p}");
        }

        w = Field();
        w.ApplyBrush(SpawnTribe, 16, 16, 1);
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
        a.ApplyBrush(SpawnTribe, 10, 10, 0);
        var s = a.Settlements.Single();
        Check(Has(a, TribeFounded) && a.PickSettlement(10, 10) == s && s.Population is >= 5 and <= 7, "found");
        int start = s.Population;
        a.ApplyBrush(SpawnTribe, 28, 10, 0);
        Check(a.Settlements.Count == 1 && s.Population - start is 2 or 3, "reinforce at 18");
        a.ApplyBrush(SpawnTribe, 29, 10, 0);
        Check(a.Settlements.Count == 2 && s.ColorRgba != a.Settlements[1].ColorRgba, "new at 19");

        SandboxWorld Village()
        {
            var w = Field();
            w.ApplyBrush(PlantForest, 14, 16, 3);
            w.ApplyBrush(SprinkleOre, 16, 16, 9);
            w.ApplyBrush(SpawnTribe, 16, 16, 1);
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
        Check(fast.Buildings.Select(b => b.Kind).SequenceEqual(Enum.GetValues<BuildingKind>()) &&
            fast.Buildings.All(b => fast.GetTile(b.TileX, b.TileY).SettlementId == b.SettlementId &&
                fast.GetTile(b.TileX, b.TileY).IsWalkable && b.BuildProgress == 1), "construction");
        Check(fast.TilesSpan.ToArray().Any(t => t.Terrain == TerrainKind.Farmland), "farming");
        Check(eras.SequenceEqual(new[] { 0, 1, 2 }) && normal.Settlements[0].Era == 0 &&
            Events(fast).Count(e => e.Kind == EraUp) == 2, "accelerated progression");
        normal.StepSimulation(65);
        Check(normal.Settlements[0].Era == 2, "natural progression");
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
        Check(w.Units.Count == 600 && w.Settlements.Count == 32 && w.Meteors.Count == 16 &&
            w.Clouds.Count == 24 && w.Volcanoes.Count == 24, "saturated caps");
        var sw = new Stopwatch();
        for (int i = 0; i < 2000; i++)
        {
            if (i % 5 == 0) w.ApplyBrush((GodPower)(i / 5 % 26), i * 17 % w.Width, i * 13 % w.Height, 4);
            sw.Start();
            w.StepSimulation(.05f);
            sw.Stop();
            Check(w.Units.Count <= 600 && w.Buildings.Count <= 400 && w.Settlements.Count <= 32 &&
                w.Volcanoes.Count <= 24 && w.Clouds.Count <= 24 && w.Meteors.Count <= 16, "caps");
            bool Inside(float x, float y) => x >= .5f && x <= w.Width - .5f && y >= .5f && y <= w.Height - .5f;
            foreach (var u in w.Units)
                Check(Inside(u.X, u.Y) && Inside(u.TargetX, u.TargetY) && float.IsFinite(u.Vx) && float.IsFinite(u.Vy)
                    && float.IsFinite(u.AnimPhase), "unit motion");
            Check(w.Clouds.All(c => Inside(c.X, c.Y)) && w.Meteors.All(m =>
                Inside(m.StartX, m.StartY) && Inside(m.TargetX, m.TargetY) && m.Progress is >= 0 and <= 1) &&
                w.Buildings.All(b => w.InBounds(b.TileX, b.TileY)) && w.Volcanoes.All(v => w.InBounds(v.TileX, v.TileY))
                && w.Settlements.All(s => w.InBounds(s.CenterX, s.CenterY)), "entity bounds");
        }
        double mean = sw.Elapsed.TotalMilliseconds / 2000;
        Console.WriteLine($"2,000 ticks, {mean:F3} ms/step");
        Check(mean < 1000.0 / 120, "simulation budget");
    }
}
#endif
