# Demo 0.3 学习交接

[固定源码快照](https://github.com/Sun-sim/UnityGame1/tree/eb4b564977ce63062e4be0ed4f08926799511ced/Assets/_Game/Scripts) · [自动化测试](https://github.com/Sun-sim/UnityGame1/tree/eb4b564977ce63062e4be0ed4f08926799511ced/Assets/_Game/Tests/Editor)

主线集成版本为 `eb4b564`。本页方法和路径对应这一版，源码路径相对于 `Assets/_Game/Scripts/`。新职业、特殊卡槽和两阶段首领属于后续设计。本版仍为三阶段原型。以下学习状态均未确认。

## 开始前

刚开始学 C# 战斗逻辑时，先复盘清单 2 和 4。沿 [Health.TryApplyDamage](https://github.com/Sun-sim/UnityGame1/blob/eb4b564977ce63062e4be0ed4f08926799511ced/Assets/_Game/Scripts/Combat/Health.cs) 追到 EnemyController.OnDied 和 SingleCombatRoom.RefreshSurvivors。先独立解释为什么击杀最后一个敌人能在判伤方法返回前禁用玩家组件。然后按 15、16、17、18 复盘。每次只读一节涉及的文件。

## 15　连击判伤与命中表现

`main` 52cec7d、`demo03/player-feedback` f52017d。前三击基础伤害为 16、18、32，冲刺斩 28。第三击命中后限制冲刺 0.12 秒，允许预输入。

- [Player/PlayerController.cs](https://github.com/Sun-sim/UnityGame1/blob/eb4b564977ce63062e4be0ed4f08926799511ced/Assets/_Game/Scripts/Player/PlayerController.cs) 的 Update 和 LateUpdate → [Player/PlayerCombat.cs](https://github.com/Sun-sim/UnityGame1/blob/eb4b564977ce63062e4be0ed4f08926799511ced/Assets/_Game/Scripts/Player/PlayerCombat.cs) 的 ReadDash、TickCombo、Strike → Player/PlayerAttackFeedback.cs 的 PlaySwing、PlayHit、LateUpdate → Player/Feedback/StrikeMesh.cs 的 Upload、Dispose。
- 挥刀先画轨迹，伤害被接受后才记接触点。特效复用网格，最多画 8 个接触点，不限制判伤。自检时解释为何挥空也有刃光，以及为何不能在最后一击后继续读取已清空的 action。
- 验证入口为 TravelerComboCheck、PlayerFeedbackCheck。重点读挥空、群攻、时停、死亡与重开断言。冲刺残影根据速度和无敌状态推断，贴墙表现待试玩，未做 GPU 或 GC 性能测量。

## 16　时停出牌和独立演出

`demo03/card-effects` 13ce943，验收修复 b2d6e95。先复盘清单 6、7。

- [Cards/CardPlayController.cs](https://github.com/Sun-sim/UnityGame1/blob/eb4b564977ce63062e4be0ed4f08926799511ced/Assets/_Game/Scripts/Cards/CardPlayController.cs) 的 SelectTarget、Finish → Cards/CardSlots.cs 的 TryConfirmPlay、TryCancelPlay → UI/DemoCards/DemoCardHud.cs 的 Impact、Close、Burst。对照 Core/WorldPause.cs 的暂停句柄。
- 世界按缩放时间运行，手牌布局和演出读非缩放时间。消费成功后才播放命中。自检时说明目标失效后谁释放暂停、谁保留卡牌。
- 验证入口为 D04CardCheck、CardEffectsCheck。检查退出时停、空放、末敌死亡和重开。清场可能截断爆发余韵。

## 17　十战流程、奖励和构筑

`main` 2e72b69、6a87e59、52cec7d。第 4 至 9 战有路线选择，第 9 战后休整，十战复用一个场地。

- [Rooms/DemoRun.cs](https://github.com/Sun-sim/UnityGame1/blob/eb4b564977ce63062e4be0ed4f08926799511ced/Assets/_Game/Scripts/Rooms/DemoRun.cs) 的 BeginWave、SpawnPack、Update、Choose → Rooms/SingleCombatRoom.cs 的 RefreshSurvivors、Finish。再读 Rooms/ForestRoute.cs 的 Roll、Lineup 和 Progression/RunBuild.cs 的 Roll、Take、Paired、TakeRandomBonus。
- 房间只管一波存活，流程决定增援和结算。抽选结果独立于界面重绘。自检时解释为何第一波清完仍可操作，第三项强化如何保留联动。
- D01RunCheck 用直接扣血加速流程，保留输入、选牌和末击检查。无法据此判断自然通关耗时。

## 18　首领攻击驱动与阶段切换

`feature/boss-rework` 77d5fbe，集成测试适配 b2d6e95。

- Enemy/EnemyController.cs 的 Update、CancelAttack、OnDied → Enemy/IEnemyAttackDriver.cs → [Enemy/Boss/BossAttackDriver.cs](https://github.com/Sun-sim/UnityGame1/blob/eb4b564977ce63062e4be0ed4f08926799511ced/Assets/_Game/Scripts/Enemy/Boss/BossAttackDriver.cs) 的 Tick、UpdatePhase、TrySelectPhaseOne、TrySelectAdaptive、Clear。再读 Enemy/Boss/BossProjectileField.cs 的 Advance 和 Enemy/Boss/BossTelegraph.cs。
- 统一驱动负责目标与暂停，具体招式负责锁向和回收。基础生命 1200，房间内 1380。自检时解释为何在途弹丸数量与对象池容量不同，死亡时为何需要主动清理。
- BossReworkCheck 覆盖独立招式，D03EnemyCheck 检查真实玩家交互。第二、三阶段完整节奏及自然通关难度待试玩。

## 掌握要求

|层次|内容|
|---|---|
|独立掌握|追踪输入、伤害返回值、死亡事件、卡牌消费及取消，画出调用顺序|
|理解原理|状态机、时间缩放、可重复清理、随机选择和数据配置|
|能够阅读|弹道命中判断、动态网格、手牌布局及演出|
|按需查询|Unity 网格 API、射线参数和编辑器自动化入口|
|可委托 AI|重复测试搭建、截图整理和样板代码，自行核对断言与结果|
