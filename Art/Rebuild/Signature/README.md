# 翡翠湖校区地标外观

在仓库根目录用 Blender 5.3 运行以下命令。构建会覆盖本目录的两份 blend 和 Architecture 里的两份 FBX。手工修改 blend 前请另存副本。构建仅导入原 Architecture 的几何、字体和材质函数，不写材质、贴图或 meta。全校旧生成器也会导出同名文件，如重新生成整校，请最后运行本脚本。

```powershell
$blender = 'C:/Program Files/Blender Foundation/Blender 5.3/blender.exe'
& $blender -b --factory-startup --python-exit-code 1 -P Art/Rebuild/Signature/build_signature.py
& $blender -b --factory-startup --python-exit-code 1 -P Art/Rebuild/Signature/verify_signature.py -- --render
```

`build_signature.py` 可追加 `-- science` 或 `-- library` 单独生成。验证不带 `-- --render` 时只回读并更新 `verification.json`。预览按现有材质名还原 Blender 着色器，地面与灯光仅用于检查。游戏运行时生成的玻璃门、导向牌和前室不会出现在 Blender 预览中。

| 地标 | Unity 中心 XZ / yaw | 主体宽深高 m | 门槛局部 Z / 高度 m |
| --- | --- | --- | --- |
| 科教楼 | (168,210) / 0° | 192 × 55 × 72.85 | -22.0 / 0.078（西侧门，局部 X = -6.25） |
| 图书馆 | (-164,-139) / -90° | 128 × 126 × 约 24 | -62.4 / 1.20 |

Blender 按 X 横向、Y 进深、Z 高度建模，导入后对应 Unity 局部 X、Z、Y。根节点未烘焙场地位姿。图书馆梯段外伸约 6.2 m，8 级各 0.15 m，高塔顶层圆盘 46.54 m，含天线 67.26 m。塔高、窗格、屋顶设备和未见部分按照片估算。

## 双塔之间的底层通道

校园使用者指出北侧应能直接穿过科教楼前往教学区。`science.py` 保留两座塔、裙房和两道上层玻璃连廊，把原来横跨南端的封闭大厅拆成两侧门厅。沿中轴依次是北侧柱廊、露天中庭和南侧架空层。南侧两面墙之间约 12.5 m，地面在同一高程。宽度、标牌、材质及西侧入口布置是游戏设计推定，不是测绘值。

- `build_signature.py -- science` 可仅重建科教楼。`verify_signature.py` 回读实际 FBX，检查 11.8 m 宽、5.2 m 高的模型净空、275 个铺装点与西侧门洞。运行时另有悬挂导向牌，最低下缘距地面约 4.23 m；上述净空检测只针对 FBX，不是车辆限高标识。
- `CampusSciencePassage.cs` 负责分段碰撞、室外照明、导向、接入北侧横路的步道和西侧前室。南侧接 `Survey/plan.py` 的广场。室内门法向朝东，向西进楼（Unity 入口朝向 -90°），返回时保留横向偏移。`CampusGame` 按入口坐标系检测穿门，沿中轴直走不切换场景。若重做模型，需同步入口位置、地坪和碰撞边界。
- [双子楼全景](../../../Previews/Cinema/Unity_Twins.png) · [北侧看教学区](../../../Previews/Cinema/Unity_ScienceNorth.png) · [西侧入口](../../../Previews/Cinema/Unity_Lobby.png) · [Unity 双向通行、全校出入测试](../../../Previews/Cinema/PlayMode.txt)

## 参考

- `Art/Rebuild/Site/osm_feicui_reference.geojson`，科教楼 way/324750786，图书馆 way/324750777。图书馆保留弧岸、折入内院和西侧两翼，调整入口适配固定朝向。[© OpenStreetMap contributors](https://www.openstreetmap.org/copyright)，[ODbL 1.0](https://opendatacommons.org/licenses/odbl/1-0/)。
- [校区照片](https://fchzhb.hfut.edu.cn/2200/) 和 `FeicuiCampus/Logs/Survey/intro5.jpg`、`intro8.jpg`、`intro15.jpg`。参考塔身玻璃带、外挑舱、圆盘、桅杆及临湖曲面窗。`photos.txt` 第 21、22 行的 Wikimedia Commons 图书馆照片补充门廊、石材、圆柱和桁架细节。
- [总务部竣工验收照片](https://zwb.hfut.edu.cn/info/1028/2215.htm) 与 [校新闻网搬迁报道](https://news.hfut.edu.cn/info/1011/13769.htm)。参考双塔、镂空塔冠、两侧副楼与连廊，按地上 19 层和北门正面照片估算：底部两层 6.85 m，其余 17 层按 3.55 m 排窗，塔冠高 5.65 m。非实测高度。照片未写入模型。
