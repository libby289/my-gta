"""Generate map_gap_report.md from map_analysis.json (run after analyze_map.py)."""
import json
from pathlib import Path

HERE = Path(__file__).resolve().parent
A = json.loads((HERE / "map_analysis.json").read_text(encoding="utf-8"))
C = A["counts"]
L = []
w = L.append


def ll(x):
    return f"{x:.6f}"


w("# 合肥工业大学翡翠湖校区 · OSM 地图数据调研与缺口报告")
w("")
w("调研日期：2026-12-16 ｜ 执行：map-researcher ｜ 数据：© OpenStreetMap contributors，ODbL 1.0  ")
w(f"OSM 数据快照：`{A['meta']['osm_base']}` ｜ 查询范围（S,W,N,E）：`{','.join(str(v) for v in A['meta']['bbox_south_west_north_east'])}`  ")
w(f"局部原点：117.19785°E, 31.77148°N（与 `Art/Rebuild/Site/fit_site.py` 的 `xyz()` 一致：x≈向东米，z≈向北米）")
w("")
w("## 0. 结论速览")
w("")
w("- **数据已拿到**：从 Overpass（overpass-api.de + maps.mail.ru，同一快照 `2026-12-16T02:27:05Z`）取得 3 组查询共 **1878 个去重要素**（way 1712 / relation 38 / node 128），合并为 `overpass_campus.json`（约 0.95 MB，关系成员几何已并入）。")
w(f"- 范围内建筑 **{C['buildings_total']}** 栋（含 15 个 multipolygon 关系），其中 **校区边界（relation/20701543，79 个外环顶点，面积 99.68 万 m²）内 {C['buildings_inside_campus']} 栋**，边界外 {C['buildings_outside_campus_bbox']} 栋；命名建筑 64 栋（校区内 51 栋）。")
w("- **没有任何建筑带 `building:levels` 或 `height`**（全为 0）：OSM 只能提供平面轮廓，层数/高度仍需靠项目现有的照片、官网与手写推定。")
w(f"- 旧提取 `osm_feicui_reference.geojson` 的 227 个要素**版本全部未变**（0 个被编辑），地形/边界/湖岸数据仍有效；旧数据的缺口来自**提取规则的筛选**（只取 way、不取 relation；只取建筑/道路/桥/运动场/门），而不是 OSM 过期。")
w(f"- 新校区内数据：道路/步道 {C['highways_inside']} 条（含 3 个 `area=yes` 的步行广场 multipolygon，旧数据漏掉）、12 栋**具名学生宿舍**（relation）、3/4 号实验楼（relation）、合工大新区南门、风雨操场/田径场（relation）、游泳池、喷泉、校医院、一至五食堂等 30 个校内 POI、地铁 3 号线“工大翡翠湖校区”站。")
w("- 与 `CampusLayout.cs` 39 栋逐栋对照：31 栋能直接映射到 OSM 建筑（教学楼/科教楼/图书馆/食堂等偏差 0.2–10.8 m）；8 栋为项目自创或合并体量（游客服务中心、校园展厅、学生活动中心、综合服务北楼/南楼、湖畔书屋、设计工作室、风雨操场馆）无独立 OSM 对应；学生宿舍 1–13 号形状失真最大（OSM 为约 62×60 m 院落式方块，游戏为 55–62×15 m 条楼+自造中庭，中心偏差最大 31.7 m）。")
w("- `Art/Rebuild/Colleges` 已覆盖建艺馆、1/2/5 号实验楼、食品与生物工程学院、学院楼 A/B、体测中心；`Art/Rebuild/Athletics` 已覆盖两座田径场/排球场/西操场/北篮球场；**尚未覆盖**的主要是 3/4 号实验楼、游泳池、南门、校医院、澡堂标注错误等（见第 6 节）。")
w("")
w("## 1. 数据获取过程")
w("")
w("### 1.1 可用性测试（2026-12-16 10:20–10:30 CST）")
w("")
w("| 端点 | 结果 |")
w("| --- | --- |")
w("| `overpass-api.de/api/interpreter` | 起初 502（“所有查询 worker 繁忙”），10:27 后恢复，成功返回 buildings（60 s）与 227 个旧要素的 meta（50 s） |")
w("| `maps.mail.ru/osm/tools/overpass/api/interpreter` | 间歇 504/连接 502；成功时较快（25–27 s 返回 highways 与 landuse+POI，10–11 个旧要素探针 6 个要素） |")
w("| `overpass.kumi.systems` / `overpass.private.coffee` | 返回 200 但为 HTML 错误页（`runtime error: open64 ... osm3s_osm_base` 等），不可用 |")
w("| `overpass.osm.ch` | 返回 200 JSON 但**恒为空**（瑞士区域库，`timestamp_osm_base: 119216`），不可用 |")
w("| `api.openstreetmap.org` / `z./lz4.overpass-api.de` / `overpass.osm.jp` / `overpass.openstreetmap.ru` | 超时或 502 |")
w("")
w("结论：当时真实可用的全量 Overpass 只有 overpass-api.de 与 maps.mail.ru。")
w("")
w("### 1.2 实际查询")
w("")
w("脚本 `fetch_overpass.py`（可重跑，带 4 个镜像 × 6 次重试、JSON 校验与缓存）。bbox = `31.760,117.185,31.783,117.215`（比校区边界四周各多 0.5–1 km，覆盖丹霞路/锦绣大道/翡翠路及翡翠湖、地铁站周边），统一用：")
w("")
w("```bash")
w("# 例：建筑组（其余两组同格式）")
w("curl -sS -m 300 -A \"FeicuiCampusResearch/1.0 (HFUT Feicui Lake campus reconstruction survey)\" \\")
w("  -H \"Accept: application/json\" --data-urlencode 'data=[out:json][timeout:180];(nwr[\"building\"](31.760,117.185,31.783,117.215);nwr[\"building:part\"](...););out tags geom;' \\")
w("  https://overpass-api.de/api/interpreter -o raw/buildings.json")
w("python Art/Rebuild/Survey/research/fetch_overpass.py   # 一键重抓三组并合并")
w("python Art/Rebuild/Survey/research/analyze_map.py      # 统计+对比 -> map_analysis.json")
w("python Art/Rebuild/Survey/research/make_report.py      # 生成本报告")
w("```")
w("")
w("| 组 | 查询标签 | 元素数 | 成功镜像 | 落盘 |")
w("| --- | --- | --- | --- | --- |")
w("| buildings | `building`, `building:part` | 885 | overpass-api.de | `raw/buildings.json` |")
w("| highways | `highway`, `area:highway`, `junction`, `railway` | 638 | maps.mail.ru | `raw/highways.json` |")
w("| landuse_poi | `landuse`,`natural`,`leisure`,`waterway`,`amenity`,`sport`,`tourism`,`historic`,`shop`,`healthcare`,`office`,`craft`,`man_made`,`barrier`,`power`,`public_transport`,`entrance`,`emergency`,`military`,`place` | 396 | maps.mail.ru | `raw/landuse_poi.json` |")
w("| relations（补抓） | 上述 38 个 relation 的 `out geom` 成员几何 | 38 | maps.mail.ru | `raw/relations.json`（已并入 `overpass_campus.json`） |")
w("| old_ids_meta | 旧 GeoJSON 中 227 个 osm id 的 `out meta` | 227 | overpass-api.de | `raw/old_ids_meta.json`（仅用于版本对比） |")
w("")
w("注意：`out tags geom` 对 multipolygon relation 只返回 tags 不返回成员几何，因此 12 栋宿舍、3/4 号实验楼、南门、丽人湖、风雨操场等必须另发 `out geom` 补抓（已做并合并）。")
w("")
w("### 1.3 产出文件")
w("")
w("| 文件 | 说明 |")
w("| --- | --- |")
w("| `overpass_campus.json` | 合并后的原始 JSON（1878 要素，含关系成员几何；`parts` 记录分组元数据） |")
w("| `raw/buildings.json`, `raw/highways.json`, `raw/landuse_poi.json`, `raw/relations.json`, `raw/old_ids_meta.json` | 未修改的原始返回 |")
w("| `fetch_overpass.py` / `survey_geo.py` / `analyze_map.py` / `make_report.py` | 抓取、几何解析、统计对比、报告生成脚本 |")
w("| `map_analysis.json` | 全部结构化统计与逐栋对比（本报告数据源） |")
w("")
w("## 2. 数据统计")
w("")
w("### 2.1 总量")
w("")
w(f"- 合并要素：**{C['elements_merged']}**（way {C['element_types'].get('way',0)} / relation {C['element_types'].get('relation',0)} / node {C['element_types'].get('node',0)}）")
w(f"- 建筑：总 **{C['buildings_total']}**（way 870 + relation 15）；校区边界内 **{C['buildings_inside_campus']}**（其中旧提取已有 44，新增 15）；边界外 bbox 内 {C['buildings_outside_campus_bbox']}（多为周边住宅/商业/学校，供天际线参考）")
w(f"- 命名建筑：总 {C['buildings_with_name_total']}，校区内 {C['buildings_with_name_inside']}")
w(f"- `building:levels`：{C['buildings_with_levels']}；`height`：{C['buildings_with_height']}；`roof:shape`/`building:material`/`addr:housenumber`：0")
w(f"- 道路/线性要素（有几何的 highway way）：总 {C['highways_total']}，其中“至少一个节点在校区边界内” **{C['highways_inside']}**；另有 13 个 `highway=bus_stop` 节点、6 个交通信号灯、2 个高速出口节点")
w("")
w("### 2.2 校区内建筑类型")
w("")
w("| building 类型 | 栋数 | 说明 |")
w("| --- | --- | --- |")
desc = {"yes": "未细分（含图书馆、科教楼、食堂、澡堂、超市等）", "school": "1–8 教、1/2/5 号实验楼、3/4 号实验楼、建艺馆、工培中心",
        "university": "九/十/十一/十二教", "college": "食品与生物工程学院、学院楼 A/B、食堂(校外)",
        "dormitory": "学生宿舍 1–12 号楼（relation）+ 1 栋无名宿舍 way/1545613793（13 号公寓对应物）",
        "grandstand": "看台 way/931362734"}
for k, v in sorted(C["buildings_by_type_inside"].items(), key=lambda kv: -kv[1]):
    w(f"| `{k}` | {v} | {desc.get(k,'')} |")
w("")
w("### 2.3 校区内道路/步道（至少一点在边界内）")
w("")
w("| highway | 条数 | 长度 km | 备注 |")
w("| --- | --- | --- | --- |")
hdesc = {"footway": "人行步道（含 2 个面积型步行广场 relation）", "path": "小径/林荫道（含 3 条桥 path）", "unclassified": "校园主车道（广玉兰路、香樟东/西路、合欢路、入口/出口）",
         "service": "内部服务道路", "cycleway": "自行车道", "pedestrian": "步行街/广场（图书馆广场 relation 等）", "steps": "台阶", "living_street": "广玉兰路生活化街道"}
for k, v in sorted(C["highways_inside_by_type"].items(), key=lambda kv: -kv[1]["km"]):
    w(f"| `{k}` | {v['count']} | {v['km']:.3f} | {hdesc.get(k,'')} |")
tot_km = sum(v["km"] for v in C["highways_inside_by_type"].values())
w(f"| **合计** | **{C['highways_inside']}** | **{tot_km:.2f}** | |")
w("")
w("## 3. 校区内命名建筑清单（51 条要素，按名称/ID）")
w("")
w("坐标：WGS84 中心经纬度 → `fit_site.xyz()` 局部米。`area` 为 OSM 多边形面积（含内院扣除）。所有条目 `levels/height` 均为空（—）。")
w("")
w("| 名称 | OSM id | 类型 | 中心 lat, lon | 本地 x, z (m) | 面积 m² | 长×宽 m (角度°) | 旧提取已有 |")
w("| --- | --- | --- | --- | --- | ---: | --- | --- |")
for r in sorted(A["buildings_inside"], key=lambda r: ((r["name"] or "zzz"), r["id"])):
    if not r["name"]:
        continue
    rect = r["rect_m"]
    rs = f"{rect['long']:.0f}×{rect['short']:.0f} ({rect['angle']:.0f}°)" if rect else "—"
    w(f"| {r['name']} | `{r['osm']}` | {r['building']} | {r['lat']:.5f}, {r['lon']:.5f} | {r['x']:.1f}, {r['z']:.1f} | {r['area_m2']:.0f} | {rs} | {'是' if r['in_old_extract'] else '**否**'} |")
w("")
w("### 3.1 校区内无名建筑（8 条）")
w("")
w("| OSM id | 类型 | 本地 x, z (m) | 面积 m² | 旧提取已有 | 说明 |")
w("| --- | --- | --- | ---: | --- | --- |")
notes = {"way/330042403": "综合楼西侧小体量建筑", "way/330239627": "科教楼/双子楼组成部分（连接体）",
         "way/330239629": "推断为双子楼东楼", "way/931362734": "田径场看台",
         "way/931362741": "体育馆东北角小建筑", "way/1488748974": "学院楼 A（Colleges 已建模）",
         "way/1488748975": "学院楼 B（Colleges 已建模）", "way/1545613793": "dormitory，游戏用作 13 号学生公寓"}
for r in sorted([r for r in A["buildings_inside"] if not r["name"]], key=lambda r: r["id"]):
    w(f"| `{r['osm']}` | {r['building']} | {r['x']:.1f}, {r['z']:.1f} | {r['area_m2']:.0f} | {'是' if r['in_old_extract'] else '否'} | {notes.get(r['osm'],'')} |")
w("")
w("### 3.2 校区外附近命名建筑（13 条，供天际线/远景参考）")
w("")
w("| 名称 | OSM id | 类型 | 本地 x, z (m) | 距边界 m | 面积 m² |")
w("| --- | --- | --- | --- | ---: | ---: |")
for r in sorted(A["buildings_named_outside"], key=lambda r: r["dist_m"]):
    w(f"| {r['name']} | `{r['osm']}` | {r['building']} | {r['x']:.0f}, {r['z']:.0f} | {r['dist_m']:.0f} | {r['area_m2']:.0f} |")
w("")
w("## 4. 道路、场地、水体与 POI")
w("")
w("### 4.1 校区内命名道路/广场（16 条）")
w("")
w("| 名称 | OSM id | highway | 长度 m | 本地 x, z | 旧提取 |")
w("| --- | --- | --- | ---: | --- | --- |")
for h in A["highways_named"]:
    if h["in_campus"]:
        w(f"| {h['name']} | `{h['osm']}` | {h['highway']} | {h['length_m']:.0f} | {h['x']:.0f}, {h['z']:.0f} | {'是' if h['in_old'] else '**否**'} |")
w("")
w("旧提取漏掉的 3 个面积型步行/广场 multipolygon（旧脚本不处理 relation，只按 way 提取）：")
w("")
w("- `relation/20321034` **图书馆广场**（`highway=pedestrian`, `area=yes`，周长 437 m，中心 (-140, -211)）")
w("- `relation/20701625` 无名步行广场（`highway=pedestrian`, `area=yes`，中心 (-130, 10)，周长约 1450 m，位于合欢路/科教楼前一带）")
w("- `relation/4625688` 无名步行区（`highway=footway`, `area=yes`，中心 (71, -351)，南门内教学区南侧）")
w("")
w("校区内 bridge=yes 的道路 6 条（旧提取均有）：`way/324750796` footway 60 m（白鹭桥位置 (-42,-5)）、`way/324985481` path 59 m（-50,-135）、`way/324985497` path 16 m（-42,-268）、`way/325194780` footway 36 m（133,-9）、`way/325194781` footway 32 m（212,-9）、`way/838486622` path 8 m（-57,212）。")
w("")
w("校外命名道路（新增覆盖）：丹霞西路 secondary、翡翠路 primary、锦绣大道 primary（含隧道段）、金寨南路/辅路、紫云路、青龙潭路、松林路、环翠路、照山路、石门路、叠嶂路、耕耘路、探海路、松谷路、经五路、纬二路、莲蕊路、石柱路、仙女路、名泉路、至诚大道、百鸟路、引针路、棋枰路、团结路、龙湾路、云外路、海心路、光明顶路、金寨路高架 trunk 等，详见 `map_analysis.json → highways_named`。")
w("")
w("### 4.2 运动场地（校区内，12 条）")
w("")
w("| 名称 | OSM id | leisure | sport | 面积 m² | 本地 x, z | 旧提取 |")
w("| --- | --- | --- | --- | ---: | --- | --- |")
for s in A["sports"]:
    if s["in_campus"]:
        w(f"| {s['name'] or '—'} | `{s['osm']}` | {s['leisure']} | {s['sport'] or '—'} | {s['area_m2']:.0f} | {s['x']:.0f}, {s['z']:.0f} | {'是' if s['in_old'] else '**否**'} |")
w("")
w("### 4.3 水体（校区内及近邻）")
w("")
w("| 名称 | OSM id | 标签 | 面积 m² | 本地 x, z | 说明 |")
w("| --- | --- | --- | ---: | --- | --- |")
for wtr in A["waters"]:
    if wtr["in_campus"] or (wtr["name"] in ("翡翠湖",)) or (abs(wtr["x"]) < 800 and abs(wtr["z"]) < 800 and wtr["area_m2"] > 500):
        w(f"| {wtr['name'] or '—'} | `{wtr['osm']}` | {wtr['natural'] or ''} {wtr['water'] or ''} {wtr['waterway'] or ''} {wtr['leisure'] or ''} | {wtr['area_m2']:.0f} | {wtr['x']:.0f}, {wtr['z']:.0f} | {'旧提取已有(外环way)' if wtr['in_old'] else '新'} |")
w("")
w("- OSM 中励人湖以 `relation/1319910` 命名“**丽人湖**”（`water=lake;pond`，外环 way 87494667 即旧提取的湖岸，另有 1 个内环即湖心岛），旧提取只取了外环与岛两个 way，没有湖名。项目名“励人湖”取自校方资料，建议保留项目名，仅在数据注释说明 OSM 用字差异。")
w("- 西侧大水体为 `relation/1300837` **翡翠湖**（`water=reservoir`，面积 62.18 万 m²，中心 (-881,-127)），`relation/20701240` 翡翠湖风景区（153 万 m²），旧提取不含。")
w("- 图书馆广场喷泉 `way/325190005`（`natural=water`, `water=pond`，188 m²，位于 (-215.4,-89.5)，旧提取漏掉）；教学区南侧 `node/3318501503` 另有 `amenity=fountain` 喷泉 (38,-323)。")
w("")
w("### 4.4 校区内 POI（生活服务设施，全部为旧提取未覆盖的新信息）")
w("")
w("| 名称/品牌 | 类别 | OSM id | 本地 x, z |")
w("| --- | --- | --- | --- |")
for p in A["pois"]:
    if p["scope"] != "inside":
        continue
    t = p["tags"]
    cat = t.get("amenity") or t.get("shop") or t.get("barrier") or t.get("railway") or t.get("public_transport") or t.get("natural") or ""
    nm = t.get("name") or t.get("brand") or ("gate" if cat == "gate" else "")
    if cat in ("parking", "gate") or p["osm"] == "relation/20701543":
        continue
    extra = ""
    if t.get("cuisine"):
        extra = f" ({t['cuisine']})"
    w(f"| {nm}{extra} | {cat}{'/'+t['shop'] if t.get('shop') and cat!='shop' and t.get('shop') else ''} | `{p['osm']}` | {p['x']:.0f}, {p['z']:.0f} |")
w("")
w("其他校内 POI：校医院 `way/325194787`（`amenity=hospital`, `healthcare=hospital`，640 m²，中心 (71,396)）；校内停车场 5 处（`way/324909359` 体育馆旁 (403,481)、`way/330042439` (-228,141)、`way/1488748972`/`873` (404,-10)/(454,-2)）；校门：北门 2 个 gate 节点 (181,581)/(162,581)、西门 `node/3358975564` 与 `way/329071401`；南门 `node/3315847362` (138,-416)。")
w("")
w("校区外 300 m 内 POI：地铁 3 号线 **工大翡翠湖校区站** `node/3473112198` (171,-454) 与 `near50` 的 stop_position、3 个出入口 `node/8570567784` (240,-456)、`/8570567785` (139,-545)、`/8570567786` (184,-398)；大学城北站 (608,615)；公交站多个（大学城、丹霞西路、翡翠公园、东河）；肥西公安综合警务站 (465,-151)；工商银行 (286,-478)；校外餐饮（老乡鸡、海底捞、麦当劳等，805,639 一带）。")
w("")
w("## 5. 与旧 GeoJSON（`osm_feicui_reference.geojson`）对比")
w("")
w(f"- 旧提取 227 个要素：{A['old_vs_new']['old_kind_counts']}。经 `raw/old_ids_meta.json` 逐个核对：**227 个要素的 OSM 版本号全部未变**（0 个在 12-09 之后被编辑），旧建筑几何与当前最大中心偏差 0.0 m、44 栋建筑全部仍在且仍是 building，169 条道路/桥/广场全部仍在。")
w(f"- 旧提取的湖岸（way/87494667）、湖心岛（way/89416274）、边界（relation/20701543）仍与当前一致（边界 79 顶点 / 996,830 m²）。")
w("- **旧数据真正缺的**（旧脚本规则只收 way、且只收建筑/道路/桥/运动场/门/湖）：")
w("")
w("| 缺口类别 | 旧提取 | 当前 OSM | 漏抓原因 |")
w("| --- | --- | --- | --- |")
w("| 具名宿舍 relation | 0（仅 1 栋无名 way/1545613793） | 12 栋 relation/4603845 等“学生宿舍1–12号楼” | 旧脚本只遍历 way，不解析 relation 成员 |")
w("| 实验楼 relation | 1/2/5 号实验楼（11 个 way） | 另有 3 号 `relation/4625669`、4 号 `relation/4625668` | 同上 |")
w("| 南门 | 无 | `relation/20701545` 合工大新区南门 (130,-410) + gate 节点 3315847362 | 同上 |")
w("| 广场/步行区 multipolygon | 0 | `relation/20321034` 图书馆广场、`relation/20701625` 无名广场、`relation/4625688` 步行区 | 同上 |")
w("| 风雨操场/田径场 | 8 个 pitch way | 另有 `relation/12002797` 风雨操场(stadium)、`relation/20513846`/`20513848` 田径跑道(track)、`way/325191847` 游泳池、`relation/21163909-11` 等校外田径场 | 旧脚本只认 leisure=pitch/track/stadium 的 way |")
w("| POI/设施 | 仅 3 个 gate 节点 | 30 个校内 POI（食堂 7、超市 3、银行/ATM 5、邮政 1、电信 3、瑞幸 1、医院 1、喷泉 1、树 1 等） | 旧脚本不取 node POI 与 amenity/shop |")
w("| 水体命名与喷泉 | 无 | 丽人湖 relation、喷泉 way/325190005 | 不取 relation / natural=water pond |")
w("| 用地分区 | 无 | 教学区 way/324750791、实验区 way/324750792、草坪/林地若干、`relation/20701544` 林地 | 不取 landuse/natural=wood |")
w("| 周边环境 | 仅旧 bbox 117.1915–117.2115 / 31.7610–31.7795 内部 | 新 bbox 更大：885 栋建筑（826 栋校外）、595 条 highway way、地铁站/出入口、周边 POI 与命名小区/商圈 | 旧 bbox 小、且只留校区内要素 |")
w("")
w("## 6. 与 `CampusLayout.cs` 39 栋的映射与偏差")
w("")
w("### 6.1 映射建议总表")
w("")
w("`dist` 为游戏中心与 OSM 中心平面距离；`dx,dz` = OSM − 游戏（米，正=OSM 更偏东/北）；`OSM 尺寸` 为最小外接旋转矩形（长×短，长轴角度），`游戏占地` 为 Width×Depth。")
w("")
w("| 游戏 Id | 游戏名称 | 游戏中心 (x,z) | 游戏尺寸 (w×d) | OSM 对应 | OSM 名称 / id | OSM 中心 (x,z) | dx, dz | dist m | OSM 尺寸 / 面积 m² | 建议 |")
w("| --- | --- | --- | --- | --- | --- | --- | --- | ---: | --- | --- |")
sugg = {
    "library": "位置吻合（z 偏 -6.4 m）；OSM 矩形 153×125 游戏 128×126，可用 OSM 轮廓校核两翼",
    "science": "吻合（0.4 m）；OSM 192×54 与游戏 192×55 一致；注意其内含双子楼 2 塔与连接体（见 6.2）",
    "teach-a": "吻合（0.6 m）", "teach-b": "吻合（0.7 m）；OSM 面积 868 vs 游戏 1062，游戏偏大",
    "teach-c": "OSM 中心偏 (+7.4,-7.8)，游戏三教偏西北约 11 m 且体量偏大（1701 vs 1457）",
    "teach-4": "吻合（0.6 m）", "teach-5": "基本吻合（4.0 m）", "teach-6": "基本吻合（2.4 m）；OSM 矩形 88×23，游戏 88×20，面积偏大（1760 vs 1174）",
    "teach-7": "吻合（0.4 m）", "teach-8": "吻合（0.7 m）", "teach-9": "吻合（2.0 m）", "teach-10": "吻合（0.9 m）",
    "teach-11": "OSM 偏 (+5.3,+2.5)≈5.9 m；游戏进深 21 偏小（OSM 39）",
    "teach-12": "OSM 偏 (-6.2,0)；游戏宽 99 vs OSM 103，进深 21 vs 40（游戏偏窄）",
    "innovation": "OSM 中心偏 (+7.7,-6.8)≈10.3 m；OSM 155×83/6047 m²，游戏 143×68/9724 m²，体量偏差大",
    "east-cafe": "中心吻合（0.8 m）；但 OSM 建筑名仅“食堂”，POI 显示三/四/五食堂均在此楼（-327..-307, 293..320），可确认“第四食堂”定位正确",
    "sport": "游戏 110×48 与 OSM 体育馆 pitch 多边形（5465 m²，中心 403.6,534.2）基本一致；另见风雨操场 relation/12002797 与 Athletics 覆盖",
    "cafe-five": "**冲突**：OSM way/325194789 名“澡堂”(1135 m²)，POI 五食堂在 (-327,320) 的食堂楼内；游戏把澡堂当成了第五食堂，建议改回澡堂并另置五食堂标识",
    "dorm-a": "形状/位置偏差：OSM 学生宿舍1号楼 62×60 院落方块，游戏 57×15 条楼；OSM 偏北 25.7 m",
    "dorm-b": "OSM 偏北 13.7 m；形状同上", "dorm-c": "OSM 偏北 13.6 m；形状同上", "dorm-d": "OSM 偏北 19.8 m；形状同上",
    "dorm-e": "OSM 偏北 11.5 m；形状同上", "dorm-f": "OSM 偏北 24.6 m；形状同上", "dorm-g": "OSM 偏南 30.9 m；形状同上",
    "dorm-h": "OSM 偏北 14.0 m；形状同上", "dorm-i": "OSM 偏南 16.9 m；形状同上", "dorm-j": "吻合（2.5 m）；形状同上",
    "dorm-k": "OSM 偏南 31.6 m；形状同上", "dorm-l": "OSM 偏北 26.8 m；形状同上；OSM 65×62（其他约 62×60）",
    "dorm-m": "OSM way/1545613793 无名 dormitory 69×69/3402 m²，游戏 69×23/1587 m²，中心偏北 23.4 m（推测对应 13 号公寓）",
}
for r in A["layout_comparison"]:
    if "osm_x" in r:
        rect = r["osm_rect_m"]
        w(f"| `{r['id']}` | {r['name']} | {r['x']:.0f}, {r['z']:.0f} | {r['w']:.0f}×{r['d']:.0f} | 直接 | {r['mapped_name'] or '（无名）'} `{r['mapped_osm']}` | {r['osm_x']:.1f}, {r['osm_z']:.1f} | {r['dx']:+.1f}, {r['dz']:+.1f} | {r['dist_m']:.1f} | {rect['long']:.0f}×{rect['short']:.0f}@{rect['angle']:.0f}° / {r['osm_area_m2']:.0f} | {sugg.get(r['id'],'')} |")
w("| `sport` | 风雨操场馆 | 403, 534 | 110×48 | 场馆类（非 building） | 体育馆 `way/324909350`（leisure=pitch，5465 m²，中心 403.6,534.2）；风雨操场 `relation/12002797`（leisure=stadium，23978 m²，含两跑道中心处） | 403.6, 534.2 | +0.6, +0.2 | 0.6 | 与游戏占地基本一致 | OSM 用 pitch 多边形表示体育馆且另有风雨操场 stadium 关系；与 `Athletics` 预留地块一致，**不改** |")
w("")
w("### 6.2 无独立 OSM 对应的 8 栋游戏建筑（自创/合并体量）")
w("")
w("| 游戏 Id | 游戏名称 | 游戏中心 | 尺寸 | 最近的 OSM 建筑（距离） | 判断与建议 |")
w("| --- | --- | --- | --- | --- | --- |")
judge = {
    "welcome": "游戏自创接待建筑，位于北门内东侧/综合楼南侧；OSM 北门内只有工大书店(19 m, 13×11 m)与综合楼。可视为新建，位置无需改",
    "hall": "游戏自创展厅，落在学生宿舍7号楼旁 27.5 m；OSM 该处无建筑，属设计加建",
    "music": "**与 OSM 冲突**：游戏 (370,247) 距 OSM 4号实验楼仅 11.6 m（几乎重叠），4 号楼是 68×43 实验楼；建议把“学生活动中心”移出实验楼用地或改名",
    "west-cafe": "对应 OSM 综合楼（way/325190009，187×85，中心 87,485）的北半部（一/二食堂在 98,535、81,551）；游戏体量 81×70 只覆盖北段，可据综合楼轮廓补全",
    "north": "游戏 (74,451) 与 OSM 教育超市 (74.5,450.7) 几乎重合（0.6 m）：游戏把教育超市/工大书店/邮局/银行/电信/瑞幸所在服务楼当成了“综合服务北楼·教工餐厅”，命名可保留但底图应体现服务街",
    "training": "游戏 (93,414)，最近为教育超市 41 m、校医院 (71,396) 约 28 m；OSM 综合楼南端约到 z=392，可能对应综合楼南段，但位置偏东 20 m；建议对照校医院与综合楼南端复核",
    "lakeside": "湖畔书屋为游戏加建景观建筑，最近 OSM 建艺馆 74.6 m、湖岸西侧；OSM 无对应，可保留",
    "studio": "设计工作室为游戏加建，最近建艺馆 77 m；OSM 无对应，可保留",
}
order = [r for r in A["layout_comparison"] if "osm_x" not in r and r["mapped_osm"] is None]
for r in order:
    near = "；".join(f"{n['name'] or '（无名）'} `{n['osm']}` {n['dist_m']:.1f} m" for n in r["nearest"][:2])
    w(f"| `{r['id']}` | {r['name']} | {r['x']:.0f}, {r['z']:.0f} | {r['w']:.0f}×{r['d']:.0f} | {near} | {judge.get(r['id'],'')} |")
w("")
w("### 6.3 其它项目模块已覆盖的 OSM 建筑（勿重复补）")
w("")
w("- `Art/Rebuild/Colleges/build_colleges.py` LOTS：建艺馆 `way/324908686`、1号实验楼 5 个 way、2号实验楼 5 个 way、5号实验楼 `way/330067534`、食品与生物工程学院 `way/1487843459`、学院楼 A `way/1488748974`、学院楼 B `way/1488748975`、体测中心 `way/325191848`。")
w("- `Art/Rebuild/Athletics`：东侧两座田径场（way 1501690345/1501690349 位置）、排球场（324909361 一带）、西操场（324908687 一带）、北篮球场（324908688 一带），以及预留的体育馆地块（324909350）。")
w("- 因此相对**整个项目**仍未覆盖的校区内建筑/设施见第 7 节。")
w("")
w("## 7. 高价值缺口 Top 15（按对还原度的影响排序）")
w("")
w("| # | 缺口 | OSM 依据 | 游戏现状 | 影响 | 建议动作 |")
w("| ---: | --- | --- | --- | --- | --- |")
w("| 1 | **学生宿舍 1–12 号楼真实轮廓与位置** | `relation/4603854`(1号) … `4603853`(12号)，每栋约 62×60 m、2976–3234 m²，院落式方块，中心见 3 节/6.1 节 | `dorm-a..l` 是 55–62×15 m 条楼 + 脚本自造中庭，中心偏 0.0–31.7 m | 宿舍区占校园西北约 1/4，是玩家主要活动区；12 栋全变形会明显失真 | 用 12 个 relation 的外环替换/校正 `CampusLayout` 宿舍位置与 `Depth/Width`，中庭改按 OSM 凹口；`dorm-j`(2.5 m) 可不动 |")
w("| 2 | **3 号、4 号实验楼缺失** | `relation/4625669`（58.8×40.2 m, 1725 m², 中心 364.3,175.3）、`relation/4625668`（68.2×43.3 m, 2160 m², 362.4,238.2），均为 `building=school` | Colleges LOTS 只有 1/2/5 号实验楼；游戏 `music` 学生活动中心 (370,247) 与 4 号楼重叠 | 实验区东侧出现空地与错误功能楼，`music` 直接压在教学实验楼上 | 在 `Colleges/build_colleges.py` 增加 Lab03/Lab04（直接复用旧 geojson 中对应 way 或新 relation 外环），并把 `music` 移走或改名为实验楼配套 |")
w("| 3 | **南门与地铁 3 号线站点缺失** | `relation/20701545` 合工大新区南门（51×13 m, 中心 130,-410.3）+ `node/3315847362` 南门 (138,-416)；地铁站 `node/3473112198` 工大翡翠湖校区 (171,-454) 及 3 个出入口 (240,-456)/(139,-545)/(184,-398)；`relation/1319910` 丽人湖/南侧绿地 | 游戏 `Gate` 仅北门 (171.5,580.8)；南侧只在湖岸外缘，未建模南门、地铁站 | 现实校园南侧紧邻锦绣大道与地铁站，是主入口之一；缺南门会少一个明确地标与到达动线 | 增加南门门楼/校名墙（可用与北门不同的样式）、地铁站出口与指引牌；若范围/性能受限，至少在南侧边界留南门牌坊与地铁指示 |")
w("| 4 | **食堂/澡堂标注错位** | `way/325194788` 名“食堂”(2656 m², -313.8,310.2)；POI：三食堂 (-327,293)、四食堂 (-307,306)、五食堂 (-327,320)、一食堂 (98,535)、二食堂 (81,551)、学一美食 (60,543)、清真餐厅 (55,566)；`way/325194789` 名“澡堂”(1135 m², -313.4,360.4) | 游戏 `east-cafe` 第四食堂在食堂楼（对）；`cafe-five` 第五食堂放在 (-312,361)，实为澡堂位置 | 名称/功能与真实不符，玩家会以为澡堂是食堂；五食堂在食堂楼内 | `cafe-five` 改名“澡堂”并改为浴室外观（烟囱/气窗）；第五食堂改为食堂楼内的摊位/招牌（与三、四食堂同楼） |")
w("| 5 | **校医院缺失** | `way/325194787` `amenity=hospital`（640 m²，中心 70.8,396.4），无 building 标签所以不在建筑列表 | 不在 39 栋、不在 Colleges；游戏 `training` 在其东南约 28 m | 校内重要公共服务建筑，位于北门内西侧生活区入口，易于到达 | 补充独立小楼（或划入综合服务南楼地块），加红十字/“校医院”标识；位置 (71,396)，约 30×20 m |")
w("| 6 | **游泳馆/游泳池缺失** | `way/325191847` `leisure=swimming_pool`（1438 m²，中心 498.1,313.6） | Athletics 仅 Track400/VolleyballPark/WestPitch/NorthBasketball；体测中心已由 Colleges 覆盖 | 东侧体育区缺一栋有辨识度的水体/场馆，影响东区天际线与功能完整 | 在 Athletics 或 Colleges 增加室外泳池（如为露天池加泳道线），若为室内馆可加轻量篷房体量 |")
w("| 7 | **工培中心体量/位置偏差** | `way/330067535`（155×83 m，6047 m²，中心 460.7,133.2） | 游戏 `innovation` 143×68 m（9724 m²），中心 (453,140)，偏差 10.3 m，面积偏大 60% | 东区最大体量之一，明显决定“工程培训中心”的天际线轮廓 | 用 OSM 轮廓重算 `innovation` 外框（155×83，中心 460.7,133.2，主轴近南北） |")
w("| 8 | **综合楼（含第一/第二食堂及服务街）体量不完整** | `way/325190009` 综合楼 186.9×84.9 m、11275 m²、中心 (87.3,485.0)，长轴南北；内部 POI：一食堂(98,535)、二食堂(81,551)、学一美食(60,543)、清真餐厅(55,566)、邮储/邮政 (70,456/64,451)、电信三家 (63,453–459)、农行 ATM (193,582)、教育超市 (74.5,450.7)、工大书店 (104.1,455.1) | 游戏以 `west-cafe`(81×70, 91,535) + `north`(48×24, 74,451) + `training`(93,414) 三段近似，南北只覆盖到 z≈392–570 的一列 | 北门内第一视觉面的整条服务街；当前三段拼合与真实 187 m 长楼差距大 | 以 `way/325190009` 轮廓为基底做联合体量，保留三段功能命名并把邮局/银行/电信/瑞幸/教育超市/书店做成沿街店面与招牌 |")
w("| 9 | **双子楼/科教楼组团细部** | `way/330239628` 双子楼西楼 (39.6×31.7 m, 133.9,221.0)、`way/330239629` 双子楼东楼（无名，推测，202.6,220.3, 1084 m²）、`way/330239627` 连接体 (167.3,173.0, 2405 m²)；三者都落在 `way/324750786` 翡翠科教楼 192×54 m 轮廓内 | 游戏 `science` 为单个 192×55 m 大体量 | 科教楼是中心地标，实际由底部裙房+双塔+连接体组成；当前体量对但立面/塔位缺数据依据 | 用这 3 个 OSM 内部分件核对双塔位置与相对高度，增强 `CampusArchitecture` 的科教楼塔楼/连廊 |")
w("| 10 | **3 个面积型步行广场/广场 relation 漏提** | `relation/20321034` 图书馆广场（pedestrian, 周长 437 m, -140,-211）、`relation/20701625` 无名步行广场（pedestrian, 周长 ~1450 m, -130,10）、`relation/4625688` 步行区（footway, 71,-351） | 旧 geojson 无这 3 个 relation，地面铺装/步行区只按线性路径与东风广场 way/324750784 生成 | 图书馆前广场与合欢路—科教楼前广场是校园核心开敞空间，铺装范围缺失会让地面材质与可行走区域不符 | 把 3 个 relation 外环加入 `Site/fit_site.py` 或直接给 `plan.py` 作为铺装/步行区 polygon（`area=yes`） |")
w("| 11 | **看台位置核对** | `way/931362734` `building=grandstand`（43.4×24.2 m, 中心 220.3,484.2，看台位于西跑道西侧） | Athletics Track400 中心 (284,488)，占地 102×165 → X 233–335；看台在 X≈198–242，西端伸出约 13 m | 真实看台在跑道西侧外沿，与游戏看台若在场地内会错位 | 对照 `way/931362734` 校正西看台位置/朝向（若已按 220 定位则忽略） |")
w("| 12 | **校内商业与服务 POI 未做成可交互点** | 超市：南苑超市 (-255,243, `node/3318501545`)、校园e站 (-109,351, `node/13639965400`)、教育超市 (74.5,450.7, `way/325194785`)；咖啡：瑞幸咖啡 (91,450, `node/12059457187`)；银行/ATM 5 处；邮政 (64,451)；电信/移动/联通 (63,453–459)；公安警务站 (465,-151) | 游戏 39 栋与现有 dressing 未参考这些点 | 生活区服务设施密度高，是校园“烟火气”和任务/交互点来源 | 在生活区布置对应店招、自动售货/ATM 机、快递柜等小道具（不用新增建筑体量） |")
w("| 13 | **喷泉与景观水体** | `way/325190005` 喷泉（`natural=water, water=pond`，188 m²，-215.4,-89.5，图书馆广场西北侧）、`node/3318501503` `amenity=fountain` (38,-323) | 旧提取只保留湖与岛，无喷泉 | 图书馆广场与教学区南侧少两处水景，影响核心区景观还原 | 在 `Site/plan.py`/`CampusPlaza` 或 `CampusLittoral` 补两个小型水景/喷泉 |")
w("| 14 | **场地分区与绿化 landuse** | 教学区 `way/324750791`（grass, 62,740 m², 168,-5）、实验区 `way/324750792`（grass, 79,278 m², 410,219）、大草坪/草甸/林地多处（如 `way/931362748` 16,875 m²、`way/931362749` 18,000 m²、`relation/1319909` 218,246 m²、`relation/20701544` 林地 152,132 m²）、`node/3359004223` 香樟树 (172,401) | 旧 geojson 无 landuse（仅湖岸/道路） | 草地/林地边界可用于地表配色与树木撒布区域，提升“园林式校园”观感 | 将 landuse/natural polygon 导出为地面分区图，供 `build_ground.py` 草地/林地材质与树木密度使用 |")
w("| 15 | **周边环境与地铁站名 POI** | 校外 826 栋建筑（含中环城 15024 m²、天时广场、翡翠湖迎宾馆 1–3 号楼、中环艺术馆、大观音庵、江淮汽车体验中心等）、`relation/1300837` 翡翠湖 621,800 m²、`relation/20701240` 翡翠湖风景区、地铁 3 号线安大磬苑校区站/工大翡翠湖校区站/大学城北站、13 个公交站、`way/1196928659-61` 等在建道路 | `district.json` 已有 630 个楼体（旧 bbox 周边），但翡翠湖、地铁站、公交站与新区名未利用 | 影响远景真实感（尤其西侧翡翠湖水面与南侧地铁站指引），并可能用于“地铁到达”玩法 | 用新 bbox 的建筑更新 `district.json`（可选）、补翡翠湖远景点与地铁站口；至少在 HUD/导览牌出现“地铁 3 号线 工大翡翠湖校区站” |")
w("")
w("### 7.1 不是缺口的发现（避免误改）")
w("")
w("- 1–12 号教学楼（一教至十二教）游戏位置与 OSM 偏差均在 0.2–10.8 m（三教 10.8 m 最大，其次十二教 6.2、十一教 5.9、五教 4.0），尺寸取整合理，**基本无需重排**。")
w("- `way/325191848` 体测中心、`way/324908686` 建艺馆、1/2/5 号实验楼、食品学院、学院楼 A/B 已由 `Colleges` 覆盖；两个田径场/排球场/西操场/北篮球场/体育馆预留已由 `Athletics` 覆盖。")
w("- 旧 geojson 的 44 栋建筑、169 条道路/桥/广场、边界、湖岸、岛、3 个门节点全部与最新 OSM 一致，可直接继续沿用；`osm_feicui_reference.geojson` 无需重新生成（若要吸收新增 relation/POI，建议另存 `osm_feicui_reference_v2.geojson` 而不是覆盖旧文件）。")
w("- 全部建筑无层数/高度标签；`成语/名称:en` 仅少量建筑有（多为 POI）。建筑高度继续使用现有推定值。")
w("")
w("## 8. 局限与后续建议")
w("")
w("1. **OSM 覆盖偏差**：数据由志愿者绘制，校园建筑轮廓精度约 1–3 m，但可能落后于 2025–2026 年施工（如 13 号公寓仅以无名 `way/1545613793` 表示，名称是项目推断）。OSM 的“丽人湖”与校方“励人湖”用字不同，以校方为准。")
w("2. **无层数/高度**：本次查询范围内 0 条 `building:levels` / `height` 标签；如需要高度依据，应去 OSM 历史版本或其它开放数据（如 Microsoft/Google 建筑高度）查找，但要注意许可。")
w("3. **网络限制**：Overpass 公共实例当日不稳定（kumi/private.coffee 数据库故障、osm.ch 仅瑞士、mail.ru 间歇 504）；本次结果虽为 2026-12-16T02:27:05Z 快照，若需复核或增量，建议在 `overpass-api.de` 空闲时段重跑 `fetch_overpass.py`。原始 bbox 比校区边界略大，故统计中“校区内”按 `relation/20701543` 点在多边形内判定；“至少一点在边界内”用于道路计数（会包含从边界外伸入的道路短段）。")
w("4. **旧元素 meta 对比**：仅比较了 OSM `version`（变化者为 0）；未比较几何节点的细微编辑（版本不变即几何不变）。`raw/old_ids_meta.json` 已保留，可供审计。")
w("5. **POI 时效**：食堂摊位名（学一美食、清真餐厅）、瑞幸咖啡、电信营业厅等来自 OSM 标注，可能已变化；用于招牌/道具时建议与校方 2025–2026 资料或照片交叉确认。")
w("")
w("---")
w("")
w("数据版权：© OpenStreetMap contributors，依据 [ODbL 1.0](https://opendatacommons.org/licenses/odbl/1-0/) 提供。本报告与衍生 JSON 按同一许可提供。")
w("")

(HERE / "map_gap_report.md").write_text("\n".join(L) + "\n", encoding="utf-8")
print("wrote map_gap_report.md", len("\n".join(L)), "chars,", len(L), "lines")
