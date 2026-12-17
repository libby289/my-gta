# 东区露天游泳池

[场地俯视](Court.jpg) · [北门](NorthGate.jpg) · [池沿](Coping.jpg) · [向北看体测中心](Deck.jpg) · [落位与种植图](Placement.png) · [坐标 JSON](Placement.json) · [可编辑源文件](EastPool.blend)

## 接口与落位

[CampusAquatics.cs](../../../FeicuiCampus/Assets/FeicuiCampus/Scripts/World/CampusAquatics.cs) 的入口是 `CampusAquatics.Build(Transform root, CampusMaterials m)`。传入校园外景根节点，重复调用按直接子节点名去重。所有材质由 [EastPool.fbx](../../../FeicuiCampus/Assets/FeicuiCampus/Resources/Rebuild/Aquatics/EastPool.fbx) 绑定，保留统一调用参数，不改校园材质或原始资产。共享代码已由集成方接入。

| 项目 | 校园局部米制位置或范围 |
| --- | --- |
| `CampusAquatics.Center` | Unity XYZ (497, 0, 312.2)，Y 轴旋转 +0.2104°，长轴北偏东 |
| 围界 | 26.4 × 45.6 m，西北 (483.884, 335.048)，东北 (510.284, 334.951)，东南 (510.116, 289.352)，西南 (483.716, 289.449)，均为 XZ |
| 水面 | 24.4 × 41.0 m，Y 0.09 m，池岸 Y 0.205 m。沿用连续地形，水下深度为着色表现 |
| 封闭北门 | 中心 XZ (498.703, 334.834)，正对体测中心南门 XZ (498.750, 345.575) |
| 碰撞 | 四个厚 0.30 m、顶高 2.08 m 的静态盒围成封闭边界，门楣另一个盒到 2.58 m。全部为实心碰撞。池面无碰撞，无触发器，无游泳注册，不阻挡上空 |
| 取景 | XYZ (528.82, 42, 263.08) 看 (497, 0, 313.90) 核对全景。(500.80, 1.69, 340.21) 看 (498.72, 1.29, 334.77) 核对北门。从东侧步道 (518.1, 1.7, 322.8) 朝西，检查栏杆与池梯 |

`CampusAquatics.Contains(Vector3 position, float margin = 0f)` 接收校园局部坐标，忽略高度，按逆旋转后的矩形判断。半宽、半长分别是 13.2 和 22.8 m，四边各扩展 margin 米。当前 [CampusSitePlan](../../../FeicuiCampus/Assets/FeicuiCampus/Scripts/World/CampusSitePlan.cs) 的 InSportsGround 已调用该方法，[CampusEnvironment](../../../FeicuiCampus/Assets/FeicuiCampus/Scripts/World/CampusEnvironment.cs) 的网格乔木与灌木分别传递 4.2 m、2.1 m 的合计余量，范围为 34.8 × 54.0 m 和 30.6 × 49.8 m。路侧乔木另按 2.75 m、步道树按 2.5 m。边界不依赖初始化顺序，脚本不扫描、移动或隐藏已经生成的植被。整个校园共用种植随机序列，早期冲突点会随道路与种植规则变化。

## 依据与推定

- [体育设施原档](../Survey/research/raw/osm_leisure_sport.json) 数据基准时间为 2026-12-16 02:28:03 UTC，与 [土地及 POI 原档](../Survey/research/raw/landuse_poi.json) 中 [way/325191847](https://www.openstreetmap.org/way/325191847) 节点一致。标有 leisure=swimming_pool、access=no。[历史](https://api.openstreetmap.org/api/0.6/way/325191847/history.json) 显示 2025 年第 3 版删除名称，保留类别及访问限制。地图数据 © [OpenStreetMap contributors](https://www.openstreetmap.org/copyright)，[ODbL 1.0](https://opendatacommons.org/licenses/odbl/1-0/)。
- 采用 [survey_geo.py](../Survey/research/survey_geo.py) 的 WGS84 原点 117.19785°E、31.77148°N。X 为经度差 × 111195 × cos(31.77148°)，Z 为纬度差 × 111195。原池心 (117.20311945°E, 31.77429985°N)，对应 (498.136, 313.553)。约 29.40 × 48.92 m，面积 1438.06 m²。[建筑](../Survey/research/raw/osm_buildings.json) 北邻体测中心 325191848、东邻 931362741，西侧网球场 325191846，北方东田径场及西北排球场均在外廓之外。[道路](../Survey/research/raw/osm_highways.json) 包含环池步道 931362744 和东侧支路 931362739。
- [校方地图](https://www.hfut.edu.cn/info/1145/4260.htm) 与[本地总平面图](../Survey/research/photos/official_master_plan_feicui.jpg) 的 3-15 泳池图例、[校保卫处迎新路线图](https://bwzx.hfut.edu.cn/__local/6/01/6B/BB1F04EDC53EA14AC064BFCD479_3CA7EF39_2FEFC.jpg) 的蓝色矩形共同支持相对位置。[本地体育馆照片](../Survey/research/photos/gymnasium_blue_roof_edge.jpg) 只能说明附近场馆形态。
- [Esri World Imagery](https://server.arcgisonline.com/ArcGIS/rest/services/World_Imagery/MapServer/tile/19/213296/432833) 及邻接影像可见深绿矩形池面、浅色围边、北侧横向建筑和西侧网球场。[查询点元数据](https://services.arcgisonline.com/ArcGIS/rest/services/World_Imagery/MapServer/identify?geometry=117.20312%2C31.77430&geometryType=esriGeometryPoint&sr=4326&tolerance=1&mapExtent=117.2026%2C31.7738%2C117.2036%2C31.7748&imageDisplay=650%2C650%2C96&layers=all&returnGeometry=false&f=json) 给出 Vantor Vivid Advanced，GE01，2026-03-13，分辨率 0.46 m，精度字段 8.47 m。只作露天形态判断，未将影像拷入模型。实际水质、水位、运营情况及 3 月之后变化未核实。
- 沿用已确认的游戏退界方案。尺寸、门位、栏杆、搪瓷牌、警示文字、不锈钢梯、救生圈、溢流槽、检修盖、磨损和水下标线均为美术推定，没有声称为实测。北门“禁止入内”用于解释游戏边界。未制作室内设施、浮绳或出发台。

## 复查与复现

1. 当前 [Survey/plan.py](../Survey/plan.py) 按旋转后的泳池外廓裁切北侧门前铺装，留 0.015 m 掩膜缓冲。2026-12-16 的 FBX 回读最小接缝约 0.012 m。按 1144 段道路与步道宽度检查，最近通行带是南侧步道，余量约 1.23 m。到双坡约 3.82 m，到原 Fitness 碰撞壳约 6.42 m。均为平面静态检查。
2. 6 个批次网格，4 个独立材质。水面使用独立的 URP 17.6 不透明着色器，混合动态坡度、聚光纹、菲涅耳与管线默认环境贴图。北立面为单平面估算倒影，不额外渲染反射相机。水面在 Water 层，不进入湖面镜像。近、中、远档分别为 35634、9832、454 个三角面，细节和外廓的屏占比切换值为 0.24 和 0.075。碰撞独立于 LOD。
3. Blender 预览中用体测中心、道路 FBX 和临时草地作参照，无运行时门厅、树木或后期处理。预览使用 Cycles 材质近似水面，真实 URP 画面以游戏为准。集成方反馈第一轮游戏验收围栏有效、无穿树。本次制作未运行 Unity 或构建。建议复查三个时段的水面、沿四边行走及跳跃、门前折返、双坡和远近切换。
4. 仓库根目录下用 Python、NumPy、Pillow 和 Windows 微软雅黑粗体运行 `python -B Art/Rebuild/Aquatics/textures.py` 生成自绘标牌与程序纹理。Blender 5.3 新后台进程执行以下命令。只复核时仅运行第二条脚本。导出复用 Roads/road_assets.py 的序列化函数，专属 GUID 路径为 aquatics，不运行道路主生成器。

```powershell
$blender = 'C:/Program Files/Blender Foundation/Blender 5.3/blender.exe'
& $blender -b --factory-startup -t 8 --python-exit-code 1 -P Art/Rebuild/Aquatics/build.py
& $blender -b --factory-startup -t 8 --python-exit-code 1 -P Art/Rebuild/Aquatics/verify.py
& $blender -b --factory-startup -t 8 --python-exit-code 1 -P Art/Rebuild/Aquatics/preview.py
```
