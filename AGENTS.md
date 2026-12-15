# 宇宙天体模拟器 · 工作恢复协议

用户要求上下文压缩后按原规划接续，测试全部在后台进行。此文件随仓库保存。每次恢复工作时先核对当前用户请求，规划文件作为项目规格使用。用户明确追加或修改的要求另行记录，保留原文和出处。对话摘要仅用于定位。

1. 在项目根目录使用 PowerShell 7 执行 `.\Tools\Resume.ps1`。它校验规划书及清单原件、进度的 64 行规格、依赖与证据，显示 [接续记录](Docs/接续记录.md)、当前任务和原文章节索引。查看 `git status --short` 及最新提交，保留尚未提交的工作。
2. 按本轮任务重读原文。例如 `.\Tools\Resume.ps1 -Stage M2 -Chapters 4,6,8,12,21`，或 `.\Tools\Resume.ps1 -Stage M2 -Full`。参数不够时分批读取，不以缩写覆盖原始公式、单位、边界、前置条件和验收方法。确认本轮用户指示、原计划、已选实现参数三者的区别。
3. [原规划](Docs/宇宙天体模拟器制作规划书.md) 和 [原清单](Docs/制作任务清单.csv) 是 2026-12-12 的 1.0 版基线。若哈希异常，先与版本库基准及桌面原件比对，保留差异，不能为通过测试擅改哈希或覆盖原件。合法改版要并存旧版本，明确用户授权、差异及影响。
4. 开始新阶段时更新 [接续记录](Docs/接续记录.md) 的当前目标、已验证的上一版、未决事项，工作分段后更新断点。每个检查点同步 [进度](制作任务进度.csv) 的状态和证据及接续记录的「验收进度」行，原清单的前八列保持原文。验收以实跑日志为准，真人试玩与长跑未做时不可标已通过。完成后运行 `.\Tools\Resume.ps1 -SelfTest`。阶段构建及报告使用独立名称，保留以前的验收包。
5. 在该工程使用独立 Godot .NET 工具链。脚本见 [README](README.md)。数值与客户端验证用 `.\Tools\Build.ps1`，可加 `-TestOnly`。渲染仅用 `.\Tools\Review.ps1` 的私有隐藏桌面，禁止前台回退、系统键鼠注入或录制用户桌面。不要启动可见编辑器或游戏进行测试。

## 星际文明演化的接续

恢复脚本同时运行 `Tools/ResumeOrbit.ps1`，检查[星际规划](Docs/星际文明演化更新规划.md)与[原清单](Docs/星际文明演化更新清单.csv)指纹、[S/X 进度](星际文明演化更新进度.csv)的 90 行规格、前置和证据。按[接续记录](Docs/接续记录.md)顶部的最近断点复核。同步更新 CSV 进度和 [Excel 工作副本](outputs/01a268f9-b910-7031-9d9a-07b54803b1d7/星际文明演化更新进度.xlsx)。主线与可选研究分列，实际人日未记录时留空。S012 为首段，S016 为一期完整交付。

## 多代理开发与验收（2026-12-13 起）

仅适用于本仓库及其子目录。用户指定统一使用 **GPT-6.3 Astra**，由主窗口判断思考档位和是否并行。下方各版本说明仅供追溯，当前任务和验收范围以用户最新要求及接续记录为准。

### 分工与模型

- 主窗口负责核对需求、划分模块、确定接口和验收条件、调度、集成、独立复核与交付。按可独立验收的功能模块分派，每个模块新开一个独立上下文。同一模块的补修可交回原代理。简单问答、单点小改和轻量文档修订可由主窗口直接完成。仅主窗口派发任务，子代理不再转派。
- 主窗口和所有子代理统一使用 `gpt-6.3-astra`。主窗口模型由会话环境决定，本文件无法切换已启动的会话。派发时显式指定 `model="gpt-6.3-astra"`、`fork_turns="none"` 和 `reasoning_effort`，选用支持该模型的角色。若模型不符或不可用，如实说明限制，不擅自换用其他模型。并发席位用尽时排队。
- 主窗口按复杂度与风险选档，可随任务调整。简单核查用 `low`，常规开发用 `medium`，渲染、交互或跨模块排错用 `high`，模拟规则、存档兼容或复杂耦合用 `xhigh`。大型架构和高风险重构按需使用 `max` 或 `ultra`，持续性疑难排查可用 `persistent`。

### 任务交接与并行

1. 主窗口派发前，在 [接续记录](Docs/接续记录.md) 或对应阶段工作记录维护任务清单。每项写清任务编号、用户原话及出处、对应规划章节与清单编号、目标与边界、依赖及接口约定、负责人、可写文件和输出目录、验收条件与当前状态。已有资料用路径和章节引用。将相关原话、必要约束和资料位置一并发给子代理，确保其不依赖主窗口的聊天历史。
2. 子代理先读本文件，按开头的恢复步骤核对本轮相关原文、当前版本与未提交改动。只写分配范围，保留用户及其他代理的修改。若需要调整共用接口或超出范围，先向主窗口报告，由主窗口协调。用户中途改动需求时，主窗口同步更新记录并通知相关代理，重新核对受影响的结果。
3. 接口明确、依赖已满足、写入范围与输出互不冲突时可并行。共享文件、未定接口、相同构建目录或共用测试存档的任务先隔离或串行。渲染和性能测试由主窗口统一排期，逐项运行，避免其他重负载影响结果。所有代理遵守上方后台静音规则，禁止前台回退。用户已取消全部 24 小时长跑，未经用户重新要求不得启动。

### 验收与压缩恢复

- 子代理交回变更文件、关键决策及理由、接口影响、验证命令与实测结果、证据路径、未测项和已知问题。主窗口对照原始要求检查实际差异与证据，集成后复测关键路径和跨模块联动。高风险改动可另派独立上下文复核。未通过的任务退回修正并复验，自动验收与用户亲自试玩分开记录。
- 主窗口统一维护共享进度和断点，在派发、交接、阻塞和验收时更新任务状态、已验证版本、证据和下一步。压缩或换会话后，先按开头步骤恢复，再对照任务清单、现有文件、代理及后台进程状态核实哪些任务仍在执行、哪些已经完成。避免重复派发、覆盖成果或重复启动测试。仅凭对话摘要或代理口头结论不得标记通过。

## 第三至七期工作入口

- 用户连续授权剩余五期并要求完成自动验收后等本人试玩。读 [最新工作记录](Docs/余下五期-工作记录.md) 及更新规划第 05、06、07 节与 U17–U40，按本轮阶段查原规划第 6、10–13、18、20 章。所有测试限无窗口或私有隐藏桌面、静音。不要启动第二份并行长跑。脚本模式及阶段证据见工作记录。
- 下文为各旧版本历史说明。

## 0.9.13 拓荒版

- 当前任务是[文明演化更新规划](Docs/文明演化更新规划.md)第 04、06、07 节，U10–U16。另读原规划第 6 章。资源版长跑及用户验收仍单独记录。所有复核限后台静音。正常玩法 F1.0，格式 6，saves-frontier，E1.0 先按旧规则重演到年界后另存。原清单和第一期发布包保留。
- 关注 Core/Frontier*.cs、Survival、Development 及地表 Main.Frontier*、VistaVillage 和 VistaLand。城镇、队伍、母城与原址分开登记。统计人口时，文明总数已含队伍，城镇行与在途分开核对。不要把营地再次计作新居民。
- 复核包和百年地图用 `Tools/CheckFrontier.ps1 -IncludePackage`。从实测记录重建互动图用 `Tools/FrontierAtlas.ps1` 和 `Tools/SurfaceReport.ps1 -Frontier`。实机用 `Tools/Review.ps1 -FrontierOnly` 及 `Tools/SurfacePace.ps1`，私有桌面静音串行。
- QA07 的 `Tools/Endurance.ps1 -Mode Status` 配 `-Ecology` 查看资源版，配 `-Frontier` 查看拓荒版。两版独立目录、共享互斥锁，排队时间不计入测试。各自完成后以相同开关执行 `-Mode Verify`，再按对应版本复算。U09、U16 及原 T 项分开记，勿重复启动。
- 以下各节是对应版本历史说明。

## 0.9.12 资源版

- 新要求对应 [文明演化更新规划](Docs/文明演化更新规划.md)第一期 U01–U09。基准和[更新清单](Docs/文明演化更新清单.csv)不改，[执行进度](文明演化更新进度.csv)独立于 T01–T64。每次接续都读[当前断点](Docs/接续记录.md)及最新用户要求。所有测试仍限后台静音。
- 白湾、远汐和部落的正常游戏使用 E1.0 与格式 5，独立 saves-ecology。固定人口教学实验和历史回归保留 M7.2。旧世界须经完整核验后按年界另存，LegacyYears 之前的年度摘要按旧规则计算。旧档目录只读。资源在 Core/Ecology*.cs，货物与配额见 Industry、WorkYard、Survival，身份按星球、地区及资源类型确定。不得从镜头状态、面板或地表树木数量推算产出。
- 先运行 Tools/Baseline.ps1 和 Tools/Build.ps1。前者读取 0.9.11 发布程序集，后者生成资源版试玩包、样档和账表。Tools/Review.ps1 复核旧玩法和实况，加 -EcologyOnly 核对双分辨率新机制，-EcologyFilm 在隐藏桌面录制五分钟。Tools/MeasureEcologyArchives.ps1 测 10 万历史，Tools/SurfacePace.ps1 是正式 600 秒测试，加 -Bay -Short 复测白湾。性能测试独立跑。不要用小样替代正式结果。
- QA07 用 Tools/Endurance.ps1 -Ecology -Mode Status 独立查询，完成再用 -Ecology -Mode Verify 复核。未取得连续 24 小时记录前保留待核。未加 -Ecology 时仍指原 M8。不要并行启动两份长跑，不重复拼接采样，不把旧版报告记给新版。
- Tools/Resume.ps1 核对 79cfbe8 的提案、阅读版、40 项清单与进度副本，按 UTF-8 正文和 LF 换行校验。重建手册用 Tools/EcoGuide.ps1，重建长测图用 Tools/SurfaceReport.ps1 -Ecology。已有交付物可用 Tools/CheckEcology.ps1 -IncludePackage 复算，无需重建或启动游戏。完整长跑结束后另加 -IncludeEndurance。

## 0.9.11 流畅版

- 处理地表加速，沿用 M7.2、格式 4 和 saves-industry。Build、Review 和 IndustryAudit 指向流畅版，保留旧包与验收进度。[接续记录](Docs/接续记录.md) 和 [性能实测](Reports/流畅版-验证.md) 记录测试范围。
- VistaVillage.Batches 在同一变换内合并矩形、实线和多边形。切换变换、交给原生圆形、圆弧、折线或 TransportSprites 绘制前必须先 Submit。保留每个不透明立面的点选轮廓。VistaLand 只在工作线程准备数据，纹理交给主线程。道路缓存依赖地块、聚落顺序与几何，地表印迹按道路坐标及建设状态更新。更改几何或像素叠加方式要复核缓存失效。
- 按顺序运行 Tools/Build.ps1、Tools/Review.ps1 和 Tools/SurfacePace.ps1。后者在私有桌面解压实测远汐双文明 600 秒，加 -Bay -Short 可补测白湾双城 30 秒。不要并行跑两个性能测试。两次运行都有 1 倍、4 倍、12 倍、缩放、暂停和独立逐年摘要重演。Tools/CompareSurface.ps1 -Csv Reports/流畅版-画面像素.csv 对照街巷版。Tools/SurfaceReport.ps1 读取两版短测和远汐长测生成交互对照页。
- 旧说明中的 Build、Review 指向均为对应历史版本。QA05 地表长测与 QA07 的 24 小时内存观察分别验收。

## 0.9.10 街巷版

- [用户要求和交付](Docs/接续记录.md)、[对照](Reports/街巷版-地表复测/地表修复对照.html)和[复测](Reports/街巷版-验证.md)。Build 和 Review 指向街巷版，M7.2 和格式 4 不变，实业版存档目录继续共用。保持旧包、原规划和 M8 的验收状态。
- VistaVillage.Freight 在原地形路线两端分配装卸位，CityAccess 接到城市街口，Depth 控制遮挡与点选。Workstations 预留工位及设备活动范围。VistaLand.Shoals 负责水域，Main.MapLabels 负责名牌。车道让行影响画面与跟车，真实生产、封路、送达仍由内核负责。
- 隐藏桌面 Review 验证 --vista --surface、--styles 和 --fields。核对 ROAD_LAYOUT 的 324 组、PICK_OK、MERGE_OK、STREET_OK、WORKSTATIONS_OK、MAP_LABELS_OK、SHORE_OK 和 INDUSTRY_OK。地表复测页用相对路径引用同级实业版原图、街巷版各组截图，不要只移动 HTML 文件。

## 0.9.9 实业版

- [本轮要求与断点](Docs/接续记录.md)、[验证](Reports/实业版-验证.md)、[操作](Docs/实业版-试玩说明.txt)、[六步物流实测](Reports/实业版-城外/物流实测.html)。Build 和 Review 指向独立实业版。规则 M7.2，存档格式 4，专用 saves-industry。读取 M7.1 必须先验证旧重演，再核实新版共同历史，拒绝不一致的旧档，不覆盖旧存档。旧版 M8 长跑单独保留。
- 年初人手和库存、车载、车程及历年出勤进入 Core/Industry.cs 与 WorkYard.cs。年中确认道路、气候等变更前固定已完成部分，IndustryView.cs 为只读视图。Survival 和 DevelopmentHistory 只接收可用粮、送达的材料和样本，勿再依据屏幕动画新增收益。检查 Tests/IndustryTests.cs、ServiceTests.cs 和旧 T13。
- 实机在 Client/VistaVillage.Shifts.cs 安排在场工人，Main.IndustryView.cs 负责跟随与封路。继续用隔离渲染的 --vista --fields，除了 TERRAIN_OK、HABITAT_OK、OUTPOSTS_OK 和 27 条 FIELD_FRAME，核对 INDUSTRY_OK 的工号、97 天场存和送达差额。用户亲自试玩验收。

## 0.9.8 林野版

- [用户原话和交付](Docs/接续记录.md)和[验证记录](Reports/林野版-验证.md)。Build 和 Review 指向独立林野版，旧包与 M8 长跑分开。继续沿用 M7.1、格式 4 和用户亲自试玩验收的安排。
- VistaLand.Habitat 记录林木根部、淡水接点、林缘及邻近道路，配合 Parcels 分用途用地，按道路全宽复核弯道。Earthworks 决定清场和裸土地面，保留林道所接的树。VistaVillage.Grounds 负责林道、渠首、供电线和入口，Farmland、CivicSites、EnergySites 与对应 Rural、Services、Science 分别绘制各业态。不同布局只改变表现，切勿在绘制中重算模拟产出。
- 实机检查继续使用 --vista --fields。核对 TERRAIN_OK、HABITAT_OK、OUTPOSTS_OK 和 27 条 FIELD_FRAME 年份。资源点、院内通行、首建、扩建与昼夜参考[图鉴](Reports/林野版-城外/城外图鉴.html)，[新旧对比](Reports/林野版-城外/选址对比.html)引用山麓版旧图，#grow-1 等入口可拖动比较同地块施工。

## 0.9.7 山麓版

- [用户原话和交付](Docs/接续记录.md)和[验证记录](Reports/山麓版-验证.md)。Build 和 Review 指向独立山麓版。保留原包、M8 独立长跑、M7.1 和格式 4。
- VistaLand.Forest 在绘制山体时记录岩坡轮廓。VistaLand.Parcels 对整块用地和道路宽度检查陆地与坡脚，矿场可选 Parcel.Adit 是场地局部坐标。没有可靠岩壁则采用露天采坑，不生成假山。VistaLand.Earthworks 和 Shader 使施工清场、露岩与泥土融入地表材质，按用地和等级更新。VistaVillage.Adit 与 Rural 负责矿洞、窄轨、作业与施工。
- --vista --fields 增加 12 个单独起点的 108 处用地、道路宽度及矿洞触点检查和同机位施工对照。调整地图时请复核 TERRAIN_OK 和[原址对照](Reports/山麓版-城外/选址对比.html#site)。[新旧对照](Reports/山麓版-城外/选址对比.html)引用 0.9.6 图片。[新版图鉴](Reports/山麓版-城外/城外图鉴.html)的年份与 FIELD_FRAME 对照。

## 0.9.6 拓野版

- [用户原话和交付](Docs/接续记录.md)和[验证记录](Reports/拓野版-验证.md)。Build 和 Review 现指向独立拓野版。旧包、M8 长跑、规则 M7.1 和存档格式 4 保留。
- 城外设施在 Core/FieldNetwork.cs，根据城镇发展史和年报预演安排施工、生产与调度。LocalSupply.Production 同时用于年末材料入账。不得将木材、矿料、运输和救援重复记入库存。基地平时训练，缺粮时运送物资。
- VistaLand.Parcels 依据可用陆地和定居顺序分配地块，二次寻路绕开建筑。VistaVillage.Fields、Grounds、Rural、Services 和 Science 绘制道路、车辆和作业。Main.FieldView 管理 B 键清单、定位及跟车。
- Review 的 --vista --fields 在隔离桌面检查 27 次建设、运输路线、农时、救援和双城开局，输出 65 张实机图。[城外图鉴](Reports/拓野版-城外/城外图鉴.html)中的等级年份来自渲染记录 FIELD_FRAME，若调整种子或建造顺序需同步核对。此前 --styles、--cities 和双分辨率回归仍运行。

## 0.9.5 风土版

- [用户原话和交付](Docs/接续记录.md)及[验收证据](Reports/风土版-验证.md)。Build、Review 现指向独立风土版。保留 0.9.4 和 M8 长跑。存档格式 4、经济规则 M7.1 沿用。
- CityArchitecture.Tradition 和 LocalTheme 给出地方风格。每组五个普通地块是四个当地风格、一个其他风格，地标与普通公共设施均为主风格。地表见 VistaVillage.Locales、Courts、Quarters 与 Ancient、Metropolis 文件，水寨共用 Streets.Piers 计算可行走位置和栈桥绘制。外观变化不另计资源。
- Review 的 --vista --styles 从三个种子取 72 个地标等级、24 幅全城与 12 幅夜景，并核对栈桥上居民足点。若调整风格或种子，须核对[城镇图鉴](Reports/风土版-风格/城镇图鉴.html)表格与截图文件名。#plate 用于同代对照。页面的上一版对照依赖 Reports/建筑版-风格 中的图片。

## 0.9.4 建筑版

- [用户要求及断点](Docs/接续记录.md)与[交付报告](Reports/建筑版-验证.md)。沿用规则 M7.1 和格式 4。当时的 Build 和 Review 指向 Builds/白湾寒潮-建筑版 和 Reports/建筑版-*，保留历史目录。QA07 仍为原 M8 的独立长跑。
- Core/CityArchitecture.cs 按种子、地点、时代和门牌重算建筑风格。年度收成与短缺影响下一年的建造速度。等级由有效天数决定，不改经济和人口。区域创立与启迪处理见 Core/CityAges.cs。Client/VistaVillage.Inspect.cs 处理建筑点击，Main.ArchitectureSeed.cs 处理新世界，Tests/ArchitectureTests.cs 覆盖成长与读档。
- 私有桌面 Review 包含 --vista --cities 及 --vista --styles。后者用三个种子跑八时代，每种主风格采三级实机图。若改种子或风格映射，核对 [建筑图鉴](Reports/建筑版-风格/建筑图鉴.html) 的 table 与渲染记录中的 STYLE 行。页面 #plate 为中世纪对照图。

## 0.9.3 文明版

- 最新要求与完成情况见 [接续记录](Docs/接续记录.md) 和 [后台验证](Reports/文明版-验证.md)。星球首页的「从部落开始」直接到达原初星海的第一处聚落，点击星球继续进入双城合作。城镇面板打开八个时代，点击铜牌旧屋可查看保留的建筑样式。
- Core/CityAges.cs 从原有账本识别八个时代。存档依然使用规则 M7.1、格式 4，DevelopmentState.Stage 是原有经济层级，面向玩家的时代用 CityAges.Name。施工起点由研发、启迪或入轨时间还原。建筑、道路、居民与桥梁在 Client/VistaVillage.*、Client/VistaLand.*。Client/Main.CityChecks.cs 对应正式包 --vista --cities 回归。
- Build 和 Review 在该版本指向 Builds/白湾寒潮-文明版 和 Reports/文明版-*，保留星系版及 M8 目录。Review 在私有桌面验证解压包和八时代。历史验收进度不变，M8 长跑仍需独立核验。

## 0.9.2 星系版

- 用户希望全景也有真实空间感，保留已认可的行星近景。先读[接续记录](Docs/接续记录.md)中用户两次反馈和[验证记录](Reports/星系版-验证.md)。游戏内点「星系全景」，空格公转，左键环绕，中键平移，滚轮移动相机，G 切换轨道，H 隐藏界面，Home 复位，点行星切换到近景。
- 全景在 Client/VistaSpace.System.cs、Sun.cs、Firmament.cs、Debris.cs 四个 VistaSpace 分文件中。按模拟时间驱动位置，近景沿用原独立时钟。工具默认写入 Builds/白湾寒潮-星系版 和 Reports/星系版-*，Review -Film 录制星系图。保留 9352a11、5d03b9a 的独立证据与 M8 后台任务。

## 0.9.1 轨道版

- 继承下方两条观察偏好。用户进一步反馈「宇宙场景我觉得还是有些违和，就是感觉一个贴图在移动，没有真实感」。详见[接续记录](Docs/接续记录.md)和[轨道版验证](Reports/轨道版-验证.md)。开场拖动环视，V 低轨，R 看日出，H 隐藏操作，仍可直接点星球降落。
- 近景的相机、三维球体、投影与遮挡在 Client/VistaSpace*.cs，材质在 Client/Orbit*.cs。星系全景跟随模拟，近景有独立的表现时间。规则 M7.1 和格式 4 不变。旧版交付物在 Builds/白湾寒潮-轨道版 和 Reports/轨道版-*。0.9.0 为 5d03b9a，保留历史交付包和证据。M8 后台任务独立处理。

## 0.9.0 观察版

- 优先阅读 [接续记录](Docs/接续记录.md) 开头的用户反馈与两条选择。首屏星球，一次点击到地表，点居民跟随，观察为主。详细功能由 F2 进入。以反馈更新主要体验，原始规划和清单分别留作验收基准。
- 0.9.0 沿用 M7.1 和格式 4，入口在 Client/Main.Vista*.cs，星空、地表和城镇在 Client/Vista*.cs。该版本的交付物在 Builds/白湾寒潮-观察版 和 Reports/观察版-*。用户要求免去外部两轮，不替用户宣告最终验收。保留 M8 压缩包、证据和长跑目录。观察版路径、核验方法与已知边界见 [验证记录](Reports/观察版-验证.md)。

## M8 用户变更与后台任务

- 先读 [验收变更](Docs/M8-验收变更.md)。用户已免除 T24、T56 的多人记录，由用户在完整版本中验收。历史阶段报告按当时事实保留。
- `.\Tools\Endurance.ps1 -Mode Status` 只查询。已有测试运行时请保留它的压缩包和独立目录，避免并行重复长跑。重新编译可使用另一个源码副本。若长跑已完成，先核对 `.\Tools\Endurance.ps1 -Mode Verify` 和 QA05 原始帧数据，按依赖更新进度和接续记录。无完整 24 小时证据不得放行。T63 还需核对用户最终反馈。
