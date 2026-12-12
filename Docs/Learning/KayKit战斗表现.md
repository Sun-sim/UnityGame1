# 战斗动画与地牢接线

共享素材 `80d6f79`。主项目集成 `40c8f04`，测试修复 `3e25e23`。技术验收通过，制作人试玩和个人学习待确认。

## 按以下顺序阅读

路径相对于 `Assets/_Game/`。

1. 玩家分支 `feature/player-kaykit-art` · `4076d03`。从 `Scripts/Player/PlayerAttackFeedback.cs` 的 `PlaySwing` 进入 `Scripts/Player/KnightVisual.cs` 的 `PlayAttack`、`Update`、`SetPose`。独立掌握判伤与动画触发的分工，理解按位移推进步态如何避免贴墙空跑。
2. 敌人分支 `feature/enemy-kaykit-art` · `99b0222`。沿 `Scripts/Enemy/EnemyController.cs` 的 `Update` 读到 `Scripts/Enemy/EnemyVisual.cs` 的 `ShowWindup`、`ShowSwing`、`Sample`。理解用同一战斗时钟驱动前摇和动作的原因。能读懂图的创建和释放，按需查询 PlayableGraph API。
3. 场景分支 `feature/room-kaykit-art` · `c4dc3eb`。对照 `Prefabs/Rooms/DungeonRoomVisual.prefab` 阅读 `Tests/Editor/MvpCombatSceneBuilder.cs` 的 `WireDungeon`。独立掌握渲染与碰撞的分离，可委托 AI 装配和批量截图。

DX11 集成实测通过举斧冻结、15 点单次伤害、冲刺躲避、取消、死亡、胜负与卡牌回归。独立卡牌测试首次未显示选牌提示，统一测试输入焦点设置后两组通过。玩家四向步态依据分支日志。近身时斧头部分遮挡，待确认预兆、墙边视野和打击感。
