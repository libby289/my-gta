# 翡翠湖校区 · 场地与建筑复现说明

[场景总平面](../../../Previews/Survey/CampusPlan.png) · [四景速览](../../../Previews/Survey/CampusViews.jpg) · [Unity 实机画面](../../../Previews/Survey/Unity) · [运行测试记录](../../../Previews/Survey/PlayMode.txt) · [场地统计](survey.json)

本版以 WGS84 的 117.19785°E、31.77148°N 为局部原点。`Site/fit_site.py` 的 `xyz` 在原点纬度按等距圆柱投影换算为米。Blender 的 X、Y、Z 分别指向东、北、上，Unity 的 X、Z、Y 分别指向东、北、上。每米对应一个 Unity 单位。游戏使用当地平面坐标，不含实测高程。


## 0.11.0 增补

- 西侧翡翠湖使用独立的 OSM 轮廓和景观资源，游戏坐标范围与校园本体分开维护。湖面、岛屿、岸线和公园植被由 `Art/Rebuild/JadeLake/` 生成。
- 图书馆南广场、东西步行轴、南湖步行区和花坛边界来自 OSM 多边形。铺装颜色、石材拼花和景观布置属于照片辅助的外观推定。
- 工培中心使用 `Art/Rebuild/Workshop/` 的多翼轮廓和独立碰撞。院落可以从入口穿行，东侧空地保留为开放区域。
- 当前 Windows 包是 `0.11.0`。启动检查确认了 Direct3D 11、48 栋建筑、26 个室外 NPC 和高画质初始化。详细连续驾驶、全部楼层人工巡游和长期帧率仍应在真实游玩中继续观察。

## 依据及精度

| 区域 | 可直接核对的资料 | 游戏中的处理 |
| --- | --- | --- |
| 校界、水岸与道路 | [校区边界](https://www.openstreetmap.org/relation/20701543)、[励人湖](https://www.openstreetmap.org/relation/1319910)、[原始要素](../Site/osm_feicui_reference.geojson) | 227 个校内输入要素。西侧翡翠湖使用独立 relation/1300837 轮廓，校内励人湖仍使用 87494667 和 89416274。采用 156 条道路与步道要素，加上门前接驳、地块绕行和补充步道后生成 347 段线路。车道中心线约 9.19 km，含北门外接驳，不代表校方公布的道路总长。 |
| 教学区、服务和生活区 | [校方校园地图](https://www.hfut.edu.cn/info/1145/4260.htm)、[保卫处 2025 迎新行车图](https://bwzx.hfut.edu.cn/info/1003/3431.htm)、[校区实景](https://fchzhb.hfut.edu.cn/2200/list.htm) | 用编号、路口和岸线核对相对位置。教学楼按 1 至 12 号分布，建模包括遮阳板、入口和多层架空连廊。宿舍 1 至 12 号按分组、方向和预留路径估算，使用南北翼和连接楼围合中庭。 |
| 新宿舍 | [校方 13 号公寓信息](https://jjc.hfut.edu.cn/info/1035/1392.htm)、[OSM 西北宿舍轮廓](https://www.openstreetmap.org/way/1545613793) | 将 2025 年图上 12 号楼以北的在建宿舍对应到 13 号楼。此对应为推断。OSM 只标注宿舍用途，游戏将外框化为约 69 m × 69 m、开口向西的院落。入口坡道避让南面勤务车道。 |
| 校门、图书馆和科教楼 | [丹霞路北门改造](https://fchzhb.hfut.edu.cn/2018/1210/c2234a195050/page.htm)、[地标参考与测算](../Signature/README.md)、[历史照片](https://commons.wikimedia.org/wiki/Category:Hefei_University_of_Technology) | 依据照片做校名墙、岗亭、雕塑、塔楼、弧形石墙及双塔连廊。塔高、材质、次要立面、室内布局和部分入口为设计推定。 |
| 广场和湖岸 | [校新闻网《校园十景》](https://news.hfut.edu.cn/info/1011/74306.htm)、[校区照片](https://fchzhb.hfut.edu.cn/2200/list.htm) | 参考东风广场圆形铺装、红色看台、张拉膜和“工业报国”绿篱。白鹭桥和三处木质跨水设施单独处理碰撞，其中一处为观景栈台。 |
| 学院与体育场 | [学院轮廓和层高](../Colleges/survey.json)、[运动场说明](../Athletics/README.md) | 8 组学院和配套建筑保留 16 个 OSM 地面轮廓，室内未开放。双跑道、足球场、排球场、西操场及篮球场根据地块拟合。 |
| 校外天际线 | [周边 OSM 提取范围](https://api.openstreetmap.org/api/0.6/map?bbox=117.185,31.76,117.2115,31.782)、[楼体数据及 way 编号](district.json) | 630 个楼体按最小外接旋转矩形简化，楼层、外墙和屋顶由脚本推定，仅作远景。 |

以上尺寸和面积只说明模型，不能当作测绘数据。照片用于形态、色彩和位置参考，项目未将采集的网页照片直接作为游戏纹理。地图数据 © [OpenStreetMap contributors](https://www.openstreetmap.org/copyright)，依据 [ODbL 1.0](https://opendatacommons.org/licenses/odbl/1-0/) 提供。OSM 提取数据与衍生地图数据按同一许可提供。原始要素、版本及其他查询信息见 [Site/REFERENCES.md](../Site/REFERENCES.md)。

## 更新源文件

已导出的资源可直接用 Unity 打开。下列命令只在修改规划或生成器后使用，会覆盖同名模型或导出文件。手工调整过的模型需先另存。请从仓库根目录运行，使用带 Shapely 2.1+、Pillow 的 Python 3.10+ 和 Blender 5.3。Blender 需要独立的内置 Python 环境。建模脚本使用 Windows 字体。

1. 可进入建筑的入口、朝向和尺寸位于 `FeicuiCampus/Assets/FeicuiCampus/Scripts/World/CampusLayout.cs`。学院轮廓及运行时逻辑由 `Colleges/build_colleges.py` 与 `Colleges/CampusColleges.cs.in` 生成。学院有变化时先运行它，再生成总平面。学院导入设置必须保留 Read/Write，Windows 运行时需要读网格创建碰撞。
2. `plan.py` 生成 `CampusOsmShoreline.cs`、总平面图、统计和临时的 `FeicuiCampus/Logs/Survey/surface.json`。`build_ground.py` 消费这份三角面数据，写入 [CampusSurvey.blend](CampusSurvey.blend) 和 Unity 地表、水面、铺地 FBX。
3. `build_blocks.py` 生成 [CampusBlocks.blend](CampusBlocks.blend) 与 37 个建筑外观。另两栋由 [Signature](../Signature) 独立生成。`build_district.py` 使用已保存的 `district.json` 构建 [District.blend](District.blend)，仅更新周边数据时才需要 `python Art/Rebuild/Survey/district.py <周边OSM文件路径>`。

```powershell
$blender = 'C:/Program Files/Blender Foundation/Blender 5.3/blender.exe'
function Invoke-CampusBlender([string]$Script) {
    & $blender -b --factory-startup --python-exit-code 1 -P (Join-Path 'Art/Rebuild' $Script)
    if ($LASTEXITCODE -ne 0) { throw "Blender failed on $Script" }
}
Invoke-CampusBlender 'Colleges/build_colleges.py'
Invoke-CampusBlender 'Colleges/verify.py'
python Art/Rebuild/Survey/plan.py
if ($LASTEXITCODE -ne 0) { throw 'Plan validation failed' }
Invoke-CampusBlender 'Survey/build_ground.py'
Invoke-CampusBlender 'Survey/build_blocks.py'
Invoke-CampusBlender 'Signature/build_signature.py'
Invoke-CampusBlender 'Signature/verify_signature.py'
Invoke-CampusBlender 'Survey/build_district.py'
Invoke-CampusBlender 'Portal/build_portal.py'
Invoke-CampusBlender 'Portal/verify_portal.py'
Invoke-CampusBlender 'Athletics/build.py'
Invoke-CampusBlender 'Athletics/verify.py'
& $blender -b --factory-startup --python-exit-code 1 -P Art/Rebuild/Site/build_landmarks.py -- $PWD.Path --plaza-only
```

旧版 `Site/fit_site.py` 的命令行入口、`Roads/build_roads.py`、`Architecture/build_exteriors.py` 会写入旧版场地数据或覆盖专门制作的建筑。新版脚本只复用其中的函数。更新东风广场时使用 `--plaza-only`，输出 [Dongfeng.blend](Dongfeng.blend)。

## 2026-12 调研与材质升级

- 调研记录：[管线与真实感缺口审计](research/pipeline_audit.md)、[OSM 最新数据与地图缺口](research/map_gap_report.md)、[实景照片与地标特征](research/reference_photos.md)（参考图在 `research/photos/`，原始 OSM 返回在 `research/raw/`）。
- `build_blocks.py` 现在同时重建 `Architecture/Textures`（含 `*_Normal.png` 法线贴图）与 `Architecture/Materials/FCX_*.mat`：不透明石材/抹灰/木/瓷砖走 `_NORMALMAP`；玻璃材质以 `Window.png` 兼作 `_EmissionMap`，由 `CampusLighting.SetPeriod` 按午后、蓝调、夜间驱动窗灯。修改 `facade_materials.py` 的 `COLORS` 后重跑 `build_blocks.py`，科教楼/图书馆另跑 `build_signature.py -- science library`。
- 南大门改为礼仪门楼：`CampusSitePlan` 的南门净宽 18 m，`CampusGateModels.BuildSouthGate` 运行时生成双石墩、赭红砂岩板横梁、17 根白色悬挑齿梁、蓝绿玻璃翼墙、内外校名题字与旗杆；围栏开口在 `InOpening` 中按 26.7 m 半宽避让。
- 建艺馆（`Colleges/build_colleges.py`）配色按实景修正：主体/竖鳍/侧墩改灰调石材（`StoneMid`），入口雨棚底面与顶部招牌改砖红（`Terracotta`）；改动后重跑 `build_colleges.py` 即可重导出 8 栋学院楼。
- 白鹭桥：主桥纵向缩放 0.63→0.88；按 OSM `way/324985481` 在图书馆东侧新增第二座三拱石桥（`CampusLakeLandmarks.BuildLibraryBridge`，跨 59 m，旋转 29.2°），HUD 地图同步，种植区避让桥体及引道。`CampusGame` 中“白鹭桥”区域判定仍指向原 `BridgeZ`。
- 路面标线：`plan.py` 新增主路两侧边线与宽路导向箭头（`RoadMarking` 634→2274 m²，总面片 20,154→24,636），`build_ground.py` 重导地形与 `CampusRoadNetwork.fbx`；`research/plan.py.before_markings` 为改前备份。
- 步行道行道树：`CampusEnvironment.Landscape` 对宽度 ≥3.2 m 的非车行路径两侧每 ~16 m 补种 6–9 m 乔木；生活区新增“教育超市·工大书店 / 校医院·综合服务 / 南苑超市·学生公寓”三块导视牌。

## 验收

将 `SurveyCheck.cs` 临时复制到 `FeicuiCampus/Assets/FeicuiCampus/Scripts/`，在主场景进入 Play Mode。脚本自动截图并写入 `FeicuiCampus/Logs/Survey/PlayMode.txt`，末行应为 `Done`。测试将角色分别放在楼门外，由角色控制器步行穿过门槛并返回。场外道路按约 2 米间隔检测中心线静态阻挡与岸线净距，北门另测两个人行通道和两条车道。桥面沿中线取样。实际驾驶覆盖从北门驶入、制动和下车。以上检查不涵盖全部车道宽度、连续人工巡游、所有室内楼层或长期性能。

退出 Play Mode 后移出临时脚本及其 `.meta`，重新编译并关闭编辑器。使用 `./Scripts/Build-Windows.ps1 -VerifyLaunch` 构建 Windows 游戏。检查 `FeicuiCampus/Logs/WindowsPlayer-Smoke.log`，尤其关注学院碰撞和材质。只有构建和启动测试成功才替换原游戏包。
