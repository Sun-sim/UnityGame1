# 初步技术架构

使用 Unity GameObject 与 MonoBehaviour 组合。输入使用 Input System，视觉使用 URP。可调配置在有实际数据需求时用 ScriptableObject，运行时血量、卡槽和消耗状态由组件实例管理。

| 模块 | 职责 |
| --- | --- |
| `Core` | 管理房间运行状态与统一时停入口，由主程协调公共契约。 |
| `Player`、`Camera` | 输入、八方向移动、鼠标朝向、冲刺和斜俯视角跟随。 |
| `Combat`、`Enemy` | 攻击命中、伤害、生命和死亡；敌人感知、追踪和攻击节奏。 |
| `Cards`、`UI` | 卡槽、卡牌消费与释放流程；卡槽显示、目标反馈和演出。 |
| `Rooms` | 管理单房间的战斗进入、结束和场景装配。 |
| `Skills`、`Progression`、`Achievements` | 分别预留给技能与被动强化、局内外成长和成就解锁。 |
| `Data`、`Utils` | 按需承载数据定义与确有复用需求的辅助逻辑。 |

## 时停与场景生命周期

首批共享契约为 `FateRogue.Combat.IDamageable.TryApplyDamage(float amount)` 和 `FateRogue.Core.IWorldPause.AcquirePause()`。伤害调用返回目标是否接受本次伤害。暂停调用返回由调用方释放的 `IDisposable`。正式暂停实现保存首次获取前的时间倍率，最后一个句柄释放时恢复，并允许同一句柄安全重复释放。

原型由 `Core` 统一管理对 `Time.timeScale` 的修改。移动、敌人、物理及普通攻击使用随世界暂停的时间，并限制暂停期间的实时战斗输入。卡牌 UI、目标选择和指定演出使用不受缩放的时间与独立的输入路径。取消或失效时恢复世界时间，成功释放完成后才消费卡牌。取消、结束和场景卸载均须清理释放状态并恢复原来的时间倍率。

第一阶段集中装配一张 MVP 场景。各模块共同使用的 Scene 由房间集成任务负责，玩家与敌人各自使用独立 Prefab。场景与 Prefab 的修改所有权见 [任务清单](Tasks.md)。

## 第一轮集成验证

灰盒入口为 `Assets/_Game/Scenes/RoundOneIntegration.unity`。Editor 菜单 `FateRogue > 集成测试 > 重建第一轮测试场景` 可用三个项目 Prefab 重建场景，并配置地面、摄像机目标、带 `Health` 的方块和预置卡槽。右上角的测试按钮通过实际模块接口驱动目标和卡槽。

- 进入 Play Mode，用 WASD 或方向键移动，移动鼠标查看角色朝向与摄像机跟随。
- 使用「对目标造成 25 点伤害」检查扣血和死亡，使用「添加测试卡牌」检查容量。用「准备释放第一张牌」开始，再点「确认对目标出牌」或「取消出牌」。要重置目标和卡槽，可停止再进入 Play Mode。
- 运行检查时，测试代码在 Play Mode 投递模拟键鼠事件。暂停移动由测试直接设置全局时间倍率，卡牌暂停契约通过替身验证。正式时停、目标选择和演出属于 MVP-07。
- 关闭主项目已打开的 Unity Editor 后，可从项目根目录执行以下命令。批处理会退出并写入 `Logs/Round1-PlayMode.log`。用 `[Round1] PASS: all Play Mode integration checks` 和退出码确认结果。

```powershell
& 'D:\unity\unity6\Editor\Unity.exe' -batchmode -force-d3d11 -projectPath (Get-Location).Path -logFile 'Logs/Round1-PlayMode.log' -executeMethod FateRogue.Tests.RoundOnePlayModeCheck.BuildAndRun
```

## 第二轮 · 单房间战斗

试玩入口为 `Assets/_Game/Scenes/MvpCombat.unity`。用 WASD 或方向键移动，用鼠标转向，左键普攻，空格冲刺。方向键或 WASD 控制冲刺方向，静止时沿角色朝向冲刺。退出再进入 Play Mode 可重开一局。

`SingleCombatRoom` 将敌人的目标设为玩家根对象，并监听双方的 `Health.Died`。玩家根的 `PlayerDamageReceiver` 在闪避窗口拒绝伤害，其余伤害交给子对象的 `Health`。敌人根直接用 `Health` 接收伤害。双方伤害结算均经过 `IDamageable`。房间结束时清除敌人目标并关闭玩家操作。

可通过 `FateRogue > 集成测试 > 重建单房间战斗场景` 重建场景。关闭主项目编辑器后，从项目根目录运行以下命令，可连续验证胜利和失败。自动验证直接调用普攻和冲刺入口，键鼠实际操作与手感由试玩验收。

```powershell
& 'D:\unity\unity6\Editor\Unity.exe' -batchmode -force-d3d11 -projectPath (Get-Location).Path -logFile 'Logs/MvpCombat-PlayMode.log' -executeMethod FateRogue.Tests.MvpCombatPlayModeCheck.BuildAndRun
```

## 第三轮 · 战斗房间内出牌

`MvpCombat.unity` 预置一张 25 点伤害卡。按 `1` 进入时停，左键点击敌人，短暂高亮后结算。选择和高亮期间都可用 `Esc` 取消。卡牌结算通过 `IDamageable`，击杀交给现有房间胜负处理。房间终局关闭出牌控制。

`CardSlots` 持有 `IWorldPause` 句柄，`WorldPause` 在最后一个句柄释放时恢复原时间倍率。`CardPlayController` 用不缩放时间推进高亮，到较晚的 `LateUpdate` 才结束暂停，使同一帧的左键仍受普通攻击门控。`CardHud` 根据状态事件更新提示，独立绘制高亮。

## 第二阶段 · 三敌房间

正式入口仍为 `Assets/_Game/Scenes/MvpCombat.unity`。编辑模式下只需查看 `Combat Room` 的敌人预制体和出生偏移。运行后 `SingleCombatRoom.Awake` 生成一批敌人，并把实例挂在房间节点下。默认中、左、右三个出生点分别为 (0, 0, 4)、(-5, 0, 1.5)、(6, 0, 2)。测试 HUD 的敌人编号对应出生顺序。

| 提供方 | 约定 | 使用方 |
| --- | --- | --- |
| `SingleCombatRoom` | `Enemies` 在房间初始化后按出生顺序提供只读列表，包含阵亡实例。通过 `Health.IsDead` 判断存活。禁止外部修改集合或销毁成员。 | 集成测试、后续群战逻辑 |
| `SingleCombatRoom` | `AliveEnemyCount` 为启用期间的存活数。`State` 从 Fighting 进入 Victory 或 Defeat 后不再改变。 | 房间面板、后续结算与 UI |
| `EnemyController` | `SetTarget` 接收玩家根节点或空目标。死亡时关闭角色碰撞，死亡动画仍能播放。 | 房间管理追踪与停机 |
| `MvpCombatSceneBuilder` | `CardPlayController.enemyRoot` 指向房间节点，其下只放敌人。出牌仍然选择一只敌人。 | 卡牌、场景接线 |

房间启用时订阅玩家和每只敌人的死亡事件并重算存活数。禁用时解除订阅、清空追踪目标。重新启用沿用已有实例。敌人死亡后只在存活数归零时胜利，玩家阵亡立即失败。结算统一清空追踪并停止移动、攻击和出牌。无有效出生配置时报告错误并禁用房间。

主程维护场景、装配脚本与共享验收。沿用上方 DX11 命令，按需替换 `-executeMethod` 和日志文件名，依次执行 `FateRogue.Tests.MvpCombatPlayModeCheck.BuildAndRun`、`FateRogue.Tests.Mvp07PlayModeCheck.RunInRoom`、`FateRogue.Tests.EnemyKayKitPlayModeCheck.Run`、`FateRogue.Tests.Mvp07PlayModeCheck.Run`。敌人动作专项会在测试期间清空侧翼目标，卡牌房间用例仅在测试中补充卡牌。

## 群战追踪和命中

- `EnemyController.GetChaseDirection` 只在追踪时读取同一房间中的存活同伴，根据碰撞半径和相对方向避让。攻击期间仍锁定位置和方向。当前按小规模房间设计。
- `PlayerCombat.TryAttack` 按受伤对象去重，普攻每挥一次产生一次弧光，每个接受伤害的对象各产生一次闪光。
- `CardPlayController.SelectTarget` 同步物理位置后执行单次射线查询。首个实体必须归属指定层级内的有效敌人。高亮期间保持目标身份，失效时取消。当前只支持带 `EnemyController` 和 `Health` 的单体敌人。
- DX11 专项入口依次为 `FateRogue.Tests.EnemySpacingPlayModeCheck.Run`、`FateRogue.Tests.PlayerGroupAttackPlayModeCheck.Run`、`FateRogue.Tests.CardGroupTargetingPlayModeCheck.Run`。

## KayKit 战斗表现

敌人进入前摇时记录正前方。前摇、挥击和收招期间跳过追踪与转向。前摇结束时，`EnemyController.ResolveSwing` 按当前位置复查 1.55 米距离和锁定方向左右各 60° 的扇形，命中时尝试造成一次 15 点伤害。未命中也要收招。`EnemyVisual.AttackRecoveryDuration` 由攻击片段命中点到片尾的时长决定，替换模型动画时需复测。两次攻击开始至少相隔 1 秒。

骑士由 `KnightVisual` 根据实际位移推进 Animator，普攻从 `PlayerAttackFeedback.PlaySwing` 触发。骷髅由 `EnemyController` 提供前摇进度，`EnemyVisual` 手动采样 Playables。双方关闭 Root Motion，战斗逻辑决定命中时机，时停期间停止动作推进。

`MvpCombatSceneBuilder.WireDungeon` 加载 `Prefabs/Rooms/DungeonRoomVisual.prefab`。原地面和四面墙只关闭 MeshRenderer，BoxCollider 继续限定活动范围。

## P2-05 · 攻击与时间契约

- 玩家侧按攻击段引用 `AttackDefinition`。扇形角度用度，长度用米，前摇、后摇、输入缓冲和顿帧用秒。以缩放时间计算动作进度，首次跨过 Windup 时结算一次；保留已命中标记直到切换动作。CanBuffer 接受后摇末段至动作结束前的输入。
- 出牌优先于攻击、移动与冲刺。P2-09 在按 F 时取得 WorldPause.Shared 句柄，进入出牌时先交给卡槽取暂停再释放选择句柄。退出、失效和禁用路径都释放各自拥有的句柄。不要直接写时间倍率。
- 玩家每帧在暂停早退前调用 `AttackInputGate.Sample(held, cardOwnsInput)`，每个玩家独立持有实例。卡牌消费左键的最后一帧仍标记占用。返回 true 才允许消费普攻按下或长按。顿帧期间单独按暂停状态阻止推进。
- 反馈组件持有 `HitStop`，在实际伤害生效后调用 Request。多目标取最晚截止点，以实时时间到期，停用自动释放。P2-05 仅交付基础组件；当前 MvpCombat 输入和判伤路径尚未切换。

### 旅者连招试玩

Traveler 通过 PlayerCombat 的三段 combo 和 dashStrike 选择连招路径。配置位于 Assets/_Game/ScriptableObjects 下的 Cut、ReturnCut、Finisher 和 DashCut。PlayerController 在 LateUpdate 先采样卡牌占用，再用缩放时间推进动作。每段前摇锁定朝向，首次跨越命中点执行一次扇形判定。冲刺打断前一动作，冲刺中按下攻击在位移结束后触发接斩。后摇结束后保留 0.32 秒续段时间。

命中多个目标只请求一次 HitStop 和镜头震动。终结击和冲刺接斩通过敌人的 CharacterController 分帧位移，保留敌人原有出手计时。KnightVisual 复用横斩片段，第二段反放。正式 Player 未配置连招时继续使用原即时判定。
