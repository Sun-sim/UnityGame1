# Agent 协作规范

## 工作范围与启动

- Unity 项目根目录以同时包含 `Assets`、`Packages`、`ProjectSettings` 为准。主项目位于 `D:\测试\FateRogue\FateRogue`。开发 Agent 在分配到的 Worktree 内操作，父目录只容纳主项目和 Worktree。
- 执行 Git 操作前检查 `git rev-parse --show-toplevel` 和 `git branch --show-current`，确认路径和分支符合任务。新增 Worktree 与合并由主程协调，远程推送需制作人明确授权。
- 本机用 [README 的 PowerShell 命令](README.md#打开项目) 启动 Unity `6000.3.30f1`。显式传入 `-projectPath` 和 `-force-d3d11`。排查启动时为当前项目指定独立日志，再按日志里的项目路径确认归属。
- 只读任务涉及的文件。排除其他项目及 `Library`、`Temp`、`Obj` 等生成目录；诊断时按需读取本项目 `Logs/` 中的具体文件。

## 协作与验收

- 制作人已授权主程在新增或更新学习检查点后直接同步到 GitHub 的 `learning/checkpoints` 分支，无需逐次确认。只同步已提交的 `Docs/Learning/` 清单和交接文档，基于该远程分支追加提交，推送后核对远端提交并提供链接。遇到分叉先核对差异，禁止强推。此授权不包含推送开发分支、源码、素材或更新远程 `main`。

- 制作人负责设计、需求决策和试玩验收。主程负责公共接口、跨模块集成与文件所有权。开始任务前确认依赖、允许修改的文件范围和验收标准，超出范围时由主程协调。
- 同一个 Scene 或 Prefab 在任一时段只有一位 Agent 修改。共享资产、项目设置和 Package 变更先由主程协调。交付说明列出改动范围、验证结果和待验事项。
- 优先用 Unity 原生组件和现有 Package。当前阶段禁止引入 ECS、DOTS、复杂依赖注入框架和未经授权的第三方依赖。避免预建空类和无用接口。
- Agent 开发提示词、任务说明、进度汇报、交付文档和测试界面文案统一用中文。代码标识符沿用英文，命令、API 名称、文件路径和 Git 分支名保留原样。
- 新增资源及目录保留对应 `.meta`，移动资源时保持 `.meta` 配对和 GUID。保留 Force Text 序列化，忽略生成目录和本机设置。
- 根据 [任务清单](Docs/Tasks.md) 开发。候选玩法需制作人确认后才能进入开发范围。
- 第一批并行任务按 [Agent 任务提示词](Docs/AgentTasks.md) 分工。共享接口由主程维护。
