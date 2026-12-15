using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace Cosmos.Tests;

internal static partial class Program
{
    private const int Seed = 20261212;
    private const long Day = 86_400;
    private const long Year = 365 * Day;
    private const double Tolerance = 1e-10;

    public static int Main(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        Console.OutputEncoding = Encoding.UTF8;
        if(args is ["--ember-archive",var emberArchive]){Console.WriteLine(EmberArchiveTests.Run(emberArchive));return 0;}
        if(args is ["--ember-logic",var emberLogic]){Console.WriteLine(EmberLogicTests.Run(emberLogic));return 0;}
        if(args is ["--lake-archive",var archive]){Console.WriteLine(LakeArchiveTests.Run(archive));return 0;}
        if(args is ["--lake-logic",var output]){Console.WriteLine(LakeLogicTests.Run(output));return 0;}
        if (args is ["--qa04" or "--qa06", var directory]) return GenerateArchiveCase(args[0], directory);
        var path = args switch
        {
            [] => null,
            [var file] => file,
            ["--report", var file] => file,
            _ => ""
        };
        if (path is not null && !path.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
        {
            Console.Error.WriteLine("用法  dotnet run -c Release --project Tests/Tests.csproj -- [--report] [报告.md] 或 --qa04 / --qa06 全新目录");
            return 2;
        }

        var cases = new (string Name, Func<string> Run)[]
        {
            ("S039–049　矿源、港口、精炼、航班与船籍", ForgeLogicTests.Run),
            ("S050　锻星版接续与存档隔离", ForgeArchive),
            ("S051–059　旋转城、三代家人及供需转向", HavenLogicTests.Run),
            ("S060　旋城版跨代迁移与存档隔离", HavenArchiveTests.Run),
            ("S061–069　湖岸变迁、运冰、防护与议会", LakeLogicTests.Run),
            ("S070　湖岸版三线百年档案与接续", LakeArchiveTests.Run),
            ("S071–082　恒星工程、跨代远航和遗迹继承", EmberLogicTests.Run),
            ("S083　重光版历史接续与重演", EmberArchiveTests.Run),
            ("S029–037　行星际考察与两处冰原的调查证据", IceLogic),
            ("S038　探冰版接续与存档隔离", IceArchive),
            ("S017　合港版旧中继接续与版本保护", StationArchive),
            ("S017–026　轨道站出资、舱运、值班和维护", StationTests),
            ("S013　初轨档只读接续与格式保护", SurveyArchive),
            ("S013–S014　巡天、日暴与清理", SurveyTests),
            ("S003　旧档接续与截断恢复", OrbitArchive),
            ("S006–S010　气象星窗口、货批、分离回收和渔港响应", OrbitalProgram),
            ("W01　天气边界与排班缓存", CheckWeatherSettlement),
            ("W03　城址与传承", SurfaceTownContinuity),
            ("W04　完整对照指令参数", CompareFacilityInputs),
            ("W07　年初同秒旧指令接续", MigrateCommandBoundary),
            ("W08　调轨重排、起飞与抵达边界", RevisedLaunchWindows),
            ("W10　局地天气快进", FindLocalWeather),
            ("W12　重联回执按航次计一次信任", UniqueDockReports),
            ("W13　远端只读和根历史备份", ReadOnlySectors),
            ("W15　议会授课与时代保持", SurfaceTeaching),
            ("W16　基因栽培与季节耗水", SurfaceLivingWater),
            ("W18　重复造林与露矿", SurfaceLandscapeLimits),
            ("R1　局部天气与水土结算", PathsWater),
            ("R1　取粮、传承、时代保持与回退", PathsPeople),
            ("R1　倍速、查图与重演", PathsClock),
            ("R1　远航版年界接续", PathsLegacy),
            ("T02　整数时钟、暂停与自然变暗", Clock),
            ("T02　固定种子连续 3 次，逐年比对 100 年", Replay),
            ("T03　岁灯系层级与初始参数", Bodies),
            ("T04　目标时刻与母子轨道", Orbits),
            ("T05　恒星调光与三颗行星的受光", Light),
            ("T06　三颗行星的 36 区与邻接边界", Regions),
            ("T07　半径、间距与光度边界", Limits),
            ("T07　确认、过期、重复指令与记录", Commands),
            ("T08　预览取消与调轨还原", Cancel),
            ("QA01　白湾与石脊的固定农地估算", Harvest),
            ("T04 / T08　连续 10,000 日逐日复核", Benchmark),
            ("T09 / T11　双文明开局与 A、B、C 三局收支", FirstWinter),
            ("T10　人口增长、连续饥荒与恢复", Demography),
            ("T12　迁徙门槛、承载量与余数分配", Allocation),
            ("T12 / T13　资源、文化对换及两种决策", Culture),
            ("T13　年末迁徙、次年生产与重复入账防护", Migration),
            ("T14　白湾因果链与历史快照", Causes),
            ("T15　参数范围与跨局隔离", Parameters),
            ("T15 / T16　三个冬天各重演三次，十年对照", Rehearsal),
            ("QA02 / T16　百年账本、年度摘要与存续报告", Ledgers),
            ("T17　实投赐粮、期初库存与年末收支", GrantFood),
            ("T17　赐粮边界、多笔入账与迁入地", GrantTargets),
            ("T18　三种光序、36 区与空港对照", SignalCoverage),
            ("T19　四种干涉的取消、确认和指令顺序", FourTools),
            ("T20　同年去重、跨年异常与口述记忆衰减", SignalEvidence),
            ("T20　迁徙前后目击范围与文明知识边界", LocalMemory),
            ("T22　追溯迁徙、赐粮和闪光的不同来源", TraceInterventions),
            ("T23　白湾同种子重开、操作重放与十年复算", ReplayWinter),
            ("T25　按事件快进、关注范围与自动暂停", JumpEvents),
            ("T26　版本、中文路径、非默认参数与秒级续跑", SaveFormat),
            ("T27　校验和、内容损坏与版本不兼容", InvalidFiles),
            ("QA04 / T27　截断主档与上一份有效备份", RecoverBackup),
            ("T28　写入失败、干涉前快照与十份轮换", RotateSnapshots),
            ("T28 / T32　同一快照另存两条独立历史", ForkHistory),
            ("T29　同刻对照、跨年副本对齐与多项差异", AlignCopies),
            ("T30　同秒指令、结算点与历史回放", ReplaySteps),
            ("T31　B 与 C 两条历史各十个磁盘断点续跑", DiskContinuations),
            ("T31 / T32　同秒中途读档与长期口述记忆", InterruptedSequence),
            ("T33　地质时钟、宜居中断与随机流", GeologicalClock),
            ("T34　微生物休眠、恢复与灭绝", Dormancy),
            ("T34　复杂生态与持续失宜退化", EcologicalRegression),
            ("T35　智慧种群、文明名额与首城停表", FirstCity),
            ("T36　播种边界、取消与回退分支", Seeding),
            ("T36　启迪进度、资格与重复确认", Inspiration),
            ("T37　农业前置、研究队列与工业化", Industry),
            ("流畅版　两条农业路线、逐年八时代与施工重载", CityGrowth),
            ("流畅版　共同发射、预设开局与年中启迪", CityGates),
            ("流畅版　八时代逐栋评级与三道工序", ArchitectureLevels),
            ("流畅版　世界种子、地区和门牌风格", ArchitectureSeeds),
            ("流畅版　施工重载、粮食影响与新城创立", ArchitectureRestore),
            ("流畅版　九类设施、升级与材料守恒", FieldGrowth),
            ("流畅版　缺粮救援、停航复航与存读档", FieldDispatch),
            ("流畅版　实际装卸、封路、积压与复通", IndustryTrips),
            ("流畅版　岗位、工分与逐日复演", IndustryWorkers),
            ("流畅版　跨年岗位经验、气候干预与运粮调度", IndustryContinuity),
            ("流畅版　电网、医疗、救援、货运、科研与星港", IndustryServices),
            ("U01　流畅版原档、年界生态分支及回看", EcologyArchiveBaseline),
            ("U02–03　林木共享、批次扣账与旧货", EcologyLedger),
            ("U05　满仓复通及跨年重演", EcologyReopen),
            ("U06　矿山耗竭后继续清运", EcologyMine),
            ("U07–08　流域用水、草场与渔获", EcologyWaters),
            ("U09　双文明百年逐日、加速与资源复演", EcologyCentury),
            ("U09　不同结算时点的备份、重演与故障恢复", EcologyRestoreCuts),
            ("U09　十万历史读取路径的内容校验与副本隔离", EcologyVerifiedReads),
            ("U10–11　地址、旧址和候选落点", FrontierOrigins),
            ("U12　共同迁出额度与补给", FrontierSupply),
            ("U13　营地、回撤和定居", FrontierCamp),
            ("U14–15　城镇兴衰与产业", FrontierIndustry),
            ("U16　拓荒百年与关键时刻存读", FrontierReplay),
            ("U16　资源版年界接续及旧历史隔离", FrontierArchives),
            ("U17　双文明旧版接续及年中拒绝", CouncilArchive),
            ("U18　相遇、借道与真实转运场", CouncilBorder),
            ("U19　多方争粮、预留与承诺", CouncilGrain),
            ("U20　自治与并回、旧约和在途信", CouncilCharters),
            ("U21　四方百年三路径与分合断点", CouncilReplay),
            ("U22　工号、收藏与两条历史", KinFollow),
            ("U23　亲属与逐城生死账", KinCensus),
            ("U24　出勤、工龄与迁居", KinShifts),
            ("U25　三代履历和故居", KinInheritance),
            ("U26　跨年读档与旧版接续", KinReplay),
            ("U27　实物库存与无法追溯的旧材料", InventorySplit),
            ("U28　原料、在制品、用电和工时", MillBatches),
            ("U29　报价、预留与撤单", TradeReserve),
            ("U30　换乘、停运、折返和复通", TradeJourney),
            ("U31　三城对照与跨年存档", TradeReload),
            ("U32　水位、林量与两类灾害", EnvironmentResponse),
            ("U33　营地人口、巡诊和道路叠加", RealRescue),
            ("U34　重建与异地安置", RebuildAfterDamage),
            ("U35　灾害与救援跨年读档", RescueReads),
            ("U36　两星同号地区与独立装货", DistinctOffices),
            ("U37　发射窗口、交会与维护", LaunchRecord),
            ("U38　营地、建城、断供和复通", ColonyLedger),
            ("U38　转运场等候与重新签收", LandingDelay),
            ("U39　两恒星的接收时刻与重新联络", LongDistance),
            ("U39　三恒星系与六文明独立推进", SixSocieties),
            ("U40　跨星切镜、读档与年界接续", FlightReplay),
            ("U40　长期离线、重新查询与两段光程", FarReturn),
            ("U40　大档核验、篡改识别与备份隔离", PassageArchiveIntegrity),
            ("T38　科研劳动力、材料收支与饥荒暂停", ResearchCosts),
            ("T39　政区扩展、末城消亡与遗址保留", Territories),
            ("T40　十个宜居种子与两组环境对照", NaturalBalance),
            ("M5　地质与社会交界的存读档、分支和回放", EvolutionSaves),
            ("M5 / M6 / M7　旧版存档提示与原件保护", LegacyFiles),
            ("T41　跨文明援粮、安全口粮和双向守恒", FoodExchange),
            ("T41　接触范围、知识交换和研究资格", KnowledgeExchange),
            ("T42　信任、拒绝、违约与逐年账本", TrustLedger),
            ("T43　天文研究、观测台和常规观测任务", Observatory),
            ("T43　重复目击、异常归档与证据隔离", ArchiveSignals),
            ("T44　通信、轨道前置与自主申请资格", StationProposal),
            ("T44　单文明独立建设与末期存续", IndependentStation),
            ("T45　项目标记、所有权和年表定位", StationIdentity),
            ("T46　中断、保留投入与恢复施工", StationPause),
            ("T46　维护费用、离线与复机", StationUpkeep),
            ("T47　双方逐年共同出资与材料来源", Contributions),
            ("QA03 / T47　轨道建设前后十处磁盘断点", StationSaves),
            ("T48　合作预设三次独立快进验收", CooperativeRuns),
            ("T49　远汐来信、两座工业城与各自的中继站", InterstellarOpening),
            ("T50　发射坐标、独立编号与在途队列", MessageQueue),
            ("T51　同侧、对侧和非整数光程", LightTravel),
            ("T51　飞行期间调轨与回传重新测距", FrozenRoute),
            ("T52　相同的信号、不同的年末决定", ReplyOrSilence),
            ("T53　接触、警戒和本地目击相互隔离", FirstContact),
            ("T53　跨年在途、接收者或发送者消亡", EndOfCivilization),
            ("T54　空港、传统聚落与中继文明的区别", SkyRequests),
            ("T54　如约回应、不同光序和沉默三条历史", SkyRequestBranches),
            ("T55　同秒信号的逐项重放、快进与对照", RadioTimeline),
            ("T55　存档中的消息来源、交付与重复保护", RadioIntegrity),
            ("QA03 / T55　跨行星收发前后十处磁盘断点", RadioSaves),
            ("QA02 / M8　双城百年逐日与快进、库存及援粮守恒", CooperativeCentury),
            ("QA04 / T58　异常档案、指令与名称隔离", ArchiveInputSafety),
            ("QA04 / T58　白湾备份续跑、双坏档与 M7 兼容", ArchiveCompatibility)
        };
        var failed = 0;
        var details = new StringBuilder();
        var timer = Stopwatch.StartNew();
        foreach (var test in cases)
        {
            try
            {
                var result = test.Run();
                details.AppendLine($"## 通过 · {test.Name}").AppendLine().AppendLine(result).AppendLine();
            }
            catch (Exception error)
            {
                failed++;
                Console.Error.WriteLine($"{test.Name}\n{error}");
                details.AppendLine($"## 失败 · {test.Name}").AppendLine()
                    .AppendLine($"    {error.GetType().Name}  {error.Message}").AppendLine();
            }
        }
        timer.Stop();
#if DEBUG
        const string mode = "Debug";
#else
        const string mode = "Release";
#endif
        var report = $"""
            # 白湾寒潮 · {Core.World.EditionName} {Core.World.BuildVersion} 内核与存档回归

            通过 {cases.Length - failed}/{cases.Length} 组，失败 {failed} 组。总耗时 {timer.Elapsed.TotalMilliseconds:F1} ms。

            - 运行时间 {DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}，规则版本 {Core.World.RuleVersion}、{Core.World.EcologyRules}、{Core.World.FrontierRules} 至 {Core.Chapter.Rules(Core.World.ReleaseChapter)}，固定种子 {Seed}
            - {RuntimeInformation.FrameworkDescription}，{RuntimeInformation.OSDescription}，{RuntimeInformation.ProcessArchitecture}，{mode}
            - 含 M1 至 M7 共 75 组回归。T31 和 QA03 使用独立磁盘目录保存与重载，覆盖收粮、迁徙、建站与跨行星收发。
            - 本报告只验证 C# 模拟和读写。镜头、回放高亮与界面另由客户端验证，T24、T56 的多人记录已按用户要求免除，最终试玩由用户验收。
            - A 仅自然变暗，B 另将岬海调至 1.08，C 在 B 的基础上追加 60 粮。M2 的 C 组使用开局参数，M3 与 M4 的 C 组在局中确认赐粮指令。
            - 复测命令  dotnet run -c Release --project Tests/Tests.csproj -- 报告.md

            {details}
            """.ReplaceLineEndings("\n");
        Console.WriteLine(report);
        if (path is not null)
        {
            string absolute = Path.GetFullPath(path);
            Directory.CreateDirectory(Path.GetDirectoryName(absolute)!);
            File.WriteAllText(absolute, report.TrimEnd() + "\n", new UTF8Encoding(false));
        }
        return failed == 0 ? 0 : 1;
    }

    private static void Check(bool condition, string context)
    {
        if (!condition) throw new InvalidOperationException(context);
    }

    private static void Equal<T>(T expected, T actual, string context)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new InvalidOperationException($"{context}，预期 {expected}，实测 {actual}");
    }

    private static void Near(double expected, double actual, string context, double epsilon = Tolerance)
    {
        if (!double.IsFinite(expected) || !double.IsFinite(actual) || Math.Abs(expected - actual) > epsilon)
            throw new InvalidOperationException($"{context}，预期 {expected:R} ± {epsilon:G3}，实测 {actual:R}");
    }
}
