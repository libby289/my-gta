# P1 收尾修复验证（0.11.0）

针对三项已知小问题的定点修复，Windows 包 2026-12-21 12:48 重建并切到 `Builds/FeicuiCampus/Windows/`。

## 修复内容与断言

1. **平民核弹后不复活**：`CampusDestructionManager.ResetAll` 现在遍历所有 `CampusNpc` / `CampusMilkFrog`，对被击倒或处于冲击物理中的个体调用 `ResetFromBlast()`——取消击飞物理、恢复满血、清除冲击标志。仍站立/unhurt 的平民不受影响，交谈与日程照常。路线断言：核弹击倒 `civiliansDown=26`，按 F8 后 `26->0`。

2. **起落架断言偶发 False**：俯冲段可能把飞机带到 14 m 起落架展开阈值内，导致 cockpit 采样的 `retracted` 偶发为假（游戏行为本身正确）。路线在 cockpit 采样前把飞机垫高到安全高度（与悬停测试同一手段，只重定位、不改操控）。连续两次路线均 `retracted=True`。

3. **玻璃破碎音未接入**：`debs_glass`（CC0，已转码）此前下载但闲置。`CampusRubbleRuntime` 新增独立 3D 音源，短促击打产生玻璃碎片时叠加真实玻璃破碎声（音量随碎片数、距离衰减），不占用原碎石/倒塌音源池；F8 复原时一并静音。

## 验证

- Unity 编译 0 error；许可证 404 为既有授权后台噪声，不影响构建。
- 自动路线连续两次 `passed=True`，0 异常：`flight ... retracted=True`、`civiliansDown 26->0`、`nuked/restored=True`、悬停 0 km/h、瞄准 `dotWanted=1.0000`、切弹 Q=核弹。
- 截图：`flight-pad`（垫高后空中状态）、`cockpit`、`nuke-blast`、`spawn`；完整日志见 `route-p1.log`。
