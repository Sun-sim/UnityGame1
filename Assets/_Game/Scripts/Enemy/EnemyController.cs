using FateRogue.Combat;
using FateRogue.Rooms;
using UnityEngine;

namespace FateRogue.Enemy
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController), typeof(Health))]
    public sealed class EnemyController : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float moveSpeed = 2.5f;
        [SerializeField, Min(0.01f)] private float attackRange = 1.55f;
        [SerializeField, Min(1f)] private float attackInterval = 1f;
        [SerializeField, Min(0.01f)] private float attackDamage = 15f;
        [SerializeField, Min(0.01f)] private float attackWindup = 0.3f;
        [SerializeField, Range(0f, 360f)] private float attackAngle = 120f;
        [SerializeField] private EnemyVisual visual;

        private CharacterController characterController;
        private IEnemyAttackDriver special;
        private Behaviour driverComponent;
        private SingleCombatRoom room;
        private Health health;
        private Transform target;
        private IDamageable targetDamageable;
        private double nextAttackTime;
        private double windupStartedAt;
        private double? windupEndsAt;
        private double? recoveryStartedAt;
        private Vector3 attackForward;
        private Vector3 push;
        private float pushLeft;

        internal void Push(Vector3 distance)
        {
            if (!isActiveAndEnabled || health.IsDead) return;
            push = distance;
            pushLeft = .13f;
        }

        private void Awake()
        {
            characterController = GetComponent<CharacterController>();
            special = GetComponent<IEnemyAttackDriver>();
            driverComponent = special as Behaviour;
            room = GetComponentInParent<SingleCombatRoom>();
            health = GetComponent<Health>();
        }

        private void OnEnable() => health.Died += OnDied;

        private void OnDisable()
        {
            pushLeft = 0;
            health.Died -= OnDied;
            CancelAttack();
        }

        private void OnDied()
        {
            if (driverComponent)
                special.Clear();
            windupEndsAt = null;
            recoveryStartedAt = null;
            // 保留死亡动画，立即让出移动空间和选牌射线。
            characterController.enabled = false;
            if (visual)
                visual.Die();
        }

        public void SetTarget(Transform newTarget)
        {
            if (!newTarget || newTarget == transform)
                newTarget = null;

            if (!newTarget || newTarget != target)
                CancelAttack();

            target = newTarget;
            targetDamageable = target ? target.GetComponent<IDamageable>() : null;
        }

        private void Update()
        {
            if (!HasTarget())
            {
                CancelAttack();
                return;
            }

            if (!CanAct())
                return;

            if (pushLeft > 0f)
            {
                float dt = Mathf.Min(pushLeft, Time.deltaTime);
                characterController.Move(push * (dt / .13f));
                pushLeft -= dt;
                if (!CanAct() || !HasTarget()) return;
                if (!driverComponent && !windupEndsAt.HasValue && !recoveryStartedAt.HasValue) return;
            }
            double now = Time.timeAsDouble;
            if (driverComponent)
            {
                if (driverComponent.isActiveAndEnabled)
                    special.Tick(target, targetDamageable, now, pushLeft > 0f);
                return;
            }
            if (windupEndsAt.HasValue)
            {
                if (now < windupEndsAt.Value)
                {
                    if (visual)
                        visual.ShowWindup((float)((now - windupStartedAt) / (windupEndsAt.Value - windupStartedAt)));
                    return;
                }

                ResolveSwing(now);
                return;
            }

            if (recoveryStartedAt.HasValue)
            {
                float elapsed = (float)(now - recoveryStartedAt.Value);
                if (visual && elapsed < visual.AttackRecoveryDuration)
                {
                    visual.ShowRecovery(elapsed);
                    return;
                }
                recoveryStartedAt = null;
            }

            Vector3 offset = target.position - transform.position;
            bool inAttackRange = IsInAttackRange(offset);
            offset.y = 0f;
            Vector3 direction = offset.normalized;
            if (direction != Vector3.zero)
                transform.rotation = Quaternion.LookRotation(direction);

            Vector3 movement = inAttackRange ? Vector3.zero : GetChaseDirection(direction) * moveSpeed;
            characterController.SimpleMove(movement);

            // Movement can invoke collision callbacks before returning.
            if (!CanAct() || !HasTarget())
                return;

            if (visual)
            {
                Vector3 velocity = characterController.velocity;
                visual.Follow(velocity.x * velocity.x + velocity.z * velocity.z > 0.01f);
            }

            if (now < nextAttackTime || !IsInAttackRange(target.position - transform.position))
                return;

            attackForward = transform.forward;
            nextAttackTime = now + Mathf.Max(1f, attackInterval);
            windupStartedAt = now;
            windupEndsAt = now + Mathf.Max(0.01f, attackWindup);
            if (visual)
                visual.ShowWindup(0f);
        }

        internal Vector3 GetChaseDirection(Vector3 forward)
        {
            if (!room)
                return forward;

            Vector3 movement = forward;
            var enemies = room.Enemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyController other = enemies[i];
                if (!other || other == this || !other.isActiveAndEnabled || !other.health || other.health.IsDead)
                    continue;

                Vector3 away = transform.position - other.transform.position;
                away.y = 0f;
                float distance = away.magnitude;
                float contact = characterController.radius + other.characterController.radius;
                // 从碰撞体外半米开始让路，越接近越优先留出间距。
                float weight = Mathf.Clamp01((contact + 0.5f - distance) / 0.35f);
                if (weight <= 0f)
                    continue;

                Vector3 outward = away.normalized;
                movement += outward * weight;
                // 前方被同伴挡住时沿切线绕行，避免被两侧的排斥力夹停。
                float obstruction = Mathf.InverseLerp(0.6f, 0.9f, -Vector3.Dot(forward, outward));
                movement += Vector3.Cross(outward, Vector3.up) * (0.75f * obstruction * weight);
            }

            return Vector3.ClampMagnitude(movement, 1f);
        }

        private void ResolveSwing(double now)
        {
            windupEndsAt = null;
            recoveryStartedAt = now;
            if (visual)
                visual.ShowRecovery(0f);

            Vector3 offset = target.position - transform.position;
            if (!IsInAttackRange(offset))
                return;

            offset.y = 0f;
            float minimumDot = Mathf.Cos(attackAngle * 0.5f * Mathf.Deg2Rad);
            if (offset.sqrMagnitude <= Mathf.Epsilon || Vector3.Dot(attackForward, offset.normalized) >= minimumDot)
                targetDamageable.TryApplyDamage(attackDamage);
        }

        private void CancelAttack()
        {
            if (driverComponent)
                special.Clear();
            windupEndsAt = null;
            recoveryStartedAt = null;
            if (visual)
                visual.ResetPose();
        }

        private bool CanAct() => isActiveAndEnabled && Time.timeScale > 0f && !health.IsDead;

        private bool HasTarget() => target && target.gameObject.activeInHierarchy && targetDamageable != null
            && (targetDamageable is not Object damageableObject || damageableObject);

        private bool IsInAttackRange(Vector3 offset) => offset.sqrMagnitude <= attackRange * attackRange;
    }
}
