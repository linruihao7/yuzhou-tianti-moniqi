using System;
using System.Collections.Generic;
using Cosmos.Core.Sandbox;
using Godot;

namespace Cosmos.Client.Sandbox;

/// <summary>
/// Renders all dynamic world entities (tribe buildings, campfires, pixel humans/deer/wolves,
/// active volcanoes, falling meteors, drifting rain clouds), juicy particles, lightning bolts,
/// shockwaves, floating world banners, and the tactile brush preview ring.
/// </summary>
public sealed partial class SandboxWorldView : Node2D
{
    private const float S = SandboxTerrain.Sub; // 4 world px per tile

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

    public readonly record struct FloatPopView(Vector2 WorldPos, string Text, Color Col, float Alpha);

    private readonly List<Particle> _particles = new(512);
    private readonly List<LightningBolt> _bolts = new(16);
    private readonly List<ShockRing> _rings = new(24);
    private readonly List<FloatPop> _pops = new(24);
    private readonly List<FloatPopView> _popViews = new(24);
    public IReadOnlyList<FloatPopView> ActivePops => _popViews;
    private readonly Dictionary<ushort, Color> _tribeColors = new();
    private SandboxWorld? _world;
    private float _clock;

    public Font? LabelFont { get; set; }
    public Vector2 HoverTile { get; set; } = new(-999, -999);
    public int BrushRadius { get; set; } = 4;
    public bool ShowBrushCursor { get; set; }
    public bool IsInspectMode { get; set; }
    public Color BrushCursorColor { get; set; } = new("ffe27a");
    public ushort SelectedSettlementId { get; set; }
    public int SelectedUnitId { get; set; }
    public float ShakeIntensity { get; private set; }

    public void Bind(SandboxWorld world) => _world = world;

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

                case SandboxEventKind.UnitBlessed:
                    SpawnBurst(wp, 12, new Color("ffe46b"), new Color("ffffff"), 18f, 0.7f, -18f);
                    audio.Play(SandboxSfx.Bless, 0.06f, 0.18);
                    break;

                case SandboxEventKind.InspirePulse:
                    _rings.Add(new ShockRing { Pos = wp, MaxRadius = 30f, Life = 0.7f, MaxLife = 0.7f, Col = new Color("66e8ff") });
                    SpawnBurst(wp, 18, new Color("66e8ff"), new Color("c996ff"), 26f, 0.8f, -18f);
                    if (!string.IsNullOrEmpty(ev.Label)) AddPop(wp + new Vector2(0, -10), ev.Label, new Color("96f2ff"), 2.0f);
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

    private void AddPop(Vector2 at, string text, Color col, float life)
    {
        if (_pops.Count > 18) _pops.RemoveAt(0);
        _pops.Add(new FloatPop { Pos = at, Text = text, Col = col, Life = life, MaxLife = life });
    }

    public override void _Draw()
    {
        if (_world == null) return;

        _tribeColors.Clear();
        foreach (var s in _world.Settlements)
            if (s.Alive) _tribeColors[s.Id] = FromRgba(s.ColorRgba);

        DrawMapFrame();
        DrawVolcanoes();
        DrawBuildings();
        DrawUnits();
        DrawMeteors();
        DrawClouds();
        DrawVfx();
        DrawBrushCursor();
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
        foreach (var v in _world!.Volcanoes)
        {
            if (!v.Active) continue;
            var p = new Vector2((v.TileX + 0.5f) * S, (v.TileY + 0.5f) * S);
            float pulse = 0.5f + 0.5f * MathF.Sin(_clock * 5.2f + v.Id);
            // Craggy dark basalt cone
            DrawColoredPolygon([p + new Vector2(-8, 4), p + new Vector2(-3, -6), p + new Vector2(3, -6), p + new Vector2(8, 4)], new Color("473632"));
            DrawColoredPolygon([p + new Vector2(-6, 3), p + new Vector2(-2, -5), p + new Vector2(1, -5), p + new Vector2(-1, 3)], new Color("634d46"));
            // Glowing caldera
            DrawRect(new Rect2(p.X - 2.5f, p.Y - 6.2f, 5f, 2.2f), new Color("ff5c1a").Lerp(new Color("ffe963"), pulse));
            // Rising smoke puffs
            for (int i = 0; i < 3; i++)
            {
                float k = (_clock * 0.55f + i * 0.33f + v.Id * 0.17f) % 1f;
                var sp = p + new Vector2(MathF.Sin(k * 5f + v.Id) * 3f + k * 4f, -7f - k * 14f);
                DrawCircle(sp, 1.8f + k * 2.4f, new Color(0.28f, 0.25f, 0.27f, (1f - k) * 0.55f));
            }
        }
    }

    private void DrawBuildings()
    {
        foreach (var b in _world!.Buildings)
        {
            if (!b.Alive) continue;
            var p = new Vector2((b.TileX + 0.5f) * S, (b.TileY + 0.5f) * S);
            var tribeCol = _tribeColors.GetValueOrDefault(b.SettlementId, new Color("f0a943"));
            var darkInk = new Color("291a10");

            // Soft ground shadow
            DrawRect(new Rect2(p.X - 4.2f, p.Y + 0.8f, 8.8f, 2.6f), new Color(0.08f, 0.06f, 0.04f, 0.35f));

            if (b.BuildProgress < 0.99f)
            {
                // Cozy wooden construction frame
                DrawRect(new Rect2(p.X - 3.5f, p.Y - 3.5f, 7f, 5f), new Color("8c5e36"));
                DrawRect(new Rect2(p.X - 2.5f, p.Y - 2.5f, 5f * b.BuildProgress, 3f), new Color("d9aa64"));
                continue;
            }

            switch (b.Kind)
            {
                case BuildingKind.Campfire:
                    DrawCircle(p, 3.2f, new Color("6e6259"));
                    DrawRect(new Rect2(p.X - 2.4f, p.Y - 0.5f, 4.8f, 1.5f), new Color("6b3f20"));
                    float fl = 0.5f + 0.5f * MathF.Sin(_clock * 11f + b.Id);
                    DrawCircle(p + new Vector2(0, -1.2f), 2.0f + fl * 0.6f, new Color("ff6c1f"));
                    DrawCircle(p + new Vector2(0, -1.5f), 1.1f, new Color("fff078"));
                    // Tribe banner pole next to campfire
                    DrawLine(p + new Vector2(4, 1), p + new Vector2(4, -7), new Color("d9b882"), 1f);
                    DrawRect(new Rect2(p.X + 4, p.Y - 7, 4.5f, 2.8f), tribeCol);
                    break;

                case BuildingKind.Tent:
                    DrawColoredPolygon([p + new Vector2(-4, 2), p + new Vector2(0, -4.5f), p + new Vector2(4, 2)], darkInk);
                    DrawColoredPolygon([p + new Vector2(-3.2f, 1.5f), p + new Vector2(0, -3.5f), p + new Vector2(3.2f, 1.5f)], new Color("e8d2a6"));
                    DrawRect(new Rect2(p.X - 1f, p.Y - 1.2f, 2f, 2.7f), tribeCol.Darkened(0.25f));
                    break;

                case BuildingKind.Hut:
                    DrawRect(new Rect2(p.X - 4.2f, p.Y - 4.2f, 8.4f, 6.2f), darkInk);
                    DrawRect(new Rect2(p.X - 3.4f, p.Y - 2.2f, 6.8f, 3.6f), new Color("ebd2a4"));
                    DrawColoredPolygon([p + new Vector2(-4.6f, -2f), p + new Vector2(0, -6.2f), p + new Vector2(4.6f, -2f)], tribeCol);
                    DrawRect(new Rect2(p.X - 1f, p.Y - 1f, 2f, 2.4f), new Color("6b3e1f"));
                    DrawRect(new Rect2(p.X + 1.5f, p.Y - 1.5f, 1.3f, 1.3f), new Color("ffe278"));
                    break;

                case BuildingKind.Farmhouse:
                    DrawRect(new Rect2(p.X - 5f, p.Y - 3.5f, 10f, 5.5f), darkInk);
                    DrawRect(new Rect2(p.X - 4.2f, p.Y - 2.4f, 8.4f, 3.8f), new Color("f0dec0"));
                    DrawColoredPolygon([p + new Vector2(-5.4f, -2.2f), p + new Vector2(-3f, -5.8f), p + new Vector2(3f, -5.8f), p + new Vector2(5.4f, -2.2f)], new Color("c95736"));
                    DrawRect(new Rect2(p.X - 1.2f, p.Y - 0.8f, 2.4f, 2.2f), new Color("693b1d"));
                    break;

                case BuildingKind.Granary:
                    DrawRect(new Rect2(p.X - 3.8f, p.Y - 5.2f, 7.6f, 7.2f), darkInk);
                    DrawRect(new Rect2(p.X - 3f, p.Y - 4.2f, 6f, 5.6f), new Color("d4c09c"));
                    DrawColoredPolygon([p + new Vector2(-4.2f, -4.2f), p + new Vector2(0, -7.4f), p + new Vector2(4.2f, -4.2f)], tribeCol.Lightened(0.1f));
                    break;

                case BuildingKind.Watchtower:
                    DrawRect(new Rect2(p.X - 3.2f, p.Y - 8.2f, 6.4f, 10.2f), darkInk);
                    DrawRect(new Rect2(p.X - 2.4f, p.Y - 7.4f, 4.8f, 8.8f), new Color("b8aa98"));
                    DrawRect(new Rect2(p.X - 3.4f, p.Y - 9.4f, 6.8f, 2.4f), new Color("8c5e36"));
                    float wave = MathF.Sin(_clock * 6f + b.Id) * 0.8f;
                    DrawLine(p + new Vector2(0, -9.4f), p + new Vector2(0, -13.5f), new Color("e8d2a6"), 1f);
                    DrawRect(new Rect2(p.X, p.Y - 13.5f + wave * 0.3f, 4.5f, 2.4f), tribeCol);
                    break;

                case BuildingKind.Workshop:
                    DrawRect(new Rect2(p.X - 5.2f, p.Y - 4.5f, 10.4f, 6.5f), darkInk);
                    DrawRect(new Rect2(p.X - 4.4f, p.Y - 3.2f, 8.8f, 4.6f), new Color("968e86"));
                    DrawRect(new Rect2(p.X - 5f, p.Y - 5.2f, 10f, 2.2f), tribeCol.Darkened(0.15f));
                    DrawRect(new Rect2(p.X + 2.2f, p.Y - 8.5f, 2.2f, 3.8f), new Color("5c5350"));
                    // Tiny chimney puff
                    float sk = (_clock * 0.8f + b.Id * 0.21f) % 1f;
                    DrawCircle(p + new Vector2(3.2f + sk * 2f, -9.2f - sk * 6f), 1.1f + sk * 1.1f, new Color(0.85f, 0.85f, 0.88f, (1f - sk) * 0.55f));
                    break;
            }

            if (b.Burning)
            {
                float f = 0.5f + 0.5f * MathF.Sin(_clock * 15f + b.Id);
                DrawCircle(p + new Vector2(0, -4f), 2.5f + f, new Color("ff5c1a"));
                DrawCircle(p + new Vector2(0, -4.5f), 1.4f, new Color("fff06b"));
            }
        }
    }

    private void DrawUnits()
    {
        foreach (var u in _world!.Units)
        {
            if (!u.Alive) continue;
            float bob = u.Task != UnitTask.Idle ? MathF.Abs(MathF.Sin(u.AnimPhase * 7f)) * 1.1f : 0f;
            var p = new Vector2(u.X * S, u.Y * S);
            var bodyPos = p + new Vector2(0, -bob);

            // Shadow
            DrawRect(new Rect2(p.X - 1.6f, p.Y - 0.2f, 3.2f, 1.2f), new Color(0, 0, 0, 0.34f));

            if (u.Id == SelectedUnitId)
                DrawArc(p, 4.8f, 0, Mathf.Tau, 20, new Color("ffe875"), 1.2f, true);

            switch (u.Kind)
            {
                case UnitKind.Human:
                    var tunic = _tribeColors.GetValueOrDefault(u.SettlementId, new Color("55a8f0"));
                    // Outline + tunic + head
                    DrawRect(new Rect2(bodyPos.X - 1.8f, bodyPos.Y - 4.4f, 3.6f, 4.4f), new Color("24150c"));
                    DrawRect(new Rect2(bodyPos.X - 1.2f, bodyPos.Y - 2.3f, 2.4f, 2.1f), tunic);
                    DrawRect(new Rect2(bodyPos.X - 1.1f, bodyPos.Y - 4.0f, 2.2f, 1.7f), new Color("ffd5a6"));
                    if (u.Blessed)
                        DrawArc(bodyPos + new Vector2(0, -5.2f), 1.8f, 0, Mathf.Tau, 12, new Color("ffe65e"), 0.9f, true);
                    break;

                case UnitKind.Deer:
                    DrawRect(new Rect2(bodyPos.X - 2.2f, bodyPos.Y - 2.6f, 4.4f, 2.2f), new Color("bd7d46"));
                    DrawRect(new Rect2(bodyPos.X + (u.Facing > 0 ? 1.2f : -2.6f), bodyPos.Y - 3.8f, 1.6f, 1.8f), new Color("d6965c"));
                    break;

                case UnitKind.Wolf:
                    DrawRect(new Rect2(bodyPos.X - 2.2f, bodyPos.Y - 2.4f, 4.4f, 2.0f), new Color("7b8494"));
                    DrawRect(new Rect2(bodyPos.X + (u.Facing > 0 ? 1.3f : -2.7f), bodyPos.Y - 3.0f, 1.5f, 1.5f), new Color("9aa3b2"));
                    break;
            }

            if (u.Infected)
                DrawCircle(bodyPos + new Vector2(1.5f, -4.5f), 1.1f, new Color("b35cff"));
            if (u.Burning)
                DrawCircle(bodyPos + new Vector2(0, -3.6f), 1.6f, new Color("ff7c24"));
        }
    }

    private void DrawMeteors()
    {
        foreach (var m in _world!.Meteors)
        {
            var start = new Vector2((m.StartX + 0.5f) * S, (m.StartY + 0.5f) * S);
            var target = new Vector2((m.TargetX + 0.5f) * S, (m.TargetY + 0.5f) * S);
            var pos = start.Lerp(target, m.Progress);

            // Growing impact warning ring on the ground
            float ringR = (m.Radius + 1) * S * (0.4f + 0.6f * m.Progress);
            DrawArc(target, ringR, 0, Mathf.Tau, 28, new Color(1f, 0.35f, 0.15f, 0.35f + 0.5f * m.Progress), 1.4f, true);
            DrawCircle(target, ringR * 0.5f * m.Progress, new Color(0.08f, 0.02f, 0.02f, 0.35f * m.Progress));

            // Blazing meteor tail + glowing core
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

            // Ground shadow
            DrawCircle(p + new Vector2(3, 12), r * 0.78f, shadowCol);

            // Animated falling rain / snow / spore droplets under cloud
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

            // Fluffy layered pixel cloud puffs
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

    public static Color FromRgba(uint rgba) => new(
        ((rgba >> 24) & 0xFF) / 255f,
        ((rgba >> 16) & 0xFF) / 255f,
        ((rgba >> 8) & 0xFF) / 255f,
        (rgba & 0xFF) / 255f);
}
