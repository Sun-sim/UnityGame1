# 苔冠守卫 Boss 重做

Demo 0.3 的 Boss 战斗重做。实现分支为 `feature/boss-rework`，实施基线为 `6a87e59`。本轮只改 Boss 专属脚本、配置、预警材质、Boss Prefab、独立测试和本文档；没有修改共享接口、普通敌人、玩家、卡牌、房间、场景或既有测试。

## 1. 交付摘要

- 原 `DemoEnemyAttack` 的 Boss 模式由 `BossAttackDriver` 取代，`Boss.prefab` 根节点保留 `EnemyController`、`Health`、`CharacterController`，移除旧 `DemoEnemyAttack`。
- 三阶段、六招：枝刃横扫、古树坠击、孢灵扇射、根须冲撞、灵火环潮、三叠枝刃。
- Boss 基础生命 1200；进入战斗房间后按现有 1.15 倍率变为 1380。阶段阈值为 70% 与 35%，按当前生命比例判断，不依赖换算后的固定数值。
- 阶段切换停顿 0.8 秒；期间清空在途攻击与弹幕，Boss 不攻击也不无敌，玩家可以输出。
- 所有招式有地面预警、锁向时机、生效和后摇。方向锁定后不再追踪；Charging 和恢复阶段不主动走位。
- 卡牌时停通过现有 `WorldPause` 与 `EnemyController` 的 Tick 门控冻结；驱动不使用 `Update`。
- 独立测试 `BossReworkCheck` 共 83 项通过、0 项失败（日志见交付说明）；测试场景为 `TravelerDusk`，没有修改 `Demo01`。

## 2. 设计目标

1. 让玩家看清攻击、走位或冲刺躲开，并知道什么时候可以反击。
2. 第一阶段展示基础招式；第二、三阶段通过招式池、组合和频率改变节奏，不用增加伤害和范围制造难度。
3. 近战招式主动接近到合理距离才开始前摇，避免站在射程外空挥。
4. 让卡牌时停在观战、走位和爆发上的价值保持成立；Boss 不因时停丢失状态。
5. 保持延迟、冲刺打断之外的可预期性：不引入卡牌打断、额外易伤或击退抗性。
6. 保留 `EnemyController`、`Health` 旧接口，不破坏正常敌人的运行路径。

## 3. 阶段与选招

| 阶段 | 生命区间 | 可用招式 | 组合攻击 | 招式间休息 | 移速 |
| --- | --- | --- | --- | --- | --- |
| 一 | 100%～70% | 横扫、坠击、扇射 | 无 | 0.90～1.20 秒 | 2.2 |
| 二 | 70%～35% | 第一阶段招式 + 冲撞、三连 | 坠击 → 扇射；冲撞 → 横扫 | 0.80～1.10 秒 | 2.5 |
| 三 | 35%～0% | 第二阶段招式 + 环潮 | 环潮 → 坠击；扇射 → 冲撞 | 0.55～0.80 秒 | 2.9 |

规则：

- 第一阶段按“横扫 → 坠击 → 扇射”循环推进；某招未就绪或距离不满足时跳过并继续查找，不会因玩家拉扯而一直重复同一招。
- 第二、三阶段按与玩家距离、上一招、招式冷却和可用范围评分选招。第一轮会避开上一轮的首招，只有其他招都不可用时才允许重复。
- 组合攻击要在上一招完整结算、且场上己方弹幕清空后才进入下一招，两段之间停顿 0.35～0.45 秒。第二段不满足距离时会放弃整组，不会缩地追打。
- 阶段切换会取消当前招式、预警和弹幕，进入 0.8 秒停顿，再进入新招式池。跨越两个阈值时会按当前阶段顺序切换，不会跳过阶段。
- 释放条件不满足时，Boss 继续走位而不是空挥。Boss 主体不在镜头可见范围时不会新起手；正在进行的招式使用锁定的方向和落点继续结算。

## 4. 招式参数

下表为 `BossConfig` 当前初始值。同一轮攻击只尝试造成一次伤害；三连每一段各自是一轮独立判定。

| 招式 | 预警与判定 | 前摇 / 锁向 | 伤害 | 后摇 | 同招冷却 | 处理方式 |
| --- | --- | --- | --- | --- | --- | --- |
| 枝刃横扫 | 前方 160°、半径 3.0 米扇形 | 0.60 / 0.20 秒 | 18 | 0.70 秒 | 2.6 秒 | 锁向后横向移动或冲刺穿过 |
| 古树坠击 | 半径 2.4 米圆形落点，锁点后固定 | 1.10 / 0.30 秒 | 28 | 1.20 秒 | 4.2 秒 | 前 0.30 秒追踪落点，之后走出圆圈 |
| 孢灵扇射 | 5 发，±44°（总 88°），弹速 8，射程 9.5，弹半径 0.22 | 0.80 / 0.35 秒 | 12 | 0.65 秒 | 3.6 秒 | 锁向后横移出扇面；整轮只结算一次 |
| 根须冲撞 | 宽 1.4 米、长 7.0 米直线；撞墙会提前结束 | 0.85 / 0.45 秒 | 24 | 1.15 秒；撞墙 1.45 秒 | 5.0 秒 | 横移或冲刺穿过；撞障碍后出现强破绽 |
| 灵火环潮 | 3 组 × 3 发，组间距 120°，组内 30°；共 9 发，缺口 60°；1.2 → 7.5 米，弹速 5 | 0.95 / 0.30 秒 | 14 | 0.90 秒 | 6.5 秒 | 站到缺口，或用冲刺穿过一发；整轮只结算一次 |
| 三叠枝刃 | 第 1、2 段 150°/2.9 米，第 3 段 90°/3.1 米 | 0.45、0.40、0.65 秒；锁向 0.15、0.12、0.20 秒 | 14、14、26 | 段间 0.25、0.30 秒；第三段 1.25 秒 | 5.5 秒 | 逐段观察方向；第三段结束后出现强破绽 |

其他固定参数：

- 近战起始距离：横扫 2.75 米，三连 2.65 米；超过 6.5 米不会规划近战，接近超过 2.2 秒或受阻 0.75 秒会放弃并重新走位。
- 冲撞规划距离 2.2～6.8 米；环潮规划距离不超过 7.0 米；扇射不超过 9.5 米。
- 后摇大于等于 0.85 秒时显示金色破绽圈；撞墙和第三段三连显示更强的金色提示。破绽只用于可读性提示，不增加伤害。
- 预警材质：横扫、坠击、三连用暖橙；扇射、环潮用孢绿；冲撞用青蓝；锁向闪光、破绽和转阶段光环用金色。四份材质均由原 `BossSignal` 复制，原材质未改。

## 5. 伤害与公平性约定

- 判定使用锁定方向、锁定落点或发射瞬间的几何位置；命中时不重新追踪玩家。
- 冲刺无敌帧按现有玩家逻辑处理。Boss 自身不提供额外无敌时间；阶段切换也可以被攻击。
- 每一轮横扫、坠击、扇射、冲撞、环潮和三连单段只会尝试一次 `IDamageable.TryApplyDamage`。弹幕命中或撞到环境后会回收，不会在下一帧补一次伤害。
- 在途弹幕未回收时，不会开始下一段组合或新招式。阶段切换、死亡、驱动禁用和 `Clear()` 都会清空弹幕、预警和破绽提示，并重置未完成的连段与冲撞状态。
- 死亡由 `EnemyController.OnDied` 统一通知驱动清理；驱动在自身 `OnDisable` 中也会再次清理。`Clear()` 支持重复调用。
- 所有计时基于 `EnemyController` 传入的缩放时间；时停与命中顿帧期间 Boss 状态、攻击计时、预警和弹幕位置都不推进。

## 6. 初始数值与时长目标

- Boss 基础生命 1200；房间倍率后 1380；阶段切换点为生命比例 70% 和 35%。
- 初始目标战斗时长 45～75 秒，三阶段分别承担教学、变化和收尾。该时长是设计目标，本轮未用完整实机流程测量。
- 每阶段只改变招式池、组合和频率，不提高已保留招式的伤害与范围。阶段三比阶段二更难，主要因为环潮加入、组合变多和休息变短。

## 7. 实现结构

- `Assets/_Game/Scripts/Enemy/Boss/BossAttackKind.cs`：六种招式枚举。
- `Assets/_Game/Scripts/Enemy/Boss/BossConfig.cs`：初始参数与可调项。阶段阈值、招式时间、伤害、范围、弹幕数量和移动间隔集中于此。
- `Assets/_Game/Scripts/Enemy/Boss/BossAttackDriver.cs`：实现 `IEnemyAttackDriver`。负责阶段、状态机、选招、走位、方向锁定、伤害结算和 `Clear()`。入口只有 `Tick` 与 `Clear`，没有 `Update`。
- `Assets/_Game/Scripts/Enemy/Boss/BossTelegraph.cs`：复用一组 `LineRenderer` 绘制扇形、圆形、直线、带缺口环形、锁向闪光、破绽圈和阶段光环。
- `Assets/_Game/Scripts/Enemy/Boss/BossProjectileField.cs`：复用 `BossOrb` 的弹幕池，用物理查询移动和回收；整轮弹幕共享一次结算状态。
- `Assets/_Game/ScriptableObjects/Boss/BossConfig.asset`：Boss 参数资产。
- `Assets/_Game/Art/Boss/BossWarmSignal.mat`、`BossSporeSignal.mat`、`BossTealSignal.mat`、`BossGoldSignal.mat`：预警材质。
- `Assets/_Game/Prefabs/DemoEnemies/Boss.prefab`：保留原根组件，移除 `DemoEnemyAttack`，增加 `BossAttackDriver`，绑定配置、材质、预警与弹幕引用。
- `Assets/_Game/Tests/Editor/BossReworkCheck.cs`：独立自动化测试。
- 临时作者脚本 `BossAssetBuilder` 只用于生成本地资产，交付提交前已删除，避免后续运行覆盖手工调参。

## 8. 自动化验证

### 已实际运行

在 Worktree 内以 Unity 6000.3.30f1 批处理模式运行，强制 Direct3D 11：

```powershell
& 'D:\unity\unity6\Editor\Unity.exe' -batchmode -force-d3d11 `
  -projectPath 'D:\测试\FateRogue\FateRogue-DeepSeek' `
  -logFile 'D:\测试\FateRogue\FateRogue-DeepSeek\Logs\BossReworkCheck6.log' `
  -executeMethod FateRogue.Tests.BossReworkCheck.Run
```

最终结果：83 项通过，0 项失败，`[BossRework] ALL PASSED`。日志位于 `Logs/BossReworkCheck6.log`。测试由独立方法驱动，不改动旧测试。本机启动索引导致批处理 PlayMode 卡在进入播放模式之前；为运行测试，临时关闭了本机被忽略的 `UserSettings/Search.settings` 启动索引，并在测试后恢复了 Unity 自动生成的无关材质脏改动。该项目设置不在提交范围内。

覆盖项：

- `Boss.prefab` 根组件、已移除 `DemoEnemyAttack`、基础生命 1200 与房间倍率后生命 1380。
- 六招的前摇预警和单次伤害：18、28、12、24、14、14/14/26；扇射与环潮同轮不重复结算和弹幕回收。
- 横扫与扇射锁向后横移可躲避且不再追踪；坠击落点锁定后走位可躲避；玩家冲刺无敌帧能穿过横扫。
- 冲撞撞墙的额外后摇、强破绽和未命中判定。
- 70% 与 35% 阶段的进入、招式开放、转阶段清理在途弹幕、0.8 秒内允许玩家输出、第二阶段不开放环潮、第三阶段开放环潮。
- 卡牌射线、时停期间弹幕数量与位置冻结、时间倍率恢复。
- 禁用驱动时清理、Boss 死亡清理碰撞与弹幕、重复 `Clear`、死亡后无延迟补伤。
- 重新进入战斗回到第一阶段并正常结算；第一阶段全新 Boss 的自动选招顺序为“横扫 → 坠击 → 扇射”。

截图位于 `Logs/BossRework/`：`01-横扫预警.png`、`02-坠击预警.png`、`03-扇射预警.png`、`04-扇射弹幕.png`、`05-冲撞预警.png`、`06-环潮预警.png`、`07-环潮弹幕.png`、`08-三连末段预警.png`、`09-撞墙破绽.png`、`10-转阶段.png`。截图是测试运行产物，未提交到源码分支。

### 静态检查结论

- 驱动不使用 `Update`、协程或逐帧 `Instantiate`；预警和弹幕使用复用对象。
- 没有新增公共接口或共享脚本改动；根节点继续满足卡牌射线、房间血量和 Boss 血条的现有查找方式。
- 弹幕和预警只在 `Clear()`、阶段切换、死亡、禁用时隐藏；正常 `OnDisable` 路径没有遗留事件订阅。

### 未验证

- 未在完整 `Demo01` 流程中从第一战打到 Boss；没有使用真实玩家在两个战斗阶段全程走位通关。
- 45～75 秒的目标时长、三阶段在实际玩家配装下的压力和手感没有人工试玩数据。
- 第二、三阶段的组合选招、连续阶段切换、近战接近逻辑只做了代码审查，没有逐条自动化断言；自动化仅验证了第一阶段自动选招。
- 玩家恰好在冲刺无敌帧穿过扇射或环潮时，整轮弹幕被消耗的行为没有单独断言；代码路径是整轮共享一次判定。
- 没有做性能分析，也没有修改或重跑既有 D01/D03/其他完整测试集。
- `Demo01` 与 `TravelerDusk` 的图层、摄像机和房间组合不同；测试使用 `TravelerDusk` 和独立假目标，不等同于完整房间集成验证。

## 9. 已知问题与主程集成注意

- `D03EnemyCheck` 与 `D01RunCheck` 仍有旧 Boss 的重砸、扇射、发射物数量和交替顺序断言，需要主程在集成阶段更新；本轮未改这些测试，也没有为了通过旧断言保留旧行为。
- 普通敌人继续使用 `DemoEnemyAttack`，Boss 仅使用 `BossAttackDriver`。Boss 根节点不要再加第二个攻击驱动，也不要在阶段切换期间禁用 `EnemyController` 或 `Health`，否则卡牌目标与血量查找会失效。
- 仍由房间统一给 Boss 乘以生命倍率；阶段判定使用比例，因此不需要改 `SingleCombatRoom`。Boss Prefab 的 `maxHealth` 1200 是进入房间前的值。
- 预警依赖 Boss 根节点上的 `BossAttackDriver` 材质和 `BossConfig` 引用。若合并时 Prefab 冲突，应保留原 `EnemyController`、`Health`、`CharacterController` 以及本分支追加的四个材质、弹幕和预警引用。
- 当前没有音效、Boss 阶段血条标记或独立动画；破绽提示是地面金色圈而非动画。若制作人希望强化，需另开 UI/动画授权任务。
- 本机批处理运行后 Unity 曾自动改动 `Assets/ThirdParty/KayKit/Adventurers/Adventurers.mat`，该改动不属于本任务，已在提交前恢复。换机运行也可能复现类似导入器行为，提交前应检查。

## 10. 学习交接

1. **实际成果**：三阶段六招的苔冠守卫；独立配置、预警与弹幕池；自动化测试和 10 张运行截图；只在授权目录内修改。
2. **关键技术与设计模式**：`IEnemyAttackDriver` 接口注入、显式状态机、缩放时间驱动的 Tick、`ScriptableObject` 数据配置、`LineRenderer` 预警复用、物理查询弹幕池、整轮单次伤害、阶段比例阈值和可重复调用的清理。
3. **源码阅读入口**：
   - `Assets/_Game/Scripts/Enemy/IEnemyAttackDriver.cs`
   - `Assets/_Game/Scripts/Enemy/EnemyController.cs` 的 `Update`、`OnDied`、`CancelAttack`
   - `Assets/_Game/Scripts/Enemy/Boss/BossAttackDriver.cs` 的 `Tick`、`TrySelectAdaptive`、`StartStep`、`TickWindup`、`TickCharging`、`Clear`
   - `Assets/_Game/Scripts/Enemy/Boss/BossConfig.cs`
   - `Assets/_Game/Scripts/Enemy/Boss/BossTelegraph.cs`
   - `Assets/_Game/Scripts/Enemy/Boss/BossProjectileField.cs`
   - `Assets/_Game/Tests/Editor/BossReworkCheck.cs`
4. **设计决策**：Boss 不再复用 `DemoEnemyAttack`，避免把普通敌人的节奏和既有测试绑在一起；阶段只用比例阈值；组合只在上一段完整结束后开始；弹幕整轮共享一次结算以避免多弹片与无敌帧的重复命中；`Clear` 不重置阶段和冷却，保证丢失目标后恢复攻击时不会被无条件重置，而同一次战斗的重新进入测试会创建新实例。
5. **验证与遗留问题**：见第 8、9 节。结论以实际日志为准；未验证项不当作通过项。
6. **Git 定位**：实现分支 `feature/boss-rework`，本文件与实现代码、测试、配置、Prefab 和材质随本次本地提交提交。未合并 `main`，未推送远程。
7. **学习顺序与掌握层级**：

| 顺序 | 知识 | 层级 | 目的 |
| --- | --- | --- | --- |
| 1 | `IDamageable`、`Health` 与 `IEnemyAttackDriver` 的契约 | 独立掌握 | 理解单次伤害、生命状态和驱动生命周期 |
| 2 | `EnemyController` 的 Tick 门控与 `Clear` 调用链 | 理解原理 | 知道时停、死亡和禁用时由谁负责清理 |
| 3 | `BossAttackDriver` 状态机与招式时间轴 | 独立掌握 | 能修改预警、锁向、判定和后摇 |
| 4 | `BossConfig`、阶段阈值与选招评分 | 理解原理 | 能解释为何不同距离和冷却下会选出不同招式 |
| 5 | `BossTelegraph` 与 `BossProjectileField` 的复用 | 能够阅读 | 能定位预警、弹幕和对象回收问题 |
| 6 | `BossReworkCheck` 的强制出招与断言 | 按需查询 | 改招时知道该补哪类验证 |

可自检：如果要新增“扇射之后接横扫”的组合，应该改 `BossConfig`、`TryChooseCombo` 还是状态机？为什么整轮弹幕只结算一次，以及这个选择对无敌帧意味着什么？
