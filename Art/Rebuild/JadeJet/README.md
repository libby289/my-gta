# JadeJet · 翡翠蓝双发战机

原创游戏载具。直接用 Blender 5.3 打开 [JadeJet.blend](JadeJet.blend)。贴图是仓库内的相对链接，移动工程时请保留仓库结构。模型和 Unity 导出使用同一套生成脚本；在从源文件重建前请另存手工修改。

从仓库根目录执行（不需要启动 Blender 插件）：

```powershell
& 'C:\Program Files\Blender Foundation\Blender 5.3\blender.exe' --background --factory-startup --python-exit-code 1 --python .\Art\Rebuild\JadeJet\build.py -- --shots Hero FlightDeck After
```

- `build.py` 构造曲面、座舱与子系统，导出并解析 FBX 验证坐标、挂点、材质槽和 UV，最后写入 .blend。加 `--draft` 可避免覆盖 Unity FBX（仍写 .blend）。`--render-only` 仅从已有 .blend 渲染。
- [检查报告](inspection.json) 针对 FBX 的模型空间检查。Blender 机头 +Y、向上 +Z；Unity 局部机头 +Z、向上 +Y，尺寸以米为单位。
- [Unity 模型与贴图](../../../FeicuiCampus/Assets/FeicuiCampus/Resources/JadeJet/)：机身使用 12 米 UV 图集、4 米平铺；玻璃独立 UV。贴图说明与生成脚本见 [textures](textures/README.md)。
- [Unity 运行时绑定](../../../FeicuiCampus/Assets/FeicuiCampus/Scripts/Control/JadeJetRig.cs) 读取具名空物体校准方向，设置材质、座位、视点、登机、复合碰撞、机翼灯和起落架。`CampusFighterJet` 负责输入、飞行和交替挂点，`JadeJetExhaust` 处理尾焰和热扰动；这些效果不在静态 FBX 内。
- [Blender 预览](previews/Hero.png) 使用摄影棚灯光，与校内实时光照不同。
