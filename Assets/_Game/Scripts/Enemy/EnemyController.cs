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
        [SerializeField] private Transform windupBody;

        private CharacterController characterController;
        private Health health;
        private Transform target;
        private IDamageable targetDamageable;
        private double nextAttackTime;
        private double? windupEndsAt;
        private Vector3 restingBodyPosition;
        private Vector3 restingBodyScale;

        private void Awake()
        {
            characterController = GetComponent<CharacterController>();
            health = GetComponent<Health>();

            if (windupBody)
            {
                restingBodyPosition = windupBody.localPosition;
                restingBodyScale = windupBody.localScale;
            }
        }

        private void OnEnable() => health.Died += CancelWindup;

        private void OnDisable()
        {
            health.Died -= CancelWindup;
            CancelWindup();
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
                    return;

                CancelWindup();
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
            if (!CanAct() || !HasTarget() || now < nextAttackTime || !IsInAttackRange())
                return;

            nextAttackTime = now + attackInterval;
            windupEndsAt = now + Mathf.Max(0.01f, attackWindup);
            if (windupBody)
            {
                // 蓄力时压低身体，保持灰盒模型的底部贴地。
                const float crouchHeight = 0.7f;
                windupBody.localScale = Vector3.Scale(restingBodyScale, new Vector3(1.15f, crouchHeight, 1.15f));
                Vector3 position = restingBodyPosition;
                position.y += restingBodyScale.y * (crouchHeight - 1f) * 0.5f;
                windupBody.localPosition = position;
            }
        }

        private void CancelWindup()
        {
            if (!windupEndsAt.HasValue)
                return;

            windupEndsAt = null;
            if (windupBody)
            {
                windupBody.localPosition = restingBodyPosition;
                windupBody.localScale = restingBodyScale;
            }
        }

        private bool CanAct() => isActiveAndEnabled && Time.timeScale > 0f && !health.IsDead;

        private bool HasTarget() => target && target.gameObject.activeInHierarchy && targetDamageable != null
            && (targetDamageable is not Object damageableObject || damageableObject);

        private bool IsInAttackRange() =>
            (target.position - transform.position).sqrMagnitude <= attackRange * attackRange;
    }
}
