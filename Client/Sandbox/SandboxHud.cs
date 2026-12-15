using System;
using System.Collections.Generic;
using System.Linq;
using Cosmos.Core.Sandbox;
using Godot;

namespace Cosmos.Client.Sandbox;

public sealed record PowerMeta(GodPower Power, int Category, string ShortName, string Title, string Tip, Color Accent, bool SciFi = false);

/// <summary>
/// Phase 2 Warm Pixel Fantasy + Sci-Fi Game UI:
/// 36 instant god powers across 6 categories, Kingdom & War Leaderboard scroll,
/// live global event announcement ribbon, upgraded Kingdom/Unit parchment inspect cards
/// with 8 Eras, 6 Ascension badges, and direct diplomacy controls.
/// </summary>
public sealed partial class SandboxHud : Control
{
    public static readonly string[] CategoryNames = ["地形", "生态", "王国", "天象", "灾变", "奇迹"];
    public static readonly string[] EraNames = ["原始部落", "农耕村落", "古典城邦", "中世纪王国", "工业帝国", "现代联邦", "未来巨城", "太空纪元"];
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
        new(GodPower.PlantForest, 1, "种林", "播撒森林", "立刻生长葱郁树林，为王国供木", new("55c952")),
        new(GodPower.SprinkleOre, 1, "矿脉", "埋藏矿脉", "撒下石料、铁矿、金矿与能量水晶", new("ffd64f")),
        new(GodPower.SpawnHerbivore, 1, "鹿群", "投放鹿群", "在草林间成群觅食的温顺草食兽", new("d9985b")),
        new(GodPower.SpawnPredator, 1, "狼群", "投放狼群", "追猎鹿群的荒原掠食者", new("a8b2c4")),
        // 2: 王国（建国 / 战争 / 叛乱 / 狂暴）
        new(GodPower.SpawnTribe, 2, "建国", "投放部落建国", "在任意陆地建立全新独立王国，自主扩张征战", new("ffae42")),
        new(GodPower.SpawnSettlers, 2, "移民", "增派居民", "向附近城池投放新一批拓荒居民", new("61c2ff")),
        new(GodPower.SpawnArmy, 2, "军团", "空降军团", "为附近王国瞬间征召一队精锐兵团或飞升特种兵", new("ffd659")),
        new(GodPower.BlessUnit, 2, "神佑", "神佑赐福", "金光治愈伤病瘟疫，赋予单位强壮与光环", new("ffe463")),
        new(GodPower.TriggerWar, 2, "宣战", "挑拨战争", "令附近王国立刻向邻国宣战，爆发陆海大战！", new("ff5247")),
        new(GodPower.EnforcePeace, 2, "停火", "强制和平", "降下白鸽和平光环，终止附近王国的一切战火", new("7cf59b")),
        new(GodPower.InciteRebellion, 2, "叛乱", "煽动叛乱", "点燃城池独立革命，分裂出敌对新王国爆发内战！", new("ff7b2e")),
        new(GodPower.RageCurse, 2, "狂暴", "狂暴诅咒", "令范围内单位双眼通红、战力暴涨且见人就打！", new("e83535")),
        // 3: 天象
        new(GodPower.RainCloud, 3, "雨云", "召唤雨云", "生成随风飘移的积雨云，灭火、冷却岩浆、润土", new("66ccff")),
        new(GodPower.HeatWave, 3, "热浪", "炙热热浪", "蒸发水分与冰雪，烤干草地", new("ff8b38")),
        new(GodPower.ColdSnap, 3, "寒潮", "极寒霜冻", "瞬间冰冻水面与大地，扑灭火焰", new("80e8ff")),
        new(GodPower.FertileBloom, 3, "复苏", "万物复苏", "净化焦土、陨石坑与瘟疫，瞬间重焕生机", new("ff8ac4")),
        // 4: 灾变
        new(GodPower.Lightning, 4, "闪电", "精准闪电", "瞬间天雷劈落：引燃森林、重创单位、融沙成晶", new("fff266")),
        new(GodPower.Meteor, 4, "陨石", "召唤陨石", "天降火球轰击大地，炸出深凹环形陨石坑", new("ff6529")),
        new(GodPower.Volcano, 4, "火山", "激活火山", "隆起周期性喷发熔岩流的活火山", new("ff4c24")),
        new(GodPower.Wildfire, 4, "野火", "纵火焚野", "点燃顺风蔓延的熊熊大火，烧毁林木与城池", new("ff832b")),
        new(GodPower.Plague, 4, "瘟疫", "撒播瘟疫", "释放传染性紫雾孢子（机械飞升免疫，雨云可净化）", new("c16eff")),
        // 5: 奇迹与科幻飞升
        new(GodPower.InspireSpark, 5, "启示", "科技火花", "降下星辉启示，大幅推进王国 8 时代演进", new("5ce8ff"), SciFi: true),
        new(GodPower.TimeQuake, 5, "震波", "引力震荡", "向四周释放冲击波掀飞单位并震荡地貌", new("8c9eff"), SciFi: true),
        new(GodPower.SeedMechanical, 5, "机械", "机械飞升蓝图", "引导王国觉醒机械飞升：钢铁都市、激光重型机甲、免疫瘟疫", new("ff9e33"), SciFi: true),
        new(GodPower.SeedPsionic, 5, "灵能", "灵能飞升水晶", "引导王国觉醒灵能飞升：浮空水晶尖塔与远距紫电灵能者", new("cf78ff"), SciFi: true),
        new(GodPower.SeedGenetic, 5, "基因", "基因飞升螺旋", "引导王国觉醒基因飞升：活体生物城、超速再生与基因巨兽", new("5cff7a"), SciFi: true),
        new(GodPower.SeedDigital, 5, "数字", "数字飞升核心", "引导王国觉醒数字飞升：霓虹数据塔、高速科研与无人机蜂群", new("4ceeff"), SciFi: true),
        new(GodPower.SeedEcological, 5, "生态", "生态共生神种", "引导王国觉醒生态共生：世界树城、大地净化与自然守卫", new("7ef266"), SciFi: true),
    ];

    public static PowerMeta GetMeta(GodPower power)
    {
        foreach (var p in Powers)
            if (p.Power == power) return p;
        return Powers[0];
    }

    public static string PathName(AscensionPath path) => path switch
    {
        AscensionPath.Mechanical => "机械飞升",
        AscensionPath.Psionic => "灵能飞升",
        AscensionPath.Genetic => "基因飞升",
        AscensionPath.Digital => "数字飞升",
        AscensionPath.Ecological => "生态共生",
        _ => "常规军工"
    };

    public static string EraName(int era) => EraNames[Math.Clamp(era, 0, EraNames.Length - 1)];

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
    private static readonly Color WarRed = new("e6433a");

    private readonly List<(Rect2 Rect, string Id, string Tip)> _hits = new(96);
    private Vector2 _mouse = new(-100, -100);
    private string _hoverId = "";
    private string _hoverTip = "";
    private float _toastLife;
    private string _toastText = "";
    private bool _toastSciFi;
    private float _announceLife;
    private string _announceText = "";
    private Color _announceCol = GoldRim;

    public Font? UiFont { get; set; }
    public SandboxWorld? World { get; set; }
    public SandboxWorldView? WorldView { get; set; }
    public Func<Vector2, Vector2>? WorldToScreen { get; set; }
    public int ActiveCategory { get; set; }
    public GodPower SelectedPower { get; set; } = GodPower.RaiseLand;
    public int BrushSizeIndex { get; set; } = 1;
    public bool InspectMode { get; set; }
    public bool ShowWelcome { get; set; } = true;
    public bool ShowGeneratorPopup { get; set; }
    public bool ShowKingdomLedger { get; set; }
    public bool ShowTerritory { get; set; } = true;
    public bool DayNight { get; set; }
    public bool HideChrome { get; set; }
    public SandboxSettlement? InspectedSettlement { get; set; }
    public SandboxUnit? InspectedUnit { get; set; }
    public bool CameraFollowingUnit { get; set; }
    public Action<string>? OnAction { get; set; }

    public override void _Ready()
    {
        TextureFilter = TextureFilterEnum.Nearest;
    }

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

    public void Announce(string text, Color accent)
    {
        _announceText = text;
        _announceCol = accent;
        _announceLife = 4.2f;
        QueueRedraw();
    }

    public void Tick(float dt)
    {
        if (_toastLife > 0f) _toastLife = Math.Max(0f, _toastLife - dt);
        if (_announceLife > 0f) _announceLife = Math.Max(0f, _announceLife - dt);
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
        DrawGlobalAnnouncement(w);
        DrawInspectCard(w);
        if (ShowKingdomLedger) DrawKingdomLedgerModal(w, h);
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

        foreach (var s in World.Settlements)
        {
            if (!s.Alive) continue;
            var worldPos = new Vector2((s.CenterX + 0.5f) * sub, (s.CenterY + 0.5f) * sub - 18f);
            var sp = WorldToScreen(worldPos);
            if (sp.X < -90 || sp.X > w + 90 || sp.Y < 56 || sp.Y > h - 115) continue;

            var k = World.GetKingdom(s.KingdomId);
            var col = SandboxWorldView.FromRgba(k?.ColorRgba ?? s.ColorRgba);
            bool selected = InspectedSettlement != null && InspectedSettlement.Id == s.Id;
            bool atWar = k != null && World.GetEnemies(k.Id).Count > 0;
            string crown = s.IsCapital ? "★" : "";
            string pathTag = k is { Ascended: true } && k.Path != AscensionPath.Conventional ? $"[{PathName(k.Path)[..2]}]" : "";
            string tag = $"{crown}{s.Name}{pathTag} · {s.Population}";
            var ts = UiFont!.GetStringSize(tag, HorizontalAlignment.Left, -1, 13);
            var box = new Rect2(sp.X - ts.X * 0.5f - 14f, sp.Y - 22f, ts.X + 28f, 24f);

            DrawRect(new Rect2(box.Position + new Vector2(0, 2), box.Size), new Color(0.05f, 0.03f, 0.01f, 0.55f));
            DrawRect(box, new Color(0.22f, 0.14f, 0.09f, 0.90f));
            DrawRect(new Rect2(box.Position.X + 3f, box.Position.Y + 3f, 7f, box.Size.Y - 6f), col);
            DrawRect(box, selected ? GoldRim : atWar ? WarRed : WoodDark, false, selected || atWar ? 2f : 1.4f);
            DrawTextLeft(tag, box.Position.X + 15f, box.Position.Y + 17f, 13, selected ? GoldCream : CreamText);
        }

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
        var box = new Rect2(16, 14, 412, 46);
        DrawWoodPanel(box, false);
        _hits.Add((box, "block", ""));

        DrawTextureRect(SandboxIcons.ForAction("crown"), new Rect2(box.Position.X + 10, box.Position.Y + 9, 28, 28), false);
        DrawTextLeft($"第 {stats.Year} 年", box.Position.X + 44, box.Position.Y + 29, 17, GoldRim);

        float x = box.Position.X + 124;
        DrawStatChip(x, box.Position.Y + 10, "王国", stats.ActiveKingdoms.ToString(), new Color("ffbd59"));
        DrawStatChip(x + 68, box.Position.Y + 10, "人口", stats.TotalHumans.ToString(), new Color("7ce0ff"));
        DrawStatChip(x + 136, box.Position.Y + 10, "兵力", stats.TotalSoldiers.ToString(), new Color("ff9166"));
        DrawStatChip(x + 204, box.Position.Y + 10, stats.ActiveWars > 0 ? "战火" : "和平",
            stats.ActiveWars > 0 ? $"{stats.ActiveWars}⚔" : "安宁",
            stats.ActiveWars > 0 ? new Color("ff5c52") : new Color("86eb78"));
    }

    private void DrawStatChip(float x, float y, string label, string val, Color accent)
    {
        var r = new Rect2(x, y, 64, 26);
        DrawRect(r, new Color(0.16f, 0.09f, 0.05f, 0.85f));
        DrawRect(r, WoodHi * new Color(1, 1, 1, 0.35f), false, 1f);
        DrawTextLeft(label, x + 4, y + 17, 11, MutedCream);
        DrawTextRight(val, x + 60, y + 18, 12, accent);
    }

    private void DrawTopRightControls(float w)
    {
        float speedW = 224;
        var speedBox = new Rect2(w - speedW - 16, 14, speedW, 46);
        DrawWoodPanel(speedBox, false);
        _hits.Add((speedBox, "block", ""));

        DrawIconButton(new Rect2(speedBox.Position.X + 8, speedBox.Position.Y + 7, 36, 32), "act:pause",
            SandboxIcons.ForAction(World!.Paused ? "play" : "pause"),
            World.Paused ? "继续时间 (空格)" : "暂停时间 (空格)", World.Paused);

        for (int i = 0; i < SpeedPresets.Length; i++)
        {
            var sr = new Rect2(speedBox.Position.X + 50 + i * 42, speedBox.Position.Y + 7, 38, 32);
            bool active = !World.Paused && MathF.Abs(World.TimeScale - SpeedPresets[i]) < 0.1f;
            DrawTextButton(sr, "spd:" + i, $"{(int)SpeedPresets[i]}×", $"切换 {SpeedPresets[i]:0} 倍模拟速度 ({i + 1})", active);
        }

        float utilW = 280;
        float ux = speedBox.Position.X - utilW - 10;
        var utilBox = new Rect2(ux, 14, utilW, 46);
        DrawWoodPanel(utilBox, false);
        _hits.Add((utilBox, "block", ""));

        DrawIconButton(new Rect2(ux + 8, 21, 38, 32), "act:inspect", SandboxIcons.ForAction("inspect"),
            "观察点选模式：点击王国、城池或兵种查看详情 (Esc)", InspectMode);
        DrawIconButton(new Rect2(ux + 52, 21, 38, 32), "act:ledger", SandboxIcons.ForAction("ledger"),
            "王国风云榜：查看各国时代、飞升路线、兵力与战况 (L)", ShowKingdomLedger);
        DrawIconButton(new Rect2(ux + 96, 21, 38, 32), "act:territory", SandboxIcons.ForAction("crown"),
            ShowTerritory ? "隐藏王国疆界" : "显示王国疆界", ShowTerritory);
        DrawIconButton(new Rect2(ux + 140, 21, 38, 32), "act:daynight", SandboxIcons.ForAction("day"),
            DayNight ? "切换为恒定明亮白昼" : "开启昼夜交替光照", DayNight);
        DrawIconButton(new Rect2(ux + 184, 21, 38, 32), "act:gen", SandboxIcons.ForAction("random"),
            "创建新星球 / 选择地形模板 (R 快速随机)", ShowGeneratorPopup);
        DrawIconButton(new Rect2(ux + 228, 21, 44, 32), "act:space", SandboxIcons.ForAction("space"),
            "飞向 3D 星系视角（快捷键 G）— 自由造星、太空舰队殖民与轨道打击", false, sciFi: true);
    }

    private void DrawGlobalAnnouncement(float w)
    {
        if (_announceLife <= 0f || string.IsNullOrEmpty(_announceText) || ShowWelcome) return;
        float a = Math.Clamp(_announceLife / 0.6f, 0f, 1f);
        var ts = UiFont!.GetStringSize(_announceText, HorizontalAlignment.Left, -1, 14);
        float pw = Math.Max(240f, ts.X + 40f);
        var r = new Rect2((w - pw) * 0.5f, 68f, pw, 30f);
        DrawRect(r, new Color(0.18f, 0.11f, 0.07f, 0.90f * a));
        DrawRect(r, new Color(_announceCol.R, _announceCol.G, _announceCol.B, a), false, 1.8f);
        DrawTextCentered(_announceText, r, 14, new Color(CreamText.R, CreamText.G, CreamText.B, a));
    }

    private void DrawBottomDock(float w, float h)
    {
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

        var tray = new Rect2(trayX, trayY, trayW, trayH);
        DrawWoodPanel(tray, ActiveCategory == 5);
        _hits.Add((tray, "block", ""));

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
            DrawCircle(br.GetCenter(), 2.4f + i * 1.65f, active ? GoldCream : MutedCream);
            _hits.Add((br, "brush:" + i, $"画笔半径 {BrushSizes[i]} 格（快捷键 [ / ]）"));
        }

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

            DrawRect(new Rect2(r.Position + new Vector2(0, 3), r.Size), new Color(0.08f, 0.04f, 0.02f, 0.6f));
            DrawRect(r, bg);
            DrawLine(r.Position + new Vector2(2, 2), r.Position + new Vector2(r.Size.X - 2, 2),
                selected ? GoldCream : (meta.SciFi ? SciRim * new Color(1, 1, 1, 0.55f) : WoodHi), 1.5f);
            DrawRect(r, selected ? (meta.SciFi ? SciRim : GoldRim) : WoodDark, false, selected ? 2.2f : 1.5f);

            var icon = SandboxIcons.ForPower(meta.Power);
            DrawTextureRect(icon, new Rect2(r.Position.X + (btnW - 32) * 0.5f, r.Position.Y + 6, 32, 32), false);
            DrawTextCentered(meta.ShortName, new Rect2(r.Position.X, r.Position.Y + 41, btnW, 18), 12,
                selected ? GoldCream : CreamText);

            _hits.Add((r, "pwr:" + (int)meta.Power, $"{meta.Title} — {meta.Tip}"));
        }
    }

    private void DrawWelcomeBanner(float w)
    {
        float bw = 560, bh = 142;
        var r = new Rect2((w - bw) * 0.5f, 76, bw, bh);
        DrawParchmentCard(r);
        _hits.Add((r, "block", ""));

        DrawTextCentered("宇宙天体模拟器 · 创世与征伐", new Rect2(r.Position.X, r.Position.Y + 10, bw, 30), 22, InkDark);
        DrawTextCentered("撒下多国部落、催化 6 大科幻飞升、挑拨陆海战争与叛乱 · 右键拖动镜头 · 滚轮缩放",
            new Rect2(r.Position.X, r.Position.Y + 42, bw, 22), 13, InkSoft);

        string[] tNames = ["双大陆", "热带群岛", "超级大陆", "星环世界", "纯海空白"];
        float tw = 92, tgap = 8;
        float tx0 = r.Position.X + (bw - (tNames.Length * (tw + tgap) - tgap)) * 0.5f;
        for (int i = 0; i < tNames.Length; i++)
        {
            var tr = new Rect2(tx0 + i * (tw + tgap), r.Position.Y + 70, tw, 26);
            DrawTextButton(tr, "tpl:" + i, tNames[i], $"生成「{tNames[i]}」地貌", (int)World!.Template == i);
        }

        DrawGoldCta(new Rect2(r.Position.X + (bw - 170) * 0.5f, r.Position.Y + 104, 170, 28), "act:start", "开始创世！");
    }

    private void DrawKingdomLedgerModal(float w, float h)
    {
        var alive = World!.Kingdoms.Where(k => k.Alive).OrderByDescending(k => k.TotalPopulation).Take(8).ToList();
        float mw = 540, mh = Math.Max(210f, 92f + alive.Count * 42f);
        var r = new Rect2(16, 72, mw, mh);
        DrawParchmentCard(r);
        _hits.Add((r, "block", ""));

        DrawTextLeft($"王国风云榜（存活 {alive.Count} 国 · 战火 {World.ActiveWars.Count} 场）", r.Position.X + 16, r.Position.Y + 28, 17, InkDark);
        DrawTextButton(new Rect2(r.End.X - 34, r.Position.Y + 8, 24, 24), "act:ledger", "×", "关闭风云榜", false);

        if (alive.Count == 0)
        {
            DrawTextCentered("世界上还没有王国，用底部「王国 → 建国」撒下第一个部落吧！",
                new Rect2(r.Position.X + 16, r.Position.Y + 80, mw - 32, 40), 14, InkSoft);
            return;
        }

        for (int i = 0; i < alive.Count; i++)
        {
            var k = alive[i];
            float ry = r.Position.Y + 46 + i * 42f;
            var row = new Rect2(r.Position.X + 12, ry, mw - 24, 36);
            bool hover = row.HasPoint(_mouse);
            DrawRect(row, hover ? new Color("ebd4a8") : new Color("ecdcb9"));
            DrawRect(row, ParchmentRim * new Color(1, 1, 1, 0.55f), false, 1f);

            var flag = SandboxWorldView.FromRgba(k.ColorRgba);
            DrawRect(new Rect2(row.Position.X + 6, row.Position.Y + 6, 12, 24), flag);
            DrawRect(new Rect2(row.Position.X + 6, row.Position.Y + 6, 12, 24), WoodDark, false, 1f);

            DrawTextLeft(k.Name, row.Position.X + 24, row.Position.Y + 16, 14, InkDark);
            string sub = $"{EraName(k.Era)} · {PathName(k.Path)}";
            DrawTextLeft(sub, row.Position.X + 24, row.Position.Y + 31, 11,
                k.Path == AscensionPath.Conventional ? InkSoft : new Color("2a528a"));

            DrawTextLeft($"城{k.CityCount} 人{k.TotalPopulation} 兵{k.TotalSoldiers}", row.Position.X + 215, row.Position.Y + 23, 13, InkDark);

            var enemies = World.GetEnemies(k.Id);
            string dip = enemies.Count > 0 ? $"⚔ 交战({enemies.Count})" : "🕊 和平";
            DrawTextLeft(dip, row.Position.X + 365, row.Position.Y + 23, 12,
                enemies.Count > 0 ? new Color("c92a2a") : new Color("2f7d3a"));

            DrawTextButton(new Rect2(row.End.X - 64, row.Position.Y + 5, 58, 26), "focusk:" + k.Id, "查看", $"定位到 {k.Name}", false);
        }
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
        float cw = 278, ch = InspectedUnit != null ? 186 : 246;
        var r = new Rect2(w - cw - 16, 72, cw, ch);
        DrawParchmentCard(r);
        _hits.Add((r, "block", ""));

        DrawTextButton(new Rect2(r.End.X - 32, r.Position.Y + 8, 24, 24), "act:closecard", "×", "关闭卡片", false);

        if (InspectedUnit is { Alive: true } u)
        {
            string roleStr = u.Kind != UnitKind.Human
                ? (u.Kind == UnitKind.Deer ? "林间鹿" : "荒原狼")
                : u.Role switch
                {
                    UnitRole.Warrior => "王国战士",
                    UnitRole.Mech => "机械重型机甲",
                    UnitRole.Psion => "灵能风暴使",
                    UnitRole.BioBeast => "基因改造巨兽",
                    UnitRole.Drone => "数字战斗蜂群",
                    UnitRole.Guardian => "生态自然守卫",
                    UnitRole.Settler => "跨界拓荒者",
                    _ => "王国平民"
                };
            DrawTextLeft($"{u.Name} · {roleStr}", r.Position.X + 14, r.Position.Y + 28, 15, InkDark);

            float hpPct = Math.Clamp(u.Hp / Math.Max(1f, u.MaxHp), 0f, 1f);
            var bar = new Rect2(r.Position.X + 14, r.Position.Y + 42, cw - 28, 12);
            DrawRect(bar, new Color("472e1c"));
            DrawRect(new Rect2(bar.Position.X + 1, bar.Position.Y + 1, (bar.Size.X - 2) * hpPct, bar.Size.Y - 2),
                hpPct > 0.4f ? new Color("5ec94f") : new Color("e84a3c"));

            string taskStr = u.Task switch
            {
                UnitTask.Fight => "激烈交战中！",
                UnitTask.March => "行军出征",
                UnitTask.Settle => "远征建城",
                UnitTask.BoardShip => "登船渡海",
                UnitTask.GatherWood => "伐木采材",
                UnitTask.GatherFood => "耕作觅食",
                UnitTask.GatherOre => "开采矿石",
                UnitTask.Build => "修建建筑",
                UnitTask.Flee => "躲避危险",
                UnitTask.Hunt => "追踪猎物",
                UnitTask.Extinguish => "扑救火灾",
                _ => "巡逻休整"
            };
            DrawTextLeft($"行动：{taskStr}   Lv.{u.Level}   击杀 {u.Kills}", r.Position.X + 14, r.Position.Y + 74, 13, InkSoft);
            DrawTextLeft($"攻击：{u.AttackDamage:0}   射程：{u.AttackRange:0.0}", r.Position.X + 14, r.Position.Y + 96, 13, InkSoft);

            string tags = (u.Blessed ? "[神佑] " : "") + (u.Enraged ? "[狂暴] " : "") + (u.Infected ? "[染疫] " : "") + (u.Burning ? "[着火] " : "");
            DrawTextLeft(string.IsNullOrEmpty(tags) ? "状态：正常" : "状态：" + tags, r.Position.X + 14, r.Position.Y + 118, 13,
                u.Enraged || u.Infected || u.Burning ? new Color("b82c2c") : new Color("357830"));

            DrawGoldCta(new Rect2(r.Position.X + 14, r.Position.Y + 144, cw - 28, 28), "act:follow",
                CameraFollowingUnit ? "停止镜头跟随" : "镜头跟随此单位");
        }
        else if (InspectedSettlement is { Alive: true } s)
        {
            var k = World!.GetKingdom(s.KingdomId);
            var flagCol = SandboxWorldView.FromRgba(k?.ColorRgba ?? s.ColorRgba);
            DrawRect(new Rect2(r.Position.X + 14, r.Position.Y + 12, 16, 22), WoodDark);
            DrawRect(new Rect2(r.Position.X + 16, r.Position.Y + 14, 12, 18), flagCol);
            DrawTextLeft(k != null ? $"{k.Name} · {s.Name}" : s.Name, r.Position.X + 38, r.Position.Y + 28, 15, InkDark);

            // Era & Ascension Path gemstone pill
            var path = k?.Path ?? AscensionPath.Conventional;
            var pathCol = SandboxWorldView.PathGlow(path);
            var pill = new Rect2(r.Position.X + 14, r.Position.Y + 40, cw - 28, 22);
            DrawRect(pill, path == AscensionPath.Conventional ? new Color("5c3d24") : new Color("1b334f"));
            DrawRect(pill, pathCol, false, 1.3f);
            DrawTextCentered($"{EraName(k?.Era ?? s.Era)}（{(k?.Era ?? s.Era) + 1}/8） · {PathName(path)}", pill, 12, GoldCream);

            DrawTextLeft($"本城人口：{s.Population}（兵力 {s.Soldiers}）", r.Position.X + 14, r.Position.Y + 82, 13, InkDark);
            if (k != null)
                DrawTextLeft($"王国总计：{k.CityCount} 城 · {k.TotalPopulation} 人 · {k.TotalSoldiers} 兵", r.Position.X + 14, r.Position.Y + 102, 12, InkSoft);
            DrawTextLeft($"粮 {s.Food}  木 {s.Wood}  矿 {s.Stone + s.Ore}  科技 {k?.TechProgress ?? s.TechProgress}", r.Position.X + 14, r.Position.Y + 122, 12, InkSoft);

            // Diplomacy line
            var enemies = k != null ? World.GetEnemies(k.Id) : [];
            string warLine = enemies.Count > 0
                ? "⚔ 交战中：" + string.Join("、", enemies.Take(2).Select(id => World.GetKingdom(id)?.Name ?? "敌国"))
                : "🕊 外交状态：和平发展";
            DrawTextLeft(warLine, r.Position.X + 14, r.Position.Y + 144, 12,
                enemies.Count > 0 ? new Color("c42b2b") : new Color("2f7d3a"));

            if (s.CaptureProgress > 0.02f)
            {
                DrawTextLeft($"⚠ 正在被敌军围城攻占 ({(int)(s.CaptureProgress * 100)}%)", r.Position.X + 14, r.Position.Y + 164, 12, new Color("c42b2b"));
            }
            else
            {
                var tbar = new Rect2(r.Position.X + 14, r.Position.Y + 156, cw - 28, 8);
                DrawRect(tbar, new Color("472e1c"));
                float tp = Math.Clamp(((k?.TechProgress ?? s.TechProgress) % 100) / 100f, 0f, 1f);
                DrawRect(new Rect2(tbar.Position.X + 1, tbar.Position.Y + 1, (tbar.Size.X - 2) * tp, tbar.Size.Y - 2), pathCol);
            }

            // Direct quick-diplomacy buttons on card!
            float by = r.Position.Y + 174;
            DrawTextButton(new Rect2(r.Position.X + 14, by, 78, 26), "dip:war:" + s.KingdomId, "⚔ 宣战", "令该国向最近邻国宣战", false);
            DrawTextButton(new Rect2(r.Position.X + 98, by, 78, 26), "dip:peace:" + s.KingdomId, "🕊 停火", "终止该国全部战争", false);
            DrawTextButton(new Rect2(r.Position.X + 182, by, 82, 26), "dip:rebel:" + s.Id, "🔥 叛乱", "煽动此城爆发独立叛乱", false);

            DrawGoldCta(new Rect2(r.Position.X + 14, r.Position.Y + 208, cw - 28, 26), "act:centertribe", "居中查看此城池");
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
