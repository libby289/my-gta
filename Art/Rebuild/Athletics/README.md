# 翡翠湖校区体育区

`FeicuiCampus.CampusAthletics.Build(parent)` 在校园根节点下调用一次。Unity 本地 X 东、Z 北、Y 高，单位米，地表基准 Y=0，父级应保持单位缩放。由主程序移除旧场地及外部旧篮球架。场馆、HUD、动态灯光和地面碰撞由外部处理。五套 FBX 通过 `.meta` 绑定 URP Lit 材质，配套 `*Solids.json` 随同模型加载为静态 BoxCollider，网和座椅用简化轮廓。

|资产|中心 (东, 北)|占地 m|组成|
|---|---|---|---|
|Track400|284,488 和 513,488|各 102×165|东侧复用旋转 180°。两处低看台保留 11 m 宽的中央开口，靠北门一处对齐上层看台下的通道。各 105×68 足球场、八道、看台、跳远区、健身器材、灯塔、计分板|
|DanxiaStand|220.3,484.2|主体约 24.2×43.4，含顶棚 40×54|靠北门的田径场西看台。按 OSM way/931362734 的多边形形心落位，独立于 Track400 的低看台。地面层沿 way/931362733（游戏 Z=487）预留通道，验证净空 8.6×4.8 米。双向悬挑顶、上层席位、转播间和 6 根桅杆为照片推算，不在另一座田径场重复放置。|
|VolleyballPark|404,430|100×90|15 片排球场及休息带|
|WestPitch|-476,90|74×112|96×64 足球场、替补席、围网|
|NorthBasketball|-483,171|84×33|4 片篮球场、8 套篮架|

场馆预留 X 348–458、Z 510–558。两座田径场和排球场到占地边界依次留 13、4、35 米。为适应固定地块，使用超椭圆弯道，按第一道内缘外 0.30 米测量 400 米，每道 1.22 米。仅为游戏拟合，不具备赛事认证。席位、场片数和硬件配色为照片基础上的设计推定。

## 来源及复现

地图数据 © [OpenStreetMap contributors](https://www.openstreetmap.org/copyright)，[ODbL 1.0](https://opendatacommons.org/licenses/odbl/1-0/)。本地 Survey 的 osm_feicui_reference.geojson 对应 way 1501690345、1501690349、324909361、324908687、324908688，预留 324909350。采用指定中心与占地。参考[合工大校园地图](https://www.hfut.edu.cn/info/1145/4260.htm)的 map3.jpg、[校园照片目录](https://commons.wikimedia.org/wiki/Category:Hefei_University_of_Technology)的 photos-sheet.jpg、photos.txt 和照片 13、14、24、29、31，以及 [IFAB 球场与球门](https://www.theifab.com/laws/latest/the-field-of-play/)。贴图由脚本生成。

在仓库根目录执行。只更新北门看台时可给 build.py 在 `--` 后追加 `--stand-only`，共用既有运动区材质，不重写其余场地 FBX。若连同低看台通道一起修改，使用 `--stand-only --with-track`，同时更新两处共用的 Track400。生成器会重建源模型，手工修改先另存。它读取同仓库 Roads 的材质和 FBX 工具，用 Windows 黑体制作看台字形。交付的 blend 已内嵌贴图，字形已转网格。验证脚本只回读文件，报告写入 `Previews/Survey/Athletics/validation.json`。

```powershell
$blender = 'C:\Program Files\Blender Foundation\Blender 5.3\blender.exe'
& $blender -b --factory-startup -t 8 --python-exit-code 1 -P Art/Rebuild/Athletics/build.py -- --render
& $blender -b --factory-startup --python-exit-code 1 -P Art/Rebuild/Athletics/verify.py
```
