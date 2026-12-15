# 玩家打击感 · Demo 0.3 交付

Codex 玩家终端于 2026-12-15 16:43 领取，已完成开发及自动回归，待主程集成、制作人试玩。分支 `demo03/player-feedback`，基线 `88a29aa`，实现 `f2c8cbe`。

## 成果与范围

- `Assets/_Game/Scripts/Player/PlayerAttackFeedback.cs` 保留 PlaySwing 和 PlayHit。按判伤时的朝向、射程和角度生成收尖刃光，首击斜落，回斩逆向上挑，终结增加内弧和贴地扩散波。冲刺沿实际位移留下三道短残影，接斩时亮核沿前进方向拉长。
- `Assets/_Game/Scripts/Player/Feedback/StrikeMesh.cs` 及目录、脚本 .meta。用顶点色渐变绘制冷白刃锋、青蓝弧面、暖金碎光。复用原有两份共享材质、两份动态网格和一条刃锋线。旧版单击场景按需复用每目标闭环。
- `Assets/_Game/Tests/Editor/PlayerFeedbackCheck.cs` 与 .meta。在 Demo01 用虚拟输入测试。为复现命中而调整敌人位置及追踪，未保存场景。
- 静态检查确认只在成功判伤后记录接触点，未改动战斗、控制器、公共接口、预制体、场景或任何判定数据。没有额外请求震屏或顿帧。新鲜命中在暂停首帧仍提交几何，后续使用缩放时间冻结。禁用时隐藏并清空状态，销毁时释放运行时网格。

## 真实运行验证

本工作树 Unity 6000.3.30f1 使用 -batchmode -force-d3d11 和显式 -projectPath 编译、进入 Play Mode。四份最终日志均确认 Direct3D 11.0，进程退出码均为 0，未见 C# 编译错误或异常栈。下列路径相对于工作树 Logs。

|日志|断言结果|
|---|---|
|player-TravelerComboCheck-final.log|通过前摇时停、群攻、缓冲回斩、长按、终结击退、冲刺接斩和卡牌后按住不误攻|
|player-D01RunCheck-final.log|十战流程回归通过，完成休整进入决战 Digit3|
|player-PlayerFeedbackCheck-final.log|挥空无亮核，前摇无提前反馈，首击 16、回斩 18、三目标终结各 32 并顿帧，中央敌人击退超过 0.45，冲刺斩 28。F 时停保持顶点与碎光颜色，恢复消退。连续 15 击子对象数和网格引用不变，组件和角色停用、死亡、场景重载清理通过|
|player-PlayerGroupAttackPlayModeCheck-final.log|旧版群攻命中数量、位置、暂停及消退通过|

首轮专项因测试移除敌人追踪目标，EnemyController.Update 提前返回导致击退断言超时。测试在终结命中后恢复追踪，复测通过。未修改敌人逻辑。

截图位于 `D:\测试\FateRogue\FateRogue-Player\Logs\PlayerFX\`，使用主镜头在 Play Mode 渲染到 1920×1080，不含 IMGUI 覆盖层。01-miss 挥空、02-first 首击、03-return 回斩、04-group 终结群攻、05-wave 击退余波、06-wake 冲刺、07-dash 冲刺斩，均为 PNG，仅留本机。

## 集成和限制

- 主程接入实现提交即可，沿用 Traveler 继承的材质引用。暂存差异检查通过。原有 Mobile_RPAsset.asset 的 SHA-256 保持不变。运行 Unity 后 KayKit 的 Adventurers.mat 和 Skeletons.mat 出现 _MainTex 差异，三份资产都留在本地且未提交。
- 每击最多显示 8 个接触点，超过 3 个时减少单点碎片，判伤不受影响。刃光按攻击扇面采样，未逐帧绑定剑骨。冲刺由无敌状态和实测水平速度推断，贴墙或低帧时可能缩短。房间结束禁用战斗会立即清屏。
- 未跑独立构建、GPU 或 GC Profiler。连续攻击验证的是对象和网格复用。密集预警叠加下的可读性及力量感仍需制作人试玩确认。

## 学习交接

1. 独立掌握 PlayerCombat.Strike 到 PlaySwing、PlayHit 的事件顺序及挥空与命中区分。
2. 理解原理，沿 LateUpdate、Sample、DrawCut、DrawImpact 阅读缩放时间与世界空间轨迹，复核 HitStop 重叠时的首帧处理。
3. 能够阅读 StrikeMesh.Strip、Shard、Upload 的索引和顶点色，结合 PlayerFeedbackCheck.Verify 检查网格复用和生命周期。主程验收后补学习检查点。
