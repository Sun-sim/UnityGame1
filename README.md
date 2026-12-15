# FateRogue

FateRogue 是一款单人斜俯视角动作 Roguelite。局内被动强化塑造长期战斗流派，一次性卡牌提供临场选择。首阶段用一个战斗房间验证即时战斗与出牌时停的节奏。

## Demo 0.3 开发版试玩

用下方 DX11 入口打开主项目，在 Project 双击 [Demo01](Assets/_Game/Scenes/Demo01.unity)，按 Play，再按 Enter。构建列表只启用此场景。

WASD 移动，鼠标瞄准，左键点按或长按连招，空格冲刺，冲刺期间点击接斩。按 F 展开卡槽，按住牌拖至敌人后松开，Esc 取消。第一、三战后用 1、2、3 或点击选强化，第二战后按 Enter 继续。胜负结算按 R 返回标题。

前九战各两波。第 4～9 战前按 1 或 2 选路线，也可点击。荆棘林地回血，风啸高地补牌，失落神殿有精英并提供两种奖励。第九战后按 1 疗伤、2 补牌或 3 随机强化，第十战挑战首领。各战复用同一暗林场地。

冲刺基础冷却 0.9 秒。前两击期间移速为 80%，可冲刺取消。第三击期间移速为 55%，命中后有 0.12 秒不能立即冲刺，期间按下的可用冲刺会在限制结束后执行。

## 打开项目

在 Unity Hub 中添加包含 `Assets`、`Packages` 和 `ProjectSettings` 的目录。本机项目根目录是 `D:\测试\FateRogue\FateRogue`，编辑器版本为 Unity 6 LTS `6000.3.30f1`。工程使用 C#、URP `17.3.0` 和 Input System `1.20.1`。

本机请直接双击项目根目录的 [启动Unity-DX11.cmd](启动Unity-DX11.cmd)。脚本使用所在目录作为项目路径。默认启动走 Direct3D 12，在创建编辑器窗口交换链时触发 `0x887A0005` 并崩溃。也可以在 PowerShell 执行以下命令。其他机器按实际安装和项目路径替换参数。

```powershell
& 'D:\unity\unity6\Editor\Unity.exe' -projectPath 'D:\测试\FateRogue\FateRogue' -force-d3d11
```

使用 Unity 自动化时也要明确传入实际项目根目录。诊断时可用 `-logFile` 指定项目 `Logs/` 下的独立文件，避免混淆其他 Unity 项目的全局日志。

## 工程入口

- `Assets/_Game` 存放项目自身资源与脚本；`Assets/ThirdParty` 预留给第三方资源。
- [协作规范](AGENTS.md) · [游戏企划](Docs/GDD.md) · [技术架构](Docs/Architecture.md)
- [开发路线](Docs/Roadmap.md) · [任务清单](Docs/Tasks.md) · [技术与设计决策](Docs/Decisions.md) · [变更记录](Docs/Changelog.md)

## 学习入口

从 [学习清单](Docs/Learning/Checkpoints.md) 选择模块。[Demo 0.3 交接](Docs/Learning/Demo03.md) 提供固定版本源码、关键调用、测试边界与自检问题。
