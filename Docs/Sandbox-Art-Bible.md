# 宇宙天体模拟器 · 美术风格圣经与资产重构规格清单（先审后装版）

- **暂存审核根目录**：`Art/Sandbox/Review/`（审核批准前 **严禁改动 `Client/` 运行时渲染代码**）
- **本机工具链**：
  - 3D 建模与渲染：`I:\Apps\Blender 5.2.1\blender.exe`（Blender 5.2.1 LTS，内置 Python 3.13.13，引擎标识符 `'BLENDER_EEVEE'`，注意中文界面下 Principled BSDF 节点默认名为 `'原理化 BSDF'`，因此脚本必须按 `node.type == 'BSDF_PRINCIPLED'` 或清空重建 `nodes.new('ShaderNodeBsdfPrincipled')` 查找，绝不硬编码英文节点名！）
  - 2D 精灵与源文件：纯 Python 3.13（`zlib`+`struct` 零外部依赖写无损 RGBA PNG）+ 本机 `I:\Apps\Aseprite 编译\编译程序\bin\aseprite.exe` 批量封装原生 `.aseprite` 可编辑工程！

---

## 一、3D 太空资产规范（`Art/Sandbox/Review/3D/`）

### 核心视觉原则
- **彻底消灭“纯色光滑球”**：每颗天体都必须拥有多层次 3D 几何结构（真实凹凸地形/陨石坑/裂谷/多层半透明大气与云壳/碎石环/日珥/喷流），呈现硬科幻电影级的宏大尺度与材质对比（哑光岩面 vs 拉丝金属 vs 强自发光能量核心）。
- **材质兼容性**：面向 Godot 4 glTF 2.0 导入，所有材质使用 `Principled BSDF`（`Base Color`、`Metallic`、`Roughness`、`Alpha`、`Emission Color`、`Emission Strength`）并可辅以程序化节点烘焙或顶点色/细分多材质槽，确保在 Blender EEVEE 预览与导出 `.glb` 后外观高度一致！

### 资产清单（共 20 个精细 3D 主体模型）

#### A. 天体与奇观巨构（7 件，输出至 `celestials.blend` + 独立 `glb/*.glb`）
1. `Star_Main`：主序恒星 — 细分球体热对流多材质斑块 + **6 道弯曲 3D 立体日珥磁环** + 半透明外层日冕球壳。
2. `BlackHole_Singularity`：奇点黑洞 — 纯黑事件视界球 + 亮金白引力透镜光子环 + **多层倾斜扭曲漩涡吸积盘（橙金内核→电紫螺旋外盘）** + **南北两极相对论高能喷流锥束**。
3. `Dyson_Megastructure`：戴森巨构 — 双倾角装甲桁架主环 + **36 块错落角度金属集能帆阵列** + **8 座青金发光能量枢纽节点塔** + 内向聚能导轨支架。
4. `Planet_HomeWorld`：文明母星 — 3D 凹凸雕琢大陆/山脊/海洋盆地（多材质分区：深海/浅海/绿陆/沙岸/雪峰）+ 独立外层半透明云层壳 + 蓝色大气散射壳 + 轨道遥测星环。
5. `Planet_RockyColony`：殖民岩石星 — 3D 环形陨石坑与峡谷隆起 + 多片夜间金橙色殖民城市光簇 + 轨道护盾信标柱。
6. `Planet_GasGiant`：气态环星 — 略扁椭球 + 丰富纬向风暴条带与立体涡旋眼 + **三层同心半透明星环（内尘环、暗缝、外冰环）** + 一圈 3D 立体碎石环带块。
7. `Planet_IceWorld`：冰封星 — 雕琢冰原板块与**深邃青色发光冰下裂谷** + 极地冰晶尖塔群。

#### B. 六大飞升阵营 3D 舰队与轨道站（13 件，输出至 `fleets.blend` + 独立 `glb/*.glb`）
每条飞升路线包含 **1 艘主力战舰 (`Warship_<Path>`)** + **1 座轨道空间站 (`Station_<Path>`)**，外加 1 艘旗舰级跨星方舟 **`ColonyArk_Grand`**：
1. `Conventional`（常规军工）：装甲重型战列舰（双联装主炮塔、散热翼、白金钢甲、蓝离子尾焰）；多辐旋转离心轮空间站（含停靠坞臂）。
2. `Mechanical`（机械飞升）：重工铁甲无畏舰（前部熔岩橙等离子攻城炮、外露装甲肋骨与齿轮盘、双排烟囱）；巨型铁砧环轨道铸造船坞。
3. `Psionic`（灵能飞升）：白金与悬浮紫水晶大教堂舰（分离悬停水晶羽翼、中央发光灵能晶核、无传统推进器）；悬浮菱形圣殿尖塔+环绕符文环。
4. `Genetic`（基因飞升）：有机几丁质骨肋利维坦母巢舰（翠绿与品红发光孢子囊、曲线生物尾鳍）；活体轨道巨茧生态巢。
5. `Digital`（数字飞升）：暗黑曜石+霓虹青多面体矩阵母舰（镂空棱架内核、环绕悬浮数据棱晶）；旋转霓虹超立方体数据枢纽站。
6. `Ecological`（生态共生）：白金翠绿叶翼太阳帆生态舰（中段透明玻璃生态穹顶+内置绿洲）；绽放花瓣状旋转生态花园环站。
7. `ColonyArk_Grand`：巨型跨星殖民方舟（长桁架脊柱、3 组旋转黄金生态居住滚筒、前部冰盾舰艏、4 组青色聚变主引擎喷口）。

### 3D 审核渲染图鉴（`Art/Sandbox/Review/3D/renders/`，全部 `1920×1080` EEVEE 实机打光渲染）
1. `01_star_system_panorama.png`：宏大星系全景构图（恒星+戴森巨构+母星+环星+黑洞喷流+6 阵营舰队同框）。
2. `02_celestials_closeup_grid.png`：7 大天体与巨构近景棚拍陈列板（带干净灯光与背光边缘光）。
3. `03_fleets_6paths_showcase.png`：6 路线主力战舰 + 殖民方舟 3/4 视角大阅兵阵列。
4. `04_stations_6paths_showcase.png`：6 路线轨道空间站 3/4 视角精细特写阵列。
5. `3d_validation_report.json`：全自动拓扑/面数/包围盒/GLB 导出质检报告。

---

## 二、2D 地表像素美术规范（`Art/Sandbox/Review/2D/`）

### 核心视觉原则（对标 WorldBox 高辨识度简洁像素风）
- **统一像素尺度**：
  - 核心建筑：`24×24 px`（奇观巨塔 `Monolith` 与时代 7 `Launchpad` 为 `24×32 px`，高耸醒目）。
  - 单位角色：`16×16 px`（2 帧：待机帧 + 行动/攻击帧）。
  - 船只：`20×16 px`（6 路线各 1 艘专属造型）。
  - 自然与地表微件：`16×16 px`（12 种）。
- **1px 深色轮廓 + 45° 左上受光 + 3~4 阶色阶**：每个像素块严格对齐整数网格，外圈统一 1px 深色调色描边（非生硬纯黑），杜绝糊边、杜绝杂色噪点、杜绝扁平矩形糊弄。
- **6 大飞升分支四维强制区分色板**：
  - `Conventional`（常规）：描边 `#26160c` | 墙体 `#e8cfa0/#c4a26d` | 屋顶 `#c84b36/#f0b840` | 旗帜暖金
  - `Mechanical`（机械）：描边 `#141923` | 钢甲 `#68778c/#3e4859` | 铜齿 `#c98830` | 发光核心 `#ff7b1a/#ffe066`
  - `Psionic`（灵能）：描边 `#200c38` | 白金 `#f5f0e6/#d8ccb8` | 金边 `#f2c44d` | 紫晶 `#b84dff/#f0b8ff`
  - `Genetic`（基因）：描边 `#0f2418` | 几丁壳 `#543866/#362245` | 生物质 `#34c759/#7eff78` | 孢子囊 `#ff4da6`
  - `Digital`（数字）：描边 `#091224` | 暗钢 `#182947/#253e66` | 霓虹青 `#2ce8ff/#c4ffff` | 矩阵紫 `#7d6bff`
  - `Ecological`（生态）：描边 `#132b16` | 古木 `#7a4b2a/#52301a` | 叶冠 `#38b848/#8af05e` | 灵花 `#ff9ec7/#fff078`

### 2D 资产清单（共 74 帧独立像素精灵）
- **建筑（36 张）**：6 路线 × `[hall, house, barracks, harbor, monolith, launchpad]`
- **单位（20 帧 = 10 兵种 × 2 帧）**：`civilian`, `settler`, `warrior`, `mech`, `psion`, `biobeast`, `drone`, `guardian`, `deer`, `wolf`
- **船只（6 张）**：6 路线各 1 艘 `ship_<path>`（木帆战船 / 钢铁无畏舰 / 悬浮灵能舟 / 活体骨船 / 霓虹气垫艇 / 叶帆精灵舟）
- **自然微件（12 张）**：`tree_oak`, `tree_pine`, `tree_snow`, `tree_palm`, `tree_eco`, `volcano`, `ore_stone`, `ore_iron`, `ore_gold`, `ore_crystal`, `ruins`, `farmland`

### 2D 审核图鉴与源文件（`Art/Sandbox/Review/2D/`）
- 散图源：`sprites/buildings/`, `sprites/units/`, `sprites/ships/`, `sprites/nature/`
- 原生 Aseprite 可编辑工程：`aseprite/buildings_6paths.aseprite`, `aseprite/units_animated.aseprite`, `aseprite/ships_and_nature.aseprite`
- 审核对照图（纯近邻整数放大，零模糊）：
  1. `review/01_buildings_6paths_comparison.png`：6 行 × 6 列全路线建筑对照表（4× 放大 + 1× 实寸小样）。
  2. `review/02_units_and_ships_comparison.png`：10 兵种双帧 + 6 船只 + 12 自然微件 5× 对照表。
  3. `review/03_worldbox_diorama_mockup.png`：模拟真实游戏地图视角，将 6 座不同飞升路线城镇并排摆放在同一片草地海岸上（2× 真实游戏缩放），直观检验全景一眼辨识度！
  4. `review/2d_validation_report.json`：自动像素尺寸、透明边距、轮廓覆盖率与 6 路线色彩区分度质检报告。
