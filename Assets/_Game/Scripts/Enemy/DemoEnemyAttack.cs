using FateRogue.Combat;
using UnityEngine;

namespace FateRogue.Enemy
{
    // 由 EnemyController 唯一驱动，所有阶段使用同一份缩放时间。
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EnemyController))]
    public sealed class DemoEnemyAttack : MonoBehaviour, IEnemyAttackDriver
    {
        private enum Role { Ranger, Elite, Boss }
        private enum Phase { Seek, Windup, Charge, Recover }
        private enum Move { Bolt, Rush, Slam, Volley }

        [SerializeField] private Role role;
        [SerializeField] private Material signal;
        [SerializeField] private GameObject orbPrefab;
        [SerializeField] private float speed = 2.4f;

        private const float SlamRadius = 2.8f;
        private const float RushDistance = 5.6f;
        private const float RushSpeed = 11f;
        private const float BoltSpeed = 6.5f;
        private const float BoltRadius = .18f;
        private const float BoltReach = 10f;
        private const float VolleyAngle = 23f;
        private const float ShotHeight = .86f;

        private EnemyController owner;
        private CharacterController body;
        private EnemyVisual visual;
        private Phase phase;
        private Move move;
        private Vector3 heading;
        private double started;
        private double readyAt;
        private float remaining;
        private Transform chargeTarget;
        private bool touchedTarget;
        private bool preferSlam;
        private LineRenderer outline;
        private LineRenderer fill;
        private readonly Transform[] bolts = new Transform[5];
        private readonly Vector3[] directions = new Vector3[5];
        private readonly Vector3[] positions = new Vector3[5];
        private float flight;

        private float Windup => move switch
        {
            Move.Bolt => .68f,
            Move.Rush => .85f,
            Move.Slam => 1.05f,
            _ => .9f
        };

        private float Recovery => move switch
        {
            Move.Bolt => .55f,
            Move.Rush => 1.15f,
            Move.Slam => 1.2f,
            _ => .85f
        };

        private void Awake()
        {
            owner = GetComponent<EnemyController>();
            body = GetComponent<CharacterController>();
            visual = GetComponentInChildren<EnemyVisual>();
            outline = MakeLine("攻击边界", .065f);
            fill = MakeLine("蓄力进度", .11f);
            if (role == Role.Elite)
                return;

            PrepareShots(role == Role.Boss ? 3 : 1);
        }

        private int shotCount;
        private Camera arenaCamera;

        internal void ExpandVolley()
        {
            arenaCamera = Camera.main;
            if (role == Role.Elite) return;
            PrepareShots(role == Role.Boss ? 5 : 3);
        }

        private void PrepareShots(int count)
        {
            for (; shotCount < count; shotCount++)
            {
                bolts[shotCount] = Instantiate(orbPrefab, transform).transform;
                bolts[shotCount].gameObject.SetActive(false);
            }
        }

        private LineRenderer MakeLine(string label, float width)
        {
            var line = new GameObject(label).AddComponent<LineRenderer>();
            line.transform.SetParent(transform, false);
            line.sharedMaterial = signal;
            line.widthMultiplier = width;
            line.useWorldSpace = true;
            line.numCornerVertices = 3;
            line.numCapVertices = 3;
            line.enabled = false;
            return line;
        }

        private void OnDisable() => Clear();

        public void Clear()
        {
            phase = Phase.Seek;
            chargeTarget = null;
            touchedTarget = false;
            flight = 0;
            if (outline) outline.enabled = false;
            if (fill) fill.enabled = false;
            foreach (var bolt in bolts)
                if (bolt) bolt.gameObject.SetActive(false);
            if (visual) visual.ResetPose();
        }

        public void Tick(Transform target, IDamageable receiver, double now, bool beingPushed)
        {
            if (flight > 0f)
            {
                // 命中可能同步触发房间结束并清空目标。本帧不再重新进入追踪。
                if (AdvanceBolts(target, receiver))
                    return;
            }

            float elapsed = (float)(now - started);
            switch (phase)
            {
                case Phase.Windup:
                    if (elapsed < Windup)
                        Telegraph(elapsed / Windup);
                    else
                        Release(target, receiver, now);
                    break;
                case Phase.Charge:
                    Charge(target, receiver, now);
                    break;
                case Phase.Recover:
                    if (elapsed < Recovery)
                        visual.ShowRecovery(visual.AttackRecoveryDuration * elapsed / Recovery);
                    else
                    {
                        phase = Phase.Seek;
                        visual.ResetPose();
                    }
                    break;
                default:
                    if (!beingPushed)
                        Seek(target, now);
                    break;
            }
            // 弹体归属敌人以便禁用时回收，飞行轨迹独立于发射后的移动和转向。
            for (int i = 0; i < bolts.Length; i++)
                if (bolts[i] && bolts[i].gameObject.activeSelf)
                    bolts[i].position = positions[i];
        }

        private void Seek(Transform target, double now)
        {
            Vector3 offset = target.position - transform.position;
            offset.y = 0;
            float distance = offset.magnitude;
            Vector3 forward = distance > .001f ? offset / distance : transform.forward;
            transform.rotation = Quaternion.LookRotation(forward);
            float range = role switch
            {
                Role.Ranger => 6.6f,
                Role.Elite => RushDistance,
                _ => preferSlam ? 2.4f : 8.5f
            };

            // 射手在冷却间隙退开，退到墙边时仍能按时出手。
            bool retreat = role == Role.Ranger && distance < 4f && now < readyAt;
            var view = arenaCamera ? arenaCamera.WorldToViewportPoint(transform.position + Vector3.up) : Vector3.one * .5f;
            bool outside = view.x < .05f || view.x > .95f || view.y < .08f || view.y > .92f;
            if (outside) retreat = false;
            if (outside || distance > range || retreat)
            {
                Vector3 direction = owner.GetChaseDirection(retreat ? -forward : forward);
                body.SimpleMove(direction * speed);
                if (body.enabled && owner.enabled && isActiveAndEnabled)
                    visual.Follow(Vector3.ProjectOnPlane(body.velocity, Vector3.up).sqrMagnitude > .01f);
                return;
            }

            visual.Follow(false);
            if (now < readyAt || flight > 0f)
                return;

            move = role switch
            {
                Role.Ranger => Move.Bolt,
                Role.Elite => Move.Rush,
                _ => preferSlam || (readyAt == 0 && distance <= 2.4f) ? Move.Slam : Move.Volley
            };
            heading = forward;
            phase = Phase.Windup;
            started = now;
            readyAt = now + (role == Role.Ranger ? 2.65f : role == Role.Elite ? 3.25f : 2.85f);
            Telegraph(0f);
        }

        private void Telegraph(float progress)
        {
            visual.ShowWindup(progress);
            Vector3 center = transform.position + Vector3.up * .06f;
            outline.enabled = fill.enabled = true;
            if (move == Move.Slam)
            {
                Ring(outline, center, SlamRadius);
                Ring(fill, center, SlamRadius * Mathf.Lerp(.12f, 1f, progress));
                return;
            }

            float length = move == Move.Rush ? RushDistance : BoltReach;
            if (move == Move.Volley || (move == Move.Bolt && shotCount > 1))
            {
                outline.positionCount = 2 * shotCount - 1;
                for (int i = 0; i < shotCount; i++)
                {
                    if (i > 0) outline.SetPosition(2 * i - 1, center);
                    outline.SetPosition(2 * i, center + ShotDirection(i) * length);
                }
            }
            else
            {
                Vector3 side = Vector3.Cross(Vector3.up, heading) * (move == Move.Rush ? body.radius : BoltRadius);
                outline.positionCount = 4;
                outline.SetPosition(0, center - side);
                outline.SetPosition(1, center - side + heading * length);
                outline.SetPosition(2, center + side + heading * length);
                outline.SetPosition(3, center + side);
            }
            fill.positionCount = 2;
            fill.SetPosition(0, center);
            fill.SetPosition(1, center + heading * length * progress);
        }

        private static void Ring(LineRenderer line, Vector3 center, float radius)
        {
            const int segments = 64;
            line.positionCount = segments + 1;
            for (int i = 0; i <= segments; i++)
            {
                float angle = i * (Mathf.PI * 2f / segments);
                line.SetPosition(i, center + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * radius);
            }
        }

        private Vector3 ShotDirection(int index) => Rotated((index - shotCount / 2) * VolleyAngle);

        private Vector3 Rotated(float angle) => Quaternion.AngleAxis(angle, Vector3.up) * heading;

        private void Release(Transform target, IDamageable receiver, double now)
        {
            outline.enabled = fill.enabled = false;
            visual.ShowRecovery(0);
            started = now;
            if (move == Move.Rush)
            {
                phase = Phase.Charge;
                chargeTarget = target;
                touchedTarget = false;
                remaining = RushDistance;
                return;
            }

            phase = Phase.Recover;
            if (move == Move.Slam)
            {
                preferSlam = false;
                if (Vector3.Distance(target.position, transform.position) <= SlamRadius)
                    receiver.TryApplyDamage(28f);
                return;
            }

            preferSlam = role == Role.Boss;
            flight = BoltReach;
            for (int i = 0; i < bolts.Length && bolts[i]; i++)
            {
                directions[i] = ShotDirection(i);
                positions[i] = transform.position + Vector3.up * ShotHeight;
                bolts[i].position = positions[i];
                bolts[i].gameObject.SetActive(true);
            }
        }

        private void OnControllerColliderHit(ControllerColliderHit contact)
        {
            if (phase == Phase.Charge && chargeTarget && contact.transform.IsChildOf(chargeTarget))
                touchedTarget = true;
        }

        private void Charge(Transform target, IDamageable receiver, double now)
        {
            float step = Mathf.Min(remaining, RushSpeed * Time.deltaTime);
            if (step <= 0f)
                return;
            Vector3 before = transform.position;
            var flags = body.Move(heading * step);
            if (phase != Phase.Charge || !body.enabled || !target)
                return;
            remaining -= step;
            Vector3 nearest = Vector3.ProjectOnPlane(target.position - before, Vector3.up);
            nearest -= heading * Mathf.Clamp(Vector3.Dot(nearest, heading), 0f,
                Mathf.Max(0f, Vector3.Dot(transform.position - before, heading)));
            float targetRadius = target.TryGetComponent<CharacterController>(out var victim) ? victim.radius : .4f;
            bool hit = touchedTarget || nearest.magnitude <= body.radius + targetRadius;
            if (!hit && remaining > 0f && (flags & CollisionFlags.Sides) == 0)
                return;

            phase = Phase.Recover;
            chargeTarget = null;
            started = now;
            if (hit)
                receiver.TryApplyDamage(22f);
        }

        private bool AdvanceBolts(Transform target, IDamageable receiver)
        {
            float step = Mathf.Min(flight, BoltSpeed * Time.deltaTime);
            if (step <= 0f)
                return false;
            flight -= step;
            bool flying = false;
            for (int i = 0; i < bolts.Length; i++)
            {
                Transform bolt = bolts[i];
                if (!bolt || !bolt.gameObject.activeSelf)
                    continue;

                float closest = float.PositiveInfinity;
                bool hitTarget = false;
                foreach (var hit in Physics.SphereCastAll(positions[i], BoltRadius, directions[i], step,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    if (hit.distance >= closest || hit.collider.GetComponentInParent<EnemyController>())
                        continue;
                    closest = hit.distance;
                    hitTarget = hit.transform == target || hit.transform.IsChildOf(target);
                }

                if (hitTarget)
                {
                    // 同一轮扇射只处理首次接触，闪避拒伤也会消耗本轮。
                    flight = 0;
                    foreach (var other in bolts)
                        if (other) other.gameObject.SetActive(false);
                    receiver.TryApplyDamage(role == Role.Boss ? 18f : 12f);
                    return true;
                }
                if (flight <= 0f || !float.IsPositiveInfinity(closest))
                    bolt.gameObject.SetActive(false);
                else
                {
                    positions[i] += directions[i] * step;
                    flying = true;
                }
            }
            if (!flying)
                flight = 0;
            return false;
        }
    }
}
