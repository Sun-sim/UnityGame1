# Demo 0.1 并行开发交接

## 交付目标

一局目标 5～10 分钟。开始 → 普通战 → 三选一被动 → 第二战 → 补充消耗卡 → 精英战 → 再选强化 → Boss → 胜负结算 → 重开。死亡可直接重开。首版复用一个森林房间，按波次推进。时长是试玩目标，尚未验证。

优先打通完整流程。模型暂定，沿用现有美术、动画和依赖。模块自测后直接交主程集成，整版由制作人试玩。遇到共享接口冲突及时报告。开发与学习分开，主程在模块验收后整理学习检查点。

## 已有成果与限制

- TravelerPreview 是有三名敌人的试玩入口。Traveler 使用独立骨架和 TravelerPose，旧骑士动画驱动。TravelerDusk 有固定镜头、地面、边界、门柱和旅者，无敌人。MvpCombat 保留旧普攻用于回归。
- 左键长按或点按，三击伤害 16、18、32，顿帧 32、45、82 毫秒。后摇末段缓冲 0.15 秒，结束后续段 0.32 秒。空格冲刺中按攻击接斩，伤害 28。终结与冲刺斩可击退存活敌人。普通敌人 60 生命，完整三击可击杀。
- 已有 DX11 Play Mode 记录覆盖 TravelerComboCheck、PlayerGroupAttackPlayModeCheck 和暗林移动边界。制作人初评手感可用。卡牌仍用 1 选中、左键确认、Esc 取消。以下任务尚待执行。

## 开工与交付

各自在指定工作树确认 git rev-parse --show-toplevel、git branch --show-current、git status --short。首次从主程给出的本地基线新建指定分支，已有分支先核对基线与本地进度。保留已有改动，禁止强制切换、清理、重置、自动暂存和推送。若切换会覆盖文件，停止并报告具体路径。只提交任务文件和配对 .meta。按 README 使用当前工作树绝对路径及 -force-d3d11，日志独立命名。中文界面、提示和报告。

下列路径相对 Assets/_Game。各自可增加 Tests/Editor/ 下以任务代号开头的独立测试。共享场景、已有 Prefab、公共契约、项目设置、第三方资源、公共文档由主程管理。新增接口仅限下列约定，改签名先协调。交付分支、提交号、文件范围、接线步骤、实测日志、未验证项与遗留问题。

## D01 主程

独占 Scripts/Rooms、Scripts/Progression、流程 UI 及新场景 Scenes/Demo01.unity。基于 TravelerDusk 接入独立环境、Traveler、卡牌和敌人。替换单房间一次性结算限制，适配敌人生成、死亡统计、卡牌目标根和固定镜头反馈。每次奖励只能选择一次，首次实现伤害、攻速、冲刺冷却三项。补卡用 CardSlots.TryEquip，满槽不覆盖。验收四战贯通、死亡与通关重开无残留暂停、强化、敌人或重复奖励。负责合并与全量回归。

## D02 玩家 · demo01/player

仅 Scripts/Player 和 D02 测试。给 PlayerCombat 新增 public void SetRunMultipliers(float damage, float attackSpeed, float dashCooldown)，三个参数都是本局累计倍率，重复设置覆盖，传入三个 1 复原。主程管理叠加和选择 UI。攻速同步前后摇、缓冲与动画，冷却不缩短冲刺位移。禁止修改共享动作资产。测试倍率叠加后覆盖、恢复、冲刺接斩、时停续播和每段只判一次。回归 TravelerComboCheck。

## D03 敌人 · demo01/enemies

仅 Scripts/Enemy、新建 Prefabs/DemoEnemies/ 和 D03 测试。复用 Enemy.prefab 制作远程、精英、Boss 三个变体。根保留 EnemyController、Health、CharacterController 和 SetTarget(Transform)；确保新行为与原近战不会同时出手。远程明确弹道，精英有带预警的突进，Boss 有可区分的范围重击与远程交替。验收预警可躲、蓄力至收招锁定方向、时停冻结、死亡清理、单次结算、卡牌可选中。需要修改房间逻辑交主程。

## D04 卡牌 · demo01/cards

仅 Scripts/Cards、新建 Scripts/UI/DemoCards/、Prefabs/DemoCards/ 和 D04 测试。保留 CardPlayController 与 CardSlots 现有接口，增加独立 HUD 变体启用新模式，旧模式继续支持 1。F 展开并时停，悬停放大，拖至敌人高亮，松手播放非缩放时间演出后确认，空放、Esc 或目标失效保留卡。IsPlaying 从展开到释放末帧保持占用。沿用 WorldPause.Shared 句柄，选牌到 TryBeginPlay 无缝交接。验证顿帧重叠、取消续播、只扣一次、按住不误攻、禁用恢复倍率。回归旧卡牌测试。

## D05 美术 · demo01/forest

仅新建 Art/DemoForest/、Prefabs/DemoForest/ 和 D05 测试。以 TravelerDusk 为参考提取可复用森林环境 Prefab，保持现有原点、地面高度、边界和门柱碰撞，保留场景照明与装饰。排除玩家、相机、音频监听器和流程逻辑。说明需要主程设置的全局光照。默认 16:9 镜头检查中心、边缘、门柱旁的角色与特效可见性，提供截图。禁止重做角色、覆盖原场景或引入新依赖。
