# 玩家打击感 · Demo 0.3

从 [交接规范](README.md) 核对玩家工作树与分支。原有修改 `Assets/Settings/Mobile_RPAsset.asset` 留在原地。先读项目 fr-combat 的 game-feel 相关内容。

## 目标和范围

让玩家在暗林默认镜头下凭动作反馈分辨挥空、命中、回斩、终结和冲刺斩。先读 PlayerCombat.Strike 到 PlayerAttackFeedback.PlaySwing、PlayHit 的调用，沿用现有命中点、顿帧及镜头反馈。用短促的亮核、带方向的碎光和迅速消退的斩痕体现力度。优先黑暗森林中的冷色刃光与少量暖色命中对比，避免常驻炫光、全屏闪白和重复震屏。

仅允许修改下列 Assets/_Game/ 相对路径及配套 .meta，另含自己的交付报告。

- Scripts/Player/PlayerAttackFeedback.cs
- 按需新增 Scripts/Player/Feedback/、Art/PlayerFeedback/ 下的专用文件
- Prefabs/Traveler.prefab 仅作必要视觉引用，优先免改
- Tests/Editor/PlayerFeedbackCheck.cs

不改 PlayerCombat、控制器、判伤、命中时机、攻击数据、冲刺、时停、镜头、角色模型或卡牌。保留旧调用签名。多目标命中控制同时存活的特效数量，避免每帧新建材质。若必须扩展接口，先报告所需签名及原因。

## 验收

- 普攻首击和回斩有方向差异，终结更重，冲刺斩有前进感。挥空无命中火花。群攻反馈不遮敌人预警和卡牌目标。
- 普攻残影、碎光随世界时停冻结，恢复后正常消退。禁用、重开、连续攻击后无残留和异常。
- DX11 运行 TravelerComboCheck、D01RunCheck 以及新增专项验证。提供同镜头下挥空、普通命中和终结的截图或短录屏。说明验证过的连击伤害、资源复用和性能边界。交付时更新 [玩家报告](../AgentReports/PlayerCombat.md)。
