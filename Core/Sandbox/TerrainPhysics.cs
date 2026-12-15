using static Cosmos.Core.Sandbox.GodPower;

namespace Cosmos.Core.Sandbox;

public sealed partial class SandboxWorld
{
    public BrushResult ApplyBrush(
        GodPower power,
        int centerX,
        int centerY,
        int radius,
        bool isStrokeContinuation = false)
    {
        int x = centerX;
        int y = centerY;

        if (!Enum.IsDefined(power) ||
            !InBounds(x, y) ||
            radius < 0)
            return new(false, 0, 0, "超出地图");

        int r = Math.Min(radius, Math.Max(Width, Height));

        bool limited = power is Meteor or Volcano or RainCloud;

        if (limited &&
            isStrokeContinuation &&
            ElapsedSeconds - lastStroke[(int)power] < .25)
            return new(false, 0, 0, "冷却中");

        int changed = 0;
        int affected = 0;

        switch (power)
        {
            case Meteor:
            {
                if (meteors.Count >= MeteorCap)
                    break;

                int size = Math.Clamp(r, 3, 32);

                meteors.Add(new FallingMeteor
                {
                    Id = ++nextId,
                    Radius = size,
                    StartX = Math.Max(.5f, x - 12.5f),
                    StartY = Math.Max(.5f, y - 25.5f),
                    TargetX = x + .5f,
                    TargetY = y + .5f
                });

                Emit(
                    SandboxEventKind.MeteorLaunch,
                    x,
                    y,
                    size,
                    "陨星降临");

                affected++;
                break;
            }

            case Volcano:
            {
                if (volcanoes.Count >= VolcanoCap)
                    break;

                bool blocked = false;

                foreach (var v in volcanoes)
                {
                    if (D2(x - v.TileX, y - v.TileY) <= 25f)
                    {
                        blocked = true;
                        break;
                    }
                }

                if (blocked) break;

                volcanoes.Add(new ActiveVolcano
                {
                    Id = ++nextId,
                    TileX = x,
                    TileY = y,
                    Cooldown = 2f
                });

                int center = Index(x, y);

                foreach (int i in Disk(x, y, Math.Clamp(r, 2, 6)))
                {
                    ref var t = ref Edit(i);

                    if (i == center)
                    {
                        // Raise the cone above sea level before opening
                        // the vent, including on an ocean tile.
                        ChangeGround(ref t, 225, TerrainKind.Mountain);
                        Lava(i);
                    }
                    else
                    {
                        ChangeGround(
                            ref t,
                            202 + Next(17),
                            TerrainKind.Mountain);
                    }

                    Reconcile(i);
                    changed++;
                }

                Emit(
                    SandboxEventKind.VolcanoCreated,
                    x,
                    y,
                    r,
                    "火山隆起");

                affected++;
                break;
            }

            case SpawnTribe:
            case SpawnSettlers:
            {
                affected = Found(x, y, power == SpawnSettlers);
                break;
            }

            case SpawnHerbivore:
            case SpawnPredator:
            {
                int spot = Land(x, y);

                if (spot >= 0 && units.Count < UnitCap)
                {
                    Spawn(
                        power == SpawnHerbivore
                            ? UnitKind.Deer
                            : UnitKind.Wolf,
                        spot,
                        null);

                    affected++;
                }

                break;
            }

            case InspireSpark:
            {
                affected = InspireNearby(x, y, r);
                break;
            }

            // Phase 2 interventions are deliberately separate from the
            // tile painting loop. Their targeting and gameplay rules
            // belong to WarAndDiplomacy.cs.
            case TriggerWar:
            case EnforcePeace:
            case InciteRebellion:
            case RageCurse:
            case SeedMechanical:
            case SeedPsionic:
            case SeedGenetic:
            case SeedDigital:
            case SeedEcological:
            case SpawnArmy:
            {
                ApplyCampaignPower(power, x, y, r, ref affected);
                break;
            }

            case RaiseLand:
            case LowerLand:
            case RaiseMountain:
            case PaintGrass:
            case PaintDesert:
            case PaintSnow:
            case PaintLava:
            case Demolish:
            case PlantForest:
            case SprinkleOre:
            case BlessUnit:
            case RainCloud:
            case HeatWave:
            case ColdSnap:
            case FertileBloom:
            case Lightning:
            case Wildfire:
            case Plague:
            case TimeQuake:
            {
                if (power == RainCloud)
                {
                    if (clouds.Count >= CloudCap)
                        break;

                    r = Math.Max(1, r);

                    clouds.Add(new RainCloudEntity
                    {
                        Id = ++nextId,
                        X = x + .5f,
                        Y = y + .5f,
                        Radius = r,
                        Vx = .45f,
                        Vy = -.12f,
                        RemainingSeconds = 7f,
                        Kind = CloudKind.Rain
                    });

                    affected++;
                }

                if (power == Demolish)
                {
                    float rr = (float)r * r;

                    for (int i = volcanoes.Count - 1; i >= 0; i--)
                    {
                        var v = volcanoes[i];

                        if (D2(x - v.TileX, y - v.TileY) > rr)
                            continue;

                        volcanoes.RemoveAt(i);
                        affected++;
                    }
                }

                if (power == Lightning)
                {
                    r = Math.Max(2, r);
                    affected += Blast(x, y, r, 60);

                    Emit(
                        SandboxEventKind.LightningStrike,
                        x,
                        y,
                        r,
                        "雷击");
                }

                if (power == Plague)
                {
                    Emit(
                        SandboxEventKind.PlagueOutbreak,
                        x,
                        y,
                        r,
                        "瘟疫");
                }

                if (power == TimeQuake)
                {
                    Emit(
                        SandboxEventKind.QuakeWave,
                        x,
                        y,
                        r,
                        "时空震荡");
                }

                foreach (int i in Disk(x, y, r))
                {
                    if (power == Demolish &&
                        occupied.TryGetValue(i, out var b))
                    {
                        Destroy(b);
                        affected++;
                    }

                    if (Paint(i, power, x, y))
                        changed++;
                }

                affected += Treat(x, y, r, power);
                break;
            }
        }

        Cleanup();

        if (kingdoms.Count != 0)
            RefreshKingdomTotals();

        if (changed == 0 && affected == 0)
            return new(false, 0, 0, "没有适用目标");

        if (limited)
            lastStroke[(int)power] = ElapsedSeconds;

        return new(true, changed, affected, power.ToString());
    }

    private int InspireNearby(int x, int y, int radius)
    {
        int affected = 0;
        float rr = Math.Max(18f * 18f, (float)radius * radius);

        // One bit per kingdom. A brush overlapping several cities of the
        // same kingdom upgrades local buildings but awards technology once.
        uint inspiredKingdoms = 0;

        foreach (var city in settlements)
        {
            if (!city.Alive ||
                D2(city.CenterX - x, city.CenterY - y) > rr)
                continue;

            var kingdom = GetKingdom(city.KingdomId);

            bool advance = true;

            if (kingdom is { Alive: true })
            {
                uint bit = 1u << (kingdom.Id - 1);

                advance = (inspiredKingdoms & bit) == 0;

                if (advance)
                {
                    inspiredKingdoms |= bit;

                    kingdom.TechProgress =
                        (int)Math.Min(
                            int.MaxValue,
                            (long)kingdom.TechProgress + 90);

                    SyncKingdomCities(kingdom);
                }
            }
            else
            {
                // Phase 1 compatibility while its original settlement
                // creation code is still present during staged integration.
                city.TechProgress =
                    (int)Math.Min(
                        int.MaxValue,
                        (long)city.TechProgress + 90);
            }

            affected++;

            foreach (var b in buildings)
            {
                if (!b.Alive ||
                    b.SettlementId != city.Id ||
                    b.Level >= 3)
                    continue;

                b.Level++;
                affected++;
            }

            Emit(
                SandboxEventKind.InspirePulse,
                city.CenterX,
                city.CenterY,
                90,
                "灵感迸发",
                city.ColorRgba);

            if (advance)
                Advance(city);
        }

        return affected;
    }

    private static void ChangeGround(
        ref Tile t,
        int h,
        TerrainKind kind)
    {
        t.Height = Byte(h);
        t.Terrain = kind;

        t.TreeDensity = 0;
        t.LavaHeat = 0;
        t.Fire = 0;
        t.Freeze = 0;

        if (t.IsWater)
            t.Ore = OreKind.None;

        if (t.Temperature > 70 && kind != TerrainKind.Lava)
            t.Temperature = 30;
    }

    private bool Paint(int i, GodPower power, int x, int y)
    {
        var t = tiles[i];
        int h = t.Height;

        switch (power)
        {
            case RaiseLand:
            case LowerLand:
            {
                h = Byte(h + (power == RaiseLand ? 36 : -36));

                if (h < SeaLevel && t.Terrain == TerrainKind.Lava)
                {
                    Obsidian(i);
                    return true;
                }

                t.Height = (byte)h;

                ChangeGround(ref t, h, Biome(t));

                if (t.Terrain == TerrainKind.Forest)
                    t.TreeDensity = 140;

                break;
            }

            case RaiseMountain:
            {
                ChangeGround(ref t, 210, TerrainKind.Mountain);
                break;
            }

            case PaintGrass:
            {
                ChangeGround(
                    ref t,
                    Math.Clamp(h, 110, 160),
                    TerrainKind.Grassland);

                t.Temperature = 22;
                t.Moisture = 148;

                break;
            }

            case PaintDesert:
            {
                ChangeGround(
                    ref t,
                    Math.Clamp(h, 106, 165),
                    TerrainKind.Desert);

                t.Temperature = 43;
                t.Moisture = 8;

                break;
            }

            case PaintSnow:
            {
                ChangeGround(
                    ref t,
                    Math.Max(h, 110),
                    h >= 196
                        ? TerrainKind.SnowPeak
                        : TerrainKind.Tundra);

                t.Temperature = -25;
                t.Freeze = 255;

                break;
            }

            case PaintLava:
            {
                Lava(i);
                Reconcile(i);
                return true;
            }

            case Demolish:
            {
                if (!t.IsWater)
                {
                    ChangeGround(
                        ref t,
                        Math.Clamp(h, 105, 160),
                        TerrainKind.Plains);
                }

                t.Ore = OreKind.None;
                t.Plague = 0;

                break;
            }

            case PlantForest:
            {
                if (!t.IsWalkable)
                    return false;

                t.Terrain = TerrainKind.Forest;
                t.TreeDensity = 230;

                break;
            }

            case SprinkleOre:
            {
                if (t.IsWater)
                    return false;

                t.Ore = (OreKind)(1 + Next(4));

                break;
            }

            case BlessUnit:
            {
                t.Plague = 0;
                break;
            }

            case RainCloud:
            case ColdSnap:
            {
                if (t.Terrain == TerrainKind.Lava)
                {
                    Obsidian(i);
                    return true;
                }

                t.Fire = 0;

                if (power == RainCloud)
                {
                    t.Moisture = 255;
                    t.Plague = 0;
                }
                else
                {
                    t.Freeze = 255;
                    t.Temperature = -35;
                }

                break;
            }

            case HeatWave:
            {
                t.Freeze = 0;
                t.Temperature =
                    (sbyte)Math.Min(120, t.Temperature + 40);

                t.Moisture = Byte(t.Moisture - 80);

                break;
            }

            case FertileBloom:
            {
                t.Plague = 0;
                t.Moisture = 210;

                if (t.IsWalkable &&
                    t.Terrain != TerrainKind.Farmland)
                {
                    t.Terrain = TerrainKind.Grassland;
                    t.TreeDensity = Byte(t.TreeDensity + 50);
                }

                break;
            }

            case Lightning when i == Index(x, y):
            {
                if (t.IsWater)
                    return false;

                if (t.Terrain == TerrainKind.Sand && Next(8) == 0)
                {
                    t.Ore = Next(2) == 0
                        ? OreKind.Iron
                        : OreKind.Crystal;
                }

                ChangeGround(ref t, h, TerrainKind.Scorched);

                break;
            }

            case Lightning:
            case Wildfire:
            {
                if (!Fuel(i))
                    return false;

                t.Fire = 230;

                break;
            }

            case Plague:
            {
                t.Plague = 220;
                break;
            }

            case TimeQuake:
            {
                int wave = (int)MathF.Sqrt(
                    D2(i % Width - x, i / Width - y));

                int height = h + (wave % 2 == 0 ? 4 : -4);

                t.Height = Byte(
                    t.IsWater
                        ? Math.Min(SeaLevel - 1, height)
                        : Math.Max((int)SeaLevel, height));

                if (t.IsWater)
                    t.Terrain = Biome(t);

                break;
            }

            default:
                return false;
        }

        if (Same(t, tiles[i]))
            return false;

        Edit(i) = t;

        Reconcile(i);

        return true;
    }

    private static bool Same(in Tile a, in Tile b) =>
        a.Height == b.Height &&
        a.Terrain == b.Terrain &&
        a.Moisture == b.Moisture &&
        a.Temperature == b.Temperature &&
        a.Fire == b.Fire &&
        a.TreeDensity == b.TreeDensity &&
        a.Ore == b.Ore &&
        a.LavaHeat == b.LavaHeat &&
        a.Freeze == b.Freeze &&
        a.SettlementId == b.SettlementId &&
        a.Plague == b.Plague &&
        a.Variant == b.Variant;

    private int Treat(int x, int y, int r, GodPower power)
    {
        if (power is not (
            BlessUnit or
            RainCloud or
            ColdSnap or
            FertileBloom or
            Plague or
            TimeQuake))
            return 0;

        int count = 0;
        float rr = (float)r * r;

        foreach (var u in units)
        {
            if (!u.Alive)
                continue;

            float dx = u.X - x - .5f;
            float dy = u.Y - y - .5f;

            if (D2(dx, dy) > rr)
                continue;

            switch (power)
            {
                case BlessUnit:
                {
                    u.Hp = u.MaxHp;
                    u.Blessed = true;
                    u.Infected = false;

                    Emit(
                        SandboxEventKind.UnitBlessed,
                        u.X,
                        u.Y,
                        1,
                        "祝福");

                    break;
                }

                case RainCloud:
                {
                    u.Infected = false;
                    u.Burning = false;

                    break;
                }

                case ColdSnap:
                {
                    u.Burning = false;
                    break;
                }

                case FertileBloom:
                {
                    u.Infected = false;
                    break;
                }

                case Plague:
                {
                    if (IsPlagueImmune(u))
                    {
                        u.Infected = false;
                        continue;
                    }

                    u.Infected = true;

                    break;
                }

                case TimeQuake:
                {
                    Push(u, dx, dy, 8f);
                    break;
                }

                default:
                    continue;
            }

            count++;
        }

        return count;
    }

    private void Obsidian(int i)
    {
        ref var t = ref Edit(i);

        ChangeGround(
            ref t,
            Math.Max(SeaLevel + 6, (int)t.Height),
            TerrainKind.Obsidian);

        t.Temperature = 28;

        Emit(
            SandboxEventKind.LavaObsidian,
            i % Width,
            i / Width,
            1,
            "黑曜石",
            0x9b87cbffu);

        Reconcile(i);
    }

    private void Lava(int i)
    {
        if (tiles[i].IsWater)
        {
            Obsidian(i);
            return;
        }

        ref var t = ref Edit(i);

        ChangeGround(ref t, t.Height, TerrainKind.Lava);

        t.Temperature = 120;
        t.LavaHeat = 255;
        t.Moisture = 0;

        Reconcile(i);
    }

    private bool Fuel(int i)
    {
        ref readonly var t = ref tiles[i];

        return t.IsWalkable &&
            (t.TreeDensity > 0 ||
             occupied.ContainsKey(i) ||
             t.Terrain is
                 TerrainKind.Forest or
                 TerrainKind.Grassland or
                 TerrainKind.Plains or
                 TerrainKind.Farmland);
    }

    private void Ignite(int i)
    {
        if (!Fuel(i) ||
            tiles[i].Fire != 0 ||
            tiles[i].Freeze != 0)
            return;

        Edit(i).Fire = 220;

        Reconcile(i);
    }

    // Reused across cell updates. Collect active tiles before spreading
    // to prevent a single scan from creating a chain reaction.
    private readonly List<int> active = [];

    private void Cells()
    {
        active.Clear();

        for (int i = 0; i < tiles.Length; i++)
        {
            ref readonly var t = ref tiles[i];

            if ((t.Fire | t.LavaHeat | t.Plague) != 0)
                active.Add(i);
        }

        // The four neighbors are visited in the same order as Disk(x,y,1).
        // Reuse a single stack buffer for the entire cellular update.
        Span<int> neighbors = stackalloc int[4];

        foreach (int i in active)
        {
            ref var t = ref Edit(i);

            int x = i % Width;
            int y = i / Width;
            int count = 0;

            if (y > 0)
                neighbors[count++] = i - Width;

            if (x > 0)
                neighbors[count++] = i - 1;

            if (x + 1 < Width)
                neighbors[count++] = i + 1;

            if (y + 1 < Height)
                neighbors[count++] = i + Width;

            if (t.Plague > 0)
                t.Plague = Byte(t.Plague - 3);

            if (t.Fire > 0)
            {
                for (int n = 0; n < count; n++)
                {
                    if (Next(100) < 32)
                        Ignite(neighbors[n]);
                }

                t.TreeDensity = Byte(t.TreeDensity - 32);
                t.Fire = Byte(t.Fire - 22);

                if (occupied.TryGetValue(i, out var building))
                {
                    building.Hp -= 12f;

                    if (!building.Alive)
                        Destroy(building);
                }

                if (t.Fire == 0)
                    ChangeGround(ref t, t.Height, TerrainKind.Scorched);

                Reconcile(i);
            }

            if (t.LavaHeat == 0)
                continue;

            t.LavaHeat = Byte(t.LavaHeat - 6);

            if (t.LavaHeat == 0)
            {
                Obsidian(i);
                continue;
            }

            int low = i;

            for (int n = 0; n < count; n++)
            {
                int j = neighbors[n];

                if (tiles[j].IsWater)
                {
                    Obsidian(j);

                    t.LavaHeat = Byte(t.LavaHeat - 72);

                    if (t.LavaHeat < 60)
                    {
                        Obsidian(i);
                        break;
                    }

                    continue;
                }

                if (tiles[j].Height < tiles[low].Height &&
                    tiles[j].Terrain is not (
                        TerrainKind.Lava or TerrainKind.Obsidian))
                {
                    low = j;
                }

                if (Next(4) == 0)
                    Ignite(j);
            }

            if (low != i &&
                t.LavaHeat > 140 &&
                Next(5) == 0)
            {
                Lava(low);

                Edit(low).LavaHeat = Byte(t.LavaHeat - 35);
            }
        }
    }

    private static void Push(
        SandboxUnit u,
        float dx,
        float dy,
        float force)
    {
        float lengthSquared = D2(dx, dy);

        if (!float.IsFinite(lengthSquared) ||
            lengthSquared < 1e-12f)
        {
            dx = 1f;
            dy = 0f;
            lengthSquared = 1f;
        }

        float scale = force / MathF.Sqrt(lengthSquared);

        u.Vx = dx * scale;
        u.Vy = dy * scale;
    }

    private int Blast(int x, int y, int radius, int strength)
    {
        if (radius <= 0 || strength <= 0)
            return 0;

        int hit = 0;
        float rr = (float)radius * radius;

        foreach (var u in units)
        {
            if (!u.Alive)
                continue;

            float d2 = Distance2(u, x, y);

            if (d2 > rr)
                continue;

            float d = MathF.Sqrt(d2);

            u.Hp = Math.Max(
                0f,
                u.Hp - strength * (1f - .7f * d / radius));

            Push(
                u,
                u.X - x - .5f,
                u.Y - y - .5f,
                9f);

            hit++;
        }

        foreach (var b in buildings)
        {
            if (!b.Alive)
                continue;

            float d2 = D2(b.TileX - x, b.TileY - y);

            if (d2 > rr)
                continue;

            float d = MathF.Sqrt(d2);

            b.Hp -= strength * (1f - .6f * d / radius);

            if (!b.Alive)
                Destroy(b);

            hit++;
        }

        foreach (var ship in ships)
        {
            if (!ship.Alive)
                continue;

            float d2 = D2(
                ship.X - x - .5f,
                ship.Y - y - .5f);

            if (d2 > rr)
                continue;

            float d = MathF.Sqrt(d2);

            ship.Hp = Math.Max(
                0f,
                ship.Hp - strength * (1f - .6f * d / radius));

            hit++;
        }

        return hit;
    }

    private void Impact(FallingMeteor meteor)
    {
        int x = (int)meteor.TargetX;
        int y = (int)meteor.TargetY;
        int r = meteor.Radius;

        Blast(x, y, r + 2, 115);

        foreach (int i in Disk(x, y, r))
        {
            float d = MathF.Sqrt(
                D2(i % Width - x, i / Width - y));

            ref var t = ref Edit(i);

            if (d == 0f)
            {
                if (!t.IsWater)
                {
                    t.Height = Byte(
                        Math.Max((int)SeaLevel, t.Height - 34));
                }

                Lava(i);
            }
            else if (d < .75f * r)
            {
                ChangeGround(
                    ref t,
                    Math.Max((int)SeaLevel, t.Height - 24),
                    TerrainKind.Crater);
            }
            else if (!t.IsWater)
            {
                t.Height = Byte(t.Height + 8);

                Ignite(i);
            }

            Reconcile(i);
        }

        Emit(
            SandboxEventKind.MeteorImpact,
            x,
            y,
            r,
            "陨星撞击");
    }

    private void WeatherAndDisasters()
    {
        for (int i = meteors.Count - 1; i >= 0; i--)
        {
            var m = meteors[i];

            m.Progress = Math.Min(1f, m.Progress + .0625f);

            if (m.Progress < 1f)
                continue;

            Impact(m);

            meteors.RemoveAt(i);
        }

        foreach (var v in volcanoes)
        {
            if (!v.Active)
                continue;

            v.Cooldown -= FixedDelta;

            if (v.Cooldown > 0f)
                continue;

            v.Cooldown = 3 + Next(3);

            int x = v.TileX;
            int y = v.TileY;

            Lava(Index(x, y));

            foreach (int i in Disk(x, y, 7))
            {
                float d = D2(
                    i % Width - x,
                    i / Width - y);

                if (d is > 0 and <= 1 ||
                    d is > 1 and <= 16 && Next(8) == 0)
                {
                    Lava(i);
                }
                else if (tiles[i].TreeDensity != 0)
                {
                    Ignite(i);
                }
            }

            Emit(
                SandboxEventKind.VolcanoErupt,
                x,
                y,
                7,
                "火山喷发");
        }

        for (int i = clouds.Count - 1; i >= 0; i--)
        {
            var c = clouds[i];

            c.X = Math.Clamp(
                c.X + c.Vx * FixedDelta,
                .5f,
                Width - .5f);

            c.Y = Math.Clamp(
                c.Y + c.Vy * FixedDelta,
                .5f,
                Height - .5f);

            c.RemainingSeconds -= FixedDelta;

            if (c.RemainingSeconds <= 0f)
            {
                clouds.RemoveAt(i);
                continue;
            }

            if (tick % 4 != 0)
                continue;

            int x = (int)c.X;
            int y = (int)c.Y;
            int r = (int)c.Radius;

            foreach (int j in Disk(x, y, r))
            {
                ref readonly var t = ref tiles[j];

                if (t.Moisture != 255 ||
                    (t.Fire | t.Plague | t.LavaHeat) != 0)
                {
                    Paint(j, GodPower.RainCloud, x, y);
                }
            }

            Treat(x, y, r, GodPower.RainCloud);
        }
    }
}
