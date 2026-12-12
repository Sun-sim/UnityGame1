using System;
using System.Collections;
using System.Linq;
using FateRogue.Cards;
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
                if (phase == 2 || phase == 3)
                    EditorApplication.delayCall += () => EditorApplication.isPlaying = true;
                else
                {
                    SessionState.EraseInt(Phase);
                    EditorApplication.Exit(phase == 4 ? 0 : 1);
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

            if (phase < 3)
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
                var cards = Object.FindFirstObjectByType<CardPlayController>();
                Require(room.Enemies.Count == 3 && room.AliveEnemyCount == 3
                    && Object.FindObjectsByType<EnemyController>(FindObjectsSortMode.None).Length == 3,
                    "开场应恰好生成三只存活敌人。");
                var enemy = room.Enemies[0];
                var enemyHealth = enemy.GetComponent<Health>();
                float startDistance = Vector3.Distance(player.transform.position, enemy.transform.position);
                Require(room.State == SingleCombatRoom.Outcome.Fighting && startDistance > 2f,
                    "房间初始状态或交战距离异常。");

                var starts = room.Enemies.Select(e => e.transform.position).ToArray();
                Require(starts.Distinct().Count() == 3, "敌人出生点重叠。");
                for (int frame = 0; frame < 12; frame++)
                    yield return null;
                for (int i = 0; i < starts.Length; i++)
                {
                    float initial = Vector3.Distance(starts[i], player.transform.position);
                    Require(Vector3.Distance(room.Enemies[i].transform.position, player.transform.position) < initial - 0.1f,
                        $"敌人 {i + 1} 未追踪玩家。");
                }

                if (phase == 3)
                {
                    // 不预扣血、不调整位置，始终面向最近的存活敌人普攻。
                    var targets = room.Enemies.Select(e => e.GetComponent<Health>()).ToArray();
                    Require(targets.All(h => h.CurrentHealth == h.MaxHealth), "开场敌人未满血。");
                    for (int frame = 0; frame < 900 && room.State == SingleCombatRoom.Outcome.Fighting; frame++)
                    {
                        var nearest = targets.Where(h => !h.IsDead)
                            .OrderBy(h => (h.transform.position - player.transform.position).sqrMagnitude).First();
                        Vector3 direction = nearest.transform.position - player.transform.position;
                        direction.y = 0f;
                        if (direction.sqrMagnitude > 0.001f)
                            player.transform.rotation = Quaternion.LookRotation(direction);
                        player.TryAttack();
                        yield return null;
                    }
                    Require(room.State == SingleCombatRoom.Outcome.Victory && targets.All(h => h.IsDead),
                        "仅普攻未能清除三只满血敌人。");
                    Debug.Log($"[P2-01] 普攻清除三只满血敌人，玩家剩余生命 {receiver.Health.CurrentHealth:0}");
                    yield break;
                }

                if (phase == 2)
                {
                    for (int frame = 0; frame < 1800 && !receiver.Health.IsDead; frame++)
                        yield return null;
                    Require(receiver.Health.IsDead && room.State == SingleCombatRoom.Outcome.Defeat,
                        "敌人未能击败玩家，或房间未进入失败状态。");
                    Require(!player.enabled && !player.GetComponent<PlayerController>().enabled && !cards.enabled,
                        "失败后玩家仍可操控或出牌。");
                    var stopped = room.Enemies.Select(e => e.transform.position).ToArray();
                    player.transform.position = Vector3.right * 5f;
                    for (int frame = 0; frame < 45; frame++)
                        yield return null;
                    for (int i = 0; i < stopped.Length; i++)
                        Require(Vector3.Distance(stopped[i], room.Enemies[i].transform.position) < 0.001f, "失败后仍有追踪。");
                    Debug.Log("[P2-01] 三敌追踪、玩家阵亡和全员停止追踪通过");
                    yield break;
                }

                // 控制前两次死亡顺序，最后一只通过真实普攻击杀。
                for (int i = 2; i > 0; i--)
                {
                    var victim = room.Enemies[i];
                    var health = victim.GetComponent<Health>();
                    Require(health.TryApplyDamage(health.CurrentHealth) && !health.TryApplyDamage(1f),
                        "死亡目标重复受伤。");
                    Require(!victim.GetComponent<CharacterController>().enabled, "尸体仍阻挡移动或选牌。");
                    Require(room.AliveEnemyCount == i && room.State == SingleCombatRoom.Outcome.Fighting
                        && player.enabled && cards.enabled, "清场前发生提前结算或关停操作。");
                    if (i == 2)
                    {
                        room.enabled = false;
                        room.enabled = true;
                        Require(room.Enemies.Count == 3 && room.AliveEnemyCount == 2 && room.Enemies[i] == victim,
                            "重新启用房间后重复生成敌人或计数错误。");
                        Vector3 otherStart = room.Enemies[1].transform.position;
                        for (int frame = 0; frame < 5; frame++)
                            yield return null;
                        Require(Vector3.Distance(otherStart, room.Enemies[1].transform.position) > 0.05f,
                            "首只死亡后其他敌人停止追踪。");
                    }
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
                Require(enemyHealth.IsDead && room.AliveEnemyCount == 0 && room.State == SingleCombatRoom.Outcome.Victory,
                    "普攻未能击败敌人，或房间未进入胜利状态。");
                Require(!player.enabled && !cards.enabled && !player.GetComponent<PlayerController>().enabled,
                    "胜利后玩家仍可操作。");
                Debug.Log("[P2-01] 存活计数 3→2→1→0、房间重启用、尸体让路和普攻清场通过");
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
