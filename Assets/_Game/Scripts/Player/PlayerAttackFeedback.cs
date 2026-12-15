using UnityEngine;
using UnityEngine.Rendering;

namespace FateRogue.Player
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(220)]
    public sealed class PlayerAttackFeedback : MonoBehaviour
    {
        [SerializeField] private Material swingMaterial;
        [SerializeField] private Material hitMaterial;
        [SerializeField] private KnightVisual visual;

        private const int Segments = 48;
        private const int MaxHits = 8;
        private static readonly Color Ice = new(.84f, 1f, 1f);
        private static readonly Color Blue = new(.05f, .65f, 1f);
        private static readonly Color Aqua = new(.24f, 1f, .94f);
        private static readonly Color Gold = new(1f, .63f, .18f);
        private readonly Vector3[] arcPoints = new Vector3[Segments + 1];
        private readonly Vector3[] directions = new Vector3[Segments + 1];
        private readonly Vector3[] contacts = new Vector3[MaxHits];
        private readonly LineRenderer[] rings = new LineRenderer[MaxHits];
        private LineRenderer edge;
        private StrikeMesh blade, sparks;
        private PlayerCombat combat;
        private PlayerController controller;
        private PlayerDamageReceiver receiver;
        private Vector3 origin, forward, previous, dashStart, dashEnd;
        private int stage, hitCount;
        private float range, angle, lifetime;
        private double started, dashTime = -10;
        private bool active, dirty, moving;

        private void Awake()
        {
            combat = GetComponent<PlayerCombat>();
            controller = GetComponent<PlayerController>();
            receiver = GetComponent<PlayerDamageReceiver>();
            blade = new StrikeMesh(transform, swingMaterial, "月弧");
            sparks = new StrikeMesh(transform, hitMaterial, "星火");
            edge = CreateLine("刃锋", swingMaterial, false);
            edge.positionCount = Segments + 1;
            edge.widthCurve = new AnimationCurve(new Keyframe(0, 0), new Keyframe(.67f, 1), new Keyframe(1, 0));
        }

        private void OnEnable() => previous = transform.position;

        private LineRenderer CreateLine(string label, Material material, bool loop)
        {
            var node = new GameObject(label) { layer = gameObject.layer };
            node.transform.SetParent(transform, false);
            var line = node.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.loop = loop;
            line.sharedMaterial = material;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            node.SetActive(false);
            return line;
        }

        internal void PlaySwing(Vector3 origin, Vector3 forward, float range, float angle, int stage, float attackSpeed)
        {
            if (!isActiveAndEnabled) return;
            if (visual && stage == 0) visual.PlayAttack(attackSpeed);
            if (!swingMaterial) return;

            ClearStrike();
            this.origin = origin;
            this.forward = forward;
            this.range = range;
            this.angle = angle;
            this.stage = stage;
            started = Time.timeAsDouble;
            lifetime = (stage switch { 2 => .16f, 3 => .29f, 4 => .21f, _ => .18f })
                / Mathf.Clamp(attackSpeed, .8f, 1.6f);
            active = dirty = true;
            edge.gameObject.SetActive(true);
            DrawEdge(0);
        }

        internal void PlayHit(Vector3 position)
        {
            if (!isActiveAndEnabled || !active || !hitMaterial || hitCount >= MaxHits) return;
            contacts[hitCount] = position;
            // 旧版单击场景保留逐目标闭环，连招的亮核和碎片合并绘制。
            if (stage == 0)
            {
                var ring = rings[hitCount] ??= CreateLine("命中波纹", hitMaterial, true);
                ring.gameObject.SetActive(true);
                ring.positionCount = 16;
                ring.widthMultiplier = .024f;
                ring.startColor = ring.endColor = Gold;
                for (int i = 0; i < 16; i++)
                {
                    float a = i * Mathf.PI / 8;
                    ring.SetPosition(i, position + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * .23f);
                }
            }
            hitCount++;
            dirty = true;
        }

        private static Color Fade(Color c, float alpha)
        {
            c.a = alpha;
            return c;
        }

        private void LateUpdate()
        {
            if ((combat && !combat.isActiveAndEnabled) || (controller && !controller.isActiveAndEnabled)
                || (receiver && receiver.Health && receiver.Health.IsDead))
            {
                if (active || moving || dashTime >= 0) ResetEffects();
                previous = transform.position;
                return;
            }

            // 判伤当帧可能已经取得顿帧句柄，仍需提交一次新几何。
            if (Time.timeScale <= 0 && !dirty) return;
            double now = Time.timeAsDouble;
            if (Time.deltaTime > 0 && Time.timeScale > 0)
            {
                Vector3 delta = transform.position - previous;
                delta.y = 0;
                float speed = delta.magnitude / Time.deltaTime;
                bool fast = combat && speed > 8 && speed < 22 && (moving || combat.IsInvulnerable);
                if (fast)
                {
                    if (!moving) dashStart = previous;
                    dashEnd = transform.position;
                    dashTime = now;
                }
                moving = fast;
                previous = transform.position;
            }
            if (!active && dashTime < 0) return;
            dirty = false;
            blade.Begin();
            sparks.Begin();
            if (dashTime >= 0)
            {
                float age = (float)(now - dashTime) / .17f;
                if (age >= 1) dashTime = -10;
                else if (swingMaterial) DrawWake(age);
            }
            if (active)
            {
                float t = (float)(now - started) / lifetime;
                if (t >= 1) ClearStrike();
                else
                {
                    DrawEdge(t);
                    DrawCut(t);
                    for (int i = 0; i < hitCount; i++) DrawImpact(i, t);
                }
            }
            Matrix4x4 local = transform.worldToLocalMatrix;
            blade.Upload(local);
            sparks.Upload(local);
        }

        // 判伤瞬间刃尖已经通过正前方，余势完成剩余弧段，尾端随后追上。
        private Vector3 Sample(float u, float t, out Vector3 radial)
        {
            float sweep = Mathf.Lerp(stage == 3 ? .84f : .68f, 1, 1 - Mathf.Pow(1 - Mathf.Min(1, t * 2.4f), 3));
            float phase = Mathf.Lerp(t * t * .94f, sweep, u);
            float yaw = (phase - .5f) * angle * (stage == 2 ? 1 : -1);
            radial = Quaternion.AngleAxis(yaw, Vector3.up) * forward;
            float slope = stage switch { 2 => .82f, 3 => -1.08f, 4 => .13f, _ => -.48f };
            float radius = range * (.91f + .08f * Mathf.Sin(Mathf.PI * phase) + .045f * t);
            return origin + radial * radius + Vector3.up * ((phase - .5f) * slope);
        }

        private void DrawEdge(float t)
        {
            edge.widthMultiplier = (stage == 3 ? .105f : .059f) * (1 - t);
            edge.startColor = Fade(Aqua, .32f * (1 - t));
            edge.endColor = Fade(Ice, 1 - t * t);
            for (int i = 0; i <= Segments; i++)
                arcPoints[i] = Sample(i / (float)Segments, t, out directions[i]);
            edge.SetPositions(arcPoints);
        }

        private void DrawCut(float t)
        {
            bool heavy = stage == 3;
            float fade = 1 - t;
            Color tint = stage == 2 ? Aqua : Blue;
            for (int layer = 0; layer < (heavy ? 5 : 3); layer++)
            {
                for (int i = 0; i <= Segments; i++)
                {
                    float u = i / (float)Segments;
                    Vector3 p = arcPoints[i];
                    Vector3 r = directions[i];
                    float envelope = Mathf.Sin(Mathf.PI * u) * (.42f + u);
                    float width = envelope * fade * (heavy ? .87f : stage == 2 ? .48f : .36f);
                    float a = fade * envelope;
                    bool first = i == 0;
                    switch (layer)
                    {
                        case 0:
                            blade.Strip(p - r * width, p, Fade(Blue, 0), Fade(tint, a * .86f), first);
                            break;
                        case 1:
                            blade.Strip(p, p + r * width * .39f, Fade(Aqua, a * .64f), Fade(Blue, 0), first);
                            break;
                        case 2:
                            blade.Strip(p - r * width * .22f, p, Fade(Aqua, 0), Fade(Ice, a), first);
                            break;
                        case 3:
                            Vector3 echo = p - r * width * .68f + Vector3.up * (.2f * envelope);
                            blade.Strip(echo, echo + r * width * .08f, Fade(Blue, 0), Fade(Aqua, a), first);
                            break;
                        case 4:
                            Vector3 wave = origin - Vector3.up * .88f + r * range * (.69f + .43f * (1 - fade * fade));
                            blade.Strip(wave - r * width * .42f, wave, Fade(Blue, 0), Fade(Aqua, a * .73f), first);
                            break;
                    }
                }
            }
            Vector3 head = arcPoints[40];
            Vector3 normal = directions[40];
            Vector3 tangent = Vector3.Cross(Vector3.up, normal);
            blade.Halo(head, tangent * .57f, normal * .32f, Fade(Ice, fade * .85f));
        }

        private void DrawWake(float t)
        {
            Vector3 path = dashEnd - dashStart;
            Vector3 right = Vector3.Cross(Vector3.up, path).normalized;
            for (int i = -1; i <= 1; i++)
            {
                Vector3 offset = right * (.29f * i) + Vector3.up * (.85f + .24f * i);
                Vector3 tail = dashStart + offset + path * (.1f * (i + 1) + t * .65f);
                Vector3 tip = dashEnd + offset - right * (.12f * i);
                float alpha = (1 - t) * (i == 0 ? .84f : .46f);
                Vector3 half = (tip - tail) * .5f;
                blade.Shard(tail + half, half, right * .09f, Fade(Blue, alpha));
                blade.Shard(tail + half, half, right * .025f, Fade(Ice, alpha));
            }
        }

        private void DrawImpact(int index, float t)
        {
            Vector3 p = contacts[index];
            Vector3 outward = Vector3.ProjectOnPlane(p - origin, Vector3.up).normalized;
            if (outward.sqrMagnitude < .01f) outward = forward;
            Vector3 side = Vector3.Cross(Vector3.up, outward);
            bool heavy = stage == 3;
            float size = (heavy ? .92f : stage == 4 ? .73f : .56f) * (hitCount > 3 ? .8f : 1);
            float fade = 1 - t;
            float core = fade * fade * fade;
            Vector3 slash = stage == 4 ? outward + Vector3.up * .25f : (stage == 2 ? -side : side) + Vector3.up * .47f;
            sparks.Halo(p, side * size, outward * size, Fade(Gold, core * .72f));
            sparks.Halo(p, side * size * .56f, outward * size * .56f, Fade(Ice, core));
            Vector3 across = stage == 4 ? side : outward + Vector3.up;
            sparks.Shard(p, slash * (size * 1.35f * fade), across * (.1f * core), Fade(Ice, core));
            sparks.Shard(p, Vector3.up * (size * .81f), side * (.075f * core), Fade(Gold, core));

            int count = hitCount > 3 ? 5 : heavy ? 11 : 6;
            for (int i = 0; i < count; i++)
            {
                float seed = i * 2.4f + index * .73f;
                Vector3 direction = (outward * (.65f + Mathf.Cos(seed)) + side * Mathf.Sin(seed)
                    + Vector3.up * (.18f + .23f * (i % 4))).normalized;
                float speed = .68f + (i % 3) * .28f;
                Vector3 center = p + direction * (size * speed * (.24f + 1 - fade * fade))
                    - Vector3.up * (t * t * .5f);
                Vector3 cross = Vector3.Cross(direction, new Vector3(0, .8f, -.6f)).normalized;
                sparks.Shard(center, direction * (size * .32f * fade), cross * (.052f * fade),
                    Fade(i % 3 == 0 ? Ice : Gold, fade));
            }
            if (stage == 0) rings[index].startColor = rings[index].endColor = Fade(Gold, fade);
        }

        private void ClearStrike()
        {
            active = dirty = false;
            if (edge) edge.gameObject.SetActive(false);
            if (stage == 0)
                for (int i = 0; i < hitCount; i++) rings[i].gameObject.SetActive(false);
            hitCount = 0;
        }

        private void OnDisable() => ResetEffects();

        private void ResetEffects()
        {
            ClearStrike();
            moving = false;
            dashTime = -10;
            blade?.Hide();
            sparks?.Hide();
        }

        private void OnDestroy()
        {
            blade?.Dispose();
            sparks?.Dispose();
            if (edge) Destroy(edge.gameObject);
            foreach (var ring in rings)
                if (ring) Destroy(ring.gameObject);
        }
    }
}
