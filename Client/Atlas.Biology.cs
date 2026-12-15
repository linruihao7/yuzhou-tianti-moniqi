using System;
using Cosmos.Core;
using Godot;

public partial class Atlas
{
    private static readonly Color BioGreen = new("a1f1a4"), BioStone = new("e2c8b3");

    // 只描绘内核给出的当前生境和在住聚落。气候预览只改变宜居遮罩，不移动居民或预演决策。
    private void DrawBiosphere(Rect2 map)
    {
        var life = _world.Life(_body);
        var draft = _preview?.TargetId == _body && (_preview.IsSeed || _preview.IsInspire) ? _preview : null;
        bool climateEdit = _preview is { IsLight: true } || _preview is { IsOrbit: true } && _preview.TargetId == _body;
        var owners=Offices();
        Span<int> people=stackalloc int[12];
        people.Clear();
        int ruins=0,viable=0;
        var inhabited=new DistrictOwners();
        foreach (var town in _world.Settlements)
        {
            if (town.PlanetId != _body || town.Population <= 0) continue;
            owners[town.RegionId].Add(town.CivId);
            inhabited.Add(town.CivId);
            people[town.RegionId] += town.Population;
        }
        foreach (var relic in _world.Ruins)
            if (relic.PlanetId == _body) ruins |= 1 << relic.RegionId;

        DrawRect(map, new Color("04182b36"));
        for (int i = 0; i < 12; i++)
        {
            var cell = Cell(i);
            var climate = _world.Climate(_body, i, _preview);
            if (climate.Habitable) viable++;
            DrawRect(cell, climate.Habitable ? new Color("4eda8f16")
                : climate.Temperature < 5 ? new("203c655a") : new("49283855"));
            if (owners[i].Count>1)
            {
                Vector2 tr = new(cell.End.X, cell.Position.Y), bl = new(cell.Position.X, cell.End.Y);
                DrawColoredPolygon([cell.Position, tr, bl], new(Tint(owners[i].Min), .22f));
                DrawColoredPolygon([bl, tr, cell.End], new(Tint(owners[i].Max), .23f));
            }
            else if (owners[i].Count>0) DrawRect(cell, new Color(owners[i].Shade, .18f));
        }
        DrawGrid(map);
        for (int i = 0; i < 12; i++)
        {
            var cell = Cell(i);
            var mask = owners[i];
            bool selected = i == _region, targeted = i == draft?.RegionId;
            if (mask.Count>0) BioBorder(i, owners);
            if (selected || i == _hover || targeted)
            {
                var accent = targeted ? draft!.IsSeed ? BioGreen : Violet : selected ? Cyan : Paper;
                DrawRect(cell, new Color(accent, .09f));
                DrawRect(cell.Grow(-1.5f), new Color(accent, selected || targeted ? .91f : .6f), false, 1.7f);
                if (selected || targeted) BioCorners(cell.Grow(-6.5f), accent);
            }

            Vector2 anchor = new(cell.GetCenter().X, cell.GetCenter().Y - 17);
            float scale = Math.Clamp(Math.Min(cell.Size.X / 148, (cell.Size.Y - 43) / 89), .55f, 1.53f);
            bool ruin = (ruins & 1 << i) != 0;
            Vector2 pulse = anchor;
            float pulseSize = scale;
            if (targeted && mask.Count>1 && draft!.IsInspire)
            {
                pulse.X += (.414f*mask.Span(draft.CivId)) * cell.Size.X;
                pulseSize *= .68f;
            }
            if (targeted) BioBeacon(pulse, pulseSize, draft!.IsSeed ? BioGreen : Violet);
            if (targeted && draft!.IsSeed)
                BioColony(anchor, scale, i, false);
            else if (mask.Count>0)
            {
                foreach(int civ in mask)
                {
                    float offset = mask.Count>1 ? (.414f*mask.Span(civ)) * cell.Size.X : 0;
                    BioCity(anchor + Vector2.Right * offset, scale * (mask.Count>1 ? 1.36f/mask.Count : 1), civ);
                }
                if (targeted && draft!.IsInspire)
                {
                    Spark(pulse + new Vector2(19, -21) * pulseSize, 9 * pulseSize, Paper);
                    Spark(pulse + new Vector2(-26, -11) * pulseSize, 5 * pulseSize, Violet);
                }
            }
            else if (ruin) BioRuin(anchor, scale);
            else if (life.RegionId == i)
            {
                if (life.Stage == LifeStage.Microbes) BioColony(anchor, scale, i, life.Dormant);
                if (life.Stage is LifeStage.Complex or LifeStage.Intelligent)
                    BioGrove(anchor, scale, i, life.Dormant, life.Stage == LifeStage.Intelligent);
            }
            if (ruin && mask.Count>0) BioRuin(cell.Position + new Vector2(26, 21), .4f);
            BioPlate(i, mask, people[i], ruin, climateEdit);
        }
        BioLegend(map, life, draft, climateEdit, viable, inhabited, ruins);
    }

    private void BioCorners(Rect2 box, Color color)
    {
        for (int n = 0; n < 4; n++)
        {
            Vector2 corner = new(n < 2 ? box.Position.X : box.End.X, n % 2 == 0 ? box.Position.Y : box.End.Y);
            DrawPolyline([corner + Vector2.Right * (n < 2 ? 14 : -14), corner,
                corner + Vector2.Down * (n % 2 == 0 ? 14 : -14)], color, 2.7f, true);
        }
    }

    // 每一方独立描边。同色相邻处只留地理网格，横向越过地图接缝的连片政区用同色箭头接合。
    private void BioBorder(int i, DistrictOwners[] owners)
    {
        int column = i % 4;
        foreach(int civ in owners[i])
        {
            var tone = Tint(civ);
            var rect = Cell(i).Grow(civ == 0 ? -3.2f : -5.2f);
            bool west = owners[column == 0 ? i + 3 : i - 1].Contains(civ);
            bool east = owners[column == 3 ? i - 3 : i + 1].Contains(civ);
            bool north = i >= 4 && owners[i - 4].Contains(civ);
            bool south = i < 8 && owners[i + 4].Contains(civ);
            var outer = Cell(i);
            float x = west ? outer.Position.X : rect.Position.X, right = east ? outer.End.X : rect.End.X;
            float y = north ? outer.Position.Y : rect.Position.Y, bottom = south ? outer.End.Y : rect.End.Y;
            void Edge(Vector2 from, Vector2 to)
            {
                DrawLine(from, to, new Color(Ink, .71f), 4.6f, true);
                DrawLine(from, to, tone, 2.2f, true);
            }
            if (!north) Edge(new(x, y), new(right, y));
            if (!south) Edge(new(x, bottom), new(right, bottom));
            if (!west) Edge(new(x, y), new(x, bottom));
            if (!east) Edge(new(right, y), new(right, bottom));
            if (west && column == 0) Arrow(new(x + 5, rect.GetCenter().Y), Vector2.Left, tone);
            if (east && column == 3) Arrow(new(right - 5, rect.GetCenter().Y), Vector2.Right, tone);
        }
    }

    private void BioPlate(int id, DistrictOwners owners, int population, bool relic, bool predicted)
    {
        var cell = Cell(id);
        var site = _world.Regions(_body)[id];
        var c = _world.Climate(_body, id, _preview);
        string status = c.Habitable ? "宜居" : site.Water < .4 ? "缺水" : c.Temperature < 5 ? "过冷" : "过热";
        Color tone = c.Habitable ? BioGreen : c.Temperature < 5 ? Ridge : new("ffc597");
        if (population > 0)
        {
            status = $"{population:N0} 人";
            tone = owners.Shade;
        }
        else if (relic) { status = "遗址"; tone = BioStone; }
        if (predicted && c.Habitable != _world.Climate(_body, id).Habitable)
        {
            status = c.Habitable ? "转宜居" : "将失宜";
            tone = c.Habitable ? BioGreen : new("ffb69b");
        }
        var plate = new Rect2(cell.Position.X + 9, cell.End.Y - 38, cell.Size.X - 18, 29);
        bool selected = _region == id;
        DrawRect(plate, selected ? new Color("072734f3") : new("051321da"));
        int size = Math.Clamp((int)(cell.Size.X / 10), 13, 16);
        Text(site.Name, plate.Position + new Vector2(8, 14), size, selected ? Cyan : Paper, HorizontalAlignment.Left);
        Text(status, plate.End - new Vector2(8, 15), size - 1, tone, HorizontalAlignment.Right,
            plate.Size.X - 22 - TextWidth(site.Name, size));
    }

    private void BioLegend(Rect2 map, LifeState life, Preview? draft, bool climateEdit, int viable, DistrictOwners inhabited, int ruins)
    {
        var left = new Vector2(map.Position.X, 25);
        var right = new Vector2(map.End.X, 25);
        string stage = life.Stage switch
        {
            LifeStage.Barren => "无生命",
            LifeStage.Microbes => "微生物",
            LifeStage.Complex => "复杂生态",
            LifeStage.Intelligent => "智慧种群",
            _ => inhabited.Count==0 ? "聚落遗址" : "聚落政区"
        };
        if (life.Dormant) stage += "  ·  休眠";
        if (life.Waiting) stage += "  ·  等待定居";
        string lead = "温标 5 至 30  ·  水分 ≥ 0.4";
        string tail = "选择区域查看生境";
        Color emphasis = Muted;
        if (draft != null)
        {
            string name = _world.Regions(_body)[draft.RegionId].Name;
            emphasis = draft.IsSeed ? BioGreen : Violet;
            Spark(left + Vector2.Right * 9, 8, emphasis);
            Text((draft.IsSeed ? "播种预览" : "启迪预览") + $"  /  {name}",
                left + Vector2.Right * 28, 16, emphasis, HorizontalAlignment.Left);
            lead = draft.IsSeed ? "无生命  →  微生物" :
                $"{_world.Civilizations[draft.CivId].Name}  ·  {_world.Development(draft.CivId).Project}"
                + $"   {draft.OldValue} → {draft.Value} 点";
            tail = "尚未确认";
        }
        else if (inhabited.Count>0)
        {
            float x = left.X;
            foreach(int civ in inhabited)
            {
                if(x+210>map.End.X){Text("…",new(x,25),15,Paper,HorizontalAlignment.Left);break;}
                Glyph(new(x + 9, 25), civ, Tint(civ), true);
                string name = $"{_world.Civilizations[civ].Name}  ·  {CityAges.Name(_world,civ)}";
                Text(name, new(x + 25, 25), 15, Tint(civ), HorizontalAlignment.Left);
                x += TextWidth(name, 15) + 48;
            }
            lead = "同色连片为政区  ·  虚线为地理分区";
            tail = ruins == 0 ? "选择聚落查看发展" : "选择遗址回看历史";
            var s = _world.Station(_body);
            if (s.Status != "None")
            {
                lead = s.Joint ? $"中继站   /   {s.OwnerName}出资 {s.OwnerPaid}   ·   {s.PartnerName}出资 {s.PartnerPaid}" :
                    $"中继站   /   {s.OwnerName}出资 {s.OwnerPaid}";
                tail = s.Status switch
                {
                    "Ready" => "待下次年结激活", "Paused" => "已暂停   ·   保留进度",
                    "Online" => "已在轨   ·   切换恒星系查看", "Offline" => "已离线   ·   等待维护",
                    _ => $"建造中    {s.Invested} / 100 材料"
                };
            }
        }
        else
        {
            Text($"{_world.Bodies[_body].Name}  /  {stage}", left, 16, life.Dormant ? Ridge : Paper, HorizontalAlignment.Left);
            if (ruins > 0) tail = "选择遗址回看历史";
            else if (life.RegionId >= 0)
                tail = $"生境  /  {_world.Regions(_body)[life.RegionId].Name}";
        }
        string counter = (climateEdit ? "调整后  ·  " : "") + $"宜居区域   {viable} / 12";
        Text(counter, right, 14, climateEdit ? Cyan : Paper, HorizontalAlignment.Right);
        float labelWidth = TextWidth(counter, 14);
        float start = MathF.Round(right.X - labelWidth - 96);
        for (int n = 0; n < 12; n++)
            DrawRect(new(start + n * 7, 21, 4, 9), n < viable ? BioGreen : new("304558"));
        Text(lead, new(left.X, Size.Y - 22), 14, draft == null ? Muted : emphasis, HorizontalAlignment.Left);
        Text(tail, new(right.X, Size.Y - 22), 14, emphasis, HorizontalAlignment.Right,
            right.X - left.X - 12 - TextWidth(lead, 14));
    }

    private void BioBeacon(Vector2 center, float unit, Color tone)
    {
        Glow(center, 70 * unit, new(tone, .93f));
        float radius = unit * 36;
        for (int k = 0; k < 16; k++)
        {
            float angle = k * Mathf.Tau / 16;
            DrawArc(center, radius, angle + .04f, angle + .25f, 8, tone, k % 4 == 0 ? 3 : 1.4f, true);
        }
    }

    // 群落的随机纹理由固定的区域号寻址，不消耗生命或文明模拟的随机流。
    private void BioColony(Vector2 center, float unit, int id, bool dormant)
    {
        var tone = dormant ? Muted : BioGreen;
        Glow(center, unit * 64, new(tone, .89f));
        DrawSetTransform(center, 0, Vector2.One * unit);
        for (int k = 14; k >= 0; k--)
        {
            int key = k * 317 + id * 773;
            Vector2 pos = Vector2.FromAngle(k * 2.4f + id) * MathF.Sqrt(k) * new Vector2(9, 6);
            float r = k == 0 ? 13 : 3 + Hash(key + 3) * 4.7f;
            var hull = new Vector2[18];
            for (int n = 0; n < hull.Length; n++)
            {
                float a = n * Mathf.Tau / hull.Length;
                hull[n] = pos + (Vector2.FromAngle(a) * new Vector2(1.2f, .83f)).Rotated(k * .8f + .3f)
                    * (r * (.97f + .08f * MathF.Sin(3 * a + key)));
            }
            DrawColoredPolygon(hull, dormant ? new("243444dc") : new Color("123f40de"));
            DrawPolyline(hull, new Color(tone, k < 5 ? 1 : .79f), 1.3f, true);
            DrawLine(hull[^1], hull[0], tone, 1.3f, true);
            DrawCircle(pos, r * .45f, new Color(tone, .61f), true, -1, true);
            DrawCircle(pos + Vector2.Up * r * .28f, r * .2f, Paper, true, -1, true);
            if (k < 4) DrawCircle(pos + new Vector2(.58f, .31f) * r, 1, tone);
        }
        DrawSetTransform(Vector2.Zero);
    }

    private void BioGrove(Vector2 center, float unit, int id, bool dormant, bool intelligent)
    {
        Color tip = dormant ? Muted : BioGreen, leaf = dormant ? new("59819e") : new("51c88a");
        Glow(center, 73 * unit, new(tip, .8f));
        DrawSetTransform(center, 0, Vector2.One * unit);
        for (int arm = 0; arm < 8; arm++)
        {
            float angle = Mathf.Tau * arm / 8 + .3f;
            Vector2 d = Vector2.FromAngle(angle), perpendicular = d.Orthogonal();
            float length = (40 - Math.Abs(d.Y) * 15) * (.88f + .21f * Hash(arm * 173 + id));
            Vector2 end = d * length;
            DrawLine(Vector2.Zero, end, new("0f3430"), 4, true);
            DrawLine(Vector2.Zero, end, tip, 1.3f, true);
            for (int n = 0; n < 5; n++)
            {
                var stem = d * (length * (.25f + n * .147f));
                var vein = (d + perpendicular * (n % 2 == 0 ? .9f : -.94f)) * (10 - n);
                Vector2 middle = stem + vein * .5f, width = vein.Orthogonal() * .21f;
                DrawColoredPolygon([stem, middle + width, stem + vein, middle - width], n % 2 == 0 ? tip : leaf);
                DrawLine(stem, stem + vein, new("226853"), .85f, true);
            }
        }
        DrawCircle(Vector2.Zero, 7, Ink, true, -1, true);
        if (intelligent) Spark(Vector2.Zero, 11, Amber);
        else DrawCircle(Vector2.Zero, 4, tip, true, -1, true);
        DrawSetTransform(Vector2.Zero);
    }

    // 农田、仓储屋顶和有烟囱的工坊使用不同轮廓，即使在共居区域也能区分。
    private void BioCity(Vector2 center, float unit, int civ)
    {
        var technology = _world.Development(civ);
        var tone = Tint(civ);
        Glow(center, unit * 55, new(tone, .74f));
        DrawSetTransform(center, 0, Vector2.One * unit);
        DrawColoredPolygon([new(-39, 8), new(-4, -10), new(37, 3), new(3, 25)], new("081828b8"));
        if (technology.Storage || technology.Irrigation)
        {
            DrawColoredPolygon([new(-37, 8), new(-20, 0), new(5, 12), new(-12, 21)], new("836c36"));
            for (int f = 0; f < 5; f++)
            {
                var start = new Vector2(-34 + f * 4.9f, 8 + f * 2.4f);
                DrawLine(start, start + new Vector2(14, -7), new("ffdf94"), 1.6f, true);
            }
            if (technology.Irrigation) DrawLine(new(-12, 21), new(7, 12), Cyan, 2, true);
        }
        if (technology.Workshop)
        {
            DrawRect(new(15, -26, 6, 24), Ink);
            DrawRect(new(15, -26, 6, 24), tone, false, 1.6f);
            DrawRect(new(13, -26, 10, 3), tone);
            DrawColoredPolygon([new(-9, -3), new(3, -14), new(3, -4), new(14, -14), new(14, -4),
                new(24, -4), new(24, 10), new(-9, 10)], Ink);
            DrawPolyline([new(-9, 10), new(-9, -3), new(3, -14), new(3, -4), new(14, -14),
                new(14, -4), new(24, -4), new(24, 10), new(-9, 10)], tone, 2.1f, true);
            for (int lamp = 0; lamp < 4; lamp++) DrawRect(new(-5 + lamp * 7, 1, 3, 5), tone);
        }
        else
        {
            Vector2 roof = technology.Storage ? new(3, -18) : new(3, -14);
            DrawColoredPolygon([new(-13, -3), roof, new(19, -3), new(16, -3),
                new(16, 10), new(-10, 10), new(-10, -3)], Ink);
            DrawPolyline([new(-13, -3), roof, new(19, -3), new(-13, -3)], tone, 2.3f, true);
            DrawPolyline([new(-10, -3), new(-10, 10), new(16, 10), new(16, -3)], tone, 2, true);
            DrawRect(new(0, 1, 6, 9), tone);
            if (technology.Storage)
                for (int n = 0; n < 2; n++) DrawRect(new(-6 + n * 16, 1, 2.5f, 4), Paper);
        }
        Glyph(new(-18, -10), civ, tone, true);
        DrawSetTransform(Vector2.Zero);
    }

    private void BioRuin(Vector2 center, float unit)
    {
        Glow(center, 40 * unit, new(BioStone, .45f));
        DrawSetTransform(center, 0, Vector2.One * unit);
        DrawColoredPolygon([new(-31, 14), new(4, 3), new(32, 14), new(3, 21)], new("10202abb"));
        for (int j = 0; j < 3; j++)
        {
            float x = -18 + j * 14, y = j == 0 ? -16 : j == 1 ? -3 : -11;
            DrawRect(new(x, y, 7, 12 - y), new("675a55"));
            DrawRect(new(x, y, 3, 12 - y), BioStone);
            DrawRect(new(x - 2, 10, 11, 4), BioStone);
        }
        DrawPolyline([new(-23, -16), new(-8, -16), new(-4, -13)], BioStone, 3.5f, true);
        DrawPolyline([new(8, -10), new(11, -13), new(20, -13)], BioStone, 3.5f, true);
        DrawSetTransform(Vector2.Zero);
    }
}
