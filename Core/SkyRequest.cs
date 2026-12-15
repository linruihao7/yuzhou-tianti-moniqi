using System.Security.Cryptography;

namespace Cosmos.Core;

/// <summary>观测台的公开试验。来源和答复均指向本地观测档案，不存玩家指令号。</summary>
public sealed record SkyEvent(long Id, long Seconds, int Year, int CivId, int PlanetId, int RegionId,
    string CivName, string Kind, string Text, int Pattern, int ExpectedPattern, int DueYear,
    long FirstObservationId, long SecondObservationId, long RequestId, int ReceivedPattern = -1,
    long? AnswerObservationId = null);

public sealed partial class World
{
    private readonly List<SkyEvent> _skyHistory = [];
    private readonly Dictionary<(int Civ, int Planet, int Region, int Pattern), ObservationRecord> _skyEvidence = [];
    private SkyEvent?[] _skyTrial = new SkyEvent?[2];
    private byte[] _skyHash = new byte[32];
    public IReadOnlyList<SkyEvent> SkyHistory { get; private set; } = [];

    private void InitializeSky() => SkyHistory = _skyHistory.AsReadOnly();

    /// <summary>只有请求发出的下一年可以回应。后续复测是观测台自己的实验。</summary>
    public SkyEvent? PendingSky(int civId)
    {
        int planet = HomePlanet(civId);
        return _skyTrial[civId] is { Kind: "Request" } e && e.PlanetId == planet &&
            Civilizations[civId].Alive && e.DueYear == Year ? e : null;
    }

    // Verify 已核对两条真实的跨年目击。旧档案允许等到建站再发问。
    // 同一地点同一节奏只发问一次，窗口内收到的答复不自动开启下一次试验。
    private void RememberSkyEvidence(ObservationRecord task)
    {
        if (_skyTrial[task.CivId] != null || _skyHistory.Any(e => e.CivId == task.CivId &&
            e.PlanetId == task.PlanetId && e.RegionId == task.RegionId && e.Pattern == task.Pattern)) return;
        _skyEvidence[(task.CivId, task.PlanetId, task.RegionId, task.Pattern)] = task;
    }

    private void CommitSky(YearReport report)
    {
        foreach (var civ in report.Civilizations)
        {
            int id = civ.Id, planet = HomePlanet(id);
            if (!civ.Alive)
            {
                _skyTrial[id] = null;
                continue;
            }
            if (_skyTrial[id] is { } trial)
            {
                if (trial.PlanetId != planet) _skyTrial[id] = null;
                else CloseSkyTrial(report, trial);
                continue;
            }
            if (_skyEvidence.Count == 0 || !Development(id).Observatory || !CanTransmit(id)) continue;
            // 每个文明每年最多发出一条请求。旧名额、异星和已无人居住的地区不能代为作答。
            var task = _skyEvidence.Values.Where(o => o.CivId == id && o.PlanetId == planet &&
                Settlements.Any(s => s.CivId == id && s.PlanetId == planet && s.RegionId == o.RegionId))
                .MinBy(o => o.Id);
            if (task == null) continue;
            int region = task.RegionId, pattern = task.Pattern, expected = (pattern + 1) % SignalPatterns.Count;
            _skyEvidence.Remove((id, planet, region, pattern));
            string place = Regions(planet)[region].Name;
            string question = pattern == 0 ? "请把最后一次闪光延长，改为短短长" :
                $"请改用{SignalPatterns[expected]}的节奏";
            string text = $"{place}的议会批准公开试验。中继站重发{SignalPatterns[pattern]}。“如果还有人在听，{question}。我们会在第 {report.Year + 1} 年等候。”";
            long next = _skyHistory.Count + 1L;
            var request = new SkyEvent(next, report.EndSeconds, report.Year, id, planet, region, civ.Name,
                "Request", text, pattern, expected, report.Year + 1, task.PreviousObservationId!.Value,
                task.SourceObservationId!.Value, next);
            RecordSky(request);
            _skyTrial[id] = request;
        }
    }

    private void CloseSkyTrial(YearReport report, SkyEvent trial)
    {
        // 窗口是整个社会年，以本地区首份独立目击为准。取最小档案号处理同秒的不同节奏。
        ObservationRecord? answer = null;
        for (int p = 0; p < SignalPatterns.Count; p++)
        {
            if (_archive.TryGetValue((trial.CivId, trial.PlanetId, trial.RegionId, p), out var entry) &&
                entry.ObservedYear == report.Year && (answer == null || entry.Id < answer.Id)) answer = entry;
        }
        int pattern = answer?.Pattern ?? -1;
        string place = Regions(trial.PlanetId)[trial.RegionId].Name;
        string kind, text;
        if (trial.Kind == "Different")
        {
            kind = "Retest";
            text = answer == null ? $"{place}复测未见闪光，保留此前记录。" :
                $"{place}复测见到{SignalPatterns[pattern]}，光源仍待查明。";
        }
        else if (answer == null)
        {
            kind = "Silent";
            text = $"{place}在约定的一年里没有目击闪光，议会暂停公开试验，保留原始档案。";
        }
        else if (pattern == trial.ExpectedPattern)
        {
            kind = "Matched";
            text = $"{place}见到约定的{SignalPatterns[pattern]}。议会开始考虑光源能听懂请求的可能，来源仍未知。";
        }
        else
        {
            kind = "Different";
            text = $"{place}见到{SignalPatterns[pattern]}，与约定的{SignalPatterns[trial.ExpectedPattern]}不同。观测台将在第 {report.Year + 1} 年复测。";
        }
        var result = trial with
        {
            Id = _skyHistory.Count + 1L, Seconds = report.EndSeconds, Year = report.Year,
            Kind = kind, Text = text, ReceivedPattern = pattern, AnswerObservationId = answer?.Id,
            DueYear = kind == "Different" ? report.Year + 1 : report.Year
        };
        RecordSky(result);
        _skyTrial[trial.CivId] = kind == "Different" ? result : null;
    }

    private void RecordSky(SkyEvent e)
    {
        _skyHistory.Add(e);
        using var stream = new MemoryStream(192);
        using var w = new BinaryWriter(stream);
        w.Write(_skyHash);
        w.Write(e.Id);
        w.Write(e.Seconds);
        w.Write(e.Year);
        w.Write(e.CivId);
        w.Write(e.PlanetId);
        w.Write(e.RegionId);
        w.Write(e.CivName);
        w.Write(e.Kind);
        w.Write(e.Pattern);
        w.Write(e.ExpectedPattern);
        w.Write(e.DueYear);
        w.Write(e.FirstObservationId);
        w.Write(e.SecondObservationId);
        w.Write(e.RequestId);
        w.Write(e.ReceivedPattern);
        w.Write(e.AnswerObservationId ?? 0);
        _skyHash = SHA256.HashData(stream.GetBuffer().AsSpan(0, (int)stream.Length));
    }

    private void WriteSky(BinaryWriter w)
    {
        w.Write(_skyHistory.Count);
        w.Write(_skyHash);
        foreach (var trial in _skyTrial) w.Write(trial?.Id ?? 0);
        w.Write(_skyEvidence.Count);
        foreach (var task in _skyEvidence.Values.OrderBy(t => t.Id)) w.Write(task.Id);
    }
}
