using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FateRogue.Player
{
    [DisallowMultipleComponent]
    public sealed class PlayerAttackFeedback : MonoBehaviour
    {
        private const int ArcSegments = 24;
        private static readonly Color SwingColor = new Color(0.37f, 0.92f, 1f);
        private static readonly Color HitColor = new Color(1f, 0.78f, 0.36f);

        [SerializeField] private Material swingMaterial;
        [SerializeField] private Material hitMaterial;
        [SerializeField] private KnightVisual visual;

        private readonly List<(LineRenderer line, Color color, double started, float duration)> effects = new();

        internal void PlaySwing(Vector3 origin, Vector3 forward, float range, float angle, int stage, float attackSpeed)
        {
            if (!isActiveAndEnabled)
                return;

            if (visual && stage == 0)
                visual.PlayAttack(attackSpeed);
            if (!swingMaterial)
                return;

            bool heavy = stage >= 3;
            var color = heavy ? new Color(1f, .48f, .18f) : SwingColor;
            var line = CreateLine("普攻弧光", swingMaterial, color, heavy ? .17f : .10f, heavy ? .23f : .16f);
            line.positionCount = ArcSegments + 1;
            for (int i = 0; i <= ArcSegments; i++)
            {
                float yaw = Mathf.Lerp(-angle * 0.5f, angle * 0.5f, i / (float)ArcSegments);
                float lift = stage == 0 ? 0 : (i / (float)ArcSegments - .5f) * (stage == 2 ? -.65f : .65f);
                line.SetPosition(i, origin + Vector3.up * lift + Quaternion.AngleAxis(yaw, Vector3.up) * forward * range);
            }
        }

        internal void PlayHit(Vector3 position)
        {
            if (!isActiveAndEnabled || !hitMaterial)
                return;

            var line = CreateLine("普攻命中闪光", hitMaterial, HitColor, 0.085f, 0.14f);
            line.positionCount = 8;
            line.loop = true;
            for (int i = 0; i < line.positionCount; i++)
            {
                float radius = i % 2 == 0 ? 0.32f : 0.075f;
                Vector3 spoke = Quaternion.AngleAxis(i * 45f, Vector3.up) * Vector3.forward;
                line.SetPosition(i, position + spoke * radius);
            }
        }

        private LineRenderer CreateLine(string effectName, Material material, Color color, float width, float duration)
        {
            var effect = new GameObject(effectName);
            effect.layer = gameObject.layer;
            effect.transform.SetParent(transform, false);
            var line = effect.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.sharedMaterial = material;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.widthMultiplier = width;
            line.startColor = line.endColor = color;
            line.numCapVertices = 4;
            effects.Add((line, color, Time.timeAsDouble, duration));
            return line;
        }

        private void LateUpdate()
        {
            if (Time.timeScale <= 0f)
                return;

            double now = Time.timeAsDouble;
            for (int i = effects.Count - 1; i >= 0; i--)
            {
                var effect = effects[i];
                float progress = (float)((now - effect.started) / effect.duration);
                if (progress >= 1f)
                {
                    Destroy(effect.line.gameObject);
                    effects.RemoveAt(i);
                    continue;
                }

                Color color = effect.color;
                color.a *= 1f - progress;
                effect.line.startColor = effect.line.endColor = color;
            }
        }

        private void OnDisable()
        {
            foreach (var effect in effects)
                Destroy(effect.line.gameObject);
            effects.Clear();
        }
    }
}
