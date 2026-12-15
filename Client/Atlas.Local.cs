using System;
using Cosmos.Core;
using Godot;

public partial class Atlas
{
    // Local light is a visual cue, not a second clock. No forecast or animation writes to World.
    private static readonly Color Violet = new("d3baff");
    private static readonly int[][] PulseLengths = [[1, 1, 1], [1, 1, 3], [3, 1, 3]];
    internal static ReadOnlySpan<int> Pulses(int pattern) => PulseLengths[pattern];
    private const float FeedbackDuration = 4.2f;
    private WorldEvent? _feedback;
    private float _age;
    private bool _reducedFlash;
    private readonly SignalMemory?[] _memoryByRegion = new SignalMemory?[12];
    private readonly long[] _lastWitnessAt = new long[12];
    private World? _memoryWorld;
    private int _memoryYear, _memoryCount = -1, _memoryBody;
    private bool _memoryHistory;
    private bool LocalPreview => _preview is { IsSignal: true } or { IsAid: true };
    public bool IsShowingIntervention => _surface && (LocalPreview || _feedback != null);
    public bool IsShowingForecast => _civilization && !_settled && _preview is null && _feedback is null &&
        _world.Year == 1 && _world.NaturalFactor < 1 && _world.Luminosity == 1 &&
        _world.Bodies[2].Radius == 1 && _world.Climate(2, 0).Cold;

    public bool ReducedFlash
    {
        get => _reducedFlash;
        set { _reducedFlash = value; QueueRedraw(); }
    }

    /// <summary>Start only for an accepted command. Its event supplies fresh observations,
    /// including zero observations on an identical repeat in the same simulation second.</summary>
    public void PlayIntervention(Preview command)
    {
        if (!_surface || _settled || _preview != null || _world.Events.Count == 0) return;
        var record = _world.Events[^1];
        if (record.CommandId != command.Id || record.TargetId != _body || record.RegionId != _region ||
            record.Kind != command.Kind || !(command.IsSignal || command.IsAid)) return;
        _feedback = record;
        _age = 0;
        RefreshMemories();
        SetProcess(true);
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (_feedback is null) return;
        _age += (float)delta;
        if (_age >= FeedbackDuration) EndIntervention();
        else if (!ReducedFlash && _age < 3.3f) QueueRedraw();
    }

    private void EndIntervention()
    {
        if (_feedback is null) return;
        _feedback = null;
        SetProcess(false);
        QueueRedraw();
    }

    // A historical map shows the latest memory available at its own date. In particular,
    // returning to year one cannot reveal a discovery that happened in year two.
    private void RefreshMemories()
    {
        if (!_surface) return;
        int year = _settled && _report != null ? _report.Year : _world.Year;
        if (ReferenceEquals(_memoryWorld, _world) && _memoryYear == year &&
            _memoryCount == _world.Memories.Count && _memoryHistory == _settled && _memoryBody == _body) return;
        _memoryWorld = _world;
        _memoryYear = year;
        _memoryHistory = _settled;
        _memoryBody = _body;
        _memoryCount = _world.Memories.Count;
        Array.Clear(_memoryByRegion);
        for (int i = _memoryCount - 1; i >= 0; i--)
        {
            var item = _world.Memories[i];
            if (item.PlanetId != _body || item.Year > year || _memoryByRegion[item.RegionId] != null) continue;
            _memoryByRegion[item.RegionId] = item;
            _lastWitnessAt[item.RegionId] = item.Seconds;
        }
        if (!_settled || _memoryCount == 0) return;
        // A repeat renews an oral account even when de-duplication creates no new memory.
        // Within one year the set of residents is fixed. A cross-year sighting always creates
        // its own record, so only repeats in the original year can extend this record.
        foreach (var signal in _world.Events)
        {
            if (signal.Seconds >= (year <= _world.Reports.Count ? _world.Reports[year - 1].EndSeconds : long.MaxValue)) break;
            if (signal.Kind != "Signal" || signal.TargetId != _body || signal.WitnessCount <= 0) continue;
            var account = _memoryByRegion[signal.RegionId];
            if (account is null || signal.Pattern != account.Pattern ||
                _world.SocietyYearAt(signal.Seconds) != account.Year) continue;
            _lastWitnessAt[signal.RegionId] = Math.Max(signal.Seconds, _lastWitnessAt[signal.RegionId]);
        }
    }

    private bool OldMemory(SignalMemory item) => _settled
        ? _world.Reports[_memoryYear - 1].EndSeconds - _lastWitnessAt[item.RegionId] >= 30 * World.YearSeconds
        : _world.IsFaded(item);

    public bool IsMemoryFaded(int region) => _surface && region is >= 0 and < 12 &&
        _memoryByRegion[region] is {} account && OldMemory(account);

    private string DescribeMemory(SignalMemory item)
    {
        string state = OldMemory(item) ? "口述渐淡" : item.Anomaly ? "异常线索" : "目击记录";
        string place = _world.Regions(item.PlanetId)[item.RegionId].Name;
        return $"{place}  ·  第 {item.Year} 年  ·  {World.SignalPatterns[item.Pattern]}  ·  {state}";
    }

    private void DrawMemoryMarkers()
    {
        if (_preview != null) return;
        foreach (var item in _memoryByRegion)
        {
            if (item is null) continue;
            var cell = Cell(item.RegionId);
            Vector2 p = new(cell.End.X - 25, cell.Position.Y + 21);
            Color tone = OldMemory(item) ? Muted : Violet;
            DrawCircle(p, 11, new Color("18182dee"), true, -1, true);
            Spark(p, 7, tone);
            if (item.Anomaly) DrawCircle(p, 11, tone, false, 1.5f, true);
        }
        if (!_civilization && _memoryByRegion[_hover >= 0 ? _hover : _region] is {} memory)
        {
            DrawRect(new Rect2(0, MapBounds.End.Y + 2, Size.X, 42), Ink);
            Spark(new(33, Size.Y - 22), 7, Violet);
            Text(DescribeMemory(memory), new(52, Size.Y - 22), 14, Violet, HorizontalAlignment.Left);
        }
    }

    private void DrawLocalPreview(Preview draft)
    {
        var map = MapBounds;
        var area = Cell(draft.RegionId);
        var regions = _world.Regions(_body);
        _terrain[_body] ??= MakeTerrain(_body);
        DrawTextureRect(_terrain[_body]!, map, false);
        DrawRect(map, new Color("030c195e"));
        if (draft.IsSignal)
        {
            _sky ??= MakeSky();
            DrawTextureRect(_sky, map, false, new Color(1, 1, 1, .48f));
        }
        DrawGrid(map);
        Color tint = draft.IsSignal ? Violet : Amber;
        DrawRect(area.Grow(-2), new Color(tint, .1f));
        DrawRect(area.Grow(-1.5f), Cyan, false, 2.6f);
        for (int i = 0; i < 12; i++)
        {
            bool chosen = draft.RegionId == i;
            var rect = Cell(i);
            var residents = new DistrictOwners();
            foreach (var site in _world.Settlements)
                if (site.PlanetId == _body && site.RegionId == i && site.Population > 0) residents.Add(site.CivId);
            if (chosen || residents.Count>0) DrawRecipients(draft, i, residents);
            var plate = new Rect2(rect.Position.X + 8, rect.End.Y - 38, rect.Size.X - 16, 29);
            DrawRect(plate, chosen ? new Color("0c2635ef") : new("071322c9"));
            Text(regions[i].Name, plate.Position + new Vector2(9, 14.5f), 15, chosen ? Cyan : Paper, HorizontalAlignment.Left);
            string detail = chosen ? draft.IsAid ? $"+{draft.Amount} 粮" : draft.WitnessCount == 0 ? "无人" : "照射区"
                : residents.Count>0 ? "聚落" : "";
            if (detail.Length > 0) Text(detail, plate.End - new Vector2(9, 14.5f), 14, chosen ? tint : Amber,
                HorizontalAlignment.Right, plate.Size.X - 24 - TextWidth(regions[i].Name, 15));
        }

        string location = $"{_world.Bodies[_body].Name}  /  {regions[draft.RegionId].Name}";
        if (draft.IsSignal)
        {
            SignalHeader($"发光预览  ·  {location}", draft.Pattern, -1);
            string scope = draft.WitnessCount == 0 ? "这里没有目击者，只会留下世界记录" :
                $"本区有 {draft.WitnessCount} 个文明可目击";
            FeedbackBar("照射范围仅限框内区域", scope, Violet);
        }
        else
        {
            Text($"赐粮预览  ·  {location}", new(22, 25), 16, Cyan, HorizontalAlignment.Left);
            Text($"{_world.Civilizations[draft.CivId].Name}文明  ·  +{draft.Amount} 粮", new(map.End.X, 25), 16, Amber, HorizontalAlignment.Right);
            FeedbackBar("仅投放至选中聚落", $"库存  {draft.OldValue:N0}  →  {draft.Value:N0} 粮", Amber);
        }
    }

    private void DrawRecipients(Preview draft, int region, DistrictOwners residents)
    {
        var rect = Cell(region);
        bool selected = draft.RegionId == region;
        for (int civ = 0; civ < Math.Max(1,_world.Civilizations.Count); civ++)
        {
            if (residents.Count==0 ? civ!=0 : !residents.Contains(civ)) continue;
            var anchor = TownAnchor(region, civ);
            if (residents.Count>1) anchor.X = rect.Position.X + (.5f-.46f*residents.Span(civ)) * rect.Size.X;
            if (selected) anchor.Y = rect.Position.Y + rect.Size.Y * .52f;
            Vector2 sky = new(anchor.X, rect.Position.Y + 23);
            if (selected && draft.IsSignal)
            {
                sky.X = rect.GetCenter().X;
                LightOverTown(sky, anchor, .54f, 1, false);
                for (int j = 0; j < 12; j++)
                    DrawArc(anchor, 25, j * Mathf.Tau / 12, (j + .64f) * Mathf.Tau / 12, 7, Violet, 1.5f, true);
            }
            else if (selected && draft.CivId == civ)
            {
                Glow(sky, 43, new(Amber, .49f));
                Wheat(sky, Amber);
                DrawLine(sky + Vector2.Down * 14, anchor - Vector2.Down * 24, Amber, 1.8f, true);
                Arrow(anchor - Vector2.Down * 24, Vector2.Down, Amber);
                DrawCircle(anchor, 19, Amber, false, 1.7f, true);
            }
            if (residents.Count>0)
            {
                Glow(anchor, 32, new(Tint(civ), .82f));
                Glyph(anchor, civ, Tint(civ), true);
            }
            else
            {
                DrawCircle(anchor, 6, Ink, true, -1, true);
                DrawCircle(anchor, 5, Violet, false, 1.4f, true);
            }
        }
    }

    private void DrawLocalResult(WorldEvent result)
    {
        Rect2 map = MapBounds;
        var cell = Cell(result.RegionId);
        string place = _world.Regions(result.TargetId)[result.RegionId].Name;
        long year = _world.SocietyYearAt(result.Seconds);
        if (year == 0) place = $"地质期 · {place}";
        else if (year != _world.Year) place = $"第 {year} 年 · {place}";
        var anchor = TownAnchor(result.RegionId, result.CivId);
        DrawRect(new Rect2(0, 0, Size.X, 46), Ink);
        if (result.Kind == "Aid")
        {
            string civilization = _world.Civilizations[result.CivId].Name;
            Text($"{place}  ·  赐粮已入库", new(22, 25), 16, Amber, HorizontalAlignment.Left);
            Text($"库存  {result.OldValue:N0}  →  {result.Value:N0} 粮", new(map.End.X, 25), 16, Amber, HorizontalAlignment.Right);
            DrawRect(cell.Grow(-3), Amber, false, 2);
            Glow(anchor, 47, new(Amber, .45f));
            DrawCircle(anchor, 18, Amber, false, 1.5f, true);
            if (_civilization) Glyph(anchor, result.CivId, Tint(result.CivId), true);
            var emblem = anchor + Vector2.Right * (anchor.X > cell.GetCenter().X ? -39 : 39);
            DrawCircle(emblem, 15, new Color("1d1824ec"), true, -1, true);
            Wheat(emblem, Amber);
            if (!ReducedFlash && _age < 1.9f)
            {
                for (int i = 0; i < 12; i++)
                {
                    float t = (_age - i * .075f) / .92f;
                    if (t < 0 || t > 1) continue;
                    var grain = anchor + new Vector2((Hash(i + 9) - .5f) * (58 - 41 * t), -30 + 40 * t * t);
                    DrawLine(grain, grain + new Vector2(1, 4), new Color(Amber, MathF.Sin(Mathf.Pi * t)), 2, true);
                }
            }
            FeedbackBar($"{civilization}文明  ·  {place}", $"已收到 {result.Amount} 粮", Amber);
            return;
        }

        var (pulse, power) = CurrentPulse(result.Pattern);
        var light = new Vector2(cell.GetCenter().X + 19, cell.Position.Y + 13);
        if (anchor.X > light.X - 20) light.X -= 48;
        DrawRect(cell.Grow(-3), new Color(Violet, .92f), false, 2);
        if (_civilization && result.WitnessCount == 2 && Shared(result.RegionId))
        {
            light.X = cell.GetCenter().X;
            LightOverTown(light, TownAnchor(result.RegionId, 0), power, Math.Clamp(_age / 2.5f, 0, 1), !ReducedFlash);
        }
        LightOverTown(light, anchor, power, Math.Clamp(_age / 2.5f, 0, 1), !ReducedFlash);
        if (_civilization)
            foreach(int i in _occupied[result.RegionId])
                    Glyph(TownAnchor(result.RegionId, i), i, Tint(i), true);
        SignalHeader($"{place}  ·  光序已送达", result.Pattern, pulse);
        string outcome = result.WitnessCount == 0 ? "这里已经没有目击者" :
            result.Observations.Count == 0 ? "同年已有记录，证据未增加" : $"新增 {result.Observations.Count} 条目击记录";
        foreach (var memory in result.Observations)
            if (memory.Anomaly) { outcome = $"第 {memory.PreviousYear} 年的光序重现  ·  异常线索"; break; }
        FeedbackBar(result.WitnessCount == 0 ? "仅保留世界记录" : $"{result.WitnessCount} 个文明目击", outcome, Violet);
    }

    // Three single, local pulses with distinct durations. Reduced flash keeps the entire
    // illustration static, including the sequence shown as a row of short/long strokes.
    private (int Index, float Intensity) CurrentPulse(int pattern)
    {
        if (ReducedFlash) return (-1, .46f);
        float t = _age;
        for (int i = 0; i < 3; i++)
        {
            float duration = PulseLengths[pattern][i] == 1 ? .32f : .73f;
            if (t < duration) return (i, .35f + .65f * MathF.Sin(Mathf.Pi * t / duration));
            t -= duration;
            if (t < .29f) return (-1, .35f);
            t -= .29f;
        }
        return (-1, .35f);
    }

    private void SignalHeader(string title, int pattern, int pulse)
    {
        Spark(new(32, 25), 10, Violet);
        Text(title, new(53, 25), 16, Paper, HorizontalAlignment.Left);
        float x = MapBounds.End.X - 139;
        Text((ReducedFlash ? "低闪光  ·  " : "") + World.SignalPatterns[pattern],
            new(x - 16, 25), 15, Violet, HorizontalAlignment.Right);
        for (int i = 0; i < 3; i++)
        {
            float width = PulseLengths[pattern][i] == 1 ? 15 : 43;
            var tint = i == pulse ? Paper : Violet;
            DrawLine(new(x, 25), new(x + width, 25), tint, i == pulse ? 7 : 4, true);
            x += width + 18;
        }
    }

    private void FeedbackBar(string left, string right, Color tone)
    {
        DrawRect(new Rect2(0, MapBounds.End.Y + 2, Size.X, 42), Ink);
        Text(left, new(22, Size.Y - 22), 14, Paper, HorizontalAlignment.Left);
        Text(right, new(MapBounds.End.X, Size.Y - 22), 15, tone, HorizontalAlignment.Right);
    }

    private void LightOverTown(Vector2 source, Vector2 anchor, float power, float time, bool animated)
    {
        var side = (source - anchor).Normalized().Orthogonal() * 17;
        DrawColoredPolygon(new[] { source, anchor - side, anchor + side }, new Color(Violet, .12f + .18f * power));
        Glow(anchor, 43, new Color(Violet, .19f + power * .39f));
        Glow(source, 28 + power * 19, new Color(Violet, .76f));
        Spark(source, 8 + 4 * power, Paper);
        if (animated && time < 1)
            DrawCircle(anchor, 11 + time * 23, new Color(Violet, .91f * (1 - time)), false, 1.6f, true);
    }

    private void Spark(Vector2 p, float radius, Color color)
    {
        var points = new Vector2[8];
        for (int i = 0; i < 8; i++)
            points[i] = p + Vector2.FromAngle(i * Mathf.Pi * .25f) * (i % 2 == 0 ? radius : radius * .32f);
        DrawColoredPolygon(points, color);
    }

    private void Wheat(Vector2 p, Color color)
    {
        DrawLine(p + Vector2.Down * 10, p - Vector2.Down * 9, color, 1.8f, true);
        for (int i = 0; i < 3; i++)
        {
            var start = p + Vector2.Down * (6 - i * 5);
            for (int j = -1; j <= 1; j += 2)
                DrawLine(start, start + new Vector2(j * 5, -5), color, 2.7f, true);
        }
    }
}
