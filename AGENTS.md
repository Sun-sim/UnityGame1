# Agent 协作规范

## 工作范围与启动

- Unity 项目根目录以同时包含 `Assets`、`Packages`、`ProjectSettings` 为准。本机为 `D:\测试\FateRogue\FateRogue`。项目代码、文档、`AGENTS.md` 和 Git 配置都放在该目录中。父目录仅容纳主项目和未来的 Worktree。
- 执行 Git 操作前检查 `git rev-parse --show-toplevel`；结果须指向当前任务的 Unity 项目根目录。当前阶段禁止创建 Worktree，远程推送需制作人明确授权。
- 本机用 [README 的 PowerShell 命令](README.md#打开项目) 启动 Unity `6000.3.30f1`。显式传入 `-projectPath` 和 `-force-d3d11`。排查启动时为当前项目指定独立日志，再按日志里的项目路径确认归属。
- 只读任务涉及的文件。排除其他项目及 `Library`、`Temp`、`Obj` 等生成目录；诊断时按需读取本项目 `Logs/` 中的具体文件。

## 协作与验收

- 制作人负责设计、需求决策和试玩验收。主程负责公共接口、跨模块集成与文件所有权。开始任务前确认依赖、允许修改的文件范围和验收标准，超出范围时由主程协调。
- 同一个 Scene 或 Prefab 在任一时段只有一位 Agent 修改。共享资产、项目设置和 Package 变更先由主程协调。交付说明列出改动范围、验证结果和待验事项。
- 优先用 Unity 原生组件和现有 Package。当前阶段禁止引入 ECS、DOTS、复杂依赖注入框架和未经授权的第三方依赖。避免预建空类和无用接口。
- 游戏脚本命名用英文，项目文档用中文。新增资源及目录保留对应 `.meta`，移动资源时保持 `.meta` 配对和 GUID。保留 Force Text 序列化；忽略生成目录和本机设置。
- 根据 [任务清单](Docs/Tasks.md) 开发。候选玩法需制作人确认后才能进入开发范围。
