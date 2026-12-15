using System;
using System.Collections.Generic;
using Cosmos.Core.Sandbox;
using Godot;

namespace Cosmos.Client.Sandbox;

public sealed record PowerMeta(GodPower Power, int Category, string ShortName, string Title, string Tip, Color Accent, bool SciFi = false);

/// <summary>
/// Warm pixel fantasy + sci-fi hybrid Game UI:
/// beveled chestnut-wood trays, warm parchment cards, crisp 16x16 pixel icons,
/// floating tooltips, zero industrial SCADA clutter.
/// </summary>
public sealed partial class SandboxHud : Control
{
    public static readonly string[] CategoryNames = ["地形", "生态", "部落", "天象", "灾变", "奇迹"];
    public static readonly int[] BrushSizes = [1, 3, 6, 10];
    public static readonly float[] SpeedPresets = [1f, 2f, 4f, 8f];

    public static readonly PowerMeta[] Powers =
    [
        // 0: 地形
        new(GodPower.RaiseLand, 0, "造陆", "抬升陆地", "把海底抬升为海滩、草地与群山", new("7ce058")),
        new(GodPower.LowerLand, 0, "挖海", "下挖海洋", "挖低地表形成河道、湖泊与深海", new("4fb8ff")),
        new(GodPower.RaiseMountain, 0, "高山", "隆起山脉", "快速拔起雄伟山峰与雪顶", new("d4e2f5")),
        new(GodPower.PaintGrass, 0, "草原", "肥沃草原", "铺出湿润绿地，适合种林建村", new("72d650")),
        new(GodPower.PaintDesert, 0, "沙漠", "炽热沙漠", "升温干燥，刷出金黄沙丘", new("f5cf6e")),
        new(GodPower.PaintSnow, 0, "冰原", "极地冰原", "降下霜雪，冰封大地与海岸", new("a6ecff")),
        new(GodPower.PaintLava, 0, "岩浆", "倾倒岩浆", "滚烫岩浆流动焚林，遇水凝成黑曜石", new("ff7326")),
        new(GodPower.Demolish, 0, "铲除", "抹平铲除", "清理建筑、火山、矿脉与火焰", new("ff6b5e")),
        // 1: 生态
        new(GodPower.PlantForest, 1, "种林", "播撒森林", "立刻生长葱郁树林，为部落供木", new("55c952")),
        new(GodPower.SprinkleOre, 1, "矿脉", "埋藏矿脉", "撒下石料、铁矿、金矿与能量水晶", new("ffd64f")),
        new(GodPower.SpawnHerbivore, 1, "鹿群", "投放鹿群", "在草林间成群觅食的温顺草食兽", new("d9985b")),
        new(GodPower.SpawnPredator, 1, "狼群", "投放狼群", "追猎鹿群的荒原掠食者", new("a8b2c4")),
        // 2: 部落
        new(GodPower.SpawnTribe, 2, "部落", "投放人类部落", "在任意陆地燃起篝火建立新部落，自主建城拓疆", new("ffae42")),
        new(GodPower.SpawnSettlers, 2, "移民", "增派居民", "向部落或荒野投放新一批人类小人", new("61c2ff")),
        new(GodPower.BlessUnit, 2, "神佑", "神佑赐福", "金光治愈伤病瘟疫，赋予单位强壮与光环", new("ffe463")),
        // 3: 天象
        new(GodPower.RainCloud, 3, "雨云", "召唤雨云", "生成随风飘移的积雨云，灭火、冷却岩浆、润土", new("66ccff")),
        new(GodPower.HeatWave, 3, "热浪", "炙热热浪", "蒸发水分与冰雪，烤干草地", new("ff8b38")),
        new(GodPower.ColdSnap, 3, "寒潮", "极寒霜冻", "瞬间冰冻水面与大地，扑灭火焰", new("80e8ff")),
        new(GodPower.FertileBloom, 3, "复苏", "万物复苏", "净化焦土、陨石坑与瘟疫，瞬间重焕生机", new("ff8ac4")),
        // 4: 灾变
        new(GodPower.Lightning, 4, "闪电", "精准闪电", "瞬间天雷劈落：引燃森林、重创单位、融沙成晶", new("fff266")),
        new(GodPower.Meteor, 4, "陨石", "召唤陨石", "天降火球轰击大地，炸出深凹环形陨石坑", new("ff6529")),
        new(GodPower.Volcano, 4, "火山", "激活火山", "隆起周期性喷发熔岩流的活火山", new("ff4c24")),
        new(GodPower.Wildfire, 4, "野火", "纵火焚野", "点燃顺风蔓延的熊熊大火，烧毁林木与村舍", new("ff832b")),
        new(GodPower.Plague, 4, "瘟疫", "撒播瘟疫", "释放传染性紫雾孢子（可用雨云/神佑净化）", new("c16eff")),
        // 5: 奇迹
        new(GodPower.InspireSpark, 5, "启示", "科技火花", "降下星辉启示，大幅推进部落时代演进", new("5ce8ff"), SciFi: true),
        new(GodPower.TimeQuake, 5, "震波", "引力震荡", "向四周释放冲击波掀飞单位并震荡地貌", new("8c9eff"), SciFi: true),
    ];

    public static PowerMeta GetMeta(GodPower power)
    {
        foreach (var p in Powers)
            if (p.Power == power) return p;
        return Powers[0];
    }

    // Warm Pixel Fantasy + Sci-Fi Palette
    private static readonly Color WoodDark = new("2b190e");
    private static readonly Color WoodBody = new("4d311ff2");
    private static readonly Color WoodSlot = new("66422b");
    private static readonly Color WoodHi = new("9e6e46");
    private static readonly Color WoodLow = new("301c10");
    private static readonly Color GoldRim = new("ffd75c");
    private static readonly Color GoldCream = new("fff4cc");
    private static readonly Color Parchment = new("f5e5c4f6");
    private static readonly Color ParchmentRim = new("875c34");
    private static readonly Color InkDark = new("2c1a0e");
    private static readonly Color InkSoft = new("6e4a2d");
    private static readonly Color CreamText = new("fff4dc");
    private static readonly Color MutedCream = new("d8be98");
    private static readonly Color SciRim = new("5de8ff");
    private static readonly Color SciBody = new("1d324cf2");

    private readonly List<(Rect2 Rect, string Id, string Tip)> _hits = new(64);
    private Vector2 _mouse = new(-100, -100);
    private string _hoverId = "";
    private string _hoverTip = "";
    private float _toastLife;
    private string _toastText = "";
    private bool _toastSciFi;

    public Font? UiFont { get; set; }
    public SandboxWorld? World { get; set; }
    public SandboxWorldView? WorldView { get; set; }
    public Func<Vector2, Vector2>? WorldToScreen { get; set; }
    public int ActiveCategory { get; set; }

    public override void _Ready()
    {
        TextureFilter = TextureFilterEnum.Nearest;
    }
    public GodPower SelectedPower { get; set; } = GodPower.RaiseLand;
    public int BrushSizeIndex { get; set; } = 1;
    public bool InspectMode { get; set; }
    public bool ShowWelcome { get; set; } = true;
    public bool ShowGeneratorPopup { get; set; }
    public bool ShowTerritory { get; set; } = true;
    public bool DayNight { get; set; }
    public bool HideChrome { get; set; }
    public SandboxSettlement? InspectedSettlement { get; set; }
    public SandboxUnit? InspectedUnit { get; set; }
    public bool CameraFollowingUnit { get; set; }

    public Action<string>? OnAction { get; set; }

    public bool IsPointerOverUi(Vector2 pos)
    {
        if (HideChrome) return false;
        foreach (var h in _hits)
            if (h.Rect.HasPoint(pos)) return true;
        return false;
    }

    public void Toast(string text, bool sciFi = false, float duration = 2.6f)
    {
        _toastText = text;
        _toastSciFi = sciFi;
        _toastLife = duration;
        QueueRedraw();
    }

    public void Tick(float dt)
    {
        if (_toastLife > 0f)
        {
            _toastLife = Math.Max(0f, _toastLife - dt);
        }
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseMotion mm)
        {
            _mouse = mm.Position;
            UpdateHover();
            QueueRedraw();
            return;
        }

        if (@event is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
        {
            _mouse = mb.Position;
            UpdateHover();
            if (!string.IsNullOrEmpty(_hoverId))
            {
                if (_hoverId != "block") OnAction?.Invoke(_hoverId);
                AcceptEvent();
                QueueRedraw();
            }
        }
    }

    public void TrackPointer(Vector2 pos)
    {
        _mouse = pos;
        UpdateHover();
    }

    public bool TryClickAt(Vector2 pos)
    {
        _mouse = pos;
        UpdateHover();
        if (string.IsNullOrEmpty(_hoverId)) return false;
        if (_hoverId != "block") OnAction?.Invoke(_hoverId);
        QueueRedraw();
        return true;
    }

    private void UpdateHover()
    {
        _hoverId = "";
        _hoverTip = "";
        for (int i = _hits.Count - 1; i >= 0; i--)
        {
            if (_hits[i].Rect.HasPoint(_mouse))
            {
                _hoverId = _hits[i].Id;
                _hoverTip = _hits[i].Tip;
                return;
            }
        }
    }

    public override void _Draw()
    {
        _hits.Clear();
        if (World == null || UiFont == null) return;
        if (HideChrome)
        {
            DrawMiniHint();
            return;
        }

        float w = Size.X, h = Size.Y;
        DrawWorldOverlays(w, h);
        DrawTopLeftStatus();
        DrawTopRightControls(w);
        DrawInspectCard(w);
        if (ShowGeneratorPopup) DrawGeneratorModal(w, h);
        DrawBottomDock(w, h);
        if (ShowWelcome) DrawWelcomeBanner(w);
        DrawToast(w, h);
        DrawHoverTooltip(w);
    }

    private void DrawMiniHint()
    {
        var r = new Rect2(Size.X * 0.5f - 110, 14, 220, 32);
        DrawWoodPanel(r, false);
        DrawTextCentered("按 Tab 恢复工具栏", r, 13, CreamText);
    }

    private void DrawWorldOverlays(float w, float h)
    {
        if (WorldToScreen == null || World == null) return;
        const float sub = SandboxTerrain.Sub;

        // Crisp screen-space tribe banners (never blurry at any zoom!)
        foreach (var s in World.Settlements)
        {
            if (!s.Alive) continue;
            var worldPos = new Vector2((s.CenterX + 0.5f) * sub, (s.CenterY + 0.5f) * sub - 11f);
            var sp = WorldToScreen(worldPos);
            if (sp.X < -80 || sp.X > w + 80 || sp.Y < 56 || sp.Y > h - 115) continue;

            var col = SandboxWorldView.FromRgba(s.ColorRgba);
            bool selected = InspectedSettlement != null && InspectedSettlement.Id == s.Id;
            string eraMark = s.Era switch { 0 => "部落", 1 => "村落", _ => "城邦" };
            string tag = $"{s.Name} · {s.Population}人";
            var ts = UiFont!.GetStringSize(tag, HorizontalAlignment.Left, -1, 13);
            var box = new Rect2(sp.X - ts.X * 0.5f - 14f, sp.Y - 22f, ts.X + 28f, 24f);

            // Warm pixel banner with crisp flag ribbon
            DrawRect(new Rect2(box.Position + new Vector2(0, 2), box.Size), new Color(0.05f, 0.03f, 0.01f, 0.55f));
            DrawRect(box, new Color(0.22f, 0.14f, 0.09f, 0.90f));
            DrawRect(new Rect2(box.Position.X + 3f, box.Position.Y + 3f, 7f, box.Size.Y - 6f), col);
            DrawRect(box, selected ? GoldRim : WoodDark, false, selected ? 2f : 1.4f);
            DrawTextLeft(tag, box.Position.X + 15f, box.Position.Y + 17f, 13, selected ? GoldCream : CreamText);
            _ = eraMark;
        }

        // Crisp screen-space floating event popups (offset above banners so zero overlap!)
        if (WorldView == null) return;
        foreach (var pop in WorldView.ActivePops)
        {
            var sp = WorldToScreen(pop.WorldPos) + new Vector2(0, -34f);
            if (sp.X < -100 || sp.X > w + 100 || sp.Y < 40 || sp.Y > h - 100) continue;
            var ts = UiFont!.GetStringSize(pop.Text, HorizontalAlignment.Left, -1, 15);
            var pos = new Vector2(sp.X - ts.X * 0.5f, sp.Y);
            DrawStringOutline(UiFont, pos, pop.Text, HorizontalAlignment.Left, -1, 15, 4, new Color(0.12f, 0.07f, 0.03f, pop.Alpha));
            DrawString(UiFont, pos, pop.Text, HorizontalAlignment.Left, -1, 15, new Color(pop.Col.R, pop.Col.G, pop.Col.B, pop.Alpha));
        }
    }

    private void DrawTopLeftStatus()
    {
        var stats = World!.GetStats();
        var box = new Rect2(16, 14, 344, 46);
        DrawWoodPanel(box, false);
        _hits.Add((box, "block", ""));

        // Crown emblem + Year + compact lively counters
        var icon = SandboxIcons.ForAction("crown");
        DrawTextureRect(icon, new Rect2(box.Position.X + 10, box.Position.Y + 9, 28, 28), false);
        DrawTextLeft($"第 {stats.Year} 年", box.Position.X + 44, box.Position.Y + 29, 17, GoldRim);

        // Compact pill dividers
        float x = box.Position.X + 126;
        DrawStatChip(x, box.Position.Y + 10, "部落", stats.ActiveTribes.ToString(), new Color("ffbd59"));
        DrawStatChip(x + 68, box.Position.Y + 10, "人口", stats.TotalHumans.ToString(), new Color("7ce0ff"));
        DrawStatChip(x + 140, box.Position.Y + 10, "建筑", stats.TotalBuildings.ToString(), new Color("96e86b"));
    }

    private void DrawStatChip(float x, float y, string label, string val, Color accent)
    {
        var r = new Rect2(x, y, 62, 26);
        DrawRect(r, new Color(0.16f, 0.09f, 0.05f, 0.85f));
        DrawRect(r, WoodHi * new Color(1, 1, 1, 0.35f), false, 1f);
        DrawTextLeft(label, x + 5, y + 17, 11, MutedCream);
        DrawTextRight(val, x + 57, y + 18, 13, accent);
    }

    private void DrawTopRightControls(float w)
    {
        // Speed + Play/Pause cluster
        float speedW = 224;
        var speedBox = new Rect2(w - speedW - 16, 14, speedW, 46);
        DrawWoodPanel(speedBox, false);
        _hits.Add((speedBox, "block", ""));

        var playRect = new Rect2(speedBox.Position.X + 8, speedBox.Position.Y + 7, 36, 32);
        DrawIconButton(playRect, "act:pause", SandboxIcons.ForAction(World!.Paused ? "play" : "pause"),
            World.Paused ? "继续时间 (空格)" : "暂停时间 (空格)", World.Paused);

        for (int i = 0; i < SpeedPresets.Length; i++)
        {
            float sx = speedBox.Position.X + 50 + i * 42;
            var sr = new Rect2(sx, speedBox.Position.Y + 7, 38, 32);
            bool active = !World.Paused && MathF.Abs(World.TimeScale - SpeedPresets[i]) < 0.1f;
            DrawTextButton(sr, "spd:" + i, $"{(int)SpeedPresets[i]}×", $"切换 {SpeedPresets[i]:0} 倍模拟速度 ({i + 1})", active);
        }

        // Utility buttons to the left of speed bar
        float ux = speedBox.Position.X - 246;
        var utilBox = new Rect2(ux, 14, 236, 46);
        DrawWoodPanel(utilBox, false);
        _hits.Add((utilBox, "block", ""));

        DrawIconButton(new Rect2(ux + 8, 21, 38, 32), "act:inspect", SandboxIcons.ForAction("inspect"),
            "观察点选模式：点击部落或小人查看详情 (Esc)", InspectMode);
        DrawIconButton(new Rect2(ux + 52, 21, 38, 32), "act:territory", SandboxIcons.ForAction("crown"),
            ShowTerritory ? "隐藏部落疆界" : "显示部落疆界", ShowTerritory);
        DrawIconButton(new Rect2(ux + 96, 21, 38, 32), "act:daynight", SandboxIcons.ForAction("day"),
            DayNight ? "切换为恒定明亮白昼" : "开启昼夜交替光照", DayNight);
        DrawIconButton(new Rect2(ux + 140, 21, 38, 32), "act:gen", SandboxIcons.ForAction("random"),
            "创建新星球 / 选择地形模板 (R 快速随机)", ShowGeneratorPopup);
        DrawIconButton(new Rect2(ux + 184, 21, 44, 32), "act:space", SandboxIcons.ForAction("space"),
            "3D 星系视角（阶段三将接入自由星系创世与太空文明）", false, sciFi: true);
    }

    private void DrawBottomDock(float w, float h)
    {
        // Filter tools in current category
        var list = new List<PowerMeta>(10);
        foreach (var p in Powers)
            if (p.Category == ActiveCategory) list.Add(p);

        int toolCount = list.Count;
        float btnW = 58, btnH = 62, gap = 7;
        float brushBlockW = 112;
        float trayW = Math.Max(480f, brushBlockW + toolCount * (btnW + gap) + 28f);
        float trayH = 82f;
        float trayX = (w - trayW) * 0.5f;
        float trayY = h - trayH - 14f;

        // Top category tabs sitting cleanly atop the wood dock
        float tabW = 78f, tabH = 34f, tabGap = 6f;
        float tabsTotalW = CategoryNames.Length * (tabW + tabGap) - tabGap;
        float tabStartX = (w - tabsTotalW) * 0.5f;
        float tabY = trayY - tabH + 4f;

        for (int c = 0; c < CategoryNames.Length; c++)
        {
            bool active = c == ActiveCategory;
            bool sciTab = c == 5;
            var tr = new Rect2(tabStartX + c * (tabW + tabGap), active ? tabY - 4f : tabY, tabW, active ? tabH + 5f : tabH);
            DrawTabButton(tr, "cat:" + c, CategoryNames[c], SandboxIcons.ForCategory(c), active, sciTab);
        }

        // Main Wood Dock Tray
        var tray = new Rect2(trayX, trayY, trayW, trayH);
        DrawWoodPanel(tray, ActiveCategory == 5);
        _hits.Add((tray, "block", ""));

        // Brush Size 2x2 selector on left
        var brushBox = new Rect2(trayX + 10, trayY + 10, 92, 62);
        DrawRect(brushBox, new Color(0.16f, 0.09f, 0.05f, 0.72f));
        DrawRect(brushBox, WoodHi * new Color(1, 1, 1, 0.35f), false, 1f);
        DrawTextCentered("画笔大小", new Rect2(brushBox.Position.X, brushBox.Position.Y + 2, brushBox.Size.X, 16), 11, MutedCream);

        for (int i = 0; i < BrushSizes.Length; i++)
        {
            var br = new Rect2(brushBox.Position.X + 6 + i * 21, brushBox.Position.Y + 22, 19, 34);
            bool active = i == BrushSizeIndex;
            bool hover = br.HasPoint(_mouse);
            DrawRect(br, active ? new Color("8c5d26") : hover ? WoodSlot : new Color("3c2416"));
            DrawRect(br, active ? GoldRim : WoodDark, false, active ? 1.5f : 1f);
            float dotR = 2.4f + i * 1.65f;
            DrawCircle(br.GetCenter(), dotR, active ? GoldCream : MutedCream);
            _hits.Add((br, "brush:" + i, $"画笔半径 {BrushSizes[i]} 格（快捷键 [ / ]）"));
        }

        // Tool Icon Slots
        float startX = trayX + brushBlockW + 8f;
        for (int i = 0; i < list.Count; i++)
        {
            var meta = list[i];
            bool selected = !InspectMode && SelectedPower == meta.Power;
            float lift = selected ? -4f : 0f;
            var r = new Rect2(startX + i * (btnW + gap), trayY + 10 + lift, btnW, btnH);
            bool hover = r.HasPoint(_mouse);

            Color bg = meta.SciFi
                ? (selected ? new Color("2a5678") : hover ? new Color("24415e") : new Color("182c42"))
                : (selected ? new Color("7d5328") : hover ? new Color("6e492e") : WoodSlot);

            // Drop shadow
            DrawRect(new Rect2(r.Position + new Vector2(0, 3), r.Size), new Color(0.08f, 0.04f, 0.02f, 0.6f));
            // Beveled slot body
            DrawRect(r, bg);
            // Inner top highlight
            DrawLine(r.Position + new Vector2(2, 2), r.Position + new Vector2(r.Size.X - 2, 2),
                selected ? GoldCream : (meta.SciFi ? SciRim * new Color(1, 1, 1, 0.55f) : WoodHi), 1.5f);
            // Outer border
            DrawRect(r, selected ? (meta.SciFi ? SciRim : GoldRim) : WoodDark, false, selected ? 2.2f : 1.5f);

            // Crisp 32x32 pixel icon (2x scale of 16x16 nearest!)
            var icon = SandboxIcons.ForPower(meta.Power);
            DrawTextureRect(icon, new Rect2(r.Position.X + (btnW - 32) * 0.5f, r.Position.Y + 6, 32, 32), false);

            // Short crisp label
            DrawTextCentered(meta.ShortName, new Rect2(r.Position.X, r.Position.Y + 41, btnW, 18), 12,
                selected ? GoldCream : CreamText);

            _hits.Add((r, "pwr:" + (int)meta.Power, $"{meta.Title} — {meta.Tip}"));
        }
    }

    private void DrawWelcomeBanner(float w)
    {
        float bw = 540, bh = 136;
        var r = new Rect2((w - bw) * 0.5f, 76, bw, bh);
        DrawParchmentCard(r);
        _hits.Add((r, "block", ""));

        DrawTextCentered("宇宙天体模拟器 · 创世画布", new Rect2(r.Position.X, r.Position.Y + 10, bw, 30), 22, InkDark);
        DrawTextCentered("左键按住直接涂抹地形、召唤天灾与部落 · 右键拖动镜头 · 滚轮缩放",
            new Rect2(r.Position.X, r.Position.Y + 42, bw, 22), 13, InkSoft);

        string[] tNames = ["双大陆", "热带群岛", "超级大陆", "星环世界", "纯海空白"];
        float tw = 88, tgap = 8;
        float tx0 = r.Position.X + (bw - (tNames.Length * (tw + tgap) - tgap)) * 0.5f;
        for (int i = 0; i < tNames.Length; i++)
        {
            var tr = new Rect2(tx0 + i * (tw + tgap), r.Position.Y + 68, tw, 26);
            bool active = (int)World!.Template == i;
            DrawTextButton(tr, "tpl:" + i, tNames[i], $"生成「{tNames[i]}」地貌", active);
        }

        var goRect = new Rect2(r.Position.X + (bw - 170) * 0.5f, r.Position.Y + 100, 170, 28);
        DrawGoldCta(goRect, "act:start", "开始创世！");
    }

    private void DrawGeneratorModal(float w, float h)
    {
        float mw = 350, mh = 250;
        var r = new Rect2((w - mw) * 0.5f, (h - mh) * 0.5f - 20, mw, mh);
        DrawParchmentCard(r);
        _hits.Add((r, "block", ""));

        DrawTextLeft("重塑新星球", r.Position.X + 18, r.Position.Y + 30, 19, InkDark);
        DrawTextButton(new Rect2(r.End.X - 36, r.Position.Y + 10, 26, 26), "act:closegen", "×", "关闭", false);

        string[] names = ["双大陆（推荐）", "热带群岛", "超级大陆", "星环世界", "纯海空白画布"];
        for (int i = 0; i < names.Length; i++)
        {
            var br = new Rect2(r.Position.X + 18, r.Position.Y + 48 + i * 36, mw - 36, 30);
            DrawTextButton(br, "gen:" + i, names[i], $"用随机新种子生成「{names[i]}」", (int)World!.Template == i);
        }
    }

    private void DrawInspectCard(float w)
    {
        if (InspectedSettlement == null && InspectedUnit == null) return;
        float cw = 258, ch = InspectedUnit != null ? 154 : 182;
        var r = new Rect2(w - cw - 16, 72, cw, ch);
        DrawParchmentCard(r);
        _hits.Add((r, "block", ""));

        DrawTextButton(new Rect2(r.End.X - 32, r.Position.Y + 8, 24, 24), "act:closecard", "×", "关闭卡片", false);

        if (InspectedUnit is { Alive: true } u)
        {
            string kind = u.Kind switch { UnitKind.Human => "人类居民", UnitKind.Deer => "林间鹿", _ => "荒原狼" };
            DrawTextLeft($"{u.Name} · {kind}", r.Position.X + 14, r.Position.Y + 28, 16, InkDark);

            // HP bar
            float hpPct = Math.Clamp(u.Hp / Math.Max(1f, u.MaxHp), 0f, 1f);
            var bar = new Rect2(r.Position.X + 14, r.Position.Y + 42, cw - 28, 12);
            DrawRect(bar, new Color("472e1c"));
            DrawRect(new Rect2(bar.Position.X + 1, bar.Position.Y + 1, (bar.Size.X - 2) * hpPct, bar.Size.Y - 2),
                hpPct > 0.4f ? new Color("5ec94f") : new Color("e84a3c"));

            string taskStr = u.Task switch
            {
                UnitTask.GatherWood => "伐木采材",
                UnitTask.GatherFood => "耕作觅食",
                UnitTask.GatherOre => "开采矿石",
                UnitTask.Build => "修建营地",
                UnitTask.Flee => "惊慌逃离危险！",
                UnitTask.Hunt => "追踪猎物",
                UnitTask.Extinguish => "紧急扑救山火",
                UnitTask.Wander => "四处巡游",
                _ => "休整中"
            };
            DrawTextLeft($"当前行动：{taskStr}", r.Position.X + 14, r.Position.Y + 74, 13, InkSoft);
            string tags = (u.Blessed ? "[神佑] " : "") + (u.Infected ? "[染疫] " : "") + (u.Burning ? "[着火] " : "");
            DrawTextLeft(string.IsNullOrEmpty(tags) ? "状态：健康" : "状态：" + tags, r.Position.X + 14, r.Position.Y + 96, 13,
                u.Infected || u.Burning ? new Color("b82c2c") : new Color("357830"));

            DrawGoldCta(new Rect2(r.Position.X + 14, r.Position.Y + 114, cw - 28, 28), "act:follow",
                CameraFollowingUnit ? "停止镜头跟随" : "镜头跟随此单位");
        }
        else if (InspectedSettlement is { Alive: true } s)
        {
            var flagCol = SandboxWorldView.FromRgba(s.ColorRgba);
            DrawRect(new Rect2(r.Position.X + 14, r.Position.Y + 12, 16, 20), WoodDark);
            DrawRect(new Rect2(r.Position.X + 16, r.Position.Y + 14, 12, 16), flagCol);
            DrawTextLeft(s.Name, r.Position.X + 38, r.Position.Y + 28, 17, InkDark);

            string era = s.Era switch { 0 => "原始部落", 1 => "农耕村落", _ => "古典城邦" };
            DrawTextLeft($"时代：{era}   ·   疆域 {s.TerritoryTiles} 格", r.Position.X + 14, r.Position.Y + 52, 13, InkSoft);

            DrawTextLeft($"人口：{s.Population} 人", r.Position.X + 14, r.Position.Y + 76, 14, InkDark);
            DrawTextLeft($"粮食：{s.Food}   木材：{s.Wood}", r.Position.X + 14, r.Position.Y + 98, 13, InkSoft);
            DrawTextLeft($"石矿：{s.Stone + s.Ore}   科技：{s.TechProgress}", r.Position.X + 14, r.Position.Y + 118, 13, InkSoft);

            // Tech progress bar
            var tbar = new Rect2(r.Position.X + 14, r.Position.Y + 128, cw - 28, 8);
            DrawRect(tbar, new Color("472e1c"));
            float tp = Math.Clamp((s.TechProgress % 100) / 100f, 0f, 1f);
            DrawRect(new Rect2(tbar.Position.X + 1, tbar.Position.Y + 1, (tbar.Size.X - 2) * tp, tbar.Size.Y - 2), SciRim);

            DrawGoldCta(new Rect2(r.Position.X + 14, r.Position.Y + 144, cw - 28, 28), "act:centertribe", "居中查看此部落");
        }
    }

    private void DrawToast(float w, float h)
    {
        if (_toastLife <= 0f || string.IsNullOrEmpty(_toastText)) return;
        float a = Math.Clamp(_toastLife / 0.45f, 0f, 1f);
        var ts = UiFont!.GetStringSize(_toastText, HorizontalAlignment.Left, -1, 14);
        float pw = ts.X + 32f;
        var r = new Rect2((w - pw) * 0.5f, h - 152, pw, 30);
        Color bg = _toastSciFi ? SciBody : WoodBody;
        Color rim = _toastSciFi ? SciRim : GoldRim;
        DrawRect(r, new Color(bg.R, bg.G, bg.B, bg.A * a));
        DrawRect(r, new Color(rim.R, rim.G, rim.B, a), false, 1.8f);
        DrawTextCentered(_toastText, r, 14, new Color(CreamText.R, CreamText.G, CreamText.B, a));
    }

    private void DrawHoverTooltip(float w)
    {
        if (string.IsNullOrEmpty(_hoverTip)) return;
        var ts = UiFont!.GetStringSize(_hoverTip, HorizontalAlignment.Left, -1, 13);
        float tw = ts.X + 24f;
        float tx = Math.Clamp(_mouse.X - tw * 0.5f, 12f, w - tw - 12f);
        float ty = _mouse.Y > 120 ? _mouse.Y - 40f : _mouse.Y + 26f;
        var r = new Rect2(tx, ty, tw, 28f);
        DrawParchmentCard(r, compact: true);
        DrawTextCentered(_hoverTip, r, 13, InkDark);
    }

    // --- Reusable Warm Pixel Game UI Drawing Helpers ---

    private void DrawWoodPanel(Rect2 r, bool sciFi)
    {
        DrawRect(new Rect2(r.Position + new Vector2(0, 4), r.Size), new Color(0.06f, 0.03f, 0.01f, 0.55f));
        DrawRect(r, sciFi ? SciBody : WoodBody);
        DrawLine(r.Position + new Vector2(2, 2), r.Position + new Vector2(r.Size.X - 2, 2), sciFi ? SciRim * new Color(1, 1, 1, 0.45f) : WoodHi, 2f);
        DrawLine(r.Position + new Vector2(2, r.Size.Y - 2), r.End - new Vector2(2, 2), WoodLow, 2f);
        DrawRect(r, sciFi ? SciRim : WoodDark, false, 2f);
    }

    private void DrawParchmentCard(Rect2 r, bool compact = false)
    {
        DrawRect(new Rect2(r.Position + new Vector2(0, compact ? 2 : 4), r.Size), new Color(0.08f, 0.04f, 0.02f, 0.48f));
        DrawRect(r, Parchment);
        DrawRect(r.Grow(-2), ParchmentRim, false, 1.2f);
        DrawRect(r, WoodDark, false, 2f);
    }

    private void DrawTabButton(Rect2 r, string id, string label, ImageTexture icon, bool active, bool sciFi)
    {
        bool hover = r.HasPoint(_mouse);
        Color bg = sciFi
            ? (active ? new Color("254d70") : hover ? new Color("1f3c57") : new Color("15283d"))
            : (active ? new Color("6b4528") : hover ? new Color("5c3a22") : new Color("3f2618"));
        DrawRect(r, bg);
        DrawLine(r.Position + new Vector2(2, 2), r.Position + new Vector2(r.Size.X - 2, 2),
            active ? (sciFi ? SciRim : GoldCream) : WoodHi, 1.5f);
        DrawRect(r, active ? (sciFi ? SciRim : GoldRim) : WoodDark, false, active ? 2f : 1.5f);

        DrawTextureRect(icon, new Rect2(r.Position.X + 7, r.Position.Y + (r.Size.Y - 20) * 0.5f, 20, 20), false);
        DrawTextLeft(label, r.Position.X + 31, r.Position.Y + r.Size.Y * 0.5f + 5, 13, active ? GoldCream : MutedCream);
        _hits.Add((r, id, $"切换到「{label}」工具栏"));
    }

    private void DrawIconButton(Rect2 r, string id, ImageTexture icon, string tip, bool active, bool sciFi = false)
    {
        bool hover = r.HasPoint(_mouse);
        Color bg = sciFi
            ? (hover ? new Color("28587d") : new Color("1b3d5c"))
            : (active ? new Color("855829") : hover ? new Color("734d31") : WoodSlot);
        DrawRect(r, bg);
        DrawRect(r, active ? GoldRim : (sciFi ? SciRim : WoodDark), false, active || sciFi ? 1.8f : 1.3f);
        float sz = 22f;
        DrawTextureRect(icon, new Rect2(r.Position.X + (r.Size.X - sz) * 0.5f, r.Position.Y + (r.Size.Y - sz) * 0.5f, sz, sz), false);
        _hits.Add((r, id, tip));
    }

    private void DrawTextButton(Rect2 r, string id, string label, string tip, bool active)
    {
        bool hover = r.HasPoint(_mouse);
        DrawRect(r, active ? new Color("875928") : hover ? new Color("704b30") : WoodSlot);
        DrawRect(r, active ? GoldRim : WoodDark, false, active ? 1.8f : 1.3f);
        DrawTextCentered(label, r, 13, active ? GoldCream : CreamText);
        _hits.Add((r, id, tip));
    }

    private void DrawGoldCta(Rect2 r, string id, string label)
    {
        bool hover = r.HasPoint(_mouse);
        DrawRect(r, hover ? new Color("ffe170") : new Color("f0ba41"));
        DrawLine(r.Position + new Vector2(2, 2), r.Position + new Vector2(r.Size.X - 2, 2), GoldCream, 1.5f);
        DrawRect(r, WoodDark, false, 2f);
        DrawTextCentered(label, r, 14, InkDark);
        _hits.Add((r, id, ""));
    }

    private void DrawTextLeft(string s, float x, float y, int size, Color col) =>
        DrawString(UiFont!, new Vector2(x, y), s, HorizontalAlignment.Left, -1, size, col);

    private void DrawTextRight(string s, float rightX, float y, int size, Color col)
    {
        var w = UiFont!.GetStringSize(s, HorizontalAlignment.Left, -1, size).X;
        DrawString(UiFont!, new Vector2(rightX - w, y), s, HorizontalAlignment.Left, -1, size, col);
    }

    private void DrawTextCentered(string s, Rect2 box, int size, Color col)
    {
        var sz = UiFont!.GetStringSize(s, HorizontalAlignment.Left, -1, size);
        float x = box.Position.X + (box.Size.X - sz.X) * 0.5f;
        float y = box.Position.Y + (box.Size.Y + UiFont.GetAscent(size) - UiFont.GetDescent(size)) * 0.5f;
        DrawString(UiFont!, new Vector2(x, y), s, HorizontalAlignment.Left, -1, size, col);
    }
}
