using Cosmos.Core;
using Godot;
using System;
using System.Linq;

public partial class Main
{
    private LedgerRow[] SkyRows()
    {
        int planet = _world.HomePlanet(_skyCiv);
        var publicTests = _world.SkyHistory.Where(e => e.CivId == _skyCiv && e.PlanetId == planet)
            .Select(e => (e.Seconds, Rank: 1, Row: new LedgerRow($"Q{e.Id:00}", e.Year, RadioKind(e.Kind), e.Text)));
        var records = LocalEvidence.Select(e => (e.Seconds, Rank: 0,
            Row: new LedgerRow($"A{e.Id:00}", e.Year, "光序归档", e.Text)));
        return publicTests.Concat(records).OrderByDescending(e => e.Seconds).ThenByDescending(e => e.Rank)
            .Take(4).Select(e => e.Row).ToArray();
    }

    private void SkyKeys(float x, float y)
    {
        for (int i = 0; i < 2; i++)
            KeyAt($"skyCiv{i}", NameOf(i), x + 614 + 139 * i, y + 289, 126, 38, _skyCiv == i ? 1 : 3,
                _world.Civilizations[i].Alive || _world.SkyHistory.Any(e => e.CivId == i));
        var rows = SkyRows();
        for (int i = 0; i < rows.Length; i++)
        {
            var row = rows[i];
            KeyAt($"skyEntry{i}", $"{row.Key}    ·    第 {row.Year} 年    /    {row.Kind}    →",
                x + 614, y + 351 + i * 60, 506, 55, 3, true, Clip(row.Text, 475, 14));
            _keys[$"skyEntry{i}"].TooltipText = row.Text;
        }
        var request = _world.PendingSky(_skyCiv);
        bool free = RecordedAnswer == null && _world.Civilizations[_skyCiv].Alive;
        KeyAt("skyAnswer", request == null ? "发光预览    →" : "按约回应    →", x, y + 609, 195, 49, 2, free);
        if (request != null) KeyAt("skyOther", "改用其他光序", x + 209, y + 609, 177, 49, 3, free);
        KeyAt("skyYear", request == null ? "结算一年    →" : free ? "不回应，等到年末    →" : "查看年末结果    →",
            x + 856, y + 609, 284, 49, 1, !_world.Geological);
    }

    private void DrawSky(float x, float y)
    {
        int planet = _world.HomePlanet(_skyCiv);
        string place = _world.Regions(planet)[TrialRegion].Name;
        var local = _world.Development(_skyCiv);
        var request = _world.PendingSky(_skyCiv);
        var recent = LatestSky;
        var observed = RecordedAnswer;
        DrawTextureRect(_atlas.Starfield(), new(x, y + 108, 1140, 153), false);
        DrawTextureRect(_atlas.Portrait(planet), new(x + 32, y + 113, 139, 139), false);
        Words($"{_world.Bodies[planet].Name}    /    {place}", x + 203, y + 158, 26, White);
        Words($"{NameOf(_skyCiv)}文明    ·    {(local.Observatory ? "观测台已建成" : "尚未建台")}    ·    {(_world.CanTransmit(_skyCiv) ? "可用中继站" : "暂无发信资格")}",
            x + 204, y + 209, 16, Blue);
        int original = request?.Pattern ?? recent?.Pattern ?? LocalEvidence.LastOrDefault()?.Pattern ?? 0;
        DrawPulses(x + 782, y + 158, original, Gold);
        CenterText("初始节奏    " + World.SignalPatterns[original], x + 782, y + 206, 15, Gold);
        if (request != null || recent != null)
        {
            int expected = (request ?? recent)!.ExpectedPattern;
            DrawPulses(x + 1003, y + 158, expected, Aqua);
            CenterText("约定节奏    " + World.SignalPatterns[expected], x + 1003, y + 206, 15, Aqua);
        }
        DrawRect(new(x, y + 277, 571, 304), Panel);
        DrawRect(new(x + 592, y + 277, 548, 304), Panel);
        DrawRect(new(x, y + 277, 571, 3), request == null ? Aqua : Gold);
        Words(request != null ? $"第 {request.DueYear} 年    /    等候回应" : recent != null ? RadioKind(recent.Kind) : "观测台的公开试验",
            x + 24, y + 317, 22, request == null ? Aqua : Gold);
        string evidence = !_world.Civilizations[_skyCiv].Alive ? "当地已没有居民，目击记录和观测档案仍可查阅。" :
            !local.Observatory ? "居民可能记住闪光。建成观测台后，尚未淡去的口述才会进入长期档案。" :
            !_world.CanTransmit(_skyCiv) ? "观测台可以记录闪光。中继站恢复可用后，议会才能批准公开试验。" :
            "连续两年向同一处有人居住的地区发出相同光序。观测台能对照两次目击，议会会在年末评估是否尝试联系。";
        Wrap(recent?.Text ?? evidence, x + 24, y + 365, 517, 17, White, 4);
        Rule(x + 24, y + 465, x + 546);
        string hint = observed != null ? $"本年已记录「{World.SignalPatterns[observed.Pattern]}」。年末以当地第一份独立目击为准。" :
            request != null ? "可以按约发光、改用另一个序列，或在没有回应的情况下推进到年末。" :
            recent?.Kind == "Different" ? "光序与约定不同。再结算一年，观测台将报告复测结果。" :
            "同一地区、同一年、同种光序只记一次。向地表发光不会代替另一文明作出回复。";
        Wrap(hint, x + 24, y + 500, 517, 15, Faint, 3);
        Words("最近记录", x + 1117, y + 309, 15, Faint, true);
        if (SkyRows().Length == 0) Wrap("尚无光序档案。当地观测台只会保存有人目击的光序。", x + 628, y + 420, 440, 17, Faint, 3);
        Words("发光前会打开地表预览。确认干涉前保留快照，可以回到同一时刻尝试另一种选择。", x, y + 691, 15, Faint);
    }
}
