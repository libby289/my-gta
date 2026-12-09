# 奶蛙 · FeicuiCampus NPC

`MilkFrog.blend` 保留用户提供的 `20261129094958_22807c9b.glb` 网格和贴图。源文件内的贴图已打包。模型使用 26 根骨骼，覆盖身体、手臂、腿、脚趾、腹部、眼睛及嘴角。每个顶点使用最多四个骨骼权重。

以公开的奶蛙短视频为动作灵感，在 Blender 中制作了四段关键帧动画。[抖腿舞参考](https://www.bilibili.com/video/BV1tYYL6rEmq/) · [捧腹大笑舞参考](https://www.bilibili.com/video/BV1fC4b6SEsf/)

| Blender 动作 | 游戏表现 |
| --- | --- |
| `Idle` | 呼吸和眨眼 |
| `Walk` | 两个停靠点之间迈步巡游 |
| `Wave` | 玩家靠近时抬手打招呼 |
| `Laugh` | 仰头捧腹笑，交替抬脚抖腿 |

在 Blender 里选中 `MilkFrog_Rig`，通过动作编辑器切换以上四段动作。动画为每秒 30 帧，脚部接触和手掌位置已经烘焙成可编辑的骨骼关键帧。

游戏里的奶蛙在北门外。从默认出生点朝校门走，右侧人行道上可以找到它。走近后按 **E** 播放捧腹抖腿动作。预览图在 [Previews/Rebuild/MilkFrog](../../../Previews/Rebuild/MilkFrog)。

用 Blender 5.3 从原 GLB 重新生成骨骼、动画、材质贴图和 Unity FBX。在仓库根目录运行以下命令，把 `<原始 GLB 路径>` 换成自己的路径。

```powershell
& 'C:/Program Files/Blender Foundation/Blender 5.3/blender.exe' --background --factory-startup --python-exit-code 1 --python 'Art/Rebuild/MilkFrog/build_milk_frog.py' -- '<原始 GLB 路径>' --previews
```
