# 翡翠湖漫游 · 4K 画面与通行验证

## Unity 实时画面

![从科教楼中庭向南看教学区](Passage.jpg)

以下 PNG 来自 Unity 6000.6.11f1 的 Play Mode。用游戏主相机在指定机位渲染 3840 × 2160，使用项目高画质、正常光照与后处理，等待至少 20 帧稳定后读回，不显示 HUD。JPG 是本页的缩略图。4K 输出不代表 4K 持续帧率。

| 地点 | 实机截图 |
| --- | --- |
| 翡翠科教楼 | [双塔全景](Unity_Twins.png) · [北端入口](Unity_ScienceNorth.png) · [中庭](Unity_SciencePassage.png) · [西侧门厅](Unity_Lobby.png) · [南广场回望](Unity_ScienceSouth.png) |
| 教学区方向，同一机位 | [午后](Unity_Arcade.png) · [蓝调](Unity_DuskArcade.png) · [夜间](Unity_NightArcade.png) |
| 其他区域 | [励人湖日落](Unity_Sunset.png) · [西门湿地面](Unity_AfterRain.png) · [北门夜景](Unity_Midnight.png) · [图书馆窗光](Unity_Window.png) |
| 角色与载具 | [奶蛙挥手](Unity_Wave.png) · [VELA GT](Unity_GT.png) |

## Blender 离线摄影

[西门](Blender_West.png) · [奶蛙](Blender_Hello.png) · [夜间车辆](Blender_Vela.png) · [源文件和复现命令](../../Art/Rebuild/Cinema/README.md)。三张 16 位 PNG 是 Cycles 摄影场景的输出，不能用来判断游戏内帧率或光照。

## 复查路线

[Unity 运行记录](PlayMode.txt) 中行首是帧号。以下为本轮 Play Mode 检查，使用模拟键鼠和真实角色控制器，行走逻辑按 1/30 秒步进。手动复测可从北门沿校内道路到科教楼，顺着“教学区”箭头直行。面向教学区时右转才会进入科教楼，出楼后可继续直行。

- 沿 `X=168.5` 从 `Z=253` 到 `Z≈94`（11、12 号教学楼之间）再反向测试，第三人称向南、第一人称向北。每趟跑约 159 m，均保持在室外，未触发门厅和防坠落。另在中轴左右 5.5 m 内以 0.5 m 间隔做双向角色胶囊扫掠，46 次均未被静态物体挡住。
- 从通道中心面朝西，在门中线右侧 0.5 m 处步行进入科教楼，返回时 `Z=188.50`，继续走回中庭。全校 48 栋楼共 49 个入口完成进、走、出测试；156 个楼层落脚点检查的是误回收，不代表走完每一层。13 号公寓另走楼梯往返 1–10 层。
- 校门相关 124 次胶囊或车辆包围盒扫掠符合开放／阻挡预期；西门另沿右侧车道步行通过。含驾驶上下车、驾驶视角、骑车、游泳、四个动作槽、跑跳及落地恢复。撞击反应接口测试在 40 km/h 不抛起、53 km/h 抛起并恢复，并非全程驾驶碰撞测试。
- `Scripts/Build-Windows.ps1 -VerifyLaunch` 已成功生成并启动唯一 Windows 游戏包，日志报告 D3D11、48 栋楼、26 个室外 NPC、高画质。构建期间 Unity 许可客户端记录过校验及授权查询 404；本次未阻断打包与启动。详细本地日志位于 `FeicuiCampus/Logs/WindowsBuild.log` 和 `WindowsPlayer-Smoke.log`。

使用的 Unity Pipeline 文档：`build-and-compilation.md`、`scripts.md`、`capture.md`、`editor-lifecycle-and-observability.md`；Unity CLI：`projects-templates.md`、`build-run-test.md`。地理与建模依据见[地标说明](../../Art/Rebuild/Signature/README.md)和[校门说明](../../Art/Rebuild/Gates/README.md)。
