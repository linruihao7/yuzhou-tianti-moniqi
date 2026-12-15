namespace Cosmos.Core.Sandbox;

public sealed partial class SandboxWorld
{
    // High-contrast kingdom colors in 0xRRGGBBAA format.
    // The palette covers all 32 settlement slots without repeating.
    private static readonly uint[] KingdomPalette =
    [
        0xE8483EFFu, // Crimson
        0x3B8EF5FFu, // Royal Blue
        0xF2B82EFFu, // Sun Gold
        0x34C759FFu, // Emerald
        0xA855F7FFu, // Amethyst
        0xFF7A2EFFu, // Coral Orange
        0x24CCE8FFu, // Astral Cyan
        0xF0569CFFu, // Rose
        0x20B89EFFu, // Teal
        0xE68A1EFFu, // Amber
        0x5E6BFFFFu, // Indigo
        0x8CD932FFu, // Lime
        0xD72660FFu, // Raspberry
        0x008FFBFFu, // Azure
        0xFFD23FFFu, // Golden Yellow
        0x00C88CFFu, // Jade
        0xC653EFFFu, // Orchid
        0xFF584BFFu, // Vermilion
        0x00B8D9FFu, // Lagoon
        0xFF80ABFFu, // Sakura
        0x76D275FFu, // Spring Green
        0xFC9842FFu, // Tangerine
        0x8064F5FFu, // Violet
        0xB6DD36FFu, // Chartreuse
        0xD93838FFu, // Ruby
        0x4384D9FFu, // Sapphire
        0xFFCA70FFu, // Honey
        0x17C3B2FFu, // Turquoise
        0xED4BD6FFu, // Magenta
        0xF66D44FFu, // Persimmon
        0x48CAE4FFu, // Sky Blue
        0x69CD45FFu  // Leaf Green
    ];

    private const int MaximumTerritoryRadius = 9;
    private const int RoadSearchDiameter = MaximumTerritoryRadius * 2 + 1;
    private const int RoadSearchCapacity = RoadSearchDiameter * RoadSearchDiameter;

    private static readonly (int Dx, int Dy)[] RoadDirections =
    [
        (0, -1),
        (1, 0),
        (0, 1),
        (-1, 0)
    ];

    private SandboxSettlement? Nearest(int x, int y, int radius)
    {
        SandboxSettlement? result = null;
        float best = (float)radius * radius;
        foreach (var s in settlements)
        {
            float d = D2(s.CenterX - x, s.CenterY - y);
            if (s.Alive && d <= best) { best = d; result = s; }
        }
        return result;
    }

    private int Land(int x, int y)
    {
        if (GetTile(x, y).IsWalkable) return Index(x, y);
        int best = -1;
        float score = float.MaxValue;
        foreach (int i in Disk(x, y, 12))
        {
            float d = D2(i % Width - x, i / Width - y);
            if (tiles[i].IsWalkable && d < score) { best = i; score = d; }
        }
        return best;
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
            if (settlements.Count >= TribeCap || buildings.Count >= BuildingCap || UnitCap - units.Count < 5)
                return 0;
            int k = settlements.Count;
            const string regions = "青赤苍云雪松金白";
            const string rivers = "湾谷岭川";
            uint color = KingdomPalette[k % KingdomPalette.Length];
            s = new()
            {
                Id = (ushort)(k + 1), Name = $"{regions[k % 8]}{rivers[k / 8]}部落",
                ColorRgba = color, CenterX = x, CenterY = y, StyleIndex = Next(3), Food = 14, Wood = 4
            };
            settlements.Add(s);
            Claim(s, 5);
            Construct(s, center, BuildingKind.Campfire);
            Emit(SandboxEventKind.TribeFounded, x, y, 1, s.Name, color);
            n = 5 + Next(3);
        }
        n = Math.Min(n, UnitCap - units.Count);
        var nearby = Disk(x, y, 2).Where(i => tiles[i].IsWalkable).ToArray();
        for (int j = 0; j < n; j++)
            Spawn(UnitKind.Human, j == 0 ? center : nearby[Next(nearby.Length)], s);
        return n;
    }

    private void Spawn(UnitKind kind, int i, SandboxSettlement? s)
    {
        int id = ++nextId;
        float x = i % Width + .5f, y = i / Width + .5f;
        var u = new SandboxUnit
        {
            Id = id, Kind = kind,
            Name = kind switch { UnitKind.Human => $"族人{id}", UnitKind.Deer => $"鹿{id}", _ => $"狼{id}" },
            X = x, Y = y, TargetX = x, TargetY = y, MaxHp = 100, Hp = 100, SettlementId = s?.Id ?? 0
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
        var b = new SandboxBuilding
        {
            Id = ++nextId, Kind = kind, SettlementId = s.Id,
            TileX = i % Width, TileY = i / Width, Hp = 100, MaxHp = 100, BuildProgress = 1
        };
        buildings.Add(b);
        occupied.Add(i, b);
        Emit(SandboxEventKind.BuildingCompleted, b.TileX, b.TileY, 1, kind.ToString(), s.ColorRgba);

        if (s.Era >= 1)
            ConnectVillageRoads(s);
    }

    private void Destroy(SandboxBuilding b)
    {
        if (!occupied.Remove(Index(b.TileX, b.TileY))) return;
        b.Hp = 0;
        b.Burning = false;
        Emit(SandboxEventKind.BuildingDestroyed, b.TileX, b.TileY, 1, b.Kind.ToString());
    }

    private void Reconcile(int i)
    {
        ref readonly var t = ref tiles[i];
        if (!t.IsWalkable && t.SettlementId != 0)
        {
            settlements[t.SettlementId - 1].TerritoryTiles--;
            Edit(i).SettlementId = 0;
        }
        if (!occupied.TryGetValue(i, out var b)) return;
        if (!t.IsWalkable) Destroy(b);
        else b.Burning = t.Fire > 0;
    }

    private void Cleanup()
    {
        foreach (var u in units)
            if (!u.Alive && u.SettlementId > 0) settlements[u.SettlementId - 1].Population--;
        units.RemoveAll(u => !u.Alive);
        buildings.RemoveAll(b => !b.Alive);
        foreach (var s in settlements)
        {
            if (!s.Alive || s.Population > 0) continue;
            s.Alive = false;
            foreach (int i in Disk(s.CenterX, s.CenterY, MaximumTerritoryRadius))
                if (tiles[i].SettlementId == s.Id) Edit(i).SettlementId = 0;
            s.TerritoryTiles = 0;
            foreach (var b in buildings) if (b.SettlementId == s.Id) Destroy(b);
        }
        buildings.RemoveAll(b => !b.Alive);
    }

    private void Advance(SandboxSettlement s)
    {
        int n = buildings.Count(b => b.Alive && b.SettlementId == s.Id);
        while ((s.Era == 0 && n >= 3 && s.TechProgress >= 35) ||
               (s.Era == 1 && n >= 6 && s.TechProgress >= 85))
        {
            s.Era++;
            Emit(SandboxEventKind.EraUp, s.CenterX, s.CenterY, s.Era,
                s.Era == 1 ? "农耕村落" : "古典城邦", s.ColorRgba);

            if (s.Era == 1)
                ConnectVillageRoads(s);
        }
    }

    // A free 3x3 neighborhood guarantees a minimum Chebyshev distance
    // of two tiles from every existing building of this settlement.
    private bool HasBuildingClearance(SandboxSettlement s, int x, int y)
    {
        int minX = Math.Max(0, x - 1);
        int maxX = Math.Min(Width - 1, x + 1);
        int minY = Math.Max(0, y - 1);
        int maxY = Math.Min(Height - 1, y + 1);

        for (int ty = minY; ty <= maxY; ty++)
        for (int tx = minX; tx <= maxX; tx++)
        {
            if (occupied.TryGetValue(Index(tx, ty), out var b) &&
                b.Alive && b.SettlementId == s.Id)
                return false;
        }

        return true;
    }

    // Build a deterministic shortest-path tree from the village center.
    // Only paths leading to actual buildings become roads.
    // Farmland, hazards, foreign territory and occupied plots are protected.
    private void ConnectVillageRoads(SandboxSettlement s)
    {
        if (!s.Alive || s.Era < 1 || !InBounds(s.CenterX, s.CenterY)) return;

        int center = Index(s.CenterX, s.CenterY);
        ref readonly var origin = ref tiles[center];

        if (!origin.IsWalkable || origin.SettlementId != s.Id ||
            origin.Fire > 0 || origin.LavaHeat > 0 ||
            origin.Terrain == TerrainKind.Farmland)
            return;

        int left = s.CenterX - MaximumTerritoryRadius;
        int top = s.CenterY - MaximumTerritoryRadius;

        Span<int> parents = stackalloc int[RoadSearchCapacity];
        Span<int> queue = stackalloc int[RoadSearchCapacity];
        parents.Fill(-1);

        int root = MaximumTerritoryRadius * RoadSearchDiameter + MaximumTerritoryRadius;
        parents[root] = root;

        int head = 0;
        int tail = 0;
        queue[tail++] = root;

        while (head < tail)
        {
            int current = queue[head++];
            int localX = current % RoadSearchDiameter;
            int localY = current / RoadSearchDiameter;

            foreach (var (dx, dy) in RoadDirections)
            {
                int nx = localX + dx;
                int ny = localY + dy;

                if ((uint)nx >= RoadSearchDiameter || (uint)ny >= RoadSearchDiameter)
                    continue;

                int next = ny * RoadSearchDiameter + nx;
                if (parents[next] != -1) continue;

                int worldX = left + nx;
                int worldY = top + ny;
                if (!InBounds(worldX, worldY)) continue;

                int i = Index(worldX, worldY);
                ref readonly var t = ref tiles[i];

                if (t.SettlementId != s.Id || !t.IsWalkable ||
                    t.Fire > 0 || t.LavaHeat > 0 ||
                    t.Terrain == TerrainKind.Farmland)
                    continue;

                if (occupied.TryGetValue(i, out var building))
                {
                    if (building.Alive && building.SettlementId == s.Id)
                        parents[next] = current;

                    // Buildings can be destinations but cannot be transit tiles.
                    continue;
                }

                parents[next] = current;
                queue[tail++] = next;
            }
        }

        foreach (var building in buildings)
        {
            if (!building.Alive || building.SettlementId != s.Id) continue;

            int bx = building.TileX - left;
            int by = building.TileY - top;

            if ((uint)bx >= RoadSearchDiameter || (uint)by >= RoadSearchDiameter)
                continue;

            int destination = by * RoadSearchDiameter + bx;
            if (destination == root || parents[destination] < 0) continue;

            int current = parents[destination];

            while (current != root && current >= 0)
            {
                int x = left + current % RoadSearchDiameter;
                int y = top + current / RoadSearchDiameter;
                int i = Index(x, y);

                ref readonly var t = ref tiles[i];

                if (t.Terrain != TerrainKind.Road &&
                    t.Terrain != TerrainKind.Farmland &&
                    t.SettlementId == s.Id &&
                    t.IsWalkable &&
                    t.Fire == 0 &&
                    t.LavaHeat == 0 &&
                    !occupied.ContainsKey(i))
                {
                    ref var road = ref Edit(i);
                    road.Terrain = TerrainKind.Road;
                    road.TreeDensity = 0;
                }

                current = parents[current];
            }
        }
    }

    private void Develop(SandboxSettlement s)
    {
        Claim(s, Math.Min(MaximumTerritoryRadius, 5 + s.Population / 3));
        int housing = 6, mask = 0;
        foreach (var b in buildings)
        {
            if (!b.Alive || b.SettlementId != s.Id) continue;
            mask |= 1 << (int)b.Kind;
            if (b.Kind is BuildingKind.Tent or BuildingKind.Hut or BuildingKind.Farmhouse)
                housing += 3 * b.Level;
        }

        int next = 0;
        while (next < 7 && (mask & (1 << next)) != 0) next++;

        bool canBuild = next < 7 && buildings.Count < BuildingCap && s.Wood >= 4 && s.Stone >= 1;

        int spacedSite = -1;
        int fallbackSite = -1;
        int spacedRoadSite = -1;
        int fallbackRoadSite = -1;
        int field = -1;

        float bestSpaced = float.MaxValue;
        float bestFallback = float.MaxValue;
        float bestSpacedRoad = float.MaxValue;
        float bestFallbackRoad = float.MaxValue;

        foreach (int i in Disk(s.CenterX, s.CenterY, MaximumTerritoryRadius))
        {
            ref readonly var t = ref tiles[i];

            if (t.SettlementId != s.Id || !t.IsWalkable ||
                occupied.ContainsKey(i) || t.Fire > 0 || t.LavaHeat > 0)
                continue;

            if (t.Terrain is TerrainKind.Plains or TerrainKind.Grassland)
                field = i;

            if (!canBuild || t.Terrain == TerrainKind.Farmland)
                continue;

            int x = i % Width;
            int y = i / Width;
            float d = D2(x - s.CenterX, y - s.CenterY);

            bool spaced = HasBuildingClearance(s, x, y);

            if (t.Terrain == TerrainKind.Road)
            {
                if (spaced)
                {
                    if (d < bestSpacedRoad)
                    {
                        bestSpacedRoad = d;
                        spacedRoadSite = i;
                    }
                }
                else if (d < bestFallbackRoad)
                {
                    bestFallbackRoad = d;
                    fallbackRoadSite = i;
                }

                continue;
            }

            if (spaced)
            {
                if (d < bestSpaced)
                {
                    bestSpaced = d;
                    spacedSite = i;
                }
            }
            else if (d < bestFallback)
            {
                bestFallback = d;
                fallbackSite = i;
            }
        }

        // Prefer spacious plots, preserve roads where possible, and allow
        // adjacent construction only when no spaced plot remains.
        int site = spacedSite >= 0 ? spacedSite
            : spacedRoadSite >= 0 ? spacedRoadSite
            : fallbackSite >= 0 ? fallbackSite
            : fallbackRoadSite;

        if (canBuild && site >= 0)
        {
            s.Wood -= 4;
            s.Stone--;

            if (tiles[site].Terrain == TerrainKind.Road)
                Edit(site).Terrain = TerrainKind.Plains;

            Construct(s, site, (BuildingKind)next);
            var worker = units.Find(u => u.SettlementId == s.Id && u.Alive);
            if (worker != null) Target(worker, site, UnitTask.Build);
        }

        // Road construction may have changed the selected field tile.
        // Recheck its terrain before converting it to farmland.
        if ((mask & 8) != 0 && field >= 0 && !occupied.ContainsKey(field) &&
            tiles[field].SettlementId == s.Id &&
            tiles[field].Terrain is TerrainKind.Plains or TerrainKind.Grassland)
        {
            Edit(field).Terrain = TerrainKind.Farmland;
            s.Food += 3;
        }

        s.TechProgress++;
        Advance(s);
        if (tick % 80 == 0)
        {
            s.Food = Math.Max(0, s.Food - (s.Population + 4) / 5);
            if (s.Food < 18 || s.Population >= housing || units.Count >= UnitCap) return;
            int birth = Land(s.CenterX, s.CenterY);
            if (birth < 0) return;
            s.Food -= 6;
            Spawn(UnitKind.Human, birth, s);
        }
    }

    private void Target(SandboxUnit u, int i, UnitTask task)
    {
        u.TargetX = i % Width + .5f;
        u.TargetY = i / Width + .5f;
        u.Task = task;
    }

    private void Decide(SandboxUnit u)
    {
        int x = (int)u.X, y = (int)u.Y;
        if (u.Kind == UnitKind.Human)
        {
            foreach (var building in buildings)
            {
                if (!building.Burning || building.SettlementId != u.SettlementId ||
                    Distance2(u, building.TileX, building.TileY) > 4) continue;
                int site = Index(building.TileX, building.TileY);
                Target(u, site, UnitTask.Extinguish);
                Edit(site).Fire = 0;
                building.Burning = false;
                return;
            }
        }
        if (u.Kind != UnitKind.Wolf)
        {
            foreach (int i in Disk(x, y, 2))
                if (tiles[i].Fire > 0 || tiles[i].LavaHeat > 0)
                {
                    Escape(u, i % Width + .5f, i / Width + .5f);
                    return;
                }
        }
        foreach (var other in units)
        {
            if (!other.Alive || other == u || D2(other.X - u.X, other.Y - u.Y) > 9) continue;
            if (other.Kind == UnitKind.Wolf && u.Kind != UnitKind.Wolf)
            {
                Escape(u, other.X, other.Y);
                return;
            }
            if (u.Kind == UnitKind.Wolf && other.Kind == UnitKind.Deer)
            {
                Target(u, Index((int)other.X, (int)other.Y), UnitTask.Hunt);
                if (D2(other.X - u.X, other.Y - u.Y) < 1) other.Hp -= 10;
                return;
            }
        }
        if (u.Kind != UnitKind.Human)
        {
            int a = Math.Clamp(x + Next(7) - 3, 0, Width - 1);
            int b = Math.Clamp(y + Next(7) - 3, 0, Height - 1);
            if (GetTile(a, b).IsWalkable) Target(u, Index(a, b), UnitTask.Wander);
            return;
        }
        var s = settlements[u.SettlementId - 1];
        foreach (var b in buildings)
        {
            if (!b.Burning || b.SettlementId != s.Id || Distance2(u, b.TileX, b.TileY) > 36) continue;
            int i = Index(b.TileX, b.TileY);
            Target(u, i, UnitTask.Extinguish);
            return;
        }
        var work = (UnitTask)((u.Id + tick / 20) % 3 + 2);
        int resource = Index(x, y);
        for (int attempt = 0; attempt < 12; attempt++)
        {
            int a = s.CenterX + Next(11) - 5, b = s.CenterY + Next(11) - 5;
            if (!InBounds(a, b) || GetTile(a, b).SettlementId != s.Id) continue;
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

    private void Escape(SandboxUnit u, float x, float y)
    {
        Push(u, u.X - x, u.Y - y, 3);
        u.TargetX = Math.Clamp(u.X + u.Vx, .5f, Width - .5f);
        u.TargetY = Math.Clamp(u.Y + u.Vy, .5f, Height - .5f);
        u.Task = UnitTask.Flee;
    }

    private void PeopleAndAnimals()
    {
        foreach (var u in units)
        {
            if (!u.Alive) continue;
            ref readonly var t = ref tiles[Index((int)u.X, (int)u.Y)];
            if (t.Plague != 0 && !u.Blessed) u.Infected = true;
            u.Burning = t.Fire != 0 || t.LavaHeat != 0;
            if (u.Burning) u.Hp -= 1.2f;
            if (u.Infected)
            {
                u.Hp -= .06f;
                if (tick % 10 == 0)
                    foreach (var v in units)
                        if (!v.Infected && !v.Blessed && D2(v.X - u.X, v.Y - u.Y) <= 4) v.Infected = true;
            }
            if ((tick + u.Id) % 20 == 0) Decide(u);
            float dx = u.TargetX - u.X, dy = u.TargetY - u.Y;
            float speed = 1.8f / Math.Max(.15f, MathF.Sqrt(D2(dx, dy)));
            u.Vx = .82f * u.Vx + .18f * dx * speed;
            u.Vy = .82f * u.Vy + .18f * dy * speed;
            float x = Math.Clamp(u.X + u.Vx * .05f, .5f, Width - .5f);
            float y = Math.Clamp(u.Y + u.Vy * .05f, .5f, Height - .5f);
            if (GetTile((int)x, (int)y).IsWalkable || !t.IsWalkable) { u.X = x; u.Y = y; }
            u.Age += .05f / 15;
            u.Facing = (sbyte)(u.Vx < 0 ? -1 : 1);
            u.AnimPhase = (u.AnimPhase + .05f * MathF.Sqrt(D2(u.Vx, u.Vy))) % 1;
        }
        Cleanup();
        if (tick % 20 == 0)
            foreach (var s in settlements)
                if (s.Alive) Develop(s);
    }
}
