using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Cosmos.Core.Sandbox;
using Godot;

namespace Cosmos.Client.Sandbox;

/// <summary>
/// Root Godot 4 entry scene for the WorldBox-style Cosmic Sandbox (Phase 2).
/// Connects the pure C# Cosmos.Core.Sandbox simulation with the dynamic pixel
/// terrain renderer, multi-kingdom war/ascension view, procedural SFX, and warm pixel Game UI.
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
        _view.OnGlobalAnnouncement = _hud.Announce;
        InitializeSpaceLayer();

        GenerateWorld(_seed, MapTemplate.Continents, showWelcome: true);
        ResetCameraToFit();

        var args = OS.GetCmdlineUserArgs();
        if (args.Contains("--sandbox-verify"))
        {
            _automatedMode = true;
            RunHeadlessVerification();
            return;
        }

        int demoIdx = Array.IndexOf(args, "--sandbox-demo");
        if (demoIdx >= 0 && demoIdx + 1 < args.Length)
        {
            _automatedMode = true;
            StartDemoClip(int.Parse(args[demoIdx + 1]));
            return;
        }

        int revIdx = Array.IndexOf(args, "--sandbox-3d-review");
        if (revIdx >= 0 && revIdx + 1 < args.Length)
        {
            _automatedMode = true;
            Start3DReviewShoot(args[revIdx + 1], soloMode: false);
            return;
        }

        int soloIdx = Array.IndexOf(args, "--sandbox-3d-solo");
        if (soloIdx >= 0 && soloIdx + 1 < args.Length)
        {
            _automatedMode = true;
            Start3DReviewShoot(args[soloIdx + 1], soloMode: true);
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
        _hud.ShowKingdomLedger = false;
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

        if (_automatedMode && _demoClip > 0)
        {
            AdvanceDemoClip();
            return;
        }

        if (_automatedMode && !string.IsNullOrEmpty(_review3DDir))
        {
            Advance3DReviewShoot();
            return;
        }

        if (_automatedMode && !string.IsNullOrEmpty(_shotDir))
        {
            AdvancePhase3ShotShowcase();
            return;
        }

        if (!_inSpaceMode)
        {
            HandleKeyboardPan(dt);
            HandleContinuousBrush();
        }

        _world.Step(dt);
        _eventBuf.Clear();
        if (_world.DrainEvents(_eventBuf) > 0)
            _view.ConsumeEvents(_eventBuf, _audio);

        StepSpaceLayer(dt);
        if (_inSpaceMode) return;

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
            case GodPower.SpawnArmy:
            case GodPower.TriggerWar:
                _audio.Play(SandboxSfx.WarHorn, 0.10f, 0.22);
                break;
            case GodPower.EnforcePeace:
                _audio.Play(SandboxSfx.PeaceChime, 0.10f, 0.22);
                break;
            case GodPower.InciteRebellion:
                _audio.Play(SandboxSfx.RebellionDrum, 0.10f, 0.22);
                break;
            case GodPower.RageCurse:
                _audio.Play(SandboxSfx.BattleClash, 0.12f, 0.12);
                break;
            case GodPower.SeedMechanical:
            case GodPower.SeedPsionic:
            case GodPower.SeedGenetic:
            case GodPower.SeedDigital:
            case GodPower.SeedEcological:
                _audio.Play(SandboxSfx.AscensionFanfare, 0.08f, 0.28);
                break;
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (_automatedMode) return;
        if (_inSpaceMode) { HandleSpaceInput(@event); return; }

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
                if (_inSpaceMode) _spaceHud.HideChrome = !_spaceHud.HideChrome;
                else _hud.HideChrome = !_hud.HideChrome;
                _audio.Play(SandboxSfx.UiClick);
                break;
            case Key.G:
                SetSpaceMode(!_inSpaceMode);
                break;
            case Key.H:
                if (_inSpaceMode) _spaceView.FocusBody(1, 24f);
                break;
            case Key.L:
                if (!_inSpaceMode) HandleHudAction("act:ledger");
                break;
            case Key.Escape:
                if (_inSpaceMode)
                {
                    if (_spaceHud.ShowPresetPopup) _spaceHud.ShowPresetPopup = false;
                    else HandleSpaceHudAction("sact:inspect");
                    break;
                }
                if (_hud.ShowGeneratorPopup) _hud.ShowGeneratorPopup = false;
                else if (_hud.ShowKingdomLedger) _hud.ShowKingdomLedger = false;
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
        if (id.StartsWith("dip:war:"))
        {
            ushort kid = ushort.Parse(id[8..]);
            var k = _world.GetKingdom(kid);
            var cap = _world.Settlements.FirstOrDefault(s => s.Alive && s.KingdomId == kid && s.IsCapital)
                ?? _world.Settlements.FirstOrDefault(s => s.Alive && s.KingdomId == kid);
            SandboxKingdom? target = null;
            float bestD = float.MaxValue;
            foreach (var other in _world.Kingdoms)
            {
                if (!other.Alive || other.Id == kid || _world.AreAtWar(kid, other.Id)) continue;
                var oCap = _world.Settlements.FirstOrDefault(s => s.Alive && s.KingdomId == other.Id);
                float d = cap != null && oCap != null
                    ? (cap.CenterX - oCap.CenterX) * (cap.CenterX - oCap.CenterX) + (cap.CenterY - oCap.CenterY) * (cap.CenterY - oCap.CenterY)
                    : other.Id;
                if (d < bestD) { bestD = d; target = other; }
            }
            if (k != null && target != null && _world.DeclareWar(kid, target.Id))
            {
                _audio.Play(SandboxSfx.WarHorn);
                _hud.Toast($"⚔ {k.Name} 已向 {target.Name} 宣战！");
            }
            else _hud.Toast("目前没有可宣战的新邻国");
            return;
        }
        if (id.StartsWith("dip:peace:"))
        {
            ushort kid = ushort.Parse(id[10..]);
            var enemies = _world.GetEnemies(kid).ToArray();
            int ended = 0;
            foreach (var eid in enemies)
                if (_world.MakePeace(kid, eid)) ended++;
            if (ended > 0)
            {
                _audio.Play(SandboxSfx.PeaceChime);
                _hud.Toast($"🕊 已强制终止 {ended} 场战争！");
            }
            else _hud.Toast("该王国目前处于和平状态");
            return;
        }
        if (id.StartsWith("dip:rebel:"))
        {
            ushort cid = ushort.Parse(id[10..]);
            if (_world.TriggerCityRebellion(cid))
            {
                _audio.Play(SandboxSfx.RebellionDrum);
                _hud.Toast("🔥 城池独立叛乱爆发，内战打响！");
            }
            else _hud.Toast("该城暂无法独立（需人口≥6或所属王国拥有多座城池）");
            return;
        }
        if (id.StartsWith("focusk:"))
        {
            ushort kid = ushort.Parse(id[7..]);
            var city = _world.Settlements.FirstOrDefault(s => s.Alive && s.KingdomId == kid && s.IsCapital)
                ?? _world.Settlements.FirstOrDefault(s => s.Alive && s.KingdomId == kid);
            if (city != null)
            {
                _camCenter = new Vector2((city.CenterX + 0.5f) * S, (city.CenterY + 0.5f) * S);
                _targetZoom = Math.Max(_targetZoom, 2.5f);
                _hud.InspectedSettlement = city;
                _hud.InspectedUnit = null;
                _hud.CameraFollowingUnit = false;
                _view.SelectedSettlementId = city.Id;
                _view.SelectedUnitId = 0;
                _hud.ShowKingdomLedger = false;
            }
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
            case "act:ledger":
                _hud.ShowKingdomLedger = !_hud.ShowKingdomLedger;
                if (_hud.ShowKingdomLedger)
                {
                    _hud.ShowWelcome = false;
                    _hud.ShowGeneratorPopup = false;
                }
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
                SetSpaceMode(true);
                break;
        }
    }

    private void RunHeadlessVerification()
    {
        GenerateWorld(20261215, MapTemplate.Continents, showWelcome: false);
        var p1 = FindLandNear(74, 72);
        var p2 = FindLandNear(182, 82);
        _world.ApplyBrush(GodPower.SpawnTribe, p1.X, p1.Y, 3, false);
        _world.ApplyBrush(GodPower.SpawnTribe, p2.X, p2.Y, 3, false);
        _world.ApplyBrush(GodPower.SeedMechanical, p1.X, p1.Y, 8, false);
        _world.ApplyBrush(GodPower.SeedPsionic, p2.X, p2.Y, 8, false);
        _world.ApplyBrush(GodPower.InspireSpark, p1.X, p1.Y, 8, false);
        _world.ApplyBrush(GodPower.SpawnArmy, p1.X, p1.Y, 6, false);
        _world.ApplyBrush(GodPower.SpawnArmy, p2.X, p2.Y, 6, false);
        _world.ApplyBrush(GodPower.TriggerWar, p1.X, p1.Y, 12, false);
        for (int i = 0; i < 80; i++)
        {
            _world.StepSimulation(0.15f);
            _eventBuf.Clear();
            _world.DrainEvents(_eventBuf);
            _view.ConsumeEvents(_eventBuf, _audio);
        }
        _terrain.Sync(_world, 3.0f);
        _space.Generate(20261215, StarSystemPreset.SingleStar);
        _spaceView.Bind(_space, _terrain);
        var home = _space.HomePlanet;
        if (home != null)
        {
            _space.ApplyPower(SpacePower.SpawnSpaceStation, home.X + 5f, 0f, home.Z + 5f, surface: _world);
            _space.ApplyPower(SpacePower.SpawnSpaceFleet, home.X - 5f, 0f, home.Z + 4f, surface: _world);
            _space.ApplyPower(SpacePower.OrbitalStrike, home.X, home.Y, home.Z, surface: _world);
        }
        var star = _space.Bodies.FirstOrDefault(b => b.Alive && b.Kind == CelestialKind.Star);
        if (star != null) _space.ApplyPower(SpacePower.BuildDysonRing, star.X, star.Y, star.Z, surface: _world);
        for (int i = 0; i < 40; i++)
        {
            _space.Step(0.15f, _world);
            _spaceEventBuf.Clear();
            _space.DrainEvents(_spaceEventBuf);
            _spaceView.ConsumeEvents(_spaceEventBuf, _audio);
        }
        _spaceView.Sync(0.05f);
        var st = _world.GetStats();
        var sp = _space.GetStats();
        SandboxSpriteBank.Instance.EnsureLoaded();
        if (SandboxSpriteBank.Instance.LoadedCount != SandboxSpriteBank.ExpectedCount)
        {
            GD.PushError($"Expected {SandboxSpriteBank.ExpectedCount} 2D pixel sprites, loaded {SandboxSpriteBank.Instance.LoadedCount}");
            GetTree().Quit(2);
            return;
        }
        GD.Print($"SANDBOX_CLIENT_OK sprites={SandboxSpriteBank.Instance.LoadedCount}/{SandboxSpriteBank.ExpectedCount} kingdoms={st.ActiveKingdoms} soldiers={st.TotalSoldiers} wars={st.ActiveWars} maxEra={st.MaxEra} bodies={sp.Bodies} fleets={sp.Fleets} stations={sp.Stations} dyson={sp.DysonRings}");
        GetTree().Quit(0);
    }

    private void StepShowcaseTicks(int count, float simDt = 0.20f, float visDt = 0.03f)
    {
        for (int i = 0; i < count; i++)
        {
            _world.StepSimulation(simDt);
            _eventBuf.Clear();
            if (_world.DrainEvents(_eventBuf) > 0) _view.ConsumeEvents(_eventBuf, _audio);
            _view.TickVisuals(visDt);
        }
    }

    private void AdvanceShotShowcase()
    {
        _shotStep++;
        if (_shotStep == 1)
        {
            // Shot 1: Multi-kingdom world overview + Kingdom Leaderboard + Kingdom Dock
            GenerateWorld(20261215, MapTemplate.Continents, showWelcome: false);
            ResetCameraToFit();

            // Seed two more kingdoms for a rich 4-kingdom geopolitical map across both continents
            var p3 = FindLandFarFromCities(64, 118, 22);
            var p4 = FindLandFarFromCities(190, 44, 22);
            _world.ApplyBrush(GodPower.SpawnTribe, p3.X, p3.Y, 3, false);
            _world.ApplyBrush(GodPower.SpawnTribe, p4.X, p4.Y, 3, false);

            var aliveCities = _world.Settlements.Where(s => s.Alive).ToList();
            GodPower[] seeds = [GodPower.SeedMechanical, GodPower.SeedPsionic, GodPower.SeedGenetic, GodPower.SeedDigital];
            for (int i = 0; i < aliveCities.Count && i < seeds.Length; i++)
            {
                var c = aliveCities[i];
                _world.ApplyBrush(GodPower.PlantForest, c.CenterX + 6, c.CenterY + 3, 5, false);
                _world.ApplyBrush(GodPower.SprinkleOre, c.CenterX - 5, c.CenterY + 2, 4, false);
                _world.ApplyBrush(seeds[i], c.CenterX, c.CenterY, 8, false);
                _world.ApplyBrush(GodPower.InspireSpark, c.CenterX, c.CenterY, 8, false);
                _world.ApplyBrush(GodPower.SpawnSettlers, c.CenterX, c.CenterY, 4, false);
            }

            StepShowcaseTicks(55, 0.25f, 0.03f);
            _hud.ShowKingdomLedger = true;
            _hud.ActiveCategory = 2;
            _hud.SelectedPower = GodPower.TriggerWar;
            _hud.BrushSizeIndex = 2;
            _terrain.Sync(_world, 2.0f);
            _hud.Tick(0.05f);
            ApplyCameraTransform();
            return;
        }
        if (_shotStep == 4)
        {
            SaveShot("01-多国格局与王国风云榜.png");

            // Shot 2: Zoomed-in Ascended Era 7 Capital (Monolith + Space Launchpad + Mechs) + Miracle Dock
            _hud.ShowKingdomLedger = false;
            _hud.ActiveCategory = 5;
            _hud.SelectedPower = GodPower.SeedMechanical;
            var mechK = _world.Kingdoms.FirstOrDefault(k => k.Alive && k.Path == AscensionPath.Mechanical)
                ?? _world.Kingdoms.FirstOrDefault(k => k.Alive);
            var cap = mechK != null
                ? _world.Settlements.FirstOrDefault(s => s.Alive && s.KingdomId == mechK.Id && s.IsCapital)
                  ?? _world.Settlements.FirstOrDefault(s => s.Alive && s.KingdomId == mechK.Id)
                : _world.Settlements.FirstOrDefault(s => s.Alive);

            if (cap != null)
            {
                // Push capital all the way to Era 7 so Monolith + Rocket Launchpad + Factories appear
                for (int k = 0; k < 10; k++)
                {
                    _world.ApplyBrush(GodPower.InspireSpark, cap.CenterX, cap.CenterY, 9, false);
                    _world.ApplyBrush(GodPower.SprinkleOre, cap.CenterX + 4, cap.CenterY - 3, 4, false);
                    StepShowcaseTicks(12, 0.30f, 0.02f);
                }
                _world.ApplyBrush(GodPower.SpawnArmy, cap.CenterX + 3, cap.CenterY + 2, 5, false);
                StepShowcaseTicks(28, 0.20f, 0.02f);

                _camCenter = new Vector2((cap.CenterX + 2) * S, (cap.CenterY + 1) * S);
                _camZoom = _targetZoom = 3.35f;
            }
            _terrain.Sync(_world, 5.0f);
            _hud.Tick(0.05f);
            ApplyCameraTransform();
            return;
        }
        if (_shotStep == 8)
        {
            SaveShot("02-六大飞升城池与太空发射台.png");

            // Shot 3: Active Land/Sea War with Mechs vs Psions, Projectiles, Crossed Swords, Announcement Ribbon
            _hud.ActiveCategory = 2;
            _hud.SelectedPower = GodPower.SpawnArmy;
            var kList = _world.Kingdoms.Where(k => k.Alive).ToList();
            if (kList.Count >= 2)
            {
                var k1 = kList[0];
                var k2 = kList[1];
                var c1 = _world.Settlements.FirstOrDefault(s => s.Alive && s.KingdomId == k1.Id);
                var c2 = _world.Settlements.FirstOrDefault(s => s.Alive && s.KingdomId == k2.Id);
                if (c1 != null && c2 != null)
                {
                    // Ensure k2 is also ascended Psionic with high tech for dramatic laser vs psionic clash
                    for (int k = 0; k < 5; k++)
                    {
                        _world.ApplyBrush(GodPower.InspireSpark, c2.CenterX, c2.CenterY, 9, false);
                        StepShowcaseTicks(6, 0.25f, 0.02f);
                    }
                    _world.DeclareWar(k1.Id, k2.Id);
                    // Drop rival armies close to a shared frontier so combat, lasers & violet bolts ignite immediately
                    int midX = (c1.CenterX + c2.CenterX) / 2;
                    int midY = (c1.CenterY + c2.CenterY) / 2;
                    var battleLand = FindLandNear(c2.CenterX - 6, c2.CenterY);
                    _world.ApplyBrush(GodPower.SpawnArmy, c1.CenterX, c1.CenterY, 6, false);
                    _world.ApplyBrush(GodPower.SpawnArmy, c2.CenterX, c2.CenterY, 6, false);
                    // Also trigger a second nearby war between two same-continent kingdoms if available
                    if (kList.Count >= 3)
                    {
                        var k3 = kList[2];
                        var c3 = _world.Settlements.FirstOrDefault(s => s.Alive && s.KingdomId == k3.Id);
                        if (c3 != null)
                        {
                            _world.DeclareWar(k1.Id, k3.Id);
                            _world.ApplyBrush(GodPower.SpawnArmy, c3.CenterX, c3.CenterY, 6, false);
                            battleLand = FindLandNear((c1.CenterX + c3.CenterX) / 2, (c1.CenterY + c3.CenterY) / 2);
                        }
                    }

                    // Advance until battle hotspots or projectiles erupt
                    for (int round = 0; round < 30; round++)
                    {
                        StepShowcaseTicks(4, 0.20f, 0.02f);
                        if (_world.BattleHotspots.Count > 0 && _world.Projectiles.Count > 0) break;
                    }
                    _hud.Announce($"⚔ {k1.Name} 与多国爆发海陆大战！", new Color("ff5c47"));

                    Vector2 focusTile;
                    if (_world.BattleHotspots.Count > 0)
                    {
                        var h = _world.BattleHotspots[0];
                        focusTile = new Vector2(h.X, h.Y);
                    }
                    else
                    {
                        focusTile = new Vector2(battleLand.X, battleLand.Y);
                    }
                    _camCenter = focusTile * S;
                    _camZoom = _targetZoom = 2.65f;
                }
            }
            _terrain.Sync(_world, 8.5f);
            _hud.Tick(0.05f);
            ApplyCameraTransform();
            return;
        }
        if (_shotStep == 12)
        {
            SaveShot("03-海陆大战与机甲灵能交锋.png");

            // Shot 4: Rebellion + Upgraded Kingdom Parchment Inspect Card with Diplomacy Actions
            _hud.ActiveCategory = 2;
            _hud.SelectedPower = GodPower.InciteRebellion;
            var targetCity = _world.Settlements
                .Where(s => s.Alive)
                .OrderByDescending(s => s.Population)
                .FirstOrDefault();

            if (targetCity != null)
            {
                _world.ApplyBrush(GodPower.SpawnSettlers, targetCity.CenterX, targetCity.CenterY, 4, false);
                StepShowcaseTicks(6, 0.15f, 0.02f);
                _world.TriggerCityRebellion(targetCity.Id);
                StepShowcaseTicks(14, 0.20f, 0.02f);

                // Select the newly born rebel kingdom's capital (or largest alive city) for the inspect card
                var newestK = _world.Kingdoms.LastOrDefault(k => k.Alive);
                var inspect = (newestK != null
                    ? _world.Settlements.FirstOrDefault(s => s.Alive && s.KingdomId == newestK.Id)
                    : null) ?? targetCity;
                _hud.InspectedSettlement = inspect;
                _hud.InspectedUnit = null;
                _view.SelectedSettlementId = inspect.Id;
                _camCenter = new Vector2((inspect.CenterX + 4) * S, (inspect.CenterY + 1) * S);
                _camZoom = _targetZoom = 3.15f;
            }
            _terrain.Sync(_world, 11.0f);
            _hud.Tick(0.05f);
            ApplyCameraTransform();
            return;
        }
        if (_shotStep == 16)
        {
            SaveShot("04-独立叛乱与王国信息卡.png");
            GD.Print("SANDBOX_SHOTS_OK");
            GetTree().Quit(0);
        }
    }

    private Vector2I FindLandFarFromCities(int sx, int sy, int minDist)
    {
        int minD2 = minDist * minDist;
        for (int r = 0; r < 70; r++)
        for (int dy = -r; dy <= r; dy++)
        for (int dx = -r; dx <= r; dx++)
        {
            int x = sx + dx, y = sy + dy;
            if (!_world.InBounds(x, y) || !_world.GetTile(x, y).IsWalkable) continue;
            bool ok = true;
            foreach (var s in _world.Settlements)
            {
                if (!s.Alive) continue;
                int d2 = (s.CenterX - x) * (s.CenterX - x) + (s.CenterY - y) * (s.CenterY - y);
                if (d2 < minD2) { ok = false; break; }
            }
            if (ok) return new Vector2I(x, y);
        }
        return FindLandNear(sx, sy);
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
