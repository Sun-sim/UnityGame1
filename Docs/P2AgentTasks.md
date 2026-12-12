# 第二阶段并行开发提示词

每位负责人只需接收自己的段落。三个任务共享 P2-01 实现 `39d582a`。所有项目相对路径均从 `Assets/_Game/` 开始。

## P2-02 · 发给敌人负责人

请在 `D:\测试\FateRogue\FateRogue-Combat` 开发敌人分离。先确认 Git 根目录、当前分支、工作树状态及 AGENTS.md。切换到已建本地分支 `feature/enemy-spacing`，确认包含 `39d582a`。保留本地修改，若切换受阻请报告。禁止强制重置、合并 main 或推送。

读取 Docs/Architecture.md 中三敌房间约定。只改 `Scripts/Enemy/`、必要时的 `Prefabs/Enemy.prefab` 和新增的 `Tests/Editor/EnemySpacingPlayModeCheck.cs` 及相关 .meta。先用三敌追踪复现拥挤，再做最小调整。只在追踪移动时处理邻近存活敌人的间距。保持角色碰撞、玩家走位和原有攻击参数。不要改变伤害、轮流攻击规则或正式场景。无需引入导航依赖。

用 Unity 6000.3.30f1 和 `-force-d3d11`，显式指定你的项目路径与独立日志。实测直线追击、靠墙、绕行后敌人不持续重叠或抖动。提供相同站位下调整前后的距离或截图。复测蓄力至收招锁定、时停、死亡、终局停机。只提交本任务文件，中文汇报分支、Commit ID、实测证据、未验证项与学习要点。

## P2-03 · 发给玩家负责人

请在 `D:\测试\FateRogue\FateRogue-Player` 验证群战普攻和命中反馈。先确认 Git 根目录、当前分支、工作树状态及 AGENTS.md。切换到已建本地分支 `feature/player-group-attack`，确认包含 `39d582a`。保留本地修改，若切换受阻请报告。禁止强制重置、合并 main 或推送。

只改 `Scripts/Player/`、必要时的 `Prefabs/Player.prefab` 和新增的 `Tests/Editor/PlayerGroupAttackPlayModeCheck.cs` 及相关 .meta。先检查 `PlayerCombat.TryAttack` 已有的范围查询和去重，再用专项测试复现问题。已有逻辑满足要求时只交付测试。保留伤害、攻击范围、冷却、鼠标朝向、冲刺和动画时机。禁止修改公共接口、正式场景和其他角色。

用 Unity 6000.3.30f1 和 `-force-d3d11`，显式指定你的项目路径与独立日志。实测两只在扇区内、一只在背后，验证前两只各扣一次 25 点、背后不扣血。再覆盖同目标多碰撞体、死亡目标、挥空、卡牌时停恢复。每次普攻一条弧光，每个有效命中一次闪光。只提交本任务文件，中文汇报分支、Commit ID、实测证据、未验证项与学习要点。

## P2-04 · 发给卡牌负责人

请在 `D:\测试\FateRogue\FateRogue-Cards` 优化群战中的单体选牌。先确认 Git 根目录、当前分支、工作树状态及 AGENTS.md。切换到已建本地分支 `feature/card-group-targeting`，确认包含 `39d582a`。保留本地修改，若切换受阻请报告。禁止强制重置、合并 main 或推送。

只改 `Scripts/Cards/CardPlayController.cs`、`Scripts/UI/CardHud.cs`、必要时的 `Prefabs/CardHud.prefab` 和新增的 `Tests/Editor/CardGroupTargetingPlayModeCheck.cs` 及相关 .meta。正式场景的 enemyRoot 是房间父节点，独立用例仍可绑定单个敌人。三个分开的敌人已能分别选中。重点检查遮挡、相邻碰撞体、移动目标和失效目标。保留单体 25 点、时停和一次性消耗。禁止改场景、共享时停接口、卡槽数据或新增卡种。

用 Unity 6000.3.30f1 和 `-force-d3d11`，显式指定你的项目路径与独立日志。验证点选最近可见的存活目标，高亮和受伤对象一致，空地、尸体、墙后目标不误选。取消或目标失效时保牌并释放暂停，成功只扣血和消费一次，无额外普攻。复测 `Mvp07PlayModeCheck.Run` 和 `RunInRoom`。只提交本任务文件，中文汇报分支、Commit ID、实测证据、未验证项与学习要点。
