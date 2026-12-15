# 星工版三维资产工作流

## 四个可编辑工程

|工程|用途|设计数|导出文件|
|---|---|---:|---|
|[habitat.blend](habitat.blend)|旋转城骨架、住区、商业楼群、温室、六类外伸建筑|39|[GLB](habitat.glb) · [清单](habitat.json)|
|[drydock.blend](drydock.blend)|站体、舱段、光伏翼、港口、船坞、工业设施|81|[GLB](drydock.glb) · [清单](drydock.json)|
|[flotilla.blend](flotilla.blend)|客货船、探路船、探测器、通信与测绘卫星、着陆器、旧航程载具|64|[GLB](flotilla.glb) · [清单](flotilla.json)|
|[helium.blend](helium.blend)|采集器、转送节点、不同纬度的球壳板|10|[GLB](helium.glb) · [清单](helium.json)|

每个工程是按部件排列的模型库，默认显示近景集合。需要对照时，在大纲视图切换 Near、Medium、Distant 集合的视图开关。编辑某个部件时，在编辑模式移动顶点。对象在陈列台上的位置和缩放用于排版，成品用游戏安装位置。不要对陈列台应用物体缩放或移动原点。零件集合完整装配后的样子见[实机图鉴](../../Reports/星工版-实机图鉴.html)。[试制工程](../Haven/Haven.blend)保留第一版旋转城的装配与运动参考。

## 一次修改怎样交付

1. 在 Blender 5.2.1 LTS 中编辑模型。保留 `SpaceArt` 自定义属性、对象名和各级枢轴，使用 [yard.py](../Haven/yard.py) 登记过的材料名。文件里的本地网格是 Blender Z 轴向上，导出为游戏 Y 轴向上。每个部件 L0 远、L1 中、L2 近。三档对接点保持一致，依次增加三角面。保留开关灯编码，静态网格不要合并独立活动关节和货物。
2. 从项目根目录运行 PowerShell 7。若修改的是已有 `.blend`，运行 `.\Tools\BuildSpaceArt.ps1 -FromModels -Set flotilla`。若修改的是 Python 建模源，运行 `.\Tools\BuildSpaceArt.ps1 -Set flotilla`。省略 `-Set` 可处理四库。默认只写入新建的 `.local/space-assets-*`，审阅输出后用相同命令加 `-Publish` 发布。脚本生成模式会把同名旧工程先备份到临时目录。人工编辑后优先用 `-FromModels`，防止被脚本覆盖。
3. [publish.py](publish.py) 在独立后台进程导出 GLB，重新读取其中的局部顶点、法线、索引和材料，检查缺件、退化面和方向后转换为游戏网格。GLB 的陈列位置不进入运行库。网格从 glTF 逆时针转换为 Godot 顺时针。形状相同的块按 SHA-256 去重，压缩后写入 Client 下的四个 `.spa`，由 Cosmos.csproj 嵌入。发布时一起保存工程、建模脚本、GLB、清单和运行库。游戏不要求玩家安装 Blender。
4. `.\Tools\Review.ps1 -SpaceArt Draft -FromSource` 在私有隐藏桌面静音预检，当前机器须允许创建私有桌面。正式发行用 `.\Tools\Build.ps1`，再用 `.\Tools\Review.ps1 -SpaceArt Uhd` 对解压后的游戏复测。旧航程用 `-SpaceArt Uhd -Scenes chapter`。性能检查用 `-SpaceArt Speed -Scenes space,haven,station,forge,ice` 串行运行。万台压力试验用 `-SpaceArt Stress`，仅在复制的源码中加入测试场景。

## 模型与模拟的边界

[SpaceArt.cs](../../Client/SpaceArt.cs) 只按名称与精度取一次网格。场景里的飞行记录、人员、灯光、任务、开合动作、载货和拾取由原有系统持有。近景保留机械细节，中景保留结构和关节，远景保留三维体积和透空。旋转城按舱位分别计算投影尺寸，常用分界为 32 与 160 像素，采用双向阈值抑制抖动。戴森展厅按区段合批并独立选档。共用网格不等于合并身份。

戴森工程展示厅与普通存档分开。单机、弧段、环、两类云群及整壳式是艺术构型预览。恒星工程的自主制造、建设、输能、损坏与维修仍按原规划后续开发。

## 烘光版 0.14.2 · 表面烘焙

四套可编辑的 Blender 工程继续作为建模源。烘焙阶段位于导出之后，独立使用项目自带 .NET 8 在 CPU 上计算。图集随游戏加载，编辑器的材质预览只显示基础材质。可在[游戏前后对照](../../Reports/烘光版-材质对照.html)中查看最终结果。

1. 修改模型后仍用 `.\Tools\BuildSpaceArt.ps1 -FromModels`。脚本在暂存区生成网格并调用 [BakeSpace.ps1](../../Tools/BakeSpace.ps1)，包含只更新单库的情形。未重做的库读取 Client 中已发布的版本。加 `-Publish` 一起发布。只编辑[表面生成器](SurfaceBake)时，可运行 `.\Tools\BakeSpace.ps1`，确认后用 `.\Tools\BakeSpace.ps1 -Publish` 重烘。
2. [Occlusion.cs](SurfaceBake/Occlusion.cs) 为每个去重部件建立独立三角形层次包围盒，用余弦分布的半球射线求局部遮蔽。以部件最大轴向跨度的 9.8% 为有效距离，命中权随距离衰减。近、中、远顶点分别采 48、24、12 条射线。长筒端点向面内收，减少被端盖遮住的顶点把整段筒壁压暗的问题。
3. [Part.cs](SurfaceBake/Part.cs) 从近景网格按索引连接和法线抽取面积足够的共面块，局部投影至一张 4096² 单通道图集。每个有效采样点用 24 条射线，边缘留一像素。UV 为独立图块坐标，缺省用零。屏幕像素覆盖图集 1–4 个纹素时渐变到顶点采样，避免跨图块过滤。曲面与细杆直接使用顶点遮蔽。独立运动的部件间不烘固定阴影。
4. [Plating.cs](SurfaceBake/Plating.cs) 从周期高度场和材料差异生成涂层舱板 1024²、拉丝合金 512²、光伏半片 512²。RG 编码法线斜率，B 为相对明暗，A 为粗糙度差。细节纹理按零件局部坐标三平面投影，集光翼按实体电池片间距对齐。近景使用多级纹理过滤和屏幕导数淡出，中远景跳过纹理采样。UV2 存顶点遮蔽、光伏类别及近景频率或中远标记。无标记的程序化结构、灯具及诊断模式沿用原有表现。
5. [SpaceFinish.cs](../../Client/SpaceFinish.cs) 校验四个原网格库的 SHA-256，从 `cavity.sbf` 按库及网格偏移按需读顶点数据。图集及 `plating.sbf` 的三张细节图共用。游戏入口不依赖 Blender、烘焙器或外部贴图。日照、高光、供电、掩食、活动关节和拾取仍实时计算。
6. 后台用 `.\Tools\Review.ps1 -SpaceArt Uhd -Scenes space,haven,station,forge,survey,ice,chapter` 复核。带 `.plain.png` 的画面临时关闭表面处理，随后在同一镜头上开启并核对世界摘要。用 `-SpaceArt Speed -Scenes space,haven,station,forge,ice` 单独测性能。保留早期试制对照，正式交付以版本目录的发行程序为准。
