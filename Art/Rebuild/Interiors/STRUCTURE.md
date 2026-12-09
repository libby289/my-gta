# 翡翠湖校园楼梯间结构模块

楼梯采用浅石材踏面、水磨石立面、窄黄铜踏步鼻口和樱桃木扶手。首末级使用青绿色防滑条，中间级使用深色防滑条。与房间衔接的门框采用深色金属和青绿色标识。结构模型沿用 52 件家具使用的室内材质图集。

## 模块

| FBX 节点 | 部件 | Unity 放置尺寸 |
| --- | --- | --- |
| `StructureStairFlight` | 16 级踏步、折板底座、嵌入式防滑条、双侧木扶手、钢端盖和墙托 | 单跑宽 2.50 m、水平长 5.10 m、升高 2.50 m。踏步进深 318.75 mm，级高 156.25 mm |
| `StructureStairLevel` | 各层入口平台，含水磨石错缝铺装与石材收边 | 5.00 × 3.85 m，厚 0.24 m |
| `StructureStairTurn` | 半层折返平台 | 5.00 × 2.35 m，厚 0.24 m |
| `StructureStairFoundation` | 首层梯井底板 | 5.00 × 7.45 m，厚 0.24 m |
| `StructureStairTurnRail` | 圆角连续木扶手和带底板、螺栓的金属立柱 | 扶手中心距平台 1.03 m，外侧中心线距梯井边线 0.19 m |
| `StructureStairPortal` | 两侧带企口的门套、门楣、青绿色立标和薄门槛 | 门洞标称宽 2.40 m、高 3.05 m。门槛顶高 0.021 m，与原饰件一致 |

一层到下一层的两跑复用同一个模块，第二跑按原走向旋转 180°。房间入口、每层标高、楼层数和楼层布局仍由 `CampusInterior*.cs` 决定。楼梯行走使用原有斜坡 `BoxCollider`，平台使用原中心点、尺寸和标高的 `BoxCollider`，楼梯门洞由原墙翼与过梁限定。新模块使用 `MeshFilter` 与 `MeshRenderer`，模型导入关闭自动生成碰撞体。结构资源缺失时继续显示原有楼梯批次和扶手部件。

## 编辑和导出

打开 `Campus_Interior_Structure.blend`，切换到 `03 Editable modules`。每个模块有独立集合和 `| origin` 空物体，踏板、鼻口、托架、平台拼缝和门套可单件编辑。模块尺寸以米计。Blender 的 Z 轴为高，单跑起点沿负 Y 上升。保留模块集合名称和原点关系。导出使用网格数据与对象相对原点的变换，编辑时可在保存前应用需要烘入游戏网格的修改器。保留 `AtlasUV`，可与原 x、y、z 轴方向一致的同类部件共享图集贴片。

从仓库根目录用安装的 `blender.exe` 直接导出已保存的 Blender 编辑。脚本更新 `Resources/Rebuild/Interiors/CampusInteriorStructure.fbx` 及其导入设置。

```powershell
blender --background --factory-startup --python-exit-code 1 --python Art/Rebuild/Interiors/build_interior_structure.py -- --export-edits Art/Rebuild/Interiors/Campus_Interior_Structure.blend
```

把 Python 参数化模型重新生成为 `.blend`、FBX 和两张预览图时，使用下列命令。参数化重生成会覆盖同路径的 Blender 源文件。

```powershell
blender --background --factory-startup --python-exit-code 1 --python Art/Rebuild/Interiors/build_interior_structure.py -- --render
```

源文件内置用于审阅台阶和材质的 `01 Stairwell` 与 `02 Stone and metalwork` 场景。它们的灯光、后窗和周围墙片用于展示。游戏中的房间照明和墙体仍由 Unity 布局生成。

## 取材和假设

- 校方的翡翠湖校区总平图用于校园与建筑定位。项目缓存的 OpenStreetMap 图书馆记录包含外轮廓、名称和 `amenity=library`。该区域缓存中的 `highway=steps` 要素缺少室内楼层对应关系。 [合肥工业大学校园地图](https://www.hfut.edu.cn/info/1145/4260.htm) · [OpenStreetMap 图书馆轮廓](https://www.openstreetmap.org/way/324750777) · [© OpenStreetMap contributors](https://www.openstreetmap.org/copyright)
- 模块尺寸取自游戏原有楼梯和入口碰撞。踏面、扶手、五金和门框饰面是基于项目室内配色的设计推定。图集沿用项目内已有室内贴图。

## 仍由程序生成的室内表面

- 大厅与上层房间的楼地面、地板接缝、天花结构层、墙翼、过梁、踢脚、窗带、走廊和入口门厅围护。
- 梯井外墙、端墙、中间分隔墙、梯井顶板、封闭梯跑的封墙、楼层标牌、地面导向箭头及平台提示条。
- 少数与房型或摆放参数绑定的表面，如实验室储物区、宿舍隔断、地毯及室内场地线。家具继续使用原 52 件 FBX 资源及其已有回退逻辑。

## 验收

Blender 后台验证通过六个导出节点及其变换、UV、三角面和闭合部件。回读检查了 16 级踏面标高、三块平台尺寸与门洞尺寸。另用 Unity 引用程序集离线编译了当前游戏 C# 源码，校对了楼梯与平台碰撞公式。Unity Play Mode 已确认三层图书馆装载 4 跑 Blender 楼梯，并用键盘实际走过入口、两跑楼梯与半层平台，到达二楼后从一楼离开。 [Unity 模型导入设置](https://docs.unity3d.com/6000.0/Documentation/Manual/FBXImporter-Model.html)
