using static Cosmos.Core.Sandbox.GodPower;

namespace Cosmos.Core.Sandbox;

public sealed partial class SandboxWorld
{
    public BrushResult ApplyBrush(GodPower power, int centerX, int centerY, int radius, bool isStrokeContinuation = false)
    {
        int x = centerX, y = centerY;
        if (!Enum.IsDefined(power) || !InBounds(x, y) || radius < 0) return new(false, 0, 0, "超出地图");
        int r = Math.Min(radius, Math.Max(Width, Height));
        bool limited = power is Meteor or Volcano or RainCloud;
        if (limited && isStrokeContinuation && ElapsedSeconds - lastStroke[(int)power] < .25)
            return new(false, 0, 0, "冷却中");

        int changed = 0, affected = 0;
        switch (power)
        {
            case Meteor:
                if (meteors.Count >= 16) break;
                int size = Math.Clamp(r, 3, 32);
                meteors.Add(new()
                {
                    Id = ++nextId, Radius = size, StartX = Math.Max(.5f, x - 12.5f),
                    StartY = Math.Max(.5f, y - 25.5f), TargetX = x + .5f, TargetY = y + .5f
                });
                Emit(SandboxEventKind.MeteorLaunch, x, y, size, "陨星降临");
                affected++;
                break;

            case Volcano:
                if (volcanoes.Count >= 24 || volcanoes.Exists(v => D2(x - v.TileX, y - v.TileY) <= 25)) break;
                volcanoes.Add(new() { Id = ++nextId, TileX = x, TileY = y, Cooldown = 2 });
                foreach (int i in Disk(x, y, Math.Clamp(r, 2, 6)))
                {
                    ref var t = ref Edit(i);
                    if (i == Index(x, y))
                    {
                        // Build the cone above sea level before opening the vent.
                        ChangeGround(ref t, 225, TerrainKind.Mountain);
                        Lava(i);
                    }
                    else ChangeGround(ref t, 202 + Next(17), TerrainKind.Mountain);
                    Reconcile(i);
                    changed++;
                }
                Emit(SandboxEventKind.VolcanoCreated, x, y, r, "火山隆起");
                affected++;
                break;

            case SpawnTribe:
            case SpawnSettlers:
                affected = Found(x, y, power == SpawnSettlers);
                break;

            case SpawnHerbivore:
            case SpawnPredator:
                int spot = Land(x, y);
                if (spot >= 0 && units.Count < UnitCap)
                {
                    Spawn(power == SpawnHerbivore ? UnitKind.Deer : UnitKind.Wolf, spot, null);
                    affected++;
                }
                break;

            case InspireSpark:
                foreach (var s in settlements)
                {
                    if (!s.Alive || D2(s.CenterX - x, s.CenterY - y) > Math.Max(18f * 18, (float)r * r)) continue;
                    s.TechProgress += 90;
                    affected++;
                    foreach (var b in buildings)
                        if (b.SettlementId == s.Id && b.Level < 3) { b.Level++; affected++; }
                    Emit(SandboxEventKind.InspirePulse, s.CenterX, s.CenterY, 90, "灵感迸发", s.ColorRgba);
                    Advance(s);
                }
                break;

            default:
                if (power == RainCloud)
                {
                    if (clouds.Count >= 24) break;
                    r = Math.Max(1, r);
                    clouds.Add(new()
                    {
                        Id = ++nextId, X = x + .5f, Y = y + .5f, Radius = Math.Max(1, r),
                        Vx = .45f, Vy = -.12f, RemainingSeconds = 7, Kind = CloudKind.Rain
                    });
                    affected++;
                }
                if (power == Demolish)
                    affected += volcanoes.RemoveAll(v => D2(x - v.TileX, y - v.TileY) <= (float)r * r);
                if (power == Lightning)
                {
                    r = Math.Max(2, r);
                    affected += Blast(x, y, r, 60);
                    Emit(SandboxEventKind.LightningStrike, x, y, r, "雷击");
                }
                if (power == Plague) Emit(SandboxEventKind.PlagueOutbreak, x, y, r, "瘟疫");
                if (power == TimeQuake) Emit(SandboxEventKind.QuakeWave, x, y, r, "时空震荡");
                foreach (int i in Disk(x, y, r))
                {
                    if (power == Demolish && occupied.TryGetValue(i, out var b))
                    {
                        Destroy(b);
                        affected++;
                    }
                    if (Paint(i, power, x, y)) changed++;
                }
                affected += Treat(x, y, r, power);
                break;
        }
        Cleanup();
        if (changed + affected == 0) return new(false, 0, 0, "没有适用目标");
        if (limited) lastStroke[(int)power] = ElapsedSeconds;
        return new(true, changed, affected, power.ToString());
    }

    private static void ChangeGround(ref Tile t, int h, TerrainKind kind)
    {
        t.Height = Byte(h);
        t.Terrain = kind;
        t.TreeDensity = t.LavaHeat = t.Fire = t.Freeze = 0;
        if (t.IsWater) t.Ore = OreKind.None;
        if (t.Temperature > 70 && kind != TerrainKind.Lava) t.Temperature = 30;
    }

    private bool Paint(int i, GodPower power, int x, int y)
    {
        var t = tiles[i];
        int h = t.Height;
        switch (power)
        {
            case RaiseLand:
            case LowerLand:
                h = Byte(h + (power == RaiseLand ? 36 : -36));
                if (h < SeaLevel && t.Terrain == TerrainKind.Lava) { Obsidian(i); return true; }
                t.Height = (byte)h;
                ChangeGround(ref t, h, Biome(t));
                if (t.Terrain == TerrainKind.Forest) t.TreeDensity = 140;
                break;
            case RaiseMountain: ChangeGround(ref t, 210, TerrainKind.Mountain); break;
            case PaintGrass:
                ChangeGround(ref t, Math.Clamp(h, 110, 160), TerrainKind.Grassland);
                t.Temperature = 22;
                t.Moisture = 148;
                break;
            case PaintDesert:
                ChangeGround(ref t, Math.Clamp(h, 106, 165), TerrainKind.Desert);
                t.Temperature = 43;
                t.Moisture = 8;
                break;
            case PaintSnow:
                ChangeGround(ref t, Math.Max(h, 110), h >= 196 ? TerrainKind.SnowPeak : TerrainKind.Tundra);
                t.Temperature = -25;
                t.Freeze = 255;
                break;
            case PaintLava:
                Lava(i);
                Reconcile(i);
                return true;
            case Demolish:
                if (!t.IsWater) ChangeGround(ref t, Math.Clamp(h, 105, 160), TerrainKind.Plains);
                t.Ore = OreKind.None;
                t.Plague = 0;
                break;
            case PlantForest:
                if (!t.IsWalkable) return false;
                t.Terrain = TerrainKind.Forest;
                t.TreeDensity = 230;
                break;
            case SprinkleOre:
                if (t.IsWater) return false;
                t.Ore = (OreKind)(1 + Next(4));
                break;
            case BlessUnit: t.Plague = 0; break;
            case RainCloud:
            case ColdSnap:
                if (t.Terrain == TerrainKind.Lava) { Obsidian(i); return true; }
                t.Fire = 0;
                if (power == RainCloud) { t.Moisture = 255; t.Plague = 0; }
                else { t.Freeze = 255; t.Temperature = -35; }
                break;
            case HeatWave:
                t.Freeze = 0;
                t.Temperature = (sbyte)Math.Min(120, t.Temperature + 40);
                t.Moisture = Byte(t.Moisture - 80);
                break;
            case FertileBloom:
                t.Plague = 0;
                t.Moisture = 210;
                if (t.IsWalkable && t.Terrain != TerrainKind.Farmland)
                {
                    t.Terrain = TerrainKind.Grassland;
                    t.TreeDensity = Byte(t.TreeDensity + 50);
                }
                break;
            case Lightning when i == Index(x, y):
                if (t.IsWater) return false;
                if (t.Terrain == TerrainKind.Sand && Next(8) == 0)
                    t.Ore = Next(2) == 0 ? OreKind.Iron : OreKind.Crystal;
                ChangeGround(ref t, h, TerrainKind.Scorched);
                break;
            case Lightning:
            case Wildfire:
                if (!Fuel(i)) return false;
                t.Fire = 230;
                break;
            case Plague: t.Plague = 220; break;
            case TimeQuake:
                int wave = (int)MathF.Sqrt(D2(i % Width - x, i / Width - y));
                int height = h + (wave % 2 == 0 ? 4 : -4);
                t.Height = Byte(t.IsWater ? Math.Min(SeaLevel - 1, height) : Math.Max((int)SeaLevel, height));
                if (t.IsWater) t.Terrain = Biome(t);
                break;
            default: return false;
        }
        if (Same(t, tiles[i])) return false;
        Edit(i) = t;
        Reconcile(i);
        return true;
    }

    private static bool Same(in Tile a, in Tile b) =>
        a.Height == b.Height && a.Terrain == b.Terrain && a.Moisture == b.Moisture &&
        a.Temperature == b.Temperature && a.Fire == b.Fire && a.TreeDensity == b.TreeDensity &&
        a.Ore == b.Ore && a.LavaHeat == b.LavaHeat && a.Freeze == b.Freeze &&
        a.SettlementId == b.SettlementId && a.Plague == b.Plague && a.Variant == b.Variant;

    private int Treat(int x, int y, int r, GodPower power)
    {
        int count = 0;
        foreach (var u in units)
        {
            float dx = u.X - x - .5f, dy = u.Y - y - .5f;
            if (!u.Alive || D2(dx, dy) > (float)r * r) continue;
            switch (power)
            {
                case BlessUnit:
                    u.Hp = u.MaxHp;
                    u.Blessed = true;
                    u.Infected = false;
                    Emit(SandboxEventKind.UnitBlessed, u.X, u.Y, 1, "祝福");
                    break;
                case RainCloud: u.Infected = u.Burning = false; break;
                case ColdSnap: u.Burning = false; break;
                case FertileBloom: u.Infected = false; break;
                case Plague: u.Infected = true; break;
                case TimeQuake: Push(u, dx, dy, 8); break;
                default: continue;
            }
            count++;
        }
        return count;
    }

    private void Obsidian(int i)
    {
        ref var t = ref Edit(i);
        ChangeGround(ref t, Math.Max(SeaLevel + 6, (int)t.Height), TerrainKind.Obsidian);
        t.Temperature = 28;
        Emit(SandboxEventKind.LavaObsidian, i % Width, i / Width, 1, "黑曜石", 0x9b87cbff);
        Reconcile(i);
    }

    private void Lava(int i)
    {
        if (tiles[i].IsWater) { Obsidian(i); return; }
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
        return t.IsWalkable && (t.TreeDensity > 0 || occupied.ContainsKey(i) ||
            t.Terrain is TerrainKind.Forest or TerrainKind.Grassland or TerrainKind.Plains or TerrainKind.Farmland);
    }

    private void Ignite(int i)
    {
        if (!Fuel(i) || tiles[i].Fire != 0 || tiles[i].Freeze != 0) return;
        Edit(i).Fire = 220;
        Reconcile(i);
    }

    // Collect active indices before spreading to avoid scan-direction chain reactions.
    private readonly List<int> active = [];
    private void Cells()
    {
        active.Clear();
        for (int i = 0; i < tiles.Length; i++)
        {
            ref readonly var t = ref tiles[i];
            if ((t.Fire | t.LavaHeat | t.Plague) != 0) active.Add(i);
        }
        foreach (int i in active)
        {
            ref var t = ref Edit(i);
            int x = i % Width, y = i / Width;
            if (t.Plague > 0) t.Plague = Byte(t.Plague - 3);
            if (t.Fire > 0)
            {
                foreach (int j in Disk(x, y, 1))
                    if (i != j && Next(100) < 32) Ignite(j);
                t.TreeDensity = Byte(t.TreeDensity - 32);
                t.Fire = Byte(t.Fire - 22);
                if (occupied.TryGetValue(i, out var building))
                {
                    building.Hp -= 12;
                    if (!building.Alive) Destroy(building);
                }
                if (t.Fire == 0) ChangeGround(ref t, t.Height, TerrainKind.Scorched);
                Reconcile(i);
            }
            if (t.LavaHeat == 0) continue;
            t.LavaHeat = Byte(t.LavaHeat - 6);
            if (t.LavaHeat == 0) { Obsidian(i); continue; }
            int low = i;
            foreach (int j in Disk(x, y, 1))
            {
                if (j == i) continue;
                if (tiles[j].IsWater)
                {
                    Obsidian(j);
                    t.LavaHeat = Byte(t.LavaHeat - 72);
                    if (t.LavaHeat < 60) { Obsidian(i); break; }
                    continue;
                }
                if (tiles[j].Height < tiles[low].Height && tiles[j].Terrain is not
                    (TerrainKind.Lava or TerrainKind.Obsidian)) low = j;
                if (Next(4) == 0) Ignite(j);
            }
            if (low != i && t.LavaHeat > 140 && Next(5) == 0)
            {
                Lava(low);
                Edit(low).LavaHeat = Byte(t.LavaHeat - 35);
            }
        }
    }

    private static void Push(SandboxUnit u, float dx, float dy, float force)
    {
        if (dx == 0 && dy == 0) dx = 1;
        float scale = force / MathF.Sqrt(D2(dx, dy));
        u.Vx = dx * scale;
        u.Vy = dy * scale;
    }

    private int Blast(int x, int y, int radius, int strength)
    {
        int hit = 0;
        foreach (var u in units)
        {
            float d = MathF.Sqrt(Distance2(u, x, y));
            if (d > radius) continue;
            u.Hp = Math.Max(0, u.Hp - strength * (1 - .7f * d / radius));
            Push(u, u.X - x - .5f, u.Y - y - .5f, 9);
            hit++;
        }
        foreach (var b in buildings)
        {
            float d = MathF.Sqrt(D2(b.TileX - x, b.TileY - y));
            if (!b.Alive || d > radius) continue;
            b.Hp -= strength * (1 - .6f * d / radius);
            if (!b.Alive) Destroy(b);
            hit++;
        }
        return hit;
    }

    private void Impact(FallingMeteor meteor)
    {
        int x = (int)meteor.TargetX, y = (int)meteor.TargetY, r = meteor.Radius;
        Blast(x, y, r + 2, 115);
        foreach (int i in Disk(x, y, r))
        {
            float d = MathF.Sqrt(D2(i % Width - x, i / Width - y));
            ref var t = ref Edit(i);
            if (d == 0)
            {
                if (!t.IsWater) t.Height = Byte(Math.Max((int)SeaLevel, t.Height - 34));
                Lava(i);
            }
            else if (d < .75f * r)
                ChangeGround(ref t, Math.Max((int)SeaLevel, t.Height - 24), TerrainKind.Crater);
            else if (!t.IsWater)
            {
                t.Height = Byte(t.Height + 8);
                Ignite(i);
            }
            Reconcile(i);
        }
        Emit(SandboxEventKind.MeteorImpact, x, y, r, "陨星撞击");
    }

    private void WeatherAndDisasters()
    {
        for (int i = meteors.Count - 1; i >= 0; i--)
        {
            var m = meteors[i];
            m.Progress = Math.Min(1, m.Progress + .0625f);
            if (m.Progress < 1) continue;
            Impact(m);
            meteors.RemoveAt(i);
        }
        foreach (var v in volcanoes)
        {
            if (!v.Active || (v.Cooldown -= .05f) > 0) continue;
            v.Cooldown = 3 + Next(3);
            int x = v.TileX, y = v.TileY;
            Lava(Index(x, y));
            foreach (int i in Disk(x, y, 7))
            {
                float d = D2(i % Width - x, i / Width - y);
                if (d is > 0 and <= 1 || d is > 1 and <= 16 && Next(8) == 0) Lava(i);
                else if (tiles[i].TreeDensity != 0) Ignite(i);
            }
            Emit(SandboxEventKind.VolcanoErupt, x, y, 7, "火山喷发");
        }
        for (int i = clouds.Count - 1; i >= 0; i--)
        {
            var c = clouds[i];
            c.X = Math.Clamp(c.X + c.Vx * .05f, .5f, Width - .5f);
            c.Y = Math.Clamp(c.Y + c.Vy * .05f, .5f, Height - .5f);
            c.RemainingSeconds -= .05f;
            if (c.RemainingSeconds <= 0) { clouds.RemoveAt(i); continue; }
            if (tick % 4 != 0) continue;
            int x = (int)c.X, y = (int)c.Y, r = (int)c.Radius;
            foreach (int j in Disk(x, y, r))
            {
                ref readonly var t = ref tiles[j];
                if (t.Moisture != 255 || (t.Fire | t.Plague | t.LavaHeat) != 0)
                    Paint(j, GodPower.RainCloud, x, y);
            }
            Treat(x, y, r, GodPower.RainCloud);
        }
    }
}
