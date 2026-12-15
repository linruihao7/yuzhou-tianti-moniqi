using Cosmos.Core;
using Godot;
using System;
using System.Linq;

public partial class Atlas
{
    public event Action<int>? RelayPicked;
    public int SelectedRelay { get; set; } = -1;
    private readonly Rect2[] _relayLabels = new Rect2[4];

    private float RelayRadius(int planet) => Math.Max(Disc(planet) + 52, 112 * ScaleUnit * MathF.Pow(_zoom, .46f));
    public Vector2 RelayPoint(int planet)
    {
        float theta = (float)((_world.Seconds % (World.DaySeconds * 23)) * Math.Tau / (World.DaySeconds * 23)) + .55f * planet;
        return BodyPoint(planet) + Project(Vector2.FromAngle(theta)) * RelayRadius(planet);
    }

    private int HitRelay(Vector2 point)
    {
        if (_surface || _preview != null) return -1;
        foreach (var s in _world.Stations)
            if (s.Visible && (point.DistanceTo(RelayPoint(s.PlanetId)) <= 26 * ScaleUnit ||
                _relayLabels[s.PlanetId].HasPoint(point))) return s.PlanetId;
        return -1;
    }

    private void DrawRelays()
    {
        Array.Clear(_relayLabels);
        foreach (var s in _world.Stations)
        {
            if (!s.Visible) continue;
            int planet = s.PlanetId;
            Vector2 point = RelayPoint(planet);
            Color tone = s.Active ? Cyan : Amber;
            bool selected = SelectedRelay == planet;
            Orbit(BodyPoint(planet), RelayRadius(planet), new(tone, selected ? .56f : .29f), true);
            if (!new Rect2(Vector2.Zero, Size).Grow(15).HasPoint(point)) continue;
            Glow(point, 52 * ScaleUnit, new(tone, selected ? .48f : .24f));
            if (selected || _hover == 5 + planet)
            {
                DrawCircle(point, 35 * ScaleUnit, new Color(Ink,.72f));
                DrawArc(point, 35 * ScaleUnit, -2.95f, -.25f, 32, tone, 1.4f, true);
                DrawArc(point, 35 * ScaleUnit, .2f, 2.9f, 32, tone, 1.4f, true);
            }
            RelayArt.Draw(this, point, (selected ? .34f : .26f) * ScaleUnit, s.Active, true);
            string label = _world.Bodies[planet].Name + "中继站" + (s.Active ? "   ·   在轨" : "   /   离线");
            Vector2 box = new(TextWidth(label, 14) + 20, 31);
            foreach (var d in new[] {Vector2.Right,Vector2.Left,Vector2.Up,Vector2.Down})
            {
                var pos = point + d * (41 * ScaleUnit) + d * box * .5f - box * .5f;
                var rect = new Rect2(pos.Round(),box);
                if (!new Rect2(5, 4, Size.X-10, Size.Y-43).Encloses(rect) ||
                    _labels.Any(b => b.HasArea() && b.Intersects(rect)) ||
                    _relayLabels.Any(b => b.HasArea() && b.Intersects(rect)) ||
                    Enumerable.Range(0, 5).Any(i => rect.Grow(Disc(i) + 5).HasPoint(BodyPoint(i)))) continue;
                _relayLabels[planet] = rect;
                DrawRect(rect, new Color("0a2032ed"));
                DrawRect(new Rect2(rect.Position, new Vector2(3,box.Y)), tone);
                Text(label, rect.GetCenter(), 14, tone);
                break;
            }
        }
    }

    private void DrawExchange(YearReport? report)
    {
        if (_preview != null || report == null) return;
        var trade = report.Diplomacy.FirstOrDefault(e => e.PlanetId == _body && e.Kind is "Food" or "Knowledge");
        if (trade == null || trade.FromRegionId == trade.ToRegionId) return;
        var a = Cell(trade.FromRegionId).GetCenter() + Vector2.Up * 19;
        var b = Cell(trade.ToRegionId).GetCenter() + Vector2.Up * 19;
        var delta = (b - a).Normalized();
        a += delta * 38;
        b -= delta * 38;
        var normal = new Vector2(-delta.Y,delta.X);
        if (normal.Y > 0) normal = -normal;
        var control = (a + b) * .5f + normal * 41;
        Vector2 Curve(float t) => a.Lerp(control,t).Lerp(control.Lerp(b,t),t);
        var track = Enumerable.Range(0, 25).Select(i => Curve(i / 24f)).ToArray();
        DrawPolyline(track, Ink, 6, true);
        DrawPolyline(track, Cyan, 2.5f, true);
        var tangent = (b - control).Normalized();
        var perp = tangent.Orthogonal();
        DrawColoredPolygon([b + tangent * 6,b - tangent * 8 + perp * 6,b - tangent * 8 - perp * 6], Cyan);
        string label = trade.Kind == "Food" ? $"援粮 {trade.Amount}" : $"交流 +{trade.Amount}";
        var p = Curve(.5f);
        var half = new Vector2(TextWidth(label, 13) / 2 + 8, 12);
        DrawRect(new Rect2(p - half, half * 2), Ink);
        Text(label,p,13,Cyan);
    }

    private void DrawWorksite()
    {
        if (_preview != null) return;
        var site = _world.Station(_body);
        foreach (var d in _world.Developments)
        {
            if (!d.Observatory || _world.HomePlanet(d.CivId) != _body || d.ObservatoryRegion < 0 ||
                !_world.Civilizations[d.CivId].Alive) continue;
            var p = Cell(d.ObservatoryRegion).Position + new Vector2(27, 25);
            DrawCircle(p, 16, Ink);
            DrawArc(p, 9, 0, MathF.PI, 16, Paper, 2, true);
            DrawLine(p + new Vector2(-9,0),p + new Vector2(9,0),Paper,2,true);
            DrawLine(p + new Vector2(0,9),p+new Vector2(0,12),Paper,2,true);
            DrawLine(p,p+new Vector2(5,-7),Cyan,2,true);
            DrawCircle(p+new Vector2(5,-7),2.4f,Cyan);
        }
        if (site.Status == "None" || site.Visible || site.RegionId < 0) return;
        var cell = Cell(site.RegionId);
        var basePos = cell.Position + new Vector2(cell.Size.X - 89, 10);
        Color ink = site.Status == "Paused" ? new("ff9383") : Amber;
        DrawRect(new Rect2(basePos,new(79,31)), Ink);
        Text((site.Status == "Paused" ? "停工 " : "工地 ") + site.Invested + "%", basePos + new Vector2(39,13),13,ink,
            max: 75);
        DrawRect(new Rect2(basePos + Vector2.Down*28, new(79 * site.Invested / 100f,3)), ink);
        var q = basePos + new Vector2(56,35);
        DrawLine(q, q + Vector2.Down * 30, Ink, 6);
        DrawLine(q, q + Vector2.Down * 30, ink, 3);
        DrawLine(q + new Vector2(-21,4),q + new Vector2(13,4),ink,3,true);
        DrawLine(q + new Vector2(-17,5),q + new Vector2(-17,17),ink,1.5f);
    }
}
