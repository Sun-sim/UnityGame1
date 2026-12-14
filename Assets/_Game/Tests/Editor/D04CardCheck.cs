using System;
using System.IO;
using FateRogue.Cards;
using FateRogue.Combat;
using FateRogue.Core;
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
    public static class D04CardCheck
    {
        private const string Flag = "FateRogue.D04";

        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/_Game/Scenes/TravelerDusk.unity");
            var hud = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Game/Prefabs/DemoCards/DemoCardHud.prefab"));
            var root = new GameObject("测试敌人组").transform;
            var enemy = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Enemy.prefab");
            var player = Object.FindFirstObjectByType<PlayerCombat>();
            foreach (var offset in new[] { new Vector3(0, 0, 1.6f), new Vector3(3, 0, 2), new Vector3(-3, 0, 2) })
                Object.Instantiate(enemy, player.transform.position + offset, Quaternion.Euler(0, 180, 0), root);
            var wiring = new SerializedObject(hud.GetComponent<CardPlayController>());
            wiring.FindProperty("enemyRoot").objectReferenceValue = root;
            wiring.ApplyModifiedPropertiesWithoutUndo();
            if (!Application.isBatchMode)
                EditorApplication.ExecuteMenuItem("Window/General/Game");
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
                        Debug.LogError("[D04] 超时");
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
                throw new InvalidOperationException("[D04] " + description);
            Debug.Log("[D04] 通过 " + description);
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
            if (Application.isBatchMode) InputSystem.onEvent += Filter;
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
                Time.timeScale = .75f;
                await Frames(8);
                var play = Object.FindFirstObjectByType<CardPlayController>();
                var slots = play.GetComponent<CardSlots>();
                var card = slots.GetCard(0);
                var player = Object.FindFirstObjectByType<PlayerCombat>();
                var stop = player.GetComponent<HitStop>();
                var root = GameObject.Find("测试敌人组").transform;
                var hp = root.GetChild(0).GetComponent<Health>();
                var other = root.GetChild(1).GetComponent<Health>();
                Check(card && slots.TryEquip(card) && slots.GetCard(1), "预置及补充两槽");
                void Press(params Key[] keys) => InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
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
                async Awaitable Drag(Vector2 end)
                {
                    Move(Hand(79));
                    await Frames(10);
                    Move(Hand(79), true);
                    await Frames();
                    Move(end, true);
                    await Frames();
                }
                void Shot(string name)
                {
                    if (!Application.isBatchMode)
                        ScreenCapture.CaptureScreenshot(Path.GetFullPath("Logs/D04-" + name + ".png"));
                }

                Move(Aim(hp));
                await Frames();
                player.transform.rotation = Quaternion.LookRotation(Vector3.forward);
                Check(player.TryAttack(), "旅者开始首段攻击");
                await Open();
                Check(hp.CurrentHealth == 60, "攻击前摇冻结");
                await Cancel();
                await Frames(45);
                Check(hp.CurrentHealth == 44, $"取消续播首击仅扣 16，实际生命 {hp.CurrentHealth}，玩家 {player.transform.position}，目标 {hp.transform.position}，倍率 {Time.timeScale}");
                stop.Request(.4f);
                await Open();
                double end = Time.realtimeSinceStartupAsDouble + .45;
                while (Time.realtimeSinceStartupAsDouble < end)
                    await Frames();
                Check(Time.timeScale == 0 && play.IsPlaying, "顿帧结束后继续持有选牌暂停");
                Shot("fan");
                await Frames(4);
                Move(Hand(79));
                await Frames(12);
                Shot("hover");
                await Frames(4);
                Move(Hand(79), true);
                await Frames();
                Move(Aim(hp), true);
                await Frames(4);
                Check(play.HighlightedCollider == hp.GetComponent<CharacterController>(), "拖动锁定合法敌人");
                Shot("aim");
                await Frames(4);
                await Cancel();
                await Frames(65);
                Check(!play.IsPlaying && Time.timeScale == .75f && slots.GetCard(1) && hp.CurrentHealth == 44,
                    "拖动中取消，长按不触发普攻");
                Move(Aim(hp));
                await Frames();
                await Open();
                var empty = new Vector2(10, 10);
                await Drag(empty);
                Move(empty);
                await Frames(3);
                Check(!play.IsPlaying && slots.GetCard(1) && Time.timeScale == .75f, $"空放保牌，选牌 {play.IsPlaying}，剩余 {slots.GetCard(1)}，倍率 {Time.timeScale}，指针 {mouse.position.ReadValue()}");
                await Open();
                await Drag(Aim(other));
                Move(Aim(other));
                await Frames();
                Check(play.IsPlaying && play.HighlightedCollider, "目标失效前已开始演出");
                other.gameObject.SetActive(false);
                await Frames(3);
                Check(!play.IsPlaying && slots.GetCard(1) && Time.timeScale == .75f, "目标失效保牌");
                other.gameObject.SetActive(true);
                await Open();
                int changes = 0;
                slots.SlotsChanged += () => changes++;
                await Drag(Aim(hp));
                Move(Aim(hp));
                await Frames(7);
                Check(play.IsPlaying && Time.timeScale == 0 && hp.CurrentHealth == 44, "演出期间持续占用，延迟结算");
                Shot("cast");
                await Frames(11);
                Shot("impact");
                double deadline = Time.realtimeSinceStartupAsDouble + 2;
                while (play.IsPlaying && Time.realtimeSinceStartupAsDouble < deadline) await Frames(1);
                await Frames(8);
                Check(!play.IsPlaying && slots.GetCard(0) && !slots.GetCard(1) && changes == 1
                    && hp.CurrentHealth == 19 && Time.timeScale == .75f, "第二槽只消耗一次，44 → 19，无额外普攻");
                await Open();
                stop.Request(.4f);
                play.enabled = false;
                Check(!play.IsPlaying && Time.timeScale == 0, "禁用时仍保留顿帧");
                stop.enabled = false;
                Check(Time.timeScale == .75f, "最后句柄释放恢复 0.75");
                play.enabled = true;
                await Open();
                var scene = SceneManager.CreateScene("D04 卸载检查");
                SceneManager.MoveGameObjectToScene(play.gameObject, scene);
                await SceneManager.UnloadSceneAsync(scene);
                Check(!play && Time.timeScale == .75f, "选牌期间卸载恢复时间");
                Debug.Log("[D04] 全部通过");
                result = 0;
            }
            catch (Exception error)
            {
                Debug.LogException(error);
            }
            finally
            {
                if (Application.isBatchMode) InputSystem.onEvent -= Filter;
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(keyboard);
                settings.editorInputBehaviorInPlayMode = focus;
                settings.backgroundBehavior = background;
                Time.captureFramerate = fps;
                Time.timeScale = scale;
                EditorApplication.Exit(result);
            }
        }
    }
}
