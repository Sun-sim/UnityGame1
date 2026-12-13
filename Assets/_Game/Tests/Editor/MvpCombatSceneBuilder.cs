using System;
using FateRogue.Cards;
using FateRogue.Enemy;
using FateRogue.GameplayCamera;
using FateRogue.Player;
using FateRogue.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FateRogue.Tests
{
    public static class MvpCombatSceneBuilder
    {
        public const string ScenePath = "Assets/_Game/Scenes/MvpCombat.unity";
        private const string Prefabs = "Assets/_Game/Prefabs/";

        [MenuItem("FateRogue/集成测试/重建单房间战斗场景")]
        public static void RebuildFromMenu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                Build();
        }

        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var player = RoundOneSceneBuilder.InstantiatePrefab(Prefabs + "Player.prefab").GetComponent<PlayerDamageReceiver>();
            var camera = RoundOneSceneBuilder.InstantiatePrefab(Prefabs + "GameplayCamera.prefab").GetComponent<GameplayCameraFollow>();
            if (!player || !camera)
                throw new InvalidOperationException("战斗场景缺少玩家或摄像机组件。");

            RoundOneSceneBuilder.SetReference(camera, "target", player.transform);
            RoundOneSceneBuilder.MakeBox("Ground", new Vector3(0f, -0.5f, 0f), new Vector3(18f, 1f, 18f));
            RoundOneSceneBuilder.MakeBox("North Wall", new Vector3(0f, 0.4f, 9f), new Vector3(18f, 0.8f, 0.4f));
            RoundOneSceneBuilder.MakeBox("South Wall", new Vector3(0f, 0.4f, -9f), new Vector3(18f, 0.8f, 0.4f));
            RoundOneSceneBuilder.MakeBox("East Wall", new Vector3(9f, 0.4f, 0f), new Vector3(0.4f, 0.8f, 18f));
            RoundOneSceneBuilder.MakeBox("West Wall", new Vector3(-9f, 0.4f, 0f), new Vector3(0.4f, 0.8f, 18f));
            var light = new GameObject("Directional Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(.84f, .92f, 1f);
            light.intensity = 1f;
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            var room = new GameObject("Combat Room").AddComponent<SingleCombatRoom>();
            RoundOneSceneBuilder.SetReference(room, "player", player);
            WireCombat(scene);
            WireDungeon(scene);

            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("单房间战斗场景保存失败。");
            AssetDatabase.SaveAssets();
            Debug.Log("[MVP-05] 已保存战斗场景：" + ScenePath);
        }

        public static void WireExistingScene()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);
            WireCombat(scene);
            WireDungeon(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("保存战斗房间接线失败。");
        }

        private static void WireDungeon(Scene scene)
        {
            var roots = scene.GetRootGameObjects();
            if (!Array.Exists(roots, root => root.name == "DungeonRoomVisual"))
                RoundOneSceneBuilder.InstantiatePrefab(Prefabs + "Rooms/DungeonRoomVisual.prefab");

            foreach (var name in new[] { "Ground", "North Wall", "South Wall", "East Wall", "West Wall" })
            {
                var box = Array.Find(roots, root => root.name == name);
                if (!box || !box.GetComponent<BoxCollider>() || !box.TryGetComponent<MeshRenderer>(out var renderer))
                    throw new InvalidOperationException($"缺少房间边界或地面组件：{name}");
                renderer.enabled = false;
            }
            EditorSceneManager.MarkSceneDirty(scene);
        }

        private static void WireCombat(Scene scene)
        {
            var room = UnityEngine.Object.FindFirstObjectByType<SingleCombatRoom>();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "Enemy.prefab");
            if (!room || room.gameObject.scene != scene || !prefab || !prefab.TryGetComponent<EnemyController>(out var enemy))
                throw new InvalidOperationException("当前战斗场景缺少房间或敌人预制体。");

            var cardPlay = UnityEngine.Object.FindFirstObjectByType<CardPlayController>();
            if (!cardPlay || cardPlay.gameObject.scene != scene)
                cardPlay = RoundOneSceneBuilder.InstantiatePrefab(Prefabs + "CardHud.prefab").GetComponent<CardPlayController>();

            RoundOneSceneBuilder.SetReference(room, "enemyPrefab", enemy);
            RoundOneSceneBuilder.SetReference(cardPlay, "enemyRoot", room.transform);
            RoundOneSceneBuilder.SetReference(room, "cardPlay", cardPlay);
        }
    }
}
