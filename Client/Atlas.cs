using System;
using Cosmos.Core;
using Godot;

/// <summary>All camera coordinates and illustrative sizes live here. The map only reads the world.</summary>
public partial class Atlas : Control
{
    public event Action<int>? BodyPicked;
    public event Action<int>? RegionPicked;
    public event Action<bool>? FollowingChanged;
    public bool Following { get; private set; }

    private World _world = null!;
    private Preview? _preview;
    private bool _biosphere;
    private bool _surface, _resources, _dragging;
    private int _body, _region, _hover = -1;
    private float _zoom = 1;
    private Vector2 _pan, _pressedAt, _originalPan;
    private readonly Rect2[] _labels = new Rect2[5];
    private readonly Sphere?[] _spheres = new Sphere?[5];
    private readonly ImageTexture?[] _terrain = new ImageTexture?[4];
    private ImageTexture? _sky, _halo;
    private static readonly Color Ink = new("08121f"), Cyan = new("68e1cd"), Amber = new("f3bf75");
    private static readonly Color Paper = new("e5f2ff"), Muted = new("99b5cf");
    private static readonly Color[] Aura = { new("ff993b"), new("e38e57"), new("50bfff"), new("94eaff"), new("cddeeb") };
    private static readonly float[] Radii = { 34, 16, 25, 20, 8 };
    private const float Flatten = 0.72f, Tilt = -0.175f;

    public override void _Ready()
    {
        SetProcess(false);
        ClipContents = true;
        MouseFilter = MouseFilterEnum.Stop;
        TextureFilter = TextureFilterEnum.Linear;
        MouseExited += () => { _hover = -1; _hoverEvent = -1; QueueRedraw(); };
        Resized += () => { PlaceActions(); QueueRedraw(); };
    }

    public void Refresh(World world, int bodyId, bool surface, int regionIndex, bool resources, Preview? preview,
        bool civilization = false, YearReport? report = null, bool settled = false, int focusCiv = 0, bool biosphere = false)
    {
        if (surface != _surface || !ReferenceEquals(world, _world) || preview is { IsAid: true } or { IsSignal: true })
        {
            _dragging = false;
            _hover = -1;
            MouseDefaultCursorShape = CursorShape.Arrow;
        }
        if (!ReferenceEquals(world, _world) || !surface || bodyId != _body || regionIndex != _region ||
            preview != null || settled || !Visible) EndIntervention();
        _biosphere = biosphere;
        _world = world;
        _body = bodyId;
        _surface = surface && bodyId is >= 1 and <= 3;
        _region = regionIndex;
        _resources = resources;
        _preview = preview;
        RefreshSociety(civilization, report, settled, focusCiv);
        RefreshMemories();
        QueueRedraw();
    }

    public void SetFollowing(bool enabled)
    {
        if (enabled == Following) return;
        if (!enabled) _pan = CameraOffset();
        Following = enabled;
        FollowingChanged?.Invoke(enabled);
        QueueRedraw();
    }

    public void ResetView()
    {
        SetFollowing(false);
        _zoom = 1;
        _pan = Vector2.Zero;
        _dragging = false;
        QueueRedraw();
    }

    private float ScaleUnit => Math.Clamp(Math.Min(Size.X / 720, Size.Y / 532), .82f, 1.45f);
    private float OrbitScale
    {
        get
        {
            float outer = Math.Max(1.55f, (float)_world.Bodies[3].Radius);
            if (_preview is { IsOrbit: true, TargetId: 3 }) outer = Math.Max(outer, (float)_preview.Value);
            return Math.Min((Size.X - 80) / 2, (Size.Y - 104) / 1.48f) * _zoom / outer;
        }
    }
    private float Disc(int id) => Radii[id] * ScaleUnit * MathF.Pow(_zoom, .55f);
    private float MoonScale => 71 * ScaleUnit * MathF.Pow(_zoom, .68f);
    private static Vector2 Project(Vector2 point) => new Vector2(point.X, point.Y * Flatten).Rotated(Tilt);

    private Vector2 Relative(int id, Preview? preview = null)
    {
        var position = _world.Position(id, preview);
        var local = new Vector2((float)position.X, (float)position.Y);
        if (id != 4) return Project(local) * OrbitScale;
        // The lunar orbit is enlarged separately, but its direction still comes from the core.
        var planet = _world.Position(2, preview);
        var parent = new Vector2((float)planet.X, (float)planet.Y);
        return Project(parent) * OrbitScale + Project((local - parent).Normalized()) * MoonScale;
    }

    private Vector2 CameraOffset() => Following ? -Relative(_body, _preview) : _pan;
    private Vector2 Origin => Size * .5f + CameraOffset();
    public Vector2 BodyPoint(int id) => Origin + Relative(id, _preview);
    private Rect2 MapBounds => new(22, 48, Size.X - 44, Size.Y - 92);
    private Rect2 Cell(int id)
    {
        var map = MapBounds;
        var cell = map.Size / new Vector2(4, 3);
        return new(map.Position + new Vector2(id % 4, id / 4) * cell, cell);
    }

    public Vector2 RegionPoint(int id) => _civilization
        ? Cell(id).GetCenter() + Vector2.Down * (Cell(id).Size.Y * .5f - 23)
        : Cell(id).GetCenter();

    private int Hit(Vector2 p)
    {
        if (_surface)
        {
            for (int i = 0; i < 12; i++)
                if (Cell(i).HasPoint(p)) return i;
            return -1;
        }
        int relay = HitRelay(p);
        if (relay > 0) return 5 + relay;
        int nearest = -1;
        float distance = float.MaxValue;
        for (int i = 0; i < 5; i++)
        {
            var d = BodyPoint(i).DistanceTo(p);
            if (d < Math.Max(14, Disc(i) + 5) && d < distance) (nearest, distance) = (i, d);
        }
        if (nearest >= 0) return nearest;
        for (int i = 0; i < 5; i++)
            if (_labels[i].HasPoint(p)) return i;
        return -1;
    }

    public override void _GuiInput(InputEvent e)
    {
        if (_world is null) return;
        if ((LocalPreview || _preview is { IsSeed: true } or { IsInspire: true }) && e is InputEventMouse) { AcceptEvent(); return; }
        if (e is InputEventMouseMotion motion)
        {
            if (_dragging && !_surface && motion.Position.DistanceTo(_pressedAt) > 3)
            {
                SetFollowing(false);
                _pan = _originalPan + motion.Position - _pressedAt;
                _hover = -1;
                MouseDefaultCursorShape = CursorShape.Drag;
                QueueRedraw();
                return;
            }
            long eventId = HitAction(motion.Position);
            int hit = eventId < 0 ? Hit(motion.Position) : -1;
            MouseDefaultCursorShape = hit >= 0 || eventId >= 0 ? CursorShape.PointingHand : CursorShape.Arrow;
            if (_hover != hit || eventId != _hoverEvent) { _hover = hit; _hoverEvent = eventId; QueueRedraw(); }
            return;
        }
        if (e is not InputEventMouseButton mouse) return;
        if (mouse.ButtonIndex is MouseButton.WheelDown or MouseButton.WheelUp && mouse.Pressed && !_surface)
        {
            float old = _zoom;
            _zoom = Math.Clamp(old * (mouse.ButtonIndex == MouseButton.WheelUp ? 1.15f : 1 / 1.15f), .52f, 4.5f);
            if (!Following) _pan += (mouse.Position - Origin) * (1 - _zoom / old);
            QueueRedraw();
            AcceptEvent();
            return;
        }
        if (mouse.ButtonIndex is not (MouseButton.Left or MouseButton.Middle or MouseButton.Right)) return;
        _dragging = mouse.Pressed && !_surface;
        if (mouse.Pressed)
        {
            _pressedAt = mouse.Position;
            _originalPan = CameraOffset();
            long eventId = HitAction(mouse.Position);
            if (eventId >= 0 && mouse.ButtonIndex == MouseButton.Left)
            {
                EventPicked?.Invoke(eventId);
                AcceptEvent();
                return;
            }
            var hit = Hit(mouse.Position);
            if (hit >= 0 && mouse.ButtonIndex == MouseButton.Left)
            {
                if (_surface) RegionPicked?.Invoke(hit);
                else if (hit > 5) RelayPicked?.Invoke(hit - 5);
                else
                {
                    BodyPicked?.Invoke(hit);
                    if (mouse.DoubleClick) SetFollowing(true);
                }
            }
        }
        else MouseDefaultCursorShape = Hit(mouse.Position) >= 0 ? CursorShape.PointingHand : CursorShape.Arrow;
        AcceptEvent();
    }

    private float TextWidth(string value, int size) =>
        GetThemeDefaultFont().GetStringSize(value, fontSize: Main.AccessSize(size)).X;

    private void Text(string value, Vector2 center, int size, Color color,
        HorizontalAlignment alignment = HorizontalAlignment.Center, float max = float.MaxValue)
    {
        var font = GetThemeDefaultFont();
        size = Main.AccessSize(size);
        float length = font.GetStringSize(value, HorizontalAlignment.Left, -1, size).X;
        while (length > max && size > 12)
            length = font.GetStringSize(value, HorizontalAlignment.Left, -1, --size).X;
        float x = center.X - length * (alignment == HorizontalAlignment.Center ? .5f : alignment == HorizontalAlignment.Right ? 1 : 0);
        var pos = new Vector2(x, center.Y + (font.GetAscent(size) - font.GetDescent(size)) * .5f).Round();
        DrawString(font, pos + Vector2.Down * 1.5f, value, HorizontalAlignment.Left, -1, size, new Color("030914"));
        DrawString(font, pos, value, HorizontalAlignment.Left, -1, size, color);
    }

    private void Glow(Vector2 p, float r, Color color)
    {
        _halo ??= Pixels(192, 192, (x, y) =>
        {
            float radial = MathF.Sqrt(Square(x * 2 - 1) + Square(y * 2 - 1));
            return new Color(1, 1, 1, MathF.Pow(Math.Max(0, 1 - radial), 2.7f));
        });
        DrawTextureRect(_halo, new Rect2(p - Vector2.One * r, Vector2.One * (2 * r)), false, color);
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), Ink);
        if (_world is null || Size.X < 120 || Size.Y < 140) return;
        if (!_surface) DrawSystem();
        else if (LocalPreview) DrawLocalPreview(_preview!);
        else
        {
            DrawSurface();
            DrawMemoryMarkers();
            if (_feedback != null) DrawLocalResult(_feedback);
        }
    }

    // Bake haze and individual stars together. A moving system still needs only one draw for the sky.
    private static ImageTexture MakeSky()
    {
        Color dark = new("050d19"), blue = new("152d49"), gasTint = new("275e80"), violet = new("222037");
        using var sky = MakeImage(480, 320, (u, v) =>
        {
            float haze = Fractal(u * 5 + 19, v * 5, 5);
            float ribbon = .7f - u * .45f + (haze - .5f) * .59f;
            float gas = MathF.Exp(-Square((v - ribbon) * 4.6f)) * haze * haze;
            float dust = Fractal(u * 12, v * 10 + 36, 5);
            return dark.Lerp(blue, dust * .48f)
                .Lerp(gasTint, gas * 1.35f).Lerp(violet, Math.Clamp((v - u - .12f) * .6f, 0, .62f));
        });
        const int width = 1200, height = 800;
        sky.Resize(width, height, Image.Interpolation.Bilinear);
        // Local visual seed, never shared with the clock or the simulation.
        var random = new Random(743);
        Color cool = new("c7dfff"), warm = new("ffe5bf");
        for (int i = 0; i < 880; i++)
        {
            float size = MathF.Pow(random.NextSingle(), 8);
            var tint = random.NextSingle() < .13f ? warm : cool;
            float alpha = .23f + random.NextSingle() * .20f + size * .53f;
            int cx = random.Next(width), cy = random.Next(height);
            int spread = size > .87f ? 10 : 2;
            for (int y = Math.Max(0, cy - spread); y <= Math.Min(height - 1, cy + spread); y++)
            for (int x = Math.Max(0, cx - spread); x <= Math.Min(width - 1, cx + spread); x++)
            {
                float d = MathF.Sqrt(Square(x - cx) + Square(y - cy));
                float amount = Math.Clamp(1.2f + size * 1.6f - d, 0, 1);
                if (spread > 2) amount += (x == cx || y == cy ? .52f : .24f) * Square(Math.Max(0, 1 - d / spread));
                if (amount > .01f) sky.SetPixel(x, y, sky.GetPixel(x, y).Lerp(tint, Math.Min(1, amount * alpha)));
            }
        }
        return ImageTexture.CreateFromImage(sky);
    }

    private void DrawSystem()
    {
        _sky ??= MakeSky();
        DrawTextureRect(_sky, new Rect2(Vector2.Zero, Size), false);
        var origin = Origin;
        for (int id = 1; id <= 3; id++)
        {
            bool focused = _body == id || (_body == 4 && id == 2);
            bool editing = _preview is { IsOrbit: true } && _preview.TargetId == id;
            float r = (float)_world.Bodies[id].Radius * OrbitScale;
            Orbit(origin, r, editing ? new Color(Amber, .78f) : focused ? new(Cyan, .57f) : new("526e89"), false);
            if (!editing) continue;
            Orbit(origin, (float)_preview!.Value * OrbitScale, Cyan, true);
            var before = origin + Relative(id);
            var after = BodyPoint(id);
            if (before.DistanceTo(after) > 1)
            {
                DrawDashedLine(before, after, Amber, 1.3f, 4);
                DrawArc(before, Disc(id), 0, Mathf.Tau, 60, new(Amber, .9f), 1.25f, true);
            }
        }
        Orbit(BodyPoint(2), MoonScale, new Color(Paper, .34f), true, true);
        // Draw the selected object last so even a close approach has a reliable target.
        for (int i = 0; i <= 4; i++) if (i != _body) DrawBody(i);
        DrawBody(_body);
        Array.Clear(_labels);
        DrawName(_body);
        for (int i = 0; i <= 4; i++) if (i != _body) DrawName(i);
        DrawRelays();

        if (_preview is { IsOrbit: true })
        {
            DrawLine(new(20, 24), new(49, 24), Amber, 2, true);
            Text($"原轨道  {_preview.OldValue:0.00}", new(58, 24), 14, Amber, HorizontalAlignment.Left);
            DrawDashedLine(new(189, 24), new(222, 24), Cyan, 2, 5);
            Text($"预览  {_preview.Value:0.00}", new(230, 24), 14, Cyan, HorizontalAlignment.Left);
        }
        else if (_body == 4)
        {
            var moon = _world.Position(4, _preview);
            var planet = _world.Position(2, _preview);
            Vector2 toSun = new((float)-moon.X, (float)-moon.Y);
            Vector2 toPlanet = new((float)(planet.X - moon.X), (float)(planet.Y - moon.Y));
            float fraction = .5f + .5f * toSun.Normalized().Dot(toPlanet.Normalized());
            Text($"岬海所见  ·  月面照亮 {Math.Clamp(fraction, 0, 1):0%}", new(20, 25), 14, Paper, HorizontalAlignment.Left);
        }
        var bar = new Vector2(21, Size.Y - 25);
        float unit = _zoom > 2 ? .1f : .25f;
        var end = bar + Vector2.Right * (unit * OrbitScale);
        DrawLine(bar, end, Muted);
        foreach (var tick in new[] { bar, end }) DrawLine(tick + Vector2.Up * 3, tick - Vector2.Up * 3, Muted);
        Text($"{unit:0.##}  ·  {_zoom:0.00}×", end + Vector2.Right * 10, 13, Muted, HorizontalAlignment.Left);
        Text("轨道示意  ·  天体与月距已放大", new(Size.X - 20, Size.Y - 25), 13, Muted, HorizontalAlignment.Right);
    }

    private void Orbit(Vector2 center, float radius, Color color, bool dashed, bool lunar = false)
    {
        int steps = Math.Clamp((int)(radius * .62f), 96, 448);
        var points = new Vector2[steps + 1];
        for (int i = 0; i <= steps; i++)
            points[i] = center + Project(Vector2.FromAngle(Mathf.Tau * i / steps) * radius);
        if (dashed)
        {
            for (int i = 0; i < steps; i += 2)
                DrawLine(points[i], points[i + 1], color, lunar ? 1f : 2, true);
        }
        else
        {
            DrawPolyline(points, color, 1.15f, true);
            for (int i = 0; i < 24; i++)
            {
                var unit = Project(Vector2.FromAngle(Mathf.Tau * i / 24));
                float len = i % 6 == 0 ? 4 : 2;
                DrawLine(center + unit * (radius - len), center + unit * (radius + len), color, 1, true);
            }
        }
    }

    private int TownMask(int body)
    {
        int mask = 0;
        foreach (var site in _world.Settlements)
            if (site.PlanetId == body && site.Population > 0) mask |= 1 << site.RegionId;
        return mask;
    }

    private Sphere? _portrait, _tidePortrait, _ashPortrait;
    public Texture2D TidePortrait() => (_tidePortrait ??= new Sphere(3, 288)).Lit(new Vector2(-.92f, .58f), 1.12f, 0);
    public Texture2D Portrait(int planet) => planet switch
    {
        2 => PlanetPortrait(), 3 => TidePortrait(),
        _ => (_ashPortrait ??= new Sphere(1, 256)).Lit(new Vector2(-.82f, -.49f), 1.14f, 0)
    };
    public Texture2D PlanetPortrait() => (_portrait ??= new Sphere(2, 384)).Lit(new Vector2(-.90f, .32f), 1.13f, 0);
    public Texture2D Starfield() => _sky ??= MakeSky();

    private void DrawBody(int id)
    {
        var point = BodyPoint(id);
        var r = Disc(id);
        if (!new Rect2(Vector2.Zero, Size).Grow(r * 5).HasPoint(point)) return;
        var light = (Origin - point).Normalized();
        // The satellite uses its true world position for illumination, not the exaggerated offset.
        var real = _world.Position(id, _preview);
        if (id == 4) light = -Project(new((float)real.X, (float)real.Y)).Normalized();
        var intensity = (float)((_preview is { IsLight: true } ? _preview.Value : _world.Luminosity) * _world.NaturalFactor);
        if (id == 0)
        {
            Glow(point, r * (4.8f + intensity), new(Aura[0], Math.Clamp(.56f * intensity, .2f, .92f)));
            Glow(point, r * 2.3f, new("ffbd57"));
            DrawArc(point, r * 1.04f, 0, Mathf.Tau, 112, new("ffce72"), 1.4f, true);
        }
        else Glow(point, r * 2.0f, new(Aura[id], .44f));
        _spheres[id] ??= new Sphere(id);
        var texture = _spheres[id]!.Lit(light, intensity, TownMask(id));
        DrawTextureRect(texture, new Rect2(point - Vector2.One * r, Vector2.One * (2 * r)), false);
        if (_hover != id && _body != id) return;
        float ring = r + 8;
        var accent = _body == id ? Cyan : Paper;
        DrawArc(point, ring, 0, Mathf.Tau, 112, new(accent, .35f), 1, true);
        for (int i = 0; i < 4; i++)
        {
            float angle = i * Mathf.Pi * .5f + Mathf.Pi * .25f;
            DrawArc(point, ring, angle - .27f, angle + .27f, 15, accent, 2.4f, true);
        }
    }

    private void DrawName(int id)
    {
        var point = BodyPoint(id);
        if (!new Rect2(Vector2.Zero, Size).HasPoint(point)) return;
        bool active = id == _body;
        var label = _world.Bodies[id].Name;
        int size = active ? 18 : id == 4 ? 14 : 16;
        var box = new Vector2(TextWidth(label, size) + 16, Main.AccessSize(size) + 10);
        float edge = Disc(id) + 12;
        var dirs = new[] { Vector2.Down, Vector2.Up, Vector2.Right, Vector2.Left, new(1, 1), new(-1, 1), new(1, -1), new(-1, -1) };
        var allowed = new Rect2(6, _preview is { IsOrbit: true } ? 39 : 5, Size.X - 12,
            Size.Y - (_preview is { IsOrbit: true } ? 77 : 43));
        Rect2 rect = default;
        foreach (var d in dirs)
        {
            var pos = point + d.Normalized() * edge + d * box * .5f - box * .5f;
            var candidate = new Rect2(pos.Round(), box);
            if (!allowed.Encloses(candidate)) continue;
            bool fits = true;
            for (int j = 0; j < 5; j++)
            {
                if (j == id) continue;
                if (candidate.Grow(Disc(j) + 9).HasPoint(BodyPoint(j)) ||
                    (_labels[j].HasArea() && _labels[j].Intersects(candidate))) { fits = false; break; }
            }
            if (fits) { rect = candidate; break; }
        }
        if (!rect.HasArea()) return;
        _labels[id] = rect;
        var color = active ? Cyan : id == 0 ? new Color("ffdb99") : Paper;
        DrawRect(rect, active ? new Color("10303cde") : new("08121fc9"));
        if (active) DrawRect(new(rect.Position, new(2, rect.Size.Y)), Cyan);
        Text(label, rect.GetCenter(), size, color);
    }

    private void DrawSurface()
    {
        var map = MapBounds;
        _terrain[_body] ??= MakeTerrain(_body);
        DrawTextureRect(_terrain[_body]!, map, false);
        DrawRect(map, new Color("07122116"));
        if (_biosphere) { DrawBiosphere(map); DrawWorksite(); DrawExchange(_world.Reports.Count == 0 ? null : _world.Reports[^1]); return; }
        if (_civilization)
        {
            DrawSociety();
            DrawExchange(_report);
            return;
        }
        var regions = _world.Regions(_body);
        bool predicted = _preview is { IsLight: true } || _preview is { IsOrbit: true } && _preview.TargetId == _body;
        for (int i = 0; i < 12; i++)
        {
            var c = _world.Climate(_body, i, _preview);
            Color layer = _resources
                ? new(Amber, .19f * c.Harvest / 130)
                : c.Cold ? new Color("75c3ff31") : c.Temperature > 30 ? new("f374592c") : new("8ce2ae10");
            DrawRect(Cell(i), layer);
        }

        DrawIce(null, Paper, !predicted);
        if (predicted) DrawIce(_preview, Cyan, true);

        DrawLine(new(22, 25), new(51, 25), Paper, 1.7f, true);
        Text("北部冰线示意", new(61, 25), 14, Paper, HorizontalAlignment.Left);
        if (predicted)
        {
            DrawDashedLine(new(185, 25), new(218, 25), Cyan, 2, 5);
            Text("调整后", new(226, 25), 14, Cyan, HorizontalAlignment.Left);
        }
        string metricName = _resources ? "农地估产  /  粮" : "区域温标";
        Text((predicted ? "预览  ·  " : "") + metricName, new(map.End.X, 25), 14, predicted ? Cyan : Muted, HorizontalAlignment.Right);
        DrawGrid(map);
        for (int i = 0; i < 12; i++)
        {
            var rect = Cell(i);
            var climate = _world.Climate(_body, i, _preview);
            bool farm = (_cityMask & 1 << i) != 0;
            bool selected = _region == i;
            if (selected || _hover == i)
            {
                DrawRect(rect, new Color(selected ? Cyan : Paper, .08f));
                DrawRect(rect.Grow(-1.5f), selected ? Cyan : new Color(Paper, .73f), false, selected ? 2.5f : 1.4f);
            }
            if (farm) Town(TownAnchor(i, 0), i);
            var textColor = selected ? Cyan : farm ? Amber : Paper;
            var label = regions[i].Name;
            var value = _resources ? climate.Harvest.ToString() : $"{climate.Temperature:0.0}";
            var metric = predicted ? Cyan : _resources ? Amber : climate.Cold ? new Color("acdbff")
                : climate.Temperature > 30 ? new("ffbb8f") : Paper;
            var plate = new Rect2(rect.Position.X + 8, rect.End.Y - 39, rect.Size.X - 16, 30);
            DrawRect(plate, selected ? new Color("092631ee") : new Color("071520d9"));
            int fontSize = Math.Clamp((int)(rect.Size.X / 9), 13, 17);
            if (predicted && farm)
            {
                var before = _world.Climate(_body, i);
                string baseline = _resources ? before.Harvest.ToString() : $"{before.Temperature:0.0}";
                string pair = $"{baseline} → {value}";
                float available = plate.Size.X - 22 - TextWidth(label, fontSize);
                if (TextWidth(pair, fontSize) <= available)
                    value = pair;
            }
            Text(label, plate.Position + new Vector2(8, 15), fontSize, textColor, HorizontalAlignment.Left);
            Text(value, plate.End - new Vector2(8, 15), fontSize, metric, HorizontalAlignment.Right,
                plate.Size.X - 22 - TextWidth(label, fontSize));
        }
        Text("同纬度首尾相接  ·  南北相邻", new(map.Position.X, Size.Y - 22), 13, Muted, HorizontalAlignment.Left);
        bool inhabited = _cityMask != 0;
        Text(inhabited ? "琥珀灯火  /  聚落" : "无聚落", new(map.End.X, Size.Y - 22), 13, inhabited ? Amber : Muted, HorizontalAlignment.Right);
    }

    private void DrawGrid(Rect2 map)
    {
        for (int i = 1; i < 4; i++)
        {
            Vector2 p = map.Position + new Vector2(map.Size.X * i / 4, 0);
            DrawDashedLine(p, p + Vector2.Down * map.Size.Y, new(Paper, .47f), 1.1f, 5);
        }
        for (int i = 1; i < 3; i++)
        {
            Vector2 p = map.Position + new Vector2(0, map.Size.Y * i / 3);
            DrawDashedLine(p, p + Vector2.Right * map.Size.X, new(Paper, .47f), 1.1f, 5);
        }
        DrawRect(map, new Color(Muted, .65f), false, 1);
    }

    private void Town(Vector2 center, int id)
    {
        Glow(center, 33, new(Amber, .76f));
        for (int j = 0; j < 17; j++)
        {
            float t = (j + id * 6) * 2.4f;
            var p = center + Vector2.FromAngle(t) * MathF.Sqrt(j) * new Vector2(4.3f, 2.8f);
            DrawRect(new Rect2(p.Round(), new Vector2(2.6f, 2)), Amber);
        }
        DrawCircle(center, 7, Ink, true, -1, true);
        DrawCircle(center, 5, Amber, false, 1.6f, true);
        DrawCircle(center, 2.2f, Paper, true, -1, true);
    }

    // A temperature overlay, not another climate rule. Interpolate the four northern samples
    // cyclically so that the western and eastern edges meet at exactly the same latitude.
    private void DrawIce(Preview? preview, Color color, bool fill)
    {
        var heights = new float[4];
        float max = 0;
        for (int i = 0; i < heights.Length; i++)
        {
            var temp = (float)_world.Climate(_body, i, preview).Temperature;
            heights[i] = Math.Clamp((10 - temp) * .026f, 0, .68f);
            max = Math.Max(max, heights[i]);
        }
        if (max == 0) return;
        var map = MapBounds;
        const int count = 112;
        var edge = new Vector2[count + 1];
        for (int i = 0; i <= count; i++)
        {
            float u = (float)i / count;
            float x = 4 * u + 3.5f;
            int left = (int)x;
            float t = x - left;
            float ice = Mathf.Lerp(heights[left % 4], heights[(left + 1) % 4], t * t * (3 - 2 * t));
            float y = ice * map.Size.Y + Math.Min(1, ice * 25) * (Noise(u * 34, 6.28f) - .5f) * 15;
            edge[i] = map.Position + new Vector2(u * map.Size.X, Math.Max(.4f, y));
        }
        edge[count].Y = edge[0].Y;
        if (fill)
        {
            var poly = new Vector2[count + 3];
            edge.CopyTo(poly, 0);
            poly[^2] = new(map.End.X, map.Position.Y);
            poly[^1] = map.Position;
            DrawColoredPolygon(poly, new Color("caecff58"));
        }
        if (preview == null) DrawPolyline(edge, color, 1.7f, true);
        else for (int i = 0; i < count; i += 2) DrawLine(edge[i], edge[i + 1], color, 2.5f, true);
    }

    // Procedural, client-only land relief. Cache a single texture per planet, independent of selection.
    private static ImageTexture MakeTerrain(int id)
    {
        const int w = 720, h = 420;
        var elevation = new float[w * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float u = (float)x / w, v = (float)y / h;
            float terrain = Fractal(u * 6 + 25 * id, v * 5, 7);
            if (id == 2)
            {
                // A sheltered bay, a high inland ridge and a river leading into the southern valley.
                float bay = MathF.Exp(-Square((u - .06f) / .13f) - Square((v - .08f) / .17f));
                float ridge = MathF.Exp(-Square((u - .36f) / .14f) - Square((v - .19f) / .14f));
                float river = .133f + .068f * v + .012f * MathF.Sin(37 * v) + .009f * Noise(0, v * 83);
                terrain += .047f + .14f * ridge - .37f * bay - .145f * MathF.Sin(9 * u + 1.9f * v + 2.3f);
                terrain -= .43f * MathF.Exp(-Square((u - river) * 214)) * Math.Clamp((.64f - v) * 8, 0, 1);
            }
            elevation[y * w + x] = terrain;
        }
        Color deep = id switch { 1 => new("311f26"), 2 => new("0e3452"), _ => new("142946") };
        Color shelf = id switch { 1 => new("914b36"), 2 => new("32778b"), _ => new("37698b") };
        Color beach = id switch { 1 => new("c78352"), 2 => new("a8af88"), _ => new("a5c7d3") };
        Color valley = id switch { 1 => new("925236"), 2 => new("527d67"), _ => new("497897") };
        Color slope = id switch { 1 => new("68312c"), 2 => new("285352"), _ => new("31576c") };
        Color peak = id switch { 1 => new("d49561"), 2 => new("bfc9bf"), _ => new("d5f1ff") };
        return Pixels(w, h, (u, v) =>
        {
            int index = (int)(v * h) * w + (int)(u * w);
            float z = elevation[index];
            float slopeLight = elevation[Math.Max(0, index - 1 - w)] - elevation[Math.Min(w * h - 1, index + 1 + w)];
            var c = z switch
            {
                < .434f => deep.Lerp(shelf, Math.Clamp((z - .24f) * 4.7f, 0, 1)),
                < .45f => beach,
                < .58f => valley.Lerp(slope, (z - .45f) * 7.6f),
                _ => slope.Lerp(peak, Math.Clamp((z - .58f) * 3.85f, 0, 1))
            };
            float edge = z * 19;
            float contour = edge - MathF.Floor(edge) < .08f ? .92f : 1;
            float shade = Math.Clamp(.96f + slopeLight * (z > .45f ? 4.8f : .95f), .54f, 1.37f);
            float grain = .94f + .12f * Hash(index);
            return new Color(c * (shade * grain * contour), 1);
        });
    }

    private static float Square(float x) => x * x;

    private static float Hash(int n)
    {
        uint h = unchecked((uint)n * 1597334677U);
        h = unchecked((h ^ (h >> 16)) * 2246822519U);
        return ((h ^ (h >> 13)) & 0xffff) / 65535f;
    }

    private static float Noise(float x, float y)
    {
        int ix = (int)MathF.Floor(x), iy = (int)MathF.Floor(y);
        float u = x - ix, v = y - iy;
        u *= u * (3 - 2 * u);
        v *= v * (3 - 2 * v);
        int n = ix + iy * 1777;
        return Mathf.Lerp(Mathf.Lerp(Hash(n), Hash(n + 1), u), Mathf.Lerp(Hash(n + 1777), Hash(n + 1778), u), v);
    }

    private static float Fractal(float x, float y, int octaves)
    {
        float sum = 0, amplitude = .5f;
        for (int k = 0; k < octaves; k++)
        {
            sum += amplitude * Noise(x, y);
            (x, y) = (1.61f * x + 1.24f * y + 37, 1.61f * y - 1.24f * x + 19);
            amplitude *= .5f;
        }
        return sum;
    }

    private static ImageTexture Pixels(int w, int h, Func<float, float, Color> pixel)
    {
        using var image = MakeImage(w, h, pixel);
        return ImageTexture.CreateFromImage(image);
    }

    private static Image MakeImage(int w, int h, Func<float, float, Color> pixel)
    {
        var bytes = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
            WriteColor(bytes, y * w + x, pixel((x + .5f) / w, (y + .5f) / h));
        return Image.CreateFromData(w, h, false, Image.Format.Rgba8, bytes);
    }

    private static void WriteColor(byte[] bytes, int index, Color c)
    {
        int i = index * 4;
        bytes[i] = (byte)Math.Clamp(c.R * 255, 0, 255);
        bytes[i + 1] = (byte)Math.Clamp(c.G * 255, 0, 255);
        bytes[i + 2] = (byte)Math.Clamp(c.B * 255, 0, 255);
        bytes[i + 3] = (byte)Math.Clamp(c.A * 255, 0, 255);
    }

    // Bake the albedo only once. A directional light follows the star as the orbit advances.
    private sealed class Sphere
    {
        private readonly int _id, _size;
        private readonly Vector3[] _normal;
        private readonly Color[] _albedo;
        private readonly byte[] _data;
        private ImageTexture? _texture;
        private Vector2 _lastLight;
        private float _lastEnergy;
        private int _lastCities;

        public Sphere(int id, int resolution = 0)
        {
            _id = id;
            _size = resolution > 0 ? resolution : id switch { 0 => 160, 2 => 128, 4 => 56, _ => 96 };
            _data = new byte[_size * _size * 4];
            _normal = new Vector3[_size * _size];
            _albedo = new Color[_size * _size];
            for (int i = 0; i < _normal.Length; i++)
            {
                float x = (i % _size + .5f) * 2 / _size - 1;
                float y = (i / _size + .5f) * 2 / _size - 1;
                float z2 = 1 - x * x - y * y;
                if (z2 <= 0) continue;
                float z = MathF.Sqrt(z2);
                _normal[i] = new(x, y, z);
                float u = MathF.Atan2(x, z) + 8 * id, v = MathF.Asin(y);
                float n = Fractal(u * 3, v * 3, 6);
                _albedo[i] = id switch
                {
                    0 => new Color(1, .58f + .29f * z + .26f * n, .14f + .40f * z + .37f * n),
                    1 => new Color("a43f26").Lerp(new("ffca78"), .26f * Noise(u * 6, 12 * v + n * 2) + n),
                    2 => (n < .48f ? new Color("154487").Lerp(new("2cb9ce"), n * 1.57f) :
                        new Color("2e9c80").Lerp(new("e3da9d"), (n - .48f) * 2.9f))
                        .Lerp(Paper, Math.Clamp(3.1f * (Fractal(u * 4, v * 11 + n * 3, 5) - .53f)
                            + Math.Max(0, Math.Abs(y) - .73f) * 4, 0, 1)),
                    3 => new Color("467fa6").Lerp(new("e3f9ff"), Math.Clamp(n + .17f * MathF.Sin(v * 9 + n * 6), 0, 1)),
                    _ => new Color("686b7c").Lerp(new("f3eee2"), n)
                };
            }
        }

        public ImageTexture Lit(Vector2 light, float energy, int cities)
        {
            if (_texture is not null && light.DistanceSquaredTo(_lastLight) < .0001f &&
                Math.Abs(energy - _lastEnergy) < .001f && cities == _lastCities) return _texture;
            _lastLight = light;
            _lastEnergy = energy;
            _lastCities = cities;
            // The z component follows the same inclined orbital plane as the projected ellipses.
            var sun = new Vector3(light.X, light.Y, light.Rotated(-Tilt).Y * .84f).Normalized();
            for (int i = 0; i < _normal.Length; i++)
            {
                var n = _normal[i];
                if (n.Z == 0) continue;
                var c = _albedo[i];
                if (_id == 0) c *= .82f + energy * .23f;
                else
                {
                    float incidence = n.Dot(sun);
                    float direct = MathF.Sqrt(Math.Max(0, incidence)) * (.8f + energy * .31f);
                    float halo = Square(1 - n.Z) * (.46f + .28f * incidence);
                    c = c * (.13f + direct) + Aura[_id] * halo;
                    if (_id == 2 && incidence < .12f)
                    {
                        int x = i % _size - 30, y = i / _size - 37;
                        if (x >= 0 && y >= 0 && x / 23 < 4 && y / 26 < 3 &&
                            x % 23 is 0 or 2 && y % 26 is 0 or 2 or 5 &&
                            (cities & 1 << (y / 26 * 4 + x / 23)) != 0) c = Amber;
                    }
                }
                WriteColor(_data, i, new Color(c, Math.Min(1, n.Z * n.Z * _size * .32f)));
            }
            using var image = Image.CreateFromData(_size, _size, false, Image.Format.Rgba8, _data);
            if (_texture is null) _texture = ImageTexture.CreateFromImage(image);
            else _texture.Update(image);
            return _texture;
        }
    }
}
