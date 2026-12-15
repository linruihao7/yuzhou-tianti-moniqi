using System;
using System.Collections.Generic;
using System.Linq;
using Cosmos.Core.Sandbox;
using Godot;

namespace Cosmos.Client.Sandbox;

/// <summary>
/// Phase 3 integration partial for SandboxMain:
/// Hosts the live 3D SpaceSystem, SandboxSpaceView, and SandboxSpaceHud,
/// handles seamless 2D Surface <-> 3D Space switching, 3D orbital camera & sling-throw
/// celestial placement, bidirectional Surface-Space simulation ticks, and Phase 3 showcases.
/// </summary>
public sealed partial class SandboxMain
{
    private readonly SpaceSystem _space = new();
    private readonly List<SpaceEvent> _spaceEventBuf = new(64);
    private SandboxSpaceView _spaceView = null!;
    private SandboxSpaceHud _spaceHud = null!;
    private bool _inSpaceMode;

    private bool _spaceOrbiting;
    private bool _spaceOrbitMoved;
    private Vector2 _spaceOrbitStart;
    private bool _spaceDragging;
    private Vector2 _spaceDragStart;
    private Vector3 _spaceDragWorldStart;
    private double _lastHomeTapTime = -10.0;

    private void InitializeSpaceLayer()
    {
        _spaceView = new SandboxSpaceView { Name = "SpaceView", Visible = false };
        _spaceView.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(_spaceView);

        _spaceHud = new SandboxSpaceHud
        {
            Name = "SpaceHud",
            UiFont = _font,
            Space = _space,
            Surface = _world,
            SpaceView = _spaceView,
            MouseFilter = MouseFilterEnum.Pass,
            Visible = false,
            OnAction = HandleSpaceHudAction
        };
        _spaceHud.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(_spaceHud);
        _spaceView.OnGlobalAnnouncement = _spaceHud.Announce;

        _space.Generate(_seed, StarSystemPreset.SingleStar);
        _spaceView.Bind(_space, _terrain);
    }

    private void SetSpaceMode(bool inSpace, bool silent = false)
    {
        _inSpaceMode = inSpace;
        _painting = false;
        _panning = false;
        _spaceOrbiting = false;
        _spaceDragging = false;
        _spaceHud.DragStartScreen = null;

        // Always sync 2D terrain before switching so the 3D Home Planet globe shows latest edits
        _terrain.Sync(_world, _clock);

        _worldRig.Visible = !inSpace;
        _hud.Visible = !inSpace;
        _spaceView.Visible = inSpace;
        _spaceHud.Visible = inSpace;

        if (inSpace)
        {
            _hud.ShowWelcome = false;
            _hud.ShowGeneratorPopup = false;
            _hud.ShowKingdomLedger = false;
            _spaceView.Sync(0.016f);
            if (!silent)
            {
                _audio.Play(SandboxSfx.WarpLaunch);
                _spaceHud.Toast("已进入 3D 自由星系！左键创星/拖拽甩出轨道 · 右键旋转镜头 · 双击母星降落", 3.6f);
            }
        }
        else
        {
            _spaceHud.ShowPresetPopup = false;
            if (!silent)
            {
                _audio.Play(SandboxSfx.UiPop);
                _hud.Toast("已降落回 2D 母星地表！（快捷键 G 随时再飞太空）", sciFi: true, duration: 2.8f);
            }
        }
    }

    private void StepSpaceLayer(float dt)
    {
        if (!_world.Paused)
        {
            float scale = Math.Clamp(_world.TimeScale, 0f, 8f);
            _space.Step(dt * scale, _world);
        }

        _spaceEventBuf.Clear();
        if (_space.DrainEvents(_spaceEventBuf) > 0)
        {
            if (_inSpaceMode)
            {
                _spaceView.ConsumeEvents(_spaceEventBuf, _audio);
            }
            else
            {
                foreach (var ev in _spaceEventBuf)
                {
                    if (ev.Kind is SpaceEventKind.PlanetColonized or SpaceEventKind.OrbitalBeamFired
                        or SpaceEventKind.ClimateShift or SpaceEventKind.SupernovaBlast or SpaceEventKind.DysonCompleted)
                    {
                        if (!string.IsNullOrEmpty(ev.Label))
                            _hud.Announce("🌌 " + ev.Label, SandboxWorldView.FromRgba(ev.ColorRgba));
                    }
                }
            }
        }

        if (_spaceHud.InspectedBody is { Alive: false }) _spaceHud.InspectedBody = null;
        if (_spaceHud.InspectedCraft is { Alive: false }) _spaceHud.InspectedCraft = null;

        if (_inSpaceMode)
        {
            HandleSpaceKeyboard(dt);
            _spaceView.Sync(dt);
            _spaceHud.Tick(dt);
        }
    }

    private void HandleSpaceKeyboard(float dt)
    {
        if (_spaceHud.ShowPresetPopup) return;
        float yaw = _spaceView.CamYaw;
        var forward = new Vector3(-MathF.Sin(yaw), 0f, -MathF.Cos(yaw));
        var right = new Vector3(MathF.Cos(yaw), 0f, -MathF.Sin(yaw));
        Vector3 move = Vector3.Zero;
        if (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up)) move += forward;
        if (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down)) move -= forward;
        if (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right)) move += right;
        if (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left)) move -= right;
        if (move.LengthSquared() > 0.01f)
        {
            _spaceView.FollowBodyId = 0;
            _spaceView.TargetFocus += move.Normalized() * (_spaceView.CamDistance * 0.72f) * dt;
        }
    }

    private bool HandleSpaceInput(InputEvent @event)
    {
        if (!_inSpaceMode) return false;

        if (@event is InputEventMouseMotion mm)
        {
            _lastPointer = mm.Position;
            _spaceHud.TrackPointer(mm.Position);

            if (_spaceOrbiting)
            {
                if (mm.Position.DistanceTo(_spaceOrbitStart) > 5f) _spaceOrbitMoved = true;
                _spaceView.CamYaw -= mm.Relative.X * 0.0065f;
                _spaceView.CamPitch = Math.Clamp(_spaceView.CamPitch + mm.Relative.Y * 0.0065f, 0.16f, 1.44f);
            }
            if (_spaceDragging)
                _spaceHud.DragNowScreen = mm.Position;
            return true;
        }

        if (@event is InputEventMouseButton mb)
        {
            _lastPointer = mb.Position;

            if (mb.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown && mb.Pressed)
            {
                if (_spaceHud.IsPointerOverUi(mb.Position)) return true;
                float f = mb.ButtonIndex == MouseButton.WheelUp ? 0.85f : 1.18f;
                _spaceView.TargetDistance = Math.Clamp(_spaceView.TargetDistance * f, 14f, 250f);
                return true;
            }

            if (mb.ButtonIndex is MouseButton.Right or MouseButton.Middle)
            {
                if (mb.Pressed)
                {
                    _spaceOrbiting = true;
                    _spaceOrbitMoved = false;
                    _spaceOrbitStart = mb.Position;
                }
                else
                {
                    bool tap = _spaceOrbiting && !_spaceOrbitMoved && mb.ButtonIndex == MouseButton.Right;
                    _spaceOrbiting = false;
                    if (tap && !_spaceHud.IsPointerOverUi(mb.Position))
                        InspectSpaceAt(mb.Position);
                }
                return true;
            }

            if (mb.ButtonIndex == MouseButton.Left)
            {
                if (mb.Pressed)
                {
                    if (_spaceHud.TryClickAt(mb.Position)) return true;
                    if (_spaceHud.ShowPresetPopup) { _spaceHud.ShowPresetPopup = false; return true; }

                    // Double-clicking HomePlanet lands directly back on the 2D Surface!
                    var pickedBody = _spaceView.RayPickBody(mb.Position);
                    if (pickedBody is { Kind: CelestialKind.HomePlanet })
                    {
                        double now = Time.GetTicksMsec() / 1000.0;
                        if (now - _lastHomeTapTime < 0.42)
                        {
                            SetSpaceMode(false);
                            return true;
                        }
                        _lastHomeTapTime = now;
                    }

                    if (_spaceHud.InspectMode)
                    {
                        InspectSpaceAt(mb.Position);
                        return true;
                    }

                    Vector3 worldPt;
                    if (pickedBody != null) worldPt = new Vector3(pickedBody.X, pickedBody.Y, pickedBody.Z);
                    else if (!_spaceView.TryScreenToPlane(mb.Position, out worldPt)) return true;

                    _spaceDragging = true;
                    _spaceDragStart = mb.Position;
                    _spaceDragWorldStart = worldPt;
                    _spaceHud.DragStartScreen = mb.Position;
                    _spaceHud.DragNowScreen = mb.Position;
                    return true;
                }
                else if (_spaceDragging)
                {
                    _spaceDragging = false;
                    _spaceHud.DragStartScreen = null;

                    float vx = 0f, vz = 0f;
                    if (mb.Position.DistanceTo(_spaceDragStart) > 16f &&
                        _spaceView.TryScreenToPlane(mb.Position, out var releasePt))
                    {
                        vx = Math.Clamp((releasePt.X - _spaceDragWorldStart.X) * 0.42f, -35f, 35f);
                        vz = Math.Clamp((releasePt.Z - _spaceDragWorldStart.Z) * 0.42f, -35f, 35f);
                    }

                    var res = _space.ApplyPower(
                        _spaceHud.SelectedPower,
                        _spaceDragWorldStart.X, 0f, _spaceDragWorldStart.Z,
                        vx, 0f, vz,
                        _world);
                    if (res.Applied && !string.IsNullOrEmpty(res.Message))
                        _spaceHud.Toast(res.Message, 2.2f);
                    return true;
                }
            }
        }
        return false;
    }

    private void InspectSpaceAt(Vector2 screenPos)
    {
        var craft = _spaceView.RayPickCraft(screenPos);
        if (craft != null)
        {
            _spaceHud.InspectedCraft = craft;
            _spaceHud.InspectedBody = null;
            _spaceView.SelectedCraftId = craft.Id;
            _spaceView.SelectedBodyId = 0;
            _audio.Play(SandboxSfx.UiClick);
            return;
        }

        var body = _spaceView.RayPickBody(screenPos);
        if (body != null)
        {
            _spaceHud.InspectedBody = body;
            _spaceHud.InspectedCraft = null;
            _spaceView.SelectedBodyId = body.Id;
            _spaceView.SelectedCraftId = 0;
            _audio.Play(SandboxSfx.UiClick);
            return;
        }

        _spaceHud.InspectedBody = null;
        _spaceHud.InspectedCraft = null;
        _spaceView.SelectedBodyId = 0;
        _spaceView.SelectedCraftId = 0;
    }

    private void HandleSpaceHudAction(string id)
    {
        _audio.Play(SandboxSfx.UiClick);

        if (id is "act:pause" || id.StartsWith("spd:"))
        {
            HandleHudAction(id);
            return;
        }
        if (id.StartsWith("scat:"))
        {
            _spaceHud.ActiveCategory = int.Parse(id[5..]);
            _spaceHud.InspectMode = false;
            var first = SandboxSpaceHud.Powers.FirstOrDefault(p => p.Category == _spaceHud.ActiveCategory);
            if (first != null) _spaceHud.SelectedPower = first.Power;
            return;
        }
        if (id.StartsWith("spwr:"))
        {
            _spaceHud.SelectedPower = (SpacePower)int.Parse(id[5..]);
            _spaceHud.InspectMode = false;
            return;
        }
        if (id.StartsWith("spreset:"))
        {
            var preset = (StarSystemPreset)int.Parse(id[8..]);
            _space.Generate((int)(Time.GetTicksMsec() & 0x7FFFFFFF), preset);
            _spaceView.Bind(_space, _terrain);
            _spaceHud.ShowPresetPopup = false;
            _spaceHud.InspectedBody = null;
            _spaceHud.InspectedCraft = null;
            _spaceHud.Toast("全新 3D 恒星系已生成！", 2.6f);
            _audio.Play(SandboxSfx.WarpLaunch);
            return;
        }
        if (id.StartsWith("sact:focusbody:"))
        {
            int bid = int.Parse(id[15..]);
            _spaceView.FocusBody(bid, 24f);
            return;
        }
        if (id.StartsWith("sact:dyson:"))
        {
            int bid = int.Parse(id[11..]);
            if (_space.GetBody(bid) is { Alive: true } b)
                _space.ApplyPower(SpacePower.BuildDysonRing, b.X, b.Y, b.Z, surface: _world);
            return;
        }
        if (id.StartsWith("sact:strike:"))
        {
            int bid = int.Parse(id[12..]);
            if (_space.GetBody(bid) is { Alive: true } b)
                _space.ApplyPower(SpacePower.OrbitalStrike, b.X, b.Y, b.Z, surface: _world);
            return;
        }

        switch (id)
        {
            case "sact:surface":
                SetSpaceMode(false);
                break;
            case "sact:inspect":
                _spaceHud.InspectMode = !_spaceHud.InspectMode;
                break;
            case "sact:home":
                _spaceView.FocusBody(1, 24f);
                break;
            case "sact:resetcam":
                _spaceView.ResetCamera();
                break;
            case "sact:preset":
                _spaceHud.ShowPresetPopup = !_spaceHud.ShowPresetPopup;
                break;
            case "sact:closepreset":
                _spaceHud.ShowPresetPopup = false;
                break;
            case "sact:closecard":
                _spaceHud.InspectedBody = null;
                _spaceHud.InspectedCraft = null;
                _spaceView.SelectedBodyId = 0;
                _spaceView.SelectedCraftId = 0;
                break;
        }
    }

    private void StepSpaceShowcase(int ticks, float simDt = 0.12f, float visDt = 0.03f)
    {
        for (int i = 0; i < ticks; i++)
        {
            _world.StepSimulation(simDt);
            _eventBuf.Clear();
            if (_world.DrainEvents(_eventBuf) > 0) _view.ConsumeEvents(_eventBuf, _audio);
            _space.Step(simDt, _world);
            _spaceEventBuf.Clear();
            if (_space.DrainEvents(_spaceEventBuf) > 0) _spaceView.ConsumeEvents(_spaceEventBuf, _audio);
            _spaceView.Sync(visDt);
            _view.TickVisuals(visDt);
        }
    }

    private void AdvancePhase3ShotShowcase()
    {
        _shotStep++;
        if (_shotStep == 1)
        {
            // Prepare rich Era 7 spacefaring surface kingdoms + live 3D Star System!
            GenerateWorld(20261215, MapTemplate.Continents, showWelcome: false);
            var p3 = FindLandFarFromCities(64, 118, 22);
            _world.ApplyBrush(GodPower.SpawnTribe, p3.X, p3.Y, 3, false);
            var cities = _world.Settlements.Where(s => s.Alive).ToList();
            GodPower[] seeds = [GodPower.SeedMechanical, GodPower.SeedPsionic, GodPower.SeedGenetic];
            for (int i = 0; i < cities.Count && i < seeds.Length; i++)
            {
                _world.ApplyBrush(seeds[i], cities[i].CenterX, cities[i].CenterY, 8, false);
                for (int k = 0; k < 8; k++)
                    _world.ApplyBrush(GodPower.InspireSpark, cities[i].CenterX, cities[i].CenterY, 9, false);
            }
            for (int i = 0; i < 65; i++) _world.StepSimulation(0.25f);
            _terrain.Sync(_world, 2.0f);

            _space.Generate(20261215, StarSystemPreset.SingleStar);
            _spaceView.Bind(_space, _terrain);
            SetSpaceMode(true, silent: true);

            // Place orbital station + fleets near Home Planet so Shot 1 shows live spinning 2D->3D planet + Blender ships!
            var home = _space.HomePlanet;
            if (home != null)
            {
                _space.ApplyPower(SpacePower.SpawnSpaceStation, home.X + 6f, 0f, home.Z + 4f, surface: _world);
                _space.ApplyPower(SpacePower.SpawnSpaceFleet, home.X - 6f, 0f, home.Z + 6f, surface: _world);
                _space.ApplyPower(SpacePower.LaunchColonyArk, home.X + 4f, 0f, home.Z - 5f, surface: _world);
                _spaceView.CamYaw = 0.72f;
                _spaceView.CamPitch = 0.56f;
                _spaceView.CamFocus = _spaceView.TargetFocus = new Vector3(home.X * 0.45f, 0f, home.Z * 0.45f);
                _spaceView.CamDistance = _spaceView.TargetDistance = 78f;
            }
            _spaceHud.ActiveCategory = 0;
            _spaceHud.SelectedPower = SpacePower.SpawnGasGiant;
            StepSpaceShowcase(18, 0.12f, 0.03f);
            _spaceHud.Tick(0.05f);
            return;
        }
        if (_shotStep == 5)
        {
            SaveShot("01-3D经典恒星系与实时母星.png");

            // Shot 2: Stage 3 Dyson Ring around Central Star + Colonized planets + SpaceFinish Fleets!
            var star = _space.Bodies.FirstOrDefault(b => b.Alive && b.Kind == CelestialKind.Star);
            if (star != null)
            {
                for (int ds = 0; ds < 3; ds++)
                    _space.ApplyPower(SpacePower.BuildDysonRing, star.X, star.Y, star.Z, surface: _world);
            }
            foreach (var p in _space.Bodies.Where(b => b.Alive && b.Kind is CelestialKind.RockyPlanet or CelestialKind.IceWorld).Take(2).ToList())
            {
                _space.ApplyPower(SpacePower.LaunchColonyArk, p.X, p.Y, p.Z, surface: _world);
                _space.ApplyPower(SpacePower.SpawnSpaceFleet, p.X + 5f, 0f, p.Z + 5f, surface: _world);
            }
            StepSpaceShowcase(65, 0.20f, 0.02f);

            _spaceHud.ActiveCategory = 1;
            _spaceHud.SelectedPower = SpacePower.SpawnSpaceFleet;
            _spaceView.FollowBodyId = 0;
            _spaceView.CamYaw = 0.35f;
            _spaceView.CamPitch = 0.52f;
            _spaceView.CamFocus = _spaceView.TargetFocus = Vector3.Zero;
            _spaceView.CamDistance = _spaceView.TargetDistance = 104f;
            _spaceView.Sync(0.03f);
            _spaceHud.Tick(0.05f);
            return;
        }
        if (_shotStep == 9)
        {
            SaveShot("02-戴森光环与太空舰队殖民.png");

            // Shot 3: Black Hole Accretion Disk + Blazing Orbital Strike hitting Home Planet + Inspect Card!
            var home = _space.HomePlanet;
            if (home != null)
            {
                _space.ApplyPower(SpacePower.SpawnBlackHole, home.X + 24f, 0f, home.Z - 14f, surface: _world);
                _space.ApplyPower(SpacePower.SpawnAsteroidBelt, home.X + 24f, 0f, home.Z - 14f, surface: _world);
                StepSpaceShowcase(12, 0.10f, 0.02f);
                _space.ApplyPower(SpacePower.ThrowAsteroid, home.X + 12f, 0f, home.Z + 8f, surface: _world);
                _space.ApplyPower(SpacePower.OrbitalStrike, home.X, home.Y, home.Z, surface: _world);
                StepSpaceShowcase(1, 0.05f, 0.02f);

                _spaceHud.InspectedBody = home;
                _spaceHud.ActiveCategory = 2;
                _spaceHud.SelectedPower = SpacePower.OrbitalStrike;
                _spaceView.CamYaw = 0.62f;
                _spaceView.CamPitch = 0.46f;
                _spaceView.CamFocus = _spaceView.TargetFocus = new Vector3(home.X + 9f, 0f, home.Z - 5f);
                _spaceView.CamDistance = _spaceView.TargetDistance = 54f;
                _spaceView.Sync(0.02f);
                _spaceHud.Tick(0.05f);
            }
            return;
        }
        if (_shotStep == 13)
        {
            SaveShot("03-黑洞吸积盘与轨道离子轰炸.png");

            // Shot 4: Seamlessly drop back to 2D Surface to witness real Orbital Strike craters & wildfires!
            SetSpaceMode(false, silent: true);
            StepShowcaseTicks(24, 0.14f, 0.03f);
            var craterTile = FindCraterOrCity();
            _camCenter = new Vector2(craterTile.X * S, craterTile.Y * S);
            _camZoom = _targetZoom = 2.65f;
            _hud.ActiveCategory = 5;
            _hud.SelectedPower = GodPower.SeedMechanical;
            _hud.Announce("⚡ 已从 3D 星系降落母星 — 刚才的轨道打击在地表留下真实陨石坑与火海！", new Color("5ceeff"));
            _terrain.Sync(_world, 9.0f);
            _view.TickVisuals(0.03f);
            _hud.Tick(0.05f);
            ApplyCameraTransform();
            return;
        }
        if (_shotStep == 17)
        {
            SaveShot("04-轨道轰炸后返回2D母星地表.png");

            // Shot 5: Zoomed-in 2D WorldBox Pixel Art showcase (Ascension cities, animated units, ships, nature props!)
            var topCity = _world.Settlements
                .Where(s => s.Alive)
                .OrderByDescending(s => s.Population)
                .FirstOrDefault();
            if (topCity != null)
            {
                _world.ApplyBrush(GodPower.SpawnArmy, topCity.CenterX, topCity.CenterY, 5, false);
                StepShowcaseTicks(12, 0.14f, 0.03f);
                _camCenter = new Vector2((topCity.CenterX + 2) * S, (topCity.CenterY + 1) * S);
                _camZoom = _targetZoom = 3.25f;
                _hud.InspectedSettlement = topCity;
                _view.SelectedSettlementId = topCity.Id;
                _hud.Announce("🎨 2D WorldBox 像素重制实装 — 六大飞升建筑、动态兵种与群系微件", new Color("ffe27a"));
                _terrain.Sync(_world, 11.5f);
                _view.TickVisuals(0.03f);
                _hud.Tick(0.05f);
                ApplyCameraTransform();
            }
            return;
        }
        if (_shotStep == 21)
        {
            SaveShot("05-2D像素飞升城池与动态兵种实装.png");
            GD.Print("SANDBOX_SHOTS_OK");
            GetTree().Quit(0);
        }
    }

    private Vector2I FindCraterOrCity()
    {
        for (int y = 0; y < _world.Height; y++)
        for (int x = 0; x < _world.Width; x++)
        {
            ref readonly var t = ref _world.GetTile(x, y);
            if (t.Terrain == TerrainKind.Crater || t.Fire > 0) return new Vector2I(x, y);
        }
        var c = _world.Settlements.FirstOrDefault(s => s.Alive);
        return c != null ? new Vector2I(c.CenterX, c.CenterY) : new Vector2I(_world.Width / 2, _world.Height / 2);
    }
}
