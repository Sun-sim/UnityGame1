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

            Debug.Log("KAYKIT 骷髅攻击视觉验收通过");
            SessionState.SetInt(RunKey, 2);
            EditorApplication.isPlaying = false;
        }

        private static System.Collections.Generic.IEnumerable<object> Check()
        {
            yield return null;
            var enemy = Object.FindFirstObjectByType<EnemyController>();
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
            Vector3 artistRoot = animator.transform.localPosition;
            Capture(camera, "01-idle");

            enemy.SetTarget(player.transform);
            yield return new WaitForSeconds(0.21f);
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
            yield return null;
            Capture(camera, "03-swing");
            yield return new WaitForSeconds(0.18f);
            Require(player.Health.CurrentHealth == startingHealth - 15f
                && animator.transform.localPosition == artistRoot, "重复结算或模型根节点发生位移。");

            for (int frame = 0; frame < 100 && !IsWindingUp(enemy); frame++)
                yield return null;
            Require(IsWindingUp(enemy), "第二击没有启动前摇。");
            yield return new WaitForSeconds(0.14f);
            player.transform.rotation = Quaternion.LookRotation(towardPlayer);
            Require(player.GetComponent<PlayerCombat>().TryDash(), "冲刺未启动。");
            yield return new WaitForSeconds(0.30f);
            Require(player.Health.CurrentHealth == startingHealth - 15f, "识别前摇后冲刺仍受到伤害。");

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
            Quaternion noTargetHand = socket.rotation;
            Require(Quaternion.Angle(noTargetHand, idleHand) < 20f, "目标失效后仍保留攻击姿势。");
            player.gameObject.SetActive(true);
            enemy.SetTarget(player.transform);
            for (int frame = 0; frame < 100 && !IsWindingUp(enemy); frame++)
                yield return null;
            Require(IsWindingUp(enemy), "死亡用例没有待结算攻击。");
            health.TryApplyDamage(health.CurrentHealth);
            yield return new WaitForSeconds(0.9f);
            Quaternion deadHand = socket.rotation;
            yield return new WaitForSeconds(0.12f);
            Require(Quaternion.Angle(deadHand, socket.rotation) < 0.1f
                && player.Health.CurrentHealth == startingHealth - 15f, "死亡后动画未收束或仍有延迟伤害。");
        }

        private static bool IsWindingUp(EnemyController enemy) => WindupDeadline.GetValue(enemy) != null;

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
