# 卡牌拖拽与释放演出 · Demo 0.3

从 [交接规范](README.md) 核对卡牌工作树与分支。原有修改为 Assets/ThirdParty/KayKit/ 下的 Adventurers/Adventurers.mat 和 Skeletons/Skeletons.mat，保留原样。按需读项目 fr-game-ui 的卡牌相关内容。

## 目标和范围

让 F 展开、悬停、抓取、锁定、释放和取消自然衔接。暗林配色下用清晰轮廓、轻微倾斜和收束的引导线突出目标。松手后演出从牌面向目标传递，成功时在目标位置爆发并快速消退。避免遮挡预警、长时间锁输入或新增强制停顿。先核对 DemoCardHud.Layout、Drag、Impact、Close 和 CardPlayController.Finish 的先后顺序，处理目标被击杀或马上切换房间时的清理。

仅允许修改下列 Assets/_Game/ 相对路径及配套 .meta，另含自己的报告。

- Scripts/UI/DemoCards/DemoCardHud.cs 及同目录新增的演出专用脚本
- Scripts/Cards/CardPlayController.cs 仅允许最小视觉数据传递，保留现有接口和结算顺序
- 按需新增 Art/CardEffects/，Prefabs/DemoCards/DemoCardHud.prefab 仅作必要视觉引用
- Tests/Editor/CardEffectsCheck.cs

不改 CardSlots、WorldPause、卡牌数值、伤害逻辑、玩家、敌人、关卡、镜头和场景。沿用现有输入与暂停所有权。只在确认消耗成功后显示命中，不能让演出反向触发判伤。

## 验收

- 空槽、单牌、双牌和不同画幅下，牌面、悬停与实际点击区域一致。拖动跟手，目标切换无残留，中文信息可读。
- 时停中卡牌动画继续，敌我冻结。空放、Esc、目标失效不误扣血或消耗。成功一次只消耗一张并造成一次原定伤害，恢复时不误触普攻。取消或重开不残留时停与特效。
- DX11 运行 D04CardCheck、D01RunCheck 以及新增专项验证。提供展开、拖牌锁定和命中截图或短录屏，说明验证的分辨率。交付时更新 [卡牌报告](../AgentReports/CardEffects.md)。
