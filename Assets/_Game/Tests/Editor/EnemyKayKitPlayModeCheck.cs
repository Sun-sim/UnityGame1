using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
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
    public static class EnemyKayKitPlayModeCheck
    {
        private const string RunKey = "FateRogue.EnemyKayKit.Run";
        private static readonly FieldInfo WindupDeadline = typeof(EnemyController)
            .GetField("windupEndsAt", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo RecoveryStart = typeof(EnemyController)
            .GetField("recoveryStartedAt", BindingFlags.Instance | BindingFlags.NonPublic);

        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/_Game/Scenes/MvpCombat.unity");
            SessionState.SetInt(RunKey, 1);
            EditorApplication.isPlaying = true;
        }

        [InitializeOnLoadMethod]
        private static void Register() => EditorApplication.playModeStateChanged += OnPlayModeChanged;

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            int run = SessionState.GetInt(RunKey, 0);
            if (run == 0)
                return;

            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                Application.runInBackground = true;
                Time.captureFramerate = 60;
                Object.FindFirstObjectByType<SingleCombatRoom>().StartCoroutine(Verify());
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.EraseInt(RunKey);
                EditorApplication.Exit(run == 2 ? 0 : 1);
            }
        }

        private static IEnumerator Verify()
        {
            using var checks = Check().GetEnumerator();
            while (true)
            {
                bool next;
                try
                {
                    next = checks.MoveNext();
                }
                catch (Exception error)
                {
                    Debug.LogException(error);
                    SessionState.SetInt(RunKey, -1);
                    EditorApplication.isPlaying = false;
                    yield break;
                }
                if (!next)
                    break;
                yield return checks.Current;
            }

            Debug.Log("KAYKIT 骷髅攻击视觉和锁定行为验收通过");
            SessionState.SetInt(RunKey, 2);
            EditorApplication.isPlaying = false;
        }

        private static System.Collections.Generic.IEnumerable<object> Check()
        {
            yield return null;
            var room = Object.FindFirstObjectByType<SingleCombatRoom>();
            var enemy = room.Enemies[0];
            Capture(Camera.main, "00-room");
            // 固定中路敌人做精确时序验证，避免侧翼提前攻击玩家。
            for (int i = 1; i < room.Enemies.Count; i++)
                room.Enemies[i].SetTarget(null);
            var player = Object.FindFirstObjectByType<PlayerDamageReceiver>();
            var health = enemy.GetComponent<Health>();
            var animator = enemy.GetComponentInChildren<Animator>();
            var socket = animator.GetComponentsInChildren<Transform>().Single(t => t.name == "handslot.r");
            var foot = animator.GetComponentsInChildren<Transform>().Single(t => t.name == "foot.r");
            var axe = socket.Find("Skeleton_Axe");
            Require(axe && !animator.applyRootMotion, "斧头挂点或 Root Motion 不正确。");

            Vector3 initialEnemy = enemy.transform.position;
            Quaternion initialFoot = foot.localRotation;
            for (int frame = 0; frame < 16; frame++)
                yield return null;
            Require((enemy.transform.position - initialEnemy).sqrMagnitude > 0.04f
                && Quaternion.Angle(initialFoot, foot.localRotation) > 1f, "追踪未移动或脚部未播放动画。");

            enemy.SetTarget(null);
            var camera = Camera.main;
            var playerPosition = player.transform.position;
            var towardPlayer = Vector3.ProjectOnPlane(camera.transform.right, Vector3.up).normalized;
            enemy.transform.position = playerPosition - towardPlayer * 1.3f;
            enemy.transform.rotation = Quaternion.LookRotation(towardPlayer);
            Physics.SyncTransforms();
            yield return null;
            float startingHealth = player.Health.CurrentHealth;
            Quaternion idleHand = socket.rotation;
            Quaternion idleGrip = socket.localRotation;
            Vector3 artistRoot = animator.transform.localPosition;
            Capture(camera, "01-idle");

            enemy.SetTarget(player.transform);
            yield return new WaitForSeconds(0.21f);
            double firstAttackDeadline = (double)WindupDeadline.GetValue(enemy);
            Require(Quaternion.Angle(idleHand, socket.rotation) > 30f
                && player.Health.CurrentHealth == startingHealth, "首击未提供有效举斧预兆。");
            Capture(camera, "02-windup");

            Quaternion windupHand = socket.rotation;
            using (WorldPause.Shared.AcquirePause())
            {
                yield return new WaitForSecondsRealtime(0.35f);
                Require(Quaternion.Angle(windupHand, socket.rotation) < 0.1f
                    && player.Health.CurrentHealth == startingHealth, "时停期间动作或伤害仍在推进。");
            }

            for (int frame = 0; frame < 12 && player.Health.CurrentHealth == startingHealth; frame++)
                yield return null;
            Require(player.Health.CurrentHealth == startingHealth - 15f, "首次伤害金额或时机不正确。");
            Vector3 lockedPosition = enemy.transform.position;
            Quaternion lockedRotation = enemy.transform.rotation;
            Require(IsRecovering(enemy), "命中帧未进入收招。");
            yield return null;
            Capture(camera, "03-swing");
            player.transform.position = lockedPosition + enemy.transform.right * 2.8f;
            Physics.SyncTransforms();
            Quaternion recoveryHand = socket.rotation;
            using (WorldPause.Shared.AcquirePause())
            {
                yield return new WaitForSecondsRealtime(0.25f);
                Require(IsRecovering(enemy) && Quaternion.Angle(recoveryHand, socket.rotation) < 0.1f,
                    "时停期间收招仍在推进。");
                CheckLock(enemy, lockedPosition, lockedRotation);
            }
            yield return new WaitForSeconds(0.18f);
            Require(player.Health.CurrentHealth == startingHealth - 15f
                && animator.transform.localPosition == artistRoot, "重复结算或模型根节点发生位移。");
            Require(IsRecovering(enemy), "攻击动画未结束就退出收招。");
            CheckLock(enemy, lockedPosition, lockedRotation);
            yield return new WaitForSeconds(0.35f);
            Require(!IsRecovering(enemy) && Vector3.Distance(lockedPosition, enemy.transform.position) > 0.05f
                && Quaternion.Angle(lockedRotation, enemy.transform.rotation) > 30f, "收招后没有恢复追踪。");

            player.transform.position = enemy.transform.position + towardPlayer * 1.3f;
            Physics.SyncTransforms();
            for (int frame = 0; frame < 100 && !IsWindingUp(enemy); frame++)
                yield return null;
            Require(IsWindingUp(enemy), "绕背用例没有待结算攻击。");
            double secondAttackDeadline = (double)WindupDeadline.GetValue(enemy);
            Require(secondAttackDeadline - firstAttackDeadline >= 0.9999, "攻击起始间隔不足一秒。");
            lockedPosition = enemy.transform.position;
            lockedRotation = enemy.transform.rotation;
            player.transform.position = lockedPosition + enemy.transform.right * 1.3f;
            Physics.SyncTransforms();
            yield return new WaitForSeconds(0.10f);
            CheckLock(enemy, lockedPosition, lockedRotation);
            player.transform.position = lockedPosition - enemy.transform.forward * 1.3f;
            Physics.SyncTransforms();
            for (int frame = 0; frame < 40 && IsWindingUp(enemy); frame++)
            {
                CheckLock(enemy, lockedPosition, lockedRotation);
                yield return null;
            }
            Require(IsRecovering(enemy) && player.Health.CurrentHealth == startingHealth - 15f,
                "仍在攻击距离内的背后目标没有躲过挥击。");
            CheckLock(enemy, lockedPosition, lockedRotation);
            Debug.Log("KAYKIT 正面单次命中、锁定、绕背、收招恢复及间隔通过");

            player.transform.position = lockedPosition + towardPlayer * 1.3f;
            Physics.SyncTransforms();

            for (int frame = 0; frame < 100 && !IsWindingUp(enemy); frame++)
                yield return null;
            Require(IsWindingUp(enemy), "第二击没有启动前摇。");
            yield return new WaitForSeconds(0.14f);
            player.transform.rotation = Quaternion.LookRotation(towardPlayer);
            Require(player.GetComponent<PlayerCombat>().TryDash(), "冲刺未启动。");
            yield return new WaitForSeconds(0.30f);
            Require(Vector3.Distance(player.transform.position, enemy.transform.position) > 1.55f
                && player.Health.CurrentHealth == startingHealth - 15f, "冲出攻击距离后仍受到伤害。");

            player.transform.position = enemy.transform.position + towardPlayer * 1.25f;
            Physics.SyncTransforms();
            for (int frame = 0; frame < 100 && !IsWindingUp(enemy); frame++)
                yield return null;
            Require(IsWindingUp(enemy), "房间取消用例没有待结算攻击。");
            enemy.SetTarget(null);
            yield return new WaitForSeconds(0.31f);
            Require(player.Health.CurrentHealth == startingHealth - 15f, "房间清空目标后仍产生延迟伤害。");

            enemy.SetTarget(player.transform);
            for (int frame = 0; frame < 100 && !IsWindingUp(enemy); frame++)
                yield return null;
            Require(IsWindingUp(enemy), "目标失效用例没有待结算攻击。");
            player.gameObject.SetActive(false);
            yield return null;
            Require(!IsWindingUp(enemy) && !IsRecovering(enemy) && Quaternion.Angle(socket.localRotation, idleGrip) < 20f,
                "目标失效后仍保留攻击状态或姿势。");
            player.gameObject.SetActive(true);
            enemy.SetTarget(player.transform);
            // 直接改变站位，不触发冲刺免伤，分别隔离角度和距离判定。
            foreach (var (angle, distance, damage) in new[] { (61f, 1.3f, 0f), (0f, 1.7f, 0f), (59f, 1.3f, 15f) })
            {
                player.transform.position = enemy.transform.position + towardPlayer * 1.3f;
                Physics.SyncTransforms();
                for (int frame = 0; frame < 100 && !IsWindingUp(enemy); frame++)
                    yield return null;
                Require(IsWindingUp(enemy), "扇形边界用例未启动前摇。");
                lockedPosition = enemy.transform.position;
                lockedRotation = enemy.transform.rotation;
                float before = player.Health.CurrentHealth;
                var direction = Quaternion.AngleAxis(angle, Vector3.up) * enemy.transform.forward;
                player.transform.position = lockedPosition + direction * distance;
                Physics.SyncTransforms();
                for (int frame = 0; frame < 40 && IsWindingUp(enemy); frame++)
                {
                    yield return null;
                    CheckLock(enemy, lockedPosition, lockedRotation);
                }
                Require(IsRecovering(enemy) && player.Health.CurrentHealth == before - damage,
                    $"攻击边界判定失败，偏角 {angle} 度，距离 {distance} 米。");
            }
            Debug.Log("KAYKIT 偏角 59 度命中、61 度未命中、正面 1.7 米未命中通过");
            float afterBoundaryChecks = player.Health.CurrentHealth;
            for (int frame = 0; frame < 100 && !IsWindingUp(enemy); frame++)
                yield return null;
            Require(IsWindingUp(enemy), "禁用用例没有待结算攻击。");
            enemy.enabled = false;
            yield return new WaitForSeconds(0.32f);
            Require(!IsWindingUp(enemy) && !IsRecovering(enemy) && player.Health.CurrentHealth == afterBoundaryChecks,
                "组件禁用后仍有待结算攻击。");
            enemy.enabled = true;
            for (int frame = 0; frame < 100 && !IsWindingUp(enemy); frame++)
                yield return null;
            Require(IsWindingUp(enemy), "死亡用例没有待结算攻击。");
            health.TryApplyDamage(health.CurrentHealth);
            yield return new WaitForSeconds(0.9f);
            Quaternion deadHand = socket.rotation;
            yield return new WaitForSeconds(0.12f);
            Require(Quaternion.Angle(deadHand, socket.rotation) < 0.1f
                && player.Health.CurrentHealth == afterBoundaryChecks, "死亡后动画未收束或仍有延迟伤害。");
        }

        private static bool IsWindingUp(EnemyController enemy) => WindupDeadline.GetValue(enemy) != null;

        private static bool IsRecovering(EnemyController enemy) => RecoveryStart.GetValue(enemy) != null;

        private static void CheckLock(EnemyController enemy, Vector3 position, Quaternion rotation)
        {
            Require(Vector3.Distance(enemy.transform.position, position) < 0.001f
                && Quaternion.Angle(enemy.transform.rotation, rotation) < 0.1f, "攻击锁定期间发生移动或转向。");
        }

        private static void Capture(Camera camera, string name)
        {
            var previous = camera.targetTexture;
            var previousActive = RenderTexture.active;
            var target = RenderTexture.GetTemporary(1280, 720, 24);
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                image.Apply();
                string directory = Path.Combine("Logs", "EnemyKayKit");
                Directory.CreateDirectory(directory);
                File.WriteAllBytes(Path.Combine(directory, name + ".png"), image.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = previous;
                RenderTexture.active = previousActive;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(image);
            }
        }

        private static void Require(bool result, string message)
        {
            if (!result)
                throw new InvalidOperationException(message);
        }
    }
}
