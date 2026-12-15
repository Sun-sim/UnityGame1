using System;
using System.IO;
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
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace FateRogue.Tests
{
    public static class PlayerFeedbackCheck
    {
        private const string Flag = "FateRogue.PlayerFX";

        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/_Game/Scenes/Demo01.unity");
            SessionState.SetBool(Flag, true);
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        private static void Register()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Flag, false)) return;
                SessionState.EraseBool(Flag);
                double deadline = EditorApplication.timeSinceStartup + 110;
                EditorApplication.update += () =>
                {
                    if (EditorApplication.timeSinceStartup < deadline) return;
                    Debug.LogError("[PlayerFX] 超时");
                    EditorApplication.Exit(1);
                };
                Verify();
            };
        }

        private static void Check(bool ok, string label)
        {
            if (!ok) throw new InvalidOperationException(label);
            Debug.Log("[PlayerFX] 通过 " + label);
        }

        private static async Awaitable Frames(int n)
        {
            while (n-- > 0) await Awaitable.NextFrameAsync();
        }

        private static async Awaitable Until(Func<bool> condition, string label)
        {
            double deadline = Time.realtimeSinceStartupAsDouble + 6;
            while (!condition() && Time.realtimeSinceStartupAsDouble < deadline) await Frames(1);
            if (!condition()) throw new TimeoutException(label);
        }

        private static void Capture(string name)
        {
            Camera camera = Camera.main;
            var original = camera.targetTexture;
            var active = RenderTexture.active;
            var buffer = RenderTexture.GetTemporary(1920, 1080, 24);
            var image = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = buffer;
                camera.Render();
                RenderTexture.active = buffer;
                image.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                image.Apply();
                Directory.CreateDirectory("Logs/PlayerFX");
                File.WriteAllBytes("Logs/PlayerFX/" + name + ".png", image.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = original;
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(buffer);
                Object.Destroy(image);
            }
        }

        private static async void Verify()
        {
            int result = 1;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            var settings = InputSystem.settings;
            var focus = settings.editorInputBehaviorInPlayMode;
            var background = settings.backgroundBehavior;
            int fps = Time.captureFramerate;
            void Press(params Key[] keys) => InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
            void Filter(InputEventPtr evt, InputDevice device)
            {
                if (!evt.IsA<StateEvent>() && !evt.IsA<DeltaStateEvent>()) return;
                if ((device is Mouse && device != mouse) || (device is Keyboard && device != keyboard))
                    evt.handled = true;
            }
            InputSystem.onEvent += Filter;
            try
            {
                settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                Time.captureFramerate = 60;
                await Frames(5);
                Press(Key.Enter);
                await Frames(2);
                Press();
                await Frames(5);
                var player = Object.FindFirstObjectByType<PlayerCombat>();
                var cards = Object.FindFirstObjectByType<CardPlayController>();
                var room = Object.FindFirstObjectByType<SingleCombatRoom>();
                foreach (var enemy in room.Enemies) enemy.SetTarget(null);
                var a = room.Enemies[0].GetComponent<Health>();
                var b = room.Enemies[1].GetComponent<Health>();
                var c = room.Enemies[2].GetComponent<Health>();
                var start = player.transform.position;
                var feedback = player.GetComponent<PlayerAttackFeedback>();
                var blade = player.transform.Find("月弧").GetComponent<MeshRenderer>();
                var sparks = player.transform.Find("星火").GetComponent<MeshRenderer>();
                var edge = player.transform.Find("刃锋").GetComponent<LineRenderer>();
                var mesh = blade.GetComponent<MeshFilter>().sharedMesh;
                var flash = sparks.GetComponent<MeshFilter>().sharedMesh;
                int children = player.transform.childCount;
                bool Clear() => !edge.gameObject.activeSelf && !blade.enabled && !sparks.enabled;
                void Click(bool down)
                {
                    Vector2 aim = Camera.main.WorldToScreenPoint(player.transform.position + Vector3.forward * 2);
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = aim }.WithButton(MouseButton.Left, down));
                }

                Click(true);
                await Frames(2);
                Click(false);
                await Until(() => blade.enabled, "挥空");
                Check(!sparks.enabled && Time.timeScale > 0 && a.CurrentHealth == 69, "挥空无命中");
                Capture("01-miss");
                await Frames(48);
                Check(Clear(), "挥空消散");

                a.transform.position = start + Vector3.forward * 1.57f;
                Physics.SyncTransforms();
                Click(true);
                await Frames(2);
                Check(a.CurrentHealth == 69 && Clear(), "判伤前无特效");
                await Until(() => a.CurrentHealth < 69, "首击");
                Check(a.CurrentHealth == 53 && sparks.enabled && blade.enabled && Time.timeScale == 0,
                    "首击 16 与亮核同帧");
                float first = edge.GetPosition(0).x;
                Capture("02-first");
                Click(false);
                Press(Key.F);
                await Frames(2);
                Press();
                var vertices = mesh.vertices;
                var colors = flash.colors32;
                double until = Time.realtimeSinceStartupAsDouble + .35;
                while (Time.realtimeSinceStartupAsDouble < until) await Frames(1);
                Check(cards.IsPlaying && Time.timeScale == 0 && vertices.SequenceEqual(mesh.vertices)
                    && colors.SequenceEqual(flash.colors32) && sparks.enabled, "时停保持刃光与碎光");
                Press(Key.Escape);
                await Frames(2);
                Press();
                await Until(() => Clear(), "恢复消散");

                Click(true);
                await Until(() => a.CurrentHealth < 53, "回斩");
                Check(a.CurrentHealth == 35 && first * edge.GetPosition(0).x < 0, "反向回斩 18");
                Capture("03-return");
                a.transform.position = start + new Vector3(0, 0, 1.72f);
                b.transform.position = start + new Vector3(-1.24f, 0, 1.18f);
                c.transform.position = start + new Vector3(1.24f, 0, 1.18f);
                Physics.SyncTransforms();
                await Until(() => a.CurrentHealth < 35, "终结");
                Click(false);
                Check(a.CurrentHealth == 3 && b.CurrentHealth == 37 && c.CurrentHealth == 37
                    && Time.timeScale == 0 && flash.bounds.size.x > 1.7f, "三目标终结各 32、顿帧与分散命中");
                Capture("04-group");
                // 敌人在无目标时会提前退出 Update，恢复追踪以执行击退。
                foreach (var enemy in room.Enemies) enemy.SetTarget(player.transform);
                float z = a.transform.position.z;
                await Until(() => a.transform.position.z > z + .45f, "终结击退");
                Check(a.transform.position.z > z + .45f, "终结击退超过 0.45");
                Capture("05-wave");
                foreach (var enemy in room.Enemies) enemy.SetTarget(null);
                await Frames(48);
                a.transform.position = start + Vector3.left * 5;
                b.transform.position = start + Vector3.right * 5;
                c.transform.position = start + Vector3.forward * 4.1f;
                Physics.SyncTransforms();
                Click(false);
                await Frames(2);
                Press(Key.Space);
                Click(true);
                await Frames(4);
                Press();
                Click(false);
                await Until(() => player.transform.position.z > start.z + 1.5f, "冲刺");
                Check(blade.enabled && !sparks.enabled, "冲刺轨迹无假命中");
                Capture("06-wake");
                await Until(() => c.CurrentHealth < 37, "冲刺斩");
                Check(c.CurrentHealth == 9 && sparks.enabled && Time.timeScale == 0, "冲刺斩 28");
                Capture("07-dash");
                await Until(Clear, "冲刺消散");
                c.transform.position = start + Vector3.right * 6;
                Physics.SyncTransforms();
                Click(true);
                for (int i = 0; i < 15; i++)
                {
                    await Until(() => blade.enabled, "连续出招");
                    await Until(Clear, "连续收招");
                }
                Check(player.transform.childCount == children && mesh == blade.GetComponent<MeshFilter>().sharedMesh
                    && flash == sparks.GetComponent<MeshFilter>().sharedMesh, "连续 15 击后子对象数及网格引用恒定");
                await Until(() => blade.enabled, "禁用前");
                feedback.enabled = false;
                Check(Clear(), "反馈禁用立即清空");
                feedback.enabled = true;
                await Until(() => blade.enabled, "重新启用");
                player.gameObject.SetActive(false);
                Check(Clear(), "角色停用无残留");
                player.gameObject.SetActive(true);
                Click(false);
                await Frames(3);
                Click(true);
                await Until(() => blade.enabled, "角色恢复");
                player.GetComponent<PlayerDamageReceiver>().TryApplyDamage(9999);
                await Frames(3);
                Check(Clear(), "死亡清理");
                await SceneManager.LoadSceneAsync("Demo01");
                await Frames(4);
                Check(!mesh && !flash && !feedback && Time.timeScale == 1, "重开释放旧网格");
                result = 0;
            }
            catch (Exception ex) { Debug.LogException(ex); }
            finally
            {
                InputSystem.onEvent -= Filter;
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(keyboard);
                Time.captureFramerate = fps;
                settings.editorInputBehaviorInPlayMode = focus;
                settings.backgroundBehavior = background;
                EditorApplication.Exit(result);
            }
        }
    }
}
