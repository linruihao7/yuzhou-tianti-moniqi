using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Cosmos.Core.Sandbox;
using Godot;

namespace Cosmos.Client.Sandbox;

/// <summary>
/// Root Godot 4 entry scene for the WorldBox-style Cosmic Sandbox (Phase 1).
/// Connects the pure C# Cosmos.Core.Sandbox simulation with the dynamic pixel
/// terrain renderer, entity/VFX view, procedural SFX, and warm pixel Game UI.
/// </summary>
public sealed partial class SandboxMain : Control
{
    private const float S = SandboxTerrain.Sub;

    private readonly SandboxWorld _world = new();
    private readonly List<SandboxEvent> _eventBuf = new(64);
    private Node2D _worldRig = null!;
    private SandboxTerrain _terrain = null!;
    private SandboxWorldView _view = null!;
    private SandboxHud _hud = null!;
    private SandboxAudio _audio = null!;
    private Font _font = null!;

    private Vector2 _camCenter;
    private float _camZoom = 1.18f;
    private float _targetZoom = 1.18f;
    private float _clock;

    private bool _painting;
    private bool _panning;
    private bool _panMoved;
    private Vector2 _panStart;
    private Vector2 _lastPointer = new(-100, -100);
    private Vector2I _lastPaintTile = new(-999, -999);
    private int _seed = 20261215;

    private bool _automatedMode;
    private int _shotStep;
    private string _shotDir = "";

    public override void _Ready()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        GetWindow().MinSize = new Vector2I(960, 540);
        GetWindow().Title = "宇宙天体模拟器 · 创世沙盒";

        var sysFont = new SystemFont { FontNames = ["Microsoft YaHei UI", "Microsoft YaHei", "Noto Sans SC", "SimHei"] };
        var fallback = GD.Load<FontFile>("res://NotoSansSC-VF.ttf");
        if (fallback != null) sysFont.Fallbacks.Add(fallback);
        _font = sysFont;
        Theme = new Theme { DefaultFont = _font, DefaultFontSize = 15 };

        // Deep cozy ocean backdrop matching deep sea tone
        var bg = new ColorRect { Color = new Color("113c75"), MouseFilter = MouseFilterEnum.Ignore };
        bg.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(bg);

        _worldRig = new Node2D { Name = "WorldRig" };
        AddChild(_worldRig);

        _terrain = new SandboxTerrain { Name = "Terrain" };
        _worldRig.AddChild(_terrain);

        _view = new SandboxWorldView { Name = "WorldView", LabelFont = _font };
        _worldRig.AddChild(_view);

        _audio = new SandboxAudio { Name = "Audio" };
        AddChild(_audio);

        _hud = new SandboxHud
        {
            Name = "Hud",
            UiFont = _font,
            World = _world,
            WorldView = _view,
            WorldToScreen = WorldToScreen,
            MouseFilter = MouseFilterEnum.Pass,
            OnAction = HandleHudAction
        };
        _hud.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(_hud);

        GenerateWorld(_seed, MapTemplate.Continents, showWelcome: true);
        ResetCameraToFit();

        var args = OS.GetCmdlineUserArgs();
        if (args.Contains("--sandbox-verify"))
        {
            _automatedMode = true;
            RunHeadlessVerification();
            return;
        }

        int shotIdx = Array.IndexOf(args, "--sandbox-shots");
        if (shotIdx >= 0 && shotIdx + 1 < args.Length)
        {
            _automatedMode = true;
            _shotDir = args[shotIdx + 1];
            Directory.CreateDirectory(_shotDir);
            _hud.ShowWelcome = true;
            GD.Print("SANDBOX_SHOTS_START " + _shotDir);
        }
    }

    private void GenerateWorld(int seed, MapTemplate template, bool showWelcome = false)
    {
        _seed = seed;
        _world.Generate(seed, template, spawnStarterTribes: template != MapTemplate.BlankOcean);
        _world.Paused = false;
        _world.TimeScale = 1f;
        _terrain.Initialize(_world);
        _view.Bind(_world);
        _hud.InspectedSettlement = null;
        _hud.InspectedUnit = null;
        _hud.CameraFollowingUnit = false;
        _hud.ShowWelcome = showWelcome;
        _hud.ShowGeneratorPopup = false;
        _view.SelectedSettlementId = 0;
        _view.SelectedUnitId = 0;
    }

    private void ResetCameraToFit()
    {
        float mapW = _world.Width * S;
        float mapH = _world.Height * S;
        _camCenter = new Vector2(mapW * 0.5f, mapH * 0.5f);
        float zx = (Size.X - 40f) / mapW;
        float zy = (Size.Y - 120f) / mapH;
        _camZoom = _targetZoom = Math.Clamp(Math.Min(zx, zy) * 1.06f, 0.85f, 2.2f);
        ApplyCameraTransform();
    }

    public override void _Process(double delta)
    {
        float dt = Math.Min((float)delta, 0.05f);
        _clock += dt;

        if (_automatedMode && !string.IsNullOrEmpty(_shotDir))
        {
            AdvanceShotShowcase();
            return;
        }

        HandleKeyboardPan(dt);
        HandleContinuousBrush();

        _world.Step(dt);
        _eventBuf.Clear();
        if (_world.DrainEvents(_eventBuf) > 0)
            _view.ConsumeEvents(_eventBuf, _audio);

        // Follow pinned unit if active
        if (_hud.CameraFollowingUnit && _hud.InspectedUnit is { Alive: true } u)
        {
            var target = new Vector2(u.X * S, u.Y * S);
            _camCenter = _camCenter.Lerp(target, Math.Min(1f, dt * 8f));
        }
        else if (_hud.InspectedUnit is { Alive: false })
        {
            _hud.CameraFollowingUnit = false;
            _hud.InspectedUnit = null;
            _view.SelectedUnitId = 0;
        }

        if (_hud.InspectedSettlement is { Alive: false })
        {
            _hud.InspectedSettlement = null;
            _view.SelectedSettlementId = 0;
        }

        _camZoom = Mathf.Lerp(_camZoom, _targetZoom, Math.Min(1f, dt * 14f));
        _terrain.ShowTerritory = _hud.ShowTerritory;
        _terrain.DayNightCycle = _hud.DayNight;
        _terrain.Sync(_world, _clock);

        var meta = SandboxHud.GetMeta(_hud.SelectedPower);
        _view.BrushRadius = SandboxHud.BrushSizes[_hud.BrushSizeIndex];
        _view.IsInspectMode = _hud.InspectMode;
        _view.BrushCursorColor = meta.Accent;
        _view.ShowBrushCursor = !_hud.IsPointerOverUi(_lastPointer) && !_hud.ShowGeneratorPopup;
        _view.HoverTile = ScreenToTile(_lastPointer);
        _view.TickVisuals(dt);

        _hud.Tick(dt);
        ApplyCameraTransform();
    }

    private void ApplyCameraTransform()
    {
        float mapW = _world.Width * S;
        float mapH = _world.Height * S;
        _camCenter.X = Math.Clamp(_camCenter.X, -40f, mapW + 40f);
        _camCenter.Y = Math.Clamp(_camCenter.Y, -40f, mapH + 40f);

        Vector2 shake = Vector2.Zero;
        if (_view.ShakeIntensity > 0.05f)
        {
            shake = new Vector2(
                (float)(GD.Randf() * 2.0 - 1.0) * _view.ShakeIntensity,
                (float)(GD.Randf() * 2.0 - 1.0) * _view.ShakeIntensity);
        }

        _worldRig.Scale = Vector2.One * _camZoom;
        _worldRig.Position = (Size * 0.5f - _camCenter * _camZoom + shake).Round();
    }

    private Vector2 ScreenToTile(Vector2 screenPos)
    {
        Vector2 worldPx = (screenPos - Size * 0.5f) / _camZoom + _camCenter;
        return worldPx / S;
    }

    private Vector2 WorldToScreen(Vector2 worldPx) =>
        (worldPx - _camCenter) * _camZoom + Size * 0.5f;

    private void HandleKeyboardPan(float dt)
    {
        if (_hud.ShowGeneratorPopup) return;
        Vector2 dir = Vector2.Zero;
        if (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up)) dir.Y -= 1;
        if (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down)) dir.Y += 1;
        if (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left)) dir.X -= 1;
        if (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right)) dir.X += 1;
        if (dir != Vector2.Zero)
        {
            _hud.CameraFollowingUnit = false;
            _camCenter += dir.Normalized() * (340f / _camZoom) * dt;
        }
    }

    private void HandleContinuousBrush()
    {
        if (!_painting || _hud.InspectMode || _hud.ShowGeneratorPopup) return;
        if (_hud.IsPointerOverUi(_lastPointer)) return;

        var tf = ScreenToTile(_lastPointer);
        var tile = new Vector2I((int)MathF.Floor(tf.X), (int)MathF.Floor(tf.Y));
        if (!_world.InBounds(tile.X, tile.Y)) return;

        int radius = SandboxHud.BrushSizes[_hud.BrushSizeIndex];
        if (_lastPaintTile.X < 0)
        {
            ApplyPowerAt(tile.X, tile.Y, radius, continuation: false);
            _lastPaintTile = tile;
            return;
        }

        // Interpolate along fast mouse strokes so islands/rivers/forests paint smoothly
        int steps = Math.Max(1, Math.Max(Math.Abs(tile.X - _lastPaintTile.X), Math.Abs(tile.Y - _lastPaintTile.Y)));
        int stride = Math.Max(1, radius / 2);
        for (int i = stride; i <= steps; i += stride)
        {
            float t = i / (float)steps;
            int ix = (int)MathF.Round(Mathf.Lerp(_lastPaintTile.X, tile.X, t));
            int iy = (int)MathF.Round(Mathf.Lerp(_lastPaintTile.Y, tile.Y, t));
            ApplyPowerAt(ix, iy, radius, continuation: true);
        }
        if (tile == _lastPaintTile)
            ApplyPowerAt(tile.X, tile.Y, radius, continuation: true);

        _lastPaintTile = tile;
    }

    private void ApplyPowerAt(int tx, int ty, int radius, bool continuation)
    {
        var power = _hud.SelectedPower;
        var res = _world.ApplyBrush(power, tx, ty, radius, continuation);
        if (!res.Applied) return;

        switch (power)
        {
            case GodPower.RaiseLand:
            case GodPower.RaiseMountain:
            case GodPower.PaintGrass:
            case GodPower.PaintDesert:
            case GodPower.PlantForest:
            case GodPower.SprinkleOre:
            case GodPower.Demolish:
                _audio.Play(SandboxSfx.EarthBrush, 0.14f, 0.065);
                break;
            case GodPower.LowerLand:
            case GodPower.RainCloud:
            case GodPower.PaintSnow:
            case GodPower.ColdSnap:
                _audio.Play(SandboxSfx.WaterSplash, 0.12f, 0.09);
                break;
            case GodPower.PaintLava:
            case GodPower.Wildfire:
            case GodPower.HeatWave:
                _audio.Play(SandboxSfx.LavaSizzle, 0.14f, 0.1);
                break;
            case GodPower.SpawnHerbivore:
            case GodPower.SpawnPredator:
            case GodPower.SpawnSettlers:
            case GodPower.FertileBloom:
                _audio.Play(SandboxSfx.UiPop, 0.14f, 0.09);
                break;
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (_automatedMode) return;

        if (@event is InputEventMouseMotion mm)
        {
            _lastPointer = mm.Position;
            _hud.TrackPointer(_lastPointer);

            if (_panning)
            {
                if (mm.Position.DistanceTo(_panStart) > 5f) _panMoved = true;
                _hud.CameraFollowingUnit = false;
                _camCenter -= mm.Relative / _camZoom;
            }
            return;
        }

        if (@event is InputEventMouseButton mb)
        {
            _lastPointer = mb.Position;

            if (mb.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown && mb.Pressed)
            {
                if (_hud.IsPointerOverUi(mb.Position)) return;
                float oldZoom = _targetZoom;
                float factor = mb.ButtonIndex == MouseButton.WheelUp ? 1.18f : 1f / 1.18f;
                _targetZoom = Math.Clamp(_targetZoom * factor, 0.72f, 7.5f);
                // Keep world point under cursor stable while zooming
                Vector2 offsetFromCenter = mb.Position - Size * 0.5f;
                _camCenter += offsetFromCenter * (1f / oldZoom - 1f / _targetZoom);
                return;
            }

            if (mb.ButtonIndex == MouseButton.Right || mb.ButtonIndex == MouseButton.Middle)
            {
                if (mb.Pressed)
                {
                    _panning = true;
                    _panMoved = false;
                    _panStart = mb.Position;
                }
                else
                {
                    bool wasTap = _panning && !_panMoved && mb.ButtonIndex == MouseButton.Right;
                    _panning = false;
                    if (wasTap && !_hud.IsPointerOverUi(mb.Position))
                        InspectWorldAt(mb.Position);
                }
                return;
            }

            if (mb.ButtonIndex == MouseButton.Left)
            {
                if (!mb.Pressed)
                {
                    _painting = false;
                    _lastPaintTile = new(-999, -999);
                    return;
                }

                if (_hud.TryClickAt(mb.Position)) return;

                if (_hud.ShowWelcome)
                {
                    _hud.ShowWelcome = false;
                    _audio.Play(SandboxSfx.UiPop);
                }

                if (_hud.ShowGeneratorPopup)
                {
                    _hud.ShowGeneratorPopup = false;
                    return;
                }

                if (_hud.InspectMode)
                {
                    InspectWorldAt(mb.Position);
                    return;
                }

                _painting = true;
                _lastPaintTile = new(-999, -999);
                HandleContinuousBrush();
            }
        }
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (_automatedMode || @event is not InputEventKey { Pressed: true, Echo: false } k) return;

        switch (k.Keycode)
        {
            case Key.Space:
                HandleHudAction("act:pause");
                break;
            case Key.Key1: HandleHudAction("spd:0"); break;
            case Key.Key2: HandleHudAction("spd:1"); break;
            case Key.Key3: HandleHudAction("spd:2"); break;
            case Key.Key4: HandleHudAction("spd:3"); break;
            case Key.Bracketleft:
                _hud.BrushSizeIndex = Math.Max(0, _hud.BrushSizeIndex - 1);
                _audio.Play(SandboxSfx.UiClick);
                break;
            case Key.Bracketright:
                _hud.BrushSizeIndex = Math.Min(SandboxHud.BrushSizes.Length - 1, _hud.BrushSizeIndex + 1);
                _audio.Play(SandboxSfx.UiClick);
                break;
            case Key.Tab:
                _hud.HideChrome = !_hud.HideChrome;
                _audio.Play(SandboxSfx.UiClick);
                break;
            case Key.Escape:
                if (_hud.ShowGeneratorPopup) _hud.ShowGeneratorPopup = false;
                else if (_hud.ShowWelcome) _hud.ShowWelcome = false;
                else HandleHudAction("act:inspect");
                break;
            case Key.R:
                GenerateWorld((int)(Time.GetTicksMsec() & 0x7FFFFFFF), _world.Template, showWelcome: false);
                ResetCameraToFit();
                _hud.Toast("已生成全新随机星球！");
                _audio.Play(SandboxSfx.UiPop);
                break;
            case Key.F11:
                var win = GetWindow();
                win.Mode = win.Mode == Window.ModeEnum.Windowed ? Window.ModeEnum.Fullscreen : Window.ModeEnum.Windowed;
                break;
        }
    }

    private void InspectWorldAt(Vector2 screenPos)
    {
        var tf = ScreenToTile(screenPos);
        var u = _world.PickUnit(tf.X, tf.Y, 3.2f);
        if (u != null)
        {
            _hud.InspectedUnit = u;
            _hud.InspectedSettlement = null;
            _view.SelectedUnitId = u.Id;
            _view.SelectedSettlementId = u.SettlementId;
            _audio.Play(SandboxSfx.UiClick);
            return;
        }

        var s = _world.PickSettlement((int)MathF.Floor(tf.X), (int)MathF.Floor(tf.Y));
        if (s != null)
        {
            _hud.InspectedSettlement = s;
            _hud.InspectedUnit = null;
            _hud.CameraFollowingUnit = false;
            _view.SelectedSettlementId = s.Id;
            _view.SelectedUnitId = 0;
            _audio.Play(SandboxSfx.UiClick);
            return;
        }

        _hud.InspectedSettlement = null;
        _hud.InspectedUnit = null;
        _hud.CameraFollowingUnit = false;
        _view.SelectedSettlementId = 0;
        _view.SelectedUnitId = 0;
    }

    private void HandleHudAction(string id)
    {
        _audio.Play(SandboxSfx.UiClick);

        if (id.StartsWith("cat:"))
        {
            _hud.ActiveCategory = int.Parse(id[4..]);
            _hud.InspectMode = false;
            var first = SandboxHud.Powers.FirstOrDefault(p => p.Category == _hud.ActiveCategory);
            if (first != null) _hud.SelectedPower = first.Power;
            return;
        }
        if (id.StartsWith("pwr:"))
        {
            _hud.SelectedPower = (GodPower)int.Parse(id[4..]);
            _hud.InspectMode = false;
            _hud.ShowWelcome = false;
            return;
        }
        if (id.StartsWith("brush:"))
        {
            _hud.BrushSizeIndex = int.Parse(id[6..]);
            return;
        }
        if (id.StartsWith("spd:"))
        {
            int idx = int.Parse(id[4..]);
            _world.TimeScale = SandboxHud.SpeedPresets[idx];
            _world.Paused = false;
            return;
        }
        if (id.StartsWith("tpl:"))
        {
            var tpl = (MapTemplate)int.Parse(id[4..]);
            GenerateWorld(_seed + 17, tpl, showWelcome: true);
            ResetCameraToFit();
            return;
        }
        if (id.StartsWith("gen:"))
        {
            var tpl = (MapTemplate)int.Parse(id[4..]);
            GenerateWorld((int)(Time.GetTicksMsec() & 0x7FFFFFFF), tpl, showWelcome: false);
            ResetCameraToFit();
            _hud.Toast("新星球已诞生！拿起画笔自由改造吧");
            return;
        }

        switch (id)
        {
            case "act:start":
                _hud.ShowWelcome = false;
                _audio.Play(SandboxSfx.UiPop);
                _hud.Toast("点击底部图标选择上帝画笔，左键按住即可直接涂抹！");
                break;
            case "act:pause":
                _world.Paused = !_world.Paused;
                break;
            case "act:inspect":
                _hud.InspectMode = !_hud.InspectMode;
                break;
            case "act:territory":
                _hud.ShowTerritory = !_hud.ShowTerritory;
                break;
            case "act:daynight":
                _hud.DayNight = !_hud.DayNight;
                break;
            case "act:gen":
                _hud.ShowGeneratorPopup = !_hud.ShowGeneratorPopup;
                _hud.ShowWelcome = false;
                break;
            case "act:closegen":
                _hud.ShowGeneratorPopup = false;
                break;
            case "act:closecard":
                _hud.InspectedSettlement = null;
                _hud.InspectedUnit = null;
                _hud.CameraFollowingUnit = false;
                _view.SelectedSettlementId = 0;
                _view.SelectedUnitId = 0;
                break;
            case "act:follow":
                _hud.CameraFollowingUnit = !_hud.CameraFollowingUnit;
                break;
            case "act:centertribe":
                if (_hud.InspectedSettlement is { Alive: true } tr)
                {
                    _camCenter = new Vector2((tr.CenterX + 0.5f) * S, (tr.CenterY + 0.5f) * S);
                    _targetZoom = Math.Max(_targetZoom, 3.0f);
                }
                break;
            case "act:space":
                _hud.Toast("3D 自由星系创世与太空舰队将在阶段三无缝接入！", sciFi: true, duration: 3.4f);
                _audio.Play(SandboxSfx.Spark);
                break;
        }
    }

    private void RunHeadlessVerification()
    {
        GenerateWorld(20261215, MapTemplate.Continents, showWelcome: false);
        _world.ApplyBrush(GodPower.RaiseLand, 128, 80, 8, false);
        _world.ApplyBrush(GodPower.SpawnTribe, 128, 80, 3, false);
        _world.ApplyBrush(GodPower.Volcano, 150, 80, 4, false);
        _world.ApplyBrush(GodPower.Meteor, 100, 80, 5, false);
        _world.ApplyBrush(GodPower.RainCloud, 120, 75, 6, false);
        for (int i = 0; i < 60; i++)
        {
            _world.StepSimulation(0.1f);
            _eventBuf.Clear();
            _world.DrainEvents(_eventBuf);
            _view.ConsumeEvents(_eventBuf, _audio);
        }
        _terrain.Sync(_world, 3.0f);
        var st = _world.GetStats();
        GD.Print($"SANDBOX_CLIENT_OK tribes={st.ActiveTribes} humans={st.TotalHumans} buildings={st.TotalBuildings} volcanoes={st.ActiveVolcanoes} clouds={st.ActiveClouds}");
        GetTree().Quit(0);
    }

    private void AdvanceShotShowcase()
    {
        _shotStep++;
        if (_shotStep == 1)
        {
            GenerateWorld(20261215, MapTemplate.Continents, showWelcome: true);
            ResetCameraToFit();
            for (int i = 0; i < 30; i++) _world.StepSimulation(0.15f);
            _terrain.Sync(_world, 1.0f);
            _view.TickVisuals(0.05f);
            _hud.Tick(0.05f);
            ApplyCameraTransform();
            return;
        }
        if (_shotStep == 4)
        {
            SaveShot("01-开局与新UI.png");
            // Shot 2: Dismiss welcome, open Disaster tab, sculpt lava + volcano + obsidian reaction
            _hud.ShowWelcome = false;
            _hud.ActiveCategory = 4;
            _hud.SelectedPower = GodPower.Volcano;
            _hud.BrushSizeIndex = 2;
            var landPt = FindLandNear(140, 82);
            _world.ApplyBrush(GodPower.Volcano, landPt.X, landPt.Y, 5, false);
            _world.ApplyBrush(GodPower.PaintLava, landPt.X + 8, landPt.Y + 4, 4, false);
            _world.ApplyBrush(GodPower.LowerLand, landPt.X + 12, landPt.Y + 4, 4, false);
            _world.ApplyBrush(GodPower.PaintLava, landPt.X + 11, landPt.Y + 4, 3, false);
            for (int i = 0; i < 24; i++)
            {
                _world.StepSimulation(0.25f);
                _eventBuf.Clear();
                if (_world.DrainEvents(_eventBuf) > 0) _view.ConsumeEvents(_eventBuf, _audio);
                _view.TickVisuals(0.04f);
            }
            _camCenter = new Vector2((landPt.X + 4) * S, landPt.Y * S);
            _camZoom = _targetZoom = 2.6f;
            _terrain.Sync(_world, 3.0f);
            _hud.Tick(0.05f);
            ApplyCameraTransform();
            return;
        }
        if (_shotStep == 8)
        {
            SaveShot("02-火山岩浆与黑曜石.png");
            // Shot 3: Meteor strike + lightning + drifting raincloud
            _hud.ActiveCategory = 4;
            _hud.SelectedPower = GodPower.Meteor;
            var target = FindLandNear(92, 76);
            _world.ApplyBrush(GodPower.Meteor, target.X, target.Y, 6, false);
            for (int i = 0; i < 12; i++)
            {
                _world.StepSimulation(0.06f);
                _eventBuf.Clear();
                if (_world.DrainEvents(_eventBuf) > 0) _view.ConsumeEvents(_eventBuf, _audio);
                _view.TickVisuals(0.02f);
            }
            _world.ApplyBrush(GodPower.Lightning, target.X + 10, target.Y - 4, 3, false);
            _world.ApplyBrush(GodPower.RainCloud, target.X - 10, target.Y - 6, 7, false);
            _world.ApplyBrush(GodPower.Meteor, target.X + 16, target.Y + 8, 5, false);
            _world.StepSimulation(0.18f);
            _eventBuf.Clear();
            if (_world.DrainEvents(_eventBuf) > 0) _view.ConsumeEvents(_eventBuf, _audio);
            _view.TickVisuals(0.02f);
            _camCenter = new Vector2((target.X + 3) * S, target.Y * S);
            _camZoom = _targetZoom = 2.45f;
            _terrain.Sync(_world, 4.5f);
            _hud.Tick(0.05f);
            ApplyCameraTransform();
            return;
        }
        if (_shotStep == 12)
        {
            SaveShot("03-陨石雷电与雨云.png");
            // Shot 4: Cozy zoomed-in tribe village + parchment inspect card + Miracle tab
            _hud.ActiveCategory = 2;
            _hud.SelectedPower = GodPower.SpawnTribe;
            var tribe = _world.Settlements.FirstOrDefault(s => s.Alive);
            if (tribe == null)
            {
                var pt = FindLandNear(128, 80);
                _world.ApplyBrush(GodPower.SpawnTribe, pt.X, pt.Y, 3, false);
                tribe = _world.Settlements.FirstOrDefault(s => s.Alive);
            }
            if (tribe != null)
            {
                _world.ApplyBrush(GodPower.InspireSpark, tribe.CenterX, tribe.CenterY, 6, false);
                _world.ApplyBrush(GodPower.BlessUnit, tribe.CenterX, tribe.CenterY, 8, false);
                _world.ApplyBrush(GodPower.SpawnHerbivore, tribe.CenterX + 11, tribe.CenterY + 5, 4, false);
                for (int i = 0; i < 65; i++)
                {
                    _world.StepSimulation(0.25f);
                    _eventBuf.Clear();
                    if (_world.DrainEvents(_eventBuf) > 0) _view.ConsumeEvents(_eventBuf, _audio);
                    _view.TickVisuals(0.03f);
                }
                _hud.InspectedSettlement = tribe;
                _view.SelectedSettlementId = tribe.Id;
                _camCenter = new Vector2((tribe.CenterX + 4) * S, (tribe.CenterY + 1) * S);
                _camZoom = _targetZoom = 3.6f;
            }
            _terrain.Sync(_world, 8.0f);
            _hud.Tick(0.05f);
            ApplyCameraTransform();
            return;
        }
        if (_shotStep == 16)
        {
            SaveShot("04-部落近景与羊皮纸信息卡.png");
            GD.Print("SANDBOX_SHOTS_OK");
            GetTree().Quit(0);
        }
    }

    private Vector2I FindLandNear(int sx, int sy)
    {
        for (int r = 0; r < 60; r++)
        for (int dy = -r; dy <= r; dy++)
        for (int dx = -r; dx <= r; dx++)
        {
            int x = sx + dx, y = sy + dy;
            if (_world.InBounds(x, y) && _world.GetTile(x, y).IsWalkable)
                return new Vector2I(x, y);
        }
        return new Vector2I(sx, sy);
    }

    private void SaveShot(string fileName)
    {
        var img = GetViewport().GetTexture().GetImage();
        string full = Path.Combine(_shotDir, fileName);
        img.SavePng(full);
        GD.Print("SAVED_SHOT " + full);
    }
}
