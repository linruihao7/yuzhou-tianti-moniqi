using System;
using System.Collections.Generic;
using System.Linq;
using Cosmos.Core.Sandbox;
using Godot;

namespace Cosmos.Client.Sandbox;

public sealed record SpacePowerMeta(SpacePower Power, int Category, string ShortName, string Title, string Tip, Color Accent);

/// <summary>
/// Phase 3 Cosmic Sandbox Game UI (3D Star-System Layer).
/// Shares the cohesive warm-gold + cosmic-cyan Game UI identity with the 2D Surface HUD,
/// giving players 16 instant 3D celestial & fleet god powers, projected 3D planet/colony tags,
/// preset star-system switcher, global cosmic event ribbon, inspect cards, and one-click return to Surface!
/// </summary>
public sealed partial class SandboxSpaceHud : Control
{
    public static readonly string[] CategoryNames = ["天体", "造物", "灾变", "法则"];

    public static readonly SpacePowerMeta[] Powers =
    [
        // 0: 天体创世
        new(SpacePower.SpawnStar, 0, "恒星", "创生恒星", "在星系点击处点亮全新恒星，改写星系引力与光照", new("ffbe42")),
        new(SpacePower.SpawnRockyPlanet, 0, "岩石星", "安放岩石星", "按圆轨道安放（或拖拽甩出）可供文明殖民的岩石行星", new("e6956b")),
        new(SpacePower.SpawnGasGiant, 0, "巨行星", "气态环星", "创生带壮丽星环的气态巨星，引力庞大", new("f0ba78")),
        new(SpacePower.SpawnIceWorld, 0, "冰封星", "极寒冰星", "创生晶莹剔透的外环冰封行星", new("80e8ff")),
        new(SpacePower.SpawnBlackHole, 0, "黑洞", "奇点黑洞", "制造带吸积盘的恐怖黑洞，扭曲轨道并吞噬靠近的天体！", new("cf78ff")),
        // 1: 轨道造物与舰队
        new(SpacePower.SpawnAsteroidBelt, 1, "陨石带", "小行星带", "沿点击半径撒出一圈环绕恒星的小行星带，可供开采", new("b8c4d6")),
        new(SpacePower.SpawnSpaceStation, 1, "空间站", "轨道船坞", "在点击天体轨道部署 Blender 3D 环形空间站/船坞", new("5ce8ff")),
        new(SpacePower.SpawnSpaceFleet, 1, "舰队", "太空战舰", "为领先王国编组 3D 太空主力航母与护卫舰队，交战时跨星开火！", new("ff735c")),
        new(SpacePower.LaunchColonyArk, 1, "殖民船", "星际殖民方舟", "从母星发射 3D 殖民方舟奔赴未知行星建立外星殖民地", new("7ef266")),
        // 2: 宇宙灾变
        new(SpacePower.ThrowAsteroid, 2, "砸陨石", "投掷流浪小行星", "朝目标行星狠狠砸去燃烧小行星（命中母星将在地表真实炸出陨石坑！）", new("ff8330")),
        new(SpacePower.SolarFlare, 2, "耀斑", "太阳耀斑爆发", "引爆恒星超级耀斑，烤焦近星并令母星地表触发热浪野火！", new("ffad33")),
        new(SpacePower.OrbitalStrike, 2, "轨轰", "轨道离子轰炸", "从太空倾泻轨道光束（瞄准母星将直接在 2D 地表炸坑引雷！）", new("5ceeff")),
        new(SpacePower.TriggerSupernova, 2, "超新星", "引爆超新星", "令恒星崩塌为绚烂超新星冲击波，瞬间炸飞周边行星轨道！", new("ff78d8")),
        // 3: 宇宙法则与神迹
        new(SpacePower.GravityPulse, 3, "引震", "引力震荡波", "扰动大片天体轨道，制造星体擦肩或行星对撞！", new("8c9eff")),
        new(SpacePower.BuildDysonRing, 3, "戴森环", "戴森能量环", "为恒星套上璀璨戴森巨构光环，全星系文明科研暴涨！", new("ffe15c")),
        new(SpacePower.OrbitalSupply, 3, "补给", "星际资源空投", "向母星投放能量矿脉与启示舱，直接助推 2D 地表王国冲向太空！", new("82f79e")),
    ];

    public static SpacePowerMeta GetMeta(SpacePower p)
    {
        foreach (var m in Powers) if (m.Power == p) return m;
        return Powers[0];
    }

    private static readonly Color SciDark = new("0b1526");
    private static readonly Color SciBody = new("16263df0");
    private static readonly Color SciSlot = new("203654");
    private static readonly Color SciRim = new("5ce8ff");
    private static readonly Color GoldRim = new("ffd75c");
    private static readonly Color GoldCream = new("fff4cc");
    private static readonly Color CreamText = new("f5f8ff");
    private static readonly Color MutedText = new("a8c2de");
    private static readonly Color WoodDark = new("24150c");
    private static readonly Color Parchment = new("f5e5c4f4");
    private static readonly Color ParchmentRim = new("875c34");
    private static readonly Color InkDark = new("29180d");
    private static readonly Color InkSoft = new("66462b");

    private readonly List<(Rect2 Rect, string Id, string Tip)> _hits = new(64);
    private Vector2 _mouse = new(-100, -100);
    private string _hoverId = "";
    private string _hoverTip = "";
    private float _toastLife;
    private string _toastText = "";
    private float _announceLife;
    private string _announceText = "";
    private Color _announceCol = SciRim;

    public Font? UiFont { get; set; }
    public SpaceSystem? Space { get; set; }
    public SandboxWorld? Surface { get; set; }
    public SandboxSpaceView? SpaceView { get; set; }
    public int ActiveCategory { get; set; }
    public SpacePower SelectedPower { get; set; } = SpacePower.SpawnRockyPlanet;
    public bool InspectMode { get; set; }
    public bool ShowPresetPopup { get; set; }
    public bool HideChrome { get; set; }
    public CelestialBody? InspectedBody { get; set; }
    public SpaceCraft? InspectedCraft { get; set; }
    public Vector2? DragStartScreen { get; set; }
    public Vector2 DragNowScreen { get; set; }
    public Action<string>? OnAction { get; set; }

    public override void _Ready() => TextureFilter = TextureFilterEnum.Nearest;

    public bool IsPointerOverUi(Vector2 pos)
    {
        if (HideChrome) return false;
        foreach (var h in _hits)
            if (h.Rect.HasPoint(pos)) return true;
        return false;
    }

    public void Toast(string text, float duration = 2.8f)
    {
        _toastText = text;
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
        if (Space == null || Surface == null || SpaceView == null || UiFont == null) return;
        if (HideChrome)
        {
            var r = new Rect2(Size.X * 0.5f - 110, 14, 220, 32);
            DrawSpacePanel(r, false);
            DrawTextCentered("按 Tab 恢复星系工具栏", r, 13, CreamText);
            return;
        }

        float w = Size.X, h = Size.Y;
        DrawProjectedLabels(w, h);
        DrawSlingPreview();
        DrawTopLeftStatus();
        DrawTopRightControls(w);
        DrawGlobalAnnouncement(w);
        DrawInspectCard(w);
        if (ShowPresetPopup) DrawPresetModal(w, h);
        DrawBottomDock(w, h);
        DrawToast(w, h);
        DrawHoverTooltip(w);
    }

    private void DrawProjectedLabels(float w, float h)
    {
        foreach (var b in Space!.Bodies)
        {
            if (!b.Alive || b.Kind == CelestialKind.Moon) continue;
            var wp = new Vector3(b.X, b.Y + b.Radius + 1.8f, b.Z);
            if (!SpaceView!.TryWorldToScreen(wp, out var sp)) continue;
            if (sp.X < -80 || sp.X > w + 80 || sp.Y < 56 || sp.Y > h - 115) continue;

            bool isHome = b.Kind == CelestialKind.HomePlanet;
            bool selected = InspectedBody != null && InspectedBody.Id == b.Id;
            string prefix = isHome ? "🌍 " : b.Kind == CelestialKind.Star ? "☀ " : b.Kind == CelestialKind.BlackHole ? "🕳 " : b.ColonyLevel > 0 ? "🚩 " : "";
            string suffix = isHome ? "（母星·双击降落）" : b.ColonyLevel > 0 ? $" Lv.{b.ColonyLevel}" : b.DysonStage > 0 ? $" [戴森 {b.DysonStage}/5]" : "";
            string label = prefix + b.Name + suffix;

            var ts = UiFont!.GetStringSize(label, HorizontalAlignment.Left, -1, isHome ? 13 : 12);
            var box = new Rect2(sp.X - ts.X * 0.5f - 10f, sp.Y - 22f, ts.X + 20f, 22f);
            Color rim = isHome ? GoldRim : b.ColonyLevel > 0 ? SandboxWorldView.FromRgba(b.OwnerColorRgba) : selected ? SciRim : new Color("43648a");

            DrawRect(box, new Color(0.06f, 0.11f, 0.20f, 0.86f));
            DrawRect(box, rim, false, isHome || selected ? 1.8f : 1.1f);
            DrawTextCentered(label, box, isHome ? 13 : 12, isHome ? GoldCream : CreamText);
        }

        foreach (var pop in SpaceView!.ActivePops)
        {
            if (!SpaceView.TryWorldToScreen(pop.WorldPos, out var sp)) continue;
            if (sp.X < -100 || sp.X > w + 100 || sp.Y < 45 || sp.Y > h - 100) continue;
            var ts = UiFont!.GetStringSize(pop.Text, HorizontalAlignment.Left, -1, 14);
            var pos = new Vector2(sp.X - ts.X * 0.5f, sp.Y);
            DrawStringOutline(UiFont, pos, pop.Text, HorizontalAlignment.Left, -1, 14, 4, new Color(0.04f, 0.08f, 0.16f, pop.Alpha));
            DrawString(UiFont, pos, pop.Text, HorizontalAlignment.Left, -1, 14, new Color(pop.Col.R, pop.Col.G, pop.Col.B, pop.Alpha));
        }
    }

    private void DrawSlingPreview()
    {
        if (DragStartScreen is not { } p0) return;
        var p1 = DragNowScreen;
        if (p0.DistanceTo(p1) < 10f) return;
        var accent = GetMeta(SelectedPower).Accent;
        DrawLine(p0, p1, accent, 2.5f);
        DrawCircle(p0, 6f, accent);
        DrawCircle(p1, 4f, Colors.White);
    }

    private void DrawTopLeftStatus()
    {
        var st = Space!.GetStats();
        var box = new Rect2(16, 14, 468, 46);
        DrawSpacePanel(box, true);
        _hits.Add((box, "block", ""));

        DrawTextureRect(SandboxIcons.ForAction("space"), new Rect2(box.Position.X + 10, box.Position.Y + 9, 28, 28), false);
        DrawTextLeft($"星系 · 第 {Surface!.Year} 年", box.Position.X + 44, box.Position.Y + 29, 16, SciRim);

        float x = box.Position.X + 168;
        DrawChip(x, box.Position.Y + 10, "天体", st.Bodies.ToString(), GoldRim);
        DrawChip(x + 72, box.Position.Y + 10, "殖民", st.Colonies.ToString(), new Color("7ef266"));
        DrawChip(x + 144, box.Position.Y + 10, "舰队", (st.Fleets + st.Stations).ToString(), new Color("5ce8ff"));
        string fluxLabel = st.HomePlanetFlux > 1.75f ? "酷热" : st.HomePlanetFlux < 0.42f ? "冰期" : "宜居";
        Color fluxCol = st.HomePlanetFlux > 1.75f ? new Color("ff6b42") : st.HomePlanetFlux < 0.42f ? new Color("8ce8ff") : new Color("86f79e");
        DrawChip(x + 216, box.Position.Y + 10, "母星", st.HomePlanetAlive ? fluxLabel : "毁灭", st.HomePlanetAlive ? fluxCol : new Color("ff4747"));
    }

    private void DrawChip(float x, float y, string label, string val, Color accent)
    {
        var r = new Rect2(x, y, 68, 26);
        DrawRect(r, new Color(0.05f, 0.09f, 0.17f, 0.88f));
        DrawRect(r, new Color(0.32f, 0.56f, 0.78f, 0.35f), false, 1f);
        DrawTextLeft(label, x + 5, y + 17, 11, MutedText);
        DrawTextRight(val, x + 63, y + 18, 12, accent);
    }

    private void DrawTopRightControls(float w)
    {
        float speedW = 224;
        var speedBox = new Rect2(w - speedW - 16, 14, speedW, 46);
        DrawSpacePanel(speedBox, false);
        _hits.Add((speedBox, "block", ""));

        DrawIconButton(new Rect2(speedBox.Position.X + 8, speedBox.Position.Y + 7, 36, 32), "act:pause",
            SandboxIcons.ForAction(Surface!.Paused ? "play" : "pause"),
            Surface.Paused ? "继续宇宙时间 (空格)" : "暂停宇宙时间 (空格)", Surface.Paused);

        for (int i = 0; i < SandboxHud.SpeedPresets.Length; i++)
        {
            var sr = new Rect2(speedBox.Position.X + 50 + i * 42, speedBox.Position.Y + 7, 38, 32);
            bool active = !Surface.Paused && MathF.Abs(Surface.TimeScale - SandboxHud.SpeedPresets[i]) < 0.1f;
            DrawTextButton(sr, "spd:" + i, $"{(int)SandboxHud.SpeedPresets[i]}×", $"切换 {SandboxHud.SpeedPresets[i]:0} 倍速度 ({i + 1})", active);
        }

        // Utility panel + gleaming "返回地表" button!
        float utilW = 312;
        float ux = speedBox.Position.X - utilW - 10;
        var utilBox = new Rect2(ux, 14, utilW, 46);
        DrawSpacePanel(utilBox, false);
        _hits.Add((utilBox, "block", ""));

        DrawIconButton(new Rect2(ux + 8, 21, 38, 32), "sact:inspect", SandboxIcons.ForAction("inspect"),
            "观察点选天体与太空舰队 (Esc)", InspectMode);
        DrawIconButton(new Rect2(ux + 52, 21, 38, 32), "sact:home", SandboxIcons.ForAction("crown"),
            "镜头聚焦母星轨道 (H)", false);
        DrawIconButton(new Rect2(ux + 96, 21, 38, 32), "sact:resetcam", SandboxIcons.ForAction("day"),
            "重置星系全景视角", false);
        DrawIconButton(new Rect2(ux + 140, 21, 38, 32), "sact:preset", SandboxIcons.ForAction("random"),
            "切换恒星系预设（单星/双星/黑洞/纯空宇宙）", ShowPresetPopup);

        // Prominent Warm-Gold Return-to-Surface button!
        var retR = new Rect2(ux + 186, 20, 118, 34);
        bool hover = retR.HasPoint(_mouse);
        DrawRect(retR, hover ? new Color("ffe170") : new Color("e8b23c"));
        DrawLine(retR.Position + new Vector2(2, 2), retR.Position + new Vector2(retR.Size.X - 2, 2), GoldCream, 1.5f);
        DrawRect(retR, WoodDark, false, 2f);
        DrawTextureRect(SandboxIcons.ForAction("surface"), new Rect2(retR.Position.X + 7, retR.Position.Y + 6, 22, 22), false);
        DrawTextLeft("返回地表", retR.Position.X + 34, retR.Position.Y + 23, 14, InkDark);
        _hits.Add((retR, "sact:surface", "无缝降落回 2D 母星地表沙盒（快捷键 G）"));
    }

    private void DrawGlobalAnnouncement(float w)
    {
        if (_announceLife <= 0f || string.IsNullOrEmpty(_announceText)) return;
        float a = Math.Clamp(_announceLife / 0.6f, 0f, 1f);
        var ts = UiFont!.GetStringSize(_announceText, HorizontalAlignment.Left, -1, 14);
        float pw = Math.Max(250f, ts.X + 40f);
        var r = new Rect2((w - pw) * 0.5f, 68f, pw, 30f);
        DrawRect(r, new Color(0.07f, 0.13f, 0.24f, 0.92f * a));
        DrawRect(r, new Color(_announceCol.R, _announceCol.G, _announceCol.B, a), false, 1.8f);
        DrawTextCentered(_announceText, r, 14, new Color(CreamText.R, CreamText.G, CreamText.B, a));
    }

    private void DrawBottomDock(float w, float h)
    {
        var list = Powers.Where(p => p.Category == ActiveCategory).ToList();
        float btnW = 64, btnH = 64, gap = 8;
        float trayW = Math.Max(390f, list.Count * (btnW + gap) + 32f);
        float trayH = 84f;
        float trayX = (w - trayW) * 0.5f;
        float trayY = h - trayH - 14f;

        float tabW = 86f, tabH = 34f, tabGap = 6f;
        float tabsTotalW = CategoryNames.Length * (tabW + tabGap) - tabGap;
        float tabStartX = (w - tabsTotalW) * 0.5f;
        float tabY = trayY - tabH + 4f;

        for (int c = 0; c < CategoryNames.Length; c++)
        {
            bool active = c == ActiveCategory;
            var tr = new Rect2(tabStartX + c * (tabW + tabGap), active ? tabY - 4f : tabY, tabW, active ? tabH + 5f : tabH);
            DrawTabButton(tr, "scat:" + c, CategoryNames[c], SandboxIcons.ForSpaceCategory(c), active);
        }

        var tray = new Rect2(trayX, trayY, trayW, trayH);
        DrawSpacePanel(tray, true);
        _hits.Add((tray, "block", ""));

        float startX = trayX + (trayW - (list.Count * (btnW + gap) - gap)) * 0.5f;
        for (int i = 0; i < list.Count; i++)
        {
            var meta = list[i];
            bool selected = !InspectMode && SelectedPower == meta.Power;
            float lift = selected ? -4f : 0f;
            var r = new Rect2(startX + i * (btnW + gap), trayY + 10 + lift, btnW, btnH);
            bool hover = r.HasPoint(_mouse);

            Color bg = selected ? new Color("2a5678") : hover ? new Color("23405c") : SciSlot;
            DrawRect(new Rect2(r.Position + new Vector2(0, 3), r.Size), new Color(0.02f, 0.04f, 0.09f, 0.65f));
            DrawRect(r, bg);
            DrawLine(r.Position + new Vector2(2, 2), r.Position + new Vector2(r.Size.X - 2, 2),
                selected ? GoldCream : SciRim * new Color(1, 1, 1, 0.45f), 1.5f);
            DrawRect(r, selected ? GoldRim : SciDark, false, selected ? 2.2f : 1.5f);

            var icon = SandboxIcons.ForSpacePower(meta.Power);
            DrawTextureRect(icon, new Rect2(r.Position.X + (btnW - 32) * 0.5f, r.Position.Y + 6, 32, 32), false);
            DrawTextCentered(meta.ShortName, new Rect2(r.Position.X, r.Position.Y + 42, btnW, 18), 12,
                selected ? GoldCream : CreamText);
            _hits.Add((r, "spwr:" + (int)meta.Power, $"{meta.Title} — {meta.Tip}"));
        }
    }

    private void DrawPresetModal(float w, float h)
    {
        float mw = 360, mh = 224;
        var r = new Rect2((w - mw) * 0.5f, (h - mh) * 0.5f - 20, mw, mh);
        DrawParchmentCard(r);
        _hits.Add((r, "block", ""));

        DrawTextLeft("重塑 3D 恒星系", r.Position.X + 18, r.Position.Y + 30, 18, InkDark);
        DrawTextButton(new Rect2(r.End.X - 36, r.Position.Y + 10, 26, 26), "sact:closepreset", "×", "关闭", false);

        string[] names = ["经典单恒星系（含母星与环星）", "双星共舞系统（蓝橙双恒星）", "黑洞奇点星系（吸积盘吞噬）", "纯空宇宙画布（仅留母星自由建）"];
        for (int i = 0; i < names.Length; i++)
        {
            var br = new Rect2(r.Position.X + 18, r.Position.Y + 48 + i * 38, mw - 36, 32);
            DrawTextButton(br, "spreset:" + i, names[i], $"生成「{names[i]}」", (int)Space!.Preset == i);
        }
    }

    private void DrawInspectCard(float w)
    {
        if (InspectedBody == null && InspectedCraft == null) return;
        float cw = 276, ch = InspectedBody != null ? 214 : 156;
        var r = new Rect2(w - cw - 16, 72, cw, ch);
        DrawParchmentCard(r);
        _hits.Add((r, "block", ""));
        DrawTextButton(new Rect2(r.End.X - 32, r.Position.Y + 8, 24, 24), "sact:closecard", "×", "关闭卡片", false);

        if (InspectedBody is { Alive: true } b)
        {
            string kindStr = b.Kind switch
            {
                CelestialKind.Star => "主序恒星",
                CelestialKind.HomePlanet => "文明母星（2D实时联动）",
                CelestialKind.RockyPlanet => "岩石行星",
                CelestialKind.GasGiant => "气态巨星",
                CelestialKind.IceWorld => "冰封行星",
                CelestialKind.BlackHole => "奇点黑洞",
                CelestialKind.NebulaRemnant => "超新星残骸",
                _ => "卫星"
            };
            DrawTextLeft($"{b.Name}", r.Position.X + 14, r.Position.Y + 28, 16, InkDark);
            DrawTextLeft($"类型：{kindStr}", r.Position.X + 14, r.Position.Y + 50, 13, InkSoft);
            DrawTextLeft($"质量：{b.Mass:0.0}   半径：{b.Radius:0.0}   温度：{b.Temperature:0}K", r.Position.X + 14, r.Position.Y + 72, 12, InkSoft);

            if (b.Kind == CelestialKind.HomePlanet)
            {
                var st = Surface!.GetStats();
                DrawTextLeft($"地表文明：{st.ActiveKingdoms} 国 · {st.TotalHumans} 人 · 最高时代 {st.MaxEra + 1}/8", r.Position.X + 14, r.Position.Y + 96, 12, new Color("1d5c8c"));
                DrawTextLeft($"恒星通量：{Space!.HomePlanetFlux:0.00}×  {(Space.HomePlanetFlux > 1.75f ? "⚠酷热警告" : Space.HomePlanetFlux < 0.42f ? "❄冰期警告" : "✓宜居轨道")}", r.Position.X + 14, r.Position.Y + 118, 12, InkDark);
                DrawGoldCta(new Rect2(r.Position.X + 14, r.Position.Y + 138, cw - 28, 28), "sact:surface", "🌍 降落回 2D 母星地表");
                DrawTextButton(new Rect2(r.Position.X + 14, r.Position.Y + 174, cw - 28, 26), "sact:focusbody:" + b.Id, "镜头锁定跟踪", "镜头持续跟随此天体", false);
            }
            else
            {
                string colLine = b.ColonyLevel > 0
                    ? $"🚩 外星殖民地 Lv.{b.ColonyLevel} · 人口 {b.ColonyPopulation}"
                    : b.DysonStage > 0 ? $"✦ 戴森巨构阶段 {b.DysonStage}/5（全星系科研加成）" : "无人天体（可发射殖民方舟占领）";
                DrawTextLeft(colLine, r.Position.X + 14, r.Position.Y + 98, 12, b.ColonyLevel > 0 ? new Color("257335") : InkSoft);
                if (b.Kind == CelestialKind.Star && b.DysonStage < 5)
                    DrawGoldCta(new Rect2(r.Position.X + 14, r.Position.Y + 132, cw - 28, 28), "sact:dyson:" + b.Id,
                        b.DysonStage == 0 ? "✦ 建造戴森工程 (1/5)" : $"✦ 升级戴森工程 ({b.DysonStage + 1}/5)");
                else
                    DrawGoldCta(new Rect2(r.Position.X + 14, r.Position.Y + 132, cw - 28, 28), "sact:strike:" + b.Id, "⚡ 对此天体发动轨道打击");
                DrawTextButton(new Rect2(r.Position.X + 14, r.Position.Y + 170, cw - 28, 26), "sact:focusbody:" + b.Id, "镜头锁定跟踪", "镜头持续跟随此天体", false);
            }
        }
        else if (InspectedCraft is { Alive: true } c)
        {
            string kName = Surface!.GetKingdom(c.KingdomId)?.Name ?? "自由星联";
            string cKind = c.Kind switch
            {
                SpaceCraftKind.Station => "轨道空间站",
                SpaceCraftKind.ColonyArk => "星际殖民方舟",
                SpaceCraftKind.Warship => "主力太空战舰",
                _ => "采矿穿梭舰"
            };
            DrawTextLeft($"{kName} · {cKind}", r.Position.X + 14, r.Position.Y + 28, 15, InkDark);
            DrawTextLeft($"飞升科技：{SandboxHud.PathName(c.Path)}", r.Position.X + 14, r.Position.Y + 52, 13, new Color("254e82"));
            DrawTextLeft($"船体耐久：{c.Hp:0}/{c.MaxHp:0}   火力：{c.AttackDamage:0}", r.Position.X + 14, r.Position.Y + 76, 12, InkSoft);
            DrawTextLeft($"当前坐标：({c.X:0}, {c.Z:0})   矿载：{c.CargoOre:0}", r.Position.X + 14, r.Position.Y + 98, 12, InkSoft);
            DrawGoldCta(new Rect2(r.Position.X + 14, r.Position.Y + 118, cw - 28, 26), "sact:closecard", "知道了");
        }
    }

    private void DrawToast(float w, float h)
    {
        if (_toastLife <= 0f || string.IsNullOrEmpty(_toastText)) return;
        float a = Math.Clamp(_toastLife / 0.45f, 0f, 1f);
        var ts = UiFont!.GetStringSize(_toastText, HorizontalAlignment.Left, -1, 14);
        float pw = ts.X + 32f;
        var r = new Rect2((w - pw) * 0.5f, h - 154, pw, 30);
        DrawRect(r, new Color(SciBody.R, SciBody.G, SciBody.B, SciBody.A * a));
        DrawRect(r, new Color(SciRim.R, SciRim.G, SciRim.B, a), false, 1.8f);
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

    private void DrawSpacePanel(Rect2 r, bool highlightRim)
    {
        DrawRect(new Rect2(r.Position + new Vector2(0, 4), r.Size), new Color(0.01f, 0.02f, 0.06f, 0.6f));
        DrawRect(r, SciBody);
        DrawLine(r.Position + new Vector2(2, 2), r.Position + new Vector2(r.Size.X - 2, 2), SciRim * new Color(1, 1, 1, 0.45f), 1.8f);
        DrawRect(r, highlightRim ? SciRim : SciDark, false, 2f);
    }

    private void DrawParchmentCard(Rect2 r, bool compact = false)
    {
        DrawRect(new Rect2(r.Position + new Vector2(0, compact ? 2 : 4), r.Size), new Color(0.02f, 0.04f, 0.08f, 0.55f));
        DrawRect(r, Parchment);
        DrawRect(r.Grow(-2), ParchmentRim, false, 1.2f);
        DrawRect(r, WoodDark, false, 2f);
    }

    private void DrawTabButton(Rect2 r, string id, string label, ImageTexture icon, bool active)
    {
        bool hover = r.HasPoint(_mouse);
        Color bg = active ? new Color("254d70") : hover ? new Color("1f3c57") : new Color("132236");
        DrawRect(r, bg);
        DrawLine(r.Position + new Vector2(2, 2), r.Position + new Vector2(r.Size.X - 2, 2), active ? GoldCream : SciRim * new Color(1, 1, 1, 0.35f), 1.5f);
        DrawRect(r, active ? GoldRim : SciDark, false, active ? 2f : 1.5f);
        DrawTextureRect(icon, new Rect2(r.Position.X + 8, r.Position.Y + (r.Size.Y - 20) * 0.5f, 20, 20), false);
        DrawTextLeft(label, r.Position.X + 33, r.Position.Y + r.Size.Y * 0.5f + 5, 13, active ? GoldCream : MutedText);
        _hits.Add((r, id, $"切换到「{label}」太空工具栏"));
    }

    private void DrawIconButton(Rect2 r, string id, ImageTexture icon, string tip, bool active)
    {
        bool hover = r.HasPoint(_mouse);
        DrawRect(r, active ? new Color("2a5e85") : hover ? new Color("234566") : SciSlot);
        DrawRect(r, active ? GoldRim : SciDark, false, active ? 1.8f : 1.3f);
        float sz = 22f;
        DrawTextureRect(icon, new Rect2(r.Position.X + (r.Size.X - sz) * 0.5f, r.Position.Y + (r.Size.Y - sz) * 0.5f, sz, sz), false);
        _hits.Add((r, id, tip));
    }

    private void DrawTextButton(Rect2 r, string id, string label, string tip, bool active)
    {
        bool hover = r.HasPoint(_mouse);
        DrawRect(r, active ? new Color("2d618a") : hover ? new Color("234566") : SciSlot);
        DrawRect(r, active ? GoldRim : SciDark, false, active ? 1.8f : 1.3f);
        DrawTextCentered(label, r, 13, active ? GoldCream : CreamText);
        _hits.Add((r, id, tip));
    }

    private void DrawGoldCta(Rect2 r, string id, string label)
    {
        bool hover = r.HasPoint(_mouse);
        DrawRect(r, hover ? new Color("ffe170") : new Color("f0ba41"));
        DrawLine(r.Position + new Vector2(2, 2), r.Position + new Vector2(r.Size.X - 2, 2), GoldCream, 1.5f);
        DrawRect(r, WoodDark, false, 2f);
        DrawTextCentered(label, r, 13, InkDark);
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
