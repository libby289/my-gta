# 丹霞路北门 · 运行时复核

[门前](06_UnityFront.jpg) · [全景](../Unity/NorthGate.jpg) · [车道](../Unity/NorthApproach.jpg) · [傍晚](07_UnityDusk.jpg) · [夜景](08_UnityNight.jpg) · [看台通道](../Athletics/StandPassage.jpg)

## 照片与模型

- 从用户的北门正面照片校正透视，提取六个字的轮廓和字腔，见 [inscription.json](../../../Art/Rebuild/Portal/inscription.json)。[北门生成器](../../../Art/Rebuild/Portal/build_portal.py) 把轮廓做成立体题字，石材和草地用脚本生成。用户原图、街景界面未打包进游戏。
- 北门以游戏 XZ (171.5, 580.8) 为原点，朝向 180°。对照另两张实拍、街景和[校方北门改造图](https://fchzhb.hfut.edu.cn/2018/1210/c2234a195050/page.htm)调整墙体、地坪、矮栏、球形路障和道路。现场照片年代不完全一致，优先按用户正面照片还原。
- [看台](../../../Art/Rebuild/Athletics/README.md)按地图轮廓 way/931362734 的形心定位，way/931362733 为入口方向。底层开口是为匹配游戏道路做的通行设计。墙体尺寸、屋顶悬挑、席位、[科教楼双塔](../../../Art/Rebuild/Signature/README.md)高度与绿化均非实测。地图数据 © OpenStreetMap contributors，见[数据及许可说明](../../../Art/Rebuild/Site/REFERENCES.md)。

## 复查条件

Unity 6000.6.11f1，D3D11，RTX 4060 Laptop GPU。以下为 Play Mode 的临时相机，未保存进场景。相机位置、目标点均相对 `North Gate · Blender`（X 向画面右，Y 向上，Z 向校内），画幅 16:9。

| 画面 | 相机位置 | 目标 | 垂直视野角 |
|---|---|---|---:|
| 正面、傍晚、夜间 | (0.65, 1.53, -13.65) | (0, 2, 0) | 39° |
| 校外全景 | (0, 1.70, -25.10) | (0, 2.57, 0) | 47° |
| 车道 | (8, 2.38, -24) | (0, 1.89, 0) | 54° |
| 看台通道 | (-22.5, 1.69, 93.8) | (-55, 1.69, 93.8) | 55° |

[北门静态回读](checks.txt)和[体育场回读](../Athletics/validation.json)分别由 `verify_portal.py` 和 `Athletics/verify.py` 生成。Unity 物理检测用车辆的两个 BoxCollider 或半径 0.36 m 的步行胶囊体，沿北门车道和人行道双向各扫 34 m，沿看台入口 X=202 至 240、Z=487 双向各扫 38 m。只检测固定障碍；不代表人工驾驶或动态人流测试。

```text
-20.96 m: clear of fixed obstacles
  sweep pedestrian dir=-1; blocking: []
  sweep pedestrian dir=1; blocking: []
-9.5 m: clear of fixed obstacles
  sweep vehicle 2 hull(s) dir=-1; blocking: []
  sweep vehicle 2 hull(s) dir=1; blocking: []
9.5 m: clear of fixed obstacles
  sweep vehicle 2 hull(s) dir=-1; blocking: []
  sweep vehicle 2 hull(s) dir=1; blocking: []
20.96 m: clear of fixed obstacles
  sweep pedestrian dir=-1; blocking: []
  sweep pedestrian dir=1; blocking: []
Stand at (220.30, 0.00, 484.20), colliders=48
Underpass envelope: []
  sweep underpass vehicle dir=-1; blocking: []
  sweep underpass vehicle dir=1; blocking: []
  sweep to track pedestrian dir=-1; blocking: []
  sweep to track pedestrian dir=1; blocking: []
North: 70 colliders, 9 spheres
Foliage count: 31 railing count: 4
Frame 25, fog=58 to 1060
```

最终 Play Mode 检查 `compilationFailed=false`、`consoleErrors=0`。Pipeline 调试工具记录过字符编码警告。已退出 Play Mode，恢复自动更新设置并关闭本次后台编辑器，无场景改动。

Windows 构建与启动：`Scripts/Build-Windows.ps1 -VerifyLaunch`，结果成功。独立版首帧日志：

```text
Feicui Campus ready 0.11.0 | buildings=48 | exteriorNPCs=26 | graphics=high
```

验证所用本机 Unity CLI 指南：`common-workflows.md`、`projects-templates.md`、`integration-advanced.md`、`build-run-test.md`、`diagnostics-maintenance.md`。Pipeline 参考页：`connectivity.md`、`editor-lifecycle-and-observability.md`、`scripts.md`、`wait.md`、`capture.md`、`runtime.md`、`build-and-compilation.md`。
