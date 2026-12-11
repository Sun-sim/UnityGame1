# KayKit 共享素材

作者为 Kay Lousberg。来自 itch.io 的免费版，四份原始 `License.txt` 随各包保存，均为 CC0 1.0。仓库只保留本轮选用的 FBX、贴图和 Unity 导入资料。

| 来源 | 版本 | 首批文件 |
| --- | --- | --- |
| [Adventurers](https://kaylousberg.itch.io/kaykit-adventurers) | Free 2.0 | `Adventurers/Knight.fbx`、`Adventurers/sword_1handed.fbx` 和骑士贴图 |
| [Skeletons](https://kaylousberg.itch.io/kaykit-skeletons) | Free 1.1 | `Skeletons/Skeleton_Warrior.fbx`、`Skeletons/Skeleton_Axe.fbx` 和骷髅贴图 |
| [Dungeon Pack](https://kaylousberg.itch.io/kaykit-dungeon-pack) | Free 1.1 | Unity 取向的 `floor_tile_large.fbx`、`wall_half.fbx`、`wall_half_endcap.fbx`、`wall_doorway.fbx`、`barrel_small.fbx` 和地牢贴图 |
| [Character Animations](https://kaylousberg.itch.io/kaykit-character-animations) | Free 1.1 | `Animations/` 下 Rig_Medium 的通用、基础移动、进阶移动和近战 FBX |

玩家与敌人任务直接引用这里的模型和 Generic 动画。自建的 Animator Controller、视觉 Prefab 等放在 `Assets/_Game`。场景任务引用 `Dungeon` 中的模型作为视觉，正式房间的碰撞和场景接线由主程整合。共享素材的调整放在共同基线，避免各工作树重复导入。

可先预览 `Idle_A`、`Walking_A`、`Running_A`、`Dodge_Forward`、`Melee_1H_Attack_Slice_Horizontal` 和 `Melee_1H_Attack_Chop`。针对骑士和骷髅，Unity DX11 均验证了模型材质引用和横斩剪辑的全部 240 条曲线绑定。具体动作时序由各任务在战斗场景中验收。
