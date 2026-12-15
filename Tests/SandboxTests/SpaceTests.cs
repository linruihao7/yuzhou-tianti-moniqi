#if SANDBOX_TESTS
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Cosmos.Core.Sandbox;
using K = Cosmos.Core.Sandbox.CelestialKind;
using C = Cosmos.Core.Sandbox.SpaceCraftKind;
using E = Cosmos.Core.Sandbox.SpaceEventKind;
using P = Cosmos.Core.Sandbox.SpacePower;
using S = Cosmos.Core.Sandbox.StarSystemPreset;

namespace Cosmos.SandboxTests;

internal static class SpaceTests
{
    private static int assertions;
    private const float Dt = SpaceSystem.FixedDelta;

    public static int RunAll()
    {
        assertions = 0;
        SpacePresetsAndOrbits();
        SpacePowersAll16();
        DysonFiveStageEvolution();
        SpaceSurfaceBidirectionalBridge();
        SpaceDeterminism();
        SpaceStress2000Ticks();
        Console.WriteLine($"Phase 3 space: {assertions:N0} checks passed");
        return assertions;
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException($"Phase 3: {message}");
        assertions++;
    }

    private static SpaceSystem SystemOf(S preset = S.SingleStar, int seed = 314159)
    {
        var s = new SpaceSystem();
        s.Generate(seed, preset);
        return s;
    }

    private static SandboxWorld Surface(int kingdoms = 0)
    {
        var w = new SandboxWorld(97, 65);
        w.Generate(20261215, MapTemplate.BlankOcean, false);
        w.ApplyBrush(GodPower.PaintGrass, 48, 32, 100);
        for (int i = 0; i < kingdoms; i++)
            Check(w.ApplyBrush(GodPower.SpawnTribe, 20 + i * 52, 32, 1).Applied,
                "surface tribe creation");
        Check(w.Kingdoms.Count == kingdoms, "surface kingdom count");
        w.DrainEvents([]);
        return w;
    }

    private static CelestialBody Home(SpaceSystem s) =>
        s.HomePlanet ?? throw new InvalidOperationException("Phase 3: missing home planet");

    private static Vector3 Pos(CelestialBody b) => new(b.X, b.Y, b.Z);
    private static Vector3 Vel(CelestialBody b) => new(b.Vx, b.Vy, b.Vz);

    private static bool Finite(float x, float y, float z) =>
        float.IsFinite(x) && float.IsFinite(y) && float.IsFinite(z);

    private static List<SpaceEvent> Events(SpaceSystem s)
    {
        List<SpaceEvent> events = [];
        Check(s.DrainEvents(events) == events.Count, "space event count");
        return events;
    }

    private static void Expect(SpaceSystem s, E kind) =>
        Check(Events(s).Any(e => e.Kind == kind), $"missing event {kind}");

    private static List<SandboxEvent> SurfaceEvents(SandboxWorld w)
    {
        List<SandboxEvent> events = [];
        Check(w.DrainEvents(events) == events.Count, "surface event count");
        return events;
    }

    private static int Power(SpaceSystem s, P power, Vector3 p, SandboxWorld? w = null)
    {
        var result = s.ApplyPower(power, p.X, p.Y, p.Z, surface: w);
        Check(result.Applied, $"{power}: {result.Message}");
        return result.SpawnedId;
    }

    private static void Advance(SpaceSystem s, int ticks, SandboxWorld? w = null)
    {
        for (int i = 0; i < ticks; i++) s.Step(Dt, w);
    }

    private static void Validate(SpaceSystem s)
    {
        Check(s.Bodies.Count <= 48 && s.Asteroids.Count <= 120 &&
            s.Crafts.Count <= 64 && s.Beams.Count <= 48, "collection caps");
        Check(double.IsFinite(s.ElapsedSeconds) && float.IsFinite(s.HomePlanetFlux) &&
            s.HomePlanetFlux >= 0f, "finite clock and radiation");

        int bodies = 0, stars = 0, holes = 0, colonies = 0, rings = 0;
        int rocks = 0, stations = 0, fleets = 0;

        foreach (var b in s.Bodies)
        {
            Check(Finite(b.X, b.Y, b.Z) && Finite(b.Vx, b.Vy, b.Vz), "body kinematics");
            Check(Finite(b.Mass, b.Radius, b.Temperature) && b.Mass > 0f &&
                b.Radius > 0f && Finite(b.SpinAngle, b.SpinSpeed, b.FlareCooldown),
                "body physical parameters");
            Check(float.IsFinite(b.DefenseHp) && float.IsFinite(b.MaxDefenseHp) &&
                b.ColonyLevel is >= 0 and <= 5 && b.ColonyPopulation >= 0, "colony state");
            Check(Vel(b).LengthSquared() <= 3600.1f, "body velocity cap");
            if (!b.Alive) continue;
            bodies++;
            if (b.Kind == K.Star) stars++;
            if (b.Kind == K.BlackHole) holes++;
            if (b.Kind == K.Star && b.HasDysonRing) rings++;
            if (b.Id != 1 && b.ColonyLevel > 0) colonies++;
        }

        foreach (var a in s.Asteroids)
        {
            Check(Finite(a.X, a.Y, a.Z) && Finite(a.Vx, a.Vy, a.Vz) &&
                float.IsFinite(a.Radius) && a.Radius > 0f, "asteroid state");
            Check(a.Vx * a.Vx + a.Vy * a.Vy + a.Vz * a.Vz <= 3600.1f,
                "asteroid velocity cap");
            if (a.Alive) rocks++;
        }

        foreach (var c in s.Crafts)
        {
            Check(Finite(c.X, c.Y, c.Z) && Finite(c.Vx, c.Vy, c.Vz) &&
                Finite(c.Hp, c.MaxHp, c.Yaw), "craft kinematics");
            Check(Finite(c.OrbitAngle, c.OrbitRadius, c.CargoOre) &&
                float.IsFinite(c.AttackDamage) && float.IsFinite(c.FireCooldown) &&
                c.Hp >= 0f && c.Hp <= c.MaxHp, "craft systems");
            if (!c.Alive) continue;
            if (c.Kind == C.Station) stations++;
            else fleets++;
        }

        foreach (var beam in s.Beams)
            Check(Finite(beam.FromX, beam.FromY, beam.FromZ) &&
                Finite(beam.ToX, beam.ToY, beam.ToZ) &&
                Finite(beam.Width, beam.Life, beam.MaxLife) &&
                beam.Width > 0f && beam.Life > 0f && beam.Life <= beam.MaxLife,
                "beam geometry and lifetime");

        var stats = s.GetStats();
        Check(stats.Bodies == bodies && stats.Stars == stars && stats.BlackHoles == holes &&
            stats.Asteroids == rocks && stats.Colonies == colonies && stats.DysonRings == rings,
            "body statistics");
        Check(stats.Stations == stations && stats.Fleets == fleets &&
            stats.SpacefaringKingdoms is >= 0 and <= 32 &&
            stats.HomePlanetAlive == (s.HomePlanet != null) &&
            stats.HomePlanetFlux == s.HomePlanetFlux, "civilization statistics");
    }

    private static void SpacePresetsAndOrbits()
    {
        Check(Enum.GetValues<S>().Length == 4, "preset count");
        Check(SpaceSystem.BodyCap == 48 && SpaceSystem.AsteroidCap == 120 &&
            SpaceSystem.SpaceCraftCap == 64 && SpaceSystem.SpaceBeamCap == 48 &&
            Dt == .05f && SpaceSystem.GravityG == 12f &&
            SpaceSystem.WorldExtent == 180f, "kernel constants");

        foreach (var preset in Enum.GetValues<S>())
        foreach (int seed in new[] { 0, 42, -731, int.MaxValue })
        {
            var s = SystemOf(preset, seed);
            var h = Home(s);
            var stats = s.GetStats();
            Check(s.Seed == seed && s.Preset == preset && s.ElapsedSeconds == 0,
                "generation reset");
            Check(h.Id == 1 && h.Kind == K.HomePlanet && h.Radius == 2.8f &&
                s.GetBody(1) == h && s.Bodies.Count(b => b.Kind == K.HomePlanet) == 1,
                "unique home planet");
            Check(s.PickBody(h.X, h.Y, h.Z, 0f) == h &&
                s.GetBody(0) == null && s.PickBody(float.NaN, 0, 0) == null, "body picking");

            var (count, stars, holes, rocks, radius, mass) = preset switch
            {
                S.SingleStar => (7, 1, 0, 36, 38f, 120f),
                S.BinaryStars => (6, 2, 0, 0, 52f, 190f),
                S.BlackHoleSystem => (5, 1, 1, 64, 64f, 240f),
                _ => (1, 0, 0, 0, 0f, 0f)
            };
            Check(stats.Bodies == count && stats.Stars == stars &&
                stats.BlackHoles == holes && stats.Asteroids == rocks, $"preset {preset}");
            Check(MathF.Abs(Pos(h).Length() - radius) < .001f, "initial orbital radius");
            if (radius > 0f)
            {
                Check(MathF.Abs(Vel(h).Length() - MathF.Sqrt(12f * mass / radius)) < .001f,
                    "circular orbital velocity");
                Check(MathF.Abs(Vector3.Dot(Pos(h), Vel(h))) < .001f &&
                    MathF.Abs(s.HomePlanetFlux - 1f) < .001f, "tangent and initial flux");
            }
            else Check(Pos(h) == Vector3.Zero && Vel(h) == Vector3.Zero, "empty void");

            if (preset == S.SingleStar)
                Check(s.Bodies.Any(b => b.Kind == K.Moon && b.Radius == .9f) &&
                    s.Bodies.Any(b => b.Kind == K.GasGiant && b.HasRings), "moon and rings");

            foreach (float invalid in new[] { float.NaN, float.PositiveInfinity, -1f, 0f })
                s.Step(invalid);
            Check(s.ElapsedSeconds == 0, "invalid delta ignored");
            Vector3 previous = Pos(h);
            float swept = 0f;
            for (int i = 0; i < 400; i++)
            {
                s.Step(Dt);
                Validate(s);
                Check(s.HomePlanet == h && h.Alive, $"{preset} home survival");
                Vector3 current = Pos(h);
                if (radius > 0f)
                {
                    float r = current.Length();
                    Check(r > radius * .75f && r < radius * 1.25f, "bounded home orbit");
                    float angle = MathF.Atan2(Vector3.Cross(previous, current).Length(),
                        Vector3.Dot(previous, current));
                    Check(angle > .0001f && angle < .03f &&
                        Vector3.Distance(previous, current) < 1f, "smooth orbital motion");
                    swept += angle;
                }
                else Check(current == Vector3.Zero, "void remains stationary");
                previous = current;
            }
            Check(Math.Abs(s.ElapsedSeconds - 20d) < 1e-8, "400 fixed ticks");
            if (radius > 0f) Check(swept > 1f, "substantial orbital travel");
        }
    }

    private static void SpacePowersAll16()
    {
        Check(Enum.GetValues<P>().Length == 16, "space power count");
        var s = SystemOf();
        var h = Home(s);
        Vector3 hp = Pos(h);
        foreach (var (power, kind, x) in new[]
        {
            (P.SpawnStar, K.Star, 130f), (P.SpawnRockyPlanet, K.RockyPlanet, 32f),
            (P.SpawnGasGiant, K.GasGiant, 58f), (P.SpawnIceWorld, K.IceWorld, 90f),
            (P.SpawnBlackHole, K.BlackHole, -130f)
        })
        {
            int id = Power(s, power, new(x, 0, 0));
            var b = s.GetBody(id) ?? throw new InvalidOperationException("missing spawned body");
            Check(b.Kind == kind && b.X == x && b.Alive, $"spawn {kind}");
            if (kind == K.RockyPlanet)
                Check(MathF.Abs(b.Vz - MathF.Sqrt(1440f / x)) < .001f, "automatic orbit");
            if (kind == K.GasGiant) Check(b.HasRings, "spawned gas giant rings");
            Expect(s, E.BodySpawned);
        }

        int before = s.Asteroids.Count;
        Power(s, P.SpawnAsteroidBelt, new(0, 0, 70));
        Check(s.Asteroids.Count - before is >= 18 and <= 24, "asteroid belt size");
        Expect(s, E.BodySpawned);

        int station = Power(s, P.SpawnSpaceStation, hp);
        var dock = s.Crafts.Single(c => c.Id == station);
        Check(dock.Kind == C.Station && dock.HostBodyId == 1 &&
            dock.ColorRgba == 0x66e8ffffu && s.PickCraft(dock.X, dock.Y, dock.Z, 0) == dock,
            "federation station");
        Expect(s, E.StationBuilt);
        Power(s, P.SpawnSpaceFleet, hp);
        Check(s.Crafts.Count(c => c.Kind == C.Warship) == 2 &&
            s.Crafts.Any(c => c.Kind == C.Harvester), "fleet composition");
        Expect(s, E.RocketLaunched);
        int ark = Power(s, P.LaunchColonyArk, hp);
        Check(s.Crafts.Any(c => c.Id == ark && c.Kind == C.ColonyArk &&
            c.TargetBodyId > 1), "ark destination");
        Expect(s, E.RocketLaunched);

        s = SystemOf();
        h = Home(s);
        int rogue = Power(s, P.ThrowAsteroid, Pos(h));
        Check(s.Asteroids.Any(a => a.Id == rogue && a.Rogue && a.TargetBodyId == 1),
            "guided asteroid");
        Expect(s, E.BodySpawned);
        Advance(s, 30);
        Check(s.Asteroids.All(a => a.Id != rogue), "impactor consumed");
        Expect(s, E.PlanetImpact);

        s = SystemOf();
        var star = s.Bodies.Single(b => b.Kind == K.Star);
        Power(s, P.SolarFlare, Pos(star));
        Check(star.FlareCooldown > 0f && s.Beams.Count == 16, "radial flare beams");
        Expect(s, E.SolarFlareBurst);
        Power(s, P.OrbitalStrike, Pos(Home(s)));
        Check(s.Beams.Any(b => b.IsOrbitalStrike), "orbital strike beam");
        Expect(s, E.OrbitalBeamFired);
        Power(s, P.OrbitalSupply, Pos(Home(s)));
        Expect(s, E.SupplyDropped);
        Power(s, P.BuildDysonRing, Pos(star));
        Check(star.HasDysonRing && s.GetStats().DysonRings == 1, "Dyson ring");
        Expect(s, E.DysonCompleted);
        Power(s, P.BuildDysonRing, Pos(star));
        Check(star.DysonStage == 2 && s.GetStats().DysonRings == 1, "Dyson upgrade preserves ring count");
        Expect(s, E.DysonCompleted);

        Vector3 velocity = Vel(Home(s));
        var rock = s.Asteroids[0];
        Vector3 rockVelocity = new(rock.Vx, rock.Vy, rock.Vz);
        Power(s, P.GravityPulse, Vector3.Zero);
        Check(Vel(Home(s)) != velocity && new Vector3(rock.Vx, rock.Vy, rock.Vz) != rockVelocity,
            "gravity pulse changes trajectories");
        Expect(s, E.PlanetImpact);
        velocity = Vel(Home(s));
        Power(s, P.TriggerSupernova, Pos(star));
        Check(star.Kind == K.NebulaRemnant && !star.HasDysonRing &&
            Vel(Home(s)) != velocity && s.GetStats().Stars == 0, "supernova remnant and kick");
        Expect(s, E.SupernovaBlast);

        s = SystemOf(S.EmptyVoid);
        int hole = Power(s, P.SpawnBlackHole, new(50, 0, 0));
        int victim = Power(s, P.SpawnRockyPlanet, new(52, 0, 0));
        var blackHole = s.GetBody(hole)!;
        float mass = blackHole.Mass;
        Events(s);
        s.Step(Dt);
        Check(blackHole.Mass > mass && s.GetBody(victim) == null, "black hole accretion");
        Expect(s, E.BodyDevoured);
        Check(!s.ApplyPower(P.SpawnStar, float.NaN, 0, 0).Applied &&
            !s.ApplyPower(P.SolarFlare, 0, 0, 0).Applied, "invalid power targets");
        Validate(s);
    }

    private static void SpaceSurfaceBidirectionalBridge()
    {
        var w = Surface(1);
        var k = w.Kingdoms.Single();
        var city = w.Settlements.Single();
        var s = SystemOf(S.EmptyVoid);
        Power(s, P.SpawnRockyPlanet, new(20, 0, 0));
        k.Era = 7;
        s.Step(Dt, w);
        Check(s.GetStats().SpacefaringKingdoms == 1 && Home(s).OwnerKingdomId == k.Id &&
            Home(s).OwnerPath == k.Path && Home(s).OwnerColorRgba == k.ColorRgba,
            "surface ownership synchronization");
        foreach (var kind in new[] { C.Station, C.ColonyArk, C.Warship })
            Check(s.Crafts.Any(c => c.Kind == kind && c.KingdomId == k.Id),
                $"automatic {kind}");
        var launches = Events(s);
        Check(launches.Any(e => e.Kind == E.StationBuilt) &&
            launches.Any(e => e.Kind == E.RocketLaunched), "automatic launch events");

        Advance(s, 98, w);
        Check(s.GetStats().Colonies == 1 &&
            s.Bodies.Any(b => b.ColonyLevel == 1 && b.OwnerKingdomId == k.Id),
            "successful autonomous colonization");
        Expect(s, E.PlanetColonized);
        int ore = city.Ore, tech = k.TechProgress;
        s.Step(Dt, w);
        Check(city.Ore == ore + 8 && k.TechProgress == tech + 14 &&
            city.TechProgress == k.TechProgress, "five-second colony tribute");
        Check(!w.DeliverSpaceTribute(0, 1, 1) && !w.DeliverSpaceTribute(k.Id, -1, 1) &&
            !w.DeliverSpaceTribute(k.Id, 0, 0), "invalid tribute rejected");
        Check(w.DeliverSpaceTribute(k.Id, 3, 7) && city.Ore == ore + 11 &&
            k.TechProgress == tech + 21, "direct tribute");

        w = Surface(1);
        k = w.Kingdoms.Single();
        w.Buildings.First(b => b.Alive).Kind = BuildingKind.Launchpad;
        s = SystemOf();
        s.Step(Dt, w);
        Check(k.Era < 7 && s.GetStats().SpacefaringKingdoms == 1 &&
            s.Crafts.Any(c => c.Kind == C.Harvester), "launchpad unlocks spaceflight");
        Advance(s, 10, w);
        Check(s.Crafts.Count(c => c.Kind == C.Station) == 1, "no duplicate automatic station");

        w = Surface(1);
        k = w.Kingdoms.Single();
        s = SystemOf();
        tech = k.TechProgress;
        Power(s, P.OrbitalSupply, Pos(Home(s)), w);
        Check(k.TechProgress == tech + 90 && w.Units.Any(u => u.Blessed) &&
            w.TilesSpan.ToArray().Any(t => t.Ore != OreKind.None), "real orbital supply");
        Check(SurfaceEvents(w).Any(e => e.Kind == SandboxEventKind.InspirePulse),
            "surface inspiration event");

        w = Surface();
        Power(s, P.OrbitalStrike, Pos(Home(s)), w);
        var damage = SurfaceEvents(w);
        Check(w.Meteors.Count == 1 && damage.Any(e => e.Kind == SandboxEventKind.MeteorLaunch) &&
            damage.Any(e => e.Kind == SandboxEventKind.LightningStrike), "strike surface effects");
        w.StepSimulation(.85f);
        Check(SurfaceEvents(w).Any(e => e.Kind == SandboxEventKind.MeteorImpact) &&
            w.TilesSpan.ToArray().Any(t => t.Terrain == TerrainKind.Crater), "real impact crater");

        w = Surface();
        s = SystemOf();
        Power(s, P.ThrowAsteroid, Pos(Home(s)), w);
        Advance(s, 30, w);
        Check(w.Meteors.Count > 0 && SurfaceEvents(w).Any(e =>
            e.Kind == SandboxEventKind.MeteorLaunch), "rogue asteroid reaches surface");
        w.ApplyBrush(GodPower.PlantForest, 48, 32, 100);
        Power(s, P.SolarFlare, Vector3.Zero, w);
        Check(w.GetStats().BurningTiles > 0 && w.TilesSpan.ToArray().Any(t => t.Temperature > 22),
            "flare heats and ignites surface");

        foreach (bool hot in new[] { true, false })
        {
            w = Surface();
            s = SystemOf(S.EmptyVoid);
            float distance = hot ? 22f : 100f;
            Power(s, P.SpawnStar, new(distance, 0, 0));
            Home(s).Vz = MathF.Sqrt(1440f / distance);
            long initial = w.TilesSpan.ToArray().Sum(t => (long)t.Temperature);
            Advance(s, 59, w);
            Check(w.TilesSpan.ToArray().Sum(t => (long)t.Temperature) == initial,
                "climate feedback waits three seconds");
            s.Step(Dt, w);
            long final = w.TilesSpan.ToArray().Sum(t => (long)t.Temperature);
            Check(hot ? s.HomePlanetFlux > 1.75f && final > initial :
                s.HomePlanetFlux < .42f && final < initial, "radiation changes surface climate");
            Expect(s, E.ClimateShift);
        }

        w = Surface(2);
        foreach (var kingdom in w.Kingdoms) kingdom.Era = 7;
        Check(w.DeclareWar(1, 2), "surface declaration of war");
        s = SystemOf();
        s.Step(Dt, w);
        Check(s.GetStats().SpacefaringKingdoms == 2 &&
            s.Crafts.Any(c => c.Kind == C.Warship && c.TargetCraftId != 0 &&
                c.FireCooldown > 0f) && s.Crafts.Any(c => c.Hp < c.MaxHp) &&
            s.Beams.Count > 0, "warships engage hostile kingdom");
        Expect(s, E.SpaceBattle);
    }

    private static void SpaceDeterminism()
    {
        var a = SystemOf(S.BinaryStars, -918273);
        var b = SystemOf(S.BinaryStars, -918273);
        var wa = Surface(2);
        var wb = Surface(2);
        foreach (var w in new[] { wa, wb })
        {
            foreach (var k in w.Kingdoms) k.Era = 7;
            Check(w.DeclareWar(1, 2), "deterministic war setup");
        }

        static byte[] Snapshot(SpaceSystem s, SandboxWorld w)
        {
            var json = JsonSerializer.Serialize(new
            {
                System = s, Stats = s.GetStats(), Events = Events(s),
                w.Kingdoms, w.Settlements, w.Meteors, Tiles = w.TilesSpan.ToArray(),
                SurfaceEvents = SurfaceEvents(w)
            }, new JsonSerializerOptions { IncludeFields = true });
            return Encoding.UTF8.GetBytes(json);
        }

        Check(Snapshot(a, wa).AsSpan().SequenceEqual(Snapshot(b, wb)), "initial snapshot");
        for (int i = 0; i < 600; i++)
        {
            if (i % 30 == 0)
            {
                P power = (P)((i / 30) % 16);
                Vector3 p = power is P.ThrowAsteroid or P.OrbitalStrike or P.OrbitalSupply
                    ? Pos(Home(a)) : new(65f + i % 37, 3f, -42f);
                var ra = a.ApplyPower(power, p.X, p.Y, p.Z, surface: wa);
                var rb = b.ApplyPower(power, p.X, p.Y, p.Z, surface: wb);
                Check(ra == rb, $"deterministic power result {power}");
            }
            a.Step(Dt, wa);
            b.Step(Dt, wb);
            if (i % 100 == 99)
                Check(Snapshot(a, wa).AsSpan().SequenceEqual(Snapshot(b, wb)),
                    $"byte-identical snapshot tick {i + 1}");
        }

        a.Generate(77);
        b.Generate(77);
        Check(JsonSerializer.Serialize(a) == JsonSerializer.Serialize(b) &&
            a.Crafts.Count == 0 && a.Beams.Count == 0 && Events(a).Count == 0,
            "regeneration resets state");
    }

    private static void SpaceStress2000Ticks()
    {
        var s = SystemOf(S.BinaryStars, 8675309);
        var w = Surface(2);
        foreach (var k in w.Kingdoms) k.Era = 7;
        Check(w.DeclareWar(1, 2), "stress surface war");
        s.Step(Dt, w);

        for (int i = 0; i < 60; i++)
        {
            float angle = i * 2.399963f;
            float r = 85f + i % 5 * 13f;
            P power = (i % 11) switch
            {
                0 => P.SpawnBlackHole,
                1 => P.SpawnStar,
                2 => P.SpawnGasGiant,
                3 => P.SpawnIceWorld,
                _ => P.SpawnRockyPlanet
            };
            s.ApplyPower(power, r * MathF.Cos(angle), i % 9 - 4, r * MathF.Sin(angle));
        }
        for (int i = 0; i < 10; i++) s.ApplyPower(P.SpawnAsteroidBelt, 70 + i, 0, 0);
        for (int i = 0; i < 30; i++) s.ApplyPower(P.SpawnSpaceFleet, 0, 0, 52, surface: w);
        for (int i = 0; i < 4; i++) s.ApplyPower(P.SolarFlare, 0, 0, 0);
        Check(s.Bodies.Count == 48 && s.Asteroids.Count == 120 &&
            s.Crafts.Count == 64 && s.Beams.Count == 48, "all hard caps reached");
        Check(!s.ApplyPower(P.SpawnStar, 10, 0, 0).Applied &&
            !s.ApplyPower(P.SpawnAsteroidBelt, 70, 0, 0).Applied &&
            !s.ApplyPower(P.SpawnSpaceFleet, 0, 0, 52).Applied, "cap rejection");
        Validate(s);

        long elapsed = 0;
        int explosions = 0;
        List<SpaceEvent> events = [];
        for (int i = 0; i < 2000; i++)
        {
            float x = 110f * MathF.Cos(i * .17f), z = 110f * MathF.Sin(i * .17f);
            if (i % 100 == 0 && s.ApplyPower(P.TriggerSupernova, x, 0, z).Applied)
                explosions++;
            if (i % 73 == 0) s.ApplyPower(P.SpawnStar, x, 8, z);
            if (i % 137 == 0) s.ApplyPower(P.SpawnBlackHole, -x, -5, z);
            if (i % 29 == 0) s.ApplyPower(P.SpawnAsteroidBelt, x, 0, z);
            if (i % 41 == 0) s.ApplyPower(P.SpawnSpaceFleet, x, 0, z, surface: w);
            if (i % 53 == 0) s.ApplyPower(P.GravityPulse, x, 0, z);
            if (i % 67 == 0) s.ApplyPower(P.ThrowAsteroid, x, 0, z);
            if (i % 89 == 0) s.ApplyPower(P.SolarFlare, x, 0, z, surface: w);

            long start = Stopwatch.GetTimestamp();
            s.Step(Dt, w);
            elapsed += Stopwatch.GetTimestamp() - start;
            Validate(s);
            s.DrainEvents(events);
            foreach (var e in events)
                Check(Finite(e.X, e.Y, e.Z) && float.IsFinite(e.Magnitude),
                    "finite stress event");
            if (i % 20 == 0) w.StepSimulation(.05f);
        }

        Check(explosions >= 2, "multiple stress supernovas");
        Check(Math.Abs(s.ElapsedSeconds - 100.05) < 1e-6, "stress clock");
        double ms = elapsed * 1000.0 / Stopwatch.Frequency / 2000;
        Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
            "Phase 3 space stress: 2,000 ticks, {0:F3} ms/step", ms));
    }

    private static void DysonFiveStageEvolution()
    {
        string[] labels =
        [
            "戴森采集单机落成 (1/5)",
            "戴森采集弧阵列落成 (2/5)",
            "戴森采集光环闭合 (3/5)",
            "戴森多轨蜂群落成 (4/5)",
            "戴森球壳奇观竣工 (5/5)"
        ];

        var legacy = new CelestialBody();
        Check(legacy.DysonStage == 0 && !legacy.HasDysonRing, "Dyson default state");
        legacy.HasDysonRing = true;
        Check(legacy.DysonStage == 1 && legacy.HasDysonRing, "legacy Boolean creates stage one");
        legacy.DysonStage = 4;
        legacy.HasDysonRing = true;
        Check(legacy.DysonStage == 4, "legacy Boolean preserves advanced construction");
        legacy.DysonStage = 99;
        Check(legacy.DysonStage == 5, "Dyson upper bound");
        legacy.DysonStage = -7;
        Check(legacy.DysonStage == 0 && !legacy.HasDysonRing, "Dyson lower bound");
        legacy.DysonStage = 5;
        legacy.HasDysonRing = false;
        Check(legacy.DysonStage == 0 && !legacy.HasDysonRing, "legacy Boolean clears completed shell");

        var w = Surface(1);
        var kingdom = w.Kingdoms.Single();
        var capital = w.Settlements.Single();
        var s = SystemOf();
        var star = s.Bodies.Single(b => b.Kind == K.Star);

        Check(star.DysonStage == 0 && s.GetStats().DysonRings == 0, "new star has no collectors");
        Events(s);

        for (int stage = 1; stage <= 5; stage++)
        {
            var result = s.ApplyPower(P.BuildDysonRing, star.X, star.Y, star.Z, surface: w);
            Check(result.Applied && result.SpawnedId == star.Id, $"Dyson construction target {stage}");
            Check(result.Message == labels[stage - 1], $"Dyson construction message {stage}");
            Check(star.DysonStage == stage && star.HasDysonRing, $"Dyson stage {stage}");
            Check(star.OwnerKingdomId == kingdom.Id, $"Dyson owner {stage}");
            Check(s.GetStats().DysonRings == 1, $"Dyson counts equipped stars at stage {stage}");

            var completed = Events(s).Where(e => e.Kind == E.DysonCompleted).ToArray();
            Check(completed.Length == 1 && completed[0].Label == labels[stage - 1] &&
                completed[0].Magnitude > 0f && float.IsFinite(completed[0].Magnitude),
                $"Dyson completion event {stage}");

            int ore = capital.Ore;
            int tech = kingdom.TechProgress;
            Advance(s, 99, w);
            Check(capital.Ore == ore && kingdom.TechProgress == tech, $"no premature Dyson tribute {stage}");
            s.Step(Dt, w);
            Check(capital.Ore == ore + 20 * stage && kingdom.TechProgress == tech + 55 * stage &&
                capital.TechProgress == kingdom.TechProgress, $"scaled Dyson tribute {stage}");
            Validate(s);
            Events(s);
        }

        var capped = s.ApplyPower(P.BuildDysonRing, star.X, star.Y, star.Z, surface: w);
        Check(!capped.Applied && capped.SpawnedId == star.Id && star.DysonStage == 5, "sixth Dyson construction rejected");
        Check(!Events(s).Any(e => e.Kind == E.DysonCompleted), "no duplicate completion event at stage cap");

        Power(s, P.TriggerSupernova, Pos(star), w);
        Check(star.Kind == K.NebulaRemnant && star.DysonStage == 0 && !star.HasDysonRing && s.GetStats().DysonRings == 0,
            "supernova removes complete Dyson shell");
        Expect(s, E.SupernovaBlast);

        var absent = s.ApplyPower(P.BuildDysonRing, 0, 0, 0);
        Check(!absent.Applied && absent.SpawnedId == 0, "cannot build around a stellar remnant");

        var binary = SystemOf(S.BinaryStars);
        var stars = binary.Bodies.Where(b => b.Kind == K.Star).ToArray();
        Check(stars.Length == 2, "binary Dyson fixture");
        Power(binary, P.BuildDysonRing, Pos(stars[0]));
        Power(binary, P.BuildDysonRing, Pos(stars[0]));
        Power(binary, P.BuildDysonRing, Pos(stars[1]));
        Check(stars[0].DysonStage == 2 && stars[1].DysonStage == 1 && binary.GetStats().DysonRings == 2,
            "independent binary Dyson stages");
        Validate(binary);
    }
}
#endif
