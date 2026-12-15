using System;
using System.Linq;
using Cosmos.Core;
using Godot;

public partial class Main
{
    private bool _skyTab;
    private int _skyCiv, _threadIndex, _radioStep;
    private static readonly string[] Milestones = ["发出", "送达", "决定", "回传"];
    private static string RadioKind(string kind) => kind switch
    {
        "Send" => "中继站发信", "Deliver" => "收到来信", "Reply" => "同意回传",
        "Silence" => "保持沉默", "Return" => "发出回信", "Receive" => "回信送达",
        "Unreceived" => "无人接收", "Request" => "公开试验", "Matched" => "如约目击",
        "Different" => "光序不同", "Silent" => "未见回应", "Retest" => "再次观测", _ => kind
    };

    private void StartTide(int seed, CivSettings settings)
    {
        if (UseEcology) settings = settings with { Ecological = true, LegacyYears = 0, Frontier = UseFrontier || settings.Frontier, FrontierYears = 0 };
        if(UseChapters)settings=settings.Extend();
        _world = new World(seed, settings);
        _opening = new Opening("远汐来信", 1, settings);
        ReleaseViews();
        ClearPending();
        ClearChronicle();
        _activeSlot = _rewindSlot = null;
        _previousWinter = null;
        _notice = _jumpNotice = "";
        _fraction = _remaining = 0;
        _resume = _restart = _resources = _people = _stationSelected = _surface = _lifeView = false;
        _preview = null;
        _board = Board.None;
        _body = 2;
        _focus = _speed = 0;
        LiveYear();
        Array.Clear(_region);
        _region[3] = 4;
        _atlas.ResetView();
        _skyTab = false;
        OpenRadio();
    }

    private sealed record Conversation(RadioMessage First, RadioMessage? Reply, RadioEvent?[] Stages);
    private RadioMessage[] Threads => _world.Messages.Where(m => m.ReplyToId == null).ToArray();

    private Conversation? ConversationAt(int index)
    {
        var first = Threads.ElementAtOrDefault(index);
        if (first == null) return null;
        var reply = _world.Messages.FirstOrDefault(m => m.ReplyToId == first.Id);
        var steps = new RadioEvent?[4];
        foreach (var e in _world.RadioHistory)
        {
            if (e.MessageId == first.Id) steps[e.Kind switch { "Send" => 0, "Deliver" or "Unreceived" => 1, _ => 2 }] = e;
            else if (e.MessageId == reply?.Id) steps[3] = e;
        }
        return new(first, reply, steps);
    }

    private void SetThread(int index)
    {
        _threadIndex = Math.Clamp(index, 0, Math.Max(0, Threads.Length - 1));
        var thread = ConversationAt(_threadIndex);
        _radioStep = thread == null ? 0 : Array.FindLastIndex(thread.Stages, e => e != null);
    }

    private void OpenRadio()
    {
        _skyCiv = _board == Board.Relay ? _relayCiv : _focus;
        int due = Array.FindIndex(new[] { 0, 1 }, id => _world.PendingSky(id) != null);
        _skyTab = due >= 0 || _world.Messages.Count == 0 || _skyTab && _world.SkyHistory.Count + _world.ObservationLog.Count > 0;
        if (due >= 0) _skyCiv = due;
        SetThread(Threads.Length - 1);
        if (_board == Board.Relay) { _board = Board.Radio; Refresh(); }
        else OpenBoard(Board.Radio);
    }

    private void SaveRadio()
    {
        LeaveRadio();
        EnterArchive(Shelf.Saves);
    }

    private void LeaveRadio()
    {
        _board = Board.None;
        _world.Paused = true;
        _resume = false;
        _fraction = 0;
        _returnEntry = null;
        LiveYear();
    }

    private void RadioHistoryPage(string key)
    {
        LeaveRadio();
        OpenChronicle(key);
    }

    private void AdvanceRadio(bool singleSecond = false)
    {
        _world.Paused = true;
        _resume = false;
        _fraction = 0;
        LiveYear();
        bool geological = _world.Geological;
        long next = _world.NextMessageSeconds;
        bool voting = !_skyTab && ConversationAt(_threadIndex)?.Stages[1]?.Kind == "Deliver" &&
            ConversationAt(_threadIndex)?.Stages[2] == null;
        if (singleSecond) _world.Step(SafeDuration(1));
        else if (!geological && (_skyTab || voting || next == long.MaxValue)) _world.FinishYear();
        else if (next != long.MaxValue) _world.Step(SafeDuration(next - _world.Seconds));
        if (geological != _world.Geological)
        {
            LeaveRadio();
            if (_world.Geological) LastCityLost(); else DiscoverCity();
        }
        SetThread(Threads.Length - 1);
        if (voting && ConversationAt(_threadIndex)?.Stages[2] != null) _radioStep = 2;
        Refresh();
    }

    private SkyEvent? LatestSky => _world.SkyHistory.LastOrDefault(e => e.CivId == _skyCiv && e.PlanetId == _world.HomePlanet(_skyCiv));
    private ObservationRecord[] LocalEvidence => _world.ObservationLog.Where(e => e.CivId == _skyCiv &&
        e.PlanetId == _world.HomePlanet(_skyCiv) && e.Kind == "Archive").ToArray();
    private int TrialRegion => _world.PendingSky(_skyCiv)?.RegionId ??
        (LatestSky is { Kind:"Different" } retest && retest.DueYear == _world.Year ? retest.RegionId :
        _world.Settlements.FirstOrDefault(s => s.CivId == _skyCiv)?.RegionId ?? 0);
    private bool LostCouncil(Conversation thread) => thread.Stages[1]?.Kind == "Deliver" && thread.Stages[2] == null &&
        (!_world.Civilizations[thread.First.ToCivId].Alive || _world.HomePlanet(thread.First.ToCivId) != thread.First.ToPlanetId);
    private ObservationRecord? RecordedAnswer => LocalEvidence.FirstOrDefault(e => e.ObservedYear == _world.Year && e.RegionId == TrialRegion);

    private void SignalAt(int planet, int area, int civ, int pattern)
    {
        LeaveRadio();
        _skyTab = true;
        _focus = civ;
        _body = planet;
        _surface = _lifeView = true;
        _people = _resources = false;
        _region[planet] = area;
        Refresh();
        BeginLocal(true);
        Pattern(pattern);
    }

    private void AddRadioButtons(Action<string, Action, string> add)
    {
        add("radio", OpenRadio, "查看中继站之间的来信或地表观测台的公开试验");
        add("radioTab", () => { _skyTab = false; Refresh(); }, "重看每次发信、送达、决定与回传");
        add("skyTab", () => { _skyTab = true; Refresh(); }, "给一处聚落发光，查看当地的假设与回应");
        add("viewSky", () => { _skyCiv = ConversationAt(_threadIndex)!.First.FromCivId; _skyTab = true; Refresh(); }, "查看发信一方的本地观测");
        add("radioSave", SaveRadio, "打开存档与分支，保存当前时刻");
        add("radioEarlier", () => { SetThread(_threadIndex - 1); Refresh(); }, "查看前一轮通信");
        add("radioLater", () => { SetThread(_threadIndex + 1); Refresh(); }, "查看后一轮通信");
        add("radioNext", () => AdvanceRadio(), "只推进到下一次送达或年末决定");
        add("radioSecond", () => AdvanceRadio(true), "让世界推进一秒");
        add("radioTrace", () =>
        {
            if (ConversationAt(_threadIndex)?.Stages[_radioStep] is {} e) RadioHistoryPage($"B{e.Id:00}");
        }, "打开编年史，追查这条记录的来源与结果");
        add("radioSource", () =>
        {
            var first = ConversationAt(_threadIndex)!.First;
            LeaveRadio();
            SelectStation(first.FromPlanetId);
        }, "定位最初发出信号的中继站");
        add("radioLight", () =>
        {
            var first = ConversationAt(_threadIndex)!.First;
            SignalAt(first.FromPlanetId, first.FromRegionId, first.FromCivId, first.Pattern);
        }, "向发信地附近居民显示同一光序，确认前可更改或取消");
        for (int i = 0; i < 4; i++)
        {
            int n = i;
            add($"radioStage{i}", () => { _radioStep = n; Refresh(); }, "查看已发生的" + Milestones[i] + "记录，世界时间不变");
            if (i < 2) add($"skyCiv{i}", () => { _skyCiv = n; Refresh(); }, "查看当地观测台的记录");
            add($"skyEntry{i}", () => RadioHistoryPage(SkyRows()[n].Key), "追到这条记录的依据");
        }
        add("skyAnswer", () => SignalAt(_world.HomePlanet(_skyCiv), TrialRegion, _skyCiv,
            _world.PendingSky(_skyCiv)?.ExpectedPattern ?? 0), "预览光序，确认后才照亮地表");
        add("skyOther", () => SignalAt(_world.HomePlanet(_skyCiv), TrialRegion, _skyCiv,
            (_world.PendingSky(_skyCiv)!.ExpectedPattern + 1) % 3), "选择与约定不同的光序并预览");
        add("skyYear", () => AdvanceRadio(), "结算当前年份。若约定期内没有目击，议会将暂停试验");
    }

    private void RadioKeys(float x, float y)
    {
        KeyAt("radioTab", "星际收发", x + 204, y + 35, 125, 40, _skyTab ? 3 : 1);
        KeyAt("skyTab", "地表约定", x + 340, y + 35, 125, 40, _skyTab ? 1 : 3);
        KeyAt("radioSave", "存档与分支", x + 865, y + 35, 130, 40, 3);
        if (_skyTab) { SkyKeys(x, y); return; }
        var thread = ConversationAt(_threadIndex);
        if (thread == null) return;
        if (Threads.Length > 1)
        {
            KeyAt("radioEarlier", "‹", x + 15, y + 121, 38, 34, 3, _threadIndex > 0);
            KeyAt("radioLater", "›", x + 1087, y + 121, 38, 34, 3, _threadIndex + 1 < Threads.Length);
        }
        for (int i = 0; i < 4; i++)
        {
            var e = thread.Stages[i];
            bool closed = LostCouncil(thread) || thread.Stages[1]?.Kind == "Unreceived" || thread.Stages[2]?.Kind == "Silence";
            string state = e != null ? RadioKind(e.Kind) : closed ? "未发生" : "等待中";
            string stamp = e == null ? "—" : e.IsAnnual ? $"第 {e.Year} 年末" : $"{e.Seconds:N0} 秒";
            KeyAt($"radioStage{i}", $"0{i+1}    {Milestones[i]}      /      {state}         {stamp}",
                x, y + 358 + i * 56, 469, 49, _radioStep == i ? 1 : 3, e != null);
        }
        KeyAt("radioTrace", "追溯这条记录", x, y + 609, 165, 49, 1);
        KeyAt("radioSource", "定位发信站", x + 178, y + 609, 139, 49, 3, _world.Station(thread.First.FromPlanetId).Visible);
        KeyAt("radioLight", "向发信地发光", x + 330, y + 609, 159, 49, 3);
        bool flight = thread.First.Status == "InFlight" || thread.Reply?.Status == "InFlight";
        bool waiting = thread.Stages[1]?.Kind == "Deliver" && thread.Stages[2] == null && !_world.Geological && !LostCouncil(thread);
        if (flight) KeyAt("radioSecond", "+1 秒", x + 729, y + 609, 112, 49, 3);
        if (flight || waiting)
            KeyAt("radioNext", waiting ? "推进至议会决定    →" : thread.Reply == null ? "推进至送达    →" : "推进至回信抵达    →",
                x + 854, y + 609, 286, 49, 2);
        else KeyAt("viewSky", "查看地表约定    →", x + 854, y + 609, 286, 49, 2);
    }
}
