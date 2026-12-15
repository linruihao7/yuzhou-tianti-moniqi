using Cosmos.Core;
using Godot;
using System;
using System.Linq;

public partial class Main
{
    private void DrawTideOpening(float x, float y, Vector2 sun)
    {
        var far = sun + new Vector2(-166, 89);
        DrawTextureRect(_atlas.TidePortrait(), new Rect2(far - Vector2.One * 91, Vector2.One * 182), false);
        RelayArt.Draw(this, sun + new Vector2(147, -99), .80f, true, true);
        DrawLine(far + new Vector2(62,-66), sun + new Vector2(91,-85), new Color(Aqua, .65f), 1, true);
        for (int i = 0; i < 3; i++)
            DrawCircle(sun + new Vector2(-24 + 14 * i,-17 - 8 * i), 4, Gold, true, -1, true);
        Words("来自另一颗行星的光", x + 31, y + 225, 35, White);
        Words("工业时代    /    两颗行星    /    两座中继站", x + 32, y + 272, 16, Aqua);
        Wrap("一段光序正在穿过星际。它从哪里来？另一座中继站会做出怎样的选择？", x + 32, y + 326, 462, 19, White, 3);
        Words("远汐议会", x + 32, y + 426, 16, Faint);
    }

    private void CenterText(string text, float x, float y, int size, Color tone)
    {
        float w = GetThemeDefaultFont().GetStringSize(text, fontSize: AccessSize(size)).X;
        Words(text, x - w / 2, y, size, tone);
    }

    private void RadioBody(Vector2 c, int planet, string name, bool left)
    {
        var ink = left ? Aqua : Blue;
        for (int i = 0; i < 16; i++) DrawCircle(c, 63 + i * 2, new Color(ink, .013f));
        var orbit = Enumerable.Range(0, 101).Select(i => c +
            (Vector2.FromAngle(Mathf.Tau * i / 100) * new Vector2(106, 35)).Rotated(left ? -.42f : .42f)).ToArray();
        DrawPolyline(orbit, new Color(ink, .41f), 1, true);
        DrawTextureRect(_atlas.Portrait(planet), new(c - Vector2.One * 73, Vector2.One * 146), false);
        DrawPolyline(orbit.Take(51).ToArray(), new Color(ink, .8f), 1.2f, true);
        RelayArt.Draw(this, orbit[left ? 0 : 50], .36f, true, true);
        CenterText($"{_world.Bodies[planet].Name}   /   {name}", c.X, c.Y + 96, 17, White);
    }

    private void DrawPulses(float x, float y, int pattern, Color tone)
    {
        string sequence = pattern == 0 ? "短短短" : World.SignalPatterns[pattern];
        float width = sequence.Sum(p => p == '短' ? 13 : 39) + 22;
        x -= width / 2;
        foreach (char pulse in sequence)
        {
            int size = pulse == '短' ? 13 : 39;
            DrawRect(new(x, y - 4, size, 8), tone);
            x += size + 11;
        }
    }

    private void DrawRadio(float x, float y)
    {
        DrawRect(new(x, y + 34, 4, 41), Aqua);
        Words("星际来信", x + 21, y + 54, 26, White);
        Words($"{When(_world)}     /     {_world.Seconds:N0} 秒", x + 837, y + 54, 15, Faint, true);
        Rule(x, y + 94, x + 1140);
        if (_skyTab) { DrawSky(x, y); return; }
        var thread = ConversationAt(_threadIndex);
        if (thread == null)
        {
            DrawTextureRect(_atlas.Starfield(), new(x, y + 111, 1140, 462), false);
            CenterText("尚未收到跨星信号", x + 570, y + 288, 26, White);
            CenterText("两颗行星分别拥有可用的中继站后，文明才有机会彼此联系。", x + 570, y + 348, 17, Faint);
            CenterText("选择「远汐来信」可直接观察两座中继站之间的通信。", x + 570, y + 398, 16, Aqua);
            return;
        }
        var first = thread.First;
        var stage = thread.Stages[_radioStep]!;
        bool back = _radioStep == 3;
        var m = back ? thread.Reply! : first;
        Color tone = back ? Gold : Aqua;
        float mid = x + 570;
        DrawTextureRect(_atlas.Starfield(), new(x, y + 108, 1140, 231), false);
        DrawRect(new(x, y + 108, 1140, 231), new Color(Ink, .20f));
        RadioBody(new(x + 151, y + 210), first.FromPlanetId, first.FromName, true);
        RadioBody(new(x + 989, y + 210), first.ToPlanetId, first.ToName, false);
        bool flying = m.Status == "InFlight";
        string state = stage.Kind switch
        {
            "Send" or "Return" when flying => $"在途    ·    还需 {m.ArrivalSeconds - _world.Seconds:N0} 秒",
            "Send" => "原始信号", "Deliver" => "送达观测台", "Reply" => "议会同意回传",
            "Silence" => "议会决定保持沉默", "Unreceived" => "抵达时无人接收", _ => "回信送达"
        };
        CenterText(state, mid, y + 148, 23, tone);
        DrawPulses(mid, y + 191, m.Pattern, tone);
        float start = mid - 289, end = mid + 289;
        if (back) (start, end) = (end, start);
        var a = new Vector2(start, y + 225);
        var b = new Vector2(end, y + 225);
        for (int i = 0; i <= 36; i++)
        {
            var pos = a.Lerp(b, i / 36f);
            int h = i % 6 == 0 ? 7 : 3;
            DrawLine(pos - Vector2.Down * h, pos + Vector2.Down * h, new Color(tone, .36f));
        }
        var tip = a.Lerp(b, Math.Clamp((float)(_world.Seconds - m.SentSeconds) / Math.Max(1, m.DelaySeconds), 0, 1));
        DrawLine(a, b, new Color(tone, .36f), 2);
        DrawLine(a, tip, tone, 2);
        var arrow = Vector2.Right * (back ? -1 : 1);
        for (int i = 0; i < 15; i++) DrawCircle(tip, 3 + i, new Color(tone, .04f));
        DrawColoredPolygon([tip + arrow * 10, tip - arrow * 7 + Vector2.Down * 7, tip - arrow * 7 - Vector2.Down * 7], tone);
        CenterText($"信号 {m.Id:00}    /    {m.FromName}    →    {m.ToName}    ·    {World.SignalPatterns[m.Pattern]}",
            mid, y + 268, 17, White);
        CenterText($"发射距离 {m.Distance:0.######}     ×     每单位 {World.SecondsPerUnit} 秒     /     光程 {m.DelaySeconds:N0} 秒",
            mid, y + 306, 14, Blue);
        float col = x + 489, right = x + 1117;
        DrawRect(new(col, y + 358, 651, 217), Panel);
        DrawRect(new(col, y + 358, 651, 3), tone);
        Words($"B{stage.Id:00}    /    {RadioKind(stage.Kind)}", col + 23, y + 395, 20, tone);
        Words($"{stage.Seconds:N0} 秒", right, y + 395, 16, Faint, true);
        Wrap(stage.Text, col + 23, y + 440, 606, 17, White, 2);
        if (stage.Respond is {} vote && stage.KeepSilent is {} wait)
        {
            string yes = vote.Available ? $"{vote.Score:0.#} 分" : "不可用";
            Words($"议会评分    /    原样回应 {yes}       保持沉默 {wait.Score:0.#} 分", col + 23, y + 501, 15, Gold);
        }
        else
        {
            string at = flying ? "预计送达" : "抵达";
            Words($"发出 {m.SentSeconds:N0} 秒     /     {at} {m.ArrivalSeconds:N0} 秒", col + 23, y + 501, 15, Blue);
        }
        Rule(col + 23, y + 521, right);
        Words($"信任  {stage.TrustBefore} → {stage.TrustAfter}      ·      警戒  {stage.AlertBefore} → {stage.AlertAfter}", col + 23, y + 548, 15, White);
        Words("文明间通信", right, y + 548, 14, Faint, true);
        string hint = LostCouncil(thread) ? "收信文明已在表决前消亡。送达记录仍在，议会没有作出决定。" :
            thread.Stages[2]?.Kind == "Silence" ? "对方保留了观测记录，没有发出回信。点「决定」查看议会理由。" :
            thread.Reply?.Status == "Delivered" ? "点击左侧四项逐步回看。用「追溯这条记录」可以从回信找到最初的发射。" :
            thread.First.Status == "Delivered" && thread.Stages[2] == null ? "议会在年末表决。玩家向地表发光只影响当地的观测记录。" :
            "按发射瞬间的两颗行星坐标确定光程，向上取整到秒。途中改变轨道不会改变预计送达时间。";
        Words(hint, x, y + 691, 15, Faint);
    }
}
