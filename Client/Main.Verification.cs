using Godot;
using Cosmos.Core;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

/// <summary>Only runs when explicitly requested by a background verification command.</summary>
public partial class Main
{
    private async Task CloseVerification(int result = 0)
    {
        StopFeedback();
        // The frame clock can be accelerated by a capture tool. The audio thread uses wall time.
        var start = Time.GetTicksMsec();
        while (Time.GetTicksMsec() - start < 250)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        GetTree().Quit(result);
    }

    private async void Verify(string[] args)
    {
        try
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            var folder = args.SkipWhile(a => a != "--frames").Skip(1).FirstOrDefault();
            if(args.Contains("--revision-archive"))
            {
                CheckRevisionArchives();
                await CloseVerification();
                return;
            }
            if (folder != null)
            {
                if (DisplayServer.GetName() == "headless") throw new InvalidOperationException("No rendering driver");
                Directory.CreateDirectory(folder);
                GD.Print($"RENDER  {RenderingServer.GetVideoAdapterName()}   {GetWindow().Size}   screen={DisplayServer.ScreenGetSize()}   RAM={OS.GetMemoryInfo()["physical"]}");
                if (args.Contains("--vista"))
                {
                    StartVista();
                    await VistaScreens(folder,args);
                    GD.Print("VISTA_FRAMES_OK");
                    await CloseVerification();
                    return;
                }
                if (args.Contains("--film"))
                {
                    await Film(folder);
                    GD.Print("FILM_OK");
                    await CloseVerification();
                    return;
                }
            }

            if (await ReleaseProbe(args, folder))
            {
                await CloseVerification();
                return;
            }
            if (folder == null && args.Contains("--pathscheck"))
            {
                await CheckCorrections();
                await CloseVerification();
                return;
            }

            async Task Snapshot(string name)
            {
                if (folder == null) return;
                await Capture(Path.Combine(folder, name + ".png"));
            }
            string start = _world.Digest();
            Check(_world.Paused && Area == 0 && _world.Farm(0).Harvest == 96, "initial forecast");
            Check(GetThemeDefaultFont().HasChar('岬') && GetThemeDefaultFont().HasChar('湾'), "Chinese glyphs");
            var bundled = GD.Load<FontFile>("res://NotoSansSC-VF.ttf");
            Check(bundled.HasChar('岬') && bundled.HasChar('湾') && bundled.HasChar('汐'), "packaged font");
            GD.Print("M8_FONT_OK  Noto Sans SC  岬湾汐");
            CheckRoundTrip(args);
            await Snapshot("00-council");
            VerifyAccess();
            OpenAccess();
            await Snapshot("辅助设置");
            ChangeAccessSize(true);
            await Snapshot("大字设置");
            CloseBoard();
            await Snapshot("大字白湾");
            ChangeAccessSize(false);
            await VerifySlice(Snapshot);
            await VerifyWinter(Snapshot);
            await VerifyArchive(args, Snapshot);
            await VerifyEra(args, Snapshot);
            await VerifyRelay(args, Snapshot);
            await VerifyRadio(args, Snapshot);
            VerifyFeedback();
            Check(start == _world.Digest(), "M2 restart after experiments");
            Press("system");
            await Snapshot("01-system");
            for (int id = 0; id < 5; id++)
            {
                Click(_atlas.Position + _atlas.BodyPoint(id));
                Check(_body == id, $"body click: {id} selected {_body}");
            }
            Press("body2");
            Press("track");
            Check(_atlas.Following, "follow");
            Press("speed2");
            Tick(.1);
            Check(_world.Seconds == World.YearSeconds && _world.AnnualDigests.Count == 1, "speed 10");
            Check(_atlas.BodyPoint(2).DistanceTo(_atlas.Size / 2) < .1f, "tracking center");
            Press("fit");
            Press("play");
            Check(!_atlas.Following && _world.Paused, "pause");
            Press("day");
            Press("year");
            Check(_world.Day == 2 && _world.Year == 3 && _world.NaturalFactor == 1, "step day and year");
            Step(269 * World.DaySeconds);
            Check(_world.Seconds == 1000 * World.DaySeconds, "day 1000");
            VerifyCamera();
            Press("reset"); Press("apply");
            Check(start == _world.Digest(), "same seed restart");
            Press("system");

            for (int p = 1; p <= 3; p++)
            {
                Press($"body{p}");
                Press("surface");
                for (int i = 0; i < 12; i++)
                {
                    Click(_atlas.Position + _atlas.RegionPoint(i));
                    Check(_surface && _body == p && Area == i, $"area click: {p}/{i}");
                }
                Press("yield"); Check(_resources, "resource overlay");
                Press("climate"); Check(!_resources, "climate overlay");
            }
            Check(start == _world.Digest(), "views must not mutate world");
            Press("bay");
            Check(_body == 2 && Area == 0 && _surface, "locate bay");
            await Snapshot("02-coast");
            Press("orbit"); Press("trial");
            Check(_world.Farm(0, _preview).Shortage == 34 && _world.Farm(1, _preview).Remaining == 92, "orbit 1.08");
            await Snapshot("03-preview");
            Press("system");
            await Snapshot("04-orbits");
            Shortcut(Key.Escape);
            Check(!Editing && start == _world.Digest(), "cancel preview");
            Shortcut(Key.Key1);
            Press("light");
            Tick(1);
            Check(_world.Paused && _world.Seconds == 0, "preview freezes running clock");
            Press("cancel");
            Check(!_world.Paused && start == _world.Digest(), "restore running clock");
            Shortcut(Key.Space);
            Check(_world.Paused, "space pause");
            Press("orbit");
            _slider.Value = 2;
            Check(_preview is { Clamped: true } && Math.Abs(_preview.Value - 1.47) < 1e-8, "nearest orbit");
            Press("trial"); Press("apply");
            Check(_world.Events.Count == 2 && _world.Farm(0).Harvest == 42, "confirm orbit");
            await Snapshot("调轨反馈");
            Press("orbit"); Press("base"); Press("apply");
            Check(_world.Farm(0).Harvest == 96 && _world.Events.Count == 3, "return to 1.00");
            Press("light"); Press("trial");
            Check(Enumerable.Range(1, 3).All(i => _world.Climate(i, 0, _preview).Flux < _world.Climate(i, 0).Flux), "light affects three planets");
            await Snapshot("05-light");
            Press("apply"); Press("records");
            Check(_board == Board.Chronicle && _world.Events.Count == 4, "history");
            Press("category2");
            await Snapshot("06-history");
            Press("event0"); Press("locate"); Check(_body == 0 && _board == Board.None, "history target");
            Press("reset"); Press("apply"); Press("system");
            Press("speed2");
            for (int i = 0; i < 100; i++) { Pick(i % 5); Tick(.1); }
            var expected = new World(_world.Seed);
            expected.Step(100 * World.YearSeconds);
            Check(_world.AnnualDigests.SequenceEqual(expected.AnnualDigests), "100-year camera run");
            GD.Print($"COSMOS_VERIFY_OK  5 bodies  36 areas  100 years  digest={_world.Digest()}");
            StartVista();
            await VistaScreens(folder,args);
            await CloseVerification();
        }
        catch (Exception error)
        {
            GD.PrintErr("VERIFY_FAILED  " + error);
            await CloseVerification(1);
        }
    }

    // A minimal replay fixture, deliberately separate from future player saves.
    private static void CheckRoundTrip(string[] args)
    {
        string? root = args.SkipWhile(a => a != "--probe").Skip(1).FirstOrDefault();
        if (root == null) return;
        var path = Path.Combine(root, "中文路径验证", "白湾试验.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var w = new World();
        w.Step(World.DaySeconds);
        Check(w.Confirm(w.PreviewOrbit(2, 1.08)), "fixture orbit");
        File.WriteAllText(path, System.Text.Json.JsonSerializer.Serialize(new
        {
            w.Seed, w.Seconds, w.Events[1].TargetId, w.Events[1].Value, Hash = w.Digest()
        }));
        using var json = System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(path));
        var data = json.RootElement;
        var replay = new World(data.GetProperty("Seed").GetInt32());
        replay.Step(data.GetProperty("Seconds").GetInt64());
        Check(replay.Confirm(replay.PreviewOrbit(data.GetProperty("TargetId").GetInt32(),
            data.GetProperty("Value").GetDouble())) && replay.Digest() == data.GetProperty("Hash").GetString(), "fixture replay");
        GD.Print("PROBE_OK  中文路径验证/白湾试验.json  " + replay.Digest());
        File.WriteAllText(Path.Combine(root, "Godot-LICENSE.txt"), Engine.GetLicenseText());
        File.WriteAllText(Path.Combine(root, "Godot-COPYRIGHT.json"), Json.Stringify(Engine.GetCopyrightInfo(), "  "));
        File.WriteAllText(Path.Combine(root, "Godot-THIRD-PARTY.json"), Json.Stringify(Engine.GetLicenseInfo(), "  "));
    }

    private static void Check(bool condition, string why)
    {
        if (!condition) throw new InvalidOperationException(why);
    }

    private void Shortcut(Key code)
    {
        foreach (bool down in new[] { true, false })
            GetViewport().PushInput(new InputEventKey { Pressed = down, Keycode = code }, true);
    }

    private void VerifyCamera()
    {
        var start = _world.Digest();
        for (int i = 0; i < 5; i++)
        {
            Click(_atlas.Position + _atlas.BodyPoint(i));
            Check(_body == i, $"day 1000: select {i}");
        }
        Shortcut(Key.F);
        Check(_atlas.Following && _atlas.BodyPoint(4).DistanceTo(_atlas.Size / 2) < .1f, "satellite follow");
        Press("fit");
        Vector2 center = _atlas.Position + _atlas.Size / 2;
        float initialSize = _atlas.BodyPoint(2).DistanceTo(_atlas.BodyPoint(0));
        foreach (bool down in new[] { true, false })
            GetViewport().PushInput(new InputEventMouseButton { Position = center, GlobalPosition = center,
                Pressed = down, ButtonIndex = MouseButton.WheelUp }, true);
        Check(_atlas.BodyPoint(2).DistanceTo(_atlas.BodyPoint(0)) > initialSize, "wheel zoom");
        var delta = new Vector2(31, -28);
        GetViewport().PushInput(new InputEventMouseButton { Position = center, GlobalPosition = center,
            Pressed = true, ButtonIndex = MouseButton.Middle, ButtonMask = MouseButtonMask.Middle }, true);
        GetViewport().PushInput(new InputEventMouseMotion { Position = center + delta, GlobalPosition = center + delta,
            Relative = delta, ButtonMask = MouseButtonMask.Middle }, true);
        GetViewport().PushInput(new InputEventMouseButton { Position = center + delta, GlobalPosition = center + delta,
            Pressed = false, ButtonIndex = MouseButton.Middle }, true);
        Check(_atlas.BodyPoint(0).DistanceTo(_atlas.Size / 2 + delta) < .1f, "drag to pan");
        Press("fit");
        Check(_world.Digest() == start, "day 1000: camera isolation");
        GD.Print("CAMERA_OK  day=1000  selection  follow  zoom  pan  reset");
    }

    private void Click(Vector2 position)
    {
        var viewport = GetViewport();
        viewport.PushInput(new InputEventMouseMotion { Position = position, GlobalPosition = position }, true);
        foreach (bool down in new[] { true, false })
            viewport.PushInput(new InputEventMouseButton
            {
                Position = position, GlobalPosition = position, Pressed = down,
                ButtonIndex = MouseButton.Left, ButtonMask = down ? MouseButtonMask.Left : 0
            }, true);
    }

    private void Press(string id)
    {
        var key = _keys[id];
        Check(key.IsVisibleInTree() && !key.Disabled, "Control unavailable: " + id);
        Click(key.Position + key.Size / 2);
    }

    private async Task Capture(string path)
    {
        if (SpaceFinish.Comparing && FinishProofPath(path))
        {
            await CaptureFinishPair(path);
            return;
        }
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var frame = GetViewport().GetTexture().GetImage();
        Check(frame.SavePng(path) == Error.Ok, "frame write");
    }

    private async Task Film(string folder)
    {
        // Capture only the Godot viewport. Input stays inside this scene tree.
        for (int i = 0; i < 450; i++)
        {
            switch (i)
            {
                case 0: break;
                case 21: Press("access"); break;
                case 42: Press("option0On"); Press("option1On"); break;
                case 69: Press("exitBoard"); break;
                case 93: Press("access"); Press("accessReset"); Press("exitBoard"); Press("origins"); break;
                case 117: Press("startOrigin"); break;
                case 140: Press("radioNext"); break;
                case 169: Press("radioNext"); Press("radioStage2"); break;
                case 192: Press("radioStage3"); break;
                case 209: Press("radioNext"); break;
                case 232: Press("radioTrace"); break;
                case 242: Press("link0"); break;
                case 253: Press("link0"); break;
                case 267: Press("exitBoard"); Press("radio"); Press("skyTab"); break;
                case 285: Press("skyAnswer"); break;
                case 303: Press("apply"); break;
                case 325: Press("radio"); Press("skyYear"); Press("skyAnswer"); Press("apply"); break;
                case 338: Press("radio"); Press("skyYear"); break;
                case 378: Press("skyAnswer"); break;
                case 405: Press("apply"); Press("radio"); Press("skyYear"); break;
            }
            await Capture(Path.Combine(folder, $"demo-{i:000}.png"));
        }
    }
}
