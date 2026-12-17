# 合肥轨道交通 3 号线 · 工大翡翠湖校区站

[站前与接驳预览](Approaches.jpg) · [七条折线](WalkLinks.json) · [接驳模型](MetroWalks.blend) · [站口透视](Entrance.png) · [卷闸与导览](Threshold.png) · [南门来向](Return.png) · [步行牌视角](Walk.png) · [落位核对](Placement.png) · [Blender 源文件](Metro.blend)

三个地面站口共用站棚，独立显示编号、周边图与方向提示。入口有落下的卷闸、锁扣和“仅供展示 · 不可乘车”告示。这是游戏功能说明，不代表现实车站停运。无地下站厅、交通交互、导航触发或换乘逻辑。站棚单体图使用中性地面。接驳图按 Logs/FrogPass/26-metro-1~3.png 的机位和局部俯视分别在独立 Blender 中复现，背景仅含简化路面、部分围栏、草地和复用的树木小品。

## 接口及地图锚点

`FeicuiCampus.CampusMetro.Build(Transform root, CampusMaterials m)` 接收校园外景根节点及现有材质集。同一根节点重复调用只放置一组。材质由 FBX 的 `externalObjects` 引用独立 URP Lit 资产，不改全局调色。缺少站棚时整组跳过，缺少某口的贴牌网格时跳过该口，3 号口缺失时不设导向牌。

| 只读 Vector3 | OSM 节点 | 原始经度、纬度 WGS84 | 原投影 X, Z (m) | 游戏 X, Y, Z (m) | Unity Yaw |
| --- | --- | --- | --- | --- | --- |
| `CampusMetro.Exit1` | [8570567784](https://www.openstreetmap.org/node/8570567784) | 117.2003916, 31.7673823 | 240.265, -455.644 | 240.265, 0, -455.644 | -138.1° |
| `CampusMetro.Exit2` | [8570567785](https://www.openstreetmap.org/node/8570567785) | 117.1993241, 31.7665796 | 139.351, -544.900 | 132.800, 0, -536.600 | 51.8° |
| `CampusMetro.Exit3` | [8570567786](https://www.openstreetmap.org/node/8570567786) | 117.1997961, 31.7679045 | 183.971, -397.578 | 183.971, 0, -397.578 | -136.4° |
| `CampusMetro.SouthGateSign` | 布置点 | — | — | 153.700, 0, -407.750 | -17° |

锚点是校园局部坐标，X 向东，Z 向北，Y 向上。站口原点取卷闸中心在地面的投影，位于关闭的入口，请勿用作角色出生点。局部 −Z 朝外，+Z 为站棚纵深。地面上的 3 号口观察点可用 `(186.0, 0, -395.44)`。

## 资料与判断

1. [原始 highways.json](../Survey/research/raw/highways.json) 的 `osm3s.timestamp_osm_base` 为 2026-12-16 02:27:05 UTC。三个 `railway=subway_entrance` 的 `ref` 依次为 1、2、3。站名及拼音取自 [3473112198](https://www.openstreetmap.org/node/3473112198)，站心投影 (171.190, -453.842)。[1235821571](https://www.openstreetmap.org/way/1235821571) 标明合肥轨道交通 3 号线。站心及两个 `stop_position` 8480125216、8480148853 均不放地面模型。
2. [osm_highways.json](../Survey/research/raw/osm_highways.json) 和 [relations.json](../Survey/research/raw/relations.json) 的数据基准为 02:28:03 UTC，分别用于核对道路中心线和校界、门楼、步行区几何。较晚的道路专档不含独立站口节点。经纬度按 [survey_geo.py](../Survey/research/survey_geo.py) 计算。`X = (lon − 117.19785) × 111195 × cos(31.77148°)`，`Z = (lat − 31.77148) × 111195`。小数位用于程序定位，不表示测绘精度。
3. [landuse_poi.json](../Survey/research/raw/landuse_poi.json) 中南门节点 [3315847362](https://www.openstreetmap.org/node/3315847362) 投影 (137.971, -415.669)。[20701545](https://www.openstreetmap.org/relation/20701545) 为门楼轮廓，中心约 (130.05, -410.27)。实际核对沿用 `CampusSitePlan.Gates` 的 (137, 0, -413)、Yaw −52° 和 `CampusGateModels` 的门墩、玻璃翼墙、旗杆、23 × 25 m 门前铺地及围栏开口。门楼轮廓中心与通行节点用途不同，未移动校门，也未整体平移站点。
4. [校区总平面图](../Survey/research/photos/official_master_plan_feicui.jpg)、[南门夜景](../Survey/research/photos/official_south_gate_night.jpg)、[正面](../Survey/research/photos/south_gate_day_baike.png)、[侧面](../Survey/research/photos/south_gate_day_baike2.jpg) 用于确认校园朝向、开口、铺地、翼墙和色调。另核对了[校外国语学院 2026-07-04 通知](http://wgyxy.hfut.edu.cn/2026/0704/c13311a322266/page.htm)和[附图](http://wgyxy.hfut.edu.cn/_upload/article/images/80/35/8f5ff63b4b20ac44ac9d7ce4279b/7b263acf-b670-4082-805e-71c6090733c3.png)。通知确认南门在翡翠路与锦绣大道交叉口，可乘 3 号线到达。附图校门同侧标 C、对面标 A，方位与 OSM 3、1 相符。附图未证实 2 号口字母。模型统一按原始 `ref` 标号，未把字母对照当成现场标识实测。
5. 照片没有可量测的站棚正侧立面。1、3 号口纵轴参考附图条形符号与翡翠路走向，2 号口大致平行支路 1545613928。开口方向、尺寸、高程、弧面雨棚、天窗、绿色腰线、玻璃丝印、排水构件、导视版式和新增步行牌均为设计推定。深色玻璃用不透明材质表现，门前三级浅坡按游戏尺度处理。标牌与纹理自行绘制，未使用现场照片或官方徽标作贴图。

## 接驳与地图

[WalkLinks.json](WalkLinks.json) 的 `paths` 与 Survey/plan.py 读取的折线和 CampusOsmShoreline.MetroWalks 对应。每条 `points` 从站前或共享分岔至 `sidewalkEdge`，均为校园平面 [X, Z] 米。中心线非车道，`width` 为通道宽度，接点沿街两侧建议各留 3 m 不种树设灯。2 号口的东北支线从西南支线分出。`way=0` 指已有南门前场。以下宽度与道路横断面按本次项目设计，均非现场量测。

| 站口 | id | OSM way | 端点 X, Z | 宽 m |
| --- | --- | --- | --- | ---: |
| 1 | Jinxiu | 1209387189 | 218.354, -472.759 | 4.0 |
| 1 | FeicuiEast | 493388198 | 221.518, -430.765 | 4.0 |
| 2 | FeicuiSW | 493388198 | 115.864, -525.433 | 4.0 |
| 2 | FeicuiNE | 493388198 | 129.658, -513.882 | 4.0 |
| 2 | Service | 1545613928 | 131.109, -544.150 | 3.6 |
| 3 | FeicuiCampus | 324769654 | 202.004, -406.200 | 4.0 |
| 3 | SouthGate | 0 | 153.414, -411.230 | 4.4 |

- [核对图](Placement.png) 复用了回读的路网轮廓。翡翠路单幅 10.5 m、锦绣大道单幅 9.6 m、站南服务路 5.2 m，加外侧 2.2 m 人行道，接点距对应中心线分别 7.45、7.0、4.8 m。南门两条车道沿用 330067861、1516037096。3 号口直达翡翠路的通道经过本次未建的 1515964581 参考线，若日后建设该路需重裁。
- OSM 入口周边 70 米内未见足以确定本次步道的独立几何。铺装边界、树池、灯位和座椅均为游戏估算。没有补画机动车道或未经核实的过街点。1、2 号口只提示校园在对侧。南门铺地边至 3 号口前场折线 41.01 m，从导向牌在通道上的投影起算 38.34 m，牌面取约 40 m。
- 1、3 号口用原投影。2 号原点距服务路 1545613928 中心线仅约 0.9 m，沿用西北让位 10.57 m（ΔX −6.551，ΔZ +8.300）。原站棚含基座范围 6.86 × 12.94 m，最高 4.936 m。站棚外框距当前道路铺地分别为 17.29、1.45、15.70 m。
- 三处新增铺装含树池约 494.8、351.8、400.7 m²。Y = 0.036 m，低于路侧 0.045 m 和门前 0.052 m，分别在其下搭接 0.15、0.14 m。回读接点平面偏差最大 0.0037 m，范围离车道及路缘至少 1.876 m，离南门柱墙包络至少 6.41 m，离校界线至少 1.178 m。围栏按 6 m 分段、南门洞裁切和 0.49 m 保守缓冲，离铺装最近 0.688 m。与原地形、湖畔步道、步行广场 4625688 和 District 楼体一并核对。数值仅指离线几何。
- `MetroWalks.fbx` 仅含三个局部网格 Court1 / 2 / 3，分别 7061、7229、8361 个三角面。共用 MetroStone、MetroAlloy 及已有 RoadSetts、RoadWalkSlabs。铺地由原地形承托。站棚 LOD 创建后独立加载铺地，缺资源时跳过相关小品。CampusMetro 复用 17 株乔木、9 株灌木、10 盏灯、6 把长椅和 3 对分类桶，静态设施配简化碰撞。Start 在外景根节点初始化完成后将灯位注册到共享的 CampusStreetlights 灯池。

## 资产及验收

`Resources/Rebuild/Metro/` 下的 `MetroPavilion.fbx` 分主体与近景两层，分别为 6,260 和 7,568 三角形。`MetroExit1/2/3.fbx` 各含 8 个贴牌面，`MetroWalk.fbx` 为双面指示牌。主体、贴牌与编号共用四种材质和两张图集。近景增加卷闸片、扶手、触感砖、排水格栅等，远景保留位置、编号和封闭告示。盒碰撞由 `CampusMetro` 创建，FBX 不生成碰撞。牌下保留通行净高，站棚未加整块铺地碰撞。

| 取景 | 相机 (X, Y, Z) | 朝向 |
| --- | --- | --- |
| 南门外双面牌与 3 号口 | (150.35, 1.60, -414.50) | Yaw 45°，仰约 1.7°，水平视野约 60° |
| 3 号口正面斜看 | (193.1, 1.75, -395.2) | Yaw 250.6°，略仰 |
| 3 号口卷闸和站名 | (188.8, 1.65, -392.5) | Yaw 223.6°，仰约 6° |
| 1 号口 | (249.3, 1.75, -453.0) | Yaw 248.9° |
| 2 号口 | (123.4, 1.75, -537.6) | Yaw 78.8° |

复现站前截图可用各站口局部坐标 (5.4, 2.45, -9.3) 看向 (0.25, 2.15, 0.5)，垂直视野 47°。推荐白天和夜晚各沿蓝线步行一次，看站名、双面箭头、进出 LOD 的可读性、入口台阶与门前阻挡。再沿现有南门车道通过，核对没有新增碰撞伸入车道。玩家地图建议使用三个 `Exit` 锚点并注明仅外观，避免提供乘车目的地。

## 离线复核与重制

在仓库根目录执行。普通 Python 需 Pillow、NumPy、Shapely 2.1+，当前工作区可使用 `FeicuiCampus/Logs/Survey/packages`。Blender 用独立后台进程及自带 Python。中间数据放在 `FeicuiCampus/Logs/FrogPass/MetroStudy/`。`placement.py` 更新本目录的落位图。

```powershell
$blender = 'C:/Program Files/Blender Foundation/Blender 5.3/blender.exe'
& $blender --background --factory-startup --disable-autoexec --python-exit-code 1 --python Art/Rebuild/Metro/verify_metro.py -- --site
$env:PYTHONPATH = (Resolve-Path 'FeicuiCampus/Logs/Survey/packages').Path
python -B Art/Rebuild/Metro/placement.py
```

仅重制接驳时，使用已有 Survey 的 district.json 和 Logs/Survey/surface.json。若从零准备路网，可先用 `approaches.py --links-only` 独立生成 WalkLinks.json，待 Survey 生成路面后再执行以下三步。第一步只在内容改变时写折线，最后一步在临时目录输出六张预览。

```powershell
python -B Art/Rebuild/Metro/approaches.py
& $blender --background --factory-startup --disable-autoexec --python-exit-code 1 --python Art/Rebuild/Metro/build_walks.py
& $blender --background --factory-startup --disable-autoexec --python-exit-code 1 --python Art/Rebuild/Metro/preview_walks.py
```

重制站棚时先用普通 Python 运行 `python -B Art/Rebuild/Metro/artwork.py`，再用下列命令。会覆盖本套模型、图集、预览和导入设置，请先保留任何手工修改。`Metro.blend` 按构件分组，在原点展示 3 号口，1、2 号贴牌和步行牌横向分开展示。导出时所有站口贴牌都使用与主体相同的原点。字体来自本机微软雅黑和 Arial，运行时无需字体。

```powershell
& $blender --background --factory-startup --disable-autoexec --python-exit-code 1 --python Art/Rebuild/Metro/build_metro.py -- --preview
```

地图数据 © [OpenStreetMap contributors](https://www.openstreetmap.org/copyright)，原始与衍生地图数据按 [ODbL 1.0](https://opendatacommons.org/licenses/odbl/1-0/) 提供。
