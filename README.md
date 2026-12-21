# Feicui Campus · 翡翠湖漫游

使用 Unity **6000.6.11f1** 打开 `FeicuiCampus/`。主场景位于 `FeicuiCampus/Assets/FeicuiCampus/Scenes/FeicuiCampus.unity`。

| 目录 | 内容 |
| --- | --- |
| `FeicuiCampus/` | Unity 工程、脚本、场景和游戏资源 |
| `Art/VELA_GT/` | VELA GT 的 Blender 源文件，带车门和车轮绑定的文件为 `VELA_GT_Rigged.blend` |
| `Art/Rebuild/` | 本轮校园重建的可编辑 Blender 源文件和导出脚本 |
| `Previews/Cinema/` | Unity 实时 4K 截图、Blender 离线 4K 成片与本轮通行测试 |
| `Previews/Survey/` | 0.11.0 校园总平面、Unity 运行截图、通行测试和模型细节 |
| `Previews/AudioReal/` | CC0 真实音效接入说明、路线验证日志与截图 |
| `Previews/P1Fix/` | 平民复原、起落架断言稳定与玻璃破碎音接入的验证截图与日志 |
| `Previews/Rebuild/` | 角色、建筑、室内、地标、道路和载具预览 |
| `Scripts/` | 本地构建脚本 |
| `Builds/FeicuiCampus/Windows/` | 最近一次成功的 Windows 游戏包 |

## 北门战机与可破坏场景

从北门进校，在右手边找蓝色双发战机（出生点距座舱约 23 米）。靠近机翼旁的登机点，按 `E` 登机或离机，`V` 切换座舱与跟随视角。地面：`W` 前进加速，`S` 刹车（停住后继续按为倒车），`A / D` 转向，速度足够后按住 `空格` 抬头起飞；空中：`A / D` 左右转向（机身随之倾斜，松开自动回正），`空格` 抬头，`Ctrl` 低头俯冲（只俯冲、不减速），`W` 油门，`S` 减速板（可一路减速到 0，悬停在空中），`Shift` 加力。`Q` 在「炮弹」与「核弹」之间切换，飞行时用鼠标左键或 `B` 开火：炮弹从左右挂点交替射出，直线飞向屏幕准星所指的点（不受重力、不随机头方向）；核弹从机腹自由落体到地面后剧烈爆炸，摧毁全校建筑与植被。引擎声随油门、加力和空速变化（怠速低鸣、加力咆哮、高速风噪），无人时静默；炮弹发射有声，落在任意地点（地面、水面、建筑）都会爆炸作响；核弹离机有解锁声、下落带呼啸；北门旁的 VELA GT 跑车有随换挡起伏的 V8 引擎声和路噪。起落架随离地高度自动收放；飞行范围以校园边界为软墙，撞边后可用 `A / D` 转向离开。

步行按 `5` 选肩扛火箭炮，右键瞄准，左键发射，`R` 补充。建筑按立面网格记录破坏：沿长边约每 16 米一列（最多 8 列）、沿高度约每 12 米一层（最多 4 层），每格独立耐久；命中只损伤所在格，某一列某层被打垮后，该列其上各层随之垮塌，同一层其它列保持不动；北门的「合肥工业大学」题字石墙与东西两侧岗亭各自独立，地面铺装、栏杆等不随建筑倒塌。破口在倒塌前只影响画面。室外按 `F8` 复原校园，不重置校园节进度。地形、道路与室内承重地板保留；场景损坏不写入存档。

- [战机 Blender 工程与导出说明](Art/Rebuild/JadeJet/) · [6 张 4K 材质及重建方法](Art/Rebuild/JadeJet/textures/README.md)
- [北门位置、飞行和破坏截图、Windows 性能实测](Previews/JadeJet/README.md)
- [Windows 完整游戏包构建](Scripts/Build-Windows.ps1)

## 真实环境音效（CC0）

2026-12-21 起，武器/引擎/破坏/环境音在原有程序合成之外叠加了 17 段 Freesound CC0 真实录音：炮弹与核爆、重型火炮与火箭发射、建筑倒塌与碎石、战机座舱/涡扇/加力、V8 怠速与轰油门、校园人群与树叶风噪。真实录音统一转码为 48 kHz/16bit 单声道、按 -18 LUFS 归一化，放在 `FeicuiCampus/Assets/FeicuiCampus/Resources/Audio/Real/`；运行时由 `Scripts/Combat/CampusRealAudio.cs` 加载，缺失任一文件时自动回退到原合成层，不影响玩法。引擎按油门/转速在怠速与轰油门录音间交叉淡入，爆炸用两段真实录音交替避免连发重复。来源与许可逐条登记在 [ThirdPartyAssets.txt](FeicuiCampus/Assets/FeicuiCampus/ThirdPartyAssets.txt)。

## 双子楼通道与实时光影

从北门方向到达翡翠科教楼，沿“教学区”箭头走过北连廊、露天中庭、南连廊和广场，就能到 11、12 号教学楼之间。直行不切场景，向南时右手边的玻璃侧门可以进入科教楼。放大地图 `M` 可见贯通的步道和单独的入口标记。[实机画面与测试](Previews/Cinema/) · [模型和通行尺寸](Art/Rebuild/Signature/README.md)

非飞行状态下，`B` 在午后、蓝调和夜间切换。高画质增加逆光空气散射、傍晚及夜间湿地面反射、玻璃窗投影和角色、植被透光表现。2026-12-20 起追加零成本画质升级：更强接触阴影（SSAO）、北门/科教楼等 8 处实时反射探针（随 `B` 切时段重渲）、4K 天空 HDRI、白平衡/分离色调/胶片颗粒/镜头光晕后处理，以及北门与科教楼主立面的 2K PBR 贴图和北门门楼灯箱的时段联动；爆炸与建筑破坏也换成贴图化烟团/火球（Kenney CC0 粒子贴图）、多层冲击波与烟雾壳、地面焦痕和带物理碰撞的飞溅碎块，爆炸会按距离震屏（核爆最强），见 [VFX 截图](Previews/VfxUpgrade)；见 [P0 截图](Previews/QualityP0) 与 [实时画质说明](FeicuiCampus/Assets/FeicuiCampus/Scripts/World/Visual/README.md)。跑跳按移动速度、转向、起落阶段调整步幅、手臂和身体重心。`F6` 可切换到均衡档。[独立的 Blender 摄影场景](Art/Rebuild/Cinema/README.md)

室内采用自己的高度基准和防坠落范围，避免在地下室内场景中每帧重置角色。环翠路西门已按历史实景调整入口和分流设施，详见[校门资料](Art/Rebuild/Gates/README.md)。

## 翡翠湖校区 0.11.0

[校园总平面](Previews/Survey/CampusPlan.png) · [17 张 Unity 实机截图](Previews/Survey/Unity/) · [通行测试](Previews/Survey/PlayMode.txt) · [地图来源、误差和重新建模步骤](Art/Rebuild/Survey/README.md)

本版把 OSM 校界、校内路网、图书馆南广场、东西步行轴、南湖步行区和西侧翡翠湖的公开轮廓接入同一坐标系。新增的翡翠湖景观区包含水面、湖岸步道、岛屿通行桥和远景植被。工培中心按 OSM 的多翼轮廓重建，院落和入口使用独立碰撞边界。图书馆东门、西北侧门、地铁出口、泳池和桥梁继续使用统一的步行检测。

室外驾驶、步行和游泳共用校园边界与防坠落检查。`V` 切换第一或第三人称，`M` 放大地图，`F1` 查看右下角键鼠指南，`F6` 切换画质，`F11` 切换全屏。高画质默认使用 ACES、TAA、软阴影、屏幕空间环境光遮蔽和湖面反射，DX11 在当前机器上通过启动检查。

地表、湖岸、道路和步道统一在 [CampusSurvey.blend](Art/Rebuild/Survey/CampusSurvey.blend) 中生成。分区模型包括 [校园楼群](Art/Rebuild/Survey/CampusBlocks.blend)、[北门](Art/Rebuild/Portal/DanxiaNorthGate.blend)、[学院及实验楼](Art/Rebuild/Colleges/Colleges.blend)、[体育场](Art/Rebuild/Athletics/CampusAthletics.blend)、[图书馆与科教楼](Art/Rebuild/Signature/)、[东风广场](Art/Rebuild/Survey/Dongfeng.blend)和[城市远景](Art/Rebuild/Survey/District.blend)。

## 其他美术资源及早期建模文件

[可编辑的角色组](Art/Rebuild/Characters/Campus_Characters.blend)、[建筑外观](Art/Rebuild/Architecture/Feicui_Exteriors.blend)、[地形](Art/Rebuild/Site/FeicuiTerrain.blend)、[校园地标](Art/Rebuild/Site/FeicuiLandmarks.blend)、[道路和步道](Art/Rebuild/Roads/Feicui_Road_Surfaces.blend)、[室内家具](Art/Rebuild/Interiors/Campus_Interior_Kit.blend)、[楼梯结构](Art/Rebuild/Interiors/Campus_Interior_Structure.blend)和[新版 VELA GT](Art/Rebuild/Transport/VELA_GT/VELA_GT_Polished.blend) 和 [翡翠湖景观源](Art/Rebuild/JadeLake/)均可在 Blender 5.3 中打开。植被、黑天鹅、场景道具和接驳车、自行车源文件也在 `Art/Rebuild/`。

校方地图、公开照片与 OSM 的使用范围见[校园参考资料](Art/Rebuild/Site/REFERENCES.md)。玩家和室外 NPC 使用统一的奶蛙骨骼角色与动作资源。建筑、湖区和角色的公开资料、推定细节及授权说明见对应的 `Art/Rebuild/` 文档。

## 构建 Windows 版

安装项目对应的 Unity 编辑器和 Unity CLI。然后在仓库根目录的 PowerShell 中运行：

```powershell
.\Scripts\Build-Windows.ps1 -VerifyLaunch
```

脚本先构建到临时目录。构建与启动检查通过后，脚本替换 `Builds/FeicuiCampus/Windows/` 并清理上一份成品。运行游戏时打开该目录里的 `Feicui Campus.exe`，并将它与同目录的运行文件放在一起。构建和启动日志保存在 `FeicuiCampus/Logs/`。

Git 跟踪 Unity 工程、美术源文件、预览图和构建脚本。`Builds/`、Unity 缓存和日志由 `.gitignore` 排除。
