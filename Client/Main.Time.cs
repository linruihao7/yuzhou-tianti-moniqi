using Cosmos.Core;
using Godot;
using System;
using System.Linq;
using System.Collections.Generic;

public partial class Main
{
    private static readonly string[] JumpKinds = ["Cold", "Thaw", "Migrate", "Shortage", "Open", "Extinct"];
    private static readonly string[] JumpNames = ["寒潮开始", "寒潮解除", "居民迁徙", "出现缺粮", "开仓留守", "文明消亡"];
    private static readonly string[] JumpHints = ["温标降至 7 以下", "从寒潮恢复到 8 或以上",
        "议会批准并在年末迁出", "收成与储备未能补足口粮", "取用粮仓储备，居民留守", "最后一处聚落消失"];
    private readonly HashSet<int> _watch = [0];
    private int _watchCiv = -1, _horizon = 10;
    private string _jumpNotice = "";
    private World? _playSource, _playFrame;
    private string _playLabel = "";
    private IReadOnlyList<ReplayPoint> _steps = [];
    private int _cursor;
    private double _playElapsed;
    private bool _playing;
    private const int ReplayRows = 6;
    private int ReplayStart => Math.Clamp(_cursor - 2, 0, Math.Max(0, _steps.Count - ReplayRows));

    private void AddTimeButtons(Action<string,Action,string> add)
    {
        for (int i = 0; i < JumpKinds.Length; i++)
        {
            int index = i;
            add($"watch{i}", () =>
            {
                Say("");
                if (!_watch.Remove(index))
                {
                    if (_watch.Count < 3) _watch.Add(index);
                    else Say("最多同时关注三件事。请先取消一项。", true);
                }
                Refresh();
            }, JumpHints[i]);
        }
        for (int i = 0; i < 3; i++)
        {
            int civ = i - 1;
            add($"inCiv{i}", () => { _watchCiv = civ; Say(""); Refresh(); }, "筛选关注文明");
        }
        add("span", () => { _horizon = _horizon == 10 ? 100 : 10; Say(""); Refresh(); }, "切换搜索未来 10 或 100 次年结算");
        add("toEvent", JumpToEvent, "到达第一项匹配事件时，定位现场并自动暂停");
        for (int i = 0; i < ReplayRows; i++)
        {
            int index = i;
            add($"point{i}", () => GoReplay(ReplayStart + index), "重放到这件事发生时");
        }
        add("playFirst", () => GoReplay(0), "第一条事件");
        add("playPrevious", () => GoReplay(_cursor - 1), "上一条事件");
        add("playToggle", PlayToggle, "空格   自动播放或暂停");
        add("playNext", () => GoReplay(_cursor + 1), "下一条事件");
        add("playLast", () => GoReplay(_steps.Count - 1), "最后一条事件");
        add("nextInput", () => GoReplay(NextInput()), "定位下一次干涉，末尾从头寻找");
        add("replayLive", () => StartReplay(null), "改为重放当前游戏");
    }

    private void JumpToEvent()
    {
        if (_watch.Count == 0) return;
        var hit = _watch.Order().Select(index => Timeline.Jump(_world, JumpKinds[index], _horizon, _watchCiv))
            .Where(j => j.Found).OrderBy(j => j.Point!.Seconds)
            .ThenByDescending(j => j.Point!.IsAnnual)
            // An expiring local weather effect may have no numbered world event.
            .ThenBy(j => long.TryParse(j.Point!.Key.AsSpan(1),out long n) ? n : j.Point.Seconds).FirstOrDefault();
        if (hit?.Point is not {} p)
        {
            Say($"未来 {_horizon} 次年结算内没有匹配事件。未推进世界，可调整关注范围。", true);
            Refresh();
            return;
        }
        ClearChronicle();
        // Jump evaluates a copy. Keep the active story side, its slots and
        // the parked original together before SyncVista sees that new world.
        if (Episode is {} pair)
            _episode = _world == pair.A ? pair with { A = hit.State } : pair with { B = hit.State };
        _world = hit.State;
        _world.Paused = true;
        _fraction = 0;
        _board = Board.None;
        _body = p.PlanetId is >= 1 and <= 3 ? p.PlanetId : 2;
        _lifeView = MultiWorld;
        _surface = true;
        _people = !_lifeView;
        _resources = false;
        _region[Planet] = Math.Max(0, p.RegionId);
        _focus = Math.Max(0, p.CivId);
        LiveYear();
        if (p.IsAnnual && !MultiWorld) _yearView = p.Year;
        _jumpNotice = $"{p.Key}   {p.Text}";
        Note("事件已定位");
        Refresh();
    }

    private void JumpKeys(float x, float y)
    {
        for (int i = 0; i < JumpKinds.Length; i++)
            KeyAt($"watch{i}", (_watch.Contains(i) ? "已关注     " : "未选择     ") + JumpNames[i],
                x + i % 2 * 337, y + 208 + i / 2 * 112, 318, 92, _watch.Contains(i) ? 1 : 3, true, JumpHints[i]);
        string[] labels = ["全部", _world.Civilizations[0].Name, _world.Civilizations[1].Name];
        for (int i = 0; i < 3; i++)
            KeyAt($"inCiv{i}", labels[i], x + 727 + i * 129, y + 234, 117, 40, i == _watchCiv + 1 ? 1 : 3);
        KeyAt("span", $"最多 {_horizon} 年    ⇄", x + 726, y + 322, 375, 41, 3);
        KeyAt("toEvent", "快进到关注事件    →", x + 725, y + 529, 377, 51, 2, _watch.Count > 0);
    }

    private void DrawJump(float x, float y)
    {
        Words($"当前时刻    /    {When(_world)}    ·    已选 {_watch.Count} / 3", x, y + 125, 16, Faint);
        Words("发生哪件事时停下", x, y + 176, 20, White);
        DrawRect(new(x + 690, y + 157, 450, 461), Panel);
        Words("关注范围", x + 726, y + 198, 18, Aqua);
        Words("当前环境", x, y + 567, 14, Faint);
        int planet = MultiWorld ? _world.HomePlanet(Math.Max(0, _watchCiv)) : 2;
        int area = _world.Settlements.FirstOrDefault(s => s.PlanetId == planet && (_watchCiv < 0 || s.CivId == _watchCiv))?.RegionId ?? 0;
        Words($"{_world.Regions(planet)[area].Name}温标  {_world.Climate(planet, area).Temperature:0.00}    /    {_world.Bodies[planet].Name}半径  {_world.Bodies[planet].Radius:0.00}    /    自然系数  {_world.NaturalFactor:0.00}",
            x, y + 600, 16, Blue);
        Wrap("寒潮刚开始时会停在当前时刻。持续低温不会重复触发预警。迁徙和粮食事件在年末结算后暂停。",
            x + 726, y + 408, 370, 15, White, 5);
    }

    private void StartReplay(SaveSlot? slot)
    {
        try
        {
            World source = slot == null ? _world : Store.Load(slot);
            ReleaseViews();
            _playSource = source;
            _playLabel = slot?.Name ?? _activeSlot?.Name ?? "当前世界";
            _steps = Timeline.Steps(source);
            _shelf = Shelf.Replay;
            Say("");
            GoReplay(0);
        }
        catch (Exception e) when (DiskProblem(e)) { Say("无法开始重放。" + e.Message, true); Refresh(); }
    }

    private int NextInput()
    {
        for (int i = 1; i <= _steps.Count; i++)
        {
            int index = (i + _cursor) % _steps.Count;
            if (_steps[index].IsCommand) return index;
        }
        return -1;
    }

    private void GoReplay(int index, bool auto = false)
    {
        if (_steps.Count == 0 || _playSource == null) return;
        _cursor = Math.Clamp(index, 0, _steps.Count - 1);
        _playing = auto && _cursor < _steps.Count - 1;
        _playElapsed = 0;
        _playFrame = Timeline.ReplayAt(_playSource, _steps[_cursor]);
        Refresh();
    }

    private void PlayToggle()
    {
        if (_cursor == _steps.Count - 1) { GoReplay(0, true); return; }
        _playing = !_playing;
        Refresh();
    }

    private void AdvanceReplay(double delta)
    {
        _playElapsed += delta;
        if (_playElapsed >= (_steps[_cursor].IsCommand ? 1.75 : 1.1)) GoReplay(_cursor + 1, true);
    }

    private static string EraName(string kind) => kind switch
    {
        "Fail" => "演化判定", "Complex" => "复杂生态", "Origin" => "自然起源", "Intelligent" => "智慧种群",
        "Settle" => "首个聚落", "Wait" => "等待定居", "Interrupt" => "宜居中断", "Dormant" => "休眠",
        "Regress" => "生态退化", "Resume" => "恢复宜居", "Expand" => "政区扩展", "Ruin" => "聚落遗址",
        "Material" => "材料生产", "Research" => "研究进展", "Pause" => "研究暂停", "Complete" => "技术突破",
        "Extinct" => "消亡", "FoodSent" => "送出援粮", "FoodReceived" => "收到援粮", _ => SpaceKind(kind)
    };

    private static string PointKind(ReplayPoint p) => p.IsCommand ? "干涉 · " + ToolName(p.Kind) :
        p.Key.StartsWith('Z') ? "重光 · 星际纪事" :
        p.Key[0] is 'B' or 'Q' ? RadioKind(p.Kind) : p.Key.StartsWith('R') ? SpaceKind(p.Kind) : p.Kind switch
        {
            "Natural" => "自然天象", "Cold" => "寒潮", "Thaw" => "回暖", "Harvest" => "收成", "Climate" => "气候",
            "Shortage" => "缺粮", "Balance" => "收支", "Migrate" => "迁徙", "Arrive" => "迁入", "Stay" => "留守",
            "Open" => "开仓", "Extinct" => "消亡", "Witness" => "目击", "Anomaly" => "异常", "Aid" => "援粮", _ => EraName(p.Kind)
        };

    // The open-ended period also covers expected arrival times, for which
    // SocietyYearAt deliberately returns zero until the event has happened.
    private string SocialDate(long at,bool clock=false)
    {
        if(at==long.MaxValue)return "待定";
        var period=_world.SocialPeriods.LastOrDefault(p=>p.StartSeconds<=at &&
            (p.EndSeconds<0 || at<p.EndSeconds));
        if(period==null)return "地质 "+SpanText(at);
        long elapsed=at-period.StartSeconds;
        long year=period.FirstYear+elapsed/World.YearSeconds;
        string hour=clock && elapsed%World.DaySeconds!=0?$"  {elapsed/3600%24:00}:{elapsed/60%60:00}":"";
        return $"{year} 年 {elapsed%World.YearSeconds/World.DaySeconds+1} 日"+hour;
    }

    private string PointTime(ReplayPoint p)
    {
        if (p.IsAnnual) return $"第 {p.Year} 年末";
        if (_playSource is not {} w || w.SocietyYearAt(p.Seconds) == 0) return "地质 " + SpanText(p.Seconds);
        var period = w.SocialPeriods.Last(i => i.StartSeconds <= p.Seconds);
        long t = p.Seconds - period.StartSeconds + (period.FirstYear - 1) * World.YearSeconds;
        return When(t) + (t % World.DaySeconds == 0 ? "" : $"  {t % World.DaySeconds} 秒");
    }

    private void PlaybackKeys(float x, float y)
    {
        KeyAt("replayLive", "重放当前局", x + 988, y + 104, 152, 36, 3);
        for (int i = 0; i < ReplayRows && ReplayStart + i < _steps.Count; i++)
        {
            var p = _steps[ReplayStart + i];
            KeyAt($"point{i}", $"{p.Key}    /    {PointTime(p)}    /    {PointKind(p)}", x + 15, y + 160 + 67 * i,
                467, 60, _cursor == ReplayStart + i ? 1 : 3, true, Clip(p.Text, 435, 14));
        }
        KeyAt("playFirst", "起点", x, y + 593, 83, 43, 3, _cursor > 0);
        KeyAt("playPrevious", "上一条", x + 92, y + 593, 114, 43, 3, _cursor > 0);
        KeyAt("playToggle", _playing ? "暂停" : _cursor == _steps.Count - 1 ? "重播" : "播放", x + 216, y + 593, 134, 43, 2, _steps.Count > 1);
        KeyAt("playNext", "下一条", x + 360, y + 593, 114, 43, 3, _cursor < _steps.Count - 1);
        KeyAt("playLast", "末尾", x + 484, y + 593, 84, 43, 3, _cursor < _steps.Count - 1);
        KeyAt("nextInput", "下一次干涉    →", x + 954, y + 593, 186, 43, 1, NextInput() >= 0);
    }

    private void DrawPlayback(float x, float y)
    {
        if (_steps.Count == 0 || _playFrame == null) return;
        var p = _steps[_cursor];
        Words("只读重放    /    " + Clip(_playLabel, 431, 16), x, y + 121, 16, White);
        Words($"事件  {_cursor + 1} / {_steps.Count}    ·    {(_playing ? "播放中" : "暂停")}", x + 956, y + 121, 15, Faint, true);
        for (int i = 0; i < ReplayRows && ReplayStart + i < _steps.Count; i++)
        {
            var point = _steps[ReplayStart + i];
            Color ink = point.IsCommand ? Gold : Aqua;
            if (_cursor == ReplayStart + i || point.IsCommand)
                DrawRect(new(x, y + 160 + i * 67, 5, 60), ink);
            else DrawCircle(new(x + 3, y + 190 + i * 67), 3, Faint, true, -1, true);
        }
        float a = x + 532, end = x + 1110;
        DrawRect(new(x + 502, y + 160, 638, 395), Panel);
        Words($"{p.Key}   {PointKind(p)}", a, y + 200, 21, p.IsCommand ? Gold : Aqua);
        Words(PointTime(p), end, y + 200, 14, Faint, true);
        Wrap(p.Text, a, y + 249, 572, 17, White, 3);
        Rule(a, y + 320, end);
        for (int i = 0; i < 2; i++)
        {
            var civ = _playFrame.Civilizations[i];
            float column = a + i * 302;
            if (_playFrame.Geological)
            {
                int planet = p.PlanetId is > 0 and <= 3 ? p.PlanetId : 2;
                var state = _playFrame.Life(planet);
                Words(_playFrame.Bodies[planet].Name + "   /   " + Stages[(int)state.Stage], column, y + 369, 20, Aqua);
                Words(state.Dormant ? "休眠中" : "连续宜居   " + SpanText(state.StableSeconds), column, y + 419, 16, White);
                break;
            }
            Words(civ.Name, column, y + 353, 16, i == 0 ? Gold : Blue);
            Words($"{civ.Population:N0} 人   /   {civ.Stock:N0} 粮", column, y + 390, 20, White);
            Words($"迁出 {civ.Migrated} 人次    ·    缺粮 {civ.ShortageYears} 年", column, y + 424, 14, Faint);
        }
        Words(p.IsAnnual ? "年结算后的世界" : "本次记录发生时", a, y + 464, 13, Faint);
        Words("玩家干涉", end, y + 464, 13, Gold, true);
        float Pos(int i) => a + i * (end - a) / Math.Max(1, _steps.Count - 1);
        DrawLine(new(a, y + 506), new(end, y + 506), Line, 3);
        DrawLine(new(a, y + 506), new(Pos(_cursor), y + 506), Aqua, 2);
        for (int i = 0; i < _steps.Count; i++)
            if (_steps[i].IsCommand) DrawLine(new(Pos(i), y + 492), new(Pos(i), y + 520), Gold, 3);
        DrawCircle(new(Pos(_cursor), y + 506), 8, p.IsCommand ? Gold : Aqua, true, -1, true);
        DrawCircle(new(Pos(_cursor), y + 506), 4, Ink, true, -1, true);
        Words("青色标记当前事件，琥珀色标记干涉点", x + 616, y + 615, 14, Faint);
    }
}
