Demo 0.3 玩家和卡牌并行开发请读 [任务分配与交接](AgentTasks/README.md)。[Demo 0.1 分工与验收](Demo01.md) 仅供追溯。

# 任务管理

Scene 和 Prefab 由对应任务独占，入口和公共接口由主程协调。表内资源路径相对于 `Assets/_Game/`，文档路径相对于 Unity 项目根目录。

## 第二阶段 · 群战与卡牌策略

P2-01 实现版本 `39d582a`。主程在 `Scripts/Rooms/SingleCombatRoom.cs`、`Scripts/Enemy/EnemyController.cs`、`Scenes/MvpCombat.unity` 和对应的 `Tests/Editor/` 装配及验收脚本完成三敌开场、死亡让路、存活数量和胜负管理。DX11 已验证首次击杀后继续战斗、末次击杀胜利、玩家阵亡失败、三敌时停和重新启用不重复生成。待制作人试玩。

下列三项已在 `668fa92` 完成集成，DX11 专项测试通过，待制作人试玩。P2-03 复用了已有普攻逻辑，仅新增测试。任务原文见 [第二阶段任务提示词](P2AgentTasks.md)。

| 编号和负责人 | 依赖 | 修改范围 | 验收标准 |
| --- | --- | --- | --- |
| P2-02 敌人 | P2-01 | `Scripts/Enemy/`、`Prefabs/Enemy.prefab`、分离专项测试 | 追踪时减少挤压和重叠，攻击锁定、时停、死亡不发生额外位移。 |
| P2-03 玩家 | P2-01 | `Scripts/Player/`、`Prefabs/Player.prefab`、群体普攻专项测试 | 扇区内多个目标各判一次，区外和阵亡目标不生效。每次实际命中对应一次反馈。 |
| P2-04 卡牌 | P2-01 | `Scripts/Cards/CardPlayController.cs`、`Scripts/UI/CardHud.cs`、`Prefabs/CardHud.prefab`、选牌专项测试 | 目标重叠或被遮挡时选取规则稳定。目标失效、取消和结算都正确释放暂停。 |

2026-12-13 试玩反馈已收到。打击感弱、战斗难度低，敌人与攻击方式单一，现有模型过于卡通。P2-05 至 P2-14 改按 [战斗体验路线](Roadmap.md) 规划，尚未实现。P2-05 由主程先在 `Docs/Architecture.md` 和 `Docs/AgentTasks.md` 明确动作、时间与输入契约。验收需覆盖攻击中按 F、顿帧和时停重叠、取消后原动作续播、成功出牌不误触普攻。分配开发前再明确各模块的文件范围。

## 敌人攻击锁定

`EnemyController`、`EnemyVisual`、`Enemy.prefab` 和敌人专项测试已集成。DX11 验证攻击全程停止追踪、命中扇形、收招后追踪和卡牌暂停。待制作人试玩确认停步节奏和绕背手感。

## KayKit 首轮美术集成

依赖 MVP-08 和共享素材 `80d6f79`。制作人试玩反馈已收到，除攻击时暂停追踪外无其他阻塞问题。现有模型用于原型验证。

| 负责人 | 改动范围 | 验收结果 |
| --- | --- | --- |
| 玩家 | Player.prefab、Knight.controller、玩家视觉脚本 | 分支验证移动、挥剑、冲刺、时停。集成验证普攻与闪避。 |
| 敌人 | Enemy.prefab、敌人脚本、EnemyKayKitPlayModeCheck | 举斧、暂停、取消、伤害和死亡通过。近身时斧头部分被头盔遮挡，待试玩。 |
| 场景与主程 | Prefabs/Rooms、MvpCombat.unity、场景装配和卡牌测试脚本 | 地牢接入，保留地面及四墙碰撞。待确认墙边视野、弧光与高亮。 |

## 第一轮验收状态

| 任务 | 状态与验证 |
| --- | --- |
| MVP-01 玩家控制 | 已合并。DX11 Play Mode 通过八方向、斜向等速、鼠标朝向、摄像机跟随和暂停后恢复移动。真人操作手感待验。 |
| MVP-02 战斗基础 | 已合并。DX11 Play Mode 通过生命扣减、无效伤害拒绝、归零只触发一次死亡及死亡后拒绝伤害。 |
| MVP-06 卡牌基础 | 已合并。DX11 Play Mode 通过卡槽容量、已有卡显示、添加、单次消耗、取消、无效或死亡目标拒绝及暂停替身句柄清理。 |

## 第二轮验收状态

| 任务 | 状态与验证 |
| --- | --- |
| MVP-03 普攻与冲刺闪避 | 已合并。DX11 Play Mode 验证了朝向普攻命中、冲刺位移和闪避窗口免伤。真实键鼠操作与手感待制作人试玩。 |
| MVP-04 敌人追踪与攻击 | 已合并。DX11 验证追踪、攻击、死亡停机，以及前摇期间的范围复查、单次结算、暂停和终局取消。制作人已确认前摇试玩验收通过。 |
| MVP-05 单房间集成 | 已实现。DX11 Play Mode 分别验证敌人死亡后胜利、玩家死亡后失败。试玩入口为 `Scenes/MvpCombat.unity`。 |

MVP-07 已合并并通过 DX11 实战场景验证。按 `1` 时停并选牌，左键点敌人，`Esc` 取消。已验证时停、卡牌击杀触发胜利、消费及时间恢复。制作人已确认 MVP-08 灰盒试玩验收完成。个人学习进度见 [学习检查点](Learning/Checkpoints.md)。

| 编号与任务 | 依赖 | 允许修改范围 | 验收标准 |
| --- | --- | --- | --- |
| MVP-01 移动、鼠标朝向、摄像机 | 无 | `Scripts/Player/`、`Scripts/Camera/`、`Prefabs/Player.prefab`、`Prefabs/GameplayCamera.prefab`，以及任务专用的 `PlayerControls.inputactions` | 八方向可移动且斜向速度一致；鼠标指向地面时角色朝向正确；摄像机保持斜俯视跟随。 |
| MVP-02 命中、生命与死亡 | 无 | `Scripts/Combat/` | 命中扣除指定生命值；归零只触发一次死亡；死亡后不能再次受有效伤害。 |
| MVP-03 普攻与冲刺闪避 | MVP-01、MVP-02 | `Scripts/Player/`、`Prefabs/Player.prefab`、`PlayerControls.inputactions` | 普攻可命中目标；冲刺按预定方向发生，在定义的闪避窗口避开伤害，并恢复常规移动。 |
| MVP-04 敌人追踪与攻击 | MVP-02 | `Scripts/Enemy/`、`Prefabs/Enemy.prefab` | 敌人追踪玩家，在范围内攻击并可造成伤害；死亡后停止行动。 |
| MVP-05 单房间集成 | MVP-03、MVP-04 | `Scripts/Rooms/`、`Scenes/MvpCombat.unity` | 在一个房间里交战，玩家死亡或敌人全灭后进入对应结束状态。 |
| MVP-06 卡槽与一次性卡牌 | 无 | `Scripts/Cards/`、`Scripts/Data/`、`Scripts/UI/`、`ScriptableObjects/MvpCard.asset`、`Prefabs/CardHud.prefab` | 槽位有容量上限；装备后显示；成功释放只消费一次；取消保留卡牌。 |
| MVP-07 时停、选目标与释放演出 | MVP-02、MVP-05、MVP-06 | `Scripts/Core/`、`Scripts/Cards/`、`Scripts/UI/`、`Prefabs/CardHud.prefab`、`Animations/`；场景装配由 MVP-05 所有者合入 | 出牌期间战斗停止而 UI、选目标和指定演出继续；完成后卡牌生效并恢复战斗；取消、异常中断或房间卸载能恢复原时间倍率，无残留战斗输入。 |
| MVP-08 集成试玩与回归 | MVP-05、MVP-07 | `Tests/`、`Docs/Tasks.md`、`Docs/Changelog.md`；缺陷修复交给所属模块 | 按完整流程实测移动、普攻、闪避、出牌、取消、恢复和战斗结束，记录制作人试玩反馈及缺陷。 |

MVP-01 与 MVP-03 顺序交接玩家资产，MVP-06 与 MVP-07 顺序交接卡牌和 HUD 资产。MVP-04 使用 MVP-02 定义的目标与伤害契约进行验证，独立于玩家或场景文件。策划未定的卡牌掉落与补充规则在原型中用预置卡牌满足试玩需求。

首批分支、职责和验收见 [Agent 任务提示词](AgentTasks.md)。灰盒操作和重复执行方法见 [技术架构](Architecture.md#第一轮集成验证)。

## 2026-12-13 · 森林遗迹美术样板与主程基础

- ART 样板 `f96c0bf` 已装配并重载验证。打开 `Assets/_Game/Scenes/ForestSanctuary.unity` 查看 16:9 固定战斗镜头。独立美术展示，角色为静态剪影，远景为绘制背景，未替换正式地图。
- P2-05 `3efc41e` 已通过独立基础测试。三段连招、F 键和实际命中顿帧未接线。见 AgentTasks.md。

## 2026-12-13 · 旅者战斗试玩，待制作人验收

- P2-06、P2-07 和 P2-08 的击退部分已接入 Traveler.prefab。打开 Assets/_Game/Scenes/TravelerPreview.unity 体验。原 MvpCombat 保留单次普攻，TravelerDusk 为无敌人的美术预览。
- 验收范围为 PlayerCombat、PlayerController、KnightVisual、PlayerAttackFeedback、GameplayCameraFollow、EnemyController、旅者预制体、动作配置及测试。长按左键连续攻击，点按可提前 0.15 秒接段，空格冲刺期间按左键接斩。检查轻重节奏、震动、动作衔接及击退距离。
- Unity DX11 Play Mode 通过 TravelerComboCheck 和 PlayerGroupAttackPlayModeCheck。验证前摇时停恢复、双目标、缓冲、终结、击退、冲刺接斩、出牌后按住隔离及旧场景群攻。顿帧强度、镜头舒适度及动画观感待试玩。选牌仍用 1，F 拖牌未接入。

## 2026-12-14 · Demo 0.1 模块技术验收

- 玩家 e35f5ec → 777f881，敌人 7f98b62 → 8159aad，森林 fa5b414 → cb6bafe。主项目 DX11 分别运行 D02PlayerMultipliersCheck、D03EnemyCheck、D05ForestCheck 通过。
- 卡牌工作树未提交的 D04 文件由主程单独收录 62164b4 → 538e93a。合并后 Mvp07PlayModeCheck、TravelerComboCheck、CardGroupTargetingPlayModeCheck 通过。卡牌工作树旧日志的恢复点击失败本轮未复现，工作树编辑器出现 SearchDatabase 异常，原因未确定。
- 主项目 D04CardCheck 空放检查失败时，0.24 秒展开动画仅经过约 0.007 秒，点击未命中。测试改用非缩放时间等待展开、限时等待结算并隔离外部输入。保留断言，连续三次通过。日志在主项目 Logs/review-*、merged-*、fixed-*。
- D01 尚需装配 Demo01 场景、敌人根与 HUD、四战流程、奖励、胜负重开。未进行整局试玩、手感或美术最终验收。

## 2026-12-14 · D01 已集成，待制作人试玩

- Demo01.unity 是唯一构建入口。四波共用暗林，依次为近战、混编、精英、Boss。生命与强化跨波保留，补卡不覆盖已有卡，结算重载场景回标题。
- DX11 Play Mode 的 D01RunCheck 模拟按键、拖动、取消、精英扣血和胜负重开。以直接施加伤害推进清场与死亡，不能据此判断难度及通关时长。D05ForestCheck 和 TravelerComboCheck 回归通过。日志 Logs/release-*.log。
- 删除 SampleScene 和可再生成的 ForestDusk 静态样板。保留 ForestSanctuary 源场景、RoundOneIntegration、MvpCombat、TravelerPreview 和 TravelerDusk 测试依赖。尚未打包独立播放器。

## 2026-12-15 · Demo 0.2 半随机构筑第一版

- 试玩入口仍为 Demo01。第一战后连击、冲刺、卡牌三系各随机一项，第三战后 75% 概率出现一项同系联动，同时保留另外两系。抽选时排除已选项，不因界面重绘刷新。
- 九项强化定义在 Scripts/Progression/RunBuild.cs，PlayerCombat 负责攻击与冲刺效果。CardSlots 只在成功消耗后通知玩家。选卡牌系且两槽都空时补一张。织命按命中第三击次数计算，每三次尝试补卡一次，满槽不覆盖。出牌强化不叠层，命中一次后清空。
- DX11 验证 D01RunCheck（3000 次样本中 2261 次同系，覆盖领取防重、四战、拖牌、胜负重开）、TravelerComboCheck、D04CardCheck。尚未逐项验证所有组合的数值与平衡。后续扩大房间、难度和演出仍待开发。

## 2026-12-15 · Demo 0.2 暗林扩建与战斗节奏（待制作人试玩）

- DemoRun 在运行时将原房间水平放大 1.8 倍，面积约为原来的 3.24 倍。GameplayCameraFollow 平滑跟随，焦点距场心最多 8 米。GateVisibility 和 Gate.shader 同步调整门后遮挡，背景与光束跟随镜头。
- 前三战分别为 4+4、5+5、3+4。第一波清完 0.75 秒后增援，出生距玩家至少 4 米，不重置玩家或发放奖励。第四战单首领。生命上调 15% 后取整。射手和首领分别三发和五发，共用地面预警方向，每轮最多受伤一次，进入画面后才开始蓄力。
- Demo 冲刺基础冷却 0.9 秒，旅者三段普攻后摇为 0.24、0.26、0.45 秒。保留原前摇、伤害和冲刺取消。
- DX11 Play Mode 通过 D01RunCheck、D03EnemyCheck、TravelerComboCheck、D04CardCheck。D01 覆盖移动与时停镜头、北缘限位、增援、实际三发与五发、弹道冻结、拖牌、清场和重开。流程测试用直接扣血加速，末波末击走真实输入。日志在 Logs/arena*-*.log，北缘截图在 Logs/D03/arena-north.png。
- 待试玩确认四战耗时、冲刺与后摇手感、门柱绕行和多射手压力。仍使用同一座暗林场地，未更换模型，未验证独立构建。

## 2026-12-15 · Demo 0.3 决战前休整与 Boss 接口

- 保留第三战的强化，随后按 1 疗伤（最大生命的 30%，不超过上限）、2 补一张伤害卡或 3 随机获得一项未拥有的强化。也可点击选择。满血、满槽对应选项不可领取。第三项强化可保留或形成两项同系联动。
- Boss 根节点仅挂一个实现 FateRogue.Enemy.IEnemyAttackDriver 的 MonoBehaviour。EnemyController 负责调用 Tick 和 Clear，驱动自身禁用也要清理。现有 DemoEnemyAttack 已接入。新 Boss 自行配置弹幕，房间仍按 1.15 倍设置生命。
- DX11 Play Mode 的 D01RunCheck、D03EnemyCheck、D04CardCheck 通过。D01 首轮测试在战败重开后沿用旧场景对象，改为重新获取后通过三种休整选项和无效选择检查。日志见 Logs/rest2-D01RunCheck.log 和 Logs/rest-D0*.log。
- 仍为旧 Boss。新招式、血条阶段刻度、镜头及新 Boss 回归待集成。休整页鼠标交互及平衡待试玩。

## 2026-12-15 · Demo 0.3 十战路线与普攻节奏（待试玩）

- DemoRun 保留第 1、3 战强化及第 2 战补给。ForestRoute 在第 4～9 战各提供两条路线，每三次选择中每种路线出现两次。第 7 战起增加第二波压力。第 9 战后休整，第 10 战仍用原首领，待集成新 Boss。各战复用暗林场地。
- 荆棘林地回复 8 点生命，风啸高地补一张牌，失落神殿回复 12 点并补一张牌。满血不溢出，满槽不替换。玩家按 1、2 或点击选择，战后显示实际奖励。
- Demo 普攻前两段移速 80%，第三段 55%。第三击命中后锁定冲刺 0.12 秒，期间允许预输入在窗口结束时冷却就绪的冲刺。时停冻结计时，战斗禁用清除输入。伤害及冲刺无敌时长未改。
- Unity DX11 Play Mode 通过 D01RunCheck、TravelerComboCheck、D03EnemyCheck、D04CardCheck。Logs/road2-D01RunCheck.log 覆盖路线组合、奖励、三种休整、十战胜负重开、三击 66 点、第三击后摇速度 2.75 及预输入闪避。其他记录见 Logs/road-*.log。
- 流程验证通过直接扣血加快清场，未验证自然通关时长、实际难度、路线鼠标点击和独立构建。待制作人试玩后评估移动限制、补给收益及房间重复感。

## Demo 0.3 卡牌与守卫组合验收

- 验收分支 review/demo03-cards-boss 在 2dc01aa 组合卡牌 5ead1d6 和三阶段首领原型 77d5fbe。玩家反馈分支仍位于任务基线 05b4808，未纳入。主线待制作人确认。
- D01 改查在途弹丸，预留首领前两次攻击的时间和玩家生命。D03 检查横扫、躲开坠击、五发扇射单次命中、死亡清理。DX11 下 D01RunCheck、D03EnemyCheck、CardEffectsCheck、D04CardCheck、BossReworkCheck 全部通过，见 Logs/accept03-*.log。流程测试有加速扣血，不代表自然通关。
- 修复顶部目标与关卡文字重叠。选牌时暂隐顶部房间、波次及首领血条。复跑 D01、CardEffectsCheck 并复核 Logs/CardFX/04-lock.png。末敌命中余韵可能因结算中断。手感和难度待制作人试玩。

## Demo 0.3 · 组合验收完成

- 主线源码 eb4b564。合入玩家反馈 f52017d、卡牌演出 13ce943 和守卫原型 77d5fbe，保留十战路线、决战休整与选牌遮挡修复。三项实现均已入主线。
- Unity 6000.3.30f1 DX11 在玩家工作树复跑 PlayerFeedbackCheck、TravelerComboCheck、CardEffectsCheck、D01RunCheck、BossReworkCheck、D03EnemyCheck、D04CardCheck。七组退出码均为 0，日志见该工作树 Logs/final03-*.log。工作树保留本机原有移动渲染设置与材质差异，未验证干净克隆和独立构建。
- 自动化采用加速清场，不代表自然通关。密集战斗可读性、末击演出和难度待制作人试玩。后续两职业与两阶段首领见 GDD。个人进度见 [学习交接](Learning/Demo03.md)。
