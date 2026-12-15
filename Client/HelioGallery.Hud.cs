using Godot;
using System;

internal partial class HelioGallery
{
    private readonly Control _hud = new() { MouseFilter = MouseFilterEnum.Ignore };
    private readonly Button[] _tabs = new Button[6];
    private Button _back = null!, _pause = null!, _reset = null!, _front = null!, _rear = null!;
    private readonly Color _paper = new("eef5fb"), _mist = new("b3ccda"), _gold = new("ffd497"),
        _mint = new("8ce8d9"), _ink = new("07151e");
    private readonly StyleBoxFlat _quiet = Panel("0c202dda", "5383987c"),
        _hover = Panel("1e4554f7", "78d5d7c0"), _active = Panel("9de7d9", "aefff0");
    private readonly GradientTexture2D _shade = new() {
        Width = 2, Height = 128, FillFrom = Vector2.Zero, FillTo = Vector2.Down,
        Gradient = new Gradient { Colors = [new("020914fa"), new("02091400")] }
    };
    private static readonly string[] Names =
        ["单机采集器", "轨道弧", "戴森环", "稀疏戴森云", "密集戴森群", "整壳式戴森球"];
    private static readonly string[] Notes = [
        "钴蓝色集光面朝向恒星，桁架背后装有散热片和转送天线。",
        "首批集光板沿轨道排开，板间的空隙为检修作业留出空间。",
        "三排集光板组成环带，透过空位可以看见远侧的阵列。",
        "三组不同倾角的轨道先后掠过恒星，内圈转得更快。",
        "七层阵列绕同一颗恒星公转，亮色天线标出各段的转送节点。",
        "科幻构想。弧形壳板包围恒星，两极和未封闭的区段保留开口。"
    ];

    private static StyleBoxFlat Panel(string bg, string stroke)
    {
        var s = new StyleBoxFlat { BgColor = new(bg), BorderColor = new(stroke) };
        s.SetCornerRadiusAll(7);
        s.SetBorderWidthAll(1);
        return s;
    }

    private void MakeHud()
    {
        AddChild(_hud);
        _hud.Draw += DrawHud;
        Button Make(string label, Action action)
        {
            var button = new Button {
                Text = label, MouseDefaultCursorShape = CursorShape.PointingHand,
                FocusMode = FocusModeEnum.None, MouseFilter = MouseFilterEnum.Stop
            };
            button.Pressed += action;
            button.AddThemeFontSizeOverride("font_size", 15);
            button.AddThemeStyleboxOverride("normal", _quiet);
            button.AddThemeStyleboxOverride("hover", _hover);
            button.AddThemeStyleboxOverride("pressed", _active);
            button.AddThemeColorOverride("font_color", _paper);
            button.AddThemeColorOverride("font_hover_color", _paper);
            button.AddThemeColorOverride("font_pressed_color", _ink);
            _hud.AddChild(button);
            return button;
        }
        _back = Make("返回   Esc", ReturnToGame);
        _pause = Make("暂停公转", PauseMotion);
        _reset = Make("复位   Home", () => Select(Stage));
        _front = Make("受光面   F", () => Inspect(true));
        _rear = Make("背架   B", () => Inspect(false));
        for (int i = 0; i < _tabs.Length; i++)
        {
            int stage = i;
            _tabs[i] = Make($"{i+1}   {Names[i]}", () => Select(stage));
        }
    }

    private void Layout()
    {
        if (Stage < 0 || Size.X < 1 || Size.Y < 1) return;
        float scale = Math.Min(Size.X / 1170f, Size.Y / 720f);
        _hud.Scale = Vector2.One * scale;
        _hud.Size = Size / scale;
        float w = _hud.Size.X, h = _hud.Size.Y;
        void Place(Button control, float x, float y, float width, float height = 36)
        {
            control.Position = new(x, y);
            control.Size = new(width, height);
        }
        _pause.Text = _paused ? "继续公转" : "暂停公转";
        Place(_back, w-142, 24, 110);
        Place(_pause, w-246, 24, 94);
        Place(_reset, w-152, h-118, 120);
        Place(_rear, w-260, h-118, 98);
        Place(_front, w-380, h-118, 110);
        float step = (w-54)/6;
        for (int i = 0; i < _tabs.Length; i++)
        {
            var b = _tabs[i];
            b.AddThemeStyleboxOverride("normal", Stage == i ? _active : _quiet);
            b.AddThemeColorOverride("font_color", Stage == i ? _ink : _paper);
            Place(b, 32 + step*i, h-64, step-10, 42);
        }
        _hud.QueueRedraw();
    }

    private void DrawHud()
    {
        if (Stage < 0) return;
        float w = _hud.Size.X, h = _hud.Size.Y;
        void Text(string s, float x, float y, int size, Color color)
            => _hud.DrawString(GetThemeDefaultFont(), new(x, y), s,
                HorizontalAlignment.Left, -1, size, color);
        _hud.DrawTextureRect(_shade, new(0, 0, w, 120), false);
        _hud.DrawSetTransform(new(w, h), Mathf.Pi);
        _hud.DrawTextureRect(_shade, new(0, 0, w, 187), false);
        _hud.DrawSetTransform(Vector2.Zero);
        // Orbital diagram in the header, kept separate from the 3D exhibit.
        var emblem = new Vector2(51, 41);
        _hud.DrawCircle(emblem, 7, _gold, true, -1, true);
        _hud.DrawSetTransform(emblem, -.49f, new Vector2(1, .49f));
        _hud.DrawArc(Vector2.Zero, 20, .16f, 6.1f, 48, _mint, 1.65f, true);
        _hud.DrawSetTransform(Vector2.Zero);
        _hud.DrawCircle(emblem + new Vector2(17.5f, -9.5f), 2.4f, _mint, true, -1, true);
        Text("戴森工程", 84, 49, 23, _paper);
        Text("模型展示", 204, 47, 16, _mint);
        Text("不写入存档", 293, 47, 15, _mist);
        Text("拖动旋转     滚轮缩放     空格暂停     H 隐藏界面", w-631, 47, 15, _mist);
        string info = Stage == 5 ? $"{Instances} 块弧形壳板" : $"{Instances} 台采集器";
        Text(Names[Stage], 34, h-111, 25, _gold);
        Text(info, 52 + 25*Names[Stage].Length, h-112, 16, _mint);
        Text(Notes[Stage], 35, h-83, 16, _paper);
    }
}
