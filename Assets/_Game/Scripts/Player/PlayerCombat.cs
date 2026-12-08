using System.Collections.Generic;
using FateRogue.Combat;
using UnityEngine;

namespace FateRogue.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerController), typeof(PlayerDamageReceiver))]
    public sealed class PlayerCombat : MonoBehaviour
    {
        [SerializeField, Min(0.01f)] private float attackDamage = 25f;
        [SerializeField, Min(0.01f)] private float attackRange = 1.8f;
        [SerializeField, Range(1f, 180f)] private float attackArc = 100f;
        [SerializeField, Min(0.01f)] private float attackCooldown = 0.35f;
        [SerializeField] private LayerMask attackLayers = -1;
        [SerializeField, Min(0.01f)] private float dashSpeed = 15f;
        [SerializeField, Min(0.01f)] private float dashDuration = 0.18f;
        [SerializeField, Min(0.01f)] private float dashCooldown = 0.55f;
        [SerializeField, Min(0f)] private float invulnerabilityDuration = 0.14f;

        private readonly HashSet<IDamageable> hitTargets = new();
        private PlayerController controller;
        private PlayerDamageReceiver receiver;
        private Vector3 dashDirection;
        private float dashRemaining;
        private float nextAttackTime;
        private float nextDashTime;
        private float invulnerableUntil;

        public bool IsInvulnerable => isActiveAndEnabled && controller && controller.isActiveAndEnabled
            && Time.time < invulnerableUntil;

        private bool CanAct => isActiveAndEnabled && controller && controller.isActiveAndEnabled
            && Time.timeScale > 0f && receiver && receiver.Health && !receiver.Health.IsDead;

        private void Awake()
        {
            controller = GetComponent<PlayerController>();
            receiver = GetComponent<PlayerDamageReceiver>();
        }

        private void OnDisable()
        {
            CancelDash();
        }

        public bool TryAttack()
        {
            if (!CanAct || dashRemaining > 0f || Time.time < nextAttackTime)
                return false;

            nextAttackTime = Time.time + attackCooldown;
            Vector3 origin = transform.position + Vector3.up;
            Vector3 forward = transform.forward;
            float minimumDot = Mathf.Cos(attackArc * 0.5f * Mathf.Deg2Rad);
            hitTargets.Clear();

            foreach (Collider collider in Physics.OverlapSphere(origin, attackRange, attackLayers, QueryTriggerInteraction.Ignore))
            {
                Vector3 heading = collider.bounds.center - origin;
                heading.y = 0f;
                if (Vector3.Dot(forward, heading.normalized) < minimumDot)
                    continue;

                IDamageable target = collider.GetComponentInParent<IDamageable>();
                if (target != null && target != (IDamageable)receiver && hitTargets.Add(target))
                    target.TryApplyDamage(attackDamage);
            }

            return true;
        }

        public bool TryDash()
        {
            if (!CanAct || dashRemaining > 0f || Time.time < nextDashTime)
                return false;

            Vector3 moveDirection = controller.ReadMoveDirection();
            dashDirection = moveDirection.sqrMagnitude > 0.001f ? moveDirection.normalized : transform.forward;
            dashRemaining = dashDuration;
            nextDashTime = Time.time + Mathf.Max(dashCooldown, dashDuration);
            invulnerableUntil = Time.time + Mathf.Min(invulnerabilityDuration, dashDuration);
            return true;
        }

        internal bool TryGetDashDisplacement(float deltaTime, out Vector3 displacement)
        {
            displacement = Vector3.zero;
            if (dashRemaining <= 0f)
                return false;

            float step = Mathf.Min(deltaTime, dashRemaining);
            dashRemaining -= step;
            displacement = dashDirection * (dashSpeed * step);
            return true;
        }

        internal void CancelDash()
        {
            dashRemaining = 0f;
            invulnerableUntil = 0f;
        }
    }
}
