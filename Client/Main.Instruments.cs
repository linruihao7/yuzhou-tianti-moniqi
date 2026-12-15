using System;
using System.Linq;
using Cosmos.Core;
using Godot;

public partial class Main
{
    private static readonly Color Ink = new("081320"), Panel = new("0c1928"), Line = new("24394c"),
        Aqua = new("68e1cd"), White = new("ecf4fe"), Blue = new("a9d4fc"),
        Faint = new("90a8bf"), Gold = new("f3bf75"), Rose = new("ff9887");

    private void Words(string value, float x, float y, int size, Color ink, bool right = false, float max = -1)
    {
        var font = GetThemeDefaultFont();
        if (_largeType && !right && max < 0 && _board == Board.None && y >= Top && y < End)
        {
            if (x < Left) max = Left - x - 8;
            else if (x >= Inspector) max = Size.X - x - 12;
        }
        if (_largeType && max > 0 && font.GetStringSize(value, fontSize: AccessSize(size)).X > max)
            value = Clip(value, max, size);
        size = AccessSize(size);
        if (right) x -= font.GetStringSize(value, fontSize: size).X;
        y += (font.GetAscent(size) - font.GetDescent(size)) * .5f;
        DrawString(font, new Vector2(x, y).Round(), value, HorizontalAlignment.Left, max, size, ink);
    }

    private void Rule(float x, float y, float to) => DrawLine(new(x, y), new(to, y), Line);
    private void Split(float x, float y, float to) => DrawLine(new(x, y), new(x, to), Line);

    public override void _Draw()
    {
        if (_keys.Count == 0 || InVista) return;
        DrawRect(new Rect2(Vector2.Zero, Size), Ink);
        if (_board != Board.None) { DrawBoard(); return; }
        DrawRect(new Rect2(0, Top, Left, End - Top), Panel);
        DrawRect(new Rect2(Inspector, Top, 318, End - Top), Panel);
        Rule(0, Top, Size.X);
        Rule(0, End, Size.X);
        Split(Left - 1, Top, End);
        Split(Inspector, Top, End);
        Header();
        if (Council) DrawCouncilDirectory();
        else DirectoryPanel();
        InspectorPanel();
        if (Council && !Locked) return;
        if ((MultiWorld || LifeView || _world.Settings.Cooperation || _stationSelected) && !Locked) { EraFooter(); return; }
        if (MultiWorld && _preview is {} draft)
        {
            Split(470, End + 15, End + 63);
            Words($"{ToolName(draft.Kind)}预览    /    {When(_world)}", 492, End + 24, 14, Aqua);
            Words(Clip(_notice.Length == 0 ? "确认后先留存快照，再执行干涉" : _notice, Size.X - 915, 14), 492, End + 50, 14, White);
            return;
        }
        var entry = _world.Events[^1];
        Split(470, End + 15, End + 63);
        var note = _notice.Length != 0 ? _notice : entry.Kind == "Natural" ? "自然现象" : "玩家干涉";
        Words($"{note}     /     {SocialDate(entry.Seconds)}", 492, End + 24, 13, entry.Kind == "Natural" ? Gold : Aqua);
        Words(entry.Text, 492, End + 50, 15, White, false, Size.X - 905);
        if (Editing) Words(_preview is { IsSeed: true } or { IsInspire: true } ? "Enter 确认" :
            _preview!.IsSignal ? "← → 光序   Enter 确认" : "← → 微调   Enter 确认", Size.X - 193, End + 39, 13, Faint, true);
    }

    private void Header()
    {
        Vector2 center = new(42, 35);
        var ring = new Vector2[61];
        for (int i = 0; i <= 60; i++)
            ring[i] = center + (Vector2.FromAngle(i * Mathf.Tau / 60) * new Vector2(24, 10)).Rotated(-.73f);
        DrawArc(center, 15, 0, Mathf.Tau, 60, new Color("537a90"), 1.3f, true);
        DrawPolyline(ring, Aqua, 1.4f, true);
        DrawCircle(center, 5.5f, Gold, true, -1, true);
        DrawCircle(ring[24], 3.4f, White, true, -1, true);
        Words(_world.Settings.Interstellar ? "远汐来信" : _world.Primordial ? "原初星海" : _world.Settings.Cooperation ? "双城合作" : "白湾寒潮", 79, 26, 20, White);
        Words(_activeSlot == null ? "岁 灯 恒 星 系" : Clip(_activeSlot.Name, 104, 12), 80, 50, 12, _activeSlot == null ? Faint : Aqua);
        Split(Left, 16, 54);
        string epoch = _largeType ? EpochLabel.Replace("    ", "  ") : EpochLabel;
        if (_largeType && GetThemeDefaultFont().GetStringSize(epoch, fontSize: AccessSize(16)).X > Size.X - 1126)
            epoch = epoch.Replace("第 ", "第").Replace(" 年", "年").Replace(" 日", "日");
        Words(epoch, Left + 18, 24, 16, White, false, Size.X - 1126);
        bool pause = _world.Paused;
        DrawCircle(new(Left + 22, 50), 3.8f, pause ? Gold : Aqua, true, -1, true);
        Words(Editing ? "预览暂停" : pause ? "已暂停" : "运行中", Left + 34, 50, 13, pause ? Gold : Aqua);
    }

    private void DirectoryPanel()
    {
        Words("天体目录", 22, Top + 28, 15, White);
        Words("05", Left - 22, Top + 28, 13, Faint, true);
        Rule(20, Top + 376, Left - 20);
        float y = Top + 403;
        if (MultiWorld || LifeView)
        {
            Words(_world.Geological ? "地质年代" : "文明年代", 21, y, 17, Aqua);
            Words($"世界种子   {_world.Seed}", 21, y + 32, 13, White);
            Words($"活跃文明   {ActiveCivs} / 2", 21, y + 59, 14, Faint);
            Words($"自然光度   {_world.NaturalFactor:0.00}", 21, y + 86, 14, Gold);
            return;
        }
        bool cold = _world.Climate(2, 0).Cold;
        var tone = cold ? Blue : Aqua;
        DrawCircle(new(25, y), 3.5f, tone, true, -1, true);
        Words(cold ? "北岸寒潮" : "北岸观测", 39, y, 16, tone);
        Words($"自然光度系数  {_world.NaturalFactor:0.00}", 21, y + 34, 14, White);
        Words(_world.Year < 3 ? "第 3 年恢复正常" : "恒星已恢复正常", 21, y + 60, 13, Faint);
        Words($"白湾温标  {_world.Climate(2, 0).Temperature:F2}", 21, y + 85, 13, Faint);
    }

    private void Pair(string label, string value, float y, Color? color = null)
    {
        float available = 266;
        if (_largeType)
        {
            var font = GetThemeDefaultFont();
            float Width(string s, int px) => font.GetStringSize(s, fontSize: AccessSize(px)).X;
            if (Width(label, 14) + Width(value, 15) > available)
            {
                // Keep the gap between two separate pairs such as births/deaths and arrivals/departures.
                label = label.Replace("     ", "　").Replace("   /   ", " / ").Replace("  /  ", " / ");
                value = value.Replace("  ", " ").Replace(" / ", "/");
                if (Width(label, 14) + Width(value, 15) > available)
                    label = label.Replace(" ", "");
            }
            available -= Width(value, 15);
        }
        Words(label, Inspector + 22, Top + y, 14, Faint, false, _largeType ? Math.Max(30, available) : -1);
        Words(value, Size.X - 22, Top + y, 15, color ?? White, true);
    }

    private void InspectorPanel()
    {
        float x = Inspector + 22, far = Size.X - 22;
        if (_restart)
        {
            Words(_world.Settings.Interstellar ? "回到首次发信" : _world.Primordial ? "回到荒芜年代" : "回到第一个冬天", x, Top + 49, 23, White);
            Words($"保留世界种子  {_world.Seed}", x, Top + 112, 15, Aqua);
            Words("将清空本局未保存的操作和记录。", x, Top + 153, 15, Gold);
            Words($"恢复{_opening.Label}开局，岬海半径 {_opening.Radius:0.00}。", x, Top + 183, 15, Faint);
            if (!MultiWorld) Words("只保留上局首年收支，供重试时核对。", x, Top + 219, 14, Faint);
            return;
        }
        if (LocalEdit) { LocalPanel(_preview!); return; }
        if (_preview is {} edit) { EditPanel(edit); return; }
        if (_stationSelected) { DrawStationDetails(); return; }
        if (LifeView) { DrawLife(); return; }
        if (Council) { DrawDecision(); return; }
        var b = _world.Bodies[_body];
        string title = _surface ? _world.Regions(_body)[Area].Name : b.Name;
        string kind = _surface ? $"{b.Name}   /   区域 {Area + 1:00}" :
            _body switch { 0 => "主恒星", 4 => "岬海的卫星", 1 => "干热行星", 3 => "冰缘行星", _ => "海洋行星" };
        Words(title, x, Top + 42, 27, White);
        Words(kind, far, Top + 44, 14, Aqua, true);
        Rule(x, Top + 81, far);

        if (IsPlanet)
        {
            var region = _world.Regions(_body)[Area];
            var env = _world.Climate(_body, Area);
            if (_surface)
            {
                Pair("水分系数", $"{region.Water:F2}", 108);
                Pair("大气修正   /   地区修正", $"{b.Atmosphere:+0;-0;0}    /    {region.Offset:+0;-0;0}", 142);
                Pair("基础产能   /   适温系数", $"{region.Capacity}    /    {env.Comfort:F2}", 176);
            }
            else
            {
                Pair("轨道半径", $"{b.Radius:F2}", 108);
                Pair("公转周期", $"{b.PeriodDays:F1} 日", 142);
                Pair("年均受光", $"{env.Flux:F3}", 176);
            }
            Rule(x, Top + 203, far);
            Words(_surface ? $"受光  {env.Flux:F3}" : $"{region.Name}   /   区域气候", x, Top + 235, 15, White);
            Words(env.Cold ? "寒潮" : env.Habitable ? "宜居" : "不宜居", far, Top + 235, 14, env.Cold ? Blue : env.Habitable ? Aqua : Gold, true);
            Metric("地区温标", $"{env.Temperature:F2}", x, 277, Blue);
            Metric("预计收成", $"{env.Harvest} 粮", x + 146, 277, Gold);
            Rule(x, Top + 341, far);
            if (_body == 2 && !MultiWorld) Farms(null, 373);
            else
            {
                int count = _world.Regions(_body).Count(r => _world.Climate(_body, r.Id).Habitable);
                Pair("宜居区域", $"{count}   /   12", 377, Aqua);
                Pair("下一次收成", $"{env.Harvest} 粮", 413, Gold);
                Words("按年末环境估算，未计入库存。", x, Top + 465, 13, Faint);
            }
        }
        else if (_body == 0)
        {
            Pair("基础光度", $"{_world.Luminosity:F2}", 116);
            Pair("自然波动", $"× {_world.NaturalFactor:F2}", 154);
            Pair("有效光度", $"{_world.EffectiveLuminosity:F3}", 192, Gold);
            Rule(x, Top + 222, far);
            Words("行星年均受光", x, Top + 259, 16, White);
            for (int i = 1; i <= 3; i++) Pair(_world.Bodies[i].Name, $"{_world.Climate(i, 0).Flux:F3}", 265 + i * 40, Aqua);
            Words("光度改变时，三颗行星同时响应。", x, Top + 451, 14, Faint);
        }
        else
        {
            Pair("母星", "岬海", 114);
            Pair("局部半径", $"{b.Radius:F3}", 152);
            Pair("局部周期", $"{b.PeriodDays:F1} 日", 190);
            var m = _world.Position(4);
            var p = _world.Position(2);
            double cos = ((m.X - p.X) * p.X + (m.Y - p.Y) * p.Y) / (b.Radius * _world.Bodies[2].Radius);
            Pair("岬海所见亮面", $"{Math.Clamp((1 + cos) / 2, 0, 1):P0}", 228, Blue);
            Words("星图放大了月距，实际计算使用", x, Top + 303, 14, Faint);
            Words("卫星相对岬海的局部轨道。", x, Top + 331, 14, Faint);
        }
    }

    private void Metric(string label, string value, float x, float y, Color color)
    {
        Words(value, x, Top + y, 24, color);
        Words(label, x, Top + y + 31, 13, Faint);
    }

    private void Farms(Preview? edit, float y)
    {
        float x = Inspector + 22;
        Words("年末估算", x, Top + y, 14, White);
        Words("收成", x + 159, Top + y, 13, Faint, true);
        Words("余粮 / 缺口", x + 274, Top + y, 13, Faint, true);
        for (int i = 0; i < 2; i++)
        {
            var farm = Food(i, edit);
            float row = Top + y + 31 + i * 30;
            Words(i == 0 ? "白湾" : "石脊", x, row, 15, White);
            Words(edit == null ? $"{farm.Harvest}" : $"{Food(i, null).Harvest} → {farm.Harvest}", x + 159, row, 15, edit == null ? White : Aqua, true);
            Words(farm.Shortage > 0 ? $"缺 {farm.Shortage}" : $"余 {farm.Remaining}", x + 274, row, 15,
                farm.Shortage > 0 ? Rose : Gold, true);
        }
        var bay = Food(0, edit);
        var ridge = Food(1, edit);
        Words($"年需粮   白湾 {bay.Demand}   /   石脊 {ridge.Demand}", x, Top + y + 91, 13, Faint);
        Words(edit == null ? "按年末环境估算两地本部的收支。" : edit.IsLight ? "恒星变亮，也可能使内侧行星过热。" : "温标越出适温区，可能减产或迁徙。", x, Top + y + 114, 13, Faint);
    }

    private void EditPanel(Preview p)
    {
        float x = Inspector + 22, far = Size.X - 22;
        Words(p.IsLight ? "岁灯  /  调光预览" : $"{_world.Bodies[p.TargetId].Name}  /  调轨预览", x, Top + 32, 18, Aqua);
        Words(p.IsLight ? "基础光度" : "轨道半径", x, Top + 82, 15, Faint);
        Words($"{p.OldValue:F2}  →  {p.Value:F2}", far, Top + 79, 24, White, true);
        if (p.IsLight)
        {
            Words("三颗行星的年均受光", x, Top + 226, 14, White);
            for (int i = 1; i <= 3; i++)
                Pair(_world.Bodies[i].Name, $"{_world.Climate(i, 0).Flux:F3}  →  {_world.Climate(i, 0, p).Flux:F3}", 227 + 28 * i, Aqua);
        }
        else
        {
            var bounds = _world.OrbitLimits(p.TargetId);
            Words(p.Clamped ? $"已限至最近可用轨道  {p.Value:F2}" : $"安全范围  {bounds.Min:F2} – {bounds.Max:F2}    ·    间隔 ≥ 0.08", x,
                Top + 224, 13, p.Clamped ? Gold : Faint);
            var old = _world.Climate(p.TargetId, Area);
            var next = _world.Climate(p.TargetId, Area, p);
            Pair("年均受光", $"{old.Flux:F3}  →  {next.Flux:F3}", 257, Aqua);
            Pair($"{_world.Regions(p.TargetId)[Area].Name}温标", $"{old.Temperature:F2}  →  {next.Temperature:F2}", 289, Blue);
            Pair("收成变化", $"{next.Harvest - old.Harvest:+0;-0;0} 粮", 321, Gold);
        }
        Rule(x, Top + 344, far);
        if (MultiWorld || LifeView)
        {
            int planet = p.IsLight ? Planet : p.TargetId;
            int Count(Preview? change) => _world.Regions(planet).Count(r => _world.Climate(planet, r.Id, change).Habitable);
            Pair($"{_world.Bodies[planet].Name}宜居区域", $"{Count(null)} → {Count(p)} / 12", 378, Count(p) > 0 ? Aqua : Rose);
            Wrap(Count(p) == 0 ? "整颗行星失宜。稳定窗口将中断，现有生命可能休眠或退化。" :
                "连续宜居才有演化机会。变动也会影响已定居聚落的收成。", x, Top + 426, 274, 14, Faint, 3);
        }
        else if (p.IsLight || p.TargetId == 2) Farms(p, 372);
        else
        {
            var env = _world.Climate(p.TargetId, Area, p);
            Pair("年末估产", $"{env.Harvest} 粮", 386, Gold);
            Pair("区域状态", env.Cold ? "寒潮" : env.Habitable ? "宜居" : "不宜居", 422);
            Words("此轨道不会改变岬海的收成。", x, Top + 466, 13, Faint);
        }
    }
}
