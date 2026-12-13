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
    public static class TravelerComboCheck
    {
        const string State = "FateRogue.TravelerCombo";
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/_Game/Scenes/TravelerPreview.unity");
            SessionState.SetBool(State, true);
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        static void Watch()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(State, false)) return;
                SessionState.EraseBool(State);
                Verify();
            };
        }

        static async Awaitable Frames(int count)
        {
            while (count-- > 0) await Awaitable.NextFrameAsync();
        }

        static void Check(bool ok, string label)
        {
            if (!ok) throw new InvalidOperationException(label);
        }

        static async void Verify()
        {
            int result = 1;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            int old = Time.captureFramerate;
            var settings = InputSystem.settings;
            var focus = settings.editorInputBehaviorInPlayMode;
            var background = settings.backgroundBehavior;
            try
            {
                settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                Time.captureFramerate = 60;
                await Frames(3);
                var player = Object.FindFirstObjectByType<PlayerCombat>();
                var room = Object.FindFirstObjectByType<SingleCombatRoom>();
                var cards = Object.FindFirstObjectByType<CardPlayController>();
                var a = room.Enemies[0];
                var b = room.Enemies[1];
                var hp = a.GetComponent<Health>();
                var other = b.GetComponent<Health>();
                foreach (var enemy in room.Enemies) enemy.SetTarget(null);
                var start = player.transform.position;
                a.transform.position = start + new Vector3(-.62f, 0, 1.42f);
                b.transform.position = start + new Vector3(.62f, 0, 1.42f);
                Physics.SyncTransforms();
                var aim = Camera.main.WorldToScreenPoint(start + Vector3.forward * 2);
                void Click(bool down) => InputSystem.QueueStateEvent(mouse, new MouseState { position = aim }.WithButton(MouseButton.Left, down));
                void Press(params Key[] keys) => InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
                async Awaitable Until(Func<bool> ready, string label)
                {
                    double end = Time.realtimeSinceStartupAsDouble + 5;
                    while (!ready() && Time.realtimeSinceStartupAsDouble < end) await Frames(1);
                    Check(ready(), label+" 血量 "+hp.CurrentHealth+"/"+other.CurrentHealth+" 倍率 "+Time.timeScale);
                }

                Click(true);
                await Frames(2);
                Press(Key.Digit1);
                await Frames(3);
                Check(cards.IsPlaying && hp.CurrentHealth == 60, "前摇时停");
                Click(false);
                Press(Key.Escape);
                await Frames(2);
                Press();
                await Until(() => hp.CurrentHealth < 60, "取消后恢复");
                Check(hp.CurrentHealth == 44 && other.CurrentHealth == 44 && Time.timeScale == 0, "多目标首击与顿帧");
                await Until(() => Time.timeScale > 0, "顿帧释放");
                await Frames(6);
                Click(true);
                await Frames(1);
                Click(false);
                await Until(() => hp.CurrentHealth == 26, "缓冲回斩");
                a.transform.position = start + Vector3.back * 3;
                b.transform.position = start + Vector3.back * 1.6f;
                var c = room.Enemies[2];
                c.transform.position = start + Vector3.forward * 1.5f;
                Physics.SyncTransforms();
                c.SetTarget(player.transform);
                var third = c.GetComponent<Health>();
                Click(true);
                await Until(() => third.CurrentHealth < 60, "长按终结");
                Click(false);
                Check(third.CurrentHealth == 28 && hp.CurrentHealth == 26, "终结伤害及背后排除");
                float z = c.transform.position.z;
                await Until(() => c.transform.position.z > z + .45f, "击退");
                c.SetTarget(null);
                await Frames(35);
                Debug.Log("旅者连招验证通过，前摇时停、恢复、多目标、缓冲、长按、终结击退");
                c.transform.position = start + Vector3.forward * 4.1f;
                Physics.SyncTransforms();
                Press(Key.Space);
                Click(true);
                await Frames(3);
                Press();
                Click(false);
                await Until(() => third.IsDead, "冲刺接斩");
                Check(player.transform.position.z > start.z + 2, "冲刺位移");
                Debug.Log("冲刺期间点按接斩通过");
                await Until(() => Time.timeScale > 0, "冲刺顿帧释放");
                await Frames(38);
                a.transform.position = player.transform.position + Vector3.right * 1.6f;
                Physics.SyncTransforms();
                Press(Key.Digit1);
                await Frames(3);
                Check(cards.IsPlaying, "再次选牌");
                Press();
                aim = Camera.main.WorldToScreenPoint(a.transform.position + Vector3.up * .7f);
                Click(true);
                await Until(() => !cards.IsPlaying, "卡牌确认");
                await Frames(42);
                Check(hp.CurrentHealth == 1, "出牌后持续按住左键误攻");
                Click(false);
                await Frames(2);
                Click(true);
                await Until(() => hp.IsDead, "松开重新攻击");
                Click(false);
                Debug.Log("出牌仅扣25，持续按住不误攻，松开后重新攻击通过");
                result = 0;
            }
            catch (Exception ex) { Debug.LogException(ex); }
            finally
            {
                Time.captureFramerate = old;
                settings.editorInputBehaviorInPlayMode = focus;
                settings.backgroundBehavior = background;
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(keyboard);
                EditorApplication.Exit(result);
            }
        }
    }
}
