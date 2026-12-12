using System;
using System.Collections;
using System.Collections.Generic;
using FateRogue.Combat;
using FateRogue.Core;
using FateRogue.Enemy;
using FateRogue.Player;
using FateRogue.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FateRogue.Tests
{
    public static class EnemySpacingPlayModeCheck
    {
        private const string Key = "FateRogue.Spacing";

        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/_Game/Scenes/MvpCombat.unity");
            SessionState.SetInt(Key, 1);
            EditorApplication.isPlaying = true;
        }

        [InitializeOnLoadMethod]
        private static void Register() => EditorApplication.playModeStateChanged += OnState;

        private static void OnState(PlayModeStateChange state)
        {
            int result = SessionState.GetInt(Key, 0);
            if (result == 0)
                return;
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                Application.runInBackground = true;
                Time.captureFramerate = 60;
                var room = Object.FindFirstObjectByType<SingleCombatRoom>();
                room.StartCoroutine(Verify(room));
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.EraseInt(Key);
                EditorApplication.Exit(result == 2 ? 0 : 1);
            }
        }

        private static IEnumerator Verify(SingleCombatRoom room)
        {
            using var checks = Check(room).GetEnumerator();
            while (true)
            {
                try
                {
                    if (!checks.MoveNext())
                    {
                        SessionState.SetInt(Key, 2);
                        break;
                    }
                }
                catch (Exception error)
                {
                    Debug.LogException(error);
                    break;
                }
                yield return checks.Current;
            }
            EditorApplication.isPlaying = false;
        }

        private static IEnumerable<object> Check(SingleCombatRoom room)
        {
            var enemies = room.Enemies;
            if (enemies.Count != 3)
                throw new InvalidOperationException("测试需要三只敌人。");

            var player = Object.FindFirstObjectByType<PlayerDamageReceiver>();
            player.transform.position = new Vector3(-6f, 0f, -6f);
            var target = new GameObject("追踪测试目标").AddComponent<Health>();
            JsonUtility.FromJsonOverwrite("{\"maxHealth\":10000}", target);
            bool stable = true;
            foreach (string scenario in new[] { "直线", "靠墙", "绕行" })
            {
                Vector3 destination = scenario == "靠墙" ? new Vector3(8.2f, 0f, 0f) : Vector3.zero;
                target.transform.position = destination;
                var previous = new Vector3[3];
                var lastStep = new Vector3[3];
                for (int i = 0; i < enemies.Count; i++)
                {
                    var enemy = enemies[i];
                    enemy.SetTarget(null);
                    float x = scenario == "靠墙" ? 7.25f - i * 0.95f : (i - 1) * 1.05f;
                    previous[i] = new Vector3(x, 0f, 5f + i * 0.1f);
                    enemy.transform.position = previous[i];
                    enemy.SetTarget(target.transform);
                }
                Physics.SyncTransforms();
                float minimum = float.MaxValue;
                float tailMinimum = float.MaxValue;
                int crowdedFrames = 0;
                int reversals = 0;
                float tailTravel = 0f;
                for (int frame = 0; frame < 390; frame++)
                {
                    if (scenario == "绕行" && frame < 180)
                    {
                        float angle = Mathf.PI * frame / 180f;
                        target.transform.position = new Vector3(3f * Mathf.Sin(angle), 0f, 2f * Mathf.Cos(angle));
                    }
                    yield return null;
                    float nearest = float.MaxValue;
                    for (int i = 0; i < enemies.Count; i++)
                    {
                        Vector3 position = enemies[i].transform.position;
                        for (int j = 0; j < i; j++)
                        {
                            Vector3 gap = position - enemies[j].transform.position;
                            gap.y = 0f;
                            nearest = Mathf.Min(nearest, gap.magnitude);
                        }
                        Vector3 step = position - previous[i];
                        step.y = 0f;
                        if (frame >= 330)
                        {
                            tailTravel += step.magnitude;
                            if (Vector3.Dot(step, lastStep[i]) < -0.000001f)
                                reversals++;
                        }
                        previous[i] = position;
                        lastStep[i] = step;
                    }
                    minimum = Mathf.Min(minimum, nearest);
                    if (nearest < 1f)
                        crowdedFrames++;
                    if (frame >= 330)
                        tailMinimum = Mathf.Min(tailMinimum, nearest);
                }
                Debug.Log($"[分离] {scenario} 最小间距={minimum:F3}m 末秒最小={tailMinimum:F3}m " +
                    $"低于1.00m={crowdedFrames}/390帧 末秒总位移={tailTravel:F3}m 反向次数={reversals}");
                stable &= tailMinimum >= 1f && crowdedFrames < 30 && reversals == 0 && tailTravel < 0.05f;
                foreach (var enemy in enemies)
                {
                    float remaining = Vector3.Distance(enemy.transform.position, target.transform.position);
                    if (remaining > 1.55f)
                    {
                        stable = false;
                        Debug.Log($"[分离] {scenario} {enemy.name} 距目标{remaining:F3}m 三敌位置 " +
                            $"{previous[0]:F2} {previous[1]:F2} {previous[2]:F2}");
                    }
                    enemy.SetTarget(null);
                }
                yield return new WaitForSeconds(1.1f);
            }

            foreach (var enemy in enemies)
                enemy.SetTarget(player.transform);
            yield return new WaitForSeconds(0.1f);
            var paused = Positions(enemies);
            using (WorldPause.Shared.AcquirePause())
            {
                yield return new WaitForSecondsRealtime(0.25f);
                CheckStopped(enemies, paused, "时停");
            }
            var dead = enemies[0];
            dead.GetComponent<Health>().TryApplyDamage(100f);
            Vector3 deathPosition = dead.transform.position;
            yield return new WaitForSeconds(0.4f);
            if (Vector3.Distance(enemies[1].transform.position, paused[1]) < 0.1f)
                throw new InvalidOperationException("时停解除后未恢复追踪。");
            if (dead.transform.position != deathPosition || dead.GetComponent<CharacterController>().enabled)
                throw new InvalidOperationException("死亡后发生位移或碰撞未关闭。");
            player.Health.TryApplyDamage(10000f);
            var ended = Positions(enemies);
            yield return new WaitForSeconds(0.6f);
            CheckStopped(enemies, ended, "终局");
            if (room.State != SingleCombatRoom.Outcome.Defeat || !stable)
                throw new InvalidOperationException("间距、静止稳定性或终局状态未达标。");
            Debug.Log("[分离] 三敌间距、时停、死亡、终局停机通过");
        }

        private static Vector3[] Positions(IReadOnlyList<EnemyController> enemies) =>
            new[] { enemies[0].transform.position, enemies[1].transform.position, enemies[2].transform.position };

        private static void CheckStopped(IReadOnlyList<EnemyController> enemies, Vector3[] positions, string phase)
        {
            for (int i = 0; i < enemies.Count; i++)
                if (Vector3.Distance(enemies[i].transform.position, positions[i]) > 0.001f)
                    throw new InvalidOperationException(phase + "期间敌人发生位移。");
        }
    }
}
