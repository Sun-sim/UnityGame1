using System;
using System.IO;
using System.Linq;
using System.Reflection;
using FateRogue.Cards;
using FateRogue.Combat;
using FateRogue.Core;
using FateRogue.Enemy;
using FateRogue.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FateRogue.Tests
{
    public static class D03EnemyCheck
    {
        private const string Key = "FateRogue.D03";
        private static Transform root;
        private static PlayerDamageReceiver player;
        private static CardPlayController cards;
        private static readonly Vector3 PlayerStart = new Vector3(0f, .08f, -2f);

        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/_Game/Scenes/TravelerDusk.unity");
            SessionState.SetBool(Key, true);
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        private static void Register()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key, false))
                    return;
                SessionState.EraseBool(Key);
                Verify();
            };
        }

        private static EnemyController Spawn(string name, float distance, float x = 0)
        {
            string path = name == "Enemy" ? "Enemy" : "DemoEnemies/" + name;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/" + path + ".prefab");
            var instance = Object.Instantiate(prefab, PlayerStart + new Vector3(x, 0, distance),
                Quaternion.LookRotation(Vector3.back), root);
            var enemy = instance.GetComponent<EnemyController>();
            enemy.SetTarget(player.transform);
            Physics.SyncTransforms();
            return enemy;
        }

        private static async Awaitable Frames(int count)
        {
            while (count-- > 0)
                await Awaitable.NextFrameAsync();
        }

        private static void Check(bool ok, string label)
        {
            if (!ok) throw new InvalidOperationException(label);
            Debug.Log("D03 通过 " + label);
        }

        private static void Place(Vector3 position)
        {
            player.transform.position = position;
            Physics.SyncTransforms();
        }

        private static bool Warning(EnemyController enemy) =>
            enemy.GetComponentsInChildren<LineRenderer>().Any(line => line.enabled);

        private static Transform Bolt(EnemyController enemy) =>
            enemy.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name.Contains("Orb(Clone)"));

        private static void CheckCard(EnemyController enemy)
        {
            var method = typeof(CardPlayController).GetMethod("SelectTarget", BindingFlags.NonPublic | BindingFlags.Instance);
            Vector3 point = enemy.GetComponent<CharacterController>().bounds.center;
            method.Invoke(cards, new object[] { (Vector2)Camera.main.WorldToScreenPoint(point) });
            Check(cards.HighlightedCollider == enemy.GetComponent<CharacterController>(), "卡牌射线选中 " + enemy.name);
        }

        private static async void Verify()
        {
            int result = 1;
            int previousRate = Time.captureFramerate;
            try
            {
                Time.captureFramerate = 60;
                Application.runInBackground = true;
                await Frames(5);
                player = Object.FindFirstObjectByType<PlayerDamageReceiver>();
                Check(player && Camera.main, "暗林旅者与战斗镜头");
                Place(PlayerStart);
                root = new GameObject("D03测试敌人").transform;
                cards = new GameObject("D03选牌检查").AddComponent<CardPlayController>();
                var wiring = new SerializedObject(cards);
                wiring.FindProperty("enemyRoot").objectReferenceValue = root;
                wiring.ApplyModifiedPropertiesWithoutUndo();
                var stop = root.gameObject.AddComponent<HitStop>();
                float hp = player.Health.CurrentHealth;
                var ranger = Spawn("Ranger", 5f);
                await Frames(23);
                CheckCard(ranger);
                Check(Warning(ranger) && player.Health.CurrentHealth == hp, "远程起手有预警");
                Capture("01-Ranger");
                await Frames(24);
                var bolt = Bolt(ranger);
                Check(bolt, "远程弹道生成");
                Vector3 frozen = bolt.position;
                using (WorldPause.Shared.AcquirePause())
                {
                    stop.Request(.04f);
                    double until = Time.realtimeSinceStartupAsDouble + .12;
                    while (Time.realtimeSinceStartupAsDouble < until)
                        await Frames(1);
                    Check(Time.timeScale == 0 && bolt.position == frozen, "顿帧结束后卡牌时停继续冻结弹道");
                }
                Capture("02-Bolt");
                await Frames(65);
                Check(player.Health.CurrentHealth == hp - 12 && !Bolt(ranger), "远程只结算一次");
                hp = player.Health.CurrentHealth;
                Place(PlayerStart + Vector3.forward * 3f);
                Vector3 before = ranger.transform.position;
                await Frames(20);
                Check(ranger.transform.position.z > before.z + .1f, "贴身后远程后撤");
                Place(PlayerStart);
                await Frames(38);
                Check(Warning(ranger), "冷却后进入下一次蓄力");
                Place(PlayerStart + Vector3.right * 2.5f);
                await Frames(85);
                Check(player.Health.CurrentHealth == hp, "横移躲过锁向弹道");
                Object.Destroy(ranger.gameObject);
                await Frames(2);
                Place(PlayerStart);
                var elite = Spawn("Elite", 4.6f);
                await Frames(30);
                CheckCard(elite);
                Check(Warning(elite), "精英突进预警");
                Capture("03-Elite");
                Quaternion locked = elite.transform.rotation;
                Place(PlayerStart + Vector3.right * 2.3f);
                await Frames(28);
                Check(Quaternion.Angle(elite.transform.rotation, locked) < .1f, "突进锁向");
                var pausePosition = elite.transform.position;
                using (WorldPause.Shared.AcquirePause())
                {
                    await Frames(15);
                    Check(elite.transform.position == pausePosition, "突进时停");
                }
                await Frames(35);
                before = elite.transform.position;
                await Frames(30);
                Check(elite.transform.position == before && player.Health.CurrentHealth == hp, "突进可横移躲避且收招原地停留");
                Object.Destroy(elite.gameObject);
                await Frames(2);
                Place(PlayerStart);
                elite = Spawn("Elite", 4.6f);
                await Frames(120);
                Debug.Log($"D03 精英正面 生命 {hp} → {player.Health.CurrentHealth} 位置 {elite.transform.position} 目标 {player.transform.position}");
                Check(player.Health.CurrentHealth == hp - 22, "精英正面单次命中");
                Object.Destroy(elite.gameObject);
                await Frames(2);
                Place(PlayerStart);
                hp = player.Health.CurrentHealth;
                var boss = Spawn("Boss", 2.1f);
                var driver = boss.GetComponent<BossAttackDriver>();
                async Awaitable WaitAttack(BossAttackKind kind)
                {
                    for(int frame=0;frame<480;frame++)
                    {
                        if(driver.CurrentAttack==kind && Warning(boss)) return;
                        await Frames(1);
                    }
                    throw new Exception("未见首领预警 "+kind);
                }
                await WaitAttack(BossAttackKind.Sweep);
                CheckCard(boss);
                Check(player.Health.CurrentHealth == hp, "横扫预警无提前伤害");
                await Frames(55);
                Check(player.Health.CurrentHealth == hp - 18, "横扫单次伤害");
                await WaitAttack(BossAttackKind.Slam);
                Capture("04-BossSlam");
                await Frames(28);
                Place(PlayerStart + Vector3.right * 3.6f);
                await WaitAttack(BossAttackKind.Fan);
                Check(player.Health.CurrentHealth == hp - 18, "躲开锁定落点");
                Capture("05-BossVolley");
                for(int frame=0;frame<90 && !Bolt(boss);frame++) await Frames(1);
                Check(boss.GetComponentsInChildren<Transform>().Count(t=>t.name.Contains("Orb(Clone)"))==5,"五发扇射");
                Capture("06-BossProjectiles");
                await Frames(80);
                Check(player.Health.CurrentHealth == hp - 30, "扇射只结算一次");
                Place(PlayerStart);
                await WaitAttack(BossAttackKind.Sweep);
                boss.GetComponent<Health>().TryApplyDamage(10000);
                Check(!Warning(boss) && !boss.GetComponent<CharacterController>().enabled, "死亡清除预警和碰撞");
                await Frames(85);
                Check(player.Health.CurrentHealth == hp - 30, "死亡无延迟伤害");
                Object.Destroy(boss.gameObject);
                await Frames(2);
                var melee = Spawn("Enemy", 4, -1.5f);
                ranger = Spawn("Ranger", 3.8f, 3.1f);
                await Frames(32);
                Check(Warning(ranger) && melee.transform.position.z < PlayerStart.z + 3.3f, "混编时近战追踪、远程蓄力");
                Capture("07-Mixed");
                await Frames(14);
                Check(Bolt(ranger), "混编远程发射");
                ranger.enabled = false;
                Check(!Bolt(ranger) && !Warning(ranger), "禁用取消在途弹道");
                melee.SetTarget(null);
                await Frames(65);
                Check(player.Health.CurrentHealth == hp - 30, "禁用后无延迟伤害");
                Object.Destroy(melee.gameObject);
                Object.Destroy(ranger.gameObject);
                await Frames(2);
                Place(PlayerStart);
                ranger = Spawn("Ranger", 5);
                await Frames(52);
                Check(Bolt(ranger), "死亡用例已有在途弹道");
                ranger.GetComponent<Health>().TryApplyDamage(10000);
                Check(!Bolt(ranger) && !Warning(ranger), "射手死亡清除在途弹道");
                await Frames(55);
                Check(player.Health.CurrentHealth == hp - 30, "弹道清除后无补伤");
                Object.Destroy(ranger.gameObject);
                await Frames(2);
                Place(PlayerStart);
                elite = Spawn("Elite", 4.6f);
                await Frames(43);
                player.transform.rotation = Quaternion.LookRotation(Vector3.right);
                Check(player.GetComponent<PlayerCombat>().TryDash(), "旅者冲刺启动");
                await Frames(55);
                Check(player.Health.CurrentHealth == hp - 30, "旅者冲刺躲避精英");
                Object.Destroy(elite.gameObject);
                await Frames(2);
                Place(PlayerStart);
                boss = Spawn("Boss", 2.1f);
                await Frames(19);
                Place(PlayerStart + Vector3.back * 1.8f);
                await Frames(38);
                Check(player.Health.CurrentHealth == hp - 30, "离开横扫范围可躲避");
                Debug.Log("D03 ALL PASSED");
                result = 0;
            }
            catch (Exception error)
            {
                Debug.LogException(error);
            }
            finally
            {
                Time.captureFramerate = previousRate;
                EditorApplication.Exit(result);
            }
        }

        internal static void Capture(string name)
        {
            var camera = Camera.main;
            var old = camera.targetTexture;
            var active = RenderTexture.active;
            var buffer = RenderTexture.GetTemporary(1600, 900, 24);
            var image = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = buffer;
                camera.Render();
                RenderTexture.active = buffer;
                image.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                image.Apply();
                Directory.CreateDirectory("Logs/D03");
                File.WriteAllBytes("Logs/D03/" + name + ".png", image.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = old;
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(buffer);
                Object.Destroy(image);
            }
        }
    }
}
