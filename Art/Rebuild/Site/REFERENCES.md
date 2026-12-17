# 翡翠湖校区参考资料

| 来源 | 建模用途 |
| --- | --- |
| [合肥工业大学校园地图](https://www.hfut.edu.cn/info/1145/4260.htm) | 校区总体布局、教学与生活区分布、建筑名称和主要通行方向 |
| [合肥工业大学新闻网《校园十景》](https://news.hfut.edu.cn/info/1011/74306.htm) | 东风广场的分层看台、帆棚和湖岸关系，白鹭桥的白色拱架与栏杆，励人湖沿岸景观 |
| [Wikimedia Commons 合肥工业大学照片](https://commons.wikimedia.org/wiki/Category:Hefei_University_of_Technology) | 历史校园外观参考，包括校门、湖畔建筑和风雨操场。使用照片中的形体、比例和配色信息，模型的贴图在项目中制作。 |
| [OpenStreetMap 校区边界](https://www.openstreetmap.org/relation/20701543)、[励人湖](https://www.openstreetmap.org/relation/1319910) | 边界、湖岸、湖心岛、建筑轮廓、步道、桥和运动场位置 |

## OSM 数据与早期场地复现

**0.10.0 的地表和路网请使用 [Survey 生成流程](../Survey/README.md)。** 下方旧脚本会覆盖新版 `CampusOsmShoreline.cs`。

`osm_feicui_reference.geojson` 保留经纬度和 OSM 要素 ID、版本号。`FeicuiTerrain.blend` 中的地理参考集合以 `117.19785°E, 31.77148°N` 为局部原点。原始查询范围按西、南、东、北排列为 `117.1915,31.7610,117.2115,31.7795`。湖外环为 way `87494667`，岛为 way `89416274`。图书馆、科教楼和东风广场分别可查 way `324750777`、`324750786` 和 `324750784`。

地图数据 © OpenStreetMap contributors，依据 [ODbL 1.0](https://opendatacommons.org/licenses/odbl/1-0/) 提供。游戏小地图保留署名。[OpenStreetMap 著作权和许可](https://www.openstreetmap.org/copyright)

保存 [OSM XML 查询结果](https://api.openstreetmap.org/api/0.6/map?bbox=117.1915,31.7610,117.2115,31.7795) 后，在仓库根目录运行参考提取脚本。重新请求会取得当时的 OSM 数据，当前版本以仓库中的 GeoJSON 和游戏坐标文件为准。

```powershell
python Art/Rebuild/Site/fit_site.py <OSM_XML_PATH>
```

## 早期版本的取舍

`game_site.json` 和 `CampusOsmShoreline.cs` 将湖岸拟合到本作的桥、步道、地标和任务点。建筑沿用可进入的游戏坐标与尺寸。地标采用照片可见的特征，照片覆盖较少的立面、屋顶、室内平面和装饰按校园风格补绘。游戏内可用的布局具有游玩所需的比例调整。
