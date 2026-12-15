using Cosmos.Core;
using Godot;
using System;
using System.Linq;

public partial class Main
{
    private void Gauge(float x, float y, float width, double amount, Color color, int marks = 0)
    {
        DrawRect(new(x, y, width, 6), Line);
        DrawRect(new(x, y, width * (float)Math.Clamp(amount, 0, 1), 6), color);
        for (int i = 1; i < marks; i++) DrawRect(new(x + width * i / marks, y, 2, 6), Panel);
    }

    private void EraFooter()
    {
        var change = _world.EvolutionLog.LastOrDefault();
        var work = _world.DevelopmentHistory.LastOrDefault(d => d.CivId == _focus && d.PlanetId == _world.HomePlanet(_focus));
        var command = _world.Events[^1];
        string text = command.Text;
        string title = command.CommandId != null ? "玩家干涉" : "自然天象";
        if (change != null && change.Seconds >= command.Seconds)
        {
            title = "演化记录";
            text = change.Text;
        }
        if (work != null && work.Seconds >= (change?.Seconds ?? 0) && work.Seconds > command.Seconds)
        {
            title = $"第 {work.Year} 年末";
            text = work.Text;
        }
        var orbit = _world.OrbitHistory.LastOrDefault(e => e.PlanetId == Planet);
        if (orbit != null && (_stationSelected || orbit.Seconds >= Math.Max(work?.Seconds ?? 0, change?.Seconds ?? 0)) &&
            orbit.Seconds > command.Seconds)
        {
            title = $"第 {orbit.Year} 年末    /    {SpaceKind(orbit.Kind)}";
            text = orbit.Text;
        }
        long last = Math.Max(Math.Max(work?.Seconds ?? 0, orbit?.Seconds ?? 0), change?.Seconds ?? 0);
        if (_world.RadioHistory.LastOrDefault() is {} radio && radio.Seconds >= last &&
            (radio.Seconds > command.Seconds || radio.Seconds == command.Seconds && command.CommandId == null))
        {
            title = $"星际来信    /    {RadioKind(radio.Kind)}    ·    {radio.Seconds:N0} 秒";
            text = radio.Text;
            last = radio.Seconds;
        }
        if (_world.SkyHistory.LastOrDefault() is {} sky && sky.Seconds >= last && sky.Seconds > command.Seconds)
        {
            title = $"地表约定    /    {RadioKind(sky.Kind)}    ·    {sky.CivName}";
            text = sky.Text;
        }
        Split(476, End + 15, End + 63);
        Words(_notice.Length != 0 ? _notice : title, 494, End + 23, 14, Aqua);
        Words(Clip(text, Size.X - 916, 14), 494, End + 51, 14, White);
    }

    private string NextResearch(DevelopmentState d)
    {
        if (!d.OrbitalEngineering || d.Stage == "遗址") return d.Next;
        var station = _world.Station(_world.HomePlanet(d.CivId));
        return station.Status == "None" ? d.Next : $"中继站{RelayStatus(station.Status)}。{station.Reason}。";
    }

    private void DrawLife()
    {
        var life = _world.Life(Planet);
        float x = Inspector + 22, far = Size.X - 22;
        var r = _world.Regions(Planet)[Area];
        var env = _world.Climate(Planet, Area);
        var site = Residents.FirstOrDefault();
        var ruin = _world.Ruins.LastOrDefault(a => a.PlanetId == Planet && a.RegionId == Area);
        Words($"{_world.Bodies[Planet].Name}  /  {r.Name}", x, Top + 33, 20, White);
        Words(env.Habitable ? "宜居" : "失宜", far, Top + 34, 15, env.Habitable ? Aqua : Rose, true);
        Pair("区域温标  /  水分", $"{env.Temperature:0.00}   /   {r.Water:0.00}", 76);
        Rule(x, Top + 104, far);
        if (site != null)
        {
            var civ = _world.Civilizations[site.CivId];
            var d = _world.Development(site.CivId);
            var row = Estimate().Rows.First(a => a.CivId == site.CivId && a.RegionId == Area);
            Words(civ.Name + "文明", x, Top + 137, 21, Gold);
            Words(CityAges.Name(_world,d.CivId), far, Top + 137, 14, Aqua, true);
            Pair("本地居民  /  余粮", $"{site.Population:N0} 人   /   {site.Stock:N0} 粮", 181);
            Pair("年末估产  /  需求", $"{row.Harvest}   /   {row.Demand} 粮", 216);
            Pair("本年预演", row.Shortage > 0 ? $"缺 {row.Shortage} 粮" : $"余 {row.Remaining} 粮", 251, row.Shortage > 0 ? Rose : Aqua);
            Rule(x, Top + 282, far);
            Pair("文明材料  /  年劳力", $"{d.Materials:N0}   /   {d.Labor} 点", 314);
            Pair(d.Required == 0 ? "工业生产" : $"研究  ·  {d.Project}", d.Required == 0 ? "已建工坊" : $"{d.Progress} / {d.Required} 点", 351, Gold);
            Gauge(x, Top + 375, 274, d.Required == 0 ? 1 : (double)d.Progress / d.Required, Gold, 4);
            Wrap(d.Missing.Length > 0 && d.Required > 0 ? d.Missing : NextResearch(d), x, Top + 417, 274, 15, White, 3);
            Words("各地分别供粮，材料由文明共用。", x, Top + 475, 13, Faint);
            return;
        }
        if (ruin != null)
        {
            Words(ruin.Name + "遗址", x, Top + 151, 25, Gold);
            Pair("弃置时间", $"第 {ruin.Year} 年末", 207);
            var record = _world.DevelopmentHistory.First(d => d.Id == ruin.EventId);
            Wrap(record.Text, x, Top + 272, 274, 16, White, 5);
            Wrap("从遗址可以沿着年末记录，找回当时的收成、缺粮与决定。", x, Top + 418, 274, 14, Faint, 3);
            return;
        }
        Words("全星球演化阶段", x, Top + 136, 14, Faint);
        Words(Stages[(int)life.Stage] + (life.Dormant ? "休眠" : ""), x, Top + 177, 26, life.Dormant ? Gold : Aqua);
        int suitable = _world.Regions(Planet).Count(a => _world.Climate(Planet, a.Id).Habitable);
        Pair("宜居区域", $"{suitable} / 12 区", 222);
        if (life.Stage == LifeStage.Settled)
        {
            Pair("现存聚落", $"{_world.Settlements.Count(a => a.PlanetId == Planet)} 处", 261, Gold);
            Wrap("这片区域目前无人居住。点击边界内的聚落查看人口与项目，或选择遗址追溯历史。", x, Top + 325, 274, 15, White, 5);
            return;
        }
        long duration = life.Habitable ? life.StableSeconds : life.HostileSeconds;
        long required = (life.Habitable && life.Stage == LifeStage.Microbes ? 3L : 1L) * World.MillionYears;
        Pair(life.Habitable ? "连续宜居" : "持续失宜", SpanText(duration), 265, life.Habitable ? Aqua : Rose);
        Gauge(x, Top + 295, 274, (double)duration / required, life.Habitable ? Aqua : Rose, 10);
        string requirement = life.Waiting ? "等待可用区域与文明名额。" : life.Stage switch
        {
            LifeStage.Barren => life.Habitable ? "每满 100 万宜居年，有 30% 的机会自然起源。" : "至少一处温标 5–30、水分 ≥ 0.4 的区域，才可开始累计。",
            LifeStage.Microbes => life.Habitable ? "持续宜居 300 万年，微生物将发展为复杂生态。" : "微生物正在休眠。失宜满 100 万年将失去生命。",
            LifeStage.Complex => life.Habitable ? "每满 100 万宜居年，有 20% 的机会诞生智慧种群。" : "失宜满 100 万年会退回微生物。",
            _ => "智慧种群将在宜居区域建立第一处聚落。"
        };
        Wrap(requirement, x, Top + 337, 274, 15, White, 3);
        Rule(x, Top + 414, far);
        string hint = life.Stage != LifeStage.Barren ? "行星已有生命，不能再次播种。" :
            !env.Habitable ? "本区失宜，可尝试调轨或调光。" :
            ActiveCivs >= 2 ? "可播种。名额已满，智慧种群须等待。" : "可在此播种，跳过自然起源判定。";
        Wrap(hint, x, Top + 447, 274, 14, Gold, 3);
    }

    private void DrawBioTool(Preview p)
    {
        float x = Inspector + 22, far = Size.X - 22;
        Words(p.IsSeed ? "播种预览" : "启迪预览", x, Top + 40, 24, Aqua);
        string place = _world.Regions(p.TargetId)[p.RegionId].Name;
        Pair("作用位置", $"{_world.Bodies[p.TargetId].Name}  /  {place}", 98);
        Rule(x, Top + 129, far);
        if (p.IsSeed)
        {
            var c = _world.Climate(p.TargetId, p.RegionId);
            Pair("区域温标  /  水分", $"{c.Temperature:0.00}  /  {_world.Regions(p.TargetId)[p.RegionId].Water:0.00}", 166);
            Pair("生命阶段", "无生命  →  微生物", 215, Aqua);
            Pair("活跃文明", $"{ActiveCivs} / 2", 260);
            Wrap("从本区建立微生物群落，跳过自然起源抽取。整颗行星需要继续宜居 300 万年才会出现复杂生态。", x, Top + 308, 274, 15, White, 5);
            Wrap(ActiveCivs >= 2 ? "两个名额已满。生态可以繁荣，但智慧种群须等待空缺。" :
                "若所有区域失宜，微生物会休眠，超过宽限期将消失。", x, Top + 424, 274, 14, Gold, 3);
        }
        else
        {
            var d = _world.Development(p.CivId);
            Pair(_world.Civilizations[p.CivId].Name + "文明", d.Project, 169, Aqua);
            Pair("研究进度", $"{p.OldValue} → {p.Value} / {d.Required}", 217, Gold);
            Gauge(x, Top + 251, 274, p.Value / d.Required, Gold, 4);
            DrawRect(new(x, Top + 251, (float)(274 * p.OldValue / d.Required), 6), Aqua);
            Pair("现有材料  /  所需", $"{d.Materials}   /   {d.MaterialCost}", 300);
            Pair("可用劳力", $"每年 {d.Labor} 点", 341);
            Wrap($"增加总需求的 25%，本次 +{p.Amount} 点，最多补满。年末仍要核对粮食、材料和劳力，缺粮会暂停。", x, Top + 405, 274, 15, White, 4);
        }
    }

    private void EraKeys(float x, float y)
    {
        if (_board == Board.Origins)
        {
            KeyAt("selectTide", "远汐来信", x + 30, y + 123, 125, 45, _tideDraft ? 1 : 3);
            KeyAt("selectJoint", "双城合作", x + 164, y + 123, 125, 45, _jointDraft ? 1 : 3);
            KeyAt("selectOrigin", "原初星海", x + 298, y + 123, 125, 45, _originDraft ? 1 : 3);
            KeyAt("selectWinter", "白湾寒潮", x + 432, y + 123, 125, 45, !_tideDraft && !_jointDraft && !_originDraft ? 1 : 3);
            if (_tideDraft)
            {
                KeyAt("openCouncil", "求知", x + 175, y + 406, 122, 40, _cautiousDraft ? 3 : 1);
                KeyAt("guardCouncil", "谨慎", x + 307, y + 406, 122, 40, _cautiousDraft ? 1 : 3);
            }
            KeyAt("seedPrev", "−", x + 175, y + 482, 42, 40, 3);
            KeyAt("seedNext", "+", x + 384, y + 482, 42, 40, 3);
            KeyAt("seedDefault", "默认种子", x + 442, y + 482, 105, 40, 3);
            KeyAt("startOrigin", _tideDraft ? "进入远汐来信    →" : _jointDraft ? "进入双城合作    →" : _originDraft ? "进入原初星海    →" : "进入白湾寒潮    →", x + 860, y + 608, 250, 54, 2);
            return;
        }
        if (_board == Board.JumpLife)
        {
            KeyAt("window", "下一演化窗口", x, y + 465, 350, 54, 3);
            KeyAt("toStage", "下一生命阶段", x + 394, y + 465, 350, 54, 1);
            KeyAt("toCity", _world.SocietyStart < 0 ? "首个聚落    →" : "再次定居    →", x + 788, y + 465, 350, 54, 2);
            return;
        }
        var d = _world.Development(_researchCiv);
        bool alive = _world.Civilizations[_researchCiv].Alive;
        for (int i = 0; i < 2; i++)
            KeyAt($"research{i}", _world.Civilizations[i].Name, x + 385 + i * 165, y + 35, 155, 40,
                _researchCiv == i ? 1 : 3, _world.Development(i).Stage != "未定居");
        KeyAt("researchHistory", "项目历史", x + 20, y + 605, 144, 48, 3, _world.DevelopmentHistory.Any(e => e.CivId == _researchCiv && e.PlanetId == _world.HomePlanet(_researchCiv)));
        KeyAt("researchRelay", "互助与航天", x + 178, y + 605, 165, 48, 1, alive);
        KeyAt("resourceHistory", "材料来源", x + 356, y + 605, 140, 48, 3,
            _world.DevelopmentHistory.Any(e => e.CivId == _researchCiv && e.PlanetId == _world.HomePlanet(_researchCiv) && e.Kind == "Material"));
        KeyAt("researchYear", "结算一年", x + 533, y + 605, 148, 48, 3, alive);
        KeyAt("untilTech", "至下次突破", x + 692, y + 605, 184, 48, 1, alive && d.Required > 0);
        KeyAt("researchInspire", _world.HasPaths?"知识线索    →":"启迪预览    →", x + 887, y + 605, 229, 48, 2, _world.HasPaths?alive:d.CanInspire);
    }

    private void DrawEra(float x, float y)
    {
        DrawRect(new(x, y + 34, 4, 41), Aqua);
        Words(_board switch { Board.Origins => "选择开局", Board.Industry => "科技与材料", _ => "地质时间快进" }, x + 21, y + 54, 26, White);
        Rule(x, y + 94, x + 1140);
        if (_board == Board.Origins)
        {
            DrawTextureRect(_atlas.Starfield(), new(x, y + 100, 1140, 470), false);
            var sun = new Vector2(x + 862, y + 329);
            for (int i = 0; i < 26; i++) DrawCircle(sun, 152 + i * 3, new Color(Blue, .013f));
            var orbit = Enumerable.Range(0, 121).Select(i =>
                sun + (Vector2.FromAngle(Mathf.Tau * i / 120) * new Vector2(282, 90)).Rotated(-.48f)).ToArray();
            DrawPolyline(orbit, new Color(Blue, .4f), 1.2f, true);
            DrawTextureRect(_atlas.PlanetPortrait(), new(sun - Vector2.One * 182, Vector2.One * 364), false);
            DrawPolyline(orbit.Take(61).ToArray(), new Color(Aqua, .65f), 1.4f, true);
            DrawCircle(orbit[43], 6, Gold, true, -1, true);
            if (_jointDraft)
            {
                RelayArt.Draw(this, sun + new Vector2(-167, 54), 1.16f, true, true);
            }
            if (_tideDraft) DrawTideOpening(x, y, sun);
            else
            {
                Words(_jointDraft ? "从两座城到一座中继站" : _originDraft ? "在第一座城之前" : "当海面第一次结冰", x + 31, y + 244, 36, White);
                Words(_jointDraft ? "工业时代    /    相邻文明    /    共同建设" : _originDraft ? "地质年代    /    无生命    /    2 个空名额" : "社会年代    /    农业    /    2 个活跃文明", x + 32, y + 294, 16, Aqua);
                Wrap(_jointDraft ? "寒潮中，白湾的粮食告急，石脊有余粮。看看他们如何互助，再从同一片海岸把中继站送入轨道。" : _originDraft ? "从三颗荒芜的行星开始。等待自然起源，或在宜居区播种。第一处聚落出现时，时间会自动暂停。" :
                    "岁灯正在变暗。白湾和石脊将如何应对同一场寒潮？从第一年开始，观察他们的收成与迁徙。", x + 32, y + 360, 490, 19, White, 4);
            }
            Words("世界种子", x + 32, y + 502, 16, Faint);
            Words(_seedDraft.ToString(), x + 245, y + 502, 19, Gold);
            Words("确认后会替换当前世界。要保留未保存的进度，请先返回存档。", x + 32, y + 636, 16, Gold);
            return;
        }
        if (_board == Board.Industry) { DrawResearch(x, y); return; }
        Words("当前时刻    /    " + EpochLabel + "    ·    种子  " + _world.Seed, x, y + 140, 17, Faint);
        string[] titles = ["最近一次判定", "生命形态改变", _world.SocietyStart < 0 ? "首次定居" : "再次定居"];
        string[] hints = ["逐次查看自然起源、休眠和智慧抽取，或岁灯的下一次地质光度变化。",
            "忽略未能改变生命阶段的抽取，在出现起源、升级或退化时暂停。",
            "按顺序经过所有有效窗口，有新聚落出现时自动停表并定位。"];
        for (int i = 0; i < 3; i++)
        {
            float p = x + i * 394;
            DrawRect(new(p, y + 218, 350, 229), Panel);
            Words($"0{i + 1}", p + 24, y + 257, 15, Gold);
            Words(titles[i], p + 24, y + 307, 24, White);
            Wrap(hints[i], p + 24, y + 360, 300, 16, Faint, 4);
        }
        Words("按目标推进最多 3,000 万年。到达上限时保留演化结果，想回到此刻可提前存档。", x, y + 601, 16, Gold);
    }

    private void DrawResearch(float x, float y)
    {
        var d = _world.Development(_researchCiv);
        var civ = _world.Civilizations[_researchCiv];
        Words($"已结算 {_world.Reports.Count} 年", x + 974, y + 55, 15, Faint, true);
        int index = CityAges.At(_world,_researchCiv);
        for (int i=0;i<8;i++)
        {
            float p=x+i*143;
            var accent=i==index ? Aqua : i<index ? Gold : Faint;
            DrawRect(new(p,y+107,137,123), Panel);
            DrawRect(new(p,y+107,137,3),i<=index ? accent : Line);
            Words(i==index ? "当前时代" : i<index ? $"0{i+1}  已达成" : $"0{i+1}",p+12,y+135,14,accent);
            Words(CityAges.Title(_world,i),p+12,y+169,18,accent);
            Words(CityAges.Goal(_world,i),p+12,y+204,14,White);
        }
        float a = x + 24, edge = x + 531;
        DrawRect(new(x, y + 247, 555, 331), Panel);
        DrawRect(new(x + 573, y + 247, 567, 331), Panel);
        Words(civ.Alive && d.OrbitalEngineering ? "轨道工程已完成" : civ.Alive ? "主研究   /   " + d.Project : d.Stage, a, y + 283, 21, Gold);
        Words(d.Required > 0 ? $"{d.Progress} / {d.Required} 点" : CityAges.Name(_world,_researchCiv), edge, y + 284, 16, White, true);
        Gauge(a, y + 316, 507, d.Workshop && d.Required == 0 ? 1 : d.Progress / (double)Math.Max(1, d.Required), Gold, 4);
        Words($"居民 {civ.Population:N0} 人    ·    年劳力 {d.Labor} 点    ·    连续盈余 {d.SurplusYears} 年", a, y + 363, 16, White);
        Words($"材料库存 {d.Materials:N0}    /    完工需 {d.MaterialCost}", a, y + 405, 16, White);
        Wrap(d.Required == 0 ? NextResearch(d) : d.Missing.Length > 0 ? d.Missing : "年末可继续研究。" + d.Next, a, y + 453, 499, 15,
            d.Missing.Length > 0 && d.Required > 0 ? Gold : Aqua, 3);
        string places = string.Join("、", _world.Territory(_researchCiv).Select(r => _world.Regions(_world.HomePlanet(_researchCiv))[r].Name));
        Words(Clip("政区   /   " + (places.Length > 0 ? places : "无人定居"), 500, 14), a, y + 544, 14, Faint);
        float b = x + 597;
        Words("最新收支与决定", b, y + 284, 18, White);
        Words("从新到旧", x + 1114, y + 284, 13, Faint, true);
        var rows = _world.DevelopmentHistory.Where(e => e.CivId == _researchCiv && e.PlanetId == _world.HomePlanet(_researchCiv)).TakeLast(5).Reverse().ToArray();
        if (rows.Length == 0) Wrap(d.Workshop ? "两地已有工坊。结算第一年后，可核对每座城的研究与材料流水。" : "尚未结算。每处收成超过需求的聚落年产 5 材料。工坊建成后，下年增至 20。", b, y + 364, 493, 17, Faint, 4);
        for (int i = 0; i < rows.Length; i++)
        {
            var row = rows[i];
            float line = y + 334 + i * 49;
            Rule(b, line - 22, x + 1114);
            Words($"第 {row.Year} 年", b, line, 14, Faint);
            Words(Clip(row.Text, 420, 14), b + 91, line, 14, row.Kind == "Complete" ? Gold : White);
        }
        Words("每 50 人提供 1 点劳力，每年最多投入 10 点。缺粮时暂停。材料只在完工时扣除。", x + 20, y + 684, 14, Faint);
    }
}
