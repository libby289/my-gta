# JadeJet · 4K 可平铺机身与座舱贴图

[翡翠蓝 / 银色 / 玻璃试样](JadeJet.jpg) · [1:1 通道裁片](proof.png) · [平铺和跨边界检修盖](layout.png)

六张 **4096 × 4096、8 位/通道、无预乘** PNG 及各自的 `.png.meta` 位于
`FeicuiCampus/Assets/FeicuiCampus/Resources/JadeJet/Textures/`，运行时资源名为 `JadeJet/Textures/<文件名不含扩展名>`。
白底不含固定涂装、机身编号、太阳高光或环境倒影。预览是读取这些 PNG 做的离线曲面试样，色带与灯光仅用于观察材质，不是游戏或 Blender 截图。

## UV 和用色

- 机身五图共用一套 UV、偏移和重复次数。周期 **4 m × 4 m**（1,024 px/m），长边接缝沿 U。当前 12 m 图集用 `UV0 × (3, 3)`；若输入本身已经是 4 m/周期则直接用，不要再乘 3。无需为每块蒙皮单独烘焙。
- 玻璃独立：整罩 `0–1`，缩放 `(1, 1)`，不沿用机身倍率。另做米制平铺时可按 2 m/周期起调。
- 底色建议用 sRGB `#00819B`（翡翠蓝）和 `#C4D3DB`（银），先解码再与 Albedo 在线性空间相乘。Wear 可用于向裸铝色混合；金属度图已计入露底处的增量。银饰可单独提高金属度、略降光滑度。

| PNG | 采样约定 | 净面参考 / 用法 | Standalone |
| --- | --- | --- | --- |
| `Albedo.png` | RGB sRGB，三色等值 | 中性白约 248/255；保留细缝、局部磨痕、流痕 | BC7 |
| `MetallicSmoothness.png` | 线性 R 金属度、A 光滑度；GB = 0 | 约 0.62 / 0.76，漆面倍率可从 1 开始；粗糙度 = 1 − A | BC7 |
| `Normal.png` | 切线空间 +Y，线性，Unity **NormalMap** | 平面近 `(128,128,255)`；不翻 G，不做高度转换；Unity 用 `UnpackNormal` | BC5 |
| `AO.png` | 线性 **G** | 无遮蔽 = 1；仅作遮蔽，不作为粗糙度 | BC1 / DXT1 |
| `Wear.png` | 线性 **R** | 0 完好，1 露底；独立文件供 Blender 及 Unity 使用 | BC4 |
| `Glass.png` | RGB sRGB 浅冷白；**A 线性清漆反射权重** | RGB 约 `(244,250,252)` 乘座舱色；A 净面约 0.94，实测 167–248/255，擦痕处减弱。**不作透明度** | BC7 |

AO 与 Wear 的源 PNG 将灰度复制到 RGB，导入压缩后请只依赖约定的 G / R。含 Alpha 的两张图均保留输入 Alpha，`alphaIsTransparency = 0`。Blender 中将两图 Alpha Mode 设为 **Channel Packed**；Albedo 和 Glass 选 sRGB，其余 Non-Color。法线接 Tangent Space 的 Normal Map 节点。座舱透明度独立控制。

导入配置：默认与 Standalone 最大边长 4096，Repeat、Mip Maps、三线性、各向异性 8、Read/Write 关闭。PNG 总计约 **14.19 MiB**，不等于显存占用。按上述 BC 格式估算，六图同时驻留最高层约 80 MiB，含全套 mip 约 106.7 MiB；不含引擎开销，未在 Unity 中实测。

## 离线重建

从仓库根目录运行。仅依赖 Python、NumPy、Pillow；本次以 Python 3.12.16、NumPy 2.3.5、Pillow 13.0.0 生成及复验。脚本按自身路径定位目录，无需启动编辑器或访问模型。

```powershell
$tex = 'Art/Rebuild/JadeJet/textures'
python -B "$tex/build_textures.py"     # 只写六张 PNG 与对应 .meta，保留已有 GUID
python -B "$tex/verify.py" --rebuild   # 只读，内存中重建并逐像素比对；省略参数可快速检查
python -B "$tex/preview.py"            # 只写本目录三张预览
```

若默认 Python 没有依赖，也可将 `python -B` 换成 `uv run --no-project --python 3.12 --with numpy==2.3.5 --with pillow==13.0.0 python -B`。生成不依赖外部图片、字体或随机下载；预览的文字使用系统字体，缺失时回退。

`skin.py` 定义原创分板线、圆角检修盖、沉头紧固件、锁扣以及局部擦痕。轮廓、磨损和污迹按周期坐标绘制，法线在边界使用另一侧的相邻高度样本。微细变化主要放在光滑度，避免整面逐像素白噪声。`build_textures.py` 分带生成各通道和导入设置。

`verify.py` 检查 PNG 完整性、尺寸、通道、法线凹凸方向和长度、两轴接缝、跨边界盖板、缩小效果、导入设置及项目 Assets 下的 GUID 冲突。边界是相邻采样而非复制首尾行。此次逐像素复验通过；在 128 × 128 的盒式缩小中，Albedo 均值 246.26、标准差 5.16（8 位值），原图 Wear ≥ 0.5 的区域约 0.166%。这些是离线源图检查，不包含 Unity 编码后的 BC 误差。
