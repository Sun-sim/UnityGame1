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
        private PlayerAttackFeedback feedback;
        private Vector3 dashDirection;
        private double dashMoveTime;
        private double dashEndTime;
        private float nextAttackTime;
        private double nextDashTime;
        private double invulnerableUntil;

        public bool IsInvulnerable => isActiveAndEnabled && controller && controller.isActiveAndEnabled
            && Time.timeAsDouble < invulnerableUntil;

        private bool IsDashing => dashMoveTime < dashEndTime;

        private bool CanAct => isActiveAndEnabled && controller && controller.isActiveAndEnabled
            && Time.timeScale > 0f && receiver && receiver.Health && !receiver.Health.IsDead;

        private void Awake()
        {
            controller = GetComponent<PlayerController>();
            receiver = GetComponent<PlayerDamageReceiver>();
            feedback = GetComponent<PlayerAttackFeedback>();
        }

        private void OnDisable()
        {
            CancelDash();
        }

        public bool TryAttack()
        {
            if (!CanAct || IsDashing || Time.time < nextAttackTime)
                return false;

            nextAttackTime = Time.time + attackCooldown;
            Vector3 origin = transform.position + Vector3.up;
            Vector3 forward = transform.forward;
            if (feedback)
                feedback.PlaySwing(origin, forward, attackRange, attackArc);
            float minimumDot = Mathf.Cos(attackArc * 0.5f * Mathf.Deg2Rad);
            hitTargets.Clear();

            foreach (Collider collider in Physics.OverlapSphere(origin, attackRange, attackLayers, QueryTriggerInteraction.Ignore))
            {
                Vector3 heading = collider.bounds.center - origin;
                heading.y = 0f;
                // A hitbox centered on the player has no horizontal bearing.
                if (heading.sqrMagnitude > 0.0001f
                    && Vector3.Dot(forward, heading.normalized) < minimumDot)
                    continue;

                IDamageable target = collider.GetComponentInParent<IDamageable>();
                if (target == null || target == (IDamageable)receiver || !hitTargets.Add(target))
                    continue;

                Vector3 hitPosition = collider.bounds.center;
                Vector3 toCenter = hitPosition - origin;
                if (feedback && collider.Raycast(new Ray(origin, toCenter), out RaycastHit hit, toCenter.magnitude))
                    hitPosition = hit.point;

                if (target.TryApplyDamage(attackDamage) && feedback)
                    feedback.PlayHit(hitPosition);
            }

            return true;
        }

        public bool TryDash()
        {
            double now = Time.timeAsDouble;
            if (!CanAct || IsDashing || now < nextDashTime)
                return false;

            Vector3 moveDirection = controller.ReadMoveDirection();
            dashDirection = moveDirection.sqrMagnitude > 0.001f ? moveDirection.normalized : controller.ReadAimDirection();
            dashMoveTime = now;
            dashEndTime = now + dashDuration;
            nextDashTime = now + Mathf.Max(dashCooldown, dashDuration);
            invulnerableUntil = now + Mathf.Min(invulnerabilityDuration, dashDuration);
            return true;
        }

        internal bool TryGetDashDisplacement(out Vector3 displacement)
        {
            displacement = Vector3.zero;
            if (!IsDashing)
                return false;

            // Time.deltaTime includes time before a dash started on the current frame.
            double moveUntil = System.Math.Min(Time.timeAsDouble, dashEndTime);
            displacement = dashDirection * (dashSpeed * (float)(moveUntil - dashMoveTime));
            dashMoveTime = moveUntil;
            return true;
        }

        internal void CancelDash()
        {
            dashEndTime = dashMoveTime;
            invulnerableUntil = 0f;
        }
    }
}
