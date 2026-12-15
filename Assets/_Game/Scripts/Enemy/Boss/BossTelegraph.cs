using UnityEngine;
using UnityEngine.Rendering;

namespace FateRogue.Enemy
{
    /// <summary>
    /// 苔冠守卫的地面预警与破绽提示。所有线条在 Awake 时一次性创建，运行期只改点与开关，
    /// 不创建/销毁 GameObject，也不依赖逐帧 LINQ 或临时数组。
    /// </summary>
    internal sealed class BossTelegraph
    {
        private const int ArcSegments = 24;
        private const int CircleSegments = 40;
        private const float OutlineWidth = .055f;
        private const float FillWidth = .095f;
        private const float RingWidth = .060f;
        private const float WeakWidth = .075f;
        private const float LockPulseDuration = .14f;

        private readonly LineRenderer outline;
        private readonly LineRenderer fill;
        private readonly LineRenderer weakness;
        private readonly LineRenderer[] ringSegments = new LineRenderer[3];
        private float lockPulse;

        internal BossTelegraph(Transform parent)
        {
            outline = CreateLine(parent, "攻击预警轮廓");
            fill = CreateLine(parent, "攻击预警填充");
            weakness = CreateLine(parent, "破绽提示");
            for (int index = 0; index < ringSegments.Length; index++)
                ringSegments[index] = CreateLine(parent, "环潮预警" + (index + 1));
            HideAll();
        }

        private static LineRenderer CreateLine(Transform parent, string name)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            var line = child.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.loop = false;
            line.alignment = LineAlignment.View;
            line.textureMode = LineTextureMode.Stretch;
            line.numCapVertices = 2;
            line.numCornerVertices = 2;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.startColor = Color.white;
            line.endColor = Color.white;
            line.enabled = false;
            return line;
        }

        internal float LockPulse => lockPulse;

        internal void Advance(float deltaTime)
        {
            if (lockPulse > 0f)
                lockPulse = Mathf.Max(0f, lockPulse - Mathf.Max(0f, deltaTime));
        }

        internal void FlashLock()
        {
            lockPulse = LockPulseDuration;
        }

        internal void HideAttack()
        {
            SetActive(outline, false, null);
            SetActive(fill, false, null);
            for (int index = 0; index < ringSegments.Length; index++)
                SetActive(ringSegments[index], false, null);
        }

        internal void HideWeakness()
        {
            SetActive(weakness, false, null);
        }

        internal void HideAll()
        {
            HideAttack();
            HideWeakness();
            lockPulse = 0f;
        }

        internal void DrawSweep(Vector3 origin, Vector3 forward, float radius, float angle, float progress, Material material)
        {
            HideAttack();
            SetActive(outline, true, material);
            SetActive(fill, true, material);
            float half = Mathf.Clamp(angle, 1f, 360f) * .5f;
            outline.positionCount = ArcSegments + 4;
            outline.SetPosition(0, origin);
            outline.SetPosition(1, origin + Rotate(forward, -half) * radius);
            for (int index = 0; index <= ArcSegments; index++)
            {
                float degrees = Mathf.Lerp(-half, half, index / (float)ArcSegments);
                outline.SetPosition(index + 2, origin + Rotate(forward, degrees) * radius);
            }
            outline.SetPosition(ArcSegments + 3, origin);
            outline.widthMultiplier = OutlineWidth * PulseScale;

            fill.positionCount = 2;
            fill.SetPosition(0, origin);
            fill.SetPosition(1, origin + Rotate(forward, Mathf.Lerp(-half, half, Mathf.Clamp01(progress))) * radius);
            fill.widthMultiplier = FillWidth * PulseScale;
        }

        internal void DrawSlam(Vector3 center, float radius, float progress, Material material)
        {
            HideAttack();
            SetActive(outline, true, material);
            SetActive(fill, true, material);
            SetCircle(outline, center, radius);
            outline.widthMultiplier = OutlineWidth * PulseScale;
            SetCircle(fill, center, Mathf.Max(.01f, radius * Mathf.Clamp01(progress)));
            fill.widthMultiplier = FillWidth * PulseScale;
        }

        internal void DrawFan(Vector3 origin, Vector3 forward, int count, float spreadDegrees, float range, float progress, Material material)
        {
            HideAttack();
            SetActive(outline, true, material);
            SetActive(fill, true, material);
            count = Mathf.Clamp(count, 1, 12);
            float spread = Mathf.Clamp(spreadDegrees, 0f, 180f);
            float step = count > 1 ? spread / (count - 1) : 0f;
            float half = spread * .5f;
            if (count == 1)
            {
                outline.positionCount = 2;
                outline.SetPosition(0, origin);
                outline.SetPosition(1, origin + forward * range);
            }
            else
            {
                outline.positionCount = count * 2 - 1;
                for (int index = 0; index < count; index++)
                {
                    outline.SetPosition(index * 2, origin + Rotate(forward, -half + step * index) * range);
                    if (index < count - 1)
                        outline.SetPosition(index * 2 + 1, origin);
                }
            }
            outline.widthMultiplier = OutlineWidth * PulseScale;

            fill.positionCount = 2;
            fill.SetPosition(0, origin);
            fill.SetPosition(1, origin + forward * range * Mathf.Clamp01(progress));
            fill.widthMultiplier = FillWidth * PulseScale;
        }

        internal void DrawCharge(Vector3 origin, Vector3 forward, float length, float halfWidth, float progress, Material material)
        {
            HideAttack();
            SetActive(outline, true, material);
            SetActive(fill, true, material);
            Vector3 side = Vector3.Cross(Vector3.up, forward).normalized * halfWidth;
            outline.positionCount = 4;
            outline.SetPosition(0, origin - side);
            outline.SetPosition(1, origin - side + forward * length);
            outline.SetPosition(2, origin + side + forward * length);
            outline.SetPosition(3, origin + side);
            outline.widthMultiplier = OutlineWidth * PulseScale;

            fill.positionCount = 2;
            fill.SetPosition(0, origin);
            fill.SetPosition(1, origin + forward * length * Mathf.Clamp01(progress));
            fill.widthMultiplier = FillWidth * PulseScale;
        }

        internal void DrawRing(Vector3 origin, Vector3 forward, int groupCount, int orbsPerGroup,
            float orbSpacingDegrees, float groupSpacingDegrees, float startRadius, float maxRadius,
            float progress, Material material)
        {
            HideAttack();
            groupCount = Mathf.Clamp(groupCount, 1, ringSegments.Length);
            orbsPerGroup = Mathf.Clamp(orbsPerGroup, 1, 6);
            float halfSpan = (orbsPerGroup - 1) * orbSpacingDegrees * .5f;
            float width = RingWidth * PulseScale * (.85f + .30f * Mathf.Clamp01(progress));
            for (int group = 0; group < groupCount; group++)
            {
                var line = ringSegments[group];
                SetActive(line, true, material);
                float center = group * groupSpacingDegrees;
                float startDegrees = center - halfSpan;
                float endDegrees = center + halfSpan;
                line.positionCount = ArcSegments + 4;
                line.SetPosition(0, origin + Rotate(forward, startDegrees) * startRadius);
                line.SetPosition(1, origin + Rotate(forward, startDegrees) * maxRadius);
                for (int index = 0; index <= ArcSegments; index++)
                {
                    float degrees = Mathf.Lerp(startDegrees, endDegrees, index / (float)ArcSegments);
                    line.SetPosition(index + 2, origin + Rotate(forward, degrees) * maxRadius);
                }
                line.SetPosition(ArcSegments + 3, origin + Rotate(forward, endDegrees) * startRadius);
                line.widthMultiplier = width;
            }
        }

        internal void DrawWeakness(Vector3 center, float radius, float elapsed, bool strong, Material material)
        {
            SetActive(weakness, true, material);
            SetCircle(weakness, center, radius);
            float pulse = .5f + .5f * Mathf.Sin(elapsed * Mathf.PI * 4f);
            weakness.widthMultiplier = WeakWidth * (strong ? 1.3f : 1f) * (.75f + .45f * pulse);
        }

        internal void DrawPhaseAura(Vector3 center, float progress, Material material)
        {
            float clamped = Mathf.Clamp01(progress);
            float radius = Mathf.Lerp(1.0f, 2.3f, clamped);
            SetActive(weakness, true, material);
            SetCircle(weakness, center, radius);
            weakness.widthMultiplier = WeakWidth * (1.0f + .35f * Mathf.Sin(clamped * Mathf.PI));
        }

        private float PulseScale => 1f + 1.25f * (lockPulse / LockPulseDuration);

        private static void SetActive(LineRenderer line, bool active, Material material)
        {
            if (active && material && line.sharedMaterial != material)
                line.sharedMaterial = material;
            if (line.enabled != active)
                line.enabled = active;
        }

        private static void SetCircle(LineRenderer line, Vector3 center, float radius)
        {
            line.positionCount = CircleSegments + 1;
            for (int index = 0; index <= CircleSegments; index++)
            {
                float degrees = 360f * index / CircleSegments;
                line.SetPosition(index, center + Rotate(Vector3.forward, degrees) * radius);
            }
        }

        private static Vector3 Rotate(Vector3 forward, float degrees)
        {
            float radians = degrees * Mathf.Deg2Rad;
            float sin = Mathf.Sin(radians);
            float cos = Mathf.Cos(radians);
            return new Vector3(forward.x * cos + forward.z * sin, 0f, forward.z * cos - forward.x * sin);
        }
    }
}
