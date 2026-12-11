# MVP-07 卡牌时停 · 学习交接

- **实现成果**。预置伤害卡支持进入时停、选中敌人、短暂高亮、结算 25 点伤害和一次性消耗。`Esc` 取消与失效路径保留卡牌，房间终局关闭出牌。
- **Git**。`feature/card-pause` 实现提交 `84d9767`，合并提交 `269f957`，`main` 场景集成提交 `a7a603f`。
- **设计决策**。暂停句柄的拥有者是卡槽，最后一个句柄释放时才恢复旧倍率。高亮使用非缩放时间，结算推迟到较晚的 `LateUpdate`，让普通攻击先检查本帧的暂停状态。
- **验证**。卡牌分支的 DX11 Play Mode 验证覆盖真实组件停机、左键按帧隔离、取消、目标失效和卸载后恢复到 0.65。主项目 DX11 实测通过时停、卡牌击杀触发胜利、消耗及恢复，第一轮灰盒回归通过。集成时发现移动敌人的胶囊查询会漏选，加了受遮挡距离限制的角色控制器包围盒选区。高亮手感与战斗节奏仍待真人试玩。

## 建议学习顺序

| 顺序 | 掌握层级 | 源码或学习任务 |
| --- | --- | --- |
| 1 | 独立掌握 | `Assets/_Game/Scripts/Core/WorldPause.cs` 的 `AcquirePause`、`Handle.Dispose`。独立实现并复查嵌套暂停、重复释放与旧倍率恢复。 |
| 2 | 独立掌握 | `Assets/_Game/Scripts/Cards/CardSlots.cs` 的 `TryBeginPlay`、`TryConfirmPlay`、`TryCancelPlay`。画出状态转换，说明失败、取消和成功分别何时清理与消耗。 |
| 3 | 理解原理 | `Assets/_Game/Scripts/Cards/CardPlayController.cs` 的 `Update`、`LateUpdate` 和 `Finish`。解释时间基准、执行顺序与重复输入风险。 |
| 4 | 能够阅读 | `Assets/_Game/Scripts/UI/CardHud.cs` 的 `Refresh`、`OnGUI`，以及 `Assets/_Game/Scripts/Rooms/SingleCombatRoom.cs` 的 `Finish`。跟踪状态事件到 HUD、最后一击到终局。 |
| 5 | 按需查询 | 查 Unity 的 `Time.timeScale`、`Time.unscaledTimeAsDouble`、`DefaultExecutionOrder` 和 `Physics.Raycast`。 |
| 6 | 可以委托 AI | 让 AI 为 `Assets/_Game/Tests/Editor/Mvp07PlayModeCheck.cs` 补充边界用例，自己检查输入、断言、日志和复现实验。 |
