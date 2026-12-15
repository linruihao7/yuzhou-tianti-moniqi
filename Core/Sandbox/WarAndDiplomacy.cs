namespace Cosmos.Core.Sandbox;

public sealed partial class SandboxWorld
{
    private sealed class Voyage
    {
        public Queue<int> Route { get; init; } = new();
        public List<SandboxUnit> Crew { get; } = [];
        public int Beach { get; init; }
        public ushort Enemy { get; init; }
        public int Arrived { get; set; } = -1;
        public float Cooldown { get; set; }
    }

    private readonly int[,] affinity = new int[DiplomacySize, 6];
    private readonly AscensionPath[] chosenPath = new AscensionPath[DiplomacySize];
    private readonly Dictionary<int, Queue<int>> expeditions = [];
    private readonly Dictionary<int, Voyage> voyages = [];
    private readonly Dictionary<int, long> stunnedUntil = [];
    private readonly HashSet<int> embarked = [];
    private readonly Dictionary<ushort, int[]> landFlows = [];
    private readonly int[] navalLaunches = new int[CityCap + 1];
    private int[] routeQueue = [];
    private int[] routeParent = [];

    partial void ResetCampaignExtras()
    {
        Array.Clear(affinity);
        Array.Clear(chosenPath);
        Array.Clear(navalLaunches);
        expeditions.Clear();
        voyages.Clear();
        stunnedUntil.Clear();
        embarked.Clear();
        landFlows.Clear();
        routeQueue = new int[tiles.Length];
        routeParent = new int[tiles.Length];
    }

    private int Flood(int start, bool water, ushort cityId = 0)
    {
        Array.Fill(routeParent, -1);
        if ((uint)start >= tiles.Length ||
            (water ? !tiles[start].IsWater : !tiles[start].IsWalkable)) return 0;
        int head = 0, tail = 0;
        routeQueue[tail++] = start;
        routeParent[start] = start;
        while (head < tail)
        {
            int i = routeQueue[head++];
            int x = i % Width, y = i / Width;
            foreach (var (dx, dy) in Directions)
            {
                int a = x + dx, b = y + dy;
                if (!InBounds(a, b)) continue;
                int j = Index(a, b);
                if (routeParent[j] >= 0) continue;
                ref readonly var t = ref tiles[j];
                if (water ? !t.IsWater : !t.IsWalkable) continue;
                if (cityId != 0 && (t.SettlementId != cityId || t.Fire != 0 ||
                    t.LavaHeat != 0 || t.Terrain == TerrainKind.Farmland)) continue;
                routeParent[j] = i;
                if (cityId != 0 && occupied.ContainsKey(j)) continue;
                routeQueue[tail++] = j;
            }
        }
        return tail;
    }

    private Queue<int> BuildRoute(int goal)
    {
        var path = new Stack<int>();
        while (goal >= 0 && routeParent[goal] >= 0 && routeParent[goal] != goal)
        {
            path.Push(goal);
            goal = routeParent[goal];
        }
        return new Queue<int>(path);
    }

    private int[] LandFlow(SandboxSettlement city)
    {
        if (landFlows.TryGetValue(city.Id, out var flow)) return flow;
        Flood(Land(city.CenterX, city.CenterY), false);
        flow = (int[])routeParent.Clone();
        landFlows.Add(city.Id, flow);
        return flow;
    }

    private void AccumulateAffinity(SandboxKingdom k, SandboxSettlement s)
    {
        if (k.Ascended) return;
        int id = k.Id;
        affinity[id, 1 + Next(5)]++;
        int x = Math.Clamp(s.CenterX + Next(13) - 6, 0, Width - 1);
        int y = Math.Clamp(s.CenterY + Next(13) - 6, 0, Height - 1);
        ref readonly var t = ref tiles[Index(x, y)];
        if (t.Ore == OreKind.Crystal) affinity[id, 2] += 4;
        if (t.Ore is OreKind.Iron or OreKind.Stone || t.Terrain == TerrainKind.Mountain)
            affinity[id, 1] += 3;
        if (t.IsWater || t.TreeDensity > 80) affinity[id, 5] += 2;
        if (k.TotalPopulation >= 14 || t.Plague > 0) affinity[id, 3]++;
        if (HasBuilding(s.Id, BuildingKind.Academy)) affinity[id, 4]++;
    }

    private void TryAwaken(SandboxKingdom k)
    {
        if (k.Ascended) return;
        var path = chosenPath[k.Id];
        if (path != AscensionPath.Conventional)
        {
            if (k.Era >= 2) Awaken(k, path);
            return;
        }
        if (k.Era < 3) return;
        int best = 19;
        for (int p = 1; p <= 5; p++)
            if (affinity[k.Id, p] > best)
            { best = affinity[k.Id, p]; path = (AscensionPath)p; }
        if (path != AscensionPath.Conventional) Awaken(k, path);
    }

    private void Awaken(SandboxKingdom k, AscensionPath path)
    {
        k.Path = path;
        k.Ascended = true;
        UpgradeArmy(k);
        foreach (var ship in ships)
            if (ship.KingdomId == k.Id) ship.Path = path;
        var s = CapitalOf(k);
        Emit(SandboxEventKind.AscensionAwakened, s?.CenterX ?? Width / 2,
            s?.CenterY ?? Height / 2, (int)path, $"{k.Name}飞升·{path}", k.ColorRgba);
    }

    private void Equip(SandboxUnit u, SandboxKingdom k)
    {
        float fraction = u.MaxHp > 0f ? Math.Clamp(u.Hp / u.MaxHp, 0f, 1f) : 1f;
        var path = k.Ascended ? k.Path : AscensionPath.Conventional;
        (UnitRole role, float hp, float damage, float range) = path switch
        {
            AscensionPath.Mechanical => (UnitRole.Mech, 190f, 24f, 5.5f),
            AscensionPath.Psionic => (UnitRole.Psion, 125f, 21f, 6.5f),
            AscensionPath.Genetic => (UnitRole.BioBeast, 175f, 32f, 1.8f),
            AscensionPath.Digital => (UnitRole.Drone, 110f, 14f, 5.8f),
            AscensionPath.Ecological => (UnitRole.Guardian, 160f, 19f, 4.8f),
            _ => (UnitRole.Warrior, 140f, k.Era >= 4 ? 23f : 16f, k.Era >= 4 ? 5.5f : 3.8f)
        };
        u.Role = role;
        u.MaxHp = hp;
        u.Hp = hp * fraction;
        u.AttackRange = range;
        u.AttackDamage = damage * (u.Enraged ? 1.5f : 1f);
        if (role == UnitRole.Mech) u.Infected = false;
    }

    private void UpgradeArmy(SandboxKingdom k)
    {
        foreach (var u in units)
            if (u.Alive && u.KingdomId == k.Id && IsSoldier(u)) Equip(u, k);
        foreach (var ship in ships)
            if (ship.KingdomId == k.Id) ship.Era = (byte)k.Era;
    }

    private void Recruit(SandboxSettlement s)
    {
        if (GetKingdom(s.KingdomId) is not { Alive: true } k) return;
        bool war = HasEnemies(k.Id);
        if (!war && !HasBuilding(s.Id, BuildingKind.Barracks)) return;
        int desired = Math.Min(Math.Max(0, s.Population - 2),
            (int)MathF.Ceiling(s.Population * (war ? .48f : .35f)));
        int needed = desired - s.Soldiers;
        if (needed <= 0) return;
        foreach (var u in units)
        {
            if (!u.Alive || u.SettlementId != s.Id || u.Role != UnitRole.Civilian ||
                u.Enraged || embarked.Contains(u.Id)) continue;
            Equip(u, k);
            u.Task = UnitTask.Idle;
            s.Soldiers++;
            if (--needed == 0) break;
        }
    }

    private SandboxSettlement? Rival(ushort id, float x, float y, bool atWar)
    {
        SandboxSettlement? result = null;
        float best = float.MaxValue;
        foreach (var s in settlements)
        {
            if (!s.Alive || s.KingdomId == id || GetKingdom(s.KingdomId) is not { Alive: true } ||
                AreAtWar(id, s.KingdomId) != atWar) continue;
            float d = D2(s.CenterX + .5f - x, s.CenterY + .5f - y);
            if (d < best) { best = d; result = s; }
        }
        return result;
    }

    partial void ApplyCampaignPower(GodPower power, int x, int y, int radius, ref int affected)
    {
        var k = NearestKingdom(x, y, 36);
        float rr = (float)radius * radius;
        switch (power)
        {
            case GodPower.TriggerWar:
                if (k != null && Rival(k.Id, x + .5f, y + .5f, false) is { } rival &&
                    DeclareWar(k.Id, rival.KingdomId)) affected++;
                break;

            case GodPower.EnforcePeace:
            {
                uint mask = 0;
                foreach (var s in settlements)
                    if (s.Alive && D2(s.CenterX - x, s.CenterY - y) <= rr)
                        mask |= 1u << (s.KingdomId - 1);
                foreach (var u in units)
                    if (u.Alive && u.KingdomId != 0 && Distance2(u, x, y) <= rr)
                        mask |= 1u << (u.KingdomId - 1);
                if (mask == 0 && k != null) mask = 1u << (k.Id - 1);
                for (int i = activeWars.Count - 1; i >= 0; i--)
                {
                    var w = activeWars[i];
                    uint pair = (1u << (w.KingdomA - 1)) | (1u << (w.KingdomB - 1));
                    if ((mask & pair) != 0 && MakePeace(w.KingdomA, w.KingdomB)) affected++;
                }
                break;
            }

            case GodPower.InciteRebellion:
                if (Nearest(x, y, 28) is { } city && TriggerCityRebellion(city.Id)) affected++;
                break;

            case GodPower.RageCurse:
                foreach (var u in units)
                {
                    if (!u.Alive || u.Enraged || Distance2(u, x, y) > rr) continue;
                    u.Enraged = true;
                    u.AttackDamage *= 1.5f;
                    u.AttackCooldown = 0f;
                    if (u.Role == UnitRole.Settler && !embarked.Contains(u.Id))
                    { expeditions.Remove(u.Id); u.Role = UnitRole.Civilian; }
                    affected++;
                }
                if (affected > 0) Emit(SandboxEventKind.RageTriggered, x, y, affected, "狂暴诅咒", 0xff3848ffu);
                break;

            case GodPower.SpawnArmy:
            {
                if (k is null)
                {
                    if (UnitCap - units.Count < 10 || Found(x, y, false) == 0) break;
                    k = NearestKingdom(x, y, 36);
                }
                if (k is null || CapitalOf(k) is not { } home) break;
                var near = Nearest(x, y, 36);
                if (near != null && near.KingdomId == k.Id) home = near;
                int spot = Land(x, y);
                if (spot < 0) spot = Land(home.CenterX, home.CenterY);
                if (spot < 0 || UnitCap - units.Count < 5) break;
                int count = Math.Min(5 + Next(2), UnitCap - units.Count);
                for (int n = 0; n < count; n++)
                {
                    Spawn(UnitKind.Human, spot, home);
                    Equip(units[^1], k);
                    affected++;
                }
                break;
            }

            case GodPower.SeedMechanical:
            case GodPower.SeedPsionic:
            case GodPower.SeedGenetic:
            case GodPower.SeedDigital:
            case GodPower.SeedEcological:
            {
                if (k is null || CapitalOf(k) is not { } capital) break;
                var path = (AscensionPath)((int)power - (int)GodPower.SeedMechanical + 1);
                chosenPath[k.Id] = path;
                affinity[k.Id, (int)path] = 1000;
                k.TechProgress = (int)Math.Min(int.MaxValue, (long)k.TechProgress + 60);
                bool already = k.Ascended;
                k.Path = path;
                Advance(capital);
                if (k.Era >= 2)
                {
                    if (already || !k.Ascended) Awaken(k, path);
                }
                else Emit(SandboxEventKind.InspirePulse, x, y, 60, $"飞升种子·{path}", k.ColorRgba);
                affected++;
                break;
            }
        }
    }

    partial void RebelCity(SandboxSettlement city, ref bool succeeded)
    {
        if (GetKingdom(city.KingdomId) is not { Alive: true } old ||
            kingdoms.Count >= KingdomCap) return;
        bool split = old.CityCount == 1;
        int edge = -1;
        var residents = units.Where(u => u.Alive && u.SettlementId == city.Id &&
            u.KingdomId == old.Id && !embarked.Contains(u.Id)).ToList();
        if (split)
        {
            if (residents.Count < 6 || settlements.Count >= CityCap || buildings.Count >= BuildingCap) return;
            float farthest = -1f;
            foreach (int i in Disk(city.CenterX, city.CenterY, MaximumTerritoryRadius))
            {
                if (tiles[i].SettlementId != city.Id || !tiles[i].IsWalkable ||
                    occupied.ContainsKey(i) || tiles[i].Fire != 0) continue;
                float d = D2(i % Width - city.CenterX, i / Width - city.CenterY);
                if (d > farthest) { edge = i; farthest = d; }
            }
            if (edge < 0) return;
        }

        var rebel = CreateKingdom();
        rebel.Era = old.Era;
        rebel.TechProgress = old.TechProgress;
        rebel.Path = old.Path;
        rebel.Ascended = old.Ascended;
        rebel.Trait = KingdomTrait.Aggressive;
        SandboxSettlement target;
        if (split)
        {
            int original = city.TerritoryTiles;
            Edit(edge).SettlementId = 0;
            city.TerritoryTiles--;
            target = CreateCity(rebel, edge, 0);
            var plots = Disk(city.CenterX, city.CenterY, MaximumTerritoryRadius + 1)
                .Where(i => tiles[i].SettlementId == city.Id && !occupied.ContainsKey(i))
                .OrderBy(i => D2(i % Width - target.CenterX, i / Width - target.CenterY));
            foreach (int i in plots)
            {
                if (target.TerritoryTiles >= original / 2) break;
                Edit(i).SettlementId = target.Id;
                city.TerritoryTiles--;
                target.TerritoryTiles++;
            }
        }
        else
        {
            target = city;
            rebel.CapitalCityId = city.Id;
            SyncCity(city, rebel);
        }

        target.CaptureProgress = 0f;
        target.CapturingKingdomId = 0;
        int count = split ? residents.Count / 2 : residents.Count;
        for (int i = 0; i < count; i++)
        {
            var u = residents[i];
            expeditions.Remove(u.Id);
            u.KingdomId = rebel.Id;
            u.SettlementId = target.Id;
            u.X = u.TargetX = target.CenterX + .5f;
            u.Y = u.TargetY = target.CenterY + .5f;
            u.Task = UnitTask.Idle;
            if (IsSoldier(u) || i < Math.Max(1, count / 2)) Equip(u, rebel);
            else u.Role = UnitRole.Civilian;
        }
        foreach (var u in units)
            if (u.KingdomId == old.Id && u.SettlementId == target.Id)
                u.SettlementId = CapitalOf(old)?.Id ?? 0;
        RefreshKingdomTotals();
        Emit(SandboxEventKind.RebellionStarted, target.CenterX, target.CenterY, count,
            $"{rebel.Name}独立", rebel.ColorRgba);
        DeclareWar(rebel.Id, old.Id);
        Recruit(target);
        if (CapitalOf(old) is { } loyal) Recruit(loyal);
        succeeded = true;
    }

    private void Diplomacy()
    {
        for (int i = activeWars.Count - 1; i >= 0; i--)
        {
            var w = activeWars[i];
            int age = Year - w.StartedYear;
            if ((age >= 4 && w.Casualties >= 8 && Next(3) == 0) || age >= 10)
                MakePeace(w.KingdomA, w.KingdomB);
        }
        foreach (var k in kingdoms)
        {
            if (!k.Alive || HasEnemies(k.Id) || CapitalOf(k) is not { } s) continue;
            var other = Rival(k.Id, s.CenterX + .5f, s.CenterY + .5f, false);
            if (other is null || HasActiveTruce(k.Id, other.KingdomId)) continue;
            ushort id = other.KingdomId;
            if (AreAllied(k.Id, id)) continue;
            float d = D2(other.CenterX - s.CenterX, other.CenterY - s.CenterY);
            if ((k.Trait == KingdomTrait.Aggressive && Next(3) == 0) ||
                (d <= 900f && Next(8) == 0)) DeclareWar(k.Id, id);
            else if (d <= 6400f && Next(6) == 0) SetAlliance(k.Id, id, true);
        }
    }

    private void Shoot(ushort source, ProjectileKind kind, float x, float y, float tx, float ty)
    {
        if (projectiles.Count >= ProjectileCap) return;
        uint color = kind switch
        {
            ProjectileKind.Laser => 0xff4242ffu,
            ProjectileKind.PsionicBolt => 0xb279ffffu,
            ProjectileKind.BioSpit => 0xa3ed47ffu,
            ProjectileKind.DronePulse => 0x35eaffffu,
            ProjectileKind.VineShard => 0x40df82ffu,
            ProjectileKind.Shell => 0xff9d38ffu,
            _ => 0xffe9aaffu
        };
        projectiles.Add(new SandboxProjectile
        {
            Id = ++nextId, Kind = kind, SourceKingdomId = source,
            StartX = Math.Clamp(x, .5f, Width - .5f), StartY = Math.Clamp(y, .5f, Height - .5f),
            TargetX = Math.Clamp(tx, .5f, Width - .5f), TargetY = Math.Clamp(ty, .5f, Height - .5f),
            ColorRgba = color
        });
    }

    private void Clash(float x, float y, ushort a, ushort b)
    {
        for (int i = 0; i < battleHotspots.Count; i++)
        {
            var h = battleHotspots[i];
            if (D2(h.X - x, h.Y - y) > 16f) continue;
            if ((h.KingdomA == a && h.KingdomB == b) || (h.KingdomA == b && h.KingdomB == a))
            { battleHotspots[i] = h with { Intensity = 1f }; return; }
        }
        if (battleHotspots.Count >= 128) battleHotspots.RemoveAt(0);
        battleHotspots.Add(new(x, y, 1f, a, b));
        Emit(SandboxEventKind.BattleClash, x, y, 1, "交战", 0xff7548ffu);
    }

    private void Damage(SandboxUnit victim, float damage, ushort source, SandboxUnit? attacker)
    {
        if (!victim.Alive) return;
        victim.Hp = Math.Max(0f, victim.Hp - damage);
        if (victim.Alive) return;
        if (attacker != null)
        {
            attacker.Kills++;
            attacker.Level = (byte)Math.Min(5, 1 + attacker.Kills / 2);
        }
        if (GetKingdom(source) is { } k) k.Kills++;
        RecordWarCasualty(source, victim.KingdomId);
    }

    private void Attack(SandboxUnit u, SandboxUnit v)
    {
        var kind = u.Role switch
        {
            UnitRole.Mech => ProjectileKind.Laser,
            UnitRole.Psion => ProjectileKind.PsionicBolt,
            UnitRole.BioBeast => ProjectileKind.BioSpit,
            UnitRole.Drone => ProjectileKind.DronePulse,
            UnitRole.Guardian => ProjectileKind.VineShard,
            _ => GetKingdom(u.KingdomId) is { Era: >= 4 } ? ProjectileKind.Shell : ProjectileKind.Arrow
        };
        u.AttackCooldown = u.Role switch
        {
            UnitRole.Drone => .32f,
            UnitRole.BioBeast => .65f,
            UnitRole.Psion => 1.15f,
            _ => .85f
        };
        if (IsSoldier(u)) Shoot(u.KingdomId, kind, u.X, u.Y, v.X, v.Y);
        Clash(v.X, v.Y, u.KingdomId, v.KingdomId);
        Damage(v, u.AttackDamage * (1f + .1f * (u.Level - 1)), u.KingdomId, u);
        if (u.Role != UnitRole.Psion) return;
        foreach (var other in units)
        {
            if (!other.Alive || other == u || embarked.Contains(other.Id) ||
                (!u.Enraged && !AreAtWar(u.KingdomId, other.KingdomId)) ||
                D2(other.X - v.X, other.Y - v.Y) > 4f) continue;
            stunnedUntil[other.Id] = (long)tick + 7;
            Push(other, other.X - u.X, other.Y - u.Y, 4f);
            if (other != v) Damage(other, 6f, u.KingdomId, u);
        }
    }

    private void GuardianAura(SandboxUnit u)
    {
        foreach (int i in Disk((int)u.X, (int)u.Y, 2))
        {
            ref readonly var t = ref tiles[i];
            if (t.Plague == 0 && t.Terrain != TerrainKind.Scorched) continue;
            ref var clean = ref Edit(i);
            clean.Plague = 0;
            if (clean.IsWalkable && clean.Fire == 0 && !occupied.ContainsKey(i) &&
                clean.Terrain is not (TerrainKind.Farmland or TerrainKind.Road))
            {
                clean.Terrain = TerrainKind.Grassland;
                clean.TreeDensity = Math.Max(clean.TreeDensity, (byte)100);
                clean.Moisture = 185;
            }
        }
        foreach (var v in units)
            if (v.Alive && (v.KingdomId == u.KingdomId || AreAllied(u.KingdomId, v.KingdomId)) &&
                D2(v.X - u.X, v.Y - u.Y) <= 9f)
            { v.Hp = Math.Min(v.MaxHp, v.Hp + 2f); v.Infected = false; }
    }

    private void Combatant(SandboxUnit u)
    {
        if (u.Role is UnitRole.BioBeast or UnitRole.Psion)
            u.Hp = Math.Min(u.MaxHp, u.Hp + FixedDelta * (u.Role == UnitRole.Psion ? 6f : 3.5f));
        if (u.Role == UnitRole.Guardian && (tick + (long)u.Id) % 10 == 0) GuardianAura(u);
        if (stunnedUntil.TryGetValue(u.Id, out long until))
        {
            if (until > tick) { MoveUnit(u, 0f); return; }
            stunnedUntil.Remove(u.Id);
        }

        if ((tick + (long)u.Id) % 4 == 0)
        {
            SandboxUnit? enemy = null;
            float best = u.Enraged ? 225f : 100f;
            foreach (var v in units)
            {
                if (!v.Alive || v == u) continue;
                float d = D2(v.X - u.X, v.Y - u.Y);
                if (d > best || embarked.Contains(v.Id)) continue;
                if (!u.Enraged && (v.KingdomId == 0 || warSlots[u.KingdomId, v.KingdomId] == 0)) continue;
                best = d;
                enemy = v;
            }

            u.TargetUnitId = enemy?.Id ?? 0;
            if (enemy != null && best <= u.AttackRange * u.AttackRange)
            {
                u.Task = UnitTask.Fight;
                u.TargetX = u.X;
                u.TargetY = u.Y;
                if (u.AttackCooldown <= 0f) Attack(u, enemy);
            }
            else if (enemy != null)
            {
                u.Task = UnitTask.March;
                u.TargetX = enemy.X;
                u.TargetY = enemy.Y;
            }
            else if (Rival(u.KingdomId, u.X, u.Y, true) is { } goal)
            {
                int i = Index((int)u.X, (int)u.Y);
                int next = LandFlow(goal)[i];
                if (next >= 0 && tiles[next].IsWalkable) Target(u, next, UnitTask.March);
                else if (GetCity(u.SettlementId) is { Alive: true } home)
                    Target(u, Index(home.CenterX, home.CenterY), UnitTask.Idle);
            }
            else if (GetCity(u.SettlementId) is { Alive: true } home)
            {
                if (Distance2(u, home.CenterX, home.CenterY) > 25f)
                    Target(u, Index(home.CenterX, home.CenterY), UnitTask.March);
                else { u.Task = UnitTask.Idle; u.TargetX = u.X; u.TargetY = u.Y; }
            }
        }
        MoveUnit(u, u.Role == UnitRole.Drone ? 3.2f : u.Role == UnitRole.BioBeast ? 2.7f : 2.15f);
    }

    private void Siege()
    {
        Span<int> strength = stackalloc int[DiplomacySize];
        foreach (var s in settlements)
        {
            if (!s.Alive) continue;
            strength.Clear();
            foreach (var u in units)
                if (u.Alive && IsSoldier(u) && !embarked.Contains(u.Id) &&
                    Distance2(u, s.CenterX, s.CenterY) <= 36f) strength[u.KingdomId]++;
            int defenders = strength[s.KingdomId], best = defenders;
            ushort winner = 0;
            foreach (var k in kingdoms)
                if (strength[k.Id] > best && AreAtWar(k.Id, s.KingdomId))
                { best = strength[k.Id]; winner = k.Id; }
            if (winner == 0)
            {
                s.CaptureProgress = Math.Max(0f, s.CaptureProgress - .05f);
                if (s.CaptureProgress == 0f) s.CapturingKingdomId = 0;
                continue;
            }
            if (s.CapturingKingdomId != winner) s.CaptureProgress = 0f;
            s.CapturingKingdomId = winner;
            s.CaptureProgress = Math.Min(1f, s.CaptureProgress + .035f * Math.Min(4, best - defenders));
            if (s.CaptureProgress < 1f) continue;
            var old = kingdoms[s.KingdomId - 1];
            var conqueror = kingdoms[winner - 1];
            SyncCity(s, conqueror);
            s.CaptureProgress = 0f;
            s.CapturingKingdomId = 0;
            foreach (var u in units)
            {
                if (!u.Alive || u.SettlementId != s.Id || u.KingdomId != old.Id) continue;
                if (IsSoldier(u) || embarked.Contains(u.Id)) u.SettlementId = CapitalOf(old)?.Id ?? 0;
                else
                {
                    u.KingdomId = winner;
                    u.Role = UnitRole.Civilian;
                    expeditions.Remove(u.Id);
                    u.TargetUnitId = 0;
                    Target(u, Index(s.CenterX, s.CenterY), UnitTask.Idle);
                }
            }
            foreach (var u in units)
                if (u.Alive && u.KingdomId == winner && IsSoldier(u) &&
                    !embarked.Contains(u.Id) && Distance2(u, s.CenterX, s.CenterY) <= 36f)
                { u.SettlementId = s.Id; break; }
            if (CapitalOf(old) is null) conqueror.WarsWon++;
            Emit(SandboxEventKind.CityCaptured, s.CenterX, s.CenterY, best,
                $"{conqueror.Name}占领{s.Name}", conqueror.ColorRgba);
            RefreshKingdomTotals();
        }
    }

    private bool LaunchVoyage(SandboxSettlement home, SandboxSettlement? enemy, SandboxUnit? settler)
    {
        if (ships.Count >= ShipCap || GetKingdom(home.KingdomId) is not { Alive: true } k) return false;
        foreach (var ship in ships)
            if (ship.Alive && ship.HomeCityId == home.Id) return false;
        int start = -1;
        foreach (var b in buildings)
            if (b.Alive && b.SettlementId == home.Id && b.Kind == BuildingKind.Harbor)
            { start = AdjacentWater(Index(b.TileX, b.TileY)); if (start >= 0) break; }
        if (start < 0) return false;

        int[] origin = LandFlow(home);
        int[]? destination = enemy != null ? LandFlow(enemy) : null;
        if (enemy != null && origin[Index(enemy.CenterX, enemy.CenterY)] >= 0) return false;
        int count = Flood(start, true);
        int beach = -1, goal = -1;
        float best = float.MaxValue;
        for (int n = 0; n < count; n++)
        {
            int i = routeQueue[n], x = i % Width, y = i / Width;
            foreach (var (dx, dy) in Directions)
            {
                int a = x + dx, b = y + dy;
                if (!InBounds(a, b)) continue;
                int j = Index(a, b);
                if (!tiles[j].IsWalkable || origin[j] >= 0 || tiles[j].Fire != 0) continue;
                if (destination != null && destination[j] < 0) continue;
                if (enemy is null && !ColonySite(j)) continue;
                float score = enemy is null ? n : D2(a - enemy.CenterX, b - enemy.CenterY);
                if (score < best) { best = score; beach = j; goal = i; }
            }
            if (enemy is null && beach >= 0) break;
        }
        if (beach < 0) return false;

        var voyage = new Voyage { Route = BuildRoute(goal), Beach = beach, Enemy = enemy?.KingdomId ?? 0 };
        if (settler != null) voyage.Crew.Add(settler);
        else
        {
            foreach (var u in units)
            {
                if (!u.Alive || !IsSoldier(u) || u.KingdomId != k.Id ||
                    u.SettlementId != home.Id || embarked.Contains(u.Id) ||
                    origin[Index((int)u.X, (int)u.Y)] < 0) continue;
                voyage.Crew.Add(u);
                if (voyage.Crew.Count == 4) break;
            }
        }
        if (voyage.Crew.Count == 0) return false;
        bool warship = enemy != null && (navalLaunches[home.Id] + home.Id) % 2 == 0;
        int cost = warship ? (k.Ascended ? 6 : 3) : 2;
        if (home.Wood < cost) return false;
        home.Wood -= cost;
        navalLaunches[home.Id]++;
        var vessel = new SandboxShip
        {
            Id = ++nextId, KingdomId = k.Id, HomeCityId = home.Id,
            Kind = warship ? ShipKind.Warship : ShipKind.Transport,
            X = start % Width + .5f, Y = start / Width + .5f,
            TargetX = goal % Width + .5f, TargetY = goal / Width + .5f,
            MaxHp = warship ? 260f : 170f, Hp = warship ? 260f : 170f,
            Passengers = voyage.Crew.Count, CarryingSettlers = settler != null,
            Era = (byte)k.Era, Path = k.Ascended ? k.Path : AscensionPath.Conventional
        };
        foreach (var u in voyage.Crew)
        {
            if (u == settler) u.Role = UnitRole.Settler;
            embarked.Add(u.Id);
            u.Task = UnitTask.BoardShip;
            u.X = u.TargetX = vessel.X;
            u.Y = u.TargetY = vessel.Y;
            u.Vx = u.Vy = 0f;
        }
        ships.Add(vessel);
        voyages.Add(vessel.Id, voyage);
        Emit(SandboxEventKind.ShipLaunched, vessel.X, vessel.Y, vessel.Passengers,
            warship ? "战舰出航" : "运输船出航", k.ColorRgba);
        return true;
    }

    private void NavalFire(SandboxShip ship, Voyage voyage)
    {
        if (ship.Kind != ShipKind.Warship || (voyage.Cooldown -= FixedDelta) > 0f) return;
        var kind = ship.Path == AscensionPath.Mechanical || ship.Era >= 6
            ? ProjectileKind.Laser : ProjectileKind.Shell;
        foreach (var other in ships)
        {
            if (!other.Alive || !AreAtWar(ship.KingdomId, other.KingdomId) ||
                D2(ship.X - other.X, ship.Y - other.Y) > 64f) continue;
            Shoot(ship.KingdomId, kind, ship.X, ship.Y, other.X, other.Y);
            other.Hp = Math.Max(0f, other.Hp - 26f);
            Clash(other.X, other.Y, ship.KingdomId, other.KingdomId);
            voyage.Cooldown = 1.2f;
            return;
        }
        foreach (var u in units)
        {
            if (!u.Alive || embarked.Contains(u.Id) || !AreAtWar(ship.KingdomId, u.KingdomId) ||
                D2(ship.X - u.X, ship.Y - u.Y) > 64f) continue;
            Shoot(ship.KingdomId, kind, ship.X, ship.Y, u.X, u.Y);
            Damage(u, 22f, ship.KingdomId, null);
            Clash(u.X, u.Y, ship.KingdomId, u.KingdomId);
            voyage.Cooldown = 1.2f;
            return;
        }
    }

    private void Sail(SandboxShip ship, Voyage voyage)
    {
        NavalFire(ship, voyage);
        if (voyage.Arrived >= 0)
        {
            if (tick - voyage.Arrived >= 160) ship.Hp = 0f;
            return;
        }
        if (voyage.Route.TryPeek(out int i))
        {
            if (!tiles[i].IsWater) { ship.Hp = 0f; return; }
            float dx = i % Width + .5f - ship.X, dy = i / Width + .5f - ship.Y;
            float d = MathF.Sqrt(D2(dx, dy));
            float step = (4f + ship.Era * .35f) * FixedDelta;
            if (d <= step)
            {
                ship.X = i % Width + .5f;
                ship.Y = i / Width + .5f;
                voyage.Route.Dequeue();
            }
            else { ship.X += dx * step / d; ship.Y += dy * step / d; }
            foreach (var u in voyage.Crew)
            {
                u.X = u.TargetX = ship.X;
                u.Y = u.TargetY = ship.Y;
            }
            return;
        }

        int beach = voyage.Beach;
        if (!tiles[beach].IsWalkable) beach = Land(beach % Width, beach / Width);
        if (beach < 0) { ship.Hp = 0f; return; }
        foreach (var u in voyage.Crew)
        {
            embarked.Remove(u.Id);
            if (!u.Alive) continue;
            u.X = u.TargetX = beach % Width + .5f;
            u.Y = u.TargetY = beach / Width + .5f;
            u.Task = UnitTask.Idle;
            if (u.Role == UnitRole.Settler) FinishColony(u, beach);
        }
        voyage.Crew.Clear();
        voyage.Arrived = tick;
        ship.Passengers = 0;
        ship.CarryingSettlers = false;
    }

    private void RemoveLostShips()
    {
        for (int i = ships.Count - 1; i >= 0; i--)
        {
            var ship = ships[i];
            if (ship.Alive && tiles[Index((int)ship.X, (int)ship.Y)].IsWater)
            {
                if (voyages.TryGetValue(ship.Id, out var sailing))
                {
                    sailing.Crew.RemoveAll(static u => !u.Alive);
                    ship.Passengers = sailing.Crew.Count;
                }
                continue;
            }
            if (voyages.Remove(ship.Id, out var lost))
                foreach (var u in lost.Crew)
                {
                    embarked.Remove(u.Id);
                    u.Hp = 0f;
                }
            ships.RemoveAt(i);
        }
    }

    private void MoveSettler(SandboxUnit u)
    {
        if (!expeditions.TryGetValue(u.Id, out var route))
        { u.Role = UnitRole.Civilian; u.Task = UnitTask.Idle; return; }
        if (!route.TryPeek(out int i))
        { FinishColony(u, Index((int)u.X, (int)u.Y)); return; }
        if (!tiles[i].IsWalkable)
        { expeditions.Remove(u.Id); u.Role = UnitRole.Civilian; u.Task = UnitTask.Idle; return; }
        Target(u, i, UnitTask.Settle);
        MoveUnit(u, 2.2f);
        if (Distance2(u, i % Width, i / Width) <= .09f) route.Dequeue();
    }

    partial void StepCampaign()
    {
        for (int i = projectiles.Count - 1; i >= 0; i--)
        {
            var p = projectiles[i];
            p.Progress = Math.Min(1f, p.Progress + .125f);
            if (p.Progress >= 1f) projectiles.RemoveAt(i);
        }
        for (int i = battleHotspots.Count - 1; i >= 0; i--)
        {
            var h = battleHotspots[i];
            float intensity = h.Intensity - FixedDelta * .5f;
            if (intensity <= .00001f) battleHotspots.RemoveAt(i);
            else battleHotspots[i] = h with { Intensity = intensity };
        }

        if (tick % 160 == 0) landFlows.Clear();
        if (tick % 400 == 0) Diplomacy();
        if (tick % 20 == 0)
        {
            foreach (var s in settlements)
                if (s.Alive) Recruit(s);
            RefreshKingdomTotals();
        }
        if (tick % 80 == 0)
        {
            foreach (var s in settlements)
            {
                if (!s.Alive || s.Soldiers == 0 || !HasEnemies(s.KingdomId) ||
                    !HasBuilding(s.Id, BuildingKind.Harbor)) continue;
                var target = Rival(s.KingdomId, s.CenterX + .5f, s.CenterY + .5f, true);
                if (target != null) LaunchVoyage(s, target, null);
            }
        }
        if (tick % 400 == 0)
            foreach (var k in kingdoms)
                if (k.Alive) DispatchSettler(k);

        foreach (var ship in ships)
            if (ship.Alive && voyages.TryGetValue(ship.Id, out var voyage)) Sail(ship, voyage);

        foreach (var u in units)
        {
            if (!u.Alive || embarked.Contains(u.Id)) continue;
            if (u.Enraged || IsSoldier(u)) Combatant(u);
            else if (u.Role == UnitRole.Settler) MoveSettler(u);
        }

        if (tick % 4 == 0 && activeWars.Count != 0) Siege();
        Cleanup();
    }
}
