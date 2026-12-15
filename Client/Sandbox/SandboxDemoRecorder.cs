using System;
using System.Collections.Generic;
using System.Linq;
using Cosmos.Core.Sandbox;
using Godot;

namespace Cosmos.Client.Sandbox;

/// <summary>
/// Deterministic 30fps cinematic gameplay demo director invoked via `--sandbox-demo <1|2|3>`
/// alongside Godot Movie Maker (`--write-movie <out>.avi --fixed-fps 30`) on a hidden private GPU desktop.
/// Drives real brush strokes, visible cursor paths, smooth camera pans/zooms, and live simulation ticks.
/// </summary>
public sealed partial class SandboxMain
{
    private int _demoClip;
    private int _demoFrame;
    private Vector2 _demoCamTarget;
    private Vector2 _demoCursorTile;
    private bool _demoCursorVisible;
    private Vector2I _demoA, _demoB, _demoC, _demoD;
    private ushort _demoK1, _demoK2, _demoK3, _demoK4;
    private ushort _demoCity1, _demoCity2;

    private void StartDemoClip(int clipId)
    {
        _demoClip = clipId;
        _demoFrame = 0;
        _hud.ShowWelcome = false;
        _hud.ShowGeneratorPopup = false;
        _hud.ShowKingdomLedger = false;
        _demoCursorVisible = false;
        GD.Print($"SANDBOX_DEMO_START clip={clipId}");

        switch (clipId)
        {
            case 1:
                SetupDemo1TerraformingAndDisasters();
                break;
            case 2:
                SetupDemo2KingdomsAndAscensions();
                break;
            case 3:
                SetupDemo3WarfareRebellionAndRage();
                break;
            case 4:
                SetupDemo4SpaceAndSurfaceLink();
                break;
            default:
                GetTree().Quit(0);
                break;
        }
    }

    private void DemoSelectPower(GodPower power, int brushIdx = 2)
    {
        var meta = SandboxHud.GetMeta(power);
        _hud.ActiveCategory = meta.Category;
        _hud.SelectedPower = power;
        _hud.BrushSizeIndex = brushIdx;
        _hud.InspectMode = false;
        _view.BrushRadius = SandboxHud.BrushSizes[brushIdx];
        _view.BrushCursorColor = meta.Accent;
    }

    private void DemoStepFrame(float simScale = 1.8f, float camLerp = 0.08f, float zoomLerp = 0.08f)
    {
        const float dt = 1f / 30f;
        _clock += dt;
        _world.TimeScale = simScale;
        _world.Paused = false;
        _world.StepSimulation(dt * simScale);

        _eventBuf.Clear();
        if (_world.DrainEvents(_eventBuf) > 0)
            _view.ConsumeEvents(_eventBuf, _audio);

        _camCenter = _camCenter.Lerp(_demoCamTarget, camLerp);
        _camZoom = Mathf.Lerp(_camZoom, _targetZoom, zoomLerp);

        _terrain.ShowTerritory = _hud.ShowTerritory;
        _terrain.DayNightCycle = _hud.DayNight;
        _terrain.Sync(_world, _clock);

        var meta = SandboxHud.GetMeta(_hud.SelectedPower);
        _view.BrushRadius = SandboxHud.BrushSizes[_hud.BrushSizeIndex];
        _view.IsInspectMode = _hud.InspectMode;
        _view.BrushCursorColor = meta.Accent;
        _view.ShowBrushCursor = _demoCursorVisible;
        _view.HoverTile = _demoCursorTile;
        _view.TickVisuals(dt);

        _hud.Tick(dt);
        ApplyCameraTransform();
    }

    private void DemoSweepBrush(GodPower power, int brushIdx, Vector2 from, Vector2 to, float t, bool continuation)
    {
        t = Math.Clamp(t, 0f, 1f);
        DemoSelectPower(power, brushIdx);
        _demoCursorVisible = true;
        _demoCursorTile = from.Lerp(to, t);
        int tx = Math.Clamp((int)_demoCursorTile.X, 2, _world.Width - 3);
        int ty = Math.Clamp((int)_demoCursorTile.Y, 2, _world.Height - 3);
        ApplyPowerAt(tx, ty, SandboxHud.BrushSizes[brushIdx], continuation);
    }

    // =========================================================================
    // CLIP 1: 创世造陆、植林生态、火山熔岩黑曜石、陨石雷电与雨云灭火 (14s / 420f)
    // =========================================================================
    private void SetupDemo1TerraformingAndDisasters()
    {
        GenerateWorld(7772026, MapTemplate.Archipelago, showWelcome: false);
        // Pick a scenic ocean strait near the center to sculpt a brand-new island bridge
        _demoA = new Vector2I(106, 82);
        _demoB = new Vector2I(154, 78);
        _demoC = new Vector2I(128, 76);

        _camCenter = _demoCamTarget = new Vector2(128 * S, 80 * S);
        _camZoom = _targetZoom = 1.48f;
        DemoSelectPower(GodPower.RaiseLand, 2);
        _hud.Toast("自由画笔创世：抬升岛屿 → 播撒森林 → 火山黑曜石 → 陨石雷电 → 雨云复苏", duration: 3.5f);
        _terrain.Sync(_world, 0f);
        ApplyCameraTransform();
    }

    private void TickDemo1()
    {
        int f = _demoFrame;

        // Phase A (15..95): Smoothly paint a lush green curved island bridge from deep sea (staying beach/grass height!)
        if (f >= 15 && f <= 95)
        {
            float t = (f - 15) / 80f;
            var p = new Vector2(Mathf.Lerp(_demoA.X, _demoB.X, t),
                Mathf.Lerp(_demoA.Y, _demoB.Y, t) + MathF.Sin(t * MathF.PI * 2f) * 7f);
            DemoSelectPower(GodPower.RaiseLand, 2);
            _demoCursorVisible = true;
            _demoCursorTile = p;
            if (f % 4 == 0)
            {
                int tx = Math.Clamp((int)p.X, 4, _world.Width - 5);
                int ty = Math.Clamp((int)p.Y, 4, _world.Height - 5);
                if (_world.GetTile(tx, ty).Height < 130)
                    ApplyPowerAt(tx, ty, 7, continuation: f > 19);
                _world.ApplyBrush(GodPower.PaintGrass, tx, ty, 6, true);
            }
            _demoCamTarget = new Vector2(130 * S, 80 * S);
            _targetZoom = 2.05f;
        }
        // Phase B (100..150): Sweep lush emerald forests & drop deer herd
        else if (f >= 100 && f <= 145)
        {
            float t = (f - 100) / 45f;
            DemoSweepBrush(GodPower.PlantForest, 2, new Vector2(108, 82), new Vector2(152, 78), t, f > 100);
            if (f == 135) ApplyPowerAt(126, 78, 4, false);
        }
        else if (f == 150)
        {
            DemoSelectPower(GodPower.SpawnHerbivore, 1);
            _demoCursorTile = new Vector2(124, 80);
            ApplyPowerAt(124, 80, 4, false);
            ApplyPowerAt(136, 77, 4, false);
            _hud.Toast("激活活火山：熔岩滚落入海凝结黑曜石！", duration: 3.0f);
        }
        // Phase C (160..225): Activate volcano + pour molten lava straight into the sea (obsidian reaction!)
        else if (f == 165)
        {
            DemoSelectPower(GodPower.Volcano, 2);
            _demoCursorVisible = true;
            _demoCursorTile = new Vector2(126, 77);
            ApplyPowerAt(126, 77, 5, false);
            _demoCamTarget = new Vector2(130 * S, 81 * S);
            _targetZoom = 2.55f;
        }
        else if (f >= 182 && f <= 216)
        {
            float t = (f - 182) / 34f;
            DemoSweepBrush(GodPower.PaintLava, 1, new Vector2(126, 78), new Vector2(134, 88), t, f > 182);
        }
        // Phase D (232..325): Meteor shower + Lightning strikes!
        else if (f == 232)
        {
            DemoSelectPower(GodPower.Meteor, 2);
            _demoCursorVisible = true;
            _demoCursorTile = new Vector2(115, 81);
            ApplyPowerAt(115, 81, 6, false);
            _hud.Toast("天降陨石与精准雷霆！", duration: 2.8f);
            _targetZoom = 2.25f;
        }
        else if (f == 258)
        {
            _demoCursorTile = new Vector2(144, 78);
            ApplyPowerAt(144, 78, 6, false);
        }
        else if (f == 284)
        {
            DemoSelectPower(GodPower.Lightning, 1);
            _demoCursorTile = new Vector2(122, 82);
            ApplyPowerAt(122, 82, 3, false);
        }
        else if (f == 298)
        {
            _demoCursorTile = new Vector2(138, 76);
            ApplyPowerAt(138, 76, 3, false);
        }
        else if (f == 312)
        {
            DemoSelectPower(GodPower.Meteor, 2);
            _demoCursorTile = new Vector2(130, 84);
            ApplyPowerAt(130, 84, 5, false);
        }
        // Phase E (335..410): Summon drifting rainclouds + Fertile Bloom restoring nature!
        else if (f == 335)
        {
            DemoSelectPower(GodPower.RainCloud, 3);
            _demoCursorVisible = true;
            _demoCursorTile = new Vector2(118, 78);
            ApplyPowerAt(118, 78, 8, false);
            ApplyPowerAt(136, 80, 8, false);
            _hud.Toast("召唤雨云灭火 + 万物复苏净化焦土", duration: 3.0f);
        }
        else if (f >= 360 && f <= 400)
        {
            float t = (f - 360) / 40f;
            DemoSweepBrush(GodPower.FertileBloom, 3, new Vector2(112, 82), new Vector2(148, 78), t, f > 360);
        }
        else if (f > 400)
        {
            _demoCursorVisible = false;
        }

        DemoStepFrame(simScale: 2.0f, camLerp: 0.06f, zoomLerp: 0.06f);

        if (_demoFrame >= 420)
        {
            GD.Print("SANDBOX_DEMO_OK clip=1");
            GetTree().Quit(0);
        }
    }

    // =========================================================================
    // CLIP 2: 多国建城、四大科幻飞升、科技冲刺至太空发射台与王国风云榜 (15s / 450f)
    // =========================================================================
    private void SetupDemo2KingdomsAndAscensions()
    {
        GenerateWorld(20261215, MapTemplate.Continents, showWelcome: false);
        ResetCameraToFit();
        _demoCamTarget = _camCenter;

        // Pre-plan 4 scenic land anchors across both continents
        var existing = _world.Settlements.Where(s => s.Alive).ToList();
        _demoA = existing.Count > 0 ? new Vector2I(existing[0].CenterX, existing[0].CenterY) : FindLandNear(66, 74);
        _demoB = existing.Count > 1 ? new Vector2I(existing[1].CenterX, existing[1].CenterY) : FindLandNear(184, 82);
        _demoC = FindLandFarFromCities(64, 118, 22);
        _demoD = FindLandFarFromCities(190, 44, 22);

        DemoSelectPower(GodPower.SpawnTribe, 1);
        _hud.Toast("播撒多国部落，引导六大科幻飞升演进至太空纪元！", sciFi: true, duration: 3.4f);
        _terrain.Sync(_world, 0f);
        ApplyCameraTransform();
    }

    private void TickDemo2()
    {
        int f = _demoFrame;
        float simScale = 3.2f;

        // Plant 2 extra rival tribes + nearby resources so 4 empires thrive
        if (f >= 15 && f <= 45)
        {
            float t = (f - 15) / 30f;
            DemoSelectPower(GodPower.SpawnTribe, 1);
            _demoCursorVisible = true;
            _demoCursorTile = new Vector2(_demoA.X, _demoA.Y).Lerp(new Vector2(_demoC.X, _demoC.Y), t);
            if (f == 45)
            {
                ApplyPowerAt(_demoC.X, _demoC.Y, 3, false);
                _world.ApplyBrush(GodPower.PlantForest, _demoC.X + 6, _demoC.Y + 2, 5, false);
                _world.ApplyBrush(GodPower.SprinkleOre, _demoC.X - 5, _demoC.Y + 2, 4, false);
            }
        }
        else if (f > 45 && f <= 80)
        {
            float t = (f - 45) / 35f;
            _demoCursorVisible = true;
            _demoCursorTile = new Vector2(_demoC.X, _demoC.Y).Lerp(new Vector2(_demoD.X, _demoD.Y), t);
            if (f == 80)
            {
                ApplyPowerAt(_demoD.X, _demoD.Y, 3, false);
                _world.ApplyBrush(GodPower.PlantForest, _demoD.X + 6, _demoD.Y + 2, 5, false);
                _world.ApplyBrush(GodPower.SprinkleOre, _demoD.X - 5, _demoD.Y + 2, 4, false);
                foreach (var c in _world.Settlements.Where(s => s.Alive).ToList())
                {
                    _world.ApplyBrush(GodPower.SpawnSettlers, c.CenterX, c.CenterY, 4, false);
                    _world.ApplyBrush(GodPower.SprinkleOre, c.CenterX + 4, c.CenterY - 3, 4, false);
                }
            }
        }
        // Bestow 4 distinct Sci-Fi Ascensions across the 4 kingdoms!
        else if (f >= 95 && f <= 125)
        {
            float t = (f - 95) / 30f;
            DemoSelectPower(GodPower.SeedMechanical, 2);
            _demoCursorVisible = true;
            _demoCursorTile = new Vector2(_demoD.X, _demoD.Y).Lerp(new Vector2(_demoA.X, _demoA.Y), t);
            if (f == 125) ApplyPowerAt(_demoA.X, _demoA.Y, 8, false);
        }
        else if (f > 125 && f <= 155)
        {
            float t = (f - 125) / 30f;
            DemoSelectPower(GodPower.SeedGenetic, 2);
            _demoCursorVisible = true;
            _demoCursorTile = new Vector2(_demoA.X, _demoA.Y).Lerp(new Vector2(_demoC.X, _demoC.Y), t);
            if (f == 155) ApplyPowerAt(_demoC.X, _demoC.Y, 8, false);
        }
        else if (f > 155 && f <= 185)
        {
            float t = (f - 155) / 30f;
            DemoSelectPower(GodPower.SeedPsionic, 2);
            _demoCursorVisible = true;
            _demoCursorTile = new Vector2(_demoC.X, _demoC.Y).Lerp(new Vector2(_demoB.X, _demoB.Y), t);
            if (f == 185) ApplyPowerAt(_demoB.X, _demoB.Y, 8, false);
        }
        else if (f > 185 && f <= 215)
        {
            float t = (f - 185) / 30f;
            DemoSelectPower(GodPower.SeedDigital, 2);
            _demoCursorVisible = true;
            _demoCursorTile = new Vector2(_demoB.X, _demoB.Y).Lerp(new Vector2(_demoD.X, _demoD.Y), t);
            if (f == 215) ApplyPowerAt(_demoD.X, _demoD.Y, 8, false);
        }
        // Zoom into Mechanical capital and shower InspireSpark to reach Era 7 Space Launchpad!
        else if (f >= 225 && f <= 345)
        {
            DemoSelectPower(GodPower.InspireSpark, 2);
            _demoCursorVisible = f <= 325;
            float ang = (f - 225) * 0.14f;
            _demoCursorTile = new Vector2(_demoA.X + MathF.Cos(ang) * 4f, _demoA.Y + MathF.Sin(ang) * 3f);
            _demoCamTarget = new Vector2((_demoA.X + 2) * S, (_demoA.Y + 2) * S);
            _targetZoom = 3.15f;
            simScale = 6.0f;

            if (f % 11 == 0 && f <= 320)
            {
                ApplyPowerAt(_demoA.X, _demoA.Y, 9, false);
                _world.ApplyBrush(GodPower.SprinkleOre, _demoA.X + 4, _demoA.Y - 2, 4, false);
            }
            if (f == 325)
            {
                DemoSelectPower(GodPower.SpawnArmy, 2);
                ApplyPowerAt(_demoA.X + 3, _demoA.Y + 2, 5, false);
                _hud.Toast("太空纪元达成！太空火箭发射台与机械军团就绪", sciFi: true, duration: 3.4f);
            }
        }
        // Pull back smoothly and show the Kingdom Leaderboard!
        else if (f >= 355)
        {
            _demoCursorVisible = false;
            _demoCamTarget = new Vector2((_world.Width * 0.5f) * S, (_world.Height * 0.5f) * S);
            _targetZoom = 1.42f;
            simScale = 2.0f;
            if (f == 368)
            {
                _hud.ShowKingdomLedger = true;
                _audio.Play(SandboxSfx.UiClick);
            }
        }

        DemoStepFrame(simScale: simScale, camLerp: 0.07f, zoomLerp: 0.06f);

        if (_demoFrame >= 450)
        {
            GD.Print("SANDBOX_DEMO_OK clip=2");
            GetTree().Quit(0);
        }
    }

    // =========================================================================
    // CLIP 3: 海陆激光大战、独立叛乱分裂与狂暴诅咒大混战 (15s / 450f)
    // =========================================================================
    private void SetupDemo3WarfareRebellionAndRage()
    {
        GenerateWorld(20261215, MapTemplate.Continents, showWelcome: false);
        var p3 = FindLandFarFromCities(64, 118, 22);
        var p4 = FindLandFarFromCities(190, 44, 22);
        _world.ApplyBrush(GodPower.SpawnTribe, p3.X, p3.Y, 3, false);
        _world.ApplyBrush(GodPower.SpawnTribe, p4.X, p4.Y, 3, false);

        var cities = _world.Settlements.Where(s => s.Alive).ToList();
        GodPower[] seeds = [GodPower.SeedMechanical, GodPower.SeedPsionic, GodPower.SeedGenetic, GodPower.SeedEcological];
        for (int i = 0; i < cities.Count && i < seeds.Length; i++)
        {
            var c = cities[i];
            _world.ApplyBrush(GodPower.PlantForest, c.CenterX + 6, c.CenterY + 3, 5, false);
            _world.ApplyBrush(GodPower.SprinkleOre, c.CenterX - 5, c.CenterY + 2, 4, false);
            _world.ApplyBrush(seeds[i], c.CenterX, c.CenterY, 8, false);
            _world.ApplyBrush(GodPower.SpawnSettlers, c.CenterX, c.CenterY, 4, false);
        }
        // Fast-forward kingdom growth so Era 5-7 cities, monoliths, harbors & launchpads are ready on frame 1!
        for (int round = 0; round < 8; round++)
        {
            foreach (var c in cities)
                if (c.Alive) _world.ApplyBrush(GodPower.InspireSpark, c.CenterX, c.CenterY, 9, false);
            for (int t = 0; t < 16; t++) _world.StepSimulation(0.25f);
        }
        _eventBuf.Clear();
        _world.DrainEvents(_eventBuf); // clear setup noise

        var kAlive = _world.Kingdoms.Where(k => k.Alive).ToList();
        _demoK1 = kAlive.Count > 0 ? kAlive[0].Id : (ushort)0; // Mechanical (West-North)
        _demoK2 = kAlive.Count > 2 ? kAlive[2].Id : (kAlive.Count > 1 ? kAlive[1].Id : (ushort)0); // Genetic (West-South)
        _demoK3 = kAlive.Count > 1 ? kAlive[1].Id : (ushort)0; // Psionic (East)
        _demoK4 = kAlive.Count > 3 ? kAlive[3].Id : (ushort)0;

        var c1 = _world.Settlements.FirstOrDefault(s => s.Alive && s.KingdomId == _demoK1);
        var c2 = _world.Settlements.FirstOrDefault(s => s.Alive && s.KingdomId == _demoK2);
        _demoCity1 = c1?.Id ?? 0;
        _demoCity2 = c2?.Id ?? 0;
        _demoA = c1 != null ? new Vector2I(c1.CenterX, c1.CenterY) : new Vector2I(72, 74);
        _demoB = c2 != null ? new Vector2I(c2.CenterX, c2.CenterY) : new Vector2I(74, 112);

        _camCenter = _demoCamTarget = new Vector2(((_demoA.X + _demoB.X) * 0.5f) * S, ((_demoA.Y + _demoB.Y) * 0.5f) * S);
        _camZoom = _targetZoom = 2.05f;
        DemoSelectPower(GodPower.SpawnArmy, 2);
        _hud.Toast("多国海陆大战演示：空降军团 → 挑拨宣战 → 激光/灵能混战 → 独立叛乱 → 狂暴诅咒", duration: 3.2f);
        _terrain.Sync(_world, 0f);
        ApplyCameraTransform();
    }

    private void TickDemo3()
    {
        int f = _demoFrame;
        float simScale = 2.2f;

        // 1. Spawn legions for Mechanical & Genetic empires (15..60)
        if (f >= 15 && f <= 58)
        {
            DemoSelectPower(GodPower.SpawnArmy, 2);
            _demoCursorVisible = true;
            float t = (f - 15) / 43f;
            _demoCursorTile = new Vector2(_demoA.X, _demoA.Y + 3).Lerp(new Vector2(_demoB.X, _demoB.Y - 3), t);
            if (f == 18 || f == 28) ApplyPowerAt(_demoA.X, _demoA.Y + 4, 6, false);
            if (f == 52 || f == 58) ApplyPowerAt(_demoB.X, _demoB.Y - 4, 6, false);
        }
        // 2. Declare Multi-Front War! (68)
        else if (f == 68)
        {
            DemoSelectPower(GodPower.TriggerWar, 2);
            _demoCursorVisible = true;
            _demoCursorTile = new Vector2((_demoA.X + _demoB.X) * 0.5f, (_demoA.Y + _demoB.Y) * 0.5f);
            if (_demoK1 != 0 && _demoK2 != 0) _world.DeclareWar(_demoK1, _demoK2);
            if (_demoK1 != 0 && _demoK3 != 0) _world.DeclareWar(_demoK1, _demoK3);
            if (_demoK3 != 0 && _demoK4 != 0) _world.DeclareWar(_demoK3, _demoK4);
            _audio.Play(SandboxSfx.WarHorn);
            _targetZoom = 2.65f;
        }
        // 3. Follow live battle hotspots (75..235)
        else if (f >= 75 && f <= 235)
        {
            _demoCursorVisible = false;
            simScale = 2.4f;
            if (f == 135)
            {
                // Reinforce frontline for continuous laser/bio-plasma clash
                _world.ApplyBrush(GodPower.SpawnArmy, _demoA.X, _demoA.Y + 4, 6, false);
                _world.ApplyBrush(GodPower.SpawnArmy, _demoB.X, _demoB.Y - 4, 6, false);
            }
            if (_world.BattleHotspots.Count > 0)
            {
                var h = _world.BattleHotspots[0];
                _demoCamTarget = new Vector2(h.X * S, h.Y * S);
                _targetZoom = 2.85f;
            }
            else
            {
                _demoCamTarget = new Vector2(((_demoA.X + _demoB.X) * 0.5f) * S, ((_demoA.Y + _demoB.Y) * 0.5f) * S);
            }
        }
        // 4. Incite Rebellion on the Mechanical capital & inspect the newly born Rebel Kingdom! (240..340)
        else if (f >= 240 && f <= 265)
        {
            DemoSelectPower(GodPower.InciteRebellion, 2);
            _demoCursorVisible = true;
            _demoCursorTile = new Vector2(_demoA.X, _demoA.Y);
            _demoCamTarget = new Vector2((_demoA.X + 4) * S, (_demoA.Y + 1) * S);
            _targetZoom = 2.95f;
            if (f == 260)
            {
                var rebelTarget = _world.Settlements.FirstOrDefault(s => s.Alive && s.Id == _demoCity1)
                    ?? _world.Settlements.Where(s => s.Alive).OrderByDescending(s => s.Population).FirstOrDefault();
                if (rebelTarget != null)
                {
                    _world.ApplyBrush(GodPower.SpawnSettlers, rebelTarget.CenterX, rebelTarget.CenterY, 4, false);
                    _world.TriggerCityRebellion(rebelTarget.Id);
                    _audio.Play(SandboxSfx.RebellionDrum);
                }
            }
        }
        else if (f == 276)
        {
            _demoCursorVisible = false;
            var newestK = _world.Kingdoms.LastOrDefault(k => k.Alive);
            var inspect = newestK != null
                ? _world.Settlements.FirstOrDefault(s => s.Alive && s.KingdomId == newestK.Id)
                : _world.Settlements.FirstOrDefault(s => s.Alive);
            if (inspect != null)
            {
                _hud.InspectedSettlement = inspect;
                _view.SelectedSettlementId = inspect.Id;
                _demoCamTarget = new Vector2((inspect.CenterX + 4) * S, (inspect.CenterY + 1) * S);
                _targetZoom = 3.05f;
            }
        }
        // 5. Close card & sweep Rage Curse across dense troops for chaotic crimson finale! (345..450)
        else if (f == 345)
        {
            _hud.InspectedSettlement = null;
            _view.SelectedSettlementId = 0;
            _hud.Toast("撒下狂暴诅咒：红眼军团进入无差别混战！", duration: 3.0f);
        }
        else if (f >= 350 && f <= 410)
        {
            float t = (f - 350) / 60f;
            DemoSweepBrush(GodPower.RageCurse, 3, new Vector2(_demoA.X - 6, _demoA.Y - 4), new Vector2(_demoA.X + 8, _demoA.Y + 14), t, f > 350);
            _demoCamTarget = new Vector2(_demoA.X * S, (_demoA.Y + 4) * S);
            _targetZoom = 2.95f;
            simScale = 2.6f;
        }
        else if (f > 410)
        {
            _demoCursorVisible = false;
            simScale = 2.6f;
        }

        DemoStepFrame(simScale: simScale, camLerp: 0.08f, zoomLerp: 0.06f);

        if (_demoFrame >= 450)
        {
            GD.Print("SANDBOX_DEMO_OK clip=3");
            GetTree().Quit(0);
        }
    }

    // =========================================================================
    // CLIP 4: 3D 自由星系创世 + 戴森光环 + 舰队殖民 + 黑洞 + 轨道轰炸实时联动母星地表 (16s / 480f)
    // =========================================================================
    private void SetupDemo4SpaceAndSurfaceLink()
    {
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
        for (int i = 0; i < 60; i++) _world.StepSimulation(0.25f);
        _eventBuf.Clear();
        _world.DrainEvents(_eventBuf);
        _terrain.Sync(_world, 1.0f);

        _space.Generate(20261215, StarSystemPreset.SingleStar);
        _spaceView.Bind(_space, _terrain);
        SetSpaceMode(false, silent: true);

        var cap = _world.Settlements.FirstOrDefault(s => s.Alive);
        _demoA = cap != null ? new Vector2I(cap.CenterX, cap.CenterY) : new Vector2I(72, 74);
        _camCenter = _demoCamTarget = new Vector2(_demoA.X * S, _demoA.Y * S);
        _camZoom = _targetZoom = 3.1f;
        DemoSelectPower(GodPower.SeedMechanical, 2);
        _hud.Toast("太空纪元发射台就绪 → 立刻起飞进入 3D 自由星系！", sciFi: true, duration: 2.2f);
        ApplyCameraTransform();
    }

    private void TickDemo4()
    {
        int f = _demoFrame;
        const float dt = 1f / 30f;

        // 0..42: Start close on Era 7 2D Surface Launchpad, then lift off into 3D Star System!
        if (f < 42)
        {
            _targetZoom = Mathf.Lerp(3.1f, 1.35f, f / 42f);
            DemoStepFrame(simScale: 1.5f, camLerp: 0.08f, zoomLerp: 0.08f);
            return;
        }
        if (f == 42)
        {
            SetSpaceMode(true, silent: true);
            _audio.Play(SandboxSfx.WarpLaunch);
            _spaceView.CamYaw = 0.45f;
            _spaceView.CamPitch = 0.56f;
            _spaceView.CamFocus = _spaceView.TargetFocus = Vector3.Zero;
            _spaceView.CamDistance = _spaceView.TargetDistance = 96f;
            _spaceHud.ActiveCategory = 0;
            _spaceHud.SelectedPower = SpacePower.SpawnGasGiant;
            _spaceHud.Toast("3D 自由星系：母星实时映射 2D 地表 · 戴森环 · 太空舰队 · 黑洞 · 轨道轰炸！", 3.4f);
        }

        // 42..365: Action-packed 3D Space Sandbox showcase
        if (f < 365)
        {
            _clock += dt;
            _world.TimeScale = 2.5f;
            _world.StepSimulation(dt * 2.5f);
            _eventBuf.Clear();
            _world.DrainEvents(_eventBuf);

            _space.Step(dt * 2.8f, _world);
            _spaceEventBuf.Clear();
            if (_space.DrainEvents(_spaceEventBuf) > 0)
                _spaceView.ConsumeEvents(_spaceEventBuf, _audio);

            // Smooth orbital sweep across the star system
            _spaceView.CamYaw += dt * 0.24f;

            var star = _space.Bodies.FirstOrDefault(b => b.Alive && b.Kind == CelestialKind.Star);
            var home = _space.HomePlanet;

            // Build Dyson Ring on the central star! (85)
            if (f == 85 && star != null)
            {
                _spaceHud.ActiveCategory = 3;
                _spaceHud.SelectedPower = SpacePower.BuildDysonRing;
                _space.ApplyPower(SpacePower.BuildDysonRing, star.X, star.Y, star.Z, surface: _world);
            }
            // Deploy Blender 3D Space Station, Warship Fleet & Colony Ark! (125..155)
            if (f == 125 && home != null)
            {
                _spaceHud.ActiveCategory = 1;
                _spaceHud.SelectedPower = SpacePower.SpawnSpaceStation;
                _space.ApplyPower(SpacePower.SpawnSpaceStation, home.X + 6f, 0f, home.Z + 4f, surface: _world);
                _space.ApplyPower(SpacePower.SpawnSpaceFleet, home.X - 6f, 0f, home.Z + 5f, surface: _world);
            }
            if (f == 155)
            {
                _spaceHud.SelectedPower = SpacePower.LaunchColonyArk;
                foreach (var p in _space.Bodies.Where(b => b.Alive && b.Kind is CelestialKind.RockyPlanet or CelestialKind.IceWorld).Take(2).ToList())
                    _space.ApplyPower(SpacePower.LaunchColonyArk, p.X, p.Y, p.Z, surface: _world);
            }
            // Spawn Swirling Black Hole near a neighboring outer orbit + Asteroid Belt (dramatic devouring without eating HomePlanet!) (205)
            if (f == 205 && home != null)
            {
                _spaceHud.ActiveCategory = 0;
                _spaceHud.SelectedPower = SpacePower.SpawnBlackHole;
                _space.ApplyPower(SpacePower.SpawnBlackHole, -home.X * 0.85f, 0f, -home.Z * 0.85f, surface: _world);
                _space.ApplyPower(SpacePower.SpawnAsteroidBelt, -home.X * 0.85f, 0f, -home.Z * 0.85f, surface: _world);
                _spaceView.TargetFocus = new Vector3(-home.X * 0.4f, 0f, -home.Z * 0.4f);
                _spaceView.TargetDistance = 88f;
            }
            // Fire Orbital Strike & Throw Flaming Asteroid directly onto Home Planet! (265..315)
            if (f == 265 && home != null)
            {
                _spaceHud.ActiveCategory = 2;
                _spaceHud.SelectedPower = SpacePower.OrbitalStrike;
                _spaceView.TargetFocus = new Vector3(home.X, 0f, home.Z);
                _spaceView.TargetDistance = 38f;
                _space.ApplyPower(SpacePower.OrbitalStrike, home.X, home.Y, home.Z, surface: _world);
                _spaceHud.Toast("⚡ 发动轨道离子轰炸，直击母星地表！", 2.8f);
            }
            if (f == 295 && home != null)
            {
                _spaceHud.SelectedPower = SpacePower.ThrowAsteroid;
                _space.ApplyPower(SpacePower.ThrowAsteroid, home.X + 10f, 0f, home.Z + 8f, surface: _world);
                _space.ApplyPower(SpacePower.OrbitalStrike, home.X, home.Y, home.Z, surface: _world);
            }
            if (f == 325 && home != null)
            {
                _space.ApplyPower(SpacePower.OrbitalStrike, home.X, home.Y, home.Z, surface: _world);
            }

            _spaceView.Sync(dt);
            _spaceHud.Tick(dt);
            return;
        }

        // 365..480: Seamlessly land BACK on 2D Surface to witness real Orbital Strike craters & wildfires!
        if (f == 365)
        {
            SetSpaceMode(false, silent: true);
            _audio.Play(SandboxSfx.MeteorBoom);
            var crater = FindCraterOrCity();
            _camCenter = _demoCamTarget = new Vector2(crater.X * S, crater.Y * S);
            _camZoom = 1.6f;
            _targetZoom = 2.85f;
            _hud.Announce("🌍 返回 2D 母星地表：刚才的 3D 轨道轰炸已真实炸出陨石坑与熊熊大火！", new Color("5ceeff"));
            _hud.Toast("地表 ↔ 太空真正双向实时联动！", sciFi: true, duration: 3.4f);
        }

        DemoStepFrame(simScale: 1.6f, camLerp: 0.08f, zoomLerp: 0.08f);

        if (_demoFrame >= 480)
        {
            GD.Print("SANDBOX_DEMO_OK clip=4");
            GetTree().Quit(0);
        }
    }

    private void AdvanceDemoClip()
    {
        _demoFrame++;
        switch (_demoClip)
        {
            case 1: TickDemo1(); break;
            case 2: TickDemo2(); break;
            case 3: TickDemo3(); break;
            case 4: TickDemo4(); break;
            default: GetTree().Quit(0); break;
        }
    }
}
