using System;
using System.Collections.Generic;
using Cosmos.Core.Sandbox;
using Godot;

namespace Cosmos.Client.Sandbox;

/// <summary>
/// Phase 2 World View: renders 8-Era x 6-Ascension-Path pixel buildings, special combat units
/// (Warriors, Mechs, Psions, BioBeasts, Drones, Guardians), naval ships with wakes, live ranged
/// projectiles (arrows, shells, red lasers, violet psionic bolts, bio-plasma), battle hotspots,
/// volcanoes, meteors, clouds, particles, and the tactile brush cursor.
/// </summary>
public sealed partial class SandboxWorldView : Node2D
{
    private const float S = SandboxTerrain.Sub; // 4 world px per tile

    public readonly record struct FloatPopView(Vector2 WorldPos, string Text, Color Col, float Alpha);

    private struct Particle
    {
        public Vector2 Pos, Vel;
        public Color Col;
        public float Size, Life, MaxLife, Gravity;
    }

    private struct LightningBolt
    {
        public Vector2[] Points;
        public float Life, MaxLife;
        public Color Col;
    }

    private struct ShockRing
    {
        public Vector2 Pos;
        public float MaxRadius, Life, MaxLife;
        public Color Col;
    }

    private struct FloatPop
    {
        public Vector2 Pos;
        public string Text;
        public Color Col;
        public float Life, MaxLife;
    }

    private struct NatureProp
    {
        public Vector2 Pos;
        public SandboxSpriteBank.NatureSpriteKind Kind;
        public float Scale;
        public bool FlipH;
    }

    private readonly List<Particle> _particles = new(512);
    private readonly List<LightningBolt> _bolts = new(16);
    private readonly List<ShockRing> _rings = new(24);
    private readonly List<FloatPop> _pops = new(24);
    private readonly List<FloatPopView> _popViews = new(24);
    private readonly List<NatureProp> _natureProps = new(512);
    private readonly List<SandboxBuilding> _sortedBuildings = new(256);
    private readonly List<SandboxUnit> _sortedUnits = new(512);
    private readonly HashSet<int> _occupiedPropTiles = new(512);
    private readonly Dictionary<ushort, SandboxKingdom> _kingdomMap = new();
    private readonly Dictionary<ushort, SandboxSettlement> _cityMap = new();
    private SandboxWorld? _world;
    private float _clock;
    private float _propRefreshTimer = 99f;

    public override void _Ready()
    {
        // Keep all 74 WorldBox-grade pixel art sprites razor-crisp with nearest-neighbor filtering!
        TextureFilter = TextureFilterEnum.Nearest;
        SandboxSpriteBank.Instance.EnsureLoaded();
    }

    public IReadOnlyList<FloatPopView> ActivePops => _popViews;
    public Font? LabelFont { get; set; }
    public Vector2 HoverTile { get; set; } = new(-999, -999);
    public int BrushRadius { get; set; } = 4;
    public bool ShowBrushCursor { get; set; }
    public bool IsInspectMode { get; set; }
    public Color BrushCursorColor { get; set; } = new("ffe27a");
    public ushort SelectedSettlementId { get; set; }
    public ushort SelectedKingdomId { get; set; }
    public int SelectedUnitId { get; set; }
    public float ShakeIntensity { get; private set; }
    public Action<string, Color>? OnGlobalAnnouncement { get; set; }

    public void Bind(SandboxWorld world)
    {
        _world = world;
        _propRefreshTimer = 99f;
    }

    public void AddShake(float amount) => ShakeIntensity = Math.Min(18f, ShakeIntensity + amount);

    public void ConsumeEvents(List<SandboxEvent> events, SandboxAudio audio)
    {
        foreach (var ev in events)
        {
            var wp = new Vector2((ev.X + 0.5f) * S, (ev.Y + 0.5f) * S);
            var col = FromRgba(ev.ColorRgba);
            switch (ev.Kind)
            {
                case SandboxEventKind.LightningStrike:
                    SpawnLightning(wp);
                    SpawnBurst(wp, 18, new Color("fff79a"), new Color("7ceeff"), 28f, 0.45f);
                    AddShake(7.5f);
                    audio.Play(SandboxSfx.Lightning, 0.12f, 0.08);
                    break;

                case SandboxEventKind.MeteorLaunch:
                    audio.Play(SandboxSfx.MeteorLaunch, 0.1f, 0.12);
                    break;

                case SandboxEventKind.MeteorImpact:
                    _rings.Add(new ShockRing { Pos = wp, MaxRadius = Math.Max(22f, ev.Magnitude * S * 2.1f), Life = 0.65f, MaxLife = 0.65f, Col = new Color("ff9338") });
                    _rings.Add(new ShockRing { Pos = wp, MaxRadius = Math.Max(14f, ev.Magnitude * S * 1.3f), Life = 0.45f, MaxLife = 0.45f, Col = new Color("fff396") });
                    SpawnBurst(wp, 42, new Color("ff6524"), new Color("ffe46b"), 52f, 0.9f, 18f);
                    SpawnBurst(wp, 22, new Color("4d3d3a"), new Color("8c7d78"), 28f, 1.2f, -10f);
                    AddShake(14f);
                    audio.Play(SandboxSfx.MeteorBoom, 0.08f, 0.1);
                    break;

                case SandboxEventKind.VolcanoCreated:
                    SpawnBurst(wp, 20, new Color("ff7c29"), new Color("594c48"), 26f, 0.7f);
                    AddShake(5f);
                    audio.Play(SandboxSfx.Volcano, 0.1f, 0.15);
                    break;

                case SandboxEventKind.VolcanoErupt:
                    SpawnBurst(wp + new Vector2(0, -4), 14, new Color("ff5c1f"), new Color("ffcf4d"), 32f, 0.75f, 26f);
                    AddShake(2.5f);
                    audio.Play(SandboxSfx.Volcano, 0.14f, 0.35);
                    break;

                case SandboxEventKind.LavaObsidian:
                    SpawnBurst(wp, 6, new Color("e8f4ff"), new Color("b0c8db"), 12f, 0.65f, -14f);
                    audio.Play(SandboxSfx.LavaSizzle, 0.12f, 0.16);
                    break;

                case SandboxEventKind.TribeFounded:
                case SandboxEventKind.CityFounded:
                    _rings.Add(new ShockRing { Pos = wp, MaxRadius = 26f, Life = 0.8f, MaxLife = 0.8f, Col = col });
                    SpawnBurst(wp, 16, col, new Color("ffe885"), 22f, 0.8f, -12f);
                    if (!string.IsNullOrEmpty(ev.Label)) AddPop(wp + new Vector2(0, -10), ev.Label, new Color("fff1b0"), 2.4f);
                    audio.Play(SandboxSfx.TribeFounded, 0.04f, 0.2);
                    break;

                case SandboxEventKind.EraUp:
                    _rings.Add(new ShockRing { Pos = wp, MaxRadius = 38f, Life = 1.0f, MaxLife = 1.0f, Col = new Color("66ecff") });
                    SpawnBurst(wp, 24, new Color("66ecff"), new Color("ffe570"), 30f, 1.0f, -16f);
                    if (!string.IsNullOrEmpty(ev.Label)) AddPop(wp + new Vector2(0, -14), ev.Label, new Color("8bf4ff"), 2.8f);
                    audio.Play(SandboxSfx.Spark, 0.05f, 0.25);
                    break;

                case SandboxEventKind.AscensionAwakened:
                    _rings.Add(new ShockRing { Pos = wp, MaxRadius = 56f, Life = 1.25f, MaxLife = 1.25f, Col = col });
                    _rings.Add(new ShockRing { Pos = wp, MaxRadius = 34f, Life = 0.9f, MaxLife = 0.9f, Col = new Color("ffffff") });
                    SpawnBurst(wp, 34, col, new Color("ffffff"), 38f, 1.15f, -18f);
                    AddShake(4.5f);
                    if (!string.IsNullOrEmpty(ev.Label))
                    {
                        string lbl = LocalizeLabel(ev.Label);
                        AddPop(wp + new Vector2(0, -16), lbl, col.Lightened(0.25f), 3.2f);
                        OnGlobalAnnouncement?.Invoke("✦ " + lbl, col);
                    }
                    audio.Play(SandboxSfx.AscensionFanfare, 0.03f, 0.3);
                    break;

                case SandboxEventKind.WarDeclared:
                    _rings.Add(new ShockRing { Pos = wp, MaxRadius = 46f, Life = 0.9f, MaxLife = 0.9f, Col = new Color("ff473d") });
                    SpawnBurst(wp, 22, new Color("ff473d"), new Color("ffbe45"), 32f, 0.85f);
                    AddShake(5f);
                    if (!string.IsNullOrEmpty(ev.Label))
                    {
                        AddPop(wp + new Vector2(0, -14), "⚔ " + ev.Label, new Color("ff786b"), 3.0f);
                        OnGlobalAnnouncement?.Invoke("⚔ 爆发战争：" + ev.Label, new Color("ff695e"));
                    }
                    audio.Play(SandboxSfx.WarHorn, 0.05f, 0.3);
                    break;

                case SandboxEventKind.PeaceSigned:
                    _rings.Add(new ShockRing { Pos = wp, MaxRadius = 42f, Life = 0.95f, MaxLife = 0.95f, Col = new Color("88f5a8") });
                    SpawnBurst(wp, 18, new Color("ffffff"), new Color("7cf59b"), 24f, 0.9f, -14f);
                    if (!string.IsNullOrEmpty(ev.Label))
                    {
                        AddPop(wp + new Vector2(0, -12), ev.Label, new Color("a8ffbe"), 2.6f);
                        OnGlobalAnnouncement?.Invoke("🕊 缔结和平：" + ev.Label, new Color("88f5a8"));
                    }
                    audio.Play(SandboxSfx.PeaceChime, 0.04f, 0.3);
                    break;

                case SandboxEventKind.RebellionStarted:
                    _rings.Add(new ShockRing { Pos = wp, MaxRadius = 48f, Life = 1.0f, MaxLife = 1.0f, Col = new Color("ff6e2b") });
                    SpawnBurst(wp, 28, new Color("ff3b3b"), new Color("ffe159"), 34f, 0.95f);
                    AddShake(6.5f);
                    if (!string.IsNullOrEmpty(ev.Label))
                    {
                        AddPop(wp + new Vector2(0, -14), "🔥 " + ev.Label, new Color("ffad5c"), 3.2f);
                        OnGlobalAnnouncement?.Invoke("🔥 独立叛乱：" + ev.Label, new Color("ff8c42"));
                    }
                    audio.Play(SandboxSfx.RebellionDrum, 0.06f, 0.25);
                    break;

                case SandboxEventKind.CityCaptured:
                    _rings.Add(new ShockRing { Pos = wp, MaxRadius = 38f, Life = 0.95f, MaxLife = 0.95f, Col = col });
                    SpawnBurst(wp, 24, col, new Color("ffe470"), 30f, 0.9f);
                    AddShake(4f);
                    if (!string.IsNullOrEmpty(ev.Label))
                    {
                        AddPop(wp + new Vector2(0, -14), ev.Label, new Color("ffe67d"), 2.8f);
                        OnGlobalAnnouncement?.Invoke("🏴 城池易主：" + ev.Label, col);
                    }
                    audio.Play(SandboxSfx.WarHorn, 0.08f, 0.35);
                    break;

                case SandboxEventKind.KingdomFallen:
                    SpawnBurst(wp, 26, new Color("6e5d59"), new Color("ff6e38"), 28f, 1.1f);
                    if (!string.IsNullOrEmpty(ev.Label))
                        OnGlobalAnnouncement?.Invoke("💀 王国覆灭：" + ev.Label, new Color("d99e82"));
                    break;

                case SandboxEventKind.ShipLaunched:
                    SpawnBurst(wp, 10, new Color("e0f6ff"), new Color("66c8ff"), 14f, 0.55f);
                    audio.Play(SandboxSfx.ShipBell, 0.08f, 0.3);
                    break;

                case SandboxEventKind.BattleClash:
                    SpawnBurst(wp, 8, new Color("fff299"), new Color("ff6238"), 22f, 0.35f);
                    audio.Play(SandboxSfx.BattleClash, 0.16f, 0.14);
                    break;

                case SandboxEventKind.RageTriggered:
                    _rings.Add(new ShockRing { Pos = wp, MaxRadius = Math.Max(22f, ev.Magnitude * S * 1.4f), Life = 0.55f, MaxLife = 0.55f, Col = new Color("ff2e2e") });
                    SpawnBurst(wp, 16, new Color("ff2b2b"), new Color("ff9e38"), 26f, 0.65f);
                    audio.Play(SandboxSfx.RebellionDrum, 0.12f, 0.2);
                    break;

                case SandboxEventKind.UnitBlessed:
                    SpawnBurst(wp, 12, new Color("ffe46b"), new Color("ffffff"), 18f, 0.7f, -18f);
                    audio.Play(SandboxSfx.Bless, 0.06f, 0.18);
                    break;

                case SandboxEventKind.InspirePulse:
                    _rings.Add(new ShockRing { Pos = wp, MaxRadius = 30f, Life = 0.7f, MaxLife = 0.7f, Col = new Color("66e8ff") });
                    SpawnBurst(wp, 18, new Color("66e8ff"), new Color("c996ff"), 26f, 0.8f, -18f);
                    if (!string.IsNullOrEmpty(ev.Label)) AddPop(wp + new Vector2(0, -10), LocalizeLabel(ev.Label), new Color("96f2ff"), 2.0f);
                    audio.Play(SandboxSfx.Spark, 0.08f, 0.15);
                    break;

                case SandboxEventKind.PlagueOutbreak:
                    SpawnBurst(wp, 12, new Color("b15cff"), new Color("7dff69"), 16f, 0.8f, -8f);
                    audio.Play(SandboxSfx.Plague, 0.1f, 0.2);
                    break;

                case SandboxEventKind.QuakeWave:
                    _rings.Add(new ShockRing { Pos = wp, MaxRadius = Math.Max(26f, ev.Magnitude * S * 1.8f), Life = 0.55f, MaxLife = 0.55f, Col = new Color("70ecff") });
                    AddShake(8f);
                    audio.Play(SandboxSfx.Quake, 0.08f, 0.12);
                    break;

                case SandboxEventKind.BuildingCompleted:
                    SpawnBurst(wp, 7, new Color("e8c488"), new Color("fff2c2"), 12f, 0.45f, -8f);
                    break;

                case SandboxEventKind.BuildingDestroyed:
                    SpawnBurst(wp, 12, new Color("6e5242"), new Color("ff7e38"), 18f, 0.65f, 12f);
                    break;
            }
        }
    }

    public void TickVisuals(float dt)
    {
        _clock += dt;
        _propRefreshTimer += dt;
        ShakeIntensity = Math.Max(0f, ShakeIntensity - dt * 28f);

        for (int i = _particles.Count - 1; i >= 0; i--)
        {
            var p = _particles[i];
            p.Life -= dt;
            if (p.Life <= 0f) { _particles.RemoveAt(i); continue; }
            p.Vel.Y += p.Gravity * dt;
            p.Pos += p.Vel * dt;
            _particles[i] = p;
        }

        for (int i = _bolts.Count - 1; i >= 0; i--)
        {
            var b = _bolts[i];
            b.Life -= dt;
            if (b.Life <= 0f) _bolts.RemoveAt(i);
            else _bolts[i] = b;
        }

        for (int i = _rings.Count - 1; i >= 0; i--)
        {
            var r = _rings[i];
            r.Life -= dt;
            if (r.Life <= 0f) _rings.RemoveAt(i);
            else _rings[i] = r;
        }

        _popViews.Clear();
        for (int i = _pops.Count - 1; i >= 0; i--)
        {
            var p = _pops[i];
            p.Life -= dt;
            if (p.Life <= 0f) { _pops.RemoveAt(i); continue; }
            p.Pos.Y -= dt * 7f;
            _pops[i] = p;
            float a = Math.Clamp(p.Life / Math.Min(0.6f, p.MaxLife), 0f, 1f);
            _popViews.Add(new FloatPopView(p.Pos, p.Text, p.Col, a));
        }

        QueueRedraw();
    }

    private void SpawnLightning(Vector2 target)
    {
        var pts = new Vector2[9];
        var top = target + new Vector2((float)(GD.Randf() * 24 - 12), -95f);
        for (int i = 0; i < pts.Length; i++)
        {
            float t = i / (float)(pts.Length - 1);
            var p = top.Lerp(target, t);
            if (i > 0 && i < pts.Length - 1) p.X += (float)(GD.Randf() * 14 - 7);
            pts[i] = p;
        }
        _bolts.Add(new LightningBolt { Points = pts, Life = 0.24f, MaxLife = 0.24f, Col = new Color("fffbe0") });
    }

    private void SpawnBurst(Vector2 at, int count, Color a, Color b, float speed, float life, float gravity = 0f)
    {
        if (_particles.Count > 450) count = Math.Min(count, 6);
        for (int i = 0; i < count; i++)
        {
            float ang = (float)(GD.Randf() * Math.Tau);
            float spd = speed * (0.25f + (float)GD.Randf() * 0.85f);
            float t = (float)GD.Randf();
            _particles.Add(new Particle
            {
                Pos = at + new Vector2((float)(GD.Randf() * 4 - 2), (float)(GD.Randf() * 4 - 2)),
                Vel = new Vector2(MathF.Cos(ang) * spd, MathF.Sin(ang) * spd),
                Col = a.Lerp(b, t),
                Size = 1.4f + (float)GD.Randf() * 2.2f,
                Life = life * (0.55f + (float)GD.Randf() * 0.5f),
                MaxLife = life,
                Gravity = gravity
            });
        }
    }

    private static string LocalizeLabel(string label) => label
        .Replace("Mechanical", "机械飞升")
        .Replace("Psionic", "灵能飞升")
        .Replace("Genetic", "基因飞升")
        .Replace("Digital", "数字飞升")
        .Replace("Ecological", "生态共生");

    private void AddPop(Vector2 at, string text, Color col, float life)
    {
        // Deduplicate & vertically stagger nearby popups so rapid events never overlap into unreadable text
        for (int i = _pops.Count - 1; i >= 0; i--)
        {
            if (_pops[i].Pos.DistanceTo(at) < 20f)
            {
                if (_pops[i].Text == text)
                {
                    var p = _pops[i];
                    p.Life = life;
                    _pops[i] = p;
                    return;
                }
                at.Y = Math.Min(at.Y, _pops[i].Pos.Y - 12f);
            }
        }
        if (_pops.Count > 14) _pops.RemoveAt(0);
        _pops.Add(new FloatPop { Pos = at, Text = text, Col = col, Life = life, MaxLife = life });
    }

    public override void _Draw()
    {
        if (_world == null) return;

        _kingdomMap.Clear();
        foreach (var k in _world.Kingdoms)
            if (k.Alive) _kingdomMap[k.Id] = k;

        _cityMap.Clear();
        foreach (var c in _world.Settlements)
            if (c.Alive) _cityMap[c.Id] = c;

        DrawMapFrame();
        if (_propRefreshTimer >= 0.45f)
        {
            _propRefreshTimer = 0f;
            RebuildNatureProps();
        }
        DrawNatureProps();
        DrawVolcanoes();
        DrawShips();
        DrawBuildings();
        DrawSiegeRings();
        DrawUnits();
        DrawProjectiles();
        DrawBattleHotspots();
        DrawMeteors();
        DrawClouds();
        DrawVfx();
        DrawBrushCursor();
    }

    private void DrawPixelSprite(Texture2D tex, Vector2 anchorBottomCenter, float worldW, float worldH, bool flipH = false, Color? modulate = null)
    {
        var col = modulate ?? Colors.White;
        float x = flipH ? anchorBottomCenter.X + worldW * 0.5f : anchorBottomCenter.X - worldW * 0.5f;
        float w = flipH ? -worldW : worldW;
        DrawTextureRect(tex, new Rect2(x, anchorBottomCenter.Y - worldH, w, worldH), false, col);
    }

    private void RebuildNatureProps()
    {
        _natureProps.Clear();
        if (_world == null) return;

        // Avoid placing nature props on top of buildings or volcanoes
        _occupiedPropTiles.Clear();
        foreach (var b in _world.Buildings)
        {
            if (!b.Alive) continue;
            for (int dy = -2; dy <= 2; dy++)
            for (int dx = -2; dx <= 2; dx++)
                _occupiedPropTiles.Add(((b.TileY + dy) << 10) | (b.TileX + dx));
        }
        foreach (var v in _world.Volcanoes)
        {
            if (!v.Active) continue;
            for (int dy = -2; dy <= 2; dy++)
            for (int dx = -2; dx <= 2; dx++)
                _occupiedPropTiles.Add(((v.TileY + dy) << 10) | (v.TileX + dx));
        }

        int w = _world.Width, h = _world.Height;
        for (int ty = 2; ty < h - 2; ty += 2)
        {
            for (int tx = 2; tx < w - 2; tx += 2)
            {
                // Deterministic jitter within the 2x2 cell for natural organic clustering
                uint hash = (uint)(tx * 73856093 ^ ty * 19349663 ^ 0x5bd1e995);
                hash ^= hash >> 13;
                hash *= 0x5bd1e995u;
                int x = tx + (int)(hash & 1u);
                int y = ty + (int)((hash >> 1) & 1u);
                if (_occupiedPropTiles.Contains((y << 10) | x)) continue;

                ref readonly var tile = ref _world.GetTile(x, y);
                if (tile.IsWater || tile.Fire > 0 || tile.LavaHeat > 20 || tile.Terrain == TerrainKind.Lava || tile.Terrain == TerrainKind.Road)
                    continue;

                var pos = new Vector2((x + 0.5f) * S, (y + 0.85f) * S);
                bool flip = ((hash >> 2) & 1u) != 0;

                // 1) Sparkling ore outcrops
                if (tile.Ore != OreKind.None && ((hash >> 4) & 3u) == 0)
                {
                    var oreKind = tile.Ore switch
                    {
                        OreKind.Iron => SandboxSpriteBank.NatureSpriteKind.OreIron,
                        OreKind.Gold => SandboxSpriteBank.NatureSpriteKind.OreGold,
                        OreKind.Crystal => SandboxSpriteBank.NatureSpriteKind.OreCrystal,
                        _ => SandboxSpriteBank.NatureSpriteKind.OreStone
                    };
                    _natureProps.Add(new NatureProp { Pos = pos, Kind = oreKind, Scale = 0.44f, FlipH = flip });
                    continue;
                }

                // 2) Hero biome trees (oak, pine, palm, snow-pine, or glowing ecological tree!)
                if (tile.TreeDensity > 55 && ((hash >> 4) % 7u) == 0)
                {
                    bool ecoKingdom = false;
                    if (tile.SettlementId != 0 && _cityMap.TryGetValue(tile.SettlementId, out var c)
                        && _kingdomMap.TryGetValue(c.KingdomId, out var k) && k.Path == AscensionPath.Ecological)
                        ecoKingdom = true;

                    SandboxSpriteBank.NatureSpriteKind treeKind;
                    if (ecoKingdom)
                        treeKind = SandboxSpriteBank.NatureSpriteKind.TreeEco;
                    else if (tile.Freeze > 70 || tile.Temperature < 4 || tile.Terrain == TerrainKind.Tundra || tile.Terrain == TerrainKind.SnowPeak)
                        treeKind = SandboxSpriteBank.NatureSpriteKind.TreeSnow;
                    else if (tile.Terrain is TerrainKind.Sand or TerrainKind.Desert || tile.Temperature > 27)
                        treeKind = SandboxSpriteBank.NatureSpriteKind.TreePalm;
                    else if (tile.Terrain == TerrainKind.Hills || tile.Temperature < 12)
                        treeKind = SandboxSpriteBank.NatureSpriteKind.TreePine;
                    else
                        treeKind = SandboxSpriteBank.NatureSpriteKind.TreeOak;

                    float sc = 0.46f + (((hash >> 8) & 3u) * 0.04f);
                    _natureProps.Add(new NatureProp { Pos = pos, Kind = treeKind, Scale = sc, FlipH = flip });
                    continue;
                }

                // 3) Rare ancient pixel ruins on unowned land for exploration charm
                if (tile.SettlementId == 0 && tile.Terrain is TerrainKind.Plains or TerrainKind.Desert or TerrainKind.Hills
                    && ((hash >> 6) % 211u) == 0)
                {
                    _natureProps.Add(new NatureProp { Pos = pos, Kind = SandboxSpriteBank.NatureSpriteKind.Ruins, Scale = 0.54f, FlipH = flip });
                }
            }
        }
    }

    private void DrawNatureProps()
    {
        var bank = SandboxSpriteBank.Instance;
        if (!bank.Ready) return;
        foreach (var pr in _natureProps)
        {
            var tex = bank.Nature(pr.Kind);
            if (tex == null) continue;
            float sz = 16f * pr.Scale;
            DrawRect(new Rect2(pr.Pos.X - sz * 0.36f, pr.Pos.Y - 1.2f, sz * 0.72f, 2.0f), new Color(0.05f, 0.04f, 0.03f, 0.24f));
            DrawPixelSprite(tex, pr.Pos, sz, sz, pr.FlipH);
        }
    }

    private void DrawMapFrame()
    {
        float mw = _world!.Width * S, mh = _world.Height * S;
        var rect = new Rect2(0, 0, mw, mh);
        DrawRect(rect.Grow(3f), new Color("2b190e"), false, 4f);
        DrawRect(rect.Grow(1f), new Color("c99a52"), false, 1.5f);
    }

    private void DrawVolcanoes()
    {
        var vTex = SandboxSpriteBank.Instance.Nature(SandboxSpriteBank.NatureSpriteKind.Volcano);
        foreach (var v in _world!.Volcanoes)
        {
            if (!v.Active) continue;
            var p = new Vector2((v.TileX + 0.5f) * S, (v.TileY + 0.5f) * S);
            float pulse = 0.5f + 0.5f * MathF.Sin(_clock * 5.2f + v.Id);
            if (vTex != null)
            {
                DrawRect(new Rect2(p.X - 7.5f, p.Y + 1.5f, 15f, 3.2f), new Color(0.06f, 0.03f, 0.02f, 0.40f));
                DrawPixelSprite(vTex, p + new Vector2(0, 4.5f), 16f, 16f);
                DrawCircle(p + new Vector2(0, -8.5f), 1.8f + pulse * 0.8f, new Color(1f, 0.48f, 0.12f, 0.55f));
            }
            else
            {
                DrawColoredPolygon([p + new Vector2(-8, 4), p + new Vector2(-3, -6), p + new Vector2(3, -6), p + new Vector2(8, 4)], new Color("473632"));
                DrawColoredPolygon([p + new Vector2(-6, 3), p + new Vector2(-2, -5), p + new Vector2(1, -5), p + new Vector2(-1, 3)], new Color("634d46"));
                DrawRect(new Rect2(p.X - 2.5f, p.Y - 6.2f, 5f, 2.2f), new Color("ff5c1a").Lerp(new Color("ffe963"), pulse));
            }
            for (int i = 0; i < 3; i++)
            {
                float k = (_clock * 0.55f + i * 0.33f + v.Id * 0.17f) % 1f;
                var sp = p + new Vector2(MathF.Sin(k * 5f + v.Id) * 3f + k * 4f, -9f - k * 14f);
                DrawCircle(sp, 1.8f + k * 2.4f, new Color(0.28f, 0.25f, 0.27f, (1f - k) * 0.55f));
            }
        }
    }

    private void DrawShips()
    {
        var bank = SandboxSpriteBank.Instance;
        foreach (var ship in _world!.Ships)
        {
            if (!ship.Alive) continue;
            var p = new Vector2(ship.X * S, ship.Y * S);
            var col = _kingdomMap.TryGetValue(ship.KingdomId, out var k) ? FromRgba(k.ColorRgba) : new Color("f0ba42");
            var path = k != null ? k.Path : ship.Path;
            float bob = MathF.Sin(_clock * 4.5f + ship.Id) * 0.8f;
            var bp = p + new Vector2(0, bob);

            // Animated water wake trail
            var dir = new Vector2(ship.TargetX - ship.X, ship.TargetY - ship.Y);
            bool flipH = dir.X < -0.05f;
            if (dir.LengthSquared() > 0.01f)
            {
                var back = -dir.Normalized();
                var perp = new Vector2(-back.Y, back.X);
                DrawLine(p, p + back * 7.5f + perp * 2.8f, new Color(0.85f, 0.96f, 1f, 0.48f), 1.2f);
                DrawLine(p, p + back * 7.5f - perp * 2.8f, new Color(0.85f, 0.96f, 1f, 0.48f), 1.2f);
            }

            var sTex = bank.Ship(path);
            if (sTex != null)
            {
                // Soft ocean reflection shadow + crisp WorldBox path ship sprite + kingdom pennant pip
                DrawRect(new Rect2(p.X - 5.5f, p.Y + 0.8f, 11f, 2.2f), new Color(0.03f, 0.08f, 0.16f, 0.34f));
                DrawPixelSprite(sTex, bp + new Vector2(0, 3.2f), 13.5f, 10.8f, flipH);
                DrawRect(new Rect2(bp.X - 2.2f, bp.Y - 8.2f, 4.4f, 1.8f), col);
                DrawRect(new Rect2(bp.X - 2.2f, bp.Y - 8.2f, 4.4f, 1.8f), new Color(0.12f, 0.08f, 0.05f, 0.75f), false, 0.7f);
            }
            else
            {
                DrawColoredPolygon([bp + new Vector2(-5.5f, 0), bp + new Vector2(5.5f, 0), bp + new Vector2(3.5f, 2.6f), bp + new Vector2(-3.5f, 2.6f)], new Color("7d4c27"));
                DrawLine(bp + new Vector2(0, 0), bp + new Vector2(0, -7.5f), new Color("d9b882"), 1.1f);
                DrawColoredPolygon([bp + new Vector2(0, -7f), bp + new Vector2(4.6f, -3.5f), bp + new Vector2(0, -1.5f)], new Color("fff6e0"));
                DrawRect(new Rect2(bp.X - 2.5f, bp.Y - 6.8f, 3f, 2.2f), col);
            }

            if (ship.Passengers > 0)
                DrawCircle(bp + new Vector2(-4.5f, -4.5f), 1.6f, ship.CarryingSettlers ? new Color("96ff78") : new Color("ff5c4d"));
        }
    }

    private void DrawBuildings()
    {
        var bank = SandboxSpriteBank.Instance;
        var darkInk = new Color("26170d");

        _sortedBuildings.Clear();
        foreach (var b in _world!.Buildings)
            if (b.Alive) _sortedBuildings.Add(b);
        _sortedBuildings.Sort((a, b) => a.TileY.CompareTo(b.TileY));

        foreach (var b in _sortedBuildings)
        {
            var p = new Vector2((b.TileX + 0.5f) * S, (b.TileY + 0.5f) * S);

            Color tribeCol = new("f0a943");
            int era = 0;
            AscensionPath path = AscensionPath.Conventional;
            if (_cityMap.TryGetValue(b.SettlementId, out var city))
            {
                tribeCol = FromRgba(city.ColorRgba);
                era = city.Era;
                if (_kingdomMap.TryGetValue(city.KingdomId, out var k))
                {
                    tribeCol = FromRgba(k.ColorRgba);
                    era = k.Era;
                    path = k.Path;
                }
            }

            Color glowCol = PathGlow(path);

            // Ground shadow
            DrawRect(new Rect2(p.X - 5.2f, p.Y + 0.6f, 10.4f, 2.8f), new Color(0.06f, 0.04f, 0.03f, 0.34f));

            if (b.BuildProgress < 0.99f)
            {
                DrawRect(new Rect2(p.X - 3.8f, p.Y - 3.8f, 7.6f, 5.2f), new Color("8c5e36"));
                DrawRect(new Rect2(p.X - 2.8f, p.Y - 2.8f, 5.6f * b.BuildProgress, 3.2f), new Color("d9aa64"));
                continue;
            }

            Vector2 foot = p + new Vector2(0, 2.4f);
            float wave = MathF.Sin(_clock * 6f + b.Id) * 0.7f;
            float pulse = 0.5f + 0.5f * MathF.Sin(_clock * 4.5f + b.Id);

            switch (b.Kind)
            {
                case BuildingKind.Campfire:
                {
                    var hallTex = (era >= 2 || path != AscensionPath.Conventional)
                        ? bank.Building(path, SandboxSpriteBank.BuildingSpriteKind.Hall)
                        : null;
                    if (hallTex != null)
                    {
                        DrawPixelSprite(hallTex, foot, 13.8f, 13.8f);
                        // Crisp kingdom banner beside Town Hall so same-path kingdoms stay distinct!
                        DrawLine(p + new Vector2(5.8f, 1.5f), p + new Vector2(5.8f, -10.5f), new Color("ebd2a4"), 1.0f);
                        DrawRect(new Rect2(p.X + 5.8f, p.Y - 10.5f + wave * 0.3f, 4.8f, 2.8f), tribeCol);
                    }
                    else
                    {
                        DrawCircle(p, 3.2f, new Color("6e6259"));
                        DrawRect(new Rect2(p.X - 2.4f, p.Y - 0.5f, 4.8f, 1.5f), new Color("6b3f20"));
                        float fl = 0.5f + 0.5f * MathF.Sin(_clock * 11f + b.Id);
                        DrawCircle(p + new Vector2(0, -1.2f), 2.0f + fl * 0.6f, new Color("ff6c1f"));
                        DrawCircle(p + new Vector2(0, -1.5f), 1.1f, new Color("fff078"));
                        DrawLine(p + new Vector2(4, 1), p + new Vector2(4, -7.5f), new Color("d9b882"), 1f);
                        DrawRect(new Rect2(p.X + 4, p.Y - 7.5f, 4.8f, 2.8f), tribeCol);
                    }
                    break;
                }

                case BuildingKind.Tent:
                {
                    var hTex = (era >= 2 || path != AscensionPath.Conventional)
                        ? bank.Building(path, SandboxSpriteBank.BuildingSpriteKind.House)
                        : null;
                    if (hTex != null)
                    {
                        DrawPixelSprite(hTex, foot, 9.6f, 9.6f);
                    }
                    else
                    {
                        DrawColoredPolygon([p + new Vector2(-4, 2), p + new Vector2(0, -4.5f), p + new Vector2(4, 2)], darkInk);
                        DrawColoredPolygon([p + new Vector2(-3.2f, 1.5f), p + new Vector2(0, -3.5f), p + new Vector2(3.2f, 1.5f)], new Color("e8d2a6"));
                        DrawRect(new Rect2(p.X - 1f, p.Y - 1.2f, 2f, 2.7f), tribeCol);
                    }
                    break;
                }

                case BuildingKind.Hut:
                {
                    var hTex = bank.Building(path, SandboxSpriteBank.BuildingSpriteKind.House);
                    if (hTex != null) DrawPixelSprite(hTex, foot, 11.2f, 11.2f);
                    break;
                }

                case BuildingKind.Farmhouse:
                {
                    var cropTex = bank.Nature(SandboxSpriteBank.NatureSpriteKind.Farmland);
                    if (cropTex != null) DrawPixelSprite(cropTex, foot + new Vector2(-3.2f, 0.8f), 8.5f, 8.5f);
                    var hTex = bank.Building(path, SandboxSpriteBank.BuildingSpriteKind.House);
                    if (hTex != null) DrawPixelSprite(hTex, foot + new Vector2(2.2f, 0f), 9.8f, 9.8f);
                    break;
                }

                case BuildingKind.Granary:
                {
                    var hTex = bank.Building(path, SandboxSpriteBank.BuildingSpriteKind.House);
                    if (hTex != null) DrawPixelSprite(hTex, foot, 10.6f, 10.6f);
                    break;
                }

                case BuildingKind.Watchtower:
                {
                    var bTex = bank.Building(path, SandboxSpriteBank.BuildingSpriteKind.Barracks);
                    if (bTex != null) DrawPixelSprite(bTex, foot, 10.8f, 10.8f);
                    DrawLine(p + new Vector2(0, -8.5f), p + new Vector2(0, -14.0f), new Color("e8d2a6"), 1.0f);
                    DrawRect(new Rect2(p.X, p.Y - 14.0f + wave * 0.35f, 5.0f, 2.6f), tribeCol);
                    break;
                }

                case BuildingKind.Workshop:
                {
                    var bTex = bank.Building(path, SandboxSpriteBank.BuildingSpriteKind.Barracks);
                    if (bTex != null) DrawPixelSprite(bTex, foot, 11.2f, 11.2f);
                    float sk = (_clock * 0.8f + b.Id * 0.21f) % 1f;
                    DrawCircle(p + new Vector2(2.8f + sk * 2f, -9.2f - sk * 6f), 1.1f + sk * 1.1f, new Color(0.85f, 0.85f, 0.88f, (1f - sk) * 0.55f));
                    break;
                }

                case BuildingKind.Barracks:
                {
                    var bTex = bank.Building(path, SandboxSpriteBank.BuildingSpriteKind.Barracks);
                    if (bTex != null)
                    {
                        DrawPixelSprite(bTex, foot, 13.0f, 13.0f);
                        DrawRect(new Rect2(p.X - 4.8f, p.Y + 1.2f, 9.6f, 1.4f), tribeCol);
                    }
                    break;
                }

                case BuildingKind.Harbor:
                {
                    var pTex = bank.Building(path, SandboxSpriteBank.BuildingSpriteKind.Harbor);
                    if (pTex != null) DrawPixelSprite(pTex, foot + new Vector2(0, 0.8f), 13.6f, 13.6f);
                    break;
                }

                case BuildingKind.Academy:
                {
                    var aTex = bank.Building(path, SandboxSpriteBank.BuildingSpriteKind.Hall);
                    if (aTex != null) DrawPixelSprite(aTex, foot, 12.2f, 12.2f);
                    DrawCircle(p + new Vector2(0, -10.5f), 1.6f + pulse * 0.6f, new Color(glowCol.R, glowCol.G, glowCol.B, 0.72f));
                    break;
                }

                case BuildingKind.Monolith:
                {
                    var mTex = bank.Building(path, SandboxSpriteBank.BuildingSpriteKind.Monolith);
                    float hover = path == AscensionPath.Psionic ? MathF.Sin(_clock * 3.5f + b.Id) * 1.4f : 0f;
                    DrawArc(p + new Vector2(0, -7.5f), 7.8f + pulse * 1.0f, 0, Mathf.Tau, 24, new Color(glowCol.R, glowCol.G, glowCol.B, 0.35f), 1.2f, true);
                    if (mTex != null)
                        DrawPixelSprite(mTex, foot + new Vector2(0, hover), 16.5f, 22.0f);
                    else
                        DrawAscensionMonolith(p, path, tribeCol, glowCol);
                    break;
                }

                case BuildingKind.Launchpad:
                {
                    var lTex = bank.Building(path, SandboxSpriteBank.BuildingSpriteKind.Launchpad);
                    if (lTex != null)
                    {
                        DrawPixelSprite(lTex, foot, 16.5f, 22.0f);
                        DrawCircle(p + new Vector2(0, -1.8f), 2.0f + pulse * 0.9f, new Color(0.36f, 0.92f, 1f, 0.62f));
                    }
                    break;
                }
            }

            if (b.Burning)
            {
                float f = 0.5f + 0.5f * MathF.Sin(_clock * 15f + b.Id);
                DrawCircle(p + new Vector2(0, -4f), 2.5f + f, new Color("ff5c1a"));
                DrawCircle(p + new Vector2(0, -4.5f), 1.4f, new Color("fff06b"));
            }
        }
    }

    private void DrawAscensionMonolith(Vector2 p, AscensionPath path, Color tribeCol, Color glow)
    {
        float pulse = 0.5f + 0.5f * MathF.Sin(_clock * 4.2f + p.X * 0.1f);
        switch (path)
        {
            case AscensionPath.Mechanical:
                // Heavy steel reactor fortress with pulsing molten amber core!
                DrawRect(new Rect2(p.X - 6f, p.Y - 12f, 12f, 14f), new Color("222833"));
                DrawRect(new Rect2(p.X - 4.8f, p.Y - 11f, 9.6f, 12f), new Color("5a6678"));
                DrawRect(new Rect2(p.X - 2.6f, p.Y - 9f, 5.2f, 6.5f), new Color("ff8c1a").Lerp(new Color("fff278"), pulse));
                DrawLine(p + new Vector2(-6f, -12f), p + new Vector2(6f, -12f), tribeCol, 2f);
                break;

            case AscensionPath.Psionic:
                // Pearl pedestal + levitating radiant violet crystal!
                DrawColoredPolygon([p + new Vector2(-5.5f, 2), p + new Vector2(-3.5f, -4), p + new Vector2(3.5f, -4), p + new Vector2(5.5f, 2)], new Color("ece6f5"));
                float hover = MathF.Sin(_clock * 3.8f + p.Y * 0.1f) * 1.8f;
                var cp = p + new Vector2(0, -11.5f + hover);
                DrawArc(cp, 5.2f, 0, Mathf.Tau, 20, new Color(glow.R, glow.G, glow.B, 0.55f), 1.2f, true);
                DrawColoredPolygon([cp + new Vector2(0, -5.5f), cp + new Vector2(3.2f, 0), cp + new Vector2(0, 5.5f), cp + new Vector2(-3.2f, 0)], glow);
                DrawColoredPolygon([cp + new Vector2(0, -3.5f), cp + new Vector2(1.4f, 0), cp + new Vector2(0, 3.5f), cp + new Vector2(-1.4f, 0)], new Color("ffffff"));
                break;

            case AscensionPath.Genetic:
                // Living pulsing organic bio-dome spire
                DrawCircle(p + new Vector2(0, -4f), 6.2f, new Color("1f4d36"));
                DrawCircle(p + new Vector2(0, -5f), 4.8f + pulse * 0.5f, new Color("3fd978"));
                DrawCircle(p + new Vector2(0, -6.5f), 2.5f, new Color("ff6bb8"));
                DrawArc(p + new Vector2(0, -5f), 5.8f, 0, Mathf.Tau, 18, new Color("96ffad"), 1.0f, true);
                break;

            case AscensionPath.Digital:
                // Tall neon-cyan cyber obelisk with holographic halo ring
                DrawRect(new Rect2(p.X - 4.5f, p.Y - 14.5f, 9f, 16.5f), new Color("0f1b2e"));
                DrawRect(new Rect2(p.X - 3.2f, p.Y - 13.5f, 6.4f, 14.5f), new Color("1c3454"));
                DrawLine(p + new Vector2(0, -14f), p + new Vector2(0, 0), glow, 1.8f);
                DrawArc(p + new Vector2(0, -14.5f), 4.5f + pulse, 0, Mathf.Tau, 18, new Color("ff5cd6"), 1.2f, true);
                break;

            case AscensionPath.Ecological:
                // Radiant World-Tree arcology tower!
                DrawRect(new Rect2(p.X - 2.6f, p.Y - 7f, 5.2f, 9f), new Color("7d4f28"));
                DrawCircle(p + new Vector2(-3.5f, -9f), 4.5f, new Color("2ea84b"));
                DrawCircle(p + new Vector2(3.5f, -9f), 4.5f, new Color("2ea84b"));
                DrawCircle(p + new Vector2(0, -12f), 5.5f, new Color("5ce067"));
                DrawCircle(p + new Vector2(0, -12.5f), 2.4f, new Color("fff596").Lerp(glow, pulse));
                break;

            default:
                // Grand gilded civic citadel spire
                DrawRect(new Rect2(p.X - 5.5f, p.Y - 11f, 11f, 13f), new Color("c9c0b2"));
                DrawColoredPolygon([p + new Vector2(-6f, -11f), p + new Vector2(0, -16.5f), p + new Vector2(6f, -11f)], tribeCol);
                DrawCircle(p + new Vector2(0, -16.8f), 1.8f, new Color("ffe46b"));
                break;
        }
    }

    private void DrawSiegeRings()
    {
        foreach (var c in _world!.Settlements)
        {
            if (!c.Alive || c.CaptureProgress <= 0.02f) continue;
            var p = new Vector2((c.CenterX + 0.5f) * S, (c.CenterY + 0.5f) * S);
            var capCol = _kingdomMap.TryGetValue(c.CapturingKingdomId, out var k) ? FromRgba(k.ColorRgba) : new Color("ff473d");
            DrawArc(p, 14f, -Mathf.Pi * 0.5f, -Mathf.Pi * 0.5f + Mathf.Tau * Math.Clamp(c.CaptureProgress, 0f, 1f), 28, capCol, 2.4f, true);
        }
    }

    private void DrawUnits()
    {
        var bank = SandboxSpriteBank.Instance;

        _sortedUnits.Clear();
        foreach (var u in _world!.Units)
            if (u.Alive) _sortedUnits.Add(u);
        _sortedUnits.Sort((a, b) => a.Y.CompareTo(b.Y));

        foreach (var u in _sortedUnits)
        {
            float bob = u.Task != UnitTask.Idle ? MathF.Abs(MathF.Sin(u.AnimPhase * 7f)) * 0.9f : 0f;
            var p = new Vector2(u.X * S, u.Y * S);
            var bp = p + new Vector2(0, -bob);

            DrawRect(new Rect2(p.X - 2.4f, p.Y - 0.3f, 4.8f, 1.5f), new Color(0, 0, 0, 0.34f));

            if (u.Id == SelectedUnitId)
                DrawArc(p, 5.6f, 0, Mathf.Tau, 20, new Color("ffe875"), 1.3f, true);

            if (u.Enraged)
                DrawArc(bp + new Vector2(0, -3.0f), 4.6f, 0, Mathf.Tau, 14, new Color("ff2e2e"), 1.1f, true);

            // 2-frame WorldBox walk / idle hover animation + horizontal facing flip
            int frame = u.Task != UnitTask.Idle
                ? ((int)(u.AnimPhase * 4.5f) & 1)
                : ((int)(_clock * 1.6f + u.Id * 0.37f) & 1);
            bool flipH = u.Facing < 0;

            SandboxSpriteBank.UnitSpriteKind kind;
            float spriteSize;
            float hoverY = 0f;
            bool isHuman = u.Kind == UnitKind.Human;

            if (u.Kind == UnitKind.Deer)
            {
                kind = SandboxSpriteBank.UnitSpriteKind.Deer;
                spriteSize = 7.4f;
            }
            else if (u.Kind == UnitKind.Wolf)
            {
                kind = SandboxSpriteBank.UnitSpriteKind.Wolf;
                spriteSize = 7.2f;
            }
            else
            {
                switch (u.Role)
                {
                    case UnitRole.Mech:
                        kind = SandboxSpriteBank.UnitSpriteKind.Mech;
                        spriteSize = 9.6f;
                        break;
                    case UnitRole.Psion:
                        kind = SandboxSpriteBank.UnitSpriteKind.Psion;
                        spriteSize = 8.6f;
                        hoverY = -1.2f + MathF.Sin(_clock * 5.5f + u.Id) * 0.9f;
                        break;
                    case UnitRole.BioBeast:
                        kind = SandboxSpriteBank.UnitSpriteKind.BioBeast;
                        spriteSize = 9.8f;
                        break;
                    case UnitRole.Drone:
                        kind = SandboxSpriteBank.UnitSpriteKind.Drone;
                        spriteSize = 8.4f;
                        hoverY = -2.2f + MathF.Sin(_clock * 9.0f + u.Id) * 0.9f;
                        break;
                    case UnitRole.Guardian:
                        kind = SandboxSpriteBank.UnitSpriteKind.Guardian;
                        spriteSize = 9.2f;
                        break;
                    case UnitRole.Warrior:
                        kind = SandboxSpriteBank.UnitSpriteKind.Warrior;
                        spriteSize = 8.0f;
                        break;
                    case UnitRole.Settler:
                        kind = SandboxSpriteBank.UnitSpriteKind.Settler;
                        spriteSize = 7.8f;
                        break;
                    default:
                        kind = SandboxSpriteBank.UnitSpriteKind.Civilian;
                        spriteSize = 7.2f;
                        break;
                }
            }

            Color col = Colors.White;
            if (isHuman)
            {
                col = _kingdomMap.TryGetValue(u.KingdomId, out var k)
                    ? FromRgba(k.ColorRgba)
                    : (_cityMap.TryGetValue(u.SettlementId, out var c) ? FromRgba(c.ColorRgba) : new Color("55a8f0"));
                // Subtle kingdom ground banner pip so rival factions read clearly in big battles!
                DrawRect(new Rect2(p.X - 2.2f, p.Y + 0.3f, 4.4f, 1.3f), col);
            }

            var uTex = bank.Unit(kind, frame);
            if (uTex != null)
            {
                DrawPixelSprite(uTex, bp + new Vector2(0, 1.0f + hoverY), spriteSize, spriteSize, flipH);
                if (isHuman && u.Role == UnitRole.Settler)
                {
                    DrawLine(bp + new Vector2(2.6f, -1.5f), bp + new Vector2(2.6f, -7.8f), new Color("e8d2a6"), 0.9f);
                    DrawRect(new Rect2(bp.X + 2.6f, bp.Y - 7.8f, 3.2f, 2.0f), col);
                }
            }
            else if (isHuman)
            {
                DrawRect(new Rect2(bp.X - 1.8f, bp.Y - 4.4f, 3.6f, 4.4f), new Color("24150c"));
                DrawRect(new Rect2(bp.X - 1.2f, bp.Y - 2.3f, 2.4f, 2.1f), col);
                DrawRect(new Rect2(bp.X - 1.1f, bp.Y - 4.0f, 2.2f, 1.7f), new Color("ffd5a6"));
            }

            if (isHuman)
            {
                if (u.Blessed)
                    DrawArc(bp + new Vector2(0, -spriteSize + 0.6f + hoverY), 2.0f, 0, Mathf.Tau, 12, new Color("ffe65e"), 0.9f, true);
                else if (u.Level >= 3)
                    DrawCircle(bp + new Vector2(0, -spriteSize + 0.5f + hoverY), 1.1f, new Color("ffd94a"));
            }

            if (u.Infected)
                DrawCircle(bp + new Vector2(2.2f, -spriteSize * 0.7f), 1.1f, new Color("b35cff"));
            if (u.Burning)
                DrawCircle(bp + new Vector2(0, -spriteSize * 0.5f), 1.7f, new Color("ff7c24"));
        }
    }

    private void DrawProjectiles()
    {
        foreach (var pr in _world!.Projectiles)
        {
            var a = new Vector2(pr.StartX * S, pr.StartY * S);
            var b = new Vector2(pr.TargetX * S, pr.TargetY * S);
            var cur = a.Lerp(b, pr.Progress);
            var tail = a.Lerp(b, Math.Max(0f, pr.Progress - 0.28f));

            switch (pr.Kind)
            {
                case ProjectileKind.Laser:
                    DrawLine(a.Lerp(b, Math.Max(0f, pr.Progress - 0.45f)), cur, new Color("ff3b2e"), 2.4f, true);
                    DrawLine(tail, cur, new Color("fff0a8"), 1.0f, true);
                    break;
                case ProjectileKind.PsionicBolt:
                    var mid = tail.Lerp(cur, 0.5f) + new Vector2(MathF.Sin(_clock * 40f + pr.Id) * 2.5f, MathF.Cos(_clock * 40f + pr.Id) * 2.5f);
                    DrawPolyline([tail, mid, cur], new Color("c96bff"), 2.2f, true);
                    DrawCircle(cur, 2.0f, new Color("ffffff"));
                    break;
                case ProjectileKind.BioSpit:
                    DrawCircle(cur, 2.1f, new Color("5cff6e"));
                    DrawCircle(tail.Lerp(cur, 0.5f), 1.2f, new Color("ff6bb8"));
                    break;
                case ProjectileKind.DronePulse:
                    DrawLine(tail, cur, new Color("4ceeff"), 2.0f, true);
                    DrawCircle(cur, 1.6f, new Color("ffffff"));
                    break;
                case ProjectileKind.VineShard:
                    DrawLine(tail, cur, new Color("52e068"), 1.8f, true);
                    DrawCircle(cur, 1.5f, new Color("d4ff96"));
                    break;
                case ProjectileKind.Shell:
                    float arc = MathF.Sin(pr.Progress * MathF.PI) * 7f;
                    var sp = cur + new Vector2(0, -arc);
                    DrawLine(tail + new Vector2(0, -arc * 0.7f), sp, new Color("ff9e38"), 1.8f, true);
                    DrawCircle(sp, 1.9f, new Color("ffe875"));
                    break;
                default: // Arrow
                    float aArc = MathF.Sin(pr.Progress * MathF.PI) * 5f;
                    DrawLine(tail + new Vector2(0, -aArc * 0.8f), cur + new Vector2(0, -aArc), new Color("fff0cc"), 1.2f, true);
                    break;
            }
        }
    }

    private void DrawBattleHotspots()
    {
        foreach (var h in _world!.BattleHotspots)
        {
            var p = new Vector2(h.X * S, h.Y * S - 7f);
            float pulse = 0.75f + 0.25f * MathF.Sin(_clock * 10f + h.X);
            float r = (5.5f + h.Intensity * 2.2f) * pulse;
            DrawCircle(p, r, new Color(0.88f, 0.16f, 0.12f, 0.45f));
            // Crisp tiny crossed swords right over the clash!
            DrawLine(p + new Vector2(-3.5f, -3.5f), p + new Vector2(3.5f, 3.5f), new Color("fff6db"), 1.4f, true);
            DrawLine(p + new Vector2(3.5f, -3.5f), p + new Vector2(-3.5f, 3.5f), new Color("fff6db"), 1.4f, true);
        }
    }

    private void DrawMeteors()
    {
        foreach (var m in _world!.Meteors)
        {
            var start = new Vector2((m.StartX + 0.5f) * S, (m.StartY + 0.5f) * S);
            var target = new Vector2((m.TargetX + 0.5f) * S, (m.TargetY + 0.5f) * S);
            var pos = start.Lerp(target, m.Progress);

            float ringR = (m.Radius + 1) * S * (0.4f + 0.6f * m.Progress);
            DrawArc(target, ringR, 0, Mathf.Tau, 28, new Color(1f, 0.35f, 0.15f, 0.35f + 0.5f * m.Progress), 1.4f, true);
            DrawCircle(target, ringR * 0.5f * m.Progress, new Color(0.08f, 0.02f, 0.02f, 0.35f * m.Progress));

            var tail = start.Lerp(target, Math.Max(0f, m.Progress - 0.24f));
            DrawLine(tail, pos, new Color(1f, 0.36f, 0.12f, 0.65f), 6f, true);
            DrawLine(tail.Lerp(pos, 0.45f), pos, new Color(1f, 0.85f, 0.32f, 0.9f), 3.2f, true);
            DrawCircle(pos, 5.2f, new Color("ff6a1f"));
            DrawCircle(pos, 3.2f, new Color("fff294"));
        }
    }

    private void DrawClouds()
    {
        foreach (var c in _world!.Clouds)
        {
            var p = new Vector2(c.X * S, c.Y * S);
            float r = c.Radius * S;
            Color mainCol, shadowCol, dropCol;
            switch (c.Kind)
            {
                case CloudKind.Storm:
                    mainCol = new Color(0.36f, 0.43f, 0.56f, 0.86f);
                    shadowCol = new Color(0.12f, 0.16f, 0.24f, 0.28f);
                    dropCol = new Color(0.62f, 0.84f, 1f, 0.72f);
                    break;
                case CloudKind.Snow:
                    mainCol = new Color(0.90f, 0.96f, 1.0f, 0.86f);
                    shadowCol = new Color(0.30f, 0.44f, 0.62f, 0.2f);
                    dropCol = new Color(0.95f, 0.99f, 1f, 0.88f);
                    break;
                case CloudKind.PlagueMist:
                    mainCol = new Color(0.62f, 0.28f, 0.84f, 0.68f);
                    shadowCol = new Color(0.32f, 0.10f, 0.45f, 0.25f);
                    dropCol = new Color(0.55f, 1f, 0.45f, 0.75f);
                    break;
                default:
                    mainCol = new Color(0.84f, 0.93f, 1.0f, 0.84f);
                    shadowCol = new Color(0.14f, 0.22f, 0.32f, 0.22f);
                    dropCol = new Color(0.45f, 0.78f, 1f, 0.75f);
                    break;
            }

            DrawCircle(p + new Vector2(3, 12), r * 0.78f, shadowCol);
            for (int i = 0; i < 12; i++)
            {
                float phase = (_clock * 1.9f + i * 0.23f + c.Id * 0.13f) % 1f;
                float ox = (((i * 37) % 100) / 50f - 1f) * r * 0.72f;
                float oy = -4f + phase * 18f;
                if (c.Kind == CloudKind.Snow || c.Kind == CloudKind.PlagueMist)
                    DrawCircle(p + new Vector2(ox + MathF.Sin(phase * 6f) * 2f, oy), 1.1f, dropCol);
                else
                    DrawLine(p + new Vector2(ox, oy), p + new Vector2(ox - 1.2f, oy + 4.5f), dropCol, 1f);
            }

            var cp = p + new Vector2(0, -10f);
            DrawCircle(cp + new Vector2(-r * 0.35f, 1f), r * 0.46f, mainCol.Darkened(0.08f));
            DrawCircle(cp + new Vector2(r * 0.36f, 1f), r * 0.44f, mainCol.Darkened(0.12f));
            DrawCircle(cp + new Vector2(0, -2.5f), r * 0.56f, mainCol);
            DrawCircle(cp + new Vector2(-r * 0.12f, -4f), r * 0.34f, mainCol.Lightened(0.12f));
        }
    }

    private void DrawVfx()
    {
        foreach (var r in _rings)
        {
            float t = 1f - r.Life / r.MaxLife;
            float rad = r.MaxRadius * (0.15f + 0.85f * t);
            var col = new Color(r.Col.R, r.Col.G, r.Col.B, (1f - t) * 0.88f);
            DrawArc(r.Pos, rad, 0, Mathf.Tau, 36, col, 2.2f * (1f - t * 0.5f), true);
        }

        foreach (var p in _particles)
        {
            float a = Math.Clamp(p.Life / p.MaxLife, 0f, 1f);
            var col = new Color(p.Col.R, p.Col.G, p.Col.B, a);
            DrawRect(new Rect2(p.Pos.X - p.Size * 0.5f, p.Pos.Y - p.Size * 0.5f, p.Size, p.Size), col);
        }

        foreach (var b in _bolts)
        {
            float a = b.Life / b.MaxLife;
            DrawPolyline(b.Points, new Color(0.45f, 0.88f, 1f, a * 0.65f), 4.2f, true);
            DrawPolyline(b.Points, new Color(b.Col.R, b.Col.G, b.Col.B, a), 1.8f, true);
            DrawCircle(b.Points[^1], 10f * a, new Color(1f, 0.98f, 0.72f, a * 0.75f));
        }
    }

    private void DrawBrushCursor()
    {
        if (!ShowBrushCursor || _world == null) return;
        int tx = (int)MathF.Floor(HoverTile.X);
        int ty = (int)MathF.Floor(HoverTile.Y);
        if (!_world.InBounds(tx, ty)) return;

        var center = new Vector2((tx + 0.5f) * S, (ty + 0.5f) * S);
        if (IsInspectMode)
        {
            DrawArc(center, 6f, 0, Mathf.Tau, 24, new Color("fff0a8"), 1.2f, true);
            return;
        }

        float rad = Math.Max(0.5f, BrushRadius + 0.5f) * S;
        DrawCircle(center, rad, new Color(BrushCursorColor.R, BrushCursorColor.G, BrushCursorColor.B, 0.14f));
        DrawArc(center, rad, 0, Mathf.Tau, 40, new Color(0.14f, 0.08f, 0.04f, 0.75f), 2.4f, true);
        DrawArc(center, rad, 0, Mathf.Tau, 40, BrushCursorColor, 1.3f, true);
    }

    private static Color WallColorFor(int era, AscensionPath path)
    {
        if (era >= 4 && path != AscensionPath.Conventional)
        {
            return path switch
            {
                AscensionPath.Mechanical => new Color("6b7687"),
                AscensionPath.Psionic => new Color("ebe4f7"),
                AscensionPath.Genetic => new Color("478f63"),
                AscensionPath.Digital => new Color("1f324d"),
                AscensionPath.Ecological => new Color("74b86a"),
                _ => new Color("dce2eb")
            };
        }
        return era switch
        {
            <= 1 => new Color("ebd2a4"),
            2 => new Color("e2d6c2"),
            3 => new Color("c9c2b8"),
            4 => new Color("b89882"),
            _ => new Color("d6e0ed")
        };
    }

    public static Color PathGlow(AscensionPath path) => path switch
    {
        AscensionPath.Mechanical => new Color("ff9b2e"),
        AscensionPath.Psionic => new Color("cf78ff"),
        AscensionPath.Genetic => new Color("5cff7a"),
        AscensionPath.Digital => new Color("4ceeff"),
        AscensionPath.Ecological => new Color("8cf56c"),
        _ => new Color("ffe475")
    };

    public static Color FromRgba(uint rgba) => new(
        ((rgba >> 24) & 0xFF) / 255f,
        ((rgba >> 16) & 0xFF) / 255f,
        ((rgba >> 8) & 0xFF) / 255f,
        (rgba & 0xFF) / 255f);
}
