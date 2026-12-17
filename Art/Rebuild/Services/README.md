# 翡翠湖校区综合楼生活服务窗

[四窗近景](Windows.jpg) · [北楼入口全景](North.jpg) · [资料点和游戏窗位](Location.png) · [可编辑模型](ServiceWindows.blend)

四项均为嵌入既有底层窗洞的静态展示。校医院展示健康宣传页，邮政窗陈列信格和校园明信片，超市陈列文具、饮品和水果，书店陈列教材与书讯。没有新增可进入的店门、交互、营业时间、电话、商标或红十字。实景柜体的形制、颜色和布置没有可靠近照，画面为原创推定。

## 接入

在 `FeicuiCampus` 命名空间中，待 `CampusEnvironment.Build` 原有的 `CampusArchitecture.Facade` 循环结束后、返回室外根物体前调用一次。

```csharp
CampusServices.Build(root, materials);
```

入口为 `internal static void CampusServices.Build(Transform root, CampusMaterials m)`。同一根下已存在 `Service windows` 时跳过，不把任何物件挂到门、碰撞体或共享建筑模型上。按 `CampusLayout.Building` 的世界变换定位，保留 FBX 导入根变换。原楼尺寸变化或对应 FCX 资源缺失时跳过该楼。独立 URP 材质与贴图通过 FBX 的外部引用共享，参数 `m` 保留接口兼容性，不修改校园材质。仅有玻璃与陈列两个网格，四扇窗合计 21,676 三角形。未增加实时灯光或脚本更新，LOD 屏占比低于 0.035 时露出原玻璃。根物体销毁时随之移除。

## 地图与取景

下表按 **东 X、北 Z** 记米。窗位取外墙面中点，实际玻璃罩沿内法线退 0.039 米，招牌中心高约 2.88 米。资料点是面心或 OSM 节点，适合索引原始地物。标示游戏中看得见的展示时可用窗位。若需步行导航，请将目标落在外侧可通行处，避免把墙面或面心用作寻路终点。

| 服务 / FBX | 原始 OSM 对象 | 资料点 X, Z | 宿主与朝外方向 | 游戏窗位 X, Z | 平面偏移 | 近景机位 X, Z |
| --- | --- | --- | --- | --- | --- | --- |
| 校医院 / Clinic | way/325194787 | 70.833, 396.421 | training 南立面朝南 | 68.429, 394.000 | 3.41 m | 69.11, 389.49 |
| 邮政服务 / Post | node/3358997891 | 64.339, 451.174 | north 北立面朝北 | 64.188, 463.000 | 11.83 m | 64.98, 467.95 |
| 教育超市 / Market | way/325194785 | 74.525, 450.711 | north 北立面朝北 | 83.813, 463.000 | 15.40 m | 83.13, 467.95 |
| 书店 / Books | way/325194786 | 104.108, 455.147 | north 东立面朝东 | 98.000, 455.800 | 6.14 m | 102.18, 455.01 |

- 近景机位统一取 Y = 1.64，朝表中窗位的 Y = 2.01 看，水平视野约 62°。从 Unity 世界坐标 `(74, 1.71, 484)` 朝 `(74, 2.80, 463)` 能同时看到教工餐厅门廊和左右两窗。东窗可从游客中心西侧朝西取景。
- 区域对应关系优先保留原本南北分区。医院投到南楼西段雨棚下，邮政沿节点的 X 方向投向北侧广场，超市服务范围覆盖正门所在位置，所以选东边第一处完整且不占门廊的窗。书店原始范围约 X = 98.70–109.52、Z = 448.82–461.47，游戏北楼东墙 X = 98，游客中心西墙 X = 110。避免堵住两楼间约 12 米的空间，书店只做临近面心的书讯窗。
- 游戏已有导视位于 (78, 440) 和 (147, 398)。未新增独立立柱或改变原有标志。图中连线只表达地物与展示位置的差异。

## 证据和可信范围

1. 采用本轮实际下载的 [原始建筑](../Survey/research/raw/buildings.json)、[原始 POI](../Survey/research/raw/landuse_poi.json) 的 `osm_base` 为 2026-12-16 02:27:05 UTC。[原始道路](../Survey/research/raw/osm_highways.json) 为 02:28:03 UTC，核对了 way/324769669、329074606、931362746 与 324909345。综合楼外廓 way/325190009 和游戏的分体楼不等形。使用 [survey_geo.py](../Survey/research/survey_geo.py) 同一局部坐标系，WGS84 经度 λ、纬度 φ 用度表示，X = (λ − 117.19785) × 111195 × cos(31.77148°)，Z = (φ − 31.77148) × 111195。闭合面以带符号面积求面心。OSM 数据 © [OpenStreetMap contributors](https://www.openstreetmap.org/copyright)，ODbL 1.0。
2. 医院具有 `amenity=hospital` 和 `healthcare=hospital`，超市为 `shop=supermarket`。邮政取 `amenity=post_office`，与邻近银行节点区分。书店中文名指向书店，原始 `shop=bookmaker` 与该含义有冲突。[本地调查 §10](../Survey/research/reference_photos.md#10-食堂校医院综合服务楼教育超市浴室) 另有书店、教材服务与医院方位的指南摘要，书店只标通用类别。近年下载不代表逐店实地复核，[对象历史](../Survey/research/raw/old_ids_meta.json) 中超市和书店的该版编辑时间为 2015-01-29，无法确认当前经营者、营业情况或唯一入口。
3. [校方总平面图](../Survey/research/photos/official_master_plan_feicui.jpg) 图例 3-8、3-9 支持综合服务北、南楼分区。[手绘图一](../Survey/research/photos/handmap_01_cute.jpg)、[手绘图二](../Survey/research/photos/handmap_02_cute.jpg) 和 [导览示意图](../Survey/research/photos/handmap_03_econ.jpg) 可交叉核对食堂、综合楼、校医院和一号宿舍的相对位置。导览图有旋转，不能直接量取窗位。冬景远照中的建筑未能确认为综合楼。
4. 东风广场帆篷、白鹭桥三拱与双鹅、图书馆钟塔分别参考 [广场航拍](../Survey/research/photos/official_plaza_aerial_old.jpg)、[桥景](../Survey/research/photos/bailu_bridge_3arch_official.jpg)、[湖边图书馆](../Survey/research/photos/library_from_lake_sunset.png) 与 [校方湖景](../Survey/research/photos/official_library_sunset_guaneting.jpg)，用手绘几何和文字重新绘制为校园海报与明信片。游戏贴图没有使用参考照片像素。课本封面、商品种类、信格数量以及蓝绿配色是视觉设计，不能用作实际库存或现场风貌的证据。

## 净空与检查

- 回读原始 `FCX_training.fbx`、`FCX_north.fbx`、`FCX_welcome.fbx` 和四个导出件。原窗玻璃内退 290 mm，开口高 0.83–3.23 m。实测新件高 0.8745–3.149 m，向内约 3–209 mm。左右各留 33 mm，窗台留约 44.5 mm，顶端留 81 mm。导出件与所在原楼的网格三角面相交数为零。
- `CampusArchitecture.BuildAuthoredEntrance` 将窗后的原墙处理成实体碰撞。新件全部位于原外墙碰撞边界内侧的视觉凹槽，保持已有阻挡范围，不增加碰撞或把物体伸出墙外。门前铺装宽 13.4 m、深 7.3 m，坡道半宽 1.60 m，门洞物理净半宽 1.20 m，`CampusGame.CrossedDoor` 过门中心判定半宽 0.83 m。北楼左右窗到铺装边线横向各留 0.79 m，南楼健康窗留 15.76 m。门柱、停靠玻璃门扇、坡道、门厅和过门触发均未改动。
- 对 `CampusOsmShoreline.Routes` 当前 347 条路线、940 段线段按半路宽及整窗外接圆计算，离最近步行线路边缘的保守剩余距离为 1.75 m。该计算不涵盖动态人物、临时停靠车辆或外部新加的装饰。
- 已以 Roslyn 对新增脚本做独立语义检查，并核对新增资源 GUID、材质贴图映射、FBX 无碰撞导入设置。未运行 Unity 或构建。预览是 Blender 的单独合成检查，只包含原楼 FBX、橱窗和参考地面，门洞内由 Unity 生成的玻璃门、坡道、场景植被和现场灯光未在图中模拟。
- 接入后建议走过北楼 (74, 463) 与南楼 (93, 394) 中央入口并返回，沿东侧通道走一遍，再切换白天、傍晚和夜间，核对文字方向、玻璃反射、侧视遮挡与远景切换。

## 本地复核方式

在项目根目录使用 Python 3 和 Pillow 运行 `python -B Art/Rebuild/Services/paint_atlas.py`，读取系统微软雅黑与 Bahnschrift 字体。用 **单独** 的 Blender 5.3 后台进程运行以下脚本，前者生成可编辑文件、四份 FBX 和独立资源元数据，后者回读实物，并把检查记录和可选取景图写入 `FeicuiCampus/Logs/FrogPass/ServiceStudy_0836/`。检查使用已有的建筑材质定义和纹理，不向原资产写入。

```powershell
& 'C:/Program Files/Blender Foundation/Blender 5.3/blender.exe' -b --factory-startup --disable-autoexec --python-exit-code 1 --python Art/Rebuild/Services/model_windows.py
& 'C:/Program Files/Blender Foundation/Blender 5.3/blender.exe' -b --factory-startup --disable-autoexec --python-exit-code 1 --python Art/Rebuild/Services/verify_windows.py -- --render
python -B Art/Rebuild/Services/check_sites.py
python -B Art/Rebuild/Services/location_plan.py
```
