using Cosmos.Core;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Read-only projection of committed inputs, eyewitness accounts and settled reports.</summary>
internal sealed class Chronicle
{
    internal sealed class Entry(string key, long at, string kind, string words, int body, int area, int civ)
    {
        public string Key => key;
        public long At => at;
        public int SocietyYear { get; set; }
        public bool Ancient => SocietyYear == 0;
        public int Year => Ancient ? (int)(At / World.YearSeconds + 1) : SocietyYear;
        public int Day { get; set; }
        public DiplomacyEvent? Exchange { get; init; }
        public OrbitEvent? Orbit { get; init; }
        public ObservationRecord? Record { get; init; }
        public RadioEvent? Radio { get; init; }
        public SkyEvent? Sky { get; init; }
        public string CivName => Radio?.CivName ?? Sky?.CivName ?? Exchange?.FromName ?? Orbit?.CivName ?? Record?.CivName ?? Input?.CivName ?? Annual?.CivName ?? Oral?.CivName ?? Life?.CivName ?? Study?.CivName ?? "";
        public EvolutionEvent? Life { get; init; }
        public DevelopmentEvent? Study { get; init; }
        public string Kind => kind;
        public string Text => words;
        public int Body => body;
        public int Area => area;
        public int Civ => civ;
        public WorldEvent? Input { get; init; }
        public HistoryEvent? Annual { get; init; }
        public SignalMemory? Oral { get; init; }
        public List<Link> Before { get; } = [];
        public List<Link> After { get; } = [];
        public bool Major => Radio != null || Sky != null || (Orbit != null && Kind is not ("Maintenance" or "Contribute")) || Kind is "Contact" or "Breach" or "Food" or "Observatory" or "Verify" or "Cold" or "Thaw" or "Migrate" or "Extinct" or "Natural" or "Origin" or "Complex" or "Intelligent" or "Settle" or "Wait" or "Regress" or "Dormant" or "Complete" or "Ruin" or "Seed" or "Inspire";
        public string Date => Radio is {} signal ? $"第 {signal.Year} 年  ·  {signal.Seconds:N0} 秒" :
            Sky != null ? $"第 {Sky.Year} 年末" : Ancient ? $"地质 {At / (double)World.MillionYears * 100:0.##} 万年" :
            $"第 {Year} 年  " + (Annual != null || Study != null || Orbit != null || Record?.IsAnnual == true || Exchange is { Seconds: > 0 } ? "年末" : $"{Day} 日");
        public void Connect(Entry from, string role, string result)
        {
            Before.Add(new(role, from));
            from.After.Add(new(result, this));
        }
    }

    internal sealed record Link(string Role, Entry Target);
    public readonly List<Entry> Entries = [];
    public readonly Dictionary<string, Entry> Keys = [];
    public readonly Dictionary<int, List<Entry>> Years = [];
    public static string MemoryKey(long id, int civ) => $"M{id:00}.{civ + 1}";

    public Chronicle(World world)
    {
        var inputs = new Dictionary<long, Entry>();
        var oral = new Dictionary<(int, int, int, int, int), Entry>();
        void Add(Entry e)
        {
            e.SocietyYear = world.SocietyYearAt(e.At);
            if (!e.Ancient)
            {
                var start = world.SocialPeriods.Last(p => p.StartSeconds <= e.At).StartSeconds;
                e.Day = (int)((e.At - start) / World.DaySeconds % 365 + 1);
            }
            Keys.Add(e.Key, e);
            Entries.Add(e);
        }

        foreach (var action in world.Events)
        {
            var source = new Entry($"W{action.Id:00}", action.Seconds, action.Kind,
                action.Text, action.TargetId, action.RegionId, action.CivId) { Input = action };
            Add(source);
            inputs.Add(action.Id, source);
            foreach (var m in action.Observations)
            {
                var account = new Entry(MemoryKey(action.Id, m.CivId), m.Seconds,
                    m.Anomaly ? "Anomaly" : "Witness", m.Text, m.PlanetId, m.RegionId, m.CivId) { Oral = m };
                Add(account);
                account.Connect(source, "直接触发", "留下口述");
                if (m.PreviousYear != 0)
                    account.Connect(oral[(m.CivId, m.PlanetId, m.RegionId, m.Pattern, m.PreviousYear)], "往年口述", "再次目击");
                oral.Add((m.CivId, m.PlanetId, m.RegionId, m.Pattern, m.Year), account);
            }
        }

        var commands = inputs.Values.Where(e => e.Input!.CommandId.HasValue).ToDictionary(e => e.Input!.CommandId!.Value);
        var recent = new Dictionary<int, Entry>();
        foreach (var life in world.EvolutionLog)
        {
            if (life.Kind == "Seed" && life.CommandId is long source)
            {
                recent[life.PlanetId] = commands[source];
                continue;
            }
            var e = new Entry($"L{life.Id:00}", life.Seconds, life.Kind, life.Text, life.PlanetId, life.RegionId, life.CivId) { Life = life };
            if (life.CommandId is long command) e.Connect(commands[command], "环境改变", "生命响应");
            if (recent.TryGetValue(life.PlanetId, out var last)) e.Connect(last, "上一阶段", "之后的演化");
            recent[life.PlanetId] = e;
            Add(e);
        }

        foreach (var report in world.Reports)
        {
            // Annual input copies are references, not fresh interventions or additional witnesses.
            var aliases = new Dictionary<long, Entry>();
            foreach (var e in report.Events)
            {
                if (e.SourceEventId is long source) aliases[e.Id] = inputs[source];
                else if (e.Kind is "Witness" or "Anomaly")
                    aliases[e.Id] = oral[(e.CivId, e.PlanetId, e.RegionId, e.Pattern, e.Year)];
                else
                {
                    var record = new Entry($"E{e.Id:00}", report.EndSeconds - 1,
                        e.Kind, e.Text, e.PlanetId, e.RegionId, e.CivId) { Annual = e };
                    aliases.Add(e.Id, record);
                    Add(record);
                    foreach (long id in e.Causes)
                    {
                        var cause = aliases[id];
                        string role = cause.Kind == "Aid" ? e.Kind == "Shortage" ? "缓解缺口" : "补给入账" :
                            cause.Kind == "Harvest" ? "收支输入" : "直接触发";
                        record.Connect(cause, role, cause.Kind == "Aid" ? "计入收支" : "后续事件");
                    }
                    foreach (long id in e.Influences) record.Connect(aliases[id], "共同影响", "参与影响");
                }
            }
        }
        foreach (var d in world.DiplomacyHistory)
        {
            var e = new Entry($"P{d.Id:00}", Math.Max(0, d.Seconds - 1), d.Kind, d.Text,
                d.PlanetId, d.FromRegionId, d.FromCivId) { Exchange = d };
            if (d.SourceEventId is long id && Keys.TryGetValue($"E{id:00}", out var decision))
                e.Connect(decision, "双方记账", "关系变化");
            if (d.PledgeEventId is long pledge && Keys.TryGetValue($"P{pledge:00}", out var agreement))
                e.Connect(agreement, "此前约定", "履约情况");
            Add(e);
        }
        var materials = new Dictionary<(int,int), Entry>();
        var milestones = new Dictionary<(int, int, int), Entry>();
        var insights = world.Events.Where(w => w.Kind == "Inspire").ToLookup(w => (w.CivId, w.ProjectId, w.TargetId));
        foreach (var d in world.DevelopmentHistory)
        {
            var e = new Entry($"D{d.Id:00}", Math.Max(0, d.Seconds - 1), d.Kind, d.Text, d.PlanetId, d.RegionId, d.CivId) { Study = d };
            if (d.SourceEventId is long source && Keys.TryGetValue($"E{source:00}", out var decision))
                e.Connect(decision, "当年行动", "发展记录");
            if (d.DiplomacyEventId is long exchange && Keys.TryGetValue($"P{exchange:00}", out var sourceExchange))
                e.Connect(sourceExchange, "知识交流", "投入研究");
            var store = (d.CivId, d.PlanetId);
            if ((d.Spent > 0 || d.Produced > 0) && materials.TryGetValue(store, out var priorStock))
                e.Connect(priorStock, "上笔材料", "材料结转");
            if (d.Spent > 0 || d.Produced > 0) materials[store] = e;
            if (d.Kind is "Research" or "Complete")
            {
                var key = (d.CivId, d.ProjectId, d.PlanetId);
                if (milestones.TryGetValue(key, out var prior)) e.Connect(prior, "上次进度", "继续研究");
                foreach (var input in insights[key].Where(w => w.Seconds < d.Seconds && w.Seconds > (prior?.At ?? -1)))
                    e.Connect(inputs[input.Id], "启迪", "投入项目");
                milestones[key] = e;
            }
            Add(e);
        }
        foreach (var a in world.ObservationLog)
        {
            var e = new Entry($"A{a.Id:00}", Math.Max(0, a.Seconds - (a.IsAnnual ? 1 : 0)), a.Kind, a.Text,
                a.PlanetId, a.RegionId, a.CivId) { Record = a };
            if (a.DevelopmentId is long d) e.Connect(Keys[$"D{d:00}"], "天文研究", "建立观测台");
            if (a.Kind == "Archive" && oral.TryGetValue((a.CivId, a.PlanetId, a.RegionId, a.Pattern, a.ObservedYear), out var witness))
                e.Connect(witness, "原始目击", "长期存档");
            if (a.SourceObservationId is long source) e.Connect(Keys[$"A{source:00}"], "观测依据", "后续验证");
            if (a.PreviousObservationId is long previous) e.Connect(Keys[$"A{previous:00}"], "对照证据", "后续验证");
            Add(e);
        }
        var lastProject = new Dictionary<int, Entry>();
        foreach (var o in world.OrbitHistory)
        {
            var e = new Entry($"R{o.Id:00}", Math.Max(0, o.Seconds - 1), o.Kind, o.Text, o.PlanetId, o.RegionId, o.CivId) { Orbit = o };
            if (o.DevelopmentId is long id) e.Connect(Keys[$"D{id:00}"], o.Kind == "Proposal" ? "轨道研究" : "材料账本", "轨道工程");
            if (lastProject.TryGetValue(o.PlanetId, out var step)) e.Connect(step, "工程上一步", "工程下一步");
            lastProject[o.PlanetId] = e;
            Add(e);
        }
        foreach (var r in world.RadioHistory)
        {
            bool annual = r.IsAnnual;
            var e = new Entry($"B{r.Id:00}", r.Seconds - (annual ? 1 : 0), r.Kind, r.Text,
                r.PlanetId, r.RegionId, r.CivId) { Radio = r };
            if (r.PreviousId is long id && Keys.TryGetValue($"B{id:00}", out var prior))
                e.Connect(prior, r.Kind switch
                {
                    "Return" => "议会决定", "Receive" => "回信发出", "Deliver" or "Unreceived" => "信号来源", _ => "收到来信"
                }, "通信进展");
            if (r.Kind == "Send" && lastProject.ContainsKey(r.PlanetId) &&
                world.OrbitHistory.LastOrDefault(o => o.PlanetId == r.PlanetId && o.Seconds <= r.Seconds && o.Kind == "Launch") is {} launch)
                e.Connect(Keys[$"R{launch.Id:00}"], "发信设施", "发出信号");
            Add(e);
        }
        foreach (var q in world.SkyHistory)
        {
            var e = new Entry($"Q{q.Id:00}", q.Seconds - 1, q.Kind, q.Text,
                q.PlanetId, q.RegionId, q.CivId) { Sky = q };
            if (q.Kind == "Request")
            {
                e.Connect(Keys[$"A{q.SecondObservationId:00}"], "再次目击", "公开试验");
                e.Connect(Keys[$"A{q.FirstObservationId:00}"], "首次目击", "公开试验");
            }
            else
            {
                e.Connect(Keys[$"Q{q.RequestId:00}"], "此前约定", "窗口结果");
                if (q.AnswerObservationId is long id) e.Connect(Keys[$"A{id:00}"], "实际目击", "检验约定");
            }
            Add(e);
        }
        // Same-second command order follows the simulation. Annual entries close the final day.
        var ordered = Entries.OrderBy(e => e.At).ThenBy(e => e.Sky != null || e.Radio?.IsAnnual == true ? 6 :
            e.Radio != null ? -1 : e.Orbit != null ? 5 : e.Record != null ? 4 : e.Study != null ? 3 : e.Exchange != null ? 2 : e.Annual == null ? 0 : 1).ToArray();
        Entries.Clear();
        foreach (var e in ordered)
        {
            if (!Years.TryGetValue(e.Year, out var list)) Years[e.Year] = list = [];
            list.Add(e);
            Entries.Add(e);
        }
    }
}
