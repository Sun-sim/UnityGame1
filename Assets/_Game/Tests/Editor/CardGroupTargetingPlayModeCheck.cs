using System;
using System.Collections;
using FateRogue.Cards;
using FateRogue.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

namespace FateRogue.Tests
{
    public static class CardGroupTargetingPlayModeCheck
    {
        private const string RunState = "FateRogue.CardGroupTargeting";

        public static void Run()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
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

                if (state == PlayModeStateChange.EnteredEditMode)
                {
                    SessionState.EraseInt(RunState);
                    EditorApplication.Exit(run == 2 ? 0 : 1);
                }
                else if (state == PlayModeStateChange.EnteredPlayMode)
                {
                    Application.runInBackground = true;
                    var runner = new GameObject("群战选牌验证").AddComponent<Health>();
                    runner.StartCoroutine(Verify());
                    double deadline = EditorApplication.timeSinceStartup + 30;
                    void Tick()
                    {
                        if (!EditorApplication.isPlaying)
                        {
                            EditorApplication.update -= Tick;
                            return;
                        }

                        if (EditorApplication.timeSinceStartup > deadline)
                        {
                            EditorApplication.update -= Tick;
                            Debug.LogError("[群战选牌] 验证超时");
                            EditorApplication.ExitPlaymode();
                            return;
                        }

                        if (EditorApplication.isPaused)
                            EditorApplication.isPaused = false;
                        EditorApplication.QueuePlayerLoopUpdate();
                    }
                    EditorApplication.update += Tick;
                }
            };
        }

        private static IEnumerator Verify()
        {
            IEnumerator check = Check();
            while (true)
            {
                try
                {
                    if (!check.MoveNext())
                        break;
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                    EditorApplication.ExitPlaymode();
                    yield break;
                }
                yield return check.Current;
            }

            Debug.Log("[群战选牌] 全部通过");
            SessionState.SetInt(RunState, 2);
            EditorApplication.ExitPlaymode();
        }

        private static IEnumerator Check()
        {
            var settings = InputSystem.settings;
            var focus = settings.editorInputBehaviorInPlayMode;
            var background = settings.backgroundBehavior;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            float scale = Time.timeScale;
            try
            {
                var root = new GameObject("敌人组").transform;
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Enemy.prefab");
                Health Spawn(float x, float z)
                {
                    var enemy = Object.Instantiate(prefab, new Vector3(x, 0f, z), Quaternion.identity, root);
                    return enemy.GetComponent<Health>();
                }

                var rear = Spawn(0f, 3f);
                var front = Spawn(0f, 0f);
                var adjacent = Spawn(1f, 0f);
                var camera = new GameObject("选牌相机").AddComponent<Camera>();
                camera.orthographic = true;
                camera.orthographicSize = 3f;
                camera.transform.position = new Vector3(0f, 0.7f, -8f);
                var hud = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/CardHud.prefab"));
                var play = hud.GetComponent<CardPlayController>();
                var slots = hud.GetComponent<CardSlots>();
                var card = slots.GetCard(0);
                Require(card && card.Damage == 25f, "预置卡伤害异常");
                var wiring = new SerializedObject(play);
                wiring.FindProperty("enemyRoot").objectReferenceValue = root;
                wiring.FindProperty("targetCamera").objectReferenceValue = camera;
                wiring.ApplyModifiedPropertiesWithoutUndo();

                void Click(float x, float y = 0.7f)
                {
                    Vector2 pointer = camera.WorldToScreenPoint(new Vector3(x, y, 0f));
                    Require(camera.pixelRect.Contains(pointer), "测试点超出视口");
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = pointer }.WithButton(MouseButton.Left));
                }

                void Release()
                {
                    InputSystem.QueueStateEvent(mouse, new MouseState());
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                }

                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Digit1));
                yield return null;
                yield return null;
                Require(play.IsPlaying && Time.timeScale == 0f, "未进入时停");
                var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.transform.position = new Vector3(0f, 0.7f, -2f);
                Click(0f);
                yield return null;
                yield return null;
                Require(!play.HighlightedCollider && play.IsPlaying, "射线穿墙");
                wall.SetActive(false);
                Release();
                yield return null;
                Click(0.5f);
                yield return null;
                yield return null;
                Require(!play.HighlightedCollider && play.IsPlaying, "两胶囊之间空隙误选");
                Release();
                yield return null;
                Click(0.4f, 1.35f);
                yield return null;
                yield return null;
                Require(!play.HighlightedCollider && play.IsPlaying, "胶囊包围盒角落误选");
                Release();
                yield return null;
                Click(1f);
                yield return null;
                yield return null;
                Require(play.HighlightedCollider == adjacent.GetComponent<CharacterController>(), "相邻敌人高亮不一致");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
                yield return null;
                yield return null;
                Require(!play.IsPlaying && Time.timeScale == scale && slots.GetCard(0) == card
                    && adjacent.CurrentHealth == adjacent.MaxHealth, "取消高亮后未保牌、恢复时间或出现误伤");
                Debug.Log("[群战选牌] 墙体遮挡、相邻空隙、包围盒空角、相邻点选及取消通过");

                Release();
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Digit1));
                yield return null;
                yield return null;
                Click(1f);
                yield return null;
                yield return null;
                Require(play.HighlightedCollider == adjacent.GetComponent<CharacterController>(), "目标失效前未锁定");
                adjacent.TryApplyDamage(adjacent.CurrentHealth);
                yield return null;
                yield return null;
                Require(!play.IsPlaying && Time.timeScale == scale && slots.GetCard(0) == card, "目标死亡未保牌或解停");
                Release();
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Digit1));
                yield return null;
                yield return null;
                // 模拟尸体仍残留一个普通碰撞体。
                var corpse = adjacent.gameObject.AddComponent<BoxCollider>();
                corpse.center = Vector3.up * 0.7f;
                Click(1f);
                yield return null;
                yield return null;
                Require(!play.HighlightedCollider && play.IsPlaying, "点中尸体");
                Release();
                yield return null;
                Debug.Log("[群战选牌] 高亮期间死亡、释放暂停、保牌与尸体拒选通过");

                int changes = 0;
                slots.SlotsChanged += () => changes++;
                front.transform.position = Vector3.left * 2f;
                Physics.SyncTransforms();
                front.transform.position = Vector3.zero;
                Click(0f);
                yield return null;
                yield return null;
                Require(play.HighlightedCollider == front.GetComponent<CharacterController>()
                    && front.CurrentHealth == front.MaxHealth, "移动后未选最近敌人或提前结算");
                front.transform.position = Vector3.left;
                yield return null;
                Require(play.HighlightedCollider == front.GetComponent<CharacterController>(), "移动后切换了高亮对象");
                double deadline = Time.realtimeSinceStartupAsDouble + 2;
                while (play.IsPlaying && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                yield return null;
                Require(!play.IsPlaying && Time.timeScale == scale && !slots.GetCard(0) && changes == 1
                    && front.CurrentHealth == front.MaxHealth - 25f && rear.CurrentHealth == rear.MaxHealth,
                    "结算对象、伤害、消耗次数或恢复时间异常");
                Debug.Log($"[群战选牌] 重叠点选及移动锁定通过，前排 {front.MaxHealth} → {front.CurrentHealth}，后排 {rear.CurrentHealth}，卡槽更新 {changes} 次");
            }
            finally
            {
                Time.timeScale = scale;
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(keyboard);
                settings.backgroundBehavior = background;
                settings.editorInputBehaviorInPlayMode = focus;
            }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException("[群战选牌] " + message);
        }
    }
}
