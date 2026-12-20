# 翡翠湖校区 · 沿街校门

[游戏画面与通行检查](../../../Previews/Survey/Gates/UnityChecks.md) · [可编辑源文件](Perimeter.blend) · [北门原工程](../Portal/DanxiaNorthGate.blend)

从西往东是 **北侧门、北2门、北门**。用户提供的丹霞路地图截图确定了三者的次序与各自的进校道路。北2门是关闭的铁门，不是宿舍区人行口，也不是一段普通围栏。北门继续使用 `Portal` 工程；本目录不导出、替换或重着色该门。

## 坐标与通行

以下为 Unity 游戏坐标 X / Z（米），不是经纬度。`CampusSitePlan.cs` 将入口标记、前场及围墙收口分开。`FeicuiWall` 的原点是校名墙中心 (435.5, −4.13)，东门、东2门各自偏离原点 24.25 米；礼仪南门即地图上的东南门，不重复建楼。

| 门 | X / Z | 资产 | 游戏中的设置 |
|---|---:|---|---|
| 北侧门 | −273.92 / 396.50 | Guangyulan | 石球隔车；面对校内，从右侧门卫室旁步行通过 |
| 北2门 | 34.90 / 599.91 | NorthTwo | 四扇铁栅、嵌入小门均关闭，门柱接校界栏杆 |
| 北门 | 171.50 / 580.80 | DanxiaNorthGate | 保持原有行人和车辆通道 |
| 西门 | −570.09 / −2.80 | Huancui | 环翠路扇形混凝土前场；中央岗亭两侧通行，道闸举起 |
| 东1门 | 561.50 / 371.90 | EastTrack | 东操场南侧，关闭 |
| 东2门 | 435.50 / 20.12 | FeicuiWall 北口 | 伸缩门收起，通行 |
| 东门 | 435.50 / −28.38 | FeicuiWall 南口 | 伸缩门展开，关闭 |
| 南门 | 130.04 / −410.32 | Jinxiu | 中央通道开放，外侧接地铁 3 号口步道 |

## 参考依据与取舍

百度图片以“合肥工业大学 翡翠湖校区”与各门名组合检索，按道路、门楼和校内背景排除其他校区。下表记录在百度地图全景中用来区分各入口的取景点；编号用于追溯视角，不是位置坐标。角度为近似水平朝向。不同年份的车闸和临时设施不一定同时存在。

| 地点 | 全景拍摄月份、场景 ID、视角 | 主要可见特征 |
|---|---|---|
| 北2门 | 2023-03 `2402870012230323181624601OI` 148° | 分层石柱、黑色铁门、红底禁行标牌、校内树阵 |
| 北侧门 | 2019-04 `09010500121904271100325576B` 169°；2022-09 `0901050012220909112727292GL` | 向内退让的门房、遮阳伞、伸缩门、白护栏、石球和斜向黄色禁停网格 |
| 西门 | 2019-04 `09010500121904251158271716B` 81° | 环翠路历史全景视角：左红幅、右蓝牌下白色左箭头、低分流栏、窄银色岗亭、右后小岗亭、细铁栅和人行小门 |
| 东门、东2门 | 2016-06 `09010500011606071708321364E` 279°；2022-09 `0901050012220908102703989GL` 299° | 两口之间一整面梯形红墙，六块独立金字石板、灰石翼墙，北端有门房 |
| 东1门 | 2019-04 `09010500121904251140339596B` 283° | 两侧林荫、铁门与路边石球 |
| 南门 | 2022-09 `0901050012220915144144157GL` 313°；2020-06 `09010500122006091516004053O` | 浅色外框、内收斜面校名梁、顶部白色悬肋、四柱内门架、玻璃翼房及前场旗杆 |

- 南门补充参照[白天全貌](../Survey/research/photos/south_gate_day_baike.png)、[门楣近景](../Survey/research/photos/south_gate_day_baike2.jpg)、[校方夜景](../Survey/research/photos/official_south_gate_night.jpg)。门楣、东门立体字复用项目从用户照片提取的[题字轮廓](../Portal/inscription.json)。游戏没有直接把街景截图贴到建筑上。
- 路网、校界和南门轮廓参考 [OpenStreetMap 校区资料及署名](../Site/REFERENCES.md)和 [南门轮廓](https://www.openstreetmap.org/relation/20701545)。以游戏内道路中线和校界定位，不直接混用百度与 OSM 坐标。门楼高度、细部尺寸、石材色泽、绿化、灯具及停放的自行车均有推算，不是实测。
- [学校 2023 年通行说明](https://bwzx.hfut.edu.cn/info/1031/2961.htm)明确区分了北大门和人行北侧门；[2025 年迎新通知](https://bwzx.hfut.edu.cn/info/1003/3431.htm)与 [2026 年研究生迎新通知](https://bwzx.hfut.edu.cn/info/1003/3647.htm)的临时交通安排也不完全相同。游戏没有模拟分时准入制度。西门按历史全景保留车道，东2门作为东侧可用通道；这不代表现实中可驾车入校。北2门的位置及关闭状态以用户提供的截图和说明为准。

## 单独重建西门（不重导其他门）

在仓库根目录执行。仅检查现有成品时只需运行最后一行。不要用全量 `build.py` 做单门更新。

```powershell
$b = 'C:/Program Files/Blender Foundation/Blender 5.3/blender.exe'
& $b -b --factory-startup --disable-autoexec -t 8 --python-exit-code 1 -P Art/Rebuild/Gates/huancui.py
& $b -b --factory-startup --disable-autoexec -t 8 --python-exit-code 1 -P Art/Rebuild/Gates/verify_huancui.py
```

- [huancui.py](huancui.py) 在现有 `Perimeter.blend` 中只替换 `Huancui` 集合，保留展台原点 `(40, 6, 0)`。`west()` 也是全量脚本使用的同一份几何源。输出到 `Resources/Rebuild/Gates/` 的 `Huancui.fbx`、`HuancuiLayout.json`、`HuancuiConcrete.mat` 及对应导入设置。不要编辑旧的 `Site/WestGate.fbx`。
- 按上述全景方向构图，尺寸、横幅及小牌文字是估计或示意。以西门朝向 90.65° 将 `CampusRoadNetwork.fbx` 转成门区坐标，沿斜路沿收边。混凝土顶面高 81 mm，切缝为几何凹槽而非叠片。西门专属材质复用低反差的 `Civil/Stone_Albedo.png` 和 `Roads/RoadGranite_Normal.png`，每 3.56–4.52 m 重复一次，法线强度 0.14，不修改公共材质。绿篱中心移至 X = ±8.81 m，避开 ±10.1 m 的围栏回折线。
- [verify_huancui.py](verify_huancui.py) 从 FBX 回读网格，核对源边界、材质引用、两侧标牌正面、箭头方向、路网顶面间距及通道。共 45,568 个三角面，17 个材质槽，29 个固定碰撞配置、12 个树点和 2 个灯点。右白护栏外端的两枚灰石球直径 0.58 m，从 `ProbeAirLookWest` 机位均可见红色反光带，最近的球面距右直行带 3.74 m。铺装射线取样 70,844 处，重叠区域与路网顶面最小间距 14 mm。局部 X 为 `[-4.25, -1.45]`、`[1.45, 4.25]` 的两条直行带内没有固定路障，减速带只表现外观。
- 以上是 Blender 静态检查。`HuancuiLayout.json` 还包含与扇形前场同源的 7 列、13 行接地网格，表面不逐缝碰撞。70,844 个采样点与光滑碰撞面高差均小于 9 mm。当前 Unity [西门黄昏](../../../Previews/Cinema/Unity_AfterRain.png) 和[通行检查](../../../Previews/Cinema/PlayMode.txt)分别展示效果及记录胶囊、车体扫掠和向内步行结果，未做全速驾驶耐久测试。已有 [West.jpg](../../../Previews/Survey/Gates/West.jpg) 和 [WestInside.jpg](../../../Previews/Survey/Gates/WestInside.jpg) 是重建前的对照图。复拍外侧的 Unity 局部机位为 `(5.7, 1.68, -28.3)`，目标 `(1.58, 1.54, -1)`，垂直视场 42°。

## 六组校门全量重建与回读

在仓库根目录运行。生成器需要本机的 `simhei.ttf`、`arialbd.ttf` 和 `Portal/inscription.json`。`build.py` 仅重写这六组资产、对应的 `.meta`、布局及 `Perimeter.blend`。若手工改过源文件，请先另存。

```powershell
$b = 'C:/Program Files/Blender Foundation/Blender 5.3/blender.exe'
& $b -b --factory-startup -t 8 --python-exit-code 1 -P Art/Rebuild/Gates/build.py
& $b -b --factory-startup -t 8 --python-exit-code 1 -P Art/Rebuild/Gates/verify.py
```

- `Perimeter.blend` 内六个集合按展台间距排列，并非校园坐标。每组局部 +X 向街上看校门时的右手边、+Y 向校内、+Z 向上；导出后 Unity 对应 X、Z、Y。`gate_mesh.py` 为每处输出单个 FBX 与 `*Layout.json`。`verify.py` 独立回读并比较源组和 FBX 的边界、材质 GUID、碰撞尺寸、北2门门缝和黄色网格下的路面。
- `CampusGateModels.cs` 负责实例化、灯带和题字照明、点位碰撞、校界裁切及回折。除西门前场采用单独的连续碰撞表面外，地面使用原有地形碰撞，不在铺装接缝上叠加实体台阶。树点若与道路或楼体冲突会跳过。旧北门的车道、雕塑、绿化和灯光单独保留。
- `CampusDressing.cs` 在人行道外侧放置自行车架。`CampusAvenues.cs` 和 `CampusEnvironment.cs` 使自动绿化与路灯避开门洞。`CampusHud.cs`、`CampusHudMap.cs`、`CampusHud.Atlas.cs` 和 `CampusGame.cs` 读取同一组入口信息，放大地图和地点名称会注明关闭状态。
