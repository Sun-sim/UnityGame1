# 卡牌拖拽与释放演出 · Demo 0.3

已完成开发与自动验证，待主程集成、制作人试玩。Codex 卡牌独立终端于 2026-12-15 15:30 领取，分支 `demo03/card-effects`，基线 `05b4808`，实现 `13ce943`。

## 改动与接入

- `Assets/_Game/Scripts/UI/DemoCards/DemoCardHud.cs` 沿用 IMGUI 和现有预制体。每张牌从对应槽位弹出，间隔 32 毫秒。悬停优先命中最上层，绘制和旋转逆变换共用 Pose。抓取时平滑改变握点，倾角跟随横向速度。
- 空地显示金色虚线，锁定显示青色弧线、内收符文和伤害预览。已有 0.25 秒内收牌聚能并沿弧线传递。成功回调才使用目标屏幕坐标播放碎光、冲击环和伤害数字，余韵 0.52 秒，不持有输入或暂停。取消时用 0.16 秒归槽。房间结算禁用控制器时优先清屏，可能省略末击爆发。
- `Assets/_Game/Tests/Editor/CardEffectsCheck.cs` 及 .meta 新增 Demo01 专项。使用独立编辑器进程执行 FateRogue.Tests.CardEffectsCheck.Run，结束会退出编辑器。测试在画外时调整侧面目标，末敌用例将敌人移到镜头内并预扣至 1 血。未保存场景。
- 主程按实现提交接入即可，无需绑定资源。静态检查确认控制器、伤害、消耗、暂停和公共接口未改，暂存差异检查通过。两份 KayKit 材质 SHA-256 与领取时一致，仍为原有未提交修改。

## DX11 编译与 Play Mode

本树显式指定 -projectPath 和 -force-d3d11，日志确认 Direct3D 11.0。下表各次退出码均为 0，路径相对本树 Logs。

|验证|结果|日志|
|---|---|---|
|D04CardCheck|选牌暂停与顿帧叠加、Esc 长按无误攻、空放、失效保牌、44 → 19 单次结算、禁用与卸载恢复通过|cards-D04CardCheck-final.log|
|CardEffectsCheck|482×797 批处理、1920×1080 Game View 均通过。覆盖空槽、单双牌、时停抬升与敌我冻结、抓取、切换、释放中取消、一次命中、末敌换波、房间结束和重开|cards-CardEffectsCheck-final.log、cards-CardEffectsCheck-viewfinal.log|
|D01RunCheck|十战流程、精英锁定与单次补牌消耗、休整进入决战 Digit2 和 Digit3 通过|cards-D01RunCheck-deferred.log|

启动时部分日志出现 UnityEditor.Search.SearchInit.IndexationOnStartup 的 ArgumentOutOfRangeException。D01 直接批处理两次返回 1，非批处理虽返回 0 但仅见构筑抽样，均未计通过。临时在专项脚本等编辑器启动 4 秒后调用原 D01RunCheck.Run，完整断言通过，已移除临时入口。未改编辑器设置或 D01。专项早期窄屏锁定与宽屏悬停断言曾失败，改用可见目标和非缩放时间等待后复测通过。

实机图位于 `D:\测试\FateRogue\FateRogue-Cards\Logs\CardFX\`，依次为 01-fan.png、02-hover.png、03-drag.png、04-lock.png、05-cast.png、06-impact.png。截图仅留本机。窄画幅仅验证交互，未人工验收文字观感。屏幕顶部敌人可能与关卡信息重叠。未做独立构建性能测试，手感与美术仍需制作人试玩。

## 学习交接

1. 独立掌握 DemoCardHud.Layout、Pose.Contains、Hover 的坐标换算、叠放优先级和命中一致性。
2. 理解原理，沿 LateUpdate、DrawCast、Impact、Close 追踪非缩放时间和成功回调。检查取消路径为何不会触发爆发。
3. 能够阅读 CardPlayController.Finish → CardSlots.TryConfirmPlay → WorldPause 的结算与释放顺序。对照 CardEffectsCheck.Verify 的虚拟输入和场景重开断言。主程集成验收后补学习检查点。
