# Feicui Campus · 翡翠湖漫游

使用 Unity **6000.6.11f1** 打开 `FeicuiCampus/`。主场景位于 `FeicuiCampus/Assets/FeicuiCampus/Scenes/FeicuiCampus.unity`。

| 目录 | 内容 |
| --- | --- |
| `FeicuiCampus/` | Unity 工程、脚本、场景和游戏资源 |
| `Art/VELA_GT/` | VELA GT 的 Blender 源文件，带车门和车轮绑定的文件为 `VELA_GT_Rigged.blend` |
| `Previews/` | 游戏截图与 VELA GT 渲染图 |
| `Scripts/` | 本地构建脚本 |
| `Builds/FeicuiCampus/Windows/` | 最近一次成功的 Windows 游戏包 |

## 构建 Windows 版

安装项目对应的 Unity 编辑器和 Unity CLI。然后在仓库根目录的 PowerShell 中运行：

```powershell
.\Scripts\Build-Windows.ps1 -VerifyLaunch
```

脚本先构建到临时目录。构建与启动检查通过后，脚本替换 `Builds/FeicuiCampus/Windows/` 并清理上一份成品。运行游戏时打开该目录里的 `Feicui Campus.exe`，并将它与同目录的运行文件放在一起。构建和启动日志保存在 `FeicuiCampus/Logs/`。

Git 跟踪 Unity 工程、美术源文件、预览图和构建脚本。`Builds/`、Unity 缓存和日志由 `.gitignore` 排除。
