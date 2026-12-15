using System;
using System.Linq;
using System.Collections.Generic;
using Cosmos.Core;
using Godot;

public partial class Atlas
{
    public event Action<long>? EventPicked;
    private bool _civilization, _settled;
    private int _focusCiv, _cityMask;
    private long _hoverEvent = -1;
    private YearReport? _report;
    private int[,] _residents = new int[12, 2];
    private readonly DistrictOwners[] _occupied = Offices(), _expected = Offices(), _ruins = Offices(), _claims=Offices();
    private static DistrictOwners[] Offices()=>Enumerable.Range(0,12).Select(_=>new DistrictOwners()).ToArray();
    private sealed class DistrictOwners : SortedSet<int>
    {
        public float Span(int civ)=>Count>1?Array.IndexOf(this.ToArray(),civ)/(float)(Count-1)-.5f:0;
        public Color Shade=>Count==1?Tint(Min):Paper;
    }
    private readonly List<MapAction> _actions = new();
    private sealed record MapAction(SettlementReport Row, Rect2 Badge, Vector2[][] Paths);
    private static readonly Color Ridge = new("9dccff");
    private static Color Tint(int civ) => civ switch {0=>Amber,1=>Ridge,2=>new("70e7c7"),3=>new("f59ab0"),
        _=>Color.FromHsv(civ*.618034f%1,.48f,.96f)};

    // Use the same dated report for the towns, action badges and paths. An unconfirmed
    // intervention must show only the existing inhabitants, never a proposed decision.
    private void RefreshSociety(bool civilization, YearReport? report, bool settled, int focusCiv)
    {
        _cityMask = 0;
        foreach (var site in _world.Settlements)
            if (site.PlanetId == _body && site.Population > 0) _cityMask |= 1 << site.RegionId;

        _civilization = civilization && _surface && _body == 2;
        _focusCiv = focusCiv;
        var next = _civilization && _preview is null ? report : null;
        if (next?.Year != _report?.Year || next is null || _settled != settled) _hoverEvent = -1;
        if (next is not null && ReferenceEquals(next, _report) && _settled == settled) return;
        _report = next;
        _settled = next is not null && settled;
        _actions.Clear();
        if (!_civilization) return;
        if(_residents.GetLength(1)<_world.Civilizations.Count)_residents=new int[12,_world.Civilizations.Count];
        else Array.Clear(_residents);
        for(int i=0;i<12;i++){_occupied[i].Clear();_expected[i].Clear();_ruins[i].Clear();_claims[i].Clear();}
        if (_report is null)
        {
            foreach (var site in _world.Settlements)
                RememberTown(site.RegionId, site.CivId, site.Population, false);
            return;
        }
        foreach (var row in _report.Rows)
            RememberTown(row.RegionId, row.CivId, _settled ? row.FinalPopulation : row.Population,
                !_settled && row.Incoming > 0 && row.Population == 0);
        PlaceActions();
    }

    private void RememberTown(int region, int civ, int people, bool expected)
    {
        _residents[region, civ] = people;
        if(people>0 || expected)_claims[region].Add(civ);
        if (people > 0) _occupied[region].Add(civ);
        else if (expected) _expected[region].Add(civ);
        else _ruins[region].Add(civ);
    }

    private bool Shared(int region) => _claims[region].Count>1;

    private Vector2 TownAnchor(int region, int civ)
    {
        Rect2 rect = Cell(region);
        float x = _civilization && Shared(region) ? (.5f-.46f*_claims[region].Span(civ))
            : region switch { 0 => .57f, 1 => .44f, _ => .5f };
        return rect.Position + new Vector2(rect.Size.X * x, rect.Size.Y * .27f);
    }

    private void PlaceActions()
    {
        _actions.Clear();
        if (_report is null || !_civilization || MapBounds.Size.Y <= 0) return;
        foreach (var row in _report.Rows)
        {
            bool moves = row.Choice.Kind == "Migrate" && row.Outgoing > 0 && row.TargetId is >= 0 and < 12;
            if (!moves && !(row.Choice.Kind == "Open" && row.Used > 0)) continue;
            var rect = Cell(row.RegionId);
            bool shared = Shared(row.RegionId);
            float width = shared ? (rect.Size.X - 22)/_claims[row.RegionId].Count : Math.Min(116, rect.Size.X - 48);
            float x = shared ? rect.GetCenter().X + -width/2-(width+6)*(_claims[row.RegionId].Count-1)*_claims[row.RegionId].Span(row.CivId)
                : rect.GetCenter().X - width / 2;
            var badge = new Rect2(x, rect.End.Y - 73, width, 29);
            Vector2[][] paths = moves ? Route(row) : [];
            for (int i = 0; i < paths.Length; i++)
                paths[i] = SpacedRoute(paths[i], i == 0 ? 10 : 1, i == paths.Length - 1 ? 20 : 3);
            _actions.Add(new MapAction(row, badge, paths));
        }
    }

    // Build these in Refresh, not in _Draw. Mouse input and headless checks use the same
    // segments that are shown, even before the next display frame.
    public Vector2 EventPoint(long eventId)
    {
        foreach (var action in _actions)
        {
            if (action.Row.EventId != eventId) continue;
            foreach (var path in action.Paths)
            {
                for (int i = path.Length / 2 & ~1; i + 1 < path.Length; i += 2)
                {
                    Vector2 onLine = path[i].Lerp(path[i + 1], .5f);
                    if (HitAction(onLine) == eventId) return onLine;
                }
            }
            return action.Badge.GetCenter();
        }
        return new(-1, -1);
    }

    private long HitAction(Vector2 point)
    {
        foreach (var action in _actions)
            if (action.Badge.HasPoint(point)) return action.Row.EventId;
        float best = 8 * 8;
        long answer = -1;
        foreach (var action in _actions)
        foreach (var path in action.Paths)
        for (int i = 1; i < path.Length; i++)
        {
            var segment = path[i] - path[i - 1];
            float t = Math.Clamp((point - path[i - 1]).Dot(segment) / Math.Max(.001f, segment.LengthSquared()), 0, 1);
            float d = point.DistanceSquaredTo(path[i - 1] + segment * t);
            if (d < best) { best = d; answer = action.Row.EventId; }
        }
        return answer;
    }

    private Vector2[][] Route(SettlementReport row)
    {
        var a = TownAnchor(row.RegionId, row.CivId);
        var b = TownAnchor(row.TargetId, row.CivId);
        var source = Cell(row.RegionId);
        if (row.RegionId / 4 == row.TargetId / 4)
        {
            // Consecutive longitude cells meet at the map seam. Never draw through the two
            // unrelated regions in between when the route crosses that seam.
            float bend = row.CivId == 0 ? -18 : 18;
            if (Math.Abs(row.TargetId - row.RegionId) == 3)
            {
                bool left = row.RegionId % 4 == 0;
                var exit = new Vector2(left ? MapBounds.Position.X : MapBounds.End.X, a.Y + bend * .5f);
                var enter = new Vector2(left ? MapBounds.End.X : MapBounds.Position.X, exit.Y);
                return [ArcPath(a, exit, bend * .25f), ArcPath(enter, b, bend * .25f)];
            }
            return [ArcPath(a, b, bend)];
        }

        // Keep the vertical part beside the name plate and action badge.
        bool reverse = a.Y > b.Y;
        if (reverse) (a, b) = (b, a);
        float x = row.CivId == 0 ? source.End.X - 11 : source.Position.X + 11;
        var path = new Vector2[25];
        var p = new Vector2(x, a.Y + source.Size.Y * .27f);
        var q = new Vector2(x, b.Y - source.Size.Y * .30f);
        for (int i = 0; i <= 8; i++)
        {
            float t = i / 8f;
            path[i] = a.BezierInterpolate(new(Mathf.Lerp(a.X, x, .46f), a.Y + 2), new(x, a.Y + 9), p, t);
            path[8 + i] = p.Lerp(q, t);
            path[16 + i] = q.BezierInterpolate(new(x, b.Y - 14), new(Mathf.Lerp(b.X, x, .48f), b.Y - 4), b, t);
        }
        if (reverse) Array.Reverse(path);
        return [path];
    }

    // Sample by arc length for regular dashes and leave a gap around the town at each end.
    private static Vector2[] SpacedRoute(Vector2[] path, float start, float trim)
    {
        var lengths = new float[path.Length];
        for (int i = 1; i < path.Length; i++)
            lengths[i] = lengths[i - 1] + path[i].DistanceTo(path[i - 1]);
        float end = lengths[^1] - trim;
        if (end <= start) return path;
        int steps = Math.Max(3, (int)MathF.Round((end - start) / 8) | 1);
        var output = new Vector2[steps + 1];
        int index = 1;
        for (int i = 0; i <= steps; i++)
        {
            float distance = Mathf.Lerp(start, end, (float)i / steps);
            while (index < path.Length - 1 && lengths[index] < distance) index++;
            float t = (distance - lengths[index - 1]) / Math.Max(.001f, lengths[index] - lengths[index - 1]);
            output[i] = path[index - 1].Lerp(path[index], t);
        }
        return output;
    }

    private static Vector2[] ArcPath(Vector2 a, Vector2 b, float bend)
    {
        var points = new Vector2[21];
        for (int i = 0; i < points.Length; i++)
        {
            float t = i / 20f;
            points[i] = a.Lerp(b, t) + Vector2.Down * (bend * 4 * t * (1 - t));
        }
        return points;
    }

    private void DrawSociety()
    {
        Rect2 map = MapBounds;
        DrawRect(map, new Color("030c184f"));
        if (IsShowingForecast) DrawIce(null, Paper, true);
        for (int id = 0; id < 12; id++)
        {
            var rect = Cell(id);
            if (_occupied[id].Count>0)
            {
                var tone = _occupied[id].Shade;
                DrawRect(rect, new Color(tone, .15f));
                DrawRect(new(rect.Position + Vector2.One * 4, new(rect.Size.X - 8, 2)), tone);
            }
            if (_region == id || _hover == id)
            {
                DrawRect(rect, new Color(_region == id ? Cyan : Paper, .07f));
                DrawRect(rect.Grow(-1.5f), _region == id ? Cyan : Paper, false, _region == id ? 2.5f : 1.3f);
            }
        }
        DrawGrid(map);
        // Only mark cold conditions actually recorded for the displayed year.
        if (_report is not null)
        {
            int marked = 0;
            foreach (var row in _report.Rows)
            {
                int bit = 1 << row.RegionId;
                if (!row.Climate.Cold || (marked & bit) != 0) continue;
                marked |= bit;
                Frost(Cell(row.RegionId).Position + new Vector2(19, 21));
            }
        }
        foreach (var action in _actions) DrawRoute(action);
        for (int id = 0; id < 12; id++) DrawDistrict(id);
        foreach (var action in _actions) DrawAction(action);
        DrawSocietyLegend();
    }

    private void DrawSocietyLegend()
    {
        if (IsShowingForecast)
        {
            Frost(new(32, 25));
            Text("北岸寒潮预报", new(52, 25), 16, Paper, HorizontalAlignment.Left);
            bool large = Main.AccessSize(16) > 16;
            Text($"岁灯自然变暗 {1 - _world.NaturalFactor:0%}", new(large ? 188 : 167, 25), 15, Ridge, HorizontalAlignment.Left);
            float offset = large ? 380 : 320;
            DrawLine(new(offset, 25), new(offset + 30, 25), Paper, 2, true);
            Text("预测冰线", new(offset + 40, 25), 14, Paper, HorizontalAlignment.Left);
        }
        else if(_world.Civilizations.Count>2)
        {
            Text($"本星共有 {_world.Civilizations.Count(c=>c.Alive && _world.HomePlanet(c.Id)==_body)} 个在住政区",new(30,25),15,Paper,HorizontalAlignment.Left);
        }
        else for (int civ = 0; civ < 2; civ++)
        {
            int total = 0;
            for (int i = 0; i < 12; i++) total += _residents[i, civ];
            var p = new Vector2(30 + civ * (Main.AccessSize(15) > 15 ? 185 : 162), 25);
            var tint = Tint(civ);
            Glyph(p, civ, tint, _focusCiv == civ);
            Text($"{_world.Civilizations[civ].Name}  {total:N0} 人", p + Vector2.Right * 16, 15, tint, HorizontalAlignment.Left);
        }
        string when = _report is null ? "当前聚落" : _settled
            ? $"第 {_report.Year} 年末  ·  已执行" : $"第 {_report.Year} 年末  ·  预演，尚未执行";
        if (IsShowingForecast && Main.AccessSize(15) > 15)
            when = "第 1 年末  ·  预演";
        Text(when, new(MapBounds.End.X, 25), 15, _settled ? Paper : Cyan, HorizontalAlignment.Right,
            MapBounds.End.X - (IsShowingForecast ? Main.AccessSize(15) > 15 ? 508 : 430 : 387));

        var start = new Vector2(MapBounds.Position.X, Size.Y - 22);
        if (_report is null)
        {
            Text(_preview is null ? "选择地块查看聚落" : "干涉预览期间仅显示当前人口", start, 14, Muted, HorizontalAlignment.Left);
            return;
        }
        var end = start + Vector2.Right * 30;
        if (_settled) DrawDashedLine(start, end, Paper, 2, 5);
        else DrawLine(start, end, Paper, 2);
        Arrow(end, Vector2.Right, Paper);
        Text(_settled ? "历史轨迹" : "迁徙路线", end + Vector2.Right * 10, 14, Paper, HorizontalAlignment.Left);
        Warehouse(start + Vector2.Right * 130, Paper);
        Text("开仓", start + Vector2.Right * 146, 14, Paper, HorizontalAlignment.Left);
        Frost(start + Vector2.Right * 209);
        Text("寒潮", start + Vector2.Right * 225, 14, Paper, HorizontalAlignment.Left);
        string note = _actions.Count == 0 ? "本年无迁徙或开仓" : "点击路线或粮仓查看决策";
        if (_hover >= 0 && Shared(_hover))
            note = string.Join("  ·  ",_claims[_hover].Select(k=>$"{_world.Civilizations[k].Name} {_residents[_hover,k]:N0} 人"));
        if (_memoryByRegion[_hover >= 0 ? _hover : _region] is {} memory)
            note = DescribeMemory(memory);
        foreach (var action in _actions)
        {
            var row = action.Row;
            if (row.EventId != _hoverEvent) continue;
            var regions = _world.Regions(2);
            note = action.Paths.Length != 0
                ? $"{regions[row.RegionId].Name} → {regions[row.TargetId].Name}  ·  {row.Outgoing:N0} 人"
                : $"{regions[row.RegionId].Name}开仓 {row.Used:N0} 粮  ·  余 {row.Remaining:N0} 粮";
        }
        Text(note, new(MapBounds.End.X, start.Y), 14, _hoverEvent >= 0 ? Cyan : Muted, HorizontalAlignment.Right,
            MapBounds.Size.X - 280);
    }

    private void DrawDistrict(int id)
    {
        Rect2 cell = Cell(id);
        int total=0;
        foreach(int civ in _claims[id])
        {
            total+=_residents[id,civ];
            var pos = TownAnchor(id, civ);
            var color = Tint(civ);
            if (_occupied[id].Contains(civ))
            {
                int lights = Math.Clamp((int)(MathF.Sqrt(_residents[id, civ]) * .7f), 4, 27);
                Glow(pos, 21 + lights, new(color, .9f));
                for (int j = 0; j < lights; j++)
                {
                    var p = pos + Vector2.FromAngle(j * 2.4f) * MathF.Sqrt(j + 1) * new Vector2(5.7f, 3.5f);
                    DrawRect(new Rect2(p.Round(), new Vector2(2.6f, 2)), color);
                }
                Glyph(pos, civ, color, true);
            }
            else if (_expected[id].Contains(civ))
            {
                Glyph(pos, civ, color, false);
                for (int q = 0; q < 4; q++)
                    DrawArc(pos, 13, q * 1.57f, q * 1.57f + .86f, 9, color, 1.7f, true);
            }
        }

        bool busy = total > 0 || _expected[id].Count>0 || _ruins[id].Count>0;
        string label = _world.Regions(2)[id].Name;
        string number = total > 0 ? $"{total:N0} 人" : _expected[id].Count>0 ? "待迁入" : _ruins[id].Count>0 ? "遗址" : "";
        int margin = Main.AccessSize(15) > 15 ? 10 : 20;
        var rect = new Rect2(cell.Position.X + margin, cell.End.Y - 38, cell.Size.X - margin * 2, 29);
        if (!busy) rect.Size = new(TextWidth(label, 15) + 18, rect.Size.Y);
        Color colorText = _region == id ? Cyan : busy ? Paper : new("b8cbda");
        DrawRect(rect, _region == id ? new Color("082834f4") : busy ? new("071422ee") : new("06101cb0"));
        Text(label, rect.Position + new Vector2(8, 14.5f), 15, colorText, HorizontalAlignment.Left);
        if (!busy) return;
        var colorPeople = _occupied[id].Shade;
        Text(number, rect.End - new Vector2(8, 14.5f), 15, colorPeople, HorizontalAlignment.Right,
            rect.Size.X - 22 - TextWidth(label, 15));
    }

    private void Glyph(Vector2 p, int civ, Color color, bool occupied)
    {
        DrawCircle(p, 9, Ink, true, -1, true);
        if (civ == 0) DrawCircle(p, 6, color, false, 2, true);
        else DrawPolyline(new[] { p + Vector2.Up * 7, p + Vector2.Right * 7, p + Vector2.Down * 7,
            p + Vector2.Left * 7, p + Vector2.Up * 7 }, color, 2, true);
        if (occupied) DrawCircle(p, 2.4f, Paper, true, -1, true);
    }

    private void DrawRoute(MapAction action)
    {
        var row = action.Row;
        bool hot = row.EventId == _hoverEvent;
        Color tone = hot ? Cyan : Tint(row.CivId);
        foreach (var path in action.Paths)
        {
            DrawPolyline(path, new Color(_settled ? "05121b93" : "05121bce"), hot ? 7 : 5, true);
            float weight = hot ? 3.8f : 2.8f;
            if (_settled)
            {
                for (int k = 0; k < path.Length - 1; k += 2)
                    DrawLine(path[k], path[k + 1], tone, weight, true);
            }
            else DrawPolyline(path, tone, weight, true);
            Arrow(path[^1], (path[^1] - path[^2]).Normalized(), tone);
        }
    }

    private void DrawAction(MapAction action)
    {
        var row = action.Row;
        var rect = action.Badge;
        var center = rect.GetCenter();
        bool move = action.Paths.Length > 0;
        bool hot = row.EventId == _hoverEvent;
        var tone = hot ? Cyan : Tint(row.CivId);
        DrawRect(rect, hot ? new Color("093442") : new("071323f5"));
        DrawRect(rect, new Color(tone, hot ? 1 : .82f), false, hot ? 2 : 1);
        Vector2 icon = rect.Position + new Vector2(15, 14);
        if (move)
        {
            var direction = (row.TargetId - row.RegionId) switch
            {
                4 => Vector2.Down, -4 => Vector2.Up,
                1 or -3 => Vector2.Right, _ => Vector2.Left
            };
            DrawLine(icon - direction * 7, icon + direction * 6, tone, 2, true);
            Arrow(icon + direction * 7, direction, tone);
        }
        else
        {
            Warehouse(icon, tone);
            float fraction = Math.Clamp((float)row.Remaining / Math.Max(1, row.Initial), 0, 1);
            var bar = new Rect2(rect.Position.X + 3, rect.End.Y - 4, rect.Size.X - 6, 2);
            DrawRect(bar, new Color(tone, .21f));
            DrawRect(new(bar.Position, new Vector2(bar.Size.X * fraction, 2)), tone);
        }
        string amount = move ? $"{row.Outgoing} 人" : $"{row.Used} 粮";
        string full = (move ? "迁出 " : "开仓 ") + amount;
        if (rect.Size.X >= 108 && TextWidth(full, 14) <= rect.Size.X - 33) amount = full;
        Text(amount, center + new Vector2(11, move ? 0 : -1), rect.Size.X < 100 ? 13 : 14, tone,
            max: rect.Size.X - 31);
    }

    private void Warehouse(Vector2 p, Color tone)
    {
        DrawPolyline(new[] { p + new Vector2(-8, -1), p + new Vector2(0, -7), p + new Vector2(8, -1) },
            tone, 2, true);
        DrawRect(new(p + new Vector2(-6, 0), new(12, 6)), tone, false, 1.6f);
        DrawLine(p + new Vector2(0, 1), p + Vector2.Down * 5, tone, 1.4f);
    }

    private void Frost(Vector2 p)
    {
        DrawCircle(p, 11, new Color("0b2036cc"), true, -1, true);
        for (int k = 0; k < 6; k++)
        {
            Vector2 ray = Vector2.FromAngle(k * Mathf.Tau / 6 + Mathf.Pi * .5f);
            Vector2 arm = ray.Orthogonal() * 2;
            DrawLine(p, p + ray * 8.5f, Paper, 1f, true);
            DrawPolyline(new[] { p + ray * 6 + arm, p + ray * 4, p + ray * 6 - arm }, Paper, 1f, true);
        }
    }

    private void Arrow(Vector2 p, Vector2 forward, Color tone)
    {
        Vector2 side = forward.Orthogonal() * 5;
        Vector2 back = p - forward * 8;
        DrawPolyline(new[] { back + side, p, back - side }, tone, 2.5f, true);
    }
}
