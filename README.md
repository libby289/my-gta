# Feicui Campus · 翡翠湖漫游

使用 Unity **6000.6.11f1** 打开 `FeicuiCampus/`。主场景位于 `FeicuiCampus/Assets/FeicuiCampus/Scenes/FeicuiCampus.unity`。

| 目录 | 内容 |
| --- | --- |
| `FeicuiCampus/` | Unity 工程、脚本、场景和游戏资源 |
| `Art/VELA_GT/` | VELA GT 的 Blender 源文件，带车门和车轮绑定的文件为 `VELA_GT_Rigged.blend` |
| `Art/Rebuild/` | 本轮校园重建的可编辑 Blender 源文件和导出脚本 |
| `Previews/Rebuild/` | 角色、建筑、室内、地标、道路和载具预览 |
| `Scripts/` | 本地构建脚本 |
| `Builds/FeicuiCampus/Windows/` | 最近一次成功的 Windows 游戏包 |

## 校园美术重建

[可编辑的角色组](Art/Rebuild/Characters/Campus_Characters.blend)、[建筑外观](Art/Rebuild/Architecture/Feicui_Exteriors.blend)、[地形](Art/Rebuild/Site/FeicuiTerrain.blend)、[校园地标](Art/Rebuild/Site/FeicuiLandmarks.blend)、[道路和步道](Art/Rebuild/Roads/Feicui_Road_Surfaces.blend)、[室内家具](Art/Rebuild/Interiors/Campus_Interior_Kit.blend)、[楼梯结构](Art/Rebuild/Interiors/Campus_Interior_Structure.blend)和[新版 VELA GT](Art/Rebuild/Transport/VELA_GT/VELA_GT_Polished.blend)均可在 Blender 5.3 中打开。植被、黑天鹅、场景道具和接驳车、自行车源文件也在 `Art/Rebuild/`。

校方地图、公开照片与 OSM 的使用范围见[校园参考资料](Art/Rebuild/Site/REFERENCES.md)。角色使用了 MakeHuman 的 CC0 基础网格与形变，见[角色来源说明](Art/Rebuild/Characters/PROVENANCE.md)。

## 构建 Windows 版

安装项目对应的 Unity 编辑器和 Unity CLI。然后在仓库根目录的 PowerShell 中运行：

```powershell
.\Scripts\Build-Windows.ps1 -VerifyLaunch
```

脚本先构建到临时目录。构建与启动检查通过后，脚本替换 `Builds/FeicuiCampus/Windows/` 并清理上一份成品。运行游戏时打开该目录里的 `Feicui Campus.exe`，并将它与同目录的运行文件放在一起。构建和启动日志保存在 `FeicuiCampus/Logs/`。

Git 跟踪 Unity 工程、美术源文件、预览图和构建脚本。`Builds/`、Unity 缓存和日志由 `.gitignore` 排除。
