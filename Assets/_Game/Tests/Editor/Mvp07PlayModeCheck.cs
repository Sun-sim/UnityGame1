using System;
using System.Collections;
using System.Linq;
using FateRogue.Cards;
using FateRogue.Combat;
using FateRogue.Core;
using FateRogue.Enemy;
using FateRogue.Player;
using FateRogue.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace FateRogue.Tests
{
    public static class Mvp07PlayModeCheck
    {
        private const string RunState = "FateRogue.Mvp07.RunState";

        public static void Run()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            if (!Application.isBatchMode)
                EditorApplication.ExecuteMenuItem("Window/General/Game");
            SessionState.SetInt(RunState, 1);
            EditorApplication.EnterPlaymode();
        }

        public static void RunInRoom()
        {
            EditorSceneManager.OpenScene(MvpCombatSceneBuilder.ScenePath);
            SessionState.SetInt(RunState, 3);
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

                if (state == PlayModeStateChange.EnteredPlayMode)
                {
                    Application.runInBackground = true;
                    var runner = new GameObject("Card pause check").AddComponent<Health>();
                    Debug.Log("[MVP-07] Starting Play Mode checks");
                    double deadline = EditorApplication.timeSinceStartup + 30;
                    int startingFrame = Time.frameCount;
                    void EnforceTimeout()
                    {
                        if (!EditorApplication.isPlaying)
                        {
                            EditorApplication.update -= EnforceTimeout;
                            return;
                        }

                        if (EditorApplication.timeSinceStartup <= deadline)
                        {
                            if (EditorApplication.isPaused)
                                EditorApplication.isPaused = false;
                            EditorApplication.QueuePlayerLoopUpdate();
                            return;
                        }

                        EditorApplication.update -= EnforceTimeout;
                        Debug.LogError($"[MVP-07] Play Mode check timed out after {Time.frameCount - startingFrame} frames.");
                        SessionState.SetInt(RunState, -1);
                        EditorApplication.ExitPlaymode();
                    }

                    EditorApplication.update += EnforceTimeout;
                    runner.StartCoroutine(Verify(run == 3 ? CheckRoom() : Check()));
                }
                else if (state == PlayModeStateChange.EnteredEditMode)
                {
                    SessionState.EraseInt(RunState);
                    EditorApplication.Exit(run == 2 ? 0 : 1);
                }
            };
        }

        private static IEnumerator Verify(IEnumerator check)
        {
            while (true)
            {
                object next;
                try
                {
                    if (!check.MoveNext())
                        break;
                    next = check.Current;
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                    SessionState.SetInt(RunState, -1);
                    EditorApplication.ExitPlaymode();
                    yield break;
                }

                yield return next;
            }

            SessionState.SetInt(RunState, 2);
            Debug.Log("[MVP-07] ALL CHECKS PASSED");
            EditorApplication.ExitPlaymode();
        }

        private static IEnumerator CheckRoom()
        {
            var settings = InputSystem.settings;
            var oldFocus = settings.editorInputBehaviorInPlayMode;
            var oldBackground = settings.backgroundBehavior;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                yield return new WaitForFixedUpdate();
                yield return null;
                var room = Object.FindFirstObjectByType<SingleCombatRoom>();
                var play = Object.FindFirstObjectByType<CardPlayController>();
                Require(room && play && room.AliveEnemyCount == 3 && Camera.main, "战斗场景缺少三敌或卡牌接线");
                var slots = play.GetComponent<CardSlots>();
                var card = slots.GetCard(0);
                Require(card, "开局未预置卡牌");
                // 仅测试中补牌，依次验证右、中、左三只移动目标与末次击杀。
                foreach (int index in new[] { 2, 0, 1 })
                {
                    var enemy = room.Enemies[index];
                    var health = enemy.GetComponent<Health>();
                    Require(health.TryApplyDamage(health.CurrentHealth - card.Damage), "无法准备致死卡牌场景");
                    int before = room.AliveEnemyCount;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Digit1));
                    yield return null;
                    yield return null;
                    Require(play.IsPlaying && Time.timeScale == 0f, "真实战斗场景未进入卡牌时停");
                    var frozen = room.Enemies.Select(e => e.transform.position).ToArray();
                    yield return new WaitForSecondsRealtime(0.1f);
                    for (int i = 0; i < frozen.Length; i++)
                        Require(frozen[i] == room.Enemies[i].transform.position, $"选牌时敌人 {i + 1} 仍在移动");
                    var controller = enemy.GetComponent<CharacterController>();
                    Physics.SyncTransforms();
                    Vector3 center = enemy.transform.TransformPoint(controller.center);
                    Vector3 target = Camera.main.WorldToScreenPoint(center);
                    Require(target.z > 0f && Camera.main.pixelRect.Contains(target), $"敌人 {index + 1} 不在测试视口内");
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = new Vector2(target.x, target.y) }.WithButton(MouseButton.Left));
                    yield return null;
                    yield return null;
                    Require(play.HighlightedCollider == controller, $"未高亮指定的敌人 {index + 1}，目标 {target}，视口 {Camera.main.pixelRect}");
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = new Vector2(target.x, target.y) });
                    double deadline = Time.realtimeSinceStartupAsDouble + 2;
                    while (play.IsPlaying && Time.realtimeSinceStartupAsDouble < deadline)
                        yield return null;
                    Require(health.IsDead && room.AliveEnemyCount == before - 1 && !play.IsPlaying
                        && !slots.GetCard(0) && Time.timeScale == 1f, "卡牌击杀、消耗、存活计数或时停恢复异常");
                    if (before > 1)
                        Require(room.State == SingleCombatRoom.Outcome.Fighting && play.enabled && slots.TryEquip(card),
                            "卡牌击杀单只敌人后未能继续战斗或补充测试卡牌");
                }
                Require(room.State == SingleCombatRoom.Outcome.Victory, "卡牌击杀最后一只敌人未触发战斗胜利");
                Require(!play.enabled && !play.IsPlaying && !slots.GetCard(0) && Time.timeScale == 1f,
                    "终局未关闭选牌、消耗卡牌或恢复时间");
                Debug.Log("[MVP-07] 三敌时停、依次选中右中左、逐次消耗与末次卡牌击杀胜利通过");
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(keyboard);
                settings.backgroundBehavior = oldBackground;
                settings.editorInputBehaviorInPlayMode = oldFocus;
            }
        }

        private static IEnumerator Check()
        {
            // 批处理没有聚焦的 Game 视图，与真实房间用例使用相同的输入路由。
            var settings = InputSystem.settings;
            var oldFocus = settings.editorInputBehaviorInPlayMode;
            var oldBackground = settings.backgroundBehavior;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            float initialScale = Time.timeScale;
            try
            {
                Time.timeScale = 0.65f;
                IDisposable firstPause = WorldPause.Shared.AcquirePause();
                IDisposable secondPause = WorldPause.Shared.AcquirePause();
                firstPause.Dispose();
                firstPause.Dispose();
                Require(Time.timeScale == 0f, "duplicate disposal released another handle");
                secondPause.Dispose();
                Require(Time.timeScale == 0.65f, "nested handles lost the original scale");

                var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ground.transform.position = Vector3.down * 0.5f;
                ground.transform.localScale = new Vector3(30f, 1f, 30f);
                var camera = new GameObject("Target camera").AddComponent<Camera>();
                camera.transform.position = new Vector3(4f, 8f, -5f);
                camera.transform.LookAt(Vector3.forward * 1.5f);
                var player = Spawn("Player", Vector3.zero);
                player.GetComponent<PlayerController>().AimCamera = camera;
                var enemy = Spawn("Enemy", Vector3.forward * 3f);
                var brain = enemy.GetComponent<EnemyController>();
                brain.SetTarget(player.transform);
                var health = enemy.GetComponent<Health>();
                var playerHealth = player.GetComponent<PlayerDamageReceiver>().Health;

                Scene cardScene = SceneManager.CreateScene("Card pause scope");
                var hud = Spawn("CardHud", Vector3.zero);
                SceneManager.MoveGameObjectToScene(hud, cardScene);
                var play = hud.GetComponent<CardPlayController>();
                var slots = hud.GetComponent<CardSlots>();
                var card = slots.GetCard(0);
                var label = hud.GetComponentInChildren<Text>();
                var wiring = new SerializedObject(play);
                wiring.FindProperty("enemyRoot").objectReferenceValue = enemy.transform;
                wiring.FindProperty("targetCamera").objectReferenceValue = camera;
                wiring.FindProperty("highlightDuration").floatValue = 0.5f;
                wiring.ApplyModifiedPropertiesWithoutUndo();
                Debug.Log("[MVP-07] Test prefabs wired");
                yield return null;

                Vector3 startEnemy = enemy.transform.position;
                Vector3 startPlayer = player.transform.position;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.D));
                yield return new WaitForSecondsRealtime(0.12f);
                Require(Vector3.Distance(startEnemy, enemy.transform.position) > 0.02f
                    && Vector3.Distance(startPlayer, player.transform.position) > 0.02f, "live controllers did not move");

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Digit1, Key.D));
                yield return null;
                yield return null;
                Require(Time.timeScale == 0f && play.IsPlaying && label.text.Contains("左键选择敌人"),
                    $"选牌未时停或未显示提示，倍率 {Time.timeScale}，选牌 {play.IsPlaying}，提示 {label.text}");
                startEnemy = enemy.transform.position;
                startPlayer = player.transform.position;
                float frozenPlayerHealth = playerHealth.CurrentHealth;
                yield return new WaitForSecondsRealtime(0.12f);
                Require(startEnemy == enemy.transform.position && startPlayer == player.transform.position
                    && playerHealth.CurrentHealth == frozenPlayerHealth, "movement or enemy damage while paused");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
                yield return null;
                yield return null;
                Require(!play.IsPlaying && slots.GetCard(0) == card && Time.timeScale == 0.65f, "Esc did not preserve card and restore scale");
                Debug.Log("[MVP-07] live movement, pause, HUD selection and Esc passed");

                brain.SetTarget(null);
                player.transform.position = Vector3.zero;
                enemy.transform.position = Vector3.forward * 1.35f;
                Physics.SyncTransforms();
                Vector2 enemyPointer = camera.WorldToScreenPoint(enemy.transform.position + Vector3.up * 0.7f);
                Require(Physics.Raycast(camera.ScreenPointToRay(enemyPointer), out RaycastHit aimHit)
                    && aimHit.collider.transform.IsChildOf(enemy.transform), "test camera has no clear ray to the enemy");
                float before = health.CurrentHealth;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Digit1));
                yield return null;
                yield return null;
                Require(play.IsPlaying && Time.timeScale == 0f, "second 1 did not start selection");
                InputSystem.QueueStateEvent(mouse, new MouseState { position = enemyPointer }.WithButton(MouseButton.Left));
                yield return null;
                yield return null;
                Require(play.HighlightedCollider && label.text.Contains("释放中") && health.CurrentHealth == before
                    && Time.timeScale == 0f, $"left click did not start a deferred highlight (pointer {mouse.position.ReadValue()}, expected {enemyPointer}, rect {camera.pixelRect})");
                float firstProgress = play.HighlightProgress;
                yield return new WaitForSecondsRealtime(0.08f);
                Require(play.HighlightProgress > firstProgress && Time.timeScale == 0f, "highlight failed to advance in real time");
                InputSystem.QueueStateEvent(mouse, new MouseState { position = enemyPointer });
                yield return null;
                yield return null;
                // Force settlement only after the second left edge has entered the same input update.
                void SettleOnPress()
                {
                    if (!mouse.leftButton.isPressed)
                        return;

                    InputSystem.onAfterUpdate -= SettleOnPress;
                    wiring.Update();
                    wiring.FindProperty("highlightDuration").floatValue = 0.05f;
                    wiring.ApplyModifiedPropertiesWithoutUndo();
                }

                InputSystem.onAfterUpdate += SettleOnPress;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = enemyPointer }.WithButton(MouseButton.Left));
                yield return null;
                yield return null;
                InputSystem.onAfterUpdate -= SettleOnPress;
                Require(Time.timeScale == 0.65f && !play.IsPlaying && slots.GetCard(0) == null
                    && health.CurrentHealth == before - card.Damage, "damage/consumption or settlement-frame attack");
                yield return new WaitForSecondsRealtime(0.1f);
                Require(health.CurrentHealth == before - card.Damage, "holding confirm repeated damage");
                InputSystem.QueueStateEvent(mouse, new MouseState { position = enemyPointer });
                yield return null;
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = enemyPointer }.WithButton(MouseButton.Left));
                yield return null;
                yield return null;
                Require(health.CurrentHealth < before - card.Damage, "fresh post-resume click did not attack");
                Debug.Log("[MVP-07] unscaled highlight, single settlement, no bonus basic attack, fresh click passed");

                Require(slots.TryEquip(card), "cannot reset test card");
                wiring.Update();
                wiring.FindProperty("highlightDuration").floatValue = 0.5f;
                wiring.ApplyModifiedPropertiesWithoutUndo();
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                InputSystem.QueueStateEvent(mouse, new MouseState { position = enemyPointer });
                yield return null;
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Digit1));
                yield return null;
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = enemyPointer }.WithButton(MouseButton.Left));
                yield return null;
                yield return null;
                Require(play.HighlightedCollider, "second confirmation missed");
                enemy.SetActive(false);
                yield return null;
                yield return null;
                Require(slots.GetCard(0) == card && !play.IsPlaying && Time.timeScale == 0.65f, "invalidated target consumed or leaked pause");
                enemy.SetActive(true);

                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Digit1));
                yield return null;
                yield return null;
                Require(play.IsPlaying && Time.timeScale == 0f, "did not pause before unload");
                yield return SceneManager.UnloadSceneAsync(cardScene);
                Require(!hud && Time.timeScale == 0.65f, "scene unload did not restore original time scale");
                Debug.Log("[MVP-07] invalid target, nested handles and scene unload passed");
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(keyboard);
                settings.backgroundBehavior = oldBackground;
                settings.editorInputBehaviorInPlayMode = oldFocus;
                Time.timeScale = initialScale;
            }
        }

        private static GameObject Spawn(string prefab, Vector3 position)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/{prefab}.prefab");
            return Object.Instantiate(asset, position, Quaternion.identity);
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException("[MVP-07] " + message);
        }

    }
}
