当前并行开发请先读 [Demo 0.1 分工与验收](Demo01.md)。旧任务保留作历史参考。

# 第一批 Agent 任务提示词

## 玩家控制 Agent

你负责 MVP-01。工作目录为 `D:\测试\FateRogue\FateRogue-Player`，分支为 `feature/player-control`。开工前确认 Git 根目录和分支，并阅读 `AGENTS.md` 与 `Docs/Tasks.md`。本机从当前工作树按 README 指定 Direct3D 11 启动 Unity。

- 只修改 `Assets/_Game/Scripts/Player/`、`Assets/_Game/Scripts/Camera/`、`Assets/_Game/PlayerControls.inputactions`、`Assets/_Game/Prefabs/Player.prefab`、`Assets/_Game/Prefabs/GameplayCamera.prefab` 及配套 `.meta`。现有模板输入资产和所有 Scene 由集成方维护。
- 使用 Input System。共享契约 `FateRogue.Combat.IDamageable.TryApplyDamage(float amount)` 供后续普攻与生命组件装配，本任务直接依赖为零。暂停时丢弃实时移动操作，恢复时重新读取输入。
- 验收八方向移动与斜向归一化、鼠标地面指向、斜俯视跟随，以及暂停期间角色不移动、恢复后可重新操控。报告实际验证结果。仅提交到本工作分支。

## 战斗基础 Agent

你负责 MVP-02。工作目录为 `D:\测试\FateRogue\FateRogue-Combat`，分支为 `feature/combat-foundation`。开工前确认 Git 根目录和分支，并阅读 `AGENTS.md` 与 `Docs/Tasks.md`。本机从当前工作树按 README 指定 Direct3D 11 启动 Unity。

- 只修改 `Assets/_Game/Scripts/Combat/` 内本任务新建的实现及 `.meta`。共享接口文件和 Scene、Prefab 由主程保留修改权。
- 生命接收组件实现 `FateRogue.Combat.IDamageable.TryApplyDamage(float amount)`，供普攻、敌人和卡牌统一调用。只接受活目标上的有限正数伤害。接受时返回 `true`，拒绝时返回 `false` 且状态保持一致。
- 验收有效伤害正确扣血，生命值最低为零，致死事件只触发一次，死亡后或收到无效数值时拒绝后续伤害。本任务不含普攻动作、敌人行为或场景接线。报告实际验证结果。仅提交到本工作分支。

## 卡牌基础 Agent

你负责 MVP-06。工作目录为 `D:\测试\FateRogue\FateRogue-Cards`，分支为 `feature/card-foundation`。开工前确认 Git 根目录和分支，并阅读 `AGENTS.md` 与 `Docs/Tasks.md`。本机从当前工作树按 README 指定 Direct3D 11 启动 Unity。

- 只修改 `Assets/_Game/Scripts/Cards/`、`Assets/_Game/Scripts/Data/`、`Assets/_Game/Scripts/UI/` 中卡牌相关文件、`Assets/_Game/ScriptableObjects/MvpCard.asset`、`Assets/_Game/Prefabs/CardHud.prefab` 及配套 `.meta`。Scene 由集成方维护。
- 预留 `FateRogue.Core.IWorldPause.AcquirePause()` 的调用边界。正式时停归 MVP-07，基础阶段用替身验证流程即可。伤害型原型卡只通过 `FateRogue.Combat.IDamageable.TryApplyDamage(float amount)` 访问目标，可用替身并行验证。目标拒绝、取消或重复提交时保持卡槽状态一致。
- 验收容量上限、已装备卡显示、成功释放只消费一次、取消或失败时保留卡牌。世界时停、选目标与正式演出接线归后续 MVP-07。报告实际验证结果。仅提交到本工作分支。

## 主程交接 · P2-05

以下任务待分派，依赖 `3efc41e`。查阅 Architecture.md 的攻击与时间契约。各自新增独立专项测试，主程独占场景和公共接口。

- P2-06 玩家负责 Scripts/Player、Player.prefab 及独立攻击配置资产。接入三段轻重衔接、长按、输入缓冲和冲刺攻击。验证一次动作只判一次，动作中暂停恢复后续播，放牌后不误攻。
- P2-07 反馈负责人仅改独立反馈脚本和反馈资源，主程接线。验证一击多目标不会累加顿帧，选择卡牌期间短暂停止结束不会解停。
- P2-08 敌人负责 Scripts/Enemy 和 Enemy.prefab。复测受击、击退与追踪锁定，死亡不再产生延迟伤害。硬直和击退数值待定。
- P2-09 卡牌负责 CardPlayController、CardHud 和独立卡面资源。验证按 F 全停、悬停、拖动、取消保牌和成功消费一次，退出后恢复动作。
