using System;
using System.Collections;
using FateRogue.Cards;
using FateRogue.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

namespace FateRogue.Tests
{
    public static class RoundOnePlayModeCheck
    {
        private const string Running = "FateRogue.RoundOne.Running";
        private const string ExitCode = "FateRogue.RoundOne.ExitCode";

        public static void BuildAndRun()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(RoundOneSceneBuilder.ScenePath))
                EditorSceneManager.OpenScene(RoundOneSceneBuilder.ScenePath);
            else
                RoundOneSceneBuilder.Build();
            SessionState.SetInt(ExitCode, 1);
            SessionState.SetBool(Running, true);
            EditorApplication.isPlaying = true;
        }

        [InitializeOnLoadMethod]
        private static void Register()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(Running, false))
                return;

            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                var controls = UnityEngine.Object.FindFirstObjectByType<RoundOneTestControls>();
                if (controls)
                    controls.StartCoroutine(Run(controls));
                else
                    Finish(new InvalidOperationException("Integration test controls are missing."));
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                int code = SessionState.GetInt(ExitCode, 1);
                SessionState.EraseBool(Running);
                SessionState.EraseInt(ExitCode);
                EditorApplication.Exit(code);
            }
        }

        private static IEnumerator Run(RoundOneTestControls controls)
        {
            IEnumerator checks = Check(controls);
            Exception failure = null;
            while (true)
            {
                bool next;
                try
                {
                    next = checks.MoveNext();
                }
                catch (Exception exception)
                {
                    failure = exception;
                    break;
                }

                if (!next)
                    break;
                yield return checks.Current;
            }

            (checks as IDisposable)?.Dispose();
            Finish(failure);
        }

        private static void Finish(Exception failure)
        {
            if (failure == null)
                Debug.Log("[Round1] PASS: all Play Mode integration checks");
            else
                Debug.LogException(failure);

            SessionState.SetInt(ExitCode, failure == null ? 0 : 1);
            EditorApplication.isPlaying = false;
        }

        private static IEnumerator Check(RoundOneTestControls controls)
        {
            var settings = InputSystem.settings;
            var previousEditorInput = settings.editorInputBehaviorInPlayMode;
            var previousBackgroundInput = settings.backgroundBehavior;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            int previousCaptureRate = Time.captureFramerate;
            float previousTimeScale = Time.timeScale;
            Time.captureFramerate = 60;
            try
            {
                yield return null;
                Transform player = controls.Player.transform;
                Camera camera = controls.GameplayCamera;
                Vector3 offset = camera.transform.position - player.position;
                Require(offset.y > 0f && Vector3.Angle(camera.transform.forward, -offset) < 1f,
                    "Camera must face the player from its elevated offset.");

                Key[][] directions =
                {
                    new[] { Key.W }, new[] { Key.W, Key.D }, new[] { Key.D }, new[] { Key.S, Key.D },
                    new[] { Key.S }, new[] { Key.S, Key.A }, new[] { Key.A }, new[] { Key.W, Key.A }
                };
                Vector3[] axes =
                {
                    Vector3.forward, Vector3.forward + Vector3.right, Vector3.right, Vector3.back + Vector3.right,
                    Vector3.back, Vector3.back + Vector3.left, Vector3.left, Vector3.forward + Vector3.left
                };
                float cardinalDistance = 0f;
                for (int i = 0; i < directions.Length; i++)
                {
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(directions[i]));
                    yield return null;
                    yield return null;
                    Vector3 start = player.position;
                    yield return null;
                    Vector3 movement = player.position - start;
                    movement.y = 0f;
                    Require(movement.magnitude > 0.01f && Vector3.Angle(movement, axes[i]) < 2f,
                        $"Movement direction failed for input index {i}: {movement}, delta {Time.deltaTime:F4}, key {keyboard[directions[i][0]].isPressed}.");
                    if (i == 0)
                        cardinalDistance = movement.magnitude;
                    Require(Mathf.Abs(movement.magnitude - cardinalDistance) < 0.01f,
                        "Diagonal movement speed differs from cardinal movement.");
                }

                Time.timeScale = 0f;
                Vector3 pausedPosition = player.position;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.D));
                yield return null;
                yield return null;
                Require(Vector3.Distance(player.position, pausedPosition) < 0.001f, "Player moved during pause.");

                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                Time.timeScale = previousTimeScale;
                yield return null;
                yield return null;
                Require(Vector3.Distance(player.position, pausedPosition) < 0.01f, "Paused input was replayed.");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.S));
                yield return null;
                yield return null;
                yield return null;
                Require(pausedPosition.z - player.position.z > 0.01f, "Movement did not resume.");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
                yield return null;

                Require(Vector3.Distance(camera.transform.position - player.position, offset) < 0.01f,
                    "Follow camera did not retain its offset.");
                Vector3 screen = camera.WorldToScreenPoint(player.position + Vector3.right * 2f);
                Require(screen.z > 0f && camera.pixelWidth > 0 && camera.pixelHeight > 0, "Invalid Game view projection.");
                InputSystem.QueueStateEvent(mouse, new MouseState { position = new Vector2(screen.x, screen.y) });
                yield return null;
                yield return null;
                Require(Vector3.Angle(player.forward, Vector3.right) < 3f, "Player did not face the mouse.");
                Debug.Log("[Round1] PASS: eight-way movement, normalized speed, pause/resume, mouse and follow camera");

                CheckCombatAndCards(controls);
                Debug.Log("[Round1] PASS: damage, death, slot capacity, HUD, cancel, rejection and single consumption");
            }
            finally
            {
                Time.timeScale = previousTimeScale;
                Time.captureFramerate = previousCaptureRate;
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(keyboard);
                settings.backgroundBehavior = previousBackgroundInput;
                settings.editorInputBehaviorInPlayMode = previousEditorInput;
            }
        }

        private static void CheckCombatAndCards(RoundOneTestControls controls)
        {
            var target = controls.Target;
            var slots = controls.CardSlots;
            var hud = slots.GetComponentInChildren<Text>();
            var card = controls.TestCard;
            int deaths = 0;
            void OnDeath() => deaths++;

            target.Died += OnDeath;
            try
            {
                Require(!target.TryApplyDamage(float.NaN) && !target.TryApplyDamage(float.PositiveInfinity)
                    && !target.TryApplyDamage(0f) && !target.TryApplyDamage(-1f), "Invalid damage was accepted.");
                Require(target.TryApplyDamage(25f) && Mathf.Approximately(target.CurrentHealth, target.MaxHealth - 25f),
                    "Direct damage did not reduce health.");
                Require(slots.Capacity == 2 && slots.GetCard(0) == card && slots.GetCard(1) == null,
                    "Unexpected starting slots.");
                Require(hud && hud.text.Contains("伤害测试卡") && hud.text.Contains("空槽"), "卡槽未正确显示中文卡名和空槽。");
                Require(hud.font && hud.font.HasCharacter('测') && hud.font.HasCharacter('槽'), "卡槽字体缺少中文字形。");
                Require(slots.TryEquip(card) && !slots.TryEquip(card), "Capacity limit failed.");
                Require(!hud.text.Contains("空槽"), "卡槽未显示新增卡牌。");

                var pause = new PauseProbe();
                Require(slots.TryBeginPlay(0, pause, out var cancelled) && slots.TryCancelPlay(cancelled)
                    && pause.Releases == 1 && slots.GetCard(0) == card && !slots.TryConfirmPlay(cancelled, target),
                    "Cancellation did not keep the card and release the pause handle.");
                Require(slots.TryBeginPlay(0, pause, out var rejected) && !slots.TryConfirmPlay(rejected, null)
                    && pause.Releases == 2 && slots.GetCard(0) == card, "Rejected play consumed the card.");
                float before = target.CurrentHealth;
                Require(slots.TryBeginPlay(0, pause, out var confirmed) && slots.TryConfirmPlay(confirmed, target)
                    && pause.Releases == 3 && !slots.TryConfirmPlay(confirmed, target) && slots.GetCard(0) == null
                    && Mathf.Approximately(target.CurrentHealth, before - card.Damage),
                    "Card effect or single consumption failed.");
                Require(hud.text.Contains("空槽"), "卡牌消耗后卡槽未更新。");
                Require(target.TryApplyDamage(target.MaxHealth) && target.IsDead && target.CurrentHealth == 0f
                    && deaths == 1 && !target.TryApplyDamage(1f) && deaths == 1, "Death was not applied exactly once.");
                Require(slots.TryBeginPlay(1, pause, out var afterDeath) && !slots.TryConfirmPlay(afterDeath, target)
                    && pause.Releases == 4 && slots.GetCard(1) == card, "Dead target did not reject the card safely.");
            }
            finally
            {
                target.Died -= OnDeath;
            }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException("[Round1] " + message);
        }

        private sealed class PauseProbe : IWorldPause
        {
            public int Releases { get; private set; }

            public IDisposable AcquirePause() => new Handle(this);

            private sealed class Handle : IDisposable
            {
                private PauseProbe owner;

                public Handle(PauseProbe owner) => this.owner = owner;

                public void Dispose()
                {
                    if (owner == null)
                        return;

                    owner.Releases++;
                    owner = null;
                }
            }
        }
    }
}
