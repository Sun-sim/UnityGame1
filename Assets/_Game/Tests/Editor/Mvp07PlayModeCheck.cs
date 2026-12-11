using System;
using System.Collections;
using FateRogue.Cards;
using FateRogue.Combat;
using FateRogue.Core;
using FateRogue.Enemy;
using FateRogue.Player;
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
                    runner.StartCoroutine(Verify());
                }
                else if (state == PlayModeStateChange.EnteredEditMode)
                {
                    SessionState.EraseInt(RunState);
                    EditorApplication.Exit(run == 2 ? 0 : 1);
                }
            };
        }

        private static IEnumerator Verify()
        {
            IEnumerator check = Check();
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

        private static IEnumerator Check()
        {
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
                Require(Time.timeScale == 0f && play.IsPlaying && label.text.Contains("左键选择敌人"), "1 did not pause and prompt");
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
