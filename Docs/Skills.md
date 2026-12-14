# FateRogue 技能使用
从各自 Unity 工作树根目录开启会话。显式输入下列命令，或让 Agent 按相对路径读取对应入口。没有匹配任务时不读取。入口未被发现时检查当前目录和基线，重新开启会话。父目录不放技能。

|入口|用途|按需参考|
|---|---|---|
| `$fr-debug` | 定位跨组件故障、偶发异常或难以复现的回归 | systematic-debugging |
| `$fr-review` | 按任务边界审查分支或核实审查意见 | requesting-code-review receiving-code-review |
| `$fr-verify` | 在宣布修复、编译或集成通过前核对证据 | verification-before-completion |
| `$fr-unity` | 检查 Unity 生命周期、配置资产或物理判定 | unity-csharp-scripting unity-scriptableobjects unity-physics |
| `$fr-combat` | 调校命中反馈、敌人状态或动作衔接 | game-feel game-ai unity-animation |
| `$fr-game-ui` | 设计 HUD、卡牌拖放或一次性效果结算 | game-ui-ux card-game |
| `$fr-art` | 审核森林素材一致性、来源或 URP 特效 | create-game-assets shader-programming |

## 分工和验收
D01 主程负责审查与验证。D02 玩家优先战斗表现，D03 敌人先读 game-ai，必要时补物理。D04 卡牌优先界面，D05 环境优先美术。按任务选择一个入口，默认不自动触发。主程验收后按 AGENTS.md 维护学习检查点。

## 维护
Tools/AgentSkills/skills.lock.json 记录 GitHub 仓库、固定提交、源路径和原始字节 SHA-256。upstream 中仅保留 Markdown，原 SKILL.md 改名 guide.md。上游内嵌命令、脚本路径及未引入的跨技能链接不作为执行依赖。许可及 NOTICE 见 licenses。无自动更新。主程升级时审查差异、许可、脚本及依赖，重算哈希，逐入口验证 YAML 和引用，单独提交并协调工作树同步。回滚仅撤销相应基础设施变更，保留用户修改。
