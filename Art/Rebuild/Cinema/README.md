# 环翠路 · Blender 摄影场景

[HuancuiLight.blend](HuancuiLight.blend) 是独立的日景摄影文件。打开后默认相机对准挥手的奶蛙。西门、植被、奶蛙骨架、VELA GT、背景楼群和 HDR 环境来自本项目；背景摆位、车漆、路面水迹、落叶、灯光和景深按摄影构图调整。**这里的场景不是 Unity 地图，也不是游戏实时帧。**

## 复现

在仓库根目录运行，只使用新开的 Blender 后台进程。完整渲染会覆盖三张 `Blender_*.png`。`--save` 另外覆盖本目录中的 `.blend`，如有手改请先另存。

```powershell
$b = 'C:/Program Files/Blender Foundation/Blender 5.3/blender.exe'
& $b -b --factory-startup --python-exit-code 1 -P Art/Rebuild/Cinema/render.py -- --save
```

选择单独镜头时，将最后的 `--save` 换成 `--shots West`、`--shots Hello` 或 `--shots Vela`。夜景车灯、补光、雾和曝光由 `render.py` 在保存日景后切换，单独切换相机不会切换灯光。快速验证可使用 `--draft --shots Hello`，输出在 `FeicuiCampus/Logs/`，不改正式 PNG。

- 主图：3840 × 2160、RGB 16 位 PNG、Cycles 自适应 24–320 采样、噪声阈值 0.015、最多 7 次反弹、OpenImageDenoise、AgX Medium High Contrast。脚本优先 OptiX，其次 CUDA。
- 本次 RTX 4060 Laptop 使用 OptiX，三个镜头合计约 18 分 11 秒，详见本机 `FeicuiCampus/Logs/CyclesFinal.log`。运行时间取决于机器和场景。另见[实时截图与离线成片](../../../Previews/Cinema/README.md)。
