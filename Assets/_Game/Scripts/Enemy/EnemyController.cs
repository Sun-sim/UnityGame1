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

        private CharacterController characterController;
        private Health health;
        private Transform target;
        private IDamageable targetDamageable;
        private float nextAttackTime;

        private void Awake()
        {
            characterController = GetComponent<CharacterController>();
            health = GetComponent<Health>();
        }

        public void SetTarget(Transform newTarget)
        {
            target = newTarget != transform ? newTarget : null;
            targetDamageable = target ? target.GetComponent<IDamageable>() : null;
        }

        private void Update()
        {
            if (!CanAct())
                return;

            Vector3 offset = target.position - transform.position;
            bool inAttackRange = offset.sqrMagnitude <= attackRange * attackRange;
            offset.y = 0f;
            Vector3 direction = offset.normalized;
            if (direction != Vector3.zero)
                transform.rotation = Quaternion.LookRotation(direction);

            characterController.SimpleMove(inAttackRange ? Vector3.zero : direction * moveSpeed);

            // Movement can invoke collision callbacks before returning.
            if (!CanAct() || Time.time < nextAttackTime
                || (target.position - transform.position).sqrMagnitude > attackRange * attackRange)
                return;

            nextAttackTime = Time.time + attackInterval;
            targetDamageable.TryApplyDamage(attackDamage);
        }

        private bool CanAct()
        {
            return isActiveAndEnabled && Time.timeScale > 0f && !health.IsDead && target
                && targetDamageable != null
                && (targetDamageable is not Object damageableObject || damageableObject);
        }
    }
}
