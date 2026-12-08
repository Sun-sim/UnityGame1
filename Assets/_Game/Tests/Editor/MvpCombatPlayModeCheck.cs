using System;
using System.Collections;
using FateRogue.Combat;
using FateRogue.Enemy;
using FateRogue.Player;
using FateRogue.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FateRogue.Tests
{
    public static class MvpCombatPlayModeCheck
    {
        private const string Phase = "FateRogue.MvpCombat.Phase";

        public static void BuildAndRun()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MvpCombatSceneBuilder.ScenePath))
                EditorSceneManager.OpenScene(MvpCombatSceneBuilder.ScenePath);
            else
                MvpCombatSceneBuilder.Build();

            SessionState.SetInt(Phase, 1);
            EditorApplication.isPlaying = true;
        }

        [InitializeOnLoadMethod]
        private static void Register()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            int phase = SessionState.GetInt(Phase, 0);
            if (phase == 0)
                return;

            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                var room = Object.FindFirstObjectByType<SingleCombatRoom>();
                if (room)
                    room.StartCoroutine(Run(room, phase));
                else
                    Fail(new InvalidOperationException("没有找到测试房间。"));
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                if (phase == 2)
                    EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
                else
                {
                    SessionState.EraseInt(Phase);
                    EditorApplication.Exit(phase == 3 ? 0 : 1);
                }
            }
        }

        private static IEnumerator Run(SingleCombatRoom room, int phase)
        {
            IEnumerator check = CheckRoom(room, phase);
            Exception failure = null;
            while (true)
            {
                bool next;
                try
                {
                    next = check.MoveNext();
                }
                catch (Exception exception)
                {
                    failure = exception;
                    break;
                }

                if (!next)
                    break;
                yield return check.Current;
            }

            (check as IDisposable)?.Dispose();
            if (failure != null)
            {
                Fail(failure);
                yield break;
            }

            Debug.Log(phase == 1 ? "[MVP-05] 胜利验证通过" : "[MVP-05] 失败验证通过");
            SessionState.SetInt(Phase, phase + 1);
            EditorApplication.isPlaying = false;
        }

        private static IEnumerator CheckRoom(SingleCombatRoom room, int phase)
        {
            int oldCaptureRate = Time.captureFramerate;
            Time.captureFramerate = 60;
            try
            {
                yield return null;
                var player = Object.FindFirstObjectByType<PlayerCombat>();
                var receiver = player.GetComponent<PlayerDamageReceiver>();
                var enemy = Object.FindFirstObjectByType<EnemyController>();
                var enemyHealth = enemy.GetComponent<Health>();
                float startDistance = Vector3.Distance(player.transform.position, enemy.transform.position);
                Require(room.State == SingleCombatRoom.Outcome.Fighting && startDistance > 2f,
                    "房间初始状态或交战距离异常。");

                if (phase == 2)
                {
                    for (int frame = 0; frame < 1800 && !receiver.Health.IsDead; frame++)
                        yield return null;
                    Require(receiver.Health.IsDead && room.State == SingleCombatRoom.Outcome.Defeat,
                        "敌人未能击败玩家，或房间未进入失败状态。");
                    Require(!player.enabled && !player.GetComponent<PlayerController>().enabled, "失败后玩家仍可操控。");
                    yield break;
                }

                Vector3 dashStart = player.transform.position;
                Require(player.TryDash() && !receiver.TryApplyDamage(1f), "冲刺未启动或闪避未免伤。");
                for (int frame = 0; frame < 10; frame++)
                    yield return null;
                Vector3 dashDelta = player.transform.position - dashStart;
                dashDelta.y = 0f;
                Require(dashDelta.magnitude > 0.2f, "冲刺没有产生预期的水平位移。");

                float startingHealth = receiver.Health.CurrentHealth;
                for (int frame = 0; frame < 360 && receiver.Health.CurrentHealth >= startingHealth; frame++)
                    yield return null;
                Require(receiver.Health.CurrentHealth < startingHealth && !receiver.Health.IsDead,
                    "敌人未完成追踪并造成伤害。");
                Require(Vector3.Distance(player.transform.position, enemy.transform.position) < startDistance,
                    "敌人未进入近战距离。");

                for (int frame = 0; frame < 660 && room.State == SingleCombatRoom.Outcome.Fighting; frame++)
                {
                    Vector3 forward = Vector3.ProjectOnPlane(enemy.transform.position - player.transform.position, Vector3.up);
                    if (forward.sqrMagnitude > 0.001f)
                    {
                        player.transform.rotation = Quaternion.LookRotation(forward);
                        player.TryAttack();
                    }

                    yield return null;
                }
                Require(enemyHealth.IsDead && room.State == SingleCombatRoom.Outcome.Victory,
                    "普攻未能击败敌人，或房间未进入胜利状态。");
                Vector3 defeatedPosition = enemy.transform.position;
                for (int frame = 0; frame < 10; frame++)
                    yield return null;
                Require(Vector3.Distance(enemy.transform.position, defeatedPosition) < 0.001f, "敌人死亡后仍然移动。");
            }
            finally
            {
                Time.captureFramerate = oldCaptureRate;
            }
        }

        private static void Fail(Exception exception)
        {
            Debug.LogException(exception);
            SessionState.SetInt(Phase, -1);
            EditorApplication.isPlaying = false;
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
