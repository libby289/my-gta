# 翡翠湖校区 · PC 光影与画质

适用 Unity 6000.6.11f1、URP 和 Core 17.6.0，线性颜色空间。游戏场景是 `Assets/FeicuiCampus/Scenes/FeicuiCampus.unity`。

## 接入

`FeicuiCampus` 命名空间内，同一程序集可直接调用。输入和提示由游戏控制。每次按键只调用一次，读取状态时只访问属性。

```csharp
CampusRuntimeVisualQuality.Toggle();
bool high = CampusRuntimeVisualQuality.High;
```

默认高档。可用 `-feicui-quality=balanced` 或 `-feicui-quality=high` 指定启动档位。切换只保留在本次运行期间，场景重载沿用当前档位。旧脚本的常驻对象、公开预设方法和 PlayerPrefs 读写已移除。

`CampusLighting(parent, camera, water, lamp, pane)` 在校园根节点下创建一盏主光。主光对象同时挂载画质组件和一个全局 Volume，用传入的游戏相机和私有运行时 Profile。无需再挂组件。保留 `CampusLighting.Toggle()`、`Period`、`TimeLabel` 和 `CampusLakeReflection.Create(outside, view, water)`。

## 两档的差异

| 项目 | 高 | 均衡 |
| --- | --- | --- |
| 主相机抗锯齿 | TAA Very High，历史权重 0.79，锐化 0.23 | SMAA Medium |
| 主光软阴影过滤 | High | Medium |
| 主相机不透明颜色拷贝 | 跟随 PC 管线 | 关闭 |
| Bloom | Gaussian，半尺寸，最多 6 级 | Dual，四分之一尺寸，最多 4 级 |
| 四种铺装 | 光滑度随石粒、接缝和磨损变化 | 沿用原材质的固定光滑度 |
| 室外空气散射 | 午后、蓝调 | 关闭 |
| 湿铺装屏幕空间反射 | 蓝调、夜间 | 关闭 |
| 室内窗光 | 可见楼层有窗时，午后及蓝调使用两盏投影灯 | 保留漫射玻璃，不投影 |
| 镜面目标 | 主视口宽高各 1/2，上限 1152 × 720 | 各 1/3，上限 672 × 420 |
| 镜面刷新预算 | 移动 24 Hz，静止 4 Hz | 移动 12 Hz，静止 2 Hz |
| 镜面范围 | 最近可见水面格心 38–80 米渐隐，剔除远面 460 米 | 25–54 米渐隐，远面 310 米 |

这些频率是调度目标，受帧率限制。大幅转向、传送、切档或光照方向改变可提前刷新。高档在 MSAA、相机堆叠或动态分辨率与当前 TAA 前提冲突时回退到 SMAA High。主相机以项目当前的 URP Base 相机为准。

## 光照与材质

- Windows 的 `QualitySettings.asset` 选择 PC。沿用 `PC_RPAsset` 和 `PC_Renderer` 的 Forward+、HDR、1× 采样、原生分辨率、4096 主光阴影图、138 米四级级联、附加光阴影图集和 SSAO；SSAO 参数在 `PC_Renderer` 中调高为强度 1.6、半径 1.0 m、直接光 0.30（原 0.86 / 0.44 / 0.16）。两档都不在运行时改这些资产、Renderer Feature、全局质量等级或探针刷新策略。
- `CampusMaterials.cs` 的 `SetPeriod` 控制主光方向、三色环境光、线性雾、环境反射、灯具、天空和湖水。画质组件按时段调整曝光、对比度、饱和度、Bloom 与窗光。切档保留当前时段。午后从西侧打光，蓝调时刻保留暖地平线，夜间由反方向的冷光勾边。光照角度与色彩是美术设定。
- `Resources/CampusSky.shader` 采样项目的 `Surfaces/CampusClouds`，压低照片中固定太阳的峰值，再按主光方向生成日月亮区。地平线共用雾色。天空或湖面资源异常会报告错误。
- `CampusSurfaceFinishes.cs` 在 `Start` 时遍历一次校园根节点下的 MeshRenderer，只按确切的源材质引用替换对应槽位。五种 FCX 玻璃和四种道路各共享一份运行时副本。销毁时只还原仍由它持有的槽位。原 FBX、材质、颜色图和法线图保持不变。
- 四张 `Resources/CampusFinish_Road*.png` 是 512² 线性数据图。按原道路颜色与法线的颗粒、接缝和坡度生成，红通道为 0，Alpha 是绝对光滑度。高档使用项目已有的 Lit 变体 `_NORMALMAP` + `_METALLICSPECGLOSSMAP`。若重新生成道路纹理，应同步核对四张遮罩的 UV 对齐。256² 的 `CampusWindowLight.png` 利用现有单窗 UV 表现顶灯、暗窗框和室内漫射，五类玻璃分档点亮。它不改变白天玻璃的底图。
- `PC_RPAsset` 引用的 `SampleSceneProfile` 使用 HQ Bloom 合成。项目会裁剪未用的后处理变体，默认 Profile 中低质量 Bloom 的强度为 0。两档都继承 HQ 合成，均衡档降低模糊开销。

## 画质 P0 增补（2026-12-20，零成本）

- **SSAO**：`PC_Renderer.asset` 的 `ScreenSpaceAmbientOcclusion` 强度 1.6、半径 1.0、直接光 0.30，两档共用。
- **实时反射探针**：`CampusReflectionProbes.cs` 在 `CampusGame.Awake` 的 `CampusSceneryBudget.Bind` 之后创建 8 个 `ReflectionProbe`（北门广场、科教楼西广场、科教楼北广场、图书馆南广场、游客中心广场、东风广场、励人湖东岸、教学区中心），128² HDR、Box Projection、`IndividualFaces` 逐面渲染、`ViaScripting`。首个场景帧后统一 `RenderProbe()`，并通过 `CampusLighting.PeriodChanged` 在每次切换时段后重渲，不产生整帧卡顿。`CampusLighting` 只新增该回调字段。
- **4K 天空**：`Resources/Surfaces/CampusClouds.hdr` 由 2048×1024 换为同源 Poly Haven 4096×2048，`.meta` 上限提到 4096；`CampusSky` 着色器与三时段调色代码不变。
- **后处理**：`CampusRuntimeVisualQuality` 在私有 Volume Profile 追加 `WhiteBalance`、`ShadowsMidtonesHighlights`、`FilmGrain`、`ScreenSpaceLensFlare`，在 `SetPeriod` 按时段调色（午后清爽、蓝调偏暖、夜间冷调并增强光晕），均衡档关闭颗粒与光晕。默认 Volume Profile 已含这些组件，构建裁剪不会剔除变体。
- **2K 贴图**：新目录 `Resources/Rebuild/Textures2K/`（Poly Haven CC0，2K dff + OpenGL 法线，采用与 `Stone_Normal.png` 相同的 Normal Map 导入设置）。北门：`DanxiaPorphyry`←`granite_tile_04`、`DanxiaCalacatta`←`marble_01`、`DanxiaBasalt`←`granite_tile`、`DanxiaAshlar`←`sandstone_blocks_05`、`DanxiaOchre`←`white_plaster_02`、`DanxiaRoad`←已有 `worn_asphalt`（修正其法线 meta）。科教楼：`FCX_TowerStone`←`concrete_wall_007`、`FCX_StoneMid`←`white_plaster_02`、`FCX_GraniteCool`←`granite_tile`、`FCX_Foundation`←`concrete`。全部为铝/石材类非金属，只改 `_BaseMap/_BumpMap/_BumpScale/_Smoothness/_BaseColor`，不引入金属贴图。
- **北门主门楼灯箱**：`CampusGateModels.BuildNorthGate` 把 FBX 中的 `DanxiaOpal` 槽替换为共享 `materials.Lamp`，与侧门同样随 `B` 时段变亮/变暗。截图为自动路线 `-feicui-shots` 产出，归档在 `Previews/QualityP0/`。

## 爆炸与破坏 VFX 增补（2026-12-21，零成本）

- **贴图化烟尘/火球**：`Resources/Vfx/` 新增 4 张 Kenney Particle Pack（CC0）粒子遮罩（`fireball`、`smoke_puff`、`smoke_billow`、`scorch`，白色 RGB + 亮度 alpha）。`CampusDestructionVfx` 的 `Fireball` 用热→橙→灰烬的 `colorOverLifetime` 渐变 + 自发光，`Smoke`/`Dust` 用柔软烟团贴图随机朝向、慢滚与淡出；`MakeMaterial` 修正为真正配置 URP Lit 透明混合（`_SURFACE_TYPE_TRANSPARENT`、`SrcAlpha/OneMinusSrcAlpha`、`_ZWrite=0`、`_Cull=Off`、`_EMISSION` 关键字），原实现只改了 `_Surface` 数值并没有启用透明混合。
- **双层冲击波 + 烟雾壳**：`CampusRocketVfx.DrawExplosion` 在原快环基础上加入 1.0 s 慢速贴地尘环，以及 0.55 s 内沿半球扩散的 12 个烟团壳，复用现有 `RocketFXBatch`（`Shape.Ring/Smoke`），容量不变。
- **焦痕**：`CreateSurfaceDamage` 使用 `scorch` 贴图 + 暖黑棕着色，`SurfaceDamageFade` 指数淡出；炮弹/火箭在地面或建筑表面爆炸（`y > WaterHeight + 0.12`）时生成 1.3–4.2 m 焦痕，水面不生成。原有 `CreateSurfaceDamage` 此前没有调用者。
- **刚体碎块**：新增 `CampusBlastDebris.cs`，复用 `CampusRubble.Masonry.Fragment` 的断片网格，每次爆炸在爆点附近抛出 7–12 块带 `BoxCollider + Rigidbody` 的碎块（初速沿法线/径向、随机角速度、3.2–4.8 s 后收缩消失），全局上限 28 块；`CreateBlast`（核弹、建筑复原特效）与两种弹体起爆处调用。
- **材质回收**：`CampusDestructionVfx` 为每次爆炸创建的运行时材质挂 `RuntimeMaterialCleanup`，特效对象销毁时一并释放，持续轰炸不再累积孤立材质。
- 截图（自动路线 `-feicui-shots`）：`Previews/VfxUpgrade/01-shell-burst.jpg`（炮弹命中瞬间：火球、双冲击环、火花、飞溅碎块）、`02-ember-burst.jpg`（余烬与烟团）、`03-settled-dust.jpg`（落定后的烟尘与瓦砾）。

### VFX 第二梯队（2026-12-21 续）

- **镜头震动**：新增 `Scripts/Combat/CampusCameraShake.cs`（`[DefaultExecutionOrder(320)]`，全局单例，`ShakeAt(origin, strength, radius, duration)` 按距离平滑衰减）。在每帧相机 rig 更新之后叠加位移/旋转抖动，下一帧或销毁时精确撤销自身增量，不会漂移；`CampusNukeVfx` 移除自己原有的震动代码改为调用 `ShakeAt(point, 1f, 700f, 3f)`，炮弹 `ShakeAt(point, .55f, 34f, .7f)`、火箭 `ShakeAt(point, .5f, 30f, .65f)`。强震进行中不会被弱震打断。
- **RocketFX 烟团贴图遮罩**：`Resources/RocketFX.shader` 新增 `_SmokeAtlas`（默认白）与 `TEXCOORD4` 精灵坐标，`RocketFXBatch` 构造时载入 `Resources/Vfx/smoke_puff`；`Billow` 中把贴图 alpha 的云团轮廓以 62% 权重混入程序化密度，烟团/火球/蘑菇云全部受益，贴图缺失时自动退化为原程序化效果。
- **核爆细化**：`CampusNukeVfx.DrawPlume` 新增尾随的 Mach-stem 亮环（0.12–1.45 s）、沿烟柱上升的冷凝环（0.55–3.2 s，水平环）、以及 14 团贴地 Base surge 尘团（0–1.9 s）。批处理用量约 93/192 quad。
- 截图：`Previews/VfxUpgrade/04-burst-smoke-mask.jpg`、`05-settled-dust.jpg`、`06-ember-ring.jpg`。

### VFX 第二梯队（2026-12-21 续）

- **镜头震动**：新增 `Scripts/Combat/CampusCameraShake.cs`（`[DefaultExecutionOrder(320)]`，全局单例，`ShakeAt(origin, strength, radius, duration)` 按距离平滑衰减）。在每帧相机 rig 更新之后叠加位移/旋转抖动，下一帧或销毁时精确撤销自身增量，不会漂移；`CampusNukeVfx` 移除自己原有的震动代码改为调用 `ShakeAt(point, 1f, 700f, 3f)`，炮弹 `ShakeAt(point, .55f, 34f, .7f)`、火箭 `ShakeAt(point, .5f, 30f, .65f)`。强震进行中不会被弱震打断。
- **RocketFX 烟团贴图遮罩**：`Resources/RocketFX.shader` 新增 `_SmokeAtlas`（默认白）与 `TEXCOORD4` 精灵坐标，`RocketFXBatch` 构造时载入 `Resources/Vfx/smoke_puff`；`Billow` 中把贴图 alpha 的云团轮廓以 62% 权重混入程序化密度，烟团/火球/蘑菇云全部受益，贴图缺失时自动退化为原程序化效果。
- **核爆细化**：`CampusNukeVfx.DrawPlume` 新增尾随的 Mach-stem 亮环（0.12–1.45 s）、沿烟柱上升的冷凝环（0.55–3.2 s，水平环）、以及 14 团贴地 Base surge 尘团（0–1.9 s）。批处理用量约 93/192 quad。
- 截图：`Previews/VfxUpgrade/04-burst-smoke-mask.jpg`、`05-settled-dust.jpg`、`06-ember-ring.jpg`。

## 爆炸与破坏 VFX 增补（2026-12-21，零成本）

- **贴图化烟尘/火球**：`Resources/Vfx/` 新增 4 张 Kenney Particle Pack（CC0）粒子遮罩（`fireball`、`smoke_puff`、`smoke_billow`、`scorch`，白色 RGB + 亮度 alpha）。`CampusDestructionVfx` 的 `Fireball` 用热→橙→灰烬的 `colorOverLifetime` 渐变 + 自发光，`Smoke`/`Dust` 用柔软烟团贴图随机朝向、慢滚与淡出；`MakeMaterial` 修正为真正配置 URP Lit 透明混合（`_SURFACE_TYPE_TRANSPARENT`、`SrcAlpha/OneMinusSrcAlpha`、`_ZWrite=0`、`_Cull=Off`、`_EMISSION` 关键字），原实现只改了 `_Surface` 数值并没有启用透明混合。
- **双层冲击波 + 烟雾壳**：`CampusRocketVfx.DrawExplosion` 在原快环基础上加入 1.0 s 慢速贴地尘环，以及 0.55 s 内沿半球扩散的 12 个烟团壳，复用现有 `RocketFXBatch`（`Shape.Ring/Smoke`），容量不变。
- **焦痕**：`CreateSurfaceDamage` 使用 `scorch` 贴图 + 暖黑棕着色，`SurfaceDamageFade` 指数淡出；炮弹/火箭在地面或建筑表面爆炸（`y > WaterHeight + 0.12`）时生成 1.3–4.2 m 焦痕，水面不生成。原有 `CreateSurfaceDamage` 此前没有调用者。
- **刚体碎块**：新增 `CampusBlastDebris.cs`，复用 `CampusRubble.Masonry.Fragment` 的断片网格，每次爆炸在爆点附近抛出 7–12 块带 `BoxCollider + Rigidbody` 的碎块（初速沿法线/径向、随机角速度、3.2–4.8 s 后收缩消失），全局上限 28 块；`CreateBlast`（核弹、建筑复原特效）与两种弹体起爆处调用。
- **材质回收**：`CampusDestructionVfx` 为每次爆炸创建的运行时材质挂 `RuntimeMaterialCleanup`，特效对象销毁时一并释放，持续轰炸不再累积孤立材质。
- 截图（自动路线 `-feicui-shots`）：`Previews/VfxUpgrade/01-shell-burst.jpg`（炮弹命中瞬间：火球、双冲击环、火花、飞溅碎块）、`02-ember-burst.jpg`（余烬与烟团）、`03-settled-dust.jpg`（落定后的烟尘与瓦砾）。

## 天气反馈增补（2026-12-21）

- 新增 `CampusWeatherFeedback.cs`，只负责视觉层，不创建碰撞体、不修改玩家/NPC/车辆/破坏规则，也不占用现有键位。
- 可用命令行参数确定性验证三种状态：`-feicui-weather=clear`、`-feicui-weather=after-rain`、`-feicui-weather=rain`。默认仍为晴天，保证原有自由漫游表现不变。
- `after-rain` 复用现有 `CampusAirLight` 的局部湿地面 SSR，并以缓慢衰减的湿度参数驱动；`rain` 在主相机附近生成有上限的斜向雨线粒子，室内自动停止，均衡档降低雨线密度。
- 雨后/降雨的湿路面反射仅在高画质室外启用，仍受原有 39 m 距离、路面高度和屏幕边缘限制；不会把整屏覆盖成高光。
- 自动路线会记录 `Route weather state=...`，可用 `-feicui-verify -feicui-route -feicui-shots -feicui-weather=rain` 生成可复现的雨景截图。

## 室外与室内分流

- `CampusAirLight.cs` 在高档且主相机位于室外时按时段加入两个 RenderGraph Pass。天空之后在观察射线上取 10 个主光阴影样点，表现树荫与建筑遮光。透明物之前读取 URP 不透明色和深度，使用 16 步屏幕空间射线和 3 次交点细化表现湿铺装。限距 39 m，地面高度筛选为 14–96 mm，仅对近水平面生效。屏幕边缘、遮挡和无交点处退回雾色近似。湿斑随世界坐标固定，不代表动态下雨、光追或完整材质分类。
- `CampusLiving.shader` 分别由奶蛙皮肤和校园植被材质引用，强化角色轮廓光、眼部高光和树叶背光。`CampusSky.shader` 处理暖色云层、月光与星点。`CampusStreetlights` 按玩家位置复用附近灯源，双子楼檐下也使用这个灯池。
- `CampusLighting.SetInterior` 随进出切换。`CampusInterior.WindowBank` 从相机所在楼层选择有窗的投影位置。窗框遮罩在运行时生成，夜间或无窗楼层停用。`CampusDaylight.png` 是由本项目树冠画面制成的低频磨砂透光贴图，不是窗外实时视图。
- [实机截图与验证方法](../../../../../../Previews/Cinema/README.md)。

## 励人湖

`CampusLakeReflection.cs` 用岸线生成保守的 12 米方格，按主相机视锥、水面高度和距离决定是否渲染。检测不包含建筑遮挡。镜像相机关闭自动渲染，排除第 4 层 Water 与第 5 层 UI，不请求后处理、阴影或深度和颜色拷贝。Renderer Feature 仍由 PC 管线管理。

复用 URP `SingleCameraRequest`。镜面略放宽视野，斜近裁剪剔除水下物体，原透视视锥限制远距剔除。优先用无 Alpha 的 32 位浮点 HDR 格式，设备不支持时用 ARGBHalf。现有 `LakeWater.shader` 采样 LOD 0.55–1.35，只需三级 mip。失去可见性时反射权重归零，闲置约 3 秒释放，进室内禁用时直接释放。提交失败会恢复剔除方向和渲染目标，原异常继续上报。

## 集成验证建议

1. 在 Game 视图确认校园下只有一套主光和全局 Volume。用 B 轮换午后、傍晚、夜间，每个时段按两次 F6，检查时钟、亮窗、雾和水色保持一致。重载场景后再次切换。
2. 低角度观察铺装、栏杆、窗框和树叶，边跑动边转镜头，对比高档的拖影、均衡档的闪烁和两档的阴影接触。检查原材质、管线资产和 Profile 没有出现编辑器脏标记。
3. 在西岸面向湖心、背向湖面、靠近水线、游泳、进入室内再返回，切换全屏或改变长宽比。用桥墩和岸线核对上下方向、裁剪漏光、边缘拉伸、旧帧残留与反射反馈。
4. 在相同机位和分辨率下用 Frame Debugger 和 Profiler 比较镜像提交、Bloom、运动向量、GPU 时间、GC 和 RenderTexture 数量。确认 Console 无 Shader、RenderGraph 或渲染请求错误。在 Windows 包再核对 Bloom、玻璃发光和路面高光，排查变体裁剪。

依据包括 Unity 6000.6 手册的 `add-post-processing.html`、`Volumes.html`、`set-up-a-volume.html`、`Volume-Profile.html`、`VolumeOverrides.html`、`volume-component-reference.html` 和 Bloom、Color Adjustments、Tonemapping、Vignette 参考页。本机 17.6 包核对了 `TemporalAA.cs`、`UniversalAdditionalCameraData.cs`、`UniversalAdditionalLightData.cs`、`UniversalRenderPipeline.cs`、`BloomPostProcessPass.cs`、`ShaderBuildPreprocessor.cs`、`Volume.cs`、`VolumeProfile.cs`、`LitInput.hlsl` 和 `Common.hlsl`。
