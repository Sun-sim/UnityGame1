using System.Collections.Generic;
using FateRogue.Combat;
using FateRogue.Data;
using FateRogue.Core;
using FateRogue.Progression;
using Perk = FateRogue.Progression.RunBuild.Perk;
using FateRogue.Enemy;
using FateRogue.GameplayCamera;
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

        [SerializeField] private AttackDefinition[] combo;
        [SerializeField] private AttackDefinition dashStrike;
        private AttackDefinition action;
        private int step;
        private double started, chainUntil;
        private bool resolved, buffered, dashQueued;
        private HitStop stop;
        private KnightVisual visual;
        internal bool UsesCombo => combo is { Length: 3 } && combo[0] && combo[1] && combo[2] && dashStrike;
        internal bool LocksFacing => action && !resolved;

        private readonly HashSet<IDamageable> hitTargets = new();
        private PlayerController controller;
        private PlayerDamageReceiver receiver;
        private PlayerAttackFeedback feedback;
        private Vector3 dashDirection;
        private double dashMoveTime;
        private double dashEndTime;
        private float nextAttackTime;
        private double nextDashTime;
        private double committedUntil;
        private bool pendingDodge;
        internal float MoveFactor => build == null || !action || step == 4 ? 1f : step == 3 ? .55f : .8f;
        internal float DashWait => Mathf.Max(0, (float)(System.Math.Max(nextDashTime, committedUntil) - Time.timeAsDouble));

        internal void ReadDash(bool pressed)
        {
            if (pressed && Time.timeAsDouble < committedUntil && nextDashTime <= committedUntil)
                pendingDodge = true;
            if (pressed || pendingDodge) TryDash();
        }
        private double invulnerableUntil;
        private float damageMultiplier = 1f;
        private float attackSpeedMultiplier = 1f;
        private float dashCooldownMultiplier = 1f;
        private float actionSpeed;
        private float actionDamage;
        private RunBuild build;
        internal int ChargedDamage { get; private set; }
        internal event System.Action FinisherHit;

        internal void ApplyBuild(RunBuild value)
        {
            build = value;
            SetRunMultipliers(1, build.Has(Perk.Quick) ? 1.25f : 1, build.Has(Perk.Fleet) ? .75f : 1);
        }

        internal void OnCardSpent()
        {
            if (build == null) return;
            if (build.Has(Perk.Rewind)) nextDashTime = 0;
            ChargedDamage = (build.Has(Perk.Infuse) ? 25 : 0) +
                (build.Paired(RunBuild.Path.Card) ? 40 : 0);
        }

        // 由局内构筑传入累计值。已经开始的攻击段和冲刺沿用起手时的倍率。
        public void SetRunMultipliers(float damage, float attackSpeed, float dashCooldown)
        {
            damageMultiplier = float.IsFinite(damage) && damage > 0f ? damage : 1f;
            attackSpeedMultiplier = float.IsFinite(attackSpeed) && attackSpeed > 0f ? attackSpeed : 1f;
            dashCooldownMultiplier = float.IsFinite(dashCooldown) && dashCooldown >= 0f ? dashCooldown : 1f;
        }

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
            stop = GetComponent<HitStop>();
            visual = GetComponentInChildren<KnightVisual>();
        }

        private void OnDisable()
        {
            CancelDash();
        }

        internal void ResetChain()
        {
            committedUntil = 0;
            pendingDodge = false;
            action = null;
            step = 0;
            chainUntil = 0;
            buffered = dashQueued = resolved = false;
            if (visual) visual.EndCombo();
        }

        internal void TickCombo(bool pressed, bool held)
        {
            if (!CanAct) return;
            double now = Time.timeAsDouble;
            if (IsDashing)
            {
                dashQueued |= pressed || held;
                return;
            }
            if (action)
            {
                // 动作时间同时驱动判伤、后摇、缓冲和姿势，世界时停时不推进。
                float elapsed = (float)((now - started) * actionSpeed);
                if (pressed && action.CanBuffer(elapsed)) buffered = true;
                if (visual) visual.ComboPose(elapsed, action, step);
                if (!resolved && elapsed >= action.Windup)
                {
                    resolved = true;
                    // 击杀最后一个目标会同步禁用战斗组件并清空 action，判伤前取齐反馈参数。
                    Strike(actionDamage, action.Range, action.Arc, step, action.HitStopSeconds);
                    return;
                }
                if (elapsed < action.Duration) return;
                chainUntil = started + action.Duration / actionSpeed + .32;
                action = null;
                if (visual) visual.EndCombo();
            }
            if (!pressed && !held && !buffered && !dashQueued) return;
            step = dashQueued ? 4 : now <= chainUntil && step is 1 or 2 ? step + 1 : 1;
            action = step == 4 ? dashStrike : combo[step - 1];
            actionSpeed = attackSpeedMultiplier;
            actionDamage = action.Damage * damageMultiplier;
            started = now;
            resolved = buffered = dashQueued = false;
            if (visual) visual.ComboPose(0, action, step);
        }

        public bool TryAttack()
        {
            if (UsesCombo)
            {
                if (!CanAct || action || IsDashing) return false;
                TickCombo(true, false);
                return true;
            }
            if (!CanAct || IsDashing || Time.time < nextAttackTime)
                return false;

            nextAttackTime = Time.time + attackCooldown / attackSpeedMultiplier;
            Strike(attackDamage * damageMultiplier, attackRange, attackArc, 0, 0f);
            return true;
        }

        private void Strike(float damage, float range, float arc, int stage, float hitStopSeconds)
        {
            bool landed = false;
            if (build != null)
            {
                if (stage == 3)
                {
                    if (build.Has(Perk.Heavy)) damage *= 1.6f;
                    if (build.Has(Perk.Reach)) range += 1f;
                    if (build.Paired(RunBuild.Path.Blade)) arc = 360f;
                }
                if (stage == 4 && build.Has(Perk.Ambush)) damage *= 1.65f;
                damage += ChargedDamage;
            }
            Vector3 origin = transform.position + Vector3.up;
            Vector3 forward = transform.forward;
            if (feedback)
                feedback.PlaySwing(origin, forward, range, arc, stage, attackSpeedMultiplier);
            float minimumDot = Mathf.Cos(arc * 0.5f * Mathf.Deg2Rad);
            hitTargets.Clear();

            foreach (Collider collider in Physics.OverlapSphere(origin, range, attackLayers, QueryTriggerInteraction.Ignore))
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

                if (!target.TryApplyDamage(damage)) continue;
                landed = true;
                if (feedback) feedback.PlayHit(hitPosition);
                if (stage >= 3 && collider.GetComponentInParent<EnemyController>() is { } enemy)
                    enemy.Push(heading.normalized * (stage == 3 ? .78f : .44f));
            }
            if (landed && stage != 0)
            {
                ChargedDamage = 0;
                if (stage == 3)
                {
                    if (build != null && isActiveAndEnabled) committedUntil = Time.timeAsDouble + .12;
                    FinisherHit?.Invoke();
                }
                if (stage == 4 && build != null && build.Paired(RunBuild.Path.Dash))
                    nextDashTime -= .3;
                if (stop) stop.Request(hitStopSeconds);
                var camera = Camera.main;
                if (camera && camera.TryGetComponent<GameplayCameraFollow>(out var follow))
                    follow.Kick(forward, stage == 3 ? .105f : stage == 4 ? .072f : .035f);
            }
        }

        public bool TryDash()
        {
            double now = Time.timeAsDouble;
            if (!CanAct || IsDashing || now < nextDashTime || now < committedUntil)
                return false;

            ResetChain();
            Vector3 moveDirection = controller.ReadMoveDirection();
            dashDirection = moveDirection.sqrMagnitude > 0.001f ? moveDirection.normalized : controller.ReadAimDirection();
            dashMoveTime = now;
            dashEndTime = now + dashDuration;
            nextDashTime = now + Mathf.Max((build == null ? dashCooldown : .9f) * dashCooldownMultiplier, dashDuration);
            invulnerableUntil = now + Mathf.Min(invulnerabilityDuration + (build != null && build.Has(Perk.Slip) ? .04f : 0), dashDuration);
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
            ResetChain();
            dashEndTime = dashMoveTime;
            invulnerableUntil = 0f;
        }
    }
}
