using System;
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
    public static class D02PlayerMultipliersCheck
    {
        private const string RunState = "FateRogue.D02.PlayerMultipliers";

        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/_Game/Scenes/TravelerPreview.unity");
            SessionState.SetBool(RunState, true);
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        private static void Register()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(RunState, false))
                    return;

                SessionState.EraseBool(RunState);
                Verify();
            };
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException("[D02] " + message);
        }

        private static async Awaitable Frames(int count)
        {
            while (count-- > 0)
                await Awaitable.NextFrameAsync();
        }

        private static async Awaitable Until(Func<bool> ready, string label)
        {
            double deadline = Time.realtimeSinceStartupAsDouble + 6;
            while (!ready() && Time.realtimeSinceStartupAsDouble < deadline)
                await Awaitable.NextFrameAsync();

            Require(ready(), label + " 超时");
        }

        private static async void Verify()
        {
            int result = 1;
            int previousRate = Time.captureFramerate;
            var settings = InputSystem.settings;
            var focus = settings.editorInputBehaviorInPlayMode;
            var background = settings.backgroundBehavior;
            var mouse = InputSystem.AddDevice<Mouse>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                Time.captureFramerate = 120;
                await Frames(3);

                var room = Object.FindFirstObjectByType<SingleCombatRoom>();
                var player = Object.FindFirstObjectByType<PlayerCombat>();
                var cards = Object.FindFirstObjectByType<CardPlayController>();
                var animator = player.GetComponentInChildren<KnightVisual>().GetComponent<Animator>();
                foreach (var enemy in room.Enemies)
                {
                    enemy.SetTarget(null);
                    enemy.transform.position += Vector3.right * 20;
                }

                // 100 生命可完整承受 1.5 倍的三段攻击，便于逐段检查漏判和重复判伤。
                var dummy = new GameObject("强化验证目标");
                dummy.AddComponent<SphereCollider>().radius = .3f;
                var health = dummy.AddComponent<Health>();
                var start = player.transform.position;
                dummy.transform.position = start + Vector3.up + Vector3.forward * 1.5f;
                Physics.SyncTransforms();
                var aim = Camera.main.WorldToScreenPoint(start + Vector3.forward * 2);
                void Click(bool down) => InputSystem.QueueStateEvent(mouse,
                    new MouseState { position = aim }.WithButton(MouseButton.Left, down));
                void Press(params Key[] keys) => InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
                Click(false);
                await Frames(3);

                player.SetRunMultipliers(1.2f, 1.25f, .8f);
                player.SetRunMultipliers(1.5f, 2f, .5f);
                player.SetRunMultipliers(1.5f, 2f, .5f);
                double first = Time.timeAsDouble;
                Require(player.TryAttack(), "无法起手");
                await Frames(2);
                Press(Key.Digit1);
                await Until(() => cards.IsPlaying && Time.timeScale == 0f, "前摇选牌");
                float pose = animator.GetFloat("Phase");
                Require(health.CurrentHealth == 100 && pose > 0 && pose < .2f, $"前摇动画进度异常 {pose}");
                // 奖励覆盖不能改变正在时停中的这一段攻击。
                player.SetRunMultipliers(1f, 1f, 1f);
                await Frames(12);
                Require(animator.GetFloat("Phase") == pose && health.CurrentHealth == 100, "时停期间动画或伤害推进");
                Press(Key.Escape);
                await Until(() => !cards.IsPlaying && Time.timeScale > 0f, "取消选牌");
                Press();
                await Until(() => health.CurrentHealth < 100, "首击");
                double firstHit = Time.timeAsDouble - first;
                Require(health.CurrentHealth == 76 && firstHit >= .032 && firstHit < .063,
                    $"覆盖倍率或前摇异常，剩余 {health.CurrentHealth}，耗时 {firstHit:F4}");
                Require(Mathf.Abs(animator.GetFloat("Phase") - .2f) < .06f, "动画未同步首击命中点");
                Debug.Log($"[D02] 重复覆盖、时停续播、首击 24 通过，含采样帧耗时 {firstHit:F4} 秒");

                player.SetRunMultipliers(1.5f, 2f, .5f);
                await Until(() => Time.timeScale > 0f, "首击顿帧释放");
                await Until(() => Time.timeAsDouble - first >= .08, "进入二倍速缓冲区");
                Click(true);
                await Frames(1);
                Click(false);
                await Until(() => health.CurrentHealth < 76, "缓冲回斩");
                double secondHit = Time.timeAsDouble - first;
                Require(health.CurrentHealth == 49 && Math.Abs(secondHit - .1725) < .035,
                    $"回斩判伤或后摇异常，剩余 {health.CurrentHealth}，耗时 {secondHit:F4}");
                Click(true);
                await Until(() => health.CurrentHealth < 49, "长按终结");
                Click(false);
                double thirdHit = Time.timeAsDouble - first;
                Require(health.CurrentHealth == 1 && Math.Abs(thirdHit - .3575) < .045,
                    $"终结伤害或时机异常，剩余 {health.CurrentHealth}，耗时 {thirdHit:F4}");
                await Until(() => Time.timeAsDouble - first > .68, "终结收招");
                Require(health.CurrentHealth == 1, "终结重复扣血");
                Debug.Log($"[D02] 二倍速缓冲与长按通过，回斩 27、终结 48，累计耗时 {secondHit:F4}/{thirdHit:F4} 秒");

                dummy.SetActive(false);
                var target = room.Enemies[0].GetComponent<Health>();
                target.transform.position = start + Vector3.forward * 4.15f;
                Physics.SyncTransforms();
                double dash = Time.timeAsDouble;
                Require(player.TryDash(), "强化冲刺未启动");
                Click(true);
                await Frames(3);
                Click(false);
                await Until(() => target.CurrentHealth < 60, "冲刺接斩");
                float distance = Vector3.Distance(start, player.transform.position);
                Require(Mathf.Abs(distance - 2.7f) < .03f && target.CurrentHealth == 18,
                    $"接斩异常，位移 {distance}，剩余 {target.CurrentHealth}");
                await Until(() => Time.timeAsDouble - dash > .24, "强化冷却前");
                Require(!player.TryDash(), "冲刺提前恢复");
                await Until(() => Time.timeAsDouble - dash >= .28, "强化冷却后");
                Require(target.CurrentHealth == 18, "接斩重复扣血");
                target.transform.position = start + Vector3.left * 8;
                Physics.SyncTransforms();
                player.SetRunMultipliers(1f, 1f, 1f);
                double resetDash = Time.timeAsDouble;
                Require(player.TryDash(), "0.275 秒冷却到期后无法再次冲刺");
                Debug.Log($"[D02] 冲刺 {distance:F2} 米，接斩 42，冷却倍率 0.5 通过");

                await Until(() => Time.timeAsDouble - resetDash > .31, "重置后冷却检查");
                Require(!player.TryDash(), "冲刺冷却未复原");
                var fresh = room.Enemies[1].GetComponent<Health>();
                fresh.transform.position = player.transform.position + Vector3.forward * 1.5f;
                Physics.SyncTransforms();
                double normal = Time.timeAsDouble;
                Require(player.TryAttack(), "重置后起手失败");
                await Until(() => fresh.CurrentHealth < 60, "原速首击");
                double normalHit = Time.timeAsDouble - normal;
                Require(fresh.CurrentHealth == 44 && normalHit >= .065 && normalHit < .09,
                    $"倍率未复原，剩余 {fresh.CurrentHealth}，耗时 {normalHit:F4}");
                await Until(() => Time.timeAsDouble - resetDash > .56, "原冷却到期");
                Require(player.TryDash(), "恢复原冷却后冲刺未就绪");
                Debug.Log($"[D02] 三项恢复通过，首击 16，耗时 {normalHit:F4} 秒，冲刺冷却 0.55 秒");
                await Until(() => Time.timeAsDouble - resetDash > 1.13, "等待末次普通冲刺冷却");
                // 连续向前冲刺会遇到上一用例的敌人或北墙，回到开场空地单独测量位移。
                fresh.transform.position = start + Vector3.left * 5f;
                player.transform.position = start;
                Physics.SyncTransforms();
                await Frames(3);
                aim = Camera.main.WorldToScreenPoint(start + Vector3.forward * 2f);
                Click(false);
                await Frames(2);
                player.SetRunMultipliers(1f, 1f, 0f);
                Vector3 origin = player.transform.position;
                double instantDash = Time.timeAsDouble;
                Require(player.TryDash(), "零冷却冲刺未启动");
                await Until(() => Time.timeAsDouble - instantDash >= .15, "零冷却冲刺中段");
                Require(!player.TryDash(), "零冷却提前打断位移");
                await Until(() => Time.timeAsDouble - instantDash >= .20, "零冷却冲刺结束");
                float fullDash = Vector3.Distance(origin, player.transform.position);
                Require(Mathf.Abs(fullDash - 2.7f) < .03f, $"零冷却冲刺位移异常，实际 {fullDash:F3} 米");
                Require(player.TryDash(), "零冷却冲刺结束后无法再次起手");
                Debug.Log($"[D02] 零冷却仍完整位移 {fullDash:F2} 米，结束后可立即再次冲刺。全部通过");
                result = 0;
            }
            catch (Exception error)
            {
                Debug.LogException(error);
            }
            finally
            {
                Time.captureFramerate = previousRate;
                settings.editorInputBehaviorInPlayMode = focus;
                settings.backgroundBehavior = background;
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(keyboard);
                EditorApplication.Exit(result);
            }
        }
    }
}
