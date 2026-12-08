using System;
using FateRogue.Combat;
using FateRogue.Enemy;
using FateRogue.GameplayCamera;
using FateRogue.Player;
using FateRogue.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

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
            var enemy = RoundOneSceneBuilder.InstantiatePrefab(Prefabs + "Enemy.prefab").GetComponent<EnemyController>();
            var camera = RoundOneSceneBuilder.InstantiatePrefab(Prefabs + "GameplayCamera.prefab").GetComponent<GameplayCameraFollow>();
            if (!player || !enemy || !camera)
                throw new InvalidOperationException("单房间战斗场景缺少玩家、敌人或摄像机组件。");

            enemy.transform.position = new Vector3(0f, 0f, 4f);
            PrefabUtility.RecordPrefabInstancePropertyModifications(enemy.transform);
            RoundOneSceneBuilder.SetReference(camera, "target", player.transform);
            RoundOneSceneBuilder.MakeBox("Ground", new Vector3(0f, -0.5f, 0f), new Vector3(18f, 1f, 18f));
            RoundOneSceneBuilder.MakeBox("North Wall", new Vector3(0f, 0.4f, 9f), new Vector3(18f, 0.8f, 0.4f));
            RoundOneSceneBuilder.MakeBox("South Wall", new Vector3(0f, 0.4f, -9f), new Vector3(18f, 0.8f, 0.4f));
            RoundOneSceneBuilder.MakeBox("East Wall", new Vector3(9f, 0.4f, 0f), new Vector3(0.4f, 0.8f, 18f));
            RoundOneSceneBuilder.MakeBox("West Wall", new Vector3(-9f, 0.4f, 0f), new Vector3(0.4f, 0.8f, 18f));
            var light = new GameObject("Directional Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            var room = new GameObject("Combat Room").AddComponent<SingleCombatRoom>();
            RoundOneSceneBuilder.SetReference(room, "player", player);
            RoundOneSceneBuilder.SetReference(room, "enemy", enemy);
            RoundOneSceneBuilder.SetReference(room, "enemyHealth", enemy.GetComponent<Health>());

            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("单房间战斗场景保存失败。");
            AssetDatabase.SaveAssets();
            Debug.Log("[MVP-05] 已保存战斗场景：" + ScenePath);
        }
    }
}
