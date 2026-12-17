# 翡翠湖校区 · 场景生成管线与真实感缺口审计（pipeline_audit）

审计日期：2026-12-16　范围：只读审计 `FeicuiCampus/Assets/FeicuiCampus/Scripts/World/`、`Art/Rebuild/`、`Resources/Rebuild/` 与 `Previews/Survey/`；本文件是唯一产出。
坐标约定：Unity X=东、Z=北、Y=高；Blender X=东、Y=北、Z=高（`Survey/README.md:5`）。1 Unity 单位 = 1 m。

---

## 0. 结论摘要

1. **39 栋楼全部是「参数化程序建模 → 预烘焙 FBX」**，不是运行时盒体。`Resources/Rebuild/Architecture/FCX_<id>.fbx` 39/39 存在（约 28 MB、177 万三角面），运行时 `CampusAuthoredExteriors.TryAttach` 直接实例化并挂 2 级 `LODGroup`；`CampusArchitecture.Facade` 里的 C# 盒体+窗格代码（`CampusArchitecture.cs:73-166, 330-366`）**只是缺 FBX 时的兜底**。
2. **短板不在「楼体量」，而在画面层与城市界面**：
   - **材质**：38 个 `FCX_*` 建筑材质里 **0 个启用 `_NORMALMAP`**（Blender 里算好的 bump 在 Unity 侧被丢弃，`facade_unity.py:52-78` 只写 `_BaseColor/_Smoothness/_Metallic`，关键词只处理 `_EMISSION` 与透明）；建筑贴图只有 6 张 512² 程序 PNG（Granite/Plaster/Stone/Tile/Window/Wood）。
   - **玻璃与夜景**：5 种玻璃材质（`FCX_Glass/GlassDark/GlassSmoke/GlassMid/GlassWarm`）都是**不透明** URP Lit（metallic 0.23–0.32、smoothness 0.70–0.73），没有反射探针；`CampusLighting.SetPeriod`（`CampusMaterials.cs:218-245`）切傍晚/夜间时只调太阳、雾、水色、路灯，**窗格不发光**。
   - **地面与标识**：`Survey/plan.py:153-161` 只生成道路中心虚线与 15 处斑马线（无停止线/导向箭头/边线/限速字样）；路名牌仅 8 块（`CampusDressing.cs:35-43`），OSM 的 `name` 只在 `plan.py:81-82` 用于给 3 条路加宽。学校北门外（玩家出生点 `CampusLayout.cs:45`）没有市政道路/人行道，只有 15 m 宽的 frontage（`plan.py:117`）。
   - **次级片区**：8 组学院楼（`CampusColleges.cs:82`，每栋 8k–63k 三角面、FBX 0.22–1.24 MB，合计约 35.6 万面，数据来自 `Colleges/survey.json` 的 `triangles`）共用 `facade()` 节奏，远景 LOD 低于 1.2% 屏高只留 Envelope（1.4k–11.8k 面）；周边 630 栋 `District.fbx` 为 4 色纯色楼块、无窗。
3. **高收益低成本改造集中在**：① FCX 材质接法线/写实参数；② 夜间窗灯+玻璃反射；③ 路面标线/路名牌；④ 北门外市政界面；⑤ 宿舍/教学楼的模块化随机变体；⑥ 入口家具（花池/车架/坐凳）。前 4 项多数**只改导出脚本后重跑 Blender/Python**，不改 Unity 逻辑。

---

## 1. 管线总览

### 1.1 数据源 → 生成器 → FBX → Unity

```
CampusLayout.cs (39 栋 id/名/尺寸/位置/yaw/kind, 第 55–93 行)
   │                         OSM 参考 Art/Rebuild/Site/osm_feicui_reference.geojson (227 要素)
   ├─► Survey/plan.py ──────► World/CampusOsmShoreline.cs (Boundary/Outer/Island/Bank/Promenade/Routes)
   │      │                   FeicuiCampus/Logs/Survey/surface.json (7 层地表三角面, 20154 tri)
   │      │                   Previews/Survey/CampusPlan.png
   │      └─► Survey/build_ground.py (Blender)
   │             ├─► Site/build_terrain.py → CampusTerrain.fbx (5.0MB) / CampusWaterline.fbx
   │             └─► Roads/build_roads.py → CampusRoadNetwork.fbx / CampusLakesideWalk.fbx（按 3 m 瓦片）
   │
   ├─► Colleges/build_colleges.py (Blender; 先于 plan.py)
   │      ├─► Resources/Rebuild/Colleges/{Design,Lab01,Lab02,Lab05,Food,CollegeA,CollegeB,Fitness}.fbx
   │      │     + *.fbx.meta (材质映射, isReadable:1) + Colleges/survey.json
   │      └─► World/CampusColleges.cs (由 CampusColleges.cs.in 写入 Footprints/Entrances/Approaches/Pivots)
   │
   ├─► Survey/build_blocks.py (Blender; 37 栋; 跳过 science/library)
   │      ├─ imports Architecture/build_exteriors.py + facade_designs.py + facade_geometry.py
   │      │   + facade_landmarks.py (sport, innovation)
   │      ├─► Resources/Rebuild/Architecture/FCX_<id>.fbx ×37 + .meta
   │      ├─► Architecture/Materials/FCX_*.mat ×38 + Textures/{Granite,Plaster,Stone,Tile,Window,Wood}.png
   │      └─► Survey/blocks.json (各栋三角面统计)
   │
   ├─► Signature/build_signature.py (Blender; 必须最后跑, 否则被 build_blocks 覆盖同名 FBX)
   │      fabric.py / library.py / science.py → FCX_library.fbx / FCX_science.fbx + Signature/verification.json
   │
   ├─► Portal/build_portal.py (Blender) → Portal/DanxiaNorthGate.fbx, ETimes.fbx, Danxia*.mat, Mineral.png
   ├─► Athletics/build.py (Blender)     → Athletics/{Track400,VolleyballPark,WestPitch,NorthBasketball}.fbx + *Solids.json + FC_*.mat/png
   ├─► Littoral/{plan,atlas,build_littoral}.py → Littoral/LirenBeds.fbx (2.5MB) + LirenBotanicals.png
   ├─► Site/build_landmarks.py (Blender, --plaza-only 更新东风广场) → Site/{DongfengPlaza,WhiteEgretBridge,ShoreLookout,NorthGateway,NorthGateRibbon,NorthSideGate,WestGate,EastGate,SouthEastGate,…}.fbx
   └─► Survey/build_district.py (Blender) → Site/District.fbx (周边 630 栋)
```

### 1.2 入口命令（`Art/Rebuild/Survey/README.md:29-49`）

```powershell
$blender = 'C:/Program Files/Blender Foundation/Blender 5.3/blender.exe'
& $blender -b --factory-startup --python-exit-code 1 -P Art/Rebuild/Colleges/build_colleges.py
& $blender -b --factory-startup --python-exit-code 1 -P Art/Rebuild/Colleges/verify.py
python Art/Rebuild/Survey/plan.py                 # 需 Shapely 2.1+ / Pillow
& $blender -b --factory-startup --python-exit-code 1 -P Art/Rebuild/Survey/build_ground.py
& $blender -b --factory-startup --python-exit-code 1 -P Art/Rebuild/Survey/build_blocks.py
& $blender -b --factory-startup --python-exit-code 1 -P Art/Rebuild/Signature/build_signature.py   # 可追加 -- science / library
& $blender -b --factory-startup --python-exit-code 1 -P Art/Rebuild/Signature/verify_signature.py  # -- --render
& $blender -b --factory-startup --python-exit-code 1 -P Art/Rebuild/Survey/build_district.py
& $blender -b --factory-startup --python-exit-code 1 -P Art/Rebuild/Portal/build_portal.py
& $blender -b --factory-startup --python-exit-code 1 -P Art/Rebuild/Portal/verify_portal.py
& $blender -b --factory-startup --python-exit-code 1 -P Art/Rebuild/Athletics/build.py
& $blender -b --factory-startup --python-exit-code 1 -P Art/Rebuild/Athletics/verify.py
& $blender -b --factory-startup --python-exit-code 1 -P Art/Rebuild/Site/build_landmarks.py -- $PWD.Path --plaza-only
```
（`Survey/build_blocks.py -- --courts-only` 只重导出 13 栋宿舍并复用 `blocks.json` 中其他栋三角面数，见 `build_blocks.py:77,102-104`。）
旧脚本 `Site/fit_site.py` 命令行、`Roads/build_roads.py`、`Architecture/build_exteriors.py` 的 `main()` 会写旧场地/覆盖新楼，**不要直接运行**（README:51）。
绝对路径 `$PWD.Path` 是 `build_landmarks.py:17` 要求的仓库根参数；`C:/Windows/Fonts` 字体（simhei/simkai/simkai/STXINGKA/times）是 Blender 脚本的隐式依赖（`build_exteriors.py:47-54`、`build_portal.py:173-178`）。

### 1.3 Unity 运行时加载（`CampusGame.cs:65` → `CampusEnvironment.Build`，`CampusEnvironment.cs:9-27`）

| 顺序 | 调用 | 实际加载/行为 |
|---|---|---|
| 1 | `Terrain` → `CampusRebuiltSite.TryBuildGround` (`CampusRebuiltSite.cs:30-47`) | 实例化 `Site/CampusTerrain`（换 `m.Grass`、加 MeshCollider）与 `Site/CampusWaterline`（layer 4、`m.Water`）；失败才走程序地形（`CampusEnvironment.cs:37-77`） |
| 2 | `Roads` → `CampusRebuiltRoads.TryBuildNetwork` (`CampusRebuiltRoads.cs:10-27`) | 实例化 `Roads/CampusRoadNetwork`（FBX `.meta` 绑定 `RoadAsphalt/RoadGranite/RoadMarking/RoadSetts/RoadWalkSlabs`），关阴影 |
| 3 | `Shoreline` | 滨湖步道 `CampusLakesideWalk`；白鹭桥 `Site/WhiteEgretBridge`（`CampusLakeLandmarks.cs:22-23`，无则程序拱桥）；芦苇/栏杆兜底 |
| 4 | `CampusLittoral.Build` | `Littoral/LirenBeds`（2.5MB，15 个植物床枢轴，每个挂 `_Fine`/`_Mass` 两级运行时 LOD，`CampusLittoral.cs:36-52`） |
| 5 | `CampusPlaza.Build` | `Site/DongfengPlaza`（膜棚看台），缺失才用 `CampusMeshBatch` 兜底（`CampusPlaza.cs:26`） |
| 6 | `CampusColleges.Build` | 8 栋学院楼**懒加载**：`LateUpdate` 每 0.35s 按相机距离 `reach=clamp(farClip+100,375,700)` 逐个 `Resources.Load`（`CampusColleges.cs:122-188`）；节点名以 `_Collision` 结尾的网格被转 MeshCollider 并隐藏 |
| 7 | `CampusPrecincts.Build` | 3 处木栈台、8 条二层连廊、后院树池、树篱（`CampusPrecincts.cs:40-66`）；`District.fbx`（`CampusPrecincts.cs:78`，换 4 色材质） |
| 8 | `CampusGateModels` | 北门 `Portal/DanxiaNorthGate` + `Portal/ETimes`（"e 时代"雕塑，`CampusGateModels.cs:36-75`）；4 个侧门 `Site/{NorthSideGate,WestGate,EastGate,SouthEastGate}`（`:78-118`，缺则程序门柱） |
| 9 | `Grounds` | `CampusAthletics.Build` 放 5 个体育场（`CampusAthletics.cs:23-30`，`*Solids.json` 转 BoxCollider）；教学圆环、大屏、路灯/长椅/垃圾桶（优先 `Props/*.fbx` 实例化，缺则程序体） |
| 10 | `CampusDressing.Exteriors` | 沿每条铺装路每 17 m 放 `Drain`/`Manhole`（`CampusRebuiltProps.SurfaceBatch` 按 120 m 瓦片合批）；4 个自行车站、接驳站 `ShuttleShelter`、8 块 `Wayfinding` 路名牌、文字由 `TextMesh` 运行时生成（`CampusDressing.cs:7-46, 144-156`） |
| 11 | `Landscape` | 8×8 网格随机树 39 棵/格 + 花灌木 42 棵/格（`CampusEnvironment.cs:431-450`）；行道树（`:452-471`）；湖岸与岛柳树（`:472-498`）；19 个树丛 Grove（`:503-552`）；边界围栏/绿篱 `Fence`（`:631-678`，每 6 m 一段，优先 `Civil/PerimeterFence6m`）。植物优先用 `Nature/*.bytes`（FCM1 自定义网格 + 3 级 LOD，`CampusRebuiltNature.cs:44-77, 150-190`），失败才用程序 `Rod/Ball` |
| 12 | 39 栋楼循环 | `CampusArchitecture.Facade(buildings,b,m)`（`CampusEnvironment.cs:25`） |

**单栋建筑 `Facade`（`CampusArchitecture.cs:59-167`）**
- `library` → `CampusLandmarkExteriors.BuildLibrary`（`:61-64` → `CampusLandmarkExteriors.cs:60-286`）。
- 其他 → `CampusAuthoredExteriors.TryAttach`（`:68`；`CampusAuthoredExteriors.cs:11-37`）：`Resources.Load<GameObject>("Rebuild/Architecture/FCX_"+id)`，要求子节点 `Shell` 与 `Fittings` 都存在（缺失只打 Warning 并落回程序盒体）；`Canopy` 网格关阴影；`LODGroup` = `LOD(.085, {Shell,Fittings[,Canopy]})` + `LOD(0, {Shell[,Canopy]})`。
- 命中 FBX 后走 `BuildAuthoredEntrance`（`:169-215`）：补碰撞体（`Building collision`、`Residence north wing/stair link`、Science 专用 `Science wing/Glazed hall/North skywalk`）、入口铺地+1.6m 宽坡道（`:217-244`）、停靠玻璃门扇+门框（`:266-298`）、门斗（`:300-315`）。
- 未命中才跑 `:73-166` 程序立面：墙色 `Wall(kind)`（`:317-328`）、`Windows` 四立面逐窗（`:330-366`：框+玻璃+竖梃+窗台，宿舍每 3 格加一台空调百叶）、`CampusDressing.Facade`（雨棚压顶、落水管、花池、立面竖肋、屋顶风机帽，`CampusDressing.cs:58-101`）。

### 1.4 建模来源分级

| 级别 | 栋数 | 脚本/函数 | 说明 |
|---|---|---|---|
| A 专门精模 | 2 | `Signature/library.py`、`science.py`（经 `fabric.py`、`facade_landmarks.trussed_canopy/strips`） | 手工调参的图书馆弧面门廊+三层窗带+湖侧灯塔；科教楼双塔+东西翼+两条跨街连廊 |
| B 专门地标（旧生成器内） | 2 | `Architecture/facade_landmarks.py`：`sport()` `:243-301`、`innovation()` `:304-335` | 风雨操场曲面蓝色拱顶/红色端墙；工程培训中心白框幕墙+竖向遮阳+铜色腰线+塔 |
| C 类型化母版 | 25 | `facade_designs.py`：`classroom()` `:155-209`（12 栋）、`residence()` `:226-275`（13 栋） | 参数由 `TEACHING` 表（`:30-35`）与宿舍编号 `index` 驱动；再由 `build_blocks.py` 叠加（`:82-99`） |
| D 通用样式模板 | 10 | `facade_designs.py:general()` `:278-365` + `styles` 表 `:279-291` | 5 种 style：`loggia/arts/food/books/studio`，按 id 查表 |
| E 学院楼群（不在 CampusLayout） | 8 | `Colleges/build_colleges.py:197-261` + `art_facade()` `:145-194`（Design） | 按 OSM 16 个 way 轮廓挤出，5 层节奏 |
| F 其他地标/道具 | — | `Portal/build_portal.py`（北门、e 时代）、`Athletics/build.py`、`Site/build_landmarks.py`（东风广场、白鹭桥、观景台、北门牌、侧门）、`Site/build_district.py` | 见 §2.3 |

---

## 2. 39 栋楼清单

体量 = `W×D×H`（m）、`yaw` 取自 `CampusLayout.cs:55-93`；三角面：science/library 取 `Signature/verification.json`，其余取 `Survey/blocks.json`（2025-12 重导版本，含 `build_blocks.py` 追加件）；FBX 大小为 `Resources/Rebuild/Architecture/FCX_<id>.fbx` 实测。所有建筑共享的通用细节：`portal()` 入口雨棚/门柱/雨棚灯带/中英文门牌（`facade_designs.py:106-133`）、`ground_bays()` 首层窗/门洞（`:78-103`）、窗洞带凹进窗套+玻璃+边框+竖梃+横档+窗台（`facade_geometry.py:154-185`）、屋顶压顶/女儿墙/设备（`:44-67`）、落水管（`:212-217`）。

| # | id | 名称 | kind | W×D×H / yaw | 来源 | 三角面 | FBX | 形体细节（现况） | 明显简陋处 / 证据 |
|---|---|---|---|---|---|---|---|---|---|
| 1 | welcome | 游客服务中心 | Reception | 27×18×9 / -90 | general · loggia | 10,878 | 225 KB | Ivory 墙+Copper 腰线与门廊柱：首层通透+上部 1 层窗带，平屋顶+设备，两侧侧雨棚 | 北门旁门面建筑仅 9 m、1 个上部窗层，无专属标识/形态；`facade_designs.py:281,294-301`（floors=round((9-.62-3.6)/3.35)=1） |
| 2 | hall | 校园展厅 | Arts | 42×24×11 / 0 | general · arts | 12,060 | 232 KB | 3 层（首层+2 层上部）错位实墙板+高窗，平屋顶+2 个屋顶体量，橙陶板墙 | 无题字/入口广场个性，arts 模板与 studio/music 共用（`:282`） |
| 3 | library | 翡翠湖图书馆 | Library | 128×126×24 / -90 | **Signature/library.py** | 45,368 | 807 KB | 弧面花岗岩门廊 30 段+24 层砌缝、金字"图书馆"、8 级石阶、圆柱×4、钢桁架玻璃雨棚、弧形北翼 20 折+南弧翼、屋顶采光/设备、湖侧灯塔（塔身 24 道石缝+螺旋梯带+外挑玻璃舱+两层观景台+天线约 67 m） | 无明显简陋；仅塔高/未见立面为推定（`Signature/README.md:18`）；入口门厅/楼梯碰撞由 `CampusLandmarkExteriors.cs:288-352` 运行时补 |
| 4 | science | 翡翠科教楼 | Science | 192×55×55 / 0 | **Signature/science.py** | 47,268 | 803 KB | 东西双塔（17 层带+顶部镂空冠+屋顶设备）、西/东裙翼（柱廊+巨型壁柱+三层玻璃带+服务核）、两条跨街玻璃连廊、入口大厅 6 开间+金字"翡翠科教楼"+A/B 入口标识 | 无明显简陋 |
| 5 | teach-a | 1号教学楼 | Lecture | 61×18×17.7 / 180 | classroom (TEACHING 1) | 24,274 | 404 KB | 5 层：首层窗+4 层教室窗（深凹 .23/.29、竖梃 2–3、横档）、层间窗台线、蓝色挑檐、楼梯间蓝遮阳板、四坡蓝屋顶（1/2/9/10 号）+屋顶设备、落水管、入口门廊、"01"系号牌 | 同一 `classroom()` 模板，仅通过 `number` 调少量模数（`:171-188`）；build_blocks 追加 3 片白色竖鳍+4 道遮阳挑板（`build_blocks.py:84-92`）全楼一致 |
| 6 | teach-b | 2号教学楼 | Lecture | 59×18×17.7 / 180 | classroom (2) | 23,806 | 404 KB | 同上，四坡屋顶 | 同上 |
| 7 | innovation | 工程培训中心 | Science | 143×68×18 / 90 | **facade_landmarks.innovation** | 34,010 | 538 KB | 底层通透店面窗（pitch 3.65）、2 层白框大幕墙带+3 道蓝遮阳竖片+铜色横鳍、檐口挑板、屋顶设备、东南角玻璃塔（1.38m 密排窗） | 仅 1 个塔体量，其余是 4 层长条；西侧/北侧立面同模板（`:308` 四面同规） |
| 8 | music | 学生活动中心 | Arts | 48×28×14 / 180 | general · arts | 13,418 | 250 KB | 3 层错位实墙+高窗、屋顶体量+设备、Fanme 雨棚 | 与 hall/studio 共用 arts 模板，无活动中心特征（舞台塔/圆门厅） |
| 9 | east-cafe | 第四食堂 | Dining | 57×38×12 / 0 | general · food | 21,246 | 338 KB | 3 层大玻璃窗（暖色玻璃）、层间陶板带+陶土百叶、DiningJade 绿松石腰线、屋顶设备、两侧侧雨棚、门廊 | 无排烟井/卸货平台/雨棚吊顶细节；3 层平面屋顶同质（`:346-353`） |
| 10 | sport | 风雨操场馆 | Sport | 110×48×14 / 0 | **facade_landmarks.sport** | 27,592 | 480 KB | 双曲蓝色金属拱屋顶（22 段×2 壳）+蓝色檐沟+脊缝、红色端墙、混凝土柱+柱脚、高窗带、蓝底"体育馆"招牌×2、雨棚 | 山墙只有 1 层高窗带+实墙，无入口大台阶/风雨廊；屋顶曲线为拟合 |
| 11 | west-cafe | 综合服务北楼 · 第一、第二食堂 | Dining | 81×70×13 / 0 | general · food | 43,624 | 643 KB | **全校最大食堂体量**：4 层、周边全窗、陶板+百叶、屋顶设备、侧棚、门牌"综合服务北楼/CANTEENS 01/02" | 81×70 m 近乎正方形单一盒体+平屋顶，无内院/采光井/屋面突出物；贴图仅 1 层（`:285,346-353`） |
| 12 | lakeside | 湖畔书屋 | Library | 25×17×8 / -90 | general · books | 10,716 | 224 KB | 2 层通高木色玻璃（StoneLight 墙+Wood 腰线）、竖向遮阳片（次数 3）、四坡蓝屋顶+竖缝、屋面设备、门廊 | 临湖一侧无露台/外摆/台阶亲水关系；`build_colleges` 之外最小体量之一（`:288,335-337` 共用 books style） |
| 13 | studio | 设计工作室 | Arts | 38×23×12 / -90 | general · studio | 15,096 | 268 KB | 3 层深窗+竖向遮阳屏、平屋顶+3 个蓝色采光天窗屋脊+设备、BlueTrim 腰线 | 天窗屋顶以 3 个等距体量重复（`:338-345`），无入口引导 |
| 14 | teach-c | 3号教学楼 | Lecture | 81×21×17.7 / 0 | classroom (3) | 31,796 | 514 KB | 同 teach-a，四坡+错位屋顶 | 同 teach-a |
| 15 | dorm-a | 1号学生公寓 | Residence | 57×15×21 / 0 | residence(1) + court | 80,302 | 1,098 KB | 南翼 5 层+北翼 5 层（`CourtSpan=D+23`）+东/西端 9 m 宽 3 开间玻璃楼梯连廊+四坡/平屋顶；南向层层阳台（挑板、金属栏杆、分户墙、晾衣格）每 7 格空调百叶、楼梯核+百叶、落水管、入口 | 13 栋仅 `index%4` 换墙/腰线色与 3 种屋顶（`:267-272`）；无晾晒/住户差异；阳台 `bar` 深度 .52（`:241`）仅一层薄板 |
| 16 | dorm-b | 2号学生公寓 | Residence | 58×15×21 / 0 | residence(2) + court | 81,182 | 1,113 KB | 同上（`index=2`：SandPlaster+DormGray） | 同上 |
| 17 | dorm-c | 3号学生公寓 | Residence | 55×15×21 / 0 | residence(3) + court | 81,074 | 1,112 KB | 同上（`index=3`：Ivory+DormSage） | 同上 |
| 18 | dorm-d | 4号学生公寓 | Residence | 55×15×21 / 0 | residence(4) + court | 78,430 | 1,070 KB | 同上（`index=4`：Ivory+DormBrick） | 同上 |
| 19 | dorm-e | 5号学生公寓 | Residence | 56×15×21 / 0 | residence(5) + court | 79,052 | 1,089 KB | 同上（`index=5`：SandPlaster+DormSand） | 同上 |
| 20 | north | 综合服务北楼 · 教工餐厅 | Dining | 48×24×12 / 180 | general · food | 17,394 | 294 KB | 2 层、玻璃窗带+百叶、屋顶设备、门牌"教工餐厅/FACULTY DINING" | 与 east-cafe 同模板；无北立面/后勤表达（`:286,355-356`） |
| 21 | cafe-five | 第五食堂 | Dining | 49×22×11 / 180 | general · food | 17,200 | 289 KB | 2 层、陶板 lattice、屋顶腰线 | 同上（`:287`） |
| 22 | teach-4 | 4号教学楼 | Lecture | 80×21×17.7 / 0 | classroom (4) | 29,846 | 478 KB | 错位屋顶（非 1/2/9/10 号走翼部四坡+高低错层） | 同 teach-a |
| 23 | teach-5 | 5号教学楼 | Lecture | 84×20×17.7 / 180 | classroom (5) | 31,424 | 507 KB | 同上 | 同上 |
| 24 | teach-6 | 6号教学楼 | Lecture | 88×20×17.7 / 180 | classroom (6) | 32,840 | 521 KB | 同上 | 同上 |
| 25 | teach-7 | 7号教学楼 | Lecture | 84×21×17.7 / 0 | classroom (7) | 29,798 | 477 KB | 同上 | 同上 |
| 26 | teach-8 | 8号教学楼 | Lecture | 88×21×17.7 / 0 | classroom (8) | 34,184 | 549 KB | 同上 | 同上 |
| 27 | teach-9 | 9号教学楼 | Lecture | 84×15×17.7 / 180 | classroom (9) | 30,580 | 493 KB | 四坡屋顶（15 m 窄进深） | 进深 15 m 仍套 4 层教室窗模数（`:163-189`） |
| 28 | teach-10 | 10号教学楼 | Lecture | 74×15×17.7 / 180 | classroom (10) | 26,836 | 442 KB | 四坡 | 同上 |
| 29 | teach-11 | 11号教学楼 | Lecture | 90×21×17.7 / 0 | classroom (11) | 30,476 | 484 KB | 错位屋顶 | 同 teach-a |
| 30 | teach-12 | 12号教学楼 | Lecture | 99×21×17.7 / 0 | classroom (12) | 34,556 | 534 KB | 错位屋顶，最长教学单体 | 同上 |
| 31 | dorm-f | 6号学生公寓 | Residence | 57×15×21 / 0 | residence(6) + court | 82,882 | 1,134 KB | 同 dorm-a（`index=6 % 4 = 2` → SandPlaster+DormGray） | 同 dorm-a |
| 32 | dorm-g | 7号学生公寓 | Residence | 55×15×21 / 0 | residence(7) + court | 78,502 | 1,072 KB | 同上（`index=7 % 4 = 3` → Ivory+DormSage） | 同上 |
| 33 | dorm-h | 8号学生公寓 | Residence | 56×15×21 / 0 | residence(8) + court | 79,580 | 1,103 KB | 同上（`index=8 % 4 = 0` → Ivory+DormBrick） | 同上 |
| 34 | dorm-i | 9号学生公寓 | Residence | 56×15×21 / 0 | residence(9) + court | 82,682 | 1,130 KB | 同上（`index=9 % 4 = 1` → SandPlaster+DormSand） | 同上 |
| 35 | dorm-j | 10号学生公寓 | Residence | 55×15×21 / 0 | residence(10) + court | 78,526 | 1,074 KB | 同上（`index=10 % 4 = 2` → SandPlaster+DormGray） | 同上 |
| 36 | dorm-k | 11号学生公寓 | Residence | 55×15×21 / 0 | residence(11) + court | 76,000 | 1,037 KB | 同上（`index=11 % 4 = 3` → Ivory+DormSage） | 同上 |
| 37 | dorm-l | 12号学生公寓 | Residence | 62×15×21 / 0 | residence(12) + court | 88,678 | 1,197 KB | 同上（`index=12 % 4 = 0` → Ivory+DormBrick），面宽 62 m 为宿舍最长 | 同上 |
| 38 | dorm-m | 13号学生公寓 | Residence | 69×23×21 / 0 | residence(13) + court | 97,516 | 1,308 KB | 13 号新公寓：69×23、`index=13 % 4 = 1`（SandPlaster+DormSand），北翼开口向西（`CourtLinkX=+`），入口坡道收窄 3.8 m（`CampusArchitecture.cs:104,205`） | 位置/对应关系为推断（`Survey/README.md:13`）；入口正对勤务车道，无退让广场 |
| 39 | training | 综合服务南楼 | Reception | 75×40×14 / 0 | general · loggia | 31,022 | 486 KB | 4 层、Stone 基座+米色墙+DormSage 腰线+百叶、屋顶设备、侧棚 | 与 welcome 同 style；75×40 m 平屋顶无体量变化（`:290,346-353`） |

> 复核：`Resources/Rebuild/Architecture/FCX_*.fbx` 共 39 个文件，与 `CampusLayout.Buildings` 39 个 id 一一对应（脚本核对，无缺失、无多余）。`Survey/blocks.json` 共 37 条（即 39 栋去掉由 Signature 单独生成的 `science`、`library`）；表内 37 栋的三角面取 `blocks.json` 的 `triangles.Shell + triangles.Fittings`，2 栋地标取 `Signature/verification.json`。

### 2.2 8 组学院楼（`CampusColleges.cs:10-108`；不参与 `CampusLayout` 的 39 栋，也不在 `CampusEnvironment.cs:25` 循环内）

| FBX | 名称 | 轮廓 way | 层数 | 三角面 Envelope/Fittings/Collision（`Colleges/survey.json`） | 形体/细节 | 缺什么 |
|---|---|---|---|---|---|---|
| Design | 建艺馆 | 324908686 | 6 | 8,404 / 54,024 / 1,848 | `art_facade`（`build_colleges.py:145-194`）：竖向石鳍、6 层错落玻璃条、陶板/象牙板交替、顶部"建筑与艺术学院"字（`:194`） | 无室内（`Survey/README.md:16`）；入口雨棚为通用 `entry()`（`:107-142`） |
| Lab01 | 1号实验楼 | 330067524–528 | 5/4/4/5/3 | 9,194 / 39,564 / 1,980 | 标准 `facade()`：横向窗带+Alloy 窗框+每 3 跨白色壁柱（`:246-250`）+屋顶冷却塔组 `rooftop()`（`:264-283`） | 与 Lab02 几乎同款，仅 `dy=62.43` 平移（`:295-298`） |
| Lab02 | 2号实验楼 | 330067529–533 | 5/4/4/5/3 | 9,194 / 39,900 / 1,980 | 同上 | 同上 |
| Lab05 | 5号实验楼 | 330067534 | 5 | 5,384 / 34,188 / 528 | 标准立面 + 屋顶；`accent=BlueTrim`，顶部 BlueTrim 腰线带 `:256-258` | 立面节奏与实验楼同；无钟楼/连廊 |
| Food | 食品与生物工程学院 | 1487843459 | 6 | 5,668 / 39,752 / 628 | 阶梯折线平面（16 点轮廓），玻璃幕墙分支 `curtain=True`（`:218,226-231`），DiningJade 色带 | 无烟道/水池等实验楼特征 |
| CollegeA | 学院楼 A | 1488748974 | 5 | 11,852 / 48,704 / 1,968 | 唯一有"每 3 跨壁柱+Color accent 竖条"（`:251`）、玻璃幕墙转角（`:218`） | 轮廓 16 点，其余立面机理同模板 |
| CollegeB | 学院楼 B | 1488748975 | 5 | 4,184 / 27,928 / 524 | 标准，RoofBlue 色带 | 同上 |
| Fitness | 体测中心 | 325191848 | 2 | 1,422 / 6,528 / 324 | 2 层、SportBlue 色带、`sport=True` 放大窗高（`:226-228`）且无 `portal` 招牌分支（`:259` 条件 `not sport`） | 没有入口招牌/雨棚（被 `not sport` 跳过）；2 层小体量 |

运行时：`CampusColleges.cs:155-166` 用两个基于 1 m 标记点 `North`/`Up` 的基准向量纠正 FBX 导入坐标系（`build_colleges.py:334-335` 导出这两个空物体）；`_Collision` 网格转 MeshCollider（`:170-175`）；LOD 两级 `.15 / .012`（`:179-187`）。**注意 `CampusColleges.cs` 是生成文件**，改模板应改 `Art/Rebuild/Colleges/CampusColleges.cs.in`。

### 2.3 其他已建模地标/构筑物（对应「是否有缺失」）

| 对象 | 资源 | 生成器 | 备注 |
|---|---|---|---|
| 北门（丹霞路校门） | `Portal/DanxiaNorthGate.fbx`（1.18 MB） | `Portal/build_portal.py:301-380` | 校名墙（Porphyry 抛光红石+Gilt 校名/英文/校训）、两座岗亭（Basalt/Ashlar、Low-e 玻璃）、连廊雨棚、灯带、石墩（`:259-299` 纪念墙与 `memorial()`）；碰撞全部硬编码在 `CampusGateModels.cs:40-55` |
| "e 时代"雕塑 | `Portal/ETimes.fbx` | `build_portal.py:383-435` | 5 层青铜/漆面叶片沿 Bezier 轴卷成环 |
| 4 个侧门 | `Site/NorthSideGate/WestGate/EastGate/SouthEastGate.fbx`（各 30 KB） | `Site/build_landmarks.py:504+ side_gate()` | 很小，细节仅在门柱/门楣（C# 兜底亦同量级，`CampusGateModels.cs:86-116`） |
| 东风广场 | `Survey/Dongfeng.blend` → `Site/DongfengPlaza.fbx`（1.07 MB） | `Site/build_landmarks.py:347+ plaza()` | 环形看台、红色张拉膜棚、桅杆；C# 兜底在 `CampusPlaza.cs:21-200` |
| 白鹭桥 | `Site/WhiteEgretBridge.fbx`（1.40 MB） | `build_landmarks.py:237+ bridge()` | 三拱石桥+栏杆；C# 兜底在 `CampusLakeLandmarks.cs:16-101` |
| 观景台 | `Site/ShoreLookout.fbx`（53 KB） | `build_landmarks.py:565+ lookout()` | 励人湖木平台 |
| 接驳站雨棚/大屏 | `Props/ShuttleShelter.fbx`（137 KB）、`Site/FestivalKiosk.fbx`（116 KB） | `Props/*`、`Site/build_landmarks.py` | 节日摊位 `CampusEnvironment.cs:367-390` |
| 体育场 4 件套 | `Athletics/Track400,VolleyballPark,WestPitch,NorthBasketball`（共 1.95 MB）+ 对应 `*Solids.json` | `Athletics/build.py`（522 行） | 含 8 道 400 m 超椭圆跑道、看台、球门、灯塔、计分板、15 片排球场、4 片篮球场（`Athletics/README.md:5-12`） |
| 励人湖植物床 | `Littoral/LirenBeds.fbx`（2.5 MB） | `Littoral/plan.py, build_littoral.py` | 15 个调查床枢轴，各 `_Fine`/`_Mass` LOD |
| 周边 630 栋 | `Site/District.fbx`（692 KB） | `Survey/build_district.py:19-34` | 每栋 2–4 个叠盒、随机层数、4 色平涂；无窗格纹理（`Neighborhood.png` 仅 6 KB 且运行时被替换成纯色） |
| 校外地表/丹霞路 | 无（只有 `plan.py:117` 北侧 15 m frontage 一条） | — | **真实缺口**：校门外的城市道路、人行道、路缘、树池未建模，北门外即草地 |
| 道路名标识 | `Props/Wayfinding.fbx` 实例 ×8 + `TextMesh` 文字（`CampusDressing.cs:35-43, 144-156`） | 运行时 | 覆盖 香樟东/西、合欢、广玉兰、励人湖·东风广场、图书馆、白鹭桥、科教楼、实验区 8 处；其余道路未命名 |

---

## 3. 高价值改造清单 Top 12（按 收益/成本 排序）

| # | 问题 | 位置（文件:行 / 函数） | 改造方案 | 预期视觉收益 | 风险 / 依赖 |
|---|---|---|---|---|---|
| 1 | **Blender 里做的立面 bump 在 Unity 全部丢失**：38 个 `FCX_*.mat` 的 `m_ValidKeywords` 为空，0 个 `_NORMALMAP`；`fcade_materials.py` 只导出 albedo（`*_Albedo` 实为 `{Granite,Stone,…}.png`），`facade_unity.py` 不写 `_BumpMap` | `Architecture/facade_materials.py:82-111`（只生成 6 张 albedo）、`:144-150`（Blender 内接 Bump）；`Architecture/facade_unity.py:52-78`（`unity_surfaces`，`keys` 只含 emission/transparent） | 在 `facade_unity.py` 对 `surface.texture` 非空且非 `Window` 的材质写 `_BumpMap`（指向新增的 512² 法线 PNG）+ 在 `m_ValidKeywords` 追加 `_NORMALMAP`；`facade_materials.py:textures()` 用 `np.gradient` 从现有 height 场生成 `Granite_N/Granite_Normal.png` 等；重跑 `build_blocks.py` + `Signature/build_signature.py` | 近景立面（石材砌缝、抹灰颗粒、木纹）从"塑料板"变为有细节；东南立面与图书馆弧墙最明显 | 仅重导出 FBX 的 `.meta` 与材质文件，不改几何/碰撞；`facade_unity.py:71-74` 用的是 `_BaseMap` 槽位，法线槽 `_BumpMap` 需加在 `FeicuiLit.mat` 模板已有的属性段；注意 `Window` 材质不能开 Bump（会破坏每窗 UV 0..1 渐变，`facade_materials.py:104-111`） |
| 2 | **傍晚/夜间不亮灯、玻璃无反射**：`SetPeriod` 只改太阳/雾/水/路灯，5 种玻璃材质全不透明、无 `_EMISSION` | `CampusMaterials.cs:218-245`（`CampusLighting.SetPeriod`）、`CampusMaterials.cs:53-54`（仅路灯/导向灯 Emission）；`facade_materials.py:52-56`；`Materials/FCX_Glass*.mat` | 在 `SetPeriod` 中加载 `Resources.Load<Material>("Rebuild/Architecture/Materials/FCX_Glass")` 等 5 个共享材质，按 `night/evening` 设 `_EmissionColor`（暖白 `FFD9A0` × 0.4–0.9）+ `EnableKeyword("_EMISSION")`；更精细可给 `GlassWarm` 常亮。另在 `CampusAuthoredExteriors.TryAttach` 成功后给建筑挂一个 128 m 的 `ReflectionProbe`（或全局用 `RenderSettings` 之外加 `ScreenSpaceReflection`，URS 版本） | 夜景模式从"全黑窗洞"变成灯火校园，Bloom 阈值 1.20（`CampusMaterials.cs:205`）刚好能吃到；白天玻璃有天空反射 | 共享材质影响全部 39 栋 → 亮度要按 `Glass`/`GlassDark`/`GlassSmoke` 区分（懒人窗亮 35%，其余暗）；`FCX_Glass*.mat` 是纯文本 YAML，可在 `CampusMaterials` 之外用脚本批改加 `_EMISSION` keyword；反射探针注意内存（8 个 128 cube = 中等） |
| 3 | **路面标线稀疏、道路几乎无标识**：只生成中心虚线+15 处斑马线；边线/停止线/导向箭头/限速数字全无；路名牌仅 8 块 | `Survey/plan.py:153-161`（`markings` 生成）、`:163-165`（`levels` 层序，`RoadMarking` 0.024 m）、`:170-179`（mask 与三角化断言）；`CampusDressing.cs:35-43`（8 个硬编码 Wayfinding）；`plan.py:81-82`（OSM name 只用于 3 条路加宽） | ① 在 `plan.py` 生成：`asphalt.buffer(-.30)` 与 `asphalt` 之差作为边线（宽 .12）、每个路口用 `asphalt` 与相邻路相交区域生成停止线、每 40 m 在 `l.interpolate` 处沿切线方向生成直行/直右箭头（用 4–6 个 `box` 旋转拼）、入口处 `"20"` 限速字样用已有字体栅格化（或用 6 段 `box`）；全部 append 进 `markings` 并在 `levels` 同层做 mask 差分；② 把 `Wayfinding` 列表改为读取 `osm_feicui_reference.geojson` 中 `highway=*` 且带 `name` 的线，选 15 条长路中点各放 2 块（含英文），保留原有 8 块作为地标牌 | 主环路、东风广场周边、宿舍区路网一夜之间"像校园路"；地面文字+路牌是照片对比最容易识别的真实感锚点 | `plan.py:178` 有 `assert abs(area.area-actual)<.4`，碎片过多可能触发，需调容差或过滤 `tri.area<.00035`；标线增大会让 `CampusRoadNetwork.fbx` 三角面上升（当前 20154 tri/全 7 层），需要重跑 `plan.py` → `build_ground.py`；箭头需避开 `obstacles`（`plan.py:62-64`） |
| 4 | **北门外（玩家出生点）是"草坪+围栏"，没有城市界面**：只有一条 15 m 宽 `north frontage`；`Forecourt` 只做两条树篱+4 棵树 | `Survey/plan.py:117`（frontage）、`CampusEnvironment.cs:631-656`（边界 `Fence`）、`CampusPrecincts.cs:110-135`（`Forecourt`）；`CampusLayout.cs:45`（PlayerStart 在 Gate 西南 20 m） | 方案 A（纯 C# 在 `CampusPrecincts.Forecourt` 补，不改 OSM 管线）：在 z∈[611, 650] 生成丹霞路路面（Asphalt，宽 15–18 m）+两侧 3 m 人行道（Paving）+ 路缘石（Curbs 0.15×0.25）+ 8–10 棵行道树 + 4 根 `StreetLamp` + 公交站牌；再在 z∈[604,611] 做铺装前场。方案 B：写到 `plan.py` 的 `levels` 里作为 `RoadAsphalt/RoadWalkSlabs` 层（可复用现有路网与标线生成逻辑，需放宽 `site.intersection` 边界） | 北门是 17 张官方截图中最"空"的一张（`Previews/Survey/Unity/NorthGate.jpg` 两侧全绿）；补上市政带后第一印象从"公园大门"变为"大学校门" | 方案 A 不依赖 Shapely/Blender，只改 Unity 脚本，风险最低；需避免与 `CampusGateModels.InOpening`（`CampusGateModels.cs:7-26`）围栏开口冲突；注意 `District.fbx` 远景楼已从 z≈600 开始，路面不要插进远景楼脚 |
| 5 | **学院楼 8 栋远景退化成"平板"**：LOD1 在屏幕高度 1.2% 以下只留 Envelope；Pivots 散落在 (330–520, 30–350)，正常第三人称视角多数处于 LOD1 | `CampusColleges.cs:179-187`（LOD 阈值）、`:132`（reach）、`:70-80`（Pivots）；`Colleges/build_colleges.py:197-261`（除 Design 外统一 `facade()`） | ① 把 LOD 第二级阈值从 `.012` 提到 `.03`（或加三级 `.15/.045/.012`）；② `build_colleges.py`：`Lab01` 加顶部蓝色玻璃角楼、`Lab02` 加竖向遮阳板带、`Food` 加玻璃幕墙转角+入口雨棚加宽、`Fitness` 补门头招牌（`facade()` 中 `not sport` 分支 `:259`）；③ 每栋入口前 6 m 铺地 + 2 个花池在 `CampusColleges` 实例化时一起加 | 东侧实验区天际线辨识度与"像实验楼"的气质；远景不再是一条白色带 | 改 `build_colleges.py` 会重写 `CampusColleges.cs`（模板 `CampusColleges.cs.in`）；重跑 `colleges` 后必须重跑 `plan.py`（其读取 `Colleges/survey.json`，`plan.py:123`）；FBX 有 `isReadable:1` 供碰撞，新加的 Fittings 面数建议控制在 +15% 内 |
| 6 | **13 栋宿舍复制感强**：同一套 5 层窗格+阳台，颜色只按 `index%4` 轮换，空调位仅 `(floor*3+bay+index)%7==1`；阳台上无任何生活元素 | `Architecture/facade_designs.py:226-275`（`residence`）、`Survey/build_blocks.py:12-64`（`residence_court`）、`:93-99`（屋顶楼梯核统一） | 在 `build_blocks.py` 的 `residence_court()` 后按 `idx` 增加：① 10–15% 窗洞改用 `GlassWarm`/挂窗帘色块（`f.panel` 覆盖玻璃面）；② 每层随机 2–3 个阳台加晾衣杆+盆栽/空调外机（复用 `unit()`，`:257`）；③ 每栋屋顶加 1–2 组太阳能板（`roof()` 已有 `RoofMuted`） | 宿舍区占校园西北 1/3 画面（`Axis.jpg`/`Residences.jpg`），是"居住感"的主要来源；改动仅在 Blender 参数层 | 宿舍已 76–98k tri/栋，加件建议每栋 ≤ +6k tri；`--courts-only` 可只重导 13 栋宿舍（`build_blocks.py:77`）；不改 Unity |
| 7 | **乔木分布不均**：行道树只在 `Paved && Width>=7` 的路两侧；8×8 网格随机树 39 棵/格（约 1 棵/1150 m²）被 `Plantable` 大量剔除后稀疏；宿舍区与东风广场之间大草坪几乎无树 | `CampusEnvironment.cs:452-471`（`if (!road.Paved || road.Width < 7f) continue`）、`:439-443`（随机 39 棵）、`:503-552`（19 个 Grove）、`:555-566`（`Plantable` 的 10 条排除） | ① `:454` 改为 `road.Width < 4.5f` 且对非铺装 `path` 也两侧成列（`spacing 8 m`）；② 给 `Grove` 增加"行列树阵"模式（`addWoodlandGroves` 里对东风广场两侧、宿舍 5 号楼南侧、体育馆前用 6×6 网格）；③ `Plantable` 对 `CampusPlaza` 的 2 m 缓冲放宽到 1.2 m | 校园绿化层次（尤其 Axis 视角的中央轴线两侧和宿舍中庭） | 每棵树是 1 个 GameObject+3 LOD renderer，当前总 renderer 14012（`PlayMode.txt` 第 3 行）；建议新增 ≤ 300 棵，并复用 `CampusRebuiltNature.TryAdd` 的 3 级 LOD |
| 8 | **屋顶设备位置固定**：非地标楼全部走 `roof()`，`plant()` 固定在 `x0+.73(x1-x0), z0+.68(z1-z0)`，且每个平屋顶只有 1 组风机帽 | `facade_designs.py:44-67`（`roof`/`plant`） | `plant()` 加 `seed` 参数（用 `crc32(b.id)`）；`roof()` 增加 2–3 个可选配件：太阳能热水器排管（`prism` 斜板 + `Alloy` 支架）、女儿墙压顶分缝、检修爬梯、屋顶水箱；按 kind/id 选用 | 俯视/远景（`Residences.jpg` 屋顶是大色块）真实度明显提升，素材成本极低 | 纯几何追加；平屋顶建筑 10 栋 + 宿舍屋顶，新增面数可控；注意 `facade_landmarks.py` 的 `sport` 不用 `roof()`、`innovation` 用一次 `roof(...,machinery=True)` 已兼容 |
| 9 | **建筑入口只有光板 apron**：每栋楼门外 4.45 m 铺地条+7.3 m 深 apron（`BuildFacadeApproach`），没有任何家具/花池/车架（只有自行车站 4 处硬编码） | `CampusArchitecture.cs:102-106`（台阶压条）、`:104,205`（apron 宽度）、`:217-244`（`BuildFacadeApproach`）；`CampusDressing.cs:30-33`（4 个 `BicycleStation` 位置硬编码）、`:158-186`（已实现 `BicycleStation`）、`:122-142`（`TransitStop`） | 在 `CampusDressing.Exteriors` 末尾遍历 `CampusLayout.Buildings`：每栋入口两侧 ±(entryWidth/2+2.2) 处放 2 个 `CampusMeshBatch.Rod/Box` 花池（石材池沿+`Ball` 绿篱）+ 1 个 `Bench`（复用 `CampusEnvironment` 的 `Bench` 逻辑或直接摆 `Props/Bench`）+ 按 `id.GetHashCode()` 给 1/3 建筑配 3 位 `BikeRack`（已有 prefab）；全部用 `CampusSitePlan.OnRoute`/`InBuildingPlot` 做避让 | 街道层近景从"广场+大门"变为有生活感的入口；对第一人称最有效 | 纯运行时 C# 生成，不改美术资源；注意不要挡住 `Entry ramp`（1.6 m 宽坡道，`:220`）与 `TeachingCourtyard`；新增碰撞体只在需要处加（花池 `Collider`，坐凳不加） |
| 10 | **色板偏白偏冷、与实景照片有差**：`COLORS` 中墙体多为 `D7D2C6/DCDDD3/E4DDD1`，roughness .63–.80；`DormBrick` 仅 1/4 宿舍；预览里建筑普遍白+蓝灰屋顶 | `Architecture/facade_materials.py:22-61`（`COLORS`）；`CampusMaterials.cs:19-54`（地面/环境色板）；`Previews/Survey/Unity/Residences.jpg` | 等 photo-researcher 产出实测照片后校准：① 教学楼/实验楼改暖米白、增加 `Terracotta` 窗间板比例；② 宿舍 4 组 accent 改为米黄/砖红/浅灰/灰绿并保证每色 ≥3 栋；③ 屋顶 `RoofBlue` 略降饱和（当前 5F7584） | 整体色调从"CG 白模"向"合工大实景"靠拢，同时影响 39 栋 + 8 学院楼的统一观感 | 只改 `COLORS` 常量后重跑 `build_blocks.py`（`unity_surfaces` 会把新色写入 38 个 `.mat`）；风险最低，但需等照片结论，避免拍脑袋 |
| 11 | **地面层只有"色块+中心虚线"之外的空白**：铺地用单一 `RoadSetts` 贴图平铺，无井盖以外的小尺度；`CampusEnvironment.cs:151-183` 的兜底里才有图书馆前广场、活动桌地块；广场边缘与路缘无高差/勒脚细节 | `Survey/plan.py:163-179`（`levels` 层：`RoadAsphalt 0.024 / RoadSetts 0.045 / RoadGranite 0.059 / RoadWalkSlabs 0.045`）；`Roads/road_assets.py` | 在 `plan.py` 的 `levels` 中插入：① 广场 `plazas` 内每 4–6 m 的 `RoadGranite` 分格带（`plazas.intersection(line.buffer(.05))` 或用方环差分）；② 宿舍中庭与建筑间 3.2 m 步道（`courts` 已有，`:108-115`）加侧石边带；③ 主要路口加 1–2 处盲道/减速带色带 | 俯视（`DongfengAerial.jpg`/`Axis.jpg`）与行走时脚下细节更可信 | 同 #3 的三角化/面积断言；`RoadGranite` 仅 2 876 m²（`Survey/survey.json`），层序在 `RoadSetts` 之下不能重叠；只影响 `CampusRoadNetwork.fbx` |
| 12 | **周边 630 栋天际线是 4 色"纸模"**：`District.fbx` 每栋 2–4 个盒子、随机层数（7/12/16/18/24/25）无窗；`build_district.py` 里唯一贴图 `Neighborhood.png` 仅 6 KB，且运行时被 `CampusPrecincts.District` 强制替换成 4 个纯色材质 | `Survey/build_district.py:15,19-42`；`CampusPrecincts.cs:78-103`（`District` 加载与材质替换） | ① `build_district.py` 生成 1 张 256×256 的窗格+阳台贴图（亮/暗窗随机）并把 UV 从"每 8 层/每 8 开间 0..1"（`:30,40-42`）改为可平铺；② `CampusPrecincts.District` 不再全部替换成纯色，而是给 `Neighborhood` 贴图 × 4 个色调（保留 `Slate/Cool/Warm/Ivory` 分色，加乘以贴图的材质或顶点色）；③ 近校区一圈（距边界 < 150 m）手工增加 10–15 栋带窗带的楼替换远景盒 | 从田径场/东风广场向校外看（`Library.jpg` 左侧、`Residences.jpg` 远景）不再是"白纸板城市" | 需同时改 `District.fbx` 与 `CampusPrecincts.cs`（不在本审计可写目录，主代理执行）；纹理只增加 1 张 256²，性能可忽略（已按 290 m 瓦片合批，`build_district.py:20`）；注意 `District` 阴影已关（`CampusPrecincts.cs:102`） |

**未列入 Top 12 的观察**：`FCX_Glass*` 目前靠 `Window.png` 的每窗 UV 垂直渐变（上浅下深+左右暗边，`facade_materials.py:104-111`）讨巧，近看 2 m 内可察觉是"贴图假反射"；路灯/垃圾桶/长椅已全部有 FBX（`Props/*.fbx` 90–137 KB），仅 `Dressing` 兜底逻辑才用盒体；`welcome` 体量（27×18×9）远小于北门校名墙的视觉权重，不适合动尺寸（会碰碰撞体），只能靠入口家具（#9）提气。

---

## 4. 材质 / 贴图现状

### 4.1 贴图清单（建筑/场地）

| 位置 | 内容 | 尺寸/大小 | 用途 |
|---|---|---|---|
| `Resources/Surfaces/` | `Asphalt/Bark/Brick/Grass/Paving/Plaster/Wood` 各 `_Color.jpg`+`_Normal.jpg` | 0.4–1.5 MB/张；`CampusClouds.hdr` 5.2 MB | `CampusMaterials.Map()`（`CampusMaterials.cs:60-73, 76-91`）把一部分给运行时 Solid 材质（Asphalt、Grass、Brick、Paving、Wood、Bark、Limestone、Plaster），`CampusEnvironment` 程序树/兜底路面/兜底立面使用；天空全景 `FeicuiSkyPanorama`（`:148-157`） |
| `Rebuild/Architecture/Textures/` | `Granite/Plaster/Stone/Tile/Window/Wood.png`（各 512²，程序生成，`facade_materials.py:82-111`） | 6 张，总量 < 1 MB | 38 个 `FCX_*.mat` 的 `_BaseMap`（`m_Texture: guid:2800000`）；**仅 albedo，无对应法线/粗糙度贴图** |
| `Rebuild/Architecture/Materials/` | 38 个 `FCX_*.mat`（`facade_materials.py:22-61` 的 `COLORS` 表逐一生成，`facade_unity.py:52-80`） | 文本 YAML | 建筑立面/门窗/屋顶/文字/发光件 |
| `Rebuild/Roads/` | `RoadAsphalt/RoadGranite/RoadMarking/RoadSetts/RoadWalkSlabs` 的 Albedo+Normal（除 Marking） | 0.2–0.5 MB/张 | `CampusRoadNetwork/CampusLakesideWalk` 通过 FBX `.meta` 绑定；`RoadAsphalt` 有 `_NORMALMAP`（仅此路网材质有） |
| `Rebuild/Athletics/` | 9 个 `FC_*.mat` + 8 张 Albedo + 7 张 Normal（`FC_Kit` 为 atlas 色卡） | ~0.2–0.5 MB/张 | 体育场地 |
| `Rebuild/Portal/` | `Mineral.png`（512² 花岗岩骨料）+ 13 个 `Danxia*.mat` | 345 KB | 北门 |
| `Rebuild/Site/Materials/` | 45 个 `FC_*.mat`（东风广场/桥/观景台/门） | 文本 + `Neighborhood.png` 6 KB | `build_landmarks.py` 的 `color_foundry`（`build_landmarks.py:35-49`）纯色+PBR 数值，几乎无贴图 |
| `Rebuild/Littoral/`、`Props/`、`Civil/`、`Interiors/`、`Nature/`、`MilkFrog/`、`Characters/` | 各 1–4 张贴图 + atlas 材质 | 合计约 8 MB | 植物/道具/室内/角色/摆渡车 |

### 4.2 关键属性与问题

- **建筑 38 材质中 0 个 `_NORMALMAP`**（脚本核对 `grep -l _NORMALMAP Architecture/Materials/*.mat` = 0/38）。`FCX_Plaster` 示例：`_Metallic: 0`、`_Smoothness: 0.22`、`_BaseColor: (0.863,0.867,0.827)`、`m_ValidKeywords: []`；`FCX_Glass`：`_Metallic 0.32`、`_Smoothness 0.73`、`_BaseColor (0.463,0.612,0.655,1)`，无透明关键词 → 玻璃是不透明高光板；`FCX_Canopy` 是唯一透明材质（alpha 0.43 + `_SURFACE_TYPE_TRANSPARENT`，`facade_unity.py:58-63`）。
- **纯色 vs 贴图**：`COLORS` 共 **38** 个键，其中 **26** 个带 `texture`：21 个共用 5 张灰度噪声图（Granite/Stone/Plaster/Tile/Wood，对应 Granite/GraniteCool/StoneLight/StoneMid/Foundation/TowerStone/DormSand/DormGray/DormSage/DormBrick/RoofZinc/RoofMuted/RoofBlue/Plaster/SandPlaster/Ivory/Terracotta/SportTile/SportRed/Wood/RoofBlue 等），5 种玻璃（Glass/GlassDark/GlassSmoke/GlassMid/GlassWarm）共用 `Window.png`（每窗 UV 0..1 渐变，`facade_geometry.py:161-168`，`facade_materials.py:104-111`）；其余 **12** 个（DiningJade、Copper、Frame、Alloy、Steel、Shadow、BlueTrim、SportEdge、Glow、Gilt、SignIvory、Canopy）是纯色 + metallic/smoothness。贴图是 `灰噪声 × BaseColor` 的单通道乘色，没有色相变化与污渍/风化。
- **文字**：北门/东风广场/建筑门牌的中文行书字在 Blender 里转网格（`build_portal.py:173-202`、`build_exteriors.py:47-85`、`build_colleges.py:94-102`），运行时门牌与 Wayfinding 用 `TextMesh` + OS 字体（`CampusArchitecture.cs:19-52`，`Microsoft YaHei` 等回退链），非 Windows 平台会丢字。
- **可改进点**：① 建筑材质补 `_NORMALMAP`/`_METALLICGLOSSMAP`（见 #1）；② 玻璃从"不透明高光"升级为带环境反射/夜间自发光（#2）；③ `Granite/Stone` 贴图加入 2–3 种色调变体或顶点色，打破大面积同色（#10）；④ `FCX_Smoothness` 普遍 0.70–0.78 的抹灰略偏"塑料"，照片对照后降到 0.55–0.65 更真实（`facade_materials.py:28-30` 的 roughness .74–.78）；⑤ 道路标线 `RoadMarking` 无 Normal 无妨，但 `RoadSetts` 贴图 tile 尺寸与 `plan.py` 三角面尺度需一致（当前靠 `road_assets.py` 的 UV 映射）。

---

## 5. 性能与工程约束

### 5.1 资源体量（实测 `du -sh`）

- `Resources/Rebuild/` 合计 **97 MB**：Architecture 28、Characters 14、Site 9.6、Athletics 7.9、Colleges 7.2、MilkFrog 6.5、Nature 4.6、Interiors 4.0、Littoral 3.7、Roads 3.7、Props 3.4、Portal 2.1、Transport 1.8、Civil 0.84（MB）。
- 建筑：39 个 `FCX_*.fbx` 合计约 **27.2 MB**、**约 177 万三角面**；其中 13 栋宿舍占 15.5 MB / 约 106 万面（每栋 76k–98k 面、1.0–1.3 MB），12 栋教学楼 4.5 MB（每栋 24k–35k 面），图书馆+科教楼 1.6 MB / 45k+47k 面。依据：`Survey/blocks.json`、`Signature/verification.json` 与 FBX 文件大小。
- 源文件：`Survey/CampusBlocks.blend` 17.6 MB、`CampusSurvey.blend` 9.7 MB、`Site/FeicuiLandmarks.blend` 9.2 MB、`Colleges/Colleges.blend` 6.8 MB、`Signature/*.blend` 3.0+1.5 MB、`Littoral/LirenLittoral.blend` 3.4 MB、`Architecture/Feicui_Exteriors.blend` 1.9 MB、`Portal/DanxiaNorthGate.blend` 2.1 MB、`Athletics/CampusAthletics.blend` 1.9 MB。
- 发布包：`Builds/` 375 MB（含 .windows-pending 临时目录）。

### 5.2 运行时成本（`PlayMode.txt` / `WindowsPlayer-Smoke.log`）

- 启动后 **14 012 个 renderer**、0 个 invalid material（`PlayMode.txt:3`）；`CampusLittoral` 放 15 个植物床 LOD 组（`WindowsPlayer-Smoke.log` 末行）。
- 39 栋楼**一次性**实例化（`CampusEnvironment.cs:25`），每栋 2 级 `LODGroup`（`CampusAuthoredExteriors.cs:33-35`）；8 栋学院楼按相机 375–700 m 逐步懒加载（`CampusColleges.cs:133-148`）。`CampusEnvironment.Build` 在 `CampusGame` 里同步跑（`CampusGame.cs:65`），包含：树/灌木（`Landscape`，优先 `.bytes` 网格）、19 个 `Grove`、湖岸柳树、`Boundary` 每 6 m 一段围栏+碰撞、`CampusDressing` 的 Drain/Manhole 合批（`CampusRebuiltProps.SurfaceBatch`，120 m 瓦片）、8 处 Wayfinding `TextMesh`。任何在 `CampusEnvironment` 新增的每栋循环（如 #9）都会线性加到启动耗时上，建议控制在百级实例内。
- 施工/重建后必须过的验证：`SurveyCheck.cs` 自动步行 39/39 门槛、4741 条车道采样无阻挡（`PlayMode.txt`）；`Signature/verify_signature.py` 校验 FBX 哈希与材质映射（`verification.json`）；`Portal/verify_portal.py`、`Athletics/verify.py`、`Colleges/verify.py`。**碰撞体不来自 FBX 几何**（建筑碰撞在 `CampusArchitecture.cs:178-213` 与各 `Collider`/Solid 处硬编码），所以改外观不动碰撞是安全的，但改入口/体量尺寸必须同步 `CampusLayout` 与碰撞代码。

### 5.3 构建耗时与慢环节

- Blender 导出本身很快：`Survey/blocks.log` 单栋 `export finished in 0.02–0.08 sec`，35 栋模型在一个 `-b` 进程内顺序完成（含字体转网格 `sign_sculptor` 与 6 张 512² 贴图生成；`blocks.log` 共 144 行）。日志中没有整体秒数，按导出耗时判断 `build_blocks.py` 属于"分钟级以内"。
- 相对慢/重的环节（按代码量与 I/O 判断，无计时日志）：① `Survey/plan.py`：对 227 个 OSM 要素做 shapely 布尔差集 + `segmentize(4.5)` + 对 7 层地表做 `constrained_delaunay_triangles` + `union(..., grid_size=.01)`，并输出 2130×2250 的 PNG（`plan.py:153-221`）——是全管线最重的一步；② `Survey/build_ground.py`：把 `surface.json` 三角面按 3 m 瓦片拆成 12 个 `RoadNetwork_xx_xx` 对象再导 FBX（`build_ground.py:23-35`）；③ `Site/build_landmarks.py` 699 行、`Athletics/build.py` 522 行、`Portal/build_portal.py` 537 行（含 `--render` 时 Cycles 渲染 5 张预览，最慢的是渲染不是建模）；④ 运行时：`CampusEnvironment.Build` 的程序化摆放 + `CampusRebuiltNature` 的 `.bytes` 解析在启动时同步执行。
- **顺序强约束**：`Colleges/build_colleges.py` → `Survey/plan.py` → `build_ground.py` → `build_blocks.py` → `Signature/build_signature.py`（最后，否则 `FCX_science/library.fbx` 被 37 栋的旧 landmark 分支覆盖，`Signature/README.md:3`；`build_blocks.py:79` 已显式跳过两者）→ `build_district.py` → `Portal` → `Athletics` → `Site/build_landmarks.py`（覆盖 `DongfengPlaza` 等）。`plan.py` 读取 `CampusLayout.cs` 与 `Colleges/survey.json`（`plan.py:41,123`），`build_blocks.py` 读取 `CampusLayout.cs` 文本（`build_exteriors.py:36-44`）——**改 `CampusLayout` 的 id/名称/尺寸字符串格式会让正则解析失败**（`build_exteriors.py:42-43` 会抛 "no buildings or duplicate exterior IDs"）。依赖环境：Blender 5.3、Python 3.10+ with Shapely 2.1+ 与 Pillow、Windows 字体目录（`simhei.ttf/simkai.ttf/STXINGKA.TTF/timesbd.ttf/arialbd.ttf`）。

### 5.4 潜在风险 / 工程坑（改造前须知）

1. `CampusColleges.cs`、`CampusOsmShoreline.cs` 是**生成文件**，手工改会被下次构建覆盖；对应模板 `Colleges/CampusColleges.cs.in`、`Survey/plan.py:185-196`。
2. `FCX_*.fbx.meta` 里材质 GUID 映射是 `facade_unity.py:83-93` 按 `sha256('FeicuiCampus/Architecture/...')` 算的；新增材质名必须同时出现在 `COLORS` 里、由 `unity_surfaces` 生成 `.mat`，否则 FBX 的引用会断（`build_signature.py:27-36` 的 `check_meta` 会在 Signature 构建时 assert）。
3. `Colleges` 的 FBX `.meta` 要求 `isReadable:1`（`build_colleges.py:325-327` 用正则强制改写，数量不为 1 时抛异常）。
4. `CampusAuthoredExteriors.cs:16-21` 要求 FBX 内必须有名为 `Shell` 和 `Fittings` 的网格节点；新增导出节点命名不要破坏该约定。
5. 运行时覆盖 `CampusArchitecture.cs` 里的迎宾门（`BuildOpenGlassDoors`/`BuildVestibule`）会与 Blender 端 `portal()` 预留的 2.4 m×2.3 m 净空（`Signature/verification.json` 的 `entry_clear_m`）冲突；改入口宽度需同步 `CampusLayout.DoorLocalZ/DoorFloor`（`CampusLayout.cs:23-28`）。
6. `CampusMaterials.cs:112-121` `NewLitMaterial()` 依赖 `Resources/FeicuiLit.mat` 模板；修改 URP 资产或 shader 会影响所有运行时 `Solid()` 材质。
