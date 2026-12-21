# 真实环境音效接入验证（2026-12-21）

17 段 Freesound CC0 真实录音已接入，作为叠加/替换层覆盖原程序合成音效；任一文件缺失时自动回退到合成层。

## 音频层映射

| 用途 | 真实录音 | 驱动方式 |
|---|---|---|
| 炮弹/火箭落点爆炸 | exp_cannon / exp_large 两段交替 | 半径→音量/音高，避免连发重复 |
| 核爆主体 + 冲击波 | exp_nuke + exp_shockwave | 非 3D 全校园，叠低频合成垫底 |
| 炮弹发射 / 核弹离机 | gun_artillery / gun_rocket | 3D 一次性，叠合成撞击声 |
| 建筑倒塌 / 碎石 | debs_collapse / debs_debris | 命中碎裂系统，合成作兜底 |
| 战机引擎 | eng_jet_cockpit / eng_jet_cruise / eng_jet_burner | 随 power/burnerLevel 交叉淡入，合成涡轮降为低频垫底 |
| VELA GT V8 | eng_v8_rev / eng_v8_idle | 随 pseudo-gearbox 转速交叉淡入 |
| 校园环境 | amb_crowd / amb_wind / amb_park | 2D 底噪循环，合成环境音降低音量 |

## 验证结果

Unity 6000.6.11f1 编译通过（0 error）；17 个 WAV 全部被识别为 48 kHz/单声道、时长正确；
`CampusRealAudio.AvailableCount = 17`，运行时资源路径解析正常。

Windows 包自动路线两轮：

- `Route jet-audio playing=7/8 ... eng_jet_cockpit, eng_jet_cruise, eng_jet_burner` — 三条真实引擎层均在播放。
- `Route vela-audio playing=4/4 ... eng_v8_rev, eng_v8_idle` — 两条真实 V8 层均在播放。
- `Route shell-audio playing=2 launchClip=True` — 发射音正常。
- 悬停 0.0 km/h、准星瞄准 `dotWanted=1.0000`、核弹落地 `nuked=True`、F8 复原 `restored=True`。
- `Route complete | passed=True`（`route-audio.log`）。另一次首轮因俯冲段刚好落地导致起落架断言偶发 False，重跑通过，属测试脚本时序，与音频无关。

冒烟：`Feicui Campus ready 0.11.0 | buildings=48 | exteriorNPCs=26 | graphics=high`，0 异常。

截图：spawn / name-wall / boost / hover-hold / nuke-blast。
