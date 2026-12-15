using Cosmos.Core;
using Godot;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

public partial class Main
{
    private void SelectSaved(SaveSlot slot)
    {
        Press("group0");
        int index = Array.FindIndex(_visibleSlots, s => s.RevisionId == slot.RevisionId && s.IsBackup == slot.IsBackup);
        Check(index >= 0, "requested file missing " + slot.Name);
        while (_slotPage < index / SlotsPerPage) Press("older");
        Press($"slot{index % SlotsPerPage}");
        Check(_picked?.RevisionId == slot.RevisionId, "select " + slot.Name);
    }

    private async Task VerifyArchive(string[] args, Func<string,Task> capture)
    {
        Check(_testing && _archivePath.Contains("test-runs"), "test store sandbox");
        _archivePath = Path.Combine(_archivePath, "分支测试");
        _store = null;
        string start = _world.Digest();
        Press("jump");
        Check(_shelf == Shelf.Jump, "time panel");
        Press("toEvent");
        Check(_world.Paused && _world.Seconds == 0 && Area == 0 && _jumpNotice.Contains("进入寒潮"), "jump to first cold");
        Press("jump"); Press("watch0"); Press("watch2"); Press("watch3");
        Press("inCiv1");
        Press("toEvent");
        Check(_world.Digest() == start && _archiveWarning, "miss preserves time");
        Press("exitBoard");
        Press("orbit"); Press("trial"); Press("apply");
        Check(Store.List().Single().Kind == "Auto" && Store.Load(Store.List()[0].Id).Digest() == start, "before orbit");
        var upwind = _world.Digest();
        Press("jump"); Press("watch3"); Press("watch5"); Press("watch4"); Press("watch1");
        Check(_watch.Count == 3 && _archiveWarning, "at most three watch items");
        Press("watch4"); Press("watch5");
        await capture("事件快进");
        Press("toEvent");
        Check(_world.Paused && _yearView == 1 && _world.Seconds == World.YearSeconds && Selected?.Outgoing == 240,
            "jump stops on first migration");
        await capture("自动暂停");
        Press("vault");
        _saveName.Text = "白湾 · 调轨后过冬";
        Press("newSave");
        var far = _activeSlot!;
        Check(far is { Valid: true, Kind: "Manual" } && Store.Load(far.Id).Digest() == _world.Digest(), "Chinese manual save");
        Press("setLeft");
        Press("exitBoard");
        Press("records"); Press("category2");
        Check(_rewindSlot != null && _entry?.Kind == "Orbit", "rewind available");
        await capture("干涉回退");
        Press("rewind");
        Check(_pendingAction == "rewind", "explicit rollback");
        Press("confirmArchive");
        Check(_world.Digest() == start && _world.BranchId != far.BranchId && _activeSlot?.Kind == "Branch", "independent rewind");
        Check(Store.Load(far.Id).Reports[0].Rows[0].Outgoing == 240, "original history intact");

        Press("orbit"); Press("trial"); Press("apply");
        Check(_world.Digest() == upwind, "identical until second intervention");
        Press("aid"); Press("apply"); Press("resolve");
        Check(Selected is { Aid: 60, Remaining: 26, Outgoing: 0 }, "aid branch C");
        string fed = _world.Digest();
        Press("vault"); _saveName.Text = "新分支 · 送粮过冬"; Press("updateSave"); Press("confirmArchive");
        var helped = _activeSlot!;
        Check(helped.Kind == "Branch" && helped.Name == "新分支 · 送粮过冬" && helped.ParentId != "" &&
            Store.Load(helped.Id, true).Digest() == start && Store.Load(helped.Id).Digest() == fed, "update keeps previous backup");
        Press("setRight");
        await capture("存档与分支");
        Press("compare");
        Check(_comparison is { Aligned: true } pair && pair.Differences.Count == 1 &&
            pair.LeftMetrics[0].Migrated == 240 && pair.RightMetrics[0].Migrated == 0 && pair.RightMetrics[0].Stock == 26,
            "same-year comparison");
        await capture("首年对照");
        Press("metric1"); Check(_comparison!.RightMetrics[1].Stock == 92, "other civ comparison");
        Press("metric0");
        Press("replayRight");
        Check(_steps[0].Kind == "Natural" && _playFrame!.Digest() == start, "replay starts before inputs");
        Press("nextInput");
        Check(_steps[_cursor].Kind == "Orbit" && _playFrame!.Digest() == upwind, "same-second replay before aid");
        Press("playToggle"); AdvanceReplay(2);
        Check(_playing && _steps[_cursor] is { IsCommand: true, Kind: "Aid" } && _playFrame!.Civilizations[0].Stock == 84,
            "play to intervention");
        Press("playToggle");
        await capture("高亮干涉");
        Press("playNext"); Check(_steps[_cursor].IsAnnual && _playFrame!.Digest() == fed, "annual event highlighted");
        await capture("历史重放");
        Press("playLast"); Press("playFirst"); Shortcut(Key.Right); Shortcut(Key.Left);
        Check(_cursor == 0 && _world.Digest() == fed, "replay keyboard and isolation");
        Press("shelf0");
        var earlier = _slots.First(s => s.Kind == "Auto" && s.NextCommandId == 2);
        SelectSaved(earlier);
        Press("setLeft"); Press("compare");
        Check(_comparison is { Aligned: false } && _comparison.LeftMetrics.Count == 0, "mismatch");
        await capture("等待对齐");
        Press("align");
        Check(_comparison!.Aligned && _temporaryAlignment && _comparison.LeftMetrics[0].Migrated == 240 &&
            Store.Load(earlier.Id).Digest() == upwind && Store.Load(helped.Id).Digest() == fed, "advance earlier copy only");
        await capture("副本对齐");
        Press("align"); Check(!_comparison.Aligned, "discard copy");
        Press("shelf0"); SelectSaved(far); Press("load"); Press("confirmArchive");
        Check(_world.Paused && _world.Reports[0].Rows[0].Outgoing == 240 && _activeSlot?.Id == far.Id, "reload migration");
        Press("vault"); SelectSaved(helped); Press("load"); Press("confirmArchive");
        Check(_world.Digest() == fed && _world.Paused, "reload relief");
        Press("records"); Press("category2");
        Press("event" + Array.FindIndex(_results, e => e.Kind == "Aid"));
        Press("rewind"); Press("confirmArchive");
        Check(_world.Digest() == upwind && _activeSlot?.ParentId == earlier.Id, "rewind to before gift");
        Press("records"); Press("category2");
        Press("event" + Array.FindIndex(_results, e => e.Kind == "Orbit"));
        Press("rewind"); Press("confirmArchive");
        Check(_world.Digest() == start && Store.Load(helped).Digest() == fed, "rewind inherited orbit on new branch");
        Press("vault"); SelectSaved(helped); Press("load"); Press("confirmArchive");
        Press("vault"); Press("samples"); Press("confirmArchive");
        Check(_comparison is { Aligned: true } sample && sample.Left.Reports.Count == 10 && sample.Right.Reports.Count == 10 &&
            sample.Differences.Count == 1 && _world.Digest() == fed, "independent 10 year sample branches");
        await capture("十年对照");
        VerifySecondProcess(args);
        Press("cycleLeft"); Check(CanCompare && _comparison!.Differences.Count > 1, "third history");
        Press("nextDiff"); Press("prevDiff");
        Press("shelf0"); Press("group2");
        Check(_visibleSlots.All(s => s.Kind == "Branch" && !s.IsBackup), "branches filter");
        Press("group3"); Check(_visibleSlots.Length == 3, "snapshot filter");
        Press("group4"); Check(_visibleSlots.All(s => s.IsBackup), "backups filter");
        Press("exitBoard");

        // Damage only a file created in this run's unique test directory.
        var badPath = Store.PathFor(helped.Id);
        var bytes = File.ReadAllBytes(badPath);
        File.WriteAllBytes(badPath, bytes[..(bytes.Length - 80)]);
        Press("vault"); Press("group0");
        while (!_keys["older"].Disabled) Press("older");
        int pos = Array.FindIndex(_visibleSlots, s => s.Id == helped.Id && !s.IsBackup);
        Press("slot" + pos % SlotsPerPage);
        Check(_picked is { Valid: false } && _keys["load"].Disabled && _world.Digest() == fed, "corrupt file retained");
        await capture("损坏保护");
        Press("findBackup");
        Check(_group == 4 && _picked is { Valid: true, IsBackup: true } && _picked.Id == helped.Id,
            "direct link selects the backup of the damaged slot");
        await capture("定位备份");
        Press("fork"); Press("confirmArchive");
        Check(_activeSlot!.Id != helped.Id && _world.Digest() == start &&
            File.ReadAllBytes(badPath).SequenceEqual(bytes[..(bytes.Length - 80)]), "restore to new branch");
        var validStore = Store;
        string validPath = _archivePath;
        _archivePath = badPath;
        _store = new SaveStore(badPath);
        Press("aid"); Press("apply");
        Check(_board == Board.SnapshotError && _world.Digest() == start && _world.Paused, "failed write blocks apply");
        await capture("写盘失败");
        Press("dropEdit"); Check(_world.Digest() == start && !Editing, "cancel failed snapshot");
        Press("aid"); Press("apply"); Press("withoutSnapshot");
        Check(_world.Civilizations[0].Stock == 84 && _world.NextCommandId == 2, "explicit commit without snapshot");
        _archivePath = validPath;
        _store = validStore;
        Press("reset"); Press("apply");
        Check(_world.Digest() == start && _activeSlot == null, "restart after M4");
        GD.Print($"M4_ARCHIVE_OK   cold=0   jump=240   B=240   C=26   synced=copy   replay=ordered   backup=isolated   rewind=nested   hash={fed}");
    }

    private void VerifySecondProcess(string[] args)
    {
        var folder = args.SkipWhile(a => a != "--write-pair").Skip(1).FirstOrDefault();
        if (folder != null)
        {
            Directory.CreateDirectory(folder);
            foreach (var slot in new[] { _leftSlot!, _rightSlot! })
                File.Copy(Store.PathFor(slot.Id), new SaveStore(folder).PathFor(slot.Id));
            GD.Print("M4_HANDOFF_WRITE   B+C   10y");
        }
        folder = args.SkipWhile(a => a != "--read-pair").Skip(1).FirstOrDefault();
        if (folder == null) return;
        var source = new SaveStore(folder);
        var pair = source.List().Where(s => s.Valid).OrderBy(s => s.Name).ToArray();
        Check(pair.Length == 2 && pair[0].BranchId != pair[1].BranchId && pair[0].ParentRevisionId == pair[1].ParentRevisionId,
            "separate executable reads two sibling branches");
        var b = source.Load(pair[0].Id);
        var c = source.Load(pair[1].Id);
        Check(b.Digest() == _comparison!.Left.Digest() && c.Digest() == _comparison.Right.Digest() &&
            b.Reports[0].Rows[0].Outgoing == 240 && c.Reports[0].Rows[0].Remaining == 26, "restart replay exact");
        GD.Print($"M4_HANDOFF_READ   B={b.Digest()}   C={c.Digest()}");
    }
}
