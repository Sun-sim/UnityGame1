using System;
using FateRogue.Cards;
using FateRogue.Combat;
using FateRogue.Data;
using FateRogue.GameplayCamera;
using FateRogue.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FateRogue.Tests
{
    public static class RoundOneSceneBuilder
    {
        public const string ScenePath = "Assets/_Game/Scenes/RoundOneIntegration.unity";
        private const string Prefabs = "Assets/_Game/Prefabs/";

        [MenuItem("FateRogue/Integration/Rebuild Round 1 Scene")]
        public static void RebuildFromMenu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                Build();
        }

        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var player = InstantiatePrefab(Prefabs + "Player.prefab").GetComponent<PlayerController>();
            var cameraObject = InstantiatePrefab(Prefabs + "GameplayCamera.prefab");
            var camera = cameraObject.GetComponent<Camera>();
            var hud = InstantiatePrefab(Prefabs + "CardHud.prefab").GetComponent<CardSlots>();
            var card = AssetDatabase.LoadAssetAtPath<CardDefinition>("Assets/_Game/ScriptableObjects/MvpCard.asset");
            if (!player || !camera || !hud || !card)
                throw new InvalidOperationException("Round 1 scene is missing a required component or card.");

            SetReference(cameraObject.GetComponent<GameplayCameraFollow>(), "target", player.transform);
            MakeBox("Ground", new Vector3(0f, -0.5f, 0f), new Vector3(40f, 1f, 40f));
            Health target = MakeBox("Test Target", new Vector3(3f, 0.75f, 3f), new Vector3(1.5f, 1.5f, 1.5f)).AddComponent<Health>();
            var light = new GameObject("Directional Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            var controls = new GameObject("Integration Test Controls").AddComponent<RoundOneTestControls>();
            SetReference(controls, "player", player);
            SetReference(controls, "gameplayCamera", camera);
            SetReference(controls, "target", target);
            SetReference(controls, "cardSlots", hud);
            SetReference(controls, "testCard", card);

            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("Could not save " + ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Round1] Scene saved: " + ScenePath);
        }

        private static GameObject InstantiatePrefab(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!prefab)
                throw new InvalidOperationException("Missing prefab: " + path);
            return (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        }

        private static GameObject MakeBox(string name, Vector3 position, Vector3 size)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetPositionAndRotation(position, Quaternion.identity);
            box.transform.localScale = size;
            return box;
        }

        private static void SetReference(Component owner, string property, UnityEngine.Object value)
        {
            var serialized = new SerializedObject(owner);
            serialized.FindProperty(property).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
