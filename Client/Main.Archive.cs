using Cosmos.Core;
using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

public partial class Main
{
    private enum Shelf { Saves, Compare, Replay, Jump }
    private Shelf _shelf;
    private static readonly string[] ShelfTitles = ["存档与分支", "同年对照", "历史重放", "事件快进"];
    private readonly LineEdit _saveName = new();
    private string _archivePath = "";
    private SaveStore? _store;
    private SaveStore Store => _store ??= new SaveStore(_archivePath);
    private SaveSlot? _activeSlot, _picked, _rewindSlot, _leftSlot, _rightSlot;
    private SaveSlot[] _slots = [], _visibleSlots = [];
    private string _archiveNote = "", _pendingAction = "", _snapshotIssue = "";
    private bool _archiveWarning;
    private int _group, _slotPage;
    private const int SlotsPerPage = 6;
    private static readonly string[] Groups = ["全部", "命名", "分支", "快照", "备份"];

    private void SetupArchive()
    {
        var args = OS.GetCmdlineUserArgs();
        bool isolated = args.Contains("--verify") || args.Contains("--frames") || args.Contains("--check-close");
        _archivePath = ProjectSettings.GlobalizePath(isolated
            ? "user://test-runs/" + Guid.NewGuid().ToString("N") : "user://"+World.SaveDirectory(World.ReleaseChapter));
        _saveName.MaxLength = 20;
        _saveName.PlaceholderText = "起个名字，留空则自动命名";
        _saveName.ClearButtonEnabled = true;
        _saveName.Visible = false;
        _saveName.AddThemeFontSizeOverride("font_size", 15);
        _saveName.AddThemeColorOverride("font_color", White);
        _saveName.AddThemeColorOverride("font_placeholder_color", Faint);
        _saveName.AddThemeColorOverride("caret_color", Aqua);
        foreach (var key in new[] { "normal", "focus" })
        {
            var style = new StyleBoxFlat { BgColor = Ink, BorderColor = key == "normal" ? Line : Aqua,
                ContentMarginLeft = 12, ContentMarginRight = 12 };
            style.SetBorderWidthAll(1);
            _saveName.AddThemeStyleboxOverride(key, style);
        }
        _saveName.TextSubmitted += _ => _saveName.ReleaseFocus();
        AddChild(_saveName);
    }

    private string Clip(string text, float width, int size = 15)
    {
        size = AccessSize(size);
        var font = GetThemeDefaultFont();
        if (font.GetStringSize(text, fontSize: size).X <= width) return text;
        int n = Math.Min(text.Length, (int)(width / size * 2));
        while (n > 0 && font.GetStringSize(text[..n] + "…", fontSize: size).X > width) n--;
        if (n > 0 && char.IsHighSurrogate(text[n - 1])) n--;
        return text[..n] + "…";
    }

    private static string SlotKind(SaveSlot s) => s.IsBackup ? "备份" : !s.Valid ? "主档" :
        s.Kind switch { "Auto" => "快照", "Branch" => "分支", _ => "命名" };
    private static string When(long seconds) =>
        $"第 {seconds / World.YearSeconds + 1} 年  {seconds / World.DaySeconds % 365 + 1:000} 日";
    private static string When(World w) => w.Geological ? "地质 " + SpanText(w.Seconds) : When(w.Seconds - w.SocialEpoch);
    private static string When(SaveSlot slot) => slot.Geological ? "地质 " + SpanText(slot.Seconds) : When(slot.Seconds - slot.SocialEpoch);
    private static string ToolName(string kind) => kind switch
    {
        "EmberControl"=>"恒星工程与星际航行", "LakeControl"=>"行星工程调度", "HavenControl"=>"旋转城调度", "ForgeControl"=>"太空工业调度", "IceControl"=>"探冰任务调度", "StationSupply"=>"空间站补给", "StationModule"=>"舱段调度",
        "Influence"=>"地表行动", "Orbit" => "调轨", "Light" => "调光", "Aid" => "赐粮", "Signal" => "发光", "Seed" => "播种", "Inspire" => "启迪", "Port"=>"航站调度", "Guard"=>"防护", "Rain"=>"局地降水", "Road" => "道路调度", _ => "干涉"
    };

    private static bool DiskProblem(Exception error) =>
        error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException
            or InvalidOperationException or NotSupportedException or System.Security.SecurityException;

    private bool SnapshotBefore(Preview edit)
    {
        try
        {
            string place = edit.RegionId < 0 ? _world.Bodies[edit.TargetId].Name : _world.Regions(edit.TargetId)[edit.RegionId].Name;
            Store.Snapshot(_world, $"{place} · {ToolName(edit.Kind)}前 #{edit.Id}");
            return true;
        }
        catch (Exception e) when (DiskProblem(e))
        {
            _snapshotIssue = e switch
            {
                UnauthorizedAccessException => "没有写入权限。请检查存档目录是否只读。",
                IOException when File.Exists(_archivePath) => "存档目录已被同名文件占用，无法创建文件夹。",
                IOException => "无法写入文件。请检查剩余空间，或确认存档没有被其他程序占用。",
                _ => e.Message
            };
            _board = Board.SnapshotError;
            Refresh();
            return false;
        }
    }

    private void ResolveSnapshotError(bool ignore)
    {
        _board = Board.None;
        ApplyEdit(ignore, skipSnapshot: ignore);
    }

    private void ErrorKeys(float x, float y)
    {
        KeyAt("dropEdit", "取消干涉   Esc", x + 256, y + 452, 180, 47, 2);
        KeyAt("retrySnapshot", "重试保存", x + 448, y + 452, 159, 47, 1);
        KeyAt("withoutSnapshot", "放弃本次回退并继续", x + 619, y + 452, 258, 47, 3);
    }

    private void DrawSnapshotError(float x, float y)
    {
        DrawRect(new(x + 222, y + 178, 694, 357), Panel);
        Words("干涉前快照未能保存", x + 256, y + 226, 25, Gold);
        Words("时间已暂停，干涉尚未执行。可以清理空间后重试，或取消操作。", x + 256, y + 281, 16, White);
        Wrap(_snapshotIssue, x + 256, y + 327, 615, 14, Rose, 3);
        Words("选择继续后，这次干涉将没有对应的回退快照。", x + 256, y + 409, 15, Faint);
    }

    private void FindRewind(Chronicle.Entry? item)
    {
        _rewindSlot = null;
        if (item?.Input?.CommandId is not long commandId) return;
        // An older revision of the same branch may have reused this command number.
        // Match the full state immediately before the command as well as the branch.
        try
        {
            var store = Store;
            string? expected = null;
            var all = store.List();
            var origins = new HashSet<string> { _world.BranchId };
            string parent = _world.ParentRevisionId;
            // Only inherited commands may use a snapshot from an ancestor.
            while (parent.Length > 0 && all.FirstOrDefault(s => s.Valid && s.RevisionId == parent) is {} ancestor
                && commandId < ancestor.NextCommandId && origins.Add(ancestor.BranchId))
                parent = ancestor.ParentRevisionId;
            foreach (var slot in all.Where(s => s.Valid && s.Kind == "Auto" && !s.IsBackup &&
                origins.Contains(s.BranchId) && s.Seconds == item.At && s.NextCommandId == commandId))
            {
                expected ??= Timeline.ReplayAt(_world, item.At, commandId - 1).Digest();
                if (store.Load(slot).Digest() != expected) continue;
                _rewindSlot = slot;
                break;
            }
        }
        catch (Exception e) when (DiskProblem(e)) { _rewindSlot = null; }
    }

    private void EnterArchive(Shelf page)
    {
        if (Locked) return;
        _resume = !_world.Paused;
        _world.Paused = true;
        _board = Board.Archive;
        _saveName.Clear();
        SwitchShelf(page);
    }

    private void ReleaseViews()
    {
        _playing = false;
        _comparison = null;
        _playSource = _playFrame = null;
        _steps = [];
    }

    private void SwitchShelf(Shelf page)
    {
        ReleaseViews();
        ClearPending();
        _shelf = page;
        _archiveNote = "";
        _archiveWarning = false;
        if (page == Shelf.Saves) ReadShelf(_picked);
        if (page == Shelf.Compare) ComparePair(false);
        if (page == Shelf.Replay) StartReplay(null);
        if (page == Shelf.Jump) _jumpNotice = "";
        Refresh();
    }

    private void Say(string message, bool warning = false)
    {
        _archiveNote = message.Replace('\r',' ').Replace('\n',' ');
        _archiveWarning = warning;
    }

    private void ReadShelf(SaveSlot? prefer = null)
    {
        try { _slots = Store.List().ToArray(); }
        catch (Exception error) when (DiskProblem(error))
        {
            _slots = [];
            Say("读取目录失败，可检查存档路径和权限。" + error.Message, true);
        }
        GroupSlots(_group, prefer);
        if (_store?.MaintenanceWarning is { Length: > 0 } warning) Say(warning, true);
    }

    // Importing is opt-in. Never point the writable archive at the original
    // directory, even momentarily. Tests may read only their private fixture.
    private void ImportPrevious()
    {
        if(UseChapters){ImportEarlierChapters();return;}
        try
        {
            var old = new SaveStore(_testing ? Path.Combine(_archivePath, "previous") :
                ProjectSettings.GlobalizePath("user://saves-ecology"));
            var slots = old.List();
            int count = 0, prior = 0;
            var known = Store.List().Where(x=>x.Valid).Select(x=>x.ParentRevisionId).ToHashSet();
            foreach (var s in slots)
            {
                if (!s.Valid || s.IsBackup || s.Kind == "Auto" || s.Rules != World.EcologyRules ||
                    s.Geological || (s.Seconds - s.SocialEpoch) % World.YearSeconds != 0) continue;
                if (known.Contains(s.RevisionId)) { prior++; continue; }
                Store.ImportFrontier(old, s, Clip("接续 · " + s.Name, 310, 14));
                count++;
            }
            _group = 0;
            ReadShelf();
            Say($"新建 {count} 条拓荒分支，已有 {prior} 条。只接续 0.9.12 年初命名档和分支，年中档请在资源版年结后另存。原档均保留。");
        }
        catch (Exception e) when (DiskProblem(e)) { ReadShelf(); Say("接续中止，旧档不变。" + e.Message, true); }
        Refresh();
    }

    private void GroupSlots(int group, SaveSlot? prefer = null)
    {
        _group = group;
        _visibleSlots = _slots.Where(s => group == 0 || SlotKind(s) == Groups[group]).ToArray();
        int selected = prefer == null ? 0 : Math.Max(0, Array.FindIndex(_visibleSlots,
            s => s.Id == prefer.Id && s.IsBackup == prefer.IsBackup));
        _slotPage = selected / SlotsPerPage;
        _picked = _visibleSlots.ElementAtOrDefault(selected);
    }

    private void PickSlot(int slot)
    {
        ClearPending();
        _picked = _visibleSlots[slot];
        _slotPage = slot / SlotsPerPage;
        Say("");
        Refresh();
    }

    private void ClearPending() => _pendingAction = "";
    private void AskArchive(string action)
    {
        _pendingAction = action;
        Say("");
        Refresh();
    }

    private SaveSlot RequireCurrent(SaveSlot source)
    {
        var latest = Store.List().FirstOrDefault(s => s.Id == source.Id && s.IsBackup == source.IsBackup);
        if (latest == null || !latest.Valid || latest.RevisionId != source.RevisionId)
            throw new InvalidDataException("这份存档已更改或无法读取。请刷新目录，重新选择。");
        return latest;
    }

    private void Adopt(World restored, SaveSlot slot)
    {
        ReleaseViews();
        restored.Paused = true;
        _world = restored;
        _opening = Winters.FirstOrDefault(w => w.Rules == restored.Settings && w.Radius == restored.OpeningRadius)
            ?? new Opening("自定", restored.OpeningRadius, restored.Settings);
        _previousWinter = null;
        _activeSlot = _picked = slot;
        _rewindSlot = null;
        _jumpNotice = "";
        _board = Board.None;
        _resume = _restart = _resources = false;
        if (restored.Settings.Cooperation) _opening = Partnership with { Rules = restored.Settings };
        if (restored.Settings.Interstellar) _opening = new Opening("远汐来信", 1, restored.Settings);
        _lifeView = MultiWorld || restored.Settings.Cooperation;
        _people = !_lifeView;
        _surface = true;
        _focus = _speed = 0;
        _body = 2;
        _fraction = 0;
        _preview = null;
        Array.Clear(_region);
        if (restored.Settings.Interstellar)
        {
            _skyTab = false;
            _region[3] = 4;
            _surface = _lifeView = false;
            _stationSelected = false;
        }
        if (restored.Primordial)
        {
            _opening = PrimordialOpening;
            FocusBiosphere();
        }
        ClearChronicle();
        LiveYear();
        _atlas.ResetView();
        Refresh();
        if(InVista && _stage!=null && restored.Ember!=null && slot.EmberFocus is {} ember)
            RestoreEmber(ember);
        else if(InVista && _stage!=null && restored.Lake!=null && slot.LakeFocus is {} lake)
            RestoreLake(lake);
        else if(InVista && _stage!=null && restored.Haven!=null && slot.HavenFocus is {} focus)
            RestoreHaven(focus);
        else if(InVista && restored.IsDeparture && _stage!=null)
        {
            PrepareVoyage(restored.Fleet.LastOrDefault(f=>f.Active)?.Id??1);RefreshScene();
        }
    }

    private void RunArchive(string action)
    {
        ClearPending();
        Say("");
        if (action == "importEco") { ImportPrevious(); return; }
        string name = _saveName.Text.Trim();
        var selected = _picked;
        try
        {
            var store = Store;
            if (action == "load")
            {
                var slot = RequireCurrent(selected!);
                Adopt(store.Load(slot), slot);
                return;
            }
            if (action is "fork" or "rewind")
            {
                var origin = RequireCurrent(selected!);
                if ((action == "rewind" || origin.Kind == "Auto") && (_activeSlot == null || !MatchesActive(store)))
                    store.Save(_world, "回退前 · " + When(_world).Replace(" ", ""),null,null,
                        HavenOpen?HavenSaveTitle():null,LakeOpen?LakeSaveTitle():null,EmberOpen?EmberSaveTitle():null);
                string label = name.Length > 0 ? name : "新分支 · " + origin.Name;
                var child = store.Fork(origin, Clip(label, 320, 15));
                Adopt(store.Load(child), child);
                return;
            }
            if (action == "samples")
            {
                MakeExamples(store);
                return;
            }
            var active = action == "update" ? RequireCurrent(_activeSlot!) : null;
            if (name.Length == 0) name = active?.Name ?? (_world.Settings.Interstellar ? "远汐 · " : _world.Primordial ? "原初 · " : _world.Settings.Cooperation ? "双城 · " : "白湾 · ") + When(_world).Replace(" ", "");
            _activeSlot = store.Save(_world, name, active?.Id, active?.RevisionId,
                LakeOpen||EmberOpen?null:HavenOpen?HavenSaveTitle():active?.HavenFocus,
                HavenOpen||EmberOpen?null:LakeOpen?LakeSaveTitle():active?.LakeFocus,
                HavenOpen||LakeOpen?null:EmberOpen?EmberSaveTitle():active?.EmberFocus);
            _group = 0;
            _saveName.Clear();
            ReadShelf(_activeSlot);
            if (!_archiveWarning) Say(action == "update" ? "已更新当前档，上一版保留在备份中。" : "已另存当前世界。原存档不变。");
        }
        catch (Exception error) when (DiskProblem(error))
        {
            Say("操作未完成，当前世界已保留。" + error.Message, true);
        }
        Refresh();
    }

    private bool MatchesActive(SaveStore store)
    {
        if (_activeSlot == null) return false;
        try { return store.Load(_activeSlot).Digest() == _world.Digest(); }
        catch (Exception e) when (DiskProblem(e)) { return false; }
    }

    private void RewindFromChronicle()
    {
        if (_rewindSlot == null) return;
        _board = Board.Archive;
        _shelf = Shelf.Saves;
        _saveName.Clear();
        _group = 3;
        ReadShelf(_rewindSlot);
        // Never substitute the first available snapshot for a missing original.
        if (_picked?.RevisionId != _rewindSlot.RevisionId) Say("对应快照已轮换，请选择其他存档。", true);
        else AskArchive("rewind");
        Refresh();
    }

    private void MakeExamples(SaveStore store)
    {
        var root = store.Save(new World(_world.Seed, new(false)), "白湾实验 · 共同起点");
        SaveSlot Sample(string name, bool distant, bool food)
        {
            var slot = store.Fork(root, name);
            var copy = store.Load(slot);
            if (distant && !copy.Confirm(copy.PreviewOrbit(2, 1.08))) throw new InvalidOperationException("调轨未生效");
            if (food && !copy.Confirm(copy.PreviewAid(0, 0, 60))) throw new InvalidOperationException("赐粮未生效");
            copy.Step(World.YearSeconds * 10);
            return store.Save(copy, name, slot.Id, slot.RevisionId);
        }
        Sample("A · 仅自然寒潮", false, false);
        _leftSlot = Sample("B · 岬海调远", true, false);
        _rightSlot = Sample("C · 调远再赐粮", true, true);
        _group = 0;
        ReadShelf(_rightSlot);
        SwitchShelf(Shelf.Compare);
        Say("已独立保存共同起点和 A、B、C 三条十年历史。当前世界未推进。");
        Refresh();
    }
}
