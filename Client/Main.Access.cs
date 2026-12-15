using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;

public partial class Main
{
    // Preferences belong to the local installation profile, never to a simulated world or a replay.
    private sealed record AccessOptions
    {
        public bool LargeType { get; init; }
        public bool FullWindow {get;init;}
        public int FrameLimit {get;init;}
        public bool VSync {get;init;}=true;
        public bool ReduceFlash { get; init; }
        public bool AutoCamera { get; init; } = true;
        public int Ambience { get; init; } = 25;
        public int Effects { get; init; } = 55;
        public int Alerts { get; init; } = 55;
    }

    private AccessOptions _access = new();
    private int _accessRow;
    private string _accessPath = "", _accessWarning = "";
    private readonly int[] _previousVolumes = [25, 55, 55];
    private bool ReduceFlash => _access.ReduceFlash;
    private bool AutoCamera => _access.AutoCamera;
    private int AmbienceVolume => _access.Ambience;
    private int EffectsVolume => _access.Effects;
    private int AlertsVolume => _access.Alerts;
    private int Volume(int i) => i switch { 0 => AmbienceVolume, 1 => EffectsVolume, _ => AlertsVolume };

    // The map and hand-drawn controls use explicit pixel sizes. Measure and paint at the same rounded size.
    private static bool _largeType;
    internal static int AccessSize(int px) => _largeType ? (5 * px + 2) / 4 : px;

    private void SetupAccess()
    {
        var args = OS.GetCmdlineUserArgs();
        _accessPath = args.Contains("--verify") || args.Contains("--frames") || args.Contains("--check-close")
            ? Path.Combine(_archivePath, "settings", "access.json")
            : ProjectSettings.GlobalizePath("user://access.json");
        _access = ReadAccess();
        ApplyAccessSize();
    }

    private AccessOptions ReadAccess()
    {
        _accessWarning = "";
        try
        {
            if (!File.Exists(_accessPath)) return new();
            using var file = File.OpenRead(_accessPath);
            if (file.Length > 8192) throw new InvalidDataException();
            var value = JsonSerializer.Deserialize<AccessOptions>(file);
            if (value is not { Ambience: >= 0 and <= 100, Effects: >= 0 and <= 100, Alerts: >= 0 and <= 100 })
                throw new InvalidDataException();
            return FrameCaps.Contains(value.FrameLimit)?value:value with{FrameLimit=0};
        }
        catch (Exception e) when (DiskProblem(e) || e is JsonException)
        {
            _accessWarning = "设置文件不可用，已采用默认值。";
            return new();
        }
    }

    private void ApplyAccessSize()
    {
        _largeType = _access.LargeType;
        Theme.DefaultFontSize = AccessSize(15);
        _saveName.AddThemeFontSizeOverride("font_size", AccessSize(15));
        foreach (var button in _keys.Values) button.QueueRedraw();
    }

    private void SetAccess(AccessOptions value)
    {
        bool stopFollowing = AutoCamera && !value.AutoCamera;
        bool video=_access.FullWindow!=value.FullWindow || _access.FrameLimit!=value.FrameLimit || _access.VSync!=value.VSync;
        _access = value;
        if(video)ApplyScreen();
        if (_largeType != value.LargeType) ApplyAccessSize();
        if (stopFollowing) _atlas.SetFollowing(false);
        ApplyFeedbackSettings();
        // Never leave an interrupted write in place of the previous valid preferences.
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_accessPath)!);
            string scratch = _accessPath + ".tmp";
            File.WriteAllBytes(scratch, JsonSerializer.SerializeToUtf8Bytes(_access));
            File.Move(scratch, _accessPath, true);
            _accessWarning = "";
        }
        catch (Exception e) when (DiskProblem(e))
        {
            _accessWarning = "无法保存设置，本次调整仅在退出前有效。";
        }
        Refresh();
    }

    private void OpenAccess()
    {
        _accessRow = 0;_screenPage=false;
        OpenBoard(Board.Access);
    }

    private void ChangeAccessSize(bool large) => ChangeAccess(0, large);

    private void ChangeAccess(int row, bool on)
    {
        _accessRow = row;
        SetAccess(row switch
        {
            0 => _access with { LargeType = on },
            1 => _access with { ReduceFlash = on },
            _ => _access with { AutoCamera = on }
        });
    }

    private void SetVolume(int i, int change)
    {
        _accessRow = i + 3;
        int before = Volume(i);
        if (before > 0) _previousVolumes[i] = before;
        int level = change == 0 ? before == 0 ? _previousVolumes[i] : 0 : Math.Clamp(before + change, 0, 100);
        SetAccess(i switch
        {
            0 => _access with { Ambience = level },
            1 => _access with { Effects = level },
            _ => _access with { Alerts = level }
        });
    }

    private void AdjustAccess(Key key)
    {
        if(_screenPage){AdjustScreen(key);return;}
        if (key is Key.Up or Key.Down)
        {
            _accessRow = (_accessRow + (key == Key.Up ? 5 : 1)) % 6;
            QueueRedraw();
        }
        else if (key is Key.Left or Key.Right)
        {
            bool right = key == Key.Right;
            if (_accessRow < 3) ChangeAccess(_accessRow, right);
            else SetVolume(_accessRow - 3, right ? 5 : -5);
        }
        else if (key == Key.Enter && _accessRow >= 3) SetVolume(_accessRow - 3, 0);
    }

    private void AddAccessButtons(Action<string, Action, string> add)
    {
        AddScreenButtons(add);
        add("access", OpenAccess, "F1  操作指南、字号、画面与帧率、声音");
        add("accessReset", () => { _accessRow = 0; SetAccess(new AccessOptions{FullWindow=_access.FullWindow,VSync=_access.VSync,FrameLimit=_access.FrameLimit}); }, "恢复默认字号、闪光、自动跟随和三路音量");
        string[] labels = ["大字模式", "减少闪光", "定位中继站后自动跟随"];
        for (int i = 0; i < 3; i++)
        {
            int k = i;
            add($"option{k}Off", () => ChangeAccess(k, false), "关闭" + labels[i]);
            add($"option{k}On", () => ChangeAccess(k, true), "开启" + labels[i]);
            add($"volume{k}Less", () => SetVolume(k, -5), "降低 5%");
            add($"volume{k}More", () => SetVolume(k, 5), "提高 5%");
            add($"volume{k}Mute", () => SetVolume(k, 0), "Enter  单独静音或恢复这一路声音");
        }
    }

    private static float AccessLine(int i) => i < 3 ? 147 + 72 * i : 376 + 63 * (i - 3);

    private void AccessKeys(float x, float y)
    {
        KeyAt("screenPage",_screenPage?"操作与声音":"画面与帧率",x+816,y+35,179,40,2);
        if(_screenPage){ScreenKeys(x,y);return;}
        for (int i = 0; i < 3; i++)
        {
            bool on = i switch { 0 => _largeType, 1 => ReduceFlash, _ => AutoCamera };
            float a = y + AccessLine(i) - 20;
            KeyAt($"option{i}Off", i == 0 ? "100%" : "关闭", x + 284, a, 108, 40, on ? 3 : 2);
            KeyAt($"option{i}On", i == 0 ? "125%" : "开启", x + 400, a, 108, 40, on ? 2 : 3);
            int level = Volume(i);
            float b = y + AccessLine(i + 3) - 19;
            KeyAt($"volume{i}Less", "−", x + 328, b, 40, 38, 3, level > 0);
            KeyAt($"volume{i}More", "+", x + 374, b, 40, 38, 3, level < 100);
            KeyAt($"volume{i}Mute", level == 0 ? "恢复" : "静音", x + 420, b, 88, 38, level == 0 ? 1 : 3);
        }
        KeyAt("accessReset", "恢复默认", x + 360, y + 557, 148, 40, 3);
    }

    private static readonly (string Label, string Key, string Action)[] HelpRows =
    [
        ("暂停或继续", "空格", "点击顶部暂停或继续"),
        ("切换速度", "1   2   3", "点击顶部三档速度"),
        ("事件快进", "J", "点击事件快进，选关注项"),
        ("切换视图", "Tab", "点击恒星系或行星地表"),
        ("星图跟随", "F", "双击跟随，滚轮缩放，拖动平移"),
        ("调整预览", "←   →", "拖动滑块或点选光序"),
        ("提交干涉", "Enter", "点击确认干涉"),
        ("取消或返回", "Esc", "点击取消或返回"),
        ("存档与回放", "Ctrl + S", "点击存档与分支"),
        ("操作与设置", "F1", "点击顶栏设置")
    ];

    private static readonly (string Label, string Key, string Action)[] VistaHelp =
    [
        ("暂停或继续", "空格", "点时间旁的暂停或继续"),
        ("时间速度", "1   2   3", "选择 1、4 或 12 倍速"),
        ("降落或升空", "Tab", "点星球或返回太空"),
        ("跟随居民", "F", "在地面点一位居民"),
        ("移动与缩放", "Home 回到中心", "太空环视，地表平移，滚轮缩放"),
        ("快进到事件", "J", "点右上角的更多选项"),
        ("隐藏界面", "H", "点击画面恢复界面"),
        ("返回或取消", "Esc", "右键或点关闭"),
        ("存档与回放", "Ctrl + S", "点击存档"),
        ("详细模式", "F2", "点更多选项，再选详细模式")
    ];

    private void DrawAccess(float x, float y)
    {
        DrawRect(new(x, y + 34, 4, 41), Aqua);
        if(_screenPage){DrawScreen(x,y);return;}
        Words("操作与设置", x + 21, y + 54, 26, White);
        Words(_accessWarning.Length > 0 ? _accessWarning : "已暂停。设置自动保存，适用于所有开局。",
            x + 253, y + 55, 15, _accessWarning.Length > 0 ? Gold : Faint);
        DrawRect(new(x, y + 102, 534, 516), Panel);
        DrawRect(new(x, y + AccessLine(_accessRow) - 21, 4, 42), Gold);
        Words("文字大小", x + 27, y + 147, 18, White);
        Words("减少闪光", x + 27, y + 205, 17, White);
        Words("用静态标记表示光序", x + 27, y + 231, 14, Faint);
        Words("自动跟随", x + 27, y + 277, 17, White);
        Words(_observe ? "点城镇时自动靠近，点居民仍可跟随" : "定位中继站时移动镜头", x + 27, y + 303, 14, Faint);
        Rule(x + 27, y + 336, x + 507);
        for (int i = 0; i < 3; i++)
        {
            int level = Volume(i);
            float line = y + AccessLine(i + 3);
            Words(i switch { 0 => "环境声", 1 => "干涉声", _ => "事件声" }, x + 27, line, 16, White);
            Gauge(x + 116, line - 3, 132, level / 100.0, Aqua, 10);
            Words($"{level}%", x + 311, line, 15, level == 0 ? Gold : Aqua, true);
        }
        Rule(x + 27, y + 536, x + 507);
        Words("↑ ↓ 选项    ← → 调节    Enter 静音", x + 27, y + 577, 14, Faint);

        float a = x + 573;
        Words("操作", a, y + 129, 16, Aqua);
        Words("键盘", a + 160, y + 129, 16, Aqua);
        Words("鼠标", a + 293, y + 129, 16, Aqua);
        var rows = _observe ? VistaHelp : HelpRows;
        for (int i = 0; i < rows.Length; i++)
        {
            var row = rows[i];
            float line = y + 177 + i * 46;
            Rule(a, line - 23, x + 1140);
            Words(row.Label, a, line, 15, White);
            Words(row.Key, a + 160, line, 15, Blue);
            Words(row.Action, a + 293, line, 15, Faint);
        }
        Rule(x, y + 640, x + 1140);
        Words("从这里开始", x, y + 671, 15, Gold);
        string hint = _observe ? "点星系全景，空格开始公转，G 隐藏轨道。看行星时按 V 进入低轨，再按 R 看日出。点星球降落，点居民跟随。" :
            _world.Settings.Interstellar ? "打开星际来信，选择一条记录并追溯前因。返回星图后，用滚轮缩放，拖动平移。" :
            _world.Primordial ? "在行星地表查看宜居条件，预览播种或推进演化窗口。首个聚落出现时，时间会暂停。" :
            _world.Settings.Cooperation ? "打开互助与航天，查看两城的粮食和材料去向。选择一项工程，追溯每笔投入。" :
            "点选左侧聚落，看年末预演。试着调轨，比较两地的收成，再决定是否确认。";
        Words(hint, x + 137, y + 671, 15, White);
    }
}
