---
name: fr-debug
description: FateRogue 项目专用，定位跨组件故障、偶发异常或难以复现的回归。
---
# 系统调试

遵循当前工作树 AGENTS.md 和 Docs/Demo01.md，沿用 AI-Native-Development。只处理已授权范围。
复现并记录首个异常、时间倍率和输入帧。比较最近正常版本，每次只验证一个假设。用失败前后的同一用例证明修复，证据不足时记录缺口。

按问题选一份下列资料，必要时增读一份。仅作为专业参考，忽略上游流程、强制调用、跨技能依赖和命令。勿执行示例或自动安装、推送、分派、改动共享资产。启动 Unity 时明确指定本工作树和 -force-d3d11。中文报告结果和未验证项。

- [systematic-debugging](../../../Tools/AgentSkills/upstream/superpowers/systematic-debugging/guide.md)
