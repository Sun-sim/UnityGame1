using System;
using System.IO;
using FateRogue.Cards;
using FateRogue.Combat;
using FateRogue.Rooms;
using FateRogue.UI;
using System.Reflection;
using FateRogue.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace FateRogue.Tests
{
    public static class CardEffectsCheck
    {
        private const string Flag = "FateRogue.CardFX";

        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/_Game/Scenes/Demo01.unity");
            Directory.CreateDirectory("Logs/CardFX");
            if (!Application.isBatchMode)
            {
                EditorApplication.ExecuteMenuItem("Window/General/Game");
                EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).maximized = true;
            }
            SessionState.SetBool(Flag, true);
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        private static void Register()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Flag, false))
                    return;
                SessionState.EraseBool(Flag);
                double deadline = EditorApplication.timeSinceStartup + 80;
                void Tick()
                {
                    if (EditorApplication.isPaused)
                        EditorApplication.isPaused = false;
                    EditorApplication.QueuePlayerLoopUpdate();
                    if (EditorApplication.timeSinceStartup > deadline)
                    {
                        Debug.LogError("[CardFX] 超时");
                        EditorApplication.Exit(1);
                    }
                }
                EditorApplication.update += Tick;
                Verify();
            };
        }

        private static async Awaitable Frames(int count = 2)
        {
            while (count-- > 0)
                await Awaitable.NextFrameAsync();
        }

        private static void Check(bool ok, string description)
        {
            if (!ok)
                throw new InvalidOperationException("[CardFX] " + description);
            Debug.Log("[CardFX] 通过 " + description);
        }

        private static async void Verify()
        {
            int result = 1;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            // 批处理只接受测试设备的状态事件，防止真实鼠标切换 Mouse.current。
            void Filter(InputEventPtr evt, InputDevice device)
            {
                if (!evt.IsA<StateEvent>() && !evt.IsA<DeltaStateEvent>()) return;
                if ((device is Mouse && device != mouse) || (device is Keyboard && device != keyboard))
                    evt.handled = true;
            }
            InputSystem.onEvent += Filter;
            var settings = InputSystem.settings;
            var focus = settings.editorInputBehaviorInPlayMode;
            var background = settings.backgroundBehavior;
            int fps = Time.captureFramerate;
            float scale = Time.timeScale;
            try
            {
                Application.runInBackground = true;
                settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                Time.captureFramerate = 60;
                Time.timeScale = 1;
                await Frames(8);
                Debug.Log($"[CardFX] 画幅 {Screen.width}x{Screen.height}");
                void Press(params Key[] keys) => InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
                Press(Key.Enter);
                await Frames();
                Press();
                await Frames(6);
                var play = Object.FindFirstObjectByType<CardPlayController>();
                var slots = play.GetComponent<CardSlots>();
                var card = slots.GetCard(0);
                var player = Object.FindFirstObjectByType<PlayerCombat>();
                var hud = play.GetComponent<DemoCardHud>();
                T Read<T>(string field) => (T)typeof(DemoCardHud)
                    .GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(hud);
                var run = Object.FindFirstObjectByType<DemoRun>();
                var room = Object.FindFirstObjectByType<SingleCombatRoom>();
                var hp = room.Enemies[0].GetComponent<Health>();
                var other = room.Enemies[1].GetComponent<Health>();
                if (!Camera.main.pixelRect.Contains(Aim(other)))
                {
                    Debug.Log($"[CardFX] 左侧目标在画外 {Aim(other)}，移至可见位置");
                    other.transform.position = hp.transform.position + Vector3.left * 1.5f;
                }
                Check(card && !slots.GetCard(1), "单卡开局");
                void Move(Vector2 p, bool down = false) => InputSystem.QueueStateEvent(mouse,
                    new MouseState { position = p }.WithButton(MouseButton.Left, down));
                Vector2 Aim(Health target) => Camera.main.WorldToScreenPoint(target.transform.position + Vector3.up * .7f);
                Vector2 Hand(float x)
                {
                    float s = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
                    return new Vector2(Screen.width / 2f + x * s, 155 * s);
                }
                async Awaitable Open()
                {
                    Press(Key.F);
                    await Frames();
                    Press();
                    // 时停时批处理的渲染帧数不能代表 HUD 经过的非缩放时间。
                    float ready = Time.unscaledTime + .26f;
                    while (Time.unscaledTime < ready) await Frames(1);
                    Check(play.IsPlaying && Time.timeScale == 0, "F 展开并时停");
                }
                async Awaitable Cancel()
                {
                    Press(Key.Escape);
                    await Frames();
                    Press();
                    await Frames();
                }
                void Shot(string name)
                {
                    if (!Application.isBatchMode)
                        ScreenCapture.CaptureScreenshot(Path.GetFullPath("Logs/CardFX/" + name + ".png"));
                }

                await Open();
                Move(Hand(0), true);
                await Frames();
                Check(Read<int>("drag") == 0, "单卡中央抓取");
                await Cancel();
                Move(Vector2.zero);
                await Frames();
                Check(slots.TryEquip(card), "补齐双卡");
                await Open();
                Shot("01-fan");
                await Frames(3);
                Vector3 hero = player.transform.position, enemy = hp.transform.position;
                Move(Hand(85));
                float raised = Time.unscaledTime + .18f;
                while (Time.unscaledTime < raised) await Frames(1);
                Debug.Log($"[CardFX] 悬停 {Read<int>("hover")} 抬升 {Read<float[]>("lift")[1]} 玩家偏移 {hero - player.transform.position} 敌人偏移 {enemy - hp.transform.position}");
                Check(Read<int>("hover") == 1 && Read<float[]>("lift")[1] > .5f &&
                    hero == player.transform.position && enemy == hp.transform.position, "时停抬升且敌我冻结");
                Shot("02-hover");
                await Frames(3);
                Move(Hand(85), true);
                await Frames();
                Move(new Vector2(Screen.width * .42f, Screen.height * .44f), true);
                await Frames(9);
                Check(Read<int>("drag") == 1 && !play.HighlightedCollider, "拖至空地");
                Shot("03-drag");
                await Frames(3);
                Move(Aim(other), true);
                await Frames(4);
                Check(Read<Collider>("focus") == other.GetComponent<CharacterController>(), "锁定左侧");
                Move(Aim(hp), true);
                await Frames(10);
                Check(Read<Collider>("focus") == hp.GetComponent<CharacterController>(), "切换锁定");
                Shot("04-lock");
                await Frames(3);
                float before = hp.CurrentHealth;
                Move(Aim(hp));
                await Frames(2);
                while (play.IsPlaying && play.HighlightProgress < .52f) await Frames(1);
                Check(Time.timeScale == 0 && hp.CurrentHealth == before && Read<float>("impact") < 0, "聚能不提前命中");
                Shot("05-cast");
                while (play.IsPlaying) await Frames(1);
                Shot("06-impact");
                await Frames(6);
                Check(Read<float>("impact") >= 0 && hp.CurrentHealth == before - card.Damage &&
                    !slots.GetCard(1) && slots.GetCard(0), "成功反馈及单次扣血消耗");
                await Open();
                Move(Hand(0), true);
                await Frames();
                Move(Aim(hp), true);
                await Frames();
                Move(Aim(hp));
                await Frames();
                await Cancel();
                Check(Read<float>("impact") < 0 && slots.GetCard(0) && hp.CurrentHealth == before - card.Damage,
                    "演出中取消无命中");
                foreach (var member in room.Enemies)
                    if (member != room.Enemies[0]) member.GetComponent<Health>().TryApplyDamage(9999);
                hp.TryApplyDamage(hp.CurrentHealth - 1);
                await Open();
                Move(Hand(0), true);
                await Frames();
                Move(Aim(hp), true);
                await Frames();
                Move(Aim(hp));
                await Frames();
                while (play.IsPlaying) await Frames(1);
                Check(hp.IsDead && !slots.GetCard(0) && Time.timeScale == 1, "末敌击杀恢复");
                Press(Key.F);
                await Frames();
                Press();
                Check(!play.IsPlaying && !Read<Collider>("focus"), "空槽无时停与锁定");
                while (run.Pack == 1) await Frames(1);
                Check(Time.unscaledTime - Read<float>("impact") > .52f, "换波无命中残留");
                room = Object.FindFirstObjectByType<SingleCombatRoom>();
                Check(slots.TryEquip(card), "下一波补充单卡");
                hp = room.Enemies[3].GetComponent<Health>();
                hp.transform.position = new Vector3(0, 0, 2);
                foreach (var member in room.Enemies)
                    if (member.GetComponent<Health>() != hp) member.GetComponent<Health>().TryApplyDamage(9999);
                hp.TryApplyDamage(hp.CurrentHealth - 1);
                await Open();
                Move(Hand(0), true);
                await Frames();
                Move(Aim(hp), true);
                await Frames();
                Move(Aim(hp));
                await Frames();
                while (play.IsPlaying) await Frames(1);
                await Frames(5);
                Check(hp.IsDead && !play.enabled && Read<float>("impact") < 0 && Time.timeScale == 1,
                    "房间末敌死亡，结算界面清除演出");
                await SceneManager.LoadSceneAsync("Demo01");
                await Frames(4);
                Check(!hud && Time.timeScale == 1 && Object.FindFirstObjectByType<DemoRun>().State == DemoRun.Phase.Title,
                    "重开无旧界面和时停");
                Debug.Log("[CardFX] 全部通过");
                result = 0;
            }
            catch (Exception error)
            {
                Debug.LogException(error);
            }
            finally
            {
                InputSystem.onEvent -= Filter;
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(keyboard);
                settings.editorInputBehaviorInPlayMode = focus;
                settings.backgroundBehavior = background;
                Time.captureFramerate = fps;
                Time.timeScale = scale;
                if (!Application.isBatchMode)
                    EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).maximized = false;
                EditorApplication.Exit(result);
            }
        }
    }
}
