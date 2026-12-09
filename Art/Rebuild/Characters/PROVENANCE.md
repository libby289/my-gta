# 角色来源与制作

`Campus_Characters.blend` 包含 Courier（玩家）、Studio、Field、Track 四个虚构角色设计。服装、发型、背包、肩带、眼镜、鞋和角色配色在项目里制作。游戏为 NPC 组合不同服装色和背包配置。角色的脸形来自基础网格、多组形变及项目内调整。校园照片用于环境和通用服饰观感参考。

`Sources/MakeHuman/` 中的 `base.obj`、眼球 `high-poly.obj` 和映射文件，以及 `*.target` 来自 MakeHuman Community。所用副本与上游树 `a8bc2d54ff0ac92e78ff71431b1023eda42bf482` 中的相应文件内容一致，比较时归一了行尾。相关资产使用 CC0 1.0，随源文件附有 [LICENSE.ASSETS.md](Sources/MakeHuman/LICENSE.ASSETS.md)。[MakeHuman Community 源仓库](https://github.com/makehumancommunity/makehuman)

`build_characters.py` 装配角色、蒙皮、细节和主材质并导出 Unity FBX。`anatomy.py` 负责脸、手、眼睛与发型，`wardrobe.py` 负责服装。每个角色拥有 LOD0、LOD1 两级网格。Unity 由 `CampusCharacterVisual` 根据已有角色状态驱动骨架与外观变体，站立、行走、奔跑、跳跃、游泳和骑行动作沿用游戏控制器。

成组、特写、服装与手部截图见 [Previews/Rebuild/Characters](../../../Previews/Rebuild/Characters)。
