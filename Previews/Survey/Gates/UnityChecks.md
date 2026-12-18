# 校门实景复原 · 游戏画面与通行检查

![由西向东：北侧门、北2门、北门](NorthLine.jpg)

三幅画面分别取自三个入口，按地图从西往东排列，并非一张连续街景。下列单张图片均为 **Unity Play Mode** 实际相机画面，关闭 HUD 后由 2560 × 1440 等比缩至 1920 × 1080，未另行调色。取景点使用门区局部坐标，+X 向右、+Y 向上、+Z 向校内。

| 区域 | 实机画面 | 主要机位 → 目标、垂直视场角 |
|---|---|---|
| 北侧门 | [丹霞路一侧](NorthSideApproach.jpg) · [门房和伸缩门](NorthSide.jpg) · [从宿舍区回望](NorthSideInside.jpg) | (−7.2, 2.5, −44.7) → (1, 1.1, −9)，39° |
| 北2门 | [铁门及红牌](NorthTwo.jpg) · [从校内回望](NorthTwoInside.jpg) | (−2.1, 1.51, −9.32) → (0, 1.31, 0)，43° |
| 北门 | [原北门细节与夜景](../Portal/UnityChecks.md) | (0.86, 1.69, −13.45) → (0, 1.88, 0)，36.5° |
| 西门 | [分流护栏与岗亭](West.jpg) · [内侧车道](WestInside.jpg) | (5.7, 1.68, −28.3) → (1.58, 1.54, −1)，42° |
| 东1门 | [林荫下的铁门](EastOne.jpg) | (0.4, 1.62, −14.8) → (0.3, 1.45, 0.2)，43° |
| 东门、东2门 | [全景](EastOverview.jpg) · [校名墙](EastWall.jpg) · [东2门](EastTwo.jpg) | (1.2, 2.8, −44.87) → (0.8, 2.15, 0)，52° |
| 南门 | [广场](South.jpg) · [题字与玻璃翼房](SouthDetail.jpg) · [傍晚](SouthDusk.jpg) · [夜间](SouthNight.jpg) | (−10.85, 2.55, −43.2) → (−0.92, 6.32, −3)，46° |

[参考资料、门区坐标和生成步骤](../../../Art/Rebuild/Gates/README.md) · [Blender 源文件](../../../Art/Rebuild/Gates/Perimeter.blend) · [回读检查脚本](../../../Art/Rebuild/Gates/verify.py)

## 几何与游戏通行

- Blender 5.3.0：六个 FBX 重新导入，网格边界与源文件一致，材质映射、门扇碰撞区间、黄色禁停线的沥青底面检查通过。导出三角面数：北2门 11,532，北侧门 35,304，西门 28,372，东1门 20,120，东门组 36,532，南门 45,868。
- Unity 6000.6.11f1，D3D11：用玩家胶囊体（高 1.56 m，半径 0.325 m）及汽车的两个 BoxCollider 检测固定障碍物。双向共 228 次，结果均符合预期。北2门横向每隔 0.25 m 取样，覆盖 X = −6 至 +6 m 的铁门、门柱和两端围栏；北侧门检查四处石球间隙、人行开口及车身阻挡。另覆盖原北门、西门、东1门、东门、东2门、南门和南门至地铁 3 号口步道。此项是几何扫掠，不是高速实车碰撞或长时间驾驶测试。
- 用实际玩家 `CharacterController.Move` 按不超过 0.086 m 的步长推进。北2门由 Z = ±3.2 m 分别向对面移动，最终停在 −0.414 m、+0.414 m。北侧门按 (X,Z) = (2.22,−43) → (2.22,−25) → (3.42,−19) → (3.42,8) 及反向移动，两次均到达终点。
- 小地图的三个北面入口文字均存在。按 `M` 展开后读到北门、北2门（关闭）、北侧门、西门、东1门（关闭）、东门（关闭）、东2门、南门。南门另用 `CycleCampusTime` 切至 18:54 与 20:15，玩家在前广场，现场路灯池正常参与渲染。

## 构建记录

`script recompile_status` 和 `console status`：编译通过、无控制台错误。Pipeline 在记录临时检查脚本的编译统计时出现字符编码警告，检查脚本最终完整执行。临时相机未写入场景；退出 Play Mode，恢复自动更新和后台运行设置，关闭本次批处理编辑器。

仓库根目录执行 `Scripts/Build-Windows.ps1 -VerifyLaunch`。`WindowsBuild.log` 中可查到全部六个 FBX 与对应六个布局文件，`WindowsPlayer-Smoke.log` 确认独立版完成启动。输出目录 `Builds/FeicuiCampus/Windows`。

```text
Build Finished, Result: Success.
Feicui Campus ready 0.11.0 | buildings=48 | exteriorNPCs=26 | graphics=high
```

本次核对的 Unity CLI 本地指南：`common-workflows.md`、`projects-templates.md`、`integration-advanced.md`、`build-run-test.md`、`diagnostics-maintenance.md`。Pipeline 本地参考页：`connectivity.md`、`editor-lifecycle-and-observability.md`、`scripts.md`、`wait.md`、`capture.md`、`runtime.md`、`build-and-compilation.md`。
