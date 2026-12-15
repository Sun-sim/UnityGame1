# 学习检查点

[Demo 0.3 学习交接与固定源码链接](Demo03.md) · 入门先学 2 和 4，再学 15～18。

各检查点按模块记录本地实现和 DX11 验证。学习分支只追加学习文档，查看源码请使用主线的对应提交。制作人可以在独立学习对话完成自检后回报。源码路径以 `Assets/_Game/Scripts/` 为起点。

| 检查点 | 源码入口与关键决策 | 开发证据与 Git | 个人学习状态 |
| --- | --- | --- | --- |
| 1. 玩家输入、移动与镜头 | `Player/PlayerController.cs` 的 `Update`、`ReadAimDirection`，以及 `Camera/GameplayCameraFollow.cs` 的 `LateUpdate`。移动、朝向和跟随由各自的更新阶段处理。 | 八方向等速、鼠标朝向与跟随通过 DX11。`feature/player-control` `f24bcf4`，首次集成 `5e72660`。 | 未确认 |
| 2. 伤害、生命与死亡 | `Combat/IDamageable.cs`、`Combat/Health.cs` 的 `TryApplyDamage`。用返回值表达伤害是否生效，以一次死亡事件驱动上层状态。 | 扣血、无效伤害拒绝、死亡只触发一次通过。`feature/combat-foundation` `adc4496`，集成 `d53e035`。 | 未确认 |
| 3. 普攻、闪避与命中反馈 | `Player/PlayerCombat.cs` 的 `TryAttack`、`TryDash`，`Player/PlayerDamageReceiver.cs` 的 `TryApplyDamage`。攻击判定、伤害接受和特效各有触发条件。详见[普攻反馈](普攻反馈.md)。 | 命中、免伤、弧光、闪光与时停回归通过。`feature/player-combat` `77745e4`，特效分支 `codex/player-attack-feedback` `ecf9bcd`，特效集成 `917e036`。 | 未确认 |
| 4. 敌人追踪、前摇与攻击 | `Enemy/EnemyController.cs` 的 `Update`、`ResolveSwing` 和 `CancelAttack`。详见[敌人追踪与攻击交接](敌人追踪与攻击.md)。 | 灰盒前摇 `d875313` 已试玩。攻击锁定 `de3f84d`，集成 `5bf7461`，DX11 验证扇形、停步与追踪恢复。 | 未确认 |
| 5. 单房间胜负与组件接线 | `Rooms/SingleCombatRoom.cs` 的 `OnEnable`、`OnDisable`、`Finish`。房间订阅死亡事件，统一停止交战与操作。 | DX11 验证胜利和失败。`main` `27d8610`，卡牌终局接线 `a7a603f`。 | 未确认 |
| 6. 卡牌数据、容量与一次性消费 | `Data/CardDefinition.cs` 与 `Cards/CardSlots.cs` 的 `TryEquip`、`TryBeginPlay`、`TryConfirmPlay`、`TryCancelPlay`。卡牌配置与运行时卡槽分开，伤害成功后才消费。 | DX11 验证满槽、显示、拒绝无效目标、取消和单次消费。`feature/card-foundation` `76e169e`，集成 `bd6a91b`。 | 未确认 |
| 7. 时停、目标选择与恢复 | `Core/WorldPause.cs` 的 `AcquirePause`、`Handle.Dispose`，以及 `Cards/CardPlayController.cs` 的 `LateUpdate`、`Finish`。暂停句柄管理世界时间，非缩放时间驱动高亮。详见[卡牌时停](MVP-07-卡牌时停.md)。 | DX11 验证取消、目标失效、卸载恢复旧倍率、实际房间卡牌击杀。`feature/card-pause` `84d9767`，集成 `a7a603f`。 | 未确认 |
| 8. [战斗动画与地牢接线](KayKit战斗表现.md) | 建议在 3、4、5、7 后阅读。自检时解释为什么时停期间斧头和卡牌高亮应有不同表现。 | 集成 `40c8f04`，测试修复 `3e25e23`。技术回归通过，待试玩。 | 未确认 |
| 9. [三敌房间与清场判定](三敌房间与清场判定.md) | 在检查点 2、4、5 后学习。为什么房间恢复启用时需要重算存活数？ | `feature/multi-enemy-room` 的 `39d582a`。DX11 回归通过，待试玩。 | 未确认 |
| 10. [追踪时的敌人分离](群战与选牌.md) | 接 4、9。区分面朝方向和实际移动方向。 | `d740258`，集成 `668fa92`。 | 未确认 |
| 11. [群体普攻击中与反馈](群战与选牌.md) | 接 2、3。区分碰撞体数量与实际受伤目标数量。 | 专项测试 `1d69c2f`，集成 `668fa92`。 | 未确认 |
| 12. [群战中的单体选牌](群战与选牌.md) | 接 6、7、9。选中和结算时分别检查哪些条件？ | `8f36c04`，集成 `668fa92`。 | 未确认 |

## 推荐学习顺序与自检

1. **当前优先 2 → 4**。先独立掌握伤害的接受与拒绝，再理解前摇开始和伤害结算应各检查什么。自检：敌人开始前摇后，玩家冲出范围或敌人先死亡，分别为什么不应扣血？
2. **然后 1 → 3 → 5**。补齐从输入、命中、免伤到房间终局的调用链。自检：为什么挥空有弧光却没有闪光，谁负责关闭玩家操作？
3. **最后 6 → 7**。先解释出牌的尝试、取消和消费，再理解嵌套暂停、非缩放时间与输入隔离。自检：两个暂停句柄只释放一个时，世界应是什么状态？

| 掌握层级 | 本阶段建议 |
| --- | --- |
| 必须独立掌握 | 输入到行为的基本链路、命中是否生效、卡牌何时消费、敌人结算前的有效性检查。 |
| 理解原理 | Unity 更新顺序、死亡事件与房间生命周期、闪避窗口、暂停句柄与缩放时间。 |
| 能够阅读 | 摄像机跟随、对象接线、HUD 状态同步和表现组件。 |
| 按需查询 | Input System、`CharacterController`、`Physics.Raycast`、`LineRenderer` 的具体 API 与配置。 |
| 可委托 AI | 编写测试驱动、日志检查、临时材质和场景装配脚本。自己核对验收条件和运行证据。 |

## 后续检查点

13. [森林遗迹的场景装配](森林遗迹和动作基础.md) · `f96c0bf`。视觉验收待确认，学习未确认。
14. [动作配置、输入与暂停](森林遗迹和动作基础.md) · `3efc41e`。基础验证通过，实际动作接入待验证，学习未确认。

15. [连击判伤与命中表现](Demo03.md) · f52017d，学习未确认。
16. [时停出牌和独立演出](Demo03.md) · 13ce943，学习未确认。
17. [十战流程、奖励和构筑](Demo03.md) · 52cec7d，学习未确认。
18. [首领攻击驱动与阶段切换](Demo03.md) · 77d5fbe，学习未确认。
