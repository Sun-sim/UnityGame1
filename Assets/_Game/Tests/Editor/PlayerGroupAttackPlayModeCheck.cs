using System;
using System.Collections;
using System.Linq;
using FateRogue.Cards;
using FateRogue.Combat;
using FateRogue.Player;
using FateRogue.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

namespace FateRogue.Tests
{
    public static class PlayerGroupAttackPlayModeCheck
    {
        private const string RunState = "FateRogue.PlayerGroupAttack.RunState";

        public static void Run()
        {
            EditorSceneManager.OpenScene(MvpCombatSceneBuilder.ScenePath);
            SessionState.SetInt(RunState, 1);
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        private static void Register()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                int run = SessionState.GetInt(RunState, 0);
                if (run == 0)
                    return;

                if (state == PlayModeStateChange.EnteredPlayMode)
                {
                    var room = Object.FindFirstObjectByType<SingleCombatRoom>();
                    if (room)
                        room.StartCoroutine(Verify(room));
                    else
                    {
                        Debug.LogError("[P2-03] 未找到战斗房间");
                        EditorApplication.ExitPlaymode();
                    }
                }
                else if (state == PlayModeStateChange.EnteredEditMode)
                {
                    SessionState.EraseInt(RunState);
                    EditorApplication.Exit(run == 2 ? 0 : 1);
                }
            };
        }

        private static IEnumerator Verify(SingleCombatRoom room)
        {
            IEnumerator check = Check(room);
            while (true)
            {
                try
                {
                    if (!check.MoveNext())
                        break;
                }
                catch (Exception error)
                {
                    Debug.LogException(error);
                    EditorApplication.ExitPlaymode();
                    yield break;
                }
                yield return check.Current;
            }

            Debug.Log("[P2-03] 群战普攻与命中反馈全部通过");
            SessionState.SetInt(RunState, 2);
            EditorApplication.ExitPlaymode();
        }

        private static IEnumerator Check(SingleCombatRoom room)
        {
            int oldRate = Time.captureFramerate;
            var settings = InputSystem.settings;
            var oldFocus = settings.editorInputBehaviorInPlayMode;
            var oldBackground = settings.backgroundBehavior;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                Time.captureFramerate = 60;
                settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                yield return null;

                var player = Object.FindFirstObjectByType<PlayerCombat>();
                var cards = Object.FindFirstObjectByType<CardPlayController>();
                Require(player && cards && room.Enemies.Count == 3 && room.AliveEnemyCount == 3, "需要玩家、卡牌和三名存活敌人");
                var targets = room.Enemies.Select(enemy => enemy.GetComponent<Health>()).ToArray();
                var offsets = new[]
                {
                    new Vector3(-0.8f, 0f, 1.2f),
                    new Vector3(0.8f, 0f, 1.2f),
                    new Vector3(0f, 0f, -1.4f)
                };
                for (int i = 0; i < targets.Length; i++)
                {
                    room.Enemies[i].SetTarget(null);
                    targets[i].transform.position = player.transform.position + offsets[i];
                }
                Physics.SyncTransforms();
                CheckHealth(targets, 60, 60, 60);

                // 在首击前隔离时停条件，避免冷却掩盖错误接受攻击的情况。
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Digit1));
                yield return null;
                yield return null;
                Require(cards.IsPlaying && Time.timeScale == 0f, "首击前未进入卡牌时停");
                player.transform.rotation = Quaternion.identity;
                Require(!player.TryAttack() && player.GetComponentsInChildren<LineRenderer>().Length == 0,
                    "无冷却时，时停中的普攻被接受或生成了特效");
                CheckHealth(targets, 60, 60, 60);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
                yield return null;
                yield return null;
                Require(!cards.IsPlaying && Time.timeScale == 1f, "首击前取消时停失败");
                Debug.Log("[P2-03] 无冷却时，卡牌时停拒绝普攻，零伤害、零特效");

                Attack(player, Vector3.forward, targets[0], targets[1]);
                CheckHealth(targets, 35, 35, 60);
                Require(!player.TryAttack(), "冷却期间重复接受了普攻");
                CheckFeedback(player, targets[0], targets[1]);
                CheckHealth(targets, 35, 35, 60);
                Debug.Log("[P2-03] 前排各 60→35，背后 60；一弧两闪，冷却拒绝无新增反馈");

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Digit1));
                yield return null;
                yield return null;
                Require(cards.IsPlaying && Time.timeScale == 0f, "卡槽 1 未进入时停");
                var lines = player.GetComponentsInChildren<LineRenderer>();
                var alpha = lines.Select(line => line.startColor.a).ToArray();
                yield return new WaitForSecondsRealtime(0.4f);
                CheckFeedback(player, targets[0], targets[1]);
                for (int i = 0; i < lines.Length; i++)
                    Require(lines[i] && lines[i].startColor.a == alpha[i], "时停中反馈被替换或渐隐");
                CheckHealth(targets, 35, 35, 60);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
                yield return null;
                yield return null;
                Require(!cards.IsPlaying && Time.timeScale == 1f, "取消卡牌后未恢复战斗时间");
                Require(!player.TryAttack(), "普攻冷却在卡牌时停期间流逝");
                yield return new WaitForSeconds(0.38f);
                Debug.Log("[P2-03] 卡牌时停 0.4 秒保留一弧两闪及冷却，取消后恢复");

                // 子碰撞体在根控制器随死亡关闭后仍参与查询，覆盖已死亡目标拒伤的分支。
                var extra = new GameObject("专项测试附加碰撞体").AddComponent<SphereCollider>();
                extra.transform.SetParent(targets[0].transform, false);
                extra.center = Vector3.up;
                extra.radius = 0.2f;
                Physics.SyncTransforms();
                Require(QueryHits(player, targets[0]) >= 2, "未查到同一目标的多个碰撞体");
                Attack(player, Vector3.forward, targets[0], targets[1]);
                CheckHealth(targets, 10, 10, 60);
                Debug.Log("[P2-03] 恢复后再次普攻，含双碰撞体的前排各 35→10，背后 60，一弧两闪");
                yield return new WaitForSeconds(0.38f);

                Require(targets[0].TryApplyDamage(10f) && targets[0].IsDead, "死亡目标准备失败");
                Physics.SyncTransforms();
                Require(QueryHits(player, targets[0]) >= 1, "死亡目标未进入物理查询");
                Attack(player, Vector3.forward, targets[1]);
                CheckHealth(targets, 0, 0, 60);
                Require(room.AliveEnemyCount == 1, "存活数与两名阵亡目标不符");
                Debug.Log("[P2-03] 已死目标无闪光，另一目标 10→0，背后 60，一弧一闪");
                yield return new WaitForSeconds(0.38f);

                Attack(player, Vector3.right);
                CheckHealth(targets, 0, 0, 60);
                yield return new WaitForSeconds(0.38f);
                Require(player.GetComponentsInChildren<LineRenderer>().Length == 0, "挥空弧光残留");
                Debug.Log("[P2-03] 挥空一弧零闪，生命不变，反馈正常结束");
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                settings.editorInputBehaviorInPlayMode = oldFocus;
                settings.backgroundBehavior = oldBackground;
                Time.captureFramerate = oldRate;
            }
        }

        private static int QueryHits(PlayerCombat player, Health target)
        {
            return Physics.OverlapSphere(player.transform.position + Vector3.up, 1.8f, ~0, QueryTriggerInteraction.Ignore)
                .Count(collider => collider.GetComponentInParent<IDamageable>() == (IDamageable)target);
        }

        private static void Attack(PlayerCombat player, Vector3 direction, params Health[] hits)
        {
            Require(player.GetComponentsInChildren<LineRenderer>().Length == 0, "上一击特效未结束");
            player.transform.rotation = Quaternion.LookRotation(direction);
            Require(player.TryAttack(), "普攻意外被拒绝");
            CheckFeedback(player, hits);
        }

        private static void CheckFeedback(PlayerCombat player, params Health[] hits)
        {
            var lines = player.GetComponentsInChildren<LineRenderer>();
            Require(lines.Length == hits.Length + 1 && lines.Count(line => !line.loop) == 1
                && lines.All(line => line.enabled && line.sharedMaterial && line.startColor.a > 0f),
                $"应有一条弧光和 {hits.Length} 个有效闪光，实际线条数 {lines.Length}");

            // 分别核对每个目标的位置，防止同一目标闪两次而另一目标漏闪。
            foreach (var target in hits)
            {
                int count = lines.Count(line => line.loop &&
                    Vector3.ProjectOnPlane(line.bounds.center - target.transform.position, Vector3.up).magnitude < 0.55f);
                Require(count == 1, $"{target.name} 命中位置应有一次闪光，实际 {count} 次");
            }
        }

        private static void CheckHealth(Health[] targets, float left, float right, float rear)
        {
            var values = targets.Select(target => target.CurrentHealth).ToArray();
            Require(values.SequenceEqual(new[] { left, right, rear }),
                $"生命应为 {left}/{right}/{rear}，实际为 {string.Join("/", values)}");
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException("[P2-03] " + message);
        }
    }
}
