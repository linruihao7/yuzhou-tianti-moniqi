using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cosmos.Core.Sandbox;
using Godot;

namespace Cosmos.Client.Sandbox;

/// <summary>
/// Clean 1080p Real-Engine 3D Review Gallery Shooter (`--sandbox-3d-review <dir>`).
/// Renders 5 museum-grade real-GPU Godot plates using the ACTUAL optical celestials,
/// gravitational-lensing black hole, 5-stage HelioGallery Dyson megastructure,
/// and 6-path SpaceFinish composite ships & orbital stations for user review before final packaging.
/// </summary>
public sealed partial class SandboxMain
{
    private string _review3DDir = "";
    private bool _review3DSoloMode;
    private int _review3DStep;
    private Control? _reviewOverlay;
    private readonly List<(Vector3 WorldPos, string Title, string Sub)> _reviewLabels = [];
    private string _reviewBannerTitle = "";
    private string _reviewBannerSub = "";

    private sealed partial class ReviewCaptionOverlay : Control
    {
        public Font? UiFont { get; set; }
        public SandboxSpaceView? View { get; set; }
        public List<(Vector3 WorldPos, string Title, string Sub)>? Labels { get; set; }
        public string BannerTitle { get; set; } = "";
        public string BannerSub { get; set; } = "";

        public override void _Draw()
        {
            if (UiFont == null || View == null) return;
            // Sleek minimal top gallery header
            if (!string.IsNullOrEmpty(BannerTitle))
            {
                var bts = UiFont.GetStringSize(BannerTitle, HorizontalAlignment.Left, -1, 19);
                var bss = UiFont.GetStringSize(BannerSub, HorizontalAlignment.Left, -1, 13);
                float bw = Math.Max(620f, Math.Max(bts.X, bss.X) + 36f);
                var box = new Rect2(24, 18, bw, 58);
                DrawRect(box, new Color(0.04f, 0.08f, 0.16f, 0.84f));
                DrawRect(box, new Color(0.36f, 0.84f, 1.0f, 0.65f), false, 1.5f);
                DrawString(UiFont, new Vector2(40, 44), BannerTitle, HorizontalAlignment.Left, -1, 19, new Color("fff4d6"));
                DrawString(UiFont, new Vector2(40, 64), BannerSub, HorizontalAlignment.Left, -1, 13, new Color("9cc4e8"));
            }

            if (Labels == null) return;
            foreach (var (wp, title, sub) in Labels)
            {
                if (!View.TryWorldToScreen(wp, out var sp)) continue;
                var ts = UiFont.GetStringSize(title, HorizontalAlignment.Left, -1, 14);
                var ss = string.IsNullOrEmpty(sub) ? Vector2.Zero : UiFont.GetStringSize(sub, HorizontalAlignment.Left, -1, 11);
                float bw = Math.Max(ts.X, ss.X) + 20f;
                float bh = string.IsNullOrEmpty(sub) ? 24f : 38f;
                var r = new Rect2(sp.X - bw * 0.5f, sp.Y, bw, bh);
                DrawRect(r, new Color(0.05f, 0.09f, 0.18f, 0.84f));
                DrawRect(r, new Color(0.45f, 0.72f, 0.92f, 0.55f), false, 1.2f);
                DrawString(UiFont, new Vector2(r.Position.X + 10, r.Position.Y + 17), title, HorizontalAlignment.Left, -1, 14, new Color("f4f8ff"));
                if (!string.IsNullOrEmpty(sub))
                    DrawString(UiFont, new Vector2(r.Position.X + 10, r.Position.Y + 32), sub, HorizontalAlignment.Left, -1, 11, new Color("9ec6e6"));
            }
        }
    }

    private void Start3DReviewShoot(string outDir, bool soloMode = false)
    {
        _review3DDir = outDir;
        _review3DSoloMode = soloMode;
        Directory.CreateDirectory(outDir);
        _review3DStep = 0;

        var ov = new ReviewCaptionOverlay
        {
            Name = "ReviewOverlay",
            UiFont = _font,
            View = _spaceView,
            Labels = _reviewLabels,
            MouseFilter = MouseFilterEnum.Ignore
        };
        ov.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(ov);
        _reviewOverlay = ov;
        GD.Print((soloMode ? "SANDBOX_3D_SOLO_START " : "SANDBOX_3D_REVIEW_START ") + outDir);
    }

    private void SetReviewBanner(string title, string sub)
    {
        _reviewBannerTitle = title;
        _reviewBannerSub = sub;
        if (_reviewOverlay is ReviewCaptionOverlay ov)
        {
            ov.BannerTitle = title;
            ov.BannerSub = sub;
            ov.QueueRedraw();
        }
    }

    private void Advance3DReviewShoot()
    {
        if (_review3DSoloMode)
        {
            Advance3DSoloShoot();
            return;
        }
        _review3DStep++;
        float vpH = _spaceView.ViewportHeight;

        // =====================================================================
        // PLATE 1: 真实游戏星系全景（沸腾恒星+4阶戴森云群+云层母星+土星环巨星+远距引力透镜黑洞+6路线复合舰队）
        // =====================================================================
        if (_review3DStep == 1)
        {
            GenerateWorld(20261215, MapTemplate.Continents, showWelcome: false);
            var p3 = FindLandFarFromCities(64, 118, 22);
            _world.ApplyBrush(GodPower.SpawnTribe, p3.X, p3.Y, 3, false);
            var cities = _world.Settlements.Where(s => s.Alive).ToList();
            GodPower[] seeds = [GodPower.SeedMechanical, GodPower.SeedPsionic, GodPower.SeedGenetic];
            for (int i = 0; i < cities.Count && i < seeds.Length; i++)
            {
                _world.ApplyBrush(seeds[i], cities[i].CenterX, cities[i].CenterY, 8, false);
                for (int k = 0; k < 8; k++) _world.ApplyBrush(GodPower.InspireSpark, cities[i].CenterX, cities[i].CenterY, 9, false);
            }
            for (int i = 0; i < 60; i++) _world.StepSimulation(0.25f);
            _terrain.Sync(_world, 2.0f);

            _space.Generate(20261215, StarSystemPreset.SingleStar);
            _spaceView.Bind(_space, _terrain);
            _spaceView.SetGalleryStageMode(false);
            SetSpaceMode(true, silent: true);
            _spaceHud.HideChrome = false;
            _reviewLabels.Clear();
            SetReviewBanner("", "");

            var star = _space.Bodies.FirstOrDefault(b => b.Alive && b.Kind == CelestialKind.Star);
            if (star != null)
            {
                // Stage 3 Complete Dyson Ring for gorgeous panoramic read
                for (int s = 0; s < 3; s++) _space.ApplyPower(SpacePower.BuildDysonRing, star.X, star.Y, star.Z, surface: _world);
            }
            var home = _space.HomePlanet;
            if (home != null)
            {
                _space.ApplyPower(SpacePower.SpawnSpaceStation, home.X + 7f, 0f, home.Z + 5f, surface: _world);
                _space.ApplyPower(SpacePower.SpawnSpaceFleet, home.X - 7f, 0f, home.Z + 6f, surface: _world);
                _space.ApplyPower(SpacePower.LaunchColonyArk, home.X + 4f, 0f, home.Z - 7f, surface: _world);
                _space.ApplyPower(SpacePower.SpawnBlackHole, -home.X * 1.1f, 0f, -home.Z * 1.1f, surface: _world);
            }
            StepSpaceShowcase(18, 0.10f, 0.02f);
            _spaceView.ClearTransientEffects();

            _spaceView.CamYaw = 0.56f;
            _spaceView.CamPitch = 0.44f;
            _spaceView.CamFocus = _spaceView.TargetFocus = Vector3.Zero;
            _spaceView.CamDistance = _spaceView.TargetDistance = 104f;
            _spaceView.Sync(0.02f);
            _spaceHud.Tick(6.0f);
            return;
        }
        if (_review3DStep == 5)
        {
            SaveReviewPlate("01_星系全景与光影氛围.png");

            // =====================================================================
            // PLATE 2: 天体光学多壳 Shader + 引力透镜黑洞近景陈列馆（零凹凸瘤块！）
            // =====================================================================
            _spaceHud.HideChrome = true;
            _spaceHud.Visible = false;
            _spaceView.SetGalleryStageMode(true);
            _reviewLabels.Clear();

            var stage = _spaceView.StageRoot;
            var sunLightDir = new Vector3(45f, 22f, 38f);
            var eye = new Vector3(0f, 2.5f, 36f);
            _spaceView.SetStageCamera(eye, new Vector3(0f, 0.4f, 0f), 36f);

            var specimens = new (CelestialBody Body, string Title, string Sub)[]
            {
                (new CelestialBody { Id = 901, Kind = CelestialKind.Star, X = -12.5f, Y = 5.4f, Z = 0f, Radius = 3.2f, ColorRgba = 0xffd178ffu, SecondaryColorRgba = 0xff7b26ffu },
                    "主序恒星（光学对流 + 体积日珥）", "流体光球临边昏暗 + 丝缕状日冕环"),
                (new CelestialBody { Id = 902, Kind = CelestialKind.BlackHole, X = 0f, Y = 5.4f, Z = 0f, Radius = 2.9f },
                    "奇点黑洞（光学引力透镜）", "爱因斯坦弯曲光环 + 多普勒增亮漩涡吸积盘"),
                (new CelestialBody { Id = 903, Kind = CelestialKind.HomePlanet, X = 12.5f, Y = 5.4f, Z = 0f, Radius = 3.1f, SpinAngle = 0.4f },
                    "文明母星（三壳实时 2D 联动）", "实时 2D 地表 + 独立流动云壳 + 瑞利大气散射"),
                (new CelestialBody { Id = 904, Kind = CelestialKind.GasGiant, X = -12.5f, Y = -4.05f, Z = 0f, Radius = 2.35f, HasRings = true, ColorRgba = 0xd9a874ffu, SecondaryColorRgba = 0x855a3effu },
                    "气态环星（丝绸星环 + 行星本影）", "卡西尼环缝 + 纬向剪切云带 + 实时投射环影"),
                (new CelestialBody { Id = 905, Kind = CelestialKind.IceWorld, X = 0f, Y = -4.6f, Z = 0f, Radius = 2.95f, ColorRgba = 0xcce8f5ffu, SecondaryColorRgba = 0x6b9bb8ffu },
                    "冰封行星（木卫二级微裂冰壳）", "珠光冰面高光 + 极细青色冰下裂谷光脉"),
                (new CelestialBody { Id = 906, Kind = CelestialKind.RockyPlanet, X = 12.5f, Y = -4.6f, Z = 0f, Radius = 2.95f, ColorRgba = 0xb88664ffu, SecondaryColorRgba = 0x5c4234ffu, ColonyLevel = 4, OwnerColorRgba = 0xffca5cffu },
                    "殖民岩星（光滑地质 + 夜面灯网）", "细腻地质色层 + 暗面金色殖民城市光网")
            };

            foreach (var (body, title, sub) in specimens)
            {
                _spaceView.BuildOpticalCelestialNode(body, sunLightDir, out var upd);
                upd(0.016f, eye, sunLightDir);
                float labelY = body.Y > 0f ? 1.15f : -8.55f;
                _reviewLabels.Add((new Vector3(body.X, labelY, body.Z), title, sub));
            }
            SetReviewBanner("02 · 天体光学多壳 Shader 与引力透镜黑洞近景", "彻底摒弃粗糙顶点置换，全面升级为天文级光滑多壳光学着色（1920×1080 实机渲染）");
            return;
        }
        if (_review3DStep == 9)
        {
            SaveReviewPlate("02_天体光学与黑洞近景.png");

            // =====================================================================
            // PLATE 3: 戴森巨构五阶演进（原库 helium.spa + HelioGallery 构型 + SpaceFinish）
            // =====================================================================
            _spaceView.SetGalleryStageMode(true);
            _reviewLabels.Clear();
            var eye = new Vector3(0f, 8.5f, 38f);
            _spaceView.SetStageCamera(eye, new Vector3(0f, 0.2f, 0f), 36f);

            var stages = new (Vector3 Pos, int Stage, string Title, string Sub)[]
            {
                (new(-13.5f, 4.6f, 0f), 1, "一阶 · 采集单机 (1/5)", "HCollector + HRelay 初始阵列"),
                (new(0f, 4.6f, 0f), 2, "二阶 · 轨道弧段 (2/5)", "弧形集能群初现恒星轮廓"),
                (new(13.5f, 4.6f, 0f), 3, "三阶 · 完整星环 (3/5)", "多层闭合赤道集能光环"),
                (new(-7.5f, -5.0f, 0f), 4, "四阶 · 多轨云群 (4/5)", "4 组倾角开普勒戴森蜂群"),
                (new(7.5f, -5.0f, 0f), 5, "五阶 · 戴森球壳 (5/5)", "HShell0-7 巨构壳板，星光穿缝而出")
            };

            foreach (var (pos, st, title, sub) in stages)
            {
                var starBody = new CelestialBody
                {
                    Id = 920 + st, Kind = CelestialKind.Star,
                    X = pos.X, Y = pos.Y, Z = pos.Z, Radius = 2.05f,
                    DysonStage = st, ColorRgba = 0xffcf72ffu, SecondaryColorRgba = 0xff7524ffu
                };
                _spaceView.BuildOpticalCelestialNode(starBody, pos + Vector3.Up * 10f, out var upd);
                upd(0.35f, eye, pos + Vector3.Up * 10f);
                _reviewLabels.Add((pos + new Vector3(0f, -4.5f, 0f), title, sub));
            }
            SetReviewBanner("03 · 戴森巨构五阶演进（原库 helium.spa + SpaceFinish 烘焙材质）", "复用 4096² 腔体遮蔽与光伏半片贴图，支持单机 → 弧段 → 星环 → 云群 → 球壳 5 阶成长");
            return;
        }
        if (_review3DStep == 13)
        {
            SaveReviewPlate("03_戴森巨构五阶演进.png");

            // =====================================================================
            // PLATE 4: 六大飞升主力战舰 + 巨型殖民方舟近景特写（全 L2 SpaceFinish 精模！）
            // =====================================================================
            _spaceView.SetGalleryStageMode(true);
            _reviewLabels.Clear();
            var eye = new Vector3(0f, 7.2f, 23.5f);
            _spaceView.SetStageCamera(eye, new Vector3(0f, -0.3f, 0f), 36f);

            var ships = new (Vector3 Pos, SpaceCraftKind Kind, AscensionPath Path, string Title, string Sub)[]
            {
                (new(-9.6f, 3.3f, 0f), SpaceCraftKind.Warship, AscensionPath.Conventional, "01 常规军工 · 主力舰", "FCarrier + 对称宽翼 + 阶梯舰桥"),
                (new(0f, 3.3f, 0f), SpaceCraftKind.Warship, AscensionPath.Mechanical, "02 机械飞升 · 无畏舰", "重型外骨骼龙骨 + 龙门桁架 + 熔橙核心"),
                (new(9.6f, 3.3f, 0f), SpaceCraftKind.Warship, AscensionPath.Psionic, "03 灵能飞升 · 星环圣舰", "修长留白主轴 + 悬浮离心光环 + 紫白星辉"),
                (new(-11.2f, -3.2f, 0f), SpaceCraftKind.Warship, AscensionPath.Genetic, "04 基因飞升 · 利维坦方舟", "流线串联生息舱 + 优雅尾舵 + 柔光脉"),
                (new(-3.7f, -3.2f, 0f), SpaceCraftKind.Warship, AscensionPath.Digital, "05 数字飞升 · 矩阵电子舰", "曜石黑几何骨架 + 精密定向雷达中继阵"),
                (new(3.8f, -3.2f, 0f), SpaceCraftKind.Warship, AscensionPath.Ecological, "06 生态共生 · 温室花瓣舰", "白金船脊 + 玻璃温室穹顶 + 集光翼"),
                (new(11.3f, -3.2f, 0f), SpaceCraftKind.ColonyArk, AscensionPath.Conventional, "跨星殖民方舟", "FLiner 主脊 + 双旋转居住滚筒 + 聚变引擎")
            };

            foreach (var (pos, kind, path, title, sub) in ships)
            {
                var rig = SandboxCraftRig.Create(kind, path, targetSize: 5.8f);
                rig.Position = pos;
                rig.Rotation = new Vector3(0.14f, 0.72f, 0.05f);
                _spaceView.StageRoot.AddChild(rig);
                rig.Update(0.5f, _spaceView.Camera, vpH);
                _reviewLabels.Add((pos + new Vector3(0f, -2.55f, 0f), title, sub));
            }
            SetReviewBanner("04 · 六大飞升主力舰与殖民方舟近景特写（L2 SpaceFinish 精模）", "严格遵循 70-25-5 低饱和宇航配色 + 4K 腔体遮蔽 AO + 三平面舱板法线，绝不堆砌廉价玩具零件");
            return;
        }
        if (_review3DStep == 17)
        {
            SaveReviewPlate("04_六大飞升主力舰近景特写.png");

            // =====================================================================
            // PLATE 5: 六大飞升轨道空间站 / 船坞近景陈列（旋转离心轮 + 完整 SpaceFinish！）
            // =====================================================================
            _spaceView.SetGalleryStageMode(true);
            _reviewLabels.Clear();
            var eye = new Vector3(0f, 8.2f, 23.0f);
            _spaceView.SetStageCamera(eye, new Vector3(0f, -0.3f, 0f), 36f);

            var stations = new (Vector3 Pos, AscensionPath Path, string Title, string Sub)[]
            {
                (new(-8.8f, 3.4f, 0f), AscensionPath.Conventional, "01 常规军工 · 离心轮空间站", "DHub + 旋转 DWheel_6 + 四向光伏翼"),
                (new(0f, 3.4f, 0f), AscensionPath.Mechanical, "02 机械飞升 · 轨道铸造船坞", "DYard + DSlip 船台 + DGantry + 熔炉环"),
                (new(8.8f, 3.4f, 0f), AscensionPath.Psionic, "03 灵能飞升 · 悬浮圣殿站", "CSignature_2 主塔 + 反向悬浮双环 + HRelay"),
                (new(-8.8f, -3.3f, 0f), AscensionPath.Genetic, "04 基因飞升 · 生态共生环坞", "FHabitat + 温室模块 + 旋转生态环"),
                (new(0f, -3.3f, 0f), AscensionPath.Digital, "05 数字飞升 · 精密矩阵枢纽", "DTerminal + 正交导轨 + 测绘天线阵列"),
                (new(8.8f, -3.3f, 0f), AscensionPath.Ecological, "06 生态共生 · 轨道花园环站", "DHub + 放射状玻璃温室群 + HCollector 花瓣")
            };

            foreach (var (pos, path, title, sub) in stations)
            {
                var rig = SandboxCraftRig.Create(SpaceCraftKind.Station, path, targetSize: 5.8f);
                rig.Position = pos;
                rig.Rotation = new Vector3(0.28f, 0.45f, 0f);
                _spaceView.StageRoot.AddChild(rig);
                rig.Update(0.5f, _spaceView.Camera, vpH);
                _reviewLabels.Add((pos + new Vector3(0f, -2.85f, 0f), title, sub));
            }
            SetReviewBanner("05 · 六大飞升轨道空间站与船坞近景特写（全动态自转机构）", "彻底修复缺失灰方块，依托原库 194 件工业精模实现克制、清晰、富有设计感的空间站剪影");
            return;
        }
        if (_review3DStep == 21)
        {
            SaveReviewPlate("05_六大空间站与船坞特写.png");
            GD.Print("SANDBOX_3D_REVIEW_OK");
            GetTree().Quit(0);
        }
    }

    // =========================================================================
    // SOLO HERO CLOSE-UP SHOOTER (`--sandbox-3d-solo <dir>`):
    // 25 full-frame 1920x1080 individual hero renders (6 Celestials + 5 Dyson
    // Stages + 8 Ships + 6 Stations) at guaranteed LOD 2 maximum detail!
    // =========================================================================
    private sealed record SoloShotSpec(
        string FileName,
        string Title,
        string Sub,
        Action<SandboxMain> Setup);

    private SoloShotSpec[]? _soloShots;

    private void Advance3DSoloShoot()
    {
        if (_soloShots == null)
        {
            // Prepare rich live 2D continent texture once for Home Planet close-up
            GenerateWorld(20261215, MapTemplate.Continents, showWelcome: false);
            for (int i = 0; i < 40; i++) _world.StepSimulation(0.25f);
            _terrain.Sync(_world, 2.0f);
            _space.Generate(20261215, StarSystemPreset.SingleStar);
            _spaceView.Bind(_space, _terrain);
            SetSpaceMode(true, silent: true);
            _spaceHud.HideChrome = true;
            _spaceHud.Visible = false;
            _reviewLabels.Clear();

            _soloShots = BuildSoloShotCatalog();
        }

        const int FramesPerShot = 3;
        int shotIdx = _review3DStep / FramesPerShot;
        int subFrame = _review3DStep % FramesPerShot;
        _review3DStep++;

        if (shotIdx >= _soloShots.Length)
        {
            GD.Print("SANDBOX_3D_SOLO_OK");
            GetTree().Quit(0);
            return;
        }

        var spec = _soloShots[shotIdx];
        if (subFrame == 0)
        {
            _spaceView.SetGalleryStageMode(true);
            _reviewLabels.Clear();
            spec.Setup(this);
            SetReviewBanner(spec.Title, spec.Sub);
        }
        else if (subFrame == FramesPerShot - 1)
        {
            SaveReviewPlate(spec.FileName);
        }
    }

    private SoloShotSpec[] BuildSoloShotCatalog()
    {
        var sunKey = new Vector3(42f, 20f, 36f);

        void ShowBody(CelestialBody body, Vector3 eye, Vector3 target, float fov = 34f, float dt = 0.25f)
        {
            _spaceView.SetStageCamera(eye, target, fov);
            _spaceView.BuildOpticalCelestialNode(body, sunKey, out var upd);
            upd(dt, eye, sunKey);
        }

        void ShowCraft(SpaceCraftKind kind, AscensionPath path, float targetSize, Vector3 rot, Vector3 eye, Vector3 target, float fov = 34f)
        {
            _spaceView.SetStageCamera(eye, target, fov);
            var rig = SandboxCraftRig.Create(kind, path, targetSize);
            rig.Position = Vector3.Zero;
            rig.Rotation = rot;
            _spaceView.StageRoot.AddChild(rig);
            rig.Update(0.55f, _spaceView.Camera, _spaceView.ViewportHeight);
        }

        return
        [
            // --- 1. 天体与黑洞（6 张） ---
            new("01_天体_主序恒星.png",
                "01 / 25 · 主序恒星（光学流体对流 + 体积日珥）",
                "真实对流米粒组织 + 临边昏暗 + 丝缕状体积日冕环（1920×1080 单品放大特写）",
                m => ShowBody(new CelestialBody { Id = 901, Kind = CelestialKind.Star, Radius = 3.2f, ColorRgba = 0xffd178ffu, SecondaryColorRgba = 0xff7b26ffu },
                    new(0f, 0.5f, 15.8f), Vector3.Zero)),

            new("02_天体_奇点黑洞.png",
                "02 / 25 · 奇点黑洞（光学引力透镜 + 相对论吸积盘）",
                "黑体事件视界 + 爱因斯坦双拱弯曲光环 + 多普勒增亮漩涡吸积盘（1920×1080 单品放大特写）",
                m => ShowBody(new CelestialBody { Id = 902, Kind = CelestialKind.BlackHole, Radius = 3.1f },
                    new(0f, 0.3f, 17.2f), Vector3.Zero)),

            new("03_天体_文明母星.png",
                "03 / 25 · 文明母星（三壳实时 2D 联动）",
                "实时 2D 地表纹理映射 + 独立流动 Translucent 云层壳 + 瑞利大气散射 + 夜面有机城市灯网",
                m => ShowBody(new CelestialBody { Id = 903, Kind = CelestialKind.HomePlanet, Radius = 3.45f, SpinAngle = 0.42f },
                    new(0f, 0.9f, 16.4f), Vector3.Zero)),

            new("04_天体_气态环星.png",
                "04 / 25 · 气态环星（丝绸星环 + 卡西尼环缝 + 行星本影）",
                "高频纬向剪切云带 + 椭圆形气旋风眼 + 真实投射于环面的行星本影",
                m => ShowBody(new CelestialBody { Id = 904, Kind = CelestialKind.GasGiant, Radius = 2.60f, HasRings = true, ColorRgba = 0xd9a874ffu, SecondaryColorRgba = 0x855a3effu },
                    new(0f, 3.2f, 18.0f), Vector3.Zero)),

            new("05_天体_冰封行星.png",
                "05 / 25 · 冰封行星（木卫二级珠光冰壳）",
                "光滑珠光冰面高光 + 极细青色冰下裂谷光脉 + 淡冰蓝瑞利大气边缘",
                m => ShowBody(new CelestialBody { Id = 905, Kind = CelestialKind.IceWorld, Radius = 3.45f, ColorRgba = 0xcce8f5ffu, SecondaryColorRgba = 0x6b9bb8ffu },
                    new(0f, 0.9f, 16.4f), Vector3.Zero)),

            new("06_天体_殖民岩星.png",
                "06 / 25 · 殖民岩星（光滑地质色层 + 夜面灯网）",
                "细腻宏观地质盆地 + 晨昏散射 + 殖民轨道信标环 + 暗面金色城市灯网",
                m => ShowBody(new CelestialBody { Id = 906, Kind = CelestialKind.RockyPlanet, Radius = 3.45f, ColorRgba = 0xb88664ffu, SecondaryColorRgba = 0x5c4234ffu, ColonyLevel = 4, OwnerColorRgba = 0xffca5cffu },
                    new(0f, 0.9f, 16.4f), Vector3.Zero)),

            // --- 2. 戴森巨构五阶演进（5 张） ---
            new("07_戴森_1阶采集单机.png",
                "07 / 25 · 戴森巨构 · 一阶 采集单机 (1/5)",
                "原库 helium.spa HCollector + HRelay 初始集能阵列，4096² SpaceFinish 光伏与腔体遮蔽材质",
                m => ShowBody(new CelestialBody { Id = 921, Kind = CelestialKind.Star, Radius = 2.6f, DysonStage = 1, ColorRgba = 0xffcf72ffu, SecondaryColorRgba = 0xff7524ffu },
                    new(0f, 4.6f, 15.8f), Vector3.Zero, 34f, 0.35f)),

            new("08_戴森_2阶轨道弧段.png",
                "08 / 25 · 戴森巨构 · 二阶 轨道弧段 (2/5)",
                "集能阵列沿赤道轨道展开为宏观弧段，初现恒星工程尺度",
                m => ShowBody(new CelestialBody { Id = 922, Kind = CelestialKind.Star, Radius = 2.6f, DysonStage = 2, ColorRgba = 0xffcf72ffu, SecondaryColorRgba = 0xff7524ffu },
                    new(0f, 4.8f, 16.0f), Vector3.Zero, 34f, 0.35f)),

            new("09_戴森_3阶完整星环.png",
                "09 / 25 · 戴森巨构 · 三阶 完整星环 (3/5)",
                "闭合赤道集能光环（MultiMesh 合批 + 滞回三级 LOD），环抱沸腾主序恒星",
                m => ShowBody(new CelestialBody { Id = 923, Kind = CelestialKind.Star, Radius = 2.6f, DysonStage = 3, ColorRgba = 0xffcf72ffu, SecondaryColorRgba = 0xff7524ffu },
                    new(0f, 5.4f, 16.4f), Vector3.Zero, 34f, 0.35f)),

            new("10_戴森_4阶多轨云群.png",
                "10 / 25 · 戴森巨构 · 四阶 多轨云群 (4/5)",
                "4 组不同倾角开普勒轨道戴森蜂群交错运行，呈现立体恒星工程压迫感",
                m => ShowBody(new CelestialBody { Id = 924, Kind = CelestialKind.Star, Radius = 2.6f, DysonStage = 4, ColorRgba = 0xffcf72ffu, SecondaryColorRgba = 0xff7524ffu },
                    new(0f, 6.2f, 23.0f), Vector3.Zero, 34f, 0.35f)),

            new("11_戴森_5阶戴森球壳.png",
                "11 / 25 · 戴森巨构 · 五阶 戴森球壳奇观 (5/5)",
                "HShell0-7 分纬度巨构壳板合拢，保留几何呼吸缝隙让恒星炽光穿透而出",
                m => ShowBody(new CelestialBody { Id = 925, Kind = CelestialKind.Star, Radius = 2.6f, DysonStage = 5, ColorRgba = 0xffcf72ffu, SecondaryColorRgba = 0xff7524ffu },
                    new(0f, 5.4f, 21.0f), Vector3.Zero, 34f, 0.35f)),

            // --- 3. 六大飞升主力舰 + 殖民方舟 + 采矿舰（8 张） ---
            new("12_舰船_01常规军工主力舰.png",
                "12 / 25 · 常规军工 · 主力战舰（L2 SpaceFinish 精模特写）",
                "FCarrier 主脊 + 对称宽光伏翼 + 阶梯舰桥 · 经典克制宇航实用主义美学",
                m => ShowCraft(SpaceCraftKind.Warship, AscensionPath.Conventional, 7.2f,
                    new(0.16f, 0.72f, 0.05f), new(0f, 3.2f, 10.2f), new(0f, -0.1f, 0f))),

            new("13_舰船_02机械飞升无畏舰.png",
                "13 / 25 · 机械飞升 · 无畏战舰（L2 SpaceFinish 精模特写）",
                "重型非对称外骨骼龙骨 + 龙门桁架吊臂 + 深嵌窄缝熔橙反应堆核心",
                m => ShowCraft(SpaceCraftKind.Warship, AscensionPath.Mechanical, 7.2f,
                    new(0.14f, 0.78f, 0.04f), new(0f, 3.0f, 10.6f), new(0f, -0.1f, 0f))),

            new("14_舰船_03灵能飞升星环圣舰.png",
                "14 / 25 · 灵能飞升 · 星环圣舰（L2 SpaceFinish 精模特写）",
                "纤长留白白金主轴 + 环抱悬浮离心光环 + 克制紫白星辉点睛",
                m => ShowCraft(SpaceCraftKind.Warship, AscensionPath.Psionic, 7.4f,
                    new(0.18f, 0.68f, 0.05f), new(0f, 3.2f, 10.8f), new(0f, -0.05f, 0f))),

            new("15_舰船_04基因飞升利维坦方舟.png",
                "15 / 25 · 基因飞升 · 利维坦战舰（L2 SpaceFinish 精模特写）",
                "修长流畅串联生息舱段 + 侧翼优雅共生舱体 + 柔光生物脉动槽（杜绝恶心肉瘤）",
                m => ShowCraft(SpaceCraftKind.Warship, AscensionPath.Genetic, 7.2f,
                    new(0.18f, 0.70f, 0.05f), new(0f, 3.3f, 10.2f), new(0f, -0.1f, 0f))),

            new("16_舰船_05数字飞升矩阵电子舰.png",
                "16 / 25 · 数字飞升 · 矩阵电子舰（L2 SpaceFinish 精模特写）",
                "冷峻曜石黑精密几何骨架 + 对称定向雷达/中继抛物面阵 + 冰青细光路",
                m => ShowCraft(SpaceCraftKind.Warship, AscensionPath.Digital, 7.2f,
                    new(0.16f, 0.76f, 0.04f), new(0f, 3.1f, 10.2f), new(0f, -0.1f, 0f))),

            new("17_舰船_06生态共生温室花瓣舰.png",
                "17 / 25 · 生态共生 · 温室花瓣舰（L2 SpaceFinish 精模特写）",
                "白金修长船脊展开对称玻璃温室穹顶与舒展集光翼 + 暖绿柔和内透光",
                m => ShowCraft(SpaceCraftKind.Warship, AscensionPath.Ecological, 7.2f,
                    new(0.18f, 0.72f, 0.05f), new(0f, 3.3f, 10.2f), new(0f, -0.1f, 0f))),

            new("18_舰船_07跨星殖民方舟.png",
                "18 / 25 · 跨星殖民方舟（L2 SpaceFinish 精模特写）",
                "FLiner 超长主脊 + 双组反向自转离心居住滚筒 + 尾部大推力聚变引擎",
                m => ShowCraft(SpaceCraftKind.ColonyArk, AscensionPath.Conventional, 7.4f,
                    new(0.16f, 0.74f, 0.05f), new(0f, 3.2f, 10.6f), new(0f, -0.1f, 0f))),

            new("19_舰船_08恒星资源采集舰.png",
                "19 / 25 · 恒星资源采集舰（L2 SpaceFinish 精模特写）",
                "紧凑工业采矿作业舰体 + 前置能量集束采集阵 + 货舱模块",
                m => ShowCraft(SpaceCraftKind.Harvester, AscensionPath.Mechanical, 7.0f,
                    new(0.18f, 0.72f, 0.05f), new(0f, 3.2f, 10.2f), new(0f, -0.1f, 0f))),

            // --- 4. 六大飞升轨道空间站 / 船坞（6 张） ---
            new("20_空间站_01常规军工离心轮站.png",
                "20 / 25 · 常规军工 · 离心轮轨道空间站（动态自转特写）",
                "DHub 核心枢纽 + 自转 DWheel_6 大型居住离心轮 + 四向对称光伏翼阵",
                m => ShowCraft(SpaceCraftKind.Station, AscensionPath.Conventional, 7.4f,
                    new(0.24f, 0.42f, 0f), new(0f, 4.8f, 10.2f), new(0f, -0.1f, 0f))),

            new("21_空间站_02机械飞升铸造船坞.png",
                "21 / 25 · 机械飞升 · 轨道铸造船坞（动态自转特写）",
                "DYard 主坞架 + DSlip 舰艇滑道 + DGantry 龙门吊臂 + 熔炉重工环",
                m => ShowCraft(SpaceCraftKind.Station, AscensionPath.Mechanical, 7.4f,
                    new(0.22f, 0.52f, 0f), new(0f, 4.4f, 10.4f), new(0f, -0.1f, 0f))),

            new("22_空间站_03灵能飞升悬浮圣殿.png",
                "22 / 25 · 灵能飞升 · 悬浮圣殿空间站（动态自转特写）",
                "CSignature_2 中轴圣塔 + 上下反向悬浮离心双环 + 伴飞 HRelay 中继星",
                m => ShowCraft(SpaceCraftKind.Station, AscensionPath.Psionic, 7.2f,
                    new(0.16f, 0.38f, 0f), new(0f, 3.8f, 14.4f), new(0f, -0.15f, 0f))),

            new("23_空间站_04基因飞升生态环坞.png",
                "23 / 25 · 基因飞升 · 生态共生环坞（动态自转特写）",
                "FHabitat 生态核心舱 + 环形旋转共生培育环 + 柔和青绿生物光槽",
                m => ShowCraft(SpaceCraftKind.Station, AscensionPath.Genetic, 7.2f,
                    new(0.24f, 0.45f, 0f), new(0f, 4.6f, 10.4f), new(0f, -0.1f, 0f))),

            new("24_空间站_05数字飞升矩阵枢纽.png",
                "24 / 25 · 数字飞升 · 精密矩阵枢纽站（动态自转特写）",
                "DTerminal 几何核心 + 正交高精度导轨 + 大口径深空测绘天线阵列",
                m => ShowCraft(SpaceCraftKind.Station, AscensionPath.Digital, 7.4f,
                    new(0.24f, 0.48f, 0f), new(0f, 4.6f, 10.4f), new(0f, -0.1f, 0f))),

            new("25_空间站_06生态共生花园环站.png",
                "25 / 25 · 生态共生 · 轨道花园环站（动态自转特写）",
                "DHub 中央花芯 + 放射状玻璃温室花瓣舱群 + 外围 HCollector 集光叶翼",
                m => ShowCraft(SpaceCraftKind.Station, AscensionPath.Ecological, 7.4f,
                    new(0.26f, 0.44f, 0f), new(0f, 5.2f, 10.2f), new(0f, -0.1f, 0f)))
        ];
    }

    private void SaveReviewPlate(string fileName)
    {
        var img = GetViewport().GetTexture().GetImage();
        string full = Path.Combine(_review3DDir, fileName);
        img.SavePng(full);
        GD.Print("SAVED_3D_REVIEW " + full);
    }
}
