# 翡翠湖校区地标外观

在仓库根目录用 Blender 5.3 运行以下命令。构建会覆盖本目录的两份 blend 和 Architecture 里的两份 FBX。手工修改 blend 前请另存副本。构建仅导入原 Architecture 的几何、字体和材质函数，不写材质、贴图或 meta。全校旧生成器也会导出同名文件，如重新生成整校，请最后运行本脚本。

```powershell
$blender = 'C:/Program Files/Blender Foundation/Blender 5.3/blender.exe'
& $blender -b --factory-startup --python-exit-code 1 -P Art/Rebuild/Signature/build_signature.py
& $blender -b --factory-startup --python-exit-code 1 -P Art/Rebuild/Signature/verify_signature.py -- --render
```

`build_signature.py` 可追加 `-- science` 或 `-- library` 单独生成。验证不带 `-- --render` 时只回读并更新 `verification.json`。预览按现有材质名还原 Blender 着色器，地面与灯光仅用于检查。游戏运行时生成的玻璃门、坡道和前室不会出现在预览中。

| 地标 | Unity 中心 XZ / yaw | 主体宽深高 m | 门槛局部 Z / 高度 m |
| --- | --- | --- | --- |
| 科教楼 | (168,210) / 0° | 192 × 55 × 72.85 | -27.75 / 0.56 |
| 图书馆 | (-164,-139) / -90° | 128 × 126 × 约 24 | -62.4 / 1.20 |

Blender 按 X 横向、Y 进深、Z 高度建模，主入口朝 -Y，导入后对应 Unity 局部 -Z。根节点未烘焙场地位姿。科教楼门廊外伸 3.03 m，中央让出 3.2 m 坡道。图书馆梯段外伸约 6.2 m，8 级各 0.15 m，高塔顶层圆盘 46.54 m，含天线 67.26 m。塔高、窗格、屋顶设备和未见部分按照片估算。图书馆后侧凹口与科教楼连廊按外观制作，Unity 端在 CampusArchitecture 与 CampusLandmarkExteriors 中处理双塔凹入区、图书馆弧形外墙及入口碰撞。两处主入口均已通过 [角色步行进出测试](../../../Previews/Survey/PlayMode.txt)。

## 参考

- `Art/Rebuild/Site/osm_feicui_reference.geojson`，科教楼 way/324750786，图书馆 way/324750777。图书馆保留弧岸、折入内院和西侧两翼，调整入口适配固定朝向。[© OpenStreetMap contributors](https://www.openstreetmap.org/copyright)，[ODbL 1.0](https://opendatacommons.org/licenses/odbl/1-0/)。
- [校区照片](https://fchzhb.hfut.edu.cn/2200/) 和 `FeicuiCampus/Logs/Survey/intro5.jpg`、`intro8.jpg`、`intro15.jpg`。参考塔身玻璃带、外挑舱、圆盘、桅杆及临湖曲面窗。`photos.txt` 第 21、22 行的 Wikimedia Commons 图书馆照片补充门廊、石材、圆柱和桁架细节。
- [总务部竣工验收照片](https://zwb.hfut.edu.cn/info/1028/2215.htm) 与 [校新闻网搬迁报道](https://news.hfut.edu.cn/info/1011/13769.htm)。参考双塔、镂空塔冠、两侧副楼与连廊，按地上 19 层和北门正面照片估算：底部两层 6.85 m，其余 17 层按 3.55 m 排窗，塔冠高 5.65 m。非实测高度。照片未写入模型。
