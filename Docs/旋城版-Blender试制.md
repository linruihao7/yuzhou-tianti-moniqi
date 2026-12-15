# 旋转城 Blender 试制记录

2026-12-14　用户「那就按照你的建议引入 Blender 建模工作流吧，先拿旋转城做一个建模效果对比给我看看，测试还是在后台进行」。依据星际规划 §04–06、11 和 S052、058、059，沿用旋城版 S5.0。仅作独立对比，不覆盖发布包，不开启 S061。后台 Blender 与 Godot 隐藏桌面静音由主窗口负责，禁止前台与 24 小时长跑。GPT-6.3 Astra 并行。

|任务|分工与写入|依赖和验收|状态|
|---|---|---|---|
|B1|arcskin，Art/Haven/hull.py|Sector、Greenhouse，沿用轴位、舷窗避让，曲壳窗带、精细骨架|已复验|
|B2|arcbay，Art/Haven/wings.py|Signature 2、3 和 Street，生态花园、转运港和阶梯城市，遵循既有悬臂接口|已复验|
|B3|arcframe，Art/Haven/axle.py|Frame、Stator，旋转与静止轴分离，轴承、桥体、环梁|已复验|
|B4|主窗口，其他 Art/Haven、Tools、临时副本预览接入、Docs、Reports、.local|共用几何 API、材质、Blender 源文件、GLB、游戏内 A/B 同步实拍、核对镜头、点选、动效与帧时间|已复验|

路径 Art/Haven/。主窗口提供 yard.py，代理只写其模块 def build(g, form, style, variant): ...，按单一部件调用，g 每次新建。全用游戏本地坐标 X右 Y上 Z外径向，长度为原游戏单位。公用 g.box(center, size, mat, bevel=0, rot=None) 直角箱或真倒角单段箱，rot 可传 mathutils.Matrix 3x3；g.cyl(a,b,r,mat,n=12,r2=None) a 到 b 的圆柱/台，r2 为 b 半径；g.ring(center, axis, inner, outer, depth, mat, n=32) 空心圆环，深度沿 axis；g.beam(a,b,w,mat,h=None) 方梁；g.mesh(verts,faces,mat) 单材质，右手法向，非退化，单面朝外。g.part(name) 后续几何分组命名，尽量每模板 3–9 组，英文名，默认一组也可。点与尺寸 tuple 或 Vector，角度弧度，不需 import yard，不要调用 bpy.ops。材料字符串 porcelain(珍珠白)/pearl(浅银)/slate(深蓝灰)/ink(深凹)/titanium(钛)/steel(银蓝金属)/brass(鎏金)/copper(铜)/teal(孔雀蓝绿)/aqua(青绿玻璃)/glass(深蓝玻璃)/solar(靛蓝)/leaf(深绿)/ice(浅蓝灯)/mint(薄荷灯)/honey(暖灯)/red(红灯)/amber(橙黄标识)，灯依通电状态。目标精致复古未来风航天建筑，珍珠白陶瓷弧壳与钛金属，深色内凹底、黄铜收边、点缀蓝绿色和暖灯。优先独特轮廓，细节有主次，避免盒子堆叠或全是小灯条。

## 预定镜头

同一时刻同机位，远看六级三环和母星，中景观察花园与转运港，特写看住区、外环楼群与连桥。保留轴线和公转方向，短片连续缓慢环绕，两版同速，检查开头、中间和结尾。实际机位、输出和检验结果见后续记录。

## 完成与复现

2026-12-14　B1–B4 通过试制复核，待用户选择方向。[互动对照](../Reports/旋转城-Blender对照/旋转城对比.html) · [16 秒短片](../Reports/旋转城-Blender对照/旋转城-双屏实机.mp4) · [数据、限制和实跑日志](../Reports/旋转城-Blender对照/说明.md) · [完整源文件](../Art/Haven/Haven.blend)。

- 在第 390.6 日的六级城记录 112 个部件安装点。按原始本地轴装入 96 个新件，保留旧站、固定泊位等 16 个原件。后台重新开启 Blender 5.2.1 LTS 工程，533 对象、23 个母件，安装点最大误差 0.00000028，三环运动通过。重新导出与实拍版本 GLB 的 SHA-256 一致，均为 `CDA00C3161A831B4FAEC59848C8E8CF964362C714AEBF77513CE5DCDCC1F4E95`。
- 对照初稿后调整了构图和曲面平滑。实拍使用游戏原着色器、住户与旋转逻辑。12 组同机位各拍 A、B，并拍新版断电状态，另有 384 对动态帧。重通电测试最初假定立即复亮，检查原规则后修正测试，要求先封舱、维修再开放。没有改模拟规则。8 次近景拾取通过。互动页用脚本验证 13 组切换、拖动、影片模式、25 张原图尺寸和文内链接。
- 4K 主机测试两组均触及 240 帧上限。末帧三角形 254,412 → 613,464，批次 48 → 48。正式合入前应补远景网格切换并评估多城负载、其余样式与建设阶段。本轮保持第六期 S061 未开始。正式包 SHA-256 仍为 `E7761B1CF04E1DADEE6B8BB1E75D92DEB1A29A209026A63DE36EF152E76F1445`。

### 从 Blender 到实机

在项目根目录运行 PowerShell 7。以下命令按需单独运行。构建输出写入新的 `.local/arc-kit-*` 文件夹。预览脚本在 `.local/arc-*` 下生成独立源码副本、临时用户目录与渲染结果。只在副本中插入入口、相机与网格替换三处接口。所有渲染均经 Review 的私有隐藏桌面，音频使用 Dummy。

1. 从已有布局生成完整工程和部件库，用 `.\Tools\BuildHavenBlender.ps1`。如需换用新的游戏布局，先运行 `.\Tools\Review.ps1 -HavenBlender Layout`，将输出的 `frames/assembly.json` 路径传给构建脚本的 `-Layout` 参数。当前试制需保留 23 种母件。
2. 美术编辑打开 `Art/Haven/Haven.blend`。在带 `library_key` 的母件下编辑共享网格，保留枢轴、部件名和 yard.py 内的材料名。物体变换应改在母件下的子物体上。可另存后用 `.\Tools\BuildHavenBlender.ps1 -EditedBlend .\Art\Haven\Haven.blend` 将指定工程导出，参数换成实际另存路径。只生成部件库，不会重写源文件。
3. 核对 KIT_ROOT 内的 `Haven.glb` 和 `Haven.json` 后，把二者一起更新到 `Art/Haven/`，对应的编辑版源文件单独保留。GLB 是局部原点对齐的库，整城预览请用 .blend。游戏装配和灯光处理见 `Art/Haven/HavenReview.cs`。
4. `.\Tools\Review.ps1 -HavenBlender Draft` 预览 720p。改用 `Compare` 产出 4K 图片和交互检查，用 `Speed` 分别采集 30 秒数据，用 `Film` 录制。需逐项串行。以 `.\Tools\ComposeHavenBlender.ps1 -Trial .local/arc-0288b799a` 为例，替换为 Film 返回的 REVIEW_ROOT，使用 FFmpeg 合成。对照报告保存在 Reports，临时目录无需跟随交付。

