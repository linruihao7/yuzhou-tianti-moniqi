using Cosmos.Core;
using Godot;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

public partial class Main
{
    private async Task<bool> ReleaseProbe(string[] args, string? frames)
    {
        string? Option(string key) => args.SkipWhile(a => a != key).Skip(1).FirstOrDefault();
        bool smoke = args.Contains("--smoke");
        if (Option("--qa07") is {} memory) await Endurance(memory, smoke);
        else if (Option("--qa05") is {} render) await FrameBenchmark(render, smoke);
        else if (frames != null && Option("--qa04") is {} broken && Option("--qa06") is {} large)
            await VerifyArchivePerformance(frames, broken, large);
        else return false;
        return true;
    }

    private async Task VerifyArchivePerformance(string frames, string broken, string large)
    {
        Check(_testing && _archivePath.Contains("test-runs"), "仅使用隔离目录");
        // Never write back to supplied originals. Use a unique scratch directory for the restored fork.
        foreach (var input in Directory.GetFiles(broken, "*.json*"))
        {
            Directory.CreateDirectory(_archivePath);
            File.Copy(input, Path.Combine(_archivePath, Path.GetFileName(input)));
        }
        Press("vault");
        int target = Array.FindIndex(_visibleSlots, s => !s.Valid && !s.IsBackup);
        Press("slot" + target);
        Check(_picked is { Valid:false } && _keys["load"].Disabled && AvailableBackup != null, "无效档应禁止加载并可定位备份");
        string file = Store.PathFor(_picked!.Id);
        byte[] original = File.ReadAllBytes(file), backup = File.ReadAllBytes(file + ".bak");
        await Capture(Path.Combine(frames,"坏档保护.png"));
        Press("findBackup"); Press("fork"); Press("confirmArchive");
        Check(_activeSlot?.Kind == "Branch" && _world.Seconds == 0, "派生分支");
        Step(World.YearSeconds);
        OpenChronicle();
        Check(_world.Reports[0].Rows[0].Outgoing == 240 && _index!.Entries.Any(e => e.Kind == "Migrate") &&
            File.ReadAllBytes(file).SequenceEqual(original) && File.ReadAllBytes(file + ".bak").SequenceEqual(backup), "备份恢复或历史失败");
        await Capture(Path.Combine(frames, "恢复编年史.png"));
        GD.Print($"QA04_OK original=unchanged backup=unchanged branch=1 outgoing=240 chronicle=1 digest={_world.Digest()}");
        CloseBoard();

        _store = new SaveStore(large);
        _activeSlot = _picked = _leftSlot = _rightSlot = null;
        _group = 0;
        var clock = Stopwatch.StartNew();
        Press("vault");
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        double listMs = clock.Elapsed.TotalMilliseconds;
        var first = _slots.Single(s => s.Valid && s.Name == "十万·原档");
        var second = _slots.Single(s => s.Valid && s.Name == "十万·分支");
        SelectSaved(first); Press("load");
        clock.Restart();
        Press("confirmArchive");
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        double singleMs = clock.Elapsed.TotalMilliseconds;
        Check(_activeSlot == first && _world.Paused && _board == Board.None, "实际加载失败");
        var digest = _world.Digest();
        Press("vault"); SelectSaved(first); Press("setLeft"); SelectSaved(second); Press("setRight");
        clock.Restart();
        Press("compare");
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        double pairMs = clock.Elapsed.TotalMilliseconds;
        var result = _comparison!;
        Check(result.Aligned && result.Left.Digest() == digest && result.Differences.Count == 1 &&
            result.RightMetrics[0].Stock - result.LeftMetrics[0].Stock == 60, "同年对照分支差异");
        await Capture(Path.Combine(frames,"十万条历史.png"));
        int left = new Chronicle(result.Left).Entries.Count;
        int right = new Chronicle(result.Right).Entries.Count;
        bool ok = left >= 100000 && right == left + 1 && singleMs < 5000 && pairMs < 10000;
        GD.Print($"QA06_{(ok ? "OK" : "FAIL")} left={left} right={right} delta=60 catalog_ms={listMs:F2} load_ms={singleMs:F2} pair_ms={pairMs:F2} digest={digest}");
        Check(ok, "QA06 总数或预算");
    }
}
