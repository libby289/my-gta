# 翡翠湖校区道路与步道

`Feicui_Road_Surfaces.blend` 以米为单位，X 向东，Y 向北，Z 向上。`CampusRoadNetwork` 和 `CampusLakesideWalk` 两个集合包含可直接编辑的铺装网格。`Alignment guides` 集合保存默认隐藏的中心线。九张纹理已打包进 Blender 文件。

冷灰沥青配暖灰石砖和浅灰花岗岩路缘。车道表面有集料颗粒，步道分彩色变化较细的切割石板与错缝小方砖，白色标线有细小磨损。纹理由 `road_assets.py` 固定种子生成。

## 布局和游戏衔接

- 27 条路线沿用 `CampusSitePlan.Routes` 的中心线、宽度和转角。37 条入口引道、图书馆前场、活动服务台铺地、白鹭桥两端和东风广场接驳沿用游戏锚点。
- 励人湖环线来自现有拟合数据 [game_site.json](../Site/game_site.json)，并与游戏中的 `CampusOsmShoreline.Outer` 比对。水线参考 © OpenStreetMap contributors（ODbL）。
- 相交表面统一三角化。车道优先于穿过路口的路缘及步道，合并前后的平面铺装范围按片校验。原标线的宽度和间距保留，标线与沥青共面。路缘侧面为视觉网格。
- 两个 FBX 使用米制，通过各自的 `.meta` 绑定 URP Lit 材质及本地可平铺的颜色、法线贴图。`CampusRebuiltRoads` 同时确认两套资源可用后加载；缺少资源时两处都采用历史铺装。地面检测仍由原有地形、桥面和场景碰撞承担。

## 生成与检查

在仓库根目录使用 Blender 5.3 运行以下命令。脚本采用该版本自带的 NumPy 和 FBX 插件。

```powershell
& 'C:/Program Files/Blender Foundation/Blender 5.3/blender.exe' --background --factory-startup --python-exit-code 1 --python 'Art/Rebuild/Roads/build_roads.py'
```

命令末尾加 `-- --preview` 可同时生成两张 Blender 渲染图。加 `-- --verify` 可在临时目录再生成 Unity 的两份 FBX、对应材质、贴图和导入设置，并逐字节比对工作区产物。如果在 Blender 手工调整网格，请将更新后的模型以原坐标系、集合及材质名重新导出。再次运行生成器会按布局数据重造网格。
