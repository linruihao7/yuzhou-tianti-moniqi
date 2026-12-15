using Cosmos.Core;
using Godot;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

public partial class Main
{
    private void BeginBenchmark()
    {
        StartTide(20261212, CivSettings.FarTide with { Ecological = true, Frontier = true });
        CloseBoard();
        Check(!_surface && _world.Frontier && _world.Settings.Interstellar && _world.Messages.Count == 1, "双文明星图");
        SetRun(1);
    }

    // Time real frame boundaries. Input goes only to this viewport, never to the host desktop.
    private async Task FrameBenchmark(string output, bool smoke)
    {
        Check(DisplayServer.GetName() != "headless" && GetWindow().Size == new Vector2I(1920, 1080), "QA05 需要真实 1080p 帧");
        BeginBenchmark();
        var center = _atlas.Position + _atlas.Size / 2;
        var samples = new List<double>(40000);
        var pauses = new List<double>();
        int zooms = 0;
        double nextZoom = 0, nextPause = 2;
        string file = Path.Combine(output, "frames.csv");
        using var data = new StreamWriter(new FileStream(file, FileMode.CreateNew, System.IO.FileAccess.Write, FileShare.Read));
        data.WriteLine("frame,elapsed_ms,frame_ms,zoom_steps,pause_ms");
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        var run = Stopwatch.StartNew();
        double last = 0;
        while (last < (smoke ? 6 : 600))
        {
            if (last >= nextZoom)
            {
                var wheel = zooms % 16 < 8 ? MouseButton.WheelUp : MouseButton.WheelDown;
                var before = _atlas.BodyPoint(2).DistanceTo(_atlas.BodyPoint(0));
                foreach (bool down in new[] { true, false })
                    GetViewport().PushInput(new InputEventMouseButton { Position = center, GlobalPosition = center,
                        Pressed = down, ButtonIndex = wheel }, true);
                var after = _atlas.BodyPoint(2).DistanceTo(_atlas.BodyPoint(0));
                Check(wheel == MouseButton.WheelUp ? after > before : after < before, "QA05 缩放未生效");
                zooms++;
                nextZoom += .25;
            }
            double latency = 0;
            if (last >= nextPause)
            {
                var input = Stopwatch.StartNew();
                Shortcut(Key.Space);
                Check(_world.Paused, "QA05 pause");
                long frozen = _world.Seconds;
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                latency = input.Elapsed.TotalMilliseconds;
                Check(_world.Seconds == frozen, "QA05 暂停未冻结");
                pauses.Add(latency);
                nextPause += 10;
            }
            else
            {
                if (_world.Paused) Shortcut(Key.Space);
                Tick(Math.Min(.5, GetProcessDeltaTime()));
            }
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            double now = run.Elapsed.TotalSeconds;
            double ms = (now - last) * 1000;
            samples.Add(ms);
            data.WriteLine($"{samples.Count},{1000 * now:F4},{ms:F4},{zooms},{latency:F4}");
            if (samples.Count % 300 == 0) data.Flush();
            last = now;
        }
        samples.Sort();
        double p95 = samples[(int)Math.Ceiling(.95 * samples.Count) - 1];
        bool good = p95 <= 33 && pauses.Max() < 200 && zooms >= (smoke ? 20 : 2399) &&
            pauses.Count >= (smoke ? 1 : 60) && _world.Reports.Count > 0;
        GD.Print($"QA05_{(smoke ? "SMOKE" : good ? "OK" : "FAIL")} seconds={last:F3} size=1920x1080 frames={samples.Count} zoom={zooms} pauses={pauses.Count} p95_ms={p95:F4} worst_pause_ms={pauses.Max():F4} years={_world.Reports.Count}");
        Check(good, "QA05 frame budget or controls");
    }

    // The same game process keeps running. Only the fixed 120-year world and its history are reset.
    private async Task Endurance(string output, bool smoke)
    {
        Check(DisplayServer.GetName() == "headless" && AudioServer.GetDriverName() == "Dummy", "QA07 仅限无窗口静音");
        using var game = Process.GetCurrentProcess();
        var file = Path.Combine(output, "memory.csv");
        using var data = new StreamWriter(new FileStream(file, FileMode.CreateNew, System.IO.FileAccess.Write, FileShare.Read)) { AutoFlush = true };
        data.WriteLine("elapsed_s,utc,cycle,year,private_bytes,working_set_bytes,managed_bytes,largest_gap_s");
        string? expected = null;
        int cycles = 0, samples = 0;
        double last = 0, gap = 0, nextSample = 0;
        double limit = smoke ? 8 : 86400;
        var run = Stopwatch.StartNew();
        BeginBenchmark();
        SetRun(2);
        while (true)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Tick(.1);
            int years = _world.Reports.Count;
            if (years == 120)
            {
                var digest = _world.Digest();
                expected ??= digest;
                Check(expected == digest && _world.RadioHistory.Count == 5 && _world.Messages.Count == 2, "QA07 固定场景出现偏差");
                cycles++;
                BeginBenchmark();
                SetRun(2);
            }
            double now = run.Elapsed.TotalSeconds;
            gap = Math.Max(gap, now - last);
            last = now;
            Check(gap <= 120, "QA07 运行中断或设备挂起，需重新计时");
            if (now >= nextSample || now >= limit)
            {
                game.Refresh();
                data.WriteLine($"{now:F4},{DateTime.UtcNow:O},{cycles},{_world.Reports.Count},{game.PrivateMemorySize64},{game.WorkingSet64},{GC.GetTotalMemory(false)},{gap:F4}");
                nextSample += smoke ? 1 : 30;
                samples++;
            }
            if (now >= limit) break;
        }
        Check(cycles >= (smoke ? 1 : 2000), "QA07 循环次数不足");
        GD.Print($"QA07_{(smoke ? "SMOKE" : "COMPLETE")} seconds={last:F3} cycles={cycles} samples={samples} digest={expected}");
    }
}
