using FateRogue.Combat;
using UnityEngine;

namespace FateRogue.Enemy
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController), typeof(Health))]
    public sealed class EnemyController : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float moveSpeed = 2.5f;
        [SerializeField, Min(0.01f)] private float attackRange = 1.55f;
        [SerializeField, Min(0.01f)] private float attackInterval = 1f;
        [SerializeField, Min(0.01f)] private float attackDamage = 15f;
        [SerializeField, Min(0.01f)] private float attackWindup = 0.3f;
        [SerializeField] private EnemyVisual visual;

        private CharacterController characterController;
        private Health health;
        private Transform target;
        private IDamageable targetDamageable;
        private double nextAttackTime;
        private double windupStartedAt;
        private double? windupEndsAt;

        private void Awake()
        {
            characterController = GetComponent<CharacterController>();
            health = GetComponent<Health>();
        }

        private void OnEnable() => health.Died += OnDied;

        private void OnDisable()
        {
            health.Died -= OnDied;
            CancelWindup();
        }

        private void OnDied()
        {
            windupEndsAt = null;
            if (visual)
                visual.Die();
        }

        public void SetTarget(Transform newTarget)
        {
            if (!newTarget || newTarget == transform)
                newTarget = null;

            if (!newTarget || newTarget != target)
                CancelWindup();

            target = newTarget;
            targetDamageable = target ? target.GetComponent<IDamageable>() : null;
        }

        private void Update()
        {
            if (!HasTarget())
            {
                CancelWindup();
                return;
            }

            if (!CanAct())
                return;

            double now = Time.timeAsDouble;
            if (windupEndsAt.HasValue)
            {
                if (now < windupEndsAt.Value)
                {
                    if (visual)
                        visual.ShowWindup((float)((now - windupStartedAt) / (windupEndsAt.Value - windupStartedAt)));
                    return;
                }

                windupEndsAt = null;
                if (visual)
                    visual.ShowSwing();
                if (IsInAttackRange())
                    targetDamageable.TryApplyDamage(attackDamage);
                return;
            }

            Vector3 offset = target.position - transform.position;
            bool inAttackRange = offset.sqrMagnitude <= attackRange * attackRange;
            offset.y = 0f;
            Vector3 direction = offset.normalized;
            if (direction != Vector3.zero)
                transform.rotation = Quaternion.LookRotation(direction);

            characterController.SimpleMove(inAttackRange ? Vector3.zero : direction * moveSpeed);

            // Movement can invoke collision callbacks before returning.
            if (!CanAct() || !HasTarget())
                return;

            if (visual)
            {
                Vector3 velocity = characterController.velocity;
                visual.Follow(velocity.x * velocity.x + velocity.z * velocity.z > 0.01f);
            }

            if (now < nextAttackTime || !IsInAttackRange())
                return;

            nextAttackTime = now + attackInterval;
            windupStartedAt = now;
            windupEndsAt = now + Mathf.Max(0.01f, attackWindup);
            if (visual)
                visual.ShowWindup(0f);
        }

        private void CancelWindup()
        {
            windupEndsAt = null;
            if (visual)
                visual.ResetPose();
        }

        private bool CanAct() => isActiveAndEnabled && Time.timeScale > 0f && !health.IsDead;

        private bool HasTarget() => target && target.gameObject.activeInHierarchy && targetDamageable != null
            && (targetDamageable is not Object damageableObject || damageableObject);

        private bool IsInAttackRange() =>
            (target.position - transform.position).sqrMagnitude <= attackRange * attackRange;
    }
}
