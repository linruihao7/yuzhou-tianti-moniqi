using Godot;

/// <summary>Buttons share one focus/hover vocabulary across the instrument strip and the object list.</summary>
public partial class ConsoleKeypad : BaseButton
{
    internal enum EventSymbol { None, Climate, Action, Livelihood, Movement, Growth, Exchange, Orbital, Communication }
    private EventSymbol _symbol;
    private bool _preview, _confirmed;
    private string _title = "", _sub = "";
    private int _tone, _disc = -1;
    private static readonly Color[] Tints = { new("ffbf66"), new("e89967"), new("52bfde"), new("96daef"), new("b5c6d6") };

    internal void MarkEvent(EventSymbol symbol)
    {
        if (_symbol == symbol) return;
        _symbol = symbol;
        QueueRedraw();
    }

    internal void MarkTool(bool preview, bool confirmed)
    {
        if (_preview == preview && _confirmed == confirmed) return;
        (_preview, _confirmed) = (preview, confirmed);
        QueueRedraw();
    }

    public override void _Ready()
    {
        FocusMode = FocusModeEnum.None;
        MouseEntered += QueueRedraw;
        MouseExited += QueueRedraw;
        ButtonDown += QueueRedraw;
        ButtonUp += QueueRedraw;
    }

    public void Set(Rect2 bounds, string text, int tone, bool enabled, string sub, int disc)
    {
        if (!Visible) Visible = true;
        if (Position != bounds.Position) Position = bounds.Position;
        if (Size != bounds.Size) Size = bounds.Size;
        if (_title == text && _sub == sub && _tone == tone && _disc == disc && Disabled == !enabled) return;
        (_title, _sub, _tone, _disc, Disabled) = (text, sub, tone, disc, !enabled);
        MouseDefaultCursorShape = enabled ? CursorShape.PointingHand : CursorShape.Arrow;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var c = Size / 2;
        bool hover = !Disabled && IsHovered();
        Color teal = new("68e1cd"), ink = new("07121d"), white = new("e4edf9"), dim = new("8ba5be");
        Color bg = _tone switch
        {
            1 => new("183a43"), 2 => teal, 3 => new("142639"),
            4 => new("183549"), _ => Colors.Transparent
        };
        Color fg = _tone switch { 1 => teal, 2 => ink, 3 or 4 => white, _ => dim };
        if (_preview || _confirmed) { fg = white; bg = new("164148"); }
        else if (Disabled) { fg = new("7d91a6"); bg = new(bg, bg.A * .33f); }
        else if (hover) bg = _tone == 2 ? new("9bf5e4") : new("214057");
        if (ButtonPressed && !Disabled) bg = bg.Darkened(.18f);
        var rect = new Rect2(Vector2.Zero, Size);
        if (bg.A > 0)
        {
            DrawRect(rect.Grow(-.5f), bg);
            if (_tone is 1 or 3 or 4)
                DrawRect(rect.Grow(-.5f), new Color(_tone == 1 ? teal : dim, Disabled ? .07f : .19f), false, 1);
        }
        if (Name.ToString() is "orbit" or "light" or "aid" or "signal" or "seed" or "inspire")
        {
            bool large = Main.AccessSize(15) > 15;
            var p = new Vector2(large ? 15 : 17, c.Y);
            Color symbol = Disabled && !_preview ? fg : _title switch
            {
                "赐粮" or "调光" => new Color("ffca76"),
                "发光" or "启迪" => new Color("d3baff"),
                "播种" => new Color("8ce3a6"),
                _ => teal
            };
            if (_preview)
                DrawDashedLine(new(5, Size.Y - 3), new(Size.X - 5, Size.Y - 3), teal, 2, 4);
            if (_confirmed)
            {
                DrawLine(new(5, Size.Y - 3), new(Size.X - 5, Size.Y - 3), teal, 2);
                DrawPolyline([new(Size.X - 14, 7), new(Size.X - 11, 10), new(Size.X - 5, 4)], teal, 2, true);
            }
            if (_title == "播种")
            {
                DrawLine(p + new Vector2(0, 9), p + new Vector2(0,-1), symbol, 2, true);
                DrawLine(p + new Vector2(-6, 10), p + new Vector2(6, 10), symbol, 2, true);
                foreach (int side in new[] { -1, 1 })
                {
                    Vector2 a = p + new Vector2(0, side < 0 ? 5 : 0);
                    DrawColoredPolygon([a, a + new Vector2(1 * side, -7), a + new Vector2(10 * side, -10),
                        a + new Vector2(7 * side, -3)], symbol);
                }
            }
            else if (_title == "启迪")
            {
                DrawArc(p + Vector2.Up * 2, 7, 0, Mathf.Tau, 24, symbol, 1.8f, true);
                DrawLine(p + new Vector2(-3, 9), p + new Vector2(3, 9), symbol, 2, true);
                for (int j = 0; j < 5; j++)
                {
                    var d = Vector2.FromAngle(Mathf.Pi + j * Mathf.Pi / 4);
                    DrawLine(p + d * 10, p + d * 13, symbol, 1.5f, true);
                }
            }
            else if (_title == "调轨")
            {
                for (int i = 0; i < 36; i++)
                {
                    Vector2 Loop(float a) => p + (Vector2.FromAngle(a) * new Vector2(12, 6)).Rotated(-.55f);
                    DrawLine(Loop(i * Mathf.Tau / 36), Loop((i + 1) * Mathf.Tau / 36), symbol, 1.4f, true);
                }
                DrawCircle(p, 2.8f, symbol, true, -1, true);
                DrawCircle(p + new Vector2(9, -7), 2.8f, symbol, true, -1, true);
            }
            else if (_title == "调光")
            {
                DrawCircle(p, 5.5f, symbol, false, 1.8f, true);
                for (int i = 0; i < 8; i++)
                {
                    var dir = Vector2.FromAngle(i * Mathf.Tau / 8);
                    DrawLine(p + dir * 8, p + dir * 11, symbol, 1.8f, true);
                }
            }
            else if (_title == "赐粮")
            {
                DrawLine(p + new Vector2(0, -9), p + new Vector2(0, 11), symbol, 1.6f, true);
                for (int i = 0; i < 3; i++)
                    foreach (int dir in new[] { -1, 1 })
                        DrawLine(p + new Vector2(0, 6 - 6 * i), p + new Vector2(dir * 7, 1 - 6 * i), symbol, 3, true);
            }
            else
            {
                DrawCircle(p, 2.5f, symbol, true, -1, true);
                for (int i = 0; i < 2; i++)
                    for (int j = 0; j < 2; j++)
                        DrawArc(p, 6 + i * 5, Mathf.Pi * j - .87f, Mathf.Pi * j + .87f, 15, symbol, 1.7f, true);
            }
            Caption(_title, large ? 29 : 34, c.Y, 15, fg);
            return;
        }
        if (_disc != -1)
        {
            bool moon = _disc == 4;
            var p = new Vector2(moon ? 39 : 25, c.Y);
            float radius = new[] { 10, 7, 9, 8, 5 }[_disc];
            Color tint = Tints[_disc];
            if (moon)
            {
                DrawPolyline([new(16, 8), new(16, c.Y), new(25, c.Y)], new Color("405970"), 1);
            }
            if (_disc == 0)
            {
                for (int j = 1; j <= 6; j++) DrawCircle(p, radius + j * 1.35f, new Color(tint, .044f), true, -1, true);
            }
            DrawCircle(p, radius, tint, true, -1, true);
            if (_disc != 0)
            {
                for (int j = 0; j < 14; j++)
                    DrawCircle(p + new Vector2(.16f, .12f) * radius, radius * (.91f - j * .022f), new Color(ink, .096f), true, -1, true);
                DrawArc(p, radius - 1, 3.0f, 4.6f, 18, new Color(white, .6f), 1, true);
            }
            if (_tone == 1) DrawRect(new Rect2(0, 0, 3, Size.Y), teal);
            float x = moon ? 58 : 46;
            Caption(_title, x, c.Y - 10, 16, _tone == 1 ? teal : white);
            Caption(_sub, x, c.Y + 12, 12, dim);
            return;
        }
        if (_sub.Length != 0)
        {
            int indent = _symbol == EventSymbol.None ? 12 : 39;
            if (_symbol != EventSymbol.None) DrawEvent(new Vector2(19, c.Y), _tone == 1 ? teal : dim);
            Caption(_title, indent, c.Y - 11, 13, _tone == 1 ? teal : dim);
            Caption(_sub, indent, c.Y + 11, 14, white);
            return;
        }
        int size = _tone is 2 or 4 ? 16 : 14;
        Caption(_title, 3, c.Y, size, hover && _tone != 2 ? white : fg, true);
    }

    private void Caption(string text, float x, float centerY, int px, Color ink, bool center = false)
    {
        var font = GetThemeDefaultFont();
        float width = Size.X - x - (center ? x : 3);
        int original = px;
        px = Main.AccessSize(px);
        if (center)
        {
            while (px > original && font.GetStringSize(text, fontSize: px).X > width) px--;
            x = Mathf.Max(x, (Size.X - font.GetStringSize(text, fontSize: px).X) * .5f);
        }
        else if (font.GetStringSize(text, fontSize: px).X > width)
        {
            int low = 0, high = text.Length;
            while (low < high)
            {
                int mid = (low + high + 1) / 2;
                if (font.GetStringSize(text[..mid] + "…", fontSize: px).X <= width) low = mid;
                else high = mid - 1;
            }
            text = text[..low] + "…";
        }
        float baseline = centerY + (font.GetAscent(px) - font.GetDescent(px)) * .5f;
        DrawString(font, new Vector2(x, baseline).Round(), text, HorizontalAlignment.Left, Size.X - x, px, ink);
    }

    private void DrawEvent(Vector2 p, Color tone)
    {
        var cool = new Color("a9d4fc");
        var warm = new Color("ffca76");
        var violet = new Color("d3baff");
        void Stroke(Color ink, params Vector2[] points)
        {
            for (int i = 0; i < points.Length; i++) points[i] += p;
            DrawPolyline(points, ink, 1.7f, true);
        }
        DrawCircle(p, 14, new Color("091b29"), true, -1, true);
        switch (_symbol)
        {
            case EventSymbol.Climate:
                for (int i = 0; i < 6; i++)
                {
                    var dir = Vector2.FromAngle(i * Mathf.Pi / 3);
                    DrawLine(p, p + dir * 10, cool, 1.6f, true);
                    Stroke(cool, dir * 5 + dir.Orthogonal() * 3, dir * 7, dir * 5 - dir.Orthogonal() * 3);
                }
                break;
            case EventSymbol.Action:
                Stroke(new("68e1cd"), new(0, -10), new(3, -3), new(10, 0), new(3, 3),
                    new(0, 10), new(-3, 3), new(-10, 0), new(-3, -3), new(0, -10));
                break;
            case EventSymbol.Livelihood:
                Stroke(warm, new(-10, -1), new(0, -8), new(10, -1));
                Stroke(warm, new(-7, -2), new(-7, 7), new(7, 7), new(7, -2));
                Stroke(warm, new(-3, 7), new(-3, 1), new(3, 1), new(3, 7));
                break;
            case EventSymbol.Movement:
                Stroke(tone, new(-9, 5), new(-3, -2), new(2, 3), new(9, -5));
                Stroke(tone, new(2, -5), new(9, -5), new(9, 2));
                break;
            case EventSymbol.Growth:
                var green = new Color("8ce3a6");
                Stroke(green, new(-1, 6), new(-5, 0), new(-2, -5), new(8, -9), new(7, 1), new(3, 5), new(-1, 6));
                Stroke(green, new(-7, 9), new(4, -4));
                break;
            case EventSymbol.Exchange:
                DrawCircle(p + Vector2.Left * 4, 6, warm, false, 1.7f, true);
                DrawCircle(p + Vector2.Right * 4, 6, cool, false, 1.7f, true);
                break;
            case EventSymbol.Orbital:
                DrawRect(new(p - new Vector2(3, 5), new(6, 10)), tone, false, 1.6f);
                DrawRect(new(p - new Vector2(10, 3), new(5, 6)), cool);
                DrawRect(new(p + new Vector2(5, -3), new(5, 6)), cool);
                Stroke(tone, new(0, -5), new(0, -10));
                break;
            case EventSymbol.Communication:
                DrawCircle(p, 2, violet, true, -1, true);
                for (int n = 0; n < 2; n++)
                for (int radius = 6; radius <= 10; radius += 4)
                    DrawArc(p, radius, n * Mathf.Pi - .86f, n * Mathf.Pi + .86f, 12, violet, 1.6f, true);
                break;
        }
    }
}
