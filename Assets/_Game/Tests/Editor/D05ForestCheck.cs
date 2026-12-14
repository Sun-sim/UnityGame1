using System;
using System.IO;
using System.Linq;
using FateRogue.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace FateRogue.Tests
{
    public static class D05ForestCheck
    {
        const string Key = "FateRogue.D05";
        const string Folder = "Assets/_Game/Prefabs/DemoForest/";

        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/_Game/Scenes/TravelerDusk.unity");
            SessionState.SetBool(Key, true);
            EditorApplication.delayCall += () => EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        static void Watch()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key, false)) return;
                SessionState.EraseBool(Key);
                Verify();
            };
        }

        static void Check(bool condition, string label)
        {
            if (!condition) throw new InvalidOperationException(label);
        }

        static async Awaitable Frames(int count)
        {
            while (count-- > 0) await Awaitable.NextFrameAsync();
        }

        static void Capture(Camera camera, string name)
        {
            var previous = RenderTexture.active;
            var target = camera.targetTexture;
            var rt = RenderTexture.GetTemporary(1920, 1080, 24);
            var image = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = rt;
                camera.Render();
                RenderTexture.active = rt;
                image.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                File.WriteAllBytes("Logs/D05-" + name + ".png", image.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = target;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
                Object.Destroy(image);
            }
        }

        static void Validate(GameObject room)
        {
            Check(!room.GetComponentInChildren<Camera>(true) && !room.GetComponentInChildren<AudioListener>(true),
                "环境重复挂载相机或监听器");
            Check(room.GetComponentsInChildren<Component>(true).All(c => c && (c is DemoForest.GateVisibility || c.GetType().Assembly != typeof(PlayerCombat).Assembly)),
                "脚本缺失或误带玩法");
            var renderers = room.GetComponentsInChildren<Renderer>(true);
            Check(renderers.Length == 23 && room.GetComponentsInChildren<MeshFilter>().All(f => f.sharedMesh), "网格缺失");
            foreach (var material in renderers.SelectMany(r => r.sharedMaterials).Distinct())
                Check(material && material.shader && material.shader.isSupported && !ShaderUtil.ShaderHasError(material.shader)
                    && material.shader.name != "Hidden/InternalErrorShader", "材质异常 " + material);
            var colliders = room.GetComponentsInChildren<Collider>();
            Check(colliders.Length == 35 && colliders.All(c => c.enabled && !c.isTrigger), "碰撞数量或状态错误");
            var floor = colliders.Single(c => c.name == "Walkable Floor");
            Check(Mathf.Abs(floor.bounds.max.y + .08f) < .001f, "地表高度");
            for (int i = 0; i < 32; i++)
            {
                var direction = Quaternion.Euler(0, i * 11.25f, 0) * Vector3.forward;
                Check(Physics.RaycastAll(Vector3.up, direction, 7).Any(h => h.collider.name.StartsWith("Boundary ")
                    && Mathf.Abs(h.distance - 6.49f) < .01f), "外圈缺口 " + i);
            }
            foreach (int sign in new[] { -1, 1 })
                Check(Physics.RaycastAll(new Vector3(sign * 1.95f, 1, 0), Vector3.forward, 3)
                    .Any(h => h.collider.name == "Gate Pillar" && Mathf.Abs(h.distance - 2.48f) < .01f), "门柱 " + sign);
            Debug.Log("[D05] 32 段边界、双柱、地面及 23 个渲染器检查通过");
        }

        static async void Verify()
        {
            int code = 1;
            int fps = Time.captureFramerate;
            try
            {
                Time.captureFramerate = 60;
                var player = Object.FindFirstObjectByType<PlayerCombat>();
                var cam = Camera.main;
                foreach (var g in SceneManager.GetActiveScene().GetRootGameObjects())
                    if (g != player.gameObject && g != cam.gameObject) g.SetActive(false);
                player.transform.Find("Moonlight").gameObject.SetActive(false);
                Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "TravelerMoonlight.prefab"), player.transform, false);
                var room = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "ForestBattleEnvironment.prefab"));
                await Frames(6);
                Physics.SyncTransforms();
                Validate(room);
                Check(Camera.allCamerasCount == 1 && Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length == 1,
                    "相机或监听器数量错误");
                Capture(cam, "Overview");
                var controller = player.GetComponent<CharacterController>();
                async Awaitable Move(float x, float z, string name)
                {
                    controller.enabled = false;
                    player.transform.position = new Vector3(x, 0, z);
                    controller.enabled = true;
                    await Frames(10);
                    Debug.Log("[D05] " + name + " " + player.transform.position);
                    Capture(cam, name);
                }
                await Move(0, 0, "Center");
                float size = cam.orthographicSize;
                cam.orthographicSize = 2.7f;
                Capture(cam, "Detail");
                cam.orthographicSize = size;
                async Awaitable Attack(string name)
                {
                    int limit = 100;
                    while (!player.TryAttack() && --limit > 0) await Frames(1);
                    Check(limit > 0, "攻击未启动");
                    for (limit = 60; limit > 0 && !player.GetComponentInChildren<LineRenderer>(); limit--) await Frames(1);
                    Check(limit > 0, "弧光未生成");
                    Capture(cam, name);
                    await Frames(16);
                }
                await Attack("Swing");
                await Attack("Return");
                await Attack("Finisher");
                await Frames(45);
                await Move(-5.85f, 0, "Edge");
                await Attack("EdgeSwing");
                controller.Move(Vector3.left * 1.5f);
                Check(player.transform.position.x > -6.49f, "越过边界");
                await Move(1.95f, 1.85f, "Gate");
                await Attack("GateSwing");
                controller.Move(Vector3.forward * 1.5f);
                Check(player.transform.position.z < 2.48f, "越过门柱");
                await Move(-1.95f, 4.35f, "Behind");
                await Attack("BehindSwing");
                await Move(0, 5.6f, "Arch");
                await Move(0, -1.3f, "Restored");
                Validate(room);
                Debug.Log("[D05] PASS " + SystemInfo.graphicsDeviceType);
                code = 0;
            }
            catch (Exception e) { Debug.LogException(e); }
            finally
            {
                Time.captureFramerate = fps;
                EditorApplication.Exit(code);
            }
        }
    }
}
