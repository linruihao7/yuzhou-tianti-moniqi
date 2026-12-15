using V = System.Numerics.Vector3;
using K = Cosmos.Core.Sandbox.CelestialKind;
using C = Cosmos.Core.Sandbox.SpaceCraftKind;
using E = Cosmos.Core.Sandbox.SpaceEventKind;
using P = Cosmos.Core.Sandbox.SpacePower;

namespace Cosmos.Core.Sandbox;

public sealed class SpaceSystem
{
    public const int BodyCap = 48;
    public const int AsteroidCap = 120;
    public const int SpaceCraftCap = 64;
    public const int SpaceBeamCap = 48;
    public const float WorldExtent = 180f;
    public const float GravityG = 12.0f;
    public const float FixedDelta = 0.05f;

    private const float Softening = 1.6f;
    private const float MaxSpeed = 60f;
    private const uint Federation = 0x66e8ffffu;
    private const uint Fire = 0xff763effu;
    private const uint Gold = 0xffd56affu;

    private readonly List<CelestialBody> bodies = new(BodyCap);
    private readonly List<SpaceAsteroid> asteroids = new(AsteroidCap);
    private readonly List<SpaceCraft> crafts = new(SpaceCraftCap);
    private readonly List<SpaceBeam> beams = new(SpaceBeamCap);
    private readonly Queue<SpaceEvent> events = new();
    private readonly List<SandboxKingdom> civilizations = new(32);
    private readonly V[] acceleration = new V[BodyCap];
    private readonly HashSet<ushort> launchpads = [];
    private readonly Dictionary<ushort, long> launchTimes = [];

    private ulong state;
    private long tick;
    private double remainder;
    private int nextBody, nextAsteroid, nextCraft;
    private float fluxScale;
    private int climate;
    private long climateSince;

    public int Seed { get; private set; }
    public StarSystemPreset Preset { get; private set; }
    public double ElapsedSeconds { get; private set; }
    public float HomePlanetFlux { get; private set; } = 1f;

    public IReadOnlyList<CelestialBody> Bodies { get; }
    public IReadOnlyList<SpaceAsteroid> Asteroids { get; }
    public IReadOnlyList<SpaceCraft> Crafts { get; }
    public IReadOnlyList<SpaceBeam> Beams { get; }

    public CelestialBody? HomePlanet =>
        GetBody(1) is { Alive: true, Kind: K.HomePlanet } b ? b : null;

    public SpaceSystem()
    {
        Bodies = bodies.AsReadOnly();
        Asteroids = asteroids.AsReadOnly();
        Crafts = crafts.AsReadOnly();
        Beams = beams.AsReadOnly();
        Generate(0);
    }

    private ulong Next()
    {
        unchecked
        {
            ulong z = state += 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }

    private int Next(int bound) => (int)(Next() % (uint)bound);
    private float Random01() => (Next() >> 40) * (1f / 16777216f);
    private float Range(float min, float max) => min + (max - min) * Random01();

    private static V Pos(CelestialBody b) => new(b.X, b.Y, b.Z);
    private static V Pos(SpaceAsteroid a) => new(a.X, a.Y, a.Z);
    private static V Pos(SpaceCraft c) => new(c.X, c.Y, c.Z);
    private static V Vel(CelestialBody b) => new(b.Vx, b.Vy, b.Vz);
    private static V Vel(SpaceAsteroid a) => new(a.Vx, a.Vy, a.Vz);

    private static void SetPos(CelestialBody b, V p) => (b.X, b.Y, b.Z) = (p.X, p.Y, p.Z);
    private static void SetPos(SpaceAsteroid a, V p) => (a.X, a.Y, a.Z) = (p.X, p.Y, p.Z);
    private static void SetPos(SpaceCraft c, V p) => (c.X, c.Y, c.Z) = (p.X, p.Y, p.Z);
    private static void SetVel(CelestialBody b, V v) => (b.Vx, b.Vy, b.Vz) = (v.X, v.Y, v.Z);
    private static void SetVel(SpaceAsteroid a, V v) => (a.Vx, a.Vy, a.Vz) = (v.X, v.Y, v.Z);

    private static bool Finite(V v) =>
        float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);

    private static V Unit(V v)
    {
        float m = MathF.Max(MathF.Abs(v.X), MathF.Max(MathF.Abs(v.Y), MathF.Abs(v.Z)));
        return m > 1e-7f && float.IsFinite(m) ? V.Normalize(v / m) : V.UnitX;
    }

    private static V Limit(V v, float max = MaxSpeed) =>
        !Finite(v) ? V.Zero : v.LengthSquared() > max * max ? Unit(v) * max : v;

    private static V Radial(float angle, float inclination = 0f) =>
        new(MathF.Cos(angle), MathF.Sin(angle) * MathF.Sin(inclination),
            MathF.Sin(angle) * MathF.Cos(inclination));

    private static V Circular(V offset, float mass)
    {
        float r = offset.Length();
        if (r < .01f || mass <= 0f) return V.Zero;
        V tangent = V.Cross(offset, V.UnitY);
        if (tangent.LengthSquared() < 1e-6f) tangent = V.Cross(offset, V.UnitZ);
        return Unit(tangent) * MathF.Sqrt(GravityG * mass / r);
    }

    private static bool Primary(CelestialBody b) => b.Kind is K.Star or K.BlackHole;
    private static bool Planet(CelestialBody b) =>
        b.Kind is K.HomePlanet or K.RockyPlanet or K.GasGiant or K.IceWorld or K.Moon;

    private static bool Colonizable(CelestialBody b) =>
        b.Alive && b.Kind is K.RockyPlanet or K.IceWorld or K.GasGiant or K.Moon
        && b.ColonyLevel == 0;

    private void Emit(E kind, V p, float magnitude, uint color, string label)
    {
        if (events.Count >= 2048) events.Dequeue();
        events.Enqueue(new(kind, p.X, p.Y, p.Z, magnitude, color, label));
    }

    private void Beam(V start, V end, uint color, float width = .14f,
        float life = .35f, bool strike = false)
    {
        if (beams.Count >= SpaceBeamCap) beams.RemoveAt(0);
        beams.Add(new(start.X, start.Y, start.Z, end.X, end.Y, end.Z,
            color, width, life, life, strike));
    }

    public int DrainEvents(List<SpaceEvent> destination)
    {
        destination.Clear();
        while (events.TryDequeue(out var e)) destination.Add(e);
        return destination.Count;
    }

    public CelestialBody? GetBody(int id)
    {
        if (id <= 0) return null;
        foreach (var b in bodies)
            if (b.Id == id) return b;
        return null;
    }

    private CelestialBody? Nearest(V p, Func<CelestialBody, bool> filter,
        float radius = float.PositiveInfinity)
    {
        CelestialBody? result = null;
        float best = radius * radius;
        foreach (var b in bodies)
        {
            if (!b.Alive || !filter(b)) continue;
            float d = V.DistanceSquared(p, Pos(b));
            if (d > best || (result != null && d == best)) continue;
            best = d;
            result = b;
        }
        return result;
    }

    public CelestialBody? PickBody(float x, float y, float z, float maxRadius = 8f)
    {
        V p = new(x, y, z);
        return Finite(p) && maxRadius >= 0f
            ? Nearest(p, static _ => true, maxRadius) : null;
    }

    public SpaceCraft? PickCraft(float x, float y, float z, float maxRadius = 6f)
    {
        V p = new(x, y, z);
        if (!Finite(p) || !(maxRadius >= 0f)) return null;
        SpaceCraft? result = null;
        float best = maxRadius * maxRadius;
        foreach (var c in crafts)
        {
            if (!c.Alive) continue;
            float d = V.DistanceSquared(p, Pos(c));
            if (d > best || (result != null && d == best)) continue;
            best = d;
            result = c;
        }
        return result;
    }

    public SpaceStats GetStats()
    {
        int count = 0, stars = 0, holes = 0, colonies = 0, rings = 0;
        int rocks = 0, stations = 0, fleets = 0;
        foreach (var b in bodies)
        {
            if (!b.Alive) continue;
            count++;
            if (b.Kind == K.Star) stars++;
            if (b.Kind == K.BlackHole) holes++;
            if (b.Kind == K.Star && b.HasDysonRing) rings++;
            if (b.Kind != K.HomePlanet && b.ColonyLevel > 0) colonies++;
        }
        foreach (var a in asteroids)
            if (a.Alive) rocks++;
        foreach (var c in crafts)
            if (c.Alive)
            {
                if (c.Kind == C.Station) stations++;
                else fleets++;
            }
        return new(count, stars, holes, rocks, colonies, stations, fleets,
            civilizations.Count, HomePlanetFlux, HomePlanet != null, rings);
    }

    private CelestialBody AddBody(K kind, V p, V v, string name,
        float mass, float radius, float temperature, uint color, uint secondary)
    {
        var b = new CelestialBody
        {
            Id = ++nextBody, Kind = kind, Name = name,
            Mass = mass, Radius = radius, Temperature = temperature,
            ColorRgba = color, SecondaryColorRgba = secondary,
            SpinAngle = Range(0f, MathF.Tau), SpinSpeed = Range(.12f, .55f),
            HasRings = kind == K.GasGiant
        };
        SetPos(b, p);
        SetVel(b, Limit(v));
        bodies.Add(b);
        return b;
    }

    private CelestialBody Orbit(K kind, string name, float distance, float angle,
        float primaryMass, float mass, float radius, float temp, uint color, uint tint)
    {
        float tilt = Range(-.055f, .055f);
        V p = Radial(angle, tilt) * distance;
        V v = Radial(angle + MathF.PI / 2f, tilt) * MathF.Sqrt(GravityG * primaryMass / distance);
        return AddBody(kind, p, v, name, mass, radius, temp, color, tint);
    }

    public void Generate(int seed, StarSystemPreset preset = StarSystemPreset.SingleStar)
    {
        if (!Enum.IsDefined(preset)) throw new ArgumentOutOfRangeException(nameof(preset));
        Seed = seed;
        Preset = preset;
        state = unchecked((ulong)(long)seed);
        tick = climateSince = 0;
        remainder = ElapsedSeconds = 0;
        nextBody = nextAsteroid = nextCraft = climate = 0;
        bodies.Clear();
        asteroids.Clear();
        crafts.Clear();
        beams.Clear();
        events.Clear();
        civilizations.Clear();
        launchpads.Clear();
        launchTimes.Clear();
        Array.Clear(acceleration);

        float mass = preset switch
        {
            StarSystemPreset.SingleStar => 120f,
            StarSystemPreset.BinaryStars => 190f,
            StarSystemPreset.BlackHoleSystem => 240f,
            _ => 0f
        };
        float r = preset switch
        {
            StarSystemPreset.SingleStar => 38f,
            StarSystemPreset.BinaryStars => 52f,
            StarSystemPreset.BlackHoleSystem => 64f,
            _ => 0f
        };
        V hp = new(0f, 0f, r);
        var home = AddBody(K.HomePlanet, hp, Circular(hp, mass), "母星",
            1.2f, 2.8f, 288f, 0x398fddffu, 0x89edc5ffu);

        if (preset == StarSystemPreset.SingleStar)
        {
            AddBody(K.Star, V.Zero, V.Zero, "曦阳", 120f, 7.2f, 5800f, Gold, 0xff8a37ffu);
            Orbit(K.RockyPlanet, "烬岩", 20f, .35f, mass, .16f, 1.7f, 690f, 0xba6040ffu, Fire);
            V moonOffset = new(4.65f, 0f, 0f);
            AddBody(K.Moon, hp + moonOffset, Vel(home) + Circular(moonOffset, home.Mass),
                "皎月", .008f, .9f, 215f, 0xc6cbd4ffu, 0x9098aaffu);
            Orbit(K.RockyPlanet, "赤原", 56f, 3.6f, mass, .25f, 2.2f, 230f, 0xc66c4bffu, Gold);
            Orbit(K.GasGiant, "辉环", 82f, 5.1f, mass, 1.4f, 4.6f, 142f, 0xd9a474ffu, Gold);
            Orbit(K.IceWorld, "霜海", 110f, 2.5f, mass, .24f, 2.3f, 91f, 0x91d4edffu, Federation);
            Belt(V.Zero, V.Zero, mass, 66f, 73f, 36);
        }
        else if (preset is StarSystemPreset.BinaryStars or StarSystemPreset.BlackHoleSystem)
        {
            bool hole = preset == StarSystemPreset.BlackHoleSystem;
            float m1 = hole ? 155f : 105f, m2 = mass - m1;
            float separation = hole ? 17f : 15f;
            float omega = MathF.Sqrt(GravityG * mass / (separation * separation * separation));
            float x1 = -separation * m2 / mass, x2 = separation * m1 / mass;
            AddBody(hole ? K.BlackHole : K.Star, new(x1, 0, 0), new(0, 0, omega * x1),
                hole ? "深渊" : "蓝曜", m1, hole ? 4.2f : 5.7f, hole ? 0f : 8900f,
                hole ? 0x100d20ffu : 0x93cdffffu, hole ? Fire : Federation);
            AddBody(K.Star, new(x2, 0, 0), new(0, 0, omega * x2),
                hole ? "苍蓝巨星" : "橙曜", m2, 5.2f, hole ? 9500f : 4500f,
                hole ? 0x8bc9ffffu : 0xffab63ffu, hole ? Federation : Gold);
            Orbit(K.RockyPlanet, "暮岩", hole ? 44f : 39f, 3.9f, mass,
                .21f, 1.9f, 410f, 0xb9654bffu, Fire);
            Orbit(K.GasGiant, "云环", hole ? 97f : 88f, .6f, mass,
                1.3f, 4.5f, 155f, 0xcead83ffu, Gold);
            if (hole) Belt(V.Zero, V.Zero, mass, 75f, 84f, 64);
            else Orbit(K.IceWorld, "冰镜", 115f, 5.4f, mass,
                .3f, 2.5f, 105f, 0x98dbffffu, Federation);
        }

        float initial = Radiation(home);
        fluxScale = initial > 0f ? 1f / initial : 38f * 38f;
        HomePlanetFlux = initial > 0f ? 1f : 0f;
    }

    private int Belt(V center, V drift, float mass, float inner, float outer, int count)
    {
        int first = 0;
        for (int i = 0; i < count && asteroids.Count < AsteroidCap; i++)
        {
            float angle = MathF.Tau * (i + Random01()) / count;
            float tilt = Range(-.065f, .065f), r = Range(inner, outer);
            var a = new SpaceAsteroid { Id = ++nextAsteroid, Radius = Range(.16f, .58f) };
            SetPos(a, center + Radial(angle, tilt) * r);
            float speed = mass > 0f ? MathF.Sqrt(GravityG * mass / r) : Range(.3f, 1.2f);
            SetVel(a, Limit(drift + Radial(angle + MathF.PI / 2f, tilt) * speed));
            asteroids.Add(a);
            if (first == 0) first = a.Id;
        }
        return first;
    }

    public void Step(float simDeltaSeconds, SandboxWorld? surface = null)
    {
        if (!float.IsFinite(simDeltaSeconds) || simDeltaSeconds <= 0f) return;
        if (simDeltaSeconds > (long.MaxValue - tick) / 20.0)
            throw new ArgumentOutOfRangeException(nameof(simDeltaSeconds));

        remainder += simDeltaSeconds;
        while (remainder >= .05 - 1e-10)
        {
            remainder = Math.Max(0d, remainder - .05);
            tick++;
            ElapsedSeconds = tick * .05;
            for (int i = beams.Count - 1; i >= 0; i--)
            {
                var beam = beams[i];
                if (beam.Life <= FixedDelta) beams.RemoveAt(i);
                else beams[i] = beam with { Life = beam.Life - FixedDelta };
            }

            ResolveCollisions(surface);
            Integrate();
            ResolveCollisions(surface);
            MoveAsteroids(surface);
            bodies.RemoveAll(static b => !b.Alive && b.Id != 1);
            asteroids.RemoveAll(static a => !a.Alive);
            crafts.RemoveAll(static c => !c.Alive);

            if (surface != null) SyncSurfaceToSpace(surface);
            MoveCrafts(surface);
            crafts.RemoveAll(static c => !c.Alive);
            SyncSpaceToSurface(surface);
        }
    }

    private static V Gravity(V delta, float mass)
    {
        float d2 = delta.LengthSquared() + Softening * Softening;
        return delta * (GravityG * mass / (d2 * MathF.Sqrt(d2)));
    }

    private void Accelerations()
    {
        Array.Clear(acceleration);
        for (int i = 0; i < bodies.Count; i++)
        {
            var a = bodies[i];
            if (!a.Alive) continue;
            for (int j = i + 1; j < bodies.Count; j++)
            {
                var b = bodies[j];
                if (!b.Alive) continue;
                V d = Pos(b) - Pos(a);
                V g = Gravity(d, 1f);
                float fa = Primary(a) ? 1f : .025f;
                float fb = Primary(b) ? 1f : .025f;
                if (a.Kind == K.HomePlanet && b.Kind == K.Moon) fa = 1f;
                if (b.Kind == K.HomePlanet && a.Kind == K.Moon) fb = 1f;
                acceleration[i] += g * (b.Mass * fb);
                acceleration[j] -= g * (a.Mass * fa);
            }
            V p = Pos(a);
            float r = p.Length();
            if (r > WorldExtent)
            {
                V n = Unit(p);
                acceleration[i] -= n * ((r - WorldExtent) * .65f
                    + MathF.Max(0f, V.Dot(Vel(a), n)) * 1.8f);
            }
        }
    }

    private void Integrate()
    {
        Accelerations();
        for (int i = 0; i < bodies.Count; i++)
        {
            var b = bodies[i];
            if (!b.Alive) continue;
            V v = Limit(Vel(b) + acceleration[i] * (FixedDelta * .5f));
            SetVel(b, v);
            SetPos(b, Limit(Pos(b) + v * FixedDelta, 240f));
            b.SpinAngle = (b.SpinAngle + b.SpinSpeed * FixedDelta) % MathF.Tau;
            b.FlareCooldown = MathF.Max(0f, b.FlareCooldown - FixedDelta);
        }
        Accelerations();
        for (int i = 0; i < bodies.Count; i++)
            if (bodies[i].Alive)
                SetVel(bodies[i], Limit(Vel(bodies[i]) + acceleration[i] * (FixedDelta * .5f)));
    }

    private void ResolveCollisions(SandboxWorld? surface)
    {
        for (int i = 0; i < bodies.Count; i++)
        for (int j = i + 1; j < bodies.Count; j++)
        {
            var a = bodies[i];
            var b = bodies[j];
            if (!a.Alive || !b.Alive) continue;
            float d2 = V.DistanceSquared(Pos(a), Pos(b));
            bool hole = a.Kind == K.BlackHole || b.Kind == K.BlackHole;
            CelestialBody winner = a.Mass >= b.Mass ? a : b;
            if (hole && winner.Kind != K.BlackHole) winner = a.Kind == K.BlackHole ? a : b;
            var loser = winner == a ? b : a;
            float radius = hole ? winner.Radius * 1.45f : a.Radius + b.Radius;
            if (d2 > radius * radius) continue;
            if (!hole && a.Kind == K.Star && b.Kind == K.Star) continue;

            if (!hole && (a.Kind == K.HomePlanet || b.Kind == K.HomePlanet) && surface != null)
                for (int n = 2 + Next(2); n > 0; n--) SurfaceHit(surface, GodPower.Meteor, 5);

            float total = winner.Mass + loser.Mass;
            SetVel(winner, Limit((Vel(winner) * winner.Mass + Vel(loser) * loser.Mass)
                / MathF.Max(.001f, total)));
            winner.Mass = MathF.Min(100000f, total);
            winner.Radius = MathF.Min(24f, MathF.Cbrt(
                winner.Radius * winner.Radius * winner.Radius
                + loser.Radius * loser.Radius * loser.Radius * (hole ? .08f : .45f)));
            loser.Alive = false;
            Emit(hole ? E.BodyDevoured : E.PlanetImpact, Pos(loser), loser.Radius,
                Fire, hole ? "黑洞吞噬行星" : "天体碰撞");
        }
    }

    private static float SegmentDistance2(V start, V end, V point)
    {
        V d = end - start;
        float t = Math.Clamp(V.Dot(point - start, d) / MathF.Max(1e-8f, d.LengthSquared()), 0f, 1f);
        return V.DistanceSquared(start + d * t, point);
    }

    private void MoveAsteroids(SandboxWorld? surface)
    {
        foreach (var a in asteroids)
        {
            if (!a.Alive) continue;
            V p = Pos(a), v = Vel(a);
            if (a.Rogue && GetBody(a.TargetBodyId) is { Alive: true } target)
                v = Limit(Unit(Pos(target) - p) * 38f + Vel(target));
            else
            {
                foreach (var b in bodies)
                    if (b.Alive)
                        v += Gravity(Pos(b) - p, b.Mass * (Primary(b) ? 1f : .025f)) * FixedDelta;
                v = Limit(v);
            }
            V end = p + v * FixedDelta;
            SetVel(a, v);
            SetPos(a, end);
            if (a.Rogue && tick % 2 == 0) Beam(p - v * .09f, end, Fire, .22f, .16f);

            foreach (var b in bodies)
            {
                if (!b.Alive) continue;
                bool hole = b.Kind == K.BlackHole;
                float radius = hole ? b.Radius * 1.45f : b.Radius + a.Radius;
                if (SegmentDistance2(p, end, Pos(b)) > radius * radius) continue;
                a.Alive = false;
                if (hole) b.Mass = MathF.Min(100000f, b.Mass + a.Radius * .05f);
                Emit(hole ? E.BodyDevoured : E.PlanetImpact, end, a.Radius, Fire,
                    hole ? "黑洞吞噬小行星" : b.Id == 1 ? "陨石撞击母星" : "小行星撞击");
                if (b.Id == 1 && surface != null) SurfaceHit(surface, GodPower.Meteor, 5);
                if (b.ColonyLevel > 0) DamageColony(b, a.Rogue ? 65f : 8f);
                break;
            }
            if (end.LengthSquared() > 240f * 240f) a.Alive = false;
        }
    }

    private SandboxKingdom? ScanKingdoms(SandboxWorld surface)
    {
        civilizations.Clear();
        launchpads.Clear();
        foreach (var b in surface.Buildings)
        {
            if (!b.Alive || b.Kind != BuildingKind.Launchpad ||
                b.SettlementId == 0 || b.SettlementId > surface.Settlements.Count) continue;
            var city = surface.Settlements[b.SettlementId - 1];
            if (city.Alive) launchpads.Add(city.KingdomId);
        }

        SandboxKingdom? largest = null, strongest = null;
        foreach (var k in surface.Kingdoms)
        {
            if (!k.Alive) continue;
            if (largest == null || k.TotalPopulation > largest.TotalPopulation) largest = k;
            if (k.Era < 7 && !launchpads.Contains(k.Id)) continue;
            civilizations.Add(k);
            if (strongest == null || Strength(k) > Strength(strongest)) strongest = k;
        }
        return strongest ?? largest;
    }

    private static long Strength(SandboxKingdom k) =>
        1000L * k.Era + k.TotalPopulation + 3L * k.TotalSoldiers + 20L * k.CityCount;

    private static void Own(CelestialBody b, SandboxKingdom? k)
    {
        b.OwnerKingdomId = k?.Id ?? 0;
        b.OwnerPath = k?.Path ?? AscensionPath.Conventional;
        b.OwnerColorRgba = k?.ColorRgba ?? Federation;
    }

    private void SyncSurfaceToSpace(SandboxWorld surface)
    {
        var dominant = ScanKingdoms(surface);
        if (HomePlanet is not { } home) return;
        Own(home, dominant);

        foreach (var k in civilizations)
        {
            int stations = 0, arks = 0, ships = 0, miners = 0;
            foreach (var c in crafts)
            {
                if (!c.Alive || c.KingdomId != k.Id) continue;
                switch (c.Kind)
                {
                    case C.Station when c.HostBodyId == 1: stations++; break;
                    case C.ColonyArk: arks++; break;
                    case C.Warship: ships++; break;
                    case C.Harvester: miners++; break;
                }
            }

            if (stations == 0) Launch(C.Station, home, k);
            if (launchTimes.TryGetValue(k.Id, out long due) && tick < due) continue;
            launchTimes[k.Id] = tick + 120;
            if (arks == 0 && Nearest(Pos(home), Colonizable) != null) Launch(C.ColonyArk, home, k);
            if (ships < 3) Launch(C.Warship, home, k);
            if (miners < 2 && asteroids.Count > 0) Launch(C.Harvester, home, k);
        }

        if (tick % 100 != 0) return;
        int rings = 0;
        foreach (var b in bodies)
            if (b.Alive && b.Kind == K.Star && b.HasDysonRing) rings++;

        foreach (var b in bodies)
        {
            if (!b.Alive) continue;
            if (b.Kind == K.Star && b.DysonStage > 0)
            {
                if (b.OwnerKingdomId == 0) Own(b, dominant);
                int stage = b.DysonStage;
                surface.DeliverSpaceTribute(b.OwnerKingdomId, 20 * stage, 55 * stage);
            }
            if (b.Id == 1 || b.ColonyLevel <= 0) continue;
            b.ColonyPopulation = Math.Min(1000000, b.ColonyPopulation + 4 + 3 * rings);
            b.ColonyLevel = Math.Max(b.ColonyLevel, Math.Min(5, 1 + b.ColonyPopulation / 40));
            b.MaxDefenseHp = 100f * b.ColonyLevel;
            b.DefenseHp = MathF.Min(b.MaxDefenseHp, b.DefenseHp + 8f);
            int multiplier = b.ColonyLevel * (1 + rings);
            surface.DeliverSpaceTribute(b.OwnerKingdomId, 8 * multiplier, 14 * multiplier);
        }
    }

    private SpaceCraft? Launch(C kind, CelestialBody host, SandboxKingdom? kingdom,
        CelestialBody? destination = null)
    {
        if (crafts.Count >= SpaceCraftCap) return null;
        float hp = kind switch { C.Station => 280f, C.Warship => 145f, _ => 85f };
        var c = new SpaceCraft
        {
            Id = ++nextCraft, Kind = kind, KingdomId = kingdom?.Id ?? 0,
            Path = kingdom?.Path ?? AscensionPath.Conventional,
            ColorRgba = kingdom?.ColorRgba ?? Federation,
            HostBodyId = host.Id, Hp = hp, MaxHp = hp,
            AttackDamage = kind == C.Warship ? 24f : kind == C.Station ? 14f : 0f,
            OrbitAngle = Range(0f, MathF.Tau), OrbitRadius = host.Radius + Range(1.5f, 3.8f)
        };
        if (kind == C.ColonyArk) destination ??= Nearest(Pos(host), Colonizable);
        c.TargetBodyId = destination?.Id ?? 0;
        SetPos(c, Pos(host) + Radial(c.OrbitAngle, .24f) * c.OrbitRadius);
        crafts.Add(c);
        Emit(kind == C.Station ? E.StationBuilt : E.RocketLaunched, Pos(c), 1f, c.ColorRgba,
            kind switch { C.Station => "空间站建成", C.ColonyArk => "殖民方舟启航",
                C.Warship => "战舰升空", _ => "采矿舰启航" });
        return c;
    }

    private static void Fly(SpaceCraft c, V destination, float speed)
    {
        V d = destination - Pos(c);
        V v = Limit(d / FixedDelta, speed);
        (c.Vx, c.Vy, c.Vz) = (v.X, v.Y, v.Z);
        if (v.LengthSquared() > .001f) c.Yaw = MathF.Atan2(v.X, v.Z);
        SetPos(c, Pos(c) + v * FixedDelta);
    }

    private static void Patrol(SpaceCraft c, CelestialBody host)
    {
        c.OrbitAngle = (c.OrbitAngle + FixedDelta * (c.Kind == C.Station ? .42f : .75f)) % MathF.Tau;
        Fly(c, Pos(host) + Radial(c.OrbitAngle, .24f) * c.OrbitRadius, 24f);
    }

    private void MoveCrafts(SandboxWorld? surface)
    {
        foreach (var c in crafts)
        {
            if (!c.Alive) continue;
            c.FireCooldown = MathF.Max(0f, c.FireCooldown - FixedDelta);
            var host = GetBody(c.HostBodyId);
            if (host is not { Alive: true }) host = HomePlanet;
            if (host == null)
            {
                c.Alive = false;
                Emit(E.CraftDestroyed, Pos(c), 1f, c.ColorRgba, "舰艇失联");
                continue;
            }
            c.HostBodyId = host.Id;
            if (c.Kind == C.ColonyArk)
            {
                var b = GetBody(c.TargetBodyId);
                if (b == null || !Colonizable(b)) b = Nearest(Pos(c), Colonizable);
                c.TargetBodyId = b?.Id ?? 0;
                if (b == null) { Patrol(c, host); continue; }
                Fly(c, Pos(b), 21f);
                if (V.Distance(Pos(c), Pos(b)) > b.Radius + .5f) continue;
                b.OwnerKingdomId = c.KingdomId;
                b.OwnerPath = c.Path;
                b.OwnerColorRgba = c.ColorRgba;
                b.ColonyLevel = 1;
                b.ColonyPopulation = 12;
                b.DefenseHp = b.MaxDefenseHp = 100f;
                c.Alive = false;
                Emit(E.PlanetColonized, Pos(b), 2f, c.ColorRgba, "殖民地建立");
            }
            else if (c.Kind == C.Harvester) Harvest(c, host, surface);
            else if (surface == null || !Fight(c, surface)) Patrol(c, host);
        }
    }

    private void Harvest(SpaceCraft c, CelestialBody host, SandboxWorld? surface)
    {
        if (c.CargoOre > 0f)
        {
            c.TargetBodyId = host.Id;
            Fly(c, Pos(host), 24f);
            if (V.Distance(Pos(c), Pos(host)) > host.Radius + 1f) return;
            if (surface != null && surface.DeliverSpaceTribute(c.KingdomId, (int)c.CargoOre, 12))
                Emit(E.SupplyDropped, Pos(host), c.CargoOre, c.ColorRgba, "太空矿石入库");
            c.CargoOre = 0f;
            return;
        }

        c.TargetBodyId = 0;
        SpaceAsteroid? target = null;
        float best = float.PositiveInfinity;
        foreach (var a in asteroids)
        {
            if (!a.Alive || a.Rogue) continue;
            float d = V.DistanceSquared(Pos(c), Pos(a));
            if (d >= best) continue;
            best = d;
            target = a;
        }
        if (target == null) { Patrol(c, host); return; }
        Fly(c, Pos(target), 23f);
        if (V.Distance(Pos(c), Pos(target)) > 1.2f) return;
        Beam(Pos(c), Pos(target), Gold, .12f);
        c.CargoOre = 12 + (int)(target.Radius * 24f);
        target.Alive = false;
    }

    private bool Fight(SpaceCraft c, SandboxWorld surface)
    {
        SpaceCraft? enemy = null;
        float best = float.PositiveInfinity;
        c.TargetCraftId = c.TargetBodyId = 0;
        foreach (var other in crafts)
        {
            if (!other.Alive || !surface.AreAtWar(c.KingdomId, other.KingdomId)) continue;
            float d = V.DistanceSquared(Pos(c), Pos(other));
            if (d >= best) continue;
            best = d;
            enemy = other;
        }

        CelestialBody? colony = null;
        if (enemy == null && c.Kind == C.Warship)
            colony = Nearest(Pos(c), b => b.Id != 1 && b.ColonyLevel > 0
                && surface.AreAtWar(c.KingdomId, b.OwnerKingdomId));
        if (enemy == null && colony == null) return false;

        V target = enemy != null ? Pos(enemy) : Pos(colony!);
        c.TargetCraftId = enemy?.Id ?? 0;
        c.TargetBodyId = colony?.Id ?? 0;
        if (V.Distance(Pos(c), target) > 14f)
        {
            if (c.Kind == C.Station) return false;
            Fly(c, target, 26f);
            return true;
        }
        if (c.FireCooldown <= 0f)
        {
            c.FireCooldown = .65f;
            Beam(Pos(c), target, c.ColorRgba, .16f, .23f);
            Emit(E.SpaceBattle, target, c.AttackDamage, c.ColorRgba, "星际交火");
            if (enemy != null)
            {
                enemy.Hp = MathF.Max(0f, enemy.Hp - c.AttackDamage);
                if (enemy.Hp <= 0f)
                {
                    enemy.Alive = false;
                    Emit(E.CraftDestroyed, target, 2f, Fire, "战舰被击毁");
                }
            }
            else DamageColony(colony!, c.AttackDamage);
        }
        return c.Kind != C.Station;
    }

    private static void DamageColony(CelestialBody b, float damage)
    {
        if (b.ColonyLevel <= 0) return;
        b.DefenseHp = MathF.Max(0f, b.DefenseHp - damage);
        if (b.DefenseHp > 0f) return;
        b.ColonyLevel--;
        b.ColonyPopulation = b.ColonyLevel == 0 ? 0 : Math.Max(1, b.ColonyPopulation / 2);
        b.DefenseHp = b.MaxDefenseHp = 100f * b.ColonyLevel;
        if (b.ColonyLevel == 0)
        {
            b.OwnerKingdomId = 0;
            b.OwnerPath = AscensionPath.Conventional;
            b.OwnerColorRgba = 0;
        }
    }

    private float Radiation(CelestialBody home)
    {
        float sum = 0f;
        foreach (var b in bodies)
            if (b.Alive && b.Kind == K.Star)
                sum += (b.Mass / 120f) / MathF.Max(1f, V.DistanceSquared(Pos(home), Pos(b)));
        return sum;
    }

    private void SyncSpaceToSurface(SandboxWorld? surface)
    {
        if (HomePlanet is not { } home) { HomePlanetFlux = 0f; return; }
        HomePlanetFlux = Radiation(home) * fluxScale;
        home.Temperature = 288f * MathF.Sqrt(MathF.Sqrt(MathF.Max(.001f, HomePlanetFlux)));
        int current = HomePlanetFlux > 1.75f ? 1 : HomePlanetFlux < .42f ? -1 : 0;
        if (current != climate)
        {
            climate = current;
            climateSince = tick - 1;
        }
        long duration = tick - climateSince;
        if (surface == null || climate == 0 || duration % 60 != 0) return;
        bool hot = climate > 0;
        for (int i = 0; i < 3; i++)
            SurfaceHit(surface, hot ? GodPower.HeatWave : GodPower.ColdSnap, 14);
        if (duration % 300 == 60)
            Emit(E.ClimateShift, Pos(home), HomePlanetFlux, hot ? Fire : Federation,
                hot ? "母星逼近恒星，地表陷入酷热！" : "母星远离恒星，冰河纪元降临！");
    }

    private (int X, int Y) Land(SandboxWorld s)
    {
        int length = s.TilesSpan.Length;
        int start = Next(length);
        for (int n = 0; n < length; n++)
        {
            int i = (int)(((long)start + n) % length);
            if (s.TilesSpan[i].IsWalkable) return (i % s.Width, i / s.Width);
        }
        return (start % s.Width, start / s.Width);
    }

    private void SurfaceHit(SandboxWorld s, GodPower power, int radius)
    {
        var (x, y) = Land(s);
        s.ApplyBrush(power, x, y, radius);
    }

    private void Supply(SandboxWorld s, SandboxKingdom? kingdom)
    {
        var (x, y) = Land(s);
        foreach (var city in s.Settlements)
        {
            if (!city.Alive || (kingdom != null && city.KingdomId != kingdom.Id)) continue;
            (x, y) = (city.CenterX, city.CenterY);
            if (city.IsCapital) break;
        }
        s.ApplyBrush(GodPower.SprinkleOre, x, y, 7);
        s.ApplyBrush(GodPower.InspireSpark, x, y, 12);
        s.ApplyBrush(GodPower.BlessUnit, x, y, 10);
    }

    private void Pulse(V center, float strength, float radius, CelestialBody? source = null)
    {
        foreach (var b in bodies)
        {
            if (!b.Alive || b == source) continue;
            V d = Pos(b) - center;
            float f = MathF.Max(0f, 1f - d.Length() / radius);
            SetVel(b, Limit(Vel(b) + Unit(d) * (strength * f)));
        }
        foreach (var a in asteroids)
        {
            if (!a.Alive) continue;
            V d = Pos(a) - center;
            float f = MathF.Max(0f, 1f - d.Length() / radius);
            SetVel(a, Limit(Vel(a) + Unit(d) * (strength * f)));
        }
    }

    private void Burst(V center, uint color, float radius)
    {
        for (int i = 0; i < 16; i++)
        {
            V direction = Radial(MathF.Tau * i / 16f, Range(-.85f, .85f));
            Beam(center, center + direction * Range(radius * .55f, radius), color, .26f, .65f);
        }
    }

    public SpacePowerResult ApplyPower(SpacePower power, float x, float y, float z,
        float vx = 0f, float vy = 0f, float vz = 0f, SandboxWorld? surface = null)
    {
        V p = new(x, y, z), v = new(vx, vy, vz);
        if (!Finite(p) || !Finite(v) || !Enum.IsDefined(power))
            return new(false, 0, "无效参数");
        if (p.LengthSquared() > 240f * 240f) return new(false, 0, "超出星系边界");

        bodies.RemoveAll(static b => !b.Alive && b.Id != 1);
        asteroids.RemoveAll(static a => !a.Alive);
        crafts.RemoveAll(static c => !c.Alive);
        var owner = surface == null ? null : ScanKingdoms(surface);
        if (surface != null && HomePlanet is { } home) Own(home, owner);

        if (power is P.SpawnStar or P.SpawnRockyPlanet or P.SpawnGasGiant
            or P.SpawnIceWorld or P.SpawnBlackHole)
        {
            if (bodies.Count >= BodyCap) return new(false, 0, "天体数量已达上限");
            var (kind, name, mass, radius, temp, color, tint) = power switch
            {
                P.SpawnStar => (K.Star, "新恒星", 120f, 7.2f, 5800f, Gold, Fire),
                P.SpawnGasGiant => (K.GasGiant, "气态巨星", 1.4f, 4.6f, 150f, 0xd9aa78ffu, Gold),
                P.SpawnIceWorld => (K.IceWorld, "冰封星", .3f, 2.3f, 100f, 0x98d8ffffu, Federation),
                P.SpawnBlackHole => (K.BlackHole, "黑洞", 155f, 4.2f, 0f, 0x100b20ffu, Fire),
                _ => (K.RockyPlanet, "岩石行星", .25f, 2.2f, 275f, 0xc37551ffu, Gold)
            };
            if (vx == 0f && vz == 0f && Nearest(p, b => Primary(b) && b.Mass > mass) is { } primary)
                v = Vel(primary) + Circular(p - Pos(primary), primary.Mass) + V.UnitY * vy;
            var body = AddBody(kind, p, v, name, mass, radius, temp, color, tint);
            string label = kind == K.Star ? "恒星诞生" : kind == K.BlackHole ? "黑洞形成" : "行星诞生";
            Emit(E.BodySpawned, p, radius, color, label);
            if (HomePlanet is { } h) HomePlanetFlux = Radiation(h) * fluxScale;
            return new(true, body.Id, label);
        }

        var planet = Nearest(p, Planet);
        var star = Nearest(p, static b => b.Kind == K.Star);
        switch (power)
        {
            case P.SpawnAsteroidBelt:
            {
                if (asteroids.Count >= AsteroidCap) return new(false, 0, "小行星数量已达上限");
                var center = star ?? Nearest(p, Primary);
                float r = center == null ? 14f : Math.Clamp(V.Distance(p, Pos(center)),
                    center.Radius + 5f, 160f);
                int id = Belt(center == null ? p : Pos(center), center == null ? V.Zero : Vel(center),
                    center?.Mass ?? 0f, r - 2.5f, r + 2.5f, 18 + Next(7));
                Emit(E.BodySpawned, p, r, Gold, "小行星带形成");
                return new(true, id, "小行星带形成");
            }
            case P.SpawnSpaceStation:
            case P.SpawnSpaceFleet:
            case P.LaunchColonyArk:
            {
                if (planet == null) return new(false, 0, "没有可用行星");
                if (crafts.Count >= SpaceCraftCap) return new(false, 0, "舰艇数量已达上限");
                C kind = power == P.SpawnSpaceStation ? C.Station :
                    power == P.LaunchColonyArk ? C.ColonyArk : C.Warship;
                var host = kind == C.Station ? planet : HomePlanet ?? planet;
                var destination = kind == C.ColonyArk && Colonizable(planet) ? planet : null;
                var craft = Launch(kind, host, owner, destination);
                if (craft == null) return new(false, 0, "舰艇数量已达上限");
                if (kind == C.Warship)
                {
                    Launch(C.Warship, host, owner);
                    Launch(C.Harvester, host, owner);
                }
                return new(true, craft.Id, kind == C.Station ? "空间站建成" :
                    kind == C.ColonyArk ? "殖民方舟启航" : "星际舰队出航");
            }
            case P.ThrowAsteroid:
            {
                if (asteroids.Count >= AsteroidCap) return new(false, 0, "小行星数量已达上限");
                bool drag = v != V.Zero;
                if (!drag && planet == null) return new(false, 0, "没有撞击目标");
                var a = new SpaceAsteroid
                {
                    Id = ++nextAsteroid, Radius = .85f, Rogue = true,
                    TargetBodyId = drag ? 0 : planet!.Id
                };
                V start = drag ? p : Pos(planet!) + Unit(new V(1f, 1.6f, .7f)) * 24f;
                SetPos(a, start);
                SetVel(a, drag ? Limit(v) : Limit(Unit(Pos(planet!) - start) * 38f + Vel(planet!)));
                asteroids.Add(a);
                Beam(start - Vel(a) * .15f, start, Fire, .32f, .3f);
                Emit(E.BodySpawned, start, a.Radius, Fire, "炽热陨石来袭");
                return new(true, a.Id, "炽热陨石来袭");
            }
            case P.SolarFlare:
            {
                if (star == null) return new(false, 0, "没有恒星");
                star.FlareCooldown = 3f;
                Burst(Pos(star), Fire, 38f);
                Emit(E.SolarFlareBurst, Pos(star), 38f, Fire, "恒星耀斑爆发");
                if (HomePlanet != null && surface != null)
                    for (int i = 0; i < 4; i++)
                    {
                        var (sx, sy) = Land(surface);
                        surface.ApplyBrush(GodPower.HeatWave, sx, sy, 12);
                        surface.ApplyBrush(GodPower.Wildfire, sx, sy, 5);
                    }
                return new(true, star.Id, "恒星耀斑爆发");
            }
            case P.OrbitalStrike:
            {
                if (planet == null) return new(false, 0, "没有打击目标");
                V target = Pos(planet);
                Beam(target + new V(8f, 22f, -5f), target, 0xff534affu, .58f, .85f, true);
                string label = planet.Id == 1 ? "轨道打击命中母星" : "轨道打击命中行星";
                Emit(E.OrbitalBeamFired, target, 12f, Fire, label);
                if (planet.Id == 1 && surface != null)
                {
                    var (sx, sy) = Land(surface);
                    surface.ApplyBrush(GodPower.Meteor, sx, sy, 6);
                    surface.ApplyBrush(GodPower.Lightning, sx, sy, 4);
                }
                else DamageColony(planet, MathF.Max(150f, planet.MaxDefenseHp));
                return new(true, planet.Id, label);
            }
            case P.TriggerSupernova:
            {
                if (star == null) return new(false, 0, "没有恒星");
                V center = Pos(star);
                star.Kind = K.NebulaRemnant;
                star.Name = "超新星遗迹";
                star.HasDysonRing = false;
                star.Mass *= .18f;
                star.Radius = 3.2f;
                star.Temperature = 16000f;
                star.ColorRgba = 0xc59affffu;
                star.SecondaryColorRgba = 0xff71beffu;
                Burst(center, star.ColorRgba, 65f);
                Pulse(center, 23f, 155f, star);
                Emit(E.SupernovaBlast, center, 65f, star.ColorRgba, "超新星爆发");
                if (HomePlanet is { } h) HomePlanetFlux = Radiation(h) * fluxScale;
                return new(true, star.Id, "超新星爆发");
            }
            case P.GravityPulse:
                Pulse(p, 17f, 100f);
                Burst(p, 0xb190ffffu, 25f);
                Emit(E.PlanetImpact, p, 17f, 0xb190ffffu, "引力震荡");
                return new(true, 0, "引力震荡");

            case P.BuildDysonRing:
            {
                if (star == null) return new(false, 0, "没有恒星");
                if (star.DysonStage >= 5) return new(false, star.Id, "戴森球壳奇观已竣工 (5/5)");
                star.DysonStage++;
                if (star.OwnerKingdomId == 0) Own(star, owner);
                string label = star.DysonStage switch
                {
                    1 => "戴森采集单机落成 (1/5)",
                    2 => "戴森采集弧阵列落成 (2/5)",
                    3 => "戴森采集光环闭合 (3/5)",
                    4 => "戴森多轨蜂群落成 (4/5)",
                    5 => "戴森球壳奇观竣工 (5/5)",
                    _ => throw new InvalidOperationException("Invalid Dyson stage.")
                };
                Emit(E.DysonCompleted, Pos(star), star.Radius * (1.5f + .15f * star.DysonStage), Gold, label);
                return new(true, star.Id, label);
            }

            case P.OrbitalSupply:
            {
                var target = Nearest(p, static b => b.Id == 1 || (Planet(b) && b.ColonyLevel > 0));
                if (target == null) return new(false, 0, "没有补给目标");
                Beam(Pos(target) + new V(-5f, 15f, 3f), Pos(target), Federation, .3f, .65f);
                Emit(E.SupplyDropped, Pos(target), 6f, Federation, "轨道补给抵达");
                if (target.Id == 1)
                {
                    if (surface != null) Supply(surface, owner);
                }
                else
                {
                    target.ColonyPopulation = Math.Min(1000000, target.ColonyPopulation + 20);
                    target.DefenseHp = target.MaxDefenseHp;
                    surface?.DeliverSpaceTribute(target.OwnerKingdomId, 15, 25);
                }
                return new(true, target.Id, "轨道补给抵达");
            }
            default:
                return new(false, 0, "未知太空神力");
        }
    }
}
