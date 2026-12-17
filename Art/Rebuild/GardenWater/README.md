# 图书馆西北广场与励人湖南段

![水景坐标、通道及取景点](SitePlan.png)

## 接入和地图

在校园外景根节点上调用一次 `CampusGardenWater.Build(Transform root, CampusMaterials m)`。同一根节点重复调用会跳过。两个只读字段都使用校园局部坐标，单位为米。与现有 `CampusLayout` 一致，X 向东，Y 向上，Z 向北。若外景根有额外变换，用 `root.TransformPoint(...)` 取世界坐标。

| 同程序集可用的字段 | X | Y | Z | 地图标记建议 |
| --- | ---: | ---: | ---: | --- |
| `CampusGardenWater.LibraryPondCenter` | −218.2901 | 0.115 | −95.6860 | 图书馆西北园池 |
| `CampusGardenWater.FountainCenter` | 37.59576 | −0.58 | −323.05484 | 励人湖南段喷泉 |

园池的水面轮廓按下列 XZ 顺序闭合。外侧另有约 0.47 m 宽的池沿。

```text
(-219.4419, -105.4294)   (-225.4731, -98.8577)
(-225.5959,  -95.0549)   (-225.0949, -90.8739)
(-221.6445,  -88.2053)   (-218.1184, -88.2053)
(-214.1386,  -88.6500)   (-208.8447, -96.1557)
```

## 证据与取舍

- [OSM 原档](../Survey/research/raw/) 中的 `landuse_poi.json` 快照时间为 2026-12-16 02:27:05 UTC，`osm_highways.json`、`osm_leisure_sport.json` 和 `relations.json` 为 02:28:03 UTC。投影沿用 [survey_geo.py](../Survey/research/survey_geo.py) 和 [fit_site.py](../Site/fit_site.py) 的基准，X = (经度 − 117.19785) × 111195 × cos(31.77148°)，Z = (纬度 − 31.77148) × 111195。
- [way/325190005](https://www.openstreetmap.org/way/325190005) 的名称是“喷泉”，分类为 `natural=water`、`water=pond`。原档给出八个转角，面积约 188.43 m²，按面积求得形心 XZ 为 (−215.1680, −90.4656)。校方总平面图和迎新路线图支持图书馆凹口及其西北侧水景的大致方位。已有资料未确认此处的喷头或运行状态，采用浅水园池，保留开阔水面。
- [way/325190004](https://www.openstreetmap.org/way/325190004) 标为步行广场。只补 [Survey/plan.py](../Survey/plan.py) 的矩形楼体遮罩裁去的部分，沿现有 RoadSetts 的 X = −227、Z = −74.98 边线内缩 1 mm，切除西北门引路和灯座。南侧同名的 [relation/20321034](https://www.openstreetmap.org/relation/20321034) 在此范围之外。
- [node/3318501503](https://www.openstreetmap.org/node/3318501503) 明确标记 `amenity=fountain`，经纬度 (117.1982477, 31.7685747)。其位置在 [relation/1319910](https://www.openstreetmap.org/relation/1319910) 的外环 [way/87494667](https://www.openstreetmap.org/way/87494667) 内。OSM 关系名为“丽人湖”，本项目沿用校方近年的“励人湖”。点位直接投影，无平移。水面高度跟随 `CampusLayout.WaterHeight`。
- 对照 [校方总平面图](../Survey/research/photos/official_master_plan_feicui.jpg)、[图书馆航拍](../Survey/research/photos/official_library_aerial_2018.jpg)、[临湖铺装](../Survey/research/photos/official_plaza_lake_paving_autumn.jpg)、[广场地面](../Survey/research/photos/official_library_plaza_dorm_paving.jpg)、[图书馆前广场](../Survey/research/photos/library_front_plaza_day.jpg) 与 [迎新交通图](../../../FeicuiCampus/Logs/Survey/route2025-67-small.jpg)。照片支持石材和橙红分带的总体色彩。西北铺装的具体分格、池沿尺寸、睡莲和挺水植物、喷流数量、高度及运行节奏均为美术估算，照片未提供现场尺寸或喷水时刻表。
- 地图数据 © [OpenStreetMap contributors](https://www.openstreetmap.org/copyright)，[ODbL 1.0](https://opendatacommons.org/licenses/odbl/1-0/)。图上虚线表示原始池岸。平移只在项目内生效。

## 坐标和通行

图书馆位于 (−164, 0, −139)，yaw −90°。西北门使用 `CampusLibrarySide.Origin/Rotation`，门轴原点为 (−162.25, 0, −126.45)，向内 yaw 130.344°。生成脚本中 u 向进门者右侧，s 向门外，输出 Unity 门局部坐标为 (u, 高度, −s)。

实装步道与原池面相交 30.197 m²。保留形状和朝向，将池面沿 u 平移 6 m、沿 s 平移 −1 m，相当于校园 XZ 增加 (−3.1220, −5.2204) m。实装形心在门局部 (12.8312, 0.115, −62.6280)。请用实装形心和顶点更新游戏地图。

| 离线测量对象 | 最近距离 |
| --- | ---: |
| 池沿外边至原步道边 / 灯座外边 | 1.953 / 1.691 m |
| 新铺装至楼梯 / 楼翼墙体基准线 | 8.584 / 5.642 m |
| 新铺装至沥青车道 / 道旁人行铺装 | 43.502 / 41.552 m |
| 喷泉点至湖岸 / 环湖步道边石 | 7.489 / 13.162 m |
| 喷泉点至最近水生植物预留圈 / 天鹅活动预留区 | 46.350 / 40.546 m |

- 原步道宽 4.64 m，靠台阶处张开到 8.60 m，12 盏灯保留。铺装高 0.045 m，比原步道低 0.01 m。池沿顶高 0.19 m，外侧跨步 0.145 m，内侧从原地形跨步 0.19 m。外景新增一个静态网格碰撞体，水面和植物无碰撞，浅池底仍为原地形。未新增游泳或传送触发器。
- 新铺装在现有 `CampusLayout.InBuildingPlot` 的植树排除区内。喷泉在湖内，`Plantable` 和路灯生成条件均排除此处。未新增树木、灯、长椅或车辆障碍。动态 NPC、后续并行增设的布景和实际控制器跨步仍需实机确认。
- 喷泉中央四股高约 3.29–3.92 m，外围八股高约 1.27–1.63 m。弹道、飞沫、落点泡沫和水环在同一张网格上由 GPU 计算，水花水平半径上界 3.56 m，离岸仍约 3.93 m。游泳区无新实体或碰撞。
- 园池使用天空环境和西北三面立面简化投影模拟倒影。不会反射实时人物。两处水景共 5 个可见网格，其中喷泉 1 个，均无逐帧 C# 更新，也未增加反射相机。实际绘制次数受 URP 阴影等渲染过程影响。

## 取景与实机验收

| 图中点位 | 相机 XYZ | 看向 XYZ | yaw |
| --- | --- | --- | ---: |
| A 广场看门与水池 | (−220.818, 2.90, −81.559) | (−191.589, 5.0, −114.651) | 138.5° |
| B 池沿看睡莲和倒影 | (−211.129, 1.72, −89.460) | (−215.834, 0.62, −92.220) | 239.6° |
| C 环湖步道看喷流 | (47.239, 1.70, −334.536) | (37.596, 0.8, −323.055) | 320.0° |

从 A 沿原引路进门再下楼，贴灯座及池沿绕行，尝试从浅池两侧跨出。检查铺装接缝、人物脚底和原门任务触发。由 C 检查日间、傍晚及夜间的飞沫、落水涟漪和深度遮挡，游过中心并退到 100–180 m 观察淡出。确认没有粉色着色器、异常日志或重复实例。

## 离线复核

在仓库根目录使用项目现有 `FeicuiCampus/Logs/Survey/packages` 或安装了 Shapely 2.1+ 和 NumPy 的 Python。当前生成环境为 Shapely 2.2.0、NumPy 2.5.5。不同 GEOS 版本可能改变三角形顺序。

```powershell
python -B Art/Rebuild/GardenWater/verify.py
```

检查会在内存中重算网格，读取 `Logs/Survey/surface.json`、`Logs/Littoral/plants.json`、现有湖岸与楼体源码，校验碰撞、UV、坐标、相交及新资源 GUID。需要重生成时运行 `python -B Art/Rebuild/GardenWater/make_court.py`，它只写独立的 `LibraryCourt.bytes`。二进制以 GWC1 开头，依次是石材、红色嵌带、深色边石、池水与植物、碰撞面。每块为两个小端 uint32 计数、每顶点 5 个 float32 与 RGBA8、最后是 uint16 索引。无需重新导出图书馆或湖泊 FBX。
