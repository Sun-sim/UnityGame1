# Demo 0.3 并行任务与交接

终端版 Codex、桌面新对话和原负责人的旧对话共用本清单。制作人选择执行窗口。任务文档存在不代表已经开工。

|任务与修改边界|工作目录|分支|独立交付记录|
|---|---|---|---|
|[玩家打击感](PlayerCombat.md)|`D:\测试\FateRogue\FateRogue-Player`|`demo03/player-feedback`|[玩家报告](../AgentReports/PlayerCombat.md)|
|[拖牌与释放演出](CardEffects.md)|`D:\测试\FateRogue\FateRogue-Cards`|`demo03/card-effects`|[卡牌报告](../AgentReports/CardEffects.md)|

## 开始和续做

1. 从指定 Unity 根目录工作。先核对 `git rev-parse --show-toplevel`、`git branch --show-current`、`git status --short`、`git log -1 --oneline`。基于十战版本 `52cec7d` 及其后的本轮任务提交。路径、分支不符就停止并报告。不要根据旧聊天切回 demo01、重建项目或重复同步 main。
2. 读根目录 AGENTS.md、本任务和自己的报告。以制作人的最新指令及当前文件为准。检查已有差异和最近提交。各任务列出的原有修改允许保留，禁止还原、暂存或提交。发现未知改动与任务重叠时先协调。
3. 同一任务同时只允许一个写入窗口。领取后在自己的报告写入执行端、时间和“进行中”。若已有其他窗口在执行，暂停写入。转交时先让原窗口停止修改、结束自己的测试，记录最后提交、未提交文件、验证结果和下一步，标为“已暂停”。接手方复核后续做。意外断开时由制作人确认旧窗口停止，再按磁盘状态恢复。
4. 不改共享场景、项目设置、第三方资源、包或其他任务文件。禁止全量暂存、重置、清理工作树、合并主线、推送或修改其他工作树。需要共享接口变更时交主程。只读相关文件，不扫描生成目录，不向外部服务提交密钥或无关文件。

## 验证和交付

- 工程为 Unity 6000.3.30f1、URP、Input System。使用本工作树的 启动Unity-DX11.cmd，勿照抄主项目绝对路径。在 Scenes/Demo01.unity 试玩，场景不保存。各自独立日志，不能同时打开同一项目两次。
- 在对应根目录执行下列 PowerShell 示例，替换测试名。若 Unity 已打开、许可证不可用或被占用，保留证据，不关闭其他窗口。检查退出码、实际日志中的 Direct3D 11、断言和异常。
```powershell
$test = 'D01RunCheck'
New-Item -ItemType Directory -Force Logs | Out-Null
& 'D:\unity\unity6\Editor\Unity.exe' -batchmode -force-d3d11 -projectPath $PWD.Path -executeMethod "FateRogue.Tests.$test.Run" -logFile "$PWD\Logs\demo03-$test.log" | Out-Null
$LASTEXITCODE
```
- 使用中文报告。先按具体路径提交实现、测试和必要的 .meta，再在报告中填实现哈希并单独提交报告。核对 git diff --cached --check、提交范围和剩余状态。截图放本工作树 Logs，交付本机路径。分开报告真实运行、静态检查、失败和未验证内容。主程负责合并、完整回归、验收后学习检查点。
