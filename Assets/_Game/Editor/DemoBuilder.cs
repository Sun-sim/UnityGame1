using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using FateRogue.Rooms;
using FateRogue.Cards;
using FateRogue.Player;
using FateRogue.Enemy;
using FateRogue.GameplayCamera;

public static class DemoBuilder
{
    public const string Path = "Assets/_Game/Scenes/Demo01.unity";
    static GameObject Asset(string name) => AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/"+name+".prefab");
    static GameObject Spawn(string name) => (GameObject)PrefabUtility.InstantiatePrefab(Asset(name));

    public static void Build()
    {
        var scene = EditorSceneManager.OpenScene("Assets/_Game/Scenes/TravelerDusk.unity");
        var camera = Camera.main;
        foreach (var root in scene.GetRootGameObjects())
            if (root != camera.gameObject) Object.DestroyImmediate(root);
        Spawn("DemoForest/ForestBattleEnvironment");
        var hero = Spawn("Traveler");
        hero.transform.position = Vector3.back * 2;
        PrefabUtility.RecordPrefabInstancePropertyModifications(hero.transform);
        PrefabUtility.InstantiatePrefab(Asset("DemoForest/TravelerMoonlight"),hero.transform);
        var hud = Spawn("DemoCards/DemoCardHud").GetComponent<CardPlayController>();
        var run = new GameObject("暗林遗迹").AddComponent<DemoRun>();
        var follow = camera.GetComponent<GameplayCameraFollow>();
        follow.Target = run.transform;
        follow.enabled = true;
        camera.clearFlags = CameraClearFlags.SolidColor;
        var c = new SerializedObject(hud);
        c.FindProperty("enemyRoot").objectReferenceValue = run.transform;
        c.FindProperty("targetCamera").objectReferenceValue = camera;
        c.ApplyModifiedPropertiesWithoutUndo();
        var data = new SerializedObject(run);
        void Set(string key,Object value)
        {
            if(!value) throw new System.Exception(key);
            data.FindProperty(key).objectReferenceValue = value;
        }
        Set("player",hero.GetComponent<PlayerDamageReceiver>());
        Set("cards",hud);
        Set("reward",AssetDatabase.LoadAssetAtPath<FateRogue.Data.CardDefinition>("Assets/_Game/ScriptableObjects/MvpCard.asset"));
        Set("melee",Asset("Enemy").GetComponent<EnemyController>());
        Set("ranger",Asset("DemoEnemies/Ranger").GetComponent<EnemyController>());
        Set("elite",Asset("DemoEnemies/Elite").GetComponent<EnemyController>());
        Set("boss",Asset("DemoEnemies/Boss").GetComponent<EnemyController>());
        data.ApplyModifiedPropertiesWithoutUndo();
        if(!EditorSceneManager.SaveScene(scene,Path,true)) throw new System.Exception(Path);
        EditorBuildSettings.scenes = new[]{new EditorBuildSettingsScene(Path,true)};
        Debug.Log("Demo built");
    }
}
