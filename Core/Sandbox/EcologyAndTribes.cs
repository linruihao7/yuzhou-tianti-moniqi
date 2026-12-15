namespace Cosmos.Core.Sandbox;

public sealed partial class SandboxWorld
{
    private static readonly uint[] KingdomPalette =
    [
        0xE8483EFFu, 0x3B8EF5FFu, 0xF2B82EFFu, 0x34C759FFu,
        0xA855F7FFu, 0xFF7A2EFFu, 0x24CCE8FFu, 0xF0569CFFu,
        0x20B89EFFu, 0xE68A1EFFu, 0x5E6BFFFFu, 0x8CD932FFu,
        0xD72660FFu, 0x008FFBFFu, 0xFFD23FFFu, 0x00C88CFFu,
        0xC653EFFFu, 0xFF584BFFu, 0x00B8D9FFu, 0xFF80ABFFu,
        0x76D275FFu, 0xFC9842FFu, 0x8064F5FFu, 0xB6DD36FFu,
        0xD93838FFu, 0x4384D9FFu, 0xFFCA70FFu, 0x17C3B2FFu,
        0xED4BD6FFu, 0xF66D44FFu, 0x48CAE4FFu, 0x69CD45FFu
    ];

    private static readonly int[] EraThresholds = [0, 35, 85, 150, 230, 320, 430, 560];

    private static readonly string[] EraNames =
    [
        "原始部落", "农耕村落", "古典城邦", "中世纪王国",
        "工业帝国", "现代联邦", "未来巨城", "太空纪元"
    ];

    private static readonly (int Dx, int Dy)[] Directions =
        [(0, -1), (1, 0), (0, 1), (-1, 0)];

    private const int MaximumTerritoryRadius = 9;

    private SandboxSettlement? Nearest(int x, int y, int radius)
    {
        SandboxSettlement? result = null;
        float best = (float)radius * radius;
        foreach (var s in settlements)
        {
            if (!s.Alive) continue;
            float d = D2(s.CenterX - x, s.CenterY - y);
            if (d <= best) { best = d; result = s; }
        }
        return result;
    }

    private int Land(int x, int y)
    {
        if (!InBounds(x, y)) return -1;
        if (tiles[Index(x, y)].IsWalkable) return Index(x, y);
        int best = -1;
        float score = float.MaxValue;
        foreach (int i in Disk(x, y, 12))
        {
            float d = D2(i % Width - x, i / Width - y);
            if (tiles[i].IsWalkable && d < score) { best = i; score = d; }
        }
        return best;
    }

    private SandboxKingdom CreateKingdom()
    {
        int n = kingdoms.Count;
        const string regions = "青赤苍云雪松金白";
        const string rivers = "湾谷岭川";
        var k = new SandboxKingdom
        {
            Id = (ushort)(n + 1),
            Name = $"{regions[n % 8]}{rivers[n / 8]}王国",
            ColorRgba = KingdomPalette[n],
            Trait = (KingdomTrait)Next(4)
        };
        kingdoms.Add(k);
        return k;
    }

    private SandboxSettlement CreateCity(SandboxKingdom k, int center, int radius)
    {
        ushort id = (ushort)(settlements.Count + 1);
        bool capital = k.CapitalCityId == 0;
        if (capital) k.CapitalCityId = id;
        var s = new SandboxSettlement
        {
            Id = id,
            Name = capital ? $"{k.Name[..2]}部落" : $"{k.Name[..2]}新城{id}",
            CenterX = center % Width, CenterY = center / Width,
            KingdomId = k.Id, ColorRgba = k.ColorRgba,
            StyleIndex = Next(3), Food = 14, Wood = 4, Stone = 1
        };
        settlements.Add(s);
        SyncCity(s, k);
        Claim(s, radius);
        Construct(s, center, BuildingKind.Campfire);
        k.CityCount++;
        return s;
    }

    private int Found(int x, int y, bool settlers)
    {
        int center = Land(x, y);
        if (center < 0) return 0;
        x = center % Width;
        y = center / Width;
        var s = Nearest(x, y, settlers ? 36 : 18);
        int n = 2 + Next(2);
        if (s is null)
        {
            if (kingdoms.Count >= KingdomCap || settlements.Count >= CityCap ||
                buildings.Count >= BuildingCap || UnitCap - units.Count < 5 ||
                occupied.ContainsKey(center) || tiles[center].SettlementId != 0)
                return 0;
            var k = CreateKingdom();
            s = CreateCity(k, center, 5);
            n = 5 + Next(3);
            Emit(SandboxEventKind.TribeFounded, x, y, 1, s.Name, k.ColorRgba);
        }

        n = Math.Min(n, UnitCap - units.Count);
        var nearby = Disk(x, y, 2).Where(i => tiles[i].IsWalkable).ToArray();
        for (int j = 0; j < n; j++)
            Spawn(UnitKind.Human, j == 0 ? center : nearby[Next(nearby.Length)], s);
        RefreshKingdomTotals();
        return n;
    }

    private void Spawn(UnitKind kind, int i, SandboxSettlement? s)
    {
        if (units.Count >= UnitCap || (uint)i >= tiles.Length) return;
        int id = ++nextId;
        float x = i % Width + .5f, y = i / Width + .5f;
        var u = new SandboxUnit
        {
            Id = id, Kind = kind, SettlementId = s?.Id ?? 0,
            KingdomId = s?.KingdomId ?? 0,
            Name = kind switch
            {
                UnitKind.Human => $"族人{id}",
                UnitKind.Deer => $"鹿{id}",
                _ => $"狼{id}"
            },
            X = x, Y = y, TargetX = x, TargetY = y, Hp = 100f, MaxHp = 100f
        };
        units.Add(u);
        if (s != null) s.Population++;
        Emit(SandboxEventKind.UnitSpawned, x, y, 1, u.Name);
    }

    private void Claim(SandboxSettlement s, int radius)
    {
        foreach (int i in Disk(s.CenterX, s.CenterY, radius))
        {
            if (!tiles[i].IsWalkable || tiles[i].SettlementId != 0) continue;
            Edit(i).SettlementId = s.Id;
            s.TerritoryTiles++;
        }
    }

    private void Construct(SandboxSettlement s, int i, BuildingKind kind)
    {
        if (buildings.Count >= BuildingCap || occupied.ContainsKey(i) ||
            !tiles[i].IsWalkable || tiles[i].SettlementId != s.Id) return;
        if (tiles[i].Terrain == TerrainKind.Road) Edit(i).Terrain = TerrainKind.Plains;
        var b = new SandboxBuilding
        {
            Id = ++nextId, Kind = kind, SettlementId = s.Id,
            TileX = i % Width, TileY = i / Width,
            Hp = 100f, MaxHp = 100f, BuildProgress = 1f
        };
        buildings.Add(b);
        occupied.Add(i, b);
        Emit(SandboxEventKind.BuildingCompleted, b.TileX, b.TileY, 1, kind.ToString(), s.ColorRgba);
        if (s.Era >= 1) ConnectVillageRoads(s);
    }

    private void Destroy(SandboxBuilding b)
    {
        if (!occupied.Remove(Index(b.TileX, b.TileY))) return;
        b.Hp = 0f;
        b.Burning = false;
        Emit(SandboxEventKind.BuildingDestroyed, b.TileX, b.TileY, 1, b.Kind.ToString());
    }

    private void Reconcile(int i)
    {
        ref readonly var t = ref tiles[i];
        if (!t.IsWalkable && t.SettlementId != 0)
        {
            var s = GetCity(t.SettlementId);
            if (s != null) s.TerritoryTiles = Math.Max(0, s.TerritoryTiles - 1);
            Edit(i).SettlementId = 0;
        }
        if (!occupied.TryGetValue(i, out var b)) return;
        if (!t.IsWalkable) Destroy(b);
        else b.Burning = t.Fire != 0;
    }

    private void Cleanup()
    {
        RemoveLostShips();
        foreach (var u in units)
        {
            if (u.Alive) continue;
            expeditions.Remove(u.Id);
            embarked.Remove(u.Id);
            stunnedUntil.Remove(u.Id);
        }
        units.RemoveAll(static u => !u.Alive);
        buildings.RemoveAll(static b => !b.Alive);
        RefreshKingdomTotals();

        foreach (var s in settlements)
        {
            if (!s.Alive || s.Population > 0) continue;
            if (s.CapturingKingdomId != 0 || HasEnemies(s.KingdomId))
            {
                bool contested = false;
                foreach (var u in units)
                    if (IsSoldier(u) && !embarked.Contains(u.Id) &&
                        AreAtWar(s.KingdomId, u.KingdomId) &&
                        Distance2(u, s.CenterX, s.CenterY) <= 100f)
                    { contested = true; break; }
                if (contested) continue;
            }
            s.Alive = false;
            s.IsCapital = false;
            s.CaptureProgress = 0f;
            s.CapturingKingdomId = 0;
            for (int i = 0; i < tiles.Length; i++)
                if (tiles[i].SettlementId == s.Id) Edit(i).SettlementId = 0;
            s.TerritoryTiles = 0;
            foreach (var b in buildings)
                if (b.SettlementId == s.Id) Destroy(b);
        }

        buildings.RemoveAll(static b => !b.Alive);
        RefreshKingdomTotals();
        foreach (var k in kingdoms)
        {
            if (!k.Alive || k.CityCount != 0 || k.TotalSoldiers != 0) continue;
            k.Alive = false;
            k.CapitalCityId = 0;
            ClearKingdomRelations(k.Id);
            foreach (var ship in ships)
                if (ship.KingdomId == k.Id) ship.Hp = 0f;
            Emit(SandboxEventKind.KingdomFallen, Width / 2, Height / 2, 1,
                $"{k.Name}覆灭", k.ColorRgba);
        }
        RemoveLostShips();
    }

    private void Advance(SandboxSettlement s)
    {
        if (GetKingdom(s.KingdomId) is not { Alive: true } k) return;
        int count = 0;
        foreach (var b in buildings)
            if (b.Alive && GetCity(b.SettlementId)?.KingdomId == k.Id) count++;

        int oldEra = k.Era;
        while (k.Era < 7 && k.TechProgress >= EraThresholds[k.Era + 1])
        {
            if ((k.Era == 0 && count < 3) || (k.Era == 1 && count < 6)) break;
            k.Era++;
            Emit(SandboxEventKind.EraUp, s.CenterX, s.CenterY, k.Era, EraNames[k.Era], k.ColorRgba);
        }
        SyncKingdomCities(k);
        if (oldEra == 0 && k.Era >= 1)
            foreach (var city in settlements)
                if (city.Alive && city.KingdomId == k.Id) ConnectVillageRoads(city);
        if (oldEra != k.Era) UpgradeArmy(k);
        TryAwaken(k);
    }

    private bool HasBuilding(ushort cityId, BuildingKind kind)
    {
        foreach (var b in buildings)
            if (b.Alive && b.SettlementId == cityId && b.Kind == kind) return true;
        return false;
    }

    private int AdjacentWater(int i)
    {
        int x = i % Width, y = i / Width;
        foreach (var (dx, dy) in Directions)
            if (InBounds(x + dx, y + dy) && tiles[Index(x + dx, y + dy)].IsWater)
                return Index(x + dx, y + dy);
        return -1;
    }

    private bool HasBuildingClearance(SandboxSettlement s, int x, int y)
    {
        for (int j = Math.Max(0, y - 1); j <= Math.Min(Height - 1, y + 1); j++)
        for (int i = Math.Max(0, x - 1); i <= Math.Min(Width - 1, x + 1); i++)
            if (occupied.TryGetValue(Index(i, j), out var b) && b.Alive && b.SettlementId == s.Id)
                return false;
        return true;
    }

    private void ConnectVillageRoads(SandboxSettlement s)
    {
        if (!s.Alive || s.Era < 1) return;
        int root = Index(s.CenterX, s.CenterY);
        if (!tiles[root].IsWalkable || tiles[root].SettlementId != s.Id) return;
        Flood(root, false, s.Id);
        foreach (var b in buildings)
        {
            if (!b.Alive || b.SettlementId != s.Id) continue;
            int i = Index(b.TileX, b.TileY);
            if (routeParent[i] < 0) continue;
            i = routeParent[i];
            while (i != root && i >= 0)
            {
                ref readonly var t = ref tiles[i];
                if (t.Terrain is not (TerrainKind.Farmland or TerrainKind.Road) &&
                    t.SettlementId == s.Id && !occupied.ContainsKey(i))
                {
                    ref var road = ref Edit(i);
                    road.Terrain = TerrainKind.Road;
                    road.TreeDensity = 0;
                }
                i = routeParent[i];
            }
        }
    }

    private void Develop(SandboxSettlement s)
    {
        if (GetKingdom(s.KingdomId) is not { Alive: true } k || s.Population == 0) return;
        Claim(s, Math.Min(MaximumTerritoryRadius, 5 + s.Population / 3));
        int housing = 6, mask = 0;
        foreach (var b in buildings)
        {
            if (!b.Alive || b.SettlementId != s.Id) continue;
            mask |= 1 << (int)b.Kind;
            if (b.Kind is BuildingKind.Tent or BuildingKind.Hut or BuildingKind.Farmhouse)
                housing += 3 * b.Level;
        }

        int site = -1, coast = -1, field = -1;
        float best = float.MaxValue, coastalBest = float.MaxValue;
        foreach (int i in Disk(s.CenterX, s.CenterY, MaximumTerritoryRadius + 1))
        {
            ref readonly var t = ref tiles[i];
            if (!t.IsWalkable || t.Fire != 0 || t.LavaHeat != 0 || occupied.ContainsKey(i)) continue;
            int x = i % Width, y = i / Width;
            float d = D2(x - s.CenterX, y - s.CenterY);
            bool owned = t.SettlementId == s.Id;
            if ((owned || t.SettlementId == 0) && AdjacentWater(i) >= 0 && d < coastalBest)
            {
                bool linked = owned;
                foreach (var (dx, dy) in Directions)
                    if (InBounds(x + dx, y + dy) && tiles[Index(x + dx, y + dy)].SettlementId == s.Id)
                        linked = true;
                if (linked) { coast = i; coastalBest = d; }
            }
            if (!owned) continue;
            if (t.Terrain is TerrainKind.Plains or TerrainKind.Grassland) field = i;
            if (t.Terrain == TerrainKind.Farmland) continue;
            if (!HasBuildingClearance(s, x, y)) d += 1000f;
            if (t.Terrain == TerrainKind.Road) d += 200f;
            if (d < best) { best = d; site = i; }
        }

        int next = 0;
        while (next < 7 && (mask & (1 << next)) != 0) next++;
        if (next == 7)
        {
            if (coast >= 0 && (mask & (1 << 8)) == 0) next = 8;
            else if ((mask & (1 << 7)) == 0 && (s.Era >= 1 || HasEnemies(k.Id))) next = 7;
            else if (s.Era >= 2 && (mask & (1 << 9)) == 0) next = 9;
            else if (k.Ascended && (mask & (1 << 10)) == 0) next = 10;
            else if (s.Era >= 7 && (mask & (1 << 11)) == 0) next = 11;
            else next = -1;
        }

        if (next == 8) site = coast;
        int cost = next == 7 && !k.Ascended ? 2 : 4;
        if (next >= 0 && site >= 0 && buildings.Count < BuildingCap && s.Wood >= cost && s.Stone >= 1)
        {
            if (tiles[site].SettlementId == 0)
            {
                Edit(site).SettlementId = s.Id;
                s.TerritoryTiles++;
            }
            s.Wood -= cost;
            s.Stone--;
            Construct(s, site, (BuildingKind)next);
            foreach (var u in units)
                if (u.Alive && u.SettlementId == s.Id && u.Role == UnitRole.Civilian && !u.Enraged)
                { Target(u, site, UnitTask.Build); break; }
        }

        if ((mask & 8) != 0 && field >= 0 && !occupied.ContainsKey(field) &&
            tiles[field].Terrain is TerrainKind.Plains or TerrainKind.Grassland)
        {
            Edit(field).Terrain = TerrainKind.Farmland;
            s.Food += 3;
        }

        if (s.IsCapital)
        {
            int gain = 1;
            if (k.Ascended && k.Path == AscensionPath.Digital && tick % 40 == 0) gain++;
            if (k.TechProgress <= int.MaxValue - gain) k.TechProgress += gain;
            AccumulateAffinity(k, s);
            Advance(s);
        }

        int birthTicks = k.Ascended && k.Path == AscensionPath.Genetic ? 40 : 80;
        if (tick % birthTicks != 0) return;
        s.Food = Math.Max(0, s.Food - (s.Population + 4) / 5);
        if (s.Food < 18 || s.Population >= housing || units.Count >= UnitCap) return;
        int birth = Land(s.CenterX, s.CenterY);
        if (birth < 0) return;
        s.Food -= 6;
        Spawn(UnitKind.Human, birth, s);
    }

    private void Target(SandboxUnit u, int i, UnitTask task)
    {
        u.TargetX = i % Width + .5f;
        u.TargetY = i / Width + .5f;
        u.Task = task;
    }

    private void Escape(SandboxUnit u, float x, float y)
    {
        Push(u, u.X - x, u.Y - y, 3f);
        u.TargetX = Math.Clamp(u.X + u.Vx, .5f, Width - .5f);
        u.TargetY = Math.Clamp(u.Y + u.Vy, .5f, Height - .5f);
        u.Task = UnitTask.Flee;
    }

    private void Decide(SandboxUnit u)
    {
        int x = (int)u.X, y = (int)u.Y;
        if (u.Kind == UnitKind.Human)
        {
            foreach (var b in buildings)
            {
                if (!b.Burning || b.SettlementId != u.SettlementId ||
                    Distance2(u, b.TileX, b.TileY) > 36f) continue;
                int i = Index(b.TileX, b.TileY);
                Target(u, i, UnitTask.Extinguish);
                if (Distance2(u, b.TileX, b.TileY) <= 4f)
                {
                    Edit(i).Fire = 0;
                    b.Burning = false;
                }
                return;
            }
        }

        if (u.Kind != UnitKind.Wolf)
            foreach (int i in Disk(x, y, 2))
                if (tiles[i].Fire != 0 || tiles[i].LavaHeat != 0)
                { Escape(u, i % Width + .5f, i / Width + .5f); return; }

        foreach (var v in units)
        {
            if (!v.Alive || v == u || embarked.Contains(v.Id)) continue;
            float d = D2(v.X - u.X, v.Y - u.Y);
            if (d > 9f) continue;
            if (v.Kind == UnitKind.Wolf && u.Kind != UnitKind.Wolf)
            { Escape(u, v.X, v.Y); return; }
            if (u.Kind == UnitKind.Wolf && v.Kind == UnitKind.Deer)
            {
                Target(u, Index((int)v.X, (int)v.Y), UnitTask.Hunt);
                if (d < 1f) v.Hp -= 10f;
                return;
            }
        }

        if (u.Kind != UnitKind.Human)
        {
            int a = Math.Clamp(x + Next(7) - 3, 0, Width - 1);
            int b = Math.Clamp(y + Next(7) - 3, 0, Height - 1);
            if (tiles[Index(a, b)].IsWalkable) Target(u, Index(a, b), UnitTask.Wander);
            return;
        }

        if (GetCity(u.SettlementId) is not { Alive: true } s) return;
        var work = (UnitTask)(((long)u.Id + tick / 20) % 3 + 2);
        int resource = Index(s.CenterX, s.CenterY);
        for (int attempt = 0; attempt < 12; attempt++)
        {
            int a = s.CenterX + Next(11) - 5, b = s.CenterY + Next(11) - 5;
            if (!InBounds(a, b) || tiles[Index(a, b)].SettlementId != s.Id) continue;
            resource = Index(a, b);
            if (work == UnitTask.GatherWood && tiles[resource].TreeDensity > 0 ||
                work == UnitTask.GatherOre && tiles[resource].Ore != OreKind.None ||
                work == UnitTask.GatherFood) break;
        }

        Target(u, resource, work);
        ref readonly var t = ref tiles[resource];
        if (work == UnitTask.GatherWood)
        {
            s.Wood += t.TreeDensity > 0 ? 4 : 2;
            if (t.TreeDensity > 0)
            {
                Edit(resource).TreeDensity = Byte(t.TreeDensity - 12);
                if (t.TreeDensity == 0 && t.Terrain == TerrainKind.Forest)
                    Edit(resource).Terrain = TerrainKind.Plains;
            }
        }
        else if (work == UnitTask.GatherFood) s.Food += t.Terrain == TerrainKind.Farmland ? 5 : 3;
        else { s.Stone++; if (t.Ore != OreKind.None) s.Ore++; }
    }

    private void MoveUnit(SandboxUnit u, float speed)
    {
        float dx = u.TargetX - u.X, dy = u.TargetY - u.Y;
        float scale = speed / Math.Max(.15f, MathF.Sqrt(D2(dx, dy)));
        u.Vx = .82f * u.Vx + .18f * dx * scale;
        u.Vy = .82f * u.Vy + .18f * dy * scale;
        float x = Math.Clamp(u.X + u.Vx * FixedDelta, .5f, Width - .5f);
        float y = Math.Clamp(u.Y + u.Vy * FixedDelta, .5f, Height - .5f);
        if (tiles[Index((int)x, (int)y)].IsWalkable || !tiles[Index((int)u.X, (int)u.Y)].IsWalkable)
        { u.X = x; u.Y = y; }
        else { u.Vx = 0f; u.Vy = 0f; }
        u.Facing = (sbyte)(u.Vx < 0 ? -1 : 1);
        u.AnimPhase = (u.AnimPhase + FixedDelta * MathF.Sqrt(D2(u.Vx, u.Vy))) % 1f;
    }

    private void PeopleAndAnimals()
    {
        foreach (var u in units)
        {
            if (!u.Alive) continue;
            u.Age += FixedDelta / 15f;
            u.AttackCooldown = Math.Max(0f, u.AttackCooldown - FixedDelta);
            if (IsPlagueImmune(u)) u.Infected = false;
            if (embarked.Contains(u.Id)) continue;
            ref readonly var t = ref tiles[Index((int)u.X, (int)u.Y)];
            if (t.Plague != 0 && !IsPlagueImmune(u)) u.Infected = true;
            u.Burning = t.Fire != 0 || t.LavaHeat != 0;
            if (u.Burning) u.Hp -= 1.2f;
            if (u.Infected)
            {
                u.Hp -= .06f;
                if (tick % 10 == 0)
                    foreach (var v in units)
                        if (v.Alive && !v.Infected && !IsPlagueImmune(v) && !embarked.Contains(v.Id) &&
                            D2(v.X - u.X, v.Y - u.Y) <= 4f) v.Infected = true;
            }
            if (!u.Alive || u.Enraged || u.Role != UnitRole.Civilian) continue;
            if ((tick + (long)u.Id) % 20 == 0) Decide(u);
            MoveUnit(u, 1.8f);
        }
        Cleanup();
        if (tick % TicksPerSecond != 0) return;
        foreach (var s in settlements)
            if (s.Alive) Develop(s);
        RefreshKingdomTotals();
    }

    private bool ColonySite(int i)
    {
        if (!tiles[i].IsWalkable || tiles[i].SettlementId != 0 || tiles[i].Fire != 0 ||
            occupied.ContainsKey(i)) return false;
        foreach (var s in settlements)
            if (s.Alive && D2(s.CenterX - i % Width, s.CenterY - i / Width) < 324f)
                return false;
        return true;
    }

    private void DispatchSettler(SandboxKingdom k)
    {
        if (k.TotalPopulation < 14 || k.CityCount >= 4 || settlements.Count >= CityCap ||
            buildings.Count >= BuildingCap || HasEnemies(k.Id)) return;
        foreach (var u in units)
            if (u.Alive && u.KingdomId == k.Id && u.Role == UnitRole.Settler) return;

        foreach (var s in settlements)
        {
            if (!s.Alive || s.KingdomId != k.Id || s.Population < 4) continue;
            var settler = units.Find(u => u.Alive && !u.Enraged && u.SettlementId == s.Id &&
                u.Role == UnitRole.Civilian && !embarked.Contains(u.Id));
            if (settler is null) continue;
            int start = Index((int)settler.X, (int)settler.Y);
            int count = Flood(start, false);
            int destination = -1;
            for (int j = 0; j < count; j++)
                if (ColonySite(routeQueue[j])) { destination = routeQueue[j]; break; }
            if (destination >= 0)
            {
                settler.Role = UnitRole.Settler;
                settler.Task = UnitTask.Settle;
                expeditions[settler.Id] = BuildRoute(destination);
                return;
            }
            if (LaunchVoyage(s, null, settler)) return;
        }
    }

    private void FinishColony(SandboxUnit u, int site)
    {
        expeditions.Remove(u.Id);
        u.Role = UnitRole.Civilian;
        u.Task = UnitTask.Idle;
        if (GetKingdom(u.KingdomId) is not { Alive: true } k || k.CityCount >= 4 ||
            settlements.Count >= CityCap || buildings.Count >= BuildingCap || !ColonySite(site)) return;
        var city = CreateCity(k, site, 5);
        u.SettlementId = city.Id;
        Target(u, site, UnitTask.Idle);
        Emit(SandboxEventKind.CityFounded, city.CenterX, city.CenterY, 1, city.Name, k.ColorRgba);
        RefreshKingdomTotals();
    }
}
