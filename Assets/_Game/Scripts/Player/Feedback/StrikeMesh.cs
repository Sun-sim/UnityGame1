using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FateRogue.Player
{
    // 每个材质一份动态网格。保留世界坐标到上传时再变换，转身不会带走上一击。
    internal sealed class StrikeMesh
    {
        private readonly Mesh mesh;
        private readonly MeshRenderer renderer;
        private readonly List<Vector3> points = new(1024);
        private readonly List<Color32> colors = new(1024);
        private readonly List<int> indices = new(3072);

        internal StrikeMesh(Transform parent, Material material, string name)
        {
            var node = new GameObject(name) { layer = parent.gameObject.layer };
            node.transform.SetParent(parent, false);
            mesh = new Mesh { name = name };
            mesh.MarkDynamic();
            node.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = node.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
        }

        internal void Begin()
        {
            points.Clear();
            colors.Clear();
            indices.Clear();
        }

        private void Vertex(Vector3 point, Color color)
        {
            points.Add(point);
            colors.Add(color);
        }

        private void Join()
        {
            int i = points.Count - 4;
            indices.Add(i);
            indices.Add(i + 1);
            indices.Add(i + 2);
            indices.Add(i + 2);
            indices.Add(i + 1);
            indices.Add(i + 3);
        }

        internal void Strip(Vector3 a, Vector3 b, Color inner, Color outer, bool first)
        {
            Vertex(a, inner);
            Vertex(b, outer);
            if (!first) Join();
        }

        // 不对称尖梭，尖端衰减，沿运动方向拉长。
        internal void Shard(Vector3 center, Vector3 axis, Vector3 side, Color tint)
        {
            Color tip = tint;
            tip.a *= .18f;
            Vertex(center - axis, tip);
            Vertex(center + side, tint);
            Vertex(center - side, tint);
            Vertex(center + axis * .55f, tint);
            Join();
        }

        internal void Halo(Vector3 p, Vector3 x, Vector3 y, Color color)
        {
            Color edge = color;
            edge.a = 0;
            for (int i = 0; i <= 16; i++)
            {
                float a = Mathf.PI * i / 8;
                Strip(p, p + x * Mathf.Cos(a) + y * Mathf.Sin(a), color, edge, i == 0);
            }
        }

        internal void Upload(Matrix4x4 local)
        {
            renderer.enabled = points.Count > 0;
            if (!renderer.enabled) return;
            for (int i = 0; i < points.Count; i++)
                points[i] = local.MultiplyPoint3x4(points[i]);
            mesh.Clear();
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0);
        }

        internal void Hide() => renderer.enabled = false;

        internal void Dispose()
        {
            Object.Destroy(mesh);
            if (renderer) Object.Destroy(renderer.gameObject);
        }
    }
}
