using System;
using System.Collections.Generic;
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
    /// <summary>
    /// 苔冠守卫独立验收：六招、三阶段、锁向、冲刺躲避、时停、死亡清理、弹幕回收与重复进入。
    /// 运行时通过反射强制指定招式，避免依赖随机选招；所有测试对象只在内存中生成，不改场景资产。
    /// </summary>
    public static class BossReworkCheck
    {
        private const string Flag = "FateRogue.BossRework";
        private const string BossPrefabPath = "Assets/_Game/Prefabs/DemoEnemies/Boss.prefab";
        private static readonly Vector3 PlayerStart = new Vector3(0f, .08f, -2f);
        private static readonly Vector3 BossStart = new Vector3(0f, .08f, 1.5f);
        private static readonly Vector3 DummyStart = BossStart + Vector3.back * 2.3f;
        private static readonly FieldInfo StateField =
            typeof(BossAttackDriver).GetField("state", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo WallHitField =
            typeof(BossAttackDriver).GetField("wallHit", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo RecoveryDurationField =
            typeof(BossAttackDriver).GetField("recoveryDuration", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo RecoveryStrongField =
            typeof(BossAttackDriver).GetField("recoveryStrong", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo DirectionLockedField =
            typeof(BossAttackDriver).GetField("directionLocked", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo HealthField =
            typeof(Health).GetField("currentHealth", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly MethodInfo StartStepMethod =
            typeof(BossAttackDriver).GetMethod("StartStep", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly MethodInfo AllowedMethod =
            typeof(BossAttackDriver).GetMethod("IsAllowedInPhase", BindingFlags.Instance | BindingFlags.NonPublic);

        private static Transform root;
        private static Transform dummy;
        private static Health dummyHealth;
        private static Transform player;
        private static PlayerDamageReceiver playerReceiver;
        private static PlayerCombat playerCombat;
        private static EnemyController boss;
        private static BossAttackDriver driver;
        private static Health bossHealth;
        private static int previousCaptureFramerate;

        public static void Run()
        {
            Debug.Log("[BossRework] Run 开始，打开 TravelerDusk 并进入播放模式");
            EditorSceneManager.OpenScene("Assets/_Game/Scenes/TravelerDusk.unity");
            SessionState.SetBool(Flag, true);
            EditorApplication.EnterPlaymode();
            Debug.Log("[BossRework] 已请求进入播放模式");
        }

        [InitializeOnLoadMethod]
        private static void Register()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            if (EditorApplication.isPlaying && SessionState.GetBool(Flag, false))
                EditorApplication.delayCall += TryStartFromReload;
        }

        private static void TryStartFromReload()
        {
            if (!EditorApplication.isPlaying || !SessionState.GetBool(Flag, false))
                return;
            SessionState.EraseBool(Flag);
            Verify();
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            Debug.Log("[BossRework] 播放模式状态变化：" + state + "，标记=" + SessionState.GetBool(Flag, false));
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Flag, false))
                return;
            SessionState.EraseBool(Flag);
            Verify();
        }

        private static async Awaitable Frames(int count = 1)
        {
            while (count-- > 0)
                await Awaitable.NextFrameAsync();
        }

        private static void Check(bool ok, string label)
        {
            if (!ok)
                throw new InvalidOperationException("[BossRework] " + label);
            Debug.Log("[BossRework] 通过 " + label);
        }

        private static void Capture(string name)
        {
            Camera camera = Camera.main;
            if (!camera)
                return;
            RenderTexture oldTarget = camera.targetTexture;
            RenderTexture oldActive = RenderTexture.active;
            RenderTexture buffer = RenderTexture.GetTemporary(1600, 900, 24);
            Texture2D image = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = buffer;
                camera.Render();
                RenderTexture.active = buffer;
                image.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                image.Apply();
                Directory.CreateDirectory("Logs/BossRework");
                File.WriteAllBytes("Logs/BossRework/" + name + ".png", image.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = oldTarget;
                RenderTexture.active = oldActive;
                RenderTexture.ReleaseTemporary(buffer);
                Object.Destroy(image);
            }
        }

        private static void ResetHealth(Health health)
        {
            HealthField.SetValue(health, null);
        }

        private static string DriverState()
        {
            return StateField.GetValue(driver).ToString();
        }

        private static float DriverFloat(FieldInfo field)
        {
            return (float)field.GetValue(driver);
        }

        private static bool DriverFlag(FieldInfo field)
        {
            return (bool)field.GetValue(driver);
        }

        private static bool Allowed(BossAttackKind kind)
        {
            return (bool)AllowedMethod.Invoke(driver, new object[] { kind });
        }

        private static bool HasAttackWarning()
        {
            return boss.GetComponentsInChildren<LineRenderer>(true).Any(line =>
                line.enabled && (line.name.StartsWith("攻击预警") || line.name.StartsWith("环潮预警")));
        }

        private static bool HasWeakness()
        {
            return boss.GetComponentsInChildren<LineRenderer>(true)
                .Any(line => line.enabled && line.name == "破绽提示");
        }

        private static int ActiveOrbs()
        {
            return boss.GetComponentsInChildren<Transform>(true)
                .Count(transform => transform.name.StartsWith("BossOrb(Clone)") && transform.gameObject.activeSelf);
        }

        private static void PlaceDummy(Vector3 position)
        {
            dummy.position = position;
            Physics.SyncTransforms();
        }

        private static void ResetBossTransform()
        {
            boss.transform.SetPositionAndRotation(BossStart, Quaternion.LookRotation(Vector3.back));
            Physics.SyncTransforms();
        }

        private static void Arm(BossAttackKind kind, Transform target)
        {
            if (driver.enabled)
                driver.enabled = false;
            boss.SetTarget(target);
            ResetBossTransform();
            driver.Clear();
            driver.enabled = true;
            StartStepMethod.Invoke(driver, new object[] { kind, target, Time.timeAsDouble });
        }

        private static void StopDriver()
        {
            if (driver)
            {
                driver.Clear();
                driver.enabled = false;
            }
        }

        private static void PlacePlayer(Vector3 position, Vector3 forward)
        {
            player.position = position;
            player.rotation = Quaternion.LookRotation(forward);
            Physics.SyncTransforms();
        }

        private static Transform CreateDummy()
        {
            var go = new GameObject("Boss 测试靶");
            var controller = go.AddComponent<CharacterController>();
            controller.radius = .35f;
            controller.height = 1.8f;
            controller.center = new Vector3(0f, .9f, 0f);
            dummyHealth = go.AddComponent<Health>();
            go.transform.position = DummyStart;
            Physics.SyncTransforms();
            return go.transform;
        }

        private static void CreateBoss()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefabPath);
            var instance = Object.Instantiate(prefab, BossStart, Quaternion.LookRotation(Vector3.back), root);
            boss = instance.GetComponent<EnemyController>();
            driver = instance.GetComponent<BossAttackDriver>();
            bossHealth = instance.GetComponent<Health>();
            Check(boss && driver && bossHealth, "Boss Prefab 包含 EnemyController、BossAttackDriver、Health");
            Check(!boss.GetComponent<DemoEnemyAttack>(), "Boss 根节点已移除旧 DemoEnemyAttack");
            Check(bossHealth.MaxHealth == 1200f, "Boss 基础生命 1200");
            MethodInfo scale = typeof(Health).GetMethod("ScaleAtSpawn",
                BindingFlags.Instance | BindingFlags.NonPublic);
            scale.Invoke(bossHealth, new object[] { 1.15f });
            Check(bossHealth.MaxHealth == 1380f, "房间倍率后生命 1380");
            boss.SetTarget(dummy);
            driver.Clear();
            driver.enabled = false;
            Physics.SyncTransforms();
        }

        private static async void Verify()
        {
            Debug.Log("[BossRework] Verify 开始");
            int result = 1;
            previousCaptureFramerate = Time.captureFramerate;
            try
            {
                Application.runInBackground = true;
                Time.captureFramerate = 60;
                await Frames(5);
                Debug.Log("[BossRework] 场景已就绪，开始检查");
                playerReceiver = Object.FindFirstObjectByType<PlayerDamageReceiver>();
                Check(playerReceiver && Camera.main, "暗林旅者与战斗镜头存在");
                player = playerReceiver.transform;
                playerCombat = playerReceiver.GetComponent<PlayerCombat>();
                PlacePlayer(PlayerStart, Vector3.forward);
                playerReceiver.enabled = false;

                root = new GameObject("BossRework 测试根").transform;
                dummy = CreateDummy();
                CreateBoss();
                await Frames(2);

                var cardObject = new GameObject("BossRework 选牌检查");
                CardPlayController cards = cardObject.AddComponent<CardPlayController>();
                var wiring = new SerializedObject(cards);
                wiring.FindProperty("enemyRoot").objectReferenceValue = root;
                wiring.ApplyModifiedPropertiesWithoutUndo();
                CheckCard(cards);
                cards.GetType().GetMethod("CancelFromHud", BindingFlags.Instance | BindingFlags.NonPublic)
                    ?.Invoke(cards, null);
                Object.Destroy(cardObject);
                await Frames(2);

                await CheckAttackDamage();
                await CheckLockAndDodge();
                await CheckPhases();
                await CheckDashDodge();
                await CheckTimeStop();
                await CheckDisabledDriverCleanup();
                await CheckDeathCleanup();
                await CheckReentry();
                await CheckNaturalSelection();

                Debug.Log("[BossRework] ALL PASSED");
                result = 0;
            }
            catch (Exception error)
            {
                Debug.LogException(error);
            }
            finally
            {
                Time.captureFramerate = previousCaptureFramerate;
                EditorApplication.Exit(result);
            }
        }

        private static void CheckCard(CardPlayController cards)
        {
            var method = typeof(CardPlayController).GetMethod("SelectTarget",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Vector3 point = boss.GetComponent<CharacterController>().bounds.center;
            method.Invoke(cards, new object[] { (Vector2)Camera.main.WorldToScreenPoint(point) });
            Check(cards.HighlightedCollider == boss.GetComponent<CharacterController>(), "卡牌射线选中 Boss");
        }

        private static async Awaitable CheckAttackDamage()
        {
            ResetHealth(dummyHealth);
            PlaceDummy(BossStart + Vector3.back * 2.4f);
            Arm(BossAttackKind.Sweep, dummy);
            await Frames(20);
            Check(HasAttackWarning(), "横扫前摇显示扇形预警");
            Capture("01-横扫预警");
            await Frames(12);
            await Frames(10);
            Check(Mathf.Abs(dummyHealth.CurrentHealth - 82f) < .01f, "横扫单次伤害 18");
            await Frames(8);
            Check(Mathf.Abs(dummyHealth.CurrentHealth - 82f) < .01f, "横扫不重复结算");
            StopDriver();

            ResetHealth(dummyHealth);
            PlaceDummy(BossStart + Vector3.back * 2.0f);
            Arm(BossAttackKind.Slam, dummy);
            await Frames(45);
            Check(HasAttackWarning(), "坠击前摇显示圆形预警");
            Capture("02-坠击预警");
            await Frames(20);
            await Frames(6);
            Check(Mathf.Abs(dummyHealth.CurrentHealth - 72f) < .01f, "坠击单次伤害 28");
            StopDriver();

            ResetHealth(dummyHealth);
            PlaceDummy(BossStart + Vector3.back * 2.6f);
            Arm(BossAttackKind.Fan, dummy);
            await Frames(30);
            Check(HasAttackWarning(), "扇射前摇显示扇形弹道预警");
            await Frames(10);
            Capture("03-扇射预警");
            await Frames(14);
            Check(ActiveOrbs() == 5, "扇射生成五发弹幕");
            Capture("04-扇射弹幕");
            await Frames(18);
            Check(Mathf.Abs(dummyHealth.CurrentHealth - 88f) < .01f, "扇射单轮伤害 12");
            await Frames(10);
            Check(Mathf.Abs(dummyHealth.CurrentHealth - 88f) < .01f, "扇射同轮不重复结算");
            Check(ActiveOrbs() == 0, "扇射命中后回收弹幕");
            StopDriver();

            ResetHealth(dummyHealth);
            PlaceDummy(BossStart + Vector3.back * 2.6f);
            Arm(BossAttackKind.Charge, dummy);
            await Frames(30);
            Check(HasAttackWarning(), "冲撞前摇显示直线预警");
            Capture("05-冲撞预警");
            await Frames(32);
            await Frames(10);
            Check(Mathf.Abs(dummyHealth.CurrentHealth - 76f) < .01f, "冲撞单次伤害 24");
            StopDriver();

            ResetHealth(dummyHealth);
            PlaceDummy(BossStart + Vector3.back * 3.0f);
            Arm(BossAttackKind.Ring, dummy);
            await Frames(35);
            Check(HasAttackWarning(), "环潮前摇显示带缺口的环形预警");
            Capture("06-环潮预警");
            await Frames(25);
            Check(ActiveOrbs() == 9, "环潮生成九发弹幕");
            Capture("07-环潮弹幕");
            await Frames(22);
            Check(Mathf.Abs(dummyHealth.CurrentHealth - 86f) < .01f, "环潮单轮伤害 14");
            await Frames(10);
            Check(ActiveOrbs() == 0, "环潮结算后清空弹幕");
            StopDriver();

            ResetHealth(dummyHealth);
            PlaceDummy(BossStart + Vector3.back * 2.4f);
            Arm(BossAttackKind.TripleBough, dummy);
            await Frames(15);
            Check(HasAttackWarning(), "三连前摇显示第一段扇形预警");
            await Frames(15);
            Check(Mathf.Abs(dummyHealth.CurrentHealth - 86f) < .01f, "三连第一段伤害 14");
            await Frames(37);
            Check(Mathf.Abs(dummyHealth.CurrentHealth - 72f) < .01f, "三连第二段伤害 14");
            await Frames(35);
            Capture("08-三连末段预警");
            await Frames(24);
            Check(Mathf.Abs(dummyHealth.CurrentHealth - 46f) < .01f, "三连第三段伤害 26");
            Check(HasWeakness(), "三连结束显示明显破绽");
            await Frames(10);
            Check(Mathf.Abs(dummyHealth.CurrentHealth - 46f) < .01f, "三连各段各结算一次");
            StopDriver();
        }

        private static async Awaitable CheckLockAndDodge()
        {
            ResetHealth(dummyHealth);
            PlaceDummy(BossStart + Vector3.back * 2.4f);
            Arm(BossAttackKind.Sweep, dummy);
            await Frames(16);
            Check(DriverFlag(DirectionLockedField), "横扫锁向标记");
            Quaternion locked = boss.transform.rotation;
            PlaceDummy(BossStart + Quaternion.Euler(0f, 90f, 0f) * Vector3.back * 2.4f);
            await Frames(26);
            Check(Mathf.Abs(dummyHealth.CurrentHealth - 100f) < .01f, "横扫锁向后横移可躲避");
            Check(Quaternion.Angle(locked, boss.transform.rotation) < .1f, "横扫锁向后不再追踪转向");
            StopDriver();

            ResetHealth(dummyHealth);
            PlaceDummy(BossStart + Vector3.back * 2.6f);
            Arm(BossAttackKind.Fan, dummy);
            await Frames(40);
            Quaternion fanLocked = boss.transform.rotation;
            PlaceDummy(BossStart + Quaternion.Euler(0f, 90f, 0f) * Vector3.back * 2.6f);
            await Frames(30);
            Check(Mathf.Abs(dummyHealth.CurrentHealth - 100f) < .01f, "扇射锁向后横移可躲避");
            Check(Quaternion.Angle(fanLocked, boss.transform.rotation) < .1f, "扇射锁向后不再追踪转向");
            StopDriver();

            ResetHealth(dummyHealth);
            PlaceDummy(BossStart + Vector3.back * 2.0f);
            Arm(BossAttackKind.Slam, dummy);
            await Frames(25);
            PlaceDummy(BossStart + Vector3.back * 5.0f);
            await Frames(45);
            Check(Mathf.Abs(dummyHealth.CurrentHealth - 100f) < .01f, "坠击落点锁定后可走位躲避");
            StopDriver();

            var wall = new GameObject("BossRework 冲撞障碍");
            wall.transform.position = BossStart + Vector3.back * 1.1f + Vector3.up * 1f;
            var box = wall.AddComponent<BoxCollider>();
            box.size = new Vector3(4f, 2f, .4f);
            Physics.SyncTransforms();
            ResetHealth(dummyHealth);
            PlaceDummy(BossStart + Vector3.back * 2.6f);
            Arm(BossAttackKind.Charge, dummy);
            await Frames(75);
            Check(DriverState() == "Recover" && DriverFlag(WallHitField), "冲撞撞墙进入额外破绽");
            Check(DriverFloat(RecoveryDurationField) >= 1.4f && DriverFlag(RecoveryStrongField),
                "撞墙后摇延长到 1.45 秒并标记强破绽");
            Check(HasWeakness(), "撞墙破绽有可见提示");
            Check(Mathf.Abs(dummyHealth.CurrentHealth - 100f) < .01f, "撞墙前未命中目标");
            Capture("09-撞墙破绽");
            StopDriver();
            Object.Destroy(wall);
            await Frames(2);
        }

        private static async Awaitable CheckPhases()
        {
            StopDriver();
            Check(driver.CurrentPhase == 1, "初始阶段为第一阶段");
            ResetHealth(dummyHealth);
            PlaceDummy(BossStart + Vector3.back * 2.6f);
            Arm(BossAttackKind.Fan, dummy);
            await Frames(55);
            Check(ActiveOrbs() > 0, "阶段切换前存在在途弹幕");
            bossHealth.TryApplyDamage(bossHealth.MaxHealth * .31f);
            await Frames(2);
            Check(driver.CurrentPhase == 2 && DriverState() == "PhaseShift", "70% 生命进入第二阶段");
            Check(ActiveOrbs() == 0 && !HasAttackWarning(), "转阶段清理在途弹幕和攻击预警");
            Capture("10-转阶段");
            Check(bossHealth.TryApplyDamage(1f), "转阶段停顿期间允许玩家输出");
            double start = Time.timeAsDouble;
            int guard = 0;
            while (DriverState() == "PhaseShift" && guard++ < 120)
                await Frames(1);
            double transition = Time.timeAsDouble - start;
            Check(transition > .65 && transition < .95, $"转阶段停顿约 0.8 秒，实际 {transition:F3}");
            Check(driver.CurrentPhase == 2 && Allowed(BossAttackKind.Charge) && Allowed(BossAttackKind.TripleBough),
                "第二阶段开放冲撞与三连");
            Check(!Allowed(BossAttackKind.Ring), "第二阶段尚未开放环潮");
            StopDriver();

            bossHealth.TryApplyDamage(bossHealth.MaxHealth * .36f);
            boss.SetTarget(dummy);
            driver.Clear();
            driver.enabled = true;
            await Frames(2);
            Check(driver.CurrentPhase == 3 && DriverState() == "PhaseShift", "35% 生命进入第三阶段");
            guard = 0;
            while (DriverState() == "PhaseShift" && guard++ < 120)
                await Frames(1);
            Check(driver.CurrentPhase == 3 && Allowed(BossAttackKind.Ring), "第三阶段开放环潮");
            StopDriver();
        }

        private static async Awaitable CheckDashDodge()
        {
            playerReceiver.enabled = true;
            ResetHealth(playerReceiver.Health);
            PlaceDummy(new Vector3(5f, .08f, 5f));
            PlacePlayer(BossStart + Vector3.back * 2.2f, Vector3.forward);
            Arm(BossAttackKind.Sweep, player);
            await Frames(29);
            PlacePlayer(player.position, Vector3.right);
            Check(playerCombat.TryDash(), "玩家冲刺启动");
            await Frames(18);
            Check(Mathf.Abs(playerReceiver.Health.CurrentHealth - playerReceiver.Health.MaxHealth) < .01f,
                "冲刺无敌覆盖横扫命中时点");
            StopDriver();
            playerReceiver.enabled = false;
            PlacePlayer(PlayerStart, Vector3.forward);
            PlaceDummy(DummyStart);
        }

        private static async Awaitable CheckTimeStop()
        {
            ResetHealth(dummyHealth);
            PlaceDummy(BossStart + Vector3.back * 3.0f);
            Arm(BossAttackKind.Ring, dummy);
            // 时停用例移到门柱前的开阔地，并移开真实玩家，避免弹幕先被场景或玩家碰撞体消掉。
            Vector3 openBoss = new Vector3(0f, .08f, 0f);
            boss.transform.SetPositionAndRotation(openBoss, Quaternion.LookRotation(Vector3.back));
            PlaceDummy(openBoss + Vector3.back * 3.0f);
            PlacePlayer(new Vector3(6f, .08f, -6f), Vector3.forward);
            await Frames(25);
            PlaceDummy(openBoss + Quaternion.Euler(0f, 60f, 0f) * Vector3.back * 4f);
            await Frames(40);
            Vector3[] frozen = boss.GetComponentsInChildren<Transform>(true)
                .Where(transform => transform.name.StartsWith("BossOrb(Clone)") && transform.gameObject.activeSelf)
                .Select(transform => transform.position)
                .ToArray();
            Check(frozen.Length == 9, $"时停前环潮九发弹幕在途，实际 {frozen.Length}");
            using (WorldPause.Shared.AcquirePause())
            {
                await Frames(12);
                Vector3[] during = boss.GetComponentsInChildren<Transform>(true)
                    .Where(transform => transform.name.StartsWith("BossOrb(Clone)") && transform.gameObject.activeSelf)
                    .Select(transform => transform.position)
                    .ToArray();
                Check(during.Length == frozen.Length, "时停期间弹幕数量不变");
                for (int index = 0; index < frozen.Length; index++)
                    Check((during[index] - frozen[index]).sqrMagnitude < .000001f, "时停冻结弹幕位置 " + index);
                Check(Time.timeScale == 0f, "时停期间时间倍率为 0");
            }
            Check(Time.timeScale == 1f, "取消时停恢复时间倍率");
            StopDriver();
            PlacePlayer(PlayerStart, Vector3.forward);
        }

        private static async Awaitable CheckDisabledDriverCleanup()
        {
            StopDriver();
            ResetHealth(dummyHealth);
            PlaceDummy(BossStart + Vector3.back * 2.6f);
            Arm(BossAttackKind.Fan, dummy);
            await Frames(52);
            Check(ActiveOrbs() == 5, "禁用驱动前弹幕在途");
            driver.enabled = false;
            Check(ActiveOrbs() == 0 && !HasAttackWarning(), "驱动自身禁用时清理弹幕和预警");
            driver.Clear();
            driver.Clear();
            Check(DriverState() == "Idle" && ActiveOrbs() == 0, "Clear 可重复调用");
            await Frames(2);
        }

        private static async Awaitable CheckDeathCleanup()
        {
            StopDriver();
            ResetHealth(dummyHealth);
            PlaceDummy(BossStart + Vector3.back * 3.0f);
            Arm(BossAttackKind.Ring, dummy);
            await Frames(60);
            Check(ActiveOrbs() > 0, "死亡用例存在在途弹幕");
            bossHealth.TryApplyDamage(10000f);
            Check(DriverState() == "Idle" && ActiveOrbs() == 0 && !HasAttackWarning(),
                "Boss 死亡同步清理弹幕和预警");
            Check(!boss.GetComponent<CharacterController>().enabled, "Boss 死亡关闭角色碰撞");
            driver.Clear();
            driver.Clear();
            Check(DriverState() == "Idle" && ActiveOrbs() == 0 && !HasAttackWarning(), "死亡后重复 Clear 安全");
            await Frames(80);
            Check(Mathf.Abs(dummyHealth.CurrentHealth - 100f) < .01f, "死亡后不存在延迟补伤");
            Check(ActiveOrbs() == 0 && !HasAttackWarning(), "死亡后弹幕与预警保持清理");
        }

        private static async Awaitable CheckReentry()
        {
            Object.Destroy(boss.gameObject);
            Object.Destroy(dummy.gameObject);
            await Frames(2);
            dummy = CreateDummy();
            CreateBoss();
            await Frames(2);
            Check(driver.CurrentPhase == 1 && bossHealth.MaxHealth == 1380f, "重新进入战斗回到第一阶段");
            ResetHealth(dummyHealth);
            PlaceDummy(BossStart + Vector3.back * 2.4f);
            Arm(BossAttackKind.Sweep, dummy);
            await Frames(45);
            Check(Mathf.Abs(dummyHealth.CurrentHealth - 82f) < .01f, "重新进入后横扫正常结算");
            StopDriver();
        }

        private static async Awaitable CheckNaturalSelection()
        {
            StopDriver();
            Object.Destroy(boss.gameObject);
            Object.Destroy(dummy.gameObject);
            await Frames(2);
            dummy = CreateDummy();
            PlaceDummy(BossStart + Vector3.back * 2.4f);
            PlacePlayer(PlayerStart, Vector3.forward);
            await Frames(30);
            CreateBoss();
            ResetHealth(dummyHealth);
            driver.enabled = true;
            var sequence = new List<BossAttackKind>(3);
            string lastState = DriverState();
            for (int frame = 0; frame < 720 && sequence.Count < 3; frame++)
            {
                await Frames(1);
                string currentState = DriverState();
                if (currentState == "Windup" && lastState != "Windup")
                    sequence.Add(driver.CurrentAttack);
                lastState = currentState;
            }
            string sequenceText = string.Join("→", sequence);
            Check(sequence.Count == 3 && sequence[0] == BossAttackKind.Sweep
                && sequence[1] == BossAttackKind.Slam && sequence[2] == BossAttackKind.Fan,
                "第一阶段自动选招按 横扫→坠击→扇射，实际 " + sequenceText);
            StopDriver();
        }
    }
}
