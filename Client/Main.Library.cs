using System;
using System.Linq;
using Cosmos.Core;
using Godot;

public partial class Main
{
    private SaveSlot? AvailableBackup => _picked is { Valid: false, IsBackup: false } broken
        ? _slots.FirstOrDefault(s => s.Id == broken.Id && s.IsBackup && s.Valid) : null;

    private void AddArchiveButtons(Action<string,Action,string> add)
    {
        add("vault", () => EnterArchive(Shelf.Saves), "Ctrl + S   命名保存、选择存档、对照两条历史");
        add("jump", OpenJump, "J   选择一至三种事件并跳到最早发生的那一件");
        add("rewind", RewindFromChronicle, "先保留当前历史，再从干涉前快照建立新分支。自动快照仅保留最近十份");
        add("dropEdit", () => ResolveSnapshotError(false), "取消这次操作");
        add("retrySnapshot", () => { _board = Board.None; ApplyEdit(true); }, "再次尝试保存快照");
        add("withoutSnapshot", () => ResolveSnapshotError(true), "本次不生成回退点，继续执行");
        for (int i = 0; i < ShelfTitles.Length; i++)
        {
            var shelf = (Shelf)i;
            add($"shelf{i}", () => { if (shelf == Shelf.Jump && _world.Geological) OpenJump(); else SwitchShelf(shelf); }, ShelfTitles[i]);
        }
        for (int i = 0; i < Groups.Length; i++)
        {
            int index = i;
            add($"group{i}", () => { Say(""); GroupSlots(index); Refresh(); }, Groups[i]);
        }
        for (int i = 0; i < SlotsPerPage; i++)
        {
            int index = i;
            add($"slot{i}", () => PickSlot(_slotPage * SlotsPerPage + index), "选择存档");
        }
        add("older", () => PickSlot((_slotPage + 1) * SlotsPerPage), "较早的存档");
        add("newer", () => PickSlot((_slotPage - 1) * SlotsPerPage), "较新的存档");
        add("rescan", () => { Say(""); ReadShelf(_picked); Refresh(); }, "检查存档、损坏文件和可用备份");
        add("newSave", () => RunArchive("save"), "总是新建一个命名档，同名也不会替换旧档");
        add("importEco", () => AskArchive("importEco"), "校验 0.9.12 以来的命名档和分支，年中或航运、建站、通信未结时沿用旧规则");
        add("updateSave", () => AskArchive("update"), "仅更新当前世界正在使用的存档，上一版成为备份");
        add("findBackup", () =>
        {
            if (AvailableBackup is not {} backup) return;
            GroupSlots(4, backup);
            Say("已选中对应备份。请核对名称和时间，确认后可恢复到新分支。");
            Refresh();
        }, "选中同一存档的有效备份，查看时间和恢复选项");
        add("fork", () => AskArchive("fork"), "从所选档建立独立分支，使用上方填写的名称");
        add("load", () => AskArchive("load"), "校验通过后载入所选档并暂停");
        add("confirmArchive", () => RunArchive(_pendingAction), "执行上方选择");
        add("cancelArchive", () => { ClearPending(); Refresh(); }, "放弃并保留当前局");
        add("setLeft", () => PinSlot(true), "选作左侧历史");
        add("setRight", () => PinSlot(false), "选作右侧历史");
        add("compare", () => SwitchShelf(Shelf.Compare), "比较两份已保存的世界");
        add("samples", () => AskArchive("samples"), "从独立的固定人口开局生成 A、B、C 三个示例，不替换当前世界");
        add("playSlot", () => StartReplay(_picked), "在只读副本重放所选存档，原世界不动");
        AddCompareButtons(add);
        AddTimeButtons(add);
    }

    private void ArchiveKeys(float x, float y)
    {
        KeyAt("exitBoard", "返回游戏   Esc", x + 1006, y + 32, 134, 40, 3);
        for (int i = 0; i < ShelfTitles.Length; i++)
            KeyAt($"shelf{i}", ShelfTitles[i], x + 211 + 176 * i, y + 32, 165, 40, (int)_shelf == i ? 1 : 0);
        if (_pendingAction != "")
        {
            KeyAt("cancelArchive", "取消", x + 255, y + 467, 224, 46, 3);
            KeyAt("confirmArchive", ConfirmLabel(), x + 493, y + 467, 387, 46, 2);
            return;
        }
        switch (_shelf)
        {
            case Shelf.Saves: LibraryKeys(x, y); break;
            case Shelf.Compare: CompareKeys(x, y); break;
            case Shelf.Replay: PlaybackKeys(x, y); break;
            case Shelf.Jump: JumpKeys(x, y); break;
        }
    }

    private void LibraryKeys(float x, float y)
    {
        for (int i = 0; i < Groups.Length; i++)
            KeyAt($"group{i}", Groups[i], x + 81 * i, y + 154, 73, 35, _group == i ? 1 : 3);
        KeyAt("rescan", "刷新", x + 405, y + 154, 66, 35, 0);
        for (int i = 0; i < SlotsPerPage; i++)
        {
            int index = _slotPage * SlotsPerPage + i;
            if (index >= _visibleSlots.Length) break;
            var slot = _visibleSlots[index];
            string marker = _activeSlot?.RevisionId == slot.RevisionId && slot.Valid ? "当前  ·  " : "";
            string time = slot.Valid ? $"{When(slot)}    /    {slot.SavedAt.ToLocalTime():MM-dd HH:mm:ss}" : "无法载入，原文件保留";
            KeyAt($"slot{i}", $"{marker}{SlotKind(slot)}    ·    {time}", x, y + 203 + i * 65, 471, 59,
                _picked == slot ? 1 : 3, true, Clip(slot.Valid ? slot.Name : "！" + slot.Name, 441, 14));
            _keys[$"slot{i}"].TooltipText = slot.Valid ? $"{slot.Name}   /   {slot.Rules}   /   {slot.Id}" : slot.Error;
        }
        KeyAt("newer", "上一页", x, y + 605, 94, 40, 3, _slotPage > 0);
        KeyAt("older", "下一页", x + 377, y + 605, 94, 40, 3, (_slotPage + 1) * SlotsPerPage < _visibleSlots.Length);

        _saveName.Position = new(x + 525, y + 209);
        _saveName.Size = new(306, 40);
        KeyAt("newSave", "新建存档", x + 844, y + 209, 126, 40, 2);
        KeyAt("updateSave", "更新当前档", x + 982, y + 209, 130, 40, 3, _activeSlot != null);
        KeyAt("samples", "生成十年样档", x + 950, y + 103, 162, 33, 1);
        if (!_testing) KeyAt("importEco", "接续旧版", x + 780, y + 103, 156, 33, 3);
        bool valid = _picked?.Valid == true;
        bool onlyFork = _picked is { Kind: "Auto" } or { IsBackup: true };
        KeyAt("load", "载入所选", x + 525, y + 435, 158, 42, 3, valid && !onlyFork);
        if (AvailableBackup != null)
            KeyAt("findBackup", "查看此档备份    →", x + 694, y + 435, 241, 42, 2);
        else
            KeyAt("fork", _picked?.IsBackup == true ? "从备份恢复到新分支" :
                onlyFork ? "从快照新建分支" : "另存分支并进入", x + 694, y + 435, 241, 42, onlyFork ? 2 : 1, valid);
        KeyAt("playSlot", "重放所选", x + 946, y + 435, 166, 42, 3, valid);
        KeyAt("setLeft", "设为左侧", x + 525, y + 576, 153, 40, 3, valid);
        KeyAt("setRight", "设为右侧", x + 688, y + 576, 154, 40, 3, valid);
        KeyAt("compare", "对照两份历史    →", x + 854, y + 576, 258, 40, 1, CanCompare);
    }

    private string ConfirmLabel() => _pendingAction switch
    {
        "rewind" => "保留原局并回到干涉前",
        "fork" => "确认建立并进入新分支",
        "samples" => "生成三条十年历史",
        "importEco" => "确认另存到"+World.EditionName,
        "load" => "确认载入",
        _ => "更新当前档并备份上一版"
    };

    private void DrawArchive(float x, float y)
    {
        DrawRect(new(x, y + 33, 4, 40), Aqua);
        Words("时光档案", x + 19, y + 51, 26, White);
        Rule(x, y + 91, x + 1140);
        if (_pendingAction != "")
        {
            DrawConfirm(x, y);
            return;
        }
        switch (_shelf)
        {
            case Shelf.Saves: DrawLibrary(x, y); break;
            case Shelf.Compare: DrawCompare(x, y); break;
            case Shelf.Replay: DrawPlayback(x, y); break;
            case Shelf.Jump: DrawJump(x, y); break;
        }
        Rule(x, y + 662, x + 1140);
        if (_archiveNote.Length > 0)
            Wrap(_archiveNote, x, y + 682, 1138, 14, _archiveWarning ? Rose : Aqua, 2);
        else Words(_shelf switch
        {
            Shelf.Saves => "干涉前自动保留最近 10 份快照，命名档、分支及备份另存。    " +
                (_testing ? "当前使用独立的测试目录。" : "存档目录    " + Clip(_archivePath, 609, 14)),
            Shelf.Compare => "保留两份原档。对齐只推进较早一侧的临时副本，返回后副本即释放。",
            Shelf.Replay => "重放使用只读副本。空格播放或暂停，左右方向键逐条移动。",
            _ => "选择一至三项，命中最早的事件后自动暂停。未找到时保留原时间。"
        }, x, y + 687, 14, Faint, false, 1140);
    }

    private void DrawConfirm(float x, float y)
    {
        DrawRect(new(x + 213, y + 196, 710, 357), Panel);
        Words(ConfirmLabel(), x + 255, y + 250, 24, White);
        var source = _pendingAction == "update" ? _activeSlot : _picked;
        string title = _pendingAction == "importEco" ? "读取 0.9.12 以来的命名档和分支，跳过自动快照" :
            _pendingAction == "samples" ? $"种子 {_world.Seed}    /    固定人口    /    另存共同起点与三份结果" :
            $"{source!.Name}    /    {When(source)}";
        Words(Clip(title, 624, 16), x + 255, y + 307, 16, Aqua);
        string text = _pendingAction switch
        {
            "samples" => "A 保持原轨道，B 调到 1.08，C 调远后再赠粮 60。各走到第 10 年末，不推进当前世界。",
            "importEco" => "普通聚落在安全年初另开重光分支，保留旧岸线、家谱与航次。年中、航运施工或迁移未结、报告在途、议案未决、初轨已有气象任务、故事和远汐档沿用旧规则。主档损坏或缺失时另存有效备份，原件保留。",
            "update" => "当前主档会成为唯一备份，替换此档已有的备份。要保留旧备份，请先将它另存为分支。",
            "load" => "将用这份存档替换当前世界并暂停。未保存的进度将丢失，需要保留时请先取消并新建存档。",
            "rewind" => "未保存的当前历史会先单独留档，再从这次干涉前的快照建立一个独立分支。原档保留。",
            _ when source?.Kind == "Auto" => "将先保留当前历史，再从快照建立独立分支。已保存的历史不会改变。",
            _ => "原档将保留。进入分支会替换当前世界，若需保留未保存的进度，请先取消并新建存档。"
        };
        Wrap(text, x + 255, y + 363, 615, 16, Gold, 4);
    }

    private void DrawLibrary(float x, float y)
    {
        Words($"当前世界  {_world.Rules}    /    {When(_world)}    ·    已结算 {_world.Reports.Count} 年    ·    种子 {_world.Seed}",
            x, y + 119, 15, Faint);
        if (_visibleSlots.Length == 0)
        {
            Words("还没有这类存档", x + 20, y + 274, 20, White);
            Wrap("新建存档能保留此刻的世界。也可以生成十年样档，看看同一场寒潮如何改变两个文明。", x + 20, y + 322, 388, 16, Faint, 4);
        }
        int pages = Math.Max(1, (_visibleSlots.Length + SlotsPerPage - 1) / SlotsPerPage);
        Words($"{_visibleSlots.Length} 份    ·    第 {_slotPage + 1} / {pages} 页", x + 151, y + 625, 14, Faint);
        float a = x + 525, end = x + 1112;
        DrawRect(new(x + 498, y + 154, 642, 491), Panel);
        Words("保存当前世界", a, y + 181, 17, White);
        Words(_activeSlot == null ? "尚未命名" : "当前档    " + Clip(_activeSlot.Name, 324, 14), end, y + 181, 14, Aqua, true);
        Rule(a, y + 270, end);
        if (_picked is {} s)
        {
            Words(Clip(s.Name, 355, 19), a, y + 305, 19, White);
            Words(s.Valid ? $"{SlotKind(s)}    /    格式 {s.Format}  ·  {s.Rules}" : "需检查", end, y + 305, 14, s.Valid ? Aqua : Rose, true);
            if (!s.Valid) Wrap(s.Error, a, y + 348, 583, 15, Rose, 4);
            else
            {
                string source = s.ParentId.Length == 0 ? "独立开局" : "源自 " +
                    (_slots.FirstOrDefault(p => p.Valid && p.RevisionId == s.ParentRevisionId)?.Name ?? s.ParentId[..8]);
                Words($"{When(s)}    ·    已结算 {s.SettledYears} 年    ·    种子 {s.Seed}", a, y + 344, 15, White);
                Words(Clip($"分支 {s.BranchId[..8]}    /    {source}    ·    {s.SavedAt.ToLocalTime():yyyy-MM-dd HH:mm:ss}", 585, 14), a, y + 377, 14, Faint);
                Words(s.IsBackup ? $"原档 {s.Id[..8]}    /    恢复到新分支会保留主档和备份。" :
                    s.Kind == "Auto" ? "从快照另存，可在新分支中改变决定。" : "要给子分支命名，请在上方输入名称。", a, y + 406, 14, Gold);
            }
        }
        else Words("选择左侧存档，查看它的来源与模拟时间。", a, y + 323, 16, Faint);
        Rule(a, y + 500, end);
        Words("左   " + Clip(_leftSlot?.Name ?? "未选择", 227, 14), a, y + 537, 14, Gold);
        Words("右   " + Clip(_rightSlot?.Name ?? "未选择", 227, 14), a + 300, y + 537, 14, Blue);
    }
}
