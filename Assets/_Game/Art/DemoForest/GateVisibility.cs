using System.Collections.Generic;
using UnityEngine;

namespace FateRogue.DemoForest
{
    // 门与周边遗迹共用网格。只对门后角色的投影开窗，保持原碰撞和投影。
    public sealed class GateVisibility : MonoBehaviour
    {
        [SerializeField] Renderer[] gateMeshes;
        static readonly int Actors = Shader.PropertyToID("_GateActors");
        static readonly int Count = Shader.PropertyToID("_GateCount");
        readonly Collider[] hits = new Collider[32];
        readonly Vector4[] actors = new Vector4[24];
        readonly List<LineRenderer> lines = new(4);
        readonly List<CharacterController> nearby = new(12);
        MaterialPropertyBlock properties;
        bool applied;

        public void Expand(Transform cameraRig, float factor)
        {
            // 背景画和前景光束覆盖镜头，不参与地面和边界扩建。
            foreach (var child in GetComponentsInChildren<Transform>())
                if (child.name == "Ravine" || child.name == "Light Shafts")
                    child.SetParent(cameraRig, true);
            transform.localScale = new Vector3(factor, 1, factor);
        }

        void LateUpdate()
        {
            nearby.Clear();
            float size = transform.lossyScale.z;
            int found = Physics.OverlapBoxNonAlloc(new Vector3(0, 1, 3.5f * size), new Vector3(5 * size, 2, 3.5f * size), hits,
                Quaternion.identity, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            int count = 0;
            for (int i = 0; i < found && count < actors.Length; i++)
            {
                if (hits[i] is not CharacterController controller) continue;
                nearby.Add(controller);
                var center = controller.bounds.center;
                float fade = Mathf.SmoothStep(0, 1, (center.z - 3.05f * size) / .75f);
                if (fade <= 0) continue;
                float scale = Mathf.Max(1, controller.bounds.extents.y);
                actors[count++] = new Vector4(center.x, center.y, center.z, fade * scale * scale);
            }
            // 角色优先。弧光可能延伸到角色轮廓以外，沿世界空间折线采样。
            foreach (var controller in nearby)
            {
                if (count == actors.Length) break;
                controller.GetComponentsInChildren(false, lines);
                foreach (var line in lines)
                {
                    if (!line.enabled || !line.useWorldSpace || line.positionCount < 2) continue;
                    for (int i = 0; i < line.positionCount && count < actors.Length; i += 2)
                    {
                        var point = line.GetPosition(i);
                        if (point.z < 3 * size || Mathf.Abs(point.x) > 3.2f * size) continue;
                        actors[count++] = new Vector4(point.x, point.y, point.z, .23f);
                    }
                }
            }
            if (count == 0)
            {
                Clear();
                return;
            }

            properties ??= new MaterialPropertyBlock();
            properties.SetFloat("_GateScale", size);
            properties.SetVectorArray(Actors, actors);
            properties.SetInt(Count, count);
            foreach (var mesh in gateMeshes) mesh.SetPropertyBlock(properties);
            applied = true;
        }

        void OnDisable() => Clear();

        void Clear()
        {
            if (!applied) return;
            foreach (var mesh in gateMeshes)
                if (mesh) mesh.SetPropertyBlock(null);
            applied = false;
        }
    }
}
